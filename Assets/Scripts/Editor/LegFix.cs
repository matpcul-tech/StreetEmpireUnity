// Trousers that were modelled touching: the auto rig tied the cloth between the shins to both legs, so a stride pulled
// it out like a web (the detective, phone, build 5d41976). On a copy of the mesh, below a height, each half goes with
// its own leg only, the faces that ran across the middle are dropped, and the hole that leaves on the inside of each
// leg is closed with the cloth next to it. Only for the bodies listed: a skirt or a long coat belongs to both legs.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.EditorTools
{
    public static class LegFix
    {
        /// <summary>The bodies, and how high up the legs are told apart (a part of the body's height: under the crotch, or under the apron).</summary>
        public static readonly Dictionary<string, float> Cut = new() { ["det-f-1"] = 0.40f, ["worker-vendor-f-1"] = 0.27f };
        const float Fade = 0.04f, Below = 0.03f;
        static readonly Dictionary<string, Mesh> done = new();

        public static Mesh Apply(SkinnedMeshRenderer r, string key)
        {
            var src = r.sharedMesh; if (src == null || !Cut.TryGetValue(key, out float cut)) return src;
            if (done.TryGetValue(key, out var was) && was != null) return was;
            var mesh = Split(src, r.bones.Select(b => b != null ? b.name : "").ToArray(), cut, out int dropped, out int closed);
            if (mesh == null) { Debug.LogWarning($"[LegFix] {key}: no leg bones, left as it is"); return src; }
            System.IO.Directory.CreateDirectory("Assets/Art/Meshes/Characters");
            string path = $"Assets/Art/Meshes/Characters/{key}-legs-apart.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
            Debug.Log($"[LegFix] {key}: {dropped} faces across the middle dropped, {closed} put on the inside of the legs");
            return done[key] = mesh;
        }

        /// <summary>The height of each vertex as a part of the body, and which leg's side it is on.</summary>
        public static bool Sides(Mesh mesh, string[] bones, out float[] height, out bool[] left)
        {
            height = null; left = null; var bind = mesh.bindposes;
            int B(string n) => System.Array.FindIndex(bones, b => b.EndsWith(n)); Vector3 P(int i) => bind[i].inverse.GetColumn(3);
            int hips = B("Hips"), head = B("Head"), l = B("LeftLeg"), rr = B("RightLeg"); if (hips < 0 || head < 0 || l < 0 || rr < 0) return false;
            Vector3 up = (P(head) - P(hips)).normalized, mid = (P(l) + P(rr)) / 2f, side = Vector3.ProjectOnPlane(P(l) - P(rr), up).normalized;
            var v = mesh.vertices; var h = v.Select(p => Vector3.Dot(p, up)).ToArray(); float lo = h.Min(), tall = h.Max() - lo;
            height = h.Select(x => (x - lo) / tall).ToArray(); left = v.Select(p => Vector3.Dot(p - mid, side) > 0f).ToArray(); return true;
        }

        static bool OfLeg(string bone, string side) => bone.Contains(side) && (bone.Contains("Leg") || bone.Contains("Foot") || bone.Contains("Toe"));

        public static Mesh Split(Mesh src, string[] bones, float cut, out int dropped, out int closed)
        {
            dropped = closed = 0; if (!Sides(src, bones, out var h, out var left)) return null;
            int n = src.vertexCount; var v = src.vertices; var w = src.boneWeights;
            var twin = bones.Select(b => System.Array.IndexOf(bones, b.Contains("Left") ? b.Replace("Left", "Right") : b.Replace("Right", "Left"))).ToArray();

            // each half to its own leg
            for (int i = 0; i < n; i++)
            {
                float f = Mathf.Clamp01((cut - h[i]) / Fade); if (f <= 0f) continue;
                string other = left[i] ? "Right" : "Left"; var add = new Dictionary<int, float>(); void Add(int b, float a) { if (a > 0f) add[b] = add.TryGetValue(b, out float s) ? s + a : a; }
                foreach (var (b, a) in new[] { (w[i].boneIndex0, w[i].weight0), (w[i].boneIndex1, w[i].weight1), (w[i].boneIndex2, w[i].weight2), (w[i].boneIndex3, w[i].weight3) })
                    if (OfLeg(bones[b], other) && twin[b] >= 0) { Add(b, a * (1f - f)); Add(twin[b], a * f); } else Add(b, a);
                var top = add.OrderByDescending(x => x.Value).Take(4).ToList(); float sum = top.Sum(x => x.Value); if (sum <= 0f) continue;
                while (top.Count < 4) top.Add(new KeyValuePair<int, float>(0, 0f));
                w[i] = new BoneWeight { boneIndex0 = top[0].Key, weight0 = top[0].Value / sum, boneIndex1 = top[1].Key, weight1 = top[1].Value / sum, boneIndex2 = top[2].Key, weight2 = top[2].Value / sum, boneIndex3 = top[3].Key, weight3 = top[3].Value / sum };
            }

            // the faces across the middle
            float size = src.bounds.size.magnitude * 1e-5f; var ids = new Dictionary<Vector3Int, int>(); var id = new int[n];
            for (int i = 0; i < n; i++) { var k = Vector3Int.RoundToInt(v[i] / size); if (!ids.TryGetValue(k, out id[i])) id[i] = ids[k] = ids.Count; }
            var from = new List<int>(); for (int i = 0; i < n; i++) from.Add(i);   // what every vertex of the new mesh is a copy of
            var normal = new Dictionary<int, Vector3>(); var tris = new List<int>[src.subMeshCount];
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s); var keep = tris[s] = new List<int>(t.Length); var touched = new HashSet<int>();
                for (int i = 0; i < t.Length; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2];
                    if ((left[a] != left[b] || left[a] != left[c]) && Mathf.Max(h[a], h[b], h[c]) < cut - Below) { dropped++; touched.Add(id[a]); touched.Add(id[b]); touched.Add(id[c]); }
                    else { keep.Add(a); keep.Add(b); keep.Add(c); }
                }
                // the rims they leave, as loops, and each loop closed from the top down: one side joined to the other at equal height
                var edges = new Dictionary<(int, int), int>();
                for (int i = 0; i < keep.Count; i += 3) for (int k = 0; k < 3; k++) edges[(id[keep[i + k]], id[keep[i + (k + 1) % 3]])] = keep[i + k];
                var next = new Dictionary<int, (int to, int at)>(); foreach (var e in edges) if (!edges.ContainsKey((e.Key.Item2, e.Key.Item1))) next[e.Key.Item1] = (e.Key.Item2, e.Value);
                var seen = new HashSet<int>();
                foreach (int start in next.Keys.Where(touched.Contains).ToList())
                {
                    if (seen.Contains(start)) continue; var loop = new List<int>(); int c = start;
                    while (next.ContainsKey(c) && seen.Add(c)) { loop.Add(next[c].at); c = next[c].to; }
                    if (c != start || loop.Count < 3) continue;
                    int top = loop.IndexOf(loop.OrderByDescending(x => h[x]).First()); loop = loop.Skip(top).Concat(loop.Take(top)).ToList();
                    int low = loop.IndexOf(loop.OrderBy(x => h[x]).First()); var A = loop.Take(low + 1).ToList(); var B = new List<int> { loop[0] }; for (int i = loop.Count - 1; i >= low; i--) B.Add(loop[i]);
                    var copy = new Dictionary<int, int>(); foreach (int x in loop) { copy[x] = from.Count; from.Add(x); }
                    int p = 0, q = 0; var add = new List<int>();
                    while (p < A.Count - 1 || q < B.Count - 1)
                    {
                        int x, y, z;
                        if (q >= B.Count - 1 || p < A.Count - 1 && h[A[p + 1]] >= h[B[q + 1]]) { x = copy[A[p + 1]]; y = copy[A[p]]; z = copy[B[q]]; p++; }
                        else { x = copy[B[q]]; y = copy[B[q + 1]]; z = copy[A[p]]; q++; }
                        if (x != y && y != z && x != z) { add.Add(x); add.Add(y); add.Add(z); }
                    }
                    var face = Vector3.zero; for (int i = 0; i < add.Count; i += 3) { var o = v[from[add[i]]]; face += Vector3.Cross(v[from[add[i + 1]]] - o, v[from[add[i + 2]]] - o); }
                    foreach (int x in copy.Values) normal[x] = face.normalized;
                    keep.AddRange(add); closed += add.Count / 3;
                }
            }

            // the new mesh: the old vertices, then the copies round the holes, all in the color of the cloth next to them
            T[] Of<T>(T[] was) => was == null || was.Length != n ? null : from.Select(i => was[i]).ToArray();
            var mesh = new Mesh { name = src.name + " (legs apart)", indexFormat = src.indexFormat, vertices = Of(v) };
            var nor = Of(src.normals); if (nor != null) { foreach (var x in normal) nor[x.Key] = x.Value; mesh.normals = nor; }
            var tan = Of(src.tangents); if (tan != null) mesh.tangents = tan; var uv = Of(src.uv); if (uv != null) mesh.uv = uv; var col = Of(src.colors32); if (col != null) mesh.colors32 = col;
            mesh.boneWeights = Of(w); mesh.bindposes = src.bindposes; mesh.subMeshCount = tris.Length; for (int s = 0; s < tris.Length; s++) mesh.SetTriangles(tris[s], s); mesh.RecalculateBounds(); return mesh;
        }
    }
}
