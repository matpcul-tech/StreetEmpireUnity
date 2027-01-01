// The title screen, shown in the Boot scene once the crash report (if any) has been dealt with.
//   Continue        only when a save exists: loads the save straight into play, no opening
//   New Game        with a save, asks "Start over?" first. Then it asks which side: the street or the badge, and only then is
//                   the old save wiped. The badge starts the police story (Game.BadgeStory). On the street, a new game
//                   plays the One Block opening (a tap skips it) and starts Bag Back on Unc's line. With no clip it
//                   falls back to the old scuffle opening.
//   Watch Opening   plays the clip and comes back here; nothing in the game changes
//   Online          signs in, joins a room, and picks a shift. The other three buttons never start that path.
// Drawn with IMGUI like BootScreen, so the Boot scene needs no canvas or event system. Buttons are big and sit inside the
// phone's safe area. Backdrop: a frame of one-block.mp4 (Resources/title-backdrop.bytes, a JPEG), dimmed, unless a mesh
// is already in front of the boot camera. Home, shift cards, and the room list share MenuTheme.
// Web builds can open it with ?title=save (pretend a save exists, to see Continue) or ?title=confirm (the Start over dialog),
// and ?title=0 or any shot= skips the title so the screenshot tools still land in the game.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using StreetEmpire.Game;
using StreetEmpire.Sim;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.UI;

namespace StreetEmpire.Boot
{
    public class TitleScreen : MonoBehaviour
    {
        public enum Mode { Menu, Confirm, Watching, Loading, Online, Side }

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
        public Action<int> LookAsked;
        public Action QuickJoin;
        public Action CreateRoom;
        public Action<string> JoinListed;
        public int Tab;
        public int ShiftIndex;
        public bool PortalReady;
        public string PortalNote = "";
        public string[] PortalLines = new string[0];
        public string[] PortalIds = new string[0];
        public static Func<MenuPurse> ReadPurse = () => default;
        public static Func<int[]> ReadRanks;
        public static Func<int, int, bool> ShiftSpawn;
        public static Func<string, bool> SpawnSlug;
        public static Action RestoreLook;
        public bool CastOpen;
        public bool SettingsOpen;
        public bool PreviewOpen;
        public string PreviewSlug = "";
        public Action<string> CastStart;
        Vector2 cardScroll;
        Vector2 lookScroll;
        Vector2 roomScroll;
        Vector2 castScroll;
        int castTab;

        Texture2D backdrop, solidDark, solidLit, solidPanel, solidMid;
        GUIStyle titleStyle, buttonStyle, primaryStyle, yesStyle, bodyStyle, smallStyle, lookStyle, linkStyle, menuStyle, continueStyle, brandWhite, brandOrange, brandSmall, statusStyle;
        Font display;
        int styleHeight;

        void Start()
        {
            HasSave = SaveGame.Exists();
            var url = Application.absoluteURL ?? "";
            if (url.Contains("title=save")) HasSave = true;
            if (url.Contains("title=confirm")) { HasSave = true; Current = Mode.Confirm; }
            display = Resources.Load<Font>("Fonts/BebasNeue-Regular");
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
            if (BadgeStory.Exists())
            {
                if (!BadgeStory.Resume()) return false;
                Current = Mode.Loading;
                return true;
            }
            ContinueRequested = true;
            if (RestoreLook != null) RestoreLook();
            Go();
            return true;
        }

        /// <summary>The only path that signs in or joins a room. Failure returns to this menu with Banner set.</summary>
        public bool PressOnline()
        {
            if (Current == Mode.Online) return true;
            if (Current != Mode.Menu) return false;
            Debug.Log(Tag + "Online");
            OnlineArrival.Clear();
            CastOpen = false;
            PreviewOpen = false;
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
            PortalReady = false;
        }

        public void ShowPortal(string[] lines, string[] ids, string note)
        {
            if (Current != Mode.Online) return;
            PortalLines = lines ?? new string[0];
            PortalIds = ids ?? new string[0];
            PortalNote = note ?? "";
            PortalReady = true;
            RoleCards = null;
            RoleLabels = null;
            PickingLook = false;
            Tab = MenuShell.TabOnline;
        }

        public bool OpenShifts()
        {
            if (Current != Mode.Menu) return false;
            OpenCast(slug => { LocalStart(slug); });
            return true;
        }

        public void OpenCast(Action<string> start)
        {
            if (Current != Mode.Menu && Current != Mode.Online) return;
            CastStart = start;
            CastOpen = true;
            castTab = 0;
            PreviewOpen = false;
            PreviewSlug = "";
            RoleCards = null;
            PickingLook = false;
            if (Current == Mode.Menu) Tab = MenuShell.TabShifts;
        }

        bool LocalStart(string slug)
        {
            if (Current != Mode.Menu || Tab != MenuShell.TabShifts) return false;
            if (SpawnSlug == null || !SpawnSlug(slug)) return false;
            Banner = "";
            CastOpen = false;
            PreviewOpen = false;
            Current = Mode.Loading;
            return true;
        }

        public bool PressShift(int index)
        {
            if (Current != Mode.Menu || Tab != MenuShell.TabShifts) return false;
            if (index < 0 || index >= RoleLineup.Offered.Length) return false;
            ShiftIndex = index;
            if (ShiftSpawn == null || !ShiftSpawn(index, LookIndex)) return false;
            Banner = "";
            RoleCards = null;
            PickingLook = false;
            Current = Mode.Loading;
            return true;
        }

