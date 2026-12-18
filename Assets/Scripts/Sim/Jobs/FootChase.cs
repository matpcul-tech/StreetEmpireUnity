// Someone runs: a suspect still at a patrol call, or a cab fare who skips out without paying. Catch up and he is
// down; hold Use beside him to cuff (patrol) or collect (cab). Fall too far behind or take too long and he is gone.
namespace StreetEmpire.Sim.Jobs
{
    public static class ChaseState
    {
        public const int Running = 0;
        public const int Down = 1;
        public const int Done = 2;
        public const int Lost = 3;
    }

    public sealed class FootChase
    {
        public const float TackleMeters = 1.8f;
        public const float ReachMeters = 2.4f;
        public const float LoseMeters = 45f;
        public const float GiveUpSeconds = 40f;
        public const float HoldSeconds = 1.5f;
        /// <summary>He runs a touch slower than a sprinting player, so a chase is won by not giving up.</summary>
        public const float RunSpeed = 5.6f;

        public int State;
        public float T;
        public float Hold;
        public int Event { get; private set; }

        public void Tick(float dt, float meters, bool holding)
        {
            Event = -1;
            if (State == ChaseState.Running)
            {
                T += dt;
                if (meters <= TackleMeters) { State = ChaseState.Down; Hold = 0f; Event = ChaseState.Down; return; }
                if (meters > LoseMeters || T > GiveUpSeconds) { State = ChaseState.Lost; Event = ChaseState.Lost; }
                return;
            }
            if (State != ChaseState.Down) return;
            if (meters > ReachMeters || !holding) { Hold = 0f; return; }
            Hold += dt;
            if (Hold < HoldSeconds) return;
            State = ChaseState.Done;
            Event = ChaseState.Done;
        }
    }
}
