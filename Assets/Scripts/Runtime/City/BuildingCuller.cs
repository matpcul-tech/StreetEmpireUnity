// The 49 block town has kit buildings at about 58k to 96k triangles each and no far versions. A building
// farther than hideAt from the camera is not drawn (its renderers go off; its collider stays), and it comes back
// inside showAt. The gap between the two keeps one at the edge from flickering. Checked a few buildings a frame.
// Until the buildings have far versions this is what keeps a phone at speed; they do pop in down a long street.
// Color of a building inside that circle is left to Unity frustum (and occlusion) culling. Shadow casting is
// turned off only when the building is behind the camera and its sun or moon shadow cannot reach the view.
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.City
{
    public class BuildingCuller : MonoBehaviour
    {
        public float showAt = 200f, hideAt = 215f;
        public int perFrame = 12;
        /// <summary>Screenshots and tests that want the whole town drawn turn it off.</summary>
        public static bool On = true;

        BuildingMarker[] buildings; Renderer[][] parts; bool[] shown; Vector3[] at; Bounds[] bounds;
        ShadowCastingMode[][] castMode; bool[] shadowsOn; int next;
        Plane[] frustum = new Plane[6];
        public int Shown { get { int n = 0; if (shown != null) foreach (var s in shown) if (s) n++; return n; } }
        public int Total => buildings != null ? buildings.Length : 0;
        /// <summary>Shown buildings whose shadow casting is currently suppressed.</summary>
        public int ShadowCastersOff { get; private set; }
        /// <summary>Shown buildings that are still allowed to cast shadows.</summary>
        public int ShadowCastersOn { get; private set; }
        bool loggedShadows;

        void Start()
        {
            buildings = FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None);
            parts = new Renderer[buildings.Length][]; shown = new bool[buildings.Length]; at = new Vector3[buildings.Length];
            bounds = new Bounds[buildings.Length]; castMode = new ShadowCastingMode[buildings.Length][]; shadowsOn = new bool[buildings.Length];
            for (int i = 0; i < buildings.Length; i++)
            {
                parts[i] = buildings[i].GetComponentsInChildren<Renderer>(true);
                var c = buildings[i].GetComponent<Collider>();
                at[i] = c != null ? c.bounds.center : buildings[i].transform.position;
                bounds[i] = c != null ? c.bounds : new Bounds(at[i], Vector3.one * 8f);
                shown[i] = true; shadowsOn[i] = true;
                castMode[i] = new ShadowCastingMode[parts[i].Length];
                for (int r = 0; r < parts[i].Length; r++)
                    castMode[i][r] = parts[i][r] != null ? parts[i][r].shadowCastingMode : ShadowCastingMode.Off;
            }
        }

        void Set(int i, bool on)
        {
            if (shown[i] == on) return;
            shown[i] = on;
            foreach (var r in parts[i]) if (r != null) r.enabled = on;
        }

        void SetShadows(int i, bool on)
        {
            if (shadowsOn[i] == on) return;
            shadowsOn[i] = on;
            for (int r = 0; r < parts[i].Length; r++)
            {
                var renderer = parts[i][r];
                if (renderer == null) continue;
                renderer.shadowCastingMode = on ? castMode[i][r] : ShadowCastingMode.Off;
            }
        }

        static Light ShadowLight()
        {
            var sun = RenderSettings.sun;
            if (sun != null && sun.enabled && sun.shadows != LightShadows.None) return sun;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light != null && light.enabled && light.type == LightType.Directional && light.shadows != LightShadows.None)
                    return light;
            return null;
        }

        static float ShadowDistance()
        {
            var urp = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            float d = urp != null ? urp.shadowDistance : BuildingShadowCull.MaxShadowDistance;
            return Mathf.Max(d, BuildingShadowCull.MaxShadowDistance);
        }

        void CullShadows(Camera cam)
        {
            var light = ShadowLight();
            int off = 0, on = 0;
            if (light == null)
            {
                for (int i = 0; i < buildings.Length; i++) { SetShadows(i, true); if (shown[i]) on++; }
                ShadowCastersOff = 0; ShadowCastersOn = on;
                return;
            }
            GeometryUtility.CalculateFrustumPlanes(cam, frustum);
            var forward = light.transform.forward;
            float distance = ShadowDistance();
            for (int i = 0; i < buildings.Length; i++)
            {
                bool keep = BuildingShadowCull.KeepShadows(bounds[i], frustum, forward, distance, BuildingShadowCull.Margin);
                SetShadows(i, keep);
                if (!shown[i]) continue;
                if (keep) on++; else off++;
            }
            ShadowCastersOff = off; ShadowCastersOn = on;
            if (!loggedShadows)
            {
                loggedShadows = true;
                Debug.Log($"[BuildingCuller] street view shadow casters off {off} on {on} of {Total}");
            }
        }

        void LateUpdate()
        {
            if (buildings == null || buildings.Length == 0) return;
            var cam = Camera.main;
            if (!On || cam == null)
            {
                for (int i = 0; i < buildings.Length; i++) { Set(i, true); SetShadows(i, true); }
                ShadowCastersOff = 0; ShadowCastersOn = buildings.Length;
                return;
            }
            var p = cam.transform.position;
            int n = Mathf.Min(perFrame, buildings.Length);
            for (int k = 0; k < n; k++)
            {
                int i = next; next = (next + 1) % buildings.Length;
                float dx = at[i].x - p.x, dz = at[i].z - p.z; float d2 = dx * dx + dz * dz;
                if (shown[i]) { if (d2 > hideAt * hideAt) Set(i, false); }
                else if (d2 < showAt * showAt) Set(i, true);
            }
            CullShadows(cam);
        }
    }
}
