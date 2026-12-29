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

namespace StreetEmpire.Tests
{
    [DefaultExecutionOrder(20000)]
    public class CaptureSnap : MonoBehaviour
    {
        public Camera cam; public RenderTexture rt; public bool done;
        public bool includeStageUi;
        void LateUpdate()
        {
            if (done || cam == null || rt == null) return;
            var overlays = new List<Canvas>();
            if (includeStageUi)
            {
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    if (c == null || !c.isActiveAndEnabled) continue;
                    var root = c.rootCanvas;
                    if (root != c) continue;
                    // Only the scene letterbox. HUD, sticks, and other overlays stay out.
                    if (root.gameObject.name == "Job Stage UI" && root.renderMode == RenderMode.ScreenSpaceOverlay) overlays.Add(root);
                }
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
        bool stageUi;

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

            // Back room first, so a later lead-in cannot cost the payoff takes.
            yield return RecordBackRoomNormal();
            yield return RecordBackRoomLong();
            WriteTakes();
            AssertBackRoomFootage();

            yield return RecordLeadIns();
            WriteTakes();
        }

        IEnumerator RecordBackRoomNormal()
        {
            stageUi = true;
            yield return EnsureJackedCar();
            if (!ParkInBayStopped())
            {
                Debug.LogWarning("[BackRoomCapture] could not park a jacked car in the bay; showing the room directly");
                yield return ShowRoom("backroom-normal", 5.2f, true);
                FinishTake("backroom-normal", false);
                yield break;
            }
            float wait = 0f;
            while (!JobStage.Active && wait < 6f) { yield return null; wait += 1f / Fps; }
            if (!JobStage.Active || JobStage.Instance == null || !JobStage.Instance.Plated)
            {
                Debug.LogWarning("[BackRoomCapture] TickChopSale did not open the plated room; showing it directly");
                yield return ShowRoom("backroom-normal", 5.2f, true);
                FinishTake("backroom-normal", false);
                yield break;
            }
            float t = 0f;
            while (JobStage.Active && t < 12f)
            {
                yield return SnapFrame("backroom-normal");
                t += 1f / Fps;
            }
            FinishTake("backroom-normal", false);
        }

        IEnumerator RecordBackRoomLong()
        {
            stageUi = true;
            yield return ShowRoom("backroom-long", 8.2f, false);
            FinishTake("backroom-long", false);
        }

        IEnumerator ShowRoom(string take, float seconds, bool holdAtEnd)
        {
            var boss = TownLife.Instance != null ? TownLife.Instance.TemplateFor("boss-chopshop") : null;
            if (boss == null)
            {
                Debug.LogWarning("[BackRoomCapture] boss-chopshop missing");
                yield break;
            }
            if (JobStage.Active) JobStage.Close();
            yield return null;
            var view = new StageView { Set = StageView.Money, Key = take == "backroom-long" ? 904 : 903, Player = player, Others = new[] { boss.transform }, Title = "THE BACK ROOM" };
            JobStage.Warm();
            for (int i = 0; i < 4; i++) { JobStage.Show(view); yield return null; }
            if (JobStage.Instance == null || !JobStage.Instance.Plated) Debug.LogWarning("[BackRoomCapture] " + take + " is not plated");
            float holdAfter = holdAtEnd ? 4.6f : 0f;
            float play = holdAtEnd ? Mathf.Max(0.6f, seconds - holdAfter) : seconds;
            for (float t = 0f; t < play; t += 1f / Fps)
            {
                JobStage.Show(view);
                yield return SnapFrame(take);
            }
            if (holdAtEnd)
            {
                JobStage.Hold(holdAfter, "", true);
                float t = 0f;
                while (JobStage.Active && t < holdAfter + 0.4f)
                {
                    yield return SnapFrame(take);
                    t += 1f / Fps;
                }
            }
            JobStage.Close();
            yield return null;
        }

