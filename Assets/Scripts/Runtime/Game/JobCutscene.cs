// In-engine job shots. Each kind on the board, and Unc's Bag Back, gets a short intro and a short outro
// filmed with the game camera on the real street, as one move from where that camera already is: over his shoulder at the
// giver, then round toward the real target (the marked car, the drop, the chop shop, the bag, the block). It stays with the
// player and hands the camera back facing the job (CamFlow). A tap or a push of the stick ends it. A job that ends while
// he is driving or on the move shows its title and pay over the play and takes nothing from him. A retry from the seat
// (JobBoard againT) does not play the intro again.
//
// The first intro of each kind is a lip-synced clip instead (JobVideo): Show hands every intro to JobVideo.TryPlay first, and
// the in-engine shot below runs when there is no clip for that mission, the kind was already seen, or the clip cannot play.
//
// The world clock is not frozen. Job timers, WaitForSeconds in tests, and hit-stop keep their own scale.
// What the shot saved (the scale and whether the player could move) is put back when the shot ends, when
// it is skipped, and when the app is paused or sent to the background. A scale of 0 is always put back,
// so a shot cannot leave the town stuck.
using System.Collections;
using StreetEmpire.Player;
using StreetEmpire.Sim.Data;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(-50)]
    public class JobCutscene : MonoBehaviour
    {
        public const float IntroSeconds = 3.4f, OutroSeconds = 3f, FailSeconds = 2f;
        /// <summary>How long the title and pay stay up when the play goes on under them.</summary>
        public const float BannerSeconds = 2.8f;

        /// <summary>Every kind the board and Bag Back can start. Shot names are intro-KIND, outro-KIND, fail-KIND.</summary>
        public static readonly string[] Kinds = {
            "hook", "collect", "fetch", "chop", "deliver", "take", "own",
            "tail", "chase", "race", "beat", "hit", "defend", "escape"
        };

        public static JobCutscene Instance { get; private set; }
        public static bool Blocking => (Instance != null && (Instance.on || Instance.held)) || JobVideo.Blocking;
        public static bool Holding => Instance != null && Instance.held;
        public static bool IsIntro => Instance != null && Instance.on && Instance.intro && !Instance.held;
        public static bool AtePointer { get; private set; }
        public static int Intros { get; private set; }
        public static int Outros { get; private set; }
        public static int FailShots { get; private set; }
        public static string Kind => Instance != null && Instance.job != null && (Instance.on || Instance.held) ? Instance.job.kind : "";
        public static string TitleLine => Instance != null ? Instance.title : "";
        public static string SubLine => Instance != null ? Instance.sub : "";

        /// <summary>Shot pages copy this into the shot they start, then clear it, so later play is not held.</summary>
        public static bool HoldLastFrame;

        public static bool IsShotName(string shot)
        {
            if (string.IsNullOrEmpty(shot)) return false;
            int h = shot.IndexOf('-');
            if (h <= 0 || h >= shot.Length - 1) return false;
            string head = shot.Substring(0, h);
            if (head != "intro" && head != "outro" && head != "fail") return false;
            return Known(shot.Substring(h + 1));
        }

        public static bool Known(string kind)
        {
            if (kind == null) return false;
            for (int i = 0; i < Kinds.Length; i++) if (Kinds[i] == kind) return true;
            return false;
        }

        public static bool Drives(string kind) =>
            kind == "tail" || kind == "chase" || kind == "race" || kind == "chop" || kind == "deliver";

        public static bool DrivingNow()
        {
            var b = JobBoard.Instance;
            return b != null && b.Running && b.Current != null && Drives(b.Current.kind);
        }

        public static void Show(MissionData m, bool intro, bool success, Transform giver, Vector3 aim, Transform watch)
        {
            if (m == null || !Known(m.kind)) return;
            // Unc's jobs start straight into play: no lip-synced clip and no in-engine intro. The job scenes that play
            // during the work are the cinematics now. Outro and fail shots are unchanged.
            if (intro && IsUncJob(m)) { Debug.Log("[JobCutscene] no intro for " + m.title + ", Unc's jobs start in play"); return; }
            var cs = Ensure();
            // The first intro of each kind is a lip-synced clip (JobVideo). A shot capture holds the last in-engine frame, so it never uses one.
            // When there is no clip to play, or the clip cannot, the in-engine shot below plays exactly as before.
            if (intro && !HoldLastFrame && JobVideo.TryPlay(m, () => { if (cs != null) cs.BeginShot(m, intro, success, giver, aim, watch); })) return;
            cs.BeginShot(m, intro, success, giver, aim, watch);
        }

        /// <summary>A job Unc hands out (Bag Back, Corner Collection, Chop Job, Take Over, Run the City).</summary>
        public static bool IsUncJob(MissionData m) => m != null && m.by == "Unc";

        /// <summary>Drop a shot and put input, camera, and clock back. Used when a job is cleaned up.</summary>
        public static void Release() { JobVideo.Abort(); if (Instance != null) Instance.End(true); }

        public static JobCutscene Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Job Cutscene");
            return go.AddComponent<JobCutscene>();
        }

        /// <summary>One still per intro, success outro, and fail shot. The last frame is held for the capture.</summary>
        public static IEnumerator ShotRoutine(string shot, PlayerMotor p)
        {
            HoldLastFrame = true;
            try
            {
                if (!IsShotName(shot) || p == null) yield break;
                bool fail = shot.StartsWith("fail-");
                bool outro = fail || shot.StartsWith("outro-");
                string kind = shot.Substring(shot.IndexOf('-') + 1);
                var runner = MissionRunner.Instance;
                var board = JobBoard.Instance;
                if (runner == null) yield break;
                if (kind == "hook")
                {
                    var g = runner.giver;
                    if (g != null) p.Teleport(g.position + g.forward * 2.1f + g.right * 0.4f, g.eulerAngles.y + 180f);
                    yield return null;
                    if (runner.Stage == MissionRunner.State.Offered) runner.Begin();
                    yield return null;
                    if (!outro) yield break;
                    Release();
                    if (g != null) p.Teleport(g.position + g.forward * 1.8f, g.eulerAngles.y + 180f);
                    var hookAim = runner.bag != null ? runner.bag.position : runner.Target;
                    Show(runner.mission, false, !fail, g, hookAim, runner.bag);
                    yield break;
                }
                if (board == null) yield break;
                int idx = -1;
                for (int i = 1; i < board.missions.Count; i++)
                    if (board.missions[i].kind == kind) { idx = i; break; }
                if (idx < 0) yield break;
                board.SkipTo(idx);
                yield return null;
                var giver = runner.giver;
                if (giver != null) p.Teleport(giver.position + giver.forward * 2.1f + giver.right * 0.4f, giver.eulerAngles.y + 180f);
                yield return null;
                board.scriptTalk = true;
                yield return null;
                if (board.Mark != null) board.Mark.stopped = true;
                if (!outro) yield break;
                Release();
                Vector3 boardAim = board.AimPoint;
                bool byGiver = kind == "collect" || kind == "fetch" || kind == "beat" || kind == "hit"
                    || kind == "defend" || kind == "take" || kind == "own" || kind == "escape";
                if (giver != null && byGiver) p.Teleport(giver.position + giver.forward * 1.8f, giver.eulerAngles.y + 180f);
                else p.Teleport(boardAim + Vector3.right * 2.4f, 0f);
                Show(board.Current, false, !fail, giver, boardAim, board.Mark != null ? board.Mark.transform : null);
            }
            finally { HoldLastFrame = false; }
        }

        MissionData job;
        Transform giver, watch;
        Vector3 aim;
        bool on, held, intro, success, hold;
        float age, dur;
        string title = "", sub = "", posed = "";
        PlayerMotor player;
        GameSession session;
        float savedScale = 1f;
        bool savedInput = true, haveInput, haveClock, haveBrain;
        bool brainWas = true;
        CinemachineBrain brain;
        Quaternion giverHome;
        bool haveGiverHome;
        GameObject canvas, skipHit, skipHint;
        CanvasGroup group;
        float banner;
        bool armed, seated;
        Text titleText, subText;
        RectTransform safe;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildUi();
        }

        bool quitting;
        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            quitting = true;
            End(true);
        }

        void OnApplicationPause(bool paused) { if (paused && !Application.isBatchMode) Backgrounded(); }
        void OnApplicationFocus(bool focus) { if (!focus && !Application.isBatchMode) Backgrounded(); }

        /// <summary>App pause or background: end the shot and put input and the clock back.</summary>
        public void Backgrounded() { if (on || held) End(true); }

        /// <summary>A tap, or a test, skips the shot.</summary>
        public void Skip()
        {
            if (JobVideo.Blocking) { JobVideo.Skip(); return; }
            if (on || held) { AtePointer = true; End(true); }
        }

        void BeginShot(MissionData m, bool asIntro, bool ok, Transform who, Vector3 at, Transform follow)
        {
            if (on || held) End(true);
            if (!asIntro && ok && (m.kind == "beat" || m.kind == "hit") && who != null) at = who.position;
            job = m; intro = asIntro; success = ok; giver = who; aim = at; watch = follow;
            hold = HoldLastFrame;
            if (hold && watch != null)
            {
                var jc = watch.GetComponent<JobCar>();
                if (jc != null) jc.stopped = true;
            }
            player = GameSession.Instance != null ? GameSession.Instance.player : null;
            session = GameSession.Instance;
            age = 0f; posed = "";
            dur = asIntro ? IntroSeconds : ok ? OutroSeconds : FailSeconds;
            title = m.title ?? "";
            sub = asIntro || ok ? JobBoard.Pay(m.reward) : "Failed";
            if (titleText != null) titleText.text = title;
            if (subText != null) subText.text = sub;
            if (asIntro) Intros++;
            else if (ok) Outros++;
            else FailShots++;
            // driving, or already moving: the play goes on, and only the words come up
            var seat = player != null ? player.GetComponent<VehicleUser>() : null;
            seated = seat != null && seat.Car != null;
            bool live = !asIntro && !hold && (seated || Stick() > 0.35f);
            Debug.Log($"[JobCutscene] {(asIntro ? "intro" : ok ? "outro" : "fail")} {m.kind}{(live ? " over the play" : "")}");
            banner = live ? BannerSeconds : 0f;
            ShowUi(!live);
            if (live) return;
            armed = false;
            savedScale = Time.timeScale;
            haveClock = true;
            if (player != null) { savedInput = player.inputEnabled; player.inputEnabled = false; haveInput = true; }
            var cam = Camera.main;
            MarkStart(cam);
            brain = cam != null ? cam.GetComponent<CinemachineBrain>() : null;
            if (brain != null) { brainWas = brain.enabled; brain.enabled = false; haveBrain = true; }
            if (giver != null) { giverHome = giver.rotation; haveGiverHome = true; }
            on = true; held = false;
            ApplyPose(0f);
        }

        static float Stick() => PlayerControls.Instance.Move.magnitude;

        void ShowUi(bool taps)
        {
            if (canvas == null) return;
            canvas.SetActive(true);
            skipHit.SetActive(taps); skipHint.SetActive(taps);
            if (hold) group.alpha = 1f;
        }

        /// <summary>The words fade in and out; they never pop.</summary>
        void TickUi()
        {
            if (canvas == null || !canvas.activeSelf) return;
            if (banner > 0f) banner -= Time.unscaledDeltaTime;
            bool up = on || held || banner > 0f;
            group.alpha = up && hold ? 1f : Mathf.MoveTowards(group.alpha, up ? 1f : 0f, 4f * Time.unscaledDeltaTime);
            if (!up && group.alpha <= 0f) canvas.SetActive(false);
        }

        void Update()
        {
            AtePointer = false;
            TickUi();
            if (!on && !held) return;
            if (Tapped()) { AtePointer = true; End(true); return; }
            if (held) return;
            // the stick is the play: let go of it once and push again, and he is off, in this same frame
            float stick = Stick();
            if (stick < 0.2f) armed = true;
            else if (armed && !hold && stick > 0.35f) { End(true); return; }
            age += Mathf.Min(0.1f, Time.unscaledDeltaTime);   // a hitch must not jump the move
            float u = dur <= 0.01f ? 1f : Mathf.Clamp01(age / dur);
            ApplyPose(u);
            if (age >= dur) End(false);
        }

        void LateUpdate()
        {
            if (canvas != null && canvas.activeSelf) ApplySafe();
            if (!on && !held) return;
            ApplyCamera(held ? 1f : (dur <= 0.01f ? 1f : Mathf.Clamp01(age / dur)));
        }

        void End(bool user)
        {
            if (!on && !held) return;
            if (!user && hold) { held = true; ApplyPose(1f); Debug.Log($"[JobCutscene] hold {(intro ? "intro" : success ? "outro" : "fail")} {job.kind}"); return; }
            on = false; held = false;
            var pose = player != null ? player.GetComponent<JobPose>() : null;
            if (pose != null) pose.Cancel();
            if (haveGiverHome && giver != null) giver.rotation = giverHome;
            haveGiverHome = false;
            GiveInput();
            GiveCamera();
            GiveClock();
            if (skipHit != null) skipHit.SetActive(false);
            if (skipHint != null) skipHint.SetActive(false);
        }

        void GiveInput()
        {
            if (!haveInput) return;
            haveInput = false;
            if (player == null) return;
            var s = GameSession.Instance;
            if (s != null && s.IsDown) return;
            player.inputEnabled = savedInput;
        }

        void GiveCamera()
        {
            if (!haveBrain || brain == null) { haveBrain = false; return; }
            haveBrain = false;
            brain.enabled = brainWas;
            var cam = brain.GetComponent<Camera>();
            if (cam == null || quitting) return;
            if (brainWas)
            {
                // the game camera picks up facing the way the shot left off, so nothing swings back
                var rig = FindFirstObjectByType<CameraRig>();
                if (rig != null && rig.orbit != null && rig.alignTo == null) rig.orbit.HorizontalAxis.Value = Mathf.DeltaAngle(0f, cam.transform.eulerAngles.y);
                CamFlow.Glide(cam, player != null ? player.transform : null);
            }
            cam.fieldOfView = startLens;
        }

        void GiveClock()
        {
            if (!haveClock) return;
            haveClock = false;
            // scene unload owns nothing here: the next scene sets its own clock
            if (quitting) return;
            if (session == null || GameSession.Instance != session) return;
            if (Time.timeScale != savedScale) Time.timeScale = savedScale;
        }

        bool Tapped()
        {
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) return true;
            // batch tests have no finger; a stray mouse edge would skip the shot before the assert
            if (Application.isBatchMode) return false;
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
        }

        void ApplyPose(float u)
        {
            if (player == null || job == null) return;
            var pose = JobPose.On(player);
            if (pose == null) return;
            if (held)
            {
                if (posed != "hold") { pose.Cancel(); posed = "hold"; }
                return;
            }
            if (intro && job.kind == "race")
            {
                if (posed != "race") { pose.RaceStart(LiveAim()); posed = "race"; }
                pose.SetBurst(u > 0.62f);
            }
            else if (!intro && success && (job.kind == "hook" || job.kind == "fetch" || job.kind == "collect"))
            {
                if (posed != "hand") { pose.Handoff(giver, aim); posed = "hand"; }
            }
            else if (!intro && success && job.kind == "chop")
            {
                if (posed != "leave") { pose.Leave(aim); posed = "leave"; }
            }
            else if (posed != "") { pose.Cancel(); posed = ""; }
        }

        Vector3 LiveAim()
        {
            if (watch != null) return watch.position;
            return aim;
        }

        float Pad()
        {
            var cam = Camera.main;
            float aspect = cam != null && cam.pixelHeight > 0 ? (float)cam.pixelWidth / cam.pixelHeight : 1.7f;
            if (aspect >= 1f) return 1f;
            return Mathf.Lerp(1.12f, 1.65f, Mathf.Clamp01((1f - aspect) / 0.55f));
        }

        // The shot is one move of the camera the player already has: it swings round him and never leaves him.
        // startYaw, startPitch, startOff and startLens are where the game camera was (startOff is measured from his feet, in the camera's heading).
        float startYaw, startPitch, startLens; Vector3 startOff;
        const float EaseIn = 0.9f;

        void MarkStart(Camera cam)
        {
            if (cam == null) return;
            var e = cam.transform.eulerAngles;
            startYaw = e.y; startPitch = Mathf.DeltaAngle(0f, e.x); startLens = cam.fieldOfView;
            startOff = Quaternion.Euler(0f, -startYaw, 0f) * (cam.transform.position - Feet());
        }

        Vector3 Feet() => player != null ? player.transform.position : aim;

        /// <summary>The heading from the player to a point; the fallback when he is standing on it.</summary>
        float YawTo(Vector3 at, float otherwise)
        {
            var d = at - Feet(); d.y = 0f;
            return d.sqrMagnitude < 0.25f ? otherwise : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        void ApplyCamera(float u)
        {
            var cam = Camera.main; if (cam == null) return;
            if (brain != null) brain.enabled = false;
            float into = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * dur / EaseIn));
            float yaw, pitch = startPitch, lens = startLens; Vector3 off;
            if (intro)
            {
                // over his shoulder at the man talking, then round to where the job is, with a lean of the lens toward it
                float atGiver = giver != null ? YawTo(giver.position, startYaw) : startYaw, atJob = YawTo(LiveAim(), atGiver);
                yaw = Mathf.LerpAngle(startYaw, atGiver, into);
                yaw = Mathf.LerpAngle(yaw, atJob, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.78f, u)));
                off = seated ? startOff : Vector3.Lerp(startOff, new Vector3(0.65f, 1.75f, -3f * Pad()), into);   // at the wheel it keeps the chase camera's distance
                if (!seated) pitch = Mathf.LerpAngle(startPitch, 7f, into);
                lens -= 12f * Mathf.Sin(Mathf.InverseLerp(0.5f, 1f, u) * Mathf.PI);
            }
            else
            {
                // a slow drift round him from where the camera was: closer on a payoff, back a little on a loss
                bool two = success && giver != null && (giver.position - Feet()).sqrMagnitude < 36f;
                float round = two ? Mathf.LerpAngle(startYaw, YawTo(giver.position, startYaw), into) : startYaw;
                yaw = round + (success ? 24f : -14f) * Mathf.SmoothStep(0f, 1f, u);
                off = startOff; float reach = Mathf.Lerp(1f, success ? 0.84f : 1.1f, Mathf.SmoothStep(0f, 1f, u)); off.x *= reach; off.z *= reach;
            }
            Vector3 chest = Feet() + Vector3.up * 1.5f, pos = Clear(chest, Feet() + Quaternion.Euler(0f, yaw, 0f) * off);
            cam.fieldOfView = lens;
            cam.transform.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, 0f));
        }

        static readonly RaycastHit[] walls = new RaycastHit[16];

        /// <summary>Pull the camera in when a building stands between it and him, as CameraRig does.</summary>
        static Vector3 Clear(Vector3 from, Vector3 to)
        {
            var d = to - from; float far = d.magnitude; if (far < 0.01f) return to;
            d /= far; float best = far;
            int n = Physics.SphereCastNonAlloc(from, 0.25f, d, walls, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (walls[i].distance > 0f && walls[i].collider.GetComponent<StreetEmpire.City.BuildingMarker>() != null) best = Mathf.Min(best, walls[i].distance);
            return from + d * Mathf.Max(0.8f, best);
        }

        void ApplySafe()
        {
            if (safe == null) return;
            var s = Screen.safeArea;
            float w = Mathf.Max(1f, Screen.width), h = Mathf.Max(1f, Screen.height);
            safe.anchorMin = new Vector2(s.xMin / w, s.yMin / h);
            safe.anchorMax = new Vector2(s.xMax / w, s.yMax / h);
            safe.offsetMin = Vector2.zero; safe.offsetMax = Vector2.zero;
        }

        void BuildUi()
        {
            canvas = new GameObject("Job Shot UI");
            canvas.transform.SetParent(transform, false);
            var c = canvas.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 40;
            var scaler = canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvas.AddComponent<GraphicRaycaster>();
            group = canvas.AddComponent<CanvasGroup>(); group.alpha = 0f;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var root = NewRect("Safe", canvas.transform, Vector2.zero, Vector2.one);
            safe = root;

            var hit = NewRect("Skip", root, Vector2.zero, Vector2.one);
            var img = hit.gameObject.AddComponent<Image>(); img.color = new Color(0f, 0f, 0f, 0.01f);
            var btn = hit.gameObject.AddComponent<Button>(); btn.targetGraphic = img;
            btn.onClick.AddListener(Skip);
            skipHit = hit.gameObject;

            titleText = Label("Title", root, font, 64, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(1400f, 90f), new Color(1f, 0.86f, 0.55f, 1f));
            subText = Label("Pay", root, font, 44, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(900f, 64f), Color.white);
            var skip = Label("Hint", root, font, 32, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(700f, 52f), new Color(1f, 1f, 1f, 0.92f));
            skip.text = "Tap to skip";
            skipHint = skip.gameObject;
            canvas.SetActive(false);
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 aMin, Vector2 aMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = aMin; r.anchorMax = aMax;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
            return r;
        }

        static Text Label(string name, Transform parent, Font font, int size, Vector2 anchor, Vector2 pos, Vector2 box, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, anchor.y > 0.5f ? 1f : 0f);
            r.anchoredPosition = pos; r.sizeDelta = box;
            var t = go.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter; t.color = color; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.85f); sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }
    }
}
