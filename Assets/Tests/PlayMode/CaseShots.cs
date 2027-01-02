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
        [TearDown] public void Reset() { if (CaseDesk.Instance != null) Object.DestroyImmediate(CaseDesk.Instance.gameObject); ShiftDirector.SpawnBodies = false; OnlineArrival.Clear(); SaveGame.Wipe(); CaseMemory.Reset(); Time.timeScale = 1f; }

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
            desk.OpenNotes(true); desk.Cross(0); yield return Paint("case-2-notebook", desk.View); desk.Bring(scene.Setup.Culprit);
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

        static IEnumerator Run(CaseDesk desk, CaseTalk t, int key, float seconds)
        {
            var who = TurfWar.Instance.Wearing(StreetEmpire.Sim.Jobs.SceneSetup.TurfId(StreetEmpire.Sim.Jobs.SceneSetup.Crews[t.Card.Crew]), t.Card.Look); hold = () => JobStage.Show(new StageView { Set = StageView.Interview, Key = key, Choice = t.Card.Crew, Mood = desk != null ? desk.Mood : 0, Answered = desk != null && desk.Replying, Player = GameSession.Instance.player, Others = new[] { who.transform } });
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
            public Camera cam; public RenderTexture rt; public bool done; public Canvas card;
            void LateUpdate()
            {
                if (done) return;
                cam.targetTexture = rt;
                if (card != null) { card.renderMode = RenderMode.ScreenSpaceCamera; card.worldCamera = cam; card.planeDistance = cam.nearClipPlane + 0.05f; Canvas.ForceUpdateCanvases(); var size = card.GetComponent<UnityEngine.UI.CanvasScaler>(); size.scaleFactor = H / CardCanvas.Tall; size.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize; Canvas.ForceUpdateCanvases(); if (CaseDesk.Showing) typeof(CaseDesk).GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(CaseDesk.Instance, null); Canvas.ForceUpdateCanvases(); }
                cam.Render(); if (card != null) card.renderMode = RenderMode.ScreenSpaceOverlay; cam.targetTexture = null; done = true;
            }
        }
    }
}
