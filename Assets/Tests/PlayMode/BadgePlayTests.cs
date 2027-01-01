// The police story's work, played: a bot goes where the map points and works the Use button, the way a player does. A case
// from the tape to the right name, a raid with a hostage (one cuffed on the floor, one chased, nobody hit), and two calls.
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    // Left out of the full run like the photo classes: each test fills a whole town with people, and three of them took the
    // test machine's memory and the machine with it (Jan 1). Run one at a time by name after touching the police shifts.
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class BadgePlayTests
    {
        static readonly Action<string> RealLoader = TitleScreen.Loader;

        [SetUp] public void Begin()
        {
            SaveGame.Wipe(); SideHustles.AutoStart = false; StreetCalls.AutoStart = false; BlockLife.AutoStart = false;
            TitleScreen.Loader = n => SceneManager.LoadScene(n); ShiftDirector.SpawnBodies = true;
        }

        [TearDown] public void End()
        {
            if (StoryCard.Instance != null) UnityEngine.Object.DestroyImmediate(StoryCard.Instance.gameObject);
            ShiftDirector.SpawnBodies = false; TitleScreen.Loader = RealLoader; SaveGame.Wipe(); Time.timeScale = 1f;
        }

        static object Field(ShiftDirector d, string name) => typeof(ShiftDirector).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(d);

        IEnumerator Play(int chapter, Func<bool> done, float limit)
        {
            Assert.IsTrue(BadgeStory.StartNew(false)); BadgeStory.Save.Chapter = chapter; Assert.IsTrue(BadgeStory.Resume());
            yield return null; yield return null;
            var s = GameSession.Instance; var d = s.GetComponent<ShiftDirector>();
            var pad = InputSystem.AddDevice<Gamepad>(); bool down = false; float held = 0f, t = 0f; string last = "";
            try
            {
                float until = Time.realtimeSinceStartup + limit;
                while (!done() && Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    if (StoryCard.Showing) { StoryCard.Instance.Press(); continue; }
                    t += Time.deltaTime; held += Time.deltaTime;
                    if (ShiftBoard.Prompt != last) { last = ShiftBoard.Prompt; Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[BadgeBot] {0}s {1} | {2}", t.ToString("0.0"), last, s.Message); }
                    var accuse = (Accusation)Field(d, "accuse"); bool press;
                    if (accuse != null) { var scene = (CrimeScene)Field(d, "scene"); press = scene != null && accuse.ShowingName == scene.Setup.Crew; if (press && down && held > 0.3f) press = false; }
                    else press = down ? held < 1.9f : held > 0.15f;
                    if (press != down) { down = press; held = 0f; InputSystem.QueueStateEvent(pad, down ? new GamepadState().WithButton(GamepadButton.North) : new GamepadState()); }
                    if (!ShiftBoard.HasJob || JobStage.Active) continue;
                    var to = ShiftBoard.Point - s.player.transform.position; to.y = 0f;
                    if (to.magnitude > 1.6f) s.player.Teleport(new Vector3(ShiftBoard.Point.x, 0f, ShiftBoard.Point.z) - to.normalized * 0.9f + Vector3.up * 0.15f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                }
                Assert.IsTrue(done(), "not finished after " + t.ToString("0") + " s of play: " + BadgeStory.Hud() + " | " + ShiftBoard.Prompt + " | " + s.Message);
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ARaidIsArrestsAndARescue()
        {
            yield return Play(5, () => BadgeFile.Complete(BadgeStory.Save), 170f);
            Assert.AreEqual(1, BadgeStory.Save.Rescued); Assert.AreEqual(1, BadgeStory.Save.Raids);
            Assert.GreaterOrEqual(BadgeStory.Save.Arrests, 1, "cuffed, not knocked out");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ACaseGoesFromTheTapeToTheRightName()
        {
            yield return Play(2, () => BadgeFile.Complete(BadgeStory.Save), 170f);
            Assert.AreEqual(1, BadgeStory.Save.Solved);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ACallComesInWhenTheChapterNeedsOne()
        {
            yield return Play(1, () => BadgeStory.Save.C0 >= 2, 170f);
        }
    }
}
