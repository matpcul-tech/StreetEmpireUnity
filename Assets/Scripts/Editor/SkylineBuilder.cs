// The skyline past the freeway (Matthew, Dec 29, his texture kit: asset-handoff/2026-12-29, skyline/README-v2.md): a downtown to the
// north, tall in the middle, with setbacks, podiums, stepped crowns and three landmark towers with spires and red lights; lower
// blocks round the other sides. Built here as plain boxes, one mesh a side, so it is a few thousand triangles and a dozen draws.
// Each facade lies on the walls in metres (about 3.6 m a floor), and each tower starts it at another floor and bay, so the lit windows differ.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

namespace StreetEmpire.EditorTools
{
    public static class SkylineBuilder
    {
        // name, floors and metres to one tile, smooth, metal
        static readonly (string name, int floors, float tile, float smooth, float metal)[] Faces =
        {
            ("glass_blue", 7, 25.2f, 0.75f, 0.2f), ("glass_bronze", 4, 14.4f, 0.75f, 0.2f), ("glass_green", 5, 18f, 0.75f, 0.2f), ("steel_dark", 7, 25.2f, 0.7f, 0.2f), ("dark_glass", 10, 36f, 0.75f, 0.2f),
            ("concrete_office", 5, 18f, 0.2f, 0f), ("concrete_highrise", 12, 43.2f, 0.2f, 0f), ("stone_fin", 12, 43.2f, 0.2f, 0f), ("brick_pier", 12, 43.2f, 0.2f, 0f), ("residential_balcony", 8, 28.8f, 0.2f, 0f), ("residential_brick", 8, 28.8f, 0.2f, 0f),
        };
        const int Roof = 11, Ground = 12, Metal = 13, Kinds = 14;
        /// <summary>The materials whose windows come up with the night.</summary>
        public static readonly List<Material> Lit = new();

        sealed class Side
        {
            public readonly List<Vector3> v = new(), n = new(); public readonly List<Vector2> uv = new(); public readonly List<int>[] tri = new List<int>[Kinds];
            public Side() { for (int i = 0; i < Kinds; i++) tri[i] = new List<int>(); }
            public void Quad(int kind, Vector3 at, Vector3 along, Vector3 up, Vector2 uv0, Vector2 size)
            {
                int k = v.Count; var normal = Vector3.Cross(up, along).normalized; v.Add(at); v.Add(at + along); v.Add(at + up); v.Add(at + along + up); for (int i = 0; i < 4; i++) n.Add(normal);
                uv.Add(uv0); uv.Add(uv0 + new Vector2(size.x, 0f)); uv.Add(uv0 + new Vector2(0f, size.y)); uv.Add(uv0 + size); tri[kind].AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            /// <summary>A box standing on y0, its walls in a facade and its top in gravel.</summary>
            public void Box(int face, Vector3 c, Quaternion turn, float w, float d, float y0, float h, Vector2 start)
            {
                Vector3 X = turn * Vector3.right, Z = turn * Vector3.forward, up = Vector3.up * h; float t = face < Faces.Length ? Faces[face].tile : 6f; c.y = y0;
                void Wall(Vector3 a, Vector3 along, float len, float shift) => Quad(face, a, along * len, up, start + new Vector2(shift, y0 / t), new Vector2(len / t, h / t));
                Wall(c - X * w / 2 - Z * d / 2, X, w, 0f); Wall(c + X * w / 2 - Z * d / 2, Z, d, 0.37f); Wall(c + X * w / 2 + Z * d / 2, -X, w, 0.61f); Wall(c - X * w / 2 + Z * d / 2, -Z, d, 0.83f);
                Quad(face == Metal ? Metal : Roof, c + up - X * w / 2 - Z * d / 2, X * w, Z * d, Vector2.zero, new Vector2(w / 8f, d / 8f));
            }
        }

        static Material Skin(string name, float smooth, float metal, Color plain)
        {
            Directory.CreateDirectory("Assets/Art/Materials/Props"); string path = $"Assets/Art/Materials/Props/edge-sky-{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(name == "city_ground" ? "Universal Render Pipeline/Lit" : "StreetEmpire/Skyline");   // the ground goes into the haze like the town's
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); } else m.shader = shader;
            Texture2D T(string part) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Textures/Props/edge-sky__{name}_{part}.jpg"); var color = T("basecolor"); var glow = T("emission");
            m.SetTexture("_BaseMap", color); m.SetColor("_BaseColor", color != null ? Color.white : plain); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            // street views sit inside the day haze: keep more of the facade and the lit windows than the raw fog would
            if (name != "city_ground") { m.SetFloat("_Clear", 0.66f); m.SetFloat("_Carry", 0.84f); }
            if (name != "city_ground") m.SetColor("_EmissionColor", Color.black);
            if (glow != null) { m.SetTexture("_EmissionMap", glow); m.SetColor("_EmissionColor", Color.black); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; Lit.Add(m); }
            m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
        }

