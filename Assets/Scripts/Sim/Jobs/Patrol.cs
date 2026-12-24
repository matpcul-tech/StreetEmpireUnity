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

    /// <summary>What running the plate turns up about the driver.</summary>
    public static class Plate
    {
        public const int Clean = 0, Expired = 1, Warrant = 2, Contraband = 3, Count = 4;

        public static string Read(int status)
        {
            switch (status)
            {
                case Clean: return "Plate's clean, license good. Nervous, that's all.";
                case Expired: return "License expired three months ago.";
                case Warrant: return "Hit: the driver has a warrant out.";
                default: return "Clean plate, but you smell it, and he keeps looking under the seat.";
            }
        }
    }

    /// <summary>The calls a patrol officer can make at the window.</summary>
    public static class StopCall
    {
        public const int Warning = 0, Ticket = 1, Search = 2, Arrest = 3, Count = 4;
        public static string Name(int call) => call == Warning ? "Warning" : call == Ticket ? "Ticket" : call == Search ? "Search the car" : "Arrest";
        /// <summary>The right call for what the plate turned up.</summary>
        public static int Right(int status) => status == Plate.Clean ? Warning : status == Plate.Expired ? Ticket : status == Plate.Warrant ? Arrest : Search;
    }

    /// <summary>At the window of a stopped car: hold to run the plate, read what comes back, then tap when the right call
    /// shows (the calls cycle). The wrong call ends the stop with nothing: a clean driver you search files a complaint, a
    /// wanted one you wave off drives away. A search on the right car is a hold, and what it finds pays on top of the
    /// arrest.</summary>
    public sealed class PlateCheck
    {
        public const float RunSeconds = 1f;
        public const float CallSeconds = 1.3f;
        public const float SearchSeconds = 2f;

        public const int Revealed = 1, RightCall = 2, WrongCall = 3, Found = 4;

        public readonly int Status;
        public int Step;
        public float Hold;
        public float Clock;
        public bool Done;
        public bool Good;
        public int Event { get; private set; }

        public PlateCheck(int seed)
        {
            if (seed < 0) seed = -seed;
            Status = seed % Plate.Count;
        }

        public int Showing => (int)(Clock / CallSeconds) % StopCall.Count;

        public void Tick(float dt, bool holding, bool tapped)
        {
            Event = -1;
            if (Done) return;
            Clock += dt;
            if (Step == 0)
            {
                if (!holding) { Hold = 0f; return; }
                Hold += dt;
                if (Hold < RunSeconds) return;
                Step = 1; Hold = 0f; Clock = 0f; Event = Revealed;
                return;
            }
            if (Step == 1)
            {
                if (!tapped) return;
                int call = Showing;
                if (call != StopCall.Right(Status)) { Done = true; Good = false; Event = WrongCall; return; }
                if (call == StopCall.Search) { Step = 2; Hold = 0f; Event = RightCall; return; }
                Done = true; Good = true; Event = RightCall;
                return;
            }
            if (!holding) { Hold = 0f; return; }
            Hold += dt;
            if (Hold < SearchSeconds) return;
            Done = true; Good = true; Event = Found;
        }

        /// <summary>What a stop done right pays: the call's own line, and a search that finds something pays the seizure
        /// with the arrest.</summary>
        public PayLine[] Pay()
        {
            if (!Done || !Good) return new PayLine[0];
            switch (StopCall.Right(Status))
            {
                case StopCall.Warning: return new[] { JobPay.For(JobVerb.Warning, 1) };
                case StopCall.Ticket: return new[] { JobPay.For(JobVerb.Ticket, 1) };
                case StopCall.Arrest: return new[] { JobPay.For(JobVerb.Arrest, 1) };
                default: return new[] { JobPay.For(JobVerb.Seizure, 1), JobPay.For(JobVerb.Arrest, 1) };
            }
        }

        public string Instruction()
        {
            if (Step == 0) return "Hold to run the plate.";
            if (Step == 2) return "Hold to search the car.";
            return Plate.Read(Status) + " Tap your call: " + StopCall.Name(Showing);
        }

        public string Outcome()
        {
            if (Good) return Status == Plate.Clean ? "Warning given. He thanks you." : Status == Plate.Expired ? "Ticket written."
                : Status == Plate.Warrant ? "Out of the car. Cuffed on the warrant." : "Found a stash under the seat. Cuffed.";
            return Status == Plate.Clean ? "Wrong call. He was clean: he files a complaint."
                : Status == Plate.Warrant ? "Wrong call. He drives off. Dispatch: that was a wanted man."
                : Status == Plate.Contraband ? "Wrong call. Whatever he had is gone now."
                : "Wrong call. He had an expired license and you let it slide.";
        }
    }
}
