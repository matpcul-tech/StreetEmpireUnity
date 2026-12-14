// Playable shifts in a drop-in city. Medic stays reserved so older saves keep their numbers.
// Cab driver and EMS were added after Medic. SWAT is still a resolved form of Investigator.
using System;

namespace StreetEmpire.Multiplayer
{
    public enum CityRole
    {
        Crew = 0,
        Investigator = 1,
        Swat = 2,
        BusDriver = 3,
        Mechanic = 4,
        Medic = 5,
        CabDriver = 6,
        Ems = 7,
    }

    public enum RoleSwitchResult
    {
        Switched,
        SameRole,
        Unauthorized,
        DeadPlayer,
        Locked,
        NotPlayable,
        UnknownCrew,
    }

    public static class RoleRules
    {
        public const int SwatMinHeat = 3;
        public const int XpPerRank = 100;

        public static bool IsPlayable(CityRole role)
        {
            if (role == CityRole.Medic) return false;
            return Enum.IsDefined(typeof(CityRole), role);
        }

        /// <summary>SWAT deploys at 3 stars or higher, or while a major turf raid is on.</summary>
        public static bool CanDeploySwat(int heatStars, bool majorRaid) => majorRaid || heatStars >= SwatMinHeat;

        public static int RankFor(int xp)
        {
            if (xp < 0) xp = 0;
            return 1 + xp / XpPerRank;
        }
    }
}
