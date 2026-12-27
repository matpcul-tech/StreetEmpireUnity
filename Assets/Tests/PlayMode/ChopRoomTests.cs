// The chop shop in 3D: a real parked car cut into its parts, and the mechanic walking round it with the grinder until
// only the shell is left.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class ChopRoomTests
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator TheMechanicCutsTheCarDownInTheShop()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var s = GameSession.Instance; var player = s.player; var cam = Camera.main;
            var brain = cam.GetComponent<CinemachineBrain>(); float far = cam.farClipPlane;
            var mark = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None)
                .First(m => ParkedCars.Drivable(m) && !ParkedCars.IsBike(m.model) && !ParkedCars.IsBig(m.model));
            string model = mark.model;
            var car = ParkedCars.Take(mark);
            Assert.IsNotNull(car, "a car to chop");
            Vector3 stood = player.transform.position;

            ChopScene.Open(car, model, player);
            var room = ChopScene.Room;
            Assert.IsNotNull(room, model + " can be cut (its mesh reads)");
            foreach (int part in new[] { CarCut.LeftDoor, CarCut.RightDoor, CarCut.Hood, CarCut.Shell })
                Assert.AreEqual(1, room.Car.Pieces.Count(p => p.Part == part), model + " part " + part);
            Assert.AreEqual(4, room.Car.Pieces.Count(p => p.Part == CarCut.Wheels), model + " has four wheels to take");
            Assert.IsNotNull(room.Mechanic, "the mechanic is in the shop");
            Assert.IsTrue(room.Mechanic.isHuman, "on his own rig");

            var work = new ChopWork(); float t = 0f; bool checkedTool = false;
            while (!work.Complete && t < 60f)
            {
                float dt = Time.deltaTime; t += dt;
                bool ready = ChopScene.Step(dt, Vector2.zero, true, work.Hold / ChopWork.HoldPart, work.Done, out int near);
                if (!room.RolledIn) Assert.IsFalse(ready, "no cutting before the car is in");
                work.Tick(dt, near, ready);
                ChopScene.Draw(ChopWork.Parts, work.Done, near, work.Hold / ChopWork.HoldPart, "test");
                yield return null;
                if (ready && work.Hold > 1.2f && !checkedTool)
                {
                    checkedTool = true;
                    Assert.IsTrue(room.Cutting, "the grinder runs");
                    Assert.Less(Vector3.Distance(room.ToolTip, room.CutPoint), 0.35f, "the grinder is on the cut");
                    Assert.Less(cam.transform.position.y, -ChopRoom.Depth + ChopRoom.WallHeight, "the camera is in the shop");
                    var seen = cam.WorldToViewportPoint(room.Mechanic.GetBoneTransform(HumanBodyBones.Chest).position);
                    Assert.IsTrue(seen.z > 0f && seen.x > 0f && seen.x < 1f && seen.y > 0f && seen.y < 1f, "he is in the picture " + seen);
                }
            }
            Assert.IsTrue(work.Complete, "every part came off in " + t.ToString("0") + " s");
            Assert.IsTrue(checkedTool, "the cut was looked at");
            ChopScene.Finish(ChopWork.Parts, work.Done);
            yield return null;
            Assert.IsTrue(room.Finished, "the last look at the shell");
            Assert.Less(Vector3.Distance(stood, player.transform.position), 3f, "his own body stays in town");

            ChopScene.Close();
            yield return null; yield return null;
            Assert.IsFalse(ChopScene.Active, "back on the street");
            Assert.IsNull(GameObject.Find("Chop Shop Room"), "the shop is gone");
            Assert.IsTrue(brain == null || brain.enabled, "the street camera is back");
            Assert.Greater(cam.farClipPlane, 100f, "and sees far again (was " + far + ")");
            Object.Destroy(car.gameObject);
        }
    }
}
