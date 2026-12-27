// Roof lights for the EMS rig: two blocks on the roof that flash red and white in turn, with a light that throws the
// color on the street at night. On while the medic drives to a call or to the clinic; JobCar traffic near a rig
// with its lights on pulls to the curb (JobCar.Lights).
using UnityEngine;

namespace StreetEmpire.Vehicles
{
    public class EmergencyLights : MonoBehaviour
    {
        public const float Flash = 0.22f;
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
            var box = GetComponent<BoxCollider>();
            Vector3 size = box != null ? box.size : new Vector3(2.2f, 2.6f, 6f);
            Vector3 c = box != null ? box.center : new Vector3(0f, 1.3f, 0f);
            // sit on the visual roof, behind the cab. The old 36 percent forward pose hung the
            // blocks over the windshield, ahead of the ambulance box roof.
            float top = RoofY() + 0.05f;
            float front = c.z - size.z * 0.08f;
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
                b.transform.localPosition = new Vector3(x, top, front);
                b.transform.localScale = new Vector3(0.5f, 0.14f, 0.22f);
                var r = b.GetComponent<Renderer>();
                r.sharedMaterial = dark;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return r;
            }
            left = Block("Light L", -size.x * 0.28f);
            right = Block("Light R", size.x * 0.28f);
            var g = new GameObject("Glow");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0f, top + 0.3f, front);
            glow = g.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = 14f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
        }

        float RoofY()
        {
            float roof = float.NegativeInfinity;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r.name == "Light L" || r.name == "Light R") continue;
                var b = r.bounds;
                float y = transform.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)).y;
                if (y > roof) roof = y;
            }
            if (float.IsNegativeInfinity(roof))
            {
                var box = GetComponent<BoxCollider>();
                roof = box != null ? box.center.y + box.size.y * 0.5f : 2.4f;
            }
            return roof;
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
