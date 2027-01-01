// Lights and damage for every car that drives (the player's, the cruisers, any parked vehicle that was taken).
// Lights: two headlamp glows and a beam at night while the engine runs (someone drives it), two tail glows that
// brighten under braking. Damage: the car's hp already falls when it hits a wall; under 75% the body scuffs and
// the hood smokes, under 40% the smoke is dark, at zero it burns, the body chars and the engine is dead (CarController.Wrecked).
// Everything is made at run time from CombatFx's soft sprite, so no new assets ship.
using StreetEmpire.City;
using StreetEmpire.Game;
using UnityEngine;

namespace StreetEmpire.Vehicles
{
    [RequireComponent(typeof(CarController))]
    public class CarFx : MonoBehaviour
    {
        public bool HeadlightsOn { get; private set; }
        public bool Smoking => smoke != null && smoke.emission.enabled;

        CarController car; BoxCollider box; DayCycle day;
        GameObject[] heads, tails; GameObject pool; Light beam; ParticleSystem smoke, fire, dust; bool charred, tinted;
        static Material headMat, tailMat, brakeMat, poolMat; static Mesh quad;

        void Start()
        {
            car = GetComponent<CarController>(); box = GetComponent<BoxCollider>();
            day = Object.FindFirstObjectByType<DayCycle>();
        }

        // lamps sit on the ends of the body box, a little in from its sides
        bool Build()
        {
            if (!Shared()) return false;
            Vector3 c = box.center, s = box.size; float bottom = c.y - s.y * 0.5f, y = bottom + Mathf.Clamp(s.y * 0.42f, 0.55f, 0.95f), x = s.x * 0.33f;
            float front = c.z + s.z * 0.5f + 0.03f, back = c.z - s.z * 0.5f - 0.03f;
            if (car != null && car.bike)
            {
                // a motorcycle: one headlamp in the fairing and one small tail lamp under the seat, not a car's pair set
                // out at the corners of the box (on a bike those hung in the air ahead of the wheel and either side of
                // the tail). They ride on the drawn model so they lean with it.
                var on = transform.Find("Model") ?? transform;
                // on the lamp itself: the spot read from each bike's mesh (CarLampSpots), the box rule for any other bike
                if (CarLampSpots.TryGetBike(car.stats != null ? car.stats.id : null, out var bs))
                {
                    heads = new[] { Lamp(on, "Headlamp", new Vector3(c.x, bs.headY, bs.headZ + 0.03f), 0.3f, headMat, false) };
                    tails = new[] { Lamp(on, "Tail lamp", new Vector3(c.x, bs.tailY, bs.tailZ - 0.03f), 0.2f, tailMat, true) };
                }
                else
                {
                    heads = new[] { Lamp(on, "Headlamp", new Vector3(c.x, bottom + s.y * 0.66f, front - s.z * 0.17f), 0.3f, headMat, false) };
                    tails = new[] { Lamp(on, "Tail lamp", new Vector3(c.x, bottom + s.y * 0.62f, back + s.z * 0.07f), 0.2f, tailMat, true) };
                }
            }
            else
            {
                // on the headlamps of the car's own mesh when it is in the table; the old rule (a third of the box width in
                // from each side on the front plane, which left the glows in the air ahead of a rounded nose) otherwise
                if (CarLampSpots.TryGetCar(car != null && car.stats != null ? car.stats.id : null, out var cs) || CarLampSpots.TryGetCar(CarLampSpots.KindOf(transform), out cs))
                {
                    float hs = CarLampSpots.HeadSize(s.z), ts = CarLampSpots.TailSize(s.z);
                    heads = new[] { Lamp(transform, "Headlamp L", new Vector3(c.x - cs.x, cs.headY, cs.headZ + 0.04f), hs, headMat, false), Lamp(transform, "Headlamp R", new Vector3(c.x + cs.x, cs.headY, cs.headZ + 0.04f), hs, headMat, false) };
                    tails = new[] { Lamp(transform, "Tail lamp L", new Vector3(c.x - cs.tailX, cs.tailY, cs.tailZ - 0.055f), ts, tailMat, true), Lamp(transform, "Tail lamp R", new Vector3(c.x + cs.tailX, cs.tailY, cs.tailZ - 0.055f), ts, tailMat, true) };
                    y = cs.headY; front = cs.headZ + 0.04f;
                }
                else
                {
                    heads = new[] { Lamp(transform, "Headlamp L", new Vector3(c.x - x, y, front), 0.34f, headMat, false), Lamp(transform, "Headlamp R", new Vector3(c.x + x, y, front), 0.34f, headMat, false) };
                    tails = new[] { Lamp(transform, "Tail lamp L", new Vector3(c.x - x, y + 0.08f, back), 0.28f, tailMat, true), Lamp(transform, "Tail lamp R", new Vector3(c.x + x, y + 0.08f, back), 0.28f, tailMat, true) };
                }
            }
            pool = Pool(transform, c, s);
            var b = new GameObject("Headlight beam"); b.transform.SetParent(transform, false);
            b.transform.localPosition = new Vector3(c.x, y + 0.1f, front); b.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
            beam = b.AddComponent<Light>(); beam.type = LightType.Spot; beam.range = 26f; beam.spotAngle = 72f; beam.innerSpotAngle = 38f;
            beam.color = new Color(1f, 0.95f, 0.82f); beam.intensity = 9f; beam.shadows = LightShadows.None; beam.enabled = false;
            return true;
        }

