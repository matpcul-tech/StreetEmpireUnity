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
