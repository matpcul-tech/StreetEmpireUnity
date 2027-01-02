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
        float nextWreckTry;
        /// <summary>The wreck the player is working. It stays his until it is fixed, gone, or he drives off in it.</summary>
        CarController playerWreck;
        static int useClaimFrame = -10;
        /// <summary>True while a shift hold job (repair, revive, cuff, clue, raid) is in reach. Use then works the job
        /// and VehicleUser does not get in a car or carjack (playtest v76z28: Use put the Mechanic in the wreck).</summary>
        public static bool UseClaimed => Time.frameCount - useClaimFrame <= 1;
        static void ClaimUse()
        {
            useClaimFrame = Time.frameCount;
            var s = GameSession.Instance; if (s != null && s.player != null && s.player.enabled) JobCar.WorkZone(s.player.transform.position);
        }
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
        /// <summary>The scene the player's detective or SWAT shift is working (docs/ROLES.md).</summary>
        CrimeScene scene;
        float sceneLatch;
        int sceneKind;
        float sellT;
        ChopWork chop;
        CarController chopCar;
        float chopLatch;
        TrafficStop stop;
        JobCar stopCar;
        float stopSpeed;
        int stops;
        float releaseAt = -1f;
        JobCar releaseCar;
        HoldJob secure;
        float secureLatch, ticketLatch;
        Incident secureCall;
        /// <summary>The turf crew a worked scene named: SWAT raids its spot.</summary>
        string warrant = "";
        Incident warrantCall;
        int standoffs;
        readonly List<Health> raidSuspects = new List<Health>();
        HoldJob cuff;
        float cuffLatch;
        /// <summary>The medic running to the player after he went down, and whether this director made him.</summary>
        Worker medicRun;
        bool medicMade;
        float medicHold;
        StreetEmpire.UI.GameHud hud;

        bool Live => SpawnBodies || OnlineArrival.Active;

        void Start()
        {
            if (session != null) session.PlayerDown += OnPlayerDown;
            if (BadgeStory.Active && session != null && GetComponent<BadgeRun>() == null) gameObject.AddComponent<BadgeRun>();
        }

        /// <summary>Wasted, not busted: an EMS medic runs over and gets him up where he fell (docs/ROLES.md, step 5).
        /// If nobody reaches him in time he wakes at the turf as before.</summary>
        void OnPlayerDown(bool busted)
        {
            ExitChop(); JobStage.Close();
            if (busted || !SpawnBodies || session.player == null) return;
            var p = session.player.transform.position;
            medicRun = null; medicMade = false; medicHold = 0f;
            float bd = 90f;
            foreach (var w in workers)
                if (w.Role == ShiftIds.Ems && w.Body != null) { float d = Flat(w.Body.position, p); if (d < bd) { bd = d; medicRun = w; } }
            if (medicRun == null)
            {
                var from = p - session.player.transform.forward * 22f; from.y = p.y;
                medicRun = SpawnNamed(LookPool("ems-m-1"), "Ambulance medic", from);
                medicMade = true;
            }
            session.HoldDown(14f);
            session.Say("WASTED. EMS is on the way.", 3f);
        }

        void TickMedicRun(float dt)
        {
            if (medicRun == null) return;
            if (!session.PlayerIsDown || medicRun.Body == null) { EndMedicRun(); return; }
            bool at = MoveTo(medicRun, session.player.transform.position, 7f);
            if (!at) return;
            medicHold += dt;
            if (medicHold < 2f) return;
            session.ReviveHere(0.6f, Mathf.Floor(session.LastBail * 0.5f));
            session.Say("EMS got you up. They covered half of what you lost.", 3.5f);
            EndMedicRun();
        }

        void EndMedicRun()
        {
            if (medicMade && medicRun != null && medicRun.Body != null) Destroy(medicRun.Body.gameObject, 6f);
            medicRun = null; medicMade = false; medicHold = 0f;
        }

        void Awake()
        {
            session = GetComponent<GameSession>();
            IncidentFeed.Reset();
            ChopShop.Reset();
        }

        void OnDestroy()
        {
            if (scene != null) Destroy(scene.gameObject);
            if (session != null) session.PlayerDown -= OnPlayerDown;
            ShiftBoard.HasJob = false;
            ShiftBoard.Prompt = "";
        }

        void Update()
        {
            if (!Live || session == null || session.player == null)
            {
                ExitChop();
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
            TickMedicRun(dt);
            TickWalkers(dt);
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
            string goals = BadgeStory.Playing ? BadgeStory.Hud() : Live && ShiftSync.DailyText != null ? ShiftSync.DailyText() : "";
            string prompt = Live && !JobStage.Active ? ShiftBoard.Prompt : "";   // a job scene shows its own line
            hud.ShowShift(goals, prompt);
        }

        void TickPlayer(float dt)
        {
            ShiftBoard.HasJob = false;
            ShiftBoard.Prompt = "";
            int role = PlayingShift.Role();
            if (role != ShiftIds.Ems) { JobCar.Lights = null; if (rigLights != null) rigLights.on = false; }
            if (role != ShiftIds.Mechanic && chopInside) ExitChop();
            // the end of a job scene is up: the shift waits for it
            if (JobStage.Holding) { ClaimUse(); return; }
            if (StoryCard.Showing) { ClaimUse(); CaseDesk.Instance?.Tab(false); return; }   // a chapter card is up
            if (CaseDesk.Reading) { ClaimUse(); return; }   // the notebook is open
            var pos = session.player.transform.position;
            bool hold = Holding();
            ShiftGate.OnWarrant = role == ShiftIds.Investigator && playerCase != null && playerCase.Phase >= 5;
            if (CaseDesk.Instance != null && (scene == null || role != ShiftIds.Investigator && role != ShiftIds.Swat)) CaseDesk.CloseAll();
            // a hot car nobody strips (no mechanic on this side) is gone after a while: an NPC crew worked it
            if (role != ShiftIds.Mechanic && ChopShop.Has && Time.time > ChopShop.Since + 60f) { Destroy(ChopShop.Waiting.gameObject); ChopShop.Waiting = null; }
            if (role == ShiftIds.Investigator && PlayingShift.IsPatrol()) TickPatrol(dt, pos, hold);
            else if (role == ShiftIds.Investigator || role == ShiftIds.Swat) TickCase(dt, pos, hold, role == ShiftIds.Swat);
            else if (role == ShiftIds.BusDriver) TickBus(dt, pos);
            else if (role == ShiftIds.CabDriver) TickCab(dt, pos);
            else if (role == ShiftIds.Ems) TickMedic(dt, pos, hold);
            else if (role == ShiftIds.Mechanic)
            {
                // with a car on the wheel arm the tow comes first: a chop shop order that came in then left the car standing where it was
                // and the truck backed through it (Matthew, Dec 29). The order waits for the drop.
                bool towing = tow != null && tow.State == TowState.Hooked && !chopInside && chopOutro <= 0f;
                if (towing ? !TickTow(dt, pos, hold) : !TickChop(dt, pos, hold) && !TickTow(dt, pos, hold)) TickWrench(dt, pos, hold);
            }
            else
            {
                TickVisit(pos);
                if (role == ShiftIds.Crew) { TickChopSale(dt, pos); if (!TickRace(dt, pos)) TickRyde(dt, pos); }
            }
            if (riding && ride != null && ride.Body != null && !ride.Bus.Waiting)
                StepOff();
        }

        void TickCase(float dt, Vector3 pos, bool hold, bool swat)
        {
            if (playerCase == null) playerCase = new CaseWork();
            if (playerCase.Phase == 0)
            {
                if (swat) OpenWarrant(pos);
                else if (session.Stars > 0) playerCase.OpenCall(true);
                else playerCase.OpenScene();
            }
            if (playerCase.Phase == 3 || playerCase.Phase == 4)
            {
                TickScene(dt, pos, hold, swat);
                return;
            }
            if ((playerCase.Phase == 5 || playerCase.Phase == 6) && WarrantSpot(pos, out var spot, out var crewName))
            {
                TickRaid(dt, pos, hold, spot, crewName);
                return;
            }
            if (playerCase.Phase == 1 && !caseGoalSet) PlanCaseGoal(pos, false);
            if (playerCase.Phase == 5 && !caseGoalSet) PlanCaseGoal(pos, true);
            Vector3 goal = caseGoal;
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
            var pay = playerCase.Tick(dt, hold && near, swat || warrant.Length > 0);
            if (pay.Verb == JobVerb.Arrest)
            {
                if (suspect != null && suspect.Body != null) Destroy(suspect.Body.gameObject);
                suspect = null;
                caseGoalSet = false; caseCalls++;
                ulong who = ShiftSync.WantedCrew;
                Pay(pay, who);
                session.Say("Cuffed. They are headed in.", 2.5f);
            }
            else if (pay.Paid)
            {
                Pay(pay);
                if (pay.Verb == JobVerb.Clue) session.Say("Clue collected.", 2f);
                else if (pay.Verb == JobVerb.Raid) { caseGoalSet = false; caseCalls++; session.Say("Raid complete.", 2.5f); if (bigOne) FinishBigOne("crew"); IncidentFeed.Close(warrantCall, ShiftIds.Swat); warrantCall = null; warrant = ""; }
            }
        }

        /// <summary>Walk to the scene, then bag each piece of evidence and hear each witness. The scene is a real incident
        /// when the city has one open (a fight, a car taken, a crash), else a break-in or a robbery staged at a parked car
        /// (playtest Dec 16: the marker led to a blank spot with nobody doing anything).</summary>
        void TickScene(float dt, Vector3 pos, bool hold, bool swat)
        {
            int role = swat ? ShiftIds.Swat : ShiftIds.Investigator;
            if (scene == null)
            {
                book = null; chased = false;
                if (SpawnBodies && !swat && !TickCalls(dt, pos)) return;   // he picks what he goes to
                if (playerCase.Phase != 3) return;                          // it was the big one
                scene = OpenScene(pos, role);
            }
            if (scene == null) { ShiftBoard.Prompt = "Walk to the scene."; return; }
            scene.Worked();
            string kind = IncidentKind.Name(scene.Incident.Kind);
            if (playerCase.Phase == 3)
            {
                Aim(scene.Center, "SCENE");
                ShiftBoard.Prompt = "Walk to the scene: " + kind + ".";
                if (Flat(pos, scene.Center) > SceneSetup.TapeRadius + 2.5f) return;
                playerCase.Arrive();
                session.Say(scene.Setup.VictimLine, 4f);
                Lookout(scene);
                return;
            }
            if (runner != null) { TickRunner(dt, pos, hold); return; }
            if (SpawnBodies) JobStage.WarmInterview();   // the room for the talk at the end
            var work = scene.Work; var desk = CaseDesk.Ensure(); desk.About(scene, book);
            if (work.Complete) { TickTalk(dt, pos, role, desk); return; }
            desk.Tab(true); if (CaseDesk.Reading) return;
            int near = scene.NearItem(pos, 2.5f);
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
            session.Say(witness ? item.Line : "In the notebook: " + item.Line, 4.5f);
            if (!work.Complete) return;
            // everything is in the notebook: now it is his to work out (Sim/Jobs/CaseTalk.cs)
            if (book == null) book = new CaseBook(scene.Setup);
            bookWait = 2.2f;
        }

        CaseBook book; float bookWait, callWait; int talkKey, callKind, lastKind; bool chased, callTaken; Incident callReal;
        /// <summary>The warrant is for the top of the board, not for one case.</summary>
        bool bigOne;

        /// <summary>Two calls come in and he takes one. Something that really happened close by is one of them; once the lines on
        /// the board meet there is a third. True when he has picked.</summary>
        bool TickCalls(float dt, Vector3 pos)
        {
            if (callTaken) { callTaken = false; callWait = 2.5f; return true; }
            var desk = CaseDesk.Ensure(); ShiftBoard.Prompt = "Detective: dispatch is on the line.";
            if (InCar() && Mathf.Abs(session.player.GetComponent<VehicleUser>().Car.state.v) > 3f) { ShiftBoard.Prompt = "Detective: two calls came in. Pull over and take one."; return false; }
            if (callWait > 0f) { callWait -= dt; return false; }
            callReal = IncidentFeed.Board.Nearest(ShiftIds.Investigator, pos.x, pos.z, IncidentFeed.Now, 160f);
            int a = callReal != null ? callReal.Kind : Other(lastKind, -1, caseCalls), b = Other(lastKind, a, caseCalls + 1);
            desk.OpenCalls(a, b, CaseMemory.BigReady, kind =>
            {
                caseCalls++;
                if (kind < 0) { StartBigOne(); return; }
                callKind = callReal != null && kind == callReal.Kind ? 0 : kind; lastKind = kind; callTaken = true;
            });
            return false;
        }

        /// <summary>A kind of case that is not the last one and not the other on the card.</summary>
        static int Other(int last, int taken, int n)
        {
            var all = new[] { IncidentKind.Tagging, IncidentKind.StolenCar, IncidentKind.Delivery, IncidentKind.Robbery };
            for (int i = 0; i < all.Length; i++) { int k = all[(n * 3 + i) % all.Length]; if (k != last && k != taken) return k; }
            return IncidentKind.Robbery;
        }

        void StartBigOne()
        {
            bigOne = true; warrantCall = null; warrant = SceneSetup.TurfId(SceneSetup.Crews[CaseMemory.BigCrew]);
            session.Say("Every line on the board ends at one door. The judge signed it. Go with SWAT.", 5f);
            playerCase = new CaseWork(); playerCase.OpenWarrant();
        }

        /// <summary>The top of the board came out in cuffs: the money, the name, and that corner is nobody's again.</summary>
        void FinishBigOne(string crewName)
        {
            bigOne = false; CaseMemory.BigDone(); CaseDesk.Keep(); session.rep += 10; session.cash += 200;
            var turf = TurfWar.Instance; var pos = session.player.transform.position; StreetEmpire.Sim.TurfBlock best = null; float bd = float.MaxValue; int held = 0;
            if (turf != null && turf.State != null) foreach (var b in turf.State.blocks) { if (b.owner != warrant) continue; held++; float d = Flat(turf.Center(b.id), pos); if (d < bd) { bd = d; best = b; } }
            if (best != null && held > 1) { best.owner = StreetEmpire.Sim.Turf.Locals; best.guards = 0; }
            session.Say("That was the top of the board. +$200. " + (held > 1 ? "The " + crewName + " lost this corner." : "The " + crewName + " will be quiet for a while."), 6f);
        }

        /// <summary>He saw the badge and ran. Catch him or not, he ends up in the chair: the patrol cars are out too.</summary>
        bool Bolts(CaseTalk talk, string crewId, Vector3 pos)
        {
            if (chased) return false; chased = true; if (!SpawnBodies || TurfWar.Instance == null || InCar() || !scene.Setup.Bolts(talk.Who)) return false;
            var look = TurfWar.Instance.Wearing(crewId, talk.Card.Look); if (look == null) return false;
            var way = pos - scene.Center; way.y = 0f; way = way.sqrMagnitude > 0.1f ? way.normalized : Vector3.forward;
            var who = SpawnNamed(look, "Suspect on the run", CrimeScene.Ground(pos + way * 8f)); if (who == null || who.Body == null) return false;
            StartRunner(who, true, JobPay.For(JobVerb.Arrest, 1)); session.Say(talk.Card.Say("{Name} saw the badge, and {he} is running!"), 3f); return true;
        }

        /// <summary>The scene is worked. The notebook opens, he brings one of the three in, and they talk for as long as he likes.
        /// What comes of it is his doing: a warrant, somebody cleared, or new evidence to go and find.</summary>
        void TickTalk(float dt, Vector3 pos, int role, CaseDesk desk)
        {
            Aim(scene.Center, "SCENE");
            ClaimUse();
            var talk = book.Talk;
            if (talk == null)
            {
                desk.Tab(true); if (CaseDesk.Reading) return;
                ShiftBoard.Prompt = "Detective: open the notebook. Who did it?";
                if (bookWait > 0f) { bookWait -= dt; if (bookWait <= 0f) desk.OpenNotes(true); return; }
                if (UseDown()) desk.OpenNotes(true);
                return;
            }
            var card = talk.Card; string crewId = SceneSetup.TurfId(SceneSetup.Crews[card.Crew]);
            if (desk.Mode == CaseDesk.Shut && Bolts(talk, crewId, pos)) return;
            if (desk.Mode == CaseDesk.Shut) { talkKey++; desk.OpenTalk(); }
            ShiftBoard.Prompt = "Detective: the interview. Take your time.";
            var body = TurfWar.Instance != null ? TurfWar.Instance.Wearing(crewId, card.Look) : null;
            Stage(new StageView { Set = StageView.Interview, Key = talkKey, Choice = card.Crew, Mood = desk.Mood, Close = desk.OnFace }, body != null ? body.transform : Look(SuspectLooks[0]));
            if (!desk.Done) return;
            desk.Close(); chased = false;
            bool again = book.Settle(); CaseDesk.Keep(); string crew = SceneSetup.Crews[card.Crew];
            if (talk.Outcome == CaseTalk.Closed) { CloseCase(talk, role, crew); return; }
            bool clean = talk.Outcome == CaseTalk.LetGo && !talk.Guilty;
            JobStage.Hold(1.8f, "", clean, clean ? JobStage.TalkPeace : JobStage.TalkWalk);
            if (clean) { session.Say(card.First + " is clear. The case is still open.", 3f); bookWait = 1.2f; return; }
            if (!talk.Guilty) session.rep = Mathf.Max(0, session.rep - 1);
            string why = talk.Guilty ? talk.Outcome == CaseTalk.Lawyer ? card.First + " got a lawyer and walked." : card.First + " walked." : "It wasn't " + card.First + ". The " + crew + " crew is sore at you.";
            if (book.Cold)
            {
                session.Say(why + " The case goes cold. It was " + Suspects.All[scene.Setup.People[scene.Setup.Culprit]].Name + ".", 5f);
                IncidentFeed.Close(scene.Incident, role); EndScene(); playerCase.SceneDone(false); return;
            }
            scene.AddLead(book.Misses - 1); desk.About(scene, book);
            session.Say(why + " New evidence turned up by the scene.", 4.5f);
        }

        /// <summary>The right one. Arrest goes on to the crew's door with SWAT; the other two keep it between them.</summary>
        void CloseCase(CaseTalk talk, int role, string crew)
        {
            bool arrest = talk.Choice == CaseTalk.Arrest; var call = scene.Incident; string who = talk.Card.First;
            JobStage.Hold(arrest ? 3.6f : 2.2f, "", true, arrest ? JobStage.TalkCuffs : JobStage.TalkPeace);
            IncidentFeed.Close(call, role);
            Pay(JobPay.For(JobVerb.Solved, 1));
            session.rep += arrest ? 3 : talk.Choice == CaseTalk.MakeGood ? 5 : 2;
            if (arrest)
            {
                IncidentFeed.Work(call); warrantCall = call; warrant = SceneSetup.TurfId(crew);
                session.Say("Case closed: " + who + " did it. +$" + JobPay.SolvedCash + ". Warrant signed for the " + crew + " spot. SWAT is waiting on you.", 5f);
            }
            else
            {
                IncidentFeed.Close(call, ShiftIds.Swat);
                session.Say("Case closed: " + who + " did it. +$" + JobPay.SolvedCash + ". " + (talk.Choice == CaseTalk.MakeGood ? "It all went back tonight. People heard about that." : who + " owes you one on the next case."), 5f);
            }
            EndScene();
            playerCase.SceneDone(arrest);
        }

        void EndScene() { scene.ClearAfter(25f); scene = null; book = null; CaseDesk.CloseAll(); }

        /// <summary>SWAT does not work scenes. A detective's worked scene names a crew and that is a warrant; with none
        /// open, a standoff: one of the rival crews holed up on its block. Either way it is straight to the raid.</summary>
        void OpenWarrant(Vector3 pos)
        {
            warrantCall = IncidentFeed.Board.Nearest(ShiftIds.Swat, pos.x, pos.z, IncidentFeed.Now, 400f);
            string color;
            if (warrantCall != null)
            {
                color = SceneSetup.For(warrantCall.Kind, warrantCall.Seed).Crew;
                session.Say("Warrant: the " + color + " crew, from the " + IncidentKind.Name(warrantCall.Kind) + " scene.", 3.5f);
            }
            else
            {
                color = SceneSetup.Crews[standoffs++ % SceneSetup.Crews.Length];
                session.Say("Standoff: the " + color + " crew is holed up on their block.", 3.5f);
            }
            warrant = SceneSetup.TurfId(color);
            playerCase.OpenWarrant();
        }

        /// <summary>The spot of the crew on the warrant: the street side of its nearest block. False with no warrant, no turf,
        /// or a crew that holds nothing (then the old raid marker stands in).</summary>
        bool WarrantSpot(Vector3 pos, out Vector3 spot, out string crewName)
        {
            spot = default; crewName = "";
            var turf = TurfWar.Instance;
            if (string.IsNullOrEmpty(warrant) || turf == null || turf.State == null || turf.world == null) return false;
            int best = -1; float bd = float.MaxValue;
            foreach (var b in turf.State.blocks)
            {
                if (b.owner != warrant) continue;
                float d = Flat(turf.Center(b.id), pos);
                if (d < bd) { bd = d; best = b.id; }
            }
            if (best < 0) return false;
            var c = turf.Center(best);
            var to = pos - c; to.y = 0f;
            var side = Mathf.Abs(to.x) > Mathf.Abs(to.z) ? new Vector3(Mathf.Sign(to.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(to.z));
            spot = c + side * (turf.world.block * 0.5f + 3f);
            crewName = turf.CrewName(warrant);
            return true;
        }

        /// <summary>The raid: get to their spot, take down the crew who come out, cuff each one. All cuffed, the raid pays.</summary>
        void TickRaid(float dt, Vector3 pos, bool hold, Vector3 spot, string crewName)
        {
            if (playerCase.Phase == 5)
            {
                Aim(spot, "RAID"); if (SpawnBodies && Flat(pos, spot) < 60f) JobStage.WarmBreach();
                if (breach == null) { breach = new Breach(BadgeStory.Wants(JobVerb.Rescue) ? 1 : raids); breachCover = false; breachBlown = false; }
                if (Flat(pos, spot) > 6f) { ShiftBoard.Prompt = "Raid the " + crewName + " spot."; return; }
                // stack up at the door and breach it (Sim/Jobs/Breach.cs)
                bool atDoor = Flat(pos, spot) <= Breach.DoorMeters;
                if (!breachBlown)
                {
                if (breach.State == BreachState.Stack)
                {
                    if (atDoor) { ClaimUse(); if (UseDown()) breachLatch = Breach.ChargeSeconds + 0.3f; }
                    ShiftBoard.Prompt = atDoor ? "Hold to set the breaching charge." : "Stack up at the door.";
                }
                else ShiftBoard.Prompt = "Charge set. Stand back! " + breach.FuseLeft;
                bool charging = hold || breachLatch > 0f;
                if (breachLatch > 0f) breachLatch -= dt;
                int was = breach.State;
                // in the scene he cannot walk off from the charge: a tap on Use takes cover
                if (breach.State == BreachState.Fuse && JobStage.Active) { ClaimUse(); if (UseDown()) breachCover = true; ShiftBoard.Prompt = breachCover ? "In cover. " + breach.FuseLeft : "Charge set. Tap USE to take cover! " + breach.FuseLeft; }
                breach.Tick(dt, atDoor, charging, false);
                bool staged = false;
                if (atDoor && !InCar())
                {
                    var who = breach.Hostage == HostageState.Held ? new[] { Look(SuspectLooks[raids % SuspectLooks.Length]), Look(PatientLooks[raids % PatientLooks.Length]) } : new[] { Look(SuspectLooks[raids % SuspectLooks.Length]) };
                    staged = Stage(new StageView { Set = StageView.Breach, Key = raids + 1, Step = breach.State, Choice = breachCover ? 1 : 0, Working = charging && breach.State == BreachState.Stack, Leavable = breach.State == BreachState.Stack,
                        K = breach.State == BreachState.Stack ? breach.Charge / Breach.ChargeSeconds : breach.Fuse / Breach.FuseSeconds, Title = "SWAT  \u00b7  " + crewName.ToUpperInvariant() + " SPOT", Line = ShiftBoard.Prompt }, who);
                }
                if (was == BreachState.Stack && breach.State == BreachState.Fuse) { breachLatch = 0f; session.Say("Charge set. Back off the door!", 2f); }
                if (breach.Event != Breach.Blown) return;
                if (staged ? !breachCover : Flat(pos, spot) < Breach.BlastMeters) { var hp = session.player.GetComponent<Health>(); if (hp != null) hp.Damage(10f, null); session.Say("Too close! The blast rocks you.", 2f); }
                // the door goes in the scene first; the crew comes out once it is over
                if (staged) { breachBlown = true; JobStage.Hold(1.8f, "", true); return; }
                }
                breachBlown = false;
                playerCase.Arrive();
                raidSuspects.Clear(); raidRunner = false;
                var turf = TurfWar.Instance;
                // the blast leaves them on the floor to be cuffed, and one with his feet still under him runs for it. Arrests and
                // rescues, no beating (Matthew, Jan 1: the game stays non-violent through the contest).
                for (int i = 0; i < 2 && turf != null; i++)
                {
                    bool bolts = i == 1 && SpawnBodies;
                    if (bolts) { raidRunner = true; continue; }
                    var h = turf.SpawnHostile(warrant, spot + new Vector3(i == 0 ? 2.2f : -2.2f, 0f, 1.5f), false, "Raid suspect", false);
                    if (h == null) continue;
                    var fighter = h.GetComponent<Brawler>(); if (fighter != null) fighter.enabled = false;
                    h.hp = 0f;
                    var floor = h.GetComponent<NpcBody>(); if (floor != null) floor.SetDown(true);
                    raidSuspects.Add(h);
                }
                if (breach.Hostage == HostageState.Held && SpawnBodies)
                {
                    hostage = SpawnNamed(LookPool(PatientLooks[raids % PatientLooks.Length]), "Hostage", spot + new Vector3(0f, 0f, 3.5f));
                    var body = hostage != null && hostage.Body != null ? hostage.Body.GetComponent<NpcBody>() : null;
                    if (body != null) body.SetDown(true);
                    session.Say("BREACH! SWAT, on the ground! There's a hostage inside!", 3f);
                }
                else session.Say("BREACH! SWAT! On the ground!", 2.5f);
                return;
            }
            for (int i = raidSuspects.Count - 1; i >= 0; i--) if (raidSuspects[i] == null) raidSuspects.RemoveAt(i);
            if (breach != null && breach.Hostage == HostageState.Held && TickHostage(dt, pos, hold)) return;
            if (runner != null) { TickRunner(dt, pos, hold); return; }
            if (raidRunner && raidSuspects.Count == 0 && (breach == null || breach.Hostage != HostageState.Held))
            {
                raidRunner = false;
                var who = SpawnNamed(LookPool(SuspectLooks[raids % SuspectLooks.Length]), "Raid runner", spot + (spot - pos).normalized * 6f + Vector3.right * 2f);
                if (who != null && who.Body != null) { StartRunner(who, true, JobPay.For(JobVerb.Arrest, 1)); session.Say("One is going out the side! Get him.", 2.5f); return; }
            }
            if (raidSuspects.Count == 0 && breach != null && breach.Hostage == HostageState.Held && hostage != null && hostage.Body != null)
            {
                Aim(hostage.Body.position, "HOSTAGE");
                ShiftBoard.Prompt = "Clear. Get the hostage out. " + breach.HostageLeft + "s";
                return;
            }
            if (raidSuspects.Count == 0)
            {
                raids++;
                breach = null;
                var pay = playerCase.RaidDone();
                if (pay.Paid) { Pay(pay); session.Say("Raid complete. The " + crewName + " spot is shut down.", 3.5f); }
                if (bigOne) FinishBigOne(crewName);
                warrant = "";
                IncidentFeed.Close(warrantCall, ShiftIds.Swat);
                warrantCall = null;
                return;
            }
            Health downed = null, standing = null; float dd = 2.2f * 2.2f, ds = float.MaxValue;
            foreach (var h in raidSuspects)
            {
                float d = (h.transform.position - pos).sqrMagnitude;
                if (h.Down && !h.GaveUp) { if (d < dd) { dd = d; downed = h; } }
                else if (d < ds) { ds = d; standing = h; }
            }
            if (cuff == null) cuff = new HoldJob(JobVerb.Arrest, CaseWork.HoldCuff);
            if (downed == null)
            {
                cuffLatch = 0f; cuff.Tick(dt, false, false);
                var target = standing != null ? standing : raidSuspects[0];
                Aim(target.transform.position, "RAID");
                ShiftBoard.Prompt = "Cuff them. " + raidSuspects.Count + " left.";
                if (breach != null && breach.Hostage == HostageState.Held) ShiftBoard.Prompt += " Hostage: " + breach.HostageLeft + "s.";
                return;
            }
            Aim(downed.transform.position, "CUFF");
            ClaimUse();
            if (UseDown()) cuffLatch = CaseWork.HoldCuff + 0.4f;
            bool working = hold || cuffLatch > 0f;
            if (cuffLatch > 0f) cuffLatch -= dt;
            ShiftBoard.Prompt = "Hold to cuff.";
            var cuffed = cuff.Tick(dt, working, true);
            if (!cuffed.Paid) return;
            cuffLatch = 0f;
            Pay(cuffed);
            raidSuspects.Remove(downed);
            Destroy(downed.gameObject);
            session.Say("Cuffed. They are headed in.", 2f);
        }

        Breach breach;
        Worker hostage;
        float breachLatch;
        bool breachCover, breachBlown, raidRunner;
        int raids;

        /// <summary>A hostage inside, on a clock: get to them and hold to lead them out. True while it takes the button.</summary>
        bool TickHostage(float dt, Vector3 pos, bool hold)
        {
            var at = hostage != null && hostage.Body != null ? hostage.Body.position : pos;
            bool beside = hostage != null && hostage.Body != null && Flat(pos, at) <= 2f;
            if (beside) { ClaimUse(); if (UseDown()) breachLatch = Breach.LeadSeconds + 0.3f; }
            bool working = hold || breachLatch > 0f;
            if (breachLatch > 0f) breachLatch -= dt;
            breach.Tick(dt, false, working, beside);
            if (breach.Event == Breach.Freed)
            {
                Pay(JobPay.For(JobVerb.Rescue, 1));
                session.Say("Hostage out safe. +$" + JobPay.RescueCash + ".", 3f);
                if (hostage != null && hostage.Body != null)
                {
                    var body = hostage.Body.GetComponent<NpcBody>(); if (body != null) body.SetDown(false);
                    walkers.Add((hostage, at + (at - pos).normalized * 14f + Vector3.right * 3f, 7f));
                }
                hostage = null;
                return false;
            }
            if (breach.Event == Breach.Taken)
            {
                session.Say("They dragged the hostage out the back.", 3f);
                if (hostage != null && hostage.Body != null) Destroy(hostage.Body.gameObject);
                hostage = null;
                return false;
            }
            if (!beside) return false;
            Aim(at, "HOSTAGE");
            ShiftBoard.Prompt = "Hold to lead the hostage out. " + breach.HostageLeft + "s";
            return true;
        }

        /// <summary>One scene in three, a lookout is still hanging round, and he runs when somebody
        /// starts asking questions. Catch him and cuff him: an arrest on top of the clues.</summary>
        void Lookout(CrimeScene at)
        {
            if (at.Incident.Seed % 3 != 0 || !SpawnBodies) return;
            float a = at.Incident.Seed % 360 * Mathf.Deg2Rad;
            var spot = at.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (SceneSetup.TapeRadius + 5f);
            var who = SpawnNamed(LookPool(SuspectLooks[at.Incident.Seed % SuspectLooks.Length]), "Lookout", spot);
            if (who == null || who.Body == null) return;
            StartRunner(who, true, JobPay.For(JobVerb.Arrest, 1));
            session.Say("A lookout is still here, and he is running!", 3f);
        }

        /// <summary>The nearest open incident for this role, staged. With none open, one is made at a parked car.</summary>
        CrimeScene OpenScene(Vector3 pos, int role)
        {
            var inc = callKind > 0 ? null : IncidentFeed.Board.Nearest(role, pos.x, pos.z, IncidentFeed.Now, 160f);
            if (inc == null)
            {
                Vector3 at = ScenePoint(pos); int pick = callKind; callKind = 0;
                if (pick > 0) { inc = IncidentFeed.Report(pick, at, pick == IncidentKind.Robbery || pick == IncidentKind.Fight); if (inc == null) return null; }
                else {
                sceneKind = sceneKind == IncidentKind.StolenCar ? IncidentKind.Robbery : IncidentKind.StolenCar;
                inc = IncidentFeed.Report(sceneKind, at, sceneKind == IncidentKind.Robbery);
                if (inc == null) return null;
                }
            }
            CrimeScene.Settle(inc);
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
            // beside the car on whichever side has room: no other parked car, building or post within 2.5 m
            var t = best.transform;
            Vector3[] sides = { t.right * 2.8f, -t.right * 2.8f, t.forward * 4.2f, -t.forward * 4.2f };
            foreach (var off in sides)
            {
                var c = t.position + off;
                bool clear = true;
                foreach (var hit in Physics.OverlapSphere(c + Vector3.up, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.GetComponentInParent<PropMarker>() != null || hit.GetComponentInParent<BuildingMarker>() != null || hit.GetComponentInParent<CarController>() != null) { clear = false; break; }
                if (clear) return c;
            }
            return t.position + t.right * 2.8f;
        }

        // Ryde: the crew's rideshare side gig (Sim/Jobs/Ryde.cs)
        RydeRide ryde;
        Worker rydeRider;
        Vector3 rydePick, rydeDrop, rydeDropWalk;
        string rydePickName = "", rydeDropName = "";
        int rydeMood, rydeStreak, rydeSalt, rydeQuietBlock = -1;
        bool rydeQuiet, rydeAboard;
        float rydeNext = 20f, rydeOfferUntil, rydeHp = -1f;
        int rydePasses;
        Vector3 rydeLast;
        NearMiss nearMiss;

        /// <summary>In his own car with nothing else on, a Ryde request comes in now and then: pull up to the rider to
        /// take it. Riders are easy, in a hurry (a clock, and close passes tip) or nervous (two knocks and they get out).
        /// One fare in three for a crew member is a quiet one: a crew hand to drop on a rival block, half the cash, but a
        /// rival guard goes down there. Every fifth good ride in a row pays a streak bonus.</summary>
        void TickRyde(float dt, Vector3 pos)
        {
            var user = session.player.GetComponent<VehicleUser>();
            var car = user != null ? user.Car : null;
            bool driving = car != null && car.stats != null && car.stats.id != "jacked";
            if (ryde == null)
            {
                if (rydeRider != null) { if (Time.time > rydeOfferUntil || !driving) { EndRyde(false); return; } }
                else
                {
                    if (!driving || Time.time < rydeNext) return;
                    // every third offer is a street race instead
                    if (++rydeOffers % 3 == 0 && OfferRace(pos)) return;
                    OfferRyde(pos);
                    if (rydeRider == null) return;
                }
                Aim(rydePick, "RYDE");
                ShiftBoard.Prompt = "Ryde: rider at " + rydePickName + (rydeMood == RydeMood.Hurry ? " (in a hurry)" : rydeMood == RydeMood.Calm ? " (nervous)" : "") + ". Pull up.";
                if (rydeRider.Body != null && Flat(pos, rydePick) < 25f) { var b = rydeRider.Body.GetComponent<NpcBody>(); if (b != null) b.Face(pos); }
                if (SpawnBodies && Flat(pos, rydePick) < 60f) JobStage.WarmRide(1);
                if (Flat(pos, rydePick) > Arrive + 2f || Mathf.Abs(car.Speed) > 2f) return;
                ryde = new RydeRide();
                ryde.Start(rydeMood, rydeQuiet, Flat(rydePick, rydeDrop));
                if (rydeRider.Body != null) rydeRider.Body.gameObject.SetActive(false);
                rydeLast = pos; rydeHp = car.hp;
                if (nearMiss == null) nearMiss = FindFirstObjectByType<NearMiss>();
                rydePasses = nearMiss != null ? nearMiss.Count : 0;
                session.Say(RydeHello(), 3f);
                if (Stage(new StageView { Set = StageView.Cab, Key = rydeSalt * 2, Act = 1, Title = "RYDE  \u00b7  " + rydeDropName.ToUpperInvariant() }, rydeRider.Body)) JobStage.Hold(3.4f, "", true);
                return;
            }
            if (!driving) { session.Say("Ryde: your rider got out.", 2f); rydeStreak = 0; EndRyde(true); return; }
            float moved = Flat(pos, rydeLast); rydeLast = pos;
            bool knocked = rydeHp >= 0f && car.hp < rydeHp - 0.5f; rydeHp = car.hp;
            int passes = nearMiss != null ? nearMiss.Count : rydePasses;
            ryde.Tick(dt, moved, knocked, passes - rydePasses);
            if (passes > rydePasses && rydeMood == RydeMood.Hurry) session.Say("Rider: \"Yes! Keep going!\"", 1.2f);
            rydePasses = passes;
            if (knocked && rydeMood == RydeMood.Calm && ryde.Outcome == RydeOutcome.Riding) session.Say("Rider: \"Please, be careful.\"", 2f);
            if (ryde.Outcome != RydeOutcome.Riding)
            {
                session.Say(ryde.Outcome == RydeOutcome.Late ? "Ryde: too slow. Your rider got out. One star." : "Ryde: your rider got out shaking. One star.", 3f);
                rydeStreak = 0;
                EndRyde(true);
                return;
            }
            Aim(rydeDrop, "RYDE");
            ShiftBoard.Prompt = "Ryde: drop at " + rydeDropName + "." + (rydeMood == RydeMood.Hurry ? "  " + Mathf.Max(0, Mathf.CeilToInt(ryde.Left)) + "s" : "") + (ryde.Tips > 0 ? "  Tips " + ryde.Tips : "");
            if (Flat(pos, rydeDrop) > Arrive + 2f || Mathf.Abs(car.Speed) > 2f) return;
            bool streak = (rydeStreak + 1) % JobPay.RydeStreak == 0;
            var pay = ryde.Drop(streak);
            Pay(pay);
            if (rydeRider != null && Stage(new StageView { Set = StageView.Cab, Key = rydeSalt * 2 + 1, Act = 1, Step = 1, Choice = 5, Title = "RYDE  \u00b7  DROPPED OFF" }, rydeRider.Body)) JobStage.Hold(3f, "", true);
            rydeStreak++;
            string done = "Ryde: five stars. $" + pay.Cash + (streak ? " with the streak bonus." : ".");
            if (rydeQuiet && rydeQuietBlock >= 0 && TurfWar.Instance != null && TurfWar.Instance.State != null)
            {
                StreetEmpire.Sim.Turf.GuardDown(TurfWar.Instance.State, rydeQuietBlock);
                session.AddHeat(0.6f);
                done = "Ryde: your crew hand is on their block. One of their guards " + (Peace.On ? "walked off." : "is down.") + "";
            }
            session.Say(done, 3f);
            // one quiet fare in four is a setup
            if (rydeQuiet && rydeSalt % 4 == 3 && TurfWar.Instance != null)
            {
                var crew = TurfWar.Instance.State.Block(rydeQuietBlock)?.owner;
                for (int i = 0; i < 2 && crew != null; i++) TurfWar.Instance.SpawnHostile(crew, rydeDropWalk + new Vector3(i == 0 ? 2f : -2f, 0f, 1.5f), false, "Ambush", false);
                if (crew != null) session.Say("It was a setup! They were waiting.", 3f);
            }
            if (rydeRider != null && rydeRider.Body != null)
            {
                rydeRider.Body.position = rydeDropWalk;
                rydeRider.Body.gameObject.SetActive(true);
                Destroy(rydeRider.Body.gameObject, 8f);
                rydeRider = null;
            }
            EndRyde(false);
        }

        // street races (Sim/Jobs/StreetRace.cs)
        int rydeOffers;
        StreetRace race;
        Vector3 raceStart;
        readonly List<(string name, Vector3 at)> raceCourse = new List<(string, Vector3)>();
        string raceCrew = "";
        float raceOfferUntil;

        bool OfferRace(Vector3 pos)
        {
            if (cabPlaces == null) cabPlaces = CabPlaces();
            if (cabPlaces.Count < StreetRace.Checkpoints + 1 || !SpawnBodies) return false;
            int salt = ++fares;
            var start = PickPlace(pos, 30f, 90f, salt);
            raceStart = Curb(start.at, 6f, out _);
            raceCourse.Clear();
            var at = raceStart;
            float straight = 0f;
            for (int i = 0; i < StreetRace.Checkpoints; i++)
            {
                var c = PickPlace(at, 60f, 150f, salt * 5 + i * 3 + 1);
                var lane = Curb(c.at, 6f, out _);
                straight += Flat(at, lane);
                raceCourse.Add((c.name, lane));
                at = lane;
            }
            race = new StreetRace(straight);
            raceCrew = SceneSetup.Crews[salt % SceneSetup.Crews.Length];
            raceOfferUntil = Time.time + 45f;
            rydeNext = Time.time + 25f;
            session.Say("The " + raceCrew + " crew wants a race. Pull up at " + start.name + ".", 3.5f);
            return true;
        }

        bool TickRace(float dt, Vector3 pos)
        {
            if (race == null) return false;
            var user = session.player.GetComponent<VehicleUser>();
            var car = user != null ? user.Car : null;
            if (car == null) { if (race.State != RaceState.Offered) session.Say("You left the car. Race over.", 2f); race = null; return false; }
            if (race.State == RaceState.Offered && Time.time > raceOfferUntil) { session.Say("The " + raceCrew + " crew got tired of waiting.", 2f); race = null; return false; }
            var goal = race.State == RaceState.Racing && race.Next < raceCourse.Count ? raceCourse[race.Next].at : raceStart;
            bool atCheck = race.State == RaceState.Racing && Flat(pos, goal) <= StreetRace.CheckpointMeters;
            race.Tick(dt, Flat(pos, raceStart) <= Arrive + 3f, car.Speed, atCheck);
            if (race.Event == RaceState.Racing) session.Say("GO!", 1.2f);
            else if (race.Event == RaceState.Won)
            {
                Pay(race.Pay());
                session.Say("You beat the " + raceCrew + " crew's time by " + Mathf.CeilToInt(race.Left) + "s. +$" + JobPay.RaceWinCash + ".", 3.5f);
                race = null; return false;
            }
            else if (race.Event == RaceState.Lost) { session.Say("Too slow. The " + raceCrew + " crew keeps the bragging rights.", 3f); race = null; return false; }
            if (race.State == RaceState.Offered) { Aim(raceStart, "RACE"); ShiftBoard.Prompt = "Race: pull up and stop at the start line."; }
            else if (race.State == RaceState.Countdown) { Aim(raceCourse[0].at, "RACE"); ShiftBoard.Prompt = "Race: " + race.CountLeft + "..."; }
            else
            {
                var next = raceCourse[Mathf.Min(race.Next, raceCourse.Count - 1)];
                Aim(next.at, "RACE");
                ShiftBoard.Prompt = "Race: checkpoint " + (race.Next + 1) + "/" + StreetRace.Checkpoints + " at " + next.name + ". " + Mathf.Max(0, Mathf.CeilToInt(race.Left)) + "s";
                if (atCheck && race.Next < raceCourse.Count) session.Say("Checkpoint!", 0.8f);
            }
            return true;
        }

        void OfferRyde(Vector3 pos)
        {
            if (cabPlaces == null) cabPlaces = CabPlaces();
            rydeNext = Time.time + 25f;
            if (cabPlaces.Count == 0 || !SpawnBodies) return;
            int salt = rydeSalt = ++fares;
            var from = PickPlace(pos, 50f, 180f, salt);
            rydePick = Curb(from.at, 6f, out var walk);
            rydePickName = from.name;
            rydeMood = salt % 3;
            rydeQuiet = false; rydeQuietBlock = -1;
            var turf = TurfWar.Instance;
            if (salt % 3 == 2 && turf != null && turf.State != null && turf.world != null)
            {
                // a crew hand for a rival block 60 m or more off
                float bd = float.MaxValue;
                foreach (var b in turf.State.blocks)
                {
                    if (System.Array.IndexOf(StreetEmpire.Sim.Turf.Rivals, b.owner) < 0) continue;
                    float d = Flat(turf.Center(b.id), rydePick);
                    if (d < 60f || d > bd) continue;
                    bd = d; rydeQuietBlock = b.id;
                }
                if (rydeQuietBlock >= 0)
                {
                    var c = turf.Center(rydeQuietBlock);
                    rydeDrop = Curb(c, 6f, out rydeDropWalk);
                    rydeDropName = turf.CrewName(turf.State.Block(rydeQuietBlock).owner) + " turf";
                    rydeQuiet = true;
                    rydePickName = from.name + ", a crew hand";
                    rydeMood = RydeMood.Easy;
                }
            }
            if (!rydeQuiet)
            {
                var to = PickPlace(rydePick, 90f, 260f, salt * 5 + 1);
                rydeDrop = Curb(to.at, 6f, out rydeDropWalk);
                rydeDropName = to.name;
            }
            rydeRider = SpawnNamed(LookPool(CivilianLooks.At(salt)), "Ryde rider", walk);
            rydeOfferUntil = Time.time + 60f;
            session.Say("Ryde: new request at " + rydePickName + ".", 2.5f);
        }

        string RydeHello()
        {
            if (rydeQuiet) return "Crew hand: \"Drop me on their block. Quiet.\"";
            if (rydeMood == RydeMood.Hurry) return "Rider: \"I'm so late. Go, go!\"";
            if (rydeMood == RydeMood.Calm) return "Rider: \"Take it slow, please. I get carsick.\"";
            return "Rider: \"Hey. Thanks for the ride.\"";
        }

        void EndRyde(bool riderOut)
        {
            if (rydeRider != null && rydeRider.Body != null)
            {
                if (riderOut) { rydeRider.Body.position = session.player.transform.position + session.player.transform.right * 2.2f; rydeRider.Body.gameObject.SetActive(true); Destroy(rydeRider.Body.gameObject, 6f); }
                else Destroy(rydeRider.Body.gameObject);
            }
            rydeRider = null;
            ryde = null;
            rydeNext = Time.time + 35f;
        }

        int chopSales;

        /// <summary>Crew: a jacked car parked still in the chop bay is sold. The car stays for the mechanic to strip.</summary>
        void TickChopSale(float dt, Vector3 pos)
        {
            var user = session.player.GetComponent<VehicleUser>();
            var car = user != null ? user.Car : null;
            if (car == null || car.stats == null || car.stats.id != "jacked" || !ChopShop.Spot(out var bay)) { sellT = 0f; return; }
            Aim(bay, "CHOP");
            float d = Flat(car.transform.position, bay);
            if (SpawnBodies && d < 80f) JobStage.Warm();   // the back room's picture, before it is needed
            if (d > WeaponShop.BayReach) { sellT = 0f; ShiftBoard.Prompt = d < 60f ? "Stop in the bay. The chop shop pays $" + JobPay.ChopSaleCash + "." : ""; return; }
            if (Mathf.Abs(car.Speed) > 0.6f) { sellT = 0f; ShiftBoard.Prompt = "Stop in the bay. The chop shop pays $" + JobPay.ChopSaleCash + "."; return; }
            sellT += dt;
            ShiftBoard.Prompt = "Stop in the bay. The chop shop pays $" + JobPay.ChopSaleCash + ".";
            if (sellT < ChopRule.SellSeconds) return;
            sellT = 0f;
            user.Exit();
            car.hasDriver = false;
            car.name = "Hot car";
            ChopShop.Waiting = car;
            ChopShop.Since = Time.time;
            Pay(JobPay.For(JobVerb.ChopSale, 1));
            session.Say("Sold to the chop shop. $" + JobPay.ChopSaleCash + ".", 3f);
            if (Stage(new StageView { Set = StageView.Money, Key = ++chopSales, Title = "THE BACK ROOM  \u00b7  $" + JobPay.ChopSaleCash }, Look("boss-chopshop") ?? Look(SuspectLooks[chopSales % SuspectLooks.Length]))) JobStage.Hold(4.6f, "", true);
            Debug.Log("[Chop] crew sold a jacked car");
        }

        /// <summary>Mechanic: a hot car in the chop bay comes first. Strip the doors, the hood and the wheels; each part pays.
        /// With no crew player bringing cars, an NPC crew drops one off now and then. False when there is no hot car.</summary>
        bool TickChop(float dt, Vector3 pos, bool hold)
        {
            if (SpawnBodies) ChopRoom.Warm();   // the shop's pictures, before a car is in the door
            // the last part is off: a look at what is left of the car, then back out on the street
            if (chopOutro > 0f)
            {
                chopOutro -= dt; ClaimUse(); ShiftBoard.Prompt = "";
                ChopScene.Step(dt, Vector2.zero, false, 0f, null, ChopWork.WheelCount, out _);
                if (chopOutro <= 0f) { ExitChop(); chop = null; chopCar = null; }
                return true;
            }
            // any car he drives into the bay goes up to be stripped; an ordered one pays the order too
            if (!ChopShop.Has && TickDriveIn(pos)) return true;
            if (!ChopShop.Has && boostCar != null) return TickBoost(pos);
            if (!ChopShop.Has && SpawnBodies && Time.time >= ChopShop.NextCrewDrop)
            {
                if (ChopRule.IsBoostOrder(chopDrops++) && OrderBoost()) return true;
                CrewDrop();
            }
            if (!ChopShop.Has) { ExitChop(); chop = null; chopCar = null; return false; }
            var car = ChopShop.Waiting;
            if (car != chopCar) { chopCar = car; chop = new ChopWork(); ChopCop(car, false); }
            if (TickChopCop(dt, car)) { ExitChop(); return true; }
            if (!chopInside)
            {
                // outside: walk up to the hot car at the shop door and press Use, and it rolls in (ChopScene)
                Aim(car.transform.position, "CHOP");
                bool atCar = Flat(pos, car.transform.position) <= ChopRule.ClaimMeters;
                if (!atCar) { ShiftBoard.Prompt = "Strip the hot car at the shop. " + chop.Left + " parts left."; return true; }
                ClaimUse();
                ShiftBoard.Prompt = car == boostOrdered ? "Press Use to roll it into the shop." : "A crew dropped this one off. Press Use to roll it into the shop.";
                if (UseDown()) EnterChop(car);
                return true;
            }
            // inside the shop (ChopRoom): he walks round the car on the stick, and Use cuts the part he is at or walks him to
            // the next one. Each is a hold; a tap keeps it going. The seconds count only once he is at the part.
            ClaimUse();
            if (UseDown()) chopLatch = ChopWork.SecondsFor(chopNear) + 0.4f;
            bool working = hold || chopLatch > 0f;
            var move = PlayerControls.Instance != null ? PlayerControls.Instance.Move : Vector2.zero;
            bool ready = ChopScene.Step(dt, move, working, chop.Share, chop.Done, chop.WheelsOff, out int near);
            if (near != chopNear) { chopNear = near; if (chopLatch > 0f && near >= 0) chopLatch = ChopWork.SecondsFor(near) + 0.4f; }   // a tap does the whole part he walks to
            if (chopLatch > 0f && ready) chopLatch -= dt;
            string say = near >= 0 ? "Hold USE to take the " + ChopWork.Parts[near] + " off." : "Walk round the car, or hold USE for the next part.";
            ShiftBoard.Prompt = "";
            var pay = chop.Tick(dt, near, working && ready);
            ChopScene.Draw(ChopWork.Parts, chop.Done, near, chop.Share, chopCop != null ? say + "  A beat cop is on his way." : say, chop.WheelsOff);
            if (!pay.Paid) return true;
            chopLatch = 0f;
            Pay(pay);
            if (car.stats != null) car.hp = Mathf.Max(1f, car.hp - car.stats.hp * 0.2f);
            if (!chop.Complete) { session.Say("Stripped the " + ChopWork.Parts[chop.Finished] + ".", 1.5f); return true; }
            session.Say(chopCop != null ? "Stripped, and gone before the cop got here." : "Stripped. That car is parts now.", 3f);
            if (car == boostOrdered) { Pay(JobPay.For(JobVerb.BoostOrder, 1)); session.Say("The buyer got his parts. Order paid, +$" + JobPay.BoostOrderCash + ".", 3f); }
            boostOrdered = null;
            ChopCop(null, false);
            ChopScene.Finish(ChopWork.Parts, chop.Done);
            chopOutro = ChopScene.OutroSeconds;
            Destroy(car.gameObject);
            ChopShop.Waiting = null;
            ChopShop.NextCrewDrop = Time.time + ChopRule.CrewDropEvery;
            ChopShop.Hot++;
            if (ChopShop.Hot >= ChopRule.CarsPerRaid)
            {
                ChopShop.Hot = 0;
                session.AddHeat(3f);
                session.Say("Word is out about the chop shop. The police are coming.", 4f);
            }
            return true;
        }

        Worker chopCop;
        float chopCopT;
        bool chopInside;
        int chopNear = -1;
        PlayerMotor chopMotor;
        bool chopMotorWas;

        void EnterChop(CarController car)
        {
            if (chopInside) return;
            chopInside = true;
            chopLatch = 0f; chopNear = -1;
            chopMotor = session.player.GetComponent<PlayerMotor>();
            if (chopMotor != null) { chopMotorWas = chopMotor.enabled; chopMotor.enabled = false; }
            ChopScene.Open(car, CarName(car), chopMotor);
            session.Say("The door rolls down behind it.", 2f);
        }

        float chopOutro;

        void ExitChop()
        {
            chopOutro = 0f;
            if (!chopInside) return;
            chopInside = false;
            if (chopMotor != null) chopMotor.enabled = chopMotorWas;
            chopMotor = null;
            ChopScene.Close();
        }

        /// <summary>Every third hot car once the shop has had two, a beat cop strolls over from down the street. Strip it
        /// before he gets to the bay, or he impounds it and the shop gets hot.</summary>
        void ChopCop(CarController car, bool keep)
        {
            if (chopCop != null && chopCop.Body != null && !keep) Destroy(chopCop.Body.gameObject);
            chopCop = null; chopCopT = 0f;
            if (car == null || !SpawnBodies || ChopShop.Hot < 2 || (chopsSeen++ % 3) != 0) return;
            var from = car.transform.position + car.transform.forward * 34f; from.y = car.transform.position.y;
            chopCop = SpawnNamed(LookPool("cop-rp-m-1"), "Beat cop", from);
            session.Say("A beat cop is walking this way. Strip it fast.", 3f);
        }
        int chopsSeen;

        bool TickChopCop(float dt, CarController car)
        {
            if (chopCop == null || chopCop.Body == null) return false;
            chopCopT += dt;
            if (chopCopT < 2f) return false;
            if (!MoveTo(chopCop, car.transform.position, 2.4f)) return false;
            // he made it to the bay with the car still there
            session.Say("The cop impounded the hot car. The shop is hot now.", 3.5f);
            session.AddHeat(2f);
            Destroy(car.gameObject);
            ChopShop.Waiting = null;
            ChopShop.NextCrewDrop = Time.time + ChopRule.CrewDropEvery;
            Destroy(chopCop.Body.gameObject, 6f);
            chopCop = null;
            return true;
        }

        static Vector3 PartPoint(CarController car, int part, float len, float wid)
        {
            ChopWork.Spot(part, len, wid, out float x, out float z);
            var p = car.transform.TransformPoint(new Vector3(x, 0f, z));
            p.y = car.transform.position.y;
            return p;
        }

        /// <summary>No crew player brought a car: an NPC crew leaves a parked car from near the garage in the bay.</summary>
        // boost orders: the mechanic steals the ordered car and drives it into the bay
        int chopDrops;
        CarController boostCar, boostOrdered;
        string boostName = "";
        float boostUntil;

        bool OrderBoost()
        {
            if (!ChopShop.Spot(out var bay) || cabPlaces == null && (cabPlaces = CabPlaces()) == null) return false;
            if (cabPlaces.Count == 0) return false;
            var place = PickPlace(bay, 60f, 200f, chopDrops * 7 + 3);
            var mark = ChopMark(place.at);
            if (mark == null) return false;
            var car = ParkedCars.Take(mark);
            if (car == null || car.stats == null) return false;
            car.hasDriver = false;
            JobVehicleSpot.EnsureClear(car);
            boostCar = car;
            boostName = place.name;
            boostUntil = Time.time + 240f;
            ChopShop.NextCrewDrop = Time.time + ChopRule.CrewDropEvery;
            session.Say("Order in: a buyer wants " + (CarName(car).StartsWith("SUV") || "aeiouAEIOU".IndexOf(CarName(car)[0]) >= 0 ? "an " : "a ") + CarName(car) + ". There's one parked near " + boostName + ". Boost it and bring it to the shop.", 4f);
            return true;
        }

        static string CarName(CarController car) => ParkedCars.Called(car.stats?.id);

        bool TickBoost(Vector3 pos)
        {
            if (boostCar == null || !boostCar.gameObject.activeInHierarchy || Time.time > boostUntil) { if (boostCar != null) session.Say("The buyer moved on.", 2f); boostCar = null; return false; }
            var user = session.player.GetComponent<VehicleUser>();
            bool inIt = user != null && user.Car == boostCar;
            if (!inIt)
            {
                Aim(boostCar.transform.position, "BOOST");
                if (user != null && user.Car == null) user.Prefer(boostCar);   // the one he was sent for, whatever is parked next to it
                ShiftBoard.Prompt = "Chop shop: boost the " + CarName(boostCar) + " near " + boostName + ".";
                return true;
            }
            ChopShop.Spot(out var bay);
            Aim(bay, "SHOP");
            ShiftBoard.Prompt = "Chop shop: drive it to the shop door.";
            return true;
        }

        /// <summary>Driving a car (not the job's own tow truck) and stopped in the bay with none waiting: it goes up to be
        /// stripped and he steps out.</summary>
        bool TickDriveIn(Vector3 pos)
        {
            if (!ChopShop.Spot(out var bay)) return false;
            var user = session.player.GetComponent<VehicleUser>();
            var car = user != null ? user.Car : null;
            if (car == null || car.bike || car == towTruck || car == towCar || car.stats == null || car.stats.hp >= StreetEmpire.Sim.CarPhysics.BigHp) return false;
            float d = Flat(pos, bay);
            if (d > 18f) return false;
            if (d > ChopRule.BayMeters || Mathf.Abs(car.Speed) > 2f) { Aim(bay, "SHOP"); ShiftBoard.Prompt = "Chop shop: pull up to the shop door."; return true; }
            user.Exit();
            car.hasDriver = false;
            car.name = "Hot car";
            float yaw = car.transform.eulerAngles.y;
            car.Place(bay, yaw);
            ChopShop.Waiting = car;
            ChopShop.Since = Time.time;
            if (car == boostCar) { boostOrdered = car; boostCar = null; }
            chopCar = car; chop = new ChopWork(); ChopCop(car, false);
            EnterChop(car);
            return true;
        }

        void CrewDrop()
        {
            ChopShop.NextCrewDrop = Time.time + 20f;
            if (!ChopShop.Spot(out var bay)) return;
            var mark = ChopMark(bay);
            if (mark == null) return;
            var car = ParkedCars.Take(mark);
            if (car == null) return;
            car.hasDriver = false;
            car.name = "Hot car";
            car.Place(bay, car.transform.eulerAngles.y);
            JobVehicleSpot.EnsureClear(car);
            ChopShop.Waiting = car;
            ChopShop.Since = Time.time;
            session.Say("A crew dropped a hot car at the chop shop.", 3f);
            Debug.Log("[Chop] NPC crew dropped a hot car");
        }

        /// <summary>Patrol: answer the nearest call first (get there, secure it: the tape goes up for the detectives), and
        /// between calls pull over traffic. Every fourth driver runs, and then it is a chase.</summary>
        void TickPatrol(float dt, Vector3 pos, bool hold)
        {
            EnsureCruiser(pos);
            if (releaseCar != null && releaseAt > 0f && Time.time >= releaseAt) { releaseCar.stopped = false; releaseCar = null; releaseAt = -1f; }
            if (runner != null) { TickRunner(dt, pos, hold); return; }
            if (stop != null && stop.Phase > 0 && stop.Phase < 4 && stopCar != null) { TickStop(dt, pos, hold); return; }
            var call = IncidentFeed.Board.Nearest(ShiftIds.Investigator, pos.x, pos.z, IncidentFeed.Now, 220f);
            if (call != null && call.Secured) call = UnsecuredCall(pos);
            if (call == null && BadgeStory.Wants(JobVerb.Secure) && Time.time >= nextStoryCall)
            {
                // the chapter is about calls: with a quiet radio, one comes in
                nextStoryCall = Time.time + 8f;
                sceneKind = sceneKind == IncidentKind.StolenCar ? IncidentKind.Robbery : IncidentKind.StolenCar;
                call = IncidentFeed.Report(sceneKind, ScenePoint(pos), sceneKind == IncidentKind.Robbery);
                if (call != null && call.Secured) call = null;
            }
            if (call != null) { TickSecure(dt, pos, hold, call); return; }
            if (ToCruiser(pos)) return;   // a stop is made from the car
            var car = TrafficAhead(pos);
            if (car == null) { ShiftBoard.Prompt = "Patrol the streets."; return; }
            stopCar = car;
            stopSpeed = car.speed;
            stop = new TrafficStop();
            stop.Begin(stops % PatrolRule.RunEvery == PatrolRule.RunEvery - 1);
            stops++;
            TickStop(dt, pos, hold);
        }

        // the patrol car: parked at the curb near him when the shift starts and again when he has lost it. Its roof lights run
        // on the way to a call and in a chase, and traffic pulls over for them. He used to have to borrow a parked car.
        CarController squad;
        EmergencyLights squadLights;
        float nextStoryCall, nextSquadTry, respondT = -10f;

        void EnsureCruiser(Vector3 pos)
        {
            if (!SpawnBodies || session.cruiserTemplate == null) return;
            var user = session.player.GetComponent<VehicleUser>();
            bool driving = squad != null && user != null && user.Car == squad;
            if (squad == null || squad.Wrecked || (!driving && Flat(squad.transform.position, pos) > 160f))
            {
                if (InCar() || Time.time < nextSquadTry) return;
                nextSquadTry = Time.time + 3f;
                if (squad != null) Destroy(squad.gameObject);
                squad = ParkWorkVehicle(session.cruiserTemplate, "Patrol car");
                if (squad == null) return;
                squadLights = EmergencyLights.FitPolice(squad.gameObject);
                session.Say("Your patrol car is parked close by.", 2.5f);
            }
            bool chasing = stop != null && stop.Phase > 0 && stop.Phase < 4 && stopCar != null;
            bool code = driving && (chasing || Time.time - respondT < 0.5f);
            if (squadLights != null) squadLights.on = code || (chasing && stop.Phase == 2 && Flat(squad.transform.position, stopCar.transform.position) < 30f);
            JobCar.Lights = code && !chasing ? squad.transform : null;
        }

        /// <summary>The way to his car on foot, until he is in it. False once he has it, or is close enough to work on foot.</summary>
        bool ToCruiser(Vector3 pos)
        {
            if (squad == null || InCar() || Flat(squad.transform.position, pos) > 60f) return false;
            Aim(squad.transform.position, "PATROL CAR");
            ShiftBoard.Prompt = "Patrol: get in your car.";
            return true;
        }

        Incident UnsecuredCall(Vector3 pos)
        {
            Incident best = null; float bd = 220f * 220f;
            var all = IncidentFeed.Board.All;
            for (int i = 0; i < all.Count; i++)
            {
                var inc = all[i];
                if (inc.Secured || !inc.OpenFor(ShiftIds.Investigator)) continue;
                float dx = inc.X - pos.x, dz = inc.Z - pos.z, d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = inc; }
            }
            return best;
        }

        void TickSecure(float dt, Vector3 pos, bool hold, Incident call)
        {
            CrimeScene.Settle(call);
            var at = new Vector3(call.X, 0f, call.Z);
            Aim(at, "CALL");
            respondT = Time.time;
            if (secure == null) secure = new HoldJob(JobVerb.Secure, PatrolRule.HoldSecure);
            if (call != secureCall) { secureCall = call; secureLatch = 0f; runnerFor = -1; }
            // one call in three, the suspect is still there and bolts when the patrol gets close
            if (call.Seed % 3 == 1 && runnerFor != call.Id && SpawnBodies && Flat(pos, at) < 22f)
            {
                runnerFor = call.Id;
                var from = at + (at - pos).normalized * 5f;
                var who = SpawnNamed(LookPool(SuspectLooks[call.Seed % SuspectLooks.Length]), "Suspect", from);
                if (who != null && who.Body != null) { StartRunner(who, true, JobPay.For(JobVerb.Arrest, 1)); session.Say("Suspect running! Get him.", 2.5f); return; }
            }
            if (Flat(pos, at) > 5f) { secureLatch = 0f; secure.Tick(dt, false, false); ShiftBoard.Prompt = "Respond to the call: " + IncidentKind.Name(call.Kind) + "."; return; }
            ClaimUse();
            if (UseDown()) secureLatch = PatrolRule.HoldSecure + 0.4f;
            bool working = hold || secureLatch > 0f;
            if (secureLatch > 0f) secureLatch -= dt;
            ShiftBoard.Prompt = "Hold to secure the scene.";
            var pay = secure.Tick(dt, working, true);
            if (!pay.Paid) return;
            secureLatch = 0f;
            IncidentFeed.Secure(call);
            Pay(pay);
            // the tape goes up with the victim and the witnesses; the detectives work it from here
            System.Func<string, Vector3, Transform> person = null;
            if (SpawnBodies) person = (slug, p) => { var w = SpawnNamed(LookPool(slug), "Scene person", p); return w.Body; };
            var taped = CrimeScene.Stage(call, transform, person);
            taped.ClearAfter(150f);
            session.Say("Scene secured. Detectives are on the way.", 3f);
        }

        // a foot chase (Sim/Jobs/FootChase.cs): a patrol suspect or a cab fare who skipped out
        Worker runner;
        FootChase chase;
        bool runnerCop;
        PayLine runnerPay;
        int runnerFor = -1;
        float runnerLatch;

        void StartRunner(Worker who, bool cop, PayLine pay)
        {
            runner = who; runnerCop = cop; runnerPay = pay; chase = new FootChase(); runnerLatch = 0f;
            var body = who.Body.GetComponent<NpcBody>(); if (body != null) body.SetDown(false);
        }

        void TickRunner(float dt, Vector3 pos, bool hold)
        {
            if (runner == null || runner.Body == null) { runner = null; return; }
            var p = runner.Body.position;
            float meters = Flat(pos, p);
            if (chase.State == ChaseState.Running)
            {
                var away = p - pos; away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                MoveTo(runner, p + away.normalized * 6f, FootChase.RunSpeed);
            }
            if (chase.State == ChaseState.Down && meters <= FootChase.ReachMeters)
            {
                ClaimUse();
                if (UseDown()) runnerLatch = FootChase.HoldSeconds + 0.4f;
            }
            bool working = hold || runnerLatch > 0f;
            if (runnerLatch > 0f) runnerLatch -= dt;
            chase.Tick(dt, meters, working);
            Aim(p, runnerCop ? "SUSPECT" : "FARE");
            if (chase.Event == ChaseState.Down)
            {
                var b = runner.Body.GetComponent<NpcBody>(); if (b != null) b.SetDown(true);
                session.Say(runnerCop ? "Got him down." : "Got him.", 1.5f);
            }
            if (chase.State == ChaseState.Running) { ShiftBoard.Prompt = runnerCop ? "Stay on him." : "Catch the fare."; return; }
            if (chase.State == ChaseState.Down) { ShiftBoard.Prompt = runnerCop ? "Hold to cuff." : "Hold to collect the fare."; return; }
            if (chase.State == ChaseState.Done)
            {
                Pay(runnerPay);
                session.Say(runnerCop ? "Cuffed. They are headed in." : "He paid up. Every cent.", 2.5f);
                Destroy(runner.Body.gameObject, runnerCop ? 0.5f : 6f);
                if (!runnerCop) { var b = runner.Body.GetComponent<NpcBody>(); if (b != null) b.SetDown(false); }
            }
            else session.Say(runnerCop ? "He got away." : "He got away with the fare.", 2.5f);
            if (chase.State == ChaseState.Lost) Destroy(runner.Body.gameObject, 4f);
            runner = null;
        }

        void TickStop(float dt, Vector3 pos, bool hold)
        {
            var car = stopCar;
            var carPos = car.transform.position;
            Vector3 window = car.transform.TransformPoint(new Vector3(-1.5f, 0f, 0.4f));
            float meters = Flat(pos, carPos);
            bool atWindow = Flat(pos, window) <= 1.9f; if (SpawnBodies && meters < 40f) JobStage.WarmStreet();
            // at the window of a driver who is not running: run the plate and make the call (Sim/Jobs/Patrol.cs PlateCheck)
            if (stop.Phase == 2 && atWindow && !stop.Runs) { TickPlate(dt, car, window, hold); return; }
            if (stop.Phase == 2 && atWindow) { ClaimUse(); if (UseDown()) ticketLatch = PatrolRule.HoldTicket + 0.4f; }
            bool working = hold || ticketLatch > 0f;
            if (ticketLatch > 0f) ticketLatch -= dt;
            var pay = stop.Tick(dt, meters, atWindow, working);
            switch (stop.Event)
            {
                case StopEvent.PulledOver: car.stopped = true; session.Say("They pulled over. Walk up to the driver.", 3f); break;
                case StopEvent.Ran: car.stopped = false; car.speed = Mathf.Max(stopSpeed * 2f, 15f); session.Say("He took off! Stay on him.", 3f); break;
                case StopEvent.Ticketed: Pay(pay); session.Say("Ticket written. $" + JobPay.TicketCash + ".", 2.5f); Release(car, 2f); return;
                case StopEvent.Caught: car.stopped = true; Pay(pay); session.Say("Pulled him out. Cuffed.", 3f); Release(car, 8f); return;
                case StopEvent.Lost: session.Say("He got away.", 2.5f); Release(car, 0f); return;
            }
            if (stop.Phase == 1) { Aim(carPos, "STOP"); ShiftBoard.Prompt = "Pull over the car. Stay behind it."; }
            else if (stop.Phase == 2) { Aim(window, "DRIVER"); ShiftBoard.Prompt = atWindow ? "Hold to write the ticket." : "Walk up to the driver."; }
            else if (stop.Phase == 3) { Aim(carPos, "CHASE"); ShiftBoard.Prompt = "Stay on him."; }
        }

        PlateCheck plate;
        static readonly string[] CallNames = { StopCall.Name(0), StopCall.Name(1), StopCall.Name(2), StopCall.Name(3) };
        float plateLatch;

        void TickPlate(float dt, JobCar car, Vector3 window, bool hold)
        {
            if (plate == null) { plate = new PlateCheck(Mathf.Abs(car.GetInstanceID()) + stops * 3); plateLatch = 0f; }
            Aim(window, "DRIVER");
            ClaimUse();
            bool tapped = UseDown();
            // a tap on the phone runs the plate or the search on its own; in the call step a tap is the call
            if (tapped && plate.Step != 1) plateLatch = (plate.Step == 0 ? PlateCheck.RunSeconds : PlateCheck.SearchSeconds) + 0.3f;
            bool working = hold || plateLatch > 0f;
            if (plateLatch > 0f) plateLatch -= dt;
            plate.Tick(dt, working, tapped && plate.Step == 1);
            ShiftBoard.Prompt = "Patrol: " + plate.Instruction();
            if (plate.Event == PlateCheck.Revealed) { plateLatch = 0f; session.Say(Plate.Read(plate.Status), 3f); }
            else if (plate.Event == PlateCheck.RightCall && !plate.Done) { plateLatch = 0f; session.Say("Step out of the car.", 2f); }
            if (!InCar())
                Stage(new StageView { Set = StageView.Window, Key = stops, Act = plate.Status, Step = plate.Step, Choice = plate.Showing, Working = working && plate.Step != 1, Tapped = tapped, Leavable = true, Title = "PATROL  \u00b7  TRAFFIC STOP", Car = car.transform, Truck = session.cruiserTemplate != null ? session.cruiserTemplate.transform : null,
                    K = plate.Step == 0 ? plate.Hold / PlateCheck.RunSeconds : plate.Step == 2 ? plate.Hold / PlateCheck.SearchSeconds : 0f,
                    Line = plate.Step == 1 ? Plate.Read(plate.Status) + " Tap USE on your call." : plate.Instruction(), Options = plate.Step == 1 ? CallNames : null }, Look(CivilianLooks.At(stops)));
            if (!plate.Done) return;
            JobStage.Hold(2.4f, "", plate.Good);
            foreach (var pay in plate.Pay()) Pay(pay);
            session.Say(plate.Outcome(), 3f);
            bool cuffed = plate.Good && (plate.Status == Plate.Warrant || plate.Status == Plate.Contraband);
            bool drives = !plate.Good && plate.Status == Plate.Warrant;
            stop.Phase = 4;
            plate = null;
            if (drives) { car.stopped = false; car.speed = Mathf.Max(stopSpeed * 2f, 15f); Release(car, 0f); }
            else Release(car, cuffed ? 8f : 2f);
        }

        void Release(JobCar car, float after)
        {
            car.speed = stopSpeed > 0f ? stopSpeed : 8f;
            ticketLatch = 0f;
            stopCar = null;
            if (after <= 0f) { car.stopped = false; return; }
            releaseCar = car;
            releaseAt = Time.time + after;
        }

        /// <summary>A moving car in traffic 8 to 50 m off, roughly the way he is facing.</summary>
        JobCar TrafficAhead(Vector3 pos)
        {
            var fwd = session.player.transform.forward; fwd.y = 0f;
            JobCar best = null; float bd = float.MaxValue;
            foreach (var c in JobCar.All)
            {
                if (c == null || !c.enabled || c.routed || c.stopped || c == releaseCar) continue;
                var to = c.transform.position - pos; to.y = 0f;
                float d = to.magnitude;
                if (d < 8f || d > 50f) continue;
                float score = d - 15f * Vector3.Dot(to / d, fwd);
                if (score < bd) { bd = score; best = c; }
            }
            return best;
        }

        /// <summary>The route runs past real places, the bus pulled into the near lane, with the riders waiting on the walk
        /// and stepping off at the next stop (it stopped in the middle of the road with nobody there).</summary>
        void TickBus(float dt, Vector3 pos)
        {
            if (playerBus == null) playerBus = new BusRoute();
            if (busStops == null) busStops = BusStops();
            int i = playerBus.Stop;
            bool trouble = playerBus.Waiting && busTrouble != null && busTrouble.State == BusTrouble.Brewing;
            if (!trouble && ToOwn(ref ownBus, session.busTemplate, "bus", "BUS", pos)) return;
            var stop = busStops.Count == BusRoute.StopCount ? busStops[i].lane : StopAt(i);
            string name = busStops.Count == BusRoute.StopCount ? busStops[i].name : "the stop";
            if (riderStop != i) WaitRiders(i);
            Aim(stop, "STOP");
            if (SpawnBodies && Flat(pos, stop) < 60f) JobStage.WarmRide(2);
            bool at = Flat(pos, stop) <= Arrive + 1f;
            int boarding = at && !playerBus.Waiting ? riders.Count : 0;
            bool other = OtherPlayerBoarding(stop);
            ShiftBoard.Prompt = playerBus.Waiting ? "Waiting at the stop." : "Drive to the stop at " + name + ".";
            bool was = playerBus.Waiting;
            int aboard = playerBus.Aboard;
            // a rider starting a fight at the door holds the bus at the stop until it is dealt with
            if (playerBus.Waiting && busTrouble != null && busTrouble.State == BusTrouble.Brewing) { TickBusTrouble(dt, pos, stop, Holding()); return; }
            var pay = playerBus.Tick(dt, at, boarding, other);
            if (!was && playerBus.Waiting)
            {
                // on they get
                foreach (var r in riders) if (r != null) r.SetActive(false);
                onBoard.AddRange(riders); riders.Clear();
                if (BusTrouble.Starts(busStopsDone) && SpawnBodies) StartBusTrouble(i);
            }
            // from the front of the bus: they come up, pay and sit down
            if (InCar() && onBoard.Count > 0 && !(playerBus.Waiting && busTrouble != null && busTrouble.State == BusTrouble.Brewing))
            {
                var up = new Transform[Mathf.Min(3, onBoard.Count)]; for (int r = 0; r < up.Length; r++) up[r] = onBoard[r] != null ? onBoard[r].transform : null;
                Stage(new StageView { Set = StageView.Bus, Key = busStopsDone * 2, Title = "BUS  \u00b7  " + name.ToUpperInvariant() }, up);
                if (pay.Verb != 0) JobStage.Hold(1.2f, "", true);
            }
            if (pay.Verb == 0) return;
            busStopsDone++;
            Pay(pay);
            if (pay.Cash > 0) session.Say("Fares paid. $" + pay.Cash, 2f);
            // and off they get, up the walk
            var walk = busStops.Count == BusRoute.StopCount ? busStops[i].walk : stop;
            int k = 0;
            foreach (var r in onBoard)
            {
                if (r == null) continue;
                r.transform.position = walk + StreetSpot.Along(stop, walk) * (0.8f * k++);
                r.SetActive(true);
                Destroy(r, 7f);
            }
            onBoard.Clear();
        }

        // trouble at the door (Sim/Jobs/ShiftWork.cs BusTrouble)
        BusTrouble busTrouble;
        Worker rowdy;
        int busStopsDone;

        void StartBusTrouble(int stopIndex)
        {
            busTrouble = new BusTrouble();
            var walk = busStops.Count == BusRoute.StopCount ? busStops[stopIndex].walk : StopAt(stopIndex);
            rowdy = SpawnNamed(LookPool(SuspectLooks[busStopsDone % SuspectLooks.Length]), "Rowdy rider", walk);
            session.Say(Peace.On ? "A rider is making trouble at the door!" : "A rider is starting a fight at the door!", 3f);
        }

        void TickBusTrouble(float dt, Vector3 pos, Vector3 stop, bool hold)
        {
            var user = session.player.GetComponent<VehicleUser>();
            bool inBus = user != null && user.Car != null;
            float speed = inBus ? user.Car.Speed : 0f;
            var at = rowdy != null && rowdy.Body != null ? rowdy.Body.position : stop;
            bool door = !inBus && Flat(pos, at) <= BusTrouble.DoorMeters;
            if (door) ClaimUse();
            Aim(at, "RIDER");
            int left = Mathf.CeilToInt(BusTrouble.FuseSeconds - busTrouble.T);
            ShiftBoard.Prompt = door ? "Hold to put him off the bus." : inBus ? "Bus: get out and deal with him. " + left + "s" : "Bus: get to the door. " + left + "s";
            busTrouble.Tick(dt, Mathf.Abs(speed) < BusTrouble.StopSpeed, door, hold || (door && UseDown()));
            if (door && rowdy != null && rowdy.Body != null)
                Stage(new StageView { Set = StageView.Bus, Key = busStopsDone * 2 + 1, Act = 1, K = busTrouble.Hold / BusTrouble.HoldSeconds, Working = hold, Leavable = true, Title = "BUS  \u00b7  TROUBLE AT THE DOOR", Line = "Hold USE to put him off the bus. " + left + "s" }, rowdy.Body);
            if (busTrouble.Event == BusTrouble.Spilled) JobStage.Close();
            if (busTrouble.Event == BusTrouble.Handled)
            {
                JobStage.Hold(1.8f, "", true);
                Pay(JobPay.For(JobVerb.BusTrouble, 1));
                session.Say("He's off. The riders cheer.", 2.5f);
                if (rowdy != null && rowdy.Body != null) walkers.Add((rowdy, at + (at - stop).normalized * 12f + Vector3.right * 4f, 6f));
                rowdy = null;
            }
            else if (busTrouble.Event == BusTrouble.Spilled)
            {
                // two riders hurt: their fares are gone, and it is a call for patrol and EMS
                playerBus.Aboard = Mathf.Max(0, playerBus.Aboard - BusTrouble.Hurt);
                if (!Peace.On) IncidentFeed.Report(IncidentKind.Fight, at, true);
                session.Say(Peace.On ? "Two riders had enough and walked. Fares gone." : "The fight spilled over. Two riders hurt, fares gone.", 3f);
                int downed = 0;
                foreach (var r in onBoard)
                {
                    if (r == null || downed >= BusTrouble.Hurt) continue;
                    r.transform.position = at + new Vector3(1.2f * (downed + 1), 0f, 0.8f);
                    r.SetActive(true);
                    var body = r.GetComponent<NpcBody>(); if (body != null && !Peace.On) body.SetDown(true);
                    Destroy(r, Peace.On ? 8f : 30f);
                    downed++;
                }
                onBoard.RemoveAll(r => r == null || r.activeSelf);
                if (rowdy != null && rowdy.Body != null) Destroy(rowdy.Body.gameObject, 20f);
                rowdy = null;
            }
        }

        List<(string name, Vector3 lane, Vector3 walk)> busStops;
        readonly List<GameObject> riders = new List<GameObject>();
        readonly List<GameObject> onBoard = new List<GameObject>();
        int riderStop = -1;

        /// <summary>Four places round the town in order of the way round it, each with its lane spot and its walk.</summary>
        List<(string, Vector3, Vector3)> BusStops()
        {
            var list = new List<(string, Vector3, Vector3)>();
            if (cabPlaces == null) cabPlaces = CabPlaces();
            if (cabPlaces.Count < BusRoute.StopCount) return list;
            var mid = Vector3.zero; foreach (var p in cabPlaces) mid += p.at; mid /= cabPlaces.Count;
            for (int q = 0; q < BusRoute.StopCount; q++)
            {
                // the place nearest each quarter of the way round, out at two thirds of the way to the edge
                float a = q * Mathf.PI * 0.5f + 0.4f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                (string name, Vector3 at) best = cabPlaces[0]; float bd = float.MaxValue;
                foreach (var p in cabPlaces)
                {
                    var to = p.at - mid; to.y = 0f;
                    float d = Vector3.Angle(to, dir) * 2f + Mathf.Abs(to.magnitude - 70f) * 0.3f;
                    if (d < bd) { bd = d; best = p; }
                }
                var lane = Curb(best.at, 6f, out var walk);
                list.Add((best.name, lane, walk));
            }
            return list;
        }

        /// <summary>The riders for the next stop wait on its walk: one to three of them.</summary>
        void WaitRiders(int i)
        {
            riderStop = i;
            foreach (var r in riders) if (r != null) Destroy(r);
            riders.Clear();
            if (!SpawnBodies || busStops == null || busStops.Count != BusRoute.StopCount) return;
            int n = 1 + (i % 3);
            var taken = new string[n];
            for (int k = 0; k < n; k++)
            {
                taken[k] = CivilianLooks.OtherThan(i + k, taken, k);
                var w = SpawnNamed(LookPool(taken[k]), "Bus rider", busStops[i].walk + StreetSpot.Along(busStops[i].lane, busStops[i].walk) * (0.9f * k));
                if (w != null && w.Body != null) riders.Add(w.Body.gameObject);
            }
        }

        /// <summary>A fare is a person waiting at a real place, going to another real place: a shop or a house, and now and
        /// then the owner from a car break-in or the victim of a robbery who needs a ride home (docs/ROLES.md, step 7).
        /// It was the same two markers every fare.</summary>
        void TickCab(float dt, Vector3 pos)
        {
            if (playerCab == null) playerCab = new CabFare();
            if (runner != null) { TickRunner(dt, pos, Holding()); return; }
            if (cabWait > 0f) { cabWait -= dt; ShiftBoard.Prompt = "Dispatch is slow for your rating. Next fare soon."; return; }
            if (ToOwn(ref ownCab, session.cabTemplate, "cab", "CAB", pos)) return;
            if (playerCab.Phase == 0) { playerCab.Begin(); PlanFare(pos); }
            if (playerCab.Phase == 1)
            {
                Aim(cabPick, "FARE");
                ShiftBoard.Prompt = "Pick up the fare at " + cabPickName + ".";
                if (cabRider != null && cabRider.Body != null && Flat(pos, cabPick) < 25f) { var b = cabRider.Body.GetComponent<NpcBody>(); if (b != null) b.Face(pos); }
                if (SpawnBodies && Flat(pos, cabPick) < 60f) JobStage.WarmRide(1);
                if (Flat(pos, cabPick) > Arrive + 2f) return;
                playerCab.ArrivePickup(); lastCab = pos; lastHp = CarHp();
                if (InCar() && cabRider != null && Stage(new StageView { Set = StageView.Cab, Key = fares * 2, Title = "CAB  \u00b7  " + cabDropName.ToUpperInvariant() }, cabRider.Body)) JobStage.Hold(3.6f, "", true);
                if (cabRider != null && cabRider.Body != null) cabRider.Body.gameObject.SetActive(false);
                session.Say(cabLine, 3.5f);
                return;
            }
            bool errand = playerCab.StopPending;
            Aim(errand ? cabStop : cabDrop, errand ? "STOP" : "DROP");
            float moved = Flat(pos, lastCab);
            lastCab = pos;
            float hp = CarHp();
            bool crashed = lastHp >= 0f && hp >= 0f && hp < lastHp - 0.5f;
            lastHp = hp;
            playerCab.Drive(dt, moved, crashed);
            if (crashed) session.Say(playerCab.Mood == CabMood.Calm ? "Passenger: \"Please! I said easy!\"" : "Passenger: \"Hey! Watch it!\"", 2f);
            string meter = " Meter $" + (JobPay.CabBase + (int)(playerCab.Meter / 10f) * JobPay.CabPerTenMeters);
            if (errand)
            {
                ShiftBoard.Prompt = "Cab: swing by " + cabStopName + " first." + meter;
                if (Flat(pos, cabStop) > Arrive + 2f) return;
                ShiftBoard.Prompt = "Cab: waiting on your passenger." + meter;
                if (playerCab.WaitAtStop(dt)) session.Say("Passenger: \"Thanks. Now " + cabDropName + ".\"", 2.5f);
                return;
            }
            string clock = playerCab.Mood == CabMood.Hurry ? (playerCab.Late ? " Late!" : " Hurry: " + Mathf.CeilToInt(playerCab.Limit - playerCab.Seconds) + "s.") : "";
            ShiftBoard.Prompt = "Drop them at " + cabDropName + "." + clock + meter;
            if (Flat(pos, cabDrop) > Arrive + 2f) return;
            int stars = CabRating.Stars(playerCab.Mood, playerCab.Crashes, playerCab.Late);
            var pay = playerCab.ArriveDrop();
            if (!pay.Paid) return;
            // one fare in six skips out at the curb: run him down and he pays
            if (fares % 6 == 4 && cabRider != null && cabRider.Body != null && SpawnBodies)
            {
                cabRider.Body.position = cabDropWalk;
                cabRider.Body.gameObject.SetActive(true);
                StartRunner(cabRider, false, pay);
                cabRider = null;
                session.Say("He jumped out without paying! Get him.", 3f);
                return;
            }
            Pay(pay);
            if (InCar() && cabRider != null && Stage(new StageView { Set = StageView.Cab, Key = fares * 2 + 1, Step = 1, Choice = stars, Title = "CAB  \u00b7  $" + pay.Cash }, cabRider.Body)) JobStage.Hold(3f, "", true);
            int sum = CabStarSum + stars, rides = CabRides + 1;
            PlayerPrefs.SetInt(CabSumKey, sum); PlayerPrefs.SetInt(CabRidesKey, rides);
            session.Say((pay.Also == JobVerb.CabTip ? "Fare paid, with a tip. " : "Fare paid. ") + stars + " stars. Your rating " + CabRating.Average(sum, rides).ToString("0.0") + ".", 3f);
            if (CabRating.Slow(sum, rides)) cabWait = CabRating.SlowWait;
            if (cabRider != null && cabRider.Body != null)
            {
                // out at the curb and off up the walk
                cabRider.Body.position = cabDropWalk;
                cabRider.Body.gameObject.SetActive(true);
                Destroy(cabRider.Body.gameObject, 8f);
                cabRider = null;
            }
        }

        Vector3 cabPick, cabDrop, cabDropWalk;
        string cabPickName = "", cabDropName = "", cabLine = "";
        Worker cabRider;
        List<(string name, Vector3 at)> cabPlaces;

        /// <summary>Pick the next fare: where they wait, where they go, and who they are.</summary>
        void PlanFare(Vector3 pos)
        {
            if (cabRider != null && cabRider.Body != null) Destroy(cabRider.Body.gameObject);
            cabRider = null;
            if (cabPlaces == null) cabPlaces = CabPlaces();
            int salt = fares++;
            // a scene nearby: its victim or owner needs a ride home
            Incident scene = null;
            foreach (var inc in IncidentFeed.Board.All)
                if ((inc.Kind == IncidentKind.Robbery || inc.Kind == IncidentKind.StolenCar) && Flat(new Vector3(inc.X, 0f, inc.Z), pos) < 260f) { scene = inc; break; }
            if (scene != null && salt % 3 == 1)
            {
                cabPick = Curb(new Vector3(scene.X, 0f, scene.Z), 6f, out _);
                cabPickName = "the " + IncidentKind.Name(scene.Kind) + " scene";
                cabLine = scene.Kind == IncidentKind.StolenCar ? "Passenger: \"They took my car. Just get me home.\"" : "Passenger: \"Get me out of here. Home, please.\"";
            }
            else if (cabPlaces.Count > 0)
            {
                var from = PickPlace(pos, 40f, 180f, salt);
                cabPick = Curb(from.at, 6f, out _);
                cabPickName = from.name;
                string[] lines = { "Passenger: \"Thanks for stopping.\"", "Passenger: \"I'm late. Step on it.\"", "Passenger: \"Take the long way, I'm in no hurry.\"", "Passenger: \"Finally. I've been out here forever.\"" };
                cabLine = lines[salt % lines.Length];
            }
            else { cabPick = Point(1, 10f, 28f); cabPickName = "the corner"; cabLine = "Passenger: \"Thanks.\""; }
            bool premium = CabRating.Premium(CabStarSum, CabRides) && salt % 3 == 2;
            if (cabPlaces.Count > 0)
            {
                var to = premium ? PickPlace(cabPick, 200f, 320f, salt * 7 + 3) : PickPlace(cabPick, 80f, 260f, salt * 7 + 3);
                cabDrop = Curb(to.at, 6f, out cabDropWalk);
                cabDropName = to.name;
            }
            else { cabDrop = Point(1, -14f, 36f); cabDropWalk = cabDrop; cabDropName = "the corner"; }
            // who is riding: a scene's victim is a plain ride; otherwise in turn hurry, calm, errand, normal
            int mood = scene != null && salt % 3 == 1 ? CabMood.Normal : (salt + 1) % CabMood.Count;
            if (mood == CabMood.Errand && cabPlaces.Count < 3) mood = CabMood.Normal;
            playerCab.SetMood(mood, Flat(cabPick, cabDrop));
            if (mood == CabMood.Errand)
            {
                var stop = PickPlace(cabPick, 40f, 140f, salt * 3 + 1);
                if (stop.name == cabDropName) stop = PickPlace(cabPick, 20f, 300f, salt * 5 + 2);
                cabStop = Curb(stop.at, 6f, out _);
                cabStopName = stop.name;
            }
            if (mood == CabMood.Hurry) cabLine = "Passenger: \"I'm late! " + Mathf.CeilToInt(playerCab.Limit) + " seconds to " + cabDropName + " and there's a tip in it.\"";
            else if (mood == CabMood.Calm) cabLine = "Passenger: \"Easy, please. I get car sick.\"";
            else if (mood == CabMood.Errand) cabLine = "Passenger: \"Swing by " + cabStopName + " first, I'll be quick.\"";
            if (premium) cabLine = "Premium fare: across town. " + cabLine;
            if (!SpawnBodies) return;
            Curb(cabPick, 6f, out var walk);
            cabRider = SpawnNamed(LookPool(CivilianLooks.At(salt)), "Cab fare", walk);
        }
        int fares;
        Vector3 cabStop;
        string cabStopName = "";
        float cabWait;
        // the driver's rating, kept on the phone (CabRating)
        const string CabSumKey = "cab.stars.sum", CabRidesKey = "cab.stars.rides";
        int CabStarSum => PlayerPrefs.GetInt(CabSumKey, 0);
        int CabRides => PlayerPrefs.GetInt(CabRidesKey, 0);

        /// <summary>Shops by their sign and houses, each with the name a fare would give.</summary>
        List<(string, Vector3)> CabPlaces()
        {
            var list = new List<(string, Vector3)>();
            foreach (var m in FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None))
            {
                string n = TurfWar.ShopName(m.model);
                if (n != null) list.Add(("the " + n, m.transform.position));
                else if (m.kind == "house") list.Add(("a house on the block", m.transform.position));
            }
            return list;
        }

        (string name, Vector3 at) PickPlace(Vector3 from, float near, float far, int salt)
        {
            var ok = new List<(string, Vector3)>();
            foreach (var p in cabPlaces) { float d = Flat(p.Item2, from); if (d >= near && d <= far) ok.Add(p); }
            if (ok.Count == 0) ok = cabPlaces;
            return ok[((salt % ok.Count) + ok.Count) % ok.Count];
        }

        /// <summary>The spot in the near lane beside a place (out from the nearest street's center line), and where a person
        /// stands on the walk there.</summary>
        Vector3 Curb(Vector3 near, float lane, out Vector3 walk) => StreetSpot.Curb(near, lane, session.streetX, session.streetZ, out walk);

        // EMS calls (Sim/Jobs/Trauma.cs): a different person at a different place each time, on a clock from the moment
        // the call comes in. Treat the injury, load him into a vehicle, get him to the clinic. Pay is by how he arrives.
        static readonly string[] PatientLooks = { "locals-m-3", "ped-f-1", "locals-m-1", "ped-f-2", "ped-m-3", "ped-f-3", "ped-m-4", "ped-f-4", "ped-m-5", "ped-f-5", "elder-f-1", "office-f-1", "elder-m-1" };
        int medicCalls;
        bool medicCall;
        Vector3 medicAt;
        string medicName = "";
        float medicWait;
        TraumaScene trauma;
        // a hot call: the crew from the fight is still there (HotScene)
        HotScene hot;
        readonly List<Health> hotCrew = new List<Health>();
        Incident hotCall;
        readonly List<Worker> patients = new List<Worker>();
        Vector3 clinicAt;
        bool clinicFound;
        float medicHp = -1f;

        void PlanMedicCall(Vector3 pos)
        {
            if (cabPlaces == null) cabPlaces = CabPlaces();
            int salt = medicCalls * 7 + 3;
            medicName = "the block"; medicAt = Point(2 + medicCalls, -8f, 18f + medicCalls * 6f);
            if (cabPlaces.Count > 0)
            {
                var place = PickPlace(pos, 35f, 160f, salt);
                medicName = place.name;
                medicAlong = StreetSpot.Along(Curb(place.at, 6f, out medicAt), medicAt);
            }
            int size = TraumaScene.SizeFor(medicCalls);
            trauma = new TraumaScene(medicCalls * 5 + 2 + (int)(Mathf.Abs(medicAt.x) + Mathf.Abs(medicAt.z)), size, Paramedic);
            medicCall = true;
            bool fight = !Peace.On && size > 1 && medicCalls % 2 == 1;
            hot = fight ? new HotScene() : null;
            hotCrew.Clear();
            // the fight goes on the room's incident board, so a patrol player can secure it for you
            hotCall = fight ? IncidentFeed.Report(IncidentKind.Fight, medicAt, true) : null;
            if (fight) session.Say("Call: a fight at " + medicName + ", " + size + " hurt. The crew is still there.", 4f);
            else if (size > 1) session.Say("Call: a crash at " + medicName + ", " + size + " hurt. Move!", 3.5f);
            else session.Say("Call: someone at " + medicName + ", " + Injury.Name(trauma.Cases[0].InjuryKind) + ". Move!", 3.5f);
        }

        Vector3 Clinic()
        {
            if (clinicFound) return clinicAt;
            clinicAt = Point(3, 30f, -30f);
            foreach (var m in FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None))
                if (m.model == "civic-clinic") { clinicAt = Curb(m.transform.position, 6f, out _); break; }
            clinicFound = true;
            return clinicAt;
        }

        bool InCar()
        {
            var user = session.player.GetComponent<VehicleUser>();
            return user != null && user.Car != null;
        }

        string Vitals() => " [" + trauma.Vitals() + "]";

        Vector3 PatientAt(int i) => i < patients.Count && patients[i] != null && patients[i].Body != null ? patients[i].Body.position : medicAt + PatientOffset(i);

        /// <summary>More than one hurt lie in a row down the sidewalk.</summary>
        Vector3 PatientOffset(int i) => i == 0 ? Vector3.zero : StreetSpot.Slide(medicAt + medicAlong * (i * 2.4f), medicAlong) - medicAt;
        Vector3 medicAlong = Vector3.right;

        void TickMedic(float dt, Vector3 pos, bool hold)
        {
            if (playerMedic == null) playerMedic = new HoldJob(JobVerb.Revive, 2f);
            if (medicWait > 0f) { medicWait -= dt; ShiftBoard.Prompt = "Waiting on the next call."; return; }
            if (!medicCall) { PlanMedicCall(pos); EnsureRig(pos); }
            RigLights(); if (SpawnBodies && Flat(pos, medicAt) < 60f) JobStage.WarmRig();
            // someone else down close by (a fight, a crash) while you are still on the way: a quick revive as before
            if (!trauma.OnScene && TickBystander(dt, pos, hold)) { trauma.Tick(dt, -1, false, false); return; }
            if (SpawnBodies && !trauma.Riding && Flat(pos, medicAt) < 70f) { EnsurePatients(); EnsureHotCrew(); }
            bool many = trauma.Cases.Count > 1;
            int active = -1;
            bool tapped = false;
            if (!trauma.OnScene)
            {
                var at = PatientAt(0);
                Aim(at, "PATIENT");
                ShiftBoard.Prompt = (many ? "Reach the scene at " : "Reach the patient at ") + medicName + "." + Vitals();
                // on foot with the rig closer than a far call: the rig first
                if (!InCar() && rig != null && Flat(pos, at) > 40f && Flat(pos, rig.transform.position) < Flat(pos, at))
                {
                    Aim(rig.transform.position, "RIG");
                    ShiftBoard.Prompt = "EMS: Get in your rig. The call is at " + medicName + "." + Vitals();
                }
                if (hot != null && hot.Hot)
                    ShiftBoard.Prompt = "EMS: Scene is not safe at " + medicName + ". Wait for police (" + Mathf.CeilToInt(HotScene.PoliceSeconds - hot.Wait) + "s) or go in hot for +$" + JobPay.HotBonus + "." + Vitals();
                // from the rig it says so as soon as he has pulled up near: at 4 m it meant parking on top of the patient
                if (Flat(pos, at) <= (InCar() ? 10f : Arrive + (many ? 3f : 0.5f)))
                {
                    if (InCar()) ShiftBoard.Prompt = "EMS: Get out and treat " + (many ? "them." : "him.") + Vitals();
                    else
                    {
                        trauma.Arrive();
                        session.Say(many ? trauma.Cases.Count + " hurt. Treat the worst first." : "He's " + Injury.Name(trauma.Cases[0].InjuryKind) + ".", 2.5f);
                    }
                }
            }
            else if (!trauma.ReadyToLoad && !trauma.Riding)
            {
                // working on whoever you stand over; the beam points to the one worst off
                float bd = Arrive + 1.2f;
                for (int i = 0; i < trauma.Cases.Count; i++)
                {
                    if (trauma.Cases[i].Stage != TraumaStage.Treat) continue;
                    float d = Flat(pos, PatientAt(i));
                    if (d <= bd) { bd = d; active = i; }
                }
                int worst = trauma.Worst();
                Aim(PatientAt(active >= 0 ? active : Mathf.Max(0, worst)), "PATIENT");
                if (active >= 0 && !InCar())
                {
                    ClaimUse(); tapped = UseDown();
                    var c = trauma.Cases[active];
                    string who = many ? Injury.Name(c.InjuryKind) + ": " : "";
                    ShiftBoard.Prompt = "EMS: " + who + c.Instruction() + Vitals();
                }
                else ShiftBoard.Prompt = (many ? "EMS: Get to the worst off, " + (worst >= 0 ? Injury.Name(trauma.Cases[worst].InjuryKind) : "") + "." : "Get back to the patient.") + Vitals();
                if (InCar()) active = -1;
            }
            else if (trauma.ReadyToLoad)
            {
                var at = PatientAt(0);
                for (int i = 0; i < trauma.Cases.Count; i++) if (trauma.Cases[i].Stage == TraumaStage.Load) { at = PatientAt(i); break; }
                Aim(at, "LOAD");
                ShiftBoard.Prompt = "EMS: " + (many ? "They're stable" : "He's stable") + " and on the stretcher. Pull a vehicle up to load." + Vitals();
                if (InCar() && Flat(pos, at) <= 7f + (many ? 3f : 0f))
                {
                    LoadPatients();
                    medicHp = CarHp();
                    session.Say("Loaded. Get to the clinic, easy on the bumps.", 3f);
                }
            }
            else
            {
                // treated in the back of the rig, that is where he is: get in and drive it
                if (inTheRig && rig != null && !rig.Wrecked && !DrivingRig())
                {
                    Aim(rig.transform.position, "RIG");
                    ShiftBoard.Prompt = "EMS: " + (many ? "They're" : "He's") + " in the back of your rig. Get in and drive to the clinic." + Vitals();
                    medicHp = -1f;
                    trauma.Tick(dt, -1, false, false);
                    if (trauma.AllLost) { session.Say("Lost him. Faster next time.", 3.5f); EndMedicCall(); }
                    return;
                }
                var clinic = Clinic();
                Aim(clinic, "CLINIC");
                float hp = CarHp();
                if (medicHp >= 0f && hp >= 0f && hp < medicHp - 0.5f) { trauma.Crash(); session.Say("Easy! They're getting worse.", 2f); }
                medicHp = hp;
                ShiftBoard.Prompt = "EMS: Get to the clinic." + Vitals();
                if (InCar() && Flat(pos, clinic) <= Arrive + 4f)
                {
                    bool was = Paramedic;
                    var pays = trauma.Deliver(hot != null && hot.WentInHot, was);
                    int cash = 0;
                    foreach (var pay in pays) { Pay(pay); cash += pay.Cash; }
                    emsDelivered = EmsDelivered + pays.Count;
                    PlayerPrefs.SetInt(DeliveredKey, emsDelivered);
                    string rank = !was && Paramedic ? " Promoted to Paramedic: you carry the defibrillator now, and the clinic pays you more."
                        : !Paramedic ? " EMT: " + EmsRank.ToGo(emsDelivered) + " more to Paramedic." : "";
                    if (pays.Count > 0) session.Say("Delivered to the clinic: " + trauma.Vitals() + ". $" + cash + "." + rank, 4.5f);
                    EndMedicCall();
                    return;
                }
            }
            trauma.Tick(dt, active, hold && active >= 0, tapped);
            TickHot(dt, active >= 0);
            // the work itself in the back of the rig (JobStage), unless somebody is still shooting at him
            bool inRig = active >= 0 && !(hot != null && hot.Hot) && StageMedic(active, hold, tapped);
            for (int i = 0; i < trauma.Cases.Count; i++)
            {
                var c = trauma.Cases[i];
                var body = i < patients.Count && patients[i] != null ? patients[i].Body : null;
                if (c.Event == TraumaEvent.Mistake) session.Say(c.InjuryKind == Injury.Cardiac ? "Not a shockable rhythm!" : c.InjuryKind == Injury.NotBreathing ? "Off the beat." : c.InjuryKind == Injury.BrokenLeg ? "You dropped him!" : "Not that one. Wait for " + Cause.Fix(c.CauseKind) + ".", 1.5f);
                else if (c.Event == TraumaEvent.Stable)
                {
                    Pay(JobPay.For(JobVerb.Revive, 1));
                    var b = body != null ? body.GetComponent<NpcBody>() : null;
                    if (b != null) b.SetDown(false);
                    if (inRig && body != null) body.gameObject.SetActive(false);   // he is on the stretcher now
                    var health = body != null ? body.GetComponent<Health>() : null;
                    if (health != null) health.Restore();
                    session.Say(many ? "Stable. Next one." : "He's stable.", 2f);
                }
                else if (c.Event == TraumaEvent.Lost)
                {
                    session.Say(many && !trauma.AllLost ? "Lost one. Keep going." : "Lost him. Faster next time.", 3.5f);
                    if (body != null) { body.gameObject.SetActive(true); Destroy(body.gameObject, 6f); patients[i] = null; }
                }
            }
            // the last one is stable and the scene is still up: the rig is at the curb with him in it when it closes
            if (inRig && trauma.ReadyToLoad && BringRig())
            {
                LoadPatients();
                inTheRig = true; medicHp = -1f;
                session.Say((many ? "They're stable and in your rig." : "He's stable and in your rig.") + " Get in and drive to the clinic.", 4f);
            }
            if (trauma.AllLost) EndMedicCall();
        }

        /// <summary>The patient was treated in the back of the rig and is still there.</summary>
        bool inTheRig;

        void LoadPatients()
        {
            trauma.Load();
            for (int i = 0; i < trauma.Cases.Count; i++)
                if (trauma.Cases[i].Stage == TraumaStage.Transport && i < patients.Count && patients[i] != null && patients[i].Body != null) patients[i].Body.gameObject.SetActive(false);
        }

        /// <summary>The rig pulled up at the curb by the patient, its back doors to him, and the medic beside it on the walk.</summary>
        bool BringRig()
        {
            if (rig == null || rig.Wrecked || InCar()) return false;
            var lane = Curb(medicAt, 5.6f, out var walk);
            var along = StreetSpot.Along(lane, walk);
            rig.Place(lane + along * 3.5f, Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg);
            JobVehicleSpot.EnsureClear(rig);
            session.player.Teleport(StreetSpot.Slide(walk, along) + Vector3.up * 0.1f, Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg);
            return true;
        }

        /// <summary>The patient he is on, as the scene shows him. True while it is up.</summary>
        bool StageMedic(int i, bool hold, bool tapped)
        {
            var c = trauma.Cases[i];
            float need = c.InjuryKind == Injury.Bleeding ? TraumaCase.PressureSeconds : c.InjuryKind == Injury.NotBreathing ? TraumaCase.BreathSeconds
                : c.InjuryKind == Injury.BrokenLeg ? (c.Step == 0 ? TraumaCase.SplintSeconds : TraumaCase.LiftSeconds) : c.InjuryKind == Injury.Cardiac ? TraumaCase.ChargeSeconds : TraumaCase.VitalsSeconds;
            bool pick = c.InjuryKind == Injury.Unconscious && c.Step > 0;
            bool up = Stage(new StageView
            {
                Set = StageView.Rig, Key = medicCalls * 8 + i, Act = c.InjuryKind, Step = c.Step, Choice = pick ? c.Showing : c.Count, K = c.Hold / need, Health = c.Condition / 100f,
                Working = hold, Tapped = tapped, Beat = c.InjuryKind == Injury.Cardiac ? c.Shockable : c.InjuryKind == Injury.NotBreathing ? c.OnBeat : true, Leavable = true,
                Title = (Paramedic ? "PARAMEDIC" : "EMS") + "  \u00b7  " + Injury.Name(c.InjuryKind).ToUpperInvariant(), Line = pick ? Cause.Vitals(c.CauseKind) + " Tap USE when the right fix lights up." : c.Instruction(), Options = pick ? FixNames : null,
            }, i < patients.Count && patients[i] != null ? patients[i].Body : null);
            if (up && c.Event == TraumaEvent.Stable) JobStage.Hold(2f, "", true);
            else if (up && c.Event == TraumaEvent.Lost) JobStage.Hold(2f, "", false);
            return up;
        }
        static readonly string[] FixNames = { Cause.Fix(0), Cause.Fix(1), Cause.Fix(2) };

        /// <summary>This frame of a job's scene (JobStage). Not without people in town (headless servers and the bare tests).</summary>
        bool Stage(StageView v, params Transform[] others)
        {
            if (!SpawnBodies) return false;
            v.Player = session.player; v.Others = others;
            return JobStage.Show(v);
        }

        Transform Look(string slug) { var t = LookPool(slug); return t != null ? t.transform : null; }

        // the EMS rig: an ambulance parked near you when a call comes in and it is not close; lights on while you drive it
        // to a call or to the clinic, and traffic near it pulls to the curb (JobCar.Lights)
        CarController rig;
        EmergencyLights rigLights;

        void EnsureRig(Vector3 pos)
        {
            if (!SpawnBodies || session.ambulanceTemplate == null) return;
            if (rig != null && Flat(rig.transform.position, pos) < 220f) return;
            if (rig != null && !DrivingRig()) Destroy(rig.gameObject);
            rig = ParkWorkVehicle(session.ambulanceTemplate, "EMS rig");
            if (rig == null) return;
            rigLights = EmergencyLights.Fit(rig.gameObject);
            session.Say("Your rig is parked close by.", 2.5f);
        }

        /// <summary>A job's own vehicle (the rig, the tow truck) parked in the curb lane of a street 8 to 30 m away.</summary>
        // the bus driver's bus and the cab driver's cab: parked close by when the shift starts and again when he has lost it
        CarController ownBus, ownCab;
        float nextOwnTry;

        /// <summary>The way to his own bus or cab on foot. False once he is at a wheel.</summary>
        bool ToOwn(ref CarController mine, GameObject template, string what, string label, Vector3 pos)
        {
            if (!SpawnBodies || template == null || InCar()) return false;
            if (mine == null || mine.Wrecked || Flat(mine.transform.position, pos) > 160f)
            {
                if (Time.time < nextOwnTry) { ShiftBoard.Prompt = "Your " + what + " is on its way."; return true; }
                nextOwnTry = Time.time + 2f;
                if (mine != null) Destroy(mine.gameObject);
                mine = ParkWorkVehicle(template, "Own " + what);
                if (mine == null) return true;
                session.Say("Your " + what + " is parked close by.", 2.5f);
            }
            Aim(mine.transform.position, label);
            ShiftBoard.Prompt = "Get in your " + what + ".";
            var user = session.player.GetComponent<VehicleUser>(); if (user != null) user.Prefer(mine);
            return true;
        }

        CarController ParkWorkVehicle(GameObject template, string name)
        {
            if (template == null || !session.SpawnPoint(out var at, 8f, 30f, 3.5f)) return null;
            bool onX = false, onZ = false;
            foreach (var x in session.streetX) if (Mathf.Abs(x - at.x) < 0.5f) onX = true;
            foreach (var z in session.streetZ) if (Mathf.Abs(z - at.z) < 0.5f) onZ = true;
            // along the street it stands on, and over to the curb lane
            float yaw = onX && !onZ ? 0f : 90f;
            at += (yaw == 0f ? Vector3.right : Vector3.back) * 2.2f;
            var go = Instantiate(template, at, Quaternion.Euler(0f, yaw, 0f));
            go.name = name;
            var chaser = go.GetComponent<PoliceCruiser>(); if (chaser != null) DestroyImmediate(chaser);   // his own car, not one on the hunt
            go.SetActive(true);
            var car = go.GetComponent<CarController>();
            if (car == null) { Destroy(go); return null; }
            if (car.stats != null) car.hp = car.stats.hp;
            car.Place(at, yaw);
            JobVehicleSpot.EnsureClear(car);
            return car;
        }

        // tow calls (Sim/Jobs/Tow.cs): every other job after the first repair, a car broken down out in town
        TowJob tow;
        CarController towCar, towTruck;
        Vector3 towFrom;
        string towName = "";
        int towDoneFor = -1;
        float towLatch;

        bool TickTow(float dt, Vector3 pos, bool hold)
        {
            if (tow == null)
            {
                if (!SpawnBodies || repaired.Count == 0 || !TowJob.IsTowCall(repaired.Count) || towDoneFor == repaired.Count) return false;
                if (!PlanTow(pos)) { towDoneFor = repaired.Count; return false; }
            }
            if (towCar == null || towCar.hp <= 0f) { session.Say("The tow call fell through.", 2f); EndTow(); return false; }
            var user = session.player.GetComponent<VehicleUser>();
            var driving = user != null ? user.Car : null;
            // never in the car on the hook: it would be towed behind itself
            if (driving != null && driving == towCar) { user.Exit(); driving = null; }
            // a lost or wrecked truck is replaced close by, and what was on its hook goes on the new one
            if (session.towTemplate != null && (towTruck == null || towTruck.Wrecked) && driving == null)
            {
                if (towTruck != null && towTruck.gameObject != null && !towTruck.hasDriver) Destroy(towTruck.gameObject);   // the wreck of the last one
                towTruck = ParkTow();
                if (towTruck != null && tow.State == TowState.Hooked) Haul(towTruck, true);
            }
            // the tow truck does the towing; with no truck in the game, whatever he drives does
            var truck = towTruck != null ? towTruck : driving;
            bool atWheel = driving != null && driving == truck;
            if (driving == null && truck != null && user != null) user.Prefer(truck);
            if (tow.State == TowState.Called)
            {
                float toCar = Flat(pos, towCar.transform.position); if (SpawnBodies && toCar < 60f) JobStage.WarmStreet();
                bool truckHere = towTruck == null || Flat(towTruck.transform.position, towCar.transform.position) <= TowJob.TruckMeters;
                if (atWheel)
                {
                    Aim(towCar.transform.position, "TOW");
                    ShiftBoard.Prompt = toCar <= TowJob.TruckMeters - 3f ? "Mechanic: stop here and get out to hook it up." : "Mechanic: drive the tow truck to " + towName + ".";
                    return true;
                }
                if (!truckHere)
                {
                    Aim(towTruck.transform.position, "TOW TRUCK");
                    ShiftBoard.Prompt = driving != null ? "Mechanic: this one needs the tow truck. Follow the map to it." : "Mechanic: get in the tow truck.";
                    return true;
                }
                Aim(towCar.transform.position, "TOW");
                bool beside = driving == null && Beside(pos, towCar);
                if (!beside) { ShiftBoard.Prompt = driving != null ? "Mechanic: get out and hook it up." : "Mechanic: walk up to the car to hook it up."; return true; }
                ClaimUse();
                if (UseDown()) towLatch = TowJob.HookSeconds + 0.3f;
                bool working = hold || towLatch > 0f;
                if (towLatch > 0f) towLatch -= dt;
                tow.Hook(dt, true, working);
                ShiftBoard.Prompt = "Hold to hook it up.";
                Stage(new StageView { Set = StageView.Road, Key = towCar.GetInstanceID(), Act = StageView.RoadTow, K = tow.Hold / TowJob.HookSeconds, Working = working, Leavable = true, Car = towCar.transform, Truck = truck != null ? truck.transform : null,
                    Title = "MECHANIC  \u00b7  TOW CALL", Line = tow.Hold < TowJob.HookSeconds * 0.5f ? "Hold USE to set the wheel arm." : "Hold USE to lift it." });
                if (tow.Event != TowState.Hooked) return true;
                towLatch = 0f;
                towFrom = towCar.transform.position; towCar.hasDriver = false; towCar.hauled = true;
                if (truck != null) Haul(truck, true);
                JobStage.Hold(1.8f, "Hooked and lifted.", true);
                session.Say("Hooked. Get in the tow truck and take it to the garage.", 5f);
                return true;
            }
            // hooked: it rides behind the truck, parked or driven, to the fix bay (the first garage, not the chop bay)
            if (!ChopShop.FixBay(out var bay)) ChopShop.Spot(out bay);
            if (truck != null) Haul(truck, false);
            if (!atWheel)
            {
                Aim(truck != null ? truck.transform.position : towCar.transform.position, "TOW TRUCK");
                ShiftBoard.Prompt = driving != null ? "Mechanic: it's hooked to the tow truck. Take that one." : "Mechanic: get in the tow truck.";
                return true;
            }
            Aim(bay, "GARAGE");
            bool inBay = Flat(pos, bay) <= TowJob.DropMeters;
            ShiftBoard.Prompt = inBay ? "Mechanic: stop here to drop it." : "Mechanic: tow it to the garage.";
            if (inBay && Mathf.Abs(driving.state.v) <= TowJob.DropSpeed)
            {
                var pay = tow.Drop(Flat(towFrom, bay));
                float yaw = Mathf.Atan2(driving.transform.forward.x, driving.transform.forward.z) * Mathf.Rad2Deg;
                towCar.hauled = false; FoldArm();
                towCar.Place(bay + driving.transform.right * 3.5f, yaw);
                JobVehicleSpot.EnsureClear(towCar);
                Pay(pay);
                session.Say("Dropped in the bay. Tow paid $" + pay.Cash + ". Now fix it.", 3f);
                playerWreck = towCar;
                towDoneFor = repaired.Count;
                tow = null; towCar = null;
            }
            return true;
        }

        CarController ParkTow()
        {
            var t = ParkWorkVehicle(session.towTemplate, "Tow truck"); if (t != null) WheelLift.Fit(t.transform); return t;
        }

        void FoldArm() { var arm = towTruck != null ? towTruck.GetComponentInChildren<WheelLift>(true) : null; if (arm != null) arm.Fold(); }

        bool PlanTow(Vector3 pos)
        {
            if (!ChopShop.FixBay(out _)) return false;
            if (cabPlaces == null) cabPlaces = CabPlaces();
            if (cabPlaces.Count == 0) return false;
            // a car with no other tow truck standing by it (Matthew, Dec 30): the town parks a few as scenery
            var place = PickPlace(pos, 50f, 160f, repaired.Count * 11 + 5); PropMarker mark = null; float room = -1f;
            for (int i = 0; i < cabPlaces.Count && room < TowClear; i++)
            {
                var p = PickPlace(pos, 50f, 160f, repaired.Count * 11 + 5 + i); var m = NextParked(p.at); if (m == null || m.model == "tow-truck") continue;
                float r = NearestTow(m.transform.position); if (r > room) { room = r; mark = m; place = p; }
            }
            if (mark == null) return false;
            var car = ParkedCars.Take(mark);
            if (car == null || car.stats == null) return false;
            car.hp = WreckRule.PlacedHp(car.stats.hp);
            car.hasDriver = false;
            JobVehicleSpot.EnsureClear(car);
            towCar = car;
            towName = place.name;
            tow = new TowJob();
            // the one he left far away goes when a new one comes: there is only ever one of his
            if (towTruck == null || Flat(towTruck.transform.position, pos) > 220f) { if (towTruck != null && !towTruck.hasDriver) Destroy(towTruck.gameObject); towTruck = ParkTow(); }
            session.Say("Call: a breakdown at " + towName + ". Tow it to the garage." + (towTruck != null ? " Your tow truck is close by." : ""), 3.5f);
            return true;
        }

        /// <summary>How far a broken-down car keeps from any other tow truck (m).</summary>
        public const float TowClear = 45f;
        /// <summary>The nearest tow truck that is not his: one parked as scenery, or one somebody drove off in.</summary>
        float NearestTow(Vector3 at)
        {
            float best = 1000f;
            foreach (var m in FindObjectsByType<PropMarker>(FindObjectsSortMode.None)) if (m.model == "tow-truck") best = Mathf.Min(best, Flat(m.transform.position, at));
            foreach (var c in FindObjectsByType<CarController>(FindObjectsSortMode.None)) if (c != towTruck && c.stats != null && c.stats.id == "tow-truck") best = Mathf.Min(best, Flat(c.transform.position, at));
            return best;
        }

        /// <summary>The towed car hangs from the wheel arm by its front tires and trails behind the truck.</summary>
        void Haul(CarController truck, bool now) => TowHitch.Hang(truck, towCar, truck != null ? truck.GetComponentInChildren<WheelLift>(true) : null, now, Time.deltaTime);

        void EndTow()
        {
            if (towCar != null) towCar.hauled = false; FoldArm();
            tow = null; towCar = null;
            towDoneFor = repaired.Count;
        }

        bool DrivingRig()
        {
            var user = session.player.GetComponent<VehicleUser>();
            return rig != null && user != null && user.Car == rig;
        }

        void RigLights()
        {
            bool on = rigLights != null && DrivingRig() && trauma != null && (!trauma.OnScene || trauma.Riding);
            if (rigLights != null) rigLights.on = on;
            JobCar.Lights = on ? rig.transform : null;
        }

        // rank: patients delivered, kept on the phone (EmsRank)
        const string DeliveredKey = "ems.delivered";
        int emsDelivered = -1;
        int EmsDelivered { get { if (emsDelivered < 0) emsDelivered = PlayerPrefs.GetInt(DeliveredKey, 0); return emsDelivered; } }
        bool Paramedic => EmsRank.Paramedic(EmsDelivered);

        void EnsureHotCrew()
        {
            if (hot == null || !hot.Hot || hotCrew.Count > 0) return;
            var turf = TurfWar.Instance;
            if (turf == null) return;
            string crew = StreetEmpire.Sim.Turf.Rivals[medicCalls % StreetEmpire.Sim.Turf.Rivals.Length];
            for (int i = 0; i < 2; i++)
            {
                var h = turf.SpawnHostile(crew, StreetSpot.Slide(medicAt + medicAlong * (i == 0 ? -4.5f : 6.5f), medicAlong), false, turf.CrewName(crew) + " shooter", false);
                if (h != null) hotCrew.Add(h);
            }
        }

        void TickHot(float dt, bool treating)
        {
            if (hot == null || !hot.Hot) return;
            bool crewDown = hotCrew.Count > 0 && hotCrew.TrueForAll(h => h == null || h.Down);
            // the room may hold its own copy of the incident by now
            var room = hotCall != null ? IncidentFeed.Board.Find(hotCall.Kind, hotCall.X, hotCall.Z) : null;
            bool secured = (hotCall != null && hotCall.Secured) || (room != null && room.Secured);
            hot.Tick(dt, secured, crewDown, treating);
            if (hot.Event != 1) return;
            if (hot.ByPolice)
            {
                // the patrol rolls up and takes the crew away
                foreach (var h in hotCrew) if (h != null) Destroy(h.gameObject);
                if (SpawnBodies)
                {
                    var cop = SpawnNamed(LookPool("cop-rp-m-1"), "Patrol officer", medicAt + new Vector3(-14f, 0f, 0f));
                    if (cop != null && cop.Body != null) walkers.Add((cop, medicAt + new Vector3(-4f, 0f, 2f), 9f));
                }
                session.Say("Police: \"Scene's secure. They're all yours.\"", 3f);
            }
            else session.Say("The crew is down. Scene's safe.", 2.5f);
            hotCrew.Clear();
        }

        void EndMedicCall()
        {
            foreach (var h in hotCrew) if (h != null && !h.Down) Destroy(h.gameObject);
            hotCrew.Clear();
            if (hotCall != null) { IncidentFeed.Close(hotCall, ShiftIds.Ems); hotCall = null; }
            hot = null;
            foreach (var w in patients) if (w != null && w.Body != null) Destroy(w.Body.gameObject, 6f);
            patients.Clear();
            medicCall = false; inTheRig = false;
            medicCalls++;
            medicWait = 5f;
            medicHp = -1f;
        }

        /// <summary>A downed bystander (not the call's patient) close by: hold to get him up, as before.</summary>
        bool TickBystander(float dt, Vector3 pos, bool hold)
        {
            var who = NearestDowned();
            if (who == null || patients.Exists(w => w != null && w.Body == who.transform) || Flat(pos, who.transform.position) > 25f) return false;
            Aim(who.transform.position, "PATIENT");
            bool ready = Flat(pos, who.transform.position) <= Arrive;
            ShiftBoard.Prompt = ready ? "Hold to revive." : "Reach the patient.";
            if (ready) ClaimUse();
            var pay = playerMedic.Tick(dt, hold, ready);
            if (!pay.Paid) return true;
            who.GetComponent<Health>().Restore();
            var body = who.GetComponent<NpcBody>();
            if (body != null) body.SetDown(false);
            Pay(pay);
            session.Say("Revived.", 2f);
            return true;
        }

        // revived patients walking away before they are removed
        readonly List<(Worker w, Vector3 to, float t)> walkers = new List<(Worker, Vector3, float)>();

        void TickWalkers(float dt)
        {
            for (int i = walkers.Count - 1; i >= 0; i--)
            {
                var (w, to, t) = walkers[i];
                t -= dt;
                if (w == null || w.Body == null) { walkers.RemoveAt(i); continue; }
                MoveTo(w, to, 1.6f);
                if (t <= 0f) { Destroy(w.Body.gameObject); walkers.RemoveAt(i); continue; }
                walkers[i] = (w, to, t);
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
            Aim(car.transform.position, "WRECK"); if (SpawnBodies && Flat(pos, car.transform.position) < 60f) JobStage.WarmStreet();   // the street's picture, before he is at the car
            bool beside = Beside(pos, car), ready = beside && !InCar();
            var call = IncidentFeed.Board.Nearest(ShiftIds.Mechanic, car.transform.position.x, car.transform.position.z, IncidentFeed.Now, 20f);
            ShiftBoard.Prompt = ready ? "Hold to repair." : beside ? "Mechanic: get out and fix it." : call != null ? "Reach the wreck. Crash call." : "Reach the wreck.";
            if (!ready) { wrenchLatch = 0f; playerWrench.Tick(dt, false, false); DropWrench(); return; }
            ClaimUse();
            // after the first repair of a shift, a repair is a real fault to find and fix (Sim/Jobs/Faults.cs)
            if (SpawnBodies && repaired.Count >= 1) { TickFault(dt, car, hold); return; }
            // Phone: a tap on USE starts the repair and it runs on while he stays in reach (his clip: "I hit use and it does
            // nothing"). Holding works the same. Walking out of reach stops it.
            if (UseDown()) { wrenchLatch = WrenchLatch; Debug.Log("[Wrench] Use pressed beside the wreck, repair started"); }
            bool working = hold || wrenchLatch > 0f;
            if (wrenchLatch > 0f) wrenchLatch -= dt;
            if (working && wrenchOn != car) { wrenchOn = car; wrenchFrom = car.hp; }
            var pay = playerWrench.Tick(dt, working, true);
            if (!working) DropWrench();
            if (SpawnBodies) Stage(new StageView { Set = StageView.Road, Key = car.GetInstanceID(), Act = StageView.RoadEngine, K = Mathf.Clamp01(playerWrench.Held / playerWrench.Need), Working = working, Leavable = true, Car = car.transform,
                Title = "MECHANIC  \u00b7  BREAKDOWN", Line = "Hold USE to fix the engine." });
            if (working && playerWrench.Held > 0f)
            {
                float k = Mathf.Clamp01(playerWrench.Held / playerWrench.Need);
                ShiftBoard.Prompt = "Repairing " + Mathf.Clamp(Mathf.RoundToInt(100f * k), 1, 99) + "%";
                if (car.stats != null) car.hp = Mathf.Max(wrenchFrom, Mathf.Lerp(wrenchFrom, car.stats.hp * 0.98f, k));
                WrenchCar = car; WrenchProgress = k; wrenchFrame = Time.frameCount;
                RepairWork.On(session.player);
            }
            if (!pay.Paid) return;
            FinishRepair(car, pay, false);
            JobStage.Hold(1.8f, "Running again.", true);
        }

        FaultJob fault;
        CarController faultCar;

        void TickFault(float dt, CarController car, bool hold)
        {
            if (fault == null || faultCar != car)
            {
                fault = new FaultJob(Mathf.Abs(car.GetInstanceID()) + repaired.Count * 7);
                faultCar = car;
                wrenchFrom = car.hp;
            }
            bool tapped = UseDown();
            fault.Tick(dt, hold, tapped);
            int kind = fault.Kind;
            Stage(new StageView { Set = StageView.Road, Key = car.GetInstanceID(), Act = kind, Step = fault.Step, Choice = fault.Count, Working = hold, Tapped = tapped, Leavable = true, Car = car.transform,
                Beat = kind == Fault.Battery ? fault.CrankOn : fault.Gauge >= FaultJob.GreenLow && fault.Gauge <= FaultJob.GreenHigh,
                K = fault.Step == 0 ? fault.Hold / FaultJob.DiagnoseSeconds : kind == Fault.Flat ? fault.Step == 1 ? fault.Count / (float)FaultJob.Lugs : fault.Hold / FaultJob.SpareSeconds : kind == Fault.Battery ? fault.Hold / FaultJob.ClampSeconds : fault.Gauge,
                Title = "MECHANIC  \u00b7  " + (fault.Step == 0 ? "BREAKDOWN" : kind == Fault.Flat ? "FLAT TIRE" : kind == Fault.Battery ? "DEAD BATTERY" : "OVERHEATED"), Line = fault.Instruction() });
            ShiftBoard.Prompt = "Mechanic: " + fault.Instruction();
            wrenchOn = car;
            WrenchCar = car; WrenchProgress = fault.Progress; wrenchFrame = Time.frameCount;
            RepairWork.On(session.player);
            if (car.stats != null) car.hp = Mathf.Max(wrenchFrom, Mathf.Lerp(wrenchFrom, car.stats.hp * 0.98f, fault.Progress));
            if (fault.Event == 1 && fault.Step == 1) session.Say("It's " + Fault.Name(fault.Kind) + ".", 2f);
            else if (fault.Event == 2) session.Say(fault.Kind == Fault.Battery ? "Flooded it. Wait for the window." : "Spilled it. Pour again, slower.", 1.8f);
            if (!fault.Done) return;
            bool clean = fault.Clean;
            fault = null; faultCar = null;
            FinishRepair(car, JobPay.For(JobVerb.Repair, 1), clean);
            JobStage.Hold(2f, kind == Fault.Flat ? "Spare's on." : kind == Fault.Battery ? "She turns over." : "Running cool.", true);
        }

        void FinishRepair(CarController car, PayLine pay, bool clean)
        {
            wrenchLatch = 0f;
            wrenchOn = null; WrenchCar = null; WrenchProgress = 1f;
            WrenchDoneCar = car; WrenchDoneAt = Time.unscaledTime;
            if (car.stats != null) car.hp = car.stats.hp;
            repaired.Add(car);
            playerWreck = null;
            IncidentFeed.Close(IncidentFeed.Board.Nearest(ShiftIds.Mechanic, car.transform.position.x, car.transform.position.z, IncidentFeed.Now, 20f), ShiftIds.Mechanic);
            Pay(pay);
            if (clean) Pay(JobPay.For(JobVerb.CleanFix, 1));
            session.Say(clean ? "Repaired. Clean job, +$" + JobPay.CleanFixCash + "." : "Repaired.", 2f);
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
            // nobody in your uniform works your own job beside you (playtest Dec 20: an NPC medic who looked just like
            // the player raced him to patients). Other players still show through FollowPings in an online city.
            int own = PlayingShift.Role();
            if (own >= 0 && own < counts.Length && counts[own] > 0) counts[own]--;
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
            if (PlayingShift.Role() == ShiftIds.Ems) { MoveTo(w, w.Home, 3f); return; }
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
            BadgeStory.Note(line.Verb);
            int token = ++tokens;
            int result = ShiftSync.Submit != null ? ShiftSync.Submit(line.Verb, token, line.Meter, line.Flags, target) : -2;
            Debug.Log("[Shift] job verb " + line.Verb + " token " + token + " paid " + result);
            if (result == -2) session.cash += line.Cash;
            else if (result > 0) session.cash += result;
        }

        void EnsureSuspect(Vector3 at)
        {
            if (suspect != null && suspect.Body != null && suspect.Body.gameObject.activeSelf) return;
            // a street look, never the detective's own
            suspect = SpawnNamed(LookPool(SuspectLooks[caseCalls % SuspectLooks.Length]), "Shift Suspect", at + new Vector3(2f, 0f, 2f));
        }

        static readonly string[] SuspectLooks = { "locals-m-3", "ped-m-3", "ped-rp-m-1", "ped-m-4", "ped-rp-m-2", "locals-m-1", "ped-rp-m-3", "ped-m-5" };
        Vector3 caseGoal;
        bool caseGoalSet;
        int caseCalls;

        /// <summary>Each call (or fallback raid) is at a different place around town, not the same two points every time.</summary>
        void PlanCaseGoal(Vector3 pos, bool raid)
        {
            if (cabPlaces == null) cabPlaces = CabPlaces();
            caseGoal = raid ? Point(caseCalls, -16f, 14f + caseCalls * 5f) : Point(caseCalls, 18f, 8f + caseCalls * 5f);
            if (cabPlaces.Count > 0)
            {
                var place = PickPlace(pos, 40f, 170f, caseCalls * 5 + (raid ? 2 : 1));
                Curb(place.at, 6f, out caseGoal);
                session.Say((raid ? "Raid at " : "Call: suspect at ") + place.name + ".", 2.5f);
            }
            caseGoalSet = true;
        }

        /// <summary>The call's people, down where the call is, once you are on your way.</summary>
        void EnsurePatients()
        {
            for (int i = 0; i < trauma.Cases.Count; i++)
            {
                while (patients.Count <= i) patients.Add(null);
                if (patients[i] != null || trauma.Cases[i].Stage == TraumaStage.Lost) continue;
                var w = SpawnNamed(LookPool(PatientLooks[(medicCalls * 3 + i) % PatientLooks.Length]), "Shift Patient", medicAt + PatientOffset(i));
                patients[i] = w;
                if (w.Body == null) continue;
                var hp = w.Body.GetComponent<Health>();
                if (hp == null) hp = w.Body.gameObject.AddComponent<Health>();
                hp.max = 30f;
                hp.hp = 0f;
                var body = w.Body.GetComponent<NpcBody>();
                if (body != null) body.SetDown(true);
            }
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
            // beside a patient or a wreck, USE is for that: the cars round it stay shut, but for the one he came in
            if (label == "PATIENT" || label == "WRECK") CrimeScene.Working(world, 7f);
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
                var ped = Match(life.templates, slug) ?? Match(life.contacts, slug);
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
                    JobVehicleSpot.EnsureClear(taken);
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

        /// <summary>The nearest parked car to mark as a wreck: a plain car, and a bus, truck or limo only when no plain car is in reach.
        /// A car whose chassis or driver door is blocked is skipped when a clear one is in reach.</summary>
        /// <summary>A car for the chop shop: one of the cleaned models when one is parked near, since the shop looks at it from an
        /// arm's length and cuts it open; else any car.</summary>
        PropMarker ChopMark(Vector3 from) { var m = NextParked(from, true); return m != null ? m : NextParked(from); }

        PropMarker NextParked(Vector3 from, bool clean = false)
        {
            PropMarker best = null, bestBig = null, blocked = null, blockedBig = null;
            float bd = 90f * 90f, bdBig = 90f * 90f, xd = 90f * 90f, xdBig = 90f * 90f;
            var marks = FindObjectsByType<PropMarker>(FindObjectsSortMode.None);
            for (int i = 0; i < marks.Length; i++)
            {
                var m = marks[i];
                if (!ParkedCars.Drivable(m) || ParkedCars.IsBike(m.model) || clean && !ParkedCars.IsClean(m.model)) continue;
                float d = (m.transform.position - from).sqrMagnitude;
                bool clear = JobVehicleSpot.Clear(m);
                if (ParkedCars.IsBig(m.model))
                {
                    if (clear) { if (d < bdBig) { bdBig = d; bestBig = m; } }
                    else if (d < xdBig) { xdBig = d; blockedBig = m; }
                }
                else if (clear) { if (d < bd) { bd = d; best = m; } }
                else if (d < xd) { xd = d; blocked = m; }
            }
            if (best != null) return best;
            if (bestBig != null) return bestBig;
            return blocked != null ? blocked : blockedBig;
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
                if (hp == null || !hp.Down || hp.GaveUp || hp == session.playerHealth) continue;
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
