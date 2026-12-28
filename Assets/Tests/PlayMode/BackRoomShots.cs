// Photos of the money count in its picture room (JobStageRoom.cs), by night and by day: the room must look the same.
// Logged like LookShots ("[LookShot] name part/parts data").
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    // after JobStage (970), which sets the camera, the light and the poses last
    [DefaultExecutionOrder(2000)]
    public class LastSnap : MonoBehaviour
    {
        public Camera cam; public RenderTexture rt; public bool done;
        void LateUpdate() { if (done) return; cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; done = true; }
    }

    // A photo class: left out of every run and run only when asked for by name.
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class BackRoomShots
    {
        static bool held, wasFrozen; static float wasHour;
        [TearDown] public void Reset() { if (held) { GameClock.Frozen = wasFrozen; GameClock.FrozenHour = wasHour; held = false; } MuggerOpening.AutoStart = true; }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheMoneyCountOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            wasFrozen = GameClock.Frozen; wasHour = GameClock.FrozenHour; held = true;
            var player = GameSession.Instance.player; var cam = Camera.main;
            var look = TownLife.Instance.templates.Where(t => t != null).Select(t => t.transform).ToArray();
            var boss = look.FirstOrDefault(t => t.name.Contains("boss-chopshop")) ?? look[0]; Debug.Log("[BackRoom] buyer " + boss.name);
            const int w = 1170, h = 540; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false); int key = 900;
            foreach (var (when, hour) in new[] { ("night", 22f), ("day", 13f) })
            {
                GameClock.Frozen = true; GameClock.FrozenHour = hour; for (int i = 0; i < 20; i++) yield return null;
                var v = new StageView { Set = StageView.Money, Key = key++, Player = player, Others = new[] { boss }, Title = "THE BACK ROOM" }; float t = 0f; int shot = 0;
                foreach (float at in when == "night" ? new[] { 0.7f, 2.3f, 4.4f } : new[] { 2.3f })
                {
                    for (; t < at; t += Time.deltaTime) { Assert.IsTrue(JobStage.Show(v)); yield return null; }
                    var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt;
                    while (!snap.done) { JobStage.Show(v); yield return null; }
                    Object.Destroy(snap); Assert.IsTrue(JobStage.Instance.Plated);
                    var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev;
                    string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(85)); int parts = (b64.Length + 5999) / 6000; string name = "backroom-" + when + "-" + ++shot;
                    for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
                }
                JobStage.Close(); yield return null;
            }
            Object.Destroy(rt); Object.Destroy(tex);
        }
    }
}
