// Roof lights for the EMS rig: two lenses on the ends of its light bar that flash red and white in turn, with a light that throws the
// color on the street at night. On while the medic drives to a call or to the clinic; JobCar traffic near a rig
// with its lights on pulls to the curb (JobCar.Lights). A police car has the same thing in red and blue (FitPolice).
using UnityEngine;

namespace StreetEmpire.Vehicles
{
    public class EmergencyLights : MonoBehaviour
    {
        public const float Flash = 0.22f;
        // the red ends of the bar on the cab roof, in the ambulance model's own metres (tools/cars/clean_cars.py builds the bar;
        // each lens is 1 cm bigger than the painted one it covers)
        public static readonly Vector3 LensAt = new(0.445f, 2.265f, 1.35f), LensSize = new(0.53f, 0.17f, 0.30f);
        // the two halves of the bar on the v2 police car's roof, measured off police.glb
        public static readonly Vector3 PoliceAt = new(0.38f, 1.55f, -0.15f), PoliceSize = new(0.39f, 0.11f, 0.285f);
        public bool on;
        Vector3 lensAt = LensAt, lensSize = LensSize;
        Color second = new(1f, 0.97f, 0.9f), secondOff = new(0.25f, 0.05f, 0.05f);
        Renderer left, right;
        Material red, white, dark, darkRight;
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

        public static EmergencyLights FitPolice(GameObject car)
        {
            var lights = car.GetComponent<EmergencyLights>();
            if (lights != null) return lights;
            lights = car.AddComponent<EmergencyLights>();
            lights.lensAt = PoliceAt; lights.lensSize = PoliceSize;
            lights.second = new Color(0.08f, 0.2f, 1f); lights.secondOff = new Color(0.04f, 0.07f, 0.28f);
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
            white = Make(second, true);
            dark = Make(new Color(0.25f, 0.05f, 0.05f), false);
            darkRight = Make(secondOff, false);
            Renderer Block(string name, float x)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = name;
                Destroy(b.GetComponent<Collider>());
                b.transform.SetParent(transform, false);
                b.transform.localPosition = at + new Vector3(x, lensAt.y, lensAt.z) * k;
                b.transform.localScale = lensSize * k;
                var r = b.GetComponent<Renderer>();
                r.sharedMaterial = dark;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return r;
            }
            left = Block("Light L", -lensAt.x);
            right = Block("Light R", lensAt.x);
            var g = new GameObject("Glow");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = at + new Vector3(0f, lensAt.y + 0.4f, lensAt.z) * k;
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
                left.sharedMaterial = dark; right.sharedMaterial = darkRight;
                if (glow != null) glow.intensity = 0f;
                return;
            }
            t += Time.deltaTime;
            bool a = ((int)(t / Flash) & 1) == 0;
            left.sharedMaterial = a ? red : white;
            right.sharedMaterial = a ? white : red;
            if (glow != null) { glow.color = a ? new Color(1f, 0.1f, 0.08f) : second; glow.intensity = 3f; }
        }
    }
}
