// Room size, crew balance, city roles, and server checks. No network and no Unity Gaming Services sign-in.
using System;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Multiplayer;

namespace StreetEmpire.Tests
{
    public class MultiplayerRulesTests
    {
        static RoomConfig Config(int players = 8) => new RoomConfig("room-a", "Test Room", players, RoomConfig.DefaultPort, 30, 0.05f, false);

        static MultiplayerSession Open(int players = 8) => new MultiplayerSession(Config(players));

        [Test]
        public void RoomDefaultsAndClampsToEightThroughSixteen()
        {
            var fresh = RoomConfig.FromArgs(Array.Empty<string>(), _ => null);
            Assert.AreEqual(8, fresh.MaxPlayers);
            Assert.AreEqual(7777, fresh.Port);
            Assert.AreEqual("local-room", fresh.RoomId);
            Assert.AreEqual("Street Room", fresh.RoomName);
            Assert.AreEqual(30, fresh.TickRate);
            Assert.AreEqual(0.05f, fresh.SyncSeconds);
            Assert.IsFalse(fresh.WebSockets);
            Assert.AreEqual(2, RoomConfig.MinPlayers);
            Assert.AreEqual(50, RoomConfig.MaxCapacity);

            Assert.AreEqual(8, RoomConfig.ClampMaxPlayers(1));
            Assert.AreEqual(8, RoomConfig.ClampMaxPlayers(2));
            Assert.AreEqual(8, RoomConfig.ClampMaxPlayers(7));
            Assert.AreEqual(12, RoomConfig.ClampMaxPlayers(12));
            Assert.AreEqual(16, RoomConfig.ClampMaxPlayers(16));
            Assert.AreEqual(40, RoomConfig.ClampMaxPlayers(40));
            Assert.AreEqual(50, RoomConfig.ClampMaxPlayers(400));
        }

        [Test]
        public void CliOverridesEnvAndBadValuesAreIgnored()
        {
            var env = RoomConfig.FromArgs(Array.Empty<string>(), key => key == "PORT" ? "7778" : key == "MAX_PLAYERS" ? "16" : null);
            Assert.AreEqual(7778, env.Port);
            Assert.AreEqual(16, env.MaxPlayers);

            var cli = RoomConfig.FromArgs(new[] { "-port", "27015", "-max-players", "12", "-room-id", "east-1", "-room-name", "East Side", "-websocket" },
                key => key == "PORT" ? "7778" : key == "MAX_PLAYERS" ? "10" : null);
            Assert.AreEqual(27015, cli.Port);
            Assert.AreEqual(12, cli.MaxPlayers);
            Assert.AreEqual("east-1", cli.RoomId);
            Assert.AreEqual("East Side", cli.RoomName);
            Assert.IsTrue(cli.WebSockets);

            var junk = RoomConfig.FromArgs(new[] { "-port", "nope", "-max-players", "3" }, key => key == "PORT" ? "7778" : null);
            Assert.AreEqual(7778, junk.Port, "an unparseable flag leaves the env value");
            Assert.AreEqual(8, junk.MaxPlayers, "3 is below the on-demand floor");

            var lowPort = RoomConfig.FromArgs(new[] { "-port", "0" }, _ => null);
            Assert.AreEqual(7777, lowPort.Port);
        }

        [Test]
        public void TickAndSyncClamp()
        {
            var slow = RoomConfig.FromArgs(new[] { "-tick", "1", "-sync", "9" }, _ => null);
            Assert.AreEqual(RoomConfig.MinTickRate, slow.TickRate);
            Assert.AreEqual(RoomConfig.MaxSyncSeconds, slow.SyncSeconds);
            var fast = RoomConfig.FromArgs(new[] { "-tick", "90", "-sync", "0" }, _ => null);
            Assert.AreEqual(RoomConfig.MaxTickRate, fast.TickRate);
            Assert.AreEqual(RoomConfig.MinSyncSeconds, fast.SyncSeconds);
        }

        [Test]
        public void WebGlUsesSocketsAndANativeRoomDoesNotUnlessAsked()
        {
            Assert.IsTrue(TransportSetup.ShouldUseWebSockets(true, false));
            Assert.IsTrue(TransportSetup.ShouldUseWebSockets(false, true));
            Assert.IsFalse(TransportSetup.ShouldUseWebSockets(false, false));
        }

