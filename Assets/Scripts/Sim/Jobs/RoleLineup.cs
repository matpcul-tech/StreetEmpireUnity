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

        public static readonly string[] All =
        {
            "swat-m-1", "swat-m-2", "swat-f-1",
            "det-m-1", "det-f-1",
            "cop-rp-m-1", "cop-rp-f-1",
            "bus-m-1", "bus-f-1",
            "cab-m-1", "cab-f-1",
            "ems-m-1", "mech-m-1",
            "vendor-m-1", "office-f-1", "elder-f-1",
            // Codes are index plus one and travel online, so new bodies go on the end.
            "ems-f-1",
        };

        /// <summary>0 means no custom body. 1 and up index All.</summary>
        public static int Code(string slug)
        {
            int i = IndexOf(slug);
            return i < 0 ? 0 : i + 1;
        }

        public static string FromCode(int code)
        {
            if (code <= 0 || code > All.Length) return "";
            return All[code - 1];
        }

        public static int IndexOf(string slug)
        {
            if (string.IsNullOrEmpty(slug)) return -1;
            for (int i = 0; i < All.Length; i++)
                if (All[i] == slug) return i;
            return -1;
        }

        /// <summary>Streetwear the player can wear on a crew shift. Two bodies for each crew. The default player mesh is not in this list.</summary>
        public static readonly string[] CrewWear =
        {
            "reds-m-3", "reds-f-2",
            "blue-rp-m-1", "blue-rp-f-1",
            "orange-rp-m-1", "orange-rp-f-1",
            "gold-rp-m-1", "gold-rp-f-1",
        };

        public static string[] Bodies(int role)
        {
            switch (role)
            {
                case ShiftIds.Crew:
                    return CrewWear;
                case ShiftIds.Swat:
                    return new[] { "swat-m-1", "swat-m-2", "swat-f-1" };
                case ShiftIds.Investigator:
                    return new[] { "det-m-1", "det-f-1", "cop-rp-m-1", "cop-rp-f-1" };
                case ShiftIds.BusDriver:
                    return new[] { "bus-m-1", "bus-f-1" };
                case ShiftIds.CabDriver:
                    return new[] { "cab-m-1", "cab-f-1" };
                case ShiftIds.Ems:
                    return new[] { "ems-m-1", "ems-f-1" };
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
                case "ems-m-1": return "EMS A";
                case "ems-f-1": return "EMS B";
                case "mech-m-1": return "MECHANIC";
                case "reds-m-3": return "RED A";
                case "reds-f-2": return "RED B";
                case "blue-rp-m-1": return "BLUE A";
                case "blue-rp-f-1": return "BLUE B";
                case "orange-rp-m-1": return "ORANGE A";
                case "orange-rp-f-1": return "ORANGE B";
                case "gold-rp-m-1": return "GOLD A";
                case "gold-rp-f-1": return "GOLD B";
                default: return "SHIFT";
            }
        }
    }
}
