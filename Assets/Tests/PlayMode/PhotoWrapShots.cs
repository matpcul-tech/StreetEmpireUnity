// The barbershop and the family sedan from the same spots every time, so a change to their pictures is judged side by side.
// Logged like LookShots. Dec 31: Matthew's "photorealistic wrap" test.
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
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class PhotoWrapShots
    {
        [TearDown] public void Reset() { MuggerOpening.AutoStart = true; GameClock.Frozen = false; BuildingCuller.On = true; }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheWrapTestOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var cam = Camera.main; const int w = 1170, h = 540; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false); cam.aspect = w / (float)h; BuildingCuller.On = false;
            var pm = Object.FindFirstObjectByType<StreetEmpire.Player.PlayerMotor>(); var home = TurfWar.Instance.Center(BlockShots.Block);
            var shop = Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None).Where(b => b.model == "store-barber").OrderBy(b => (b.transform.position - home).sqrMagnitude).ThenBy(b => b.blockId).First();
            var box = shop.GetComponent<BoxCollider>().bounds; var n = shop.transform.forward; n.y = 0f; n.Normalize(); var r = Vector3.Cross(Vector3.up, n); var face = box.center + n * Mathf.Abs(Vector3.Dot(box.extents, new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z)))); face.y = box.min.y; float half = Mathf.Abs(Vector3.Dot(box.extents, new Vector3(Mathf.Abs(r.x), 0f, Mathf.Abs(r.z))));
            pm.Teleport(face + n * 5f + r * 6f + Vector3.up * 0.3f, 0f); yield return new WaitForSeconds(1.5f);
            var car = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).Where(m => m.model.StartsWith("sedan-clean") && ParkedCars.Drivable(m)).OrderBy(m => (m.transform.position - home).sqrMagnitude).Select(m => ParkedCars.Take(m)).First(c => c != null);
            foreach (var l in car.GetComponentsInChildren<CarLod>()) l.lod1Distance = 1e6f;
            foreach (var (when, hour) in new[] { ("day", 13f), ("night", 21f) })
            {
                GameClock.Frozen = true; GameClock.FrozenHour = hour; for (int i = 0; i < 40; i++) yield return null;
                yield return Snap("wrap-" + when + "-1-shop", face + n * 7.5f + r * 3.2f + Vector3.up * 1.7f, face + Vector3.up * 1.9f, 48f);
                yield return Snap("wrap-" + when + "-2-close", face + n * 2.4f + r * (half - 0.2f) + Vector3.up * 1.6f, face + r * (half - 1.6f) + Vector3.up * 1.5f, 55f);
                yield return Snap("wrap-" + when + "-3-corner", face + n * 3.6f - r * (half + 2.6f) + Vector3.up * 1.7f, face - r * half - n * 1.2f + Vector3.up * 1.8f, 52f);
                var t = car.transform;
                foreach (float s in new[] { 1f, -1f }) { var at = t.position + t.forward * 1.33f + t.right * 0.85f * s; at.y += 0.36f; yield return Snap("wrap-" + when + "-4-tire" + (s > 0 ? "R" : "L"), at + t.right * s * 1.25f + t.forward * 0.45f + Vector3.up * 0.3f, at, 45f); }
            }
            Object.Destroy(rt); Object.Destroy(tex);

            IEnumerator Snap(string name, Vector3 from, Vector3 look, float fov)
            {
                var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (from, Quaternion.LookRotation(look - from), fov); while (!snap.done) yield return null; Object.Destroy(snap);
                var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev; string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(88)); int parts = (b64.Length + 5999) / 6000;
                for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
            }
        }
    }
}
