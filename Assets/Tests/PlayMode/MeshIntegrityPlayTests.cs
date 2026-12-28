// Play mode: clinic windows stay whole in the built town, and the EMS lights sit on the light bar.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class MeshIntegrityPlayTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator ClinicWindowsAndAmbulanceRoofLightsStayAttached()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;

            var clinic = Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None).FirstOrDefault(b => b.model == "civic-clinic");
            Assert.IsNotNull(clinic, "the clinic is placed");
            Assert.IsNull(clinic.GetComponent<LODGroup>(), "buildings still draw without a LODGroup");
            int panes = 0;
            foreach (var mf in clinic.GetComponentsInChildren<MeshFilter>())
            {
                var rend = mf.GetComponent<MeshRenderer>();
                if (rend == null || mf.sharedMesh == null) continue;
                var mats = rend.sharedMaterials;
                for (int sub = 0; sub < mats.Length && sub < mf.sharedMesh.subMeshCount; sub++)
                {
                    if (mats[sub] == null || mats[sub].name.IndexOf("window", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    panes++;
                    Assert.GreaterOrEqual((int)mf.sharedMesh.GetIndexCount(sub), 6, "a clinic window still has a pane");
                    var size = mf.sharedMesh.bounds.size;
                    Assert.Greater(Mathf.Max(size.x, Mathf.Max(size.y, size.z)), 0.2f, "the pane keeps its opening");
                }
            }
            Assert.Greater(panes, 0, "clinic window materials");
            Assert.IsTrue(clinic.GetComponentsInChildren<Renderer>().Any(r => r.transform.IsChildOf(clinic.transform.Find("clinic-sign"))), "the clinic has its sign");
            // no wall paint stretched over the glass: the wave buildings' panes are plain glass
            var wave = new[] { "civic-", "crew-", "dock-", "job-", "tower-", "warehouse-" }; int plain = 0;
            foreach (var b in Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None).Where(x => wave.Any(w => x.model.StartsWith(w))))
                foreach (var m in b.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(m => m != null && m.name.Contains("windows_")))
                { plain++; Assert.IsNull(m.GetTexture("_BaseMap"), b.model + " glass has no picture on it: " + m.name); }
            Assert.Greater(plain, 20, "window materials checked");

            var s = GameSession.Instance;
            Assert.IsNotNull(s.ambulanceTemplate, "EMS rig template");
            var go = Object.Instantiate(s.ambulanceTemplate);
            go.SetActive(true);
            var lights = EmergencyLights.Fit(go);
            Assert.IsNotNull(lights);
            yield return null;
            // the rebuilt rig (main, #172) carries its lights on the light bar over the cab, below the box roof,
            // so the lights are checked against the bar instead of the top of the box
            var model = go.transform.Find("Model");
            Assert.IsNotNull(model, "the rig model");
            var body = new Bounds(); bool any = false;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>()) { if (any) body.Encapsulate(r.bounds); else { body = r.bounds; any = true; } }
            float glassFront = float.NegativeInfinity;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r.name == "Light L" || r.name == "Light R") continue;
                if (r.sharedMaterials.Any(m => m != null && m.name.ToLowerInvariant().Contains("glass")))
                    glassFront = Mathf.Max(glassFront, go.transform.InverseTransformPoint(r.bounds.max).z);
            }
            float k = model.localScale.z;
            Vector3 at = model.localPosition;
            Transform left = null, right = null;
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name == "Light L") left = t;
                if (t.name == "Light R") right = t;
            }
            Assert.IsNotNull(left); Assert.IsNotNull(right);
            foreach (var light in new[] { left, right })
            {
                var lr = light.GetComponent<Renderer>();
                Assert.IsNotNull(lr, light.name + " draws");
                float barY = at.y + EmergencyLights.LensAt.y * k;
                Assert.Less(Mathf.Abs(light.localPosition.y - barY), 0.05f, light.name + " sits on the light bar");
                Assert.Less(lr.bounds.max.y, body.max.y + 0.02f, light.name + " does not float above the rig");
                Assert.Greater(lr.bounds.min.y, body.min.y + body.size.y * 0.8f, light.name + " is up over the cab");
                Assert.Less(light.localPosition.z, glassFront - 0.35f, light.name + " sits behind the windshield");
                float ahead = light.localPosition.z;
                Assert.Greater(ahead, 1.1f, light.name + " is on the cab");
                Assert.Less(ahead, 1.8f, light.name + " is not out over the windshield");
            }
            Object.Destroy(go);
        }
    }
}
