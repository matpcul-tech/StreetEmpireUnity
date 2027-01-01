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
        public void HisSongsAreOnlyOnTheCarRadio()
        {
            Assert.AreEqual(MusicBed.Menu, MusicScore.Pick(true, true, true, true, true));
            Assert.AreEqual(MusicBed.Radio, MusicScore.Pick(false, false, true, true, false));
            Assert.AreEqual(MusicBed.Radio, MusicScore.Pick(false, true, true, true, true), "a chase does not turn the radio off");
            Assert.AreEqual(MusicBed.Chase, MusicScore.Pick(false, true, true, false, true), "with the radio off it does");
            Assert.AreEqual(MusicBed.Chase, MusicScore.Pick(false, true, false, true, false));
            Assert.AreEqual(MusicBed.DayFoot, MusicScore.Pick(false, false, false, true, false));
            Assert.AreEqual(MusicBed.DayFoot, MusicScore.Pick(false, false, true, false, false));
            Assert.AreEqual(MusicBed.Night, MusicScore.Pick(false, false, true, false, true));
            Assert.IsTrue(MusicScore.UsesPlaylist(MusicBed.Radio));
            Assert.IsNull(MusicScore.BedClip(MusicBed.Radio, 12f));
            var heard = new HashSet<string>();
            foreach (var bed in new[] { MusicBed.Menu, MusicBed.DayFoot, MusicBed.Night, MusicBed.Chase })
                for (float h = 0f; h < 24f; h += 0.5f)
                {
                    Assert.IsFalse(MusicScore.UsesPlaylist(bed), bed.ToString());
                    string id = MusicScore.BedClip(bed, h);
                    CollectionAssert.Contains(MusicScore.BedIds, id, bed + " at " + h);
                    heard.Add(id);
                }
            Assert.AreEqual(MusicScore.BedIds.Length, heard.Count, "every instrumental is used somewhere");
        }

        [Test]
        public void TheFilesAreTheNineSongsAndFiveInstrumentals()
        {
            Assert.AreEqual(9, MusicScore.PlaylistIds.Length);
            Assert.AreEqual("Drop It Low", MusicScore.TitleOf(MusicScore.DropItLow), "his own song, not a cover");
            var want = new HashSet<string>();
            foreach (var id in MusicScore.PlaylistIds) { StringAssert.StartsWith("kingrando_", id); Assert.IsTrue(want.Add(id), "duplicate " + id); }
            foreach (var id in MusicScore.BedIds) { StringAssert.StartsWith("street_empire_", id); Assert.IsTrue(want.Add(id), "duplicate " + id); }
            foreach (var id in want) Assert.AreNotEqual(id, MusicScore.TitleOf(id), id + " needs a title");
            var files = new HashSet<string>();
            foreach (var f in Directory.GetFiles(Path.Combine(Application.dataPath, "Resources/Music"), "*.ogg")) files.Add(Path.GetFileNameWithoutExtension(f));
            CollectionAssert.AreEquivalent(want, files);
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
        public void APlaylistDoesNotStartWithASongJustHeard()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var p = new MusicPlaylist(MusicScore.PlaylistIds, seed);
                p.NotePlayed(MusicScore.Hook);
                Assert.AreNotEqual(MusicScore.Hook, p.Next(), "seed " + seed);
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
