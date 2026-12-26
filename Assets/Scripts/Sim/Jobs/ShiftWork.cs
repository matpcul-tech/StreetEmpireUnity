// Small clocks for each shift. The scene moves bodies. This file only advances the job.
namespace StreetEmpire.Sim.Jobs
{
    public sealed class BusRoute
    {
        public const float WaitSeconds = 4f;
        public const int StopCount = 4;
        public int Stop;
        public float Wait;
        public int Aboard;
        public bool Waiting;
        public int Delivered;

        public PayLine Tick(float dt, bool atStop, int boarding, bool playerBoards)
        {
            if (!atStop)
            {
                Waiting = false;
                Wait = 0f;
                return default;
            }
            if (!Waiting)
            {
                Waiting = true;
                Wait = 0f;
                int take = boarding;
                if (playerBoards) take += 1;
                if (take < 0) take = 0;
                if (take > JobPay.MaxFares) take = JobPay.MaxFares;
                Aboard += take;
                return default;
            }
            Wait += dt;
            if (Wait < WaitSeconds) return default;
            Waiting = false;
            Wait = 0f;
            int riding = Aboard;
            bool full = riding >= 3;
            Aboard = 0;
            Delivered += riding;
            Stop = (Stop + 1) % StopCount;
            PayLine line;
            if (riding > 0)
            {
                line = JobPay.For(JobVerb.BusFare, riding);
                line.Also = JobVerb.BusStop;
                line.Xp += 2;
            }
            else line = JobPay.For(JobVerb.BusStop, 1);
            if (full)
            {
                line.Third = JobVerb.BusFull;
                line.Cash += JobPay.FullBusCash;
                line.Xp += 4;
                line.Flags |= 4;
            }
            line.Meter = riding;
            return line;
        }
    }

    public sealed class CabFare
    {
        public const float FastSeconds = 80f;
        public const float LongMeters = 30f;
        public int Phase;
        public float Meter;
        public int Crashes;
        public float Seconds;
        /// <summary>Who is riding (CabMood). A hurry fare's tip needs the drop inside Limit.</summary>
        public int Mood;
        public float Limit = FastSeconds;
        /// <summary>An errand fare: a stop on the way still to make.</summary>
        public bool StopPending;
        public float StopWait;
        public const float StopSeconds = 4f;

        /// <summary>Set who is riding before the pickup. straight: meters from pickup to drop.</summary>
        public void SetMood(int mood, float straight)
        {
            Mood = mood;
            Limit = mood == CabMood.Hurry ? straight / 7f + 15f : FastSeconds;
            StopPending = mood == CabMood.Errand;
            StopWait = 0f;
        }

        /// <summary>Parked at the errand stop: true once the passenger is back in.</summary>
        public bool WaitAtStop(float dt)
        {
            if (!StopPending || Phase != 2) return false;
            StopWait += dt;
            if (StopWait < StopSeconds) return false;
            StopPending = false;
            return true;
        }

        public bool Late => Mood == CabMood.Hurry && Seconds > Limit;

        public void Begin()
        {
            if (Phase == 0) Phase = 1;
        }

        public void ArrivePickup()
        {
            if (Phase != 1) return;
            Phase = 2;
            Meter = 0f;
            Crashes = 0;
            Seconds = 0f;
        }

        public void Drive(float dt, float meters, bool crashed)
        {
            if (Phase != 2) return;
            if (meters > 0f) Meter += meters;
            if (dt > 0f) Seconds += dt;
            if (crashed) Crashes++;
        }

        public PayLine ArriveDrop()
        {
            if (Phase != 2) return default;
            if (StopPending) return default;
            int tenths = (int)(Meter / 10f);
            bool fast = Seconds <= Limit && Crashes == 0 && Meter > 1f;
            bool longFare = Meter >= LongMeters;
            Phase = 0;
            return JobPay.Cab(tenths, Crashes, fast, longFare);
        }
    }

    public sealed class CaseWork
    {
        public const int ClueGoal = 3;
        public const float SceneSeconds = 45f;
        public const float HoldCuff = 1.5f;
        public const float HoldRaid = 6f;
        public const float HoldClue = 1f;
        public int Phase;
        public float Timer;
        public float Hold;
        public int Clues;

        public void OpenCall(bool wanted)
        {
            if (Phase == 0 && wanted) Phase = 1;
        }

        public void OpenScene()
        {
            if (Phase == 0) Phase = 3;
        }

        public void Arrive()
        {
            if (Phase == 1) { Phase = 2; Hold = 0f; }
            else if (Phase == 3) { Phase = 4; Timer = 0f; Hold = 0f; Clues = 0; }
            else if (Phase == 5) { Phase = 6; Hold = 0f; }
        }

        /// <summary>SWAT with a warrant (or a standoff call) goes straight to the raid.</summary>
        public void OpenWarrant()
        {
            if (Phase != 0) return;
            Phase = 5;
            Timer = 0f;
            Hold = 0f;
        }

        /// <summary>The scene is worked (every piece bagged, every witness heard). SWAT goes on to the raid.</summary>
        public void SceneDone(bool raidAllowed)
        {
            if (Phase != 4) return;
            Phase = raidAllowed ? 5 : 0;
            Timer = 0f;
            Hold = 0f;
            Clues = 0;
        }

        /// <summary>Every suspect at the raid is cuffed: the raid pays and the case is closed.</summary>
        public PayLine RaidDone()
        {
            if (Phase != 6) return default;
            Phase = 0;
            Hold = 0f;
            return JobPay.For(JobVerb.Raid, 1);
        }

