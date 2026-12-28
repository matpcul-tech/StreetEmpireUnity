// Sovereign Assets mesh integrity at scene build. Buildings and vehicles both run this pass:
// window and glass panes are welded, faced out, and torn planar panes are filled from the hull
// so a lit clinic window cannot show jagged holes. Vehicle glass also faces out of the cabin.
// Body, sky, fog and building LODs are left alone.
using System.Collections.Generic;
using UnityEngine;

namespace StreetEmpire.EditorTools
{
    public static class MeshIntegrityFix
    {
        public const float HullCover = 0.90f;
        public const float Planar = 0.035f;
        const float Weld = 0.0015f;

        public static bool IsGlass(Material m)
        {
            if (m == null || m.name == null) return false;
            string n = m.name.ToLowerInvariant();
            return n.Contains("glass") || n.Contains("window");
        }

        public static void ApplyBuilding(GameObject model)
        {
            Apply(model, vehicle: false);
        }

        public static void ApplyVehicle(GameObject model)
        {
            Apply(model, vehicle: true);
            VehicleMeshFix.Apply(model);
        }

        static void Apply(GameObject model, bool vehicle)
        {
            if (model == null) return;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var rend = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || rend == null) continue;
                var mesh = Object.Instantiate(mf.sharedMesh);
                mesh.name = mf.sharedMesh.name;
                // glTFast can keep a mesh above 65535 vertices on 16 bit indices when each submesh
                // uses baseVertex. GetTriangles returns absolute indices, and writing those back
                // wraps past 65535, so window triangles point at the wrong vertices.
                EnsureWideIndices(mesh);
                bool any = false;
                var mats = rend.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    if (!IsGlass(mats[s]) && !(vehicle && mf.gameObject.name.ToLowerInvariant().Contains("glass"))) continue;
                    RepairSubmesh(mesh, s, vehicle);
                    any = true;
                }
                if (any) mf.sharedMesh = mesh;
                else Object.DestroyImmediate(mesh);
            }
        }

        static void EnsureWideIndices(Mesh mesh)
        {
            if (mesh == null || mesh.vertexCount <= 65535) return;
            if (mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32) return;
            int subCount = mesh.subMeshCount;
            var kept = new int[subCount][];
            for (int s = 0; s < subCount; s++) kept[s] = mesh.GetTriangles(s);
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.subMeshCount = subCount;
            for (int s = 0; s < subCount; s++) mesh.SetTriangles(kept[s], s, false);
        }

        public static float MinHullCover(Mesh mesh, int sub)
        {
            var panes = Panes(mesh, sub);
            float min = 1f;
            foreach (var pane in panes)
            {
                if (!pane.planar) continue;
                if (pane.cover < min) min = pane.cover;
            }
            return min;
        }

        public static int ShardCount(Mesh mesh, int sub)
        {
            int n = 0;
            foreach (var pane in Panes(mesh, sub))
                if (pane.tris.Count == 1) n++;
            return n;
        }

        public static int InwardCount(Mesh mesh, int sub, bool vehicle)
        {
            var verts = mesh.vertices;
            var tris = mesh.GetTriangles(sub);
            int inward = 0;
            for (int i = 0; i < tris.Length; i += 3)
            {
                var a = verts[tris[i]]; var b = verts[tris[i + 1]]; var c = verts[tris[i + 2]];
                var fn = Vector3.Cross(b - a, c - a);
                var mid = (a + b + c) / 3f;
                if (vehicle)
                {
                    if (!FaceOut(fn, mid)) inward++;
                }
                else if (Vector3.Dot(fn, new Vector3(mid.x, 0f, mid.z)) < 0f) inward++;
            }
            return inward;
        }

        struct Pane
        {
            public List<int> tris;
            public bool planar;
            public float cover;
            public float span;
        }

        static List<Pane> Panes(Mesh mesh, int sub)
        {
            var verts = mesh.vertices;
            var tris = mesh.GetTriangles(sub);
            int n = tris.Length / 3;
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            var buckets = new Dictionary<long, List<int>>();
            long Key(Vector3 p)
            {
                int x = Mathf.RoundToInt(p.x / Weld), y = Mathf.RoundToInt(p.y / Weld), z = Mathf.RoundToInt(p.z / Weld);
                return ((long)(x & 0x1FFFFF)) | ((long)(y & 0x1FFFFF) << 21) | ((long)(z & 0x1FFFFF) << 42);
            }
            for (int t = 0; t < n; t++)
                for (int j = 0; j < 3; j++)
                {
                    long k = Key(verts[tris[t * 3 + j]]);
                    if (!buckets.TryGetValue(k, out var list)) buckets[k] = list = new List<int>();
                    list.Add(t);
                }
            foreach (var list in buckets.Values)
                for (int i = 1; i < list.Count; i++)
                {
                    int a = Find(list[0]), b = Find(list[i]);
                    if (a != b) parent[b] = a;
                }
            var groups = new Dictionary<int, List<int>>();
            for (int t = 0; t < n; t++)
            {
                int r = Find(t);
                if (!groups.TryGetValue(r, out var g)) groups[r] = g = new List<int>();
                g.Add(t);
            }
            var panes = new List<Pane>();
            foreach (var g in groups.Values)
            {
                var pts = new List<Vector3>();
                foreach (int t in g)
                    for (int j = 0; j < 3; j++) pts.Add(verts[tris[t * 3 + j]]);
                Bounds b = new Bounds(pts[0], Vector3.zero);
                foreach (var p in pts) b.Encapsulate(p);
                float span = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                PlaneFit(pts, out var c, out var nrm, out var u, out var v);
                float dev = 0f;
                foreach (var p in pts) dev = Mathf.Max(dev, Mathf.Abs(Vector3.Dot(p - c, nrm)));
                bool planar = dev <= Planar;
                float cover = planar ? Cover(pts, g, tris, verts, c, u, v) : 1f;
                panes.Add(new Pane { tris = g, planar = planar, cover = cover, span = span });
            }
            return panes;
        }

        static void RepairSubmesh(Mesh mesh, int sub, bool vehicle)
        {
            var verts = new List<Vector3>(mesh.vertices);
            var norms = mesh.normals != null && mesh.normals.Length == verts.Count ? new List<Vector3>(mesh.normals) : new List<Vector3>(new Vector3[verts.Count]);
            var uv = mesh.uv != null && mesh.uv.Length == verts.Count ? new List<Vector2>(mesh.uv) : new List<Vector2>(new Vector2[verts.Count]);
            var src = mesh.GetTriangles(sub);
            var panes = Panes(mesh, sub);
            var outTris = new List<int>();
            foreach (var pane in panes)
            {
                if (pane.tris.Count == 1) continue;
                if (pane.planar && pane.cover < HullCover)
                {
                    FillHull(pane, src, verts, norms, uv, outTris, vehicle);
                    continue;
                }
                foreach (int t in pane.tris)
                {
                    int i0 = src[t * 3], i1 = src[t * 3 + 1], i2 = src[t * 3 + 2];
                    var a = verts[i0]; var b = verts[i1]; var c = verts[i2];
                    var fn = Vector3.Cross(b - a, c - a);
                    var mid = (a + b + c) / 3f;
                    bool flip = vehicle ? !FaceOut(fn, mid) : Vector3.Dot(fn, new Vector3(mid.x, 0f, mid.z)) < 0f;
                    outTris.Add(i0);
                    if (flip) { outTris.Add(i2); outTris.Add(i1); }
                    else { outTris.Add(i1); outTris.Add(i2); }
                }
            }
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uv);
            if (verts.Count > 65535 && mesh.indexFormat != UnityEngine.Rendering.IndexFormat.UInt32)
                EnsureWideIndices(mesh);
            mesh.SetTriangles(outTris, sub, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
        }

        static void FillHull(Pane pane, int[] src, List<Vector3> verts, List<Vector3> norms, List<Vector2> uv, List<int> outTris, bool vehicle)
        {
            var pts = new List<Vector3>();
            var uvs = new List<Vector2>();
            foreach (int t in pane.tris)
                for (int j = 0; j < 3; j++)
                {
                    pts.Add(verts[src[t * 3 + j]]);
                    uvs.Add(uv[src[t * 3 + j]]);
                }
            PlaneFit(pts, out var c, out var nrm, out var u, out var v);
            var mid = Vector3.zero;
            foreach (var p in pts) mid += p;
            mid /= pts.Count;
            if (!vehicle && Vector3.Dot(nrm, new Vector3(mid.x, 0f, mid.z)) < 0f) nrm = -nrm;
            if (vehicle && !FaceOut(nrm, mid)) nrm = -nrm;
            var pts2 = new List<Vector2>();
            foreach (var p in pts) pts2.Add(new Vector2(Vector3.Dot(p - c, u), Vector3.Dot(p - c, v)));
            var hull = Hull(pts2);
            if (hull.Count < 3)
            {
                foreach (int t in pane.tris)
                {
                    outTris.Add(src[t * 3]); outTris.Add(src[t * 3 + 1]); outTris.Add(src[t * 3 + 2]);
                }
                return;
            }
            Vector2 uvMed = Median(uvs);
            int baseIndex = verts.Count;
            foreach (int hi in hull)
            {
                var p = c + u * pts2[hi].x + v * pts2[hi].y + nrm * 0.002f;
                verts.Add(p); norms.Add(nrm); uv.Add(uvMed);
            }
            for (int i = 1; i < hull.Count - 1; i++)
            {
                int a = baseIndex, b = baseIndex + i, c3 = baseIndex + i + 1;
                var fn = Vector3.Cross(verts[b] - verts[a], verts[c3] - verts[a]);
                var tmid = (verts[a] + verts[b] + verts[c3]) / 3f;
                bool flip = vehicle ? !FaceOut(fn, tmid) : Vector3.Dot(fn, nrm) < 0f;
                outTris.Add(a);
                if (flip) { outTris.Add(c3); outTris.Add(b); }
                else { outTris.Add(b); outTris.Add(c3); }
            }
        }

        static bool FaceOut(Vector3 fn, Vector3 mid)
        {
            if (fn.sqrMagnitude < 1e-12f) return true;
            float ax = Mathf.Abs(fn.x), az = Mathf.Abs(fn.z);
            if (Mathf.Abs(fn.y) >= Mathf.Max(ax, az)) return true;
            float outward = ax >= az ? fn.x * mid.x : fn.z * mid.z;
            return outward >= 0f;
        }

        static void PlaneFit(List<Vector3> pts, out Vector3 c, out Vector3 n, out Vector3 u, out Vector3 v)
        {
            c = Vector3.zero;
            foreach (var p in pts) c += p;
            c /= Mathf.Max(1, pts.Count);
            n = Vector3.up; u = Vector3.right; v = Vector3.forward;
            if (pts.Count < 3) return;
            // pane points are stored three per triangle, so the face normals give a stable plane
            n = Vector3.zero;
            for (int i = 0; i + 2 < pts.Count; i += 3)
                n += Vector3.Cross(pts[i + 1] - pts[i], pts[i + 2] - pts[i]);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.up;
            n.Normalize();
            u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            v = Vector3.Cross(n, u).normalized;
        }

        static float Cover(List<Vector3> pts, List<int> pane, int[] tris, Vector3[] verts, Vector3 c, Vector3 u, Vector3 v)
        {
            var pts2 = new List<Vector2>();
            foreach (var p in pts) pts2.Add(new Vector2(Vector3.Dot(p - c, u), Vector3.Dot(p - c, v)));
            var hull = Hull(pts2);
            if (hull.Count < 3) return 1f;
            float minx = pts2[hull[0]].x, maxx = minx, miny = pts2[hull[0]].y, maxy = miny;
            foreach (int i in hull)
            {
                minx = Mathf.Min(minx, pts2[i].x); maxx = Mathf.Max(maxx, pts2[i].x);
                miny = Mathf.Min(miny, pts2[i].y); maxy = Mathf.Max(maxy, pts2[i].y);
            }
            int n = 24, inside = 0, filled = 0;
            float w = Mathf.Max(1e-5f, maxx - minx), h = Mathf.Max(1e-5f, maxy - miny);
            for (int iy = 0; iy < n; iy++)
                for (int ix = 0; ix < n; ix++)
                {
                    var p = new Vector2(minx + (ix + 0.5f) / n * w, miny + (iy + 0.5f) / n * h);
                    if (!InHull(p, pts2, hull)) continue;
                    inside++;
                    bool hit = false;
                    foreach (int t in pane)
                    {
                        var a = new Vector2(Vector3.Dot(verts[tris[t * 3]] - c, u), Vector3.Dot(verts[tris[t * 3]] - c, v));
                        var b = new Vector2(Vector3.Dot(verts[tris[t * 3 + 1]] - c, u), Vector3.Dot(verts[tris[t * 3 + 1]] - c, v));
                        var c3 = new Vector2(Vector3.Dot(verts[tris[t * 3 + 2]] - c, u), Vector3.Dot(verts[tris[t * 3 + 2]] - c, v));
                        if (InTri(p, a, b, c3)) { hit = true; break; }
                    }
                    if (hit) filled++;
                }
            return inside == 0 ? 1f : filled / (float)inside;
        }

        static List<int> Hull(List<Vector2> pts)
        {
            var ids = new List<int>();
            for (int i = 0; i < pts.Count; i++) ids.Add(i);
            ids.Sort((i, j) => pts[i].x != pts[j].x ? pts[i].x.CompareTo(pts[j].x) : pts[i].y.CompareTo(pts[j].y));
            var lower = new List<int>();
            foreach (int i in ids)
            {
                while (lower.Count >= 2 && Cross(pts[lower[lower.Count - 2]], pts[lower[lower.Count - 1]], pts[i]) <= 0f) lower.RemoveAt(lower.Count - 1);
                lower.Add(i);
            }
            var upper = new List<int>();
            for (int k = ids.Count - 1; k >= 0; k--)
            {
                int i = ids[k];
                while (upper.Count >= 2 && Cross(pts[upper[upper.Count - 2]], pts[upper[upper.Count - 1]], pts[i]) <= 0f) upper.RemoveAt(upper.Count - 1);
                upper.Add(i);
            }
            var hull = new List<int>();
            for (int i = 0; i < lower.Count - 1; i++) hull.Add(lower[i]);
            for (int i = 0; i < upper.Count - 1; i++) hull.Add(upper[i]);
            return hull;
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        static bool InHull(Vector2 p, List<Vector2> pts, List<int> hull)
        {
            int sign = 0;
            for (int i = 0; i < hull.Count; i++)
            {
                float cr = Cross(pts[hull[i]], pts[hull[(i + 1) % hull.Count]], p);
                if (Mathf.Abs(cr) < 1e-8f) continue;
                int s = cr > 0f ? 1 : -1;
                if (sign == 0) sign = s;
                else if (s != sign) return false;
            }
            return true;
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float den = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
            if (Mathf.Abs(den) < 1e-12f) return false;
            float w1 = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / den;
            float w2 = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / den;
            float w3 = 1f - w1 - w2;
            return w1 >= -0.02f && w2 >= -0.02f && w3 >= -0.02f;
        }

        static Vector2 Median(List<Vector2> uvs)
        {
            if (uvs.Count == 0) return new Vector2(0.5f, 0.5f);
            var us = new List<float>(); var vs = new List<float>();
            foreach (var p in uvs) { us.Add(p.x); vs.Add(p.y); }
            us.Sort(); vs.Sort();
            return new Vector2(us[us.Count / 2], vs[vs.Count / 2]);
        }
    }
}
