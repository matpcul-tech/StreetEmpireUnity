// Roof lights for the EMS rig: two lenses on the ends of its light bar that flash red and white in turn, with a light that throws the
// color on the street at night. On while the medic drives to a call or to the clinic; JobCar traffic near a rig
// with its lights on pulls to the curb (JobCar.Lights).
using UnityEngine;

namespace StreetEmpire.Vehicles
{
    public class EmergencyLights : MonoBehaviour
    {
        public const float Flash = 0.22f;
        // the red ends of the bar on the cab roof, in the ambulance model's own metres (tools/cars/clean_cars.py builds the bar;
        // each lens is 1 cm bigger than the painted one it covers)
        public static readonly Vector3 LensAt = new(0.445f, 2.265f, 1.35f), LensSize = new(0.53f, 0.17f, 0.30f);
        public bool on;
        Renderer left, right;
        Material red, white, dark;
        Light glow;
        float t;

        public static EmergencyLights Fit(GameObject car)
        {
            var lights = car.GetComponent<EmergencyLights>();
            if (lights != null) return lights;
            lights = car.AddComponent<EmergencyLights>();
            lights.Build();
            return lights;
        }

        void Build()
        {
            // the model is scaled and set down inside the rig, so the bar is read through it (it used to be guessed from the
            // collider's top, which is the box behind the cab: the lights hung in the air, phone build 866a10e)
            var model = transform.Find("Model");
            float k = model != null ? model.localScale.z : 1f;
            Vector3 at = model != null ? model.localPosition : Vector3.zero;
            // a copy of the rig's own paint, so the shader is one the build already carries
            var src = GetComponentInChildren<Renderer>();
            Material Make(Color col, bool lit)
            {
                var m = src != null && src.sharedMaterial != null ? new Material(src.sharedMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                if (lit)
                {
                    m.EnableKeyword("_EMISSION");
                    if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", null);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", col * 4f);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                else m.DisableKeyword("_EMISSION");
                return m;
            }
            red = Make(new Color(1f, 0.08f, 0.05f), true);
            white = Make(new Color(1f, 0.97f, 0.9f), true);
            dark = Make(new Color(0.25f, 0.05f, 0.05f), false);
            Renderer Block(string name, float x)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = name;
                Destroy(b.GetComponent<Collider>());
                b.transform.SetParent(transform, false);
                b.transform.localPosition = at + new Vector3(x, LensAt.y, LensAt.z) * k;
                b.transform.localScale = LensSize * k;
                var r = b.GetComponent<Renderer>();
                r.sharedMaterial = dark;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return r;
            }
            left = Block("Light L", -LensAt.x);
            right = Block("Light R", LensAt.x);
            var g = new GameObject("Glow");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = at + new Vector3(0f, LensAt.y + 0.4f, LensAt.z) * k;
            glow = g.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 14f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
        }

        void Update()
        {
            if (left == null || right == null) return;
            if (!on)
            {
                left.sharedMaterial = dark; right.sharedMaterial = dark;
                if (glow != null) glow.intensity = 0f;
                return;
            }
            t += Time.deltaTime;
            bool a = ((int)(t / Flash) & 1) == 0;
            left.sharedMaterial = a ? red : white;
            right.sharedMaterial = a ? white : red;
            if (glow != null) { glow.color = a ? new Color(1f, 0.1f, 0.08f) : new Color(1f, 0.95f, 0.9f); glow.intensity = 3f; }
        }
    }
}
