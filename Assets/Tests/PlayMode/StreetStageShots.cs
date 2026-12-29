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
            var looks = TownLife.Instance.templates.Where(t => t != null).Take(1).Select(t => t.transform).ToArray();
            const int w = 1170, h = 540; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            foreach (var (when, hour) in new[] { ("night", 22f), ("day", 13f) })
            {
                GameClock.Frozen = true; GameClock.FrozenHour = hour; for (int i = 0; i < 20; i++) yield return null;
                // "first": the frame a fresh picture has to be there in; "again": the same scene once everything has been drawn once
                foreach (var (name, v) in new[] {
                    ("first", new StageView { Act = StageView.RoadEngine, K = 0.4f, Working = true }),
                    ("engine", new StageView { Act = StageView.RoadEngine, K = 0.4f, Working = true }), ("hood", new StageView { Act = Fault.Battery, Step = 0, K = 0.7f, Working = true }),
                    ("battery", new StageView { Act = Fault.Battery, Step = 1, K = 0.5f, Working = true }), ("flat", new StageView { Act = Fault.Flat, Step = 1, Choice = 2 }), ("tow", new StageView { Act = StageView.RoadTow, K = 0.95f, Working = true }), ("stop-out", new StageView { Set = StageView.Window, Act = Plate.Contraband, K = 0.5f, Working = true }), ("stop-in", new StageView { Set = StageView.Window, Act = Plate.Contraband, Step = 1 }), ("stop-search", new StageView { Set = StageView.Window, Act = Plate.Contraband, Step = 2, K = 0.5f, Working = true }),
                    ("rig-bleeding", new StageView { Set = StageView.Rig, Act = Injury.Bleeding, K = 0.5f, Working = true, Health = 0.6f }), ("rig-leg", new StageView { Set = StageView.Rig, Act = Injury.BrokenLeg, Step = 1, K = 0.5f, Working = true, Health = 0.7f }), ("rig-paddles", new StageView { Set = StageView.Rig, Act = Injury.Cardiac, Step = 1, Beat = true, Health = 0.3f }), ("rig-air", new StageView { Set = StageView.Rig, Act = Injury.NotBreathing, Step = 1, K = 0.5f, Working = true, Health = 0.4f }),
                    ("breach-set", new StageView { Set = StageView.Breach, K = 0.6f, Working = true }), ("breach-cover", new StageView { Set = StageView.Breach, Step = 1, Choice = 1, K = 0.5f }), ("breach-blast", new StageView { Set = StageView.Breach, Step = 2 }), ("breach-in", new StageView { Set = StageView.Breach, Step = 2 }),
                    ("again", new StageView { Act = Fault.Overheat, Step = 1, K = 0.3f, Working = true }) })
                {
                    if (v.Set == 0) v.Set = StageView.Road; v.Key = key++; v.Player = s.player; v.Car = car.transform; v.Truck = v.Set == StageView.Window ? s.cruiserTemplate.transform : s.towTemplate.transform; v.Others = looks; v.Title = "MECHANIC"; v.Line = "";
                    int frames = 0; for (float t = 0f; t < (name == "first" ? 0.05f : name == "breach-blast" ? 0.4f : name == "stop-in" ? 2.12f : name.StartsWith("stop") ? 2.47f : 2.6f); t += Time.deltaTime, frames++) { Assert.IsTrue(JobStage.Show(v)); yield return null; }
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
