// The title screen, shown in the Boot scene once the crash report (if any) has been dealt with.
//   Continue        only when a save exists: loads the save straight into play, no opening
//   New Game        with a save, asks "Start over?" first; on Yes the save is wiped. Then the game loads and a new game
//                   plays the One Block opening (a tap skips it) and starts Bag Back on Unc's line. With no clip it
//                   falls back to the old scuffle opening.
//   Watch Opening   plays the clip and comes back here; nothing in the game changes
//   Online          signs in, joins a room, and picks a shift. The other three buttons never start that path.
// Drawn with IMGUI like BootScreen, so the Boot scene needs no canvas or event system. Buttons are big and sit inside the
// phone's safe area. Backdrop: a frame of one-block.mp4 (Resources/title-backdrop.bytes, a JPEG), dimmed.
// Web builds can open it with ?title=save (pretend a save exists, to see Continue) or ?title=confirm (the Start over dialog),
// and ?title=0 or any shot= skips the title so the screenshot tools still land in the game.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using StreetEmpire.Game;

namespace StreetEmpire.Boot
{
    public class TitleScreen : MonoBehaviour
    {
        public enum Mode { Menu, Confirm, Watching, Loading, Online }

        public const string GameScene = "Eastside";
        public const string ConfirmText = "Start over? Your current progress will be lost.";
        const string Tag = "[Title] ";

        /// <summary>Set by Continue; the next MuggerOpening takes it, so a save goes straight into play.</summary>
        public static bool ContinueRequested;
        /// <summary>How a game gets loaded. Tests replace it.</summary>
        public static Action<string> Loader = name => SceneManager.LoadSceneAsync(name);

        public static bool ConsumeContinue() { var c = ContinueRequested; ContinueRequested = false; return c; }

        /// <summary>False for screenshot runs (shot=) and ?title=0: they go straight into the game.</summary>
        public static bool ShouldShow()
        {
            var url = Application.absoluteURL ?? "";
            return !(url.Contains("shot=") || url.Contains("title=0"));
        }

        public Mode Current { get; private set; } = Mode.Menu;
        public bool HasSave { get; private set; }
        public bool ConfirmShowing => Current == Mode.Confirm;
        /// <summary>Status or error line. Empty on a normal offline menu.</summary>
        public string Banner = "";
        public string[] RoleLabels;
        public Action<int> RolePicked;
        public RoleCardView[] RoleCards;
        public int CardHighlight = -1;
        public bool PickingLook;
        public string[] LookNames;
        public string[] LookSlugs;
        public int LookIndex;
        public Action<int> LookChosen;
        public Action PlayChosen;
        public Action BackChosen;
        Vector2 cardScroll;
        Vector2 lookScroll;

        Texture2D backdrop, solidDark, solidLit, solidPanel, solidMid;
        GUIStyle titleStyle, buttonStyle, primaryStyle, yesStyle, bodyStyle, smallStyle;
        int styleHeight;

        void Start()
        {
            HasSave = SaveGame.Exists();
            var url = Application.absoluteURL ?? "";
            if (url.Contains("title=save")) HasSave = true;
            if (url.Contains("title=confirm")) { HasSave = true; Current = Mode.Confirm; }
            var bytes = Resources.Load<TextAsset>("title-backdrop");
            if (bytes != null)
            {
                backdrop = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!backdrop.LoadImage(bytes.bytes, true)) { Destroy(backdrop); backdrop = null; }
            }
            // the Boot scene's camera has no listener, and the clip has sound
            if (FindFirstObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            // the app got as far as its menu, so the last run counts as started (see BootDiagnostics)
            BootDiagnostics.Mark(BootDiagnostics.OkMarker);
            BootDiagnostics.Write("title up, save=" + HasSave);
            Debug.Log(Tag + "up, save exists: " + HasSave);
        }

        void OnDestroy()
        {
            if (backdrop != null) Destroy(backdrop);
            if (solidDark != null) Destroy(solidDark);
            if (solidLit != null) Destroy(solidLit);
            if (solidPanel != null) Destroy(solidPanel);
            if (solidMid != null) Destroy(solidMid);
        }

        // ---- the actions (the buttons call these; tests do too) ----

