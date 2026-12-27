// Entering and leaving a parked car, including a non target car, keeps the body and the player on the road.
using System.Collections;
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
    public class VehicleGroundTests
    {
        [UnityTest]
        public IEnumerator EnterAndExitStayOnTheRoad()
        {
            MuggerOpening.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var player = Object.FindFirstObjectByType<PlayerMotor>();
            var user = player.GetComponent<VehicleUser>();
            PropMarker mark = null;
            foreach (var m in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None))
                if (m.kind == "parked car" && m.model == "coupe") { mark = m; break; }
            if (mark == null)
                foreach (var m in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None))
                    if (ParkedCars.Drivable(m) && !ParkedCars.IsBike(m.model)) { mark = m; break; }
            Assert.IsNotNull(mark, "a parked car");
            var side = mark.GetComponent<BoxCollider>();
            player.Teleport(RoadGround.Stand(mark.transform.position + mark.transform.right * (side.size.x * 0.5f + 1.2f)), 0f);
            yield return null;
            Assert.IsTrue(user.TryEnter(), "entered the parked car");
            Assert.IsNotNull(user.Car);
            for (int i = 0; i < 20; i++) yield return new WaitForFixedUpdate();
            float road = RoadGround.Height(user.Car.transform.position, user.Car.transform);
            Assert.GreaterOrEqual(user.Car.transform.position.y, road - 0.05f, "the car stays on the road");
            Assert.GreaterOrEqual(user.Car.transform.position.y, RoadGround.StreetY - 0.01f);
            user.Car.transform.position = user.Car.transform.position + Vector3.down * 6f;
            for (int i = 0; i < 8; i++) yield return new WaitForFixedUpdate();
            Assert.GreaterOrEqual(user.Car.transform.position.y, RoadGround.StreetY - 0.01f, "a car dropped below the road is recovered");
            user.Exit();
            yield return null; yield return null;
            float stand = RoadGround.Height(player.transform.position, player.transform);
            Assert.GreaterOrEqual(player.transform.position.y, stand - 0.05f, "the player stands on the road after exit");
            Assert.IsFalse(RoadGround.Below(player.transform.position, player.transform));
        }

        [UnityTest]
        public IEnumerator JobClearanceKeepsTheDoorOpen()
        {
            MuggerOpening.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            int checkedCars = 0, blocked = 0;
            foreach (var m in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None))
            {
                if (!ParkedCars.Drivable(m) || ParkedCars.IsBike(m.model) || ParkedCars.IsBig(m.model)) continue;
                checkedCars++;
                if (!JobVehicleSpot.Clear(m)) blocked++;
                if (checkedCars >= 12) break;
            }
            Assert.Greater(checkedCars, 0, "parked cars to audit");
            var open = 0;
            foreach (var m in Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None))
                if (ParkedCars.Drivable(m) && !ParkedCars.IsBike(m.model) && JobVehicleSpot.Clear(m)) open++;
            Assert.Greater(open, 0, "at least one parked car has chassis and door clearance");
        }
    }
}
