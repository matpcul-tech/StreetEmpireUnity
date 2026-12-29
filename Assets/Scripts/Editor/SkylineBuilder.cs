// Distant downtown past the freeway wall: photoreal facade kit, setback towers, city ground, night lights.
// Low poly scenery only. No colliders, no shadow casting, drawn through the prop instancer.
using System.Collections.Generic;
using System.IO;
using StreetEmpire.City;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.EditorTools
{
    public static partial class PropBuilder
    {
        const string SkyTex = "Assets/Art/Textures/Skyline";
        const float FloorM = 3.6f;
        const float GroundTile = 320f;
        const float RoofTile = 8f;

        struct Facade
        {
            public string name;
            public float tile;
            public bool glass;
        }

        static readonly Facade[] Facades =
        {
            new Facade { name = "glass_blue", tile = 25.2f, glass = true },
            new Facade { name = "glass_bronze", tile = 14.4f, glass = true },
            new Facade { name = "glass_green", tile = 18.0f, glass = true },
            new Facade { name = "steel_dark", tile = 25.2f, glass = true },
            new Facade { name = "dark_glass", tile = 36.0f, glass = true },
            new Facade { name = "concrete_office", tile = 18.0f, glass = false },
            new Facade { name = "concrete_highrise", tile = 43.2f, glass = false },
            new Facade { name = "stone_fin", tile = 43.2f, glass = false },
            new Facade { name = "brick_pier", tile = 43.2f, glass = false },
            new Facade { name = "residential_balcony", tile = 28.8f, glass = false },
            new Facade { name = "residential_brick", tile = 28.8f, glass = false },
        };

        /// <summary>Build the distant downtown around the town. Called from Edge after the freeway.</summary>
        static void Skyline(float[] xs, float[] zs, Vector3 mid, Transform parent)
        {
            var root = new GameObject("Distant Downtown").transform; root.SetParent(parent, false);
            var mats = MakeSkylineMaterials();
            foreach (var m in mats.windows) if (m && !EmissiveMaterials.Contains(m)) EmissiveMaterials.Add(m);
            if (mats.ground && !EmissiveMaterials.Contains(mats.ground)) EmissiveMaterials.Add(mats.ground);
            if (mats.crown && !EmissiveMaterials.Contains(mats.crown)) EmissiveMaterials.Add(mats.crown);
            if (mats.beacon && !EmissiveMaterials.Contains(mats.beacon)) EmissiveMaterials.Add(mats.beacon);

            float x0 = Mathf.Min(xs), x1 = Mathf.Max(xs), z0 = Mathf.Min(zs), z1 = Mathf.Max(zs);
            // freeway sits 40 m out from the outer streets; city ground starts just past its outer face
            const float FreewayOut = 40f;
            CityGround(root, mid, x0 - FreewayOut - 10f, x1 + FreewayOut + 10f, z0 - FreewayOut - 10f, z1 + FreewayOut + 10f, mats.ground);

            var roofGravel = mats.roofGravel;
            var roofMem = mats.roofMembrane;
            var archetypes = new List<(PropBatch batch, float radius, float height, int band)>();
            // band 0 front masonry and residential, 1 mixed, 2 glass and landmarks
            void AddArch(string id, int facade, int shape, float w, float d, float h, int band, float uOff, float vOff, bool gravel)
            {
                var f = Facades[facade];
                var mesh = TowerMesh(id, shape, w, d, h, f.tile, uOff, vOff, gravel ? roofGravel : roofMem, mats.windows[facade], mats.crown, shape >= 4);
                var batch = NewBatch(id, mesh, null, new List<Material> { mats.windows[facade], gravel ? roofGravel : roofMem, mats.crown }, 99999f, 2000f, false);
                archetypes.Add((batch, Mathf.Max(w, d) * 0.55f, h, band));
            }

            // shapes: 0 slab, 1 podium, 2 setback, 3 stepped crown, 4 landmark spire, 5 twin setback
            AddArch("sky-res-brick-a", 10, 1, 22f, 18f, Floors(14), 0, 0.00f, 0.00f, true);
            AddArch("sky-res-brick-b", 10, 0, 18f, 16f, Floors(11), 0, 0.35f, 0.22f, true);
            AddArch("sky-res-balc-a", 9, 2, 24f, 18f, Floors(18), 0, 0.12f, 0.40f, false);
            AddArch("sky-res-balc-b", 9, 1, 20f, 20f, Floors(15), 0, 0.50f, 0.10f, false);
            AddArch("sky-brick-pier-a", 8, 2, 26f, 20f, Floors(20), 0, 0.08f, 0.18f, true);
            AddArch("sky-conc-off-a", 5, 0, 20f, 16f, Floors(13), 0, 0.25f, 0.30f, true);
            AddArch("sky-stone-a", 7, 3, 24f, 20f, Floors(22), 1, 0.15f, 0.05f, false);
            AddArch("sky-conc-hi-a", 6, 2, 22f, 22f, Floors(26), 1, 0.40f, 0.12f, false);
            AddArch("sky-conc-hi-b", 6, 1, 28f, 18f, Floors(18), 1, 0.05f, 0.45f, true);
            AddArch("sky-bronze-a", 1, 2, 20f, 18f, Floors(24), 1, 0.20f, 0.28f, false);
            AddArch("sky-green-a", 2, 5, 22f, 16f, Floors(28), 1, 0.33f, 0.16f, false);
            AddArch("sky-steel-a", 3, 3, 18f, 18f, Floors(30), 2, 0.10f, 0.08f, false);
            AddArch("sky-blue-a", 0, 3, 22f, 20f, Floors(34), 2, 0.22f, 0.14f, false);
            AddArch("sky-blue-b", 0, 5, 26f, 18f, Floors(31), 2, 0.48f, 0.36f, false);
            AddArch("sky-dark-a", 4, 2, 24f, 22f, Floors(29), 2, 0.18f, 0.25f, false);
            AddArch("sky-land-spire", 0, 4, 20f, 20f, Floors(42), 2, 0.00f, 0.00f, false);
            AddArch("sky-land-stone", 7, 4, 22f, 22f, Floors(38), 2, 0.30f, 0.20f, false);
            AddArch("sky-land-dark", 4, 4, 18f, 18f, Floors(40), 2, 0.12f, 0.08f, false);

            var beaconBatch = BeaconBatch(mats.beacon);
            var rand = new System.Random(91);
            var occupied = new List<(Vector3 p, float r)>();
            float half = Mathf.Max(x1 - x0, z1 - z0) * 0.5f;
            // keep the mass inside the night fog end (420 m) so the towers still read after dark
            float near = half + FreewayOut + 28f;
            float far = Mathf.Min(half + FreewayOut + 145f, 398f);

            int placedN = 0;
            void TryPlace(int arch, Vector3 p, Quaternion rot, bool landmark)
            {
                var a = archetypes[arch];
                foreach (var o in occupied) if ((o.p - p).sqrMagnitude < (o.r + a.radius + 4f) * (o.r + a.radius + 4f)) return;
                PlaceSky(a.batch, p, rot, root);
                occupied.Add((p, a.radius));
                placedN++;
                if (landmark) PlaceSky(beaconBatch, p + Vector3.up * (a.height + 1.2f), Quaternion.identity, root);
            }

            // three landmarks: one on the south skyline the capture looks at, two more around the ring
            int[] lands = { 15, 16, 17 };
            float[] landA = { -Mathf.PI * 0.5f, 0.35f, 2.45f };
            for (int i = 0; i < 3; i++)
            {
                float a = landA[i];
                float rr = far - 8f - i * 4f;
                var p = mid + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                TryPlace(lands[i], p, Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f), true);
            }

            // dense rings: front masonry, middle mixed, back glass
            foreach (var (t, count, bandMin, bandMax) in new[] {
                (0.00f, 78, 0, 0),
                (0.48f, 70, 0, 1),
                (1.00f, 62, 1, 2),
            })
            {
                float r = Mathf.Lerp(near, far, t);
                for (int i = 0; i < count; i++)
                {
                    float a = (i + (float)rand.NextDouble() * 0.7f) / count * Mathf.PI * 2f;
                    float rr = r + ((float)rand.NextDouble() - 0.5f) * 22f;
                    var p = mid + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                    var rot = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f * rand.Next(4) + ((float)rand.NextDouble() - 0.5f) * 16f, 0f);
                    var pool = new List<int>();
                    for (int k = 0; k < archetypes.Count; k++)
                        if (archetypes[k].band >= bandMin && archetypes[k].band <= bandMax && k < 15) pool.Add(k);
                    if (pool.Count == 0) continue;
                    TryPlace(pool[rand.Next(pool.Count)], p, rot, false);
                }
            }

            // fill leftover gaps with shorter slabs so the ground between towers is built city, not empty lots
            for (int i = 0; i < 90; i++)
            {
                float a = (float)rand.NextDouble() * Mathf.PI * 2f;
                float rr = Mathf.Lerp(near + 6f, far - 10f, (float)rand.NextDouble());
                var p = mid + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                int pick = rand.Next(6);
                TryPlace(pick, p, Quaternion.Euler(0f, rand.Next(4) * 90f, 0f), false);
            }

            Debug.Log($"[Skyline] {placedN} towers, near {near:0} m, far {far:0} m, materials {EmissiveMaterials.Count}");
        }

        static float Floors(int n) => n * FloorM;

        static (Material[] windows, Material ground, Material roofGravel, Material roofMembrane, Material crown, Material beacon) MakeSkylineMaterials()
        {
            var windows = new Material[Facades.Length];
            for (int i = 0; i < Facades.Length; i++)
            {
                var f = Facades[i];
                windows[i] = SkyLit("sky-" + f.name, $"{SkyTex}/{f.name}_basecolor.jpg", $"{SkyTex}/{f.name}_emission.jpg",
                    f.glass ? 0.2f : 0f, f.glass ? 0.75f : 0.2f, new Color(1f, 0.93f, 0.80f) * 1.85f);
            }
            var ground = SkyLit("sky-city-ground", $"{SkyTex}/city_ground_basecolor.jpg", $"{SkyTex}/city_ground_emission.jpg",
                0f, 0.12f, new Color(1f, 0.82f, 0.55f) * 0.72f);
            var gravel = SkyLit("sky-roof-gravel", $"{SkyTex}/rooftop_gravel_basecolor.jpg", null, 0f, 0.08f, Color.black);
            var membrane = SkyLit("sky-roof-membrane", $"{SkyTex}/rooftop_membrane_basecolor.jpg", null, 0f, 0.18f, Color.black);
            var crown = SkyLit("sky-crown", null, null, 0.05f, 0.35f, new Color(1f, 0.90f, 0.70f) * 2.1f);
            crown.SetColor("_BaseColor", new Color(0.18f, 0.17f, 0.16f));
            var beacon = SkyLit("sky-beacon", null, null, 0f, 0.4f, new Color(1f, 0.08f, 0.05f) * 4.2f);
            beacon.SetColor("_BaseColor", new Color(0.35f, 0.04f, 0.03f));
            return (windows, ground, gravel, membrane, crown, beacon);
        }

        static Material SkyLit(string name, string basecolor, string emission, float metallic, float smooth, Color emit)
        {
            Directory.CreateDirectory(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); } else m.shader = lit;
            m.SetColor("_BaseColor", Color.white);
            if (!string.IsNullOrEmpty(basecolor))
            {
                var bc = AssetDatabase.LoadAssetAtPath<Texture2D>(basecolor);
                m.SetTexture("_BaseMap", bc);
                m.SetTextureScale("_BaseMap", Vector2.one);
            }
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            m.DisableKeyword("_NORMALMAP");
            m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Surface", 0); m.SetFloat("_ZWrite", 1); m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetFloat("_Cull", 2f);
            m.SetShaderPassEnabled("ShadowCaster", false);
            if (!string.IsNullOrEmpty(emission) || emit.maxColorComponent > 0.01f)
            {
                if (!string.IsNullOrEmpty(emission))
                    m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(emission));
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void CityGround(Transform parent, Vector3 mid, float ix0, float ix1, float iz0, float iz1, Material mat)
        {
            const float Outer = 780f;
            float ox0 = mid.x - Outer, ox1 = mid.x + Outer, oz0 = mid.z - Outer, oz1 = mid.z + Outer;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var t = new List<int>();
            void Quad(float ax, float az, float bx, float bz)
            {
                int i = v.Count;
                v.Add(new Vector3(ax, -0.035f, az)); v.Add(new Vector3(bx, -0.035f, az));
                v.Add(new Vector3(bx, -0.035f, bz)); v.Add(new Vector3(ax, -0.035f, bz));
                uv.Add(new Vector2(ax / GroundTile, az / GroundTile)); uv.Add(new Vector2(bx / GroundTile, az / GroundTile));
                uv.Add(new Vector2(bx / GroundTile, bz / GroundTile)); uv.Add(new Vector2(ax / GroundTile, bz / GroundTile));
                n.Add(Vector3.up); n.Add(Vector3.up); n.Add(Vector3.up); n.Add(Vector3.up);
                t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }
            // strips around the freeway, leaving the playable town uncovered
            Quad(ox0, oz0, ox1, iz0);
            Quad(ox0, iz1, ox1, oz1);
            Quad(ox0, iz0, ix0, iz1);
            Quad(ix1, iz0, ox1, iz1);
            var mesh = new Mesh { name = "sky-city-ground" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetNormals(n); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            mesh = MeshMerge.Save(mesh, $"{MeshDir}/Props/sky-city-ground.asset", compress: false);
            var go = new GameObject("City Ground"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            Count("city ground");
            tris += 8;
        }

        static PropBatch BeaconBatch(Material mat)
        {
            var mesh = BeaconMesh();
            mesh = MeshMerge.Save(mesh, $"{MeshDir}/Props/sky-beacon.asset", compress: false);
            return NewBatch("sky-beacon", mesh, null, new List<Material> { mat }, 99999f, 2000f, false);
        }

        static Mesh BeaconMesh()
        {
            // small octahedron, about 1.6 m across, readable as a red aircraft light at skyline distance
            var v = new[] {
                new Vector3(0, 0.9f, 0), new Vector3(0, -0.9f, 0),
                new Vector3(0.8f, 0, 0), new Vector3(-0.8f, 0, 0),
                new Vector3(0, 0, 0.8f), new Vector3(0, 0, -0.8f),
            };
            var t = new[] { 0, 2, 4, 0, 4, 3, 0, 3, 5, 0, 5, 2, 1, 4, 2, 1, 3, 4, 1, 5, 3, 1, 2, 5 };
            var mesh = new Mesh { name = "sky-beacon" };
            mesh.vertices = v; mesh.triangles = t; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        static void PlaceSky(PropBatch batch, Vector3 pos, Quaternion rot, Transform parent)
        {
            var holder = new GameObject($"skyline ({batch.name})");
            holder.transform.SetParent(parent, false);
            holder.transform.SetPositionAndRotation(pos, rot);
            var mk = holder.AddComponent<PropMarker>(); mk.kind = "district edge"; mk.model = batch.name; mk.blockId = -1;
            placed[batch.name].Add(holder.transform.localToWorldMatrix);
            tris += MeshMerge.Triangles(batch.lod0);
            Count("skyline tower");
        }

        /// <summary>Low poly tower. Facade UVs are meters over the square tile so windows stay the kit floor height.</summary>
        static Mesh TowerMesh(string id, int shape, float w, float d, float h, float tile, float uOff, float vOff, Material roof, Material facade, Material crown, bool litCrown)
        {
            var buf = new TowerBuf();
            float y = 0f;
            if (shape == 1 || shape == 5)
            {
                float pw = w * 1.28f, pd = d * 1.28f, ph = Floors(3);
                buf.Box(-pw / 2, pw / 2, -pd / 2, pd / 2, 0f, ph, tile, uOff, vOff, RoofTile, true, false);
                y = ph;
            }
            float shaftH = shape == 4 ? h * 0.72f : shape == 3 ? h * 0.78f : shape == 2 || shape == 5 ? h * 0.70f : h;
            buf.Box(-w / 2, w / 2, -d / 2, d / 2, y, y + shaftH, tile, uOff, vOff, RoofTile, shape == 0, false);
            y += shaftH;
            if (shape == 2 || shape == 5)
            {
                float sw = w * 0.72f, sd = d * 0.72f, sh = h - y - (shape == 3 || shape == 4 ? Floors(3) : 0f);
                if (shape == 5) { buf.Box(-w / 2, -w * 0.04f, -sd / 2, sd / 2, y, y + sh * 0.85f, tile, uOff + 0.2f, vOff, RoofTile, false, false); }
                buf.Box(-sw / 2, sw / 2, -sd / 2, sd / 2, y, Mathf.Min(h, y + sh), tile, uOff + 0.15f, vOff + 0.1f, RoofTile, shape != 3 && shape != 4, false);
                y = Mathf.Min(h, y + sh);
            }
            if (shape == 3 || shape == 4)
            {
                float c1w = w * 0.62f, c1d = d * 0.62f, c1h = Floors(3);
                buf.Box(-c1w / 2, c1w / 2, -c1d / 2, c1d / 2, y, y + c1h, tile, uOff, vOff + 0.2f, RoofTile, false, false);
                y += c1h;
                float c2w = w * 0.38f, c2d = d * 0.38f, c2h = Floors(2);
                buf.Box(-c2w / 2, c2w / 2, -c2d / 2, c2d / 2, y, y + c2h, tile, uOff + 0.1f, vOff, RoofTile, shape != 4, false);
                if (litCrown) buf.CrownLip(-c2w / 2, c2w / 2, -c2d / 2, c2d / 2, y + c2h);
                y += c2h;
            }
            if (shape == 4)
            {
                buf.Spire(0f, 0f, y, y + Floors(6), 0.55f);
            }
            if (shape == 0 || shape == 1)
            {
                // roof plant, same roof tile, keeps a few silhouettes from reading as plain lids
                buf.Plant(-w * 0.12f, d * 0.08f, h, 4.2f, 2.6f, 3.4f);
            }
            var mesh = buf.Build(id);
            return MeshMerge.Save(mesh, $"{MeshDir}/Props/{id}.asset", compress: false);
        }

        class TowerBuf
        {
            public readonly List<Vector3> v = new(), n = new();
            public readonly List<Vector2> uv = new();
            public readonly List<int> facade = new(), roof = new(), crown = new();

            public void Box(float x0, float x1, float z0, float z1, float y0, float y1, float tile, float uOff, float vOff, float roofTile, bool lid, bool crownBand)
            {
                float hw = x1 - x0, hd = z1 - z0, hh = y1 - y0;
                Wall(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), hw, hh, tile, uOff, vOff, crownBand);
                Wall(new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), hw, hh, tile, uOff + 0.17f, vOff, crownBand);
                Wall(new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), hd, hh, tile, uOff + 0.31f, vOff, crownBand);
                Wall(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), hd, hh, tile, uOff + 0.44f, vOff, crownBand);
                if (lid) Roof(x0, x1, z0, z1, y1, roofTile);
            }

            public void Roof(float x0, float x1, float z0, float z1, float y, float roofTile)
            {
                int i = v.Count;
                v.Add(new Vector3(x0, y, z1)); v.Add(new Vector3(x1, y, z1)); v.Add(new Vector3(x1, y, z0)); v.Add(new Vector3(x0, y, z0));
                for (int k = 0; k < 4; k++) n.Add(Vector3.up);
                uv.Add(new Vector2(x0 / roofTile, z1 / roofTile)); uv.Add(new Vector2(x1 / roofTile, z1 / roofTile));
                uv.Add(new Vector2(x1 / roofTile, z0 / roofTile)); uv.Add(new Vector2(x0 / roofTile, z0 / roofTile));
                roof.Add(i); roof.Add(i + 1); roof.Add(i + 2); roof.Add(i); roof.Add(i + 2); roof.Add(i + 3);
            }

            public void Plant(float x, float z, float y, float w, float h, float d)
            {
                float x0 = x - w / 2, x1 = x + w / 2, z0 = z - d / 2, z1 = z + d / 2, y1 = y + h;
                RoofWall(new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1));
                RoofWall(new Vector3(x1, y, z0), new Vector3(x0, y, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0));
                RoofWall(new Vector3(x1, y, z1), new Vector3(x1, y, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1));
                RoofWall(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0));
                Roof(x0, x1, z0, z1, y1, RoofTile);
            }

            public void CrownLip(float x0, float x1, float z0, float z1, float y)
            {
                float t = 0.45f;
                RoofWall(new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y + t, z1), new Vector3(x0, y + t, z1), true);
                RoofWall(new Vector3(x1, y, z0), new Vector3(x0, y, z0), new Vector3(x0, y + t, z0), new Vector3(x1, y + t, z0), true);
                RoofWall(new Vector3(x1, y, z1), new Vector3(x1, y, z0), new Vector3(x1, y + t, z0), new Vector3(x1, y + t, z1), true);
                RoofWall(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x0, y + t, z1), new Vector3(x0, y + t, z0), true);
            }

            void RoofWall(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool crownBand = false)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                var nn = Vector3.Cross(b - a, d - a).normalized;
                n.Add(nn); n.Add(nn); n.Add(nn); n.Add(nn);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                var dest = crownBand ? crown : roof;
                dest.Add(i); dest.Add(i + 2); dest.Add(i + 1);
                dest.Add(i); dest.Add(i + 3); dest.Add(i + 2);
            }

            public void Spire(float x, float z, float y0, float y1, float r)
            {
                int seg = 6;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    var p0 = new Vector3(x + Mathf.Cos(a0) * r, y0, z + Mathf.Sin(a0) * r);
                    var p1 = new Vector3(x + Mathf.Cos(a1) * r, y0, z + Mathf.Sin(a1) * r);
                    var tip = new Vector3(x, y1, z);
                    int k = v.Count;
                    v.Add(p0); v.Add(p1); v.Add(tip);
                    var nn = Vector3.Cross(p1 - p0, tip - p0).normalized;
                    n.Add(nn); n.Add(nn); n.Add(nn);
                    uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0.5f, 1));
                    crown.Add(k); crown.Add(k + 1); crown.Add(k + 2);
                }
            }

            void Wall(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float width, float height, float tile, float uOff, float vOff, bool crownBand)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                var nn = Vector3.Cross(b - a, d - a).normalized;
                n.Add(nn); n.Add(nn); n.Add(nn); n.Add(nn);
                float u = width / tile, vv = height / tile;
                uv.Add(new Vector2(uOff, vOff));
                uv.Add(new Vector2(uOff + u, vOff));
                uv.Add(new Vector2(uOff + u, vOff + vv));
                uv.Add(new Vector2(uOff, vOff + vv));
                var dest = crownBand ? crown : facade;
                dest.Add(i); dest.Add(i + 2); dest.Add(i + 1);
                dest.Add(i); dest.Add(i + 3); dest.Add(i + 2);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                mesh.subMeshCount = 3;
                mesh.SetTriangles(facade, 0);
                mesh.SetTriangles(roof, 1);
                mesh.SetTriangles(crown, 2);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }
    }
}
