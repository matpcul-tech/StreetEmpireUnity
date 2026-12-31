// The chop shop in 3D: a real parked car cut into its parts, and the mechanic walking round it with the grinder until
// only the shell is left.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim.Data;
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
            // the executive sedan, whose long doors stopped coming off after the cars were rebuilt (Matthew, Dec 31); it used to be whichever car came first
            var marks = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None);
            var mark = marks.FirstOrDefault(m => ParkedCars.Drivable(m) && m.model == "luxury-sedan")
                ?? marks.First(m => ParkedCars.Drivable(m) && !ParkedCars.IsBike(m.model) && !ParkedCars.IsBig(m.model));
            string model = mark.model;
            var car = ParkedCars.Take(mark);
            Assert.IsNotNull(car, "a car to chop");
            Vector3 stood = player.transform.position;

            ChopScene.Open(car, model, player);
            var room = ChopScene.Room;
            Assert.IsNotNull(room, model + " can be cut (its mesh reads)");
            Assert.IsTrue(room.Plated, "the shop stands in its pictures");
            foreach (int part in new[] { CarCut.LeftDoor, CarCut.RightDoor, CarCut.Hood, CarCut.Shell })
                Assert.AreEqual(1, room.Car.Pieces.Count(p => p.Part == part), model + " part " + part);
            Assert.AreEqual(4, room.Car.Pieces.Count(p => p.Part == CarCut.Wheels), model + " has four wheels to take");
            Assert.IsNotNull(room.Mechanic, "the mechanic is in the shop");
            Assert.IsTrue(room.Mechanic.isHuman, "on his own rig");

            var work = new ChopWork(); float t = 0f; bool checkedTool = false; int carried = 0; bool had = false, swung = false; int wheels = 0, most = 0; var sides = new System.Collections.Generic.HashSet<(bool, bool)>();
            while (!work.Complete && t < 110f)
            {
                float dt = Time.deltaTime; t += dt;
                bool ready = ChopScene.Step(dt, Vector2.zero, true, work.Share, work.Done, work.WheelsOff, out int near);
                if (!room.RolledIn) Assert.IsFalse(ready, "no cutting before the car is in");
                work.Tick(dt, near, ready);
                ChopScene.Draw(ChopWork.Parts, work.Done, near, work.Share, "test", work.WheelsOff);
                yield return null;
                most = Mathf.Max(most, room.WheelsOff - wheels); wheels = room.WheelsOff;
                if (near == CarCut.Wheels && ready) sides.Add((room.MechanicAt.x > 0f, room.MechanicAt.z > 0f));
                if (room.Carrying && !had) { carried++; Assert.IsFalse(ready, "no work with his arms full"); }
                had = room.Carrying; var hinge = GameObject.Find("Door hinge"); if (hinge != null && Quaternion.Angle(Quaternion.identity, hinge.transform.localRotation) > 60f) swung = true;
                if (ready && work.Hold > 1.2f && room.OnABolt && !checkedTool)
                {
                    checkedTool = true;
                    Assert.IsTrue(room.Cutting, "the wrench runs");
                    Assert.Less(Vector3.Distance(room.ToolTip, room.CutPoint), 0.35f, "the wrench is on the bolt");
                    Assert.Less(cam.transform.position.y, -ChopRoom.Depth + ChopRoom.WallHeight, "the camera is in the shop");
                    var seen = cam.WorldToViewportPoint(room.Mechanic.GetBoneTransform(HumanBodyBones.Chest).position);
                    Assert.IsTrue(seen.z > 0f && seen.x > 0f && seen.x < 1f && seen.y > 0f && seen.y < 1f, "he is in the picture " + seen);
                }
            }
            Assert.IsTrue(work.Complete, "every part came off in " + t.ToString("0") + " s");
            Assert.AreEqual(1, most, "the wheels come off one at a time");
            Assert.AreEqual(4, sides.Count, "he goes round to each wheel");
            Assert.IsNull(GameObject.Find("Stripped wheels"), "no parts left on the street");
            Assert.IsTrue(checkedTool, "the wrench was looked at"); Assert.IsTrue(swung, "a door is opened before it comes off"); Assert.GreaterOrEqual(carried, 6, "he carries the parts to the wall");
            Assert.IsNull(GameObject.Find("Cut seam"), "no line drawn on the car");
            ChopScene.Finish(ChopWork.Parts, work.Done);
            yield return null;
            Assert.IsTrue(room.Finished, "the last look at the shell"); Assert.IsNotNull(GameObject.Find("V8 motor"), "the motor shows with the hood off");
            Assert.Less(Vector3.Distance(stood, player.transform.position), 3f, "his own body stays in town");

            ChopScene.Close();
            yield return null; yield return null;
            Assert.IsFalse(ChopScene.Active, "back on the street");
            Assert.IsNull(GameObject.Find("Chop Shop Room"), "the shop is gone");
            Assert.IsTrue(brain == null || brain.enabled, "the street camera is back");
            Assert.Greater(cam.farClipPlane, 100f, "and sees far again (was " + far + ")");
            Object.Destroy(car.gameObject);
        }
    
        // Every everyday car, and the luxury cars built the same way: each door, the hood and all four wheels have to come off.
        static readonly string[] StrippableCars =
        {
            "luxury-sedan", "sedan", "sedan-clean", "coupe", "hatchback", "lowrider", "minivan", "pickup", "suv", "van", "limo", "police", "taxi",
            "supercar-wedge", "supercar-gt", "supercar-hyper", "luxury-coupe", "luxury-convertible", "luxury-suv",
        };

        static PropBatch BodyOf(string kind)
        {
            var inst = Object.FindFirstObjectByType<PropInstancer>();
            if (inst == null || inst.batches == null) return null;
            foreach (var b in inst.batches)
                if (b != null && b.lod0 != null && b.name != null && b.name.Split('@', '#')[0] == "car-" + kind) return b;
            return null;
        }

        static CarController CarOf(string kind, PropBatch b, Vector3 at)
        {
            var go = new GameObject("Chop test " + kind);
            go.transform.position = at;
            var model = new GameObject("Model"); model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = b.lod0;
            model.AddComponent<MeshRenderer>().sharedMaterials = b.materials;
            CarLod.Attach(model, b.lod0, b.lod1, b.lod1Distance);
            var car = go.AddComponent<CarController>();
            car.stats = new VehicleData { id = kind, maxSpeed = 28f, accel = 16f, hp = 100f };
            return car;
        }

        /// <summary>Runs the shop the way ShiftDirector does, with a fixed step so the result does not depend on the frame rate.
        /// releaseAfterOpen lets go of USE once the left door has swung open, then holds it again, as a player does.</summary>
        static string Strip(string kind, PropBatch body, PlayerMotor player, bool releaseAfterOpen, out bool[] done, out int wheels)
        {
            var car = CarOf(kind, body, player.transform.position + Vector3.forward * 6f);
            var room = ChopRoom.Open(car, player);
            done = new bool[4]; wheels = 0;
            if (room == null) { Object.Destroy(car.gameObject); return kind + " could not be cut"; }
            var work = new ChopWork();
            const float dt = 1f / 30f;
            float t = 0f; bool released = false, holding = true; float releaseT = 0f;
            var came = new bool[4];
            while (!work.Complete && t < 150f)
            {
                t += dt;
                if (releaseAfterOpen && !released)
                {
                    var hinge = room.transform.Find("Car on the jacks/Door hinge");
                    if (hinge != null && Quaternion.Angle(Quaternion.identity, hinge.localRotation) > 60f) { released = true; releaseT = 0f; }
                }
                if (released && releaseT < 1.5f) { releaseT += dt; holding = false; } else holding = true;
                room.Step(dt, Vector2.zero, holding, work.Share, work.Done, work.WheelsOff);
                int near = room.Part;
                bool ready = room.Ready && holding;
                work.Tick(dt, near, ready);
                for (int i = 0; i < 4; i++) came[i] |= work.Done[i];
            }
            // the room takes a wheel off on the step after the work counts it, so step once more before counting
            room.Step(dt, Vector2.zero, false, work.Share, work.Done, work.WheelsOff);
            wheels = room.WheelsOff;
            done = (bool[])work.Done.Clone();
            string why = work.Complete ? null : kind + (releaseAfterOpen ? " (let go after the door opened)" : "") + " not stripped in " + t.ToString("0") + " s: left door " + work.Done[0] + ", right door " + work.Done[1] + ", hood " + work.Done[2] + ", wheels " + room.WheelsOff + "/4";
            room.Close();
            Object.Destroy(car.gameObject);
            return why;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryCarGivesUpBothDoorsTheHoodAndItsWheels()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var player = GameSession.Instance.player;
            var missing = new System.Collections.Generic.List<string>();
            var failed = new System.Collections.Generic.List<string>();
            foreach (var kind in StrippableCars)
            {
                var body = BodyOf(kind);
                if (body == null) { missing.Add(kind); continue; }
                foreach (bool release in new[] { false, true })
                {
                    string why = Strip(kind, body, player, release, out var done, out int wheels);
                    if (why != null) failed.Add(why);
                    else
                    {
                        Assert.IsTrue(done[CarCut.LeftDoor] && done[CarCut.RightDoor] && done[CarCut.Hood] && done[CarCut.Wheels], kind + " lost every part");
                        Assert.AreEqual(4, wheels, kind + " lost all four wheels");
                    }
                }
                yield return null;
            }
            ChopScene.Close();
            Assert.IsEmpty(missing, "every strippable car is in the street: missing " + string.Join(", ", missing));
            Assert.IsEmpty(failed, string.Join(" | ", failed));
        }
    }
}
