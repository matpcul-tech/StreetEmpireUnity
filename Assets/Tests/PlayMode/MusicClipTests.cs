using System.Collections;
using NUnit.Framework;
using StreetEmpire.Audio;
using UnityEngine;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    public class MusicClipTests
    {
        [TearDown]
        public void ResetRadio()
        {
            if (MusicManager.Instance == null) return;
            if (!MusicManager.Instance.RadioOn) MusicManager.Instance.ToggleRadio();
            while (MusicManager.Instance.RadioIndex != 0) MusicManager.Instance.SkipRadio();
        }

        [UnityTest]
        public IEnumerator FiveSoundtrackClipsLoadFromResources()
        {
            foreach (var id in MusicScore.AllClipIds)
            {
                var clip = Resources.Load<AudioClip>("Music/" + id);
                Assert.IsNotNull(clip, "missing Music/" + id);
                Assert.Greater(clip.length, 60f, id + " should be a long loop");
                Assert.AreEqual(2, clip.channels, id);
            }
            yield return null;
            Assert.IsNotNull(MusicManager.Instance, "the music manager starts with the player");
        }

        [UnityTest]
        public IEnumerator ManagerStartsOnTheMenuBed()
        {
            yield return null;
            Assert.IsNotNull(MusicManager.Instance);
            Assert.AreEqual(MusicBed.Menu, MusicScore.Pick(true, false, false, true, false));
            MusicManager.Instance.SkipRadio();
            Assert.AreEqual(1, MusicManager.Instance.RadioIndex);
            MusicManager.Instance.ToggleRadio();
            Assert.IsFalse(MusicManager.Instance.RadioOn);
            MusicManager.Instance.ToggleRadio();
            Assert.IsTrue(MusicManager.Instance.RadioOn);
        }
    }
}
