// Near-field curb and street-edge detail, drawn with the same GPU instancing pattern as the street props:
// one mesh per kind, placement scale on the instance matrix, so size variants do not split batches.
// Copies past 45 m are skipped entirely, so the far street pays no draw or triangle cost for this pass.
// Low quality disables the component.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.City
{
    public class CurbDetail : MonoBehaviour
    {
        public const float Reach = 45f;
        public PropBatch[] batches = new PropBatch[0];
        const int Chunk = 500;

        readonly Plane[] planes = new Plane[6];
        readonly List<Matrix4x4> list = new();
        public int LastInstances { get; private set; }
        public int LastDraws { get; private set; }
        public long LastTriangles { get; private set; }

        public static bool Keep(float distance) => distance <= Reach;

        public int CountWithin(Vector3 eye)
        {
            int n = 0;
            if (batches == null) return 0;
            foreach (var b in batches)
            {
                if (b?.matrices == null) continue;
                foreach (var m in b.matrices)
                    if (Keep(Vector3.Distance(eye, m.MultiplyPoint3x4(b.center)))) n++;
            }
            return n;
        }

        void LateUpdate()
        {
            LastInstances = 0; LastDraws = 0; LastTriangles = 0;
            if (!StreetEmpire.UI.GraphicsQuality.CurbMicroDetail) return;
            var cam = Camera.main; if (cam == null || !SystemInfo.supportsInstancing) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var eye = cam.transform.position;
            int shown = 0, draws = 0; long tris = 0;
            foreach (var b in batches)
            {
                if (b == null || b.lod0 == null || b.matrices == null) continue;
                list.Clear();
                Bounds bounds = default; bool has = false;
                foreach (var m in b.matrices)
                {
                    var c = m.MultiplyPoint3x4(b.center);
                    float d = Vector3.Distance(eye, c);
                    if (!Keep(d)) continue;
                    var s = m.lossyScale; float r = b.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                    var box = new Bounds(c, Vector3.one * (2 * r));
                    if (!GeometryUtility.TestPlanesAABB(planes, box)) continue;
                    list.Add(m); if (has) bounds.Encapsulate(box); else { bounds = box; has = true; }
                }
                if (!has) continue;
                shown += list.Count; tris += list.Count * Tris(b.lod0);
                draws += Draw(b, list, bounds);
            }
            LastInstances = shown; LastDraws = draws; LastTriangles = tris;
        }

        static long Tris(Mesh m)
        {
            if (m == null) return 0;
            long t = 0; for (int i = 0; i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3;
            return t;
        }

        int Draw(PropBatch b, List<Matrix4x4> copies, Bounds bounds)
        {
            int n = 0;
            int subs = Mathf.Min(b.lod0.subMeshCount, b.materials.Length);
            for (int s = 0; s < subs; s++)
            {
                var mat = b.materials[s]; if (mat == null || b.lod0.GetSubMesh(s).indexCount == 0) continue;
                var rp = new RenderParams(mat)
                {
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true, worldBounds = bounds, layer = gameObject.layer, renderingLayerMask = b.renderingLayers,
                };
                for (int start = 0; start < copies.Count; start += Chunk)
                {
                    Graphics.RenderMeshInstanced(rp, b.lod0, s, copies, instanceCount: Mathf.Min(Chunk, copies.Count - start), startInstance: start);
                    n++;
                }
            }
            return n;
        }
    }
}