        /// <summary>The lamp materials and quad every car shares; false until CombatFx is up.</summary>
        static bool Shared()
        {
            if (headMat != null) return true;
            var fx = CombatFx.Instance; if (fx == null || fx.particleMat == null) return false;
            headMat = Glow(fx.particleMat, new Color(1f, 0.95f, 0.8f, 0.95f) * 1.6f);
            tailMat = Glow(fx.particleMat, new Color(1f, 0.08f, 0.05f, 0.55f));
            brakeMat = Glow(fx.particleMat, new Color(1f, 0.1f, 0.06f, 1f) * 2.2f);
            poolMat = Glow(fx.particleMat, new Color(1f, 0.93f, 0.75f, 0.26f)); poolMat.name = "Car beam"; poolMat.SetTexture("_BaseMap", Beam());
            quad = Quad();
            return true;
        }

        /// <summary>A soft patch of light lying on the road ahead of the car: the headlights of every car that has
        /// no real beam (a real light per car is too dear on a phone).</summary>
        public const float PoolLength = 9.5f;
        static GameObject Pool(Transform parent, Vector3 c, Vector3 s)
        {
            // from the bumper out: it was a round disc lying 3.3 m ahead of the nose, a circle on the road in front of
            // every car (phone, build 0bcd467). Now two beams that leave the lamps, widen, run together and fade.
            var go = Lamp(parent, "Headlight pool", new Vector3(c.x, c.y - s.y * 0.5f + 0.06f, c.z + s.z * 0.5f + PoolLength * 0.5f - 0.1f), 1f, poolMat, false);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); go.transform.localScale = new Vector3(s.x * 2.7f, PoolLength, 1f);
            return go;
        }

        /// <summary>Head and tail glows and a road pool for a car with no CarController (traffic, job cars), under
        /// one object that CarLamps switches with the night. Null until CombatFx is up.</summary>
        public static GameObject StreetLamps(Transform car, BoxCollider box)
        {
            if (car == null || box == null || !Shared()) return null;
            var root = new GameObject("Lamps"); root.transform.SetParent(car, false);
            Vector3 c = box.center, s = box.size; float bottom = c.y - s.y * 0.5f, y = bottom + Mathf.Clamp(s.y * 0.42f, 0.55f, 0.95f), x = s.x * 0.33f;
            float front = c.z + s.z * 0.5f + 0.03f, back = c.z - s.z * 0.5f - 0.03f;
            if (CarLampSpots.TryGetCar(CarLampSpots.KindOf(car), out var cs))
            {
                // on the headlamps of the body it wears (see Build)
                float hs = CarLampSpots.HeadSize(s.z), ts = CarLampSpots.TailSize(s.z);
                Lamp(root.transform, "Headlamp L", new Vector3(c.x - cs.x, cs.headY, cs.headZ + 0.04f), hs, headMat, false).SetActive(true);
                Lamp(root.transform, "Headlamp R", new Vector3(c.x + cs.x, cs.headY, cs.headZ + 0.04f), hs, headMat, false).SetActive(true);
                Lamp(root.transform, "Tail lamp L", new Vector3(c.x - cs.tailX, cs.tailY, cs.tailZ - 0.04f), ts, tailMat, true).SetActive(true);
                Lamp(root.transform, "Tail lamp R", new Vector3(c.x + cs.tailX, cs.tailY, cs.tailZ - 0.04f), ts, tailMat, true).SetActive(true);
            }
            else
            {
                Lamp(root.transform, "Headlamp L", new Vector3(c.x - x, y, front), 0.34f, headMat, false).SetActive(true);
                Lamp(root.transform, "Headlamp R", new Vector3(c.x + x, y, front), 0.34f, headMat, false).SetActive(true);
                Lamp(root.transform, "Tail lamp L", new Vector3(c.x - x, y + 0.08f, back), 0.28f, tailMat, true).SetActive(true);
                Lamp(root.transform, "Tail lamp R", new Vector3(c.x + x, y + 0.08f, back), 0.28f, tailMat, true).SetActive(true);
            }
            Pool(root.transform, c, s).SetActive(true);
            return root;
        }