        void BuildShiftCards()
        {
            int[] ranks = ReadRanks != null ? ReadRanks() : null;
            var built = RoleMenu.Build(false, ranks);
            var views = new RoleCardView[built.Length];
            for (int i = 0; i < built.Length; i++)
            {
                views[i] = new RoleCardView
                {
                    Title = built[i].Name,
                    Blurb = built[i].Blurb,
                    Pay = built[i].Pay,
                    Rank = built[i].RankLine,
                    Accent = built[i].Accent,
                    Portrait = built[i].Portrait,
                };
            }
            RoleCards = views;
            CardHighlight = -1;
            RolePicked = index => { PressShift(index); };
            LookAsked = AskLook;
            BackChosen = CloseShifts;
        }

        void CloseShifts()
        {
            Tab = MenuShell.TabHome;
            RoleCards = null;
            PickingLook = false;
            CastOpen = false;
            PreviewOpen = false;
        }

        void LeaveCast()
        {
            bool online = Current == Mode.Online;
            CloseShifts();
            if (online) CancelOnline();
        }

        void AskLook(int index)
        {
            if (Current != Mode.Menu || index < 0 || index >= RoleLineup.Offered.Length) return;
            ShiftIndex = index;
            int role = RoleLineup.Offered[index];
            LookIndex = 0;
            ShowLooks(RoleMenu.ChoicesOf(role, false), 0, i => LookIndex = i, () => PressShift(index), () => PickingLook = false, RoleMenu.SlugsOf(role, false));
        }

        public void ShowLooks(string[] names, int highlight, Action<int> chosen, Action play, Action back, string[] slugs = null)
        {
            if (Current != Mode.Online && Current != Mode.Menu) return;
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
            PortalReady = false;
            PortalLines = new string[0];
            Current = Mode.Menu;
            Tab = MenuShell.TabHome;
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
            PortalReady = false;
            PortalLines = new string[0];
            Banner = "";
            Tab = MenuShell.TabHome;
            Current = Mode.Menu;
            return true;
        }

        /// <summary>With a save: shows the Start over dialog. Without one: straight to picking a side.</summary>
        public bool PressNewGame()
        {
            if (Current != Mode.Menu) return false;
            Debug.Log(Tag + "New Game, save exists: " + HasSave);
            OnlineArrival.Clear();
            Current = HasSave ? Mode.Confirm : Mode.Side;
            return true;
        }

        public bool ConfirmYes()
        {
            if (Current != Mode.Confirm) return false;
            Current = Mode.Side;
            return true;
        }

        /// <summary>The street: the save is wiped and the crew game starts with its opening.</summary>
        public bool PickStreet()
        {
            if (Current != Mode.Side) return false;
            NewGame();
            return true;
        }

        /// <summary>The badge: the save is wiped and the police story starts on patrol.</summary>
        public bool PickBadge(bool female)
        {
            if (Current != Mode.Side) return false;
            Debug.Log(Tag + "the badge, female " + female);
            if (!BadgeStory.StartNew(female)) { Current = Mode.Menu; HasSave = SaveGame.Exists(); return false; }
            ContinueRequested = false;
            HasSave = false;
            Banner = "";
            Current = Mode.Loading;
            return true;
        }

