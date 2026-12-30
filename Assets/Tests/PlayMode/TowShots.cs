// Photos of a car on the tow truck's wheel arm: straight, in a turn and from behind, by day and before dawn, and the arm folded.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class TowShots
    {
        [TearDown] public void Reset() { MuggerOpening.AutoStart = true; GameClock.Frozen = false; }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheWheelArmOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var cam = Camera.main; const int w = 1170, h = 540; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false); cam.aspect = w / (float)h; var s = GameSession.Instance; var here = s.player.transform.position;
            float x = s.streetX.OrderBy(v => Mathf.Abs(v - here.x)).First(); var truck = Object.Instantiate(s.towTemplate).GetComponent<CarController>(); truck.gameObject.SetActive(true); truck.Place(new Vector3(x, here.y, here.z + 14f), 0f); var lift = WheelLift.Fit(truck.transform); truck.enabled = false;
            var cars = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).Where(m => ParkedCars.Drivable(m) && !ParkedCars.IsBike(m.model)).GroupBy(m => m.model.Split('-')[0]).Select(g => g.First()).Where(m => m.model.StartsWith("hatchback") || m.model.StartsWith("van") || m.model.StartsWith("sedan")).Take(3).Select(ParkedCars.Take).ToArray();
            foreach (var l in truck.GetComponentsInChildren<CarLod>().Concat(cars.SelectMany(c => c.GetComponentsInChildren<CarLod>()))) l.lod1Distance = 1e6f;
            foreach (var (when, hour) in new[] { ("day", 13f), ("dawn", 4.45f) })
            {
                GameClock.Frozen = true; GameClock.FrozenHour = hour; for (int i = 0; i < 25; i++) yield return null;
                lift.Fold(); yield return Snap("tow-" + when + "-folded", truck.transform.TransformPoint(new Vector3(3.6f, 1.7f, -7.4f)), truck.transform.TransformPoint(new Vector3(0f, 1f, -2.6f)), 45f);
                for (int c = 0; c < cars.Length; c++)
                {
                    var car = cars[c]; car.enabled = false; float behind = TowHitch.AxleBehind(truck, car); TowHitch.Hang(truck, car, lift, true, 0.02f); Vector3 At(float px, float py, float pz) => truck.transform.TransformPoint(new Vector3(px, py, pz)); string n = "tow-" + when + "-" + c;
                    yield return Snap(n + "-side", At(6.4f, 1.6f, -behind + 0.4f), At(0f, 0.8f, -behind + 0.4f), 50f);
                    if (c == 0) { yield return Snap(n + "-close", At(2.7f, 0.9f, -behind + 2.3f), At(0.5f, 0.45f, -behind), 48f); yield return Snap(n + "-all", At(8f, 3f, -11f), At(0f, 0.8f, -3.4f), 48f); }
                    // round a corner to the left: the truck turns ahead of it
                    if (c == 1) { car.transform.rotation = Quaternion.Euler(0f, 32f, 0f); var f = car.transform.forward; car.transform.position = truck.transform.position - truck.transform.forward * behind - f * 1.4f; TowHitch.Hang(truck, car, lift, false, 0.02f); yield return Snap(n + "-turn", At(6f, 4.2f, -behind + 1f), At(0f, 0.5f, -behind + 0.3f), 50f); yield return Snap(n + "-turn2", At(-5.5f, 1.6f, -behind + 1f), At(0f, 0.7f, -behind + 0.3f), 50f); }
                    car.Place(At(40f + 8f * c, 0f, 0f), 0f);
                }
            }
            Object.Destroy(rt); Object.Destroy(tex);

            IEnumerator Snap(string name, Vector3 from, Vector3 look, float fov)
            {
                var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (from, Quaternion.LookRotation(look - from), fov); while (!snap.done) yield return null; Object.Destroy(snap);
                var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev; string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(85)); int parts = (b64.Length + 5999) / 6000;
                for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
            }
        }
    }
}
