// Photos of the skyline past the freeway, by day, at dusk and by night: from the street, from a roof and from high up.
// Day and night street frames are also written to docs/skyline-captures for the CI artifact.
using System.Collections;
using System.IO;
using NUnit.Framework;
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
        [TearDown] public void Reset() { MuggerOpening.AutoStart = true; GameClock.Frozen = false; }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheSkylineOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null; var cam = Camera.main; const int w = 1170, h = 540; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false); cam.aspect = w / (float)h;
            var north = GameObject.Find("Skyline north"); Assert.IsNotNull(north, "the skyline"); var box = north.GetComponent<MeshRenderer>().bounds; var foot = new Vector3(box.center.x, 0f, box.min.z); var player = GameSession.Instance.player.transform.position;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../docs/skyline-captures")); Directory.CreateDirectory(dir);
            long tris = 0; int draws = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.name.StartsWith("Skyline ") || r.name == "Aircraft light")
                {
                    var mf = r.GetComponent<MeshFilter>(); if (mf && mf.sharedMesh) { draws += r.sharedMaterials.Length; for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris += mf.sharedMesh.GetIndexCount(s) / 3; }
                }
            Debug.Log($"[SkylineShot] draws {draws} tris {tris}");
            foreach (var (when, hour) in new[] { ("day", 13f), ("dusk", 18.9f), ("night", 22f) })
            {
                GameClock.Frozen = true; GameClock.FrozenHour = hour; for (int i = 0; i < 25; i++) yield return null;
                foreach (var (name, from, look, fov) in new[] {
                    ("high", foot + new Vector3(0f, 105f, -190f), foot + new Vector3(0f, 62f, 80f), 60f), ("roof", foot + new Vector3(-40f, 22f, -230f), foot + new Vector3(0f, 45f, 60f), 50f),
                    ("street", new Vector3(player.x, player.y + 1.7f, player.z), new Vector3(player.x, player.y + 22f, player.z + 100f), 60f), ("street-far", foot + new Vector3(0f, 2f, -330f), foot + new Vector3(0f, 40f, 60f), 55f), ("south", foot + new Vector3(0f, 30f, -260f), foot + new Vector3(-60f, 25f, -700f), 55f) })
                {
                    var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (from, Quaternion.LookRotation(look - from), fov); while (!snap.done) yield return null; Object.Destroy(snap);
                    var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev;
                    string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(85)); int parts = (b64.Length + 5999) / 6000;
                    for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] sky-{0}-{1} {2}/{3} {4}", when, name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
                    if (name == "street-far" && (when == "day" || when == "night"))
                    {
                        string path = Path.Combine(dir, $"skyline-{when}.png");
                        File.WriteAllBytes(path, tex.EncodeToPNG());
                        Assert.Greater(new FileInfo(path).Length, 8000, path);
                    }
                }
            }
            Object.Destroy(rt); Object.Destroy(tex);
        }
    }
}
