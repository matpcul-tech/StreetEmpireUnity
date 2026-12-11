// Night read on people, without another real light. URP already spends its visible light cap on the street
// lamps and the three nearest storefront spills. This writes the cool rim, the warm lamp-side bounce, and the
// nearest storefront color into globals the character shader samples. One set for the whole scene: the probe
// sits about where a body is at the 3.2 m pull-up, so the person on screen gets the lamp and the sign in front
// of the camera. Someone a block away gets little, because the bounce fades with distance.
using UnityEngine;

namespace StreetEmpire.City
{
    public class CharacterNight : MonoBehaviour
    {
        public DayCycle cycle;
        /// <summary>How far the warm bounce reaches past a lamp head. The real pool is 13 m.</summary>
        public const float LampRange = 14f;
        /// <summary>How far a storefront color reaches. The real spill is 8 to 9 m, so this still tints someone on the sidewalk.</summary>
        public const float NeonRange = 12f;
        /// <summary>Cool edge. rgb is the color, a is the strength at full night.</summary>
        // Strength 0: on the phone (build 06d3dbe) the rim drew a pale outline round every person and washed one of
        // them gray, and the bounce on top of the real lamp burned the orange hoodie to white. People are lit by the
        // real lights alone until these are tuned on a phone.
        public static readonly Color Rim = new(0.42f, 0.60f, 0.98f, 0f);
        public const float LampStrength = 0f, NeonStrength = 0f;
        /// <summary>Meters in front of the camera. The follow camera sits 3.2 m back, so this is about the body.</summary>
        public const float ProbeAhead = 2.2f;

        static readonly int NightId = Shader.PropertyToID("_SE_Night");
        static readonly int RimId = Shader.PropertyToID("_SE_RimColor");
        static readonly int LampPosId = Shader.PropertyToID("_SE_LampPos");
        static readonly int LampColorId = Shader.PropertyToID("_SE_LampColor");
        static readonly int NeonPosId = Shader.PropertyToID("_SE_NeonPos");
        static readonly int NeonColorId = Shader.PropertyToID("_SE_NeonColor");

        LampLights lamps;
        float next;

        void Start()
        {
            if (cycle == null) cycle = FindFirstObjectByType<DayCycle>();
            lamps = FindFirstObjectByType<LampLights>();
            Apply(Force());
        }

        void LateUpdate()
        {
            if (Time.unscaledTime < next && cycle != null) return;
            next = Time.unscaledTime + 0.2f;
            Apply(Force());
        }

        void OnDisable()
        {
            Shader.SetGlobalFloat(NightId, 0f);
            Shader.SetGlobalColor(LampColorId, Color.clear);
            Shader.SetGlobalColor(NeonColorId, Color.clear);
        }

        /// <summary>The point the bounce is measured from: a step in front of the camera, at body height.</summary>
        public static Vector3 Probe(Camera cam)
        {
            if (cam == null) return Vector3.zero;
            var f = cam.transform.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            return cam.transform.position + f.normalized * ProbeAhead;
        }

        struct Bounce
        {
            public float night;
            public Vector4 lampPos, neonPos;
            public Color lamp, neon;
        }

        Bounce Force()
        {
            float night = cycle != null ? Mathf.Clamp01(cycle.Night) : 0f;
            var cam = Camera.main;
            var at = Probe(cam);
            var b = new Bounce { night = night };
            if (night <= 0.001f) return b;
            float lampFull = lamps != null ? lamps.intensity : 52f;
            var lamp = Nearest(lamps != null ? lamps.lights : null, at, lampFull, out float lampLevel);
            if (lamp != null)
            {
                b.lampPos = new Vector4(lamp.transform.position.x, lamp.transform.position.y, lamp.transform.position.z, 1f / LampRange);
                b.lamp = lamp.color * (LampStrength * lampLevel);
            }
            var neon = Nearest(cycle != null ? cycle.nightLights : null, at, DayCycle.StorefrontIntensity, out float neonLevel);
            if (neon != null)
            {
                b.neonPos = new Vector4(neon.transform.position.x, neon.transform.position.y, neon.transform.position.z, 1f / NeonRange);
                b.neon = neon.color * (NeonStrength * neonLevel);
            }
            return b;
        }

        /// <summary>Nearest enabled light. level is its clock (current intensity over the full-on value).</summary>
        static Light Nearest(Light[] lights, Vector3 at, float full, out float level)
        {
            level = 0f;
            if (lights == null) return null;
            Light best = null;
            float bd = 1e12f;
            foreach (var l in lights)
            {
                if (l == null || !l.enabled || l.intensity <= 0.02f) continue;
                float d = (l.transform.position - at).sqrMagnitude;
                if (d < bd) { bd = d; best = l; }
            }
            if (best == null) return null;
            level = Mathf.Clamp01(best.intensity / Mathf.Max(full, 0.02f));
            return best;
        }

        static void Apply(Bounce b)
        {
            Shader.SetGlobalFloat(NightId, b.night);
            Shader.SetGlobalColor(RimId, Rim);
            Shader.SetGlobalVector(LampPosId, b.lampPos);
            Shader.SetGlobalColor(LampColorId, b.lamp);
            Shader.SetGlobalVector(NeonPosId, b.neonPos);
            Shader.SetGlobalColor(NeonColorId, b.neon);
        }
    }
}
