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
        public const int Count = 4;

        public static string Name(int injury)
        {
            switch (injury)
            {
                case Bleeding: return "bleeding badly";
                case NotBreathing: return "not breathing";
                case BrokenLeg: return "a broken leg";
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
        public const float ChoiceSeconds = 1.4f;
        public const float WrongFixCost = 10f;
        public const float BadBeatCost = 2f;

        public int InjuryKind;
        public int CauseKind;
        public int Stage;
        public int Step;
        public float Condition;
        public float Hold;
        public int Count;
        public float Clock;
        public int Crashes;
        public int Event { get; private set; }

        public TraumaCase(int seed)
        {
            if (seed < 0) seed = -seed;
            InjuryKind = seed % Injury.Count;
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
            if (Stage == TraumaStage.Enroute) Drain(EnrouteDrain * dt);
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
        public PayLine Deliver()
        {
            if (Stage != TraumaStage.Transport) return default;
            Stage = TraumaStage.Delivered;
            return JobPay.Transport((int)Condition);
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
                default:
                    return Step == 0 ? "Hold to check his vitals." : Cause.Vitals(CauseKind) + " Tap on the fix: " + Cause.Fix(Showing);
            }
        }
    }
}
