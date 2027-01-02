// The big things in the job scenes: Matthew's stretcher, interview table and chair (Dec 29), read from Resources as
// tools/props/pack_prop.py wrote them: in metres, standing on the floor. A scene keeps its plain blocks when one is not there.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Game
{
    public static class PropModel
    {
        static readonly Dictionary<string, (Mesh mesh, Material skin)> ready = new(); static readonly Dictionary<string, Material> skins = new();
        // the small things (tools/props/tools_kit.py) share one set of pictures a kit
        static readonly string[] Medical = { "splint", "splint-straps", "splint-loose", "wrap", "gauze", "pad", "bvm-mask", "bvm-bag", "glucose", "coldpack", "pillow", "paddle", "monitor", "drip", "torch", "reader", "ticket", "bills", "casefile", "recorder", "charge" };
        static readonly string[] Roadside = { "toolbox", "jack", "lugwrench", "wrench", "lugnut", "rotor", "battery", "radiator", "radcap", "neck", "hose", "charger", "clamp-red", "clamp-black", "jug", "tank", "impact", "jackstand" };
        static readonly string[] Clues = { "glove", "lock", "wallet", "cap", "phone", "sleeve", "bumper", "headlight", "print-boot", "print-sneaker", "print-dress", "camtape", "lockerkey", "spraycan", "stencil", "carton", "slip", "marker1", "marker2", "marker3", "marker4", "marker5", "marker6", "marker7", "marker8" };
        static readonly bool[] warmed = new bool[2];
        static string Skin(string name) => !name.StartsWith("tool-") ? name : Array.IndexOf(Roadside, name.Substring(5)) >= 0 ? "kit-road" : Array.IndexOf(Clues, name.Substring(5)) >= 0 ? "kit-case" : "kit-ems";

        /// <summary>Have a whole kit ready: the medical and police things, or the roadside and shop ones.</summary>
        public static void WarmKit(bool road) { if (skins.TryGetValue(road ? "kit-road" : "kit-ems", out var on) && on != null && warmed[road ? 1 : 0]) return; warmed[road ? 1 : 0] = true; foreach (var n in road ? Roadside : Medical) Warm("tool-" + n); }

        /// <summary>Have one ready before its scene opens.</summary>
        public static bool Warm(string name)
        {
            if (ready.TryGetValue(name, out var have) && have.mesh != null && have.skin != null) return true;
            var data = Resources.Load<TextAsset>("prop-" + name); var lit = Shader.Find("Universal Render Pipeline/Lit"); if (data == null || lit == null) return false;
            var b = data.bytes; int n = BitConverter.ToInt32(b, 0), m = BitConverter.ToInt32(b, 4), at = 8;
            var f = new float[n * 8]; Buffer.BlockCopy(b, at, f, 0, f.Length * 4); at += f.Length * 4; var idx = new int[m]; Buffer.BlockCopy(b, at, idx, 0, m * 4);
            var v = new Vector3[n]; var nm = new Vector3[n]; var uv = new Vector2[n];
            for (int i = 0, k = 0; i < n; i++, k += 8) { v[i] = new Vector3(f[k], f[k + 1], f[k + 2]); nm[i] = new Vector3(f[k + 3], f[k + 4], f[k + 5]); uv[i] = new Vector2(f[k + 6], f[k + 7]); }
            var mesh = new Mesh { name = "prop " + name, vertices = v, normals = nm, uv = uv }; mesh.SetTriangles(idx, 0); mesh.RecalculateTangents(); mesh.RecalculateBounds(); mesh.UploadMeshData(true);
            ready[name] = (mesh, Dress(Skin(name), lit)); return true;
        }

        static Material Dress(string name, Shader lit)
        {
            if (skins.TryGetValue(name, out var worn) && worn != null) return worn;
            var skin = new Material(lit) { name = "prop " + name }; skin.SetTexture("_BaseMap", Picture(name, "color", false)); skin.SetColor("_BaseColor", Color.white); skin.SetFloat("_Smoothness", 0.4f); skin.SetFloat("_Metallic", 0f);
            var bump = Picture(name, "normal", true); if (bump != null) { skin.SetTexture("_BumpMap", bump); skin.SetFloat("_BumpScale", 1f); skin.EnableKeyword("_NORMALMAP"); }
            var gloss = Picture(name, "gloss", true); if (gloss != null) { skin.SetTexture("_MetallicGlossMap", gloss); skin.SetFloat("_Smoothness", 0.9f); skin.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            skins[name] = skin; return skin;
        }

        static Texture2D Picture(string name, string part, bool linear)
        {
            var bytes = Resources.Load<TextAsset>($"prop-{name}-{part}"); if (bytes == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGB24, true, linear) { name = $"prop {name} {part}", filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            if (!t.LoadImage(bytes.bytes, false)) { UnityEngine.Object.Destroy(t); return null; }
            if (!linear) t.Compress(false);   // a sixth of the memory
            t.Apply(linear, true); return t;
        }

        /// <summary>One standing on the floor there. Null when it is not there to stand.</summary>
        public static Transform Place(string name, Transform parent, Vector3 at, float yaw = 0f)
        {
            if (!Warm(name)) return null;
            var go = new GameObject("Prop " + name); go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = ready[name].mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = ready[name].skin; r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true;
            return go.transform;
        }

        /// <summary>One of the small things, turned as asked. Null when it is not there.</summary>
        public static Transform Tool(string name, Transform parent, Vector3 at, Quaternion? turn = null) { var t = Place("tool-" + name, parent, at); if (t != null && turn.HasValue) t.localRotation = turn.Value; return t; }
    }
}
