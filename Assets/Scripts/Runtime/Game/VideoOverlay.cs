// The full screen video layer shared by OpeningVideo and JobVideo: the file probe, the VideoPlayer, the picture and the tap.
// It owns no game rules. The host decides what ending, a skip or a failure means, holds and puts back the clock and the input,
// calls Tick every frame, and forwards the app pause.
//
// Why it looks like this (found on the phone):
//   the clip goes into a RenderTexture shown by a full screen RawImage over black, because camera near plane mode shows nothing
//   under the Universal Render Pipeline (sound plays, no picture);
//   Android and WebGL cannot use File.Exists on StreamingAssets, so the clip is probed by URL, and a probe that is only slow
//   lets the player try the clip;
//   Prepare has a timeout, so a hung prepare gives the game back;
//   a prepare that finished while the app was away plays when the app comes back;
//   a press and its button release count as one tap.
// Every step logs with the host's tag, for example [OpeningVideo] or [JobVideo] (adb logcat -s Unity).
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.Video;

namespace StreetEmpire.Game
{
    public sealed class VideoOverlay
    {
        /// <summary>Seconds Prepare may take before the clip is given up on.</summary>
        public const float PrepareTimeout = 12f;

        readonly MonoBehaviour host;
        readonly string tag;
        readonly int sortingOrder;
        VideoPlayer vp;
        AudioSource audioSrc;
        RenderTexture rt;
        RawImage raw;
        GameObject canvas;
        Text hint;
        bool wantPlay, needsGesture, appPaused, prepared, shownFrame;
        int faultAt = -1;
        string faultMessage = "";
        float preparingSince, lastTap = -10f;

        /// <summary>The clip played to its end.</summary>
        public event Action Ended;
        /// <summary>A tap after the clip was playing (or ready to play, on a phone): the host skips.</summary>
        public event Action TapSkipped;
        /// <summary>The clip could not play: it would not open, errored, or prepare timed out. The host carries on without it.</summary>
        public event Action<string> Failed;

        public bool Probing { get; private set; }
        /// <summary>The picture layer is up (preparing or playing).</summary>
        public bool Open { get; private set; }
        /// <summary>The player has been told to play (false while a web build waits for the first tap).</summary>
        public bool Started => wantPlay;

        public VideoOverlay(MonoBehaviour host, string tag, int sortingOrder)
        {
            this.host = host; this.tag = tag; this.sortingOrder = sortingOrder;
        }

        void Log(string s) => Debug.Log(tag + s);

        /// <summary>Counts what arrives and keeps none of it, so the probe does not hold the whole clip in memory.</summary>
        sealed class ProbeSink : DownloadHandlerScript
        {
            public long Got;
            protected override bool ReceiveData(byte[] data, int dataLength) { Got += dataLength; return true; }
        }

