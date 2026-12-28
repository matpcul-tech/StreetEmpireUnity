// The people a job sends you to. Before this, a collect, fetch, deliver or chop job ended on a point picked off a
// street's center line (GameSession.SpawnPoint and JobBoard.NearestStreet), so the yellow beam stood in the middle
// of the road with nobody there. Now those jobs end at a person standing somewhere a person would wait: beside a
// shop or house door (TownLife's door spots), at the front of any other building, or on the sidewalk next to a
// parked car. JobSpots finds those places from the town the scene builder already made; JobPerson is the person
// (a townie body, the same credited models and clips the street already uses, without the townie's wandering):
// they stand there, turn to you as you walk up, hand the thing over (or take the keys) and say one line.
using System.Collections.Generic;
using System.Linq;
using StreetEmpire.City;
using StreetEmpire.Sim.Data;
using UnityEngine;

namespace StreetEmpire.Game
{
    /// <summary>A place on the sidewalk where a job's person can stand, facing the street.</summary>
    public struct JobSpot
    {
        public enum Kind { Door, Front, ByCar }
        public Vector3 at, face;
        public int blockId;
        public bool shop;
        public Kind kind;
        public BuildingMarker building;
        public string label;
    }

    public static class JobSpots
    {
        /// <summary>Half the road from a street's center line to the curb: center lines are 29 m from the block centers
        /// (pitch 58), the curb is 21.75 m out (PropBuilder.CurbLine), so 7.25 m of asphalt each side.</summary>
        public const float RoadHalf = 7.25f;
        /// <summary>The middle of the sidewalk ring, measured from the block center (TownLife.RingHalf is 21).</summary>
        public const float Sidewalk = 20.9f;

        /// <summary>On the asphalt of any street of the district (not the sidewalk, not a lot).</summary>
        public static bool OnRoad(Vector3 p)
        {
            var s = GameSession.Instance;
            if (s == null || s.streetX == null || s.streetZ == null) return false;
            return OnRoad(p.x, p.z, s.streetX, s.streetZ, s.spanX, s.spanZ);
        }

        /// <summary>Pure form for tests: x lines run along z over spanZ, z lines run along x over spanX.</summary>
        public static bool OnRoad(float x, float z, float[] streetX, float[] streetZ, Vector2 spanX, Vector2 spanZ)
        {
            float zLo = Mathf.Min(spanZ.x, spanZ.y) - RoadHalf - 4f, zHi = Mathf.Max(spanZ.x, spanZ.y) + RoadHalf + 4f;
            float xLo = Mathf.Min(spanX.x, spanX.y) - RoadHalf - 4f, xHi = Mathf.Max(spanX.x, spanX.y) + RoadHalf + 4f;
            if (streetX != null) foreach (var lx in streetX) if (Mathf.Abs(x - lx) < RoadHalf && z > zLo && z < zHi) return true;
            if (streetZ != null) foreach (var lz in streetZ) if (Mathf.Abs(z - lz) < RoadHalf && x > xLo && x < xHi) return true;
            return false;
        }

