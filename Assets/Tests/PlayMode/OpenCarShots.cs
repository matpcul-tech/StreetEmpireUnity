// Photos of a driver in the convertible: the player, and one of the people in traffic. Logged like LookShots.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class OpenCarShots
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator DriversInTheOpenCar()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            bool frozen = GameClock.Frozen; float hour = GameClock.FrozenHour; GameClock.Frozen = true; GameClock.FrozenHour = 13f;
            var player = Object.FindFirstObjectByType<PlayerMotor>(); var user = player.GetComponent<VehicleUser>(); var cam = Camera.main; const int w = 1170, h = 720; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            IEnumerator Shot(string name, Transform car, Vector3 from, Vector3 at, float fov)
            {
                var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; var p = car.TransformPoint(from); snap.pose = (p, Quaternion.LookRotation(car.TransformPoint(at) - p), fov); while (!snap.done) yield return null; Object.Destroy(snap);
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null; string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(88)); int parts = (b64.Length + 5999) / 6000;
                for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", "open-" + name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
            }
            var mark = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).First(m => m.kind == "parked car" && m.model == OpenSeat.Kind); var car = ParkedCars.Take(mark);
            var s = GameSession.Instance; var spot = new Vector3(s.streetX.OrderBy(x => Mathf.Abs(x)).First() + 2.2f, 0f, 8f); car.Place(spot, 0f); player.Teleport(spot - Vector3.right * 2.2f, 0f); yield return null; user.Prefer(car); user.TryEnter();
            for (int i = 0; i < 50; i++) yield return null;
            yield return Shot("side", car.transform, new Vector3(-3.6f, 1.9f, 0.9f), new Vector3(-0.2f, 0.9f, 0f), 34f);
            yield return Shot("front", car.transform, new Vector3(-1.5f, 1.8f, 4.2f), new Vector3(-0.3f, 0.95f, 0f), 30f);
            yield return Shot("chase", car.transform, new Vector3(0f, 3f, -6.4f), new Vector3(0f, 0.9f, 0f), 46f);
            yield return Shot("over", car.transform, new Vector3(-1.6f, 2.6f, -1.4f), new Vector3(-0.4f, 0.8f, 0.2f), 50f);
            car.scriptSteer = 1f; car.state.steer = 0.5f; for (int i = 0; i < 30; i++) yield return null;
            yield return Shot("steer", car.transform, new Vector3(-1.6f, 2.6f, -1.4f), new Vector3(-0.4f, 0.8f, 0.2f), 50f); user.Exit();
            var body = Object.FindFirstObjectByType<PropInstancer>().batches.First(b => b != null && b.name != null && b.name.StartsWith("car-" + OpenSeat.Kind));
            car.Place(spot + Vector3.back * 200f, 0f); var other = JobCar.Spawn(spot + Vector3.forward * 12f, 8f, body); other.stopped = true; CityDrivers.Instance.Seat(other.gameObject, OpenSeat.Kind); for (int i = 0; i < 40; i++) yield return null;
            yield return Shot("traffic", other.transform, new Vector3(-3.6f, 1.9f, 1.4f), new Vector3(-0.2f, 0.9f, 0f), 34f);
            GameClock.Frozen = frozen; GameClock.FrozenHour = hour; Object.Destroy(rt); Object.Destroy(tex);
        }
    }
}
