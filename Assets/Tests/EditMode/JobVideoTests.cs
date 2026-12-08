// The job intro clips: the 14 files are the real ones, the excluded missions are the ones Matthew named, and the seen list
// is per kind, saved with the game when the build saves, and wiped by a New Game.
using System.IO;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Sim.Data;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class JobVideoTests
    {
        static GameData data;

        [OneTimeSetUp]
        public void Load()
        {
            string R(string n) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", n + ".json"));
            data = GameDataLoader.FromJson(R("crews"), R("weapons"), R("vehicles"), R("jobs"), R("police"), R("world"));
        }

        [SetUp] public void Clean() { PlayerPrefs.DeleteKey(JobVideo.SeenKey); JobVideo.DropMemory(); }
        [TearDown] public void CleanUp() { PlayerPrefs.DeleteKey(JobVideo.SeenKey); JobVideo.DropMemory(); }

        [Test]
        public void EveryKindHasItsClipAndItIsTheRealFile()
        {
            Assert.AreEqual(14, JobCutscene.Kinds.Length);
            foreach (var kind in JobCutscene.Kinds)
            {
                var path = Path.Combine(Application.streamingAssetsPath, JobVideo.RelativePath(kind));
                Assert.IsTrue(File.Exists(path), "clip for " + kind);
                var head = new byte[64];
                using (var fs = File.OpenRead(path)) fs.Read(head, 0, head.Length);
                Assert.IsFalse(System.Text.Encoding.ASCII.GetString(head).StartsWith("version https://git-lfs"), kind + " is the real file, not a Git LFS pointer");
                Assert.AreEqual("ftyp", System.Text.Encoding.ASCII.GetString(head, 4, 4), kind + " is an MP4");
                Assert.Greater(new FileInfo(path).Length, 1_000_000L, kind + " is a whole clip");
            }
        }

        [Test]
        public void ExcludedMissionsAreTheFiveNamedAndFollowTheirIndex()
        {
            Assert.AreEqual(JobVideo.NoClipIndexes.Length, JobVideo.NoClipTitles.Length);
            for (int i = 0; i < JobVideo.NoClipIndexes.Length; i++)
            {
                var m = data.Jobs.missions[JobVideo.NoClipIndexes[i]];
                Assert.AreEqual(JobVideo.NoClipIndexes[i], m.index, "the list position is the mission index");
                Assert.AreEqual(JobVideo.NoClipTitles[i], m.title, "index " + m.index + " is still the mission the exclusion was made for");
                Assert.IsTrue(JobVideo.Excluded(m), m.title);
                Assert.IsFalse(JobVideo.Wants(m), m.title + " never wants a clip");
            }
            // by giver: Sal's three, Rook's Blue Notice and Unc's Run the City
            Assert.AreEqual("Sal", data.Jobs.missions[14].by);
            Assert.AreEqual("Sal", data.Jobs.missions[15].by);
            Assert.AreEqual("Sal", data.Jobs.missions[16].by);
            Assert.AreEqual("Rook", data.Jobs.missions[10].by);
            Assert.AreEqual("Unc", data.Jobs.missions[18].by);
        }

        [Test]
        public void EveryKindHasOneMissionThatIsNotExcluded()
        {
            foreach (var kind in JobCutscene.Kinds)
            {
                int n = 0;
                foreach (var m in data.Jobs.missions) if (m.kind == kind && !JobVideo.Excluded(m)) n++;
                Assert.GreaterOrEqual(n, 1, kind + " has a mission that can play its clip");
            }
        }

        [Test]
        public void SeenIsPerKindAndNothingElseIsMarked()
        {
            var prev = JobVideo.Allow; JobVideo.Allow = true;
            try
            {
                var collect = data.Jobs.missions[1];
                var chop = data.Jobs.missions[2];
                Assert.IsTrue(JobVideo.Wants(collect));
                Assert.IsTrue(JobVideo.Wants(chop));
                JobVideo.MarkSeen("collect");
                Assert.IsTrue(JobVideo.IsSeen("collect"));
                Assert.IsFalse(JobVideo.IsSeen("chop"));
                Assert.IsFalse(JobVideo.Wants(collect), "the second collect job does not want it");
                Assert.IsTrue(JobVideo.Wants(chop), "another kind still does");
                JobVideo.MarkSeen("nope");
                Assert.IsFalse(JobVideo.IsSeen("nope"), "an unknown kind is ignored");
            }
            finally { JobVideo.Allow = prev; }
        }

        [Test]
        public void SeenIsSavedWithTheGameAndANewGameWipesIt()
        {
            bool persist = TurfWar.Persist;
            try
            {
                TurfWar.Persist = true;
                JobVideo.MarkSeen("hook");
                JobVideo.MarkSeen("tail");
                Assert.AreEqual("hook,tail", PlayerPrefs.GetString(JobVideo.SeenKey, "").Replace("tail,hook", "hook,tail"));
                JobVideo.DropMemory();   // the app was closed and opened again
                Assert.IsTrue(JobVideo.IsSeen("hook"));
                Assert.IsTrue(JobVideo.IsSeen("tail"));
                Assert.IsFalse(JobVideo.IsSeen("race"));
                SaveGame.Wipe();
                Assert.IsFalse(JobVideo.IsSeen("hook"), "New Game clears memory");
                JobVideo.DropMemory();
                Assert.IsFalse(JobVideo.IsSeen("hook"), "and the saved list");
                Assert.IsFalse(PlayerPrefs.HasKey(JobVideo.SeenKey));
            }
            finally { TurfWar.Persist = persist; SaveGame.Wipe(); }
        }

        [Test]
        public void ABuildThatDoesNotSaveKeepsTheListInMemoryOnly()
        {
            bool persist = TurfWar.Persist;
            try
            {
                TurfWar.Persist = false;
                JobVideo.MarkSeen("beat");
                Assert.IsTrue(JobVideo.IsSeen("beat"));
                Assert.IsFalse(PlayerPrefs.HasKey(JobVideo.SeenKey), "the editor and tests write nothing");
            }
            finally { TurfWar.Persist = persist; }
        }
    }
}
