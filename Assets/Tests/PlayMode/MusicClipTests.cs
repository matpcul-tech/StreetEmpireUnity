using System.Collections;
using System.IO;
using NUnit.Framework;
using StreetEmpire.Audio;
using UnityEngine;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    public class MusicClipTests
    {
        MusicManager made;

        [TearDown]
        public void ResetRadio()
        {
            if (made != null)
            {
                Object.Destroy(made.gameObject);
                made = null;
            }
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator EverySongAndInstrumentalLoadsFromResources()
        {
            foreach (var id in System.Linq.Enumerable.Concat(MusicScore.PlaylistIds, MusicScore.BedIds))
            {
                string path = Path.Combine(Application.dataPath, "Resources/Music/" + id + ".ogg");
                Assert.IsTrue(File.Exists(path), "missing " + path);
                Assert.Greater(new FileInfo(path).Length, 1000000, id + " should be a full song file");
                var clip = Resources.Load<AudioClip>("Music/" + id);
                Assert.IsNotNull(clip, "missing Music/" + id);
                Assert.Greater(clip.length, 60f, id + " should be a full song");
                Assert.AreEqual(2, clip.channels, id);
                Resources.UnloadAsset(clip);
                yield return null;
            }
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator RadioSkipAndToggleStayOnTheManager()
        {
            MusicManager.Allow = true;
            var go = new GameObject("Music Test");
            made = go.AddComponent<MusicManager>();
            yield return null;
            Assert.AreEqual(MusicBed.Menu, MusicScore.Pick(true, false, false, true, false));
            made.SkipRadio();
            Assert.AreEqual(1, made.RadioIndex);
            made.ToggleRadio();
            Assert.IsFalse(made.RadioOn);
            made.ToggleRadio();
            Assert.IsTrue(made.RadioOn);
        }
    }
}
