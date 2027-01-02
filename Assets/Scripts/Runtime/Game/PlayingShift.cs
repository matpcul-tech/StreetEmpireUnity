// The shift that is actually being played. Offline and the tests stay on Crew.
// Online uses the role chosen on the title screen.
using StreetEmpire.Boot;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Game
{
    public static class PlayingShift
    {
        public static int Role()
        {
            if (!OnlineArrival.Active) return ShiftIds.Crew;
            return FromName(OnlineArrival.Role);
        }

        public static bool IsCrew() => ShiftGate.CrewWorld(Role());

        /// <summary>An Investigator shift in a patrol uniform works patrol: calls and traffic stops (docs/ROLES.md).</summary>
        public static bool IsPatrol()
        {
            if (Role() != ShiftIds.Investigator) return false;
            var looks = RoleLineup.Bodies(ShiftIds.Investigator);
            return looks.Length > 0 && PatrolRule.IsPatrolBody(looks[OnlineArrival.BodyIndex % looks.Length]);
        }

        /// <summary>On duty with a badge, a detective, a patrol officer or SWAT: no heat of his own, and he does not pull people out of their cars.</summary>
        public static bool Law() { int r = Role(); return r == ShiftIds.Investigator || r == ShiftIds.Swat; }

        public static int FromName(string name)
        {
            if (name == "Investigator") return ShiftIds.Investigator;
            if (name == "Swat") return ShiftIds.Swat;
            if (name == "BusDriver") return ShiftIds.BusDriver;
            if (name == "CabDriver") return ShiftIds.CabDriver;
            if (name == "Ems") return ShiftIds.Ems;
            if (name == "Mechanic") return ShiftIds.Mechanic;
            return ShiftIds.Crew;
        }
    }
}