        /// <summary>All of it, round a town that ends at these streets; clear is how far out the freeway's outer edge is.</summary>
        public static void Build(float x0, float x1, float z0, float z1, float clear, Transform parent)
        {
            Lit.Clear(); var mats = new Material[Kinds]; for (int i = 0; i < Faces.Length; i++) mats[i] = Skin(Faces[i].name, Faces[i].smooth, Faces[i].metal, Color.gray);
            mats[Roof] = Skin("rooftop_gravel", 0.1f, 0f, Color.gray); mats[Ground] = Skin("city_ground", 0.1f, 0f, Color.gray); mats[Metal] = Skin("metal", 0.35f, 0f, new Color(0.36f, 0.38f, 0.41f));
            var rand = new System.Random(1229); float R() => (float)rand.NextDouble(); float Between(float a, float b) => Mathf.Lerp(a, b, R()); var root = new GameObject("Skyline").transform; root.SetParent(parent, false); var tips = new List<Vector3>();
            var mid = new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f); float hx = (x1 - x0) / 2f + clear, hz = (z1 - z0) / 2f + clear;
            int[] glassy = { 0, 1, 2, 3, 4, 4, 0, 2, 7, 8, 6 }, sober = { 5, 6, 7, 8, 9, 10, 9, 10, 7, 5, 2, 3 };

            void Tower(Side s, Vector3 c, Quaternion turn, float w, float d, float h, int face, int shape)
            {
                // whole floors, and the picture begun at another floor and another place along it
                h = Mathf.Max(3, Mathf.Round(h / 3.6f)) * 3.6f; var start = new Vector2(rand.Next(8) * 0.125f, rand.Next(Faces[face].floors) / (float)Faces[face].floors); float y = 0f, tw = w, td = d;
                void Tier(float share, float narrow, int with) { float th = Mathf.Max(1, Mathf.Round(h * share / 3.6f)) * 3.6f; s.Box(with, c, turn, tw, td, y, th, start); y += th; tw *= narrow; td *= narrow; }
                if (shape == 1) { int foot = sober[rand.Next(sober.Length)]; float bw = tw, bd = td; tw *= 1.3f; td *= 1.3f; Tier(0.13f, 1f, foot); tw = bw; td = bd; Tier(0.87f, 1f, face); }
                else if (shape == 2) { Tier(0.6f, 0.84f, face); Tier(0.4f, 1f, face); }
                else if (shape == 3) { Tier(0.45f, 0.86f, face); Tier(0.3f, 0.82f, face); Tier(0.25f, 1f, face); }
                else if (shape == 4) { Tier(0.52f, 0.84f, face); Tier(0.24f, 0.8f, face); Tier(0.14f, 0.7f, face); Tier(0.1f, 1f, face); }
                else Tier(1f, 1f, face);
                if (shape == 4)
                {
                    float up = h * 0.17f; s.Box(Metal, c, turn, 1.5f, 1.5f, y, up * 0.55f, Vector2.zero); s.Box(Metal, c, turn, 0.7f, 0.7f, y + up * 0.55f, up * 0.45f, Vector2.zero); tips.Add(new Vector3(c.x, y + up, c.z)); return;
                }
                // a plant room, and now and then a tank beside it
                s.Box(Metal, c + turn * new Vector3((R() - 0.5f) * tw * 0.3f, 0f, (R() - 0.5f) * td * 0.3f), turn, tw * Between(0.25f, 0.42f), td * Between(0.25f, 0.42f), y, Between(2.4f, 4.4f), Vector2.zero);
                if (R() < 0.35f) s.Box(Metal, c + turn * new Vector3(tw * 0.32f, 0f, -td * 0.3f), turn, 2.4f, 2.4f, y, 2.6f, Vector2.zero);
            }