        [Test]
        public void ServerArgIsExact()
        {
            Assert.IsTrue(ServerLaunch.HasServerArg(new[] { "game", "-server" }));
            Assert.IsFalse(ServerLaunch.HasServerArg(new[] { "-servermode", "--server" }));
            var was = ServerLaunch.ForceDedicated;
            try
            {
                ServerLaunch.ForceDedicated = false;
                if (ServerLaunch.HasServerArg(Environment.GetCommandLineArgs()))
                    Assert.IsTrue(ServerLaunch.IsDedicated);
                else
                {
                    Assert.IsFalse(ServerLaunch.IsDedicated);
                    ServerLaunch.ForceDedicated = true;
                    Assert.IsTrue(ServerLaunch.IsDedicated);
                }
            }
            finally { ServerLaunch.ForceDedicated = was; }
        }

        [Test]
        public void AutoBalanceSpreadsCrewsAndOtherRolesDoNotTakeACrew()
        {
            var room = Open();
            Assert.AreEqual(CrewId.Red, CrewOf(room, Join(room, 1, CityRole.Crew, null)));
            Assert.AreEqual(CrewId.Blue, CrewOf(room, Join(room, 2, CityRole.Crew, null)));
            Assert.AreEqual(CrewId.Orange, CrewOf(room, Join(room, 3, CityRole.Crew, null)));
            Assert.AreEqual(CrewId.Gold, CrewOf(room, Join(room, 4, CityRole.Crew, null)));
            Assert.AreEqual(JoinResult.Joined, room.Join(5, CityRole.BusDriver, null));
            Assert.AreEqual(CrewId.None, CrewOf(room, 5));
            Assert.AreEqual(1, room.Roster.CountOf(CrewId.Red), "a bus shift does not take a crew seat");
            Assert.AreEqual(CrewId.Red, CrewOf(room, Join(room, 6, CityRole.Crew, null)));
            Assert.AreEqual(CrewId.Orange, CrewOf(room, Join(room, 7, CityRole.Crew, "orange")));
        }

        [Test]
        public void CapacityCountsEveryRoleAndLeaveFreesTheSeat()
        {
            var room = Open();
            for (ulong i = 1; i <= 8; i++)
                Assert.AreEqual(JoinResult.Joined, room.Join(i, i % 2 == 0 ? CityRole.Mechanic : CityRole.Crew, null));
            Assert.AreEqual(JoinResult.Full, room.Join(9, CityRole.Investigator, null));
            Assert.AreEqual(8, room.Roster.Count);
            Assert.IsTrue(room.IsReady);
            Assert.IsTrue(room.Disconnect(2));
            Assert.IsFalse(room.Disconnect(2));
            Assert.AreEqual(JoinResult.Joined, room.Join(9, CityRole.Investigator, null));
            Assert.AreEqual(CrewId.None, CrewOf(room, 9));
        }

        [Test]
        public void UnknownCrewAndMedicDoNotTakeASeat()
        {
            var room = Open();
            Assert.AreEqual(JoinResult.UnknownCrew, room.Join(1, CityRole.Crew, "police"));
            Assert.AreEqual(JoinResult.NotPlayable, room.Join(1, CityRole.Medic, null));
            Assert.AreEqual(0, room.Roster.Count);
            Assert.IsFalse(room.IsReady);
        }

        [Test]
        public void SwatDeploysOnThreeStarsOrAMajorRaid()
        {
            var room = Open();
            ulong id = 1;
            Assert.AreEqual(JoinResult.Locked, room.Join(id, CityRole.Swat, null));
            Assert.AreEqual(JoinResult.Joined, room.Join(id, CityRole.Crew, "reds"));
            Assert.AreEqual(RoleSwitchResult.Locked, room.SwitchRole(id, id, CityRole.Swat, null));
            Assert.AreEqual(CityRole.Crew, Seat(room, id).Role);

            Assert.AreEqual(RejectReason.None, room.World.TryApply(WorldRequest.SetHeat(id, 2)));
            Assert.AreEqual(RoleSwitchResult.Locked, room.SwitchRole(id, id, CityRole.Swat, null));
            Assert.AreEqual(RejectReason.None, room.World.TryApply(WorldRequest.SetHeat(id, 3)));
            Assert.AreEqual(RoleSwitchResult.Switched, room.SwitchRole(id, id, CityRole.Swat, null));
            Assert.AreEqual(CityRole.Swat, Seat(room, id).Role);
            Assert.AreEqual(CrewId.None, Seat(room, id).Crew);
            Assert.AreEqual(0, room.Roster.CountOf(CrewId.Red));

            Assert.AreEqual(RoleSwitchResult.Switched, room.SwitchRole(id, id, CityRole.Mechanic, null));
            Assert.AreEqual(RejectReason.None, room.World.TryApply(WorldRequest.SetHeat(id, 1)));
            Assert.AreEqual(RoleSwitchResult.Locked, room.SwitchRole(id, id, CityRole.Swat, null));
            room.SetMajorRaid(true);
            Assert.AreEqual(RoleSwitchResult.Switched, room.SwitchRole(id, id, CityRole.Swat, null));
        }

