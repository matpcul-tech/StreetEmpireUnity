// Before and after pictures of the distant downtown, from the outer street a player can stand on.
// Written for the CI artifact skyline-captures. The gating suite leaves photo classes out.
using System.Collections;
using System.IO;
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
    public class SkylineShots
    {
        const int W = 1280, H = 720;
        static bool clockHeld, clockWasFrozen; static float clockWasHour;

        [TearDown] public void Restore()
        {
            if (clockHeld) { GameClock.Frozen = clockWasFrozen; GameClock.FrozenHour = clockWasHour; clockHeld = false; }
            BuildingCuller.On = true; MuggerOpening.AutoStart = true; BlockLife.AutoStart = false; TrafficFlow.AutoStart = false; StreetDice.AutoStart = false;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator DistantDowntownByDayAndNight()
        {
            MuggerOpening.AutoStart = false; BlockLife.AutoStart = false; TrafficFlow.AutoStart = false; StreetDice.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            clockWasFrozen = GameClock.Frozen; clockWasHour = GameClock.FrozenHour; clockHeld = true;
            GameClock.Frozen = true; BuildingCuller.On = false;
            var hud = GameObject.Find("HUD"); if (hud) hud.SetActive(false);
            var cam = Camera.main; Assert.IsNotNull(cam, "the game camera");
            foreach (var mb in cam.GetComponents<MonoBehaviour>()) if (mb.GetType().Name == "CinemachineBrain") mb.enabled = false;
            cam.fieldOfView = 50f; cam.farClipPlane = 800f;

            Vector3 lo = Vector3.zero, hi = Vector3.zero; bool any = false;
            foreach (var m in Object.FindObjectsByType<BlockMarker>(FindObjectsSortMode.None))
            {
                if (!any) { lo = hi = m.transform.position; any = true; }
                else { lo = Vector3.Min(lo, m.transform.position); hi = Vector3.Max(hi, m.transform.position); }
            }
            Assert.IsTrue(any, "town blocks");
            Vector3 mid = (lo + hi) * 0.5f; mid.y = 0f;
            // Outer street on the south side, looking out over the freeway wall. Height is the follow camera
            // a player gets on foot, pulled back so the distant towers sit over the wall.
            Vector3 eye = new Vector3(mid.x + 18f, 6.2f, lo.z - 22f);
            Vector3 look = new Vector3(mid.x + 8f, 28f, lo.z - 280f);

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../docs/skyline-captures"));
            Directory.CreateDirectory(dir);
            var rt = new RenderTexture(W, H, 24); var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            var inst = Object.FindFirstObjectByType<PropInstancer>();
            var cycle = Object.FindFirstObjectByType<DayCycle>();

            foreach (var (hour, tag) in new[] { (14f, "day"), (22f, "night") })
            {
                GameClock.FrozenHour = hour;
                for (int f = 0; f < 24; f++) yield return null;
                cam.transform.position = eye; cam.transform.LookAt(look);
                yield return null;
                var snap = cam.gameObject.AddComponent<LateSnap>(); snap.cam = cam; snap.rt = rt;
                while (!snap.done) yield return null;
                Object.Destroy(snap);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = prev;
                string path = Path.Combine(dir, $"skyline-{tag}.png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Assert.Greater(new FileInfo(path).Length, 8000, path);
                int draws = inst ? inst.LastDraws : -1; long tris = inst ? inst.LastTriangles : -1;
                int skyN = cycle && cycle.skylineMaterials != null ? cycle.skylineMaterials.Length : 0;
                Color emit = Color.black;
                if (cycle != null && cycle.skylineMaterials != null)
                    foreach (var m in cycle.skylineMaterials) if (m) { emit = m.GetColor("_EmissionColor"); break; }
                Debug.Log($"[SkylineShot] {tag} hour {hour} eye {eye} look {look} draws {draws} tris {tris} skylineMats {skyN} emit {emit} fog {RenderSettings.fogStartDistance:0}-{RenderSettings.fogEndDistance:0} file {path}");
            }
        }
    }
}
