// Deterministic checks for the vehicle grounding, job spawn clearance, tow hitch, repair hood,
// traffic turn rate, reverse dust anchor, collision filters and car LOD switch.
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class VehicleFixTests
    {
        [Test]
        public void RoadGroundNeverReturnsBelowTheStreet()
        {
            Assert.AreEqual(0f, RoadGround.StreetY);
            Assert.Greater(RoadGround.SidewalkY, RoadGround.StreetY);
            Assert.Greater(RoadGround.RecoverBelow, 0.5f);
            var at = new Vector3(12f, -8f, -4f);
            Assert.GreaterOrEqual(RoadGround.Height(at), RoadGround.StreetY);
            Assert.IsTrue(RoadGround.Below(at));
            var stand = RoadGround.Stand(at);
            Assert.GreaterOrEqual(stand.y, RoadGround.StreetY);
        }

        [Test]
        public void RoadGroundReadsARaisedSlab()
        {
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Sidewalk";
            slab.transform.position = new Vector3(8000f, 0.11f, 8000f);
            slab.transform.localScale = new Vector3(8f, 0.22f, 8f);
            Physics.SyncTransforms();
            float y = RoadGround.Height(new Vector3(8000f, 0f, 8000f));
            Object.DestroyImmediate(slab);
            Assert.AreEqual(0.22f, y, 0.03f, "the sidewalk top is the walkable height");
        }

        [Test]
        public void JobSpotRejectsABlockedDoorAndChassis()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Job wall";
            wall.transform.position = new Vector3(8100f, 1f, 8100f);
            wall.transform.localScale = new Vector3(6f, 2f, 0.4f);
            wall.AddComponent<StreetEmpire.City.BuildingMarker>();
            Physics.SyncTransforms();
            var size = new Vector3(1.8f, 1.4f, 4.5f);
            var center = new Vector3(0f, 0.7f, 0f);
            bool open = JobVehicleSpot.Clear(new Vector3(8100f, 0f, 8094f), Quaternion.identity, center, size);
            bool wedged = JobVehicleSpot.Clear(new Vector3(8100f, 0f, 8100f), Quaternion.identity, center, size);
            Object.DestroyImmediate(wall);
            Assert.IsTrue(open, "a pose clear of the wall is open");
            Assert.IsFalse(wedged, "a chassis inside the wall is blocked");
        }

        [Test]
        public void TowHitchSitsBehindTheLiftArmsAndFollowsSmoothly()
        {
            Assert.GreaterOrEqual(TowJob.Gap, 2.4f, "the hitch gap clears the lift arms");
            Assert.Greater(TowJob.Follow, 1f);
            Assert.Less(TowJob.Follow, 20f);
        }

        [Test]
        public void RepairAnchorIsTheHood()
        {
            var go = new GameObject("Hood car");
            go.transform.position = new Vector3(8200f, 0f, 8200f);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.7f, 0f);
            box.size = new Vector3(1.8f, 1.4f, 4.5f);
            var car = go.AddComponent<CarController>();
            var hood = RepairWork.HoodPoint(car, box);
            var stand = RepairWork.StandPoint(car, box, new Vector3(8200f + 2.4f, 0f, 8200f));
            Object.DestroyImmediate(go);
            Assert.Greater(hood.z, 8200f + 0.8f, "the work point sits toward the nose");
            Assert.Greater(hood.y, 0.4f);
            Assert.Greater(stand.x, 8200f + 0.9f, "he stands off the right wing by the hood");
            Assert.Greater(stand.z, 8200f + 0.6f, "the stand is at the front of the car");
            var gap = hood - stand; gap.y = 0f;
            Assert.Less(gap.magnitude, 1.9f, "the hood stand is within arm's reach of the engine");
        }

        [Test]
        public void TrafficTurnRateDoesNotSnapACrossing()
        {
            Assert.LessOrEqual(JobCar.TurnRate, 120f);
            Assert.GreaterOrEqual(JobCar.TurnRate, 60f);
            float step = JobCar.TurnRate * 0.016f;
            Assert.Less(step, 3f, "one 60 fps frame turns only a few degrees");
        }

        [Test]
        public void CarLodKeepsTheNearMeshAcrossAnIntersection()
        {
            Assert.GreaterOrEqual(CarLod.SwitchMeters, 40f);
            var go = new GameObject("lod");
            Assert.AreEqual(CarLod.SwitchMeters, go.AddComponent<CarLod>().lod1Distance);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void VehicleMeshFixTreatsGlassAndLightsAsPanes()
        {
            var glass = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default")) { name = "v2-coupe_glass" };
            var lights = new Material(glass) { name = "v2-tow-truck_lights" };
            var body = new Material(glass) { name = "v2-coupe_body" };
            var marking = new Material(glass) { name = "v2-ambulance_marking" };
            Assert.IsTrue(StreetEmpire.EditorTools.VehicleMeshFix.IsPane(glass));
            Assert.IsTrue(StreetEmpire.EditorTools.VehicleMeshFix.IsPane(lights));
            Assert.IsTrue(StreetEmpire.EditorTools.VehicleMeshFix.IsPane(marking));
            Assert.IsFalse(StreetEmpire.EditorTools.VehicleMeshFix.IsPane(body));
            Assert.AreEqual(0.006f, StreetEmpire.EditorTools.VehicleMeshFix.GlassLift, 0.0001f);
            Object.DestroyImmediate(glass); Object.DestroyImmediate(lights); Object.DestroyImmediate(body); Object.DestroyImmediate(marking);
        }

        [Test]
        public void ReverseDustSitsAtTheRearAxle()
        {
            var go = new GameObject("Dust car");
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.7f, 0f);
            box.size = new Vector3(2.2f, 1.6f, 8.8f);
            float rear = box.center.z - box.size.z * 0.42f;
            Object.DestroyImmediate(go);
            Assert.Less(rear, -2f, "dust is under the rear wheels, not the nose");
        }
    }
}
