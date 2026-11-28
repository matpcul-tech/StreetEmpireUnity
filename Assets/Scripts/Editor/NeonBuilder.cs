// Neon for the town's night (part of SceneBuilder): tube signs from one atlas (tools/neon_signs.py, invented names)
// hung on the towers, the clubs, the pool hall, the car wash and the stores and apartments past the Eastside, with
// a few small ones on Eastside stores. Each is one additive quad (no mesh edit, like the lettered boards), dim by
// day and full from dusk (NeonGlow), and throws a spill of its own color on the sidewalk through the storefront
// lights (DayCycle lights the nearest few).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.EditorTools
{
    public static partial class SceneBuilder
    {
        public const string NeonAtlas = "Assets/Art/Textures/Neon/neon-atlas.png";
        // the atlas cells, in tools/neon_signs.py order
        enum Wide { CalderGrand, Lucky9, Nightowl, PoolHall, Open24, Cocktails, Arcade, Diner, HarborRoom, Tattoo, CarWash, Eats }
        enum Tall { Hotel, Bar, Jazz, Rooms, Club, Loans, Pawn, Eats }
        static readonly Color NPink = new(1f, 0.16f, 0.59f), NCyan = new(0.16f, 0.86f, 1f), NAmber = new(1f, 0.67f, 0.12f), NRed = new(1f, 0.16f, 0.16f),
            NGreen = new(0.24f, 1f, 0.43f), NViolet = new(0.67f, 0.35f, 1f), NBlue = new(0.24f, 0.43f, 1f);
        static readonly Color[] WideColor = { NAmber, NPink, NCyan, NGreen, NRed, NPink, NViolet, NRed, NBlue, NRed, NCyan, NAmber };
        static readonly Color[] TallColor = { NRed, NPink, NBlue, NAmber, NViolet, NGreen, NAmber, NCyan };
        static readonly Tall[] AptBlade = { Tall.Rooms, Tall.Hotel, Tall.Bar, Tall.Jazz };
        static int neonCount, neonApts;
        static Material neonSteady, neonFlicker;
        static readonly Dictionary<int, Mesh> neonMeshes = new();

        public static Material NeonSteady => neonSteady;
        public static Material NeonFlicker => neonFlicker;

        static void NeonReset() { neonCount = neonApts = 0; neonMeshes.Clear(); neonSteady = NeonMat("NeonSteady"); neonFlicker = NeonMat("NeonFlicker"); }

        static Material NeonMat(string name)
        {
            string path = $"Assets/Art/Materials/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 2f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(NeonAtlas);
            if (tex == null) Debug.LogError("[SceneBuilder] missing the neon atlas");
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white * StreetEmpire.City.NeonGlow.DayLevel);
            EditorUtility.SetDirty(m); return m;
        }

        /// <summary>The neon a building takes, if any. Same frame as HangBoard: the model centered on its lot, feet
        /// on the ground, front toward +Z.</summary>
        static void Neon(GameObject inst, GameObject holder, string name, string kind, bool mid, bool landmark)
        {
            if (neonSteady == null) NeonReset();
            var b = WorldBounds(inst);
            float edge = b.extents.x * 0.72f;
            if (name.StartsWith("tower-"))
            {
                var (w, t) = name == "tower-terracotta" ? (Wide.CalderGrand, Tall.Hotel) : name == "tower-deco-setback" ? (Wide.Lucky9, Tall.Club)
                    : name == "tower-copper-mansard" ? (Wide.HarborRoom, Tall.Jazz) : (Wide.Nightowl, Tall.Bar);
                float width = Mathf.Min(b.size.x * 0.6f, 8f);   // 11 m wide was a wall of light on the phone
                NeonFace(inst, holder, (int)w, false, 0f, 5.6f, width, width / 4f, true);
                // the blade low and in from the corner: the towers step back above their base
                NeonFace(inst, holder, (int)t, true, b.extents.x * 0.5f, 10.5f, 2.6f, 5.2f, false);
            }
            else if (name == "job-pool-hall") NeonFace(inst, holder, (int)Wide.PoolHall, false, 0f, Mathf.Min(b.size.y - 0.9f, 4.4f), Mathf.Min(b.size.x * 0.6f, 7f), Mathf.Min(b.size.x * 0.6f, 7f) / 4f, true);
            else if (name == "job-car-wash") NeonRoof(inst, holder, (int)Wide.CarWash, Mathf.Min(b.size.x * 0.6f, 7f));
            else if (name.StartsWith("crew-")) NeonFace(inst, holder, (int)(name.Contains("goldline") ? Tall.Bar : Tall.Club), true, edge, Mathf.Min(b.size.y * 0.6f, 5.5f), 1.7f, 3.4f, true);
            else if (landmark) return;   // the police station, bank, school, clinic, docks and warehouses stay plain
            else if (mid && kind == "apt") { var t = AptBlade[neonApts++ % AptBlade.Length]; float h = Mathf.Clamp(b.size.y * 0.42f, 2.6f, 4.6f); NeonFace(inst, holder, (int)t, true, edge, Mathf.Min(b.size.y * 0.62f, 6.2f), h / 2f, h, true); }
            // a store's roof sign says what the store is, or nothing: dealt round the list they put TATTOO on the
            // check casher and DINER on the chicken place
            else if (mid && kind == "store")
            {
                int cell = name.Contains("takeout") ? (int)Wide.Eats : name.Contains("liquor") ? (int)Wide.Cocktails
                    : name.Contains("laundromat") || name.Contains("gas") ? (int)Wide.Open24 : -1;
                if (cell >= 0) NeonRoof(inst, holder, cell, Mathf.Min(b.size.x * 0.66f, 6.5f));
            }
            // no blades on the Eastside stores: on the phone the pawn one sat across the lettered board
        }

        /// <summary>A sign flat on the front, on whatever part of the wall is nearest the street in its band.</summary>
        static void NeonFace(GameObject inst, GameObject holder, int cell, bool tall, float x, float y, float w, float h, bool light)
        {
            float z = BandFrontZ(inst, x, y, w, h);
            if (float.IsNegativeInfinity(z)) z = WorldBounds(inst).max.z;
            NeonQuad(holder, cell, tall, new Vector3(x, y, z + 0.14f), w, h, light);
        }

        /// <summary>A wide sign standing on the roof's street edge.</summary>
        static void NeonRoof(GameObject inst, GameObject holder, int cell, float w)
        {
            var b = WorldBounds(inst); float h = w / 4f;
            // on the front wall's own top, not the building's tallest point: measured from a chimney or a vent the
            // sign hung in the air metres above the roof (phone, build 5ef99d5)
            // measured over everything on the lot's front, the lettered board included: on the liquor store the board
            // stands above the wall and hid the lower half of the sign behind it
            float roof = RoofEdgeY(holder, w, b);
            // a store whose own board stands up above its roofline (the liquor store's MainSign) carries the neon on top of
            // that board, not behind it
            foreach (var r in holder.GetComponentsInChildren<Renderer>())
                if (r.name.Contains("MainSign")) roof = Mathf.Max(roof, r.bounds.max.y);
            float wall = BandFrontZ(inst, 0f, roof - 0.4f, w, 0.8f); if (float.IsNegativeInfinity(wall)) wall = b.max.z;
            const float lift = 0.4f;
            // the legs go down to what is under them: the highest surface at each leg's spot, up to 0.8 m over the roofline
            // (a parapet or the board the sign stands behind), and down to the roof itself where the band's highest point was a
            // vent or a stair box off to the side. Measured on the built stores, the car wash legs hung 0.3 m up in the air
            // and the liquor store's stood 0.6 m inside its parapet.
            float under = LegSurfaceY(holder, new[] { -w * 0.36f, w * 0.36f }, wall - 0.3f - 0.12f, roof + 0.8f);
            if (!float.IsNegativeInfinity(under)) roof = under;
            Debug.Log($"[SceneBuilder] roof sign {(Wide)cell} on {inst.name}: wall top {roof:F2} m, building top {b.max.y:F2} m, wall front {wall:F2}, lot front {b.max.z:F2}");
            var at = new Vector3(0f, roof + lift + h * 0.5f, wall - 0.3f);
            NeonQuad(holder, cell, false, at, w, h, true);
            // a frame to stand on: two legs down to the roof behind the backing panel
            for (int side = -1; side <= 1; side += 2)
                NeonBar(holder, "Sign Frame leg", new Vector3(side * w * 0.36f, roof + (lift + h * 0.5f) * 0.5f - 0.1f, at.z - 0.12f), new Vector3(0.09f, lift + h * 0.5f + 0.2f, 0.09f));
        }

        /// <summary>The highest surface of a building's own meshes (not the neon or the sign frame) at x-z spots, no higher than a limit;
        /// the lower of the highest at each spot is what both legs can stand on. Negative infinity when nothing is there.</summary>
        static float LegSurfaceY(GameObject holder, float[] xs, float z, float limit)
        {
            float lowest = float.PositiveInfinity;
            foreach (float x in xs)
            {
                float best = float.NegativeInfinity;
                foreach (var f in holder.GetComponentsInChildren<MeshFilter>())
                {
                    if (f.name.StartsWith("Neon") || f.name.StartsWith("Sign Frame") || f.sharedMesh == null) continue;
                    var m = f.sharedMesh; var xf = f.transform.localToWorldMatrix; var vs = m.vertices; var tr = m.triangles;
                    for (int i = 0; i + 2 < tr.Length; i += 3)
                    {
                        Vector3 a = xf.MultiplyPoint3x4(vs[tr[i]]), b = xf.MultiplyPoint3x4(vs[tr[i + 1]]), c = xf.MultiplyPoint3x4(vs[tr[i + 2]]);
                        float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-9f) continue;
                        float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d, k = 1f - u - v;
                        if (u < 0f || v < 0f || k < 0f) continue;
                        float y = u * a.y + v * b.y + k * c.y;
                        if (y <= limit && y > best) best = y;
                    }
                }
                if (float.IsNegativeInfinity(best)) return float.NegativeInfinity;
                lowest = Mathf.Min(lowest, best);
            }
            return lowest;
        }

        /// <summary>The top of the front wall across a sign's width: the highest point within 3 m of the front.</summary>
        static float RoofEdgeY(GameObject inst, float w, Bounds b)
        {
            // 3 m back from the front-most point: an awning or a step can stand well out from the wall, and a band that
            // caught only that seated the sign at awning height behind the store's own board
            float y = float.NegativeInfinity, z0 = b.max.z - 3f, x1 = w * 0.5f;
            var cells = new Dictionary<(int, int), float>();
            foreach (var f in inst.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = f.sharedMesh; if (mesh == null) continue;
                var xf = f.transform;
                foreach (var v in mesh.vertices)
                {
                    var p = xf.TransformPoint(v);
                    if (p.z < z0 || p.x < -x1 || p.x > x1) continue;
                    y = Mathf.Max(y, p.y);
                    var key = ((int)Mathf.Floor(p.x / 0.3f), (int)Mathf.Floor(p.z / 0.3f));
                    cells[key] = cells.TryGetValue(key, out float have) ? Mathf.Max(have, p.y) : p.y;
                }
            }
            if (float.IsNegativeInfinity(y)) return b.max.y;
            // a rooftop box or vent that stands well above the roof is not the roof: measured from the laundromat's, the
            // sign stood 1.7 m up in the air (phone, build v76o). Where the highest point is more than half a metre over
            // what the tops of 80 percent of the 0.3 m cells in the band reach, the roof is taken as that.
            var tops = new List<float>();
            foreach (var kv in cells) if (kv.Value >= b.min.y + b.size.y * 0.5f) tops.Add(kv.Value);
            if (tops.Count < 6) return y;
            tops.Sort();
            float roof = tops[(int)(0.8f * (tops.Count - 1))];
            return y - roof > 0.5f ? roof : y;
        }

        static Material neonFrameMat;
        /// <summary>A dark painted steel bar or panel of a sign's frame. Not named "Neon ...": the tests and photographs that look for signs by that name must find only the tubes.
        /// </summary>
        static void NeonBar(GameObject holder, string name, Vector3 at, Vector3 size)
        {
            if (neonFrameMat == null) neonFrameMat = Mat("NeonFrame", new Color(0.09f, 0.09f, 0.10f), 0.35f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(holder.transform, false); go.transform.position = at; go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = neonFrameMat; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void NeonQuad(GameObject holder, int cell, bool tall, Vector3 at, float w, float h, bool light)
        {
            var go = new GameObject($"Neon {(tall ? ((Tall)cell).ToString() : ((Wide)cell).ToString())}");
            go.transform.SetParent(holder.transform, false); go.transform.position = at; go.transform.localScale = new Vector3(w, h, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = NeonMesh(cell, tall);
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = neonCount % 5 == 3 ? neonFlicker : neonSteady;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            neonCount++;
            // every sign is mounted on a dark backing panel, so the tubes read as fixed to something
            NeonBar(holder, "Sign Frame panel", at - new Vector3(0f, 0f, 0.07f), new Vector3(w + 0.22f, h + 0.18f, 0.08f));
            if (!light) return;
            var l = new GameObject("Storefront Light").AddComponent<Light>();
            l.transform.SetParent(holder.transform, false);
            l.transform.position = new Vector3(at.x, Mathf.Min(at.y, 3.2f), at.z + 1.6f);
            l.type = LightType.Point; l.color = tall ? TallColor[cell] : WideColor[cell]; l.range = 9f; l.intensity = 0f;
            l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel; l.enabled = false;
        }

        /// <summary>A unit quad with one atlas cell on it (wide: 1024 x 256, two columns, six rows from the top;
        /// tall: 256 x 512, eight along the bottom).</summary>
        static Mesh NeonMesh(int cell, bool tall)
        {
            int key = tall ? 100 + cell : cell;
            if (neonMeshes.TryGetValue(key, out var have) && have != null) return have;
            float u0, u1, v0, v1;
            if (tall) { u0 = cell * 0.125f; u1 = u0 + 0.125f; v0 = 0f; v1 = 0.25f; }
            else { u0 = (cell % 2) * 0.5f; u1 = u0 + 0.5f; v1 = 1f - (cell / 2) * 0.125f; v0 = v1 - 0.125f; }
            var m = new Mesh { name = $"Neon cell {key}" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            // read from the street (looking back along -Z), the quad's +X is on the left, so U runs the other way
            m.uv = new[] { new Vector2(u1, v0), new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1) };
            // the face toward the street (+Z) is the front, and the material draws fronts only: from behind, a roof
            // sign read backwards
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.RecalculateBounds();
            m = MeshMerge.Save(m, $"Assets/Art/Meshes/Neon/Neon-{key}.asset", compress: false);
            neonMeshes[key] = m; return m;
        }
    }
}
