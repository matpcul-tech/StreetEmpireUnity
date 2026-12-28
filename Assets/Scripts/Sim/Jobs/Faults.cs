// Real repairs for the mechanic (after the first repair of a shift): find what is wrong, then fix it the way that
// fault is fixed, each a short game on the Use button. Hold to run the diagnostic first. A flat: tap to break the lugs,
// hold to fit the spare. A dead battery: hold to clamp the cables, tap to crank on the CRANK window (off it floods).
// Overheating: hold to pour coolant and let go with the gauge in the green (past it spills). A clean job pays a bonus.
namespace StreetEmpire.Sim.Jobs
{
    public static class Fault
    {
        public const int Flat = 0;
        public const int Battery = 1;
        public const int Overheat = 2;
        public const int Count = 3;

        public static string Name(int fault) => fault == Flat ? "a flat tire" : fault == Battery ? "a dead battery" : "an overheated engine";
    }

    public sealed class FaultJob
    {
        public const float DiagnoseSeconds = 1.4f;
        public const int Lugs = 5;
        public const float SpareSeconds = 1.9f;
        public const float ClampSeconds = 1.4f;
        public const float CrankCycle = 1.2f;
        public const float CrankWindow = 0.35f;
        public const float FillRate = 0.45f;
        public const float GreenLow = 0.7f, GreenHigh = 0.9f;
        public const float SpillAt = 1f;

        public readonly int Kind;
        public int Step;
        public int Mistakes;
        public bool Done;
        public float Hold;
        public float Clock;
        public float Gauge;
        public int Count;
        bool wasHolding;
        public int Event { get; private set; }

        public FaultJob(int seed)
        {
            if (seed < 0) seed = -seed;
            Kind = seed % Fault.Count;
        }

        public bool Diagnosed => Step > 0;
        /// <summary>The crank lands while this is true.</summary>
        public bool CrankOn => Clock % CrankCycle < CrankWindow;
        public bool Clean => Done && Mistakes == 0;

        /// <summary>How far along, 0 to 1, for the bar over the car.</summary>
        public float Progress
        {
            get
            {
                if (Done) return 1f;
                if (Step == 0) return 0.25f * Hold / DiagnoseSeconds;
                switch (Kind)
                {
                    case Fault.Flat: return Step == 1 ? 0.25f + 0.4f * Count / Lugs : 0.65f + 0.35f * Hold / SpareSeconds;
                    case Fault.Battery: return Step == 1 ? 0.25f + 0.4f * Hold / ClampSeconds : 0.7f;
                    default: return 0.25f + 0.75f * System.Math.Min(Gauge / GreenLow, 1f);
                }
            }
        }

        public void Tick(float dt, bool holding, bool tapped)
        {
            Event = -1;
            if (Done) return;
            Clock += dt;
            bool released = wasHolding && !holding;
            wasHolding = holding;
            if (Step == 0) { if (HoldFor(dt, holding, DiagnoseSeconds)) Next(); return; }
            switch (Kind)
            {
                case Fault.Flat:
                    if (Step == 1) { if (tapped && ++Count >= Lugs) Next(); }
                    else if (HoldFor(dt, holding, SpareSeconds)) Finish();
                    break;
                case Fault.Battery:
                    if (Step == 1) { if (HoldFor(dt, holding, ClampSeconds)) { Next(); Clock = 0f; } }
                    else if (tapped)
                    {
                        if (CrankOn) Finish();
                        else { Mistakes++; Event = 2; }
                    }
                    break;
                default:
                    if (holding)
                    {
                        Gauge += FillRate * dt;
                        if (Gauge >= SpillAt) { Gauge = 0.3f; Mistakes++; Event = 2; wasHolding = false; }
                    }
                    else if (released && Gauge >= GreenLow && Gauge <= GreenHigh) Finish();
                    break;
            }
        }

        bool HoldFor(float dt, bool holding, float need)
        {
            if (!holding) return false;   // letting go keeps what is done
            Hold += dt;
            if (Hold < need) return false;
            Hold = 0f;
            return true;
        }

        void Next() { Step++; Count = 0; Hold = 0f; Event = 1; }
        void Finish() { Done = true; Event = 3; }

        public string Instruction()
        {
            if (Step == 0) return "Hold to run the diagnostic.";
            switch (Kind)
            {
                case Fault.Flat:
                    return Step == 1 ? "Flat tire. Tap to break the lugs (" + Count + "/" + Lugs + ")." : "Hold to fit the spare.";
                case Fault.Battery:
                    return Step == 1 ? "Dead battery. Hold to clamp the cables." : CrankOn ? "CRANK!" : "Tap to crank on CRANK.";
                default:
                    int pct = (int)(Gauge * 100f);
                    string zone = Gauge < GreenLow ? "low" : Gauge <= GreenHigh ? "GREEN, let go" : "too full";
                    return "Overheated. Hold to pour coolant, let go in the green. Gauge " + pct + "% (" + zone + ").";
            }
        }
    }
}
