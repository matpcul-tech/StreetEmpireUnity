// The inside of the chop shop, as a cinematic: once a hot car rolls in the door, the street gives way to the shop
// (letterboxed, lit like a back garage) and the mechanic strips it part by part on the same Use button, so the shop's
// interior never has to be built. The HUD buttons stay on top (their canvas sorts above this one).
using UnityEngine;
using UnityEngine.UI;

namespace StreetEmpire.Game
{
    public class ChopScene : MonoBehaviour
    {
        public static ChopScene Instance { get; private set; }
        public static bool Active => Instance != null && Instance.root != null && Instance.root.activeSelf;

        GameObject root;
        Text title, line, list;
        RectTransform bar;
        Image flash, glow;
        float flashT;

        static ChopScene Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Chop Scene");
            Instance = go.AddComponent<ChopScene>();
            Instance.Build();
            return Instance;
        }

        public static void Open(string car)
        {
            var s = Ensure();
            s.root.SetActive(true);
            s.title.text = "INSIDE THE SHOP  \u00b7  " + car.ToUpperInvariant();
            s.flashT = 0f;
        }

        public static void Close() { if (Instance != null && Instance.root != null) Instance.root.SetActive(false); }

        /// <summary>One frame of the scene: the parts with the stripped ones checked, the hold on the part in hand (0 to 1),
        /// and the line under it.</summary>
        public static void Draw(string[] parts, bool[] done, int working, float hold, string say)
        {
            if (!Active) return;
            var s = Instance;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                string mark = done[i] ? "[x] " : i == working ? "> " : "[ ] ";
                sb.Append(mark).Append(parts[i]).Append('\n');
            }
            s.list.text = sb.ToString();
            s.line.text = say;
            s.bar.anchorMax = new Vector2(Mathf.Clamp01(hold), 1f);
        }

        /// <summary>Sparks: a white flash when a part comes off.</summary>
        public static void Spark() { if (Instance != null) Instance.flashT = 0.35f; }

        void Update()
        {
            if (!Active) return;
            flashT = Mathf.Max(0f, flashT - Time.unscaledDeltaTime);
            flash.color = new Color(1f, 0.92f, 0.7f, flashT * 1.6f);
            float pulse = 0.18f + 0.06f * Mathf.Sin(Time.unscaledTime * 2.3f);
            glow.color = new Color(1f, 0.55f, 0.15f, pulse);
        }

        void Build()
        {
            var canvasGo = new GameObject("Chop Scene UI");
            canvasGo.transform.SetParent(transform, false);
            var c = canvasGo.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 5;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            root = Rect("Root", canvasGo.transform, Vector2.zero, Vector2.one).gameObject;
            Fill("Dark", root.transform, Vector2.zero, Vector2.one, new Color(0.05f, 0.045f, 0.04f, 0.96f));
            glow = Fill("Work light", root.transform, new Vector2(0.15f, 0.2f), new Vector2(0.85f, 0.85f), new Color(1f, 0.55f, 0.15f, 0.2f));
            Fill("Bar top", root.transform, new Vector2(0f, 0.88f), Vector2.one, Color.black);
            Fill("Bar bottom", root.transform, Vector2.zero, new Vector2(1f, 0.12f), Color.black);
            title = Label("Title", root.transform, font, 54, new Vector2(0.5f, 0.8f), new Color(1f, 0.82f, 0.45f));
            list = Label("Parts", root.transform, font, 50, new Vector2(0.5f, 0.52f), Color.white);
            list.alignment = TextAnchor.MiddleLeft;
            list.rectTransform.sizeDelta = new Vector2(620f, 360f);
            line = Label("Line", root.transform, font, 40, new Vector2(0.5f, 0.27f), new Color(1f, 1f, 1f, 0.95f));
            var track = Fill("Hold track", root.transform, new Vector2(0.3f, 0.19f), new Vector2(0.7f, 0.215f), new Color(1f, 1f, 1f, 0.15f));
            bar = Fill("Hold", track.transform, Vector2.zero, new Vector2(0f, 1f), new Color(1f, 0.6f, 0.15f, 0.95f)).rectTransform;
            flash = Fill("Sparks", root.transform, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f));
            flash.raycastTarget = false;
            root.SetActive(false);
        }

        static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
            return r;
        }

        static Image Fill(string name, Transform parent, Vector2 min, Vector2 max, Color color)
        {
            var img = Rect(name, parent, min, max).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static Text Label(string name, Transform parent, Font font, int size, Vector2 at, Color color)
        {
            var r = Rect(name, parent, at, at);
            r.sizeDelta = new Vector2(1500f, 90f);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
