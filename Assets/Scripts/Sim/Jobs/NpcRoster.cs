// How many NPC workers stay on a shift. A taken role scales down. It never drops to zero.
namespace StreetEmpire.Sim.Jobs
{
    public static class NpcRoster
    {
        public const int Vendor = 1;
        public const int Office = 1;
        public const int Elder = 1;

        public static int Workers(int role, int playersOnRole)
        {
            int open;
            switch (role)
            {
                case ShiftIds.BusDriver:
                case ShiftIds.CabDriver:
                case ShiftIds.Investigator:
                    open = 2;
                    break;
                case ShiftIds.Swat:
                case ShiftIds.Ems:
                case ShiftIds.Mechanic:
                    open = 1;
                    break;
                default:
                    return 0;
            }
            if (playersOnRole < 0) playersOnRole = 0;
            if (playersOnRole > 0) return 1;
            return open;
        }

        /// <summary>One count per shift id. playersOnRole is how many humans hold that shift.</summary>
        public static int[] Staff(int[] playersOnRole)
        {
            var counts = new int[ShiftIds.Count];
            for (int i = 0; i < counts.Length; i++)
            {
                int held = playersOnRole != null && i < playersOnRole.Length ? playersOnRole[i] : 0;
                counts[i] = Workers(i, held);
            }
            return counts;
        }

        public static int JobWorkers(int[] staff)
        {
            if (staff == null) return 0;
            int n = 0;
            for (int i = 0; i < staff.Length; i++) if (staff[i] > 0) n += staff[i];
            return n;
        }
    }
}
