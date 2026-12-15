// Menu shell: safe-area layout, real purse text, and the room list empty state.
using NUnit.Framework;
using StreetEmpire.Multiplayer;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class MenuShellTests
    {
        [Test]
        public void TallAndWideLayoutsKeepThePlayButtonInsideTheSafeArea()
        {
            var tall = MenuShell.Layout(48f, 120f, 1344f, 2880f, MenuShell.TabHome);
            Assert.IsTrue(tall.Tall);
            Assert.IsTrue(tall.Safe.Holds(tall.Play));
            Assert.IsTrue(tall.Safe.Holds(tall.Alt));
            Assert.IsTrue(tall.Safe.Holds(tall.Watch));
            Assert.IsTrue(tall.Safe.Holds(tall.Nav));
            Assert.IsTrue(tall.Safe.Holds(tall.Player));
            Assert.IsTrue(tall.Safe.Holds(tall.Goals));
            Assert.Greater(tall.Play.H, 80f);
            Assert.Less(tall.Goals.Bottom, tall.Watch.Y);
            Assert.Less(tall.Play.Bottom, tall.Nav.Y);

            var wide = MenuShell.Layout(80f, 48f, 2960f, 1344f, MenuShell.TabHome);
            Assert.IsFalse(wide.Tall);
            Assert.IsTrue(wide.Safe.Holds(wide.Play));
            Assert.IsTrue(wide.Safe.Holds(wide.Nav));
            Assert.IsTrue(wide.Safe.Holds(wide.Player));
            Assert.IsTrue(wide.Safe.Holds(wide.Goals));
            Assert.Less(wide.Play.Bottom, wide.Nav.Y);
        }

        [Test]
        public void PortalButtonsSitUnderTheRoomList()
        {
            var tall = MenuShell.Layout(48f, 120f, 1344f, 2880f, MenuShell.TabOnline);
            Assert.IsTrue(tall.Safe.Holds(tall.List));
            Assert.IsTrue(tall.Safe.Holds(tall.Quick));
            Assert.IsTrue(tall.Safe.Holds(tall.Create));
            Assert.IsTrue(tall.Safe.Holds(tall.Nav));
            Assert.Greater(tall.List.H, 100f);
            Assert.Less(tall.List.Bottom, tall.Quick.Y + 0.5f);
            Assert.Less(tall.Quick.Bottom, tall.Nav.Y);

            var wide = MenuShell.Layout(80f, 48f, 2960f, 1344f, MenuShell.TabOnline);
            Assert.IsTrue(wide.Safe.Holds(wide.Quick));
            Assert.IsTrue(wide.Safe.Holds(wide.Create));
            Assert.IsTrue(wide.Safe.Holds(wide.List));
        }

        [Test]
        public void ABlankPursePrintsNoNumbers()
        {
            var blank = new MenuPurse();
            Assert.AreEqual("", MenuShell.CashText(blank));
            Assert.AreEqual("", MenuShell.RankText(blank));
            Assert.AreEqual("", MenuShell.XpText(blank));
            Assert.AreEqual(MenuShell.NoPurse, MenuShell.RoleText(blank));
            Assert.IsFalse(MenuShell.HasGoals(blank));
            Assert.AreEqual(MenuShell.EmptyRooms, "No rooms yet, create one");
        }

        [Test]
        public void PurseReadsTheSavedSlotAndThatRolesGoals()
        {
            var profile = PlayerProfile.Create(4);
            profile.LastRole = (int)CityRole.Mechanic;
            var slot = profile.Find(CityRole.Mechanic);
            slot.Xp = 250;
            slot.Cash = 80;
            slot.Rank = 3;
            profile.Daily = new DailyShiftSave
            {
                Day = "2026-12-15",
                Role = (int)CityRole.Mechanic,
                L0 = "Repair cars",
                L1 = "Fix a wreck",
                L2 = "One more repair",
                N0 = 2,
                N1 = 1,
                N2 = 1,
                C0 = 1,
                C1 = 0,
                C2 = 1,
            };
            var purse = MenuFeed.From(profile);
            Assert.IsTrue(purse.Known);
            Assert.AreEqual("Mechanic", purse.Role);
            Assert.AreEqual(3, purse.Rank);
            Assert.AreEqual(250, purse.Xp);
            Assert.AreEqual(80, purse.Cash);
            Assert.AreEqual("$80", MenuShell.CashText(purse));
            Assert.AreEqual("Repair cars  1/2", purse.Goal0);
            Assert.AreEqual("Fix a wreck  0/1", purse.Goal1);

            profile.Daily.Role = (int)CityRole.Crew;
            var other = MenuFeed.From(profile);
            Assert.IsTrue(other.Known);
            Assert.AreEqual("", other.Goal0);
            Assert.IsFalse(MenuShell.HasGoals(other));
            Assert.IsFalse(MenuFeed.From(null).Known);
        }

        [Test]
        public void TheCastShowsEveryPortraitAndKeepsTheCrowdOffShift()
        {
            var slots = CastBoard.Build();
            Assert.AreEqual(RoleLineup.All.Length, CastBoard.PortraitCount(slots));
            Assert.AreEqual(16, RoleLineup.All.Length);
            int playable = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                Assert.IsTrue(CastBoard.TryGet(slots[i].Slug, out var again));
                Assert.AreEqual(slots[i].Playable, again.Playable);
                if (slots[i].Playable) playable++;
            }
            Assert.IsTrue(CastBoard.TryGet("swat-m-1", out var swat));
            Assert.AreEqual("Investigator", swat.Group);
            Assert.AreEqual(ShiftIds.Swat, swat.Role);
            Assert.IsTrue(swat.Playable);
            Assert.IsTrue(CastBoard.TryGet("vendor-m-1", out var vendor));
            Assert.AreEqual(CastBoard.CrowdGroup, vendor.Group);
            Assert.IsFalse(vendor.Playable);
            Assert.IsFalse(CastBoard.TryGet("office-f-1", out var office) && office.Playable);
            Assert.IsFalse(CastBoard.TryGet("elder-f-1", out var elder) && elder.Playable);
            Assert.Greater(playable, 10);
        }
    }
}
