// v76z30 playtest fixes (Dec 15): Use on the phone starts the Mechanic repair with a tap or a hold and the shift counters move,
// and the player's ground shade stays on while he runs past a busy block.
// These tests go through the phone's own path: an OnScreenButton on the gamepad north button, not a keyboard key.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Multiplayer;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    static class Playtest30
    {
        /// <summary>The phone's USE button: the one in the scene when it is on, else one made the same way (gamepad north).</summary>
        public static OnScreenButton UseButton()
        {
            foreach (var b in Object.FindObjectsByType<OnScreenButton>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b.controlPath == "<Gamepad>/buttonNorth" && b.isActiveAndEnabled) return b;
            var go = new GameObject("Use30"); go.SetActive(false);
            var ob = go.AddComponent<OnScreenButton>(); ob.controlPath = "<Gamepad>/buttonNorth";
            go.SetActive(true);
            return ob;
        }

        public static int Counted()
        {
            var p = JobBridge.Current; var d = p != null ? p.Daily : null;
            return d == null ? 0 : d.C0 + d.C1 + d.C2;
        }

        public static bool PatchUnder(Transform player)
        {
            var shades = GroundShades.Instance; if (shades == null) return false;
            foreach (Transform s in shades.transform)
            {
                if (!s.gameObject.activeSelf) continue;
                var d = s.position - player.position;
                if (new Vector2(d.x, d.z).magnitude < 0.25f && Mathf.Abs(d.y) < 0.4f) return true;
            }
            return false;
        }

        /// <summary>1500 small colliders (trees, fences, props, windows) round the player, past the 768 the shade sweep can list.</summary>
        public static Transform Fill(Vector3 c, int n)
        {
            var root = new GameObject("Fill30").transform;
            for (int i = 0; i < n; i++)
            {
                var g = new GameObject("f"); g.transform.SetParent(root, false);
                float a = Random.Range(0f, Mathf.PI * 2f), r = Random.Range(8f, 55f);
                g.transform.position = c + new Vector3(Mathf.Cos(a) * r, 0.5f, Mathf.Sin(a) * r);
                g.AddComponent<BoxCollider>().size = Vector3.one * 0.4f;
            }
            Physics.SyncTransforms();
            return root;
        }

        public static void Shuffle(Transform root, Vector3 c)
        {
            foreach (Transform t in root)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), r = Random.Range(8f, 55f);
                t.position = c + new Vector3(Mathf.Cos(a) * r, 0.5f, Mathf.Sin(a) * r);
            }
            Physics.SyncTransforms();
        }

        public static void Shot(string tag, RenderTexture rt, Texture2D full, Camera cam, Vector3 at, int cropW, int cropH)
        {
            var prev = RenderTexture.active; RenderTexture.active = rt;
            Rect r = new Rect(0, 0, rt.width, rt.height);
            if (cropW > 0)
            {
                var sp = cam.WorldToScreenPoint(at);
                float x = Mathf.Clamp(sp.x * rt.width / Screen.width - cropW / 2f, 0, rt.width - cropW), y = Mathf.Clamp(sp.y * rt.height / Screen.height - cropH / 2f, 0, rt.height - cropH);
                r = new Rect(x, y, cropW, cropH);
            }
            var tex = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGB24, false);
            tex.ReadPixels(r, 0, 0); tex.Apply(); RenderTexture.active = prev;
            string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(85));
            Object.Destroy(tex);
            int parts = (b64.Length + 5999) / 6000;
            for (int i = 0; i < parts; i++)
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[FixShot30] {0} {1}/{2} {3}", tag, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
        }
    }

    [PrebuildSetup(typeof(SceneSetup))]
    public class PlaytestV76z30Tests
    {
        string prior;

        [SetUp]
        public void Begin() { prior = PlayerPrefs.GetString(JobBridge.LocalKey, ""); JobBridge.Forget(); }

        [TearDown]
        public void End()
        {
            OnlineArrival.Clear(); MuggerOpening.AutoStart = true; GameClock.Frozen = false;
            JobBridge.Forget();
            if (!string.IsNullOrEmpty(prior)) { PlayerPrefs.SetString(JobBridge.LocalKey, prior); PlayerPrefs.Save(); }
        }

        // his clip: "I hit use and it does nothing". A tap on the phone's USE (down, then up a few frames later) at the wreck starts the repair
        [UnityTest, Timeout(300000)]
        public IEnumerator TapOnPhoneUseRepairsTheWreckAndCountsTheShift()
        {
            MuggerOpening.AutoStart = false;
            OnlineArrival.Clear();
            OnlineArrival.Set("Mechanic", "", "SHIFT", 150, Vector3.zero);
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            var user = motor.GetComponent<VehicleUser>();
            CarController wreck = null;
            for (int i = 0; i < 600 && wreck == null; i++) { yield return null; wreck = Playtest29.Wreck(); }
            Assert.IsNotNull(wreck, "a wreck to fix");
            var box = wreck.GetComponent<BoxCollider>();
            motor.Teleport(wreck.transform.TransformPoint(box.center) + wreck.transform.right * (box.size.x * 0.5f + 0.9f), 0f);
            for (int i = 0; i < 20; i++) yield return null;
            Assert.AreEqual("Hold to repair.", ShiftBoard.Prompt, "beside the wreck");
            int before = Playtest30.Counted();
            float cash = GameSession.Instance.cash;
            var btn = Playtest30.UseButton();
            var ev = new PointerEventData(EventSystem.current);
            btn.OnPointerDown(ev); yield return null; yield return null; btn.OnPointerUp(ev);   // a tap, the finger is up
            float t = 0f; bool sawPercent = false;
            while (t < 6f && wreck.hp < wreck.stats.hp)
            {
                yield return null; t += Time.deltaTime;
                if (ShiftBoard.Prompt.Contains("%")) sawPercent = true;
                Assert.IsNull(user.Car, "Use put him in the car");
            }
            Assert.AreEqual(wreck.stats.hp, wreck.hp, 0.01f, "a tap repaired the wreck to full");
            yield return null; yield return null;
            Assert.Greater(Playtest30.Counted(), before, "the shift counters moved");
            Assert.Greater(GameSession.Instance.cash, cash, "the repair paid");
            Debug.Log($"[Use30] tap: repaired {wreck.stats.id} in {t:F1} s, percent shown {sawPercent}, counters {before} to {Playtest30.Counted()}, cash {cash} to {GameSession.Instance.cash}");
        }

        // holding the phone's USE repairs too, and a second shift in the same launch still counts (job tokens do not repeat)
        [UnityTest, Timeout(480000)]
        public IEnumerator HoldOnPhoneUseRepairsInTwoShiftsInOneLaunch()
        {
            MuggerOpening.AutoStart = false;
            for (int shift = 0; shift < 2; shift++)
            {
                OnlineArrival.Clear();
                OnlineArrival.Set("Mechanic", "", "SHIFT", 150, Vector3.zero);
                SceneManager.LoadScene("Eastside");
                yield return null; yield return null;
                var motor = Object.FindFirstObjectByType<PlayerMotor>();
                var user = motor.GetComponent<VehicleUser>();
                CarController wreck = null;
                for (int i = 0; i < 600 && wreck == null; i++) { yield return null; wreck = Playtest29.Wreck(); }
                Assert.IsNotNull(wreck, "a wreck to fix, shift " + shift);
                var box = wreck.GetComponent<BoxCollider>();
                motor.Teleport(wreck.transform.TransformPoint(box.center) + wreck.transform.right * (box.size.x * 0.5f + 0.9f), 0f);
                for (int i = 0; i < 20; i++) yield return null;
                int before = Playtest30.Counted();
                var btn = Playtest30.UseButton();
                var ev = new PointerEventData(EventSystem.current);
                btn.OnPointerDown(ev);
                float t = 0f;
                while (t < 6f && wreck.hp < wreck.stats.hp)
                {
                    yield return null; t += Time.deltaTime;
                    Assert.IsNull(user.Car, "Use put him in the car");
                }
                btn.OnPointerUp(ev);
                yield return null; yield return null;
                Assert.AreEqual(wreck.stats.hp, wreck.hp, 0.01f, "a hold repaired the wreck, shift " + shift);
                Assert.Greater(Playtest30.Counted(), before, "the shift counters moved, shift " + shift);
                Debug.Log($"[Use30] hold, shift {shift}: repaired in {t:F1} s, counters {before} to {Playtest30.Counted()}");
            }
        }

        // the phone showed his ground shade blinking while he ran. Round a busy block (more colliders than the sweep lists) it must stay on.
        [UnityTest, Timeout(300000)]
        public IEnumerator PlayersGroundShadeStaysOnRunningPastABusyBlock()
        {
            MuggerOpening.AutoStart = false;
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 22f;
            var shades = GroundShades.Instance; Assert.IsNotNull(shades, "the ground shades");
            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            var player = motor.transform;
            Vector3 c = player.position;
            for (int i = 0; i < 90; i++) yield return null;
            int natural = 0, naturalMiss = 0;
            for (int i = 0; i < 180; i++)
            {
                float a = i * 0.05f; motor.Teleport(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3f, 0f);
                yield return null; natural++; if (!Playtest30.PatchUnder(player)) naturalMiss++;
            }
            var fill = Playtest30.Fill(c, 1500);
            for (int i = 0; i < 30; i++) yield return null;
            int busy = 0, busyMiss = 0;
            for (int i = 0; i < 480; i++)
            {
                float a = i * 0.05f; motor.Teleport(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3f, 0f);
                if (i % 20 == 0) Playtest30.Shuffle(fill, c);
                yield return null; busy++; if (!Playtest30.PatchUnder(player)) busyMiss++;
            }
            Object.Destroy(fill.gameObject);
            Debug.Log($"[Shade30] natural block: {naturalMiss} of {natural} frames without his patch; busy block (1500 colliders): {busyMiss} of {busy}");
            Assert.AreEqual(0, naturalMiss, "his patch is under him every frame on the plain block");
            Assert.AreEqual(0, busyMiss, "his patch is under him every frame past a busy block");
        }
    }

    // Photos: run by name. The player's shade frame by frame past a busy block at night, and the repair from a tap.
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class PlaytestV76z30Shots
    {
        string prior;

        [SetUp]
        public void Begin() { prior = PlayerPrefs.GetString(JobBridge.LocalKey, ""); JobBridge.Forget(); }

        [TearDown]
        public void End()
        {
            OnlineArrival.Clear(); LookChoice.Clear(); MuggerOpening.AutoStart = true; GameClock.Frozen = false;
            JobBridge.Forget();
            if (!string.IsNullOrEmpty(prior)) { PlayerPrefs.SetString(JobBridge.LocalKey, prior); PlayerPrefs.Save(); }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ShadeFramesRunningPastABusyBlock()
        {
            MuggerOpening.AutoStart = false;
            OnlineArrival.Clear();
            OnlineArrival.Set("Mechanic", "", "SHIFT", 150, Vector3.zero);
            LookChoice.Set("mech-m-1");
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 22f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            var wear = motor.GetComponent<RoleWear>(); if (wear != null) wear.Apply();
            var cam = Camera.main; var player = motor.transform;
            var rt = new RenderTexture(1280, 590, 24); var full = new Texture2D(1280, 590, TextureFormat.RGB24, false);
            Vector3 c = player.position;
            for (int i = 0; i < 90; i++) yield return null;
            var fill = Playtest30.Fill(c, 1500);
            for (int i = 0; i < 30; i++) yield return null;
            int shots = 0, missing = 0, total = 0;
            for (int i = 0; i < 400; i++)
            {
                float a = i * 0.05f; motor.Teleport(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3f, (a * Mathf.Rad2Deg) + 90f);
                if (i % 20 == 0) Playtest30.Shuffle(fill, c);
                yield return null;
                bool patch = Playtest30.PatchUnder(player); total++; if (!patch) missing++;
                if (i % 40 == 5 && shots < 10)
                {
                    var snap = cam.gameObject.AddComponent<LateSnap>(); snap.cam = cam; snap.rt = rt;
                    while (!snap.done) yield return null;
                    Object.Destroy(snap);
                    Playtest30.Shot("shade-" + shots + "-patch-" + patch, rt, full, cam, player.position + Vector3.up * 0.9f, 480, 330);
                    shots++;
                }
            }
            Object.Destroy(fill.gameObject);
            Debug.Log($"[Shade30] frames without his patch: {missing} of {total}");
            rt.Release();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator RepairFramesFromATap()
        {
            MuggerOpening.AutoStart = false;
            OnlineArrival.Clear();
            OnlineArrival.Set("Mechanic", "", "SHIFT", 150, Vector3.zero);
            LookChoice.Set("mech-m-1");
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            GameClock.Frozen = true; GameClock.FrozenHour = 21f;
            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            var wear = motor.GetComponent<RoleWear>(); if (wear != null) wear.Apply();
            var user = motor.GetComponent<VehicleUser>();
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 590, 24); var full = new Texture2D(1280, 590, TextureFormat.RGB24, false);
            CarController wreck = null;
            for (int i = 0; i < 600 && wreck == null; i++) { yield return null; wreck = Playtest29.Wreck(); }
            if (wreck == null) { Debug.Log("[FixShot30] no wreck"); yield break; }
            var wb = wreck.GetComponent<BoxCollider>();
            motor.Teleport(wreck.transform.TransformPoint(wb.center) + wreck.transform.right * (wb.size.x * 0.5f + 0.9f), 0f);
            for (int i = 0; i < 45; i++) yield return null;
            var s1 = cam.gameObject.AddComponent<LateSnap>(); s1.cam = cam; s1.rt = rt; while (!s1.done) yield return null; Object.Destroy(s1);
            Playtest30.Shot("repair-0-before-tap-hp" + Mathf.RoundToInt(wreck.hp) + "-prompt-" + ShiftBoard.Prompt.Replace(' ', '_'), rt, full, cam, wreck.transform.position, 0, 0);
            var btn = Playtest30.UseButton(); var ev = new PointerEventData(EventSystem.current);
            btn.OnPointerDown(ev); yield return null; yield return null; btn.OnPointerUp(ev);
            float t = 0f; bool mid = false;
            while (t < 6f && wreck.hp < wreck.stats.hp)
            {
                yield return null; t += Time.deltaTime;
                if (!mid && t > 1.2f)
                {
                    mid = true;
                    var s2 = cam.gameObject.AddComponent<LateSnap>(); s2.cam = cam; s2.rt = rt; while (!s2.done) yield return null; Object.Destroy(s2);
                    Playtest30.Shot("repair-1-after-tap-finger-up-incar-" + (user.Car != null) + "-prompt-" + ShiftBoard.Prompt.Replace(' ', '_').Replace('%', 'p'), rt, full, cam, wreck.transform.position, 0, 0);
                }
            }
            for (int i = 0; i < 10; i++) yield return null;
            var s3 = cam.gameObject.AddComponent<LateSnap>(); s3.cam = cam; s3.rt = rt; while (!s3.done) yield return null; Object.Destroy(s3);
            Playtest30.Shot("repair-2-done-hp" + Mathf.RoundToInt(wreck.hp) + "-of" + Mathf.RoundToInt(wreck.stats.hp) + "-counters" + Playtest30.Counted(), rt, full, cam, wreck.transform.position, 0, 0);
            Debug.Log($"[Use30] tap frames: hp {wreck.hp} of {wreck.stats.hp}, counters {Playtest30.Counted()}, in car {user.Car != null}");
            rt.Release();
        }
    }
}