        /// <summary>
        /// Asks for the file by URL and stops once bytes arrive. result(true) when the clip is there (or the probe could not tell),
        /// result(false) when it is missing. result is not called when Close ran meanwhile.
        /// </summary>
        public IEnumerator Probe(string url, Action<bool> result)
        {
            Probing = true;
            Log("probe start " + url);
            var sink = new ProbeSink();
            bool missing;
            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET, sink, null))
            {
                var op = req.SendWebRequest();
                float t = 0f;
                while (!op.isDone && t < 5f && Probing)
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
                missing = notFound || (done && !got && req.result != UnityWebRequest.Result.Success);
                Log("probe result done=" + done + " bytes=" + Math.Max(sink.Got, (long)req.downloadedBytes) + " code=" + req.responseCode
                    + " result=" + req.result + " error=" + req.error + " waited=" + t.ToString("0.00") + "s missing=" + missing);
                if (!done) req.Abort();
            }
            if (!Probing) yield break;   // closed while asking
            Probing = false;
            result?.Invoke(!missing);
        }

        /// <summary>Builds the picture layer and starts preparing the clip. A failure to open raises Failed.</summary>
        public void Begin(string url)
        {
            Open = true;
            prepared = false; shownFrame = false; wantPlay = false; appPaused = false; faultAt = -1;
            BuildChrome();
            // WebGL will not start a clip with sound until a tap. That first tap plays; the next one skips.
            needsGesture = Application.platform == RuntimePlatform.WebGLPlayer;
            if (hint != null) hint.text = needsGesture ? "Tap to play" : "Tap to skip";
            Log("begin needsGesture=" + needsGesture + " url=" + url);
            // The editor test runner has no video device. The state still runs; a player build decodes the file.
            if (Application.isBatchMode) return;
            try
            {
                rt = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32) { name = "Video Overlay" };
                rt.Create();
                if (raw != null) { raw.texture = rt; raw.enabled = false; }
                vp = host.gameObject.AddComponent<VideoPlayer>();
                audioSrc = host.gameObject.AddComponent<AudioSource>();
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
                Log("prepare start");
                vp.Prepare();
            }
            catch (Exception e)
            {
                Log("could not open the clip: " + e.Message);
                Failed?.Invoke("could not open: " + e.Message);
            }
        }

        void OnPrepared(VideoPlayer p)
        {
            prepared = true;
            Log("prepared " + p.width + "x" + p.height + " length=" + p.length.ToString("0.0") + "s audioTracks=" + p.audioTrackCount
                + " after " + (Time.unscaledTime - preparingSince).ToString("0.00") + "s");
            if (!Open || needsGesture) return;
            wantPlay = true;
            if (appPaused) { Log("app is paused, will play when it comes back"); return; }
            vp.Play();
        }

        void OnVideoStarted(VideoPlayer _) { Log("playing"); }

        void OnVideoEnd(VideoPlayer _)
        {
            Log("ended");
            if (Open) Ended?.Invoke();
        }

        void OnVideoError(VideoPlayer _, string message)
        {
            Log("playback error: " + message);
            faultAt = Time.frameCount + 1;
            faultMessage = message;
        }

        /// <summary>Call every frame while the layer is open (the host's Update).</summary>
        public void Tick()
        {
            if (!Open) return;
            if (faultAt == Time.frameCount) { faultAt = -1; Failed?.Invoke("playback error: " + faultMessage); return; }
            if (vp != null && !prepared && Time.unscaledTime - preparingSince > PrepareTimeout)
            {
                Log("prepare timed out after " + PrepareTimeout + "s");
                Failed?.Invoke("prepare timed out");
                return;
            }
            if (raw != null && !shownFrame && vp != null && vp.isPlaying && vp.frame > 1)
            {
                shownFrame = true;
                raw.enabled = true;
                Log("first frame is showing");
            }
            if (Tapped()) HandleTap();
        }

        /// <summary>One tap, from the touch or from the full screen button. A press and its release count once.</summary>
        void HandleTap()
        {
            if (!Open) return;
            float now = Time.realtimeSinceStartup;
            if (now - lastTap < 0.5f) return;
            lastTap = now;
            if (needsGesture)
            {
                needsGesture = false;
                wantPlay = true;
                Log("first tap, starting playback");
                if (vp != null && !appPaused) vp.Play();
                if (hint != null) hint.text = "Tap to skip";
                return;
            }
            Log("skipped by tap");
            TapSkipped?.Invoke();
        }

        /// <summary>Phone background: pause the clip, resume it when the app is back.</summary>
        public void Pause(bool paused)
        {
            if (!Open || vp == null) return;
            if (paused)
            {
                if (vp.isPlaying) vp.Pause();
                appPaused = true;
                Log("app paused");
            }
            else if (appPaused)
            {
                appPaused = false;
                Log("app resumed");
                // a clip that was prepared while the app was away has not been asked to play yet, so play it now
                if (prepared && !needsGesture) { wantPlay = true; vp.Play(); }
            }
        }

        /// <summary>The clip reached the end (tests call this too).</summary>
        public void NotifyEnded() { if (Open) Ended?.Invoke(); }

        /// <summary>The clip could not play (tests call this to stand in for a prepare failure or a timeout).</summary>
        public void NotifyFailed(string reason) { if (Open) Failed?.Invoke(reason); }

        /// <summary>Stops the clip and takes the picture layer down.</summary>
        public void Close()
        {
            Probing = false;
            if (vp != null)
            {
                vp.errorReceived -= OnVideoError;
                vp.loopPointReached -= OnVideoEnd;
                vp.prepareCompleted -= OnPrepared;
                vp.started -= OnVideoStarted;
                vp.Stop();
                UnityEngine.Object.Destroy(vp);
                vp = null;
            }
            if (audioSrc != null) { UnityEngine.Object.Destroy(audioSrc); audioSrc = null; }
            if (raw != null) raw.texture = null;
            if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); rt = null; }
            if (canvas != null) { canvas.SetActive(false); UnityEngine.Object.Destroy(canvas); canvas = null; }
            raw = null; hint = null;
            prepared = false; wantPlay = false; Open = false;
        }

        static bool Tapped()
        {
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) return true;
            if (Application.isBatchMode) return false;
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
        }

        void BuildChrome()
        {
            canvas = new GameObject("Video Overlay UI");
            canvas.transform.SetParent(host.transform, false);
            var c = canvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortingOrder;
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

        internal static RectTransform NewRect(string name, Transform parent)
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
