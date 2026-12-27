// EMS calls as real work (playtest Dec 21: "we just run around holding down the button then on to the next").
// Every patient has a condition that drains from the moment the call comes in. The injury decides the treatment,
// each one a short game on the Use button. Once stable he is loaded into a vehicle and driven to the clinic; a
// crash on the way costs him. The clinic pays by the condition he arrives in. If it reaches zero he is lost.
namespace StreetEmpire.Sim.Jobs
{
    public static class Injury
    {
        public const int Bleeding = 0;
        public const int NotBreathing = 1;
        public const int BrokenLeg = 2;
        public const int Unconscious = 3;
        /// <summary>Paramedic calls only: the heart has stopped; the defibrillator.</summary>
        public const int Cardiac = 4;
        /// <summary>What an EMT gets. A paramedic gets one more (Cardiac).</summary>
        public const int Count = 4;
        public const int ParamedicCount = 5;

        public static string Name(int injury)
        {
            switch (injury)
            {
                case Bleeding: return "bleeding badly";
                case NotBreathing: return "not breathing";
                case BrokenLeg: return "a broken leg";
                case Cardiac: return "in cardiac arrest";
                default: return "unconscious";
            }
        }
    }

    /// <summary>Why an unconscious patient is down, what the vitals check tells you, and the fix that works.</summary>
    public static class Cause
    {
        public const int LowSugar = 0;
        public const int Heat = 1;
        public const int Seizure = 2;
        public const int Count = 3;

        public static string Fix(int cause) => cause == LowSugar ? "Give glucose" : cause == Heat ? "Cool him down" : "Protect his head";

        public static string Vitals(int cause) => cause == LowSugar ? "Shaky, sweating, sugar is low."
            : cause == Heat ? "Skin hot and dry. Heat stroke."
            : "Jerking, eyes rolled back. A seizure.";
    }

    public static class TraumaStage
    {
        public const int Enroute = 0;
        public const int Treat = 1;
        public const int Load = 2;
        public const int Transport = 3;
        public const int Delivered = 4;
        public const int Lost = 5;
    }

    public static class TraumaEvent
    {
        public const int None = 0;
        public const int Step = 1;
        public const int Mistake = 2;
        public const int Stable = 3;
        public const int Lost = 4;
    }

    public sealed class TraumaCase
    {
        // drain per second
        public const float EnrouteDrain = 0.35f;
        /// <summary>The drive over never takes him below this: he is there to be saved when you get to him.</summary>
        public const float EnrouteFloor = 40f;
        public const float StableDrain = 0.2f;
        public const float CrashCost = 8f;
        // bleeding
        public const float PressureSeconds = 2f;
        public const int WrapTaps = 5;
        // CPR
        public const float Beat = 0.6f;
        public const float BeatWindow = 0.2f;
        public const int Compressions = 12;
        public const float BreathSeconds = 1f;
        public const int Breaths = 2;
        // broken leg
        public const float SplintSeconds = 2f;
        public const float LiftSeconds = 1.5f;
        public const float DropCost = 8f;
        // unconscious
        public const float VitalsSeconds = 1f;
        public const float ChoiceSeconds = 2f;
        public const float WrongFixCost = 10f;
        public const float BadBeatCost = 2f;
        // cardiac arrest: charge, shock only on a shockable rhythm, twice
        public const float ChargeSeconds = 1.5f;
        public const float RhythmSeconds = 0.9f;
        public const int Shocks = 2;
        public const float BadShockCost = 10f;

        public int InjuryKind;
        public int CauseKind;
        public int Stage;
        public int Step;
        public float Condition;
        public float Hold;
        public int Count;
        public float Clock;
        public int Crashes;
        public int Shocked;
        public int Event { get; private set; }

        public TraumaCase(int seed, bool paramedic = false)
        {
            if (seed < 0) seed = -seed;
            InjuryKind = seed % (paramedic ? Injury.ParamedicCount : Injury.Count);
            CauseKind = (seed / Injury.Count) % Cause.Count;
            Condition = 60f + (seed * 7) % 26;
        }

