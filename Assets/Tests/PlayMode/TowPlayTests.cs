// The tow call from end to end (Matthew, Dec 28: "I went to hookup a car with the tow truck and I went in the car and the
// car drove backwards at a extreamly fast pace"). Use had put him in the broken-down car on the hook, and the game towed
// that car behind itself. Here he hooks it, presses Use where he stands, and only ever ends up in the truck.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.UI;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class TowPlayTests
    {
        [TearDown]
        public void End() { ShiftDirector.SpawnBodies = false; ChopShop.NextCrewDrop = 0f; OnlineArrival.Clear(); MuggerOpening.AutoStart = true; }

        static void StandBeside(PlayerMotor m, CarController c)
        {
            var b = c.GetComponent<BoxCollider>();
            m.Teleport(c.transform.TransformPoint(b.center) + c.transform.right * (b.size.x * 0.5f + 0.9f), 0f);
        }

        [UnityTest, Timeout(480000)]
        public IEnumerator HookItGetInTheTruckAndTowItToTheGarage()
        {
            MuggerOpening.AutoStart = false; OnlineArrival.Clear(); OnlineArrival.Set("Mechanic", "", "SHIFT", 150, Vector3.zero);
            SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var motor = Object.FindFirstObjectByType<PlayerMotor>(); var user = motor.GetComponent<VehicleUser>();
            CarController wreck = null;
            for (int i = 0; i < 600 && wreck == null; i++) { yield return null; wreck = Playtest29.Wreck(); }
            Assert.IsNotNull(wreck, "a first wreck"); StandBeside(motor, wreck);
            for (int i = 0; i < 20; i++) yield return null;
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                float t = 0f; bool played;
                while (t < 8f && wreck.hp < wreck.stats.hp) { yield return null; t += Time.deltaTime; }
                InputSystem.QueueStateEvent(pad, new GamepadState());
                Assert.AreEqual(wreck.stats.hp, wreck.hp, 0.01f, "the first repair");
                // the town's own people and cars, as in the game (the editor starts without them), and no chop shop order first
                ChopShop.NextCrewDrop = float.MaxValue; ShiftDirector.SpawnBodies = true;

                // the call: the marker and the line on the road take him to the truck first
                for (t = 0f; t < 12f && !ShiftBoard.Label.StartsWith("TOW"); t += Time.deltaTime) yield return null;
                Assert.IsTrue(ShiftBoard.Label.StartsWith("TOW"), "a tow call: " + ShiftBoard.Label + ", " + ShiftBoard.Prompt);
                var truck = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).First(c => c.name == "Tow truck");
                StandBeside(motor, truck); yield return null; yield return null; user.scriptUse = true; yield return null; yield return null;
                Assert.AreSame(truck, user.Car, "in the tow truck"); Assert.AreEqual("TOW", ShiftBoard.Label, ShiftBoard.Prompt);
                for (int i = 0; i < 30; i++) yield return null;
                var goal = ShiftBoard.Point; var way = RouteLine.Way;
                Assert.Greater(way.Count, 1, "a line on the road to the call"); Assert.Less(Vector2.Distance(new Vector2(way[way.Count - 1].x, way[way.Count - 1].z), new Vector2(goal.x, goal.z)), 25f, "and it ends there");
                Assert.IsTrue(RouteLine.Instance.Drawn, "drawn");

                var broken = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).Where(c => c != truck).OrderBy(c => (c.transform.position - goal).sqrMagnitude).First();
                truck.Place(broken.transform.position + broken.transform.forward * 9f, broken.transform.eulerAngles.y); truck.state.v = 0f;
                yield return null; yield return null; user.scriptUse = true; yield return null; yield return null;
                Assert.IsNull(user.Car, "out of the truck"); StandBeside(motor, broken); for (int i = 0; i < 10; i++) yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                played = false; for (t = 0f; t < 8f && !broken.hauled; t += Time.deltaTime) { yield return null; played |= JobStage.Active; }
                InputSystem.QueueStateEvent(pad, new GamepadState());
                Assert.IsTrue(broken.hauled, "hooked: " + ShiftBoard.Prompt); Assert.IsTrue(played, "the hook-up has its scene");
                for (t = 0f; t < 5f && JobStage.Active; t += Time.deltaTime) yield return null;
                Assert.IsFalse(JobStage.Active, "the scene let go");

                // Use beside the car on the hook: the truck or nothing, never that car
                StandBeside(motor, broken); yield return null; user.scriptUse = true; yield return null; yield return null;
                Assert.AreNotSame(broken, user.Car, "never in the car on the hook");
                if (user.Car != truck)
                {
                    if (user.Car != null) { user.scriptUse = true; yield return null; yield return null; }
                    StandBeside(motor, truck); yield return null; yield return null; user.scriptUse = true; yield return null; yield return null;
                }
                Assert.AreSame(truck, user.Car, "in the tow truck");

                // it follows the truck, and no faster than a car goes
                truck.scriptThrottle = 1f; var last = broken.transform.position; float top = 0f, far = 0f;
                for (t = 0f; t < 3f; t += Time.deltaTime)
                {
                    yield return null; float went = (broken.transform.position - last).magnitude / Mathf.Max(1e-3f, Time.deltaTime); last = broken.transform.position;
                    if (t > 0.5f) top = Mathf.Max(top, went); far = Mathf.Max(far, Vector3.Distance(broken.transform.position, truck.transform.position));
                }
                truck.scriptThrottle = null; Debug.Log($"[Tow] towed at up to {top:F1} m/s, {far:F1} m behind at most");
                Assert.Less(top, 60f, "it does not shoot off"); Assert.Less(far, 16f, "it stays on the hitch");

                Assert.IsTrue(ChopShop.FixBay(out var bay)); truck.Place(bay, truck.transform.eulerAngles.y); truck.state.v = 0f;
                for (t = 0f; t < 4f && broken.hauled; t += Time.deltaTime) { truck.state.v = 0f; yield return null; }
                Assert.IsFalse(broken.hauled, "dropped in the bay: " + ShiftBoard.Prompt);
            }
            finally { InputSystem.RemoveDevice(pad); }
        }
    }
}
