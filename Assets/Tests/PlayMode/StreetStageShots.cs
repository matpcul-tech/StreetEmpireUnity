// Photos of the breakdown scenes in the street pictures (JobStageStreet.cs), by night and by day.
// Logged like LookShots ("[LookShot] name part/parts data").
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    // A photo class: left out of every run and run only when asked for by name.
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class StreetStageShots
    {
        static bool held, wasFrozen; static float wasHour;
        [TearDown] public void Reset() { if (held) { GameClock.Frozen = wasFrozen; GameClock.FrozenHour = wasHour; held = false; } MuggerOpening.AutoStart = true; }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheBreakdownsOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            wasFrozen = GameClock.Frozen; wasHour = GameClock.FrozenHour; held = true;
            var s = GameSession.Instance; var cam = Camera.main; int key = 700;
            var car = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).First(c => !c.bike && c.stats != null && c.stats.hp < StreetEmpire.Sim.CarPhysics.BigHp);
            s.towTemplate.SetActive(true); s.towTemplate.GetComponent<CarController>().enabled = false;
            var looks = TownLife.Instance.templates.Where(t => t != null).Take(3).Select(t => t.transform).ToArray();
            const int w = 1170, h = 540; cam.aspect = w / (float)h;   // the rides frame themselves by the screen
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            foreach (var (when, hour) in new[] { ("night", 22f), ("day", 13f) })
            {
                GameClock.Frozen = true; GameClock.FrozenHour = hour; for (int i = 0; i < 20; i++) yield return null;
                // "first": the frame a fresh picture has to be there in; "again": the same scene once everything has been drawn once
                foreach (var (name, v) in new[] {
                    ("first", new StageView { Act = StageView.RoadEngine, K = 0.4f, Working = true }),
                    ("talk", new StageView { Set = StageView.Interview, Choice = 1, Options = new[] { "a", "b", "c" } }),
                    ("cab-in", new StageView { Set = StageView.Cab }), ("cab-off", new StageView { Set = StageView.Cab }), ("cab-pay", new StageView { Set = StageView.Cab, Act = 1, Step = 1, Choice = 5 }),
                    ("bus-in", new StageView { Set = StageView.Bus }), ("bus-seats", new StageView { Set = StageView.Bus }), ("bus-rowdy", new StageView { Set = StageView.Bus, Act = 1, K = 0.4f, Working = true }),
                    ("tow-shut", new StageView { Act = StageView.RoadTow, K = 0.36f, Working = true }), ("tow-up", new StageView { Act = StageView.RoadTow, K = 0.95f, Working = true }),
                    ("rig-bleeding", new StageView { Set = StageView.Rig, Act = Injury.Bleeding, K = 0.5f, Working = true, Health = 0.6f }),
                    ("again", new StageView { Act = Fault.Overheat, Step = 1, K = 0.3f, Working = true }) })
                {
                    if (v.Set == 0) v.Set = StageView.Road; v.Key = key++; v.Player = s.player; v.Car = car.transform; v.Truck = v.Set == StageView.Window ? s.cruiserTemplate.transform : s.towTemplate.transform; v.Others = v.Set == StageView.Bus && v.Act == 0 ? looks : looks.Take(1).ToArray(); v.Title = "MECHANIC"; v.Line = "";
                    int frames = 0; for (float t = 0f; t < (name == "first" ? 0.05f : name == "breach-blast" ? 0.4f : name == "stop-in" ? 2.12f : name == "bus-in" ? 1.2f : name == "cab-in" ? 1.6f : name == "cab-pay" ? 1.4f : name == "cab-off" ? 3.6f : name == "bus-seats" ? 6f : name.StartsWith("stop") ? 2.47f : 2.6f); t += Time.deltaTime, frames++) { Assert.IsTrue(JobStage.Show(v)); yield return null; }
                    var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt;
                    while (!snap.done) { JobStage.Show(v); yield return null; }
                    Object.Destroy(snap); Assert.IsTrue(JobStage.Instance.Plated); Debug.Log("[StreetShots] " + when + " " + name + " after " + frames + " frames");
                    var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev;
                    string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(85)); int parts = (b64.Length + 5999) / 6000;
                    for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", "street-" + when + "-" + name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
                    JobStage.Close(); yield return null;
                }
            }
            Object.Destroy(rt); Object.Destroy(tex);
        }
    }
}
