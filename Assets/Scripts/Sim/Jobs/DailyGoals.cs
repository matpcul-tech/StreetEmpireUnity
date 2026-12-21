// Three goals a day for one shift. The pick is fixed for a date, so two devices on the same day agree.
namespace StreetEmpire.Sim.Jobs
{
    public struct DailyGoal
    {
        public string Key;
        public string Label;
        public int Need;
        public int Verb;
    }

    public static class DailyGoals
    {
        public const int PerDay = 3;

        public static DailyGoal[] Pick(int role, int year, int month, int day)
        {
            var pool = Pool(role);
            var picked = new DailyGoal[PerDay];
            if (pool.Length == 0)
            {
                for (int i = 0; i < PerDay; i++)
                    picked[i] = new DailyGoal { Key = "shift", Label = "Finish the shift", Need = 1, Verb = JobVerb.Visit };
                return picked;
            }
            int seed = year * 372 + month * 31 + day + role * 97;
            var used = new bool[pool.Length];
            for (int i = 0; i < PerDay; i++)
            {
                seed = seed * 1103515245 + 12345;
                int idx = (int)((uint)seed % (uint)pool.Length);
                int guard = 0;
                while (used[idx] && guard < pool.Length)
                {
                    idx = (idx + 1) % pool.Length;
                    guard++;
                }
                used[idx] = true;
                picked[i] = pool[idx];
            }
            return picked;
        }

        public static DailyGoal[] Pool(int role)
        {
            switch (role)
            {
                case ShiftIds.Investigator:
                    return new[]
                    {
                        G("arrest", "Arrest suspects", 2, JobVerb.Arrest),
                        G("clue", "Collect clues", 3, JobVerb.Clue),
                        G("call", "Clear a call", 1, JobVerb.Arrest),
                    };
                case ShiftIds.Swat:
                    return new[]
                    {
                        G("raid", "Raid a block", 1, JobVerb.Raid),
                        G("arrest", "Arrest suspects", 2, JobVerb.Arrest),
                        G("raids", "Serve two warrants", 2, JobVerb.Raid),
                    };
                case ShiftIds.BusDriver:
                    return new[]
                    {
                        G("fare", "Deliver fares", 4, JobVerb.BusFare),
                        G("stop", "Make the stops", 4, JobVerb.BusStop),
                        G("full", "Fill the bus", 1, JobVerb.BusFull),
                    };
                case ShiftIds.CabDriver:
                    return new[]
                    {
                        G("drop", "Drop fares", 2, JobVerb.CabDrop),
                        G("tip", "Earn a clean tip", 1, JobVerb.CabTip),
                        G("long", "Run a long fare", 1, JobVerb.CabLong),
                    };
                case ShiftIds.Ems:
                    return new[]
                    {
                        G("revive", "Revive people", 2, JobVerb.Revive),
                        G("call", "Answer a call", 1, JobVerb.Revive),
                        G("clinic", "Get a patient to the clinic", 2, JobVerb.Transport),
                    };
                case ShiftIds.Mechanic:
                    return new[]
                    {
                        G("repair", "Repair cars", 2, JobVerb.Repair),
                        G("wreck", "Fix a wreck", 1, JobVerb.Repair),
                        G("chop", "Strip a hot car", 4, JobVerb.Chop),
                    };
                default:
                    return new[]
                    {
                        G("visit", "Check the block", 1, JobVerb.Visit),
                        G("hold", "Hold the shift", 1, JobVerb.Visit),
                        G("again", "Check in again", 1, JobVerb.Visit),
                    };
            }
        }

        static DailyGoal G(string key, string label, int need, int verb) =>
            new DailyGoal { Key = key, Label = label, Need = need, Verb = verb };
    }
}
