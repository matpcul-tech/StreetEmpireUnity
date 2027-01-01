// Pictures of the side choice, a chapter card, the patrol car with its lights on, and both endings. Logged like LookShots.
// The cards are IMGUI, so each is painted over the camera's picture from inside an OnGUI (see MenuCaptureTests).
using System.Collections;
using System.Linq;
using System.Reflection;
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
            var book = new GameObject("Title"); var title = book.AddComponent<TitleScreen>(); title.Portraits = Portraits(); yield return null;
            title.PressNewGame(); yield return Paint("badge-1-sides", title, null);
            Object.Destroy(book);
            ShiftDirector.SpawnBodies = true; TitleScreen.Loader = n => SceneManager.LoadScene(n);
            Assert.IsTrue(BadgeStory.StartNew(false)); yield return null; yield return null;
            float until = Time.realtimeSinceStartup + 30f; while (!StoryCard.Showing && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Paint("badge-2-chapter", StoryCard.Instance, Camera.main);
            StoryCard.Instance.Press(); until = Time.realtimeSinceStartup + 20f;
            CarController car = null;
            while (car == null && Time.realtimeSinceStartup < until) { yield return null; car = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Patrol car"); }
            Assert.IsNotNull(car, "a patrol car is parked for him");
            Debug.Log("[Badge] prompt: " + ShiftBoard.Prompt + " | car " + Vector3.Distance(car.transform.position, GameSession.Instance.player.transform.position).ToString("0") + " m");
            var t = car.transform; var pm = GameSession.Instance.player;
            pm.Teleport(t.position - t.right * 2.1f + t.forward * 0.6f + Vector3.up * 0.2f, t.eulerAngles.y + 200f);
            GameClock.Frozen = true;
            foreach (var (when, hour) in new[] { ("day", 14f), ("night", 21f) })
            {
                GameClock.FrozenHour = hour; for (int i = 0; i < 30; i++) yield return null;
                car.GetComponent<EmergencyLights>().enabled = false; var l = car.GetComponent<EmergencyLights>(); l.enabled = true; l.on = true;
                yield return Snap("badge-3-car-" + when, t.position - t.right * 5.2f + t.forward * 4.2f + Vector3.up * 1.9f, t.position + Vector3.up * 0.9f);
                l.on = true; yield return Snap("badge-4-bar-" + when, t.position - t.right * 2.6f + t.forward * 2.2f + Vector3.up * 2.5f, t.position + Vector3.up * 1.5f);
            }
            GameClock.Frozen = false;
            var user = pm.GetComponent<StreetEmpire.Player.VehicleUser>();
            StoryEnding.Badge(BadgeStory.Save); yield return new WaitForSecondsRealtime(3f); yield return Paint("badge-5-end-early", StoryCard.Instance, Camera.main);
            yield return new WaitForSecondsRealtime(8f); yield return Paint("badge-6-end", StoryCard.Instance, Camera.main);
            StoryCard.Instance.Press(); yield return null;
            StoryEnding.Allow = true; StoryEnding.Street(GameSession.Instance); until = Time.realtimeSinceStartup + 20f; while (!StoryCard.Showing && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(11f); yield return Paint("badge-7-street-end", StoryCard.Instance, Camera.main);
        }

        static RolePortraitTable Portraits()
        {
#if UNITY_EDITOR
            foreach (var g in UnityEditor.AssetDatabase.FindAssets("t:RolePortraitTable")) return UnityEditor.AssetDatabase.LoadAssetAtPath<RolePortraitTable>(UnityEditor.AssetDatabase.GUIDToAssetPath(g));
#endif
            return null;
        }

        const int W = 1170, H = 540;

        IEnumerator Snap(string name, Vector3 from, Vector3 look)
        {
            var cam = Camera.main; cam.aspect = W / (float)H; var rt = new RenderTexture(W, H, 24);
            var snap = cam.gameObject.AddComponent<LastSnap>(); snap.cam = cam; snap.rt = rt; snap.pose = (from, Quaternion.LookRotation(look - from), 50f); while (!snap.done) yield return null; Object.Destroy(snap);
            Log(name, rt); Object.Destroy(rt);
        }

        IEnumerator Paint(string name, MonoBehaviour card, Camera cam)
        {
            RenderTexture back = null;
            if (cam != null) { cam.aspect = W / (float)H; back = new RenderTexture(W, H, 24); var go = new GameObject("Late").AddComponent<LateShot>(); go.cam = cam; go.rt = back; while (!go.done) yield return null; Object.Destroy(go.gameObject); }
            var p = new GameObject("Painter").AddComponent<Painter>(); p.card = card; p.back = back; p.shot = name;
            for (int i = 0; i < 10 && !p.done; i++) yield return null;
            Assert.IsTrue(p.done, name + " was painted"); Object.Destroy(p.gameObject); if (back != null) Object.Destroy(back);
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
            void LateUpdate() { if (done) return; cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; done = true; }
        }

        sealed class Painter : MonoBehaviour
        {
            public MonoBehaviour card; public RenderTexture back; public string shot; public bool done;
            void OnGUI()
            {
                if (done || card == null || Event.current.type != EventType.Repaint) return;
                int w = Screen.width > 16 ? Screen.width : W, h = Screen.height > 16 ? Screen.height : H;
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32); var prev = RenderTexture.active; RenderTexture.active = rt;
                GL.PushMatrix(); GL.LoadPixelMatrix(0, w, h, 0); GL.Clear(true, true, Color.black);
                if (back != null) GUI.DrawTexture(new Rect(0, 0, w, h), back);
                try { card.GetType().GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(card, null); }
                catch (TargetInvocationException ex) when (ex.InnerException != null && ex.InnerException.GetType().Name.Contains("ExitGUI")) { }
                GL.PopMatrix(); RenderTexture.active = prev; Log(shot, rt); RenderTexture.ReleaseTemporary(rt); done = true;
            }
        }
    }
}
