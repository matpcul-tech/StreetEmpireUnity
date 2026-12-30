// The big moment of every job, played out in 3D (Matthew, Dec 27: "I like the cinematic I want that for every job").
// The chop shop has its own room (ChopRoom); this is the same idea for the rest: a small set under the town, the player
// in the body he wears, the real patient, fare or suspect across from him, and Use still doing the work.
//   EMS       the back of the rig: pressure, bandage, CPR on the beat, splint, paddles
//   Patrol    at the driver's window of a stopped car
//   Cab, Ryde the cabin from the dash: the fare gets in, and pays
//   Bus       the front of the bus: riders come up and pay, and a rowdy one goes out the door
//   Detective the interview room, with the three crews on the board
//   SWAT      stacked up at the door, the charge, the blast
//   Crew      the back room, counting out the money for a hot car
//   Mechanic  the broken down car itself, hood up or a wheel off, and the hook-up for a tow (JobStageRoad.cs)
// It only shows: the rules, the clocks and the pay stay in Sim/Jobs and ShiftDirector. ShiftDirector calls Show every
// frame the moment lasts, and the stage closes by itself the frame after it stops. Hold keeps the end of it up a little
// longer (the shift waits meanwhile). Pushing the stick steps away from one that can be left.
using System.Collections.Generic;
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace StreetEmpire.Game
{
    /// <summary>What a stage shows this frame.</summary>
    public sealed class StageView
    {
        public const int Rig = 1, Window = 2, Cab = 3, Bus = 4, Interview = 5, Breach = 6, Money = 7, Road = 8;
        /// <summary>Act on the Road set: the faults (Sim/Jobs/Faults.cs: flat, battery, overheat), the first quick repair, a tow.</summary>
        public const int RoadEngine = 3, RoadTow = 4;
        public int Set, Key;
        /// <summary>Which work, which step of it, and which choice is up (each set reads them its own way).</summary>
        public int Act, Step, Choice;
        /// <summary>The hold, 0 to 1; how the person is doing, 0 to 1 (below 0: not shown).</summary>
        public float K, Health = -1f;
        public bool Working, Tapped, Beat, Leavable;
        public string Title = "", Line = "";
        public string[] Options;
        public PlayerMotor Player;
        /// <summary>The others in it: people in town, or look templates.</summary>
        public Transform[] Others;
        /// <summary>The car being worked on and the truck that takes it (Road).</summary>
        public Transform Car, Truck;
    }

    [DefaultExecutionOrder(970)]
    public partial class JobStage : MonoBehaviour
    {
        public const float Depth = 45f;
        /// <summary>How long he stays away at least after stepping out (Sim/Jobs/StepAway.cs has the push itself).</summary>
        public const float AwaySeconds = 2.5f;

        public static JobStage Instance { get; private set; }
        public static bool Active => Instance != null && Instance.set != null;
        /// <summary>The end of a scene is still up; the shift waits for it.</summary>
        public static bool Holding => Active && Instance.holdT > 0f;
        public int Set => view != null && set != null ? view.Set : 0;
        public StageActor Me { get; private set; }
        public readonly List<StageActor> Others = new List<StageActor>();
        public Transform Room => set;

        StageView view; Transform set; int openSet, openKey, lastFrame, awaySet, awayKey; float awayUntil, holdT, holdAge, age, dt; bool good; readonly Sim.Jobs.StepAway leaving = new Sim.Jobs.StepAway();

        // ---------------------------------------------------------------- what ShiftDirector calls

        /// <summary>This frame of the scene. False when he has stepped away from it (the job goes on as before).</summary>
        public static bool Show(StageView v)
        {
            if (v == null || v.Player == null) return false;
            var s = Ensure();
            if (s.holdT > 0f) return true;
            // Use brings him back to one he stepped away from
            if (PlayerControls.Instance != null && PlayerControls.Instance.UsePressed) s.awayUntil = 0f;
            if (s.awaySet == v.Set && s.awayKey == v.Key && Time.time < s.awayUntil) { s.awayUntil = Mathf.Max(s.awayUntil, Time.time + 0.2f); return false; }
            if (s.set == null || s.openSet != v.Set || s.openKey != v.Key) s.Open(v);
            s.view = v; s.lastFrame = Time.frameCount;
            var stick = PlayerControls.Instance != null ? PlayerControls.Instance.Move : Vector2.zero;
            if (!s.leaving.Tick(Time.deltaTime, stick.magnitude, v.Leavable && !v.Working)) return true;
            s.awaySet = v.Set; s.awayKey = v.Key; s.awayUntil = Time.time + AwaySeconds;
            s.Shut();
            return false;
        }

        /// <summary>Keep the scene up to its end: the shift waits, and a tap on Use after a moment skips the rest.</summary>
        public static void Hold(float seconds, string line, bool went)
        {
            if (!Active) return;
            Instance.holdT = seconds; Instance.holdAge = 0f; Instance.good = went;
            if (line != null) Instance.view.Line = line;
            Instance.view.Working = false; Instance.view.Tapped = false;
        }

        public static void Close() { if (Instance != null) Instance.Shut(); }

        static JobStage Ensure()
        {
            if (Instance != null) return Instance;
            Instance = new GameObject("Job Stage").AddComponent<JobStage>();
            Instance.BuildUi();
            return Instance;
        }

        bool dying;
        void OnDestroy() { dying = true; Shut(); if (Instance == this) Instance = null; }

        // ---------------------------------------------------------------- open and close

        PlayerMotor motor; bool motorWas; CarController car; bool carWas;

        void Open(StageView v)
        {
            bool soft = CamFlow.Dissolve();   // the street melts into the scene; black only when there is no picture to hold
            Shut();
            leaving.Reset(); view = v; openSet = v.Set; openKey = v.Key; age = 0f; good = false; camSet = false; clock = 0f; taps = 0; tapAt = -1f; blown = 0f; lastStep = v.Step;
            set = new GameObject("Job Stage Set").transform; set.SetParent(transform, false);
            var p = v.Player.transform.position; set.position = new Vector3(p.x, -Depth, p.z);
            // his own body waits where it is in town
            motor = v.Player; motorWas = motor.enabled; motor.enabled = false;
            var user = motor.GetComponent<VehicleUser>(); car = user != null ? user.Car : null;
            if (car != null) { carWas = car.enabled; car.state.v = 0f; car.enabled = false; }
            Palette(); plated = outside = rigPics = false; ride = 0; cardSize = new Vector3(0.78f, 0.62f, 0.02f); streetKey = null;
            switch (v.Set)
            {
                case StageView.Rig: BuildRig(); break;
                case StageView.Window: BuildCabin(true); break;
                case StageView.Cab: if (!BuildRide(1)) BuildCabin(false); break;
                case StageView.Bus: if (!BuildRide(2)) BuildBus(); break;
                case StageView.Breach: BuildBreach(); break;
                case StageView.Road: BuildRoad(); break;
                case StageView.Money: if (!BuildBackRoom()) BuildTable(false); else SeatTwo(); break;
                default: if (!BuildInterview()) BuildTable(true); break;
            }
            if (!outside && ride == 0) Void();
            TakeCamera();
            root.SetActive(true); fadeT = soft ? 0f : 1f; fade.color = new Color(0f, 0f, 0f, fadeT);
            Debug.Log("[JobStage] open " + v.Set + " " + v.Title);
        }

        void Shut()
        {
            holdT = 0f; if (set == null) return;
            if (!dying) CamFlow.Dissolve();
            GiveCamera(); Hud(true);
            if (motor != null) motor.enabled = motorWas; motor = null;
            if (car != null) { car.state.v = 0f; car.enabled = carWas; } car = null;
            Destroy(set.gameObject); set = null; Me = null; Others.Clear();
            foreach (var o in made) if (o != null) Destroy(o); made.Clear(); mats.Clear();
            foreach (var l in new[] { trace, seam }) if (l != null) Destroy(l.gameObject); trace = null; seam = null;
            if (root != null) root.SetActive(false);
        }

        StageActor Extra(int i, string name, Vector3 at, float yaw)
        {
            var from = view.Others != null && i < view.Others.Length ? view.Others[i] : null;
            var a = new StageActor(set, name, from, at, yaw); Others.Add(a); return a;
        }

        // ---------------------------------------------------------------- each frame

        float clock, tapAt, blown; int taps, lastStep;

        void Update()
        {
            if (set == null) return;
            dt = Time.deltaTime; age += dt; clock += dt;
            if (holdT > 0f)
            {
                holdT -= dt; holdAge += dt; lastFrame = Time.frameCount;
                if (holdAge > 0.7f && PlayerControls.Instance != null && PlayerControls.Instance.UsePressed) holdT = 0f;
                if (holdT <= 0f) { Shut(); return; }
            }
            else if (Time.frameCount > lastFrame + 1) { Shut(); return; }
            if (view.Tapped) { taps++; tapAt = age; }
            if (view.Step != lastStep) { lastStep = view.Step; clock = 0f; }
            switch (view.Set)
            {
                case StageView.Rig: PlayRig(); break;
                case StageView.Window: PlayWindow(); break;
                case StageView.Cab: PlayCab(); break;
                case StageView.Bus: PlayBus(); break;
                case StageView.Breach: PlayBreach(); break;
                case StageView.Road: PlayRoad(); break;
                default: PlayTable(view.Set == StageView.Interview); break;
            }
            Me.Step(); foreach (var o in Others) o.Step();
            Ui();
        }

        /// <summary>0 to 1 and back in the moment after a tap.</summary>
        float Push(float seconds = 0.28f) { float t = age - tapAt; return tapAt < 0f || t > seconds ? 0f : Mathf.Sin(t / seconds * Mathf.PI); }

        void LateUpdate()
        {
            if (set == null) return;
            Me.Pose(set, dt); foreach (var o in Others) o.Pose(set, dt);
            Props(); ToolProps(); if (view.Set == StageView.Road) RoadProps();
            Shoot();
        }

        /// <summary>Things in hands go where the hands ended up.</summary>
        void Props()
        {
            if (inRight != null) { var d = pointAt.HasValue ? set.TransformPoint(pointAt.Value) - Me.PalmR : Me.Root.forward; if (d.sqrMagnitude > 1e-5f) inRight.SetPositionAndRotation(Me.PalmR, Quaternion.LookRotation(d)); }
            if (inLeft != null) inLeft.position = Me.PalmL;
            if (cashIn != null && cash != null)
            {
                // the notes stand up out of his fingers, their faces to the camera
                cash.position = (cashIn == Me ? cashIn.PalmR : cashIn.PalmL) + new Vector3(0f, paper ? 0.08f : 0.03f, paper ? 0.03f : 0.05f); if (paper) cash.localRotation = Quaternion.LookRotation(new Vector3(0.1f, 1f, 0.1f), Vector3.ProjectOnPlane(new Vector3(0.2f, 0.25f, 1f), new Vector3(0.1f, 1f, 0.1f)));
            }
        }
        Transform inRight, inLeft; Vector3? pointAt; StageActor cashIn;

        // ---------------------------------------------------------------- the camera

        Camera cam; CinemachineBrain brain; bool brainWas, taken; float fovWas, farWas, nearWas; Vector3 camAt, camLook, wantAt, wantLook; bool camSet; float shake, fov;
        readonly List<Light> suns = new List<Light>(); readonly List<bool> sunsWere = new List<bool>();

        void TakeCamera()
        {
            cam = Camera.main; if (cam == null) return;
            brain = cam.GetComponent<CinemachineBrain>(); if (brain != null) { brainWas = brain.enabled; brain.enabled = false; }
            fovWas = cam.fieldOfView; farWas = cam.farClipPlane; nearWas = cam.nearClipPlane; taken = true; shake = 0f;
            suns.Clear(); sunsWere.Clear();
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && !l.transform.IsChildOf(set)) { suns.Add(l); sunsWere.Add(l.enabled); }
        }

        void GiveCamera()
        {
            if (!taken) return; taken = false;
            for (int i = 0; i < suns.Count; i++) if (suns[i] != null) suns[i].enabled = sunsWere[i];
            if (cam != null) { cam.fieldOfView = fovWas; cam.farClipPlane = farWas; cam.nearClipPlane = nearWas; }
            if (brain != null) brain.enabled = brainWas;
        }

        void Look(Vector3 from, Vector3 at, float degrees = 50f) { wantAt = from; wantLook = at; fov = degrees; }

        void Shoot()
        {
            if (!taken || cam == null) return;
            foreach (var l in suns) if (l != null && l.enabled) l.enabled = false;
            if (brain != null && brain.enabled) brain.enabled = false;
            if (ride != 0) { RideShoot(); return; }
            if (outside) StreetAir(); else if (rigPics) RigAir(); else if (plated) RoomAir();
            float e = camSet ? 1f - Mathf.Exp(-2.6f * dt) : 1f; camSet = true;
            camAt = Vector3.Lerp(camAt, wantAt, e); camLook = Vector3.Lerp(camLook, wantLook, e);
            shake = Mathf.MoveTowards(shake, 0f, dt * 0.25f);
            float t = Time.time; var hand = new Vector3(Mathf.Sin(t * 0.9f), Mathf.Sin(t * 1.3f), 0f) * 0.008f + new Vector3(Mathf.Sin(t * 61f), Mathf.Sin(t * 73f), 0f) * shake;
            cam.fieldOfView = fov + 6f * Mathf.Exp(-3.5f * age); cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f;
            cam.transform.SetPositionAndRotation(set.TransformPoint(camAt + hand), Quaternion.LookRotation(camLook - camAt));
        }

        // ---------------------------------------------------------------- EMS: the back of the rig

        // The stretcher runs front to back with his head at +z; the medic works from the right side of it, and the left wall
        // is cut away for the camera.
        const float Bed = 0.78f;
        Transform bandage, wound, splint, bag, monitor; Transform[] fixes; LineRenderer trace, seam; Material screen, hot; Light flash;

        void BuildRig()
        {
            float w = 2.5f, h = 2.15f, l = 3.8f, x0 = -0.95f, x1 = x0 + w, mx = (x0 + x1) * 0.5f;
            bool pics = BuildRigPlates();
            if (!pics)
            {
                Box("Floor", set, new Vector3(mx, -0.03f, 0f), new Vector3(w, 0.06f, l), M("floor", 0.3f, 0.33f, 0.36f, 0.4f));
                Box("Roof", set, new Vector3(mx, h, 0f), new Vector3(w, 0.05f, l), M("panel", 0.72f, 0.75f, 0.77f, 0.3f));
                Box("Wall", set, new Vector3(x1, h * 0.5f, 0f), new Vector3(0.05f, h, l), M("panel", 0.72f, 0.75f, 0.77f, 0.3f));
                Box("Bulkhead", set, new Vector3(mx, h * 0.5f, l * 0.5f), new Vector3(w, h, 0.05f), M("panel", 0.72f, 0.75f, 0.77f, 0.3f));
                foreach (float s in new[] { 0f, 1f })
                {
                    float dx = x0 + w * (0.25f + 0.5f * s);
                    Box("Back door", set, new Vector3(dx, h * 0.5f, -l * 0.5f), new Vector3(w * 0.5f - 0.02f, h, 0.05f), M("panel", 0.72f, 0.75f, 0.77f, 0.3f));
                    Box("Back window", set, new Vector3(dx, 1.5f, -l * 0.5f + 0.03f), new Vector3(0.6f, 0.45f, 0.02f), M("glass", 0.04f, 0.06f, 0.09f, 0.8f));
                }
                Box("Stripe", set, new Vector3(x1 - 0.03f, 1.02f, 0f), new Vector3(0.01f, 0.1f, l), M("red", 0.62f, 0.07f, 0.06f, 0.4f));
                // cabinets along the wall behind him, and what is in them
                for (int i = 0; i < 4; i++)
                {
                    float z = -1.38f + i * 0.92f;
                    Box("Cabinet", set, new Vector3(x1 - 0.17f, 1.62f, z), new Vector3(0.3f, 0.5f, 0.86f), M("cabinet", 0.55f, 0.6f, 0.64f, 0.5f));
                    Box("Cabinet glass", set, new Vector3(x1 - 0.325f, 1.62f, z), new Vector3(0.01f, 0.4f, 0.74f), M("pane", 0.2f, 0.32f, 0.38f, 0.8f));
                    for (int k = 0; k < 3; k++) Box("Supply", set, new Vector3(x1 - 0.335f, 1.52f, z - 0.24f + k * 0.24f), new Vector3(0.012f, 0.16f + 0.05f * k, 0.13f), M(k == 0 ? "white" : k == 1 ? "red" : "blue", k == 1 ? 0.62f : k == 0 ? 0.9f : 0.1f, k == 1 ? 0.07f : k == 0 ? 0.9f : 0.3f, k == 1 ? 0.06f : k == 0 ? 0.9f : 0.62f, 0.3f));
                }
                Box("Bench", set, new Vector3(x1 - 0.2f, 0.24f, -0.3f), new Vector3(0.38f, 0.48f, 2.6f), M("cabinet", 0.55f, 0.6f, 0.64f, 0.5f));
                Can("Oxygen", set, new Vector3(x1 - 0.2f, 0.62f, 1.55f), 0.18f, 1.1f, M("green", 0.08f, 0.42f, 0.2f, 0.5f));
            }
            // the stretcher
            float bx = -0.32f;
            if (PropModel.Place("stretcher", set, new Vector3(bx, 0f, 0.05f)) == null)
            {
                Box("Mattress", set, new Vector3(bx, Bed - 0.05f, 0.05f), new Vector3(0.58f, 0.1f, 1.95f), M("sheet", 0.82f, 0.84f, 0.86f, 0.1f));
                Box("Pillow", set, new Vector3(bx, Bed + 0.04f, 0.87f), new Vector3(0.42f, 0.09f, 0.28f), M("white", 0.9f, 0.9f, 0.9f, 0.1f));
                Box("Frame", set, new Vector3(bx, Bed - 0.14f, 0.05f), new Vector3(0.62f, 0.07f, 2.02f), M("yellow", 0.8f, 0.55f, 0.05f, 0.4f));
                foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -0.75f, 0.85f })
                    { Can("Leg", set, new Vector3(bx + s * 0.25f, 0.36f, z), 0.04f, 0.6f, M("steel", 0.4f, 0.42f, 0.45f, 0.6f)); Can("Caster", set, new Vector3(bx + s * 0.25f, 0.06f, z), 0.12f, 0.04f, M("dark", 0.05f, 0.05f, 0.06f, 0.3f), Quaternion.Euler(0f, 0f, 90f)); }
                foreach (float z in new[] { -0.55f, 0.35f }) Box("Strap", set, new Vector3(bx, Bed + 0.005f, z), new Vector3(0.62f, 0.012f, 0.06f), M("dark", 0.05f, 0.05f, 0.06f, 0.3f));
            }
            // the monitor at the head end, turned to the camera
            monitor = new GameObject("Monitor").transform; monitor.SetParent(set, false); monitor.localPosition = new Vector3(0.5f, 1.5f, 1.62f); monitor.localRotation = Quaternion.Euler(0f, 42f, 0f);
            if (Thing("monitor", monitor) == null) Box("Monitor case", monitor, Vector3.zero, new Vector3(0.62f, 0.44f, 0.12f), M("dark", 0.05f, 0.05f, 0.06f, 0.3f));
            screen = Glow("screen", new Color(0.01f, 0.05f, 0.04f)); Box("Monitor screen", monitor, new Vector3(0f, 0.01f, -0.065f), new Vector3(0.54f, 0.35f, 0.01f), screen);
            trace = Line("Trace", monitor, new Color(0.3f, 3.2f, 1.1f), 0.012f);
            if (!pics) { Lamp(new Vector3(-0.1f, h - 0.1f, -0.7f), 3.4f, new Color(0.92f, 0.97f, 1f)); Lamp(new Vector3(-0.1f, h - 0.1f, 0.9f), 3.4f, new Color(0.92f, 0.97f, 1f)); }
            flash = Spot(new Vector3(-0.6f, 1.5f, -2.6f), new Color(1f, 0.1f, 0.08f), 5f);

            var him = Extra(0, "Patient", new Vector3(bx, 0f, -0.82f), 0f); him.Lie = Bed + 0.1f;
            Me = new StageActor(set, "Medic", view.Player.transform, new Vector3(0.34f, 0f, 0.2f), -90f);
            if (pics) FitRig(bx);
            // the things he works with, each shown when its step comes
            wound = Thing("pad", set, new Vector3(bx, Bed + 0.222f, 0.18f), Quaternion.Euler(0f, 8f, 0f)) ?? Box("Wound", set, new Vector3(bx, Bed + 0.25f, 0.18f), new Vector3(0.13f, 0.02f, 0.17f), M("blood", 0.36f, 0.01f, 0.01f, 0.6f));
            bandage = Thing("wrap", set, new Vector3(bx, Bed + 0.12f, 0.18f)) ?? Can("Bandage", set, new Vector3(bx, Bed + 0.12f, 0.18f), 0.3f, 0.06f, M("white", 0.9f, 0.9f, 0.9f, 0.1f), Quaternion.Euler(90f, 0f, 0f));
            roll = Thing("gauze", set, Vector3.zero, Quaternion.Euler(0f, 90f, 0f)); if (roll != null) roll.gameObject.SetActive(false);
            splint = BuildSplint(bx);
            bag = BuildBag();
            var fixAt = new[] { "Glucose", "Cold pack", "Pillow" }; fixes = new Transform[3];
            for (int i = 0; i < 3; i++) fixes[i] = Choice(i, fixAt[i]);
            inRight = Paddle(); inLeft = Paddle(); cordR = Line("Paddle cord", set, new Color(0.03f, 0.03f, 0.035f), 0.012f); cordL = Line("Paddle cord", set, new Color(0.03f, 0.03f, 0.035f), 0.012f);
            foreach (var t in new[] { wound, bandage, splint, bag, inRight, inLeft }) t.gameObject.SetActive(false);
            foreach (var t in fixes) t.gameObject.SetActive(false);
            Look(new Vector3(-2.5f, 1.85f, -1.0f), new Vector3(0f, 1.0f, 0.15f), 46f);
        }

        Transform Paddle()
        {
            var p = new GameObject("Paddle").transform; p.SetParent(set, false); if (Thing("paddle", p) != null) return p;
            Box("Plate", p, new Vector3(0f, -0.05f, 0.02f), new Vector3(0.1f, 0.03f, 0.13f), M("steel", 0.4f, 0.42f, 0.45f, 0.6f)); Box("Grip", p, new Vector3(0f, 0f, 0.02f), new Vector3(0.05f, 0.07f, 0.12f), M("dark", 0.05f, 0.05f, 0.06f, 0.3f));
            return p;
        }

        void PlayRig()
        {
            var v = view; var him = Others[0]; float bx = -0.32f, top = Bed + 0.26f, k = v.K, push = Push(); bool on = v.Working && holdT <= 0f, done = holdT > 0f;
            int inj = v.Act; pointAt = null;
            Vector3 chestAt = new Vector3(bx, top, 0.42f), belly = new Vector3(bx, top, 0.18f), face = new Vector3(bx, top + 0.02f, 0.86f), shin = new Vector3(bx + 0.12f, Bed + 0.2f, -0.5f);
            float z = inj == Sim.Jobs.Injury.BrokenLeg ? -0.35f : inj == Sim.Jobs.Injury.NotBreathing && v.Step > 0 ? 0.6f : 0.25f;
            Me.At = Vector3.MoveTowards(Me.At, new Vector3(0.34f, 0f, z), 1.2f * dt); Me.Turn(-90f, dt);
            Me.Lean = 26f; Me.Crouch = 0.05f; Me.Nod = 16f; Me.Left = Me.Right = null; him.At.y = 0f;
            // his arms lie along him on the mattress
            him.Right = new Vector3(bx - 0.25f, Bed + 0.13f, 0f); him.Left = new Vector3(bx + 0.25f, Bed + 0.13f, 0f);
            bool pads = inj == Sim.Jobs.Injury.Cardiac && !done; padsIn = pads; padsFace = pads && v.Step == 0; if (roll != null) roll.gameObject.SetActive(inj == Sim.Jobs.Injury.Bleeding && v.Step > 0 && !done); inRight.gameObject.SetActive(pads); inLeft.gameObject.SetActive(pads);
            bag.gameObject.SetActive(inj == Sim.Jobs.Injury.NotBreathing && v.Step > 0 && !done);
            if (done) { Me.Lean = 12f; Me.Nod = 8f; Me.Left = chestAt + new Vector3(0.1f, 0.02f, 0.05f); Me.Right = chestAt + new Vector3(0.12f, 0.02f, 0.3f); him.At.y = good ? 0f : -0.01f; }
            else switch (inj)
            {
                case Sim.Jobs.Injury.Bleeding:
                    wound.gameObject.SetActive(true);
                    if (v.Step == 0)
                    {
                        // both hands on the wound, his weight over them
                        float d = on ? -0.03f + Mathf.Sin(age * 9f) * 0.004f : 0.1f; Me.Lean = on ? 34f : 24f;
                        Me.Right = belly + new Vector3(0.09f, d - 0.03f, 0.03f); Me.Left = belly + new Vector3(0.1f, d + 0.01f, -0.03f);
                    }
                    else
                    {
                        // round and round with the roll, a turn a tap
                        float a = (taps + Mathf.Clamp01((age - tapAt) / 0.3f)) * Mathf.PI * 2f; if (tapAt < 0f) a = 0f;
                        bandage.gameObject.SetActive(v.Choice > 0); wound.gameObject.SetActive(v.Choice < 2);
                        if (roll != null) { float much = Mathf.Clamp01(v.Choice / (float)Sim.Jobs.TraumaCase.WrapTaps); bandage.localScale = new Vector3(1f + 0.02f * much, 1f + 0.03f * much, 0.35f + 0.75f * much); }
                        Me.Right = belly + new Vector3(0.05f + Mathf.Sin(a) * 0.16f, 0.06f + Mathf.Cos(a) * 0.06f, 0f); Me.Left = belly + new Vector3(0.14f, 0.0f, 0.13f);
                    }
                    break;
                case Sim.Jobs.Injury.NotBreathing:
                    if (v.Step == 0)
                    {
                        // CPR: arms straight over the breastbone, down on each push
                        Me.Lean = 36f + push * 9f; Me.Crouch = 0.04f + push * 0.04f; float d = 0.02f - push * 0.07f;
                        Me.Right = chestAt + new Vector3(0f, d + 0.03f, 0f); Me.Left = chestAt + new Vector3(0.01f, d, 0.01f); him.At.y = -push * 0.02f;
                    }
                    else
                    {
                        float sq = on ? Mathf.Clamp01(k) : 0f; if (him.Posed) face = set.InverseTransformPoint(him.Head) + new Vector3(0f, 0.125f, 0.055f);   // his mouth
                        bag.localPosition = face; Me.Lean = 34f; squeeze.localScale = new Vector3(1f, 1f - 0.45f * sq, 1f - 0.3f * sq);
                        // one hand holds the mask down, the other squeezes the bag
                        Me.Left = face + new Vector3(0.1f, 0.07f, -0.03f); Me.Right = face + new Vector3(0.21f, 0.12f - 0.02f * sq, 0.06f); him.At.y = sq * 0.015f;
                    }
                    break;
                case Sim.Jobs.Injury.BrokenLeg:
                    if (v.Step == 0)
                    {
                        // held open just over the shin by its two ends, down onto it, and the straps done up
                        splint.gameObject.SetActive(true); float down = on ? Mathf.SmoothStep(0f, 1f, k * 1.6f) : 0f; splintUp = down >= 1f ? Vector3.zero : new Vector3(0.02f, 0.085f, 0f) * (1f - down);
                        var leg = Shin(him, out _) + splintUp; Me.Lean = 30f; Me.Crouch = 0.1f; float tug = down >= 1f ? 0.02f * Mathf.Sin(age * 7f) : 0f;
                        Me.Right = leg + new Vector3(0.13f, 0.055f + tug, 0.13f); Me.Left = leg + new Vector3(0.13f, 0.055f - tug, -0.13f);
                    }
                    else
                    {
                        // the lift: slow and level
                        splint.gameObject.SetActive(true); float up = on ? 0.13f * Mathf.SmoothStep(0f, 1f, k) : 0f; him.At.y = up; splintUp = Vector3.zero;
                        Me.Crouch = 0.14f - up * 0.8f; Me.Lean = 30f; Me.Right = new Vector3(bx + 0.16f, Bed + 0.06f + up, 0.1f); Me.Left = new Vector3(bx + 0.16f, Bed + 0.06f + up, -0.6f);
                    }
                    break;
                case Sim.Jobs.Injury.Cardiac:
                {
                    // paddles rubbed together while they charge, then on his chest, and he jumps
                    bool charge = v.Step == 0; float rub = charge && on ? Mathf.Sin(age * 22f) * 0.03f : 0f, shock = Push(0.35f);
                    Vector3 r = charge ? new Vector3(0.02f, top + 0.3f, 0.3f + rub) : chestAt + new Vector3(0.08f, -0.005f, -0.1f), l = charge ? new Vector3(0.02f, top + 0.3f, 0.42f - rub) : chestAt + new Vector3(0.06f, -0.005f, 0.16f);
                    Me.Right = r; Me.Left = l; Me.Lean = charge ? 14f : 30f; him.At.y = shock * 0.09f;
                    if (v.Tapped && v.Beat) { CombatFx.Sparks(set.TransformPoint(chestAt + Vector3.up * 0.06f), 10); shake = 0.02f; }
                    break;
                }
                default:
                    if (v.Step == 0) { Me.Right = face + new Vector3(0.09f, -0.03f, -0.13f); Me.Left = new Vector3(bx + 0.2f, Bed + 0.12f, 0.2f); }
                    else
                    {
                        for (int i = 0; i < 3; i++) { fixes[i].gameObject.SetActive(i == v.Choice); }
                        Me.Lean = 18f; Me.Right = new Vector3(0.05f, top + 0.18f + Mathf.Sin(age * 4f) * 0.006f, 0.45f); Me.Left = new Vector3(bx + 0.2f, Bed + 0.12f, 0.2f);
                        if (v.Choice == 2) { Me.Right = new Vector3(0.0f, top + 0.16f, 0.62f); Me.Left = new Vector3(0.0f, top + 0.16f, 0.24f); }
                        // a seizure shakes him until it is dealt with
                        if (v.Health >= 0f) him.At.x = bx + Mathf.Sin(age * 31f) * 0.006f;
                    }
                    break;
            }
            if (done) { foreach (var f in fixes) f.gameObject.SetActive(false); him.At.x = bx; }
            Trace(inj, v.Beat, done); if (rigPics) SwayRig();
            flash.intensity = 5f * (Mathf.Repeat(age, 0.9f) < 0.45f ? 1f : 0f); flash.color = Mathf.Repeat(age, 1.8f) < 0.9f ? new Color(1f, 0.1f, 0.08f) : new Color(0.1f, 0.25f, 1f);
            var at = inj == Sim.Jobs.Injury.BrokenLeg ? new Vector3(-0.05f, 0.95f, -0.15f) : new Vector3(0f, 1.02f, 0.25f);
            if (done) Look(new Vector3(-2.6f, 1.75f, -0.5f), new Vector3(-0.05f, 1.05f, 0.2f), 50f);
            else Look(new Vector3(-2.35f, 1.8f, -0.95f + Mathf.Sin(age * 0.25f) * 0.2f), at, 46f);
        }

        /// <summary>His heart on the monitor: a beat to push on, a flat line, or the wild one the paddles are for.</summary>
        void Trace(int inj, bool beat, bool done)
        {
            const int n = 60; trace.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float u = i / (n - 1f), p = u * 3f + age * 0.9f, f = Mathf.Repeat(p, 1f), y;
                float pulse = f < 0.06f ? f / 0.06f : f < 0.12f ? 1f - (f - 0.06f) / 0.04f : f < 0.17f ? -0.5f + (f - 0.12f) * 10f : 0f;
                if (done) y = good ? pulse * 0.11f : 0f;
                else if (inj == Sim.Jobs.Injury.Cardiac) y = beat && view.Step > 0 ? 0.07f * Mathf.Sin(p * 26f) * (0.6f + 0.4f * Mathf.Sin(p * 7f)) : 0.012f * Mathf.Sin(p * 9f);
                else if (inj == Sim.Jobs.Injury.NotBreathing) y = beat ? pulse * 0.12f : pulse * 0.03f;
                else y = pulse * Mathf.Lerp(0.04f, 0.1f, Mathf.Clamp01(view.Health));
                trace.SetPosition(i, new Vector3((u - 0.5f) * 0.5f, 0.02f + y, -0.075f));
            }
            bool lit = beat && !done && (inj == Sim.Jobs.Injury.NotBreathing && view.Step == 0 || inj == Sim.Jobs.Injury.Cardiac && view.Step > 0);
            screen.SetColor("_EmissionColor", lit ? new Color(0.05f, 0.5f, 0.2f) : new Color(0.01f, 0.05f, 0.04f));
        }

        // ---------------------------------------------------------------- a car's cabin: the cab, a Ryde, and a stop at the window

        const float CarFloor = 0.3f, SeatTop = 0.62f;
        Transform cash, tablet, meterLight; Light red, blue;

        void BuildCabin(bool stop)
        {
            var paint = stop ? M("paint", 0.16f, 0.2f, 0.28f, 0.6f) : view.Act == 0 ? M("cabpaint", 0.82f, 0.58f, 0.06f, 0.6f) : M("ownpaint", 0.18f, 0.05f, 0.06f, 0.6f);
            var trim = M("trim", 0.09f, 0.09f, 0.1f, 0.25f); var cloth = M("cloth", 0.2f, 0.17f, 0.15f, 0.1f); var head = M("headliner", 0.42f, 0.4f, 0.37f, 0.05f);
            float hw = 0.8f, belt = 0.98f, roof = 1.56f;
            int first = set.childCount; bool pictured = stop && BuildStreetPlate(true, -2.5f); if (!pictured) Street(stop);
            Box("Car floor", set, new Vector3(0f, CarFloor - 0.03f, 0f), new Vector3(hw * 2f, 0.06f, 3f), trim);
            Box("Roof skin", set, new Vector3(0f, roof + 0.03f, -0.25f), new Vector3(hw * 1.86f, 0.05f, 1.7f), paint); Box("Headliner", set, new Vector3(0f, roof, -0.25f), new Vector3(hw * 1.8f, 0.02f, 1.66f), head);
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Door", set, new Vector3(s * hw, (CarFloor + belt) * 0.5f, -0.1f), new Vector3(0.08f, belt - CarFloor, 2.4f), paint);
                Box("Door card", set, new Vector3(s * (hw - 0.05f), (CarFloor + belt) * 0.5f, -0.1f), new Vector3(0.03f, belt - CarFloor - 0.06f, 2.3f), trim);
                Box("Pillar B", set, new Vector3(s * (hw - 0.03f), (belt + roof) * 0.5f, -0.36f), new Vector3(0.06f, roof - belt, 0.1f), trim);
                Box("Pillar C", set, new Vector3(s * (hw - 0.05f), (belt + roof) * 0.5f, -1.12f), new Vector3(0.07f, roof - belt + 0.1f, 0.14f), trim, Quaternion.Euler(24f, 0f, 0f));
                Box("Pillar A", set, new Vector3(s * (hw - 0.05f), (belt + roof) * 0.5f, 0.8f), new Vector3(0.05f, roof - belt + 0.16f, 0.06f), trim, Quaternion.Euler(-38f, 0f, 0f));
                Box("Rail", set, new Vector3(s * (hw - 0.03f), roof - 0.03f, -0.25f), new Vector3(0.07f, 0.06f, 1.7f), trim);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Seat", set, new Vector3(s * 0.38f, SeatTop - 0.14f, 0.06f), new Vector3(0.52f, 0.2f, 0.52f), cloth);
                // the empty front seat is a low one, so the camera on the dash sees who is in the back
                bool low = s > 0f && !stop;
                Box("Seat back", set, new Vector3(s * 0.38f, SeatTop + (low ? 0.08f : 0.22f), -0.26f), new Vector3(0.5f, low ? 0.32f : 0.58f, 0.13f), cloth, Quaternion.Euler(-10f, 0f, 0f));
                if (!low) Box("Headrest", set, new Vector3(s * 0.38f, SeatTop + 0.6f, -0.33f), new Vector3(0.24f, 0.15f, 0.09f), cloth);
            }
            Box("Back bench", set, new Vector3(0f, SeatTop - 0.14f, -0.98f), new Vector3(1.4f, 0.2f, 0.5f), cloth); Box("Back rest", set, new Vector3(0f, SeatTop + 0.2f, -1.27f), new Vector3(1.4f, 0.6f, 0.13f), cloth, Quaternion.Euler(-12f, 0f, 0f));
            Box("Parcel shelf", set, new Vector3(0f, belt, -1.45f), new Vector3(1.5f, 0.04f, 0.3f), trim);
            Box("Dash", set, new Vector3(0f, 0.86f, 0.98f), new Vector3(1.5f, 0.2f, 0.34f), trim); Box("Cowl", set, new Vector3(-0.38f, 0.98f, 0.92f), new Vector3(0.4f, 0.07f, 0.2f), trim);
            Box("Hood", set, new Vector3(0f, 0.9f, 1.85f), new Vector3(1.5f, 0.06f, 1.4f), paint);
            Ring(new Vector3(-0.38f, 0.93f, 0.68f), 0.18f, trim);
            if (pictured) stopInside = Gather("Inside", first);
            var him = Extra(0, stop ? "Driver" : "Passenger", Vector3.zero, 0f);
            cash = Notes(stop); cash.gameObject.SetActive(false);
            if (stop)
            {
                // the driver at the wheel, the officer bent to his window, the patrol car's lights behind
                him.At = new Vector3(-0.38f, CarFloor, 0.02f); him.Seat = SeatTop - CarFloor + 0.06f;
                Me = new StageActor(set, "Officer", view.Player.transform, new Vector3(-1.75f, 0f, -0.05f), 90f);
                tablet = Reader();
                inRight = new GameObject("Flashlight").transform; inRight.SetParent(set, false); if (Thing("torch", inRight) == null) Can("Torch", inRight, new Vector3(0f, 0f, 0.07f), 0.04f, 0.2f, M("dark", 0.05f, 0.05f, 0.06f, 0.3f), Quaternion.Euler(90f, 0f, 0f));
                flash = Spot(Vector3.zero, new Color(1f, 0.95f, 0.82f), 0.8f); flash.transform.SetParent(inRight, false); flash.transform.localPosition = new Vector3(0f, 0f, 0.25f); flash.range = 2.2f;
                red = Spot(new Vector3(-1.4f, 1.5f, -3.4f), new Color(1f, 0.08f, 0.06f), 8f); blue = Spot(new Vector3(0.6f, 1.5f, -3.4f), new Color(0.1f, 0.25f, 1f), 8f);
                Lamp(new Vector3(0.25f, roof - 0.06f, 0.1f), 0.55f, new Color(1f, 0.86f, 0.66f), false); Spot(new Vector3(-2.3f, 2.6f, 1.2f), new Color(1f, 0.82f, 0.6f), 5f);
                if (pictured) { StreetLight(0f, true, true); StopShade(Vector3.zero, 1.6f, 4.4f); BuildStopOutside(); ChopRoom.Shade(ref streetSoft, made, Me.Root, Vector3.zero, new Vector2(0.95f, 0.95f), 0.75f); OpenStop(); }
                Look(new Vector3(0.62f, 1.3f, 0.98f), new Vector3(-0.75f, 1.12f, -0.02f), 58f);
            }
            else
            {
                him.At = new Vector3(0.36f, CarFloor, -0.92f); him.Seat = SeatTop - CarFloor + 0.06f;
                Me = new StageActor(set, "Driver", view.Player.transform, new Vector3(-0.38f, CarFloor, 0.02f), 0f) { Seat = SeatTop - CarFloor + 0.06f };
                Box("Meter", set, new Vector3(0.02f, 1.02f, 0.86f), new Vector3(0.2f, 0.1f, 0.1f), M("dark", 0.05f, 0.05f, 0.06f, 0.3f)); hot = Glow("meter", new Color(0.4f, 0.05f, 0.03f)); Box("Meter face", set, new Vector3(0.02f, 1.02f, 0.805f), new Vector3(0.17f, 0.06f, 0.01f), hot);
                Lamp(new Vector3(0.05f, roof - 0.06f, -0.15f), 0.75f, new Color(1f, 0.88f, 0.7f), false); Spot(new Vector3(0.1f, 1.35f, 1.35f), new Color(1f, 0.86f, 0.68f), 0.9f);
                Look(new Vector3(0.28f, 1.36f, 1.42f), new Vector3(-0.03f, 1.08f, -0.5f), 54f);
            }
        }

        /// <summary>The block outside the glass: a road, dark fronts with lit windows, and the sky as it is in town now.</summary>
        void Street(bool stop)
        {
            Color sky = RenderSettings.ambientSkyColor; float lum = Mathf.Clamp(sky.r * 0.3f + sky.g * 0.6f + sky.b * 0.1f, 0f, 1f);
            var road = M("road", 0.13f, 0.13f, 0.14f, 0.3f); var walk = M("walk", 0.34f, 0.33f, 0.32f, 0.1f); var front = M("front", 0.2f, 0.15f, 0.13f, 0.05f);
            Box("Road", set, new Vector3(0f, -0.05f, 0f), new Vector3(9f, 0.1f, 26f), road);
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Walk", set, new Vector3(s * 6.5f, 0.02f, 0f), new Vector3(4f, 0.2f, 26f), walk);
                Box("Front", set, new Vector3(s * 8f, 3f, 0f), new Vector3(0.4f, 6f, 26f), front);
                for (int i = 0; i < 12; i++)
                {
                    bool lit = (i * 7 + (s > 0f ? 3 : 0)) % 3 != 0;
                    Box("Lit window", set, new Vector3(s * 7.78f, 1.6f + 1.9f * (i % 2), -11f + i * 1.9f), new Vector3(0.04f, 1f, 0.9f), lit ? Glow("window" + i % 3, i % 3 == 0 ? new Color(1.1f, 0.8f, 0.4f) : i % 3 == 1 ? new Color(0.8f, 0.7f, 0.5f) : new Color(0.3f, 0.5f, 0.7f)) : M("glass", 0.04f, 0.06f, 0.09f, 0.8f));
                }
            }
            foreach (float s in new[] { -1f, 1f }) Box("Sky", set, new Vector3(0f, 5f, s * 13f), new Vector3(17f, 11f, 0.1f), Glow("sky", new Color(sky.r, sky.g, sky.b) * Mathf.Lerp(0.5f, 0.9f, lum)));
            Box("Sky over", set, new Vector3(0f, 6.4f, 0f), new Vector3(17f, 0.1f, 26f), Glow("sky", Color.black));
            for (int i = 0; i < 4; i++) { float z = -9f + i * 5f; if (stop && i == 1) continue; Can("Lamp post", set, new Vector3(5f, 1.8f, z), 0.1f, 3.6f, M("dark", 0.05f, 0.05f, 0.06f, 0.3f)); Shape(PrimitiveType.Sphere, "Lamp globe", set, new Vector3(5f, 3.7f, z), Vector3.one * 0.34f, Glow("globe", new Color(2.6f, 1.9f, 1.1f))); }
            if (stop) { Box("Patrol car", set, new Vector3(-0.3f, 0.75f, -5f), new Vector3(1.8f, 0.8f, 2.4f), M("white", 0.9f, 0.9f, 0.9f, 0.1f)); foreach (float s in new[] { -1f, 1f }) Shape(PrimitiveType.Sphere, "Headlight", set, new Vector3(-0.3f + s * 0.65f, 0.8f, -3.78f), Vector3.one * 0.2f, Glow("beam", new Color(3f, 2.8f, 2.3f))); }
        }

        void PlayWindow()
        {
            var v = view; var him = Others[0]; bool on = v.Working && holdT <= 0f, done = holdT > 0f; float w = Mathf.Sin(age * 5f);
            if (stopOut) { PlayStopOutside(); return; }
            him.Left = new Vector3(-0.5f, 1.04f, 0.6f); him.Right = new Vector3(-0.26f, 1.04f, 0.6f); him.Look = -55f + Mathf.Sin(age * 0.8f) * 8f; him.Lean = 4f; him.Nod = 0f;
            // walks up to the window, bends to it
            bool there = Me.Go(new Vector3(-1.32f, 0f, 0.06f), 1.3f, dt); if (there) Me.Turn(90f, dt);
            Me.Lean = there ? 27f : 0f; Me.Crouch = there ? 0.2f : 0f; Me.Nod = 4f; Me.Left = null; Me.Right = null; pointAt = new Vector3(-0.35f, 0.95f, 0.05f);
            Me.Right = there ? new Vector3(-0.98f, 1.36f, 0.34f) : (Vector3?)null;
            tablet.gameObject.SetActive(v.Step == 0 && !done);
            if (v.Step == 0 && !done) { var at = new Vector3(-0.93f, 1.1f, -0.14f); Me.Left = there ? at : (Vector3?)null; tablet.localPosition = there ? at + new Vector3(0.02f, 0.08f, 0f) : Me.At + new Vector3(0.2f, 1.1f, -0.2f); hot.SetColor("_EmissionColor", on ? new Color(0.1f, 0.7f, 1f) * (1f + 0.8f * w) : new Color(0.05f, 0.25f, 0.35f)); }
            else if (v.Step == 1 && !done) { Me.Left = new Vector3(-0.86f, 1.02f, -0.2f); if (v.Act == Sim.Jobs.Plate.Contraband) him.Look = Mathf.Sin(age * 2.2f) * 30f; }
            else if (!done)
            {
                // hands up while the torch goes over the car
                him.Left = new Vector3(-0.62f, 1.36f, 0.3f); him.Right = new Vector3(-0.14f, 1.36f, 0.3f); him.Look = -20f;
                Me.Right = new Vector3(-0.72f, 1.18f, 0.3f); Me.Lean = 34f; pointAt = new Vector3(-0.1f + Mathf.Sin(age * 2.4f) * 0.4f, 0.5f, 0.1f + Mathf.Cos(age * 1.7f) * 0.4f);
            }
            if (done)
            {
                if (good && (v.Act == Sim.Jobs.Plate.Warrant || v.Act == Sim.Jobs.Plate.Contraband)) { him.Left = new Vector3(-0.56f, 1.38f, 0.26f); him.Right = new Vector3(-0.18f, 1.38f, 0.26f); him.Nod = 22f; Me.Left = new Vector3(-0.66f, 1.12f, -0.02f); }
                else if (good) { him.Right = new Vector3(-0.72f, 1.12f, 0.28f); Me.Left = new Vector3(-0.84f, 1.14f, 0.2f); cash.gameObject.SetActive(true); cash.localPosition = new Vector3(-0.78f, 1.15f, 0.25f); cash.GetComponent<Renderer>().sharedMaterial = M("white", 0.9f, 0.9f, 0.9f, 0.1f); him.Nod = 10f; }
                else { him.Look = 0f; Me.Lean = 6f; Me.Crouch = 0f; Me.Go(new Vector3(-1.7f, 0f, 0.06f), 0.8f, dt); Me.Turn(90f, dt * 2f); }
            }
            float f = Mathf.Repeat(age, 0.7f); red.intensity = f < 0.35f ? 8f : 0.4f; blue.intensity = f >= 0.35f ? 8f : 0.4f;
            Look(new Vector3(0.62f - 0.06f * Mathf.Sin(age * 0.3f), 1.3f, 0.98f), v.Step == 2 && !done ? new Vector3(-0.6f, 1.08f, 0.02f) : new Vector3(-0.75f, 1.14f, -0.02f), 56f);
        }

        /// <summary>Act 0 a cab, 1 his own car; Step 0 getting in, 1 paying at the end; Choice the stars; Beat for a nervous fare.</summary>
        void PlayCab()
        {
            var v = view; var him = Others[0]; float t = age; if (ride != 0) { PlayCabRide(); return; }
            Me.Left = new Vector3(-0.52f, 1.02f, 0.58f); Me.Right = new Vector3(-0.24f, 1.02f, 0.58f); Me.Lean = 2f; him.Lean = 6f; him.Left = him.Right = null; him.Look = -14f; him.Nod = 0f;
            // a look back at who got in, then the meter
            Me.Look = Mathf.Lerp(0f, 58f, Bump(t, 0.5f, 2.1f)); Me.Twist = Mathf.Lerp(0f, 14f, Bump(t, 0.5f, 2.1f));
            if (v.Step == 0)
            {
                float slide = Mathf.SmoothStep(0f, 1f, t / 0.8f); him.At.x = Mathf.Lerp(0.62f, 0.34f, slide); him.At.y = CarFloor;
                him.Lean = Mathf.Lerp(26f, 6f, slide) + 12f * Bump(t, 1f, 2.4f); him.Right = Bump(t, 0.9f, 2.4f) > 0.05f ? new Vector3(0.42f, 1.18f + 0.05f * Mathf.Sin(t * 9f), -0.42f) : (Vector3?)null;
                if (t > 2.2f) { Me.Right = new Vector3(0.0f, 1.03f, 0.72f); hot.SetColor("_EmissionColor", t > 2.45f ? new Color(3.2f, 0.45f, 0.12f) : new Color(0.4f, 0.05f, 0.03f)); }
            }
            else
            {
                hot.SetColor("_EmissionColor", new Color(3.2f, 0.45f, 0.12f) * (Mathf.Repeat(t, 0.5f) < 0.3f ? 1f : 0.3f));
                // he leans up between the seats with the money, the driver turns and takes it
                float give = Bump(t, 0.35f, 2.6f); him.Lean = 6f + 22f * give; var hand = Vector3.Lerp(new Vector3(0.3f, 0.95f, -0.6f), new Vector3(0.03f, 1.1f, -0.26f), give); him.Left = hand;
                bool took = t > 1.5f; if (t > 0.6f && t < 2.5f) Me.Right = took ? Vector3.Lerp(new Vector3(-0.02f, 1.1f, -0.12f), new Vector3(-0.2f, 0.95f, 0.36f), (t - 1.5f) / 0.7f) : new Vector3(-0.02f, 1.1f, -0.12f);
                cash.gameObject.SetActive(t > 0.4f && t < 2.5f); cashIn = took ? Me : him;
                him.Nod = v.Choice >= 4 ? 8f * Mathf.Sin(t * 5f) * Bump(t, 1.4f, 2.6f) : 0f; if (v.Choice < 4 && t > 1.6f) him.Look = 26f * Mathf.Sin((t - 1.6f) * 6f) * Mathf.Exp(-(t - 1.6f));
            }
            Look(new Vector3(0.28f + 0.05f * Mathf.Sin(age * 0.4f), 1.36f, 1.42f - Mathf.Min(0.14f, age * 0.04f)), new Vector3(-0.03f, 1.1f, -0.5f), 54f);
        }

        /// <summary>Up between a and b, and back down.</summary>
        static float Bump(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, (t - a) / 0.35f) * (1f - Mathf.SmoothStep(0f, 1f, (t - b) / 0.35f));

        // ---------------------------------------------------------------- the bus

        // The front of the bus from over the windshield: the driver on the camera's right, the door on its left, the aisle back.
        void BuildBus()
        {
            Street(false);
            var side = M("busside", 0.16f, 0.36f, 0.5f, 0.5f); var inner = M("panel", 0.72f, 0.75f, 0.77f, 0.3f); var trim = M("trim", 0.09f, 0.09f, 0.1f, 0.25f); var seat = M("busseat", 0.1f, 0.24f, 0.46f, 0.15f); var pole = M("pole", 0.85f, 0.62f, 0.08f, 0.5f);
            float hw = 1.22f, fl = 0.45f, roof = 2.6f, back = -5.6f, nose = 2.0f, len = nose - back, mid = (nose + back) * 0.5f;
            Box("Bus floor", set, new Vector3(0f, fl - 0.04f, mid), new Vector3(hw * 2f, 0.08f, len), M("floor", 0.3f, 0.33f, 0.36f, 0.4f)); Box("Bus roof", set, new Vector3(0f, roof, mid), new Vector3(hw * 2f, 0.06f, len), inner);
            Box("Back wall", set, new Vector3(0f, (fl + roof) * 0.5f, back), new Vector3(hw * 2f, roof - fl, 0.06f), inner);
            foreach (float s in new[] { -1f, 1f })
            {
                // the door gap is on the right, just behind the nose
                float to = s > 0f ? 0.35f : nose, l = to - back, c = (to + back) * 0.5f;
                Box("Side low", set, new Vector3(s * hw, fl + 0.4f, c), new Vector3(0.06f, 0.8f, l), side); Box("Side high", set, new Vector3(s * hw, roof - 0.18f, c), new Vector3(0.06f, 0.36f, l), inner);
                for (float z = back + 0.6f; z < to; z += 1.25f) Box("Window post", set, new Vector3(s * hw, (fl + 0.8f + roof) * 0.5f, z), new Vector3(0.06f, roof - fl - 0.8f, 0.09f), trim);
                for (int i = 0; i < 5; i++)
                {
                    float z = -1.1f - i * 0.92f;
                    Box("Seat", set, new Vector3(s * 0.78f, fl + 0.42f, z), new Vector3(0.76f, 0.1f, 0.44f), seat); Box("Seat back", set, new Vector3(s * 0.78f, fl + 0.75f, z - 0.22f), new Vector3(0.76f, 0.62f, 0.07f), seat, Quaternion.Euler(-6f, 0f, 0f));
                }
                Can("Rail", set, new Vector3(s * 0.42f, roof - 0.25f, back * 0.5f), 0.035f, -back - 0.3f, pole, Quaternion.Euler(90f, 0f, 0f));
                for (int i = 0; i < 3; i++) Can("Pole", set, new Vector3(s * 0.42f, (fl + roof) * 0.5f, -0.62f - i * 1.84f), 0.035f, roof - fl, pole);
            }
            // the door leaves folded open, the step, the fare box
            foreach (float z in new[] { 0.4f, 1.5f }) Box("Door leaf", set, new Vector3(hw + 0.18f, 1.45f, z), new Vector3(0.36f, 2f, 0.04f), M("pane", 0.2f, 0.32f, 0.38f, 0.8f));
            Box("Step", set, new Vector3(hw + 0.2f, 0.2f, 0.95f), new Vector3(0.45f, 0.1f, 1f), trim);
            Box("Fare box", set, new Vector3(-0.08f, fl + 0.5f, 1.0f), new Vector3(0.2f, 1f, 0.2f), trim); hot = Glow("fare", new Color(0.1f, 0.5f, 0.2f)); Box("Fare light", set, new Vector3(-0.08f, fl + 1.02f, 1.0f), new Vector3(0.16f, 0.03f, 0.16f), hot);
            Box("Driver seat", set, new Vector3(-0.72f, fl + 0.4f, 0.62f), new Vector3(0.5f, 0.14f, 0.48f), trim); Box("Driver back", set, new Vector3(-0.72f, fl + 0.82f, 0.36f), new Vector3(0.48f, 0.7f, 0.11f), trim, Quaternion.Euler(-8f, 0f, 0f));
            Ring(new Vector3(-0.72f, fl + 0.78f, 1.28f), 0.24f, trim, 62f); Box("Bus dash", set, new Vector3(-0.72f, fl + 0.5f, 1.62f), new Vector3(0.9f, 0.5f, 0.3f), trim);
            for (int i = 0; i < 3; i++) Lamp(new Vector3(0f, roof - 0.06f, 0.9f - i * 2.1f), 3f, new Color(0.95f, 0.97f, 1f));
            Me = view.Act == 0 ? new StageActor(set, "Driver", view.Player.transform, new Vector3(-0.72f, fl, 0.56f), 0f) { Seat = 0.53f }
                : new StageActor(set, "Driver", view.Player.transform, new Vector3(-0.35f, fl, 0.55f), 70f);
            int n = view.Others != null ? view.Others.Length : 0;
            for (int i = 0; i < n; i++) Extra(i, view.Act == 0 ? "Rider" : "Rowdy", view.Act == 0 ? new Vector3(hw + 0.5f + i * 0.7f, fl, 0.95f) : new Vector3(0.28f, fl, 0.75f), -90f);
            Look(new Vector3(0.1f, 2.15f, 2.7f), new Vector3(0.05f, 1.35f, -0.6f), 56f);
        }

        void PlayBus()
        {
            var v = view; const float fl = 0.45f; if (ride != 0) { PlayBusRide(); return; }
            if (v.Act == 1) { PlayRowdy(fl); return; }
            Me.Left = new Vector3(-0.92f, 1.3f, 1.18f); Me.Right = new Vector3(-0.52f, 1.3f, 1.18f); Me.Lean = 3f;
            float greet = 0f;
            for (int i = 0; i < Others.Count; i++)
            {
                // up the step, a tap on the fare box, and down the aisle to a seat
                var r = Others[i]; float t = age - i * 0.95f; r.Right = null;
                float side = i % 2 == 0 ? 1f : -1f, row = -1.1f - (i + 1) * 0.92f;
                if (t < 0f) { r.At = new Vector3(1.75f + i * 0.5f, fl, 0.95f); continue; }
                if (t < 1.1f) { r.Go(new Vector3(0.36f, 0f, 0.95f), 1.7f, dt); if (r.At.x < 0.6f) r.Turn(-90f, dt); if (t > 0.65f) r.Right = new Vector3(-0.04f, fl + 1.07f, 1.0f); greet = Mathf.Max(greet, Bump(t, 0.1f, 1f)); }
                else if (r.At.z > row + 0.3f) r.Go(new Vector3(0f, 0f, row + 0.25f), 1.5f, dt);
                else if (r.Go(new Vector3(side * 0.6f, 0f, row), 1.2f, dt)) { r.Turn(0f, dt); r.Seat = 0.53f; }
            }
            bool paid = false; for (int i = 0; i < Others.Count; i++) { float t = age - i * 0.95f; if (t > 0.7f && t < 1.15f) paid = true; }
            hot.SetColor("_EmissionColor", paid ? new Color(0.4f, 3f, 0.8f) : new Color(0.05f, 0.25f, 0.1f));
            Me.Look = 62f * greet; Me.Nod = 7f * Mathf.Sin(age * 6f) * greet;
            Look(new Vector3(0.1f, 2.15f, 2.7f - Mathf.Min(0.35f, age * 0.09f)), new Vector3(0.0f, 1.35f, -0.6f), 56f);
        }

        void PlayRowdy(float fl)
        {
            // he shoves him back to the step a bit at a time, and out
            var him = Others.Count > 0 ? Others[0] : null; bool done = holdT > 0f; float k = done ? 1f : view.K;
            float x = done && good ? Mathf.Min(2.4f, 1.15f + holdAge * 1.6f) : Mathf.Lerp(0.28f, 1.15f, k);
            if (him != null)
            {
                him.At = new Vector3(x + (view.Working ? Mathf.Sin(age * 17f) * 0.012f : 0f), x > 1.3f ? 0f : fl, 0.85f); him.Turn(-90f, dt);
                bool swing = !view.Working && !done; him.Lean = view.Working ? -8f : 8f; him.Right = swing ? new Vector3(x - 0.42f, fl + 1.35f + 0.12f * Mathf.Sin(age * 7f), 0.95f) : new Vector3(x - 0.3f, fl + 1.2f, 1.0f); him.Left = new Vector3(x - 0.3f, fl + 1.15f, 0.68f);
            }
            float mx = Mathf.Min(x, 1.15f) - 0.68f; Me.At = new Vector3(mx, fl, 0.85f); Me.Turn(90f, dt); Me.Lean = view.Working ? 20f : 4f;
            if (!done) { Me.Right = new Vector3(mx + 0.52f, fl + 1.22f, 0.72f); Me.Left = new Vector3(mx + 0.52f, fl + 1.22f, 0.98f); }
            else { Me.Right = new Vector3(mx + 0.4f, fl + 1.35f, 0.7f); Me.Left = null; }
            Look(new Vector3(0.15f, 2.0f, 2.75f), new Vector3(0.5f, 1.4f, 0.4f), 52f);
        }

        // ---------------------------------------------------------------- a table and two people: the interview and the back room

        Transform[] cards; Material[] cardMat; Transform[] stacks;

        void BuildTable(bool interview)
        {
            float hx = 2.3f, h = 2.8f, z0 = -2.3f, z1 = 2.1f; float d = z1 - z0, mz = (z0 + z1) * 0.5f;
            var wall = interview ? M("cop wall", 0.32f, 0.38f, 0.4f, 0.08f) : M("back wall", 0.36f, 0.24f, 0.17f, 0.05f); var wood = M("wood", 0.32f, 0.2f, 0.11f, 0.3f); var steel = M("steel", 0.4f, 0.42f, 0.45f, 0.6f); var dark = M("dark", 0.05f, 0.05f, 0.06f, 0.3f);
            Box("Floor", set, new Vector3(0f, -0.04f, mz), new Vector3(hx * 2f, 0.08f, d), M("roomfloor", 0.2f, 0.19f, 0.18f, 0.35f)); Box("Ceiling", set, new Vector3(0f, h, mz), new Vector3(hx * 2f, 0.06f, d), dark);
            foreach (float s in new[] { -1f, 1f }) Box("Wall", set, new Vector3(s * hx, h * 0.5f, mz), new Vector3(0.06f, h, d), wall);
            Box("Far wall", set, new Vector3(0f, h * 0.5f, z1), new Vector3(hx * 2f, h, 0.06f), wall); Box("Near wall", set, new Vector3(0f, h * 0.5f, z0), new Vector3(hx * 2f, h, 0.06f), wall);
            Box("Table", set, new Vector3(0f, 0.74f, 0f), new Vector3(1.5f, 0.05f, 0.8f), interview ? steel : wood);
            foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -0.3f, 0.3f }) Box("Table leg", set, new Vector3(s * 0.66f, 0.36f, z), new Vector3(0.05f, 0.72f, 0.05f), dark);
            Box("Chair", set, new Vector3(0f, 0.44f, 0.86f), new Vector3(0.46f, 0.05f, 0.44f), dark); Box("Chair back", set, new Vector3(0f, 0.78f, 1.09f), new Vector3(0.46f, 0.6f, 0.05f), dark, Quaternion.Euler(8f, 0f, 0f));
            Can("Lamp cord", set, new Vector3(0f, 2.45f, 0f), 0.015f, 0.7f, dark); Can("Lamp shade", set, new Vector3(0f, 2.06f, 0f), 0.44f, 0.14f, dark); Shape(PrimitiveType.Sphere, "Bulb", set, new Vector3(0f, 1.98f, 0f), Vector3.one * 0.12f, Glow("bulb", new Color(4f, 3.3f, 2.2f)));
            Spot(new Vector3(0f, 1.86f, 0f), new Color(1f, 0.86f, 0.62f), 3.4f); Spot(new Vector3(1.6f, 2.3f, -1.5f), new Color(0.6f, 0.75f, 1f), 1.6f);
            var him = Extra(0, interview ? "Suspect" : "Buyer", new Vector3(0f, 0f, 0.8f), 180f); him.Seat = 0.53f;
            if (interview)
            {
                Me = new StageActor(set, "Detective", view.Player.transform, new Vector3(-0.28f, 0f, -0.78f), 8f);
                // the board: three crews, each with its color and its people, and strings to the scene
                Box("Board", set, new Vector3(0f, 1.62f, z1 - 0.05f), new Vector3(3f, 1.15f, 0.04f), wood);
                cards = new Transform[3]; cardMat = new Material[3]; var col = new[] { new Color(0.75f, 0.06f, 0.05f), new Color(0.06f, 0.2f, 0.75f), new Color(0.8f, 0.58f, 0.08f) };
                for (int i = 0; i < 3; i++)
                {
                    float x = -0.98f + i * 0.98f; cardMat[i] = new Material(Lit()) { name = "Crew card " + i }; made.Add(cardMat[i]); cardMat[i].SetColor("_BaseColor", col[i]); cardMat[i].EnableKeyword("_EMISSION");
                    cards[i] = Box("Crew card", set, new Vector3(x, 1.72f, z1 - 0.09f), new Vector3(0.78f, 0.62f, 0.02f), cardMat[i]);
                    for (int k = 0; k < 3; k++) { Box("Photo", set, new Vector3(x - 0.23f + k * 0.23f, 1.74f, z1 - 0.105f), new Vector3(0.18f, 0.24f, 0.01f), M("photo", 0.75f, 0.74f, 0.7f, 0.1f)); Shape(PrimitiveType.Sphere, "Face", set, new Vector3(x - 0.23f + k * 0.23f, 1.76f, z1 - 0.11f), new Vector3(0.09f, 0.11f, 0.01f), M("face", 0.2f, 0.18f, 0.16f, 0.1f)); }
                    Box("Note", set, new Vector3(x, 1.24f, z1 - 0.08f), new Vector3(0.3f, 0.2f, 0.01f), M("white", 0.9f, 0.9f, 0.9f, 0.1f));
                }
                if (Thing("casefile", set, new Vector3(-0.3f, 0.768f, -0.1f)) == null) Box("Case file", set, new Vector3(-0.3f, 0.775f, -0.1f), new Vector3(0.3f, 0.02f, 0.22f), M("folder", 0.7f, 0.55f, 0.3f, 0.1f)); if (Thing("recorder", set, new Vector3(0.45f, 0.783f, 0.05f)) == null) Box("Recorder", set, new Vector3(0.45f, 0.79f, 0.05f), new Vector3(0.16f, 0.05f, 0.1f), dark);
                Box("Mirror", set, new Vector3(-hx + 0.04f, 1.5f, 0.3f), new Vector3(0.02f, 0.9f, 1.9f), M("mirror", 0.1f, 0.13f, 0.15f, 0.9f));
            }
            else
            {
                Me = new StageActor(set, "Crew", view.Player.transform, new Vector3(-0.1f, 0f, -0.86f), 0f) { Seat = 0.53f };
                Box("Chair", set, new Vector3(-0.1f, 0.44f, -0.92f), new Vector3(0.46f, 0.05f, 0.44f), dark);
                stacks = new Transform[6]; for (int i = 0; i < 6; i++) { stacks[i] = Box("Stack", set, new Vector3(-0.42f + 0.17f * (i % 3), 0.775f + 0.045f * (i / 3), -0.14f), new Vector3(0.15f, 0.04f, 0.075f), M("cash", 0.28f, 0.5f, 0.28f, 0.1f)); stacks[i].gameObject.SetActive(false); }
                cash = Box("Cash", set, Vector3.zero, new Vector3(0.15f, 0.04f, 0.075f), M("cash", 0.28f, 0.5f, 0.28f, 0.1f));
                Box("Bag", set, new Vector3(0.5f, 0.88f, 0.1f), new Vector3(0.4f, 0.24f, 0.26f), dark);
                for (int i = 0; i < 3; i++) { Box("Shelf", set, new Vector3(-1.1f + i * 1.1f, 1.45f, z1 - 0.18f), new Vector3(0.95f, 0.04f, 0.3f), wood); for (int k = 0; k < 4; k++) Can("Tin", set, new Vector3(-1.4f + i * 1.1f + k * 0.2f, 1.56f, z1 - 0.18f), 0.13f, 0.16f + 0.05f * ((i + k) % 3), k % 2 == 0 ? M("red", 0.62f, 0.07f, 0.06f, 0.4f) : steel); }
                Shape(PrimitiveType.Sphere, "Neon", set, new Vector3(1.2f, 2.2f, z1 - 0.06f), new Vector3(0.7f, 0.2f, 0.04f), Glow("neon", new Color(2.4f, 0.25f, 0.6f))); Spot(new Vector3(1.2f, 2.1f, z1 - 0.4f), new Color(1f, 0.2f, 0.4f), 1.6f);
            }
        }

        void SeatTwo()
        {
            var him = Extra(0, "Buyer", new Vector3(0f, 0f, 0.8f), 180f); him.Seat = 0.53f;
            Me = new StageActor(set, "Crew", view.Player.transform, new Vector3(-0.1f, 0f, -0.86f), 0f) { Seat = 0.53f };
            Dim(Me, new Color(0.34f, 0.37f, 0.42f)); Dim(him, new Color(0.72f, 0.7f, 0.7f));
            BackRoomCamera();
        }

        void PlayTable(bool interview)
        {
            var v = view; var him = Others[0]; bool done = holdT > 0f;
            if (interview)
            {
                // the detective leans on the table; the board lights the crew he would name if he tapped now
                Me.Lean = 24f; Me.Nod = 0f; Me.Left = new Vector3(-0.5f, 0.82f, -0.28f); Me.Right = new Vector3(0.0f, 0.82f, -0.28f);
                him.Lean = 14f; him.Nod = 10f; him.Look = Mathf.Sin(age * 0.7f) * 16f; him.Left = new Vector3(0.14f, 0.82f, 0.3f); him.Right = new Vector3(-0.1f, 0.82f, 0.3f);
                for (int i = 0; i < 3; i++) { bool lit = i == v.Choice; cardMat[i].SetColor("_EmissionColor", cardMat[i].GetColor("_BaseColor") * (lit ? (plated ? 0.7f : 1.5f) + (done ? 0.8f * Mathf.Sin(age * 12f) : 0f) : 0f)); cards[i].localScale = cardSize * (lit ? 1.12f : 1f); }
                if (done)
                {
                    float slam = Bump(holdAge, 0f, 0.35f); Me.Right = holdAge < 0.6f ? new Vector3(0.05f, 0.82f + 0.3f * (1f - Mathf.Clamp01(holdAge / 0.14f)), -0.1f) : new Vector3(0.0f, 1.22f, -0.12f); if (holdAge < dt * 1.5f) shake = 0.02f; Me.Lean = 24f + 8f * slam;
                    if (good) { him.Nod = 34f; him.Lean = 26f; him.Look = 0f; } else { him.Lean = -8f; him.Nod = -6f; him.Look = 14f * Mathf.Sin(holdAge * 6f); him.Left = new Vector3(0.24f, 0.98f, 0.52f); him.Right = new Vector3(-0.24f, 0.98f, 0.52f); }
                }
                Look(done && !good ? new Vector3(1.1f, 1.5f, -1.15f) : new Vector3(1.55f - Mathf.Min(0.35f, age * 0.03f), 1.62f, -1.75f), new Vector3(-0.08f, 1.22f, 0.75f), 52f);
                return;
            }
            // the back room: he counts it across, a stack at a time (it goes by itself; Use skips it)
            const float each = 0.5f; float t = age - 0.5f; int n = Mathf.Clamp(Mathf.FloorToInt(t / each), 0, 6); float u = Mathf.Repeat(t, each) / each; bool dealing = t > 0f && n < 6;
            for (int i = 0; i < 6; i++) stacks[i].gameObject.SetActive(i < n);
            cash.gameObject.SetActive(dealing);
            if (dealing) { var c = Vector3.Lerp(new Vector3(0.36f, 0.86f, 0.2f), stacks[n].localPosition, Mathf.SmoothStep(0f, 1f, u)); cash.localPosition = c; him.Left = c + new Vector3(0.02f, 0.06f, 0.08f); } else him.Left = new Vector3(0.3f, 0.82f, 0.3f);
            him.Right = new Vector3(-0.14f, 0.82f, 0.34f); him.Lean = 10f; him.Nod = 12f; Me.Lean = 8f; Me.Nod = 14f; Me.Left = new Vector3(-0.44f, 0.82f, -0.3f); Me.Right = n >= 6 ? new Vector3(-0.2f, 0.9f, -0.16f) : new Vector3(0.05f, 0.82f, -0.32f);
            if (n >= 6) { him.Nod = 4f; Me.Nod = 2f + 8f * Mathf.Sin(age * 6f) * Mathf.Exp(-(t - 3f)); }
            if (plated) { BackRoomCamera(); return; }
            Look(new Vector3(1.5f - age * 0.05f, 1.55f, -1.35f), new Vector3(-0.08f, 0.98f, 0.12f), 50f);
        }

        // ---------------------------------------------------------------- SWAT: the door

        Transform door, charge, far; Material led; Light beyond;

        void BuildBreach()
        {
            float hx = 1.35f, h = 2.7f, z0 = -3.6f, dz = 1.7f; var wall = M("hall", 0.36f, 0.34f, 0.29f, 0.08f); var dark = M("dark", 0.05f, 0.05f, 0.06f, 0.3f); var steel = M("steel", 0.4f, 0.42f, 0.45f, 0.6f); var frame = M("frame", 0.2f, 0.12f, 0.08f, 0.2f);
            bool pics = BuildBreachPlates();
            if (!pics)
            {
                Box("Hall floor", set, new Vector3(0f, -0.04f, 0.4f), new Vector3(hx * 2f, 0.08f, 8.2f), M("roomfloor", 0.2f, 0.19f, 0.18f, 0.35f)); Box("Hall ceiling", set, new Vector3(0f, h, -0.9f), new Vector3(hx * 2f, 0.06f, 5.4f), dark);
                foreach (float s in new[] { -1f, 1f })
                {
                    Box("Hall wall", set, new Vector3(s * hx, h * 0.5f, -0.95f), new Vector3(0.08f, h, 5.4f), wall); Box("Hall band", set, new Vector3(s * (hx - 0.045f), 0.55f, -0.95f), new Vector3(0.01f, 1.1f, 5.4f), M("hallband", 0.16f, 0.22f, 0.2f, 0.2f));
                    Box("Door wall", set, new Vector3(s * (hx + 0.55f) * 0.5f, h * 0.5f, dz), new Vector3(hx - 0.55f, h, 0.14f), wall); Box("Door frame", set, new Vector3(s * 0.53f, 1.07f, dz - 0.03f), new Vector3(0.09f, 2.14f, 0.2f), frame);
                }
                Box("Over door", set, new Vector3(0f, (2.14f + h) * 0.5f, dz), new Vector3(1.12f, h - 2.14f, 0.14f), wall); Box("Hall end", set, new Vector3(0f, h * 0.5f, z0), new Vector3(hx * 2f, h, 0.08f), wall);
                door = new GameObject("Door").transform; door.SetParent(set, false); door.localPosition = new Vector3(0f, 1.05f, dz - 0.02f);
                Box("Door slab", door, Vector3.zero, new Vector3(0.98f, 2.08f, 0.07f), M("doorgreen", 0.16f, 0.24f, 0.2f, 0.3f)); foreach (float y in new[] { -0.45f, 0.5f }) Box("Door panel", door, new Vector3(0f, y, -0.04f), new Vector3(0.7f, 0.7f, 0.02f), M("doorpanel", 0.12f, 0.19f, 0.16f, 0.3f)); Shape(PrimitiveType.Sphere, "Knob", door, new Vector3(0.4f, 0f, -0.07f), Vector3.one * 0.07f, steel);
                // the room past it, dark until the door goes
                far = new GameObject("Room").transform; far.SetParent(set, false);
                Box("Room back", far, new Vector3(0f, 1.35f, 4.4f), new Vector3(5f, 2.7f, 0.08f), M("back wall", 0.36f, 0.24f, 0.17f, 0.05f)); foreach (float s in new[] { -1f, 1f }) Box("Room side", far, new Vector3(s * 2f, 1.35f, 3.1f), new Vector3(0.08f, 2.7f, 2.7f), M("back wall", 0.36f, 0.24f, 0.17f, 0.05f));
                Box("Room floor", far, new Vector3(0f, -0.035f, 3.1f), new Vector3(4f, 0.08f, 2.7f), M("roomfloor", 0.2f, 0.19f, 0.18f, 0.35f)); Box("Room ceiling", far, new Vector3(0f, 2.7f, 3.1f), new Vector3(4f, 0.06f, 2.7f), dark); Box("Upended table", far, new Vector3(0.7f, 0.4f, 3.3f), new Vector3(1.1f, 0.8f, 0.06f), frame, Quaternion.Euler(12f, 14f, 0f));
                beyond = Spot(new Vector3(-0.3f, 2.2f, 3.2f), new Color(1f, 0.8f, 0.55f), 5f); beyond.enabled = false;
            }
            charge = new GameObject("Charge").transform; charge.SetParent(door, false); charge.localPosition = new Vector3(0.12f, 0.12f, -0.07f);
            bool real = Thing("charge", charge) != null;
            if (!real) for (int i = 0; i < 4; i++) Box("Charge strip", charge, new Vector3(i < 2 ? (i == 0 ? -0.2f : 0.2f) : 0f, i < 2 ? 0f : (i == 2 ? -0.26f : 0.26f), 0f), i < 2 ? new Vector3(0.05f, 0.56f, 0.03f) : new Vector3(0.44f, 0.05f, 0.03f), M("tape", 0.62f, 0.6f, 0.5f, 0.1f));
            if (!real) Box("Detonator", charge, new Vector3(0f, 0f, -0.01f), new Vector3(0.12f, 0.09f, 0.05f), dark); led = Glow("led", new Color(0.4f, 0.02f, 0.02f)); Shape(PrimitiveType.Sphere, "Light", charge, real ? new Vector3(0.036f, 0.018f, -0.032f) : new Vector3(0.03f, 0.02f, -0.045f), Vector3.one * (real ? 0.016f : 0.03f), led); charge.gameObject.SetActive(false);
            if (!pics) Lamp(new Vector3(0f, h - 0.08f, -0.2f), 3.2f, new Color(1f, 0.93f, 0.78f)); if (!pics) Lamp(new Vector3(0f, h - 0.08f, -2.6f), 1.8f, new Color(1f, 0.93f, 0.78f));
            flash = Spot(new Vector3(0f, 1.3f, 1.3f), new Color(1f, 0.7f, 0.35f), 0f); flash.range = 9f;
            Me = new StageActor(set, "Point man", view.Player.transform, new Vector3(-0.3f, 0f, 0.15f), 0f);
            // two of his own body behind him on the wall, and who is in there
            for (int i = 0; i < 2; i++) Others.Add(new StageActor(set, "Stack " + i, view.Player.transform, new Vector3(-0.92f, 0f, -0.35f - i * 0.72f), 6f));
            Extra(0, "Suspect", new Vector3(-0.5f, 0f, 3.4f), 180f); if (view.Others != null && view.Others.Length > 1) Extra(1, "Hostage", new Vector3(0.5f, 0f, 2.9f), 180f);
            if (pics) { BreachShade(Me); foreach (var o in Others) BreachShade(o); }
            far.gameObject.SetActive(false); for (int i = 2; i < Others.Count; i++) Others[i].Root.gameObject.SetActive(false);
            Look(new Vector3(1.05f, 1.75f, -1.7f), new Vector3(-0.2f, 1.15f, 1.2f), 54f);
        }

        /// <summary>Step 0 setting the charge (K), 1 the fuse (K, Choice 1 once he has taken cover), 2 the blast.</summary>
        void PlayBreach()
        {
            var v = view; bool boom = v.Step >= 2 || holdT > 0f;
            for (int i = 0; i < 2; i++) { var m = Others[i]; m.Crouch = 0.13f; m.Lean = 12f; m.Nod = boom ? 0f : 4f; m.Right = m.At + new Vector3(0.12f, 1.12f, 0.36f); m.Left = i == 0 ? m.At + new Vector3(0.0f, 1.14f, 0.5f) : Others[0].At + new Vector3(0.06f, 1.4f, -0.12f); }
            if (!boom && v.Step == 0)
            {
                if (Me.Go(new Vector3(-0.02f, 0f, 1.05f), 1.8f, dt)) Me.Turn(8f, dt);
                Me.Crouch = 0.1f; Me.Lean = 12f; bool on = v.Working; charge.gameObject.SetActive(v.K > 0.12f || on);
                float w = on ? Mathf.Sin(age * 7f) * 0.1f : 0f; Me.Right = new Vector3(0.24f, 1.2f + w, 1.52f); Me.Left = new Vector3(-0.04f, 1.18f - w, 1.52f); led.SetColor("_EmissionColor", new Color(0.4f, 0.02f, 0.02f));
            }
            else if (!boom)
            {
                charge.gameObject.SetActive(true); bool cover = v.Choice == 1; Me.Left = Me.Right = null;
                if (cover) { if (Me.Go(new Vector3(0.86f, 0f, 0.35f), 2.6f, dt)) Me.Turn(200f, dt); Me.Crouch = 0.3f; Me.Lean = 30f; Me.Nod = 24f; Me.Left = Me.At + new Vector3(0.1f, 1.3f, -0.12f); Me.Right = Me.At + new Vector3(-0.14f, 1.3f, -0.12f); }
                else { Me.Go(new Vector3(-0.02f, 0f, 0.75f), 1f, dt); Me.Turn(0f, dt); Me.Crouch = 0.12f; Me.Lean = 8f; }
                led.SetColor("_EmissionColor", Mathf.Repeat(clock, Mathf.Lerp(0.4f, 0.12f, v.K)) < 0.07f ? new Color(6f, 0.3f, 0.2f) : new Color(0.2f, 0.01f, 0.01f));
            }
            else
            {
                if (blown <= 0f)
                {
                    // it goes: the flash, the door in, and the room is there
                    shake = 0.12f; charge.gameObject.SetActive(false); far.gameObject.SetActive(true); beyond.enabled = true; for (int i = 2; i < Others.Count; i++) Others[i].Root.gameObject.SetActive(true);
                    for (int i = 0; i < 4; i++) CombatFx.Sparks(set.TransformPoint(new Vector3(-0.3f + 0.2f * i, 0.8f + 0.3f * i, 1.55f)), 14);
                }
                blown += dt; float b = blown; flash.intensity = 60f * Mathf.Exp(-b * 9f); if (plated) BreachDust(b);
                float fall = Mathf.SmoothStep(0f, 1f, b / 0.45f); door.localPosition = Vector3.Lerp(new Vector3(0f, 1.05f, 1.68f), new Vector3(0.1f, 0.08f, 3f), fall); door.localRotation = Quaternion.Euler(86f * fall, 9f * fall, 0f);
                for (int i = 2; i < Others.Count; i++) { var o = Others[i]; o.Crouch = i == 2 ? 0.1f : 0.35f; o.Left = o.At + new Vector3(0.24f, i == 2 ? 1.75f : 1.3f, -0.2f); o.Right = o.At + new Vector3(-0.24f, i == 2 ? 1.75f : 1.3f, -0.2f); o.Lean = i == 2 ? -4f : 20f; }
                Me.Left = Me.Right = null; Me.Crouch = 0.08f; Me.Lean = 14f; Me.Nod = 0f;
                if (b > 0.45f) { Others[0].Go(new Vector3(-0.25f, 0f, 1.5f), 2.6f, dt); Me.Go(new Vector3(0.3f, 0f, 1.2f), 2.2f, dt); Me.Turn(0f, dt); }
            }
            if (plated) { BreachCamera(boom); return; }
            Look(boom ? new Vector3(0.75f, 1.7f, -1.9f) : new Vector3(1.05f, 1.75f, -1.7f), boom ? new Vector3(-0.05f, 1.15f, 2f) : new Vector3(-0.15f, 1.15f, 1.2f), 54f);
        }

        // ---------------------------------------------------------------- making the sets

        readonly List<Object> made = new List<Object>(); readonly Dictionary<string, Material> mats = new Dictionary<string, Material>(); Shader lit;

        void Palette() { ClearRoad(); ClearStop(); ClearTools(); inRight = inLeft = null; pointAt = null; cashIn = null; bandage = wound = splint = bag = monitor = cash = tablet = door = charge = far = null; fixes = cards = stacks = null; red = blue = flash = beyond = null; screen = hot = led = null; }

        Shader Lit()
        {
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
            return lit;
        }

        /// <summary>A plain material by name: asked for twice, it is the same one.</summary>
        Material M(string name, float r, float g, float b, float smooth = 0.2f)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            m = new Material(Lit()) { name = "Stage " + name }; made.Add(m); mats[name] = m;
            m.SetColor("_BaseColor", new Color(r, g, b)); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            return m;
        }

        Material Glow(string name, Color c)
        {
            string key = "glow " + name + c.r.ToString("0.00") + c.g.ToString("0.00") + c.b.ToString("0.00"); if (mats.TryGetValue(key, out var m)) return m;
            m = new Material(Lit()) { name = "Stage " + key }; made.Add(m); mats[key] = m;
            m.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.02f)); m.SetFloat("_Smoothness", 0.1f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c);
            return m;
        }

        Transform Shape(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 size, Material m, Quaternion? turn = null)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name;
            var col = go.GetComponent<Collider>(); if (col != null) { col.enabled = false; Destroy(col); }
            go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localRotation = turn ?? Quaternion.identity; go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }
        Transform Box(string name, Transform parent, Vector3 at, Vector3 size, Material m, Quaternion? turn = null) => Shape(PrimitiveType.Cube, name, parent, at, size, m, turn);
        Transform Can(string name, Transform parent, Vector3 at, float across, float tall, Material m, Quaternion? turn = null) => Shape(PrimitiveType.Cylinder, name, parent, at, new Vector3(across, tall * 0.5f, across), m, turn);

        /// <summary>A steering wheel: short bars round a circle, tipped back.</summary>
        void Ring(Vector3 at, float radius, Material m, float tip = 25f)
        {
            var r = new GameObject("Wheel").transform; r.SetParent(set, false); r.localPosition = at; r.localRotation = Quaternion.Euler(tip, 0f, 0f);
            for (int i = 0; i < 14; i++) { float a = i / 14f * Mathf.PI * 2f; Box("Rim", r, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f), new Vector3(0.03f, radius * 0.5f, 0.03f), m, Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg)); }
            Box("Spoke", r, Vector3.zero, new Vector3(radius * 1.9f, 0.05f, 0.025f), m);
        }

        /// <summary>The dark past the set, so the town never shows from underneath.</summary>
        void Void()
        {
            var m = Glow("void", new Color(0.004f, 0.005f, 0.007f)); const float s = 34f;
            for (int i = 0; i < 6; i++) { var n = i == 0 ? Vector3.up : i == 1 ? Vector3.down : i == 2 ? Vector3.left : i == 3 ? Vector3.right : i == 4 ? Vector3.forward : Vector3.back; Box("Dark", set, n * s * 0.5f, new Vector3(n.x != 0f ? 0.1f : s, n.y != 0f ? 0.1f : s, n.z != 0f ? 0.1f : s), m); }
        }

        Light Spot(Vector3 at, Color c, float power)
        {
            var l = new GameObject("Stage light").AddComponent<Light>(); l.transform.SetParent(set, false); l.transform.localPosition = at;
            l.type = LightType.Point; l.color = c; l.intensity = power; l.range = 8f; l.shadows = LightShadows.None; return l;
        }

        void Lamp(Vector3 at, float power, Color c, bool tube = true)
        {
            Box("Lamp", set, at, tube ? new Vector3(0.9f, 0.04f, 0.16f) : new Vector3(0.16f, 0.02f, 0.1f), Glow("lamp", new Color(2.6f * c.r, 2.6f * c.g, 2.6f * c.b)));
            Spot(at - Vector3.up * 0.2f, c, power);
        }

        LineRenderer Line(string name, Transform parent, Color c, float width)
        {
            var l = new GameObject(name).AddComponent<LineRenderer>(); l.transform.SetParent(parent, false); l.useWorldSpace = false; l.widthMultiplier = width; l.shadowCastingMode = ShadowCastingMode.Off;
            // unlit, on the same material as the sparks (a line has no normals to light)
            var fx = CombatFx.Instance; if (fx == null || fx.particleMat == null) { l.enabled = false; return l; }
            var m = new Material(fx.particleMat) { name = "Stage line" }; made.Add(m); m.SetTexture("_BaseMap", Texture2D.whiteTexture); m.SetColor("_BaseColor", c); l.sharedMaterial = m; return l;
        }

        // ---------------------------------------------------------------- the text over it

        GameObject root, track, hurt; Text title, line, options, leave; RectTransform bar, life; Image fade; float fadeT;

        void Ui()
        {
            fadeT = Mathf.Max(0f, fadeT - Mathf.Min(0.05f, Time.unscaledDeltaTime) / 0.4f); fade.color = new Color(0f, 0f, 0f, fadeT);
            title.text = view.Title; line.text = view.Line;
            leave.text = view.Leavable && holdT <= 0f && age < 4f ? "Push the stick to step away." : "";
            track.SetActive(view.K > 0.01f && holdT <= 0f); bar.anchorMax = new Vector2(Mathf.Clamp01(view.K), 1f);
            hurt.SetActive(view.Health >= 0f); life.anchorMax = new Vector2(Mathf.Clamp01(view.Health), 1f); life.GetComponent<Image>().color = view.Health > 0.5f ? new Color(0.25f, 0.85f, 0.45f) : view.Health > 0.25f ? new Color(1f, 0.75f, 0.2f) : new Color(1f, 0.25f, 0.2f);
            if (view.Options == null) { options.text = ""; return; }
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < view.Options.Length; i++) sb.Append(i > 0 ? "        " : "").Append(i == view.Choice ? "<color=#ffc34d><b>[ " + view.Options[i] + " ]</b></color>" : "<color=#c8ccd2>" + view.Options[i] + "</color>");
            options.text = sb.ToString();
        }

        void BuildUi()
        {
            var go = new GameObject("Job Stage UI"); go.transform.SetParent(transform, false);
            var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 5;   // under the HUD's stick and buttons
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
            root = Rect("Root", go.transform, Vector2.zero, Vector2.one).gameObject; var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Fill("Bar top", root.transform, new Vector2(0f, 0.93f), Vector2.one, new Color(0f, 0f, 0f, 0.55f)); Fill("Bar bottom", root.transform, Vector2.zero, new Vector2(1f, 0.05f), new Color(0f, 0f, 0f, 0.55f));
            fade = Fill("Fade", root.transform, Vector2.zero, Vector2.one, Color.black);
            title = Label("Title", font, 38, new Vector2(0.47f, 0.962f), new Color(1f, 0.82f, 0.45f)); line = Label("Line", font, 36, new Vector2(0.5f, 0.135f), Color.white); options = Label("Options", font, 38, new Vector2(0.5f, 0.2f), Color.white); leave = Label("Leave", font, 24, new Vector2(0.5f, 0.025f), new Color(0.8f, 0.82f, 0.85f));
            track = Fill("Hold track", root.transform, new Vector2(0.34f, 0.075f), new Vector2(0.66f, 0.095f), new Color(0f, 0f, 0f, 0.6f)).gameObject; bar = Fill("Hold", track.transform, Vector2.zero, new Vector2(0f, 1f), new Color(1f, 0.6f, 0.15f, 0.95f)).rectTransform;
            hurt = Fill("Life track", root.transform, new Vector2(0.37f, 0.9f), new Vector2(0.57f, 0.915f), new Color(0f, 0f, 0f, 0.6f)).gameObject; life = Fill("Life", hurt.transform, Vector2.zero, Vector2.one, Color.green).rectTransform;
            root.SetActive(false);
        }

        static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); var r = (RectTransform)go.transform;
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; return r;
        }

        static Image Fill(string name, Transform parent, Vector2 min, Vector2 max, Color color)
        {
            var img = Rect(name, parent, min, max).gameObject.AddComponent<Image>(); img.color = color; img.raycastTarget = false; return img;
        }

        Text Label(string name, Font font, int size, Vector2 at, Color color)
        {
            var r = Rect(name, root.transform, at, at); r.sizeDelta = new Vector2(1100f, 60f); var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.alignment = TextAnchor.MiddleCenter; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var sh = r.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.85f); sh.effectDistance = new Vector2(2f, -2f); return t;
        }
    }
}
