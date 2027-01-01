// The Badge from the title screen: pick a side, play a chapter, change units, get to the ending.
using System;
using System.Collections;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Sim.Jobs;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class BadgeStoryTests
    {
        static readonly Action<string> RealLoader = TitleScreen.Loader;
        GameObject host; string loaded;

        [SetUp] public void Begin()
        {
            SaveGame.Wipe(); loaded = null;
            TitleScreen.Loader = n => loaded = n;
            SideHustles.AutoStart = false; StreetCalls.AutoStart = false; BlockLife.AutoStart = false; TrafficFlow.AutoStart = false;
        }

        [TearDown] public void End()
        {
            if (host != null) UnityEngine.Object.Destroy(host);
            if (StoryCard.Instance != null) UnityEngine.Object.DestroyImmediate(StoryCard.Instance.gameObject);
            TitleScreen.Loader = RealLoader; SaveGame.Wipe(); Time.timeScale = 1f; GameClock.Frozen = false;
        }

        static IEnumerator Card(float limit = 20f)
        {
            float until = Time.realtimeSinceStartup + limit;
            while (!StoryCard.Showing && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(StoryCard.Showing, "a card comes up");
            yield return new WaitForSecondsRealtime(StoryCard.EndingGuard + 0.2f);
        }

        [UnityTest]
        public IEnumerator PickingTheBadgeWipesTheSaveAndStartsOnPatrol()
        {
            PlayerPrefs.SetInt(JobBoard.SaveKey, 3);
            host = new GameObject("Title Test"); var t = host.AddComponent<TitleScreen>(); yield return null;
            Assert.IsTrue(t.PressNewGame()); Assert.IsTrue(t.ConfirmYes());
            Assert.IsTrue(t.LeaveSides(), "back out of it"); Assert.AreEqual(3, PlayerPrefs.GetInt(JobBoard.SaveKey), "nothing is lost by looking");
            Assert.IsTrue(t.PressNewGame()); Assert.IsTrue(t.ConfirmYes());
            Assert.IsTrue(t.PickBadge(true));
            Assert.AreEqual(TitleScreen.GameScene, loaded);
            Assert.IsFalse(PlayerPrefs.HasKey(JobBoard.SaveKey));
            Assert.IsTrue(BadgeStory.Active); Assert.IsTrue(PlayingShift.IsPatrol());
            Assert.AreEqual("cop-rp-f-1", LookChoice.Slug);
            Assert.IsTrue(SaveGame.Exists(), "Continue has something to continue");
            OnlineArrival.Clear();
            Assert.IsFalse(BadgeStory.Active, "any other way in is not the story");
        }

        [UnityTest]
        public IEnumerator AChapterRunsFromItsBriefToTheNextUnit()
        {
            TitleScreen.Loader = n => SceneManager.LoadScene(n);
            Assert.IsTrue(BadgeStory.StartNew(false));
            var save = BadgeStory.Save; save.Chapter = 1; BadgeStory.Store();
            yield return null; yield return null;
            var s = GameSession.Instance; Assert.IsNotNull(s);
            yield return Card();
            StringAssert.Contains("FIRST ON SCENE", StoryCard.Instance.Title);
            Assert.AreEqual(0f, Time.timeScale, "the town waits for the brief"); Assert.IsFalse(s.player.inputEnabled);
            StoryCard.Instance.Press(); yield return null;
            Assert.AreEqual(1f, Time.timeScale); Assert.IsTrue(s.player.inputEnabled);
            StringAssert.Contains("Secure a scene  0/2", BadgeStory.Hud());
            BadgeStory.Note(JobVerb.Secure); BadgeStory.Note(JobVerb.Secure); BadgeStory.Note(JobVerb.Arrest);
            yield return Card();
            StringAssert.Contains("DETECTIVE", StoryCard.Instance.Button);
            StoryCard.Instance.Press(); yield return null; yield return null; yield return null;
            Assert.AreEqual(2, BadgeStory.Save.Chapter);
            Assert.AreEqual(ShiftIds.Investigator, PlayingShift.Role()); Assert.IsFalse(PlayingShift.IsPatrol(), "out of the uniform");
            Assert.AreNotSame(s, GameSession.Instance, "the city came up again in the coat");
            yield return Card();
            StringAssert.Contains("PLAIN CLOTHES", StoryCard.Instance.Title);
        }

        [UnityTest]
        public IEnumerator TheLastChapterEndsTheStory()
        {
            TitleScreen.Loader = n => SceneManager.LoadScene(n);
            Assert.IsTrue(BadgeStory.StartNew(false));
            BadgeStory.Save.Chapter = BadgeFile.Chapters.Length - 1; Assert.IsTrue(BadgeStory.Resume());
            yield return null; yield return null;
            Assert.AreEqual(ShiftIds.Swat, PlayingShift.Role());
            yield return Card(); StoryCard.Instance.Press(); yield return null;
            BadgeStory.Note(JobVerb.Raid); BadgeStory.Note(JobVerb.Raid);
            yield return Card(); StoryCard.Instance.Press(); yield return null;
            Assert.IsTrue(StoryCard.Showing && StoryCard.Instance.Ending, "the ending");
            Assert.IsTrue(BadgeFile.Finished(BadgeStory.Save));
            yield return new WaitForSecondsRealtime(StoryCard.EndingGuard + 0.2f);
            StoryCard.Instance.Press(); yield return null;
            Assert.IsFalse(StoryCard.Showing); Assert.IsFalse(GameClock.Frozen, "the clock runs again");
            Assert.IsTrue(GameSession.Instance.player.inputEnabled, "and he can keep playing");
            StringAssert.Contains("CASE CLOSED", BadgeStory.StatusLine());
        }

        [UnityTest]
        public IEnumerator UncsLastJobEndsTheStreet()
        {
            MuggerOpening.AutoStart = false; StoryEnding.Allow = true;
            SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            StoryEnding.Street(JobBoard.Instance);
            yield return Card();
            Assert.IsTrue(StoryCard.Instance.Ending);
            StringAssert.Contains("Blocks held", StoryCard.Instance.Body);
            StoryCard.Instance.Press(); yield return null;
            Assert.IsTrue(GameSession.Instance.player.inputEnabled);
        }
    }
}
