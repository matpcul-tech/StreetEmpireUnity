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
        [UnityTest, Timeout(240000)]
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

            // a patient at every fourth one, down on the ground and not up on a wall
            var look = TownLife.Instance.templates.First(t => t != null && t.GetComponent<NpcBody>() != null);
            for (int i = 0; i < spots.Count; i += 4)
            {
                var go = Object.Instantiate(look, spots[i], Quaternion.identity); go.SetActive(true);
                var town = go.GetComponent<Townie>(); if (town != null) town.enabled = false;
                var ped = go.GetComponent<Ped>(); if (ped != null) ped.enabled = false;
                go.GetComponent<NpcBody>().SetDown(true);
                yield return null; yield return null;
                Assert.Less(go.transform.position.y, 0.9f, "lying on the ground at " + spots[i]);
                Assert.Greater(go.transform.position.y, -0.1f, "and not under it");
                Object.Destroy(go);
            }
        }
    }
}
