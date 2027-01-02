// Matthew, Jan 1, build 5d41976: on the detective's first job the traffic drove into him, USE put him in somebody's car
// instead of on the clue, and then the police arrested him.
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class DetectiveDutyTests
    {
        static readonly Action<string> RealLoader = TitleScreen.Loader;

        [SetUp] public void Begin()
        {
            SaveGame.Wipe(); SideHustles.AutoStart = false; StreetCalls.AutoStart = false; BlockLife.AutoStart = false; TrafficFlow.AutoStart = false; MuggerOpening.AutoStart = false;
            TitleScreen.Loader = n => SceneManager.LoadScene(n); ShiftDirector.SpawnBodies = true;
        }

        [TearDown] public void End()
        {
            if (StoryCard.Instance != null) UnityEngine.Object.DestroyImmediate(StoryCard.Instance.gameObject);
            ShiftDirector.SpawnBodies = false; TitleScreen.Loader = RealLoader; SaveGame.Wipe(); Time.timeScale = 1f;
        }

        static float Off(float v, float[] lines) => lines.Min(l => Mathf.Abs(v - l));

        [UnityTest, Timeout(300000)]
        public IEnumerator USEWorksTheSceneAndNobodyArrestsTheDetective()
        {
            Assert.IsTrue(BadgeStory.StartNew(false)); BadgeStory.Save.Chapter = 2; Assert.IsTrue(BadgeStory.Resume()); yield return null; yield return null;
            var s = GameSession.Instance; var d = s.GetComponent<ShiftDirector>(); var user = s.player.GetComponent<VehicleUser>(); CrimeScene scene = null; float t = 0f;
            Assert.IsTrue(PlayingShift.Law(), "on duty");
            while ((scene == null || StoryCard.Showing) && t < 20f) { if (StoryCard.Showing) StoryCard.Instance.Press(); scene = (CrimeScene)typeof(ShiftDirector).GetField("scene", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(d); t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(scene, "a scene to work"); var c = scene.Center;
            Assert.GreaterOrEqual(Mathf.Min(Off(c.x, s.streetX), Off(c.z, s.streetZ)), CrimeScene.OffStreet - 0.1f, "the tape is off the road");

            // a car right beside him at the tape: USE leaves it alone
            s.player.Teleport(c + new Vector3(0.5f, 0.2f, 0.5f), 0f); yield return null;
            var car = JobCar.Spawn(c, 8f); Assert.IsNotNull(car); car.stopped = true; car.routed = true; car.jackable = true; car.transform.position = s.player.transform.position + Vector3.right * 2.5f; yield return null; yield return null;
            int taken = Carjack.Count; user.scriptUse = true; yield return null; yield return null;
            Assert.IsNull(user.Car, "he is not in the car"); Assert.AreEqual(taken, Carjack.Count);

            // away from the scene he still does not pull people out of their cars
            s.player.Teleport(c + new Vector3(0f, 0.2f, StreetEmpire.Sim.Jobs.SceneSetup.TapeRadius + 30f), 0f); yield return null; car.transform.position = s.player.transform.position + Vector3.right * 2f; yield return null; yield return null;
            foreach (var other in UnityEngine.Object.FindObjectsByType<StreetEmpire.Vehicles.CarController>(FindObjectsSortMode.None)) if ((other.transform.position - s.player.transform.position).sqrMagnitude < 64f) UnityEngine.Object.Destroy(other.gameObject);
            yield return null; user.scriptUse = true; yield return null; yield return null;
            Assert.AreEqual(taken, Carjack.Count, "nobody is pulled out of a car on duty");

            s.AddHeat(50f); Assert.AreEqual(0, s.Stars, "no heat on duty"); s.heat = 50f; yield return null; yield return null; Assert.AreEqual(0f, s.heat, "nor any he brought along"); Assert.AreEqual(0, s.Busts);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TrafficStopsForTheTapeAndForAPersonInTheRoad()
        {
            SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var s = GameSession.Instance; var p = s.player.transform.position; float x = s.streetX.OrderBy(v => Mathf.Abs(v - p.x)).First(); JobCar car = null;
            for (int i = 0; i < 12 && car == null; i++) { car = JobCar.Spawn(new Vector3(x, 0f, p.z + i * 7f), 8f); yield return null; }
            Assert.IsNotNull(car, "a traffic car"); car.obeyLights = true; yield return null; s.player.Teleport(car.transform.position - car.transform.forward * 60f, 0f);
            var at = car.transform.position + car.transform.forward * 22f;
            var tape = CrimeScene.Stage(new Incident { Id = 9001, Kind = IncidentKind.StolenCar, Seed = 3, X = at.x, Z = at.z }, null, null); float near = float.MaxValue, t = 0f;
            while (t < 12f) { near = Mathf.Min(near, Vector3.Distance(new Vector3(car.transform.position.x, 0f, car.transform.position.z), new Vector3(tape.Center.x, 0f, tape.Center.z))); t += Time.deltaTime; yield return null; }
            Assert.Greater(near, StreetEmpire.Sim.Jobs.SceneSetup.TapeRadius, "it never drives through the tape"); Assert.Greater(car.HeldByTape, 2f, "it stands and waits");

            // the tape comes down with him standing in the lane: longer than it used to have patience for
            UnityEngine.Object.Destroy(tape.gameObject); s.player.Teleport(car.transform.position + car.transform.forward * 6.5f + Vector3.up * 0.1f, 0f); yield return null; near = float.MaxValue; t = 0f;
            while (t < 10f) { near = Mathf.Min(near, Vector3.Distance(car.transform.position, s.player.transform.position)); t += Time.deltaTime; yield return null; }
            Assert.Greater(near, 4f, "it does not push through a person"); UnityEngine.Object.Destroy(car.gameObject);
        }
    }
}
