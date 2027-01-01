// Pictures of the side choice, a chapter card, the patrol car with its lights on, and both endings. Logged like LookShots.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class BadgeShots
    {
        [TearDown] public void Reset() { ShiftDirector.SpawnBodies = false; SaveGame.Wipe(); TitleScreen.Loader = n => SceneManager.LoadSceneAsync(n); GameClock.Frozen = false; Time.timeScale = 1f; }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheBadgeOnCamera()
        {
            SaveGame.Wipe(); Screen.SetResolution(1170, 540, false); yield return null;
            var book = new GameObject("Title"); var title = book.AddComponent<TitleScreen>(); title.Portraits = MenuCaptureTests.LoadPortraits(); yield return null;
            title.PressNewGame(); var eye = new GameObject("Eye").AddComponent<Camera>(); yield return null; yield return Paint("badge-1-sides", title.Sides.View, eye); Object.Destroy(eye.gameObject);
            Object.Destroy(book);
            ShiftDirector.SpawnBodies = true; TitleScreen.Loader = n => SceneManager.LoadScene(n);
            Assert.IsTrue(BadgeStory.StartNew(false)); yield return null; yield return null;
            float until = Time.realtimeSinceStartup + 30f; // batch mode draws nothing by itself, and a body no camera has drawn keeps the pose it was built in: draw as a phone would
            var eyes = new RenderTexture(W, H, 24);
            while (!StoryCard.Showing && Time.realtimeSinceStartup < until) { var c = Camera.main; if (c != null) { c.targetTexture = eyes; c.Render(); c.targetTexture = null; } yield return null; }
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Paint("badge-2-chapter", StoryCard.Instance.View, Camera.main);
            StoryCard.Instance.Press(); until = Time.realtimeSinceStartup + 20f;
            CarController car = null;
            while (car == null && Time.realtimeSinceStartup < until) { yield return null; car = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Patrol car"); }
            Assert.IsNotNull(car, "a patrol car is parked for him");
            Debug.Log("[Badge] prompt: " + ShiftBoard.Prompt + " | car " + Vector3.Distance(car.transform.position, GameSession.Instance.player.transform.position).ToString("0") + " m");
            var t = car.transform; var pm = GameSession.Instance.player;
            pm.Teleport(t.position - t.right * 2.1f + t.forward * 0.6f + Vector3.up * 0.2f, t.eulerAngles.y + 200f);
            GameClock.Frozen = true; GameSession.Instance.GetComponent<ShiftDirector>().enabled = false;   // it would turn the roof lights off between calls
            foreach (var (when, hour) in new[] { ("day", 14f), ("night", 21f) })
            {
                GameClock.FrozenHour = hour; for (int i = 0; i < 30; i++) yield return null;
                car.GetComponent<EmergencyLights>().enabled = false; var l = car.GetComponent<EmergencyLights>(); l.enabled = true; l.on = true;
                yield return Snap("badge-3-car-" + when, t.position - t.right * 5.2f + t.forward * 4.2f + Vector3.up * 1.9f, t.position + Vector3.up * 0.9f);
                l.on = true; yield return Snap("badge-4-bar-" + when, t.position - t.right * 2.6f + t.forward * 2.2f + Vector3.up * 2.5f, t.position + Vector3.up * 1.5f);
            }
            GameClock.Frozen = false; GameSession.Instance.GetComponent<ShiftDirector>().enabled = true;
            var user = pm.GetComponent<StreetEmpire.Player.VehicleUser>();
            StoryEnding.Badge(BadgeStory.Save); yield return new WaitForSecondsRealtime(3f); yield return Paint("badge-5-end-early", StoryCard.Instance.View, Camera.main);
            yield return new WaitForSecondsRealtime(8f); yield return Paint("badge-6-end", StoryCard.Instance.View, Camera.main);
            StoryCard.Instance.Press(); yield return null;
            StoryEnding.Allow = true; StoryEnding.Street(GameSession.Instance); until = Time.realtimeSinceStartup + 20f; while (!StoryCard.Showing && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(11f); yield return Paint("badge-7-street-end", StoryCard.Instance.View, Camera.main);
        }

        const int W = 1170, H = 540;

        IEnumerator Snap(string name, Vector3 from, Vector3 look)
        {
            var cam = Camera.main; cam.aspect = W / (float)H; var rt = new RenderTexture(W, H, 24);
            var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (from, Quaternion.LookRotation(look - from), 50f); while (!snap.done) yield return null; Object.Destroy(snap);
            Log(name, rt); Object.Destroy(rt);
        }

        /// <summary>The card's own canvas handed to the camera for one frame, over whatever the camera sees.</summary>
        IEnumerator Paint(string name, CardCanvas card, Camera cam)
        {
            cam.aspect = W / (float)H; var rt = new RenderTexture(W, H, 24);
            var go = new GameObject("Late").AddComponent<LateShot>(); go.cam = cam; go.rt = rt; go.card = card.Canvas; while (!go.done) yield return null; Object.Destroy(go.gameObject);
            Log(name, rt); Object.Destroy(rt);
        }

        static void Log(string name, RenderTexture rt)
        {
            var prev = RenderTexture.active; RenderTexture.active = rt; var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = prev;
            string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(85)); int parts = (b64.Length + 5999) / 6000; Object.Destroy(tex);
            for (int i = 0; i < parts; i++) Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LookShot] {0} {1}/{2} {3}", name, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
        }

        [DefaultExecutionOrder(9000)]
        sealed class LateShot : MonoBehaviour
        {
            public Camera cam; public RenderTexture rt; public bool done;
            public Canvas card;
            void LateUpdate()
            {
                if (done) return;
                cam.targetTexture = rt; card.renderMode = RenderMode.ScreenSpaceCamera; card.worldCamera = cam; card.planeDistance = cam.nearClipPlane + 0.05f; Canvas.ForceUpdateCanvases();
                var sides = card.GetComponentInParent<SidePicker>(); if (sides != null) { card.GetComponent<UnityEngine.UI.CanvasScaler>().scaleFactor = H / CardCanvas.Tall; card.GetComponent<UnityEngine.UI.CanvasScaler>().uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize; Canvas.ForceUpdateCanvases(); sides.Build(); Canvas.ForceUpdateCanvases(); }
                cam.Render(); card.renderMode = RenderMode.ScreenSpaceOverlay; cam.targetTexture = null; done = true;
            }
        }
    }
}
