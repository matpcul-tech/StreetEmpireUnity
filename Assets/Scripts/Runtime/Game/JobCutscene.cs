// In-engine job shots. Each kind on the board, and Unc's Bag Back, gets a short intro and a short outro
// filmed with the game camera on the real street: the giver first, then a sweep onto the real target
// (the marked car, the drop, the chop shop, the bag, the block). A tap skips. A retry from the seat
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
        public const float IntroSeconds = 4.2f, OutroSeconds = 3.6f, FailSeconds = 2.4f;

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
            var cs = Ensure();
            // The first intro of each kind is a lip-synced clip (JobVideo). A shot capture holds the last in-engine frame, so it never uses one.
            // When there is no clip to play, or the clip cannot, the in-engine shot below plays exactly as before.
            if (intro && !HoldLastFrame && JobVideo.TryPlay(m, () => { if (cs != null) cs.BeginShot(m, intro, success, giver, aim, watch); })) return;
            cs.BeginShot(m, intro, success, giver, aim, watch);
        }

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
        GameObject canvas;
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
            savedScale = Time.timeScale;
            haveClock = true;
            if (player != null) { savedInput = player.inputEnabled; player.inputEnabled = false; haveInput = true; }
            var cam = Camera.main;
            brain = cam != null ? cam.GetComponent<CinemachineBrain>() : null;
            if (brain != null) { brainWas = brain.enabled; brain.enabled = false; haveBrain = true; }
            if (giver != null) { giverHome = giver.rotation; haveGiverHome = true; }
            age = 0f; posed = "";
            dur = asIntro ? IntroSeconds : ok ? OutroSeconds : FailSeconds;
            title = m.title ?? "";
            sub = asIntro || ok ? JobBoard.Pay(m.reward) : "Failed";
            if (titleText != null) titleText.text = title;
            if (subText != null) subText.text = sub;
            if (canvas != null) canvas.SetActive(true);
            on = true; held = false;
            if (asIntro) Intros++;
            else if (ok) Outros++;
            else FailShots++;
            Debug.Log($"[JobCutscene] {(asIntro ? "intro" : ok ? "outro" : "fail")} {m.kind}");
            ApplyPose(0f);
        }

        void Update()
        {
            AtePointer = false;
            if (!on && !held) return;
            if (Tapped()) { AtePointer = true; End(true); return; }
            if (held) return;
            age += Time.unscaledDeltaTime;
            float u = dur <= 0.01f ? 1f : Mathf.Clamp01(age / dur);
            ApplyPose(u);
            if (age >= dur) End(false);
        }

        void LateUpdate()
        {
            if (!on && !held) return;
            ApplySafe();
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
            if (canvas != null) canvas.SetActive(false);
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

        Vector3 Subject()
        {
            if (!intro && !success && player != null) return player.transform.position;
            if (!intro && success && player != null && HandsOff())
                return Vector3.Lerp(giver != null ? giver.position : LiveAim(), player.transform.position, 0.4f);
            return LiveAim();
        }

        bool HandsOff() => job != null && (job.kind == "hook" || job.kind == "fetch" || job.kind == "collect" || job.kind == "chop");

        float Pad()
        {
            var cam = Camera.main;
            float aspect = cam != null && cam.pixelHeight > 0 ? (float)cam.pixelWidth / cam.pixelHeight : 1.7f;
            if (aspect >= 1f) return 1f;
            return Mathf.Lerp(1.12f, 1.65f, Mathf.Clamp01((1f - aspect) / 0.55f));
        }

        void ApplyCamera(float u)
        {
            var cam = Camera.main; if (cam == null) return;
            if (brain != null) brain.enabled = false;
            float pad = Pad();
            Vector3 lookA, posA, lookB, posB;
            if (!intro && !success) FailFrame(pad, out posA, out lookA, out posB, out lookB);
            else if (intro) { GiverFrame(pad, out posA, out lookA); TargetFrame(pad, u, out posB, out lookB); }
            else { TargetFrame(pad, 0f, out posA, out lookA); TargetFrame(pad, 1f, out posB, out lookB); posA += (posA - lookA).normalized * (1.6f * pad); }
            float sweep = intro ? Mathf.InverseLerp(0.40f, 1f, u) : u;
            sweep = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sweep));
            Vector3 pos = Vector3.Lerp(posA, posB, sweep);
            Vector3 look = Vector3.Lerp(lookA, lookB, sweep);
            var dir = look - pos; if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir.normalized, Vector3.up));
        }

        void GiverFrame(float pad, out Vector3 pos, out Vector3 look)
        {
            look = (giver != null ? giver.position : (player != null ? player.transform.position : aim)) + Vector3.up * 1.35f;
            Vector3 feet = player != null ? player.transform.position : look + Vector3.back * 2f;
            Vector3 dir = look - (feet + Vector3.up * 1.2f); dir.y = 0f;
            if (dir.sqrMagnitude < 0.05f) dir = giver != null ? giver.forward : Vector3.forward;
            dir.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            pos = feet - dir * (2.5f * pad) + right * 0.75f + Vector3.up * 1.7f;
        }

        void TargetFrame(float pad, float close, out Vector3 pos, out Vector3 look)
        {
            Vector3 at = Subject();
            float lift = 1.05f;
            if (job != null && (job.kind == "hook" || job.kind == "fetch" || job.kind == "collect")) lift = 0.55f;
            else if (job != null && Drives(job.kind)) lift = 0.85f;
            look = at + Vector3.up * lift;
            Vector3 back = look - (giver != null ? giver.position : look + Vector3.back);
            back.y = 0f;
            if (back.sqrMagnitude < 1f) back = Vector3.forward * 4f;
            back.Normalize();
            float dist = Mathf.Lerp(8.2f, 5.4f, close) * pad;
            if (job != null && (job.kind == "hook" || job.kind == "fetch" || job.kind == "collect")) dist *= 0.78f;
            pos = look + back * dist + Vector3.up * (2.15f * pad);
        }

        void FailFrame(float pad, out Vector3 posA, out Vector3 lookA, out Vector3 posB, out Vector3 lookB)
        {
            Vector3 feet = player != null ? player.transform.position : aim;
            Vector3 fwd = player != null ? player.transform.forward : Vector3.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            lookA = lookB = feet + Vector3.up * 1.15f;
            posA = feet + fwd * (5.4f * pad) + Vector3.up * 2.1f;
            posB = feet + fwd * (3.8f * pad) + Vector3.up * 1.7f;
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
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var root = NewRect("Safe", canvas.transform, Vector2.zero, Vector2.one);
            safe = root;

            var hit = NewRect("Skip", root, Vector2.zero, Vector2.one);
            var img = hit.gameObject.AddComponent<Image>(); img.color = new Color(0f, 0f, 0f, 0.01f);
            var btn = hit.gameObject.AddComponent<Button>(); btn.targetGraphic = img;
            btn.onClick.AddListener(Skip);

            titleText = Label("Title", root, font, 64, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(1400f, 90f), new Color(1f, 0.86f, 0.55f, 1f));
            subText = Label("Pay", root, font, 44, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(900f, 64f), Color.white);
            var skip = Label("Hint", root, font, 32, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(700f, 52f), new Color(1f, 1f, 1f, 0.92f));
            skip.text = "Tap to skip";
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
