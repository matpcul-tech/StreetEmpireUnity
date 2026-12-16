// Runs the city shifts. The rules live in StreetEmpire.Sim.Jobs. This object only moves bodies and reads input.
// In the editor the bodies stay off so the play mode tests keep the street they built. Player builds spawn them.
using System.Collections.Generic;
using StreetEmpire.Boot;
using StreetEmpire.City;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class ShiftDirector : MonoBehaviour
    {
        public static bool SpawnBodies =
#if UNITY_EDITOR
            false;
#else
            true;
#endif

        const float Arrive = 3.4f;
        GameSession session;
        readonly List<Worker> workers = new List<Worker>();
        int signature = int.MinValue;
        // job tokens keep climbing across directors: a new shift in the same launch must not reuse a token JobBridge has already seen
        static int tokens = 1;
        /// <summary>Seconds a tap on Use keeps the wrench going while he stays beside the wreck (phone: a tap is how Use is used).</summary>
        float wrenchLatch;
        const float WrenchLatch = 4f;
        /// <summary>Seconds of work a repair takes. v76z31: 3.5, up from 2.5, so the work on the car is there to see.</summary>
        public const float WrenchSeconds = 3.5f;
        /// <summary>The wreck his wrench is on, its health when the work started, and the share done (0 to 1). As the work
        /// goes on the car's health climbs with it, so its smoke thins and stops and the burnt tint lifts before it is done
        /// (playtest v76z31: "make it where we can tell we are fixing the car"). Walking off puts it back.</summary>
        CarController wrenchOn; float wrenchFrom;
        public static CarController WrenchCar { get; private set; }
        public static float WrenchProgress { get; private set; }
        static int wrenchFrame = -10;
        /// <summary>True on the frames his wrench is working a wreck (RepairWork poses him and puts the bar over the car).</summary>
        public static bool Wrenching => WrenchCar != null && Time.frameCount - wrenchFrame <= 1;
        /// <summary>The car last finished, and when (unscaled time): the bar shows REPAIRED over it for a moment.</summary>
        public static CarController WrenchDoneCar { get; private set; }
        public static float WrenchDoneAt { get; private set; } = -100f;
        float postT;
        float downT;
        float nextWreckTry;
        /// <summary>The wreck the player is working. It stays his until it is fixed, gone, or he drives off in it.</summary>
        CarController playerWreck;
        static int useClaimFrame = -10;
        /// <summary>True while a shift hold job (repair, revive, cuff, clue, raid) is in reach. Use then works the job
        /// and VehicleUser does not get in a car or carjack (playtest v76z28: Use put the Mechanic in the wreck).</summary>
        public static bool UseClaimed => Time.frameCount - useClaimFrame <= 1;
        static void ClaimUse() { useClaimFrame = Time.frameCount; }
        readonly HashSet<CarController> repaired = new();
        CaseWork playerCase;
        BusRoute playerBus;
        CabFare playerCab;
        HoldJob playerMedic;
        HoldJob playerWrench;
        Vector3 lastCab;
        float lastHp = -1f;
        bool riding;
        Worker ride;
        Worker suspect;
        Worker patient;
        /// <summary>The scene the player's detective or SWAT shift is working (docs/ROLES.md).</summary>
        CrimeScene scene;
        float sceneLatch;
        int sceneKind;
        StreetEmpire.UI.GameHud hud;

        bool Live => SpawnBodies || OnlineArrival.Active;

        void Awake()
        {
            session = GetComponent<GameSession>();
            IncidentFeed.Reset();
        }

        void OnDestroy()
        {
            if (scene != null) Destroy(scene.gameObject);
            ShiftBoard.HasJob = false;
            ShiftBoard.Prompt = "";
        }

        void Update()
        {
            if (!Live || session == null || session.player == null)
            {
                ShiftBoard.HasJob = false;
                PublishHud();
                return;
            }
            float dt = Time.deltaTime;
            if (ShiftSync.PendingCash != 0)
            {
                session.cash += ShiftSync.PendingCash;
                ShiftSync.PendingCash = 0;
            }
            if (!ShiftSync.RemoteCity) EnsureStaff();
            TickPlayer(dt);
            if (ShiftSync.RemoteCity) FollowPings();
            else TickWorkers(dt);
            PublishHud();
            postT -= dt;
            if (postT <= 0f && !ShiftSync.RemoteCity)
            {
                postT = 0.5f;
                PostCity();
            }
        }

        void PublishHud()
        {
            if (hud == null) hud = Object.FindFirstObjectByType<StreetEmpire.UI.GameHud>();
            if (hud == null) return;
            string goals = Live && ShiftSync.DailyText != null ? ShiftSync.DailyText() : "";
            string prompt = Live ? ShiftBoard.Prompt : "";
            hud.ShowShift(goals, prompt);
        }

        void TickPlayer(float dt)
        {
            ShiftBoard.HasJob = false;
            ShiftBoard.Prompt = "";
            int role = PlayingShift.Role();
            var pos = session.player.transform.position;
            bool hold = Holding();
            if (role == ShiftIds.Investigator || role == ShiftIds.Swat) TickCase(dt, pos, hold, role == ShiftIds.Swat);
            else if (role == ShiftIds.BusDriver) TickBus(dt, pos);
            else if (role == ShiftIds.CabDriver) TickCab(dt, pos);
            else if (role == ShiftIds.Ems) TickMedic(dt, pos, hold);
            else if (role == ShiftIds.Mechanic) TickWrench(dt, pos, hold);
            else TickVisit(pos);
            if (riding && ride != null && ride.Body != null && !ride.Bus.Waiting)
                StepOff();
        }

        void TickCase(float dt, Vector3 pos, bool hold, bool swat)
        {
            if (playerCase == null) playerCase = new CaseWork();
            if (playerCase.Phase == 0)
            {
                if (session.Stars > 0) playerCase.OpenCall(true);
                else playerCase.OpenScene();
            }
            if (playerCase.Phase == 3 || playerCase.Phase == 4)
            {
                TickScene(dt, pos, hold, swat);
                return;
            }
            Vector3 goal = playerCase.Phase <= 2 ? Point(0, 18f, 8f) : Point(0, -16f, 14f);
            Aim(goal, playerCase.Phase <= 2 ? "CALL" : "RAID");
            if (playerCase.Phase == 1 || playerCase.Phase == 3 || playerCase.Phase == 5)
            {
                if (Flat(pos, goal) <= Arrive) playerCase.Arrive();
                ShiftBoard.Prompt = "Walk to the marker.";
                if (playerCase.Phase == 1 && SpawnBodies) EnsureSuspect(goal);
                return;
            }
            if (playerCase.Phase == 2) ShiftBoard.Prompt = "Hold to cuff.";
            else if (playerCase.Phase == 6) ShiftBoard.Prompt = "Hold to raid the block.";
            bool near = Flat(pos, goal) <= Arrive + 1.2f;
            if (near) ClaimUse();
            var pay = playerCase.Tick(dt, hold && near, swat);
            if (pay.Verb == JobVerb.Arrest)
            {
                if (suspect != null && suspect.Body != null) suspect.Body.gameObject.SetActive(false);
                ulong who = ShiftSync.WantedCrew;
                Pay(pay, who);
                session.Say("Cuffed. They are headed in.", 2.5f);
            }
            else if (pay.Paid)
            {
                Pay(pay);
                if (pay.Verb == JobVerb.Clue) session.Say("Clue collected.", 2f);
                else if (pay.Verb == JobVerb.Raid) session.Say("Raid complete.", 2.5f);
            }
        }

        /// <summary>Walk to the scene, then bag each piece of evidence and hear each witness. The scene is a real incident
        /// when the city has one open (a fight, a car taken, a crash), else a break-in or a robbery staged at a parked car
        /// (playtest Dec 16: the marker led to a blank spot with nobody doing anything).</summary>
        void TickScene(float dt, Vector3 pos, bool hold, bool swat)
        {
            int role = swat ? ShiftIds.Swat : ShiftIds.Investigator;
            if (scene == null) scene = OpenScene(pos, role);
            if (scene == null) { ShiftBoard.Prompt = "Walk to the scene."; return; }
            string kind = IncidentKind.Name(scene.Incident.Kind);
            if (playerCase.Phase == 3)
            {
                Aim(scene.Center, "SCENE");
                ShiftBoard.Prompt = "Walk to the scene: " + kind + ".";
                if (Flat(pos, scene.Center) > SceneSetup.TapeRadius + 2.5f) return;
                playerCase.Arrive();
                session.Say(scene.Setup.VictimLine, 4f);
                return;
            }
            var work = scene.Work;
            int near = scene.NearItem(pos, 1.9f);
            int next = near >= 0 ? near : scene.NextItem(pos);
            if (next >= 0) Aim(scene.ItemPoint(next), "SCENE");
            if (near < 0)
            {
                sceneLatch = 0f;
                work.Tick(dt, -1, false);
                ShiftBoard.Prompt = "Work the scene. " + work.Left + " left.";
                return;
            }
            ClaimUse();
            var item = scene.Setup.Items[near];
            bool witness = item.Type == SceneItemType.Witness;
            // a tap on Use keeps it going while he stays beside it, the same as the wrench
            if (UseDown()) sceneLatch = (witness ? SceneWork.HoldWitness : SceneWork.HoldEvidence) + 0.4f;
            bool working = hold || sceneLatch > 0f;
            if (sceneLatch > 0f) sceneLatch -= dt;
            ShiftBoard.Prompt = witness ? "Hold to hear the witness." : "Hold to bag the " + item.Name + ".";
            var pay = work.Tick(dt, near, working);
            if (!pay.Paid) return;
            sceneLatch = 0f;
            scene.MarkDone(work.Finished);
            Pay(pay);
            if (witness) session.Say(item.Line, 4.5f);
            else session.Say("Bagged the " + item.Name + ".", 2f);
            if (!work.Complete) return;
            IncidentFeed.Board.Close(scene.Incident, role);
            session.Say("Scene worked. Witnesses point to the " + scene.Setup.Crew + " crew.", 4.5f);
            scene.ClearAfter(25f);
            scene = null;
            playerCase.SceneDone(swat);
        }

        /// <summary>The nearest open incident for this role, staged. With none open, one is made at a parked car.</summary>
        CrimeScene OpenScene(Vector3 pos, int role)
        {
            var inc = IncidentFeed.Board.Nearest(role, pos.x, pos.z, Time.time, 160f);
            if (inc == null)
            {
                Vector3 at = ScenePoint(pos);
                sceneKind = sceneKind == IncidentKind.StolenCar ? IncidentKind.Robbery : IncidentKind.StolenCar;
                inc = IncidentFeed.Report(sceneKind, at, sceneKind == IncidentKind.Robbery);
                if (inc == null) return null;
            }
            System.Func<string, Vector3, Transform> person = null;
            if (SpawnBodies) person = (slug, at) => { var w = SpawnNamed(LookPool(slug), "Scene person", at); return w.Body; };
            var staged = CrimeScene.Stage(inc, transform, person);
            Debug.Log("[Scene] staged " + IncidentKind.Name(inc.Kind) + " at " + staged.Center + " with " + staged.Setup.Items.Length + " items");
            return staged;
        }

        /// <summary>Beside a parked car 25 to 90 m off, on the open side of the lot. Without parked cars, the old spot.</summary>
        Vector3 ScenePoint(Vector3 from)
        {
            PropMarker best = null; float bd = float.MaxValue;
            var marks = FindObjectsByType<PropMarker>(FindObjectsSortMode.None);
            for (int i = 0; i < marks.Length; i++)
            {
                var m = marks[i];
                if (!ParkedCars.Drivable(m) || ParkedCars.IsBike(m.model) || ParkedCars.IsBig(m.model)) continue;
                float d = Flat(m.transform.position, from);
                if (d < 25f || d > 90f) continue;
                float score = Mathf.Abs(d - 45f);
                if (score < bd) { bd = score; best = m; }
            }
            if (best == null) return Point(0, 18f, 24f);
            return best.transform.position + best.transform.right * 2.8f;
        }

        void TickBus(float dt, Vector3 pos)
        {
            if (playerBus == null) playerBus = new BusRoute();
            var stop = StopAt(playerBus.Stop);
            Aim(stop, "STOP");
            bool at = Flat(pos, stop) <= Arrive + 1f;
            int boarding = at && !playerBus.Waiting ? 1 + (playerBus.Stop % 3) : 0;
            bool other = OtherPlayerBoarding(stop);
            ShiftBoard.Prompt = playerBus.Waiting ? "Waiting at the stop." : "Drive or walk to the stop.";
            var pay = playerBus.Tick(dt, at, boarding, other);
            if (pay.Verb != 0)
            {
                Pay(pay);
                if (pay.Cash > 0) session.Say("Fares paid. $" + pay.Cash, 2f);
            }
        }

        void TickCab(float dt, Vector3 pos)
        {
            if (playerCab == null) playerCab = new CabFare();
            if (playerCab.Phase == 0) playerCab.Begin();
            if (playerCab.Phase == 1)
            {
                var pick = Point(1, 10f, 28f);
                Aim(pick, "PICKUP");
                ShiftBoard.Prompt = "Pick up the fare.";
                if (Flat(pos, pick) <= Arrive) { playerCab.ArrivePickup(); lastCab = pos; lastHp = CarHp(); }
                return;
            }
            var drop = Point(1, -14f, 36f);
            Aim(drop, "DROP");
            float moved = Flat(pos, lastCab);
            lastCab = pos;
            float hp = CarHp();
            bool crashed = lastHp >= 0f && hp >= 0f && hp < lastHp - 0.5f;
            lastHp = hp;
            playerCab.Drive(dt, moved, crashed);
            ShiftBoard.Prompt = "Drop the fare. Meter $" + (JobPay.CabBase + (int)(playerCab.Meter / 10f) * JobPay.CabPerTenMeters);
            if (Flat(pos, drop) <= Arrive)
            {
                var pay = playerCab.ArriveDrop();
                if (pay.Paid)
                {
                    Pay(pay);
                    session.Say(pay.Also == JobVerb.CabTip ? "Fare paid, with a tip." : "Fare paid.", 2.5f);
                }
            }
        }

        void TickMedic(float dt, Vector3 pos, bool hold)
        {
            if (playerMedic == null) playerMedic = new HoldJob(JobVerb.Revive, 2f);
            var who = NearestDowned();
            Vector3 goal = who != null ? who.transform.position : Point(2, -8f, 18f);
            if (who == null && SpawnBodies)
            {
                downT += dt;
                if (downT > 6f) { EnsurePatient(goal); downT = 0f; }
            }
            else downT = 0f;
            Aim(goal, "PATIENT");
            bool ready = Flat(pos, goal) <= Arrive && (who != null || !SpawnBodies);
            ShiftBoard.Prompt = ready ? "Hold to revive." : "Reach the patient.";
            if (ready) ClaimUse();
            var pay = playerMedic.Tick(dt, hold, ready);
            if (pay.Paid)
            {
                if (who != null)
                {
                    who.GetComponent<Health>().Restore();
                    var body = who.GetComponent<NpcBody>();
                    if (body != null) body.SetDown(false);
                }
                Pay(pay);
                session.Say("Revived.", 2f);
            }
        }

        void TickWrench(float dt, Vector3 pos, bool hold)
        {
            if (playerWrench == null) playerWrench = new HoldJob(JobVerb.Repair, WrenchSeconds);
            var car = EnsureWreck();
            if (car != wrenchOn) DropWrench();
            if (car == null)
            {
                ShiftBoard.Prompt = "Look for a wrecked car.";
                wrenchLatch = 0f;
                return;
            }
            Aim(car.transform.position, "WRECK");
            bool ready = Beside(pos, car);
            ShiftBoard.Prompt = ready ? "Hold to repair." : "Reach the wreck.";
            if (!ready) { wrenchLatch = 0f; playerWrench.Tick(dt, false, false); DropWrench(); return; }
            ClaimUse();
            // Phone: a tap on USE starts the repair and it runs on while he stays in reach (his clip: "I hit use and it does
            // nothing"). Holding works the same. Walking out of reach stops it.
            if (UseDown()) { wrenchLatch = WrenchLatch; Debug.Log("[Wrench] Use pressed beside the wreck, repair started"); }
            bool working = hold || wrenchLatch > 0f;
            if (wrenchLatch > 0f) wrenchLatch -= dt;
            if (working && wrenchOn != car) { wrenchOn = car; wrenchFrom = car.hp; }
            var pay = playerWrench.Tick(dt, working, true);
            if (!working) DropWrench();
            if (working && playerWrench.Held > 0f)
            {
                float k = Mathf.Clamp01(playerWrench.Held / playerWrench.Need);
                ShiftBoard.Prompt = "Repairing " + Mathf.Clamp(Mathf.RoundToInt(100f * k), 1, 99) + "%";
                if (car.stats != null) car.hp = Mathf.Max(wrenchFrom, Mathf.Lerp(wrenchFrom, car.stats.hp * 0.98f, k));
                WrenchCar = car; WrenchProgress = k; wrenchFrame = Time.frameCount;
                RepairWork.On(session.player);
            }
            if (!pay.Paid) return;
            wrenchLatch = 0f;
            wrenchOn = null; WrenchCar = null; WrenchProgress = 1f;
            WrenchDoneCar = car; WrenchDoneAt = Time.unscaledTime;
            if (car.stats != null) car.hp = car.stats.hp;
            repaired.Add(car);
            playerWreck = null;
            Pay(pay);
            session.Say("Repaired.", 2f);
            Debug.Log("[Wrench] repaired " + (car.stats != null ? car.stats.id : "car"));
        }

        void TickVisit(Vector3 pos)
        {
            if (!OnlineArrival.Active) return;
            var goal = OnlineArrival.HasPoint ? OnlineArrival.Point : Point(4, 0f, 24f);
            Aim(goal, "BLOCK");
            if (Flat(pos, goal) > Arrive) { ShiftBoard.Prompt = "Check the block."; return; }
            ShiftBoard.Prompt = "Press to check in.";
            if (!UseDown()) return;
            Pay(JobPay.For(JobVerb.Visit, 1));
            session.Say("Checked in.", 1.5f);
        }

        void EnsureStaff()
        {
            var counts = Counts();
            int sig = 17;
            for (int i = 0; i < counts.Length; i++) sig = sig * 5 + counts[i];
            if (sig == signature) return;
            signature = sig;
            ClearWorkers();
            for (int i = 0; i < counts[ShiftIds.BusDriver]; i++) SpawnRoute(ShiftIds.BusDriver, i, "city-bus");
            for (int i = 0; i < counts[ShiftIds.CabDriver]; i++) SpawnRoute(ShiftIds.CabDriver, i, "taxi");
            for (int i = 0; i < counts[ShiftIds.Investigator]; i++) SpawnOnFoot(ShiftIds.Investigator, i, "Shift Cop");
            for (int i = 0; i < counts[ShiftIds.Swat]; i++) SpawnOnFoot(ShiftIds.Swat, i, "Shift Swat");
            for (int i = 0; i < counts[ShiftIds.Ems]; i++) SpawnOnFoot(ShiftIds.Ems, i, "Shift Medic");
            for (int i = 0; i < counts[ShiftIds.Mechanic]; i++) SpawnOnFoot(ShiftIds.Mechanic, i, "Shift Mechanic");
            SpawnAmbient(7, "vendor-m-1", "Shift Vendor");
            SpawnAmbient(8, "office-f-1", "Shift Office");
            SpawnAmbient(9, "elder-f-1", "Shift Elder");
        }

        void TickWorkers(float dt)
        {
            for (int i = 0; i < workers.Count; i++)
            {
                var w = workers[i];
                if (w.Body == null) continue;
                if (w.Role == ShiftIds.BusDriver && w.Bus != null) TickNpcBus(w, dt);
                else if (w.Role == ShiftIds.CabDriver && w.Cab != null) TickNpcCab(w, dt);
                else if ((w.Role == ShiftIds.Investigator || w.Role == ShiftIds.Swat) && w.Case != null) TickNpcCase(w, dt);
                else if (w.Role == ShiftIds.Ems && w.Hold != null) TickNpcMedic(w, dt);
                else if (w.Role == ShiftIds.Mechanic && w.Hold != null) TickNpcWrench(w, dt);
                else if (w.Day != null) TickAmbient(w, dt);
            }
        }

        void TickNpcBus(Worker w, float dt)
        {
            var stop = StopAt(w.Bus.Stop + w.Slot);
            bool at = MoveTo(w, stop, 7f);
            bool playerBoards = at && w.Bus.Waiting && UseDown() && RoleOf(OnlineArrival.Role) != ShiftIds.BusDriver && Flat(session.player.transform.position, stop) <= Arrive + 1.5f;
            if (playerBoards && !riding) { riding = true; ride = w; Stick(); }
            int board = at && !w.Bus.Waiting ? 1 + ((w.Slot + w.Bus.Stop) % 3) : 0;
            w.Bus.Tick(dt, at, board, playerBoards);
            if (riding && ride == w) Stick();
        }

        void TickNpcCab(Worker w, float dt)
        {
            if (w.Cab.Phase == 0) w.Cab.Begin();
            Vector3 goal = w.Cab.Phase == 1 ? Point(w.Slot + 2, 8f, 20f) : Point(w.Slot + 2, -18f, 30f);
            bool at = MoveTo(w, goal, 8f);
            if (w.Cab.Phase == 1 && at) w.Cab.ArrivePickup();
            else if (w.Cab.Phase == 2)
            {
                w.Cab.Drive(dt, 8f * dt, false);
                if (at) w.Cab.ArriveDrop();
            }
        }

        void TickNpcCase(Worker w, float dt)
        {
            if (session.Stars <= 0)
            {
                if (w.Day == null) w.Day = new DayLoop();
                TickAmbient(w, dt);
                return;
            }
            if (w.Case.Phase == 0) w.Case.OpenCall(true);
            Vector3 goal = w.Case.Phase <= 2 ? Point(w.Slot, 20f, 6f) : Point(w.Slot, -12f, 16f);
            bool at = MoveTo(w, goal, 5.5f);
            if ((w.Case.Phase == 1 || w.Case.Phase == 3 || w.Case.Phase == 5) && at) w.Case.Arrive();
            w.Case.Tick(dt, at, w.Role == ShiftIds.Swat || session.Stars >= 3);
        }

        void TickNpcMedic(Worker w, float dt)
        {
            var who = NearestDowned();
            if (who == null) { MoveTo(w, w.Home, 3f); return; }
            bool at = MoveTo(w, who.transform.position, 5f);
            var pay = w.Hold.Tick(dt, at, at);
            if (pay.Paid)
            {
                who.GetComponent<Health>().Restore();
                var body = who.GetComponent<NpcBody>();
                if (body != null) body.SetDown(false);
            }
        }

        void TickNpcWrench(Worker w, float dt)
        {
            if (PlayingShift.Role() == ShiftIds.Mechanic) { MoveTo(w, w.Home, 3f); return; }
            var car = NearestWreck();
            if (car == null) { MoveTo(w, w.Home, 3f); return; }
            bool at = MoveTo(w, car.transform.position, 4f);
            var pay = w.Hold.Tick(dt, at, at);
            if (pay.Paid && car.stats != null)
            {
                car.hp = car.stats.hp;
                repaired.Add(car);
            }
        }

        void TickAmbient(Worker w, float dt)
        {
            if (w.Day == null) w.Day = new DayLoop();
            Vector3 goal = w.Day.Phase == 2 ? w.Home : w.Work;
            bool at = MoveTo(w, goal, 2.2f);
            w.Day.Tick(dt, at);
            if (w.Stall != null && w.Day.Phase == 1) w.Stall.Tick(dt, at);
        }

        void FollowPings()
        {
            int n = ShiftSync.Count;
            while (workers.Count < n)
            {
                var ping = ShiftSync.Seen[workers.Count];
                var at = new Vector3(ping.X, 0f, ping.Z);
                Worker marker = SpawnBodies ? SpawnNamed(PoolFor(ping.Verb), "Shift Remote", at) : Marker("Shift Remote", at);
                marker.Role = ping.Verb;
                workers.Add(marker);
            }
            for (int i = 0; i < n; i++)
            {
                var ping = ShiftSync.Seen[i];
                if (workers[i].Body == null) continue;
                workers[i].Body.position = new Vector3(ping.X, workers[i].Body.position.y, ping.Z);
            }
        }

        void PostCity()
        {
            if (ShiftSync.PublishCity == null) return;
            var pings = new ShiftPing[workers.Count];
            int n = 0;
            for (int i = 0; i < workers.Count && n < pings.Length; i++)
            {
                var w = workers[i];
                if (w.Body == null) continue;
                int step = w.Bus != null ? w.Bus.Stop : w.Cab != null ? w.Cab.Phase : w.Case != null ? w.Case.Phase : w.Day != null ? w.Day.Phase : 0;
                pings[n++] = new ShiftPing
                {
                    Subject = (ulong)(w.Role * 10 + w.Slot),
                    Verb = w.Role,
                    Step = step,
                    X = w.Body.position.x,
                    Z = w.Body.position.z,
                };
            }
            ShiftSync.PublishCity(pings, n);
        }

        void Pay(PayLine line, ulong target = 0)
        {
            if (line.Verb == 0) return;
            int token = ++tokens;
            int result = ShiftSync.Submit != null ? ShiftSync.Submit(line.Verb, token, line.Meter, line.Flags, target) : -2;
            Debug.Log("[Shift] job verb " + line.Verb + " token " + token + " paid " + result);
            if (result == -2) session.cash += line.Cash;
            else if (result > 0) session.cash += result;
        }

        void EnsureSuspect(Vector3 at)
        {
            if (suspect != null && suspect.Body != null && suspect.Body.gameObject.activeSelf) return;
            suspect = SpawnNamed(LookPool("det-m-1"), "Shift Suspect", at + new Vector3(2f, 0f, 2f));
        }

        void EnsurePatient(Vector3 at)
        {
            if (patient != null && patient.Body != null)
            {
                var health = patient.Body.GetComponent<Health>();
                if (health != null && health.Down) return;
            }
            patient = SpawnNamed(LookPool("ped-m-1"), "Shift Patient", at);
            if (patient.Body == null) return;
            var hp = patient.Body.GetComponent<Health>();
            if (hp == null) hp = patient.Body.gameObject.AddComponent<Health>();
            hp.max = 30f;
            hp.hp = 0f;
            var body = patient.Body.GetComponent<NpcBody>();
            if (body != null) body.SetDown(true);
        }

        int[] Counts()
        {
            var counts = new int[ShiftIds.Count];
            var src = ShiftSync.PlayersOnRole;
            if (src != null)
                for (int i = 0; i < counts.Length && i < src.Length; i++) counts[i] = src[i];
            if (!ShiftSync.RemoteCity && OnlineArrival.Active)
            {
                int role = RoleOf(OnlineArrival.Role);
                if (role >= 0 && role < counts.Length && counts[role] < 1) counts[role] = 1;
            }
            return counts;
        }

        void SpawnRoute(int role, int slot, string kind)
        {
            var stop = StopAt(slot);
            Worker w;
            if (SpawnBodies)
            {
                var car = JobCar.Spawn(stop, role == ShiftIds.BusDriver ? 7f : 8f, null);
                if (car != null)
                {
                    car.routed = true;
                    car.name = role == ShiftIds.BusDriver ? "Shift Bus" : "Shift Cab";
                    car.transform.SetParent(transform, true);
                    if (CityDrivers.Instance != null) CityDrivers.Instance.Seat(car.gameObject, kind);
                    w = new Worker { Body = car.transform, Role = role, Slot = slot };
                }
                else w = SpawnNamed(DriverPool(role), role == ShiftIds.BusDriver ? "Shift Bus" : "Shift Cab", stop);
            }
            else w = Marker(role == ShiftIds.BusDriver ? "Shift Bus" : "Shift Cab", stop);
            w.Role = role;
            w.Slot = slot;
            if (role == ShiftIds.BusDriver) w.Bus = new BusRoute { Stop = slot % BusRoute.StopCount };
            else w.Cab = new CabFare();
            w.Home = stop;
            workers.Add(w);
        }

        void SpawnOnFoot(int role, int slot, string name)
        {
            var at = Point(slot, role == ShiftIds.Ems ? -22f : 26f, 22f + slot * 8f);
            var w = SpawnBodies ? SpawnNamed(PoolFor(role), name, at) : Marker(name, at);
            w.Role = role;
            w.Slot = slot;
            w.Home = at;
            w.Work = Point(slot, -10f, 18f);
            if (role == ShiftIds.Investigator || role == ShiftIds.Swat) w.Case = new CaseWork();
            else if (role == ShiftIds.Ems) w.Hold = new HoldJob(JobVerb.Revive, 2f);
            else if (role == ShiftIds.Mechanic) w.Hold = new HoldJob(JobVerb.Repair, 2.5f);
            w.Day = new DayLoop();
            workers.Add(w);
        }

        void SpawnAmbient(int kind, string slug, string name)
        {
            var at = Point(kind, kind == 7 ? 6f : kind == 8 ? -10f : 4f, kind == 9 ? 8f : 14f);
            var w = SpawnBodies ? SpawnNamed(LookPool(slug), name, at) : Marker(name, at);
            w.Kind = kind;
            w.Home = Point(kind, 8f, -18f);
            w.Work = at;
            w.Day = new DayLoop();
            if (kind == 7) w.Stall = new StallJob();
            workers.Add(w);
        }

        Worker SpawnNamed(GameObject template, string name, Vector3 at)
        {
            if (template == null) return Marker(name, at);
            var go = Instantiate(template, at, Quaternion.identity, transform);
            go.name = name;
            go.SetActive(true);
            Strip(go);
            return new Worker { Body = go.transform };
        }

        static void Strip(GameObject go)
        {
            var cop = go.GetComponent<Cop>();
            if (cop != null) { cop.enabled = false; Destroy(cop); }
            var ped = go.GetComponent<Ped>();
            if (ped != null) { ped.enabled = false; Destroy(ped); }
            var town = go.GetComponent<Townie>();
            if (town != null) { town.enabled = false; Destroy(town); }
            var brawl = go.GetComponent<Brawler>();
            if (brawl != null) { brawl.enabled = false; Destroy(brawl); }
        }

        Worker Marker(string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            return new Worker { Body = go.transform };
        }

        bool MoveTo(Worker w, Vector3 goal, float speed)
        {
            if (w.Body == null) return false;
            var body = w.Body.GetComponent<NpcBody>();
            var flat = goal - w.Body.position;
            flat.y = 0f;
            if (flat.magnitude <= Arrive)
            {
                if (body != null) body.Move(Vector3.zero, Time.deltaTime);
                return true;
            }
            var dir = flat.normalized;
            if (body != null) body.Move(dir * speed, Time.deltaTime);
            else
            {
                var car = w.Body.GetComponent<JobCar>();
                var next = Vector3.MoveTowards(w.Body.position, new Vector3(goal.x, w.Body.position.y, goal.z), speed * Time.deltaTime);
                if (car != null && car.routed) w.Body.rotation = Quaternion.LookRotation(dir);
                w.Body.position = next;
            }
            return false;
        }

        void Stick()
        {
            if (ride == null || ride.Body == null || session.player == null) return;
            var motor = session.player;
            if (motor.enabled) motor.enabled = false;
            var cc = motor.GetComponent<CharacterController>();
            if (cc != null && cc.enabled) cc.enabled = false;
            motor.transform.position = ride.Body.position + Vector3.up * 0.2f;
        }

        void StepOff()
        {
            riding = false;
            var motor = session.player;
            if (motor == null) { ride = null; return; }
            var cc = motor.GetComponent<CharacterController>();
            motor.enabled = true;
            if (cc != null) cc.enabled = true;
            motor.Teleport(ride.Body.position + ride.Body.right * 2.2f, ride.Body.eulerAngles.y);
            ride = null;
        }

        bool OtherPlayerBoarding(Vector3 stop)
        {
            if (!UseDown()) return false;
            if (RoleOf(OnlineArrival.Role) == ShiftIds.BusDriver) return false;
            return Flat(session.player.transform.position, stop) <= Arrive + 1.5f;
        }

        void Aim(Vector3 world, string label)
        {
            ShiftBoard.HasJob = true;
            ShiftBoard.Point = world;
            ShiftBoard.Label = label;
        }

        void ClearWorkers()
        {
            for (int i = 0; i < workers.Count; i++)
                if (workers[i].Body != null) Destroy(workers[i].Body.gameObject);
            workers.Clear();
            riding = false;
            ride = null;
        }

        GameObject PoolFor(int role)
        {
            if (role == ShiftIds.Swat) return LookPool("swat-m-1");
            if (role == ShiftIds.Investigator) return LookPool("cop-rp-m-1");
            if (role == ShiftIds.Ems) return LookPool("ems-m-1");
            if (role == ShiftIds.Mechanic) return LookPool("mech-m-1");
            return DriverPool(role);
        }

        GameObject DriverPool(int role)
        {
            var drivers = CityDrivers.Instance;
            if (drivers == null) return null;
            var pool = role == ShiftIds.CabDriver ? drivers.cab : drivers.bus;
            return First(pool);
        }

        GameObject LookPool(string slug)
        {
            if (session != null && session.copTemplates != null)
            {
                var cop = Match(session.copTemplates, slug);
                if (cop != null) return cop;
            }
            var cast = RoleCast.Instance;
            if (cast != null)
            {
                var body = Match(cast.swat, slug) ?? Match(cast.investigator, slug) ?? Match(cast.patrol, slug)
                    ?? Match(cast.busDriver, slug) ?? Match(cast.cabDriver, slug) ?? Match(cast.ems, slug) ?? Match(cast.mechanic, slug);
                if (body != null) return body;
            }
            var life = TownLife.Instance;
            if (life != null && life.templates != null)
            {
                var ped = Match(life.templates, slug);
                if (ped != null) return ped;
            }
            return null;
        }

        static GameObject Match(GameObject[] pool, string slug)
        {
            if (pool == null || string.IsNullOrEmpty(slug)) return null;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == null) continue;
                var rend = pool[i].GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (rend != null && rend.sharedMaterial != null && rend.sharedMaterial.name.StartsWith(slug)) return pool[i];
            }
            return null;
        }

        static GameObject First(GameObject[] pool)
        {
            if (pool == null) return null;
            for (int i = 0; i < pool.Length; i++) if (pool[i] != null) return pool[i];
            return null;
        }

        /// <summary>A real damaged car. If the street has none, take a parked car or mark a healthy one, at 40 percent.</summary>
        CarController EnsureWreck()
        {
            // keep the one he is on: no new pick while he works it
            if (StillWreck(playerWreck)) return playerWreck;
            playerWreck = null;
            var found = NearestWreck();
            if (found != null) return playerWreck = found;
            if (Time.time < nextWreckTry) return null;
            var mark = NextParked(session.player.transform.position);
            if (mark != null)
            {
                var taken = ParkedCars.Take(mark);
                if (taken != null && taken.stats != null)
                {
                    taken.hp = WreckRule.PlacedHp(taken.stats.hp);
                    taken.hasDriver = false;
                    return playerWreck = taken;
                }
            }
            var idle = NearestHealthy();
            if (idle != null && idle.stats != null)
            {
                idle.hp = WreckRule.PlacedHp(idle.stats.hp);
                return playerWreck = idle;
            }
            nextWreckTry = Time.time + 1.5f;
            return null;
        }

        /// <summary>Work stopped short of done: the car goes back to the health it had when he started on it.</summary>
        void DropWrench()
        {
            if (wrenchOn != null && !repaired.Contains(wrenchOn) && wrenchOn.stats != null && wrenchOn.hp > 0f) wrenchOn.hp = wrenchFrom;
            wrenchOn = null; WrenchCar = null; WrenchProgress = 0f;
        }

        bool StillWreck(CarController car)
        {
            if (car == null || car.stats == null || car.stats.hp <= 0f || car.hp <= 0f || repaired.Contains(car)) return false;
            var mine = session.player.GetComponent<VehicleUser>();
            if (mine != null && mine.Car == car) return false;
            // the wreck he is working stays his while its health climbs past the wreck line
            if (car == wrenchOn) return true;
            return WreckRule.NeedsWork(car.hp, car.stats.hp);
        }

        /// <summary>The nearest parked car to mark as a wreck: a plain car, and a bus, truck or limo only when no plain car is in reach.</summary>
        PropMarker NextParked(Vector3 from)
        {
            PropMarker best = null, bestBig = null;
            float bd = 90f * 90f, bdBig = 90f * 90f;
            var marks = FindObjectsByType<PropMarker>(FindObjectsSortMode.None);
            for (int i = 0; i < marks.Length; i++)
            {
                var m = marks[i];
                if (!ParkedCars.Drivable(m) || ParkedCars.IsBike(m.model)) continue;
                float d = (m.transform.position - from).sqrMagnitude;
                if (ParkedCars.IsBig(m.model)) { if (d < bdBig) { bdBig = d; bestBig = m; } }
                else if (d < bd) { bd = d; best = m; }
            }
            return best != null ? best : bestBig;
        }

        CarController NearestWreck() => NearestCar(true);

        CarController NearestHealthy() => NearestCar(false);

        CarController NearestCar(bool damaged)
        {
            CarController best = null, bestBig = null;
            float bd = 80f * 80f, bdBig = 80f * 80f;
            var cars = FindObjectsByType<CarController>(FindObjectsSortMode.None);
            var mine = session.player.GetComponent<VehicleUser>();
            for (int i = 0; i < cars.Length; i++)
            {
                var car = cars[i];
                if (car == null || car.stats == null || car.stats.hp <= 0f || repaired.Contains(car)) continue;
                if (mine != null && mine.Car == car) continue;
                bool needs = WreckRule.NeedsWork(car.hp, car.stats.hp);
                if (needs != damaged) continue;
                float d = (car.transform.position - session.player.transform.position).sqrMagnitude;
                if (ParkedCars.IsBig(car.stats.id)) { if (d < bdBig) { bdBig = d; bestBig = car; } }
                else if (d < bd) { bd = d; best = car; }
            }
            return best != null ? best : bestBig;
        }

        static bool Beside(Vector3 pos, CarController car)
        {
            var box = car.GetComponent<BoxCollider>();
            if (box != null)
            {
                var p = box.ClosestPoint(pos);
                if ((p - pos).sqrMagnitude <= 2.6f * 2.6f) return true;
            }
            return Flat(pos, car.transform.position) <= Arrive + 2.2f;
        }

        Health NearestDowned()
        {
            Health best = null;
            float bd = 70f * 70f;
            var all = FindObjectsByType<Health>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var hp = all[i];
                if (hp == null || !hp.Down || hp == session.playerHealth) continue;
                float d = (hp.transform.position - session.player.transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = hp; }
            }
            return best;
        }

        float CarHp()
        {
            var user = session.player.GetComponent<VehicleUser>();
            if (user == null || user.Car == null) return -1f;
            return user.Car.hp;
        }

        Vector3 StopAt(int index)
        {
            int n = BusRoute.StopCount;
            int i = ((index % n) + n) % n;
            if (session.streetX != null && session.streetX.Length > 0 && session.streetZ != null && session.streetZ.Length > 0)
            {
                float x = session.streetX[session.streetX.Length / 2];
                float z = Mathf.Lerp(Mathf.Min(session.spanZ.x, session.spanZ.y), Mathf.Max(session.spanZ.x, session.spanZ.y), (i + 1) / (float)(n + 1));
                return new Vector3(x, 0f, z);
            }
            return session.spawn + new Vector3(0f, 0f, 16f + i * 14f);
        }

        Vector3 Point(int salt, float x, float z) => session.spawn + new Vector3(x + salt * 3f, 0f, z);

        static int RoleOf(string name) => PlayingShift.FromName(name);

        static bool Holding()
        {
            if (JobCutscene.Blocking) return false;
            var controls = PlayerControls.Instance;
            return controls != null && controls.use.IsPressed();
        }

        static bool UseDown()
        {
            if (JobCutscene.Blocking) return false;
            var controls = PlayerControls.Instance;
            return controls != null && controls.UsePressed;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        sealed class Worker
        {
            public Transform Body;
            public int Role;
            public int Slot;
            public int Kind;
            public Vector3 Home;
            public Vector3 Work;
            public BusRoute Bus;
            public CabFare Cab;
            public CaseWork Case;
            public HoldJob Hold;
            public StallJob Stall;
            public DayLoop Day;
        }
    }
}
