// The shifts on the phone, then the Meshy body for that shift. Crew keeps the body the scene already built.
namespace StreetEmpire.Sim.Jobs
{
    public static class RoleLineup
    {
        public static readonly int[] Offered =
        {
            ShiftIds.Crew,
            ShiftIds.Investigator,
            ShiftIds.BusDriver,
            ShiftIds.CabDriver,
            ShiftIds.Ems,
            ShiftIds.Mechanic,
        };

        public static bool IsOffered(int role)
        {
            for (int i = 0; i < Offered.Length; i++)
                if (Offered[i] == role) return true;
            return false;
        }

        public static string[] Bodies(int role)
        {
            switch (role)
            {
                case ShiftIds.Swat:
                    return new[] { "swat-m-1", "swat-m-2", "swat-f-1" };
                case ShiftIds.Investigator:
                    return new[] { "det-m-1", "det-f-1", "cop-rp-m-1", "cop-rp-f-1" };
                case ShiftIds.BusDriver:
                    return new[] { "bus-m-1", "bus-f-1" };
                case ShiftIds.CabDriver:
                    return new[] { "cab-m-1", "cab-f-1" };
                case ShiftIds.Ems:
                    return new[] { "ems-m-1" };
                case ShiftIds.Mechanic:
                    return new[] { "mech-m-1" };
                default:
                    return new string[0];
            }
        }

        public static string BodyLabel(string slug)
        {
            switch (slug)
            {
                case "swat-m-1": return "SWAT A";
                case "swat-m-2": return "SWAT B";
                case "swat-f-1": return "SWAT C";
                case "det-m-1": return "DETECTIVE A";
                case "det-f-1": return "DETECTIVE B";
                case "cop-rp-m-1": return "PATROL A";
                case "cop-rp-f-1": return "PATROL B";
                case "bus-m-1": return "BUS A";
                case "bus-f-1": return "BUS B";
                case "cab-m-1": return "CAB A";
                case "cab-f-1": return "CAB B";
                case "ems-m-1": return "EMS";
                case "mech-m-1": return "MECHANIC";
                default: return "SHIFT";
            }
        }
    }
}
