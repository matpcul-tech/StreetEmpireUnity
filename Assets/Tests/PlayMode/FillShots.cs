// Photos of the same daytime views before and after a change to the daytime lighting (the character fill): block 1
// from the street, the sidewalk and the air, a wide look down a street, and the town from the air and from the
// crossing beside two other blocks, at midday, late afternoon and the golden hour. The street life is off, so a
// frame is the same on every run. Logged like LookShots ("[LookShot] name part/parts data").
using System.Collections;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    // A photo class: left out of a pull request's run (the workflow passes -testCategory !Photos there) and run
    // on every merge to main and whenever asked for by name. It was these that took a run from 25 minutes to 45.
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class FillShots
    {
        const int W = 960, H = 540;
        static bool clockHeld, clockWasFrozen; static float clockWasHour;
        [TearDown] public void Restore()
        {
            if (clockHeld) { GameClock.Frozen = clockWasFrozen; GameClock.FrozenHour = clockWasHour; clockHeld = false; }
            BuildingCuller.On = true; MuggerOpening.AutoStart = true; BlockLife.AutoStart = false; TrafficFlow.AutoStart = false; StreetDice.AutoStart = false;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheDaytimeOnCamera()
        {
            MuggerOpening.AutoStart = false; BlockLife.AutoStart = false; TrafficFlow.AutoStart = false; StreetDice.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            clockWasFrozen = GameClock.Frozen; clockWasHour = GameClock.FrozenHour; clockHeld = true;
            GameClock.Frozen = true; GameClock.FrozenHour = 12f; BuildingCuller.On = false;
            var hud = GameObject.Find("HUD"); if (hud) hud.SetActive(false);
            var cam = Camera.main; Assert.IsNotNull(cam, "the game camera");
            foreach (var mb in cam.GetComponents<MonoBehaviour>()) if (mb.GetType().Name == "CinemachineBrain") mb.enabled = false;
            cam.fieldOfView = 55f; cam.farClipPlane = 1500f;
            var turf = TurfWar.Instance; Assert.IsNotNull(turf); Assert.GreaterOrEqual(turf.IndexOf(1), 0, "block 1 is in the town");
            var rt = new RenderTexture(W, H, 24); var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            Vector3 c = turf.Center(1); c.y = 0f;
            Vector3 lo = turf.centers[0], hi = turf.centers[0];
            foreach (var p in turf.centers) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
            Vector3 mid = (lo + hi) * 0.5f; float span = Mathf.Max(hi.x - lo.x, hi.z - lo.z) + 60f;
            var views = new System.Collections.Generic.List<(string, Vector3, Vector3, float)>
            {
                ("block1-street", c + new Vector3(25.2f, 1.9f, -19f), c + new Vector3(21.6f, 0.5f, 2f), 55f),
                ("block1-walk", c + new Vector3(20.6f, 1.7f, -17f), c + new Vector3(20.4f, 0.9f, 8f), 55f),
                ("block1-air", c + new Vector3(41f, 21f, 41f), c + new Vector3(13f, 0f, 13f), 55f),
                ("wide-street", c + new Vector3(25.2f, 2.4f, -62f), c + new Vector3(25.2f, 1.6f, 40f), 65f),
                ("town-air", mid + new Vector3(-span * 0.55f, span * 0.75f, -span * 0.55f), mid, 55f),
            };
            foreach (var (name, id) in new[] { ("midtown", 30), ("downtown", 50) })
            {
                if (turf.IndexOf(id) < 0) continue;
                var bc = turf.Center(id);
                views.Add(($"{name}-corner", bc + new Vector3(29f, 5f, 29f), bc + Vector3.up * 5f, 55f));
                views.Add(($"{name}-street", bc + new Vector3(25.2f, 1.9f, -19f), bc + new Vector3(21.6f, 0.5f, 2f), 55f));
            }
            int shots = 0;
            foreach (var (hour, tag) in new[] { (12f, "h12"), (17.3f, "h1718"), (18.13f, "h1808") })
            {
                GameClock.FrozenHour = hour;
                for (int f = 0; f < 20; f++) yield return null;
                foreach (var (name, eye, look, fov) in views)
                {
                    cam.fieldOfView = fov; cam.transform.position = eye; cam.transform.LookAt(look);
                    yield return new WaitForSecondsRealtime(0.3f);
                    for (int f = 0; f < 3; f++) yield return null;
                    var snap = cam.gameObject.AddComponent<LateSnap>(); snap.cam = cam; snap.rt = rt;
                    while (!snap.done) yield return null;
                    Object.Destroy(snap);
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = prev;
                    string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(90));
                    int parts = (b64.Length + 5999) / 6000;
                    for (int i = 0; i < parts; i++)
                        Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] fill-{0}-{1} {2}/{3} {4}", name, tag, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
                    shots++;
                }
            }
            Object.Destroy(rt); Object.Destroy(tex);
            Assert.AreEqual(views.Count * 3, shots, "every view at every hour");
        }
    }
}
