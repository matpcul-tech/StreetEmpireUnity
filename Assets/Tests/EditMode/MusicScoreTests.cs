using NUnit.Framework;
using StreetEmpire.Audio;
using StreetEmpire.City;

namespace StreetEmpire.Tests
{
    public class MusicScoreTests
    {
        [Test]
        public void TitleAlwaysGetsPalmCity()
        {
            Assert.AreEqual(MusicBed.Menu, MusicScore.Pick(true, true, true, true, true));
            Assert.AreEqual(MusicScore.PalmCity, MusicScore.ClipId(MusicBed.Menu, 0));
            Assert.AreEqual("Palm City", MusicScore.TitleOf(MusicScore.PalmCity));
        }

        [Test]
        public void DayFootIsPalmCityAndNightFootIsAfterDark()
        {
            Assert.AreEqual(MusicBed.DayFoot, MusicScore.Pick(false, false, false, true, false));
            Assert.AreEqual(MusicScore.PalmCity, MusicScore.ClipId(MusicBed.DayFoot, 0));
            Assert.AreEqual(MusicBed.Night, MusicScore.Pick(false, false, false, true, true));
            Assert.AreEqual(MusicScore.AfterDark, MusicScore.ClipId(MusicBed.Night, 0));
        }

        [Test]
        public void WantedTakesOverOnFootAndInACar()
        {
            Assert.AreEqual(MusicBed.Chase, MusicScore.Pick(false, true, false, true, false));
            Assert.AreEqual(MusicBed.Chase, MusicScore.Pick(false, true, true, true, true));
            Assert.AreEqual(MusicScore.NightBlocks, MusicScore.ClipId(MusicBed.Chase, 2));
        }

        [Test]
        public void VehicleRadioUsesTheRotationUntilTheRadioIsOff()
        {
            Assert.AreEqual(MusicBed.Radio, MusicScore.Pick(false, false, true, true, false));
            Assert.AreEqual(MusicScore.SunsetCruise, MusicScore.ClipId(MusicBed.Radio, 0));
            Assert.AreEqual(MusicScore.TakeTheCity, MusicScore.ClipId(MusicBed.Radio, 1));
            Assert.AreEqual(MusicScore.PalmCity, MusicScore.ClipId(MusicBed.Radio, 2));
            Assert.AreEqual(MusicScore.AfterDark, MusicScore.ClipId(MusicBed.Radio, 3));
            Assert.AreEqual(0, MusicScore.NextRadio(3));
            Assert.AreEqual(MusicBed.DayFoot, MusicScore.Pick(false, false, true, false, false));
            Assert.AreEqual(MusicBed.Night, MusicScore.Pick(false, false, true, false, true));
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
