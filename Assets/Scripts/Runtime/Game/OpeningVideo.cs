// New game opening: a fullscreen video, then Bag Back.
// Drop the real file at Assets/StreamingAssets/Opening/one-block.mp4
// (1280x720 H.264, about 50 seconds, about 20 MB). See Opening/README.txt next to that path.
// The player loads it by URL from StreamingAssets, so the same file works on Android and WebGL.
// If the file is not there, this does nothing and the game starts as it otherwise would.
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
        /// <summary>Path under StreamingAssets. Replace this one file when the real opening is ready.</summary>
        public const string RelativePath = "Opening/one-block.mp4";
        public const string UncLine = "You still got your feet under you. Sit down.";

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
        GameObject canvas;
        Text hint;
        PlayerMotor player;
        float savedScale = 1f;
        bool savedInput = true, locked, wantPlay, needsGesture, appPaused;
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
            if (!Allow || !MuggerOpening.AutoStart) return;
            var opening = FindFirstObjectByType<MuggerOpening>();
            if (opening != null && opening.Stage != MuggerOpening.Beat.Waiting) return;
            if (InProgress(GameSession.Instance)) return;
            if (OverrideIsSet)
            {
                if (string.IsNullOrEmpty(UrlOverride) || !File.Exists(UrlOverride)) return;
                Begin(new Uri(UrlOverride).AbsoluteUri);
                return;
            }
            var disk = Path.Combine(Application.streamingAssetsPath ?? "", RelativePath);
            if (Application.platform == RuntimePlatform.WebGLPlayer || (Application.streamingAssetsPath ?? "").Contains("://"))
            {
                StartCoroutine(Probe(DefaultFileUrl()));
                return;
            }
            if (!File.Exists(disk)) return;
            Begin(new Uri(disk).AbsoluteUri);
        }

        /// <summary>A saved game: rep or a second block already, or the job list has moved on.</summary>
        public static bool InProgress(GameSession s)
        {
            if (MuggerOpening.UnderWay(s)) return true;
            return TurfWar.Persist && PlayerPrefs.GetInt(JobBoard.SaveKey, 0) >= 1;
        }

        IEnumerator Probe(string url)
        {
            // Android and WebGL cannot use File.Exists on StreamingAssets. Read a few bytes, then stop.
            phase = Phase.Probing;
            using (var req = UnityWebRequest.Get(url))
            {
                var op = req.SendWebRequest();
                float t = 0f;
                while (!op.isDone && t < 5f)
                {
                    if (req.responseCode == 404) break;
                    if (req.downloadedBytes > 64) break;
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                bool missing = req.responseCode == 404
                    || (req.downloadedBytes == 0 && op.isDone && req.result != UnityWebRequest.Result.Success);
                if (!op.isDone) req.Abort();
                if (phase != Phase.Probing) yield break;
                if (missing)
                {
                    Debug.Log("[OpeningVideo] no clip at " + RelativePath + ", starting the game");
                    phase = Phase.Off;
                    yield break;
                }
            }
            Begin(url);
        }

        void Begin(string url)
        {
            phase = Phase.Playing;
            Lock();
            BuildChrome();
            // WebGL will not start a clip with sound until a tap. That first tap plays; the next one skips.
            needsGesture = Application.platform == RuntimePlatform.WebGLPlayer;
            if (hint != null) hint.text = needsGesture ? "Tap to play" : "Tap to skip";
            // The editor test runner has no video device. The state still runs; a player build decodes the file.
            if (Application.isBatchMode) return;
            try
            {
                vp = gameObject.AddComponent<VideoPlayer>();
                audioSrc = gameObject.AddComponent<AudioSource>();
                audioSrc.playOnAwake = false;
                audioSrc.spatialBlend = 0f;
                vp.playOnAwake = false;
                vp.source = VideoSource.Url;
                vp.url = url;
                vp.isLooping = false;
                vp.renderMode = VideoRenderMode.CameraNearPlane;
                vp.targetCamera = Camera.main;
                vp.aspectRatio = VideoAspectRatio.FitInside;
                vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
                vp.EnableAudioTrack(0, true);
                vp.SetTargetAudioSource(0, audioSrc);
                vp.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                vp.errorReceived += OnVideoError;
                vp.loopPointReached += OnVideoEnd;
                vp.prepareCompleted += OnPrepared;
                vp.Prepare();
            }
            catch (Exception e)
            {
                Debug.Log("[OpeningVideo] could not open the clip: " + e.Message);
                FallThrough();
            }
        }

        void OnPrepared(VideoPlayer _)
        {
            if (phase != Phase.Playing || needsGesture || appPaused) return;
            wantPlay = true;
            vp.Play();
        }

        void OnVideoEnd(VideoPlayer _) { if (phase == Phase.Playing) Finish(true); }

        void OnVideoError(VideoPlayer _, string message)
        {
            Debug.Log("[OpeningVideo] playback did not start: " + message);
            faultAt = Time.frameCount + 1;
        }

        void Update()
        {
            if (phase == Phase.Playing && faultAt == Time.frameCount) FallThrough();
            if (phase != Phase.Playing) return;
            if (!Tapped()) return;
            if (needsGesture)
            {
                needsGesture = false;
                wantPlay = true;
                if (vp != null) vp.Play();
                if (hint != null) hint.text = "Tap to skip";
                return;
            }
            Finish(true);
        }

        void OnApplicationPause(bool paused) { if (!Application.isBatchMode) NotifyAppPause(paused); }
        void OnApplicationFocus(bool focus) { if (!Application.isBatchMode && !focus) NotifyAppPause(true); else if (!Application.isBatchMode && focus) NotifyAppPause(false); }

        /// <summary>Phone background: pause the clip, keep the game held, resume the clip when the app is back.</summary>
        public void NotifyAppPause(bool paused)
        {
            if (phase != Phase.Playing || vp == null) return;
            if (paused)
            {
                if (vp.isPlaying) vp.Pause();
                appPaused = true;
            }
            else if (appPaused)
            {
                appPaused = false;
                if (wantPlay && !needsGesture) vp.Play();
            }
        }

        public void Skip() { if (phase == Phase.Playing || phase == Phase.Probing) Finish(true); }

        /// <summary>The clip reached the end. Tests call this too.</summary>
        public void NotifyEnded() { if (phase == Phase.Playing) Finish(true); }

        /// <summary>Stop the clip without starting Bag Back (a screenshot setup, or a save that appears late).</summary>
        public static void Abort()
        {
            if (Instance == null) return;
            if (Instance.phase != Phase.Playing && Instance.phase != Phase.Probing) return;
            Instance.Finish(false);
        }

        void FallThrough()
        {
            if (phase != Phase.Playing && phase != Phase.Probing) return;
            phase = Phase.Off;
            faultAt = -1;
            TearDownPlayer();
            if (canvas != null) canvas.SetActive(false);
            Unlock();
        }

        void Finish(bool startJob)
        {
            if (phase != Phase.Playing && phase != Phase.Probing) return;
            phase = Phase.Done;
            faultAt = -1;
            TearDownPlayer();
            if (canvas != null) canvas.SetActive(false);
            Unlock();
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
                vp.Stop();
                Destroy(vp);
                vp = null;
            }
            if (audioSrc != null) { Destroy(audioSrc); audioSrc = null; }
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
            var root = NewRect("Hit", canvas.transform);
            var img = root.gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.01f);
            var btn = root.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(OnButton);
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

        void OnButton()
        {
            if (phase != Phase.Playing) return;
            if (needsGesture)
            {
                needsGesture = false;
                wantPlay = true;
                if (vp != null) vp.Play();
                if (hint != null) hint.text = "Tap to skip";
                return;
            }
            Finish(true);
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
