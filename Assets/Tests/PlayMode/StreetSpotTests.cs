// Phone, Dec 27: "Everything I pull up he is in the wall". Every place a job can send you has its person on the
// sidewalk, clear of the buildings, and a patient knocked down there lies on the ground.
using System.Collections;
using System.Collections.Generic;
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
    public class StreetSpotTests
    {
        [UnityTest, Timeout(400000)]
        public IEnumerator NobodyWaitsInAWall()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var s = GameSession.Instance; var bad = new List<string>(); var spots = new List<Vector3>();
            foreach (var m in Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None))
            {
                if (TurfWar.ShopName(m.model) == null && m.kind != "house" && m.model != "civic-clinic") continue;   // the places jobs use
                var lane = StreetSpot.Curb(m.transform.position, 6f, s.streetX, s.streetZ, out var walk); spots.Add(walk);
                if (!StreetSpot.Clear(walk)) bad.Add(m.model + " at " + walk + " is not clear");
                if (JobSpots.OnRoad(walk)) bad.Add(m.model + " at " + walk + " is in the road");
                float d = Vector2.Distance(new Vector2(lane.x, lane.z), new Vector2(walk.x, walk.z));
                if (Mathf.Abs(d - (StreetSpot.WalkOut - 6f)) > 0.05f) bad.Add(m.model + ": the car stops " + d.ToString("0.0") + " m off");
            }
            Debug.Log("[StreetSpot] " + spots.Count + " places, " + bad.Count + " bad");
            Assert.Greater(spots.Count, 10, "the town's places");
            Assert.IsEmpty(bad, string.Join("\n", bad.Take(12)));

            // everyone in town, put down at one of them: the skin itself, as posed, lies on the sidewalk and does not hang over it
            var looks = TownLife.Instance.templates.Where(t => t != null && t.GetComponent<NpcBody>() != null).ToArray(); var mesh = new Mesh(); int k = 0;
            var air = new List<string>(); var down = new List<GameObject>();
            foreach (var look in looks)
            {
                var at = spots[k++ * 3 % spots.Count];
                var go = Object.Instantiate(look, at, Quaternion.identity); go.SetActive(true);
                var town = go.GetComponent<Townie>(); if (town != null) town.enabled = false;
                var ped = go.GetComponent<Ped>(); if (ped != null) ped.enabled = false;
                go.name = look.name; go.GetComponent<NpcBody>().SetDown(true); down.Add(go);
            }
            for (float t = 0f; t < 2.5f; t += Time.deltaTime) yield return null;
            foreach (var go in down)
            {
                float low = float.MaxValue, high = float.MinValue;
                foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    r.BakeMesh(mesh, true); var m = r.transform.localToWorldMatrix;
                    foreach (var v in mesh.vertices) { float y = m.MultiplyPoint3x4(v).y; low = Mathf.Min(low, y); high = Mathf.Max(high, y); }
                }
                Debug.Log($"[Down] {go.name} skin {low:F2} to {high:F2} m, walk {StreetSpot.WalkY:F2}");
                if (low > StreetSpot.WalkY + 0.12f || low < StreetSpot.WalkY - 0.15f || high > StreetSpot.WalkY + 0.95f) air.Add($"{go.name} from {low:F2} to {high:F2}");
                Object.Destroy(go);
            }
            Object.Destroy(mesh);
            Assert.IsEmpty(air, "everyone lies on the walk: " + string.Join(", ", air));
        }
    }
}
