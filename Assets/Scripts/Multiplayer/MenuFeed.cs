// Fills the menu purse from the local profile. Cloud Save replaces that profile after a room join.
// A missing file stays blank. This does not invent a rank, an XP total, or a cash figure.
using StreetEmpire.Boot;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    public static class MenuFeed
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            TitleScreen.ReadPurse = () => From(JobBridge.Peek());
            TitleScreen.ReadRanks = Ranks;
            TitleScreen.ShiftSpawn = SpawnLocal;
            TitleScreen.SpawnSlug = SpawnFace;
            TitleScreen.RestoreLook = RestoreSavedLook;
        }

        public static void RestoreSavedLook()
        {
            var saved = JobBridge.Peek();
            LookChoice.Set(saved != null ? saved.BodySlug ?? "" : "");
        }

        public static MenuPurse From(PlayerProfile profile)
        {
            var purse = new MenuPurse();
            if (profile == null || profile.Roles == null) return purse;
            int role = profile.LastRole;
            if (role < 0 || role >= ShiftIds.Count) role = ShiftIds.Crew;
            RoleProgress slot = null;
            for (int i = 0; i < profile.Roles.Length; i++)
            {
                var row = profile.Roles[i];
                if (row != null && (int)row.Role == role) slot = row;
            }
            if (slot == null) return purse;
            purse.Known = true;
            purse.Slug = profile.BodySlug ?? "";
            purse.Accent = RoleMenu.AccentFor(role, role == (int)CityRole.Swat);
            purse.Role = role == (int)CityRole.Swat ? "SWAT" : RoleMenu.NameOf(role, false);
            purse.Rank = slot.Rank < 1 ? RoleRules.RankFor(slot.Xp) : slot.Rank;
            purse.Xp = slot.Xp < 0 ? 0 : slot.Xp;
            purse.Cash = slot.Cash < 0 ? 0 : slot.Cash;
            purse.Goal0 = "";
            purse.Goal1 = "";
            purse.Goal2 = "";
            var day = profile.Daily;
            if (day != null && day.Role == role && !string.IsNullOrEmpty(day.L0))
            {
                purse.Goal0 = MenuShell.GoalText(day.L0, day.C0, day.N0);
                purse.Goal1 = MenuShell.GoalText(day.L1, day.C1, day.N1);
                purse.Goal2 = MenuShell.GoalText(day.L2, day.C2, day.N2);
            }
            return purse;
        }

        public static int[] Ranks()
        {
            var ranks = new int[ShiftIds.Count];
            var profile = JobBridge.Peek();
            if (profile == null || profile.Roles == null) return ranks;
            for (int i = 0; i < profile.Roles.Length; i++)
            {
                var slot = profile.Roles[i];
                if (slot == null) continue;
                int id = (int)slot.Role;
                if (id < 0 || id >= ranks.Length) continue;
                ranks[id] = slot.Rank < 1 ? RoleRules.RankFor(slot.Xp) : slot.Rank;
            }
            return ranks;
        }

        public static bool SpawnLocal(int index, int look)
        {
            if (index < 0 || index >= LaunchRoles.Offered.Length) return false;
            var role = LaunchRoles.Offered[index];
            var profile = JobBridge.Peek() ?? PlayerProfile.Create(0);
            var crew = CrewId.None;
            int body = 0;
            if (role == CityRole.Crew)
            {
                var looks = RoleLineup.Bodies((int)role);
                if (looks.Length > 0)
                {
                    body = look < 0 ? 0 : look % looks.Length;
                    profile.BodySlug = looks[body];
                    crew = CrewOf(looks[body]);
                }
            }
            else
            {
                var looks = RoleLineup.Bodies((int)role);
                if (looks.Length > 0)
                {
                    body = look < 0 ? 0 : look % looks.Length;
                    profile.BodySlug = looks[body];
                }
            }
            profile.LastRole = (int)role;
            var slot = profile.Find(role);
            if (slot.Xp == 0 && slot.Cash == 0) slot.Cash = ServerWorldState.StartingCash;
            OnlineFlow.Normalize(profile);
            JobBridge.Remember(profile);
            PlayerCrew.Set(CrewIds.ToId(crew));
            OnlineArrival.Set(role.ToString(), CrewIds.ToId(crew), LaunchRoles.BeamLabel(role, crew), slot.Cash, LaunchRoles.Offset(role), body, profile.ToJson());
            TitleScreen.Loader(TitleScreen.GameScene);
            return true;
        }

        public static bool SpawnFace(string slug)
        {
            if (!CastBoard.TryGet(slug, out var slot) || !slot.Playable || slot.Role < 0) return false;
            var role = (CityRole)slot.Role;
            var profile = JobBridge.Peek() ?? PlayerProfile.Create(0);
            var crew = CrewId.None;
            int body = 0;
            if (role == CityRole.Crew)
            {
                profile.BodySlug = slot.Slug;
                crew = CrewOf(slot.Slug);
                var looks = RoleLineup.Bodies(ShiftIds.Crew);
                for (int i = 0; i < looks.Length; i++)
                    if (looks[i] == slot.Slug) body = i;
            }
            else
            {
                profile.BodySlug = slot.Slug;
                var looks = RoleLineup.Bodies(slot.Role);
                for (int i = 0; i < looks.Length; i++)
                    if (looks[i] == slot.Slug) body = i;
            }
            profile.LastRole = (int)role;
            var prog = profile.Find(role);
            if (prog.Xp == 0 && prog.Cash == 0) prog.Cash = ServerWorldState.StartingCash;
            OnlineFlow.Normalize(profile);
            JobBridge.Remember(profile);
            PlayerCrew.Set(CrewIds.ToId(crew));
            OnlineArrival.Set(role.ToString(), CrewIds.ToId(crew), LaunchRoles.BeamLabel(role, crew), prog.Cash, LaunchRoles.Offset(role), body, profile.ToJson());
            TitleScreen.Loader(TitleScreen.GameScene);
            return true;
        }

        static CrewId CrewOf(string slug)
        {
            if (string.IsNullOrEmpty(slug)) return CrewId.None;
            if (slug.StartsWith("reds")) return CrewId.Red;
            if (slug.StartsWith("blue")) return CrewId.Blue;
            if (slug.StartsWith("orange")) return CrewId.Orange;
            if (slug.StartsWith("gold")) return CrewId.Gold;
            return CrewId.None;
        }
    }
}
