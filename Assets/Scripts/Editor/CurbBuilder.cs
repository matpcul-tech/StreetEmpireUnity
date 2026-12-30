// The sidewalk ring and its curb, one piece per block side so the lamps light each side on its own. The curb is one
// solid shape swept round the block: flat on top level with the walk, a rounded edge, a face down to the road, and a
// turn at each corner. It was a box 2 cm lower than the walk with a pale stripe painted beside it, meeting its
// neighbor in a sharp point (phone, build 2f947fe: "what happened his stance and the curb").
using System.Collections.Generic;
using UnityEngine;

namespace StreetEmpire.EditorTools
{
    public static class CurbBuilder
    {
        /// <summary>Meters from the block's center: where the walk begins, the curb's back edge, and its face.</summary>
        public const float Inner = 19f, Back = 21.8f, Face = 22.15f;
        /// <summary>The corner's radius at the face. More than this and the street name post at 21.75 m would stand in the air.</summary>
        public const float Radius = 1f;
        const float Bend = Face - Radius, Edge = 0.06f, Top = PropBuilder.SidewalkTop;
        const int Steps = 6;   // to half a corner
        static readonly string[] Side = { "E", "W", "N", "S" };

        /// <summary>The curb's shape from its back edge to the road: distance out, height, and the way that part faces.</summary>
        static readonly (float d, float y, float outN, float upN)[] Profile =
        {
            (Back, Top, 0f, 1f), (Face - Edge, Top, 0f, 1f),
            (Face - Edge * 0.5f, Top - Edge * 0.134f, 0.5f, 0.866f), (Face - Edge * 0.134f, Top - Edge * 0.5f, 0.866f, 0.5f),
            (Face, Top - Edge, 0.993f, 0.12f), (Face + 0.02f, 0f, 0.993f, 0.12f),
        };

        public static void Build(Transform block, Vector3 center, Material walk, Material curb, float walkMeters)
        {
            for (int k = 0; k < 4; k++)
            {
                Vector3 n = k switch { 0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.forward, _ => Vector3.back }, t = new(-n.z, 0f, n.x);
                Walk($"Sidewalk {Side[k]}", block, center, n, t, walk, walkMeters);
                Curb($"Curb {Side[k]}", block, center, n, t, curb);
            }
            Floor(block, center);
        }

        /// <summary>One side's line at this distance out, from the middle of one corner to the middle of the next.</summary>
        static List<(Vector3 at, Vector3 face)> Line(Vector3 n, Vector3 t, float d, int along = 8)
        {
            var line = new List<(Vector3, Vector3)>(); float r = d - Bend;
            void Turn(float side, float deg) { var f = n * Mathf.Cos(deg * Mathf.Deg2Rad) + t * (side * Mathf.Sin(deg * Mathf.Deg2Rad)); line.Add((n * Bend + t * (side * Bend) + f * r, f)); }
            for (int i = 0; i <= Steps; i++) Turn(-1f, 45f - 45f * i / Steps);
            for (int i = 1; i < along; i++) line.Add((n * d + t * Mathf.Lerp(-Bend, Bend, i / (float)along), n));
            for (int i = 0; i <= Steps; i++) Turn(1f, 45f * i / Steps);
            return line;
        }

        static void Walk(string name, Transform block, Vector3 center, Vector3 n, Vector3 t, Material m, float meters)
        {
            var shape = new Shape(); var line = Line(n, t, Back);
            foreach (var (at, _) in line)
            {
                // each point out at the curb has one across from it on the inner edge
                var inner = n * Inner + t * Mathf.Clamp(Vector3.Dot(at, t), -Inner, Inner);
                foreach (var p in new[] { inner, at }) { var q = p + Vector3.up * Top; var w = q + center; shape.Add(q, Vector3.up, new Vector2(w.x, w.z) / meters); }
            }
            shape.Strip(line.Count, 2); shape.Put(name, block, center, m);
        }

