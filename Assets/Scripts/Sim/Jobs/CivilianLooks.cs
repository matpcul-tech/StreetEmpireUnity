// Civilian pedestrian looks for city jobs. The EMS uniform stays out so riders, fares, witnesses, and victims
// do not wear the medic body. Looks rotate by salt, and a group (bus stop, crime scene) skips a look already used.
namespace StreetEmpire.Sim.Jobs
{
    public static class CivilianLooks
    {
        public const string EmsUniform = "ems-m-1";

        /// <summary>Every pedestrian model except the EMS uniform. Order follows GameBuilder.PedLooks, minus ems-m-1.</summary>
        public static readonly string[] All =
        {
            "locals-m-3", "ped-f-1", "locals-m-1", "ped-f-2", "ped-m-3", "ped-f-3",
            "ped-m-4", "ped-f-4", "ped-m-5", "ped-f-5",
            "ped-rp-m-1", "ped-rp-f-1", "ped-rp-m-2", "ped-rp-f-2",
            "ped-rp-m-3", "ped-rp-f-3", "ped-rp-m-4", "ped-rp-f-4",
            "mech-m-1", "vendor-m-1", "office-f-1", "elder-f-1",
        };

        public static int Count => All.Length;

        public static string At(int salt)
        {
            int n = All.Length;
            int i = salt % n;
            if (i < 0) i += n;
            return All[i];
        }

        /// <summary>A civilian look for this salt that is not already in taken[0..takenCount).</summary>
        public static string OtherThan(int salt, string[] taken, int takenCount)
        {
            int n = All.Length;
            int start = salt % n;
            if (start < 0) start += n;
            for (int k = 0; k < n; k++)
            {
                string look = All[(start + k) % n];
                if (!Contains(taken, takenCount, look)) return look;
            }
            return All[start];
        }

        /// <summary>Witnesses in dest[0..witnessCount), then the victim in dest[witnessCount]. None share a look.</summary>
        public static void FillScene(int seed, int witnessCount, string[] dest)
        {
            if (dest == null || dest.Length == 0) return;
            if (witnessCount < 0) witnessCount = 0;
            if (witnessCount > dest.Length - 1) witnessCount = dest.Length - 1;
            for (int i = 0; i < witnessCount; i++)
                dest[i] = OtherThan(seed + i, dest, i);
            dest[witnessCount] = OtherThan(seed + 11, dest, witnessCount);
        }

        static bool Contains(string[] taken, int takenCount, string look)
        {
            if (taken == null || look == null) return false;
            if (takenCount > taken.Length) takenCount = taken.Length;
            for (int i = 0; i < takenCount; i++)
                if (taken[i] == look) return true;
            return false;
        }
    }
}
