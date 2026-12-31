// The street round a broken down car as Matthew pictured it (Dec 29: "the car fix is generic, we could use the real street
// pic"): his picture straight across the street and his picture down it, by night and by day, put back where they stood
// (tools/street_plate.py) as one wide view from the spot the camera works from. It is bent here into a road, the fronts
// across from him and the street running off, so the camera can move in it. Live in it: the car, him, his tools, the lamp.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StreetEmpire.Game
{
    public partial class JobStage
    {
        // the wide view: the spot it is seen from, the directions it covers in degrees (0 is +x, 90 is -z; up is up), and
        // the planes it falls on. tools/street_plate.py has the same numbers.
        static readonly Vector3 StreetEye = new Vector3(-2.2f, 1.5f, 3.5f);
        const float StreetAz0 = -45f, StreetAz1 = 125f, StreetEl0 = -65f, StreetEl1 = 35f, StreetWall = 11.69f, StreetNear = -7.69f, StreetReach = 52f;
        static Texture2D streetPic; static string streetName;
        bool outside, streetNight; Light streetKey; float streetKeyPower;
        /// <summary>The scene up now stands in the street pictures, and whether it is the night ones.</summary>
        public bool OnTheStreet => outside;
        public bool StreetAtNight => outside && streetNight;

        /// <summary>The lamps in the town are on from sunset to sunrise: then it is the night picture.</summary>
        public static bool NightAt(float hour) => hour < City.DayCycle.SunriseHour || hour > City.DayCycle.SunsetHour;

        /// <summary>The picture for this hour. Only the one in use is kept: they are big.</summary>
        static Texture2D StreetPlate(bool night)
        {
            string want = night ? "plate-street-night" : "plate-street-day";
            if (streetPic != null && streetName != want) { Destroy(streetPic); streetPic = null; }
            streetName = want; return Plate(ref streetPic, want);
        }

        /// <summary>Have the street ready before he gets to the car. Not while a scene stands in it.</summary>
        public static void WarmStreet() { if (Active) return; StreetPlate(NightAt(GameClock.Hour)); MotorModel.Warm(); PropModel.WarmKit(true); PropModel.WarmKit(false); }

        /// <summary>The street from his pictures. False when they are not there (the plain street stands in). The tow looks from the
        /// other side of the road, so it gets the same street in the mirror.</summary>
        bool BuildStreetPlate(bool tow, float along = -2.9f)
        {
            streetNight = NightAt(GameClock.Hour); var tex = StreetPlate(streetNight); if (tex == null) return false;
            plated = outside = true;
            set.position += Vector3.right * 2000f;   // out from under the town, so nothing up there stands in the light
            StreetMesh(tow, tow ? along : 0f);
            // the road where the camera sees past the edge of the picture
            var bare = Shape(PrimitiveType.Quad, "Road past it", set, new Vector3(0f, -0.03f, 0f), new Vector3(40f, 40f, 1f), Glow("road past it", streetNight ? new Color(0.03f, 0.017f, 0.007f) : new Color(0.33f, 0.3f, 0.27f)), Quaternion.Euler(90f, 0f, 0f)).GetComponent<MeshRenderer>();
            bare.renderingLayerMask = 2u; bare.receiveShadows = false;
            Grade(set, made);
            return true;
        }

        /// <summary>The wide view bent into the street, or that in the mirror; z moves its middle along the road.</summary>
        void StreetMesh(bool mirror, float z)
        {
            var pic = new Material(Lit()) { name = "Stage street" }; made.Add(pic);
            pic.SetColor("_BaseColor", Color.black); pic.SetFloat("_Smoothness", 0f); pic.SetFloat("_Metallic", 0f); pic.SetFloat("_Cull", 0f);
            pic.EnableKeyword("_EMISSION"); pic.SetTexture("_EmissionMap", streetPic); pic.SetColor("_EmissionColor", Color.white * (streetNight ? 2.1f : 1.3f));

            const int nx = 136, ny = 100; var v = new Vector3[(nx + 1) * (ny + 1)]; var uv = new Vector2[v.Length]; var tri = new int[nx * ny * 6];
            for (int j = 0, k = 0; j <= ny; j++) for (int i = 0; i <= nx; i++, k++)
            {
                float az = Mathf.Lerp(StreetAz0, StreetAz1, i / (float)nx) * Mathf.Deg2Rad, el = Mathf.Lerp(StreetEl0, StreetEl1, j / (float)ny) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), -Mathf.Cos(el) * Mathf.Sin(az)); float t = StreetReach;
                if (d.y < -1e-4f) t = Mathf.Min(t, -StreetEye.y / d.y);
                if (d.x > 1e-4f) t = Mathf.Min(t, (StreetWall - StreetEye.x) / d.x); else if (d.x < -1e-4f) t = Mathf.Min(t, (StreetNear - StreetEye.x) / d.x);
                v[k] = StreetEye + d * t; uv[k] = new Vector2(i / (float)nx, j / (float)ny);
            }
            for (int j = 0, k = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i; tri[k++] = a; tri[k++] = a + nx + 1; tri[k++] = a + 1; tri[k++] = a + 1; tri[k++] = a + nx + 1; tri[k++] = a + nx + 2;
            }
            var mesh = new Mesh { name = "Street plate", vertices = v, uv = uv, triangles = tri }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); made.Add(mesh);
            var go = new GameObject("Street"); go.transform.SetParent(set, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            if (mirror) go.transform.localScale = new Vector3(-1f, 1f, 1f); go.transform.localPosition = new Vector3(0f, 0f, z);
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = pic; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.renderingLayerMask = 2u;   // lit already
        }

        /// <summary>The light on him and the car, from where the picture has it: at night the street lamp over the far lane and his own work
        /// light, by day the sun from behind the camera. z is the car's nose.</summary>
        void StreetLight(float z, bool tow, bool keyOnly = false)
        {
            float far = tow ? -1f : 1f; var key = new GameObject("Street key").AddComponent<Light>(); key.transform.SetParent(set, false);
            key.type = LightType.Directional; key.shadows = LightShadows.Soft; key.GetUniversalAdditionalLightData().usePipelineSettings = false; key.shadowBias = 2f; key.shadowNormalBias = 2.4f;
            if (streetNight)
            {
                key.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.55f * far, -1f, -0.3f)); key.color = new Color(1f, 0.66f, 0.32f); key.shadowStrength = 0.85f; streetKeyPower = 1.5f;
                if (!keyOnly) { Spot(new Vector3(-2.7f * far, 2f, z + 1.9f), new Color(1f, 0.8f, 0.58f), 13f); Spot(new Vector3(2.6f * far, 2.4f, z + 0.2f), new Color(1f, 0.62f, 0.28f), 6f); Spot(new Vector3(-3.2f * far, 2f, z - 2.4f), new Color(1f, 0.78f, 0.58f), 7f); }
                if (tow && !keyOnly) Spot(new Vector3(-0.2f, 2.1f, z + 1f), new Color(1f, 0.8f, 0.6f), 7f);   // he stands past the chains, his face to the camera
            }
            else
            {
                key.transform.localRotation = Quaternion.LookRotation(new Vector3(0.5f * far, -1f, -0.45f)); key.color = new Color(1f, 0.96f, 0.88f); key.shadowStrength = 0.8f; streetKeyPower = 1.9f;
            }
            key.intensity = streetKeyPower; streetKey = key;
        }

        /// <summary>The dark under the car, the truck and him: the road is only a picture, so no shadow falls on it by itself.</summary>
        void StreetShade(bool tow)
        {
            float dark = streetNight ? 0.9f : 0.72f; var lean = streetNight ? new Vector3(tow ? 0.2f : -0.2f, 0f, -0.1f) : new Vector3(tow ? -0.28f : 0.28f, 0f, -0.22f);
            void Under(Transform parent, Vector3 at, float wide, float deep, float strength) => ChopRoom.Shade(ref streetSoft, made, parent, at, new Vector2(wide, deep), strength);
            Under(set, new Vector3(0f, 0f, (rFront + rBack) * 0.5f + (tow ? -3.4f : 0f)) + lean, rHalf * 2f + 0.95f, rFront - rBack + 0.8f, dark);
            if (tow && truckAt != null) Under(set, new Vector3(0f, 0f, truckAt.localPosition.z) + lean, 3.2f, 7f, dark);
            if (Me != null) Under(Me.Root, Vector3.zero, 0.95f, 0.95f, dark * 0.85f);
            foreach (var r in auto.GetComponentsInChildren<MeshRenderer>(true)) { r.shadowCastingMode = ShadowCastingMode.TwoSided; foreach (var m in r.sharedMaterials) if (m != null && made.Contains(m)) m.SetShaderPassEnabled("ShadowCaster", true); }
        }
        Texture2D streetSoft;

        /// <summary>After DayCycle: the air of the picture. The lamp buzzes a little, the way old ones do.</summary>
        void StreetAir()
        {
            if (streetNight)
            {
                RoomAir(0.22f); RenderSettings.ambientSkyColor = new Color(0.12f, 0.1f, 0.1f); RenderSettings.ambientEquatorColor = new Color(0.15f, 0.105f, 0.07f); RenderSettings.ambientGroundColor = new Color(0.08f, 0.05f, 0.03f);
                if (streetKey != null) streetKey.intensity = streetKeyPower * (Mathf.PerlinNoise(age * 1.3f, 0.5f) > 0.74f ? 0.82f + 0.18f * Mathf.PerlinNoise(age * 23f, 3f) : 1f);
                return;
            }
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.58f, 0.7f); RenderSettings.ambientEquatorColor = new Color(0.46f, 0.45f, 0.43f); RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.25f); RenderSettings.reflectionIntensity = 0.55f;
        }
    }
}
