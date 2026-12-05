// The graphics setting: Ultra (default) or High, kept between runs. Each tier is its own URP asset made by
// GraphicsSetup (see there). On top, Ultra keeps props and building detail 30% farther (LOD bias 1.3, prop
// draw distance x1.3), High drops them 20% sooner (0.8). The HUD button calls Toggle.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace StreetEmpire.UI
{
    public class GraphicsQuality : MonoBehaviour
    {
        public RenderPipelineAsset high, ultra;
        public Text label;
        public const string Key = "graphics.tier";
        public const int High = 0, Ultra = 1;
        public static int Tier { get; private set; } = Ultra;

        void Awake()
        {
            // a phone build runs at 30 frames a second unless told otherwise (Unity's default on Android and iOS);
            // the HUD read a flat 30 on build dc46ea1. Ask for 60 and let the phone give what it can.
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            Apply(PlayerPrefs.GetInt(Key, Ultra));
        }

        // The frame governor. Ultra asks a phone for a full resolution frame with 4x MSAA, HDR, SSAO and four 4096
        // shadow cascades out to 120 m: it held 60 until the town grew, then read 31 to 44 (builds 1dc9528 and
        // f8b661d). The rate is what is felt, so the picture gives first: when the rate sags the frame is drawn a
        // little smaller and scaled up, and it comes back to full size when there is room. Phones only: an editor
        // or a test run is left exactly as the tier was built.
        public static bool Governor = Application.isMobilePlatform;
        public const float Low = 54f, Roomy = 59f, Down = 0.07f, Up = 0.035f, Floor = 0.68f;
        /// <summary>The share of the tier's own resolution being drawn now (1 is all of it).</summary>
        public static float Scale { get; private set; } = 1f;
        /// <summary>True while the governor has the shadows at half reach.</summary>
        public static bool ShortShadows { get; private set; }
        float baseScale = 1f, baseShadow = 60f, window, hold; int frames, roomy, baseCascades = 2;

        /// <summary>One step of the governor: the scale to use after a window that ran at this many frames a second.
        /// roomy counts the windows in a row with frames to spare; holding is true just after a step down.</summary>
        public static float Next(float scale, float fps, int roomy, bool holding)
        {
            if (fps < Low) return Mathf.Max(Floor, scale - (fps < 40f ? Down * 2f : Down));
            if (fps >= Roomy && roomy >= 4 && !holding) return Mathf.Min(1f, scale + Up);
            return scale;
        }

        void Update()
        {
            if (!Governor) return;
            frames++; window += Time.unscaledDeltaTime; if (hold > 0f) hold -= Time.unscaledDeltaTime;
            if (window < 1f) return;
            float fps = frames / window; frames = 0; window = 0f;
            roomy = fps >= Roomy ? roomy + 1 : 0;
            // the second thing to give: a smaller frame does nothing for a rate held down by draw calls, and every
            // shadow cascade draws the town again. Two steps down and still sagging: half the shadow reach, two cascades.
            if (fps < Low && Scale <= 0.87f && !ShortShadows) { ShortShadows = true; hold = 8f; Push(); return; }
            if (ShortShadows && Scale >= 0.999f && fps >= Roomy && roomy >= 4 && hold <= 0f) { ShortShadows = false; roomy = 0; Push(); return; }
            float next = Next(Scale, fps, roomy, hold > 0f);
            if (Mathf.Approximately(next, Scale)) return;
            if (next < Scale) hold = 8f; else roomy = 0;
            Scale = next; Push();
        }

        void Push()
        {
            var urp = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp == null) return;
            urp.renderScale = Mathf.Clamp(baseScale * Scale, 0.4f, 1f);
            urp.shadowDistance = ShortShadows ? baseShadow * 0.5f : baseShadow;
            urp.shadowCascadeCount = ShortShadows ? Mathf.Min(2, baseCascades) : baseCascades;
        }

        void OnDisable()
        {
            // hand the tier back as it was built
            var urp = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp != null && (Scale < 1f || ShortShadows)) { urp.renderScale = baseScale; urp.shadowDistance = baseShadow; urp.shadowCascadeCount = baseCascades; }
            Scale = 1f; ShortShadows = false;
        }

        public void Toggle() => Apply(Tier == Ultra ? High : Ultra);

        public void Apply(int tier)
        {
            Tier = tier == High ? High : Ultra;
            var asset = Tier == Ultra ? ultra : high;
            // leaving a tier: give it its own scale back before the other one is read
            var was = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (was != null && (Scale < 1f || ShortShadows)) { was.renderScale = baseScale; was.shadowDistance = baseShadow; was.shadowCascadeCount = baseCascades; }
            if (asset != null && QualitySettings.renderPipeline != asset) QualitySettings.renderPipeline = asset;
            var now = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            baseScale = now != null ? now.renderScale : 1f; baseShadow = now != null ? now.shadowDistance : 60f; baseCascades = now != null ? now.shadowCascadeCount : 2;
            ShortShadows = false; Scale = 1f; roomy = 0; hold = 0f; frames = 0; window = 0f;
            float reach = Tier == Ultra ? 1.3f : 0.8f;
            QualitySettings.lodBias = reach;
            foreach (var inst in FindObjectsByType<StreetEmpire.City.PropInstancer>(FindObjectsSortMode.None)) inst.distanceScale = reach;
            PlayerPrefs.SetInt(Key, Tier);
            if (label) label.text = Tier == Ultra ? "GFX ULTRA" : "GFX HIGH";
        }
    }
}
