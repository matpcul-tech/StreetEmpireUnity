// Capture only: 30 fps frames of the money count back room and the lead-in that sells a jacked car.
// Not part of the game. Run by name from the capture workflow.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.UI;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StreetEmpire.Tests
{
    [DefaultExecutionOrder(20000)]
    public class CaptureSnap : MonoBehaviour
    {
        public Camera cam; public RenderTexture rt; public bool done;
        public bool hideStageUi;
        void LateUpdate()
        {
            if (done || cam == null || rt == null) return;
            var overlays = new List<Canvas>();
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || !c.isActiveAndEnabled) continue;
                var root = c.rootCanvas;
                if (root != c) continue;
                if (hideStageUi && root.gameObject.name == "Job Stage UI") continue;
                if (root.renderMode == RenderMode.ScreenSpaceOverlay) overlays.Add(root);
            }
            var modes = new RenderMode[overlays.Count];
            var cams = new Camera[overlays.Count];
            var planes = new float[overlays.Count];
            for (int i = 0; i < overlays.Count; i++)
            {
                modes[i] = overlays[i].renderMode; cams[i] = overlays[i].worldCamera; planes[i] = overlays[i].planeDistance;
                overlays[i].renderMode = RenderMode.ScreenSpaceCamera; overlays[i].worldCamera = cam; overlays[i].planeDistance = cam.nearClipPlane + 0.05f;
            }
            Canvas.ForceUpdateCanvases();
            var was = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = was;
            for (int i = 0; i < overlays.Count; i++)
            {
                overlays[i].renderMode = modes[i]; overlays[i].worldCamera = cams[i]; overlays[i].planeDistance = planes[i];
            }
            done = true;
        }
    }

    [Category("Capture")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class BackRoomCapture
    {
        const int W = 1920, H = 1080, Fps = 30, Jpg = 92;
        string root;
        RenderTexture rt;
        Texture2D tex;
        Camera cam;
        PlayerMotor player;
        VehicleUser user;
        readonly List<string> takes = new List<string>();

        [TearDown]
        public void Reset()
        {
            Time.captureFramerate = 0; Time.timeScale = 1f;
            MuggerOpening.AutoStart = true; SideHustles.AutoStart = true; JobBoard.AutoStart = true;
            ShiftDirector.SpawnBodies = false; ChopShop.Reset();
            GameClock.Frozen = false;
            if (rt != null) { rt.Release(); Object.Destroy(rt); }
            if (tex != null) Object.Destroy(tex);
        }

        [UnityTest, Timeout(5400000)]
        public IEnumerator RecordBackRoomAndLeadIn()
        {
            root = Path.GetFullPath(Path.Combine(Application.dataPath, "../capture-out"));
            Directory.CreateDirectory(root);
            Time.timeScale = 1f; Time.captureFramerate = Fps;
            MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; JobBoard.AutoStart = false;
            ChopShop.Reset(); ChopShop.NextCrewDrop = float.MaxValue;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            ShiftDirector.SpawnBodies = true;
            Screen.SetResolution(W, H, false);
            Cursor.visible = false; Cursor.lockState = CursorLockMode.Locked;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = Fps;

            for (int i = 0; i < 90 && (GameSession.Instance == null || GameSession.Instance.player == null || TownLife.Instance == null || Camera.main == null); i++) yield return null;
            Assert.IsNotNull(GameSession.Instance, "session"); Assert.IsNotNull(TownLife.Instance, "town");
            player = GameSession.Instance.player; user = player.GetComponent<VehicleUser>(); cam = Camera.main;
            Assert.IsNotNull(user, "the player can use cars"); Assert.IsNotNull(cam, "game camera");

            GameClock.Frozen = true; GameClock.FrozenHour = 22f;
            HideHud();
            JobStage.Warm();
            for (int i = 0; i < 20; i++) yield return null;

            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); rt.Create();
            tex = new Texture2D(W, H, TextureFormat.RGB24, false);

            yield return RecordCarjack();
            yield return RecordDriveNight();
            yield return RecordBayPullIn();
            yield return RecordBackRoomNormal();
            yield return RecordBackRoomLong();

            File.WriteAllLines(Path.Combine(root, "takes.txt"), takes);
            Assert.Greater(takes.Count, 3, "enough takes");
        }

        IEnumerator RecordCarjack()
        {
            JobCar theirs = null; Vector3 beside = default;
            for (int tries = 0; tries < 30 && theirs == null; tries++)
            {
                if (!GameSession.Instance.SpawnPoint(out var at, 18f, 80f, 3f)) continue;
                var c = JobCar.Spawn(at, 8f); Assert.IsNotNull(c, "a traffic car"); c.stopped = true; c.jackable = true;
                yield return null;
                Vector3 side = c.transform.position - c.transform.right * 2.2f;
                bool busy = ParkedCars.Nearest(side, user.enterRange) != null;
                foreach (var free in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None))
                    if (!free.hasDriver && (free.transform.position - side).magnitude < user.enterRange + 1f) busy = true;
                if (busy) { Object.Destroy(c.gameObject); yield return null; continue; }
                theirs = c; beside = side;
            }
            Assert.IsNotNull(theirs, "a clear stretch of street to stop a car on");
            Vector3 from = beside - theirs.transform.forward * 3.2f + Vector3.up * 0.3f;
            player.Teleport(from, theirs.transform.eulerAngles.y);
            player.scriptMove = Vector2.zero;
            yield return Frames("lead-carjack", 18, null);
            player.scriptMove = new Vector2(0f, 1f);
            yield return Frames("lead-carjack", 36, () =>
            {
                Vector3 d = beside - player.transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.04f) player.transform.rotation = Quaternion.Slerp(player.transform.rotation, Quaternion.LookRotation(d), 0.2f);
            });
            player.scriptMove = Vector2.zero;
            player.Teleport(beside + Vector3.up * 0.3f, theirs.transform.eulerAngles.y);
            yield return Frames("lead-carjack", 8, null);
            user.scriptUse = true;
            yield return Frames("lead-carjack", 24, null);
            Assert.IsNotNull(user.Car, "in the jacked car");
            Assert.AreEqual("jacked", user.Car.stats.id);
            yield return Frames("lead-carjack", 36, () => { if (user.Car != null) { user.Car.scriptThrottle = 0.55f; user.Car.scriptSteer = 0.05f; } });
            if (user.Car != null) { user.Car.scriptThrottle = 0f; user.Car.scriptSteer = 0f; }
            FinishTake("lead-carjack");
        }

        IEnumerator RecordDriveNight()
        {
            Assert.IsNotNull(user.Car, "still in the jacked car");
            ChopShop.Spot(out var bay);
            yield return Frames("lead-drive-night", 135, () => SteerToward(bay, 0.72f, 18f));
            if (user.Car != null) { user.Car.scriptThrottle = 0.4f; user.Car.scriptSteer = 0f; }
            FinishTake("lead-drive-night");
        }

        IEnumerator RecordBayPullIn()
        {
            Assert.IsNotNull(user.Car, "still in the jacked car");
            Assert.IsTrue(ChopShop.Spot(out var bay), "chop bay");
            Vector3 away = bay - user.Car.transform.position; away.y = 0f;
            if (away.sqrMagnitude < 4f) away = user.Car.transform.forward;
            Vector3 start = bay - away.normalized * 22f;
            float yaw = Mathf.Atan2((bay - start).x, (bay - start).z) * Mathf.Rad2Deg;
            user.Car.Place(start, yaw);
            yield return Frames("lead-bay", 8, null);
            float t = 0f;
            while (t < 5.2f)
            {
                float dist = Flat(user.Car.transform.position, bay);
                if (dist > WeaponShop.BayReach * 0.55f) SteerToward(bay, dist > 10f ? 0.55f : 0.28f, 6f);
                else { user.Car.scriptThrottle = 0f; user.Car.scriptSteer = 0f; user.Car.scriptHandbrake = true; }
                yield return SnapFrame("lead-bay");
                t += 1f / Fps;
                if (dist <= WeaponShop.BayReach * 0.45f && Mathf.Abs(user.Car.Speed) < 0.4f && t > 3.2f) break;
            }
            user.Car.scriptHandbrake = false; user.Car.scriptThrottle = 0f; user.Car.scriptSteer = 0f;
            if (Flat(user.Car.transform.position, bay) > WeaponShop.BayReach)
            {
                user.Car.Place(bay, yaw); yield return SnapFrame("lead-bay");
            }
            FinishTake("lead-bay");
        }

        IEnumerator RecordBackRoomNormal()
        {
            Assert.IsNotNull(user.Car, "in the bay for the sale");
            Assert.IsTrue(ChopShop.Spot(out var bay), "chop bay");
            if (Flat(user.Car.transform.position, bay) > WeaponShop.BayReach) user.Car.Place(bay, user.Car.transform.eulerAngles.y);
            user.Car.scriptThrottle = 0f; user.Car.scriptSteer = 0f; user.Car.state.v = 0f;
            float wait = 0f;
            while (!JobStage.Active && wait < 6f)
            {
                yield return null; wait += 1f / Fps;
            }
            Assert.IsTrue(JobStage.Active, "TickChopSale opened the back room");
            Assert.IsTrue(JobStage.Instance.Plated, "the photoreal plated room");
            float t = 0f;
            while (JobStage.Active && t < 12f)
            {
                yield return SnapFrame("backroom-normal");
                t += 1f / Fps;
            }
            Assert.Greater(t, 4f, "the normal take ran its length");
            FinishTake("backroom-normal");
        }

        IEnumerator RecordBackRoomLong()
        {
            var boss = TownLife.Instance.TemplateFor("boss-chopshop");
            Assert.IsNotNull(boss, "boss-chopshop buyer");
            var view = new StageView { Set = StageView.Money, Key = 904, Player = player, Others = new[] { boss.transform }, Title = "THE BACK ROOM" };
            JobStage.Warm();
            for (int i = 0; i < 4; i++) { Assert.IsTrue(JobStage.Show(view)); yield return null; }
            Assert.IsTrue(JobStage.Instance.Plated, "the longer take is the plated room");
            const float seconds = 8.2f;
            for (float t = 0f; t < seconds; t += 1f / Fps)
            {
                Assert.IsTrue(JobStage.Show(view), "longer take stays up");
                yield return SnapFrame("backroom-long");
            }
            JobStage.Close();
            yield return null;
            FinishTake("backroom-long");
        }

        IEnumerator Frames(string take, int n, System.Action tick)
        {
            for (int i = 0; i < n; i++) { tick?.Invoke(); yield return SnapFrame(take); }
        }

        IEnumerator SnapFrame(string take)
        {
            HideHud();
            var snap = cam.gameObject.AddComponent<CaptureSnap>(); snap.cam = cam; snap.rt = rt;
            while (!snap.done) yield return null;
            Object.Destroy(snap);
            var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = prev;
            string dir = Path.Combine(root, take); Directory.CreateDirectory(dir);
            int n = Directory.GetFiles(dir, "frame_*.jpg").Length + 1;
            File.WriteAllBytes(Path.Combine(dir, "frame_" + n.ToString("0000") + ".jpg"), tex.EncodeToJPG(Jpg));
        }

        void FinishTake(string take)
        {
            string dir = Path.Combine(root, take);
            int n = Directory.Exists(dir) ? Directory.GetFiles(dir, "frame_*.jpg").Length : 0;
            float sec = n / (float)Fps;
            takes.Add(take + " frames=" + n + " seconds=" + sec.ToString("0.00"));
            Debug.Log("[BackRoomCapture] " + take + " " + n + " frames, " + sec.ToString("0.00") + " s");
            Assert.Greater(n, 60, take + " has enough frames");
        }

        void SteerToward(Vector3 target, float throttle, float slowAt)
        {
            var car = user.Car; if (car == null) return;
            Vector3 to = target - car.transform.position; to.y = 0f;
            float dist = to.magnitude;
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float err = Mathf.DeltaAngle(car.transform.eulerAngles.y, want);
            car.scriptSteer = Mathf.Clamp(err / 32f, -1f, 1f);
            car.scriptThrottle = dist < slowAt ? Mathf.Lerp(0.12f, throttle, dist / slowAt) : throttle;
        }

        static float Flat(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return Mathf.Sqrt(dx * dx + dz * dz); }

        static void HideHud()
        {
            var hud = GameObject.Find("HUD"); if (hud) hud.SetActive(false);
            foreach (var label in Object.FindObjectsByType<BuildLabel>(FindObjectsSortMode.None)) if (label != null) label.gameObject.SetActive(false);
            Cursor.visible = false;
        }
    }
}
