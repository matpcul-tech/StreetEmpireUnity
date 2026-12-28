// Cuts a car into the parts the chop shop takes off it. Every car is drawn as one merged mesh with no doors or hood of
// its own, so the parts are cut out of the body itself with planes: a door each side behind the front wheel, under the
// windshield pillar; the hood between the windshield and the nose; the wheels by their own material. What is left is
// the shell. Where to cut is read off the car (its wheels and its glass), so one rule fits the sedan, the van and the
// pickup. Checked on the car models in Blender before it was written here.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Vehicles
{
    public sealed class CarCut
    {
        public const int LeftDoor = 0, RightDoor = 1, Hood = 2, Wheels = 3, Shell = 4;

        /// <summary>One cut piece. Its mesh is centered on itself; Center puts it back where it was on the car.</summary>
        public sealed class Piece { public int Part; public Mesh Mesh; public Material[] Materials; public Vector3 Center; public Bounds Box; }

        public readonly List<Piece> Pieces = new List<Piece>();
        /// <summary>Where the tool runs to free each part (LeftDoor to Wheels), on the car's surface in the car's own space.</summary>
        public readonly Vector3[][] Paths = new Vector3[4][];
        /// <summary>The same for each wheel, in the order the wheels are in Pieces: a ring round the hub on its outer face.</summary>
        public readonly List<Vector3[]> WheelPaths = new List<Vector3[]>();
        /// <summary>The car in its own space: x right, y up, z forward, the wheels on 0.</summary>
        public float Height, Half, Front, Back, DoorFront, DoorBack, HoodBack, HoodTop, HoodLow, Sill, WheelRadius;
        public Vector3 WheelAt;

        struct V { public Vector3 p, n; public Vector2 uv; }
        struct Plane3 { public Vector3 n; public float d; public Plane3(Vector3 n, float d) { this.n = n; this.d = d; } }

        sealed class Tris
        {
            public readonly List<V> v = new List<V>(); public readonly Material mat; public readonly bool wheel, glass;
            public Tris(Material m)
            {
                mat = m; string s = m != null ? m.name.ToLowerInvariant() : "";
                wheel = s.Contains("wheel"); glass = s.Contains("glass");
            }
        }

        /// <summary>The car cut up, or null when its mesh cannot be read.</summary>
        public static CarCut From(Transform car)
        {
            if (car == null) return null;
            var src = Read(car);
            if (src.Count == 0) return null;
            var c = new CarCut();
            c.Measure(src);
            c.Cut(src);
            return c.Pieces.Count > 0 ? c : null;
        }

        static List<Tris> Read(Transform car)
        {
            var list = new List<Tris>();
            var model = car.Find("Model"); if (model == null) model = car;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null) continue;
                var lod = r.GetComponent<CarLod>();
                var mesh = lod != null && lod.lod0 != null ? lod.lod0 : mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var m = car.worldToLocalMatrix * r.transform.localToWorldMatrix;
                bool flip = m.determinant < 0f;
                var p = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var mats = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) != MeshTopology.Triangles || mats.Length == 0) continue;
                    var t = new Tris(mats[Mathf.Min(s, mats.Length - 1)]);
                    var idx = mesh.GetTriangles(s);
                    for (int i = 0; i + 2 < idx.Length; i += 3)
                        for (int k = 0; k < 3; k++)
                        {
                            int j = idx[i + (flip ? 2 - k : k)];
                            t.v.Add(new V { p = m.MultiplyPoint3x4(p[j]), n = n.Length == p.Length ? m.MultiplyVector(n[j]).normalized : Vector3.up, uv = uv.Length == p.Length ? uv[j] : Vector2.zero });
                        }
                    if (t.v.Count > 0) list.Add(t);
                }
            }
            return list;
        }

        float glassTop, pillarTop, windshield, hoodFrontY, hoodBackY, hoodFront;

        void Measure(List<Tris> src)
        {
            Vector3 lo = Vector3.one * 1e6f, hi = Vector3.one * -1e6f;
            float wheelRear = -1e6f, wheelFront = 1e6f; Vector3 wLo = lo, wHi = hi; bool wheels = false;
            foreach (var t in src)
                foreach (var v in t.v)
                {
                    if (!t.wheel) { lo = Vector3.Min(lo, v.p); hi = Vector3.Max(hi, v.p); continue; }
                    wheels = true;
                    if (v.p.z > 0f) wheelFront = Mathf.Min(wheelFront, v.p.z); else wheelRear = Mathf.Max(wheelRear, v.p.z);
                    if (v.p.z > 0f && v.p.x < 0f) { wLo = Vector3.Min(wLo, v.p); wHi = Vector3.Max(wHi, v.p); }
                }
            if (lo.x > hi.x) { lo = wLo; hi = wHi; }
            Height = Mathf.Max(0.5f, hi.y); Half = Mathf.Max(0.3f, Mathf.Min(-lo.x, hi.x)); Front = hi.z; Back = lo.z;
            float len = Front - Back;
            if (!wheels || wheelFront > 1e5f || wheelRear < -1e5f) { wheelFront = Front - len * 0.29f; wheelRear = Back + len * 0.29f; }
            if (wLo.x > wHi.x) { wLo = new Vector3(-Half, 0f, wheelFront); wHi = new Vector3(-Half * 0.75f, 0.66f, wheelFront + 0.66f); }
            WheelAt = new Vector3(wLo.x, (wLo.y + wHi.y) * 0.5f, (wLo.z + wHi.z) * 0.5f);
            WheelRadius = Mathf.Clamp((wHi.y - wLo.y) * 0.5f, 0.2f, 0.7f);
            DoorFront = wheelFront - 0.07f;
            DoorBack = DoorFront - Mathf.Clamp((DoorFront - wheelRear) * 0.62f, 0.5f, 1.2f);
            Sill = 0.2f * Height;
            // the windshield, off the glass near the middle of the car
            float gz = -1e6f; glassTop = 0f;
            foreach (var t in src) if (t.glass) foreach (var v in t.v)
                if (v.p.y > 0.72f * Height && Mathf.Abs(v.p.x) < 0.5f * Half) { gz = Mathf.Max(gz, v.p.z); glassTop = Mathf.Max(glassTop, v.p.y); }
            if (gz < -1e5f) { gz = DoorFront - 0.1f; glassTop = 0.92f * Height; }
            windshield = Mathf.Min(gz + 0.14f, Front - 0.55f);
            pillarTop = -1e6f;
            foreach (var t in src) if (t.glass) foreach (var v in t.v)
                if (v.p.z > 0f && v.p.y > glassTop - 0.1f && Mathf.Abs(v.p.x) < 0.5f * Half) pillarTop = Mathf.Max(pillarTop, v.p.z);
            if (pillarTop < -1e5f) pillarTop = windshield - 0.6f;
            pillarTop = Mathf.Min(pillarTop, windshield - 0.3f);
            // the hood's slope, off the body along the middle
            hoodFront = Front - 0.22f; HoodBack = windshield;
            hoodFrontY = Top(src, hoodFront); hoodBackY = Mathf.Min(Top(src, HoodBack + 0.08f), hoodFrontY + 0.35f);
            HoodTop = Mathf.Max(hoodFrontY, hoodBackY); HoodLow = Mathf.Min(hoodFrontY, hoodBackY);
        }

        float Top(List<Tris> src, float z)
        {
            float y = -1f;
            foreach (var t in src) if (!t.wheel && !t.glass) foreach (var v in t.v)
                if (Mathf.Abs(v.p.x) < 0.35f * Half && Mathf.Abs(v.p.z - z) < 0.12f) y = Mathf.Max(y, v.p.y);
            return y > 0f ? y : 0.6f * Height;
        }

        /// <summary>A door is everything on one side inside these planes; the front edge leans back with the windshield pillar.</summary>
        Plane3[] Door(float side)
        {
            float belt = 0.62f * Height;
            var along = new Vector3(0f, glassTop - belt, pillarTop - windshield);
            var n = new Vector3(0f, along.z, -along.y).normalized;   // toward the back of the car
            var on = new Vector3(0f, belt, windshield - 0.1f);
            return new[]
            {
                new Plane3(new Vector3(side, 0f, 0f), 0.45f * Half), new Plane3(Vector3.up, Sill), new Plane3(Vector3.down, 0.02f - glassTop),
                new Plane3(Vector3.back, -DoorFront), new Plane3(Vector3.forward, DoorBack), new Plane3(n, Vector3.Dot(n, on)),
            };
        }

        Plane3[] HoodPlanes()
        {
            var n = new Vector3(0f, hoodFront - HoodBack, hoodBackY - hoodFrontY).normalized;
            var on = new Vector3(0f, hoodBackY - 0.1f, HoodBack);
            return new[]
            {
                new Plane3(Vector3.right, -0.8f * Half), new Plane3(Vector3.left, -0.8f * Half), new Plane3(Vector3.forward, HoodBack),
                new Plane3(Vector3.back, -hoodFront), new Plane3(n, Vector3.Dot(n, on)), new Plane3(Vector3.down, -(HoodTop + 0.12f)),
            };
        }

        void Cut(List<Tris> src)
        {
            var parts = new List<(Material m, List<V> v)>[5];
            for (int i = 0; i < 5; i++) parts[i] = new List<(Material, List<V>)>();
            var planes = new[] { Door(-1f), Door(1f), HoodPlanes() };
            var wheel = new List<(Material m, List<V> v)>[4];
            for (int i = 0; i < 4; i++) wheel[i] = new List<(Material, List<V>)>();
            foreach (var t in src)
            {
                if (t.wheel)
                {
                    var each = new List<V>[4]; for (int i = 0; i < 4; i++) each[i] = new List<V>();
                    for (int i = 0; i < t.v.Count; i += 3)
                    {
                        var c = t.v[i].p + t.v[i + 1].p + t.v[i + 2].p;
                        var to = each[(c.x > 0f ? 1 : 0) + (c.z > 0f ? 0 : 2)];
                        to.Add(t.v[i]); to.Add(t.v[i + 1]); to.Add(t.v[i + 2]);
                    }
                    for (int i = 0; i < 4; i++) if (each[i].Count > 0) wheel[i].Add((t.mat, each[i]));
                    continue;
                }
                var rest = t.v;
                for (int k = 0; k < 3; k++)
                {
                    Split(rest, planes[k], out var inside, out var outside);
                    if (inside.Count > 0) parts[k].Add((t.mat, inside));
                    rest = outside;
                }
                if (rest.Count > 0) parts[Shell].Add((t.mat, rest));
            }
            for (int s = 0; s < 2; s++) Paths[s] = DoorPath(parts[s], s == 0 ? -1f : 1f);
            Paths[Hood] = HoodPath(parts[Hood]);
            var ring = new List<Vector3>();
            for (int i = 0; i <= 24; i++) { float a = i / 24f * Mathf.PI * 2f; ring.Add(new Vector3(WheelAt.x - 0.01f, WheelAt.y + Mathf.Cos(a) * WheelRadius * 0.45f, WheelAt.z + Mathf.Sin(a) * WheelRadius * 0.45f)); }
            Paths[Wheels] = ring.ToArray();
            for (int i = 0; i < 3; i++) Add(i, parts[i]);
            for (int i = 0; i < 4; i++) { int had = Pieces.Count; Add(Wheels, wheel[i]); if (Pieces.Count > had) WheelPaths.Add(Ring(Pieces[had].Box)); }
            Add(Shell, parts[Shell]);
        }

        Vector3[] Ring(Bounds b)
        {
            var o = new Vector3[25]; float x = Mathf.Sign(b.center.x) * (Mathf.Abs(b.center.x) + b.extents.x + 0.01f), r = Mathf.Min(b.extents.y, b.extents.z) * 0.45f;
            for (int i = 0; i < o.Length; i++) { float a = i / 24f * Mathf.PI * 2f; o[i] = new Vector3(x, b.center.y + Mathf.Cos(a) * r, b.center.z + Mathf.Sin(a) * r); }
            return o;
        }

        /// <summary>Triangles inside every plane and the rest. A triangle across a plane is cut along it.</summary>
        static void Split(List<V> v, Plane3[] planes, out List<V> inside, out List<V> outside)
        {
            outside = new List<V>(v.Count);
            var cur = v;
            var a = new List<V>(4); var b = new List<V>(4); var d = new float[3];
            foreach (var pl in planes)
            {
                var keep = new List<V>(cur.Count / 2);
                for (int i = 0; i < cur.Count; i += 3)
                {
                    int n = 0;
                    for (int k = 0; k < 3; k++) { d[k] = Vector3.Dot(cur[i + k].p, pl.n) - pl.d; if (d[k] >= 0f) n++; }
                    if (n == 3 || n == 0) { var to = n == 3 ? keep : outside; to.Add(cur[i]); to.Add(cur[i + 1]); to.Add(cur[i + 2]); continue; }
                    a.Clear(); b.Clear();
                    for (int k = 0; k < 3; k++)
                    {
                        int j = (k + 1) % 3; var p = cur[i + k];
                        (d[k] >= 0f ? a : b).Add(p);
                        if (d[k] >= 0f == d[j] >= 0f) continue;
                        var q = cur[i + j]; float u = d[k] / (d[k] - d[j]);
                        var m = new V { p = Vector3.Lerp(p.p, q.p, u), n = Vector3.Lerp(p.n, q.n, u).normalized, uv = Vector2.Lerp(p.uv, q.uv, u) };
                        a.Add(m); b.Add(m);
                    }
                    for (int k = 1; k + 1 < a.Count; k++) { keep.Add(a[0]); keep.Add(a[k]); keep.Add(a[k + 1]); }
                    for (int k = 1; k + 1 < b.Count; k++) { outside.Add(b[0]); outside.Add(b[k]); outside.Add(b[k + 1]); }
                }
                cur = keep;
            }
            inside = cur;
        }

        Vector3[] DoorPath(List<(Material m, List<V> v)> door, float side)
        {
            float top = 0.6f * Height, low = Sill + 0.05f, f = DoorFront - 0.04f, b = DoorBack + 0.04f;
            var pts = Line(new Vector2(f, top), new Vector2(f, low), new Vector2(b, low), new Vector2(b, top));
            var o = new Vector3[pts.Count]; float x = Half * 0.85f;
            for (int i = 0; i < o.Length; i++)
            {
                if (Surface(door, 2, 1, 0, side, pts[i], out float hit)) x = hit;
                o[i] = new Vector3(side * (x + 0.01f), pts[i].y, pts[i].x);
            }
            return o;
        }

        Vector3[] HoodPath(List<(Material m, List<V> v)> hood)
        {
            float w = 0.74f * Half, f = hoodFront - 0.03f, b = f - 0.3f;
            var pts = Line(new Vector2(-w, b), new Vector2(-w, f), new Vector2(w, f), new Vector2(w, b));
            var o = new Vector3[pts.Count]; float y = hoodFrontY;
            for (int i = 0; i < o.Length; i++)
            {
                if (Surface(hood, 0, 2, 1, 1f, pts[i], out float hit)) y = hit;
                o[i] = new Vector3(pts[i].x, y + 0.01f, pts[i].y);
            }
            return o;
        }

        static List<Vector2> Line(params Vector2[] c)
        {
            var o = new List<Vector2>();
            for (int i = 0; i + 1 < c.Length; i++)
            {
                int n = Mathf.Max(2, Mathf.CeilToInt((c[i + 1] - c[i]).magnitude / 0.06f));
                for (int k = 0; k < n; k++) o.Add(Vector2.Lerp(c[i], c[i + 1], k / (float)n));
            }
            o.Add(c[c.Length - 1]);
            return o;
        }

        /// <summary>The outermost surface over a point, looking along one axis (u and v are the other two).</summary>
        static bool Surface(List<(Material m, List<V> v)> part, int u, int w, int axis, float side, Vector2 at, out float hit)
        {
            hit = -1e6f;
            foreach (var (_, t) in part)
                for (int i = 0; i < t.Count; i += 3)
                {
                    Vector3 a = t[i].p, b = t[i + 1].p, c = t[i + 2].p;
                    float d = (b[w] - c[w]) * (a[u] - c[u]) + (c[u] - b[u]) * (a[w] - c[w]); if (Mathf.Abs(d) < 1e-9f) continue;
                    float k0 = ((b[w] - c[w]) * (at.x - c[u]) + (c[u] - b[u]) * (at.y - c[w])) / d;
                    float k1 = ((c[w] - a[w]) * (at.x - c[u]) + (a[u] - c[u]) * (at.y - c[w])) / d;
                    if (k0 < 0f || k1 < 0f || k0 + k1 > 1f) continue;
                    hit = Mathf.Max(hit, side * (a[axis] * k0 + b[axis] * k1 + c[axis] * (1f - k0 - k1)));
                }
            return hit > -1e5f;
        }

        void Add(int part, List<(Material m, List<V> v)> subs)
        {
            int count = 0; foreach (var s in subs) count += s.v.Count;
            if (count == 0) return;
            Vector3 lo = Vector3.one * 1e6f, hi = Vector3.one * -1e6f;
            foreach (var s in subs) foreach (var v in s.v) { lo = Vector3.Min(lo, v.p); hi = Vector3.Max(hi, v.p); }
            var center = (lo + hi) * 0.5f;
            var p = new List<Vector3>(count); var n = new List<Vector3>(count); var uv = new List<Vector2>(count);
            var mesh = new Mesh { name = "Cut " + part, indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var mats = new Material[subs.Count]; var tris = new List<int>[subs.Count];
            for (int s = 0; s < subs.Count; s++)
            {
                mats[s] = subs[s].m; tris[s] = new List<int>(subs[s].v.Count);
                foreach (var v in subs[s].v) { tris[s].Add(p.Count); p.Add(v.p - center); n.Add(v.n); uv.Add(v.uv); }
            }
            mesh.SetVertices(p); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(tris[s], s, false);
            mesh.RecalculateBounds();
            Pieces.Add(new Piece { Part = part, Mesh = mesh, Materials = mats, Center = center, Box = new Bounds(center, hi - lo) });
        }
    }
}
