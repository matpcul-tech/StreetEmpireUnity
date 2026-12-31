using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using StreetEmpire.Audio;
using StreetEmpire.City;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class MusicScoreTests
    {
        [Test]
        public void TitleAlwaysGetsKingRandoHook()
        {
            Assert.AreEqual(MusicBed.Menu, MusicScore.Pick(true, true, true, true, true));
            Assert.AreEqual("kingrando_01_hook", MusicScore.MenuClip);
            Assert.AreEqual(MusicScore.Hook, MusicScore.MenuClip);
            Assert.AreEqual("Hook (Chorus)", MusicScore.TitleOf(MusicScore.MenuClip));
            Assert.IsFalse(MusicScore.UsesPlaylist(MusicBed.Menu));
        }

        [Test]
        public void EveryGameplayBedUsesThePlaylist()
        {
            Assert.AreEqual(MusicBed.DayFoot, MusicScore.Pick(false, false, false, true, false));
            Assert.AreEqual(MusicBed.Night, MusicScore.Pick(false, false, false, true, true));
            Assert.AreEqual(MusicBed.Chase, MusicScore.Pick(false, true, false, true, false));
            Assert.AreEqual(MusicBed.Chase, MusicScore.Pick(false, true, true, true, true));
            Assert.AreEqual(MusicBed.Radio, MusicScore.Pick(false, false, true, true, false));
            Assert.AreEqual(MusicBed.DayFoot, MusicScore.Pick(false, false, true, false, false));
            Assert.AreEqual(MusicBed.Night, MusicScore.Pick(false, false, true, false, true));
            foreach (var bed in new[] { MusicBed.DayFoot, MusicBed.Night, MusicBed.Chase, MusicBed.Radio })
                Assert.IsTrue(MusicScore.UsesPlaylist(bed), bed.ToString());
        }

        [Test]
        public void ThePoolIsTheTwelveKingRandoSongsAndNothingElse()
        {
            Assert.AreEqual(12, MusicScore.AllClipIds.Length);
            CollectionAssert.Contains(MusicScore.PlaylistIds, "kingrando_12_arm_and_hammer");
            Assert.AreEqual("Arm and Hammer", MusicScore.TitleOf(MusicScore.ArmAndHammer));
            CollectionAssert.AreEqual(MusicScore.AllClipIds, MusicScore.PlaylistIds);
            var seen = new HashSet<string>();
            foreach (var id in MusicScore.AllClipIds)
            {
                StringAssert.StartsWith("kingrando_", id);
                Assert.IsTrue(seen.Add(id), "duplicate " + id);
                Assert.AreNotEqual(id, MusicScore.TitleOf(id), id + " needs a title");
            }
            string dir = Path.Combine(Application.dataPath, "Resources/Music");
            var files = Directory.GetFiles(dir, "*.ogg");
            Assert.AreEqual(12, files.Length, "only the 12 King Rando songs should be in Resources/Music");
            foreach (var f in files)
                StringAssert.StartsWith("kingrando_", Path.GetFileName(f));
        }

        [Test]
        public void PlaylistNeverRepeatsBackToBack()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var p = new MusicPlaylist(MusicScore.PlaylistIds, seed);
                string prev = null;
                for (int i = 0; i < 80; i++)
                {
                    string s = p.Next();
                    Assert.AreNotEqual(prev, s, "seed " + seed + " step " + i);
                    prev = s;
                }
            }
        }

        [Test]
        public void PlaylistPlaysEverySongBeforeAnyRepeats()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var p = new MusicPlaylist(MusicScore.PlaylistIds, seed);
                for (int round = 0; round < 6; round++)
                {
                    var heard = new HashSet<string>();
                    for (int i = 0; i < MusicScore.PlaylistIds.Length; i++)
                        Assert.IsTrue(heard.Add(p.Next()), "seed " + seed + " round " + round + " repeated within a round");
                    Assert.AreEqual(MusicScore.PlaylistIds.Length, heard.Count);
                }
            }
        }

        [Test]
        public void PlaylistDoesNotFollowTheMenuSongWithTheSameSong()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var p = new MusicPlaylist(MusicScore.PlaylistIds, seed);
                p.NotePlayed(MusicScore.MenuClip);
                Assert.AreNotEqual(MusicScore.MenuClip, p.Next(), "seed " + seed);
            }
        }

        [Test]
        public void PlaylistOrderChangesBetweenSeeds()
        {
            var orders = new HashSet<string>();
            for (int seed = 0; seed < 20; seed++)
            {
                var p = new MusicPlaylist(MusicScore.PlaylistIds, seed);
                var parts = new List<string>();
                for (int i = 0; i < MusicScore.PlaylistIds.Length; i++) parts.Add(p.Next());
                orders.Add(string.Join(",", parts));
            }
            Assert.Greater(orders.Count, 1);
        }

        [Test]
        public void NightFollowsTheTownClock()
        {
            Assert.IsFalse(MusicScore.NightAt(14f));
            Assert.IsFalse(MusicScore.NightAt(DayCycle.SunsetHour));
            Assert.IsTrue(MusicScore.NightAt(DayCycle.SunsetHour + 0.01f));
            Assert.IsTrue(MusicScore.NightAt(2f));
            Assert.IsFalse(MusicScore.NightAt(DayCycle.SunriseHour));
        }

        [Test]
        public void MusicVolumeCyclesAndStaysUnderFullGain()
        {
            Assert.AreEqual(MusicVolume.High, MusicVolume.Clamp(99));
            Assert.AreEqual(MusicVolume.Low, MusicVolume.Next(MusicVolume.High));
            Assert.AreEqual(MusicVolume.Off, MusicVolume.Next(MusicVolume.Low));
            Assert.AreEqual(MusicVolume.Full, MusicVolume.Next(MusicVolume.Off));
            Assert.AreEqual("MUSIC 70%", MusicVolume.LabelOf(MusicVolume.High));
            Assert.Less(MusicVolume.GainOf(MusicVolume.Full), 0.5f);
            Assert.AreEqual(0f, MusicVolume.GainOf(MusicVolume.Off));
            Assert.GreaterOrEqual(MusicScore.CrossfadeSeconds, 1.5f);
            Assert.LessOrEqual(MusicScore.CrossfadeSeconds, 2f);
        }
    }
}