        static void Curb(string name, Transform block, Vector3 center, Vector3 n, Vector3 t, Material m)
        {
            var shape = new Shape(); var lines = new List<List<(Vector3 at, Vector3 face)>>(); foreach (var p in Profile) lines.Add(Line(n, t, p.d));
            // the texture is the walk's paving: the map keeps to one row of it, so its joints fall every 1.2 m along the curb,
            // counted from the middle of the side
            float run = 0f; for (int i = 1; i < lines[^1].Count; i++) run -= Vector3.Distance(lines[^1][i].at, lines[^1][i - 1].at) * 0.5f;
            for (int i = 0; i < lines[0].Count; i++)
            {
                if (i > 0) run += Vector3.Distance(lines[^1][i].at, lines[^1][i - 1].at);
                float across = 0f;
                for (int j = 0; j < Profile.Length; j++)
                {
                    var p = Profile[j]; if (j > 0) across += Vector2.Distance(new Vector2(p.d, p.y), new Vector2(Profile[j - 1].d, Profile[j - 1].y));
                    shape.Add(lines[j][i].at + Vector3.up * p.y, (lines[j][i].face * p.outN + Vector3.up * p.upN).normalized, new Vector2(run / 3.6f, 0.02f + across * 0.24f));
                }
            }
            shape.Strip(lines[0].Count, Profile.Length); shape.Put(name, block, center, m);
        }

        /// <summary>The saw cut between two lengths of curb: a dark line over the top and down the face, 1.6 mm proud of it.</summary>
        public static Mesh Cut(float wide)
        {
            var shape = new Shape();
            foreach (float s in new[] { -0.5f, 0.5f })
                foreach (var p in Profile) { var nn = new Vector3(0f, p.upN, p.outN); shape.Add(new Vector3(s * wide, p.y, p.d - Face) + nn * 0.0016f, nn, Vector2.zero); }
            shape.Strip(2, Profile.Length); return shape.Make("curb-cut");
        }

        /// <summary>What is stood on: the same outline, so nobody stands on air past a rounded corner.</summary>
        static void Floor(Transform block, Vector3 center)
        {
            const string path = "Assets/Art/Meshes/Streets/SidewalkFloor.asset";
            var mesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null || floorOf != Radius)
            {
                var v = new List<Vector3>(); var tri = new List<int>(); const float Out = Bend + Radius - 0.15f;
                foreach (var (n, t) in new[] { (Vector3.right, Vector3.forward), (Vector3.forward, Vector3.left), (Vector3.left, Vector3.back), (Vector3.back, Vector3.right) })
                    for (int i = 0; i <= Steps; i++)
                    {
                        // the corner between this side and the next
                        float a = 90f * i / Steps * Mathf.Deg2Rad; var p = n * Bend + t * Bend + (n * Mathf.Cos(a) + t * Mathf.Sin(a)) * (Out - Bend);
                        v.Add(p + Vector3.up * Top); v.Add(p);
                    }
                int c = v.Count / 2;
                for (int i = 0; i < c; i++) { int a = i * 2, b = (i + 1) % c * 2; tri.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 }); if (i > 0 && i < c - 1) tri.AddRange(new[] { 0, b, a, 1, a + 1, b + 1 }); }
                mesh = new Mesh { name = "SidewalkFloor" }; mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                mesh = MeshMerge.Save(mesh, path, compress: false); floorOf = Radius;
            }
            var go = new GameObject("Sidewalk"); go.transform.SetParent(block, true); go.transform.position = center;
            var col = go.AddComponent<MeshCollider>(); col.convex = true; col.sharedMesh = mesh;
        }
        static float floorOf;

        class Shape
        {
            readonly List<Vector3> v = new(), n = new(); readonly List<Vector2> uv = new(); readonly List<int> tri = new();
            public void Add(Vector3 at, Vector3 face, Vector2 map) { v.Add(at); n.Add(face); uv.Add(map); }
            /// <summary>Faces between `rows` rows of `across` points, each wound to the side its points face.</summary>
            public void Strip(int rows, int across)
            {
                for (int i = 0; i + 1 < rows; i++)
                    for (int j = 0; j + 1 < across; j++)
                    {
                        int a = i * across + j, b = a + 1, c = a + across, d = c + 1;
                        foreach (var (x, y, z) in new[] { (a, c, b), (b, c, d) })
                        {
                            var cross = Vector3.Cross(v[y] - v[x], v[z] - v[x]); if (cross.sqrMagnitude < 1e-12f) continue;
                            bool front = Vector3.Dot(cross, n[x] + n[y] + n[z]) > 0f; tri.Add(x); tri.Add(front ? y : z); tri.Add(front ? z : y);
                        }
                    }
            }
            public Mesh Make(string name) { var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateTangents(); m.RecalculateBounds(); return m; }
            public void Put(string name, Transform block, Vector3 at, Material mat)
            {
                var go = new GameObject(name); go.transform.SetParent(block, true); go.transform.position = at;
                go.AddComponent<MeshFilter>().sharedMesh = Make(name); go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }
    }
}
