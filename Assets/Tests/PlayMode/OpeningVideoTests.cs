// The opening clip: a new game enters the video, skip or end starts Bag Back on Unc's line,
// a missing file just starts play, a saved game never plays the clip, and the HUD button replays it without changing the game.
using System.Collections;
using System.IO;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class OpeningVideoTests
    {
        [TearDown]
        public void Reset()
        {
            OpeningVideo.Allow = false;
            OpeningVideo.ClearUrlOverride();
            PlayerPrefs.DeleteKey(JobBoard.SaveKey);
            TurfWar.Persist = false;
            MuggerOpening.AutoStart = false;
            Time.timeScale = 1f;
        }

        static string StandInPath()
        {
            var src = Path.Combine(Application.dataPath, "Tests/PlayMode/Fixtures/one-block-stand-in.bytes");
            var dst = Path.Combine(Application.temporaryCachePath, "one-block-stand-in.mp4");
            File.Copy(src, dst, true);
            return dst;
        }

        static IEnumerator LoadNewGame(bool withClip)
        {
            Time.timeScale = 1.7f;
            OpeningVideo.Allow = true;
            MuggerOpening.AutoStart = true;
            TurfWar.Persist = false;
            PlayerPrefs.DeleteKey(JobBoard.SaveKey);
            if (withClip) OpeningVideo.SetUrlOverride(StandInPath());
            else
            {
                // The real clip is in StreamingAssets now, so the missing-file case points the override at a path that is not there.
                var gone = Path.Combine(Application.temporaryCachePath, "no-such-opening.mp4");
                if (File.Exists(gone)) File.Delete(gone);
                OpeningVideo.SetUrlOverride(gone);
            }
            SceneManager.LoadScene("Eastside");
            yield return null;
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator MissingFileFallsThrough()
        {
            var clip = Path.Combine(Application.streamingAssetsPath, OpeningVideo.RelativePath);
            Assert.IsTrue(File.Exists(clip), "the approved clip is in StreamingAssets");
            var head = new byte[32];
            using (var fs = File.OpenRead(clip)) fs.Read(head, 0, head.Length);
            Assert.IsFalse(System.Text.Encoding.ASCII.GetString(head).StartsWith("version https://git-lfs"), "the clip is the real file, not a Git LFS pointer");
            yield return LoadNewGame(false);
            var s = GameSession.Instance;
            var opening = Object.FindFirstObjectByType<MuggerOpening>();
            var job = Object.FindFirstObjectByType<MissionRunner>();
            Assert.IsNotNull(s); Assert.IsNotNull(opening); Assert.IsNotNull(job);
            Assert.IsFalse(OpeningVideo.Blocking, "no clip, so no video");
            Assert.AreEqual(OpeningVideo.Phase.Off, OpeningVideo.Current);
            Assert.AreEqual(MuggerOpening.Beat.Waiting, opening.Stage, "the scuffle is still the start when there is no clip");
            Assert.AreEqual(MissionRunner.State.Offered, job.Stage, "Bag Back was not forced");
            Assert.AreEqual(1.7f, Time.timeScale, 0.001f);
            Assert.IsTrue(s.player.inputEnabled);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator NewGamePlaysAndSkipLandsInBagBack()
        {
            yield return LoadNewGame(true);
            var s = GameSession.Instance;
            var player = s.player;
            var opening = Object.FindFirstObjectByType<MuggerOpening>();
            var job = opening.job;
            Assert.IsTrue(OpeningVideo.Blocking, "a new game enters the video");
            Assert.AreEqual(OpeningVideo.Phase.Playing, OpeningVideo.Current);
            Assert.AreEqual(0f, Time.timeScale, 0.001f, "the town holds while the clip plays");
            Assert.IsFalse(player.inputEnabled);
            Assert.AreEqual(MuggerOpening.Beat.Waiting, opening.Stage, "the scuffle waits behind the clip");
            OpeningVideo.Instance.NotifyAppPause(true);
            OpeningVideo.Instance.NotifyAppPause(false);
            Assert.IsTrue(OpeningVideo.Blocking, "backgrounding does not drop the clip");
            Time.timeScale = 0.2f;
            OpeningVideo.Instance.Skip();
            Assert.IsFalse(OpeningVideo.Blocking);
            Assert.AreEqual(MissionRunner.State.GetBag, job.Stage, "Bag Back has begun");
            StringAssert.Contains(OpeningVideo.UncLine, s.Message);
            Assert.AreEqual(1.7f, Time.timeScale, 0.001f, "skip puts the clock back");
            if (JobCutscene.Blocking) JobCutscene.Instance.Skip();
            Assert.IsTrue(player.inputEnabled, "skip gives the sticks back");
            Assert.AreEqual(MuggerOpening.Beat.Done, opening.Stage, "the scuffle does not run after the clip");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator EndingTheClipLandsInBagBack()
        {
            yield return LoadNewGame(true);
            var s = GameSession.Instance;
            var job = Object.FindFirstObjectByType<MissionRunner>();
            Assert.IsTrue(OpeningVideo.Blocking);
            OpeningVideo.Instance.NotifyEnded();
            Assert.AreEqual(MissionRunner.State.GetBag, job.Stage);
            StringAssert.Contains("You still got your feet under you. Sit down.", s.Message);
            Assert.AreEqual(1.7f, Time.timeScale, 0.001f);
            if (JobCutscene.Blocking) JobCutscene.Instance.Skip();
            Assert.IsTrue(s.player.inputEnabled);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator SavedGameSkipsTheVideo()
        {
            Time.timeScale = 1.7f;
            OpeningVideo.Allow = true;
            OpeningVideo.SetUrlOverride(StandInPath());
            MuggerOpening.AutoStart = true;
            TurfWar.Persist = true;
            PlayerPrefs.SetInt(JobBoard.SaveKey, 2);
            PlayerPrefs.Save();
            SceneManager.LoadScene("Eastside");
            yield return null;
            yield return null;
            var s = GameSession.Instance;
            var job = Object.FindFirstObjectByType<MissionRunner>();
            var board = JobBoard.Instance;
            Assert.IsFalse(OpeningVideo.Blocking, "a saved game does not play the clip");
            Assert.AreEqual(OpeningVideo.Phase.Off, OpeningVideo.Current);
            Assert.GreaterOrEqual(board.Next, 2, "the saved job index is still in force");
            Assert.IsTrue(job.External, "the board has the later job, not a fresh Bag Back");
            StringAssert.DoesNotContain(OpeningVideo.UncLine, s.Message ?? "");
            Assert.AreEqual(1.7f, Time.timeScale, 0.001f);
            Assert.IsTrue(s.player.inputEnabled);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator WatchingTheOpeningAgainDoesNotChangeTheGame()
        {
            MuggerOpening.AutoStart = false;
            OpeningVideo.SetUrlOverride(StandInPath());
            Time.timeScale = 1.7f;
            SceneManager.LoadScene("Eastside");
            yield return null;
            yield return null;
            var s = GameSession.Instance;
            var job = Object.FindFirstObjectByType<MissionRunner>();
            Assert.IsFalse(OpeningVideo.Blocking);
            float cash = s.cash; int rep = s.rep; var stage = job.Stage; bool input = s.player.inputEnabled;
            Assert.IsTrue(OpeningVideo.Replay());
            Assert.IsTrue(OpeningVideo.Blocking, "the clip plays");
            Assert.AreEqual(0f, Time.timeScale, 0.001f);
            Assert.IsFalse(s.player.inputEnabled);
            Assert.IsFalse(OpeningVideo.Replay(), "a second replay while it shows is refused");
            OpeningVideo.Instance.Skip();
            Assert.IsFalse(OpeningVideo.Blocking);
            Assert.AreEqual(1.7f, Time.timeScale, 0.001f);
            Assert.AreEqual(input, s.player.inputEnabled);
            Assert.AreEqual(cash, s.cash); Assert.AreEqual(rep, s.rep);
            Assert.AreEqual(stage, job.Stage, "no job was started");
            StringAssert.DoesNotContain(OpeningVideo.UncLine, s.Message ?? "");
        }

        [UnityTest]
        public IEnumerator TheMenuButtonAsksOnceThenGoesToTheTitle()
        {
            MuggerOpening.AutoStart = false;
            var real = StreetEmpire.Boot.TitleScreen.Loader; string loaded = null;
            SceneManager.LoadScene("Eastside");
            yield return null;
            yield return null;
            StreetEmpire.Boot.TitleScreen.Loader = n => loaded = n;
            try
            {
                var button = GameObject.Find(OpeningVideo.MenuButtonName);
                Assert.IsNotNull(button, "a way back to the title is on the HUD");
                button.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.IsNull(loaded, "one stray tap does not leave the game");
                StringAssert.Contains("LEAVE", button.GetComponentInChildren<UnityEngine.UI.Text>().text);
                button.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.AreEqual("Boot", loaded);
            }
            finally { StreetEmpire.Boot.TitleScreen.Loader = real; StreetEmpire.Boot.BootScreen.Seen = false; }
        }
    }
}
