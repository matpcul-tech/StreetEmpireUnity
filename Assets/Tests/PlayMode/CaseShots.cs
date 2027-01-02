// Pictures of a case: the notebook, the interview as the suspect holds up or does not, the clue to show, and the endings.
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Sim.Jobs;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class CaseShots
    {
        [TearDown] public void Reset() { if (CaseDesk.Instance != null) Object.DestroyImmediate(CaseDesk.Instance.gameObject); ShiftDirector.SpawnBodies = false; OnlineArrival.Clear(); SaveGame.Wipe(); CaseMemory.Reset(); GameClock.Frozen = false; Time.timeScale = 1f; }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheCaseOnCamera()
        {
            SaveGame.Wipe(); CaseMemory.Reset(); SideHustles.AutoStart = false; StreetCalls.AutoStart = false; BlockLife.AutoStart = false; TrafficFlow.AutoStart = false; MuggerOpening.AutoStart = false; ShiftDirector.SpawnBodies = true;
            Screen.SetResolution(1170, 540, false); yield return null;
            OnlineArrival.Set("Investigator", "", "Investigator", 150, Vector3.zero); SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var s = GameSession.Instance; var d = s.GetComponent<ShiftDirector>(); d.enabled = false; yield return null;
            var scene = CrimeScene.Stage(new Incident { Id = 77, Kind = IncidentKind.StolenCar, Seed = 231, X = s.player.transform.position.x + 6f, Z = s.player.transform.position.z }, null, null);
            for (int i = 0; i < scene.Work.Done.Length; i++) scene.Work.Done[i] = true;
            CaseMemory.Informant = 3; CaseMemory.Raise(0); var book = new CaseBook(scene.Setup); var desk = CaseDesk.Ensure(); desk.About(scene, book);
            yield return Paint("case-0-warm", null); desk.Tab(true); yield return Paint("case-1-tab", (CardCanvas)typeof(CaseDesk).GetField("tab", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(desk));
            desk.OpenCalls(IncidentKind.Tagging, IncidentKind.Delivery, false, null); yield return Paint("case-a-calls", desk.View); desk.Take(1);
            for (int i = 0; i < 4; i++) CaseMemory.Close(new[] { 3, 0, 2, 4 }[i], 1 + i); desk.OpenCalls(IncidentKind.Tagging, IncidentKind.StolenCar, true, null); yield return Paint("case-b-big", desk.View); desk.Take(1);
            desk.OpenNotes(true); typeof(CaseDesk).GetMethod("ShowBoard", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(desk, null); yield return Paint("case-c-board", desk.View); desk.Back(); desk.Cross(0); yield return Paint("case-2-notebook", desk.View); desk.Bring(scene.Setup.Culprit);
            desk.OpenTalk(); var t = book.Talk; int key = 1;
            yield return Run(desk, t, key, 2.5f); int n = 0;
            while (t.State == CaseTalk.Talking && n < 6)
            {
                n++; yield return Run(desk, t, key, 1.6f); yield return Paint("case-3-talk" + n, desk.View); var c = t.Now;
                if (c.Answer == Claim.Accuse) { desk.Answer(Claim.Accuse); yield return Run(desk, t, key, 0.2f); if (n < 4) yield return Paint("case-4-pick", desk.View); desk.Show(System.Array.FindIndex(scene.Setup.Items, i => i.Tag == c.Proof)); } else desk.Answer(c.Answer);
                yield return Run(desk, t, key, 1.6f); yield return Paint("case-5-reply" + n, desk.View); desk.Next();
            }
            yield return Run(desk, t, key, 1f); yield return Paint("case-6-verdict", desk.View); desk.Decide(true); yield return Run(desk, t, key, 0.5f); yield return Paint("case-7-why", desk.View); desk.Finish(CaseTalk.Arrest); yield return Run(desk, t, key, 0.3f); desk.Close();
            JobStage.Hold(60f, "", true, JobStage.TalkCuffs); yield return new WaitForSeconds(2.4f); yield return Paint("case-8-cuffs", null); JobStage.Close(); yield return null;
            yield return Run(null, t, 2, 1.5f); JobStage.Hold(60f, "", true, JobStage.TalkPeace); yield return new WaitForSeconds(1.6f); yield return Paint("case-9-peace", null); JobStage.Close();
        }

        /// <summary>The ground at the scene, as it is and with LOOK CLOSER on.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator TheSceneOnCamera()
        {
            SaveGame.Wipe(); CaseMemory.Reset(); SideHustles.AutoStart = false; StreetCalls.AutoStart = false; BlockLife.AutoStart = false; TrafficFlow.AutoStart = false; MuggerOpening.AutoStart = false; ShiftDirector.SpawnBodies = true;
            OnlineArrival.Set("Investigator", "", "Investigator", 150, Vector3.zero); SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var s = GameSession.Instance; var d = s.GetComponent<ShiftDirector>(); d.enabled = false; GameClock.Frozen = true; GameClock.FrozenHour = 14f; yield return null; int seed = 1; while (Shoes(seed) == false) seed++;
            CrimeScene scene = null; var at = CrimeScene.ClearOfTraffic(s.player.transform.position); s.player.Teleport(at + new Vector3(1.2f, 0.2f, -2.6f), 0f); yield return null;
            foreach (int kind in new[] { IncidentKind.StolenCar, IncidentKind.Fight, IncidentKind.Robbery, IncidentKind.Crash, IncidentKind.Tagging, IncidentKind.Delivery })
            {
                if (scene != null) Object.DestroyImmediate(scene.gameObject);
                scene = CrimeScene.Stage(new Incident { Id = 80 + kind, Kind = kind, Seed = seed, X = at.x, Z = at.z }, null, null); if (kind == IncidentKind.Fight) { int l = scene.AddLead(0); scene.AddLead(1); }
                yield return null; yield return null; if (kind == IncidentKind.StolenCar) yield return From("scene-0-warm", scene, 2f);
                yield return From("scene-" + kind + "-all", scene, 5.5f);
                for (int i = 0; i < scene.Items.Length; i++) if (scene.Setup.Items[i].Type == SceneItemType.Evidence && (kind == IncidentKind.StolenCar || i < 2 || i > 3)) yield return Near("scene-" + kind + "-item" + i, scene.Items[i].position);
                if (kind != IncidentKind.StolenCar) continue;
                CaseVision.Look(scene); yield return new WaitForSeconds(2.4f); yield return From("scene-look", scene, 6.5f); CaseVision.Look(scene); yield return new WaitForSeconds(0.1f); yield return Near("scene-look-near", scene.Items[0].position); Object.DestroyImmediate(CaseVision.Instance.gameObject);
                scene.Work.Done[0] = scene.Work.Done[2] = true; scene.MarkDone(0); scene.MarkDone(2); yield return Near("scene-marked", scene.Items[0].position); yield return Near("scene-marked-print", scene.Items[2].position);
            }
        }

        static bool Shoes(int seed) { foreach (var i in StreetEmpire.Sim.Jobs.SceneSetup.For(IncidentKind.StolenCar, seed).Items) if (i.Tag == ClueTag.Shoes) return true; return false; }
        IEnumerator From(string name, CrimeScene scene, float back) { pose = (scene.Center + new Vector3(back * 0.4f, 1.9f + back * 0.12f, -back), scene.Center + Vector3.up * 0.2f); yield return Paint(name, null); pose = null; }
        IEnumerator Near(string name, Vector3 at) { pose = (at + new Vector3(0.35f, 0.85f, -0.75f), at); yield return Paint(name, null); pose = null; }
        static (Vector3 from, Vector3 to)? pose;

        static IEnumerator Run(CaseDesk desk, CaseTalk t, int key, float seconds)
        {
            var who = TurfWar.Instance.Wearing(StreetEmpire.Sim.Jobs.SceneSetup.TurfId(StreetEmpire.Sim.Jobs.SceneSetup.Crews[t.Card.Crew]), t.Card.Look); hold = () => JobStage.Show(new StageView { Set = StageView.Interview, Key = key, Choice = t.Card.Crew, Mood = desk != null ? desk.Mood : 0, Close = desk != null && desk.OnFace, Player = GameSession.Instance.player, Others = new[] { who.transform } });
            for (float a = 0f; a < seconds; a += Time.deltaTime) { hold(); yield return null; }
        }
        static System.Action hold;

        const int W = 1170, H = 540;
        IEnumerator Paint(string name, CardCanvas card)
        {
            var cam = Camera.main; cam.aspect = W / (float)H; var rt = new RenderTexture(W, H, 24); bool room = JobStage.Active && !JobStage.Holding;
            var go = new GameObject("Late").AddComponent<LateShot>(); go.cam = cam; go.rt = rt; go.card = card != null ? card.Canvas : null; while (!go.done) { if (room) hold?.Invoke(); yield return null; } Object.Destroy(go.gameObject);
            typeof(BadgeShots).GetMethod("Log", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { name, rt }); Object.Destroy(rt);
        }

        [DefaultExecutionOrder(9000)]
        sealed class LateShot : MonoBehaviour
        {
            void Update() { if (!done && pose.HasValue) Place(); }
            void Place() { cam.transform.position = pose.Value.from; cam.transform.rotation = Quaternion.LookRotation(pose.Value.to - pose.Value.from); }
            public Camera cam; public RenderTexture rt; public bool done; public Canvas card;
            void LateUpdate()
            {
                if (done) return;
                cam.targetTexture = rt; if (pose.HasValue) { Place(); if (CaseVision.On) CaseVision.Instance.SendMessage("LateUpdate"); }
                if (card != null) { card.renderMode = RenderMode.ScreenSpaceCamera; card.worldCamera = cam; card.planeDistance = cam.nearClipPlane + 0.05f; Canvas.ForceUpdateCanvases(); var size = card.GetComponent<UnityEngine.UI.CanvasScaler>(); size.scaleFactor = H / CardCanvas.Tall; size.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize; Canvas.ForceUpdateCanvases(); if (CaseDesk.Showing) typeof(CaseDesk).GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(CaseDesk.Instance, null); Canvas.ForceUpdateCanvases(); }
                cam.Render(); if (card != null) card.renderMode = RenderMode.ScreenSpaceOverlay; cam.targetTexture = null; done = true;
            }
        }
    }
}