        public PayLine Tick(float dt, bool holding, bool raidAllowed)
        {
            if (Phase == 2)
            {
                if (!holding) { Hold = 0f; return default; }
                Hold += dt;
                if (Hold < HoldCuff) return default;
                Phase = 3;
                Hold = 0f;
                return JobPay.For(JobVerb.Arrest, 1);
            }
            if (Phase == 4)
            {
                Timer += dt;
                if (Timer > SceneSeconds) { Phase = 0; Timer = 0f; Clues = 0; return default; }
                if (!holding) { Hold = 0f; return default; }
                Hold += dt;
                if (Hold < HoldClue) return default;
                Hold = 0f;
                Clues++;
                var pay = JobPay.For(JobVerb.Clue, 1);
                if (Clues >= ClueGoal)
                {
                    Phase = raidAllowed ? 5 : 0;
                    Clues = 0;
                    Timer = 0f;
                }
                return pay;
            }
            if (Phase == 6)
            {
                if (!raidAllowed) { Phase = 0; return default; }
                if (!holding) { Hold = 0f; return default; }
                Hold += dt;
                if (Hold < HoldRaid) return default;
                Phase = 0;
                Hold = 0f;
                return JobPay.For(JobVerb.Raid, 1);
            }
            return default;
        }
    }

    public sealed class HoldJob
    {
        public float Held;
        public float Need;
        public int Verb;

        public HoldJob(int verb, float need)
        {
            Verb = verb;
            Need = need;
        }

        public PayLine Tick(float dt, bool holding, bool targetReady)
        {
            if (!targetReady || !holding) { Held = 0f; return default; }
            Held += dt;
            if (Held < Need) return default;
            Held = 0f;
            return JobPay.For(Verb, 1);
        }
    }

    public sealed class StallJob
    {
        public const float SaleEvery = 8f;
        public float Timer;
        public int Sales;

        public PayLine Tick(float dt, bool atStall)
        {
            if (!atStall) return default;
            Timer += dt;
            if (Timer < SaleEvery) return default;
            Timer -= SaleEvery;
            Sales++;
            return JobPay.For(JobVerb.Sale, 1);
        }
    }

    public sealed class DayLoop
    {
        public const float WorkSeconds = 20f;
        public const float HomeSeconds = 12f;
        public int Phase;
        public float Timer;

        public void Tick(float dt, bool arrived)
        {
            if (Phase == 0 && arrived) { Phase = 1; Timer = 0f; return; }
            if (Phase == 1)
            {
                Timer += dt;
                if (Timer >= WorkSeconds) { Phase = 2; Timer = 0f; }
                return;
            }
            if (Phase == 2 && arrived)
            {
                Timer += dt;
                if (Timer >= HomeSeconds) { Phase = 0; Timer = 0f; }
            }
        }
    }

    /// <summary>A mechanic wreck is a car at or under 70 percent, including one placed at 40 percent. A healthy car is not.</summary>
    public static class WreckRule
    {
        public const float Damaged = 0.7f;
        public const float Placed = 0.4f;

        public static bool NeedsWork(float hp, float max) => max > 0f && hp <= max * Damaged;

        public static float PlacedHp(float max) => max * Placed;
    }

    /// <summary>A rider starts a fight at the door (at every fourth stop, from the third). The bus does not leave until it
    /// is dealt with: get out, get to the door and hold Use to put him off, and the driver is paid for it. Leave it and the
    /// fight spills over: two riders are hurt (their fares are gone) and it goes on the room's board as a fight, a call
    /// for patrol and EMS.</summary>
    public sealed class BusTrouble
    {
        public const float FuseSeconds = 20f;
        public const float HoldSeconds = 1.5f;
        /// <summary>The bus counts as stopped under this speed (m/s).</summary>
        public const float StopSpeed = 1.5f;
        public const float DoorMeters = 4f;
        public const int Hurt = 2;

        public const int Brewing = 0, Handled = 1, Spilled = 2;

        /// <summary>Does trouble start at the stop after this many stops?</summary>
        public static bool Starts(int stopsDone) => stopsDone > 0 && stopsDone % 4 == 2;

        public int State;
        public float T;
        public float Hold;
        public int Event { get; private set; }

        public void Tick(float dt, bool busStopped, bool atDoor, bool holding)
        {
            Event = -1;
            if (State != Brewing) return;
            T += dt;
            if (busStopped && atDoor && holding)
            {
                Hold += dt;
                if (Hold >= HoldSeconds) { State = Handled; Event = Handled; return; }
            }
            else Hold = 0f;
            if (T >= FuseSeconds) { State = Spilled; Event = Spilled; }
        }
    }

    /// <summary>Who gets in the cab. Normal; Hurry (beat the clock for the tip); Calm (every bump costs a star);
    /// Errand (a stop on the way, wait for them, the meter runs).</summary>
    public static class CabMood
    {
        public const int Normal = 0, Hurry = 1, Calm = 2, Errand = 3, Count = 4;
    }

    /// <summary>The passenger's stars and the driver's rating. Low-rated drivers wait longer for fares; top-rated ones
    /// get premium fares across town.</summary>
    public static class CabRating
    {
        public const float SlowBelow = 3.5f, PremiumFrom = 4.8f;
        public const int SlowAfter = 3, PremiumAfter = 5;
        public const float SlowWait = 8f;

        public static int Stars(int mood, int crashes, bool late)
        {
            int stars = 5 - crashes * (mood == CabMood.Calm ? 2 : 1) - (late ? 2 : 0);
            return stars < 1 ? 1 : stars > 5 ? 5 : stars;
        }

        public static float Average(int sum, int rides) => rides <= 0 ? 5f : (float)sum / rides;
        public static bool Slow(int sum, int rides) => rides >= SlowAfter && Average(sum, rides) < SlowBelow;
        public static bool Premium(int sum, int rides) => rides >= PremiumAfter && Average(sum, rides) >= PremiumFrom;
    }
}