        /// <summary>Every place in the scene a job's person can stand: door spots first, then the front of each
        /// building that has none, then the sidewalk beside each parked car. Off the road, out of the walls.</summary>
        public static List<JobSpot> Find()
        {
            var list = new List<JobSpot>();
            var centers = new Dictionary<int, Vector3>();
            foreach (var b in Object.FindObjectsByType<BlockMarker>(FindObjectsSortMode.None)) centers[b.blockId] = b.transform.position;
            var withDoor = new HashSet<BuildingMarker>();
            var spots = TownLife.Instance != null && TownLife.Instance.spots != null && TownLife.Instance.spots.Length > 0
                ? TownLife.Instance.spots : Object.FindObjectsByType<ActivitySpot>(FindObjectsSortMode.None);
            foreach (var sp in spots)
            {
                if (sp == null || sp.kind != SpotKind.Door) continue;
                Vector3 face = sp.building != null ? Flat(sp.building.transform.forward) : Out(sp.Stand, sp.blockCenter);
                if (face.sqrMagnitude < 0.5f) face = Out(sp.Stand, sp.blockCenter);
                // a step to the side of the door, so the people going in and out do not walk through them
                var side = Vector3.Cross(Vector3.up, face).normalized;
                Add(list, sp.Stand + side * 0.9f, face, sp.blockId, sp.shop, JobSpot.Kind.Door, sp.building, sp.label);
                if (sp.building != null) withDoor.Add(sp.building);
            }
            foreach (var m in Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None))
            {
                if (m == null || withDoor.Contains(m) || !centers.ContainsKey(m.blockId)) continue;
                var box = m.GetComponent<BoxCollider>(); if (box == null) continue;
                // the middle of the front, just out on the sidewalk (TownLifeBuilder's front door rule)
                float front = box.center.z + box.size.z / 2f;
                var at = m.transform.TransformPoint(new Vector3(box.center.x, 0f, front + 0.7f));
                Add(list, at, Flat(m.transform.forward), m.blockId, false, JobSpot.Kind.Front, m, m.model);
            }
            foreach (var pm in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None))
            {
                if (pm == null || pm.kind != "parked car" || !centers.TryGetValue(pm.blockId, out var c)) continue;
                // the car is in the parking lane; its person stands level with it on the sidewalk
                var d = pm.transform.position - c; d.y = 0f;
                Vector3 at; Vector3 face;
                if (Mathf.Abs(d.x) >= Mathf.Abs(d.z)) { at = new Vector3(c.x + Mathf.Sign(d.x) * Sidewalk, 0f, pm.transform.position.z); face = new Vector3(Mathf.Sign(d.x), 0, 0); }
                else { at = new Vector3(pm.transform.position.x, 0f, c.z + Mathf.Sign(d.z) * Sidewalk); face = new Vector3(0, 0, Mathf.Sign(d.z)); }
                Add(list, at, face, pm.blockId, false, JobSpot.Kind.ByCar, null, "by a parked " + pm.model);
            }
            return list;
        }

        static void Add(List<JobSpot> list, Vector3 at, Vector3 face, int blockId, bool shop, JobSpot.Kind kind, BuildingMarker b, string label)
        {
            at.y = 0.22f;   // PropBuilder.SidewalkTop
            if (!InTown(at) || OnRoad(at) || Inside(at)) return;
            foreach (var o in list) if ((o.at - at).sqrMagnitude < 1.5f * 1.5f) return;
            if (face.sqrMagnitude < 1e-4f) face = Vector3.forward;
            list.Add(new JobSpot { at = at, face = face.normalized, blockId = blockId, shop = shop, kind = kind, building = b, label = label ?? "" });
        }

        /// <summary>Inside the district's streets (not a skyline building out past the edge of town).</summary>
        static bool InTown(Vector3 p)
        {
            var s = GameSession.Instance;
            if (s == null || s.streetX == null || s.streetZ == null || s.streetX.Length == 0 || s.streetZ.Length == 0) return true;
            return p.x > s.streetX.Min() - 2f && p.x < s.streetX.Max() + 2f && p.z > s.streetZ.Min() - 2f && p.z < s.streetZ.Max() + 2f;
        }

        static bool Inside(Vector3 q) =>
            Physics.OverlapSphere(q + Vector3.up, 0.35f, ~0, QueryTriggerInteraction.Ignore).Any(c => c.GetComponentInParent<BuildingMarker>() != null);

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero; }

        /// <summary>Away from the block, along the nearer axis: the street a sidewalk spot looks onto.</summary>
        static Vector3 Out(Vector3 p, Vector3 c)
        {
            var d = p - c; d.y = 0f;
            return Mathf.Abs(d.x) >= Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));
        }

        /// <summary>One of the spots that pass `where`, min to max m from `from` (the ones `prefer` likes, if any are
        /// in that ring), else the ones nearest the ring. Spots near a job person already standing are skipped.</summary>
        public static bool Pick(List<JobSpot> spots, Vector3 from, float min, float max, System.Func<JobSpot, bool> where, System.Func<JobSpot, bool> prefer, out JobSpot pick)
        {
            pick = default;
            if (spots == null) return false;
            float D(JobSpot s) => Vector2.Distance(new Vector2(s.at.x, s.at.z), new Vector2(from.x, from.z));
            var all = spots.Where(s => (where == null || where(s)) && Free(s.at)).ToList();
            if (all.Count == 0) return false;
            var ring = all.Where(s => D(s) >= min && D(s) <= max).ToList();
            if (prefer != null) { var liked = ring.Where(prefer).ToList(); if (liked.Count > 0) ring = liked; }
            if (ring.Count == 0) ring = all.OrderBy(s => Mathf.Abs(D(s) - Mathf.Clamp(D(s), min, max))).Take(6).ToList();
            pick = ring[Random.Range(0, ring.Count)];
            return true;
        }

        /// <summary>The free spot nearest a place among the ones `where` allows.</summary>
        public static bool Nearest(List<JobSpot> spots, Vector3 near, System.Func<JobSpot, bool> where, out JobSpot pick)
        {
            pick = default; bool any = false; float bd = float.MaxValue;
            if (spots == null) return false;
            foreach (var s in spots)
            {
                if ((where != null && !where(s)) || !Free(s.at)) continue;
                float d = (s.at - near).sqrMagnitude;
                if (d < bd) { bd = d; pick = s; any = true; }
            }
            return any;
        }

        static bool Free(Vector3 at)
        {
            foreach (var p in JobPerson.All) if (p != null && (p.home - at).sqrMagnitude < 3f * 3f) return false;
            var board = JobBoard.Instance;
            if (board != null && board.contactNodes != null)
                foreach (var n in board.contactNodes) if (n != null && (n.position - at).sqrMagnitude < 5f * 5f) return false;
            return true;
        }
    }

    /// <summary>Who a job's person is and the one line they say, by job kind. Plain, short, nothing rough.</summary>
    public static class JobLines
    {
        public static bool Dock(MissionData m) => m != null && (m.by == "Sal" || (m.title != null && m.title.Contains("Dock")));

        public static string Role(MissionData m, bool shop)
        {
            switch (m != null ? m.kind : "")
            {
                case "collect": return Dock(m) ? "Dock hand" : shop ? "Shopkeeper" : "Neighbor";
                case "fetch": return "Courier";
                case "deliver": return m.home ? "Receiver" : "Buyer";
                case "chop": return "Chop shop man";
                case "take": return "Shopkeeper";
                default: return "Contact";
            }
        }

        /// <summary>The body made for a job role, or null for anyone off the street.</summary>
        public static string Look(string role)
        {
            switch (role)
            {
                case "Chop shop man": return "boss-chopshop";
                case "Courier": return "courier-m-1";
                case "Buyer": return "contact-bondsman";
                case "Dock hand":
                case "Receiver": return "contact-harbor";
                default: return null;
            }
        }

        static readonly string[] Corner =
        {
            "Tell Unc we are square this month.",
            "Here. It is all there. Count it if you want.",
            "Same as always. Tell him I said hello.",
            "Take it. Tell Unc the store is doing fine.",
        };
        static readonly string[] Docks =
        {
            "Crate is yours. Gold Line never saw it.",
            "Heavy one. Lift with your legs.",
            "Take this one quick. The night shift starts soon.",
            "Last of the load. Tell Sal we are good.",
        };

        public static string Line(MissionData m, int n)
        {
            switch (m != null ? m.kind : "")
            {
                case "collect": { var set = Dock(m) ? Docks : Corner; return set[Mathf.Abs(n) % set.Length]; }
                case "fetch": return $"This came in for {(m.by ?? "you")}. Nobody else touches it.";
                case "deliver": return m.home ? "We will take the van from here. Walk away easy." : "Not a scratch on it. Good work.";
                case "chop": return "Leave it running. You were never here.";
                case "take": return "So you run this block now. The rent comes to you.";
                case "hit": return "Who sent you? You are on the wrong corner.";
                case "beat": return "Wrong block. Turn around.";
                default: return "Here you go.";
            }
        }

        /// <summary>Every line any job person can say (tests read them for tone and punctuation).</summary>
        public static IEnumerable<string> All()
        {
            foreach (var l in Corner) yield return l;
            foreach (var l in Docks) yield return l;
            foreach (var k in new[] { "fetch", "deliver", "chop", "take", "hit", "beat" })
            {
                yield return Line(new MissionData { kind = k, by = "Dee" }, 0);
                yield return Line(new MissionData { kind = k, by = "Sal", home = true }, 0);
            }
        }
    }

    /// <summary>A job's person: stands at their spot facing the street, turns to the player who comes close, and on
    /// the handoff passes an item over (or takes the keys) and says their line. JobBoard keeps the yellow beam on them.</summary>
    [RequireComponent(typeof(NpcBody), typeof(Health))]
    public class JobPerson : MonoBehaviour
    {
        public static readonly List<JobPerson> All = new();
        /// <summary>How close the player walks up before the handoff (on foot; a car pulls up within JobBoard.carReach).</summary>
        public const float Reach = 3.2f;
        /// <summary>From this far they notice the player and turn to them.</summary>
        public const float Notice = 8f;

        public string role = "", line = "", label = "";
        public Vector3 home, homeFace = Vector3.forward;
        public JobSpot spot;
        public bool HandedOff { get; private set; }
        /// <summary>The handed item is in the air or in the player's hands (tests).</summary>
        public bool ItemShown { get; private set; }
        public bool Down => health != null && health.Down;
        public bool Released { get; private set; }

        NpcBody body; Health health; Transform look, item; float since = -1f, downT, itemT = -1f, releasedAt; bool toThem;
        static int pick;

        void Awake() { body = GetComponent<NpcBody>(); health = GetComponent<Health>(); }
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>A person at a spot, made from one of TownLife's townie bodies. Null when the scene has none.</summary>
        public static JobPerson Spawn(JobSpot sp, string role, string label, string line)
        {
            var life = TownLife.Instance;
            var tpls = life != null ? life.templates : null;
            if (tpls == null || tpls.Length == 0) return null;
            GameObject tpl = life.TemplateFor(JobLines.Look(role));
            for (int k = 0; k < tpls.Length && tpl == null; k++) tpl = tpls[pick++ % tpls.Length];
            if (tpl == null) return null;
            var go = Instantiate(tpl, sp.at + Vector3.up * 0.05f, Quaternion.LookRotation(sp.face));   // inactive, like the template
            go.name = $"Job person ({role})";
            // not a townie: no wandering, no doors. The body, health and hit reactions stay.
            var townie = go.GetComponent<Townie>(); if (townie != null) DestroyImmediate(townie);
            var jp = go.AddComponent<JobPerson>();
            jp.role = role; jp.label = label; jp.line = line; jp.spot = sp; jp.home = sp.at; jp.homeFace = sp.face;
            go.SetActive(true);
            return jp;
        }

        /// <summary>The meeting: turn to `to`, pass the item to them (give) or take it from them, say the line
        /// (the board shows it). Item is any object to copy for the hand over (the Bag Back bag, made smaller).</summary>
        public void Handoff(Transform to, bool give, Transform itemTemplate)
        {
            if (HandedOff) return;
            HandedOff = true; look = to; since = 0f; toThem = give;
            if (itemTemplate != null)
            {
                item = Instantiate(itemTemplate.gameObject).transform;
                item.name = "Job handoff item";
                item.SetParent(null, true);
                item.localScale = itemTemplate.lossyScale * 0.45f;
                foreach (var c in item.GetComponentsInChildren<Collider>()) Destroy(c);
                item.gameObject.SetActive(true);
                itemT = 0f; ItemShown = true;
                Place(0f);
            }
        }

        /// <summary>The job is over for them: they stay a little, then go once the player has moved on.</summary>
        public void Release() { if (Released) return; Released = true; releasedAt = Time.time; }

        public float FacingDot(Vector3 at)
        {
            var d = at - transform.position; d.y = 0f;
            return d.sqrMagnitude < 1e-4f ? 1f : Vector3.Dot(transform.forward, d.normalized);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var s = GameSession.Instance;
            Vector3 pp = s != null && s.player != null ? s.player.transform.position : transform.position + transform.forward * 50f;
            float far = Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(transform.position.x, transform.position.z));
            if (Released && ((Time.time - releasedAt > 4f && far > 30f) || Time.time - releasedAt > 40f)) { Destroy(gameObject); return; }
            if (health != null && health.Down)
            {
                // HitReaction plays the knockdown; up again after a few seconds, like a pedestrian
                downT += dt;
                if (downT > 5f) { health.Restore(health.max * 0.5f); downT = 0f; }
                return;
            }
            if (body != null && body.Controller.enabled) body.Move(Vector3.zero, dt);   // gravity and the idle loop
            if (since >= 0f) { since += dt; if (since > 4f) { look = null; since = -1f; } }
            Vector3 want = look != null ? look.position - transform.position
                : !HandedOff && far < Notice && s != null && s.player != null ? pp - transform.position : homeFace;
            want.y = 0f;
            if (want.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(want), 420f * dt);
            if (item != null)
            {
                itemT += dt;
                Place(itemT / 0.6f);
                if (itemT > 1.4f) { Destroy(item.gameObject); item = null; }
            }
        }

        /// <summary>The item on its arc from one pair of hands to the other, t 0 to 1, then held there a moment.</summary>
        void Place(float t)
        {
            if (item == null) return;
            Vector3 mine = transform.position + Vector3.up * 1.1f + transform.forward * 0.4f;
            Vector3 theirs = look != null ? look.position + Vector3.up * 1.0f : mine + transform.forward * 1.2f;
            Vector3 a = toThem ? mine : theirs, b = toThem ? theirs : mine;
            float k = Mathf.Clamp01(t);
            item.position = Vector3.Lerp(a, b, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.35f;
            item.rotation = Quaternion.Euler(0f, k * 200f, 0f) * transform.rotation;
        }

        void OnDestroy() { if (item != null) Destroy(item.gameObject); }
    }
}
