// Matthew, Dec 30, build v76z75: "I can speed right through the exterior wall and into the downtown in a car", "cars drive to the
// wall and then uturn", "car are still making weird wide turns", "if you get in the convertible car you disappear".
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class EdgeAndTrafficTests
    {
        [TearDown] public void Reset() { Time.timeScale = 1f; }

        static IEnumerator Town() { Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside"); yield return null; yield return null; }

        [UnityTest, Timeout(300000)]
        public IEnumerator ACarStopsAtTheEdgeOfTown()
        {
            yield return Town();
            var s = GameSession.Instance; var walls = Object.FindObjectsByType<TownEdge>(FindObjectsSortMode.None); Assert.AreEqual(4, walls.Length, "a wall on each side");
            var car = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).First(c => c.name == "Sedan"); car.hasDriver = true; car.scriptSteer = 0f;
            float mx = s.streetX.OrderBy(x => Mathf.Abs(x)).First(), mz = s.streetZ.OrderBy(z => Mathf.Abs(z)).First();
            foreach (var w in walls)
            {
                // straight out along a street, as fast as anything in the game goes
                var b = w.GetComponent<BoxCollider>().bounds; bool side = b.size.x < b.size.z; float sign = Mathf.Sign(side ? b.center.x : b.center.z), face = side ? (sign > 0f ? b.min.x : b.max.x) : (sign > 0f ? b.min.z : b.max.z);
                car.hp = 5000f; car.Place(side ? new Vector3(face - sign * 22f, 0f, mz) : new Vector3(mx, 0f, face - sign * 22f), side ? sign * 90f : sign > 0f ? 0f : 180f); car.state.v = 42f; car.scriptThrottle = 1f; Physics.SyncTransforms();
                float most = 0f;
                for (int i = 0; i < 200; i++) { yield return new WaitForFixedUpdate(); most = Mathf.Max(most, ((side ? car.transform.position.x : car.transform.position.z) - face) * sign); }
                Assert.Less(most, 0.1f, w.name + ": no part of the way through"); Assert.Greater(((side ? car.transform.position.x : car.transform.position.z) - face) * sign, -30f, w.name + ": it did get there");
            }
            car.hasDriver = false; car.scriptThrottle = null; car.scriptSteer = null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TrafficTurnsBeforeTheEdgeAndKeepsToItsLane()
        {
            yield return Town();
            var s = GameSession.Instance; var player = s.player; player.enabled = false;
            var cars = new System.Collections.Generic.List<JobCar>(); var random = Random.state; Random.InitState(7);
            // out near the edge on every side, where they used to drive on to the wall
            float x0 = s.streetX.Min(), x1 = s.streetX.Max(), z0 = s.streetZ.Min(), z1 = s.streetZ.Max(), xm = s.streetX.OrderBy(x => Mathf.Abs(x)).First(), zm = s.streetZ.OrderBy(z => Mathf.Abs(z)).First();
            foreach (var at in new[] { new Vector3(xm, 0f, z1 - 26f), new Vector3(xm, 0f, z0 + 26f), new Vector3(x1 - 26f, 0f, zm), new Vector3(x0 + 26f, 0f, zm), new Vector3(x1, 0f, zm + 26f), new Vector3(xm, 0f, z1 + 20f) })
            { var c = JobCar.Spawn(at, 9f); if (c != null) { c.obeyLights = true; cars.Add(c); } }
            Assert.GreaterOrEqual(cars.Count, 4, "cars out by the edge");
            yield return new WaitForSeconds(9f);   // one set down past the last crossing has come in by now
            var was = cars.Select(c => c.transform.position).ToArray(); var nose = cars.Select(c => c.transform.forward).ToArray(); int turns = 0, wide = 0, steps = 0; var round = new bool[cars.Count];
            Time.timeScale = 2f;
            for (float t = 0f; t < 70f; t += Time.deltaTime)
            {
                yield return null;
                for (int i = 0; i < cars.Count; i++)
                {
                    var c = cars[i]; var p = c.transform.position; var d = p - was[i]; d.y = 0f;
                    Assert.IsTrue(p.x > x0 - 6f && p.x < x1 + 6f && p.z > z0 - 6f && p.z < z1 + 6f, "inside the town's last streets, not out at the wall: " + p);
                    Assert.Greater(Vector3.Dot(nose[i], c.transform.forward), 0.5f, "never spun round on the spot");
                    if (c.Turning && !round[i]) turns++; round[i] = c.Turning;
                    // it goes where its nose points: sliding sideways through a corner was the wide turn
                    if (d.magnitude > 0.05f) { steps++; if (Vector3.Angle(d, c.transform.forward) > 25f) wide++; }
                    float line = Mathf.Min(s.streetX.Min(x => Mathf.Abs(x - p.x)), s.streetZ.Min(z => Mathf.Abs(z - p.z))); Assert.Less(line, 5.2f, "on the road, not up on the walk: " + p);
                    was[i] = p; nose[i] = c.transform.forward;
                }
            }
            Time.timeScale = 1f; Random.state = random; Debug.Log($"[EdgeAndTraffic] {turns} turns, {wide} of {steps} steps sideways");
            Assert.GreaterOrEqual(turns, 5, "they do turn"); Assert.Less(wide, steps * 0.02f, "they do not slide sideways");
            foreach (var c in cars) Object.Destroy(c.gameObject); player.enabled = true;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator HeSitsInTheConvertible()
        {
            yield return Town();
            var player = Object.FindFirstObjectByType<PlayerMotor>(); var user = player.GetComponent<VehicleUser>();
            var mark = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).FirstOrDefault(m => m.kind == "parked car" && m.model == OpenSeat.Kind); Assert.IsNotNull(mark, "a convertible at a curb");
            var car = ParkedCars.Take(mark); Assert.IsNotNull(car); player.Teleport(car.transform.position - car.transform.right * 2.2f, 0f); yield return null; user.Prefer(car); Assert.IsTrue(user.TryEnter()); Assert.AreSame(car, user.Car);
            for (int i = 0; i < 40; i++) yield return null;
            Assert.IsTrue(user.Open, "an open car"); Assert.IsTrue(player.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r => r.enabled), "he can be seen");
            var a = player.animator; Assert.Less(Vector3.Distance(a.GetBoneTransform(HumanBodyBones.Hips).position, car.transform.TransformPoint(OpenSeat.Hips)), 0.06f, "in the seat");
            foreach (bool left in new[] { true, false }) Assert.Less(Vector3.Distance(a.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position, OpenSeat.Grip(car.transform, left, car.state.steer)), 0.08f, "a hand on the wheel");
            user.Exit(); for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(user.Open); Assert.IsTrue(player.enabled, "and out again");
            // and a car with a roof still hides him
            var sedan = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).First(c => c.name == "Sedan"); player.Teleport(sedan.transform.position - sedan.transform.right * 2.2f, 0f); yield return null; user.Prefer(sedan); Assert.IsTrue(user.TryEnter()); yield return null;
            Assert.IsFalse(user.Open); Assert.IsFalse(player.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r => r.enabled), "hidden under a roof"); user.Exit();
        }
    }
}
