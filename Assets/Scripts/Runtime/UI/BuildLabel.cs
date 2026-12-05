// Shows which build is installed (for example "v0.5 d740c9c") and the frame rate in a corner of the HUD. CI writes
// Assets/Resources/build-label.txt with the commit before it builds; editor and local builds say "dev".
using UnityEngine;
using UnityEngine.UI;

namespace StreetEmpire.UI
{
    [RequireComponent(typeof(Text))]
    public class BuildLabel : MonoBehaviour
    {
        public const string Fallback = "v0.5 dev";
        public static string Label { get { var t = Resources.Load<TextAsset>("build-label"); return t != null && t.text.Trim().Length > 0 ? t.text.Trim() : Fallback; } }
        // the frame rate rides beside it ("v0.5 d740c9c  58 fps  d212 t340k"), averaged over half a second
        Text text; string label; float t; int frames; StreetEmpire.City.PropInstancer[] props;
        void Start() { text = GetComponent<Text>(); label = Label; text.text = label; }
        void Update()
        {
            frames++; t += Time.unscaledDeltaTime;
            if (t < 0.5f) return;
            // and what the prop instancers drew last frame (draw calls, thousands of triangles), so a screenshot
            // from a phone says what the frame cost: the rate fell from 60 to 31 to 44 with nothing here to say why
            if (props == null || props.Length == 0) props = FindObjectsByType<StreetEmpire.City.PropInstancer>(FindObjectsSortMode.None);
            int draws = 0; long tris = 0; foreach (var p in props) if (p != null) { draws += p.LastDraws; tris += p.LastTriangles; }
            text.text = label + "  " + Mathf.RoundToInt(frames / t) + " fps  d" + draws + " t" + (tris / 1000) + "k" + (GraphicsQuality.Scale < 0.999f || GraphicsQuality.ShortShadows ? " s" + Mathf.RoundToInt(GraphicsQuality.Scale * 100f) + (GraphicsQuality.ShortShadows ? "x" : "") : "");
            frames = 0; t = 0f;
        }
    }
}
