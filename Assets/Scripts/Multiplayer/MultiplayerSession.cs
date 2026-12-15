// One room: seats, the shift each player is on, crew only when that shift is Crew, and the authoritative world.
using System;
using System.Collections.Generic;

namespace StreetEmpire.Multiplayer
{
    public sealed class MultiplayerSession
    {
        readonly Dictionary<ulong, PlayerProfile> profiles = new Dictionary<ulong, PlayerProfile>();

        public RoomConfig Config { get; }
        public CrewRoster Roster { get; }
        public ServerWorldState World { get; }
        public bool MajorRaid { get; private set; }

        public bool IsReady => Roster.Count >= RoomConfig.MinPlayers;

        public MultiplayerSession(RoomConfig config, int blockCount = ServerWorldState.DefaultBlocks)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Roster = new CrewRoster(config.MaxPlayers);
            World = new ServerWorldState(blockCount);
        }

        public void SetMajorRaid(bool active) => MajorRaid = active;

        public bool TryProfile(ulong clientId, out PlayerProfile profile) => profiles.TryGetValue(clientId, out profile);

        /// <summary>Takes a room seat. Crew is assigned only for the Crew shift. An empty crew name auto-balances.</summary>
        public JoinResult Join(ulong clientId, CityRole role, string preferredCrew, int bodyCode = 0)
        {
            if (Roster.Contains(clientId)) return JoinResult.AlreadyJoined;
            if (!RoleRules.IsPlayable(role)) return JoinResult.NotPlayable;
            if (role == CityRole.Swat && !RoleRules.CanDeploySwat(0, MajorRaid)) return JoinResult.Locked;
            if (!TryPreferred(role, preferredCrew, out var preferred, out var bad)) return bad;

            var seat = Roster.TryTakeSeat(clientId);
            if (seat != JoinResult.Joined) return seat;

            var crew = CrewId.None;
            if (role == CityRole.Crew && !Roster.Assign(clientId, preferred, out crew))
            {
                Roster.Leave(clientId);
                return JoinResult.UnknownCrew;
            }

            bool first = !profiles.TryGetValue(clientId, out var profile);
            if (first)
            {
                profile = PlayerProfile.Create(clientId);
                profiles.Add(clientId, profile);
                profile.Find(role).Cash = ServerWorldState.StartingCash;
            }
            int cash = profile.Find(role).Cash;
            World.AddPlayer(clientId, role, crew, profile, cash, ServerWorldState.StartingHp, bodyCode);
            return JoinResult.Joined;
        }

        public RoleSwitchResult SwitchRole(ulong caller, ulong subject, CityRole next, string preferredCrew)
        {
            if (!World.TryGet(subject, out var seat)) return RoleSwitchResult.Unauthorized;
            if (caller != subject) return RoleSwitchResult.Unauthorized;
            if (!seat.Alive) return RoleSwitchResult.DeadPlayer;
            if (!RoleRules.IsPlayable(next)) return RoleSwitchResult.NotPlayable;
            if (!TryPreferred(next, preferredCrew, out var preferred, out var badCrew))
                return badCrew == JoinResult.UnknownCrew ? RoleSwitchResult.UnknownCrew : RoleSwitchResult.NotPlayable;

            if (next == seat.Role)
            {
                if (next != CityRole.Crew || preferred == CrewId.None || preferred == seat.Crew) return RoleSwitchResult.SameRole;
            }
            else if (next == CityRole.Swat && !RoleRules.CanDeploySwat(seat.Heat, MajorRaid)) return RoleSwitchResult.Locked;

            var crew = CrewId.None;
            if (next == CityRole.Crew)
            {
                if (!Roster.Assign(subject, preferred, out crew)) return RoleSwitchResult.UnknownCrew;
            }
            else Roster.ClearCrew(subject);

            World.CommitShift(subject, next, crew);
            return RoleSwitchResult.Switched;
        }

        public RejectReason GrantXp(ulong caller, ulong subject, CityRole role, int amount) =>
            World.TryGrantXp(caller, subject, role, amount);

        /// <summary>Frees the seat. The profile stays in memory so a rejoin in this process keeps rank, XP, and cash.
        /// Turf the crew took stays with that crew.</summary>
        public bool Leave(ulong clientId)
        {
            if (!Roster.Leave(clientId)) return false;
            World.RemovePlayer(clientId);
            return true;
        }

        public bool Disconnect(ulong clientId) => Leave(clientId);

        static bool TryPreferred(CityRole role, string preferredCrew, out CrewId preferred, out JoinResult bad)
        {
            preferred = CrewId.None;
            bad = JoinResult.Joined;
            if (role != CityRole.Crew || string.IsNullOrWhiteSpace(preferredCrew)) return true;
            if (!CrewIds.TryParse(preferredCrew, out preferred) || preferred == CrewId.None)
            {
                bad = JoinResult.UnknownCrew;
                return false;
            }
            return true;
        }
    }
}