        public bool Done => Stage == TraumaStage.Delivered || Stage == TraumaStage.Lost;

        /// <summary>How fast he gets worse while untreated at the scene.</summary>
        public float SceneDrain()
        {
            switch (InjuryKind)
            {
                case Injury.Bleeding: return 1.6f;
                case Injury.NotBreathing: return 1.2f;
                case Injury.BrokenLeg: return 0.5f;
                case Injury.Cardiac: return 1.4f;
                default: return 0.8f;
            }
        }

        /// <summary>CPR: true while a push lands on the beat.</summary>
        public bool OnBeat
        {
            get
            {
                float p = Clock % Beat;
                return p < BeatWindow * 0.5f || p > Beat - BeatWindow * 0.5f;
            }
        }

        /// <summary>Cardiac: the monitor shows a shockable rhythm (VF) half the time.</summary>
        public bool Shockable => ((int)(Clock / RhythmSeconds) & 1) == 0;

        /// <summary>The fix showing right now for an unconscious patient (cycles through all of them).</summary>
        public int Showing => (int)(Clock / ChoiceSeconds) % Cause.Count;

        public void Arrive()
        {
            if (Stage == TraumaStage.Enroute) { Stage = TraumaStage.Treat; Step = 0; Hold = 0f; Count = 0; Clock = 0f; }
        }

        public void Tick(float dt, bool holding, bool tapped)
        {
            Event = TraumaEvent.None;
            if (Done) return;
            if (Stage == TraumaStage.Enroute) Condition = System.Math.Max(System.Math.Min(Condition, EnrouteFloor), Condition - EnrouteDrain * dt);
            else if (Stage == TraumaStage.Treat) Treat(dt, holding, tapped);
            else Drain(StableDrain * dt);
        }

        void Treat(float dt, bool holding, bool tapped)
        {
            Clock += dt;
            // pressure on the wound stops the bleeding while it is held
            bool stopped = InjuryKind == Injury.Bleeding && Step == 0 && holding;
            if (!stopped) Drain(SceneDrain() * (Step > 0 ? 0.5f : 1f) * dt);
            if (Stage != TraumaStage.Treat) return;
            switch (InjuryKind)
            {
                case Injury.Bleeding:
                    if (Step == 0) { if (HoldFor(dt, holding, PressureSeconds)) NextStep(); }
                    else if (tapped && ++Count >= WrapTaps) Stabilize();
                    break;
                case Injury.NotBreathing:
                    if (Step == 0)
                    {
                        if (!tapped) break;
                        if (OnBeat) { if (++Count >= Compressions) NextStep(); }
                        else { Drain(BadBeatCost); Event = TraumaEvent.Mistake; }
                    }
                    else if (HoldFor(dt, holding, BreathSeconds))
                    {
                        if (++Count >= Breaths) Stabilize(); else Event = TraumaEvent.Step;
                    }
                    break;
                case Injury.BrokenLeg:
                    if (Step == 0) { if (HoldFor(dt, holding, SplintSeconds)) NextStep(); }
                    else
                    {
                        if (!holding && Hold > 0.2f) { Hold = 0f; Drain(DropCost); Event = TraumaEvent.Mistake; break; }
                        if (HoldFor(dt, holding, LiftSeconds)) Stabilize();
                    }
                    break;
                case Injury.Cardiac:
                    if (Step == 0) { if (HoldFor(dt, holding, ChargeSeconds)) { NextStep(); Clock = 0f; } }
                    else if (tapped)
                    {
                        if (!Shockable) { Drain(BadShockCost); Event = TraumaEvent.Mistake; break; }
                        if (++Shocked >= Shocks) Stabilize();
                        else { Step = 0; Hold = 0f; Event = TraumaEvent.Step; }
                    }
                    break;
                default:
                    if (Step == 0) { if (HoldFor(dt, holding, VitalsSeconds)) { NextStep(); Clock = 0f; } }
                    else if (tapped)
                    {
                        if (Showing == CauseKind) Stabilize();
                        else { Drain(WrongFixCost); Event = TraumaEvent.Mistake; }
                    }
                    break;
            }
        }

