// Words on the shift cards. Rank comes from the profile. No Unity types.
namespace StreetEmpire.Sim.Jobs
{
    public struct RoleCardInfo
    {
        public int Pick;
        public string Name;
        public string Blurb;
        public string Pay;
        public string RankLine;
        public string[] Choices;
        public int Accent;
        public string Portrait;
    }

    public static class RoleMenu
    {
        public static RoleCardInfo[] Build(bool investigatorAsSwat, int[] ranks)
        {
            var cards = new RoleCardInfo[RoleLineup.Offered.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                int role = RoleLineup.Offered[i];
                bool swat = investigatorAsSwat && role == ShiftIds.Investigator;
                int wear = swat ? ShiftIds.Swat : role;
                cards[i] = new RoleCardInfo
                {
                    Pick = role,
                    Name = NameOf(role, swat),
                    Blurb = BlurbOf(role, swat),
                    Pay = PayOf(role, swat),
                    RankLine = "Rank " + Rank(ranks, wear),
                    Choices = ChoicesOf(role, swat),
                    Accent = AccentOf(role, swat),
                    Portrait = PortraitOf(role, swat),
                };
            }
            return cards;
        }

        public static string NameOf(int role, bool asSwat)
        {
            if (role == ShiftIds.Investigator && asSwat) return "SWAT";
            switch (role)
            {
                case ShiftIds.Crew: return "Crew";
                case ShiftIds.Investigator: return "Investigator";
                case ShiftIds.BusDriver: return "Bus Driver";
                case ShiftIds.CabDriver: return "Cab Driver";
                case ShiftIds.Ems: return "EMS";
                case ShiftIds.Mechanic: return "Mechanic";
                default: return "Shift";
            }
        }

        public static string BlurbOf(int role, bool asSwat)
        {
            if (role == ShiftIds.Investigator && asSwat) return "Deploy on a hot block and raid it.";
            switch (role)
            {
                case ShiftIds.Crew: return "Hold a block with your crew.";
                case ShiftIds.Investigator: return "Answer crime calls, cuff suspects, and collect clues.";
                case ShiftIds.BusDriver: return "Walk a route, stop, and carry passengers.";
                case ShiftIds.CabDriver: return "Pick up a fare and drive them across town.";
                case ShiftIds.Ems: return "Reach people who are down and get them back up.";
                case ShiftIds.Mechanic: return "Fix damaged cars.";
                default: return "Work a shift.";
            }
        }

        public static string PayOf(int role, bool asSwat)
        {
            if (role == ShiftIds.Investigator && asSwat)
                return "Raid $" + JobPay.RaidCash + ". Arrest $" + JobPay.ArrestCash + ".";
            switch (role)
            {
                case ShiftIds.Crew: return "Check the block for $" + JobPay.VisitCash + ".";
                case ShiftIds.Investigator: return "Arrest $" + JobPay.ArrestCash + ". Clue $" + JobPay.ClueCash + ". Raid $" + JobPay.RaidCash + " as SWAT.";
                case ShiftIds.BusDriver: return "Fare $" + JobPay.FareCash + " a passenger.";
                case ShiftIds.CabDriver: return "Meter from $" + JobPay.CabBase + ", plus a $" + JobPay.CabTipCash + " tip.";
                case ShiftIds.Ems: return "Revive $" + JobPay.ReviveCash + ".";
                case ShiftIds.Mechanic: return "Repair $" + JobPay.RepairCash + ".";
                default: return "";
            }
        }

        public static string[] ChoicesOf(int role, bool asSwat)
        {
            if (role == ShiftIds.Crew)
            {
                var crew = RoleLineup.Bodies(ShiftIds.Crew);
                var names = new string[crew.Length];
                for (int i = 0; i < crew.Length; i++) names[i] = RoleLineup.BodyLabel(crew[i]);
                return names;
            }
            if (role == ShiftIds.Investigator && asSwat) return RoleLineup.Bodies(ShiftIds.Swat);
            var bodies = RoleLineup.Bodies(role);
            var labels = new string[bodies.Length];
            for (int i = 0; i < bodies.Length; i++) labels[i] = RoleLineup.BodyLabel(bodies[i]);
            return labels;
        }

        public static string PortraitOf(int role, bool asSwat)
        {
            if (role == ShiftIds.Investigator && asSwat) return "swat-m-1";
            switch (role)
            {
                case ShiftIds.Investigator: return "det-m-1";
                case ShiftIds.BusDriver: return "bus-m-1";
                case ShiftIds.CabDriver: return "cab-m-1";
                case ShiftIds.Ems: return "ems-m-1";
                case ShiftIds.Mechanic: return "mech-m-1";
                case ShiftIds.Crew: return RoleLineup.CrewWear.Length > 0 ? RoleLineup.CrewWear[0] : "";
                default: return "";
            }
        }

        public static string[] SlugsOf(int role, bool asSwat)
        {
            if (role == ShiftIds.Crew) return RoleLineup.Bodies(ShiftIds.Crew);
            if (role == ShiftIds.Investigator && asSwat) return RoleLineup.Bodies(ShiftIds.Swat);
            return RoleLineup.Bodies(role);
        }

        static int Rank(int[] ranks, int role)
        {
            if (ranks == null || role < 0 || role >= ranks.Length || ranks[role] < 1) return 1;
            return ranks[role];
        }

        public static int AccentFor(int role, bool asSwat) => AccentOf(role, asSwat);

        static int AccentOf(int role, bool asSwat)
        {
            if (role == ShiftIds.Investigator && asSwat) return 0x3d5a80;
            switch (role)
            {
                case ShiftIds.Crew: return 0xe07a2f;
                case ShiftIds.Investigator: return 0x4c6cb3;
                case ShiftIds.BusDriver: return 0xd4a017;
                case ShiftIds.CabDriver: return 0xc9842a;
                case ShiftIds.Ems: return 0x2a9d8f;
                case ShiftIds.Mechanic: return 0x6a8f4e;
                default: return 0x888888;
            }
        }
    }
}
