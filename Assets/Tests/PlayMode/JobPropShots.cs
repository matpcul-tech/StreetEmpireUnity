// Photos of every job's scene at the moment its tools are out (JobStage and JobStageProps), to look at what is in their hands.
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
    public class JobPropShots
    {
        static bool held, wasFrozen; static float wasHour;
        [TearDown] public void Reset() { if (held) { GameClock.Frozen = wasFrozen; GameClock.FrozenHour = wasHour; held = false; } MuggerOpening.AutoStart = true; }

        static StageView Rig(int act, int step, float k = 0f, int choice = 0, bool beat = false) => new StageView { Set = StageView.Rig, Act = act, Step = step, K = k, Working = k > 0f, Choice = choice, Beat = beat, Health = 0.6f };
        static StageView Road(int act, int step, float k = 0f, int choice = 0) => new StageView { Set = StageView.Road, Act = act, Step = step, K = k, Working = k > 0f, Choice = choice };

        [UnityTest, Timeout(900000)]
        public IEnumerator EveryToolOnCamera()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            wasFrozen = GameClock.Frozen; wasHour = GameClock.FrozenHour; held = true; GameClock.Frozen = true; GameClock.FrozenHour = 13f;
            var s = GameSession.Instance; var cam = Camera.main; int key = 1500;
            var car = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).First(c => !c.bike && c.stats != null && c.stats.hp < StreetEmpire.Sim.CarPhysics.BigHp);
            s.towTemplate.SetActive(true); s.towTemplate.GetComponent<CarController>().enabled = false;
            var looks = TownLife.Instance.templates.Where(t => t != null).Take(3).Select(t => t.transform).ToArray();
            for (int i = 0; i < 20; i++) yield return null;
            const int w = 1170, h = 540; cam.aspect = w / (float)h;
            var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            foreach (var (name, v, wait) in new[] {
                ("leg-wait", Rig(Injury.BrokenLeg, 0), 1.6f), ("leg-on", Rig(Injury.BrokenLeg, 0, 0.8f), 1.6f), ("leg-lift", Rig(Injury.BrokenLeg, 1, 0.7f), 1.6f),
                ("bleed-press", Rig(Injury.Bleeding, 0, 0.5f), 1.6f), ("bleed-wrap", Rig(Injury.Bleeding, 1, 0f, 3), 1.6f), ("breath-bag", Rig(Injury.NotBreathing, 1, 0.5f), 1.6f),
                ("heart-charge", Rig(Injury.Cardiac, 0, 0.5f), 1.6f), ("heart-shock", Rig(Injury.Cardiac, 1, 0f, 0, true), 1.6f),
                ("out-0", Rig(Injury.Unconscious, 1, 0f, 0), 1.6f), ("out-1", Rig(Injury.Unconscious, 1, 0f, 1), 1.6f), ("out-2", Rig(Injury.Unconscious, 1, 0f, 2), 1.6f),
                ("stop-plate", new StageView { Set = StageView.Window, Act = Plate.Contraband, K = 0.5f, Working = true }, 2.6f), ("stop-search", new StageView { Set = StageView.Window, Act = Plate.Contraband, Step = 2, K = 0.5f, Working = true }, 2.6f),
                ("cab-pay", new StageView { Set = StageView.Cab, Step = 1, Choice = 5 }, 1.4f), ("ryde-pay", new StageView { Set = StageView.Cab, Act = 1, Step = 1, Choice = 5 }, 1.4f), ("bus-in", new StageView { Set = StageView.Bus }, 1.2f),
                ("talk", new StageView { Set = StageView.Interview, Choice = 1, Options = new[] { "a", "b", "c" } }, 1.6f), ("breach", new StageView { Set = StageView.Breach, K = 0.6f, Working = true }, 1.6f), ("money", new StageView { Set = StageView.Money }, 2.3f),
                ("flat-jack", Road(Fault.Flat, 0, 0.5f), 1.8f), ("flat-lugs", Road(Fault.Flat, 1, 0f, 2), 1.8f), ("flat-wheel", Road(Fault.Flat, 2, 0.5f), 1.8f), ("jump-clamps", Road(Fault.Battery, 1, 0.5f), 1.8f), ("jump-crank", Road(Fault.Battery, 2), 1.8f),
                ("hot-cap", Road(Fault.Overheat, 0, 0.5f), 1.8f), ("hot-pour", Road(Fault.Overheat, 1, 0.6f), 1.8f), ("engine", Road(StageView.RoadEngine, 0, 0.4f), 1.8f) })
            {
                v.Key = key++; v.Player = s.player; v.Car = car.transform; v.Truck = v.Set == StageView.Window ? s.cruiserTemplate.transform : s.towTemplate.transform; v.Others = v.Set == StageView.Bus ? looks : looks.Take(1).ToArray(); v.Title = v.Line = "";
                for (float t = 0f; t < wait; t += Time.deltaTime) { JobStage.Show(v); yield return null; }
                var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt;
                while (!snap.done) { JobStage.Show(v); yield return null; }
                Object.Destroy(snap);
                var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = prev;
                string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(88)); int parts = (b64.Length + 5999) / 6000;
                for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", "tool-" + name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
                JobStage.Close(); yield return null;
            }
            Object.Destroy(rt); Object.Destroy(tex);
        }
    }
}