        IEnumerator RecordLeadIns()
        {
            stageUi = false;
            yield return SafeLead("lead-carjack", RecordCarjack);
            yield return SafeLead("lead-drive-night", RecordDriveNight);
            yield return SafeLead("lead-bay", RecordBayPullIn);
        }

        IEnumerator SafeLead(string take, System.Func<IEnumerator> body)
        {
            var e = body();
            while (true)
            {
                object current = null;
                bool more;
                try { more = e.MoveNext(); if (more) current = e.Current; }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("[BackRoomCapture] " + take + " stopped: " + ex.Message);
                    FinishTake(take, true);
                    yield break;
                }
                if (!more) break;
                yield return current;
            }
            FinishTake(take, true);
        }

        IEnumerator RecordCarjack()
        {
            if (user.Car != null) { user.Exit(); yield return null; yield return null; }
            JobCar theirs = null; Vector3 beside = default;
            for (int tries = 0; tries < 30 && theirs == null; tries++)
            {
                if (!GameSession.Instance.SpawnPoint(out var at, 18f, 80f, 3f)) continue;
                var c = JobCar.Spawn(at, 8f); if (c == null) continue; c.stopped = true; c.jackable = true;
                yield return null;
                Vector3 side = c.transform.position - c.transform.right * 2.2f;
                bool busy = ParkedCars.Nearest(side, user.enterRange) != null;
                foreach (var free in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None))
                    if (!free.hasDriver && (free.transform.position - side).magnitude < user.enterRange + 1f) busy = true;
                if (busy) { Object.Destroy(c.gameObject); yield return null; continue; }
                theirs = c; beside = side;
            }
            if (theirs == null) { Debug.LogWarning("[BackRoomCapture] no carjack street"); yield break; }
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
            if (user.Car == null) { Debug.LogWarning("[BackRoomCapture] carjack did not put the player in the car"); yield break; }
            yield return Frames("lead-carjack", 36, () => DriveStraight(0.55f));
            StopCar();
        }

        IEnumerator RecordDriveNight()
        {
            yield return EnsureJackedCar();
            if (user.Car == null) { Debug.LogWarning("[BackRoomCapture] no car for the night drive"); yield break; }
            if (!PickStraightRoad(out var start, out var yaw))
            {
                Debug.LogWarning("[BackRoomCapture] no clear straight road; driving along the car heading");
                start = user.Car.transform.position; yaw = user.Car.transform.eulerAngles.y;
            }
            user.Car.Place(start, yaw);
            yield return Frames("lead-drive-night", 8, null);
            yield return Frames("lead-drive-night", 127, () => DriveStraight(0.7f));
            StopCar();
        }

        IEnumerator RecordBayPullIn()
        {
            yield return EnsureJackedCar();
            if (user.Car == null) { Debug.LogWarning("[BackRoomCapture] no car for the bay pull-in"); yield break; }
            if (!ChopShop.Spot(out var bay)) { Debug.LogWarning("[BackRoomCapture] no chop bay"); yield break; }
            Vector3 start = ApproachStart(bay);
            float yaw = Mathf.Atan2((bay - start).x, (bay - start).z) * Mathf.Rad2Deg;
            user.Car.Place(start, yaw);
            yield return Frames("lead-bay", 8, null);
            float t = 0f;
            // Leave while the car is still rolling in. Sitting still in the bay sells it after ChopRule.SellSeconds.
            while (t < 4.6f && user.Car != null && !JobStage.Active)
            {
                float dist = Flat(user.Car.transform.position, bay);
                if (dist > 9f) SteerToward(bay, dist > 14f ? 0.55f : 0.32f, 8f);
                else DriveStraight(0.22f);
                yield return SnapFrame("lead-bay");
                t += 1f / Fps;
                if (dist < WeaponShop.BayReach && t > 3.2f) break;
            }
            StopCar();
            // Keep the car out of a completed sale so this take cannot eat the next one.
            if (user.Car != null && ChopShop.Spot(out bay) && Flat(user.Car.transform.position, bay) <= WeaponShop.BayReach)
            {
                Vector3 away = user.Car.transform.position - bay; away.y = 0f;
                if (away.sqrMagnitude < 1f) away = -user.Car.transform.forward;
                user.Car.Place(bay + away.normalized * (WeaponShop.BayReach + 4f), user.Car.transform.eulerAngles.y);
            }
        }

        IEnumerator EnsureJackedCar()
        {
            if (user.Car != null && user.Car.stats != null && user.Car.stats.id == "jacked") yield break;
            if (user.Car != null) { user.Exit(); yield return null; yield return null; }
            JobCar theirs = null; Vector3 beside = default;
            for (int tries = 0; tries < 24 && theirs == null; tries++)
            {
                if (!GameSession.Instance.SpawnPoint(out var at, 12f, 70f, 3f)) continue;
                var c = JobCar.Spawn(at, 8f); if (c == null) continue; c.stopped = true; c.jackable = true;
                yield return null;
                beside = c.transform.position - c.transform.right * 2.2f;
                theirs = c;
            }
            if (theirs == null) yield break;
            player.Teleport(beside + Vector3.up * 0.3f, theirs.transform.eulerAngles.y);
            yield return null; yield return null;
            user.scriptUse = true;
            for (int i = 0; i < 12 && user.Car == null; i++) yield return null;
        }

        bool ParkInBayStopped()
        {
            if (user.Car == null || user.Car.stats == null || user.Car.stats.id != "jacked") return false;
            if (!ChopShop.Spot(out var bay)) return false;
            user.Car.Place(bay, user.Car.transform.eulerAngles.y);
            StopCar();
            user.Car.state.v = 0f;
            return Flat(user.Car.transform.position, bay) <= WeaponShop.BayReach;
        }

        bool PickStraightRoad(out Vector3 start, out float yaw)
        {
            start = default; yaw = 0f;
            var s = GameSession.Instance;
            if (s == null || s.streetX == null || s.streetZ == null) return false;
            float best = -1f; Vector3 bestStart = default; float bestYaw = 0f;
            foreach (var z in s.streetZ)
            {
                ScoreRoad(new Vector3(s.spanX.x + 8f, 0f, z), Vector3.right, s.spanX.y - s.spanX.x - 16f, ref best, ref bestStart, ref bestYaw);
                ScoreRoad(new Vector3(s.spanX.y - 8f, 0f, z), Vector3.left, s.spanX.y - s.spanX.x - 16f, ref best, ref bestStart, ref bestYaw);
            }
            foreach (var x in s.streetX)
            {
                ScoreRoad(new Vector3(x, 0f, s.spanZ.x + 8f), Vector3.forward, s.spanZ.y - s.spanZ.x - 16f, ref best, ref bestStart, ref bestYaw);
                ScoreRoad(new Vector3(x, 0f, s.spanZ.y - 8f), Vector3.back, s.spanZ.y - s.spanZ.x - 16f, ref best, ref bestStart, ref bestYaw);
            }
            if (best < 28f) return false;
            start = bestStart; yaw = bestYaw; return true;
        }

        static void ScoreRoad(Vector3 start, Vector3 dir, float length, ref float best, ref Vector3 bestStart, ref float bestYaw)
        {
            float clear = 0f;
            for (float d = 0f; d <= length; d += 4f)
            {
                Vector3 p = start + dir * d;
                if (!RoadClear(p)) break;
                clear = d;
            }
            if (clear > best) { best = clear; bestStart = start; bestYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; }
        }

        static bool RoadClear(Vector3 p)
        {
            foreach (var c in Physics.OverlapSphere(p + Vector3.up, 2.2f, ~0, QueryTriggerInteraction.Ignore))
                if (c != null && c.GetComponentInParent<BuildingMarker>() != null) return false;
            return true;
        }

        Vector3 ApproachStart(Vector3 bay)
        {
            var s = GameSession.Instance;
            Vector3 best = bay - Vector3.forward * 22f; float bestD = 999f;
            if (s != null && s.streetX != null && s.streetZ != null)
            {
                foreach (var x in s.streetX) foreach (var z in s.streetZ)
                {
                    var p = new Vector3(x, 0f, z);
                    float d = Flat(p, bay);
                    if (d > 16f && d < 28f && d < bestD && RoadClear(p)) { bestD = d; best = p; }
                }
            }
            if (bestD > 100f)
            {
                Vector3 away = user.Car != null ? user.Car.transform.position - bay : Vector3.back;
                away.y = 0f; if (away.sqrMagnitude < 1f) away = Vector3.back;
                best = bay + away.normalized * 22f;
            }
            return best;
        }

        IEnumerator Frames(string take, int n, System.Action tick)
        {
            for (int i = 0; i < n; i++) { tick?.Invoke(); yield return SnapFrame(take); }
        }

        IEnumerator SnapFrame(string take)
        {
            HideHud();
            var snap = cam.gameObject.AddComponent<CaptureSnap>(); snap.cam = cam; snap.rt = rt; snap.includeStageUi = stageUi;
            while (!snap.done) yield return null;
            Object.Destroy(snap);
            var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = prev;
            string dir = Path.Combine(root, take); Directory.CreateDirectory(dir);
            int n = Directory.GetFiles(dir, "frame_*.jpg").Length + 1;
            File.WriteAllBytes(Path.Combine(dir, "frame_" + n.ToString("0000") + ".jpg"), tex.EncodeToJPG(Jpg));
        }

        void FinishTake(string take, bool lead)
        {
            string dir = Path.Combine(root, take);
            int n = Directory.Exists(dir) ? Directory.GetFiles(dir, "frame_*.jpg").Length : 0;
            float sec = n / (float)Fps;
            string line = take + " frames=" + n + " seconds=" + sec.ToString("0.00");
            takes.RemoveAll(s => s.StartsWith(take + " "));
            takes.Add(line);
            Debug.Log("[BackRoomCapture] " + line);
            if (!lead && n < 90) Debug.LogWarning("[BackRoomCapture] " + take + " is short");
        }

        void WriteTakes()
        {
            File.WriteAllLines(Path.Combine(root, "takes.txt"), takes);
        }

        void AssertBackRoomFootage()
        {
            int normal = CountFrames("backroom-normal");
            int longer = CountFrames("backroom-long");
            Assert.Greater(normal, 90, "normal back room frames");
            Assert.Greater(longer, 180, "longer back room frames");
        }

        int CountFrames(string take)
        {
            string dir = Path.Combine(root, take);
            return Directory.Exists(dir) ? Directory.GetFiles(dir, "frame_*.jpg").Length : 0;
        }

        void DriveStraight(float throttle)
        {
            var car = user.Car; if (car == null) return;
            car.scriptThrottle = throttle; car.scriptSteer = 0f; car.scriptHandbrake = false;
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
            car.scriptHandbrake = false;
        }

        void StopCar()
        {
            if (user.Car == null) return;
            user.Car.scriptThrottle = 0f; user.Car.scriptSteer = 0f; user.Car.scriptHandbrake = false;
        }

        static float Flat(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return Mathf.Sqrt(dx * dx + dz * dz); }

        static void HideHud()
        {
            var hud = GameObject.Find("HUD"); if (hud) hud.SetActive(false);
            foreach (var label in Object.FindObjectsByType<BuildLabel>(FindObjectsSortMode.None)) if (label != null) label.gameObject.SetActive(false);
            foreach (var stick in Object.FindObjectsByType<StickZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (stick != null) stick.gameObject.SetActive(false);
            foreach (var look in Object.FindObjectsByType<TouchLookArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (look != null) look.gameObject.SetActive(false);
            Cursor.visible = false;
        }
    }
}
