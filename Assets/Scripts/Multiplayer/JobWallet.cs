// Writes a finished job into the profile purse and the day's three goals.
using System;
using System.Globalization;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Multiplayer
{
    public static class JobWallet
    {
        public static void Ensure(PlayerProfile profile, int role, int year, int month, int day)
        {
            if (profile == null) return;
            if (profile.Daily == null) profile.Daily = new DailyShiftSave();
            string dayKey = year.ToString("0000", CultureInfo.InvariantCulture)
                + "-" + month.ToString("00", CultureInfo.InvariantCulture)
                + "-" + day.ToString("00", CultureInfo.InvariantCulture);
            var save = profile.Daily;
            if (save.Day == dayKey && save.Role == role && !string.IsNullOrEmpty(save.K0)) return;
            var goals = DailyGoals.Pick(role, year, month, day);
            save.Day = dayKey;
            save.Role = role;
            save.K0 = goals[0].Key; save.L0 = goals[0].Label; save.V0 = goals[0].Verb; save.N0 = goals[0].Need; save.C0 = 0;
            save.K1 = goals[1].Key; save.L1 = goals[1].Label; save.V1 = goals[1].Verb; save.N1 = goals[1].Need; save.C1 = 0;
            save.K2 = goals[2].Key; save.L2 = goals[2].Label; save.V2 = goals[2].Verb; save.N2 = goals[2].Need; save.C2 = 0;
        }

        public static void Grant(PlayerProfile profile, CityRole role, PayLine pay, int year, int month, int day)
        {
            if (profile == null || pay.Verb == 0) return;
            if (pay.Cash < 0 || pay.Xp < 0) return;
            var slot = profile.Find(role);
            if (slot.Cash < 0) slot.Cash = 0;
            if (slot.Xp < 0) slot.Xp = 0;
            if (pay.Cash > int.MaxValue - slot.Cash) pay.Cash = int.MaxValue - slot.Cash;
            if (pay.Xp > int.MaxValue - slot.Xp) pay.Xp = int.MaxValue - slot.Xp;
            slot.Cash += pay.Cash;
            slot.Xp += pay.Xp;
            slot.Rank = RoleRules.RankFor(slot.Xp);
            Ensure(profile, (int)role, year, month, day);
            Note(profile.Daily, pay.Verb);
            if (pay.Also != 0) Note(profile.Daily, pay.Also);
            if (pay.Third != 0) Note(profile.Daily, pay.Third);
        }

        public static void Note(DailyShiftSave save, int verb)
        {
            if (save == null || verb == 0) return;
            if (save.V0 == verb && save.C0 < save.N0) { save.C0++; return; }
            if (save.V1 == verb && save.C1 < save.N1) { save.C1++; return; }
            if (save.V2 == verb && save.C2 < save.N2) { save.C2++; return; }
        }

        public static string Format(PlayerProfile profile, CityRole role)
        {
            if (profile == null) return "";
            var slot = profile.Find(role);
            var save = profile.Daily;
            if (save == null) return "DAILY SHIFT\nRank " + slot.Rank + "   $" + slot.Cash;
            return "DAILY SHIFT\n"
                + Line(save.L0, save.C0, save.N0) + "\n"
                + Line(save.L1, save.C1, save.N1) + "\n"
                + Line(save.L2, save.C2, save.N2) + "\n"
                + "Rank " + slot.Rank + "   $" + slot.Cash;
        }

        static string Line(string label, int count, int need)
        {
            if (string.IsNullOrEmpty(label)) label = "Shift";
            if (need < 1) need = 1;
            if (count < 0) count = 0;
            if (count > need) count = need;
            return label + "  " + count.ToString(CultureInfo.InvariantCulture) + "/" + need.ToString(CultureInfo.InvariantCulture);
        }
    }
}