        [Test]
        public void RoleCashAndXpSurviveAShiftChangeAndARejoin()
        {
            var room = Open();
            const ulong id = 4;
            Assert.AreEqual(JoinResult.Joined, room.Join(id, CityRole.Crew, "golds"));
            Assert.AreEqual(ServerWorldState.StartingCash, Seat(room, id).Cash);
            Assert.AreEqual(RejectReason.None, room.World.TryApply(WorldRequest.AddCash(id, 25)));
            Assert.AreEqual(175, Seat(room, id).Profile.Find(CityRole.Crew).Cash);
            Assert.AreEqual(RejectReason.None, room.GrantXp(id, id, CityRole.BusDriver, 250));
            Assert.AreEqual(3, Seat(room, id).Profile.Find(CityRole.BusDriver).Rank);

            Assert.AreEqual(RoleSwitchResult.Switched, room.SwitchRole(id, id, CityRole.BusDriver, null));
            Assert.AreEqual(0, Seat(room, id).Cash, "a new shift starts from that role's purse");
            Assert.AreEqual(175, Seat(room, id).Profile.Find(CityRole.Crew).Cash);
            Assert.AreEqual(250, Seat(room, id).Profile.Find(CityRole.BusDriver).Xp);

            Assert.AreEqual(RoleSwitchResult.Switched, room.SwitchRole(id, id, CityRole.Crew, "golds"));
            Assert.AreEqual(175, Seat(room, id).Cash);
            Assert.IsTrue(room.Leave(id));
            Assert.AreEqual(RejectReason.Unauthorized, room.GrantXp(id, id, CityRole.Crew, 1));
            Assert.AreEqual(JoinResult.Joined, room.Join(id, CityRole.BusDriver, null));
            Assert.AreEqual(250, Seat(room, id).Profile.Find(CityRole.BusDriver).Xp);
            Assert.AreEqual(0, Seat(room, id).Cash);
            Assert.AreEqual(175, Seat(room, id).Profile.Find(CityRole.Crew).Cash);
        }

        [Test]
        public void RoleXpRejectsNegativeDeadAndUnplayable()
        {
            var room = Open();
            Assert.AreEqual(JoinResult.Joined, room.Join(1, CityRole.Investigator, null));
            Assert.AreEqual(JoinResult.Joined, room.Join(2, CityRole.Crew, "blue"));
            Assert.AreEqual(RejectReason.Negative, room.GrantXp(1, 1, CityRole.Investigator, -5));
            Assert.AreEqual(0, Seat(room, 1).Profile.Find(CityRole.Investigator).Xp);
            Assert.AreEqual(RejectReason.OutOfBounds, room.GrantXp(1, 1, CityRole.Medic, 10));
            Assert.AreEqual(RejectReason.Unauthorized, room.GrantXp(1, 2, CityRole.Crew, 10));
            Assert.AreEqual(RejectReason.None, room.World.TryApply(WorldRequest.Hit(2, 1, 100)));
            Assert.AreEqual(RejectReason.DeadPlayer, room.GrantXp(1, 1, CityRole.Investigator, 10));
            Assert.AreEqual(RoleSwitchResult.DeadPlayer, room.SwitchRole(1, 1, CityRole.Mechanic, null));
            Assert.AreEqual(RoleSwitchResult.Unauthorized, room.SwitchRole(2, 1, CityRole.Mechanic, null));
        }

        [Test]
        public void ProfileJsonKeepsEveryRoleIncludingReservedMedic()
        {
            var profile = PlayerProfile.Create(42);
            profile.Find(CityRole.Mechanic).Xp = 100;
            profile.Find(CityRole.Mechanic).Cash = 80;
            profile.Find(CityRole.Mechanic).Rank = RoleRules.RankFor(100);
            var copy = PlayerProfile.FromJson(profile.ToJson());
            Assert.AreEqual("42", copy.PlayerKey);
            Assert.AreEqual(100, copy.Find(CityRole.Mechanic).Xp);
            Assert.AreEqual(2, copy.Find(CityRole.Mechanic).Rank);
            Assert.AreEqual(80, copy.Find(CityRole.Mechanic).Cash);
            Assert.AreEqual(1, copy.Find(CityRole.Medic).Rank);
            Assert.AreEqual(0, copy.Find(CityRole.Medic).Cash);
            Assert.IsFalse(RoleRules.IsPlayable(CityRole.Medic));
        }

