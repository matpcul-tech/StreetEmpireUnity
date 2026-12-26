// Job purse, the three daily goals, the phone's role list, and which NPC shifts stay on the street.
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.EditorTools;
using StreetEmpire.Multiplayer;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class CityJobTests
    {
        [Test]
        public void JobPayoutPaysTheShiftPurseAndRanksUp()
        {
            var profile = PlayerProfile.Create(7);
            var arrest = JobPay.For(JobVerb.Arrest, 1);
            Assert.AreEqual(JobPay.ArrestCash, arrest.Cash);
            Assert.AreEqual(JobPay.ArrestXp, arrest.Xp);
            for (int i = 0; i < 4; i++)
                JobWallet.Grant(profile, CityRole.Investigator, arrest, 2026, 12, 14);
            var slot = profile.Find(CityRole.Investigator);
            Assert.AreEqual(160, slot.Cash);
            Assert.AreEqual(100, slot.Xp);
            Assert.AreEqual(2, slot.Rank);
            Assert.AreEqual(0, profile.Find(CityRole.Crew).Cash);

            var tip = JobPay.Cab(3, 0, true, true);
            Assert.AreEqual(JobPay.CabBase + 3 * JobPay.CabPerTenMeters + JobPay.CabTipCash, tip.Cash);
            Assert.AreEqual(JobVerb.CabTip, tip.Also);
            Assert.AreEqual(JobVerb.CabLong, tip.Third);
            var rough = JobPay.Cab(3, 1, true, false);
            Assert.AreEqual(JobPay.CabBase + 6, rough.Cash);
            Assert.AreEqual(0, rough.Also);

            var fare = new BusRoute();
            var wait = fare.Tick(0.1f, true, 2, true);
            Assert.AreEqual(0, wait.Verb);
            Assert.IsTrue(fare.Waiting);
            var paid = fare.Tick(BusRoute.WaitSeconds, true, 0, false);
            Assert.AreEqual(JobVerb.BusFare, paid.Verb);
            Assert.AreEqual(3, paid.Meter);
            Assert.AreEqual(JobPay.FareCash * 3 + JobPay.FullBusCash, paid.Cash);
            var again = JobPay.FromRequest(paid.Verb, paid.Meter, paid.Flags);
            Assert.AreEqual(paid.Cash, again.Cash);
            Assert.AreEqual(paid.Xp, again.Xp);
        }

        [Test]
        public void ServerRejectsTheWrongShiftAndPaysARealOneOnce()
        {
            var room = new MultiplayerSession(new RoomConfig("jobs", "Jobs", 8, RoomConfig.DefaultPort, 30, 0.05f, false));
            Assert.AreEqual(JoinResult.Joined, room.Join(1, CityRole.Investigator, null));
            Assert.AreEqual(JoinResult.Joined, room.Join(2, CityRole.Crew, "red"));
            Assert.AreEqual(RejectReason.Unauthorized, room.World.TryApply(WorldRequest.Job(1, JobVerb.BusFare, 1, 1, 0)));
            Assert.AreEqual(ServerWorldState.StartingCash, SeatCash(room, 1));

            Assert.AreEqual(RejectReason.None, room.World.TryApply(WorldRequest.SetHeat(2, 2)));
            Assert.AreEqual(RejectReason.None, room.World.TryApply(WorldRequest.Job(1, JobVerb.Arrest, 2, 0, 0, 2)));
            Assert.AreEqual(ServerWorldState.StartingCash + JobPay.ArrestCash, SeatCash(room, 1));
            Assert.AreEqual(JobPay.ArrestXp, room.World.TryGet(1, out var cop) ? cop.Profile.Find(CityRole.Investigator).Xp : -1);
            Assert.AreEqual(0, room.World.TryGet(2, out var crew) ? crew.Heat : -1);
            Assert.IsTrue(crew.Alive);
            Assert.AreEqual(RejectReason.OutOfBounds, room.World.TryApply(WorldRequest.Job(1, JobVerb.Arrest, 2, 0, 0, 2)));

            Assert.AreEqual(RejectReason.None, room.World.TryApply(WorldRequest.SetHeat(1, 3)));
            Assert.AreEqual(RoleSwitchResult.Switched, room.SwitchRole(1, 1, CityRole.Swat, null));
            Assert.AreEqual(RejectReason.None, room.World.TryApply(WorldRequest.Job(1, JobVerb.Raid, 3, 0, 0)));
            Assert.IsTrue(room.World.TryGet(1, out var swat));
            Assert.AreEqual(JobPay.RaidXp, swat.Profile.Find(CityRole.Swat).Xp);
            Assert.AreEqual(JobPay.RaidCash, swat.Cash);
        }

        [Test]
        public void DailyShiftPicksThreeGoalsFromTheDateAndTracksThem()
        {
            var first = DailyGoals.Pick(ShiftIds.BusDriver, 2026, 12, 14);
            var same = DailyGoals.Pick(ShiftIds.BusDriver, 2026, 12, 14);
            var next = DailyGoals.Pick(ShiftIds.BusDriver, 2026, 12, 15);
            var other = DailyGoals.Pick(ShiftIds.CabDriver, 2026, 12, 14);
            Assert.AreEqual(3, first.Length);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(first[i].Key, same[i].Key);
                Assert.Greater(first[i].Need, 0);
                Assert.IsFalse(string.IsNullOrEmpty(first[i].Label));
            }
            bool sameOrder = first[0].Key == next[0].Key && first[1].Key == next[1].Key && first[2].Key == next[2].Key;
            bool sameRole = first[0].Key == other[0].Key && first[1].Key == other[1].Key && first[2].Key == other[2].Key;
            Assert.IsFalse(sameOrder && sameRole);

            var profile = PlayerProfile.Create(3);
            JobWallet.Grant(profile, CityRole.BusDriver, JobPay.FromRequest(JobVerb.BusFare, 1, 0), 2026, 12, 14);
            var day = profile.Daily;
            Assert.AreEqual("2026-12-14", day.Day);
            Assert.AreEqual((int)CityRole.BusDriver, day.Role);
            int progressed = (day.C0 > 0 ? 1 : 0) + (day.C1 > 0 ? 1 : 0) + (day.C2 > 0 ? 1 : 0);
            Assert.AreEqual(2, progressed, "a delivered fare also counts the stop");
            string text = JobWallet.Format(profile, CityRole.BusDriver);
            StringAssert.Contains("DAILY SHIFT", text);
            StringAssert.Contains("Rank", text);

            JobWallet.Grant(profile, CityRole.BusDriver, JobPay.For(JobVerb.BusStop, 1), 2026, 12, 15);
            Assert.AreEqual("2026-12-15", profile.Daily.Day);
            Assert.AreEqual(0, profile.Daily.C0 + profile.Daily.C1 + profile.Daily.C2 - 1);
        }

        [Test]
        public void OldProfileJsonStillLoadsAndGrowsTheNewShifts()
        {
            const string old = "{\"PlayerKey\":\"7\",\"Roles\":[{\"Role\":0,\"Rank\":2,\"Xp\":100,\"Cash\":10}]}";
            var profile = PlayerProfile.FromJson(old);
            Assert.AreEqual("7", profile.PlayerKey);
            Assert.AreEqual(100, profile.Find(CityRole.Crew).Xp);
            Assert.AreEqual(10, profile.Find(CityRole.Crew).Cash);
            Assert.IsTrue(profile.Daily == null || string.IsNullOrEmpty(profile.Daily.Day), "an old save has no day yet");
            Assert.AreEqual(0, profile.Find(CityRole.CabDriver).Cash);
            Assert.AreEqual(0, profile.Find(CityRole.Ems).Xp);
            Assert.AreEqual(1, profile.Find(CityRole.Medic).Rank);
            JobWallet.Ensure(profile, (int)CityRole.Ems, 2026, 12, 14);
            Assert.AreEqual(3, CountGoals(profile.Daily));
            var copy = PlayerProfile.FromJson(profile.ToJson());
            Assert.AreEqual(profile.Daily.K0, copy.Daily.K0);
            Assert.AreEqual(10, copy.Find(CityRole.Crew).Cash);
        }

        [Test]
        public void RolePickListsTheNewShiftsAndTheirBodies()
        {
            Assert.AreEqual(RoleLineup.Offered.Length, LaunchRoles.Offered.Length);
            for (int i = 0; i < RoleLineup.Offered.Length; i++)
                Assert.AreEqual(RoleLineup.Offered[i], (int)LaunchRoles.Offered[i]);
            CollectionAssert.AreEqual(new[] { "swat-m-1", "swat-m-2", "swat-f-1" }, RoleLineup.Bodies(ShiftIds.Swat));
            CollectionAssert.Contains(RoleLineup.Bodies(ShiftIds.Investigator), "det-m-1");
            CollectionAssert.Contains(RoleLineup.Bodies(ShiftIds.Investigator), "det-f-1");
            CollectionAssert.Contains(RoleLineup.Bodies(ShiftIds.Investigator), "cop-rp-m-1");
            CollectionAssert.Contains(RoleLineup.Bodies(ShiftIds.Investigator), "cop-rp-f-1");
            CollectionAssert.AreEqual(new[] { "bus-m-1", "bus-f-1" }, RoleLineup.Bodies(ShiftIds.BusDriver));
            CollectionAssert.AreEqual(new[] { "cab-m-1", "cab-f-1" }, RoleLineup.Bodies(ShiftIds.CabDriver));
            CollectionAssert.AreEqual(new[] { "ems-m-1", "ems-f-1" }, RoleLineup.Bodies(ShiftIds.Ems));
            CollectionAssert.AreEqual(new[] { "mech-m-1" }, RoleLineup.Bodies(ShiftIds.Mechanic));
            CollectionAssert.AreEqual(RoleLineup.CrewWear, RoleLineup.Bodies(ShiftIds.Crew));
            Assert.AreEqual("CAB DRIVER", LaunchRoles.Label(CityRole.CabDriver, 0, false));
            Assert.AreEqual("EMS", LaunchRoles.Label(CityRole.Ems, 0, false));
            Assert.AreEqual("MECHANIC", LaunchRoles.Label(CityRole.Mechanic, 0, false));
            Assert.IsFalse(LaunchRoles.IsOffered(CityRole.Swat));
            Assert.IsFalse(RoleRules.IsPlayable(CityRole.Medic));
            Assert.IsTrue(RoleRules.IsPlayable(CityRole.Ems));
            Assert.IsTrue(RoleRules.IsPlayable(CityRole.CabDriver));
        }

        [Test]
        public void NpcFallbackKeepsAWorkerWhenTheRoleIsTaken()
        {
            var empty = new int[ShiftIds.Count];
            var open = NpcRoster.Staff(empty);
            Assert.AreEqual(2, open[ShiftIds.BusDriver]);
            Assert.AreEqual(2, open[ShiftIds.CabDriver]);
            Assert.AreEqual(2, open[ShiftIds.Investigator]);
            Assert.AreEqual(1, open[ShiftIds.Swat]);
            Assert.AreEqual(1, open[ShiftIds.Ems]);
            Assert.AreEqual(1, open[ShiftIds.Mechanic]);
            Assert.AreEqual(0, open[ShiftIds.Crew]);
            Assert.GreaterOrEqual(NpcRoster.JobWorkers(open), 6);

            var taken = (int[])empty.Clone();
            taken[ShiftIds.BusDriver] = 1;
            taken[ShiftIds.CabDriver] = 2;
            taken[ShiftIds.Investigator] = 1;
            taken[ShiftIds.Ems] = 1;
            var scaled = NpcRoster.Staff(taken);
            Assert.AreEqual(1, scaled[ShiftIds.BusDriver]);
            Assert.AreEqual(1, scaled[ShiftIds.CabDriver]);
            Assert.AreEqual(1, scaled[ShiftIds.Investigator]);
            Assert.AreEqual(1, scaled[ShiftIds.Ems]);
            Assert.AreEqual(1, scaled[ShiftIds.Mechanic]);
            Assert.Greater(NpcRoster.JobWorkers(scaled), 0);
            Assert.AreEqual(NpcRoster.Vendor, 1);
            var ranks = new int[8];
            ranks[ShiftIds.Crew] = 2;
            ranks[ShiftIds.Investigator] = 4;
            ranks[ShiftIds.Swat] = 4;
            var cards = RoleMenu.Build(false, ranks);
            Assert.AreEqual(RoleLineup.Offered.Length, cards.Length);
            for (int i = 0; i < cards.Length; i++)
            {
                Assert.IsFalse(string.IsNullOrEmpty(cards[i].Name));
                Assert.IsFalse(string.IsNullOrEmpty(cards[i].Blurb));
                Assert.IsFalse(string.IsNullOrEmpty(cards[i].Pay));
                StringAssert.StartsWith("Rank ", cards[i].RankLine);
                Assert.Greater(cards[i].Choices.Length, 0, cards[i].Name);
            }
            Assert.AreEqual("Rank 2", cards[0].RankLine);
            Assert.AreEqual("Investigator", cards[1].Name);
            Assert.AreEqual("det-m-1", cards[1].Portrait);
            Assert.AreEqual(RoleLineup.CrewWear[0], cards[0].Portrait);
            CollectionAssert.Contains(RoleMenu.SlugsOf(ShiftIds.Investigator, false), "det-m-1");
            var hot = RoleMenu.Build(true, ranks);
            Assert.AreEqual("SWAT", hot[1].Name);
            Assert.AreEqual("swat-m-1", hot[1].Portrait);
            CollectionAssert.AreEqual(RoleLineup.Bodies(ShiftIds.Swat), RoleMenu.SlugsOf(ShiftIds.Investigator, true));
            Assert.AreEqual("Rank 4", hot[1].RankLine);

            var worn = PlayerProfile.Create(9);
            worn.BodySlug = "det-m-1";
            worn.LastRole = (int)CityRole.Investigator;
            var wornCopy = PlayerProfile.FromJson(worn.ToJson());
            Assert.AreEqual("det-m-1", wornCopy.BodySlug);
            Assert.AreEqual((int)CityRole.Investigator, wornCopy.LastRole);
            LookChoice.Set("det-m-1");
            Assert.AreEqual("det-m-1", LookChoice.AfterRespawn());
            LookChoice.Clear();
            Assert.AreEqual(17, RoleLineup.All.Length);
            Assert.AreEqual("det-m-1", RoleLineup.FromCode(RoleLineup.Code("det-m-1")));
            for (int i = 0; i < RoleLineup.All.Length; i++)
            {
                Assert.IsTrue(GameBuilder.TryLook(RoleLineup.All[i], out var look), RoleLineup.All[i]);
                Assert.AreEqual(RoleLineup.All[i], look.prefix);
            }
            Assert.AreEqual(NpcRoster.Office, 1);
            Assert.AreEqual(NpcRoster.Elder, 1);

            var stall = new StallJob();
            var none = stall.Tick(1f, false);
            Assert.AreEqual(0, none.Verb);
            var sale = stall.Tick(StallJob.SaleEvery, true);
            Assert.AreEqual(JobVerb.Sale, sale.Verb);
            Assert.AreEqual(JobPay.SaleCash, sale.Cash);
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.Sale));
        }

        static int SeatCash(MultiplayerSession room, ulong id)
        {
            Assert.IsTrue(room.World.TryGet(id, out var seat));
            return seat.Cash;
        }

        static int CountGoals(DailyShiftSave save)
        {
            if (save == null) return 0;
            int n = 0;
            if (!string.IsNullOrEmpty(save.K0)) n++;
            if (!string.IsNullOrEmpty(save.K1)) n++;
            if (!string.IsNullOrEmpty(save.K2)) n++;
            return n;
        }
    }
}