        bool HoldFor(float dt, bool holding, float need)
        {
            if (!holding) { Hold = 0f; return false; }
            Hold += dt;
            if (Hold < need) return false;
            Hold = 0f;
            return true;
        }

        void NextStep() { Step++; Count = 0; Hold = 0f; if (Event == TraumaEvent.None) Event = TraumaEvent.Step; }

        void Stabilize()
        {
            Stage = TraumaStage.Load;
            Hold = 0f; Count = 0;
            Event = TraumaEvent.Stable;
        }

        void Drain(float amount)
        {
            Condition -= amount;
            if (Condition > 0f) return;
            Condition = 0f;
            Stage = TraumaStage.Lost;
            Event = TraumaEvent.Lost;
        }

        public void Loaded() { if (Stage == TraumaStage.Load) Stage = TraumaStage.Transport; }

        public void Crash()
        {
            if (Stage != TraumaStage.Transport) return;
            Crashes++;
            Drain(CrashCost);
        }

        /// <summary>At the clinic: pays by the condition he arrives in.</summary>
        public PayLine Deliver(bool hot = false, bool paramedic = false)
        {
            if (Stage != TraumaStage.Transport) return default;
            Stage = TraumaStage.Delivered;
            return JobPay.Transport((int)Condition, hot, paramedic);
        }

        /// <summary>The line for the current treatment step.</summary>
        public string Instruction()
        {
            switch (InjuryKind)
            {
                case Injury.Bleeding:
                    return Step == 0 ? "Hold pressure on the wound." : "Tap to wrap the bandage (" + Count + "/" + WrapTaps + ").";
                case Injury.NotBreathing:
                    if (Step == 0) return (OnBeat ? "PUSH! " : "CPR: tap on the beat. ") + Count + "/" + Compressions;
                    return "Hold to give a breath (" + Count + "/" + Breaths + ").";
                case Injury.BrokenLeg:
                    return Step == 0 ? "Hold to splint the leg." : "Lift him: hold steady, don't let go.";
                case Injury.Cardiac:
                    if (Step == 0) return "Hold to charge the paddles. Shock " + (Shocked + 1) + "/" + Shocks + ".";
                    return Shockable ? "Monitor: VF. SHOCK NOW!" : "Monitor: no shockable rhythm. Wait for it...";
                default:
                    return Step == 0 ? "Hold to check his vitals." : Cause.Vitals(CauseKind) + " Tap on the fix: " + Cause.Fix(Showing);
            }
        }
    }

    /// <summary>One call, one or more patients (a crash or a fight leaves two or three). Everybody's clock runs at
    /// once, so who you treat first matters. Load when nobody is left to treat; the clinic pays for each.</summary>
    public sealed class TraumaScene
    {
        public readonly System.Collections.Generic.List<TraumaCase> Cases = new System.Collections.Generic.List<TraumaCase>();

        /// <summary>Every third call is a crash or a fight with two or three hurt.</summary>
        public static int SizeFor(int call) => call % 3 == 2 ? 2 + (call / 3) % 2 : 1;

        public TraumaScene(int seed, int size, bool paramedic = false)
        {
            if (size < 1) size = 1;
            for (int i = 0; i < size; i++)
            {
                // a different injury for each one at the same scene
                var c = new TraumaCase(seed + i * 13, paramedic);
                for (int k = 1; k < 8 && Cases.Exists(o => o.InjuryKind == c.InjuryKind); k++) c = new TraumaCase(seed + i * 13 + k, paramedic);
                Cases.Add(c);
            }
        }

