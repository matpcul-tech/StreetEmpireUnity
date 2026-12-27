// Play mode: clinic windows stay whole in the built town, and the EMS roof lights sit on the roof.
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

            var s = GameSession.Instance;
            Assert.IsNotNull(s.ambulanceTemplate, "EMS rig template");
            var go = Object.Instantiate(s.ambulanceTemplate);
            go.SetActive(true);
            var lights = EmergencyLights.Fit(go);
            Assert.IsNotNull(lights);
            yield return null;
            float roof = float.NegativeInfinity;
            float glassFront = float.NegativeInfinity;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r.name == "Light L" || r.name == "Light R") continue;
                float y = go.transform.InverseTransformPoint(new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z)).y;
                if (y > roof) roof = y;
                if (r.sharedMaterials.Any(m => m != null && m.name.ToLowerInvariant().Contains("glass")))
                    glassFront = Mathf.Max(glassFront, go.transform.InverseTransformPoint(r.bounds.max).z);
            }
            Transform left = null, right = null;
            foreach (var t in go.GetComponentsInChildren<Transform>())
            {
                if (t.name == "Light L") left = t;
                if (t.name == "Light R") right = t;
            }
            Assert.IsNotNull(left); Assert.IsNotNull(right);
            Assert.Less(Mathf.Abs(left.localPosition.y - (roof + 0.05f)), 0.18f, "left siren sits on the roof");
            Assert.Less(Mathf.Abs(right.localPosition.y - (roof + 0.05f)), 0.18f, "right siren sits on the roof");
            Assert.Less(left.localPosition.z, glassFront - 0.35f, "siren sits behind the windshield, on the box roof");
            Assert.Less(right.localPosition.z, glassFront - 0.35f, "siren sits behind the windshield, on the box roof");
            Object.Destroy(go);
        }
    }
}
