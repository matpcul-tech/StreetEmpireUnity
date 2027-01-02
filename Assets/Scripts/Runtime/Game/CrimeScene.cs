// A worked scene on the street: yellow tape on posts around the spot, a tent marker on each piece of evidence,
// the victim, and the witnesses standing outside the tape. Built here from a SceneSetup (nothing ships as an asset).
// The people come from the shift director's own pools, so they look like the town.
using System;
using System.Collections.Generic;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class CrimeScene : MonoBehaviour
    {
        public Incident Incident;
        public SceneSetup Setup;
        public SceneWork Work;
        public Vector3 Center;
        /// <summary>The tent or the witness for each item, in Setup.Items order.</summary>
        public Transform[] Items = new Transform[0];
        public Transform Victim;
        readonly List<GameObject> people = new List<GameObject>();
        float clearAt = -1f;

        /// <summary>Every scene with its tape up. Traffic stops for them.</summary>
        public static readonly List<CrimeScene> All = new();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        static Vector3 workAt; static int workFrame = -10; static float workRadius;
        /// <summary>The shift director says each frame which scene the player is working.</summary>
        public void Worked() => Working(Center, SceneSetup.TapeRadius + 7f);
        /// <summary>The same for a patient or a wreck: round it USE is for the job.</summary>
        public static void Working(Vector3 at, float radius) { workAt = at; workRadius = radius; workFrame = Time.frameCount; }
        /// <summary>Is this spot at the scene the player is working (the tape, its witnesses and a few steps round them)?</summary>
        public static bool Working(Vector3 p) { p.y = workAt.y; return Time.frameCount - workFrame <= 1 && (p - workAt).sqrMagnitude < workRadius * workRadius; }

        /// <summary>From the middle of a street to the middle of a scene: the tape and the witnesses stay out of the lanes.</summary>
        public const float OffStreet = 10.6f;
        /// <summary>The nearest place for a scene that keeps it off the road (the phone, build 5d41976: traffic drove through the
        /// detective's first scene), with no wall where the evidence and the witnesses go.</summary>
        public static Vector3 ClearOfTraffic(Vector3 at)
        {
            var s = GameSession.Instance; if (s == null || s.streetX == null || s.streetZ == null || s.streetX.Length == 0 || s.streetZ.Length == 0) return at;
            float Off(float v, float[] lines) { float d = float.MaxValue; foreach (var l in lines) d = Mathf.Min(d, Mathf.Abs(v - l)); return d; }
            bool Inside(Vector3 q) { float x0 = Mathf.Min(s.streetX), x1 = Mathf.Max(s.streetX), z0 = Mathf.Min(s.streetZ), z1 = Mathf.Max(s.streetZ); return q.x > x0 && q.x < x1 && q.z > z0 && q.z < z1; }
            Vector3 best = at; float bd = float.MaxValue;
            for (float dx = -28f; dx <= 28f; dx += 2f)
                for (float dz = -28f; dz <= 28f; dz += 2f)
                {
                    var q = new Vector3(at.x + dx, at.y, at.z + dz); if (!Inside(q) || Off(q.x, s.streetX) < OffStreet || Off(q.z, s.streetZ) < OffStreet) continue;
                    float cost = dx * dx + dz * dz; if (cost >= bd) continue;
                    // what stands in the way: walls cost most, a parked car or a tree only a little
                    int walls = 0; foreach (var h in Physics.OverlapSphere(q + Vector3.up, SceneSetup.TapeRadius - 1f, ~0, QueryTriggerInteraction.Ignore)) {
                        if (h.GetComponentInParent<StreetEmpire.City.BuildingMarker>() != null) { walls += 3; continue; }
                        var m = h.GetComponentInParent<StreetEmpire.City.PropMarker>(); if (m != null && m.kind != null && (m.kind.Contains("fence") || m.kind.Contains("wall"))) walls++;
                    }
                    cost += walls * 300f; if (cost < bd) { bd = cost; best = q; }
                }
            return best;
        }
        /// <summary>Move a call to where its scene can stand. Once: after that it is where it belongs.</summary>
        public static void Settle(Incident inc) { if (inc == null || settled.Contains(inc)) return; settled.Add(inc); var at = ClearOfTraffic(new Vector3(inc.X, 0f, inc.Z)); inc.X = at.x; inc.Z = at.z; if (settled.Count > 32) settled.RemoveAt(0); }
        static readonly List<Incident> settled = new();

        static Material tapeMat, postMat, tentMat;

        public static CrimeScene Stage(Incident inc, Transform parent, Func<string, Vector3, Transform> person)
        {
            var go = new GameObject("Crime scene " + IncidentKind.Name(inc.Kind));
            go.transform.SetParent(parent, true);
            var scene = go.AddComponent<CrimeScene>();
            scene.Incident = inc;
            scene.Setup = SceneSetup.For(inc.Kind, inc.Seed);
            scene.Work = new SceneWork(scene.Setup);
            scene.Center = Ground(new Vector3(inc.X, 0f, inc.Z));
            go.transform.position = scene.Center;
            scene.Build(person);
            return scene;
        }

        public Vector3 ItemPoint(int i)
        {
            var it = Setup.Items[i];
            if (Items.Length > i && Items[i] != null) return Items[i].position;
            return Ground(Center + new Vector3(it.Dx, 0f, it.Dz));
        }

        /// <summary>The nearest item still to work within reach of p, or -1.</summary>
        public int NearItem(Vector3 p, float reach)
        {
            int best = -1; float bd = reach * reach;
            for (int i = 0; i < Setup.Items.Length; i++)
            {
                if (Work.Done[i]) continue;
                var q = ItemPoint(i); float dx = q.x - p.x, dz = q.z - p.z, d = dx * dx + dz * dz;
                if (d <= bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>The nearest item still to work, anywhere, or -1.</summary>
        public int NextItem(Vector3 p) => NearItem(p, 1e4f);

        public void MarkDone(int i)
        {
            if (i < 0 || i >= Items.Length || Items[i] == null) return;
            if (Setup.Items[i].Type != SceneItemType.Evidence) return;
            // bagged: it is gone, and the numbered card stays where it was. A print stays too, nobody picks that up
            var at = Items[i]; bool print = Setup.Items[i].Name == "shoe print"; foreach (Transform c in at) if (!print) c.gameObject.SetActive(false);
            var card = PropModel.Tool("marker" + Mathf.Clamp(++markers, 1, 8), at, new Vector3(print ? 0.24f : 0f, 0f, 0f)); if (card != null) card.localScale = Vector3.one * 1.3f;
            if (at.TryGetComponent<MeshRenderer>(out var old) && card != null) old.enabled = false;
        }

        /// <summary>New evidence turned up outside the tape (SceneSetup.AddLead). Returns its item.</summary>
        public int AddLead(int n)
        {
            int i = Setup.AddLead(n); Work.Grow(); Array.Resize(ref Items, Setup.Items.Length);
            var it = Setup.Items[i]; if (Materials()) Items[i] = Clue(Ground(Center + new Vector3(it.Dx, 0f, it.Dz)), i);
            return i;
        }

        /// <summary>New evidence turned up outside the tape (SceneSetup.AddLead). Returns its item.</summary>
        public int AddLead(int n)
        {
            int i = Setup.AddLead(n); Work.Grow(); Array.Resize(ref Items, Setup.Items.Length);
            var it = Setup.Items[i]; if (Materials()) Items[i] = Tent(Ground(Center + new Vector3(it.Dx, 0f, it.Dz)), i);
            return i;
        }

        /// <summary>Taken down this many seconds from now: the tape and the people go.</summary>
        public void ClearAfter(float seconds) => clearAt = Time.time + seconds;

        void Update()
        {
            if (clearAt > 0f && Time.time >= clearAt) Destroy(gameObject);
        }

        void OnDestroy()
        {
            for (int i = 0; i < people.Count; i++) if (people[i] != null) Destroy(people[i]);
        }

        void Build(Func<string, Vector3, Transform> person)
        {
            if (!Materials()) return;
            Tape();
            Items = new Transform[Setup.Items.Length];
            int witnesses = Setup.Count(SceneItemType.Witness);
            var looks = new string[witnesses + 1];
            CivilianLooks.FillScene(Incident.Seed, witnesses, looks);
            int witnessN = 0;
            for (int i = 0; i < Setup.Items.Length; i++)
            {
                var it = Setup.Items[i];
                var at = Ground(Center + new Vector3(it.Dx, 0f, it.Dz));
                if (it.Type == SceneItemType.Evidence) { Items[i] = Clue(at, i); continue; }
                var who = person != null ? person(looks[witnessN++], at) : null;
                if (who == null) { var mark = new GameObject("Witness spot"); mark.transform.SetParent(transform, false); mark.transform.position = at; Items[i] = mark.transform; continue; }
                who.name = "Scene witness";
                people.Add(who.gameObject);
                var body = who.GetComponent<NpcBody>(); if (body != null) body.Face(Center);
                Items[i] = who;
            }
            var victim = person != null ? person(looks[witnesses], Center + new Vector3(0.6f, 0f, -0.4f)) : null;
            if (victim == null) return;
            victim.name = "Scene victim";
            people.Add(victim.gameObject);
            Victim = victim;
            if (!Setup.VictimDown) { var b = victim.GetComponent<NpcBody>(); if (b != null) b.Face(Center + Vector3.forward * 3f); return; }
            // down on the ground: EMS sees a patient here (NearestDowned)
            var hp = victim.GetComponent<Health>(); if (hp == null) hp = victim.gameObject.AddComponent<Health>();
            hp.max = 30f; hp.hp = 0f;
            var body2 = victim.GetComponent<NpcBody>(); if (body2 != null) body2.SetDown(true);
        }

        static bool Materials()
        {
            if (tapeMat != null) return true;
            var fx = CombatFx.Instance; if (fx == null || fx.particleMat == null) return false;
            tapeMat = Make(fx.particleMat, "Scene tape", new Color(1f, 0.8f, 0.05f, 1f));
            postMat = Make(fx.particleMat, "Scene post", new Color(0.16f, 0.17f, 0.19f, 1f));
            tentMat = Make(fx.particleMat, "Scene tent", new Color(1f, 0.86f, 0.1f, 1f));
            return true;
        }

        static Material Make(Material from, string name, Color c)
        {
            var m = new Material(from) { name = name };
            m.SetTexture("_BaseMap", Texture2D.whiteTexture); m.SetColor("_BaseColor", c);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;
            return m;
        }

        void Tape()
        {
            const int posts = 8; float r = SceneSetup.TapeRadius;
            var v = new List<Vector3>(); var t = new List<int>(); var pv = new List<Vector3>(); var pt = new List<int>();
            var corners = new Vector3[posts];
            for (int i = 0; i < posts; i++)
            {
                float a = i * Mathf.PI * 2f / posts + Incident.Seed % 7 * 0.1f;
                var at = Ground(Center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)) - Center;
                corners[i] = at;
                Box(pv, pt, at + new Vector3(0f, 0.52f, 0f), new Vector3(0.05f, 1.04f, 0.05f), Quaternion.identity);
            }
            for (int i = 0; i < posts; i++)
            {
                var a = corners[i]; var b = corners[(i + 1) % posts];
                var mid = (a + b) * 0.5f; var along = b - a; along.y = 0f; float len = along.magnitude;
                var rot = Quaternion.LookRotation(along.normalized, Vector3.up);
                // a little sag in the middle of each run
                Box(v, t, mid + new Vector3(0f, 0.92f, 0f), new Vector3(0.012f, 0.07f, len), rot);
                Box(v, t, mid + new Vector3(0f, 0.55f, 0f), new Vector3(0.012f, 0.07f, len), rot);
            }
            Piece("Tape", v, t, tapeMat);
            Piece("Posts", pv, pt, postMat);
        }

        int markers;

        /// <summary>The thing itself, lying where it was dropped, a little over its real size so a thumb can find it. The folded card
        /// stands in when there is no model.</summary>
        Transform Clue(Vector3 at, int i)
        {
            var it = Setup.Items[i]; var go = new GameObject("Evidence " + (i + 1)); go.transform.SetParent(transform, false); go.transform.position = at; go.transform.rotation = Quaternion.Euler(0f, Incident.Seed % 360 + i * 47f, 0f);
            Transform Put(string tool, Vector3 off, float yaw, float size) { var t = PropModel.Tool(tool, go.transform, off, Quaternion.Euler(0f, yaw, 0f)); if (t != null) t.localScale = Vector3.one * size; return t; }
            if (it.Name == "shoe print")
            {
                // one clean print, or everybody's
                string mine = Print(Setup.Night[Setup.Culprit, Fact.Shoes]);
                if (it.Tag == ClueTag.Shoes) { if (Put(mine, Vector3.zero, 0f, 1.25f) != null) return go.transform; }
                else { bool any = false; for (int k = 0; k < 6; k++) any |= Put(Print(k % 3), new Vector3(Mathf.Cos(k * 2.4f) * 0.07f * (k + 1), 0.001f * k, Mathf.Sin(k * 2.4f) * 0.07f * (k + 1)), k * 77f, 1.15f) != null; if (any) return go.transform; }
            }
            else if (Put(Tool(it.Name, out float size), Vector3.zero, 0f, size) != null) return go.transform;
            Destroy(go); return Tent(at, i);
        }

        public static string Print(int shoes) => shoes == 0 ? "print-boot" : shoes == 1 ? "print-sneaker" : "print-dress";

        static string Tool(string name, out float size)
        {
            size = 1.3f;
            switch (name)
            {
                case "dropped glove": return "glove";
                case "pried lock": size = 1.9f; return "lock";
                case "empty wallet": size = 1.5f; return "wallet";
                case "dropped cap": return "cap";
                case "dropped phone": size = 1.6f; return "phone";
                case "torn sleeve": return "sleeve";
                case "bumper piece": return "bumper";
                case "broken headlight": return "headlight";
                case "spray can": size = 1.5f; return "spraycan";
                case "torn stencil": return "stencil";
                case "empty box": size = 1f; return "carton";
                case "delivery slip": size = 1.6f; return "slip";
                case "store camera tape": size = 1.5f; return "camtape";
                case "dropped key": size = 2f; return "lockerkey";
                default: return "glove";
            }
        }

        Transform Tent(Vector3 at, int i)
        {
            var go = new GameObject("Evidence " + (i + 1));
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0f, Incident.Seed % 360 + i * 47f, 0f);
            var mesh = new Mesh { name = "Evidence tent" };
            // a folded card: two leaning panels, about 26 cm tall so it reads on a phone from a few meters
            float w = 0.2f, h = 0.26f, d = 0.11f;
            var v = new[] { new Vector3(-w, 0f, -d), new Vector3(w, 0f, -d), new Vector3(w, h, 0f), new Vector3(-w, h, 0f), new Vector3(-w, 0f, d), new Vector3(w, 0f, d) };
            var tri = new[] { 0, 3, 2, 0, 2, 1, 4, 5, 2, 4, 2, 3, 0, 1, 2, 0, 2, 3, 4, 3, 2, 4, 2, 5 };
            mesh.vertices = v; mesh.triangles = tri; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = tentMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        void Piece(string name, List<Vector3> v, List<int> t, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Box(List<Vector3> v, List<int> t, Vector3 c, Vector3 s, Quaternion q)
        {
            int o = v.Count; Vector3 h = s * 0.5f;
            for (int i = 0; i < 8; i++) v.Add(c + q * new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z));
            int[] f = { 0, 2, 3, 1, 4, 5, 7, 6, 0, 1, 5, 4, 2, 6, 7, 3, 0, 4, 6, 2, 1, 3, 7, 5 };
            for (int k = 0; k < 6; k++) { int a = o + f[k * 4], b = o + f[k * 4 + 1], cc = o + f[k * 4 + 2], d = o + f[k * 4 + 3]; t.Add(a); t.Add(b); t.Add(cc); t.Add(a); t.Add(cc); t.Add(d); t.Add(a); t.Add(cc); t.Add(b); t.Add(a); t.Add(d); t.Add(cc); }
        }

        static readonly RaycastHit[] hits = new RaycastHit[12];

        /// <summary>The ground under p: the pad or the street, never a car roof or a person.</summary>
        public static Vector3 Ground(Vector3 p)
        {
            float best = 0f; bool any = false;
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, 6f, p.z), Vector3.down, hits, 10f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c is CharacterController || c.GetComponentInParent<StreetEmpire.Vehicles.CarController>() != null || c.GetComponentInParent<JobCar>() != null || c.GetComponentInParent<NpcBody>() != null) continue;
                if (c.GetComponentInParent<StreetEmpire.City.BuildingMarker>() != null || c.GetComponentInParent<StreetEmpire.City.PropMarker>() != null) continue;
                if (!any || hits[i].point.y > best) { best = hits[i].point.y; any = true; }
            }
            // the lot and yard pads are painted on 3 cm above the slab the ray finds
            return new Vector3(p.x, any ? best + 0.035f : 0f, p.z);
        }
    }
}
