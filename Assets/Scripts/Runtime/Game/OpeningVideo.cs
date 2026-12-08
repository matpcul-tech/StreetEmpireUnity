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
//   Watch Opening (title screen or HUD)   any time; it changes nothing in the game, it only holds the town while it runs
// Every step logs with the prefix [OpeningVideo] (adb logcat -s Unity) so a failure on a phone can be read.
using System;
using System.Collections;
using System.IO;
using StreetEmpire.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.Video;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(80)]
    public class OpeningVideo : MonoBehaviour
    {
        /// <summary>Path under StreamingAssets. Replace this one file when the opening changes.</summary>
        public const string RelativePath = "Opening/one-block.mp4";
        public const string UncLine = "You still got your feet under you. Sit down.";
        public const string ReplayButtonName = "Watch Opening Button";
        const string Tag = "[OpeningVideo] ";
        /// <summary>Seconds Prepare may take before the clip is given up on and the game carries on.</summary>
        public const float PrepareTimeout = 12f;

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
        VideoPlayer vp;
        AudioSource audioSrc;
        RenderTexture rt;
        RawImage raw;
        GameObject canvas, replayButton;
        Text hint;
        PlayerMotor player;
        float savedScale = 1f, preparingSince, lastTap = -10f;
        bool savedInput = true, locked, wantPlay, needsGesture, appPaused, prepared, shownFrame, replay;
        Action replayDone;
        /// <summary>Set by the title screen right after AddComponent: this player lives in the Boot scene, with no game behind it.</summary>
        public bool standalone;
        int faultAt = -1;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (locked) Unlock();
            TearDownPlayer();
        }

        void Start()
        {
            if (standalone) return;
            BuildReplayButton();
            if (!Allow || !MuggerOpening.AutoStart) return;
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
                StartCoroutine(Probe(DefaultFileUrl()));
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

        /// <summary>Counts what arrives and keeps none of it, so the probe does not hold the whole clip in memory.</summary>
        sealed class ProbeSink : DownloadHandlerScript
        {
            public long Got;
            protected override bool ReceiveData(byte[] data, int dataLength) { Got += dataLength; return true; }
        }

        IEnumerator Probe(string url)
        {
            // Android and WebGL cannot use File.Exists on StreamingAssets. Ask for the file, and stop once bytes arrive.
            phase = Phase.Probing;
            Debug.Log(Tag + "probe start " + url);
            var sink = new ProbeSink();
            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET, sink, null))
            {
                var op = req.SendWebRequest();
                float t = 0f;
                while (!op.isDone && t < 5f)
                {
                    if (req.responseCode == 404) break;
                    if (sink.Got > 0 || req.downloadedBytes > 0) break;
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                bool done = op.isDone;
                bool got = sink.Got > 0 || req.downloadedBytes > 0;
                bool notFound = req.responseCode == 404;
                // missing only when the request finished with nothing; a probe that is merely slow lets the player try the clip
                bool missing = notFound || (done && !got && req.result != UnityWebRequest.Result.Success);
                Debug.Log(Tag + "probe result done=" + done + " bytes=" + Math.Max(sink.Got, (long)req.downloadedBytes) + " code=" + req.responseCode
                          + " result=" + req.result + " error=" + req.error + " waited=" + t.ToString("0.00") + "s missing=" + missing);
                if (!done) req.Abort();
                if (phase != Phase.Probing) yield break;
                if (missing)
                {
                    Debug.Log(Tag + "no clip at " + RelativePath + ", starting the game");
                    phase = Phase.Off;
                    yield break;
                }
            }
            Begin(url);
        }

        void Begin(string url)
        {
            phase = Phase.Playing;
            prepared = false; shownFrame = false; wantPlay = false; appPaused = false; faultAt = -1;
            Lock();
            BuildChrome();
            // WebGL will not start a clip with sound until a tap. That first tap plays; the next one skips.
            needsGesture = Application.platform == RuntimePlatform.WebGLPlayer;
            if (hint != null) hint.text = needsGesture ? "Tap to play" : "Tap to skip";
            Debug.Log(Tag + "begin replay=" + replay + " standalone=" + standalone + " needsGesture=" + needsGesture + " url=" + url);
            // The editor test runner has no video device. The state still runs; a player build decodes the file.
            if (Application.isBatchMode) return;
            try
            {
                // Camera near plane mode shows nothing under the Universal Render Pipeline (sound plays, no picture), so the
                // clip goes into a texture and a full screen RawImage in the overlay canvas shows it.
                rt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32) { name = "Opening Video" };
                rt.Create();
                if (raw != null) { raw.texture = rt; raw.enabled = false; }
                vp = gameObject.AddComponent<VideoPlayer>();
                audioSrc = gameObject.AddComponent<AudioSource>();
                audioSrc.playOnAwake = false;
                audioSrc.spatialBlend = 0f;
                vp.playOnAwake = false;
                vp.source = VideoSource.Url;
                vp.url = url;
                vp.isLooping = false;
                vp.skipOnDrop = true;
                vp.renderMode = VideoRenderMode.RenderTexture;
                vp.targetTexture = rt;
                vp.aspectRatio = VideoAspectRatio.FitInside;
                vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
                vp.EnableAudioTrack(0, true);
                vp.SetTargetAudioSource(0, audioSrc);
                vp.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                vp.errorReceived += OnVideoError;
                vp.loopPointReached += OnVideoEnd;
                vp.prepareCompleted += OnPrepared;
                vp.started += OnVideoStarted;
                preparingSince = Time.unscaledTime;
                Debug.Log(Tag + "prepare start");
                vp.Prepare();
            }
            catch (Exception e)
            {
                Debug.Log(Tag + "could not open the clip: " + e.Message);
                FallThrough();
            }
        }

        void OnPrepared(VideoPlayer p)
        {
            prepared = true;
            Debug.Log(Tag + "prepared " + p.width + "x" + p.height + " length=" + p.length.ToString("0.0") + "s audioTracks=" + p.audioTrackCount
                      + " after " + (Time.unscaledTime - preparingSince).ToString("0.00") + "s");
            if (phase != Phase.Playing) return;
            if (needsGesture) return;
            wantPlay = true;
            if (appPaused) { Debug.Log(Tag + "app is paused, will play when it comes back"); return; }
            vp.Play();
        }

        void OnVideoStarted(VideoPlayer _) { Debug.Log(Tag + "playing"); }

        void OnVideoEnd(VideoPlayer _)
        {
            Debug.Log(Tag + "ended");
            if (phase == Phase.Playing) Finish(true);
        }

        void OnVideoError(VideoPlayer _, string message)
        {
            Debug.Log(Tag + "playback error: " + message);
            faultAt = Time.frameCount + 1;
        }

        void Update()
        {
            if (replayButton != null)
            {
                bool show = !Blocking && !JobCutscene.Blocking;
                if (replayButton.activeSelf != show) replayButton.SetActive(show);
            }
            if (phase == Phase.Playing && faultAt == Time.frameCount) FallThrough();
            if (phase != Phase.Playing) return;
            if (vp != null && !prepared && Time.unscaledTime - preparingSince > PrepareTimeout)
            {
                Debug.Log(Tag + "prepare timed out after " + PrepareTimeout + "s, starting the game");
                FallThrough();
                return;
            }
            if (raw != null && !shownFrame && vp != null && vp.isPlaying && vp.frame > 1)
            {
                shownFrame = true;
                raw.enabled = true;
                Debug.Log(Tag + "first frame is showing");
            }
            if (Tapped()) HandleTap();
        }

        /// <summary>One tap, from the touch or from the full screen button. A press and its release count once.</summary>
        void HandleTap()
        {
            if (phase != Phase.Playing) return;
            float now = Time.realtimeSinceStartup;
            if (now - lastTap < 0.5f) return;
            lastTap = now;
            if (needsGesture)
            {
                needsGesture = false;
                wantPlay = true;
                Debug.Log(Tag + "first tap, starting playback");
                if (vp != null && !appPaused) vp.Play();
                if (hint != null) hint.text = "Tap to skip";
                return;
            }
            Debug.Log(Tag + "skipped by tap");
            Finish(true);
        }

        void OnApplicationPause(bool paused) { if (!Application.isBatchMode) NotifyAppPause(paused); }
        void OnApplicationFocus(bool focus) { if (!Application.isBatchMode) NotifyAppPause(!focus); }

        /// <summary>Phone background: pause the clip, keep the game held, resume the clip when the app is back.</summary>
        public void NotifyAppPause(bool paused)
        {
            if (phase != Phase.Playing || vp == null) return;
            if (paused)
            {
                if (vp.isPlaying) vp.Pause();
                appPaused = true;
                Debug.Log(Tag + "app paused");
            }
            else if (appPaused)
            {
                appPaused = false;
                Debug.Log(Tag + "app resumed");
                // a clip that was prepared while the app was away has not been asked to play yet, so play it now
                if (prepared && !needsGesture) { wantPlay = true; vp.Play(); }
            }
        }

        public void Skip()
        {
            if (phase != Phase.Playing && phase != Phase.Probing) return;
            Debug.Log(Tag + "skip");
            Finish(true);
        }

        /// <summary>The clip reached the end. Tests call this too.</summary>
        public void NotifyEnded() { if (phase == Phase.Playing) Finish(true); }

        /// <summary>Stop the clip without starting Bag Back (a screenshot setup, or a save that appears late).</summary>
        public static void Abort()
        {
            if (Instance == null) return;
            if (Instance.phase != Phase.Playing && Instance.phase != Phase.Probing) return;
            Debug.Log(Tag + "aborted");
            Instance.Finish(false);
        }

        /// <summary>
        /// Watch the opening again (the title screen's Watch Opening, or the HUD button). It changes nothing in the game: the town is held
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
            faultAt = -1;
            TearDownPlayer();
            Unlock();
            if (replay) ReplayEnded();
        }

        void Finish(bool startJob)
        {
            if (phase != Phase.Playing && phase != Phase.Probing) return;
            phase = Phase.Done;
            faultAt = -1;
            TearDownPlayer();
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

        void TearDownPlayer()
        {
            if (vp != null)
            {
                vp.errorReceived -= OnVideoError;
                vp.loopPointReached -= OnVideoEnd;
                vp.prepareCompleted -= OnPrepared;
                vp.started -= OnVideoStarted;
                vp.Stop();
                Destroy(vp);
                vp = null;
            }
            if (audioSrc != null) { Destroy(audioSrc); audioSrc = null; }
            if (raw != null) raw.texture = null;
            if (rt != null) { rt.Release(); Destroy(rt); rt = null; }
            if (canvas != null) { canvas.SetActive(false); Destroy(canvas); canvas = null; }
            raw = null; hint = null;
            prepared = false;
        }

        bool Tapped()
        {
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) return true;
            if (Application.isBatchMode) return false;
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
        }

        void BuildChrome()
        {
            canvas = new GameObject("Opening Video UI");
            canvas.transform.SetParent(transform, false);
            var c = canvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 80;
            var scaler = canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvas.AddComponent<GraphicRaycaster>();
            // black behind the clip, so the held town never shows in the bars
            var back = NewRect("Backdrop", canvas.transform).gameObject.AddComponent<Image>();
            back.color = Color.black;
            back.raycastTarget = false;
            var picture = NewRect("Picture", canvas.transform);
            raw = picture.gameObject.AddComponent<RawImage>();
            raw.color = Color.white;
            raw.raycastTarget = false;
            raw.enabled = false;
            var fit = picture.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1280f / 720f;
            var root = NewRect("Hit", canvas.transform);
            var img = root.gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.01f);
            var btn = root.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(HandleTap);
            var labelGo = new GameObject("Hint", typeof(RectTransform));
            var lr = (RectTransform)labelGo.transform;
            lr.SetParent(root, false);
            lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0f);
            lr.pivot = new Vector2(0.5f, 0f);
            lr.anchoredPosition = new Vector2(0f, 36f);
            lr.sizeDelta = new Vector2(700f, 56f);
            hint = labelGo.AddComponent<Text>();
            hint.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hint.fontSize = 32;
            hint.fontStyle = FontStyle.Bold;
            hint.alignment = TextAnchor.MiddleCenter;
            hint.color = new Color(1f, 1f, 1f, 0.92f);
            hint.raycastTarget = false;
            var sh = labelGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(2f, -2f);
        }

        /// <summary>The Watch Opening button: top right of the HUD, under the graphics button. Built here so no scene needs rebuilding.</summary>
        void BuildReplayButton()
        {
            if (replayButton != null) return;
            var hud = GameObject.Find("HUD");
            if (hud == null) return;
            var go = new GameObject(ReplayButtonName, typeof(RectTransform));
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
            btn.onClick.AddListener(() => Replay());
            var label = NewRect("Label", r);
            var t = label.gameObject.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 22;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.raycastTarget = false;
            t.text = "WATCH OPENING";
            replayButton = go;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            return r;
        }
    }
}
