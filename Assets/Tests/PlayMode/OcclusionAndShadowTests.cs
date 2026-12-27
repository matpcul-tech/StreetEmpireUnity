// Phase 2: baked occlusion on the generated town, street-level facades stay drawn, and behind-camera
// building shadows drop only when they cannot reach the view.
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class OcclusionAndShadowTests
    {
        [TearDown]
        public void Reset()
        {
            BuildingCuller.On = true; GameClock.Frozen = false; MuggerOpening.AutoStart = true;
        }

        [UnityTest]
        public IEnumerator GeneratedTownKeepsOcclusionOnAndStreetFacadesDrawn()
        {
            MuggerOpening.AutoStart = false; BuildingCuller.On = true;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null; yield return null;

            var cam = Camera.main;
            Assert.IsNotNull(cam, "main camera");
            Assert.IsTrue(cam.useOcclusionCulling, "Main Camera uses baked occlusion culling");

            var buildings = Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None);
            Assert.AreEqual(196, buildings.Length, "four kit buildings on each of the 49 blocks");
            foreach (var b in buildings)
            {
                Assert.IsTrue(b.gameObject.isStatic, $"{b.name} is marked static for occlusion");
                foreach (var r in b.GetComponentsInChildren<Renderer>())
                    Assert.IsFalse(r.isPartOfStaticBatch, $"{b.name} is not static batched");
                Assert.IsNull(b.GetComponent<LODGroup>(), $"{b.name} still has no LODGroup");
            }

#if UNITY_EDITOR
            Assert.IsTrue(File.Exists("Assets/Scenes/Eastside/OcclusionCullingData.asset"), "baked occlusion data is saved with the Eastside scene");
            long fileBytes = new FileInfo("Assets/Scenes/Eastside/OcclusionCullingData.asset").Length;
            Assert.Greater(fileBytes, 0, "occlusion bake wrote PVS data");
            Debug.Log($"[OcclusionAndShadowTests] occlusion data {fileBytes} bytes");
            var flagsGet = EditorType("UnityEditor.GameObjectUtility").GetMethod("GetStaticEditorFlags");
            var flagsEnum = EditorType("UnityEditor.StaticEditorFlags");
            int occluder = (int)System.Enum.Parse(flagsEnum, "OccluderStatic");
            int occludee = (int)System.Enum.Parse(flagsEnum, "OccludeeStatic");
            int batching = (int)System.Enum.Parse(flagsEnum, "BatchingStatic");
            foreach (var b in buildings)
            {
                int flags = (int)System.Convert.ChangeType(flagsGet.Invoke(null, new object[] { b.gameObject }), typeof(int));
                Assert.AreNotEqual(0, flags & occluder, $"{b.name} Occluder Static");
                Assert.AreNotEqual(0, flags & occludee, $"{b.name} Occludee Static");
                Assert.AreEqual(0, flags & batching, $"{b.name} Batching Static stays off");
            }
#endif

            // BuildingCuller checks 12 of the 196 buildings a frame, so it takes 17 frames to see every one from where the
            // camera is now. Measured sooner, a building it hid while the camera was still settling after the load (the
            // camera starts somewhere else before it snaps behind the player) can still be off: that is the culler not
            // having reached it yet, not a facade the occlusion bake lost. Failed this way on PR 160, twice.
            for (int f = 0; f < 24; f++) yield return null;
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var street = buildings
                .Select(b => (b, col: b.GetComponent<BoxCollider>()))
                .Where(x => x.col != null && GeometryUtility.TestPlanesAABB(planes, x.col.bounds))
                .Where(x => Vector3.Dot(x.col.bounds.center - cam.transform.position, cam.transform.forward) > 0f)
                .OrderBy(x => (x.col.bounds.center - cam.transform.position).sqrMagnitude)
                .Take(8)
                .ToArray();
            Assert.Greater(street.Length, 0, "a building stands in the street view");
            foreach (var x in street)
                Assert.Greater(x.b.GetComponentsInChildren<Renderer>().Count(r => r.enabled), 0, $"{x.b.name} renderers stay enabled");

            // Compare against the same view with occlusion off: a facade that draws without Umbra
            // must still draw with it. isVisible alone is a weak signal in batchmode, and a farther
            // building hidden by a nearer one is valid occlusion.
            cam.useOcclusionCulling = false;
            yield return null; yield return null; yield return null;
            var visibleWithout = street.Where(x => x.b.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.isVisible)).Select(x => x.b).ToArray();
            cam.useOcclusionCulling = true;
            yield return null; yield return null; yield return null;
            Debug.Log($"[OcclusionAndShadowTests] street facades visible without occlusion {visibleWithout.Length} of {street.Length}");
            if (visibleWithout.Length == 0)
            {
                Assert.IsTrue(street.All(x => x.b.GetComponentsInChildren<Renderer>().Any(r => r.enabled)),
                    "street building renderers stay enabled when batchmode does not report isVisible");
            }
            else
            {
                foreach (var b in visibleWithout)
                    Assert.IsTrue(b.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.isVisible),
                        $"{b.name} facade stays visible from street level with occlusion on");
            }
        }

        [UnityTest]
        public IEnumerator BehindCameraShadowCastersDropWithoutHidingNearShadows()
        {
            MuggerOpening.AutoStart = false; BuildingCuller.On = true;
            GameClock.Frozen = true; GameClock.FrozenHour = 14f;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            for (int i = 0; i < 8; i++) yield return null;

            var cam = Camera.main;
            var culler = Object.FindFirstObjectByType<BuildingCuller>();
            Assert.IsNotNull(culler, "BuildingCuller");
            Assert.Greater(culler.Total, 0);

            var light = RenderSettings.sun != null && RenderSettings.sun.enabled ? RenderSettings.sun : Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(l => l.type == LightType.Directional && l.shadows != LightShadows.None);
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            int expectOff = 0, frontOn = 0, front = 0;
            foreach (var b in Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None))
            {
                var col = b.GetComponent<BoxCollider>();
                if (col == null) continue;
                var rs = b.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
                if (rs.Length == 0) continue;
                bool keep = BuildingShadowCull.KeepShadows(col.bounds, planes, light.transform.forward, BuildingShadowCull.MaxShadowDistance, BuildingShadowCull.Margin);
                bool casting = rs.Any(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
                if (keep) Assert.IsTrue(casting, $"{b.name} keeps casting when its shadow can reach the view");
                else
                {
                    Assert.IsFalse(casting, $"{b.name} stops casting when it is outside the view and its shadow cannot reach");
                    expectOff++;
                }
                bool inFront = GeometryUtility.TestPlanesAABB(planes, col.bounds) && Vector3.Dot(col.bounds.center - cam.transform.position, cam.transform.forward) > 0f;
                if (inFront)
                {
                    front++;
                    if (casting) frontOn++;
                    Assert.IsTrue(rs.Any(r => r.enabled), $"{b.name} color renderer stays on in front of the camera");
                }
            }

            Debug.Log($"[OcclusionAndShadowTests] street view shadow casters off {culler.ShadowCastersOff} on {culler.ShadowCastersOn} of {culler.Total}, expected off {expectOff}, front casters {frontOn} of {front}");
            Assert.Greater(front, 0, "buildings in front of the camera");
            Assert.AreEqual(front, frontOn, "near shadows beside and in front of the player stay intact");
            Assert.Greater(culler.ShadowCastersOff, 0, "some behind-camera casters leave the shadow pass");
            Assert.AreEqual(expectOff, culler.ShadowCastersOff);
        }

#if UNITY_EDITOR
        static System.Type EditorType(string name)
        {
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(name);
                if (t != null) return t;
            }
            return null;
        }
#endif
    }
}
