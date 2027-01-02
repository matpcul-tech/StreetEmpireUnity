// A whole case on the street: the clues go in the notebook, somebody is brought in, and the town answers to what he decides.
using System;
using System.Collections;
using System.Reflection;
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
    public class CaseDeskTests
    {
        static readonly Action<string> RealLoader = TitleScreen.Loader;

        [SetUp] public void Begin()
        {
            SaveGame.Wipe(); CaseMemory.Reset(); SideHustles.AutoStart = false; StreetCalls.AutoStart = false; OnlineArrival.Clear(); BlockLife.AutoStart = false; TrafficFlow.AutoStart = false; MuggerOpening.AutoStart = false;
            TitleScreen.Loader = n => SceneManager.LoadScene(n);
        }

        [TearDown] public void End()
        {
            if (StoryCard.Instance != null) UnityEngine.Object.DestroyImmediate(StoryCard.Instance.gameObject); if (CaseDesk.Instance != null) UnityEngine.Object.DestroyImmediate(CaseDesk.Instance.gameObject);
            ShiftDirector.SpawnBodies = false; OnlineArrival.Clear(); TitleScreen.Loader = RealLoader; SaveGame.Wipe(); CaseMemory.Reset(); ShiftGate.OnWarrant = false; Time.timeScale = 1f;
        }

        public static object Field(ShiftDirector d, string name) => typeof(ShiftDirector).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(d);

        /// <summary>One step of a case played right: bring in who the clues leave, answer by the notebook, and end it this way.</summary>
        public static void Solve(ShiftDirector d, int choice, int who = -1)
        {
            var desk = CaseDesk.Instance; if (desk != null && desk.Mode == CaseDesk.Calls) { desk.Take(desk.First); return; } var scene = (CrimeScene)Field(d, "scene"); var book = (CaseBook)Field(d, "book"); if (desk == null || scene == null) return;
            if (book == null) { desk.Back(); return; }
            if (desk.Mode == CaseDesk.Notes) { desk.Bring(who >= 0 ? who : scene.Setup.Culprit); return; }
            if (desk.Replying) { desk.Next(); return; }
            var t = book.Talk; if (t == null) return;
            if (t.State == CaseTalk.Verdict) { desk.Decide(true); return; }
            if (t.State == CaseTalk.Ending) { desk.Finish(choice); return; }
            if (t.Now == null) return;
            if (t.Now.Answer != Claim.Accuse) { desk.Answer(t.Now.Answer); return; }
            if (desk.Mode == CaseDesk.Talk) { desk.Answer(Claim.Accuse); return; }
            desk.Show(Array.FindIndex(scene.Setup.Items, i => i.Tag == t.Now.Proof));
        }

        /// <summary>Everything at the scene goes in the notebook, the way the shift does it.</summary>
        static IEnumerator WorkScene(ShiftDirector d, int leave = 0)
        {
            var s = GameSession.Instance; float until = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < until)
            {
                if (StoryCard.Showing) StoryCard.Instance.Press();
                var scene = (CrimeScene)Field(d, "scene"); var c = (CaseWork)Field(d, "playerCase");
                if (scene != null && !StoryCard.Showing) { if (c.Phase == 3) s.player.Teleport(scene.Center + Vector3.up * 0.2f, 0f); else if (c.Phase == 4 && scene.Work.Left > leave) { s.player.Teleport(scene.ItemPoint(scene.NextItem(s.player.transform.position)) + new Vector3(0.6f, 0.15f, 0f), 0f); typeof(ShiftDirector).GetField("sceneLatch", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(d, 2f); } else if (c.Phase == 4) yield break; }
                yield return null;
            }
            Assert.Fail("the scene was never worked: " + ShiftBoard.Prompt);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheRightNameGoesToTheCrewsDoor()
        {
            OnlineArrival.Set("Investigator", "", "Investigator", 150, Vector3.zero); SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var s = GameSession.Instance; var d = s.GetComponent<ShiftDirector>();
            yield return WorkScene(d, 2); var desk = CaseDesk.Instance; Assert.IsNotNull(desk); desk.OpenNotes(false); yield return null; yield return null;
            Assert.IsTrue(CaseDesk.Reading); Assert.AreEqual(0f, Time.timeScale, "the town waits while he reads"); Assert.IsFalse(s.player.inputEnabled); desk.Back(); yield return null; Assert.AreEqual(1f, Time.timeScale); Assert.IsTrue(s.player.inputEnabled);
            yield return WorkScene(d); var scene = (CrimeScene)Field(d, "scene"); float until = Time.realtimeSinceStartup + 20f; while (!CaseDesk.Showing && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(CaseDesk.Reading, "the notebook opens by itself once it is all in");
            desk.Cross((scene.Setup.Culprit + 1) % 3); Assert.IsTrue(((CaseBook)Field(d, "book")).Crossed[(scene.Setup.Culprit + 1) % 3]); float rep = s.rep, cash = s.cash;
            desk.Bring(scene.Setup.Culprit); for (int i = 0; i < 200; i++) yield return null; Assert.AreEqual(CaseDesk.Talk, desk.Mode, "nothing runs out while he thinks"); var talk = ((CaseBook)Field(d, "book")).Talk; Assert.AreEqual(CaseTalk.Patience, talk.Left);
            until = Time.realtimeSinceStartup + 30f; while (Field(d, "book") != null && Time.realtimeSinceStartup < until) { Solve(d, CaseTalk.Arrest); yield return null; }
            Assert.AreEqual(CaseTalk.Closed, talk.Outcome); Assert.Greater(s.rep, rep); Assert.Greater(s.cash, cash); Assert.AreEqual(StreetEmpire.Sim.Jobs.SceneSetup.TurfId(scene.Setup.Crew), (string)Field(d, "warrant")); Assert.AreEqual(5, ((CaseWork)Field(d, "playerCase")).Phase, "on to the door");
            yield return null; yield return null; Assert.IsTrue(ShiftGate.OnWarrant); StringAssert.Contains("Raid the ", ShiftBoard.Prompt); Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheWrongNameWalksAndTheCaseStaysOpen()
        {
            OnlineArrival.Set("Investigator", "", "Investigator", 150, Vector3.zero); SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var s = GameSession.Instance; var d = s.GetComponent<ShiftDirector>(); yield return WorkScene(d); var scene = (CrimeScene)Field(d, "scene"); var setup = scene.Setup; int wrong = (setup.Culprit + 1) % 3, items = setup.Items.Length;
            float until = Time.realtimeSinceStartup + 40f; var book = (CaseBook)Field(d, "book"); while (book.Misses == 0 && Time.realtimeSinceStartup < until) { if (CaseDesk.Showing) Solve(d, 0, wrong); yield return null; }
            Assert.AreEqual(1, book.Misses); Assert.AreEqual(1, CaseMemory.Heat(Suspects.All[setup.People[wrong]].Crew)); Assert.AreSame(scene, Field(d, "scene"), "the tape stays up"); Assert.AreEqual(items + 1, setup.Items.Length, "something new to find"); Assert.AreEqual(1, scene.Work.Left); Assert.IsFalse(book.Open(wrong));
            yield return WorkScene(d); until = Time.realtimeSinceStartup + 40f; while (Field(d, "book") != null && Time.realtimeSinceStartup < until) { if (CaseDesk.Showing) Solve(d, CaseTalk.MakeGood); yield return null; }
            Assert.IsNull(Field(d, "book"), "closed the second time"); Assert.AreEqual("", (string)Field(d, "warrant"), "no door for this one");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator LookCloserLightsWhatIsLeftAndEndsByItself()
        {
            OnlineArrival.Set("Investigator", "", "Investigator", 150, Vector3.zero); SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var s = GameSession.Instance; s.GetComponent<ShiftDirector>().enabled = false; var at = s.player.transform.position; var scene = CrimeScene.Stage(new Incident { Id = 91, Kind = IncidentKind.Robbery, Seed = 12, X = at.x + 4f, Z = at.z }, null, null); yield return null;
            int things = 0; for (int i = 0; i < scene.Items.Length; i++) if (scene.Setup.Items[i].Type == SceneItemType.Evidence) { Assert.IsNotNull(scene.Items[i].GetComponentInChildren<MeshFilter>(), scene.Setup.Items[i].Name + " lies there"); Assert.IsNull(scene.Items[i].GetComponent<MeshFilter>(), scene.Setup.Items[i].Name + " is a real thing, not the folded card"); things++; }
            Assert.AreEqual(3, things); int drawn = scene.Items[0].GetComponentsInChildren<MeshRenderer>().Length; scene.Work.Done[1] = true; scene.MarkDone(1); CaseVision.Look(scene); yield return null;
            Assert.IsTrue(CaseVision.On); Assert.AreEqual(scene.Items.Length - 1, CaseVision.Instance.Lit, "what he has already is not lit"); Assert.Greater(scene.Items[0].GetComponentsInChildren<MeshRenderer>().Length, drawn);
            float t = 0f; while (CaseVision.On && t < CaseVision.Seconds + 3f) { t += Time.deltaTime; yield return null; }
            yield return null; Assert.IsFalse(CaseVision.On, "over by itself"); Assert.AreEqual(drawn, scene.Items[0].GetComponentsInChildren<MeshRenderer>().Length, "and the town is as it was"); UnityEngine.Object.Destroy(scene.gameObject);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator HePicksHisCallAndTheBoardEndsAtADoor()
        {
            ShiftDirector.SpawnBodies = true; OnlineArrival.Set("Investigator", "", "Investigator", 150, Vector3.zero); SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var s = GameSession.Instance; var d = s.GetComponent<ShiftDirector>(); float until = Time.realtimeSinceStartup + 40f; while ((CaseDesk.Instance == null || CaseDesk.Instance.Mode != CaseDesk.Calls) && Time.realtimeSinceStartup < until) yield return null;
            var desk = CaseDesk.Instance; Assert.IsNotNull(desk); Assert.AreEqual(CaseDesk.Calls, desk.Mode, "dispatch has two"); Assert.IsNull(Field(d, "scene"), "nothing is staged until he picks"); Assert.AreNotEqual(desk.First, desk.Second); Assert.AreEqual(0f, Time.timeScale);
            int took = desk.First; desk.Take(took); until = Time.realtimeSinceStartup + 20f; while ((CrimeScene)Field(d, "scene") == null && Time.realtimeSinceStartup < until) yield return null;
            var scene = (CrimeScene)Field(d, "scene"); Assert.IsNotNull(scene); Assert.AreEqual(took, scene.Incident.Kind, "the one he took"); Assert.AreEqual(1f, Time.timeScale);

            // four closed cases later the door at the end of the lines is his to go through
            UnityEngine.Object.Destroy(scene.gameObject); typeof(ShiftDirector).GetField("scene", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(d, null); typeof(ShiftDirector).GetField("playerCase", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(d, null); typeof(ShiftDirector).GetField("callTaken", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(d, false);
            for (int i = 0; i < CaseMemory.Lines; i++) CaseMemory.Close(i % 2, 1 + i); until = Time.realtimeSinceStartup + 20f; while (desk.Mode != CaseDesk.Calls && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(CaseDesk.Calls, desk.Mode); desk.Take(-1); yield return null; yield return null; Assert.AreEqual("reds", (string)Field(d, "warrant")); Assert.AreEqual(5, ((CaseWork)Field(d, "playerCase")).Phase); Assert.IsTrue((bool)Field(d, "bigOne"));
            int rep = s.rep; typeof(ShiftDirector).GetMethod("FinishBigOne", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(d, new object[] { "Red Kings" }); Assert.AreEqual(rep + 10, s.rep); Assert.AreEqual(0, CaseMemory.Board.Count); Assert.AreEqual(1, CaseMemory.Bosses);
        }
    }
}
