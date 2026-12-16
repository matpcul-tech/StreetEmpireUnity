// The title screen's save rules (SaveGame) and the crash screen's rules (BootDiagnostics): which previous runs count as a crash.
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Sim;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class TitleAndBootTests
    {
        [SetUp] public void Clean() { SaveGame.Wipe(); }
        [TearDown] public void CleanUp() { SaveGame.Wipe(); }

        [Test]
        public void NoSaveMeansNoContinue()
        {
            Assert.IsFalse(SaveGame.Exists());
        }

        [Test]
        public void ADoneJobIsASave()
        {
            PlayerPrefs.SetInt(JobBoard.SaveKey, 2);
            Assert.IsTrue(SaveGame.Exists());
        }

        [Test]
        public void RepEarnedIsASaveAndAFreshStartIsNot()
        {
            var fresh = new TurfState();
            fresh.crews.Add(new TurfCrew { id = Turf.You, cash = 150, rep = 0 });
            PlayerPrefs.SetString(TurfWar.SaveKey, JsonUtility.ToJson(fresh));
            Assert.IsFalse(SaveGame.Exists(), "the start state written on pause is not progress");
            var played = new TurfState();
            played.crews.Add(new TurfCrew { id = Turf.You, cash = 900, rep = 731 });
            PlayerPrefs.SetString(TurfWar.SaveKey, JsonUtility.ToJson(played));
            Assert.IsTrue(SaveGame.Exists());
        }

        [Test]
        public void WipeDeletesEverythingTheGameSaves()
        {
            PlayerPrefs.SetInt(JobBoard.SaveKey, 4);
            PlayerPrefs.SetString(TurfWar.SaveKey, "{}");
            PlayerPrefs.SetInt(SideHustles.StashKey, 3);
            PlayerPrefs.SetString(SaveGame.ProfileKey, "{\"BodySlug\":\"mech-m-1\"}");
            LookChoice.Set("mech-m-1");
            PlayerCrew.Set("reds");
            OnlineArrival.Set("Mechanic", "reds", "SHIFT", 150, Vector3.zero);
            PlayerPrefs.SetInt("graphics.tier", 0);
            SaveGame.Wipe();
            Assert.IsFalse(SaveGame.Exists());
            Assert.IsFalse(PlayerPrefs.HasKey(JobBoard.SaveKey));
            Assert.IsFalse(PlayerPrefs.HasKey(TurfWar.SaveKey));
            Assert.IsFalse(PlayerPrefs.HasKey(SideHustles.StashKey));
            Assert.IsFalse(PlayerPrefs.HasKey(SaveGame.ProfileKey));
            Assert.IsFalse(PlayerPrefs.HasKey(PlayerCrew.Key));
            Assert.AreEqual("", LookChoice.Slug);
            Assert.AreEqual("", PlayerCrew.Current());
            Assert.IsFalse(OnlineArrival.Active);
            Assert.IsTrue(PlayerPrefs.HasKey("graphics.tier"), "a setting is not a save");
            PlayerPrefs.DeleteKey("graphics.tier");
        }

        [Test]
        public void ARunThatReachedTheMenuOrEastsideEndedCleanly()
        {
            Assert.IsTrue(BootDiagnostics.EndedCleanly("[0.00s] boot x\n[3.10s] RUNNING_OK\n"));
            Assert.IsTrue(BootDiagnostics.EndedCleanly("[0.00s] boot x\n[9.00s] QUIT_CLEAN\n"));
        }

        [Test]
        public void ASwipeAwayDuringStartupIsNotACrash()
        {
            // sent to the background and never resumed: home, recents, a swipe away, or an install over the top
            Assert.IsTrue(BootDiagnostics.EndedCleanly("[0.00s] boot x\n[1.00s] scene loaded Boot\n[2.00s] BACKGROUNDED\n"));
        }

        [Test]
        public void ARunThatCameBackAndThenStoppedWritingIsACrash()
        {
            Assert.IsFalse(BootDiagnostics.EndedCleanly("[0.00s] boot x\n[2.00s] BACKGROUNDED\n[4.00s] RESUMED\n[5.00s] scene loaded Eastside\n"));
            Assert.IsFalse(BootDiagnostics.EndedCleanly("[0.00s] boot x\n[1.00s] scene loaded Boot\n"));
        }

        [Test]
        public void ALogFromAnotherInstallIsNotThisInstalls()
        {
            string old = "[0.00s] boot 2026-11-29 10:00:00 0.1.0 v0.5 4628b85\n[0.50s] device x\n";
            Assert.IsFalse(BootDiagnostics.WrittenBy(old, "first=1 update=2"), "a log from before the install stamp existed");
            string mine = "[0.00s] boot 2026-12-08 02:40:00 0.1.0 v0.5 ed3e005\n[0.00s] install first=1 update=2\n";
            Assert.IsTrue(BootDiagnostics.WrittenBy(mine, "first=1 update=2"));
            Assert.IsFalse(BootDiagnostics.WrittenBy(mine, "first=9 update=2"), "a reinstall changes the first install time");
            Assert.IsFalse(BootDiagnostics.WrittenBy(mine, "first=1 update=3"), "an update changes the update time");
        }

        [Test]
        public void TheBootLineGivesTheRunsTime()
        {
            var t = BootDiagnostics.BootTime("[0.00s] boot 2026-12-08 02:45:19 0.1.0 v0.5 ed3e005\n");
            Assert.IsTrue(t.HasValue);
            Assert.AreEqual(new System.DateTime(2026, 12, 8, 2, 45, 19), t.Value);
            Assert.IsFalse(BootDiagnostics.BootTime("nothing here").HasValue);
        }
    }
}
