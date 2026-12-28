// Ground shades: a soft dark patch on the road under every car and person near the camera. The sun's shadow map
// only reaches so far and is gone at night, and screen space occlusion is too faint under the night ambient, so
// cars and people looked set on top of the street (phone, builds de79b58 to 001608c). A patch per body is what
// holds them down. A small pool of quads is moved each frame to whoever is nearest; nothing ships as an asset
// (the soft textures are made here, the material is a copy of CombatFx's alpha blended particle material).
using System.Collections.Generic;
using StreetEmpire.Game;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.City
{
    [DefaultExecutionOrder(900)]
    public class GroundShades : MonoBehaviour
    {
        public static GroundShades Instance { get; private set; }
        public static bool On = true;
        /// <summary>Bodies farther than this from the camera get no patch.</summary>
        public const float Range = 60f;
        public const int Max = 56;
        /// <summary>v76z31: up from 0.62 and 0.5. Rendered at night beside a parked car, the old patches darkened the ground beside his feet
        /// by 6% and beside a car by 8%: on the phone (937eb19) there was no shade to be seen under him or the sedan at all.
        /// Lift: v76z31, up from 0.035. The lot pads have no collider of their own: a body on a lot finds the sidewalk under it at 0.22,
        /// and 0.22 + 0.035 put the patch at 0.255, the very height the lot concrete is drawn at (PropBuilder.LotTop), so the two
        /// fought for the same pixels and the stall lines (0.261) covered it. 0.052 clears the stall lines too.</summary>
        public const float CarShade = 0.78f, PersonShade = 0.8f, Lift = 0.052f;
        /// <summary>How far a car's patch reaches past its body, across and along (m). v76z31: 1.0 and 0.8, up from 0.5 and 0.45,
        /// so the dark shows round the car and is not all hidden under it.</summary>
        public const float CarMarginX = 1.0f, CarMarginZ = 0.8f;
        /// <summary>A person's patch across (m), at least, and the share of its radius held at full strength before the soft edge.</summary>
        public const float PersonMin = 1.05f, PersonCore = 0.45f;
        /// <summary>How much of a patch is left in full daylight. By day the sun already throws a real shadow to one side,
        /// and a full dark patch straight under the body as well read as a second, wrong shadow (phone, Nov 28: "why is
        /// the shadow not corrected during the day"). A car keeps the dark under its floor; a person keeps a trace at the feet.</summary>
        // v76z31: the night strength went up, so these came down to keep the daytime patch where it was (0.28 and 0.09).
        public const float CarByDay = 0.36f, PersonByDay = 0.11f;
        /// <summary>The share of full strength the patches are drawn at now, cars and people.</summary>
        public float CarStrength { get; private set; } = 1f;
        public float PersonStrength { get; private set; } = 1f;
        DayCycle day; static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        /// <summary>How many patches are out this frame, and how many of them lie under cars.</summary>
        public int Drawn { get; private set; }
        public int UnderCars { get; private set; }

        struct Body { public Transform t; public Collider c; public bool car; public Vector3 center, size; }
        readonly List<Body> bodies = new();
        readonly List<Transform> pool = new(); readonly List<MeshRenderer> poolR = new();
        readonly HashSet<Transform> seen = new();
        static readonly Collider[] found = new Collider[2048];
        // the player's own patch is not left to the sweep: the sweep sees every collider within 60 m (trees, fences, props, windows),
        // fills its 768 slots in an order that changes as the camera moves, and a person who fell outside them lost his patch for half a
        // second at a time (phone, Dec 15: the shadow blinks while he runs)
        Body self; bool haveSelf; float selfY; float selfYUntil;
        static readonly RaycastHit[] hits = new RaycastHit[8];
        Material carMat, personMat; Mesh quad; float next; Camera cam; Vector3 lastEye;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; if (carMat) Destroy(carMat); if (personMat) Destroy(personMat); }

        bool Ready()
        {
            if (carMat != null) return true;
            var fx = CombatFx.Instance; if (fx == null || fx.particleMat == null) return false;
            carMat = Shade(fx.particleMat, Soft(true), CarShade); personMat = Shade(fx.particleMat, Soft(false), PersonShade);
            quad = new Mesh { name = "Ground shade" };
            quad.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 }; quad.RecalculateNormals(); quad.RecalculateBounds();
            return true;
        }

        static Material Shade(Material from, Texture2D tex, float alpha)
        {
            var m = new Material(from) { name = "Ground shade" };
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(0f, 0f, 0f, alpha));
            m.SetFloat("_Cull", 0f); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 20;   // under glows and dust
            return m;
        }

        /// <summary>White with a soft edge: a rounded box for a car's footprint, a round blob for a person.</summary>
        static Texture2D Soft(bool box)
        {
            const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = box ? "Car shade" : "Person shade", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / n * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / n * 2f - 1f), a;
                    if (box)
                    {
                        // distance in from the edge of a box with rounded corners. v76z31: full strength out to 70% of the half width,
                        // then a quarter to fade (was 55% and 40%): the old fade began under the car body, so beside the doors the night
                        // ground was only 15% darker
                        float qx = Mathf.Max(dx - 0.7f, 0f), qy = Mathf.Max(dy - 0.7f, 0f);
                        a = Mathf.Clamp01((0.3f - Mathf.Sqrt(qx * qx + qy * qy)) / 0.25f);
                    }
                    else a = Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) / (1f - PersonCore));   // full in the middle, soft at the rim
                    px[y * n + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
            t.SetPixels32(px); t.Apply(true, true); return t;
        }

        void Gather(Vector3 eye)
        {
            bodies.Clear(); seen.Clear();
            int n = Physics.OverlapSphereNonAlloc(eye, Range, found, ~0, QueryTriggerInteraction.Ignore);
            var near = new List<(float d, Body b)>();
            for (int i = 0; i < n; i++)
            {
                var c = found[i]; if (c == null) continue;
                if (c is CharacterController cc)
                {
                    var down = c.GetComponent<NpcBody>();
                    if (down != null && down.IsDown) continue;
                    if (seen.Add(c.transform)) near.Add(((c.transform.position - eye).sqrMagnitude, new Body { t = c.transform, c = c, car = false, center = cc.center, size = new Vector3(cc.radius, cc.height, cc.radius) }));
                    continue;
                }
                if (c is not BoxCollider b) continue;
                var t = c.transform;
                bool car = t.GetComponent<CarController>() != null || t.GetComponent<JobCar>() != null;
                if (car && !Seen(t)) continue;   // a car that is not drawn leaves no dark block on the road
                if (!car) { var mk = t.GetComponent<PropMarker>(); car = mk != null && mk.kind == "parked car"; }
                if (car && seen.Add(t)) near.Add(((t.position - eye).sqrMagnitude, new Body { t = t, c = c, car = true, center = b.center, size = b.size }));
            }
            // the nearest Max bodies, not the first Max the physics query happened to list
            near.Sort((x, z) => x.d.CompareTo(z.d));
            for (int i = 0; i < near.Count && bodies.Count < Max; i++) bodies.Add(near[i].b);
        }

        static bool Seen(Transform car)
        {
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>()) if (r.enabled) return true;
            return false;
        }

        /// <summary>A car's patch comes in over the last stretch of the range instead of all at once.</summary>
        public const float FadeFrom = 42f;
        MaterialPropertyBlock faint;
        void Fade(MeshRenderer r, float distance)
        {
            float k = 1f - Mathf.Clamp01((distance - FadeFrom) / (Range - 4f - FadeFrom));
            if (k >= 1f) { if (r.HasPropertyBlock()) r.SetPropertyBlock(null); return; }
            faint ??= new MaterialPropertyBlock(); faint.SetColor(BaseColor, new Color(0f, 0f, 0f, CarShade * CarStrength * k)); r.SetPropertyBlock(faint);
        }

        /// <summary>The player's body, found every frame: his patch never depends on the sweep.</summary>
        bool Self()
        {
            var gs = GameSession.Instance; var p = gs != null ? gs.player : null;
            if (p == null) { haveSelf = false; return false; }
            var cc = p.GetComponent<CharacterController>();
            if (cc == null || !cc.enabled || !p.gameObject.activeInHierarchy) { haveSelf = false; return false; }
            self = new Body { t = p.transform, c = cc, car = false, center = cc.center, size = new Vector3(cc.radius, cc.height, cc.radius) };
            return haveSelf = true;
        }

        /// <summary>The ground under a body: the first thing below its middle that is not the body itself.</summary>
        static bool Ground(Body b, Vector3 from, out float y)
        {
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, 5f, ~0, QueryTriggerInteraction.Ignore);
            y = 0f; float best = float.MaxValue; bool any = false;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i]; if (h.collider == null || h.collider.transform.IsChildOf(b.t)) continue;
                if (h.collider is CharacterController || h.collider.GetComponent<CarController>() != null) continue;   // not onto a rider's bike or a man below
                if (h.distance < best) { best = h.distance; y = h.point.y; any = true; }
            }
            return any;
        }

        void Update()
        {
            if (!On || !Ready()) { Hide(0); Drawn = UnderCars = 0; return; }
            if (day == null) day = FindFirstObjectByType<DayCycle>();
            float night = day != null ? day.Night : 1f;
            CarStrength = Mathf.Lerp(CarByDay, 1f, night); PersonStrength = Mathf.Lerp(PersonByDay, 1f, night);
            carMat.SetColor(BaseColor, new Color(0f, 0f, 0f, CarShade * CarStrength)); personMat.SetColor(BaseColor, new Color(0f, 0f, 0f, PersonShade * PersonStrength));
            if (cam == null) cam = Camera.main;
            if (cam == null) { Hide(0); return; }
            // look again twice a second, and at once when the camera has jumped (a cut, a respawn, a ride across town)
            Vector3 eye = cam.transform.position;
            if (Time.unscaledTime >= next || (eye - lastEye).sqrMagnitude > 64f) { next = Time.unscaledTime + 0.5f; lastEye = eye; Gather(eye); }
            int used = 0, cars = 0;
            bool hasSelf = Self();
            for (int bi = hasSelf ? -1 : 0; bi < bodies.Count; bi++)
            {
                var b = bi < 0 ? self : bodies[bi];
                if (bi >= 0 && hasSelf && b.t == self.t) continue;
                if (b.t == null || b.c == null || !b.c.enabled || !b.t.gameObject.activeInHierarchy) continue;
                Vector3 mid = b.t.TransformPoint(b.center);
                float y;
                if (!Ground(b, mid, out y))
                {
                    // one missed ray must not drop his patch: keep the last ground for a moment (a step, a kerb, a jump)
                    if (bi >= 0 || Time.unscaledTime > selfYUntil) continue;
                    y = selfY;
                }
                else if (bi < 0) { selfY = y; selfYUntil = Time.unscaledTime + 0.4f; }
                var q = Take(used++);
                if (b.car)
                {
                    // a touch wider and longer than the body, fading as the car leaves the ground (a jump, a roll)
                    float up = Mathf.Max(0f, mid.y - b.size.y * 0.5f - y);
                    q.SetPositionAndRotation(new Vector3(mid.x, y + Lift, mid.z), Quaternion.Euler(0f, b.t.eulerAngles.y, 0f));
                    float grow = 1f + Mathf.Clamp01(up / 2f) * 0.5f;
                    q.localScale = new Vector3((b.size.x + CarMarginX) * grow, 1f, (b.size.z + CarMarginZ) * grow);
                    poolR[used - 1].sharedMaterial = carMat; Fade(poolR[used - 1], Vector3.Distance(eye, mid)); cars++;
                }
                else
                {
                    q.SetPositionAndRotation(new Vector3(mid.x, y + Lift, mid.z), Quaternion.identity);
                    float w = Mathf.Max(PersonMin, b.size.x * 3.4f);
                    q.localScale = new Vector3(w, 1f, w);
                    poolR[used - 1].sharedMaterial = personMat; Fade(poolR[used - 1], 0f);
                }
            }
            Hide(used); Drawn = used; UnderCars = cars;
        }

        Transform Take(int i)
        {
            while (pool.Count <= i)
            {
                var go = new GameObject("Shade"); go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = go.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                pool.Add(go.transform); poolR.Add(r);
            }
            if (!pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(true);
            return pool[i];
        }

        void Hide(int from) { for (int i = from; i < pool.Count; i++) if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false); }
    }
}
