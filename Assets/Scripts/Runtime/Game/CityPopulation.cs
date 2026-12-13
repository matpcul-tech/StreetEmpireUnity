// How full the server city stays. A dedicated room uses the same townie, traffic, and guard
// counts for 1 player as it does for 16, so a small room is not an empty street.
// Offline single-player never sets HoldOpen and keeps its own distance sleep.
namespace StreetEmpire.Game
{
    public struct NpcBudget
    {
        public int Townies;
        public int Traffic;
        public int Guards;
    }

    public static class CityPopulation
    {
        public const int FullTownies = 16;
        public const int FullTraffic = 8;
        public const int FullGuards = 8;
        /// <summary>Meters from the scene player. Guards inside this stay posted on a dedicated room.</summary>
        public const float StaffRadius = 140f;

        public static int Seated { get; private set; }
        public static bool ServerProcess { get; private set; }
        /// <summary>When set, townies do not sleep, traffic stays at the full count, and nearby guards stay posted.</summary>
        public static bool HoldOpen { get; private set; }

        /// <summary>An empty count rests. One player gets the same budget as a full room.</summary>
        public static NpcBudget BudgetFor(int seated)
        {
            if (seated < 1) return default;
            return new NpcBudget { Townies = FullTownies, Traffic = FullTraffic, Guards = FullGuards };
        }

        public static bool SameCity(int seatedA, int seatedB)
        {
            var a = BudgetFor(seatedA);
            var b = BudgetFor(seatedB);
            return a.Townies == b.Townies && a.Traffic == b.Traffic && a.Guards == b.Guards;
        }

        /// <summary>The dedicated process keeps the city up, including before the second player arrives.</summary>
        public static void HoldForServer()
        {
            ServerProcess = true;
            HoldOpen = true;
        }

        public static void NoteSeated(int seated)
        {
            if (seated < 0) seated = 0;
            Seated = seated;
            if (ServerProcess) HoldOpen = true;
        }

        public static void ReleaseServer()
        {
            ServerProcess = false;
            HoldOpen = false;
            Seated = 0;
        }
    }
}
