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
        }

        public void ShowOnlineFailure(string message)
        {
            OnlineArrival.Clear();
            RoleLabels = null;
            RolePicked = null;
            Current = Mode.Menu;
            Banner = string.IsNullOrWhiteSpace(message) ? "Online play is unavailable." : message;
        }

        public void EnterCity()
        {
            if (Current != Mode.Online) return;
            RoleLabels = null;
            RolePicked = null;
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
                if (RoleLabels != null)
                {
                    for (int i = 0; i < RoleLabels.Length; i++)
                    {
                        int picked = i;
                        if (GUI.Button(new Rect(x, top, bw, bh), RoleLabels[i], i == 0 ? primaryStyle : buttonStyle))
                            RolePicked?.Invoke(picked);
                        top += bh + gap;
                    }
                }
                if (GUI.Button(new Rect(x, top, bw, bh), "BACK", buttonStyle)) CancelOnline();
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

        static string BuildLabel()
        {
            var t = Resources.Load<TextAsset>("build-label");
            return t != null ? t.text.Trim() : "dev";
        }
    }
}