        public bool PressContinue()
        {
            if (Current != Mode.Menu || !HasSave) return false;
            Debug.Log(Tag + "Continue");
            OnlineArrival.Clear();
            ContinueRequested = true;
            Go();
            return true;
        }

        /// <summary>The only path that signs in or joins a room. Failure returns to this menu with Banner set.</summary>
        public bool PressOnline()
        {
            if (Current != Mode.Menu) return false;
            Debug.Log(Tag + "Online");
            OnlineArrival.Clear();
            Current = Mode.Online;
            Banner = "Connecting...";
            RoleLabels = null;
            RolePicked = null;
            return OnlineLaunch.Begin(this);
        }

        public void ShowRoles(string[] labels, Action<int> picked)
        {
            if (Current != Mode.Online) return;
            RoleLabels = labels;
            RolePicked = picked;
            RoleCards = null;
            PickingLook = false;
        }

        /// <summary>Opens the shift cards without signing in. The menu capture uses this.</summary>
        public void PrepareOnline()
        {
            Current = Mode.Online;
            Banner = "";
            PickingLook = false;
        }

        public void ShowCards(RoleCardView[] cards, int highlight, Action<int> picked, Action play, Action back)
        {
            if (Current != Mode.Online) return;
            RoleCards = cards;
            CardHighlight = highlight;
            RolePicked = picked;
            PlayChosen = play;
            BackChosen = back;
            PickingLook = false;
            RoleLabels = null;
        }

        public void ShowLooks(string[] names, int highlight, Action<int> chosen, Action play, Action back, string[] slugs = null)
        {
            if (Current != Mode.Online) return;
            LookNames = names;
            LookSlugs = slugs;
            LookIndex = highlight;
            LookChosen = chosen;
            PlayChosen = play;
            BackChosen = back;
            PickingLook = true;
        }

        public void ShowOnlineFailure(string message)
        {
            OnlineArrival.Clear();
            RoleLabels = null;
            RolePicked = null;
            RoleCards = null;
            PickingLook = false;
            Current = Mode.Menu;
            Banner = string.IsNullOrWhiteSpace(message) ? "Online play is unavailable." : message;
        }

        public void EnterCity()
        {
            if (Current != Mode.Online) return;
            RoleLabels = null;
            RolePicked = null;
            RoleCards = null;
            PickingLook = false;
            Go();
        }

        public bool CancelOnline()
        {
            if (Current != Mode.Online) return false;
            Debug.Log(Tag + "Online cancelled");
            OnlineLaunch.Cancel();
            OnlineArrival.Clear();
            RoleLabels = null;
            RolePicked = null;
            RoleCards = null;
            PickingLook = false;
            Banner = "";
            Current = Mode.Menu;
            return true;
        }

        /// <summary>With a save: shows the Start over dialog. Without one: starts a new game at once.</summary>
        public bool PressNewGame()
        {
            if (Current != Mode.Menu) return false;
            Debug.Log(Tag + "New Game, save exists: " + HasSave);
            OnlineArrival.Clear();
            if (HasSave) { Current = Mode.Confirm; return true; }
            NewGame();
            return true;
        }

        public bool ConfirmYes()
        {
            if (Current != Mode.Confirm) return false;
            NewGame();
            return true;
        }

        public bool ConfirmCancel()
        {
            if (Current != Mode.Confirm) return false;
            Debug.Log(Tag + "Start over cancelled, the save is kept");
            Current = Mode.Menu;
            return true;
        }

        /// <summary>Plays the opening and comes back to the menu. Nothing in the game changes.</summary>
        public bool PressWatchOpening()
        {
            if (Current != Mode.Menu) return false;
            var ov = FindFirstObjectByType<OpeningVideo>();
            if (ov == null)
            {
                ov = gameObject.AddComponent<OpeningVideo>();
                ov.standalone = true;   // set before its Start: no game behind it, so it must not start the new game flow
            }
            Current = Mode.Watching;
            if (!OpeningVideo.Replay(() => { if (Current == Mode.Watching) Current = Mode.Menu; Debug.Log(Tag + "back at the title"); }))
            {
                Debug.Log(Tag + "no opening to watch");
                Current = Mode.Menu;
                return false;
            }
            return true;
        }

