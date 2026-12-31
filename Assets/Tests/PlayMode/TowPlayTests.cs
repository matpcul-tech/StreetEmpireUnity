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

        /// <summary>Its nose is behind the truck, not in it.</summary>
        static void Clear(CarController truck, CarController car)
        {
            var t = truck.GetComponent<BoxCollider>(); var c = car.GetComponent<BoxCollider>(); float back = t.center.z - t.size.z * 0.5f;
            foreach (float s in new[] { -0.4f, 0f, 0.4f }) { var nose = truck.transform.InverseTransformPoint(car.transform.TransformPoint(c.center + new Vector3(c.size.x * s, 0f, c.size.z * 0.5f))); Assert.Less(nose.z, back + 0.35f, "the towed car's nose stays out of the truck"); }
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

                // the call: the map takes him to the truck first
                for (t = 0f; t < 12f && !ShiftBoard.Label.StartsWith("TOW"); t += Time.deltaTime) yield return null;
                Assert.IsTrue(ShiftBoard.Label.StartsWith("TOW"), "a tow call: " + ShiftBoard.Label + ", " + ShiftBoard.Prompt);
                var truck = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).First(c => c.name == "Tow truck");
                StandBeside(motor, truck); yield return null; yield return null; user.scriptUse = true; yield return null; yield return null;
                Assert.AreSame(truck, user.Car, "in the tow truck"); Assert.AreEqual("TOW", ShiftBoard.Label, ShiftBoard.Prompt);
                for (int i = 0; i < 30; i++) yield return null;
                var goal = ShiftBoard.Point; var way = JobRoute.Way;
                Assert.Greater(way.Count, 1, "the way to the call is on the map"); Assert.Less(Vector2.Distance(new Vector2(way[way.Count - 1].x, way[way.Count - 1].z), new Vector2(goal.x, goal.z)), 25f, "and it ends there");
                Assert.IsNull(GameObject.Find("Objective Marker"), "and no floating marker"); Assert.IsNull(GameObject.Find("Route Line"), "nor a line on the road");

                var broken = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).Where(c => c != truck).OrderBy(c => (c.transform.position - goal).sqrMagnitude).First();
                // no other tow truck standing by it (Matthew, Dec 30)
                var others = Object.FindObjectsByType<StreetEmpire.City.PropMarker>(FindObjectsSortMode.None).Where(m => m.model == "tow-truck").Select(m => m.transform.position).ToList();
                foreach (var o in others) Assert.Greater(Vector3.Distance(o, broken.transform.position), ShiftDirector.TowClear - 1f, "another tow truck by the car he is sent for");
                Assert.AreEqual(1, Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).Count(c => c.name == "Tow truck"), "one tow truck of his");
                truck.Place(broken.transform.position + broken.transform.forward * 9f, broken.transform.eulerAngles.y); truck.state.v = 0f;
                yield return null; yield return null; user.scriptUse = true; yield return null; yield return null;
                Assert.IsNull(user.Car, "out of the truck"); StandBeside(motor, broken); for (int i = 0; i < 10; i++) yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                played = false; for (t = 0f; t < 8f && !broken.hauled; t += Time.deltaTime) { yield return null; played |= JobStage.Active; }
                InputSystem.QueueStateEvent(pad, new GamepadState());
                Assert.IsTrue(broken.hauled, "hooked: " + ShiftBoard.Prompt); Assert.IsTrue(played, "the hook-up has its scene");
                for (t = 0f; t < 5f && JobStage.Active; t += Time.deltaTime) yield return null;
                Assert.IsFalse(JobStage.Active, "the scene let go");
                // a chop shop order due now waits for the drop: it used to leave the car standing and the truck went through it
                ChopShop.NextCrewDrop = 0f; for (int i = 0; i < 10; i++) yield return null;
                Assert.IsFalse(ChopShop.Has, "no order in the middle of a tow"); Assert.IsNotNull(truck.GetComponentInChildren<WheelLift>(), "the wheel arm is on the truck");
                Assert.Greater(-Mathf.DeltaAngle(0f, broken.transform.eulerAngles.x), 3f, "its nose is up on the arm"); Clear(truck, broken);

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
                // out on open street, not nose to tail at the curb where the call was
                var s = GameSession.Instance; Assert.IsTrue(s.SpawnPoint(out var open, 20f, 90f, 7f), "open street");
                bool alongZ = s.streetX.Any(x => Mathf.Abs(x - open.x) < 0.5f); truck.Place(open, alongZ ? 0f : 90f); for (int i = 0; i < 20; i++) yield return null;
                for (t = 0f; t < 10f && JobCutscene.Blocking; t += Time.deltaTime) yield return null;
                Assert.IsFalse(JobCutscene.Blocking, "nothing holds the truck");
                Vector3 began = truck.transform.position, towedFrom = broken.transform.position; truck.scriptThrottle = 1f; var last = broken.transform.position; float top = 0f, far = 0f;
                for (t = 0f; t < 3f; t += Time.deltaTime)
                {
                    yield return null; float went = (broken.transform.position - last).magnitude / Mathf.Max(1e-3f, Time.deltaTime); last = broken.transform.position;
                    Clear(truck, broken);
                    if (t > 0.5f) top = Mathf.Max(top, went); far = Mathf.Max(far, Vector3.Distance(broken.transform.position, truck.transform.position));
                }
                truck.scriptThrottle = null; float went3 = Vector3.Distance(began, truck.transform.position), came = Vector3.Distance(towedFrom, broken.transform.position);
                Debug.Log($"[Tow] truck went {went3:F1} m, the car {came:F1} m at up to {top:F1} m/s, {far:F1} m behind at most");
                Assert.Greater(went3, 8f, "the truck drives with it on"); Assert.Greater(came, 6f, "and it comes along"); Assert.Greater(Vector3.Dot(truck.transform.position - broken.transform.position, truck.transform.forward), 3f, "behind the truck");
                Assert.Less(top, 60f, "it does not shoot off"); Assert.Less(far, 16f, "it stays on the hitch");

                Assert.IsTrue(ChopShop.FixBay(out var bay)); truck.Place(bay, truck.transform.eulerAngles.y); truck.state.v = 0f;
                for (t = 0f; t < 4f && broken.hauled; t += Time.deltaTime) { truck.state.v = 0f; yield return null; }
                Assert.IsFalse(broken.hauled, "dropped in the bay: " + ShiftBoard.Prompt);
            }
            finally { InputSystem.RemoveDevice(pad); }
        }
    }
}
