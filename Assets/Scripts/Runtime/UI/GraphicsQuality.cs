// The graphics setting: Ultra (default), High, or Low, kept between runs. Each tier is its own URP asset made by
// GraphicsSetup (see there). On top, Ultra keeps props and building detail 30% farther (LOD bias 1.3, prop
// draw distance x1.3), High drops them 20% sooner (0.8), Low drops them sooner still (0.65) and turns off the
// near curb micro-detail. The HUD button calls Toggle and cycles Ultra, High, Low.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace StreetEmpire.UI
{
    public class GraphicsQuality : MonoBehaviour
    {
        public RenderPipelineAsset low, high, ultra;
        public Text label;
        public const string Key = "graphics.tier";
        public const int High = 0, Ultra = 1, LowTier = 2;
        public static int Tier { get; private set; } = Ultra;
        public static int AnisoUltra = 8, AnisoHigh = 4, AnisoLow = 2;
        public static bool CurbMicroDetail => Tier != LowTier;

        void Awake()
        {
            // a phone build runs at 30 frames a second unless told otherwise (Unity's default on Android and iOS);
            // the HUD read a flat 30 on build dc46ea1. Ask for 60 and let the phone give what it can.
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            Apply(PlayerPrefs.GetInt(Key, Ultra));
        }

        // The frame governor. Ultra asks a phone for a full resolution frame with 4x MSAA, HDR and four 4096
        // shadow cascades out to 120 m. Healthy frames hold that picture: a 60 Hz phone that counts the mid 50s
        // is not treated as GPU pressure. The picture gives only after several slow seconds in a row, and the
        // 4096 map and 4 cascades stay until the frame is already at the floor and still sagging. Phones only:
        // an editor or a test run is left exactly as the tier was built.
        public static bool Governor = Application.isMobilePlatform;
        // Ultra holds 1.0 while the rate stays at 50 or better. A step down needs four slow seconds under 48,
        // room is 54 or better for two seconds, and shadows shorten only at the floor.
        public const float Low = 48f, Roomy = 54f, Down = 0.05f, Up = 0.06f, Floor = 0.68f;
        public const float UltraHold = 50f;
        /// <summary>Seconds after a scene or a tier starts before the governor judges anything (loading is slow).</summary>
        public const float Settle = 12f;
        public const int RoomyRun = 2, LowRun = 4;
        /// <summary>The share of the tier's own resolution being drawn now (1 is all of it).</summary>
        public static float Scale { get; private set; } = 1f;
        /// <summary>True while the governor has the shadows at half reach.</summary>
        public static bool ShortShadows { get; private set; }
        float baseScale = 1f, baseShadow = 60f, window, hold, settle = Settle; int frames, roomy, lowRun, baseCascades = 2;

        /// <summary>Mip bias for character maps only, at this render scale. log2(scale) is how many mips the smaller
        /// frame would drop. Putting that back on faces keeps a 3.2 m close up nearer full-size sharpness without
        /// drawing the town any bigger. Clamped so a deep drop cannot shimmer. The 0.68 floor stays: raising it
        /// spends the fill rate the governor is there to save.</summary>
        public static float CharMipBias(float scale)
        {
            if (scale >= 0.999f) return 0f;
            return Mathf.Clamp(Mathf.Log(Mathf.Max(scale, 0.5f), 2f), -0.55f, 0f);
        }

        public static int ClampTier(int tier) => tier == High || tier == LowTier ? tier : Ultra;

        public static int NextTier(int tier)
        {
            tier = ClampTier(tier);
            return tier == Ultra ? High : tier == High ? LowTier : Ultra;
        }

        public static string LabelOf(int tier)
        {
            tier = ClampTier(tier);
            return tier == LowTier ? "GFX LOW" : tier == High ? "GFX HIGH" : "GFX ULTRA";
        }

        public static int AnisoOf(int tier)
        {
            tier = ClampTier(tier);
            return tier == Ultra ? AnisoUltra : tier == High ? AnisoHigh : AnisoLow;
        }

        public static float LodReach(int tier)
        {
            tier = ClampTier(tier);
            return tier == Ultra ? 1.3f : tier == High ? 0.8f : 0.65f;
        }

        /// <summary>One step of the governor: the scale to use after a window that ran at this many frames a second.
        /// roomy counts the windows in a row with frames to spare; holding is true just after a step down.
        /// Ultra holds 1.0 on any window at UltraHold or better.</summary>
        public static float Next(float scale, float fps, int roomy, bool holding)
        {
            if (fps >= UltraHold && scale >= 0.999f) return 1f;
            if (fps < Low) return Mathf.Max(Floor, scale - (fps < 36f ? Down * 2f : Down));
            if (fps >= Roomy && roomy >= RoomyRun && !holding) return Mathf.Min(1f, scale + Up);
            return scale;
        }

        void Update()
        {
            if (!Governor) return;
            frames++; window += Time.unscaledDeltaTime; if (hold > 0f) hold -= Time.unscaledDeltaTime;
            if (window < 1f) return;
            float fps = frames / window; frames = 0; window = 0f;
            if (settle > 0f) { settle -= 1f; return; }
            roomy = fps >= Roomy ? roomy + 1 : 0; lowRun = fps < Low ? lowRun + 1 : 0;
            // Ultra keeps full scale and the 4096 4-cascade map on healthy frames, including a 60 Hz phone in the 50s.
            if (Tier == Ultra && fps >= UltraHold && Scale >= 0.999f && !ShortShadows) return;
            if (fps < Low && lowRun < LowRun) return;   // a hitch or two is not sustained GPU pressure
            // shadows give last: only after the frame is already at the floor and still sagging
            if (fps < Low && Scale <= Floor + 0.001f && !ShortShadows) { ShortShadows = true; hold = 6f; lowRun = 0; Push(); return; }
            if (ShortShadows && Scale >= 0.999f && fps >= Roomy && roomy >= RoomyRun && hold <= 0f) { ShortShadows = false; roomy = 0; Push(); return; }
            float next = Next(Scale, fps, roomy, hold > 0f);
            if (Mathf.Approximately(next, Scale)) return;
            if (next < Scale) { hold = 6f; lowRun = 0; } else roomy = 0;
            Scale = next; Push();
        }

        void Push()
        {
            var urp = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp == null) return;
            urp.renderScale = Mathf.Clamp(baseScale * Scale, 0.4f, 1f);
            urp.shadowDistance = ShortShadows ? baseShadow * 0.5f : baseShadow;
            urp.shadowCascadeCount = ShortShadows ? Mathf.Min(2, baseCascades) : baseCascades;
            Shader.SetGlobalFloat("_SE_CharMipBias", CharMipBias(urp.renderScale));
        }

        void OnDisable()
        {
            // hand the tier back as it was built
            var urp = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp != null && (Scale < 1f || ShortShadows)) { urp.renderScale = baseScale; urp.shadowDistance = baseShadow; urp.shadowCascadeCount = baseCascades; }
            Shader.SetGlobalFloat("_SE_CharMipBias", 0f);
            Scale = 1f; ShortShadows = false;
        }

        public void Toggle() => Apply(NextTier(Tier));

        public void Apply(int tier)
        {
            Tier = ClampTier(tier);
            var asset = Tier == Ultra ? ultra : Tier == High ? high : low;
            // leaving a tier: give it its own scale back before the other one is read
            var was = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (was != null && (Scale < 1f || ShortShadows)) { was.renderScale = baseScale; was.shadowDistance = baseShadow; was.shadowCascadeCount = baseCascades; }
            if (asset != null && QualitySettings.renderPipeline != asset) QualitySettings.renderPipeline = asset;
            var now = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            baseScale = now != null ? now.renderScale : 1f; baseShadow = now != null ? now.shadowDistance : 60f; baseCascades = now != null ? now.shadowCascadeCount : 2;
            ShortShadows = false; Scale = 1f; roomy = 0; lowRun = 0; hold = 0f; frames = 0; window = 0f; settle = Settle;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            // Every body is weighted to as many as four bones. The project keeps no quality settings of its own, so a phone got
            // Unity's default of fewer, and a jacket broke in a step across the chest on a run (Matthew's v76z63 shot).
            QualitySettings.skinWeights = SkinWeights.FourBones;
            ApplyAniso(Tier);
            // editor and tests stay on the built mips. A phone on High or Low is already under full size, so faces get the bias now.
            Shader.SetGlobalFloat("_SE_CharMipBias", Governor ? CharMipBias(baseScale) : 0f);
            float reach = LodReach(Tier);
            QualitySettings.lodBias = reach;
            foreach (var inst in FindObjectsByType<StreetEmpire.City.PropInstancer>(FindObjectsSortMode.None)) inst.distanceScale = reach;
            foreach (var curb in FindObjectsByType<StreetEmpire.City.CurbDetail>(FindObjectsSortMode.None)) curb.enabled = CurbMicroDetail;
            PlayerPrefs.SetInt(Key, Tier);
            if (label) label.text = LabelOf(Tier);
        }

        /// <summary>Per texture anisotropic level for the near street maps. Import stays at 8 so Ultra can use it;
        /// High and Low clamp the loaded maps down. Portraits and other unmipped maps stay at 1.</summary>
        public static void ApplyAniso(int tier)
        {
            int level = AnisoOf(tier);
            foreach (var tex in Resources.FindObjectsOfTypeAll<Texture>())
            {
                if (tex == null || tex.mipmapCount <= 1) continue;
                if (!NearStreetMap(tex.name)) continue;
                tex.anisoLevel = level;
            }
        }

        public static bool NearStreetMap(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            if (n.Contains("portrait") || n.Contains("role")) return false;
            return n.Contains("asphalt") || n.Contains("pavement") || n.Contains("concrete") || n.Contains("curb")
                || n.Contains("sidewalk") || n.Contains("ground") || n.Contains("_body") || n.Contains("_wheel")
                || n.Contains("car") || n.Contains("prop") || n.Contains("worn_") || n.Contains("leafy_grass")
                || n.Contains("sparse_grass") || n.Contains("park_dirt");
        }
    }
}
