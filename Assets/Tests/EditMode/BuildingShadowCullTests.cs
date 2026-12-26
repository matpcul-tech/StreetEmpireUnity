// Behind-camera shadow caster math: keep color to frustum culling, drop a caster only when its
// directional shadow cannot reach the view, with a margin so a turn does not pop a near shadow.
using NUnit.Framework;
using StreetEmpire.City;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class BuildingShadowCullTests
    {
        Camera cam;
        GameObject camGo;

        [SetUp]
        public void MakeCamera()
        {
            camGo = new GameObject("ShadowCullCam");
            cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f; cam.aspect = 16f / 9f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 800f;
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 2f, 0f), Quaternion.identity);
        }

        [TearDown]
        public void DropCamera()
        {
            if (camGo != null) Object.DestroyImmediate(camGo);
        }

        Plane[] Frustum() => GeometryUtility.CalculateFrustumPlanes(cam);

        static Bounds Box(Vector3 center, Vector3 size) => new Bounds(center, size);

        [Test]
        public void BuildingInFrontKeepsShadows()
        {
            var b = Box(new Vector3(0f, 5f, 25f), new Vector3(10f, 10f, 10f));
            Assert.IsTrue(BuildingShadowCull.KeepShadows(b, Frustum(), Vector3.forward, 120f, BuildingShadowCull.Margin));
        }

        [Test]
        public void BuildingBehindCameraKeepsShadowsWhenTheyReachTheView()
        {
            // Camera looks +Z. Building sits behind it. Light rays travel +Z, so the shadow walks toward the camera.
            var b = Box(new Vector3(0f, 5f, -30f), new Vector3(10f, 10f, 10f));
            Assert.IsTrue(BuildingShadowCull.KeepShadows(b, Frustum(), new Vector3(0f, -0.2f, 1f), 120f, BuildingShadowCull.Margin),
                "a shadow that can fall in front of the player stays on");
        }

        [Test]
        public void BuildingBehindCameraDropsShadowsWhenTheyCannotReachTheView()
        {
            // Light rays travel -Z, further behind the camera, so the shadow never enters the view.
            var b = Box(new Vector3(0f, 5f, -40f), new Vector3(10f, 10f, 10f));
            Assert.IsFalse(BuildingShadowCull.KeepShadows(b, Frustum(), new Vector3(0f, -0.2f, -1f), 120f, BuildingShadowCull.Margin),
                "a shadow that stays behind the camera can leave the shadow pass");
        }

        [Test]
        public void BuildingBesideTheCameraKeepsShadowsInsideTheMargin()
        {
            // Just outside a 60 degree, 16:9 frustum at 20 m ahead: half-width is about 20 * tan(30) * aspect.
            float halfW = 20f * Mathf.Tan(30f * Mathf.Deg2Rad) * (16f / 9f);
            var b = Box(new Vector3(halfW + 8f, 5f, 20f), new Vector3(6f, 10f, 6f));
            Assert.IsTrue(BuildingShadowCull.KeepShadows(b, Frustum(), new Vector3(0f, -1f, 0.1f), 120f, BuildingShadowCull.Margin),
                "the margin keeps a caster beside the view so a turn does not pop its shadow");
        }

        [Test]
        public void LowSunMakesALongerShadowThanAHighSun()
        {
            var b = Box(new Vector3(0f, 5f, 0f), new Vector3(10f, 10f, 10f));
            float high = BuildingShadowCull.ShadowLength(b, new Vector3(0f, -1f, 0.05f), 120f);
            float low = BuildingShadowCull.ShadowLength(b, new Vector3(0f, -0.12f, 1f), 120f);
            Assert.Greater(low, high);
            Assert.LessOrEqual(low, 120f);
        }

        [Test]
        public void ShadowVolumeReachesAlongTheLight()
        {
            var b = Box(new Vector3(0f, 5f, -20f), new Vector3(8f, 10f, 8f));
            var vol = BuildingShadowCull.ShadowVolume(b, Vector3.forward, 40f, 0f);
            Assert.Greater(vol.max.z, b.max.z + 30f);
        }
    }
}
