// The EMS rig: an ambulance that drives, with roof lights that flash, and traffic that pulls to the curb for it.
using System.Collections;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class EmsRigTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator RigLightsFlashAndTrafficPullsOver()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var s = GameSession.Instance;
            Assert.IsNotNull(s.ambulanceTemplate, "the rig template is built");
            Assert.IsTrue(s.SpawnPoint(out var at, 10f, 60f, 3f), "a street to put it on");
            var go = Object.Instantiate(s.ambulanceTemplate, at + Vector3.up * 30f, Quaternion.identity);
            go.SetActive(true);
            var rig = go.GetComponent<CarController>();
            rig.Place(at + Vector3.up * 30f, 0f);   // up out of the traffic's way: only its distance counts
            var lights = EmergencyLights.Fit(go);
            Assert.AreSame(lights, EmergencyLights.Fit(go), "fitted once");
            var blocks = go.GetComponentsInChildren<MeshRenderer>();
            Material Left() { foreach (var r in blocks) if (r.name == "Light L") return r.sharedMaterial; return null; }
            yield return null;
            var off = Left();
            Assert.IsNotNull(off, "a roof light");
            // on the light bar over the cab: below the roof of the box, above the cab, not hanging in the air
            var body = new Bounds(); bool any = false;
            foreach (var r in go.transform.Find("Model").GetComponentsInChildren<MeshRenderer>()) { if (any) body.Encapsulate(r.bounds); else { body = r.bounds; any = true; } }
            foreach (var r in blocks)
            {
                if (r.name != "Light L" && r.name != "Light R") continue;
                Assert.Less(r.bounds.max.y, body.max.y, r.name + " is lower than the box roof");
                Assert.Greater(r.bounds.min.y, body.min.y + body.size.y * 0.8f, r.name + " is over the cab");
                float ahead = go.transform.InverseTransformPoint(r.bounds.center).z;
                Assert.Greater(ahead, 1.1f, r.name + " is on the cab, not the box"); Assert.Less(ahead, 1.8f, r.name + " is not out over the windshield");
            }
            lights.on = true;
            yield return null;
            var first = Left();
            Assert.AreNotSame(off, first, "lights on");
            float t = 0f;
            while (Left() == first && t < 1f) { t += Time.deltaTime; yield return null; }
            Assert.AreNotSame(first, Left(), "they flash");

            // a traffic car close to a rig running lights stops and slides to the curb (a marker stands in for the rig)
            Object.Destroy(go);
            var car = JobCar.Spawn(at, 9f);
            Assert.IsNotNull(car, "a traffic car");
            car.obeyLights = true;
            var siren = new GameObject("Siren").transform;
            siren.position = car.transform.position - car.transform.forward * 12f;
            JobCar.Lights = siren;
            yield return new WaitForSeconds(1.5f);
            Assert.IsTrue(car.Yielding, "it yields to the rig");
            Assert.Less(car.Speed, 0.1f, "and stops");
            Vector3 was = car.transform.position;
            yield return new WaitForSeconds(0.5f);
            Assert.Less(Mathf.Abs(Vector3.Dot(car.transform.position - was, car.transform.forward)), 0.6f, "it does not drive on (it may still be easing to the curb)");
            siren.position += Vector3.up * 200f;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.IsFalse(car.Yielding, "the rig is gone: it goes on its way");
            JobCar.Lights = null;
            Object.Destroy(siren.gameObject);
            Object.Destroy(car.gameObject);
        }
    }
}