        static Material Glow(Material from, Color c)
        {
            var m = new Material(from) { name = "Car lamp" }; m.SetColor("_BaseColor", c);
            // the particle material carries the dust speckle; a lamp is one soft round glow
            // one face only: seen from behind and above, a two-sided headlamp disc stood up past the hood like a light
            // floating ahead of the car (phone, build b53e885)
            m.SetTexture("_BaseMap", Soft()); m.SetFloat("_Cull", 2f); return m;
        }

        static Texture2D soft;
        /// <summary>A soft round falloff, white in the middle to clear at the rim.</summary>
        static Texture2D Soft()
        {
            if (soft != null) return soft;
            const int n = 64; soft = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Car lamp glow", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    // a hot middle and a short skirt: the lamp, not a ball of light round it
                    px[y * n + x] = new Color(1f, 1f, 1f, a * a * a * (0.35f + 0.65f * a));
                }
            soft.SetPixels32(px); soft.Apply(true, true); return soft;
        }

        static Texture2D beamTex;
        /// <summary>Headlight throw seen from above: v = 1 at the bumper, v = 0 at the far end. Two lobes that start
        /// at the lamps, widen and merge, brightest just off the nose, gone at the far end and both sides.</summary>
        static Texture2D Beam()
        {
            if (beamTex != null) return beamTex;
            const int n = 64; beamTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Car beam", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, t = 1f - (y + 0.5f) / n;
                    float mid = Mathf.Lerp(0.27f, 0.4f, t), wide = Mathf.Lerp(0.07f, 0.4f, t);
                    float l = (u + mid) / wide, r = (u - mid) / wide, across = Mathf.Clamp01(Mathf.Exp(-0.5f * l * l) + Mathf.Exp(-0.5f * r * r));
                    float along = Mathf.SmoothStep(0f, 1f, t / 0.05f) * Mathf.Pow(1f - t, 1.7f), side = Mathf.SmoothStep(0f, 1f, (1f - Mathf.Abs(u)) / 0.3f);
                    px[y * n + x] = new Color(1f, 1f, 1f, across * along * side);
                }
            beamTex.SetPixels32(px); beamTex.Apply(true, true); return beamTex;
        }

        static Mesh Quad()
        {
            var m = new Mesh { name = "Car lamp quad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            // the face toward +Z is the front and the lamp materials draw fronts only: a headlamp shows from ahead of the
            // car, a tail lamp (turned round) from behind, the road pool (laid flat) from above
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.RecalculateBounds(); return m;
        }

        static readonly System.Collections.Generic.Dictionary<Mesh, Vector3[]> bodies = new();

        /// <summary>How far the body itself reaches, front or back, at a lamp's place across and up the car. The ends of
        /// the box are the tip of the bumper and the width of the mirrors: a lamp set there hung in the air ahead of a
        /// corner that curves away under it (phone, build 4d5af48: "the lights are back to the weird circles"). Read
        /// off the drawn mesh once per model; the box end if the mesh cannot be read.</summary>
        public static float Reach(Transform car, float x, float y, bool front, float boxEnd)
        {
            var model = car != null ? car.Find("Model") : null; var mf = model != null ? model.GetComponent<MeshFilter>() : null;
            var mesh = mf != null ? mf.sharedMesh : null; if (mesh == null || !mesh.isReadable) return boxEnd;
            if (!bodies.TryGetValue(mesh, out var v)) { v = mesh.vertices; bodies[mesh] = v; }
            Vector3 off = model.localPosition; float best = front ? float.MinValue : float.MaxValue; bool any = false;
            for (int i = 0; i < v.Length; i++)
            {
                float vx = v[i].x + off.x, vy = v[i].y + off.y, vz = v[i].z + off.z;
                if (Mathf.Abs(vx - x) > 0.2f || Mathf.Abs(vy - y) > 0.18f) continue;
                if (front ? vz > best : vz < best) { best = vz; any = true; }
            }
            // a hair proud of the surface; never farther out than the box
            if (!any) return boxEnd;
            return front ? Mathf.Min(boxEnd, best + 0.025f) : Mathf.Max(boxEnd, best - 0.025f);
        }

        static GameObject Lamp(Transform parent, string name, Vector3 at, float size, Material mat, bool rear)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0f, rear ? 180f : 0f, 0f); go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.SetActive(false); return go;
        }

        void Update()
        {
            if (car == null) return;
            if (heads == null && !Build()) return;
            bool engine = (car.hasDriver || car.aiDriven) && !car.Wrecked;
            bool dark = day != null && day.Night > 0.3f;
            HeadlightsOn = engine && dark;
            foreach (var h in heads) if (h.activeSelf != HeadlightsOn) h.SetActive(HeadlightsOn);
            // one real beam, for the car the player drives: lights are dear on a phone
            bool beamOn = HeadlightsOn && car.hasDriver; if (beam.enabled != beamOn) beam.enabled = beamOn;
            bool poolOn = HeadlightsOn && !beamOn; if (pool != null && pool.activeSelf != poolOn) pool.SetActive(poolOn);
            bool tailOn = engine && (dark || car.Braking);
            foreach (var t in tails)
            {
                if (t.activeSelf != tailOn) t.SetActive(tailOn);
                if (tailOn) t.GetComponent<MeshRenderer>().sharedMaterial = car.Braking ? brakeMat : tailMat;
            }
            Damage();
            ReverseDust();
        }

        /// <summary>Dust under the rear wheels when backing up on dirt, grass or a lot. The old puff sat at
        /// the hood, so a reversing tow truck threw dust off the nose.</summary>
        void ReverseDust()
        {
            bool backing = car.Speed < -0.6f && LooseGround();
            if (!backing)
            {
                if (dust != null && dust.emission.enabled) { var off = dust.emission; off.enabled = false; }
                return;
            }
            Vector3 c = box.center, s = box.size;
            float rear = c.z - s.z * 0.42f;
            var at = new Vector3(c.x, 0.06f, rear);
            if (dust == null) dust = Puffs("Reverse dust", at, 0.7f, 0.55f, 0.7f);
            dust.transform.localPosition = at;
            var e = dust.emission; e.enabled = true; e.rateOverTime = 18f;
            var main = dust.main; main.startColor = new Color(0.55f, 0.46f, 0.32f, 0.55f);
        }

        bool LooseGround()
        {
            var p = transform.position;
            if (!Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)) return false;
            // yards and lots have no collider of their own: the block's sidewalk slab is the floor there,
            // and the outer ground is the dry grass past the district. The asphalt box is the street.
            string n = hit.collider != null ? hit.collider.name : "";
            if (n == "Ground") return false;
            if (n.IndexOf("Sidewalk", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Yard", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Dirt", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Lot", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Outer", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        void Damage()
        {
            float f = car.stats != null && car.stats.hp > 0f ? car.hp / car.stats.hp : 1f;
            if (f >= 0.75f)
            {
                if (smoke != null && smoke.emission.enabled) { var e0 = smoke.emission; e0.enabled = false; }
                if (tinted) { ClearTint(); tinted = false; }
                return;
            }
            Tint(f);
            Vector3 c = box.center, s = box.size; var hood = new Vector3(c.x, c.y + s.y * 0.1f, c.z + s.z * 0.32f);
            if (smoke == null) smoke = Puffs("Engine smoke", hood, 1.6f, 0.9f, 1.4f);
            var e = smoke.emission; e.enabled = true; e.rateOverTime = f <= 0f ? 16f : f < 0.4f ? 11f : 5f;
            var main = smoke.main; float g = f <= 0f ? 0.05f : f < 0.4f ? 0.16f : 0.55f; main.startColor = new Color(g, g, g, f < 0.4f ? 0.75f : 0.45f);
            if (f > 0f || charred) return;
            charred = true;
            fire = Puffs("Engine fire", hood, 0.55f, 0.5f, 1.8f);
            var fm = fire.main; fm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.08f, 0.9f), new Color(1f, 0.8f, 0.2f, 0.9f));
            var fe = fire.emission; fe.enabled = true; fe.rateOverTime = 14f;
        }

        void Tint(float f)
        {
            tinted = true;
            var color = f <= 0f ? new Color(0.22f, 0.2f, 0.19f) : f < 0.4f ? new Color(0.45f, 0.42f, 0.38f) : new Color(0.72f, 0.7f, 0.66f);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            Paint(block);
        }

        void ClearTint() => Paint(null);

        void Paint(MaterialPropertyBlock block)
        {
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
                if (r.GetComponent<ParticleSystem>() == null && !r.name.Contains("lamp") && !r.name.Contains("pool"))
                    r.SetPropertyBlock(block);
        }

        ParticleSystem Puffs(string name, Vector3 at, float life, float size, float rise)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = life; main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(rise * 0.6f, rise); main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 60; main.loop = true; main.playOnAwake = false;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 14f; shape.radius = 0.25f; shape.rotation = new Vector3(-90f, 0f, 0f);
            var grow = ps.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.8f));
            var fade = ps.colorOverLifetime; fade.enabled = true; var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gr;
            var pr = go.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = CombatFx.Instance.particleMat; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play(); return ps;
        }
    }
}