        public bool OnScene => Cases.Exists(c => c.Stage != TraumaStage.Enroute);
        public bool AllLost => Cases.TrueForAll(c => c.Stage == TraumaStage.Lost);
        /// <summary>Nobody left to treat or still waiting, and at least one to take in.</summary>
        public bool ReadyToLoad => Cases.TrueForAll(c => c.Stage == TraumaStage.Load || c.Stage == TraumaStage.Lost) && Cases.Exists(c => c.Stage == TraumaStage.Load);
        public bool Riding => Cases.Exists(c => c.Stage == TraumaStage.Transport);
        public bool Done => Cases.TrueForAll(c => c.Done);

        public void Arrive() { foreach (var c in Cases) c.Arrive(); }

        /// <summary>The Use button goes to the one you are working on (active, or -1); everyone else's clock runs.</summary>
        public void Tick(float dt, int active, bool holding, bool tapped)
        {
            for (int i = 0; i < Cases.Count; i++) Cases[i].Tick(dt, i == active && holding, i == active && tapped);
        }

        /// <summary>The one still being treated who is worst off, or -1.</summary>
        public int Worst()
        {
            int best = -1;
            for (int i = 0; i < Cases.Count; i++)
                if (Cases[i].Stage == TraumaStage.Treat && (best < 0 || Cases[i].Condition < Cases[best].Condition)) best = i;
            return best;
        }

        public void Load() { foreach (var c in Cases) c.Loaded(); }
        public void Crash() { foreach (var c in Cases) c.Crash(); }

        /// <summary>hot: the bonus for going in hot rides on the first patient's line.</summary>
        public System.Collections.Generic.List<PayLine> Deliver(bool hot = false, bool paramedic = false)
        {
            var pays = new System.Collections.Generic.List<PayLine>();
            foreach (var c in Cases) { var p = c.Deliver(hot && pays.Count == 0, paramedic); if (p.Paid) pays.Add(p); }
            return pays;
        }

        /// <summary>Everyone's condition, for the prompt: "41% 68% --" (-- for one who was lost).</summary>
        public string Vitals()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in Cases)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(c.Stage == TraumaStage.Lost ? "--" : ((int)System.Math.Ceiling(c.Condition)).ToString() + "%");
            }
            return sb.ToString();
        }
    }

    /// <summary>A fight call still going when EMS is sent: the crew who did it is on scene. Wait back for the police
    /// (they get there PoliceSeconds after the call, or sooner when a patrol player secures it), or go in hot and
    /// treat under threat for the hot bonus. Knocking the crew down yourself clears it too.</summary>
    public sealed class HotScene
    {
        public const float PoliceSeconds = 25f;
        /// <summary>Stay farther than this from the scene while it is hot to be out of their reach.</summary>
        public const float StageMeters = 30f;

        public bool Hot = true;
        public float Wait;
        public bool WentInHot;
        /// <summary>1 when it turns safe this tick.</summary>
        public int Event { get; private set; }
        public bool ByPolice { get; private set; }

        public void Tick(float dt, bool patrolSecured, bool crewDown, bool treating)
        {
            Event = 0;
            if (!Hot) return;
            if (treating) WentInHot = true;
            Wait += dt;
            if (!crewDown && !patrolSecured && Wait < PoliceSeconds) return;
            Hot = false;
            ByPolice = !crewDown;
            Event = 1;
        }
    }

    /// <summary>EMT to Paramedic: patients delivered to the clinic move you up. A paramedic carries the defibrillator
    /// (cardiac arrest calls) and the clinic pays a paramedic 20 percent more.</summary>
    public static class EmsRank
    {
        public const int ParamedicAt = 8;
        public const int ParamedicPercent = 20;
        public static bool Paramedic(int delivered) => delivered >= ParamedicAt;
        public static string Name(int delivered) => Paramedic(delivered) ? "Paramedic" : "EMT";
        public static int ToGo(int delivered) => Paramedic(delivered) ? 0 : ParamedicAt - delivered;
    }
}