        /// <summary>Back to the menu from the two sides. Nothing was wiped.</summary>
        public bool LeaveSides()
        {
            if (Current != Mode.Side) return false;
            Current = Mode.Menu;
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

        void MakeStyles()
        {
            if (titleStyle != null && styleHeight == Screen.height) return;
            styleHeight = Screen.height;
            solidDark ??= MenuTheme.Solid(MenuTheme.Ink);
            solidLit ??= MenuTheme.Solid(MenuTheme.Accent);
            solidPanel ??= MenuTheme.Solid(MenuTheme.Panel);
            solidMid ??= MenuTheme.Solid(MenuTheme.Mid);
            int fs = MenuTheme.ButtonSize(Screen.height);
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = MenuTheme.LabelSize(Screen.height), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = MenuTheme.Accent } };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = fs, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            buttonStyle.normal.background = buttonStyle.hover.background = solidDark; buttonStyle.active.background = buttonStyle.focused.background = solidLit;
            buttonStyle.normal.textColor = buttonStyle.hover.textColor = Color.white; buttonStyle.active.textColor = buttonStyle.focused.textColor = Color.black;
            primaryStyle = new GUIStyle(buttonStyle);
            primaryStyle.normal.background = primaryStyle.hover.background = solidLit; primaryStyle.active.background = primaryStyle.focused.background = solidDark;
            primaryStyle.normal.textColor = primaryStyle.hover.textColor = Color.black; primaryStyle.active.textColor = primaryStyle.focused.textColor = Color.white;
            yesStyle = new GUIStyle(buttonStyle);
            yesStyle.normal.background = yesStyle.hover.background = solidMid;
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = MenuTheme.BodySize(Screen.height), alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = Color.white } };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = MenuTheme.LinkSize(Screen.height), alignment = TextAnchor.LowerLeft, normal = { textColor = new Color(1f, 1f, 1f, 0.6f) } };
            lookStyle = new GUIStyle(buttonStyle) { fontSize = MenuTheme.LinkSize(Screen.height) };
            linkStyle = new GUIStyle(GUI.skin.label) { fontSize = MenuTheme.LinkSize(Screen.height), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, normal = { textColor = MenuTheme.Accent } };
            var clear = MenuTheme.Solid(new Color(0f, 0f, 0f, 0f));
            linkStyle.normal.background = linkStyle.hover.background = linkStyle.active.background = linkStyle.focused.background = clear;
            menuStyle = new GUIStyle(linkStyle) { fontSize = MenuTheme.LabelSize(Screen.height), alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            menuStyle.normal.background = menuStyle.hover.background = menuStyle.active.background = menuStyle.focused.background = clear;
            continueStyle = new GUIStyle(menuStyle) { fontSize = MenuTheme.ButtonSize(Screen.height), fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(22, 8, 0, 0), normal = { textColor = Color.white } };
            continueStyle.normal.background = continueStyle.hover.background = continueStyle.active.background = continueStyle.focused.background = clear;
            brandWhite = new GUIStyle(menuStyle) { fontSize = MenuTheme.TitleSize(Screen.height), alignment = TextAnchor.UpperLeft, normal = { textColor = Color.white } };
            brandOrange = new GUIStyle(brandWhite) { fontSize = MenuTheme.TitleSize(Screen.height) + MenuTheme.LinkSize(Screen.height), normal = { textColor = MenuTheme.Accent } };
            brandSmall = new GUIStyle(smallStyle) { fontSize = MenuTheme.LinkSize(Screen.height), alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.92f, 0.92f, 0.92f, 0.9f) } };
            statusStyle = new GUIStyle(smallStyle) { fontSize = MenuTheme.LinkSize(Screen.height), alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            if (display != null)
            {
                menuStyle.font = continueStyle.font = brandWhite.font = brandOrange.font = brandSmall.font = statusStyle.font = linkStyle.font = display;
            }
        }

        /// <summary>The safe area in IMGUI coordinates (top left origin), so a notch or the gesture bar never covers a button.</summary>
        static Rect SafeRect() => MenuTheme.Safe();

        void DrawBackdrop()
        {
            var full = new Rect(0, 0, Screen.width, Screen.height);
            GUI.color = Color.white;
            if (backdrop != null)
            {
                // A slow drift of the crop window. One texture, no extra pass.
                float screenAspect = (float)Screen.width / Screen.height, texAspect = (float)backdrop.width / backdrop.height;
                var uv = new Rect(0, 0, 1, 1);
                if (screenAspect > texAspect) { uv.height = texAspect / screenAspect; uv.y = (1f - uv.height) / 2f; }
                else { uv.width = screenAspect / texAspect; uv.x = (1f - uv.width) / 2f; }
                float drift = Mathf.Sin(Time.unscaledTime * 0.18f);
                float bob = Mathf.Sin(Time.unscaledTime * 0.11f);
                uv.x += drift * uv.width * 0.04f;
                uv.y += bob * uv.height * 0.03f;
                if (uv.x < 0f) uv.x = 0f;
                if (uv.y < 0f) uv.y = 0f;
                if (uv.xMax > 1f) uv.x -= uv.xMax - 1f;
                if (uv.yMax > 1f) uv.y -= uv.yMax - 1f;
                GUI.DrawTextureWithTexCoords(full, backdrop, uv);
            }
            GUI.color = new Color(0f, 0f, 0f, backdrop != null ? 0.12f : 1f);
            GUI.DrawTexture(full, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width * 0.46f, Screen.height), MenuTheme.LeftFade(), ScaleMode.StretchToFill, true);
            GUI.DrawTexture(new Rect(0f, Screen.height * 0.55f, Screen.width, Screen.height * 0.45f), MenuTheme.BottomFade(), ScaleMode.StretchToFill, true);
        }

        void OnGUI()
        {
            if (Current == Mode.Watching) return;
            MakeStyles();
            DrawBackdrop();
            var sa = SafeRect();
            float h = sa.height;
            if (Current == Mode.Loading)
            {
                DrawBrand(MenuShell.Layout(sa.x, sa.y, sa.width, sa.height, MenuShell.TabHome).Bar);
                GUI.Label(new Rect(sa.x, sa.y + h * 0.55f, sa.width, h * 0.12f), "Loading...", bodyStyle);
                return;
            }
            if (Current == Mode.Confirm)
            {
                DrawConfirm(sa);
                return;
            }
            if (Current == Mode.Side)
            {
                DrawSides(sa);
                return;
            }
            if (Current == Mode.Menu && SettingsOpen)
            {
                DrawSettings(sa);
                return;
            }
            if (Current == Mode.Online)
            {
                if (RoleCards != null && RoleCards.Length > 0 && !PickingLook)
                    DrawRoleCards(sa);
                else if (PickingLook)
                    DrawLooks(sa);
                else if (RoleLabels != null)
                    DrawRoleLabels(sa);
                else if (CastOpen)
                {
                    if (PreviewOpen) DrawPreview(sa);
                    else DrawCast(sa);
                }
                else
                    DrawPortal(sa);
                return;
            }
            if (PickingLook)
            {
                DrawLooks(sa);
                return;
            }
            if (Tab == MenuShell.TabShifts && CastOpen)
            {
                if (PreviewOpen) DrawPreview(sa);
                else DrawCast(sa);
                return;
            }
            DrawHome(sa);
        }

        static Rect Box(MenuBox b) => new Rect(b.X, b.Y, b.W, b.H);

        MenuPurse Purse() => ReadPurse != null ? ReadPurse() : default;

        void DrawHome(Rect sa)
        {
            var place = MenuShell.Layout(sa.x, sa.y, sa.width, sa.height, MenuShell.TabHome);
            DrawBrand(place.Bar);
            if (HasSave)
            {
                GUI.DrawTexture(Box(place.Play), MenuTheme.ContinueWash(), ScaleMode.StretchToFill, true);
                if (GUI.Button(Box(place.Play), "CONTINUE", continueStyle)) PressContinue();
                string status = BadgeStory.Exists() ? BadgeStory.StatusLine() : MenuShell.StatusLine(ReadFacts());
                if (!string.IsNullOrEmpty(status))
                    GUI.Label(Box(place.Status), status, statusStyle);
            }
            if (!string.IsNullOrEmpty(Banner))
                GUI.Label(new Rect(place.Status.X, place.Status.Bottom, place.Status.W, 28f), Banner, smallStyle);
            float step = place.ItemShifts.Y - place.ItemNew.Y;
            float itemY = HasSave ? place.ItemNew.Y : place.Play.Y;
            if (GUI.Button(new Rect(place.ItemNew.X, itemY, place.ItemNew.W, place.ItemNew.H), "NEW GAME", menuStyle)) PressNewGame();
            if (GUI.Button(new Rect(place.ItemShifts.X, itemY + step, place.ItemShifts.W, place.ItemShifts.H), "SHIFTS", menuStyle)) OpenShifts();
            if (GUI.Button(new Rect(place.ItemOnline.X, itemY + step * 2f, place.ItemOnline.W, place.ItemOnline.H), "ONLINE", menuStyle)) PressOnline();
            if (GUI.Button(new Rect(place.ItemSettings.X, itemY + step * 3f, place.ItemSettings.W, place.ItemSettings.H), "SETTINGS", menuStyle)) SettingsOpen = true;
            var watch = new GUIStyle(linkStyle) { alignment = TextAnchor.MiddleRight, fontSize = MenuTheme.LinkSize(Screen.height) };
            if (GUI.Button(Box(place.Watch), "WATCH OPENING", watch)) PressWatchOpening();
            var stamp = new GUIStyle(smallStyle) { alignment = TextAnchor.UpperRight, fontSize = Mathf.Max(11, MenuTheme.LinkSize(Screen.height) - 4), normal = { textColor = new Color(0.75f, 0.75f, 0.75f, 0.85f) } };
            GUI.Label(new Rect(place.Watch.X, place.Watch.Bottom, place.Watch.W, 22f), BuildLabel(), stamp);
        }

        readonly Dictionary<int, GUIStyle[]> brandCache = new Dictionary<int, GUIStyle[]>();
        int brandCacheScreen = -1;
        int brandCacheWidth = -1;

        void DrawBrand(MenuBox bar)
        {
            // Bebas draws its capitals in the upper part of the line box. Keep each word apart, and put PORT CALDER
            // wholly below EMPIRE so the subtitle stays readable.
            int key = Mathf.RoundToInt(bar.H);
            if (brandCacheScreen != Screen.height) { brandCache.Clear(); brandCacheScreen = Screen.height; }
            if (brandCacheWidth != Screen.width) { brandCache.Clear(); brandCacheWidth = Screen.width; }
            if (!brandCache.TryGetValue(key, out var styles))
            {
                styles = new[]
                {
                    new GUIStyle(brandWhite) { fontSize = Mathf.RoundToInt(bar.H * 0.34f), wordWrap = false, clipping = TextClipping.Overflow },
                    new GUIStyle(brandOrange) { fontSize = Mathf.RoundToInt(bar.H * 0.41f), wordWrap = false, clipping = TextClipping.Overflow },
                    new GUIStyle(brandSmall) { fontSize = Mathf.Max(brandSmall.fontSize, Mathf.RoundToInt(bar.H * 0.10f)), wordWrap = false, clipping = TextClipping.Overflow },
                };
                float widest = Mathf.Max(styles[0].CalcSize(new GUIContent("STREET")).x, styles[1].CalcSize(new GUIContent("EMPIRE")).x);
                float available = Mathf.Max(40f, Screen.width - bar.X - 16f);
                if (widest > available)
                {
                    float fit = available / widest;
                    foreach (var st in styles) st.fontSize = Mathf.Max(12, Mathf.FloorToInt(st.fontSize * fit));
                }
                brandCache[key] = styles;
            }
            var street = styles[0]; var empire = styles[1]; var sub = styles[2];
            float streetH = street.fontSize * 1.25f;
            float empireH = empire.fontSize * 1.25f;
            float empireY = bar.Y + street.fontSize * 1.0f;
            GUI.Label(new Rect(bar.X, bar.Y, bar.W * 2f, streetH), "STREET", street);
            GUI.Label(new Rect(bar.X, empireY, bar.W * 2f, empireH), "EMPIRE", empire);
            float subH = sub.fontSize + 12f;
            float subY = empireY + empire.fontSize * 1.08f;
            float ruleW = Mathf.Max(72f, bar.H * 0.30f);
            GUI.color = MenuTheme.Accent;
            GUI.DrawTexture(new Rect(bar.X, subY + subH * 0.5f - 1.5f, ruleW, Mathf.Max(3f, bar.H * 0.014f)), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Spaced(new Rect(bar.X + ruleW + sub.fontSize * 0.6f, subY, bar.W * 2f, subH), "PORT CALDER", sub);
        }

        static void Spaced(Rect rect, string text, GUIStyle style)
        {
            if (style == null || string.IsNullOrEmpty(text)) return;
            float x = rect.x;
            float gap = style.fontSize * 0.28f;
            for (int i = 0; i < text.Length; i++)
            {
                string ch = text[i].ToString();
                float w = style.CalcSize(new GUIContent(ch)).x;
                GUI.Label(new Rect(x, rect.y, w + 2f, rect.height), ch, style);
                x += w + gap;
            }
        }

        MenuShell.HomeFacts ReadFacts()
        {
            var facts = new MenuShell.HomeFacts();
            if (!HasSave) return facts;
            var purse = Purse();
            if (purse.Known && purse.Rank >= 1)
            {
                facts.Show = true;
                facts.HasRank = true;
                facts.Rank = purse.Rank;
                facts.HasCash = true;
                facts.Cash = purse.Cash;
            }
            string saved = PlayerPrefs.GetString(TurfWar.SaveKey, "");
            if (string.IsNullOrEmpty(saved)) return facts;
            try
            {
                var state = JsonUtility.FromJson<TurfState>(saved);
                if (state == null) return facts;
                facts.Show = true;
                facts.HasBlocks = true;
                facts.Blocks = state.Owned(Turf.You);
                var me = state.Crew(Turf.You);
                if (me != null)
                {
                    facts.HasCash = true;
                    facts.Cash = Mathf.RoundToInt(me.cash);
                }
            }
            catch (System.Exception) { }
            return facts;
        }

        void DrawSettings(Rect sa)
        {
            var place = MenuShell.Layout(sa.x, sa.y, sa.width, sa.height, MenuShell.TabHome);
            GUI.Label(new Rect(place.Bar.X, place.Bar.Y, place.Bar.W, place.Bar.H * 0.4f), "SETTINGS", brandWhite);
            int tier = GraphicsQuality.ClampTier(PlayerPrefs.GetInt(GraphicsQuality.Key, GraphicsQuality.Ultra));
            string label = GraphicsQuality.LabelOf(tier);
            if (GUI.Button(Box(place.ItemNew), label, menuStyle))
            {
                PlayerPrefs.SetInt(GraphicsQuality.Key, GraphicsQuality.NextTier(tier));
                PlayerPrefs.Save();
            }
            if (GUI.Button(Box(place.ItemShifts), StreetEmpire.Audio.MusicVolume.Label, menuStyle))
                StreetEmpire.Audio.MusicVolume.Cycle();
            DrawBack(sa, () => SettingsOpen = false);
        }

        void DrawLogo(MenuBox bar)
        {
            var mark = MenuTheme.Wordmark();
            if (mark == null) return;
            float h = bar.H * 0.92f;
            float w = h * mark.width / Mathf.Max(1, mark.height);
            if (w > bar.W * 0.92f) { w = bar.W * 0.92f; h = w * mark.height / Mathf.Max(1, mark.width); }
            GUI.color = new Color(1f, 0.55f, 0.12f, 0.35f);
            GUI.DrawTexture(new Rect(bar.X + (bar.W - w) / 2f - 6f, bar.Y + (bar.H - h) / 2f + 8f, w + 12f, h), mark, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(bar.X + (bar.W - w) / 2f, bar.Y + (bar.H - h) / 2f, w, h), mark, ScaleMode.ScaleToFit, true);
        }

        void DrawPickCard(MenuShell.Place place)
        {
            float bottom = place.Goals.Bottom > place.Player.Bottom ? place.Goals.Bottom : place.Player.Bottom;
            var card = new Rect(place.Player.X, place.Player.Y, place.Player.W, bottom - place.Player.Y);
            if (solidPanel != null) GUI.DrawTexture(card, solidPanel);
            float photo = Mathf.Min(card.width * 0.86f, card.height * 0.68f);
            var face = new Rect(card.x + (card.width - photo) / 2f, card.y + 18f, photo, photo);
            DrawFace(face, CastBoard.Showcase, false);
            float bh = Mathf.Max(64f, place.Play.H * 0.7f);
            var cta = new Rect(card.x + 28f, card.yMax - 18f - bh, card.width - 56f, bh);
            if (GUI.Button(cta, CastBoard.PickShift, primaryStyle)) OpenShifts();
        }

        void DrawSavedCard(MenuShell.Place place, MenuPurse purse)
        {
            if (solidPanel != null) GUI.DrawTexture(Box(place.Player), solidPanel);
            float photo = Mathf.Min(place.Player.W * 0.46f, place.Player.H - 24f);
            var face = new Rect(place.Player.X + 12f, place.Player.Y + 12f, photo, photo);
            bool crew = string.IsNullOrEmpty(purse.Slug);
            DrawFace(face, crew ? CastBoard.CrewSlug : purse.Slug, crew);
            var name = new GUIStyle(bodyStyle) { alignment = TextAnchor.UpperLeft, fontSize = MenuTheme.LabelSize(Screen.height), fontStyle = FontStyle.Bold };
            name.normal.textColor = purse.Accent == 0 ? MenuTheme.Accent : Rgb(purse.Accent);
            float textX = face.xMax + 16f;
            float textW = place.Player.Right - textX - 12f;
            GUI.Label(new Rect(textX, face.y + 8f, textW, 52f), MenuShell.RoleText(purse), name);
            var line = new GUIStyle(bodyStyle) { alignment = TextAnchor.UpperLeft, fontSize = MenuTheme.BodySize(Screen.height) };
            GUI.Label(new Rect(textX, face.y + 64f, textW, 40f), MenuShell.RankText(purse), line);
            GUI.Label(new Rect(textX, face.y + 108f, textW, 40f), MenuShell.CashText(purse), line);
            if (!MenuShell.HasGoals(purse)) return;
            if (solidPanel != null) GUI.DrawTexture(Box(place.Goals), solidPanel);
            GUI.Label(new Rect(place.Goals.X + 16f, place.Goals.Y + 10f, place.Goals.W - 32f, place.Goals.H - 16f),
                "DAILY SHIFT\n" + purse.Goal0 + "\n" + purse.Goal1 + "\n" + purse.Goal2, line);
        }

        void DrawNav(MenuShell.Place place)
        {
            TabButton(place.NavHome, "HOME", MenuTheme.IconHome, Tab == MenuShell.TabHome && Current == Mode.Menu, () =>
            {
                if (Current == Mode.Online) CancelOnline();
                Tab = MenuShell.TabHome;
                CastOpen = false;
                PreviewOpen = false;
                PickingLook = false;
                RoleCards = null;
            });
            TabButton(place.NavShifts, "SHIFTS", MenuTheme.IconShifts, Tab == MenuShell.TabShifts || (CastOpen && Current == Mode.Menu), () => OpenShifts());
            TabButton(place.NavOnline, "ONLINE", MenuTheme.IconOnline, Current == Mode.Online, () => PressOnline());
        }

        void TabButton(MenuBox box, string label, int icon, bool on, Action act)
        {
            if (GUI.Button(Box(box), "", on ? primaryStyle : buttonStyle)) act();
            float s = Mathf.Min(box.H * 0.42f, 56f);
            GUI.color = on ? Color.black : Color.white;
            GUI.DrawTexture(new Rect(box.X + (box.W - s) / 2f, box.Y + box.H * 0.1f, s, s), MenuTheme.TabIcon(icon), ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
            var style = new GUIStyle(linkStyle) { alignment = TextAnchor.LowerCenter, fontSize = MenuTheme.LinkSize(Screen.height) };
            style.normal.textColor = on ? Color.black : Color.white;
            GUI.Label(new Rect(box.X, box.Y, box.W, box.H - 8f), label, style);
        }

        void DrawPurseStrip(Rect sa)
        {
            var purse = Purse();
            string text = purse.Known
                ? MenuShell.RoleText(purse) + "    " + MenuShell.RankText(purse) + "    " + MenuShell.XpText(purse) + "    " + MenuShell.CashText(purse)
                : MenuShell.NoPurse;
            var style = new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.Max(16, Screen.height / 40) };
            GUI.Label(new Rect(sa.x + 16f, sa.y + 8f, sa.width * 0.7f, Mathf.Max(36f, sa.height * 0.045f)), text, style);
        }

        void DrawPortal(Rect sa)
        {
            var place = MenuShell.Layout(sa.x, sa.y, sa.width, sa.height, MenuShell.TabOnline);
            DrawLogo(place.Bar);
            if (solidPanel != null) GUI.DrawTexture(Box(place.List), solidPanel);
            if (!PortalReady)
            {
                GUI.Label(Box(place.List), string.IsNullOrEmpty(Banner) ? "Connecting..." : Banner, bodyStyle);
            }
            else if (PortalLines == null || PortalLines.Length == 0)
            {
                float photo = Mathf.Min(place.List.W * 0.55f, place.List.H * 0.42f);
                var face = new Rect(place.List.X + (place.List.W - photo) / 2f, place.List.Y + 24f, photo, photo);
                DrawFace(face, CastBoard.Showcase, false);
                var note = new Rect(place.List.X + 16f, face.yMax + 12f, place.List.W - 32f, 80f);
                GUI.Label(note, string.IsNullOrEmpty(PortalNote) ? MenuShell.EmptyRooms : PortalNote, bodyStyle);
            }
            else
            {
                float rowH = Mathf.Max(64f, place.List.H * 0.22f);
                var inner = new Rect(0f, 0f, place.List.W - 24f, PortalLines.Length * (rowH + 8f));
                roomScroll = GUI.BeginScrollView(Box(place.List), roomScroll, inner);
                for (int i = 0; i < PortalLines.Length; i++)
                {
                    int row = i;
                    if (GUI.Button(new Rect(0f, i * (rowH + 8f), inner.width, rowH), PortalLines[i], buttonStyle) && JoinListed != null && PortalIds != null && row < PortalIds.Length)
                        JoinListed(PortalIds[row]);
                }
                GUI.EndScrollView();
            }
            if (!string.IsNullOrEmpty(Banner) && PortalReady)
                GUI.Label(new Rect(place.List.X, place.List.Y - 28f, place.List.W, 26f), Banner, smallStyle);
            if (GUI.Button(Box(place.Create), "CREATE ROOM", primaryStyle)) CreateRoom?.Invoke();
            if (GUI.Button(Box(place.Quick), "QUICK JOIN", buttonStyle)) QuickJoin?.Invoke();
            if (GUI.Button(new Rect(place.Nav.X, place.Nav.Y, 220f, place.Nav.H), "BACK", linkStyle)) CancelOnline();
        }

        void DrawRoleLabels(Rect sa)
        {
            float h = sa.height;
            float gap = h * 0.02f;
            int rows = 1 + RoleLabels.Length;
            float room = (h * 0.56f - gap * Mathf.Max(0, rows - 1)) / Mathf.Max(1, rows);
            float bh = Mathf.Max(48f, Mathf.Min(room, h * 0.14f));
            float bw = Mathf.Min(sa.width * 0.72f, Screen.height * 1.1f);
            float top = sa.y + h * 0.32f, x = sa.x + (sa.width - bw) / 2f;
            for (int i = 0; i < RoleLabels.Length; i++)
            {
                int picked = i;
                if (GUI.Button(new Rect(x, top, bw, bh), RoleLabels[i], i == 0 ? primaryStyle : buttonStyle))
                    RolePicked?.Invoke(picked);
                top += bh + gap;
            }
            if (GUI.Button(new Rect(x, top, bw, bh), "BACK", buttonStyle)) CancelOnline();
        }

        void DrawConfirm(Rect sa)
        {
            float h = sa.height;
            float pw = Mathf.Min(sa.width * 0.8f, Screen.height * 1.5f), ph = h * 0.5f;
            var panel = new Rect(sa.x + (sa.width - pw) / 2f, sa.y + h * 0.28f, pw, ph);
            if (solidPanel != null) GUI.DrawTexture(panel, solidPanel);
            GUI.Label(new Rect(panel.x + 24f, panel.y + 12f, panel.width - 48f, ph * 0.46f), ConfirmText, bodyStyle);
            float by = panel.y + ph * 0.56f, bw2 = (pw - 72f) / 2f, bh2 = Mathf.Max(64f, h * 0.15f);
            if (GUI.Button(new Rect(panel.x + 24f, by, bw2, bh2), "YES", yesStyle)) ConfirmYes();
            if (GUI.Button(new Rect(panel.x + 48f + bw2, by, bw2, bh2), "CANCEL", primaryStyle)) ConfirmCancel();
        }

        static readonly Color Blue = new Color(0.30f, 0.52f, 0.95f);

        /// <summary>Same city, two ways through it. The street on the left, the badge on the right with an officer to pick.</summary>
        void DrawSides(Rect sa)
        {
            float w = sa.width, h = sa.height, gap = Mathf.Max(14f, w * 0.018f);
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var head = new GUIStyle(brandWhite) { fontSize = Mathf.RoundToInt(h * 0.09f), alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(sa.x, sa.y + h * 0.02f, w, h * 0.13f), "SAME CITY. PICK YOUR SIDE.", head);
            float top = sa.y + h * 0.17f, ch = h * 0.66f, side = w * 0.05f, cw = (w - side * 2f - gap) / 2f;
            var left = new Rect(sa.x + side, top, cw, ch);
            var right = new Rect(left.xMax + gap, top, cw, ch);
            var faces = new Rect(left.x + gap, left.y + ch * 0.40f, cw - gap * 2f, ch * 0.56f);
            SideCard(left, MenuTheme.Accent, "THE STREET", "One block, one crew. Run jobs, hold corners, take the town.");
            SideCard(right, Blue, "THE BADGE", "Patrol, detective, SWAT. Work the cases and close the town's worst doors.");
            if (FaceButton(faces, "orange-rp-m-1", "START ON THE BLOCK", MenuTheme.Accent)) PickStreet();
            float half = (faces.width - gap) / 2f;
            var one = new Rect(right.x + gap, faces.y, half, faces.height);
            if (FaceButton(one, "cop-rp-m-1", "PLAY AS HIM", Blue)) PickBadge(false);
            if (FaceButton(new Rect(one.xMax + gap, faces.y, half, faces.height), "cop-rp-f-1", "PLAY AS HER", Blue)) PickBadge(true);
            DrawBack(sa, () => LeaveSides());
        }

        void SideCard(Rect r, Color accent, string name, string line)
        {
            if (solidPanel != null) GUI.DrawTexture(r, solidPanel);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, Mathf.Max(4f, r.height * 0.012f)), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var title = new GUIStyle(brandWhite) { fontSize = Mathf.RoundToInt(r.height * 0.15f), alignment = TextAnchor.MiddleLeft, normal = { textColor = accent } };
            GUI.Label(new Rect(r.x + 24f, r.y + r.height * 0.03f, r.width - 48f, r.height * 0.18f), name, title);
            var body = new GUIStyle(bodyStyle) { alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(r.height * 0.056f) };
            GUI.Label(new Rect(r.x + 24f, r.y + r.height * 0.21f, r.width - 48f, r.height * 0.18f), line, body);
        }

        /// <summary>A face with its label along the bottom. The whole thing is the button.</summary>
        bool FaceButton(Rect r, string slug, string label, Color accent)
        {
            bool hit = GUI.Button(r, "", buttonStyle);
            float bar = Mathf.Max(44f, r.height * 0.2f);
            float s = Mathf.Min(r.width, r.height - bar);
            DrawFace(new Rect(r.x + (r.width - s) / 2f, r.y, s, s), slug, false);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(r.x, r.yMax - bar, r.width, bar), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var text = new GUIStyle(menuStyle) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(Mathf.Min(bar * 0.52f, r.width * 0.115f)), normal = { textColor = Color.black } };
            text.hover.textColor = text.active.textColor = Color.black;
            GUI.Label(new Rect(r.x, r.yMax - bar, r.width, bar), label, text);
            return hit;
        }

        void DrawCast(Rect sa)
        {
            var slots = CastBoard.Build();
            var frame = CastLayout.Place(sa.x, sa.y, sa.width, sa.height, CastLayout.Widest(slots));
            if (castTab < 0 || castTab >= CastLayout.Tabs.Length) castTab = 0;
            var tabStyle = new GUIStyle(menuStyle)
            {
                fontSize = 30,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
            };
            if (display != null) tabStyle.font = display;
            for (int i = 0; i < CastLayout.Tabs.Length; i++)
            {
                int col = i % frame.TabsPerRow;
                int row = i / frame.TabsPerRow;
                var tab = new Rect(
                    frame.Tabs.X + col * (frame.TabW + frame.TabGap),
                    frame.Tabs.Y + row * (frame.TabH + frame.TabGap),
                    frame.TabW,
                    frame.TabH);
                bool on = i == castTab;
                tabStyle.normal.textColor = tabStyle.hover.textColor = on ? MenuTheme.Accent : Color.white;
                if (GUI.Button(tab, CastLayout.TabLabel[i], tabStyle)) castTab = i;
                if (on)
                {
                    GUI.color = MenuTheme.Accent;
                    GUI.DrawTexture(new Rect(tab.x + 8f, tab.yMax - 4f, tab.width - 16f, 3f), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
            }
            string group = CastLayout.Tabs[castTab];
            int count = 0;
            for (int i = 0; i < slots.Length; i++) if (slots[i].Group == group) count++;
            var grid = CastLayout.Cards(frame.Cards, count);
            float contentW = grid.Columns * grid.CardW + Mathf.Max(0, grid.Columns - 1) * grid.Gap;
            float contentH = grid.Rows * grid.CardH + Mathf.Max(0, grid.Rows - 1) * grid.Gap;
            var view = new Rect(frame.Cards.X, frame.Cards.Y, frame.Cards.W, frame.Cards.H);
            var inner = new Rect(0f, 0f, Mathf.Max(contentW, frame.Cards.W), Mathf.Max(contentH, frame.Cards.H));
            if (grid.Scrolls) castScroll = GUI.BeginScrollView(view, castScroll, inner);
            // Each row is centered on its own, so a short last row (Investigator) or a tab with one or two faces
            // sits in the middle instead of leaving a hole on one side.
            float y0 = grid.Scrolls ? 0f : frame.Cards.Y + Mathf.Max(0f, (frame.Cards.H - contentH) * 0.5f);
            int drawn = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Group != group) continue;
                int row = drawn < CastLayout.MaxColumns ? 0 : 1;
                int col = row == 0 ? drawn : drawn - CastLayout.MaxColumns;
                int inRow = CastLayout.RowCount(count, row);
                float rowW = inRow * grid.CardW + Mathf.Max(0, inRow - 1) * grid.Gap;
                float x0 = grid.Scrolls ? 0f : frame.Cards.X + Mathf.Max(0f, (frame.Cards.W - rowW) * 0.5f);
                var rect = new Rect(
                    x0 + col * (grid.CardW + grid.Gap),
                    y0 + row * (grid.CardH + grid.Gap),
                    grid.CardW,
                    grid.CardH);
                DrawCastCell(rect, slots[i]);
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                {
                    PreviewSlug = slots[i].Slug;
                    PreviewOpen = true;
                }
                drawn++;
            }
            if (grid.Scrolls) GUI.EndScrollView();
            DrawBack(sa, LeaveCast);
        }

        void DrawCastCell(Rect rect, CastSlot slot)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(rect, Plate(true), ScaleMode.StretchToFill);
            var accent = Rgb(slot.Accent);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(rect.x, rect.y, 6f, rect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            float side = rect.width;
            var photo = new Rect(rect.x, rect.y, side, side);
            DrawFace(photo, slot.Slug, slot.Slug == CastBoard.CrewSlug);
            var name = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            if (display != null) name.font = display;
            GUI.Label(new Rect(rect.x, rect.y + side, rect.width, rect.height - side), slot.Name, name);
        }

        void DrawPreview(Rect sa)
        {
            var place = MenuShell.Layout(sa.x, sa.y, sa.width, sa.height, MenuShell.TabHome);
            CastSlot slot = default;
            CastBoard.TryGet(PreviewSlug, out slot);
            float top = sa.y + 8f;
            float bottom = place.Play.Y - 12f;
            float side = Mathf.Min(sa.width * 0.92f, Mathf.Max(120f, (bottom - top) * 0.62f));
            var photo = new Rect(sa.x + (sa.width - side) / 2f, top, side, side);
            if (solidPanel != null) GUI.DrawTexture(photo, solidPanel);
            DrawFace(new Rect(photo.x + 8f, photo.y + 8f, photo.width - 16f, photo.height - 16f), slot.Slug, slot.Slug == CastBoard.CrewSlug);
            bool swat = slot.Role == ShiftIds.Swat;
            string roleName = swat ? "SWAT" : (slot.Role >= 0 ? RoleMenu.NameOf(slot.Role, false) : slot.Name);
            string pay = slot.Playable ? RoleMenu.PayOf(swat ? ShiftIds.Investigator : slot.Role, swat) : "This face stays on the block.";
            var title = new GUIStyle(bodyStyle) { fontSize = MenuTheme.LabelSize(Screen.height), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = slot.Accent == 0 ? Color.white : Rgb(slot.Accent);
            float textY = photo.yMax + 8f;
            GUI.Label(new Rect(sa.x + 16f, textY, sa.width - 32f, 48f), roleName, title);
            GUI.Label(new Rect(sa.x + 24f, textY + 48f, sa.width - 48f, 72f), pay, bodyStyle);
            var purse = Purse();
            if (purse.Known && slot.Playable && purse.Role == roleName)
            {
                GUI.Label(new Rect(sa.x + 24f, textY + 120f, sa.width - 48f, 36f), MenuShell.RankText(purse) + "    " + MenuShell.CashText(purse), bodyStyle);
            }
            if (slot.Playable && GUI.Button(Box(place.Play), "START SHIFT", primaryStyle))
                CastStart?.Invoke(slot.Slug);
            DrawBack(sa, () => PreviewOpen = false);
        }

        void DrawBack(Rect sa, System.Action act)
        {
            var r = new Rect(sa.x + 16f, sa.y + 12f, 240f, 72f);
            var style = new GUIStyle(buttonStyle)
            {
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
            if (display != null) style.font = display;
            style.normal.textColor = style.hover.textColor = Color.white;
            if (GUI.Button(r, "BACK", style)) act();
        }

        void DrawFace(Rect rect, string slug, bool crew)
        {
            if (crew || slug == CastBoard.CrewSlug)
            {
                DrawCrewMark(rect);
                return;
            }
            var face = Portrait(slug);
            if (face != null && face.texture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(rect, face.texture, ScaleMode.ScaleToFit);
                return;
            }
            GUI.color = new Color(0.12f, 0.12f, 0.14f, 1f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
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
                var look = new Rect(rect.x + 8f * scale, rect.yMax - 36f * scale, 92f * scale, 28f * scale);
                if (lookStyle != null && GUI.Button(look, "LOOK", lookStyle))
                    LookAsked?.Invoke(i);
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
                if (plateOn == null) plateOn = Ramp(MenuTheme.PlateTop, MenuTheme.PlateBottom);
                return plateOn;
            }
            if (plate == null) plate = Ramp(MenuTheme.PlateDimTop, MenuTheme.PlateDimBottom);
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
                case "EMS": case "EMS A": return "ems-m-1";
                case "EMS B": return "ems-f-1";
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