        [Test]
        public void TurfCashHeatAndHitsRejectBadRequests()
        {
            var room = Open();
            ulong a = 1, b = 2;
            room.Join(a, CityRole.Crew, "red");
            room.Join(b, CityRole.Crew, "blue");
            var world = room.World;

            Assert.AreEqual(RejectReason.None, world.TryApply(WorldRequest.Claim(a, 0)));
            Assert.AreEqual(CrewId.Red, world.TurfOwner(0));
            Assert.AreEqual(RejectReason.OutOfBounds, world.TryApply(WorldRequest.Claim(a, -1)));
            Assert.AreEqual(RejectReason.OutOfBounds, world.TryApply(WorldRequest.Claim(a, 9)));
            Assert.AreEqual(CrewId.Red, world.TurfOwner(0));

            Assert.AreEqual(RejectReason.None, world.TryApply(WorldRequest.AddCash(a, 20)));
            Assert.AreEqual(170, Seat(room, a).Cash);
            Assert.AreEqual(RejectReason.Negative, world.TryApply(WorldRequest.AddCash(a, -1)));
            Assert.AreEqual(170, Seat(room, a).Cash);
            Assert.AreEqual(RejectReason.OutOfBounds, world.TryApply(WorldRequest.SpendCash(a, 9999)));
            Assert.AreEqual(RejectReason.None, world.TryApply(WorldRequest.SpendCash(a, 50)));
            Assert.AreEqual(120, Seat(room, a).Cash);

            Assert.AreEqual(RejectReason.Negative, world.TryApply(WorldRequest.SetHeat(a, -1)));
            Assert.AreEqual(RejectReason.OutOfBounds, world.TryApply(WorldRequest.SetHeat(a, 6)));
            Assert.AreEqual(RejectReason.None, world.TryApply(WorldRequest.SetHeat(a, 3)));
            Assert.AreEqual(3, Seat(room, a).Heat);

            Assert.AreEqual(RejectReason.None, world.TryApply(WorldRequest.Hit(a, b, 40)));
            Assert.AreEqual(60, Seat(room, b).Hp);
            Assert.AreEqual(RejectReason.Negative, world.TryApply(WorldRequest.Hit(a, b, -5)));
            Assert.AreEqual(RejectReason.OutOfBounds, world.TryApply(WorldRequest.Hit(a, b, 101)));
            Assert.AreEqual(RejectReason.OutOfBounds, world.TryApply(WorldRequest.Hit(a, 99, 10)));
            Assert.AreEqual(60, Seat(room, b).Hp);
            Assert.AreEqual(RejectReason.None, world.TryApply(WorldRequest.Hit(a, b, 60)));
            Assert.IsFalse(Seat(room, b).Alive);
            Assert.AreEqual(RejectReason.DeadPlayer, world.TryApply(WorldRequest.Hit(a, b, 1)));
            Assert.AreEqual(RejectReason.DeadPlayer, world.TryApply(WorldRequest.Claim(b, 1)));
            Assert.AreEqual(RejectReason.DeadPlayer, world.TryApply(WorldRequest.Hit(b, a, 1)));

            var spoof = new WorldRequest(a, b, WorldAction.AddCash, 0, 10, 0);
            Assert.AreEqual(RejectReason.Unauthorized, world.TryApply(spoof));
            Assert.AreEqual(RejectReason.Unauthorized, world.TryApply(WorldRequest.AddCash(50, 1)));
        }

        [Test]
        public void OnlyACrewShiftCanTakeTurf()
        {
            var room = Open();
            room.Join(1, CityRole.BusDriver, null);
            Assert.AreEqual(RejectReason.Unauthorized, room.World.TryApply(WorldRequest.Claim(1, 0)));
            Assert.AreEqual(CrewId.None, room.World.TurfOwner(0));
            Assert.AreEqual(RoleSwitchResult.Switched, room.SwitchRole(1, 1, CityRole.Crew, "orange"));
            Assert.AreEqual(RejectReason.None, room.World.TryApply(WorldRequest.Claim(1, 0)));
            Assert.AreEqual(CrewId.Orange, room.World.TurfOwner(0));
        }

        static ulong Join(MultiplayerSession room, ulong id, CityRole role, string crew)
        {
            Assert.AreEqual(JoinResult.Joined, room.Join(id, role, crew));
            return id;
        }

        static CrewId CrewOf(MultiplayerSession room, ulong id) => Seat(room, id).Crew;

        static PlayerSeat Seat(MultiplayerSession room, ulong id)
        {
            Assert.IsTrue(room.World.TryGet(id, out var seat));
            return seat;
        }
    }
}
