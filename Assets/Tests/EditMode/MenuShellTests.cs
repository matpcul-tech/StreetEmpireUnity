// Menu shell: safe-area layout, real purse text, and the room list empty state.
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Multiplayer;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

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
            Assert.IsTrue(tall.Safe.Holds(tall.ItemNew));
            Assert.IsTrue(tall.Safe.Holds(tall.ItemSettings));
            Assert.IsTrue(tall.Safe.Holds(tall.Watch));
            Assert.IsTrue(tall.Safe.Holds(tall.Status));
            Assert.Greater(tall.Play.H, 80f);
            Assert.Less(tall.Play.X, tall.Safe.X + tall.Safe.W * 0.2f);
            Assert.Less(tall.ItemNew.Y, tall.ItemSettings.Y);
            Assert.Less(tall.Play.Bottom, tall.ItemNew.Y);

            var wide = MenuShell.Layout(80f, 48f, 2960f, 1344f, MenuShell.TabHome);
            Assert.IsFalse(wide.Tall);
            Assert.IsTrue(wide.Safe.Holds(wide.Play));
            Assert.IsTrue(wide.Safe.Holds(wide.Watch));
            Assert.IsTrue(wide.Safe.Holds(wide.ItemSettings));
            Assert.Greater(wide.Watch.X, wide.Safe.X + wide.Safe.W * 0.55f);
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
            Assert.AreEqual("", MenuShell.StatusLine(new MenuShell.HomeFacts()));
            var saved = new MenuShell.HomeFacts { Show = true, HasRank = true, Rank = 3, HasCash = true, Cash = 28115, HasBlocks = true, Blocks = 8 };
            Assert.AreEqual("RANK 3  .  $28,115  .  8 BLOCKS", MenuShell.StatusLine(saved));
            var one = new MenuShell.HomeFacts { Show = true, HasBlocks = true, Blocks = 1 };
            Assert.AreEqual("1 BLOCK", MenuShell.StatusLine(one));
            var hidden = new MenuShell.HomeFacts { Show = false, HasRank = true, Rank = 12, HasCash = true, Cash = 99 };
            Assert.AreEqual("", MenuShell.StatusLine(hidden));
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
            Assert.AreEqual(RoleLineup.All.Length + RoleLineup.CrewWear.Length, CastBoard.PortraitCount(slots));
            Assert.AreEqual(17, RoleLineup.All.Length);
            Assert.IsTrue(CastBoard.TryGet("reds-m-3", out var red));
            Assert.AreEqual("Crew", red.Group);
            Assert.AreEqual(ShiftIds.Crew, red.Role);
            Assert.IsTrue(red.Playable);
            Assert.IsFalse(CastBoard.TryGet("crew", out _));
            var land = CastLayout.Place(0f, 0f, 2340f, 1080f, CastLayout.Widest(slots));
            Assert.AreEqual(6, CastLayout.Tabs.Length);
            for (int i = 0; i < CastLayout.Tabs.Length; i++)
                Assert.AreNotEqual("On the block", CastLayout.Tabs[i]);
            Assert.IsTrue(land.EveryTabOnScreen, "every role tab is on the landscape screen");
            var crewGrid = CastLayout.Cards(land.Cards, 8);
            Assert.AreEqual(2, crewGrid.Rows, "crew sits on two rows");
            Assert.AreEqual(4, crewGrid.Columns);
            Assert.AreEqual(crewGrid.Photo, crewGrid.CardW, 0.01f, "a square portrait is not stretched");
            Assert.IsFalse(crewGrid.Scrolls, "eight crew cards fit the landscape");
            var investigator = CastLayout.Cards(land.Cards, 7);
            Assert.AreEqual(2, investigator.Rows);
            // One card size on every tab: one, two, seven or eight faces all draw the crew card.
            foreach (int n in new[] { 1, 2, 7 })
            {
                var g = CastLayout.Cards(land.Cards, n);
                Assert.AreEqual(crewGrid.CardW, g.CardW, 0.01f, n + " faces: same card width");
                Assert.AreEqual(crewGrid.CardH, g.CardH, 0.01f, n + " faces: same card height");
                Assert.IsFalse(g.Scrolls, n + " faces fit");
            }
            Assert.AreEqual(crewGrid.CardW, investigator.CardW, 0.01f, "investigator cards match the crew cards");
            var phoneGrid = CastLayout.Cards(phone0(slots), 2);
            Assert.AreEqual(CastLayout.Cards(phone0(slots), 8).CardW, phoneGrid.CardW, 0.01f, "portrait: same card on every tab");
            Assert.LessOrEqual(2f * crewGrid.CardH + crewGrid.Gap, land.Cards.H + 0.01f, "two rows and their names stay inside the card area");
            Assert.AreEqual(3, CastLayout.RowCount(7, 1), "investigator: three on the second row");
            Assert.AreEqual(2, CastLayout.RowCount(2, 0));
            Assert.IsFalse(investigator.Scrolls);
            Assert.GreaterOrEqual(land.Back.H, 64f);
            var phone = CastLayout.Place(0f, 0f, 1080f, 2340f, CastLayout.Widest(slots));
            Assert.IsTrue(phone.EveryTabOnScreen, "portrait still reaches every tab");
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

        [Test]
        public void EveryPickableFaceWearsItsOwnBodyIncludingCrew()
        {
            string prior = PlayerPrefs.GetString(JobBridge.LocalKey, "");
            var loader = TitleScreen.Loader;
            TitleScreen.Loader = _ => { };
            LookChoice.Clear();
            try
            {
                var slots = CastBoard.Build();
                int worn = 0;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (!slots[i].Playable) continue;
                    Assert.IsTrue(MenuFeed.SpawnFace(slots[i].Slug), slots[i].Slug);
                    Assert.AreEqual(slots[i].Slug, JobBridge.Peek().BodySlug, slots[i].Slug);
                    Assert.AreEqual(slots[i].Slug, LookChoice.Slug, slots[i].Slug);
                    Assert.AreNotEqual("", slots[i].Slug);
                    LookChoice.Clear();
                    MenuFeed.RestoreSavedLook();
                    Assert.AreEqual(slots[i].Slug, LookChoice.AfterRespawn(), slots[i].Slug + " stays after continue");
                    worn++;
                }
                Assert.GreaterOrEqual(worn, 20);
                Assert.IsTrue(CastBoard.TryGet("mech-m-1", out var mech) && mech.Playable);
                Assert.IsTrue(CastBoard.TryGet("blue-rp-f-1", out var blue) && blue.Role == ShiftIds.Crew);
            }
            finally
            {
                TitleScreen.Loader = loader;
                if (string.IsNullOrEmpty(prior)) JobBridge.Forget();
                else
                {
                    var back = PlayerProfile.FromJson(prior);
                    if (back != null) JobBridge.Remember(back);
                    else JobBridge.Forget();
                }
            }
        }
    
        static MenuBox phone0(CastSlot[] slots) => CastLayout.Place(0f, 0f, 1080f, 2340f, CastLayout.Widest(slots)).Cards;
}
}