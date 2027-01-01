// Every imported face on the shift screen, in group order.
// Crowd faces are on the board and do not start a shift.
namespace StreetEmpire.Sim.Jobs
{
    public struct CastSlot
    {
        public string Slug;
        public string Name;
        public string Group;
        public int Role;
        public bool Playable;
        public int Accent;
    }

    public static class CastBoard
    {
        public const string CrewSlug = "crew";
        public const string Showcase = "det-m-1";
        public const string CrowdGroup = "On the block";
        public const string PickShift = "Pick your shift";

        public static CastSlot[] Build()
        {
            var list = new System.Collections.Generic.List<CastSlot>();
            string[] crew = RoleLineup.CrewWear;
            for (int i = 0; i < crew.Length; i++)
                list.Add(Face(crew[i], RoleLineup.BodyLabel(crew[i]), "Crew", ShiftIds.Crew, CrewAccent(crew[i])));
            list.Add(Face("swat-m-1", "SWAT A", "Investigator", ShiftIds.Swat, 0x3d5a80));
            CastSlot[] rest = new[]
            {
                Face("swat-m-2", "SWAT B", "Investigator", ShiftIds.Swat, 0x3d5a80),
                Face("swat-f-1", "SWAT C", "Investigator", ShiftIds.Swat, 0x3d5a80),
                Face("det-m-1", "Detective A", "Investigator", ShiftIds.Investigator, 0x4c6cb3),
                Face("det-f-1", "Detective B", "Investigator", ShiftIds.Investigator, 0x4c6cb3),
                Face("cop-rp-m-1", "Patrol A", "Investigator", ShiftIds.Investigator, 0x4c6cb3),
                Face("cop-rp-f-1", "Patrol B", "Investigator", ShiftIds.Investigator, 0x4c6cb3),
                Face("bus-m-1", "Bus A", "Bus Driver", ShiftIds.BusDriver, 0xd4a017),
                Face("bus-f-1", "Bus B", "Bus Driver", ShiftIds.BusDriver, 0xd4a017),
                Face("cab-m-1", "Cab A", "Cab Driver", ShiftIds.CabDriver, 0xc9842a),
                Face("cab-f-1", "Cab B", "Cab Driver", ShiftIds.CabDriver, 0xc9842a),
                Face("ems-m-1", "EMS A", "EMS", ShiftIds.Ems, 0x2a9d8f),
                Face("ems-f-1", "EMS B", "EMS", ShiftIds.Ems, 0x2a9d8f),
                Face("mech-m-1", "Mechanic", "Mechanic", ShiftIds.Mechanic, 0x6a8f4e),
                Slot("vendor-m-1", "Vendor", CrowdGroup, -1, false, 0x888888),
                Slot("office-f-1", "Office", CrowdGroup, -1, false, 0x888888),
                Slot("elder-f-1", "Elder", CrowdGroup, -1, false, 0x888888),
            };
            list.AddRange(rest);
            return list.ToArray();
        }

        static int CrewAccent(string slug)
        {
            if (slug.StartsWith("reds")) return 0xc23b3b;
            if (slug.StartsWith("blue")) return 0x3d5a80;
            if (slug.StartsWith("gold")) return 0xd4a017;
            if (slug.StartsWith("green")) return 0x2ea84e;
            if (slug.StartsWith("purple")) return 0x8c44cc;
            if (slug.StartsWith("teal")) return 0x1ea6a6;
            return 0xe07a2f;
        }

        public static bool TryGet(string slug, out CastSlot slot)
        {
            slot = default;
            if (string.IsNullOrEmpty(slug)) return false;
            var all = Build();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Slug != slug) continue;
                slot = all[i];
                return true;
            }
            return false;
        }

        public static int PortraitCount(CastSlot[] slots)
        {
            int n = 0;
            if (slots == null) return 0;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Slug != CrewSlug) n++;
            return n;
        }

        static CastSlot Face(string slug, string name, string group, int role, int accent) =>
            Slot(slug, name, group, role, true, accent);

        static CastSlot Slot(string slug, string name, string group, int role, bool playable, int accent)
        {
            return new CastSlot
            {
                Slug = slug,
                Name = name,
                Group = group,
                Role = role,
                Playable = playable,
                Accent = accent,
            };
        }
    }
}