            foreach (var (name, n, half, span) in new[] { ("north", Vector3.forward, hz, hx), ("south", Vector3.back, hz, hx), ("east", Vector3.right, hx, hz), ("west", Vector3.left, hx, hz) })
            {
                var s = new Side(); var along = new Vector3(n.z, 0f, -n.x); bool downtown = name == "north"; float grid = downtown ? 42f : 50f; int rows = downtown ? 5 : 2, wide = Mathf.CeilToInt((span + (downtown ? 60f : 90f)) / grid);
                // the three landmarks stand first, and the others leave them room
                var taken = new List<Vector3>();
                if (downtown) foreach (var (at, row, h, w, face) in new[] { (-64f, 2, 176f, 34f, 0), (6f, 1, 196f, 31f, 6), (74f, 2, 206f, 33f, 4) }) { var c = mid + n * (half + 34f + row * grid) + along * at; taken.Add(c); Tower(s, c, Quaternion.LookRotation(n), w, w, h, face, 4); }
                for (int row = 0; row < rows; row++) for (int i = -wide; i <= wide; i++)
                {
                    float a = i * grid + (R() - 0.5f) * 10f + (row % 2 == 0 ? 0f : grid * 0.5f); var c = mid + n * (half + 34f + row * grid + (R() - 0.5f) * 8f) + along * a; if (taken.Exists(t => (t - c).magnitude < 34f)) continue; if (!downtown && R() < 0.16f) continue;
                    // downtown rises to its middle and to the back; elsewhere the town just goes on
                    float hill = Mathf.Exp(-Mathf.Pow(a / 135f, 2f)), h = downtown ? Between(0.72f, 1.18f) * (30f + 22f * row * (0.3f + 0.7f * hill) + (62f + 12f * row) * hill) : Between(0.6f, 1.5f) * (row == 0 ? 24f : 42f);
                    int face = downtown && row > 0 ? glassy[rand.Next(glassy.Length)] : sober[rand.Next(sober.Length)]; float w = Between(19f, downtown ? 30f : 34f), d = Between(19f, 30f); int shape = h > 95f ? rand.Next(1, 4) : h > 45f ? rand.Next(0, 3) : 0;
                    Tower(s, c, Quaternion.LookRotation(n) * Quaternion.Euler(0f, (R() - 0.5f) * 5f, 0f), w, d, h, face, shape);
                }
                // the streets and roofs between them, seen from high up
                float len = span + (downtown || name == "south" ? 380f : 0f); s.Quad(Ground, mid + n * half - along * len + Vector3.up * 0.25f, along * len * 2f, n * 380f, Vector2.zero, new Vector2(len * 2f / 320f, 380f / 320f));
                Put(name, s);
            }
            // corner lots between the four sides, so the outer grass does not show through
            {
                var s = new Side();
                void Corner(Vector3 at, Vector3 along, Vector3 outward)
                {
                    s.Quad(Ground, at + Vector3.up * 0.25f, along, outward, new Vector2(at.x / 320f, at.z / 320f), new Vector2(along.magnitude / 320f, outward.magnitude / 320f));
                }
                Corner(mid + new Vector3(hx, 0f, hz), Vector3.right * 380f, Vector3.forward * 380f);
                Corner(mid + new Vector3(-hx, 0f, hz), Vector3.forward * 380f, Vector3.left * 380f);
                Corner(mid + new Vector3(hx, 0f, -hz), Vector3.back * 380f, Vector3.right * 380f);
                Corner(mid + new Vector3(-hx, 0f, -hz), Vector3.left * 380f, Vector3.back * 380f);
                Put("corners", s);
            }
            // red lights on the three spires
            var lamp = Skin("beacon", 0f, 0f, Color.black); lamp.SetColor("_EmissionColor", new Color(5f, 0.35f, 0.25f)); lamp.SetFloat("_Carry", 1f); EditorUtility.SetDirty(lamp);
            var beacons = root.gameObject.AddComponent<City.SkylineBeacons>(); var rs = new List<Renderer>();
            foreach (var t in tips)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); g.name = "Aircraft light"; Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(root, false); g.transform.position = t; g.transform.localScale = Vector3.one * 2.6f;
                var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = lamp; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; rs.Add(r);
            }
            beacons.lamps = rs.ToArray();

            void Put(string name, Side s)
            {
                var mesh = new Mesh { name = "skyline-" + name, indexFormat = s.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; mesh.SetVertices(s.v); mesh.SetNormals(s.n); mesh.SetUVs(0, s.uv);
                var use = new List<Material>(); var lists = new List<List<int>>(); for (int i = 0; i < Kinds; i++) if (s.tri[i].Count > 0) { use.Add(mats[i]); lists.Add(s.tri[i]); }
                mesh.subMeshCount = lists.Count; for (int i = 0; i < lists.Count; i++) mesh.SetTriangles(lists[i], i, false); mesh.RecalculateBounds(); mesh = MeshMerge.Save(mesh, $"Assets/Art/Meshes/Props/skyline-{name}.asset", compress: false);
                var go = new GameObject("Skyline " + name); go.transform.SetParent(root, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = use.ToArray(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; go.isStatic = true;
                Debug.Log($"[Skyline] {name}: {s.v.Count / 2} triangles, {use.Count} materials");
            }
        }
    }
}