        void NewGame()
        {
            Debug.Log(Tag + "starting over");
            SaveGame.Wipe();
            ContinueRequested = false;
            HasSave = false;
            Go();
        }

        void Go()
        {
            Banner = "";
            Current = Mode.Loading;
            BootDiagnostics.Write("title: loading " + GameScene);
            Loader(GameScene);
        }

        // ---- drawing ----

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        void MakeStyles()
        {
            if (titleStyle != null && styleHeight == Screen.height) return;
            styleHeight = Screen.height;
            solidDark ??= Solid(new Color(0.05f, 0.05f, 0.06f, 0.82f));
            solidLit ??= Solid(new Color(0.96f, 0.5f, 0.08f, 1f));
            solidPanel ??= Solid(new Color(0.06f, 0.06f, 0.07f, 1f));
            solidMid ??= Solid(new Color(0.24f, 0.24f, 0.27f, 1f));
            int fs = Mathf.Max(18, Screen.height / 20);
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(30, Screen.height / 8), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.96f, 0.5f, 0.08f) } };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = fs, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            buttonStyle.normal.background = buttonStyle.hover.background = solidDark; buttonStyle.active.background = buttonStyle.focused.background = solidLit;
            buttonStyle.normal.textColor = buttonStyle.hover.textColor = Color.white; buttonStyle.active.textColor = buttonStyle.focused.textColor = Color.black;
            primaryStyle = new GUIStyle(buttonStyle);
            primaryStyle.normal.background = primaryStyle.hover.background = solidLit; primaryStyle.active.background = primaryStyle.focused.background = solidDark;
            primaryStyle.normal.textColor = primaryStyle.hover.textColor = Color.black; primaryStyle.active.textColor = primaryStyle.focused.textColor = Color.white;
            yesStyle = new GUIStyle(buttonStyle);
            yesStyle.normal.background = yesStyle.hover.background = solidMid;
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(18, Screen.height / 24), alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = Color.white } };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 50), alignment = TextAnchor.LowerLeft, normal = { textColor = new Color(1f, 1f, 1f, 0.6f) } };
        }

        /// <summary>The safe area in IMGUI coordinates (top left origin), so a notch or the gesture bar never covers a button.</summary>
        static Rect SafeRect()
        {
            var sa = Screen.safeArea;
            if (sa.width <= 0f || sa.height <= 0f) return new Rect(0, 0, Screen.width, Screen.height);
            return new Rect(sa.x, Screen.height - sa.yMax, sa.width, sa.height);
        }

        void DrawBackdrop()
        {
            var full = new Rect(0, 0, Screen.width, Screen.height);
            GUI.color = Color.white;
            if (backdrop != null)
            {
                // fill the screen, cropping the longer side
                float screenAspect = (float)Screen.width / Screen.height, texAspect = (float)backdrop.width / backdrop.height;
                var uv = new Rect(0, 0, 1, 1);
                if (screenAspect > texAspect) { uv.height = texAspect / screenAspect; uv.y = (1f - uv.height) / 2f; }
                else { uv.width = screenAspect / texAspect; uv.x = (1f - uv.width) / 2f; }
                GUI.DrawTextureWithTexCoords(full, backdrop, uv);
            }
            GUI.color = new Color(0f, 0f, 0f, backdrop != null ? 0.5f : 1f);
            GUI.DrawTexture(full, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void OnGUI()
        {
            if (Current == Mode.Watching) return;
            MakeStyles();
            DrawBackdrop();
            var sa = SafeRect();
            float h = sa.height;
            var titleRect = new Rect(sa.x, sa.y + h * 0.06f, sa.width, h * 0.24f);
            var shadow = titleRect; shadow.x += 3f; shadow.y += 3f;
            var keep = titleStyle.normal.textColor;
            titleStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f); GUI.Label(shadow, "STREET EMPIRE", titleStyle);
            titleStyle.normal.textColor = keep; GUI.Label(titleRect, "STREET EMPIRE", titleStyle);
            GUI.Label(new Rect(sa.x + 12f, sa.yMax - Screen.height / 20f - 8f, sa.width * 0.6f, Screen.height / 20f), BuildLabel(), smallStyle);

            if (Current == Mode.Loading)
            {
                GUI.Label(new Rect(sa.x, sa.y + h * 0.55f, sa.width, h * 0.12f), "Loading...", bodyStyle);
                return;
            }

            int rows = Current == Mode.Online ? 1 + (RoleLabels != null ? RoleLabels.Length : 0) : (HasSave ? 4 : 3);
            float gap = h * 0.02f;
            float room = (h * 0.56f - gap * Mathf.Max(0, rows - 1)) / Mathf.Max(1, rows);
            float bh = Mathf.Min(room, Mathf.Max(48f, h * 0.14f));
            if (rows > 5) bh = Mathf.Max(36f, Mathf.Min(bh, room));
            else if (bh < 48f) bh = 48f;
            float bw = Mathf.Min(sa.width * 0.72f, Screen.height * 1.1f);
            float top = sa.y + h * 0.32f, x = sa.x + (sa.width - bw) / 2f;
            if (!string.IsNullOrEmpty(Banner) && Current != Mode.Confirm)
            {
                GUI.Label(new Rect(sa.x + 16f, sa.y + h * 0.26f, sa.width - 32f, h * 0.08f), Banner, bodyStyle);
                top = sa.y + h * 0.36f;
            }
            if (Current == Mode.Online)
            {
                if (RoleCards != null && RoleCards.Length > 0 && !PickingLook)
                    DrawRoleCards(sa);
                else if (PickingLook)
                    DrawLooks(sa);
                else if (RoleLabels != null)
                {
                    for (int i = 0; i < RoleLabels.Length; i++)
                    {
                        int picked = i;
                        if (GUI.Button(new Rect(x, top, bw, bh), RoleLabels[i], i == 0 ? primaryStyle : buttonStyle))
                            RolePicked?.Invoke(picked);
                        top += bh + gap;
                    }
                    if (GUI.Button(new Rect(x, top, bw, bh), "BACK", buttonStyle)) CancelOnline();
                }
                else if (GUI.Button(new Rect(x, top, bw, bh), "BACK", buttonStyle)) CancelOnline();
                return;
            }
            if (Current == Mode.Menu)
            {
                if (HasSave)
                {
                    if (GUI.Button(new Rect(x, top, bw, bh), "CONTINUE", primaryStyle)) PressContinue();
                    top += bh + gap;
                }
                if (GUI.Button(new Rect(x, top, bw, bh), "NEW GAME", HasSave ? buttonStyle : primaryStyle)) PressNewGame();
                top += bh + gap;
                if (GUI.Button(new Rect(x, top, bw, bh), "WATCH OPENING", buttonStyle)) PressWatchOpening();
                top += bh + gap;
                if (GUI.Button(new Rect(x, top, bw, bh), "ONLINE", buttonStyle)) PressOnline();
            }

            if (Current == Mode.Confirm)
            {
                float pw = Mathf.Min(sa.width * 0.8f, Screen.height * 1.5f), ph = h * 0.5f;
                var panel = new Rect(sa.x + (sa.width - pw) / 2f, sa.y + h * 0.35f, pw, ph);
                GUI.DrawTexture(panel, solidPanel);
                GUI.Label(new Rect(panel.x + 24f, panel.y + 12f, panel.width - 48f, ph * 0.46f), ConfirmText, bodyStyle);
                float by = panel.y + ph * 0.56f, bw2 = (pw - 72f) / 2f, bh2 = Mathf.Max(64f, h * 0.15f);
                if (GUI.Button(new Rect(panel.x + 24f, by, bw2, bh2), "YES", yesStyle)) ConfirmYes();
                if (GUI.Button(new Rect(panel.x + 48f + bw2, by, bw2, bh2), "CANCEL", primaryStyle)) ConfirmCancel();
            }
        }

        float CardScale()
        {
            float scale = Mathf.Min(Screen.width, Screen.height) / 1080f;
            return scale < 0.55f ? 0.55f : scale;
        }

        void DrawRoleCards(Rect sa)
        {
            float scale = CardScale();
            float cardH = 200f * scale;
            float gap = 12f * scale;
            float bw = Mathf.Min(sa.width * 0.86f, 720f * scale);
            float x = sa.x + (sa.width - bw) / 2f;
            float top = sa.y + sa.height * 0.30f;
            float backH = 96f * scale;
            float viewH = sa.yMax - top - backH - gap * 2f;
            var view = new Rect(x, top, bw, Mathf.Max(cardH, viewH));
            float contentH = RoleCards.Length * (cardH + gap);
            var inner = new Rect(0f, 0f, bw - 24f, contentH);
            cardScroll = GUI.BeginScrollView(view, cardScroll, inner);
            for (int i = 0; i < RoleCards.Length; i++)
            {
                var card = RoleCards[i];
                var rect = new Rect(0f, i * (cardH + gap), inner.width, cardH);
                bool on = i == CardHighlight;
                DrawCard(rect, card, on, scale);
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                {
                    CardHighlight = i;
                    RolePicked?.Invoke(i);
                }
            }
            GUI.EndScrollView();
            if (GUI.Button(new Rect(x, sa.yMax - backH - 8f, bw, backH), "BACK", buttonStyle))
            {
                if (BackChosen != null) BackChosen();
                else CancelOnline();
            }
        }

        void DrawCard(Rect rect, RoleCardView card, bool on, float scale)
        {
            var accent = Rgb(card != null ? card.Accent : 0x888888);
            GUI.color = Color.white;
            GUI.DrawTexture(rect, Plate(on), ScaleMode.StretchToFill);
            float bar = (on ? 9f : 5f) * scale;
            GUI.color = new Color(accent.r, accent.g, accent.b, on ? 1f : 0.8f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, bar, rect.height), Texture2D.whiteTexture);
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.22f);
            GUI.DrawTexture(new Rect(rect.x + bar, rect.y, bar * 1.4f, rect.height), Texture2D.whiteTexture);
            float photoW = rect.height * 0.92f;
            var photo = new Rect(rect.x, rect.y, photoW, rect.height);
            var face = card != null ? Portrait(card.Portrait) : null;
            if (face != null && face.texture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(photo, face.texture, ScaleMode.ScaleAndCrop);
                GUI.DrawTexture(new Rect(photo.xMax - photoW * 0.34f, photo.y, photoW * 0.34f, photo.height), EdgeFade());
            }
            else
                DrawCrewMark(new Rect(photo.x + 14f * scale, photo.y + 18f * scale, photoW - 28f * scale, photo.height - 36f * scale));
            float textX = photo.xMax + 16f * scale;
            float textRight = rect.xMax - 16f * scale;
            float textW = textRight - textX;
            var nameStyle = new GUIStyle(bodyStyle) { fontSize = Mathf.RoundToInt(34f * scale), alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            var lineStyle = new GUIStyle(bodyStyle) { fontSize = Mathf.RoundToInt(16f * scale), alignment = TextAnchor.UpperLeft, wordWrap = true, normal = { textColor = new Color(0.78f, 0.76f, 0.72f) } };
            var chipStyle = new GUIStyle(bodyStyle) { fontSize = Mathf.RoundToInt(14f * scale), alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = true, padding = new RectOffset(8, 8, 2, 2), normal = { textColor = new Color(0.08f, 0.07f, 0.05f) } };
            var badgeStyle = new GUIStyle(bodyStyle) { fontSize = Mathf.RoundToInt(14f * scale), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = accent } };
            GUI.color = Color.white;
            float badgeW = 92f * scale;
            float badgeH = 28f * scale;
            var badge = new Rect(textRight - badgeW, rect.y + 14f * scale, badgeW, badgeH);
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.18f);
            GUI.DrawTexture(badge, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(badge, card != null ? card.Rank : "", badgeStyle);
            GUI.Label(new Rect(textX, rect.y + 12f * scale, textW - badgeW - 8f * scale, 40f * scale), card != null ? card.Title : "", nameStyle);
            GUI.Label(new Rect(textX, rect.y + 54f * scale, textW, 62f * scale), card != null ? card.Blurb : "", lineStyle);
            string pay = card != null ? card.Pay : "";
            var chip = new Rect(textX, rect.yMax - 14f * scale - 40f * scale, textW, 40f * scale);
            GUI.color = accent;
            GUI.DrawTexture(chip, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(chip, pay, chipStyle);
        }

        static void DrawCrewMark(Rect r)
        {
            GUI.color = new Color(0.10f, 0.08f, 0.06f, 1f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            // Four crews, one band each: red, blue, gold, orange. Not a letter.
            int[] bands = { 0xc23b3b, 0x3d5a80, 0xd4a017, 0xe07a2f };
            float gap = r.height * 0.04f;
            float h = (r.height - gap * 5f) / 4f;
            float inset = r.width * 0.12f;
            for (int i = 0; i < bands.Length; i++)
            {
                GUI.color = Rgb(bands[i]);
                float y = r.y + gap + i * (h + gap);
                float shrink = i == 3 ? inset * 0.35f : 0f;
                GUI.DrawTexture(new Rect(r.x + inset + shrink, y, r.width - (inset + shrink) * 2f, h), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }

        static Texture2D plate, plateOn, edgeFade;

        static Texture2D Plate(bool on)
        {
            if (on)
            {
                if (plateOn == null) plateOn = Ramp(new Color(0.10f, 0.09f, 0.08f), new Color(0.16f, 0.12f, 0.08f));
                return plateOn;
            }
            if (plate == null) plate = Ramp(new Color(0.05f, 0.05f, 0.055f), new Color(0.09f, 0.08f, 0.07f));
            return plate;
        }

        static Texture2D EdgeFade()
        {
            if (edgeFade != null) return edgeFade;
            edgeFade = new Texture2D(16, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int x = 0; x < 16; x++)
            {
                float a = x / 15f;
                edgeFade.SetPixel(x, 0, new Color(0.07f, 0.06f, 0.055f, a));
            }
            edgeFade.Apply();
            return edgeFade;
        }

        static Texture2D Ramp(Color top, Color bottom)
        {
            var t = new Texture2D(1, 24, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 24; y++)
                t.SetPixel(0, y, Color.Lerp(bottom, top, y / 23f));
            t.Apply();
            return t;
        }

        static void Frame(Rect rect, Color color, float thick)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thick), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thick, rect.width, thick), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thick, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - thick, rect.y, thick, rect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void DrawLooks(Rect sa)
        {
            float scale = CardScale();
            float gap = 12f * scale;
            bool wide = sa.width > sa.height;
            float bw = Mathf.Min(sa.width * 0.9f, 900f * scale);
            float x = sa.x + (sa.width - bw) / 2f;
            float top = sa.y + sa.height * 0.28f;
            float backH = 88f * scale;
            float playH = 104f * scale;
            float preview = Mathf.Min(wide ? bw * 0.42f : bw, 420f * scale);
            var previewRect = wide
                ? new Rect(x, top, preview, preview)
                : new Rect(x + (bw - preview) / 2f, top, preview, preview);
            string name = "";
            if (LookNames != null && LookIndex >= 0 && LookIndex < LookNames.Length) name = LookNames[LookIndex];
            GUI.color = Color.white;
            GUI.DrawTexture(previewRect, Plate(true), ScaleMode.StretchToFill);
            GUI.color = new Color(0.96f, 0.72f, 0.38f, 1f);
            GUI.DrawTexture(new Rect(previewRect.x, previewRect.y, 6f * scale, previewRect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            float nameH = 40f * scale;
            var plate = new Rect(previewRect.x + 8f * scale, previewRect.y + 8f * scale, previewRect.width - 16f * scale, previewRect.height - nameH - 16f * scale);
            DrawPortrait(plate, SlugAt(LookIndex), "");
            var plateName = new GUIStyle(bodyStyle) { fontSize = Mathf.RoundToInt(22f * scale), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            GUI.Label(new Rect(previewRect.x, previewRect.yMax - nameH - 4f * scale, previewRect.width, nameH), name, plateName);
            float listX = wide ? x + preview + gap : x;
            float listY = wide ? top : top + preview + gap;
            float listW = wide ? bw - preview - gap : bw;
            float listBottom = sa.yMax - playH - backH - gap * 3f;
            float listH = Mathf.Max(80f, listBottom - listY);
            int count = LookNames != null ? LookNames.Length : 0;
            float rowH = 120f * scale;
            var view = new Rect(listX, listY, listW, listH);
            var inner = new Rect(0f, 0f, listW - 24f, count * (rowH + gap));
            lookScroll = GUI.BeginScrollView(view, lookScroll, inner);
            for (int i = 0; i < count; i++)
            {
                var rect = new Rect(0f, i * (rowH + gap), inner.width, rowH);
                bool on = i == LookIndex;
                GUI.color = Color.white;
                GUI.DrawTexture(rect, Plate(on), ScaleMode.StretchToFill);
                GUI.color = new Color(0.96f, 0.62f, 0.22f, on ? 1f : 0.35f);
                GUI.DrawTexture(new Rect(rect.x, rect.y, (on ? 8f : 4f) * scale, rect.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                float thumb = rect.height;
                float textX = 16f * scale;
                var face = Portrait(SlugAt(i));
                if (face != null && face.texture != null)
                {
                    GUI.DrawTexture(new Rect(rect.x, rect.y, thumb, thumb), face.texture, ScaleMode.ScaleAndCrop);
                    textX = thumb + 16f * scale;
                }
                var nameStyle = new GUIStyle(bodyStyle) { fontSize = Mathf.RoundToInt(28f * scale), alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
                GUI.Label(new Rect(rect.x + textX, rect.y, rect.width - textX - 16f * scale, rect.height), LookNames[i], nameStyle);
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                {
                    LookIndex = i;
                    LookChosen?.Invoke(i);
                }
            }
            GUI.EndScrollView();
            float by = sa.yMax - playH - backH - gap * 2f;
            if (GUI.Button(new Rect(x, by, bw, playH), "PLAY", primaryStyle)) PlayChosen?.Invoke();
            if (GUI.Button(new Rect(x, by + playH + gap, bw, backH), "BACK", buttonStyle))
            {
                if (BackChosen != null) BackChosen();
                else CancelOnline();
            }
        }

        void DrawPortrait(Rect rect, string slug, string name)
        {
            var face = Portrait(slug);
            if (face != null && face.texture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(rect, face.texture, ScaleMode.ScaleToFit);
                return;
            }
            GUI.color = new Color(0.12f, 0.12f, 0.14f, 0.95f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rect, string.IsNullOrEmpty(name) ? slug : name, bodyStyle);
        }

        string SlugAt(int i)
        {
            if (LookSlugs != null && i >= 0 && i < LookSlugs.Length && !string.IsNullOrEmpty(LookSlugs[i]))
                return LookSlugs[i];
            if (LookNames != null && i >= 0 && i < LookNames.Length)
                return SlugOfLabel(LookNames[i]);
            return "";
        }

        public RolePortraitTable Portraits;
        RolePortraitTable book;

        Sprite Portrait(string slug)
        {
            if (book == null)
            {
                if (Portraits != null) book = Portraits;
                else
                {
                    var boot = GetComponent<BootScreen>();
                    if (boot != null) book = boot.Portraits;
                }
            }
            return book != null ? book.Face(slug) : null;
        }

        static string SlugOfLabel(string label)
        {
            if (string.IsNullOrEmpty(label)) return "";
            switch (label)
            {
                case "SWAT A": return "swat-m-1";
                case "SWAT B": return "swat-m-2";
                case "SWAT C": return "swat-f-1";
                case "DETECTIVE A": return "det-m-1";
                case "DETECTIVE B": return "det-f-1";
                case "PATROL A": return "cop-rp-m-1";
                case "PATROL B": return "cop-rp-f-1";
                case "BUS A": return "bus-m-1";
                case "BUS B": return "bus-f-1";
                case "CAB A": return "cab-m-1";
                case "CAB B": return "cab-f-1";
                case "EMS": return "ems-m-1";
                case "MECHANIC": return "mech-m-1";
                default: return label;
            }
        }

        static Color Rgb(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        static string BuildLabel()
        {
            var t = Resources.Load<TextAsset>("build-label");
            return t != null ? t.text.Trim() : "dev";
        }
    }

    public class RoleCardView
    {
        public string Title = "";
        public string Blurb = "";
        public string Pay = "";
        public string Rank = "";
        public int Accent;
        public string Portrait = "";
    }
}
