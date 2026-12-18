// Ryde: the rideshare app any crew member can sign onto in their own car (docs/ROLES.md). It is a side gig, not a
// career: fares pay well under a cab. What keeps it from going stale (taxi games that are only pick up and drop off
// get called repetitive): every rider has a mood, close passes tip a rider in a hurry, a streak pays, and for a crew
// member some fares are quiet ones, a crew hand slipped onto a rival block, paid in turf instead of cash.
namespace StreetEmpire.Sim.Jobs
{
    public static class RydeMood
    {
        public const int Easy = 0;
        /// <summary>Late: a clock on the ride, and close passes earn tips.</summary>
        public const int Hurry = 1;
        /// <summary>Nervous: two knocks and they get out.</summary>
        public const int Calm = 2;
    }

    public static class RydeOutcome
    {
        public const int Riding = 0;
        public const int Late = 1;
        public const int Shaken = 2;
    }

    public sealed class RydeRide
    {
        public const float MetersPerSecondAllowed = 7f;
        public const float SpareSeconds = 15f;
        public const int CalmKnocks = 2;

        public int Mood;
        public bool Quiet;
        public float Meters;
        public float Clock;
        public float Limit;
        public int Knocks;
        public int Tips;
        public int Outcome;

        /// <summary>Picked up: a rider in a hurry gets a clock from the straight-line distance to the drop.</summary>
        public void Start(int mood, bool quiet, float straight)
        {
            Mood = mood; Quiet = quiet; Meters = 0f; Clock = 0f; Knocks = 0; Tips = 0; Outcome = RydeOutcome.Riding;
            Limit = mood == RydeMood.Hurry ? straight / MetersPerSecondAllowed + SpareSeconds : 0f;
        }

        public void Tick(float dt, float moved, bool knocked, int closePasses)
        {
            if (Outcome != RydeOutcome.Riding) return;
            Clock += dt;
            Meters += moved;
            if (knocked) Knocks++;
            if (Mood == RydeMood.Hurry && closePasses > 0) Tips += closePasses;
            if (Mood == RydeMood.Hurry && Clock > Limit) Outcome = RydeOutcome.Late;
            else if (Mood == RydeMood.Calm && Knocks >= CalmKnocks) Outcome = RydeOutcome.Shaken;
        }

        public float Left => Limit - Clock;

        public PayLine Drop(bool streak) => Outcome != RydeOutcome.Riding ? default : JobPay.Ryde((int)(Meters / 10f), Tips, Quiet, streak);
    }
}
