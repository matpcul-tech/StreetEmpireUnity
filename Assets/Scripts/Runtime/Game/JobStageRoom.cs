// Rooms made from a picture (Matthew, Dec 28: "get the details but only a few moving parts"). The picture is thrown from
// the spot it was taken onto plain walls and a floor of the right size, so it stands up as a room and the camera can move
// in it. It carries its own light, already in the picture; the lamps here are only for the few live things: the two men,
// the table and the money. tools/room_plate.py prepares the picture and shares the camera model below.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StreetEmpire.Game
{
    public partial class JobStage
    {
        // the back room's picture: its lens in pixels, the point it looks at, the eye in the set's space, and how far the
        // prepared picture runs past the 1280 x 720 one (240 each side, 60 above, 100 below)
        const float PlateLens = 772f, PlateX = 610f, PlateY = 320f, PlatePadX = 240f, PlatePadY = 60f, PlateW = 1760f, PlateH = 880f;
        static readonly Vector3 PlateEye = new Vector3(-0.147f, 1.10f, -3.77f);
        // the room it shows: the left wall, the face of the shelves on the right, the ceiling and the far wall
        const float RoomLeft = -2.5f, RoomRight = 2.05f, RoomTop = 3.18f, RoomFar = 2.3f, RoomNear = -2.95f;
        /// <summary>How bright the picture goes in, so that it comes out of the game's film curve as it went in.</summary>
        const float PlateGain = 1.35f;

        static Texture2D plateRoom, plateWood, plateCash;
        bool plated;
        /// <summary>The scene up now stands in a picture (the back room).</summary>
        public bool Plated => plated;

        internal static Texture2D Plate(ref Texture2D kept, string name)
        {
            if (kept != null) return kept;
            var bytes = Resources.Load<TextAsset>(name); if (bytes == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            // up to the GPU now, whole: left to the background upload, a big picture was black for its first second or two
            if (!t.LoadImage(bytes.bytes, false)) { Destroy(t); return null; }
            t.Apply(true, true);
            return kept = t;
        }

        static Vector2 PlateUv(Vector3 p)
        {
            var d = p - PlateEye; float z = Mathf.Max(0.05f, d.z);
            return new Vector2((PlateX + PlateLens * d.x / z + PlatePadX) / PlateW, 1f - (PlateY - PlateLens * d.y / z + PlatePadY) / PlateH);
        }

        /// <summary>One wall: a fine grid, because the picture bends over a big face.</summary>
        void Pane(string name, Vector3 at, Vector3 along, Vector3 up, Material m)
        {
            const int n = 40; var v = new Vector3[(n + 1) * (n + 1)]; var uv = new Vector2[v.Length]; var tri = new int[n * n * 6];
            for (int j = 0, k = 0; j <= n; j++) for (int i = 0; i <= n; i++, k++) { v[k] = at + along * ((float)i / n) + up * ((float)j / n); uv[k] = PlateUv(v[k]); }
            for (int j = 0, k = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i; tri[k++] = a; tri[k++] = a + n + 1; tri[k++] = a + 1; tri[k++] = a + 1; tri[k++] = a + n + 1; tri[k++] = a + n + 2;
            }
            var mesh = new Mesh { name = "Plate " + name, vertices = v, uv = uv, triangles = tri }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); made.Add(mesh);
            var go = new GameObject(name); go.transform.SetParent(set, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.renderingLayerMask = 2u;   // the second layer (GraphicsSetup names it): the lamps here light the first, so none of them fogs the picture
        }

        Material Skin(string name, Texture2D tex, Color tint, float smooth)
        {
            var m = new Material(Lit()) { name = "Stage " + name }; made.Add(m);
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", tint); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f); return m;
        }

        static Transform Solid(Transform t) { var r = t.GetComponent<MeshRenderer>(); if (r != null) r.shadowCastingMode = ShadowCastingMode.On; return t; }

        /// <summary>The money count in the back room. False when the picture is not there (the plain room stands in).</summary>
        bool BuildBackRoom()
        {
            var room = Plate(ref plateRoom, "plate-backroom"); if (room == null) return false;
            plated = true;
            // out from under the town: the lamp here throws real shadows, and the streets above would stand in its way
            set.position += Vector3.right * 2000f;
            var pic = new Material(Lit()) { name = "Stage plate" }; made.Add(pic);
            pic.SetColor("_BaseColor", Color.black); pic.SetFloat("_Smoothness", 0f); pic.SetFloat("_Metallic", 0f); pic.SetFloat("_Cull", 0f);
            pic.EnableKeyword("_EMISSION"); pic.SetTexture("_EmissionMap", room); pic.SetColor("_EmissionColor", Color.white * PlateGain);
            float w = RoomRight - RoomLeft, d = RoomFar - RoomNear;
            Pane("Floor", new Vector3(RoomLeft, 0f, RoomNear), Vector3.right * w, Vector3.forward * d, pic); Pane("Ceiling", new Vector3(RoomLeft, RoomTop, RoomNear), Vector3.right * w, Vector3.forward * d, pic);
            Pane("Left wall", new Vector3(RoomLeft, 0f, RoomNear), Vector3.forward * d, Vector3.up * RoomTop, pic); Pane("Right wall", new Vector3(RoomRight, 0f, RoomNear), Vector3.forward * d, Vector3.up * RoomTop, pic);
            Pane("Far wall", new Vector3(RoomLeft, 0f, RoomFar), Vector3.right * w, Vector3.up * RoomTop, pic);

            // the live things
            var dark = M("dark", 0.05f, 0.05f, 0.06f, 0.3f); var steel = M("chair steel", 0.13f, 0.13f, 0.14f, 0.45f);
            var woodTex = Plate(ref plateWood, "plate-wood"); var cashTex = Plate(ref plateCash, "plate-cash");
            var wood = woodTex != null ? Skin("table", woodTex, new Color(0.5f, 0.52f, 0.55f), 0.3f) : M("wood", 0.32f, 0.2f, 0.11f, 0.3f); var bills = cashTex != null ? Skin("bills", cashTex, new Color(0.85f, 0.85f, 0.85f), 0.08f) : M("cash", 0.28f, 0.5f, 0.28f, 0.1f);
            Solid(Box("Table", set, new Vector3(0f, 0.745f, 0f), new Vector3(1.5f, 0.04f, 0.8f), wood)); Solid(Box("Table skirt", set, new Vector3(0f, 0.69f, 0f), new Vector3(1.36f, 0.07f, 0.66f), dark));
            foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -0.3f, 0.3f }) Solid(Box("Table leg", set, new Vector3(s * 0.66f, 0.36f, z), new Vector3(0.05f, 0.72f, 0.05f), dark));
            Chair(new Vector3(-0.1f, 0f, -0.92f), 1f, steel); Chair(new Vector3(0f, 0f, 0.86f), -1f, steel);
            Can("Lamp cord", set, new Vector3(0f, 2.62f, 0f), 0.012f, 1.1f, dark); Can("Lamp neck", set, new Vector3(0f, 2.1f, 0f), 0.09f, 0.1f, dark); Can("Lamp shade", set, new Vector3(0f, 2.04f, 0f), 0.42f, 0.05f, dark);
            Shape(PrimitiveType.Sphere, "Bulb", set, new Vector3(0f, 2f, 0f), Vector3.one * 0.09f, Glow("bulb", new Color(6f, 4.4f, 2.6f)));
            stacks = new Transform[6];
            for (int i = 0; i < 6; i++) { stacks[i] = Solid(Box("Stack", set, new Vector3(-0.42f + 0.18f * (i % 3), 0.785f + 0.042f * (i / 3), -0.14f), new Vector3(0.156f, 0.04f, 0.068f), bills, Quaternion.Euler(0f, (i * 37 % 11 - 5) * 1.6f, 0f))); stacks[i].gameObject.SetActive(false); }
            cash = Solid(Box("Cash", set, Vector3.zero, new Vector3(0.156f, 0.04f, 0.068f), bills));
            // the bag it comes out of, open, with more in it
            Solid(Duffel(new Vector3(0.47f, 0.765f, 0.16f), M("bag cloth", 0.045f, 0.048f, 0.052f, 0.18f)));
            for (int i = 0; i < 6; i++) Solid(Box("Bag cash", set, new Vector3(0.35f + 0.082f * (i % 4), 0.945f + 0.022f * (i / 4) + 0.006f * (i % 2), 0.15f + 0.035f * (i % 2)), new Vector3(0.156f, 0.04f, 0.068f), bills, Quaternion.Euler(i % 2 * 9f - 4f, 68f + 23f * i, i % 3 * 6f - 6f)));

            // the light: the lamp overhead (the one with shadows, so a cap darkens a face), its glow near by, and the door's blue on the edges
            var key = new GameObject("Lamp light").AddComponent<Light>(); key.transform.SetParent(set, false); key.transform.localRotation = Quaternion.LookRotation(new Vector3(0.08f, -1f, 0.16f));
            key.type = LightType.Directional; key.color = new Color(1f, 0.78f, 0.52f); key.intensity = 1.15f; key.shadows = LightShadows.Soft; key.shadowStrength = 0.92f;
            key.GetUniversalAdditionalLightData().usePipelineSettings = false; key.shadowBias = 1.4f; key.shadowNormalBias = 1.8f;   // so close up, the street's bias leaves specks on a sleeve
            Spot(new Vector3(0f, 1.9f, 0f), new Color(1f, 0.72f, 0.42f), 1.5f).range = 3.2f;
            Spot(new Vector3(-2.1f, 1.7f, 0.9f), new Color(0.16f, 0.45f, 1f), 3.4f).range = 5f;
            Grade(set, made);
            Motes();
            Hud(false);
            return true;
        }

        /// <summary>A soft open bag standing on its base: a squared-off lump, sagging and creased, with the top left open.</summary>
        Transform Duffel(Vector3 at, Material m)
        {
            const int n = 48, k = 14; const float hx = 0.23f, hz = 0.125f, h = 0.19f;
            var v = new Vector3[(n + 1) * (k + 1)]; var tri = new int[n * k * 6];
            float Pow(float x, float e) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e);
            for (int j = 0, q = 0; j <= k; j++) for (int i = 0; i <= n; i++, q++)
            {
                float a = i % n / (float)n * Mathf.PI * 2f, u = j / (float)k;
                // out from the base, up the side, then the lip rolls in over the money
                float wide = j < 3 ? Mathf.Lerp(0.82f, 1f, j / 3f) : Mathf.Lerp(1f, 0.8f, Mathf.InverseLerp(0.55f, 1f, u)), y = u * h;
                float crease = 0.007f * Mathf.Sin(a * 9f + u * 5f) * Mathf.Sin(u * Mathf.PI) + 0.004f * Mathf.Sin(a * 17f - u * 11f);
                float sag = 0.018f * u * u * (1f - Mathf.Cos(a * 2f));
                v[q] = new Vector3(Pow(Mathf.Cos(a), 0.55f) * (hx * wide + crease), y - sag + 0.006f * Mathf.Sin(a * 5f) * u, Pow(Mathf.Sin(a), 0.6f) * (hz * wide + crease));
            }
            for (int j = 0, q = 0; j < k; j++) for (int i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i; tri[q++] = a; tri[q++] = a + n + 1; tri[q++] = a + 1; tri[q++] = a + 1; tri[q++] = a + n + 1; tri[q++] = a + n + 2;
            }
            var mesh = new Mesh { name = "Duffel", vertices = v, triangles = tri }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); made.Add(mesh);
            var go = new GameObject("Bag"); go.transform.SetParent(set, false); go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0f, 10f, 0f);
            m.SetFloat("_Cull", 0f); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = m;
            Box("Bag inside", go.transform, new Vector3(0f, 0.14f, 0f), new Vector3(0.34f, 0.01f, 0.17f), M("bag dark", 0.01f, 0.01f, 0.01f, 0f));
            // a strap over the near side
            var strap = M("strap", 0.09f, 0.085f, 0.075f, 0.25f);
            foreach (float s in new[] { -1f, 1f }) Box("Strap", go.transform, new Vector3(s * 0.1f, 0.085f, -hz - 0.004f), new Vector3(0.026f, 0.17f, 0.008f), strap);
            Box("Handle", go.transform, new Vector3(0f, 0.165f, -hz - 0.012f), new Vector3(0.226f, 0.02f, 0.01f), strap, Quaternion.Euler(20f, 0f, 0f));
            return go.transform;
        }

        CanvasGroup hudGroup; float hudWas = 1f;

        /// <summary>The map, the buttons and the prompts go clear while the scene plays by itself. They are still there under a
        /// finger, so a held stick lets go as usual and Use still skips.</summary>
        void Hud(bool shown)
        {
            if (!shown)
            {
                var fx = CombatFx.Instance; var c = fx != null && fx.canvas != null ? fx.canvas.GetComponentInParent<Canvas>() : null; if (c == null || hudGroup != null) return;
                var top = c.rootCanvas.gameObject; hudGroup = top.GetComponent<CanvasGroup>(); if (hudGroup == null) hudGroup = top.AddComponent<CanvasGroup>();
                hudWas = hudGroup.alpha; hudGroup.alpha = 0f; return;
            }
            if (hudGroup != null) hudGroup.alpha = hudWas; hudGroup = null;
        }

        /// <summary>Have the pictures ready before the scene, so the room is there in its first frame.</summary>
        public static void Warm() { Plate(ref plateRoom, "plate-backroom"); Plate(ref plateWood, "plate-wood"); Plate(ref plateCash, "plate-cash"); }

        /// <summary>A steel folding chair; side is which way its back is (1 toward the camera).</summary>
        void Chair(Vector3 at, float side, Material m)
        {
            Solid(Box("Seat", set, at + new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.025f, 0.4f), m)); Solid(Box("Chair back", set, at + new Vector3(0f, 0.82f, -0.23f * side), new Vector3(0.4f, 0.2f, 0.02f), m, Quaternion.Euler(-9f * side, 0f, 0f)));
            foreach (float s in new[] { -1f, 1f }) { Solid(Can("Chair post", set, at + new Vector3(s * 0.2f, 0.46f, -0.2f * side), 0.025f, 0.94f, m, Quaternion.Euler(-4f * side, 0f, 0f))); Solid(Can("Chair leg", set, at + new Vector3(s * 0.2f, 0.23f, 0.17f * side), 0.025f, 0.46f, m)); }
        }

        /// <summary>The picture is graded already: the street's contrast and tint stay out of it.</summary>
        internal static void Grade(Transform room, System.Collections.Generic.List<Object> made)
        {
            var p = ScriptableObject.CreateInstance<VolumeProfile>(); made.Add(p);
            T Add<T>() where T : VolumeComponent { var c = p.Add<T>(true); made.Add(c); return c; }
            var g = Add<ColorAdjustments>(); g.postExposure.Override(0f); g.contrast.Override(0f); g.saturation.Override(0f); g.hueShift.Override(0f); g.colorFilter.Override(Color.white);
            var wb = Add<WhiteBalance>(); wb.temperature.Override(0f); wb.tint.Override(0f);
            var sp = Add<SplitToning>(); sp.shadows.Override(Color.grey); sp.highlights.Override(Color.grey); sp.balance.Override(0f);
            var lgg = Add<LiftGammaGain>(); lgg.lift.Override(new Vector4(1f, 1f, 1f, 0f)); lgg.gamma.Override(new Vector4(1f, 1f, 1f, 0f)); lgg.gain.Override(new Vector4(1f, 1f, 1f, 0f));
            var vig = Add<Vignette>(); vig.intensity.Override(0.38f); vig.smoothness.Override(0.6f); vig.color.Override(Color.black);
            var v = new GameObject("Stage grade").AddComponent<Volume>(); v.transform.SetParent(room, false); v.isGlobal = true; v.priority = 100f; v.weight = 1f; v.sharedProfile = p;
        }

        /// <summary>Dust in the lamplight: slow, small, and hardly there.</summary>
        void Motes()
        {
            var fx = CombatFx.Instance; if (fx == null || fx.particleMat == null) return;
            var go = new GameObject("Dust"); go.SetActive(false); go.transform.SetParent(set, false); go.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            var ps = go.AddComponent<ParticleSystem>(); var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = 6f; main.startSpeed = 0.02f; main.maxParticles = 60;
            main.startSize = new ParticleSystem.MinMaxCurve(0.005f, 0.013f); main.startColor = new Color(1f, 0.82f, 0.55f, 0.35f); main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var em = ps.emission; em.rateOverTime = 9f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(1.8f, 1.1f, 1.8f);
            var no = ps.noise; no.enabled = true; no.strength = 0.04f; no.frequency = 0.4f;
            var fade = ps.colorOverLifetime; fade.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) }); fade.color = gr;
            var pr = go.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = fx.particleMat; pr.shadowCastingMode = ShadowCastingMode.Off; go.SetActive(true);
        }

        /// <summary>After DayCycle has set the street's own: a dark room has next to no sky in it. DayCycle puts the street's back by itself.</summary>
        internal static void RoomAir(float shine = 0.04f)
        {
            RenderSettings.ambientSkyColor = new Color(0.05f, 0.05f, 0.06f); RenderSettings.ambientEquatorColor = new Color(0.04f, 0.04f, 0.045f); RenderSettings.ambientGroundColor = new Color(0.035f, 0.028f, 0.02f); RenderSettings.reflectionIntensity = shine;
        }

        /// <summary>Clothes made for the street's light are too bright under one lamp: this body's own copies of its materials, taken
        /// down, with any glow of theirs off.</summary>
        void Dim(StageActor who, Color tint)
        {
            foreach (var r in who.Root.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null) continue;
                    var m = new Material(ms[i]); made.Add(m); ms[i] = m;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * tint);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                }
                r.sharedMaterials = ms;
            }
        }

        /// <summary>Over the player's shoulder, and slowly in on the money.</summary>
        void BackRoomCamera()
        {
            float k = Mathf.SmoothStep(0f, 1f, age / 5f);
            Look(Vector3.Lerp(new Vector3(0.74f, 1.33f, -2.15f), new Vector3(0.62f, 1.3f, -1.98f), k), new Vector3(0.04f, 1.02f, 0.2f), 36f);
        }
    }
}
