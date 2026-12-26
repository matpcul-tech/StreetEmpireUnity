// Street races, a crew side gig alongside Ryde: a rival crew throws down a time. Pull up and stop at the start line,
// count down from three, then hit every checkpoint in order and cross the last one under their time. Winning pays and
// the town hears about it; losing costs nothing but the bragging rights.
namespace StreetEmpire.Sim.Jobs
{
    public static class RaceState
    {
        public const int Offered = 0, Countdown = 1, Racing = 2, Won = 3, Lost = 4;
    }

    public sealed class StreetRace
    {
        public const float CountdownSeconds = 3f;
        public const int Checkpoints = 4;
        /// <summary>The rival's time: the straight-line course at this speed, plus a little slack.</summary>
        public const float RivalSpeed = 15f;
        public const float Slack = 6f;
        public const float CheckpointMeters = 8f;
        public const float StopSpeed = 2f;

        public int State;
        public int Next;
        public float T;
        public readonly float Target;
        public int Event { get; private set; }

        /// <summary>straight: the meters from the start through every checkpoint in turn.</summary>
        public StreetRace(float straight) { Target = straight / RivalSpeed + Slack; }

        public bool Done => State == RaceState.Won || State == RaceState.Lost;
        public float Left => Target - T;
        public int CountLeft => (int)System.Math.Ceiling(CountdownSeconds - T);

        public void Tick(float dt, bool atStart, float speed, bool atCheckpoint)
        {
            Event = -1;
            switch (State)
            {
                case RaceState.Offered:
                    if (atStart && System.Math.Abs(speed) < StopSpeed) { State = RaceState.Countdown; T = 0f; }
                    return;
                case RaceState.Countdown:
                    T += dt;
                    if (T >= CountdownSeconds) { State = RaceState.Racing; T = 0f; Event = RaceState.Racing; }
                    return;
                case RaceState.Racing:
                    T += dt;
                    if (T > Target) { State = RaceState.Lost; Event = RaceState.Lost; return; }
                    if (!atCheckpoint) return;
                    Next++;
                    if (Next >= Checkpoints) { State = RaceState.Won; Event = RaceState.Won; }
                    return;
            }
        }

        public PayLine Pay() => State == RaceState.Won ? JobPay.For(JobVerb.RaceWin, 1) : default;
    }
}
