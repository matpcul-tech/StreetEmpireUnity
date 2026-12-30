// Places the near curb cuts, gutter slots and sidewalk seams as instanced batches. Scale lives on the
// instance matrix so one mesh serves every copy. Draw distance is CurbDetail.Reach (45 m).
using System.Collections.Generic;
using System.IO;
using StreetEmpire.City;
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.EditorTools
{
    public static class CurbDetailBuilder
    {
        const string MeshDir = "Assets/Art/Meshes/CurbDetail";
        const string MatDir = "Assets/Art/Materials";

        public static CurbDetail Build(IList<PropBuilder.BlockInfo> blocks, Transform parent)
        {
            var go = new GameObject("Curb Detail");
            go.transform.SetParent(parent, false);
            var detail = go.AddComponent<CurbDetail>();
            var chip = Batch("curb-cut", MeshMerge.Save(CurbBuilder.Cut(0.014f), $"{MeshDir}/curb-cut.asset", compress: false), Mat("CurbCut", new Color32(0x45, 0x43, 0x40, 255), 0.05f));
            var slot = Batch("gutter-slot", Box(new Vector3(0.62f, 0.018f, 0.11f)), Mat("GutterSlot", new Color32(0x3a, 0x39, 0x37, 255), 0.08f));
            var seam = Batch("walk-seam", Box(new Vector3(1.35f, 0.012f, 0.035f)), Mat("WalkSeam", new Color32(0x4a, 0x48, 0x45, 255), 0.05f));
            var chips = new List<Matrix4x4>();
            var slots = new List<Matrix4x4>();
            var seams = new List<Matrix4x4>();
            var rng = new System.Random(4411);
            float Jit(float a) => (float)(rng.NextDouble() * 2 - 1) * a;
            foreach (var b in blocks)
            {
                for (int k = 0; k < 4; k++)
                {
                    Vector3 n = N(k), t = T(k);
                    var face = Quaternion.LookRotation(n, Vector3.up);
                    // no curb cuts, gutter slots or seams across a lot's driveway (the dice still roll, so the rest stays put)
                    float open = PropBuilder.Drive(b, k) ? PropBuilder.DriveHalf + 0.8f : 0f;
                    for (float s = -18f; s <= 18.01f; s += 2.4f)
                    {
                        // the cut between two lengths of curb, some worn wider. Loose blocks lay here before and read as litter hovering over the edge
                        float sc = 0.8f + (float)rng.NextDouble() * 0.6f;
                        var chipAt = Matrix4x4.TRS(b.center + n * CurbBuilder.Face + t * s, face, new Vector3(sc, 1f, 1f));
                        if (Mathf.Abs(s) >= open) chips.Add(chipAt);
                    }
                    for (float s = -17.5f; s <= 17.51f; s += 3.6f)
                    {
                        float sc = 0.9f + (float)rng.NextDouble() * 0.22f;
                        var at = b.center + n * (PropBuilder.CurbLine + 0.62f) + t * (s + Jit(0.18f));
                        at.y = 0.012f;
                        if (Mathf.Abs(s) >= open) slots.Add(Matrix4x4.TRS(at, face, new Vector3(sc, 1f, 1f)));
                    }
                    for (float s = -18f; s <= 18.01f; s += 3f)
                    {
                        float sc = 0.92f + (float)rng.NextDouble() * 0.18f;
                        var at = b.center + n * 20.55f + t * s;   // on the slab joint
                        at.y = PropBuilder.SidewalkTop + 0.006f;
                        if (Mathf.Abs(s) >= open) seams.Add(Matrix4x4.TRS(at, face * Quaternion.Euler(0f, 90f, 0f), new Vector3(sc, 1f, 1f)));
                    }
                }
            }
            chip.matrices = chips.ToArray();
            slot.matrices = slots.ToArray();
            seam.matrices = seams.ToArray();
            detail.batches = new[] { chip, slot, seam };
            Debug.Log($"[CurbDetailBuilder] {chips.Count} curb cuts, {slots.Count} gutter slots, {seams.Count} walk seams, 3 instanced batches, culled past {CurbDetail.Reach} m");
            return detail;
        }

        static Vector3 N(int k) => k switch { 0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.forward, _ => Vector3.back };
        static Vector3 T(int k) { var n = N(k); return new Vector3(-n.z, 0, n.x); }

        static PropBatch Batch(string name, Mesh mesh, Material mat)
        {
            if (mat != null && !mat.enableInstancing) { mat.enableInstancing = true; EditorUtility.SetDirty(mat); }
            var bs = mesh.bounds;
            return new PropBatch
            {
                name = name, lod0 = mesh, lod1 = null, materials = new[] { mat },
                lod1Distance = 999f, cullDistance = CurbDetail.Reach, castShadows = false, shadowDistance = 0f,
                center = bs.center, radius = bs.extents.magnitude, renderingLayers = 1,
            };
        }

        static Mesh Box(Vector3 size)
        {
            string path = $"{MeshDir}/{size.x:0.00}x{size.y:0.00}x{size.z:0.00}.asset";
            var have = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (have != null) return have;
            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
            float x = size.x * 0.5f, y = size.y * 0.5f, z = size.z * 0.5f;
            mesh.vertices = new[]
            {
                new Vector3(-x, -y, -z), new Vector3(x, -y, -z), new Vector3(x, y, -z), new Vector3(-x, y, -z),
                new Vector3(-x, -y, z), new Vector3(x, -y, z), new Vector3(x, y, z), new Vector3(-x, y, z),
            };
            mesh.triangles = new[]
            {
                0, 2, 1, 0, 3, 2, 1, 6, 5, 1, 2, 6, 5, 7, 4, 5, 6, 7, 4, 3, 0, 4, 7, 3, 3, 6, 2, 3, 7, 6, 4, 1, 5, 4, 0, 1,
            };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            Directory.CreateDirectory(MeshDir);
            return MeshMerge.Save(mesh, path, compress: false);
        }

        static Material Mat(string name, Color c, float smooth)
        {
            Directory.CreateDirectory(MatDir);
            string p = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
