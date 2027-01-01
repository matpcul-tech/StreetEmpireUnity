// The One Block opening: a fullscreen video, then Bag Back on a new game.
// The clip is Assets/StreamingAssets/Opening/one-block.mp4 (1280x720 H.264, about 50 seconds, Git LFS).
// See Opening/README.txt next to it.
// The player loads it by URL from StreamingAssets, so the same file works on Android and WebGL.
// If the file is not there, this does nothing and the game starts as it otherwise would.
//
// When it plays:
//   New Game on the title screen          the save is wiped first, so the clip plays, then Bag Back starts
//   a game with no progress               the same, every launch until the player has made progress
//   Continue / a saved game               never (the clip has nothing to do with a save)
//   Watch Opening (title screen)          any time; it changes nothing in the game, it only holds the town while it runs
// Every step logs with the prefix [OpeningVideo] (adb logcat -s Unity) so a failure on a phone can be read.
using System;
using System.Collections;
using System.IO;
using StreetEmpire.Boot;
using StreetEmpire.Player;
using UnityEngine;
using UnityEngine.UI;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(80)]
    public class OpeningVideo : MonoBehaviour
    {
        /// <summary>Path under StreamingAssets. Replace this one file when the opening changes.</summary>
        public const string RelativePath = "Opening/one-block.mp4";
        public const string UncLine = "You still got your feet under you. Sit down.";
        public const string MenuButtonName = "Main Menu Button";
        const string Tag = "[OpeningVideo] ";
        /// <summary>Seconds Prepare may take before the clip is given up on and the game carries on.</summary>
        public const float PrepareTimeout = VideoOverlay.PrepareTimeout;

        public enum Phase { Off, Probing, Playing, Done }

        public static OpeningVideo Instance { get; private set; }
        public static bool Blocking => Instance != null && (Instance.phase == Phase.Probing || Instance.phase == Phase.Playing);
        public static Phase Current => Instance != null ? Instance.phase : Phase.Off;

        /// <summary>Tests point this at a stand-in file. Null means the StreamingAssets path.</summary>
        public static string UrlOverride;
        public static bool OverrideIsSet;
        /// <summary>The play build plays the clip. The test guard turns this off so a dropped-in file does not freeze those runs.</summary>
        public static bool Allow = true;

        public static void SetUrlOverride(string path) { OverrideIsSet = true; UrlOverride = path; }
        public static void ClearUrlOverride() { OverrideIsSet = false; UrlOverride = null; }

        /// <summary>URL the build will play, before any test override.</summary>
        public static string DefaultFileUrl()
        {
            var root = Application.streamingAssetsPath ?? "";
            var rel = RelativePath.Replace('\\', '/');
            if (Application.platform == RuntimePlatform.WebGLPlayer || root.Contains("://"))
                return root.TrimEnd('/') + "/" + rel;
            return new Uri(Path.Combine(root, RelativePath)).AbsoluteUri;
        }

        Phase phase = Phase.Off;
        VideoOverlay overlay;
        GameObject menuButton;
        PlayerMotor player;
        float savedScale = 1f;
        bool savedInput = true, locked, replay;
        Action replayDone;
        /// <summary>Set by the title screen right after AddComponent: this player lives in the Boot scene, with no game behind it.</summary>
        public bool standalone;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            overlay = new VideoOverlay(this, Tag, 80);
            overlay.Ended += () => { if (phase == Phase.Playing) Finish(true); };
            overlay.TapSkipped += () => { if (phase == Phase.Playing) Finish(true); };
            overlay.Failed += reason => { Debug.Log(Tag + "falling back: " + reason); FallThrough(); };
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (locked) Unlock();
            overlay?.Close();
        }

        void Start()
        {
            if (standalone) return;
            BuildMenuButton();
            if (!Allow || !MuggerOpening.AutoStart || OnlineArrival.Active) return;
            var opening = FindFirstObjectByType<MuggerOpening>();
            if (opening != null && opening.Stage != MuggerOpening.Beat.Waiting) return;
            if (InProgress(GameSession.Instance))
            {
                Debug.Log(Tag + "not playing: this is a saved game");
                return;
            }
            Debug.Log(Tag + "new game, platform=" + Application.platform);
            StartPlayback(false);
        }

        void StartPlayback(bool isReplay)
        {
            replay = isReplay;
            if (OverrideIsSet)
            {
                if (string.IsNullOrEmpty(UrlOverride) || !File.Exists(UrlOverride))
                {
                    Debug.Log(Tag + "no clip at the test override, starting the game");
                    return;
                }
                Begin(new Uri(UrlOverride).AbsoluteUri);
                return;
            }
            var root = Application.streamingAssetsPath ?? "";
            if (Application.platform == RuntimePlatform.WebGLPlayer || root.Contains("://"))
            {
                StartCoroutine(ProbeThenBegin(DefaultFileUrl()));
                return;
            }
            var disk = Path.Combine(root, RelativePath);
            if (!File.Exists(disk))
            {
                Debug.Log(Tag + "no clip at " + disk + ", starting the game");
                return;
            }
            Begin(new Uri(disk).AbsoluteUri);
        }

        /// <summary>A saved game: rep or a second block already, or the job list has moved on.</summary>
        public static bool InProgress(GameSession s)
        {
            if (MuggerOpening.UnderWay(s)) return true;
            return TurfWar.Persist && SaveGame.Exists();
        }

        IEnumerator ProbeThenBegin(string url)
        {
            phase = Phase.Probing;
            bool? found = null;
            yield return overlay.Probe(url, r => found = r);
            if (phase != Phase.Probing) yield break;   // aborted while asking
            if (found != true)
            {
                Debug.Log(Tag + "no clip at " + RelativePath + ", starting the game");
                phase = Phase.Off;
                yield break;
            }
            Begin(url);
        }

        void Begin(string url)
        {
            phase = Phase.Playing;
            Lock();
            Debug.Log(Tag + "begin replay=" + replay + " standalone=" + standalone);
            overlay.Begin(url);
        }

        void Update()
        {
            if (menuButton != null)
            {
                if (askedAt > 0f && Time.unscaledTime - askedAt > 3f) { askedAt = -10f; if (menuLabel != null) menuLabel.text = "MAIN MENU"; }
                bool show = !Blocking && !JobCutscene.Blocking;
                if (menuButton.activeSelf != show) menuButton.SetActive(show);
            }
            if (phase == Phase.Playing) overlay.Tick();
        }

        void OnApplicationPause(bool paused) { if (!Application.isBatchMode) NotifyAppPause(paused); }
        void OnApplicationFocus(bool focus) { if (!Application.isBatchMode) NotifyAppPause(!focus); }

        /// <summary>Phone background: pause the clip, keep the game held, resume the clip when the app is back.</summary>
        public void NotifyAppPause(bool paused)
        {
            if (phase != Phase.Playing) return;
            overlay.Pause(paused);
        }

        public void Skip()
        {
            if (phase != Phase.Playing && phase != Phase.Probing) return;
            Debug.Log(Tag + "skip");
            Finish(true);
        }

        /// <summary>The clip reached the end. Tests call this too.</summary>
        public void NotifyEnded() { if (phase == Phase.Playing) overlay.NotifyEnded(); }

        /// <summary>Stop the clip without starting Bag Back (a screenshot setup, or a save that appears late).</summary>
        public static void Abort()
        {
            if (Instance == null) return;
            if (Instance.phase != Phase.Playing && Instance.phase != Phase.Probing) return;
            Debug.Log(Tag + "aborted");
            Instance.Finish(false);
        }

        /// <summary>
        /// Watch the opening again (the title screen's Watch Opening). It changes nothing in the game: the town is held
        /// while the clip runs, then everything is put back, no job starts and no save is written. done runs when the clip ends, is
        /// skipped or cannot play. False (and done does not run) when it cannot start now: a clip or a cut scene is already showing,
        /// there is no clip, or in a game the player is down.
        /// </summary>
        public static bool Replay(Action done = null)
        {
            var i = Instance;
            if (i == null) { Debug.Log(Tag + "replay refused: no opening player in this scene"); return false; }
            if (i.phase == Phase.Probing || i.phase == Phase.Playing || JobCutscene.Blocking) { Debug.Log(Tag + "replay refused: something is already showing"); return false; }
            if (!i.standalone)
            {
                var s = GameSession.Instance;
                if (s == null || s.player == null || s.IsDown) { Debug.Log(Tag + "replay refused: no player up"); return false; }
            }
            Debug.Log(Tag + "replay");
            i.replayDone = done;
            i.StartPlayback(true);
            bool started = i.phase == Phase.Probing || i.phase == Phase.Playing;
            if (!started) i.replayDone = null;
            return started;
        }

        void ReplayEnded()
        {
            var d = replayDone; replayDone = null;
            d?.Invoke();
        }

        void FallThrough()
        {
            if (phase != Phase.Playing && phase != Phase.Probing) return;
            Debug.Log(Tag + "falling through to the game");
            phase = Phase.Off;
            overlay.Close();
            Unlock();
            if (replay) ReplayEnded();
        }

        void Finish(bool startJob)
        {
            if (phase != Phase.Playing && phase != Phase.Probing) return;
            phase = Phase.Done;
            overlay.Close();
            Unlock();
            if (replay) { Debug.Log(Tag + "replay done, game state untouched"); ReplayEnded(); return; }
            if (!startJob) return;
            var opening = FindFirstObjectByType<MuggerOpening>();
            if (opening != null) opening.Skip();
            var job = opening != null ? opening.job : MissionRunner.Instance;
            if (job != null && job.Stage == MissionRunner.State.Offered && !job.External)
            {
                job.Begin();
                var s = GameSession.Instance;
                if (s != null) s.Say("Unc: \"" + UncLine + "\"", 6f);
            }
            Debug.Log(Tag + "done, Bag Back started");
        }

        void Lock()
        {
            if (locked) return;
            savedScale = Time.timeScale;
            player = GameSession.Instance != null ? GameSession.Instance.player : null;
            if (player != null) savedInput = player.inputEnabled;
            Time.timeScale = 0f;
            if (player != null) player.inputEnabled = false;
            locked = true;
        }

        void Unlock()
        {
            if (!locked) return;
            locked = false;
            Time.timeScale = savedScale;
            if (player != null)
            {
                var s = GameSession.Instance;
                if (s == null || !s.IsDown) player.inputEnabled = savedInput;
            }
        }

        /// <summary>The way back to the title, top right of the HUD under the graphics button (it used to be Watch Opening, which the title
        /// has). It asks once: the first tap turns it into LEAVE? for three seconds. Built here so no scene needs rebuilding.</summary>
        void BuildMenuButton()
        {
            if (menuButton != null) return;
            var hud = GameObject.Find("HUD");
            if (hud == null) return;
            var go = new GameObject(MenuButtonName, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(hud.transform, false);
            r.anchorMin = r.anchorMax = Vector2.one;
            r.pivot = Vector2.one;
            r.anchoredPosition = new Vector2(-30f, -296f);
            r.sizeDelta = new Vector2(190f, 52f);
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.45f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(PressMenu);
            var label = NewRect("Label", r);
            var t = label.gameObject.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 22;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.raycastTarget = false;
            t.text = "MAIN MENU";
            menuLabel = t;
            menuButton = go;
        }

        Text menuLabel;
        float askedAt = -10f;

        public void PressMenu()
        {
            if (Blocking || JobCutscene.Blocking || StoryCard.Showing) return;
            if (Time.unscaledTime - askedAt > 3f) { askedAt = Time.unscaledTime; if (menuLabel != null) menuLabel.text = "LEAVE?"; return; }
            StoryEnding.MainMenu();
        }

        static RectTransform NewRect(string name, Transform parent) => VideoOverlay.NewRect(name, parent);
    }
}
