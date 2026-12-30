// Photos of the street, the walk and the walls, close and from the street, by day, at sundown and at night. Logged like
// LookShots, so a change to the surfaces is judged on frames.
using System.Collections;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class SurfaceShots
    {
        [TearDown] public void Reset() { MuggerOpening.AutoStart = true; GameClock.Frozen = false; BuildingCuller.On = true; }

        [UnityTest, Timeout(600000)]
        public IEnumerator SurfacesOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var cam = Camera.main; const int w = 1170, h = 540; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false); cam.aspect = w / (float)h;
            var pm = Object.FindFirstObjectByType<StreetEmpire.Player.PlayerMotor>(); var c = TurfWar.Instance.Center(BlockShots.Block); c.y = 0f; BuildingCuller.On = false;
            pm.Teleport(c + new Vector3(24.5f, 0.3f, 12f), 0f); yield return new WaitForSeconds(1.5f);
            foreach (var (when, hour) in new[] { ("day", 13f), ("sundown", 18.4f), ("night", 21f) })
            {
                GameClock.Frozen = true; GameClock.FrozenHour = hour; for (int i = 0; i < 40; i++) yield return null;
                string n = "real-" + when;
                yield return Snap(n + "-play", c + new Vector3(25.4f, 2.2f, 7.2f), c + new Vector3(22.8f, 1.1f, 17f), 55f);
                yield return Snap(n + "-corner", c + new Vector3(29f, 1.7f, 28f), c + new Vector3(14f, 2.2f, 13f), 55f);
                yield return Snap(n + "-wall", c + new Vector3(21f, 1.6f, 21f), c + new Vector3(14f, 1.8f, 12f), 50f);
                yield return Snap(n + "-avenue", c + new Vector3(28f, 1.7f, -24f), c + new Vector3(27f, 1.6f, 20f), 60f);
                yield return Snap(n + "-store", c + new Vector3(-28f, 1.7f, -28f), c + new Vector3(-13f, 2.4f, -13f), 55f);
                yield return Snap(n + "-road", c + new Vector3(27f, 1.5f, 6f), c + new Vector3(26f, 0f, 9.5f), 55f);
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
