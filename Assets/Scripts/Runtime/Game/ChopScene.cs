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
        // the car on the lift, side on: its parts come off as they are stripped (left door = front door, right door = rear)
        Image[] partImg;
        CanvasGroup[] partFade;
        Vector2[] partHome;
        bool[] gone;
        float[] goneT;
        RectTransform tool;
        Image[] sparks;
        float[] sparkT;
        Vector2 sparkAt;
        int workingPart = -1;
        static Sprite disc;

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
            for (int i = 0; i < s.partImg.Length; i++)
            {
                s.gone[i] = false; s.goneT[i] = 0f;
                s.partImg[i].rectTransform.anchoredPosition = s.partHome[i];
                s.partImg[i].rectTransform.localRotation = Quaternion.identity;
                s.partFade[i].alpha = 1f;
            }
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
            s.workingPart = hold > 0f && working >= 0 && working < s.partImg.Length ? working : -1;
            for (int i = 0; i < s.partImg.Length && i < done.Length; i++)
                if (done[i] && !s.gone[i]) { s.gone[i] = true; s.goneT[i] = 0f; s.Burst(s.partHome[i]); }
        }

        /// <summary>Sparks: a white flash when a part comes off.</summary>
        public static void Spark() { if (Instance != null) Instance.flashT = 0.35f; }

        void Update()
        {
            if (!Active) return;
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            flashT = Mathf.Max(0f, flashT - dt);
            flash.color = new Color(1f, 0.92f, 0.7f, flashT * 1.2f);
            float pulse = 0.10f + 0.04f * Mathf.Sin(t * 2.3f);
            glow.color = new Color(1f, 0.55f, 0.15f, pulse);
            for (int i = 0; i < partImg.Length; i++)
            {
                var r = partImg[i].rectTransform;
                float a;
                if (gone[i])
                {
                    // off the car: it lifts away, tips and fades
                    goneT[i] += dt;
                    float k = Mathf.Clamp01(goneT[i] / 0.7f);
                    r.anchoredPosition = partHome[i] + new Vector2((i == 3 ? 1f : -1f) * 160f * k, 140f * k - 60f * k * k);
                    r.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 25f : -25f) * k);
                    a = 1f - k;
                }
                else
                {
                    r.anchoredPosition = partHome[i];
                    // the part in hand shakes under the tools
                    if (i == workingPart) r.anchoredPosition += new Vector2(Mathf.Sin(t * 47f) * 3f, Mathf.Cos(t * 39f) * 2f);
                    a = i == workingPart ? 0.75f + 0.25f * Mathf.Sin(t * 12f) : 1f;
                }
                partFade[i].alpha = a;
            }
            if (workingPart >= 0)
            {
                tool.gameObject.SetActive(true);
                tool.anchoredPosition = partHome[workingPart] + new Vector2(70f, 70f);
                tool.localRotation = Quaternion.Euler(0f, 0f, 30f + Mathf.Sin(t * 18f) * 35f);
                if (Random.value < dt * 14f) Burst(partHome[workingPart], 3);
            }
            else tool.gameObject.SetActive(false);
            for (int i = 0; i < sparks.Length; i++)
            {
                if (sparkT[i] <= 0f) { sparks[i].color = Color.clear; continue; }
                sparkT[i] -= dt;
                var sr = sparks[i].rectTransform;
                sr.anchoredPosition += (Vector2)(sr.localRotation * Vector3.right) * 420f * dt;
                sparks[i].color = new Color(1f, 0.75f, 0.25f, Mathf.Clamp01(sparkT[i] * 3f));
            }
        }

        /// <summary>Sparks fly from a point on the car.</summary>
        void Burst(Vector2 at, int count = 14)
        {
            for (int n = 0, i = 0; i < sparks.Length && n < count; i++)
            {
                if (sparkT[i] > 0f) continue;
                sparkT[i] = 0.25f + Random.value * 0.3f;
                var r = sparks[i].rectTransform;
                r.anchoredPosition = at;
                r.localRotation = Quaternion.Euler(0f, 0f, Random.value * 360f);
                n++;
            }
        }

        static Sprite Disc()
        {
            if (disc != null) return disc;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = x - n / 2f + 0.5f, dy = y - n / 2f + 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                byte a = (byte)(255f * Mathf.Clamp01(n / 2f - d));
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px); tex.Apply();
            disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            return disc;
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
            Fill("Dark", root.transform, Vector2.zero, Vector2.one, new Color(0.035f, 0.032f, 0.03f, 1f));
            glow = Fill("Work light", root.transform, new Vector2(0.38f, 0.25f), new Vector2(0.86f, 0.8f), new Color(1f, 0.55f, 0.15f, 0.1f));
            BuildCar(root.transform);
            Fill("Bar top", root.transform, new Vector2(0f, 0.88f), Vector2.one, Color.black);
            Fill("Bar bottom", root.transform, Vector2.zero, new Vector2(1f, 0.12f), Color.black);
            title = Label("Title", root.transform, font, 54, new Vector2(0.5f, 0.8f), new Color(1f, 0.82f, 0.45f));
            list = Label("Parts", root.transform, font, 50, new Vector2(0.24f, 0.52f), Color.white);
            list.alignment = TextAnchor.MiddleLeft;
            list.rectTransform.sizeDelta = new Vector2(620f, 360f);
            line = Label("Line", root.transform, font, 40, new Vector2(0.5f, 0.27f), new Color(1f, 1f, 1f, 0.95f));
            var track = Fill("Hold track", root.transform, new Vector2(0.3f, 0.19f), new Vector2(0.7f, 0.215f), new Color(1f, 1f, 1f, 0.15f));
            bar = Fill("Hold", track.transform, Vector2.zero, new Vector2(0f, 1f), new Color(1f, 0.6f, 0.15f, 0.95f)).rectTransform;
            flash = Fill("Sparks", root.transform, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f));
            flash.raycastTarget = false;
            root.SetActive(false);
        }

        void BuildCar(Transform parent)
        {
            var stage = Rect("Car", parent, new Vector2(0.62f, 0.52f), new Vector2(0.62f, 0.52f));
            stage.sizeDelta = Vector2.zero;
            Image Piece(string name, Vector2 at, Vector2 size, Color color, bool round = false)
            {
                var r = Rect(name, stage, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                r.sizeDelta = size; r.anchoredPosition = at;
                var img = r.gameObject.AddComponent<Image>();
                img.color = color; img.raycastTarget = false;
                if (round) img.sprite = Disc();
                return img;
            }
            var paint = new Color(0.55f, 0.58f, 0.62f);
            Piece("Lift", new Vector2(0f, -150f), new Vector2(760f, 16f), new Color(0.35f, 0.33f, 0.3f));
            Piece("Lift post", new Vector2(0f, -190f), new Vector2(40f, 80f), new Color(0.3f, 0.28f, 0.25f));
            Piece("Body", new Vector2(0f, -40f), new Vector2(660f, 120f), paint);
            Piece("Cabin", new Vector2(-40f, 60f), new Vector2(360f, 90f), paint * 0.85f);
            Piece("Glass", new Vector2(-40f, 62f), new Vector2(320f, 64f), new Color(0.2f, 0.26f, 0.32f));
            Piece("Bumper F", new Vector2(338f, -60f), new Vector2(20f, 50f), new Color(0.2f, 0.2f, 0.2f));
            Piece("Lamp", new Vector2(320f, -20f), new Vector2(26f, 18f), new Color(1f, 0.9f, 0.6f));
            partImg = new Image[4];
            partImg[0] = Piece("Front door", new Vector2(-10f, -35f), new Vector2(150f, 105f), paint * 1.08f);
            partImg[1] = Piece("Rear door", new Vector2(-170f, -35f), new Vector2(150f, 105f), paint * 1.02f);
            partImg[2] = Piece("Hood", new Vector2(225f, 28f), new Vector2(210f, 22f), paint * 1.12f);
            var wheel = new Color(0.08f, 0.08f, 0.09f);
            partImg[3] = Piece("Wheels", new Vector2(210f, -105f), new Vector2(120f, 120f), wheel, true);
            var rear = Piece("Rear wheel", new Vector2(-420f, 0f), new Vector2(120f, 120f), wheel, true);
            rear.rectTransform.SetParent(partImg[3].rectTransform, false);   // both wheels come off together
            Piece("Hub", Vector2.zero, new Vector2(46f, 46f), new Color(0.6f, 0.6f, 0.6f), true).rectTransform.SetParent(partImg[3].rectTransform, false);
            Piece("Hub R", new Vector2(-420f, 0f), new Vector2(46f, 46f), new Color(0.6f, 0.6f, 0.6f), true).rectTransform.SetParent(partImg[3].rectTransform, false);
            partHome = new Vector2[4];
            partFade = new CanvasGroup[4];
            for (int i = 0; i < 4; i++) { partHome[i] = partImg[i].rectTransform.anchoredPosition; partFade[i] = partImg[i].gameObject.AddComponent<CanvasGroup>(); }
            gone = new bool[4]; goneT = new float[4];
            tool = Piece("Wrench", Vector2.zero, new Vector2(110f, 16f), new Color(0.85f, 0.85f, 0.88f)).rectTransform;
            tool.pivot = new Vector2(0f, 0.5f);
            sparks = new Image[40]; sparkT = new float[40];
            for (int i = 0; i < sparks.Length; i++) { sparks[i] = Piece("Spark", Vector2.zero, new Vector2(14f, 3f), Color.clear); }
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
