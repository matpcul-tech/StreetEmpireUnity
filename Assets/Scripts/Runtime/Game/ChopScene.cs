// The chop shop once a hot car is in the door: ChopRoom is the shop itself (the room, the car, the mechanic and the
// camera), and this is what ShiftDirector talks to, with the strip of text over it: which car, which parts are off, and
// the cut in hand. The HUD's stick and buttons stay on top (their canvas sorts above this one).
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace StreetEmpire.Game
{
    public class ChopScene : MonoBehaviour
    {
        /// <summary>How long the camera stays on the shell after the last part.</summary>
        public const float OutroSeconds = 3f;
        public static ChopScene Instance { get; private set; }
        public static bool Active => Instance != null && Instance.root != null && Instance.root.activeSelf;
        /// <summary>The shop in 3D, null when it is not open.</summary>
        public static ChopRoom Room => Instance != null ? Instance.room : null;

        ChopRoom room;
        GameObject root, track;
        Text title, line, list;
        RectTransform bar;
        Image fade;
        float fadeT;

        static ChopScene Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Chop Scene");
            Instance = go.AddComponent<ChopScene>();
            Instance.Build();
            return Instance;
        }

        public static void Open(CarController car, string name, PlayerMotor player)
        {
            var s = Ensure();
            bool soft = CamFlow.Dissolve();   // the street melts into the shop
            if (s.room != null) s.room.Close();
            s.room = ChopRoom.Open(car, player);
            s.root.SetActive(true);
            s.title.text = "CHOP SHOP  \u00b7  " + name.ToUpperInvariant();
            s.list.text = ""; s.line.text = ""; s.track.SetActive(false);
            s.fadeT = soft ? 0f : 1f; s.fade.color = new Color(0f, 0f, 0f, s.fadeT);
        }

        public static void Close()
        {
            if (Instance == null) return;
            if (Active) CamFlow.Dissolve();
            if (Instance.room != null) Instance.room.Close();
            Instance.room = null;
            if (Instance.root != null) Instance.root.SetActive(false);
        }

        void OnDestroy() { if (room != null) room.Close(); if (Instance == this) Instance = null; }

        /// <summary>One frame of the shop. True when he is at a part, so the cut counts. Without the 3D shop (a car whose mesh
        /// cannot be read) the parts come in order and always count.</summary>
        public static bool Step(float dt, Vector2 stick, bool working, float progress, bool[] done, int wheels, out int part)
        {
            part = -1;
            if (Room != null) { Room.Step(dt, stick, working, progress, done, wheels); part = Room.Part; return Room.Ready; }
            for (int i = 0; done != null && i < done.Length; i++) if (!done[i]) { part = i; return true; }
            return false;
        }

        /// <summary>The parts with the stripped ones checked, the cut in hand (0 to 1), and the line over the bar.</summary>
        public static void Draw(string[] parts, bool[] done, int working, float hold, string say, int wheels = 0)
        {
            if (!Active) return;
            var s = Instance; var sb = new System.Text.StringBuilder();
            for (int i = 0; i < parts.Length; i++)
                sb.Append(i > 0 ? "     " : "").Append(done[i] ? "<color=#7fd6a0>[x] " : i == working ? "<color=#ffc34d>> " : "<color=#ffffff>[ ] ").Append(parts[i]).Append(i == ChopWork.Wheels && wheels > 0 && !done[i] ? " " + wheels + "/" + ChopWork.WheelCount : "").Append("</color>");
            s.list.text = sb.ToString();
            bool inYet = Room == null || Room.RolledIn;
            s.line.text = inYet ? say : "";
            s.track.SetActive(inYet && hold > 0f);
            s.bar.anchorMax = new Vector2(Mathf.Clamp01(hold), 1f);
        }

        /// <summary>Every part is off: the last look at the shell.</summary>
        public static void Finish(string[] parts, bool[] done)
        {
            if (!Active) return;
            if (Room != null) { Room.Step(0f, Vector2.zero, false, 0f, done, ChopWork.WheelCount); Room.Finish(); }
            Draw(parts, done, -1, 0f, "Nothing left but the shell.");
        }

        void Update()
        {
            if (!Active) return;
            fadeT = Mathf.Max(0f, fadeT - Mathf.Min(0.05f, Time.unscaledDeltaTime) / 0.5f);
            fade.color = new Color(0f, 0f, 0f, fadeT);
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
            fade = Fill("Fade", root.transform, Vector2.zero, Vector2.one, Color.black);
            // between the radar on the left and the cash on the right, and between the stick and the buttons
            title = Label("Title", root.transform, font, 40, new Vector2(0.47f, 0.94f), new Color(1f, 0.82f, 0.45f));
            list = Label("Parts", root.transform, font, 30, new Vector2(0.47f, 0.885f), Color.white);
            line = Label("Line", root.transform, font, 34, new Vector2(0.5f, 0.12f), Color.white);
            track = Fill("Hold track", root.transform, new Vector2(0.34f, 0.06f), new Vector2(0.66f, 0.08f), new Color(0f, 0f, 0f, 0.6f)).gameObject;
            bar = Fill("Hold", track.transform, Vector2.zero, new Vector2(0f, 1f), new Color(1f, 0.6f, 0.15f, 0.95f)).rectTransform;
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
            r.sizeDelta = new Vector2(1000f, 60f);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = r.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.85f); sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }
    }
}
