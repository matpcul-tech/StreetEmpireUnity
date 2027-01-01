// The title screen: Continue (only with a save, no opening), New Game (asks first when a save exists, wipes on Yes, keeps the
// save on Cancel, then the opening clip and Bag Back, or the old scuffle when the clip is missing), and Watch Opening
// (plays the clip, comes back to the title, changes nothing).
using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class TitleScreenTests
    {
        static readonly Action<string> RealLoader = TitleScreen.Loader;
        string loaded;
        GameObject host;

        [SetUp]
        public void Begin()
        {
            loaded = null;
            SaveGame.Wipe();
            TitleScreen.ContinueRequested = false;
            TitleScreen.Loader = n => loaded = n;
            OpeningVideo.ClearUrlOverride();
            Time.timeScale = 1f;
        }

        [TearDown]
        public void End()
        {
            if (host != null) UnityEngine.Object.Destroy(host);
            TitleScreen.Loader = RealLoader;
            TitleScreen.ContinueRequested = false;
            OpeningVideo.Allow = false;
            OpeningVideo.ClearUrlOverride();
            SaveGame.Wipe();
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

        static string GonePath()
        {
            var gone = Path.Combine(Application.temporaryCachePath, "no-such-opening.mp4");
            if (File.Exists(gone)) File.Delete(gone);
            return gone;
        }

        IEnumerator Title()
        {
            host = new GameObject("Title Test");
            host.AddComponent<TitleScreen>();
            yield return null;
        }

        TitleScreen T => host.GetComponent<TitleScreen>();

        [UnityTest]
        public IEnumerator NoSaveHidesContinueAndNewGameStartsAtOnce()
        {
            yield return Title();
            Assert.IsFalse(T.HasSave, "no save, so no Continue");
            Assert.IsFalse(T.PressContinue(), "Continue does nothing without a save");
            Assert.IsNull(loaded);
            Assert.IsTrue(T.PressNewGame());
            Assert.IsFalse(T.ConfirmShowing, "no save, so nothing to confirm");
            Assert.AreEqual(TitleScreen.Mode.Side, T.Current, "a new game asks which side");
            Assert.IsNull(loaded);
            Assert.IsTrue(T.PickStreet());
            Assert.AreEqual(TitleScreen.GameScene, loaded);
            Assert.IsFalse(TitleScreen.ContinueRequested);
        }

        [UnityTest]
        public IEnumerator ContinueLoadsTheSaveWithNoVideo()
        {
            PlayerPrefs.SetInt(JobBoard.SaveKey, 3);
            OpeningVideo.SetUrlOverride(StandInPath());
            yield return Title();
            Assert.IsTrue(T.HasSave, "a save shows Continue");
            Assert.IsTrue(T.PressContinue());
            Assert.AreEqual(TitleScreen.GameScene, loaded);
            Assert.IsTrue(TitleScreen.ContinueRequested, "the game is told to go straight into play");
            Assert.AreEqual(3, PlayerPrefs.GetInt(JobBoard.SaveKey), "the save is untouched");
            Assert.IsFalse(OpeningVideo.Blocking, "no opening on Continue");
        }

        [UnityTest]
        public IEnumerator NewGameWithASaveAsksFirstAndCancelKeepsIt()
        {
            PlayerPrefs.SetInt(JobBoard.SaveKey, 3);
            yield return Title();
            Assert.IsTrue(T.PressNewGame());
            Assert.IsTrue(T.ConfirmShowing, "a save asks before it is lost");
            StringAssert.Contains("Start over?", TitleScreen.ConfirmText);
            StringAssert.Contains("progress will be lost", TitleScreen.ConfirmText);
            Assert.IsNull(loaded, "nothing loads while it asks");
            Assert.IsFalse(T.PressContinue(), "the menu waits behind the dialog");
            Assert.IsTrue(T.ConfirmCancel());
            Assert.IsFalse(T.ConfirmShowing);
            Assert.AreEqual(TitleScreen.Mode.Menu, T.Current);
            Assert.AreEqual(3, PlayerPrefs.GetInt(JobBoard.SaveKey), "Cancel keeps the save");
            Assert.IsTrue(T.HasSave);
            Assert.IsNull(loaded);
        }

        [UnityTest]
        public IEnumerator YesWipesTheSaveAndStartsANewGame()
        {
            PlayerPrefs.SetInt(JobBoard.SaveKey, 3);
            PlayerPrefs.SetInt(SideHustles.StashKey, 5);
            yield return Title();
            Assert.IsTrue(T.PressNewGame());
            Assert.IsTrue(T.ConfirmYes());
            Assert.IsTrue(SaveGame.Exists(), "the save stays until a side is picked");
            Assert.IsTrue(T.PickStreet());
            Assert.AreEqual(TitleScreen.GameScene, loaded);
            Assert.IsFalse(SaveGame.Exists(), "the save is gone");
            Assert.IsFalse(PlayerPrefs.HasKey(SideHustles.StashKey));
            Assert.IsFalse(TitleScreen.ContinueRequested);
        }

        [UnityTest]
        public IEnumerator NewGameThenTheVideoThenBagBack()
        {
            TurfWar.Persist = true;
            PlayerPrefs.SetInt(JobBoard.SaveKey, 3);
            OpeningVideo.Allow = true;
            MuggerOpening.AutoStart = true;
            OpeningVideo.SetUrlOverride(StandInPath());
            TitleScreen.Loader = n => SceneManager.LoadScene(n);
            Time.timeScale = 1.7f;
            yield return Title();
            T.PressNewGame();
            Assert.IsTrue(T.ConfirmShowing);
            T.ConfirmYes();
            T.PickStreet();
            yield return null; yield return null;
            var s = GameSession.Instance;
            var opening = UnityEngine.Object.FindFirstObjectByType<MuggerOpening>();
            var job = UnityEngine.Object.FindFirstObjectByType<MissionRunner>();
            Assert.IsNotNull(s); Assert.IsNotNull(opening); Assert.IsNotNull(job);
            Assert.IsTrue(OpeningVideo.Blocking, "a new game plays the opening");
            Assert.AreEqual(MuggerOpening.Beat.Waiting, opening.Stage);
            OpeningVideo.Instance.Skip();
            Assert.IsFalse(OpeningVideo.Blocking);
            Assert.AreEqual(MissionRunner.State.GetBag, job.Stage, "Bag Back starts after the clip");
            StringAssert.Contains(OpeningVideo.UncLine, s.Message);
            if (JobCutscene.Blocking) JobCutscene.Instance.Skip();
            Assert.IsTrue(s.player.inputEnabled);
        }

        [UnityTest]
        public IEnumerator NewGameWithNoClipFallsBackToTheScuffle()
        {
            TurfWar.Persist = true;
            PlayerPrefs.SetInt(JobBoard.SaveKey, 3);
            OpeningVideo.Allow = true;
            MuggerOpening.AutoStart = true;
            OpeningVideo.SetUrlOverride(GonePath());
            TitleScreen.Loader = n => SceneManager.LoadScene(n);
            Time.timeScale = 1.7f;
            yield return Title();
            T.PressNewGame();
            T.ConfirmYes();
            T.PickStreet();
            yield return null; yield return null;
            var opening = UnityEngine.Object.FindFirstObjectByType<MuggerOpening>();
            var job = UnityEngine.Object.FindFirstObjectByType<MissionRunner>();
            Assert.IsNotNull(opening);
            Assert.IsFalse(OpeningVideo.Blocking, "no clip, no video");
            Assert.AreEqual(MuggerOpening.Beat.Waiting, opening.Stage, "the old scuffle opening is the start");
            Assert.AreEqual(MissionRunner.State.Offered, job.Stage, "Bag Back was not forced");
        }

        [UnityTest]
        public IEnumerator ContinueIntoTheGameSkipsTheVideoAndTheScuffle()
        {
            TurfWar.Persist = true;
            PlayerPrefs.SetInt(JobBoard.SaveKey, 2);
            OpeningVideo.Allow = true;
            MuggerOpening.AutoStart = true;
            OpeningVideo.SetUrlOverride(StandInPath());
            TitleScreen.Loader = n => SceneManager.LoadScene(n);
            Time.timeScale = 1.7f;
            yield return Title();
            Assert.IsTrue(T.PressContinue());
            yield return null; yield return null;
            var s = GameSession.Instance;
            var opening = UnityEngine.Object.FindFirstObjectByType<MuggerOpening>();
            var job = UnityEngine.Object.FindFirstObjectByType<MissionRunner>();
            Assert.IsFalse(OpeningVideo.Blocking, "Continue does not play the opening");
            Assert.AreEqual(MuggerOpening.Beat.Done, opening.Stage, "and does not start the scuffle");
            Assert.IsTrue(job.External, "the saved job list is in force");
            Assert.GreaterOrEqual(JobBoard.Instance.Next, 2);
            StringAssert.DoesNotContain(OpeningVideo.UncLine, s.Message ?? "");
            Assert.IsFalse(TitleScreen.ContinueRequested, "the request was used up");
            Assert.IsTrue(s.player.inputEnabled);
        }

        [UnityTest]
        public IEnumerator WatchOpeningReturnsToTheTitleAndChangesNothing()
        {
            PlayerPrefs.SetInt(JobBoard.SaveKey, 3);
            OpeningVideo.SetUrlOverride(StandInPath());
            Time.timeScale = 1.3f;
            yield return Title();
            Assert.IsTrue(T.PressWatchOpening());
            Assert.AreEqual(TitleScreen.Mode.Watching, T.Current);
            Assert.IsTrue(OpeningVideo.Blocking, "the clip is showing");
            Assert.AreEqual(0f, Time.timeScale, 0.001f, "held while it plays");
            Assert.IsFalse(T.PressNewGame(), "the menu is out of reach while it plays");
            OpeningVideo.Instance.Skip();
            Assert.IsFalse(OpeningVideo.Blocking);
            Assert.AreEqual(TitleScreen.Mode.Menu, T.Current, "back at the title");
            Assert.AreEqual(1.3f, Time.timeScale, 0.001f, "the clock is put back");
            Assert.AreEqual(3, PlayerPrefs.GetInt(JobBoard.SaveKey), "the save is untouched");
            Assert.IsNull(loaded, "no game was loaded");
            Assert.IsFalse(TitleScreen.ContinueRequested);
            Assert.IsTrue(T.PressWatchOpening(), "and it can be watched again");
            OpeningVideo.Instance.NotifyEnded();
            Assert.AreEqual(TitleScreen.Mode.Menu, T.Current);
        }

        [UnityTest]
        public IEnumerator WatchOpeningWithNoClipStaysOnTheTitle()
        {
            OpeningVideo.SetUrlOverride(GonePath());
            yield return Title();
            Assert.IsFalse(T.PressWatchOpening());
            Assert.AreEqual(TitleScreen.Mode.Menu, T.Current);
            Assert.IsFalse(OpeningVideo.Blocking);
        }
    }
}
