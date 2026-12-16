// The patrol officer (docs/ROLES.md, step 3): an Investigator shift worn in a patrol uniform. First on scene to every
// incident, and traffic stops in between. Some drivers run, and then it is a chase.
namespace StreetEmpire.Sim.Jobs
{
    public static class PatrolRule
    {
        /// <summary>Seconds behind a car, close, before it pulls over.</summary>
        public const float FollowSeconds = 3f;
        public const float FollowMeters = 10f;
        public const float HoldTicket = 2f;
        public const float HoldSecure = 1.5f;
        /// <summary>A chase is caught after this long this close.</summary>
        public const float CatchMeters = 7f;
        public const float CatchSeconds = 3f;
        public const float GiveUpSeconds = 45f;
        /// <summary>Every Nth driver runs.</summary>
        public const int RunEvery = 4;

        /// <summary>The patrol uniforms on the Investigator card are the patrol shift.</summary>
        public static bool IsPatrolBody(string slug) => slug != null && slug.StartsWith("cop-rp");
    }

    public static class StopEvent
    {
        public const int None = 0;
        public const int PulledOver = 1;
        public const int Ran = 2;
        public const int Ticketed = 3;
        public const int Caught = 4;
        public const int Lost = 5;
    }

    public sealed class TrafficStop
    {
        /// <summary>0 idle, 1 following, 2 pulled over, 3 chase, 4 over.</summary>
        public int Phase;
        public bool Runs;
        public float T;
        public float Close;
        public int Event { get; private set; }

        public void Begin(bool runs)
        {
            Phase = 1;
            Runs = runs;
            T = 0f;
            Close = 0f;
            Event = StopEvent.None;
        }

        public PayLine Tick(float dt, float meters, bool atWindow, bool holding)
        {
            Event = StopEvent.None;
            if (Phase == 1)
            {
                if (meters <= PatrolRule.FollowMeters) T += dt;
                else T = T > dt ? T - dt : 0f;
                if (T < PatrolRule.FollowSeconds) return default;
                Phase = 2; T = 0f; Event = StopEvent.PulledOver;
                return default;
            }
            if (Phase == 2)
            {
                if (!atWindow) { T = 0f; return default; }
                if (Runs) { Phase = 3; T = 0f; Close = 0f; Event = StopEvent.Ran; return default; }
                if (!holding) { T = 0f; return default; }
                T += dt;
                if (T < PatrolRule.HoldTicket) return default;
                Phase = 4; Event = StopEvent.Ticketed;
                return JobPay.For(JobVerb.Ticket, 1);
            }
            if (Phase == 3)
            {
                T += dt;
                Close = meters <= PatrolRule.CatchMeters ? Close + dt : 0f;
                if (Close >= PatrolRule.CatchSeconds) { Phase = 4; Event = StopEvent.Caught; return JobPay.For(JobVerb.Arrest, 1); }
                if (T >= PatrolRule.GiveUpSeconds) { Phase = 4; Event = StopEvent.Lost; }
            }
            return default;
        }
    }
}
