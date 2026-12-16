// New Game must not bring back the last body. The crew picked on the shift list is what the guards and the turf use.
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Multiplayer;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class NewGameTeamTests
    {
        string prior;
        System.Action<string> loader;

        [SetUp]
        public void Keep()
        {
            prior = PlayerPrefs.GetString(JobBridge.LocalKey, "");
            loader = TitleScreen.Loader;
            TitleScreen.Loader = _ => { };
        }

        [TearDown]
        public void PutBack()
        {
            TitleScreen.Loader = loader;
            OnlineArrival.Clear();
            PlayerCrew.Clear();
            if (string.IsNullOrEmpty(prior)) JobBridge.Forget();
            else
            {
                var back = PlayerProfile.FromJson(prior);
                if (back != null) JobBridge.Remember(back);
                else JobBridge.Forget();
            }
        }

        [Test]
        public void NewGameDropsTheMechanicAndContinueKeepsTheSave()
        {
            var profile = PlayerProfile.Create(0);
            profile.BodySlug = "mech-m-1";
            profile.LastRole = (int)CityRole.Mechanic;
            JobBridge.Remember(profile);
            LookChoice.Clear();
            MenuFeed.RestoreSavedLook();
            Assert.AreEqual("mech-m-1", LookChoice.Slug, "continue puts the saved mechanic back");

            PlayerPrefs.SetInt(JobBoard.SaveKey, 2);
            OnlineArrival.Set("Mechanic", "", "SHIFT", 150, Vector3.zero);
            LookChoice.Set("mech-m-1");
            Assert.AreEqual(ShiftIds.Mechanic, PlayingShift.Role());

            SaveGame.Wipe();
            Assert.AreEqual("", LookChoice.Slug);
            Assert.IsFalse(PlayerPrefs.HasKey(JobBridge.LocalKey));
            Assert.IsFalse(PlayerPrefs.HasKey(JobBoard.SaveKey));
            Assert.IsNull(JobBridge.Peek(), "the mechanic profile is not still in memory");
            Assert.IsFalse(OnlineArrival.Active);
            Assert.AreEqual(ShiftIds.Crew, PlayingShift.Role());
            Assert.AreEqual("", PlayerCrew.Current());
            MenuFeed.RestoreSavedLook();
            Assert.AreEqual("", LookChoice.Slug, "a new game has no body to restore");

            Assert.IsTrue(MenuFeed.SpawnFace("reds-m-3"));
            Assert.AreEqual("reds-m-3", LookChoice.Slug);
            Assert.AreEqual("reds", PlayerCrew.Current());
            Assert.AreEqual("reds", OnlineArrival.Crew);
            Assert.AreEqual("reds-", PlayerCrew.GuardPrefix(PlayerCrew.Current()));
            Assert.AreEqual(new Color32(0xdd, 0x33, 0x33, 255), (Color32)PlayerCrew.TurfColor(PlayerCrew.Current()));
        }

        [Test]
        public void EachCrewPicksItsOwnGuardPrefixAndTurfColor()
        {
            Expect("reds-m-3", "reds", "reds-", new Color32(0xdd, 0x33, 0x33, 255));
            Expect("reds-f-2", "reds", "reds-", new Color32(0xdd, 0x33, 0x33, 255));
            Expect("blue-rp-m-1", "blues", "blue-rp-", new Color32(0x33, 0x77, 0xee, 255));
            Expect("blue-rp-f-1", "blues", "blue-rp-", new Color32(0x33, 0x77, 0xee, 255));
            Expect("gold-rp-m-1", "golds", "gold-rp-", new Color32(0xb8, 0x92, 0x5a, 255));
            Expect("gold-rp-f-1", "golds", "gold-rp-", new Color32(0xb8, 0x92, 0x5a, 255));
            Expect("orange-rp-m-1", "orange", "orange-rp-", new Color32(0xff, 0x8a, 0x1a, 255));
            Expect("orange-rp-f-1", "orange", "orange-rp-", new Color32(0xff, 0x8a, 0x1a, 255));

            Assert.IsTrue(MenuFeed.SpawnFace("mech-m-1"));
            Assert.AreEqual("mech-m-1", LookChoice.Slug);
            Assert.AreEqual("", PlayerCrew.Current(), "a mechanic shift is not a crew");
            Assert.AreEqual("orange-rp-", PlayerCrew.GuardPrefix(PlayerCrew.Current()));
            Assert.AreEqual("", OnlineArrival.Crew);
        }

        static void Expect(string slug, string crew, string prefix, Color32 color)
        {
            Assert.IsTrue(MenuFeed.SpawnFace(slug), slug);
            Assert.AreEqual(slug, LookChoice.Slug, slug);
            Assert.AreEqual(crew, PlayerCrew.Current(), slug);
            Assert.AreEqual(crew, OnlineArrival.Crew, slug);
            Assert.AreEqual(prefix, PlayerCrew.GuardPrefix(PlayerCrew.Current()), slug);
            Assert.AreEqual(color, (Color32)PlayerCrew.TurfColor(PlayerCrew.Current()), slug);
        }
    }
}
