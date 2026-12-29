// The motor under a raised hood: Matthew's V8 (Dec 29: "working on a better looking motor"), read from Resources as
// tools/cars/pack_motor.py wrote it, so the breakdown on the street and the chop shop show the same one.
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Game
{
    public static class MotorModel
    {
        static Mesh mesh; static Material skin; static Texture2D color, bump;
        /// <summary>Its size when it is one metre long.</summary>
        public static Vector3 Size { get; private set; }

        /// <summary>Have it ready before a hood goes up.</summary>
        public static bool Warm()
        {
            if (mesh != null && skin != null) return true;
            var data = Resources.Load<TextAsset>("motor-v8"); var lit = Shader.Find("Universal Render Pipeline/Lit"); if (data == null || lit == null) return false;
            var b = data.bytes; int n = BitConverter.ToInt32(b, 0), m = BitConverter.ToInt32(b, 4), at = 8;
            var f = new float[n * 8]; Buffer.BlockCopy(b, at, f, 0, f.Length * 4); at += f.Length * 4; var idx = new int[m]; Buffer.BlockCopy(b, at, idx, 0, m * 4);
            var v = new Vector3[n]; var nm = new Vector3[n]; var uv = new Vector2[n];
            for (int i = 0, k = 0; i < n; i++, k += 8) { v[i] = new Vector3(f[k], f[k + 1], f[k + 2]); nm[i] = new Vector3(f[k + 3], f[k + 4], f[k + 5]); uv[i] = new Vector2(f[k + 6], f[k + 7]); }
            mesh = new Mesh { name = "V8", indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, vertices = v, normals = nm, uv = uv }; mesh.SetTriangles(idx, 0); mesh.RecalculateTangents(); mesh.RecalculateBounds(); Size = mesh.bounds.size; mesh.UploadMeshData(true);
            color = Picture("motor-v8-color", false); bump = Picture("motor-v8-normal", true);
            skin = new Material(lit) { name = "V8" }; skin.SetTexture("_BaseMap", color); skin.SetColor("_BaseColor", Color.white); skin.SetFloat("_Smoothness", 0.42f); skin.SetFloat("_Metallic", 0.25f);
            if (bump != null) { skin.SetTexture("_BumpMap", bump); skin.SetFloat("_BumpScale", 1f); skin.EnableKeyword("_NORMALMAP"); }
            return true;
        }

        static Texture2D Picture(string name, bool linear)
        {
            var bytes = Resources.Load<TextAsset>(name); if (bytes == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGB24, true, linear) { name = name, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            if (!t.LoadImage(bytes.bytes, false)) { UnityEngine.Object.Destroy(t); return null; }
            t.Apply(true, true); return t;
        }

        /// <summary>One in a bay: its top at the given point, no longer, wider or deeper than there is room for. Null when it is not there.</summary>
        public static Transform Place(Transform parent, Vector3 top, float longest, float widest, float deepest)
        {
            if (!Warm()) return null;
            var go = new GameObject("V8 motor"); go.transform.SetParent(parent, false); go.transform.localPosition = top; go.transform.localScale = Vector3.one * Mathf.Min(longest, widest / Mathf.Max(0.1f, Size.x), deepest / Mathf.Max(0.1f, Size.y));
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = skin; r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
