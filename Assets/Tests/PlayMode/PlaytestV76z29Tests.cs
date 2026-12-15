// v76z29 playtest fixes (Dec 15): the limo and the wide trucks at a road vehicle's size, a shift wreck that is a plain car,
// and Use that works a shift job in reach instead of getting in the car.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim.Jobs;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    static class Playtest29
    {
        public static Vector3 SizeOf(string kind)
        {
            var m = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).FirstOrDefault(x => x.kind == "parked car" && x.model == kind);
            if (m == null) return Vector3.zero;
            var box = m.GetComponent<BoxCollider>();
            return box != null ? box.size : Vector3.zero;
        }

        public static CarController Wreck()
        {
            foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None))
                if (c != null && c.stats != null && c.stats.hp > 0f && !c.bike && WreckRule.NeedsWork(c.hp, c.stats.hp)) return c;
            return null;
        }

        public static void Shot(string tag, Camera cam, RenderTexture rt, Texture2D tex)
        {
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = prev;
            string b64 = System.Convert.ToBase64String(tex.EncodeToJPG(80));
            int parts = (b64.Length + 5999) / 6000;
            for (int i = 0; i < parts; i++)
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[FixShot29] {0} {1}/{2} {3}", tag, i + 1, parts, b64.Substring(i * 6000, Mathf.Min(6000, b64.Length - i * 6000)));
        }
    }

    [PrebuildSetup(typeof(SceneSetup))]
    public class PlaytestV76z29Tests
    {
        [TearDown]
        public void End()
        {
            OnlineArrival.Clear();
            MuggerOpening.AutoStart = true;
        }

        // the limo was 9.4 x 2.55 x 2.19 m beside a 1.78 m body; the fire engine, dump truck and tow truck were 2.9 to 3.5 m wide
        [UnityTest]
        public IEnumerator BigVehiclesAreRoadSized()
        {
            MuggerOpening.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            foreach (var kind in new[] { "luxury-sedan", "sedan-clean", "limo", "fire-engine", "dump-truck", "tow-truck", "city-bus", "school-bus" })
            {
                var s = Playtest29.SizeOf(kind);
                Debug.Log($"[Size29] {kind} length {s.z:F2} width {s.x:F2} height {s.y:F2}");
            }
            var limo = Playtest29.SizeOf("limo");
            if (limo != Vector3.zero)
            {
                Assert.That(limo.z, Is.InRange(6.5f, 7.1f), "limo length");
                Assert.LessOrEqual(limo.x, 1.95f, "limo width");
                Assert.LessOrEqual(limo.y, 1.7f, "limo height");
            }
            foreach (var kind in new[] { "fire-engine", "dump-truck", "tow-truck" })
            {
                var s = Playtest29.SizeOf(kind);
                if (s != Vector3.zero) Assert.LessOrEqual(s.x, 2.6f, kind + " width");
            }
        }

        // the phone's USE is the gamepad north button (OnScreenButton): held beside the wreck it repairs, it never gets in
        [UnityTest, Timeout(240000)]
        public IEnumerator MechanicUseRepairsTheWreckAndDoesNotGetIn()
        {
            MuggerOpening.AutoStart = false;
            OnlineArrival.Clear();
            OnlineArrival.Set("Mechanic", "", "SHIFT", 150, Vector3.zero);
            SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            Assert.IsNotNull(motor, "player");
            var user = motor.GetComponent<VehicleUser>();
            CarController wreck = null;
            for (int i = 0; i < 600 && wreck == null; i++) { yield return null; wreck = Playtest29.Wreck(); }
            Assert.IsNotNull(wreck, "a wreck to fix");
            Assert.IsFalse(ParkedCars.IsBig(wreck.stats.id), "the wreck is a plain car, not " + wreck.stats.id);
            var box = wreck.GetComponent<BoxCollider>();
            motor.Teleport(wreck.transform.TransformPoint(box.center) + wreck.transform.right * (box.size.x * 0.5f + 0.9f), 0f);
            for (int i = 0; i < 20; i++) yield return null;
            Assert.AreEqual("Hold to repair.", ShiftBoard.Prompt, "beside the wreck");
            Assert.IsTrue(ShiftDirector.UseClaimed, "Use belongs to the repair");
            var session = GameSession.Instance;
            float cash = session.cash;
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                float t = 0f;
                while (t < 4f && wreck.hp < wreck.stats.hp)
                {
                    yield return null; t += Time.deltaTime;
                    Assert.IsNull(user.Car, "Use put him in a car");
                }
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
            }
            finally { InputSystem.RemoveDevice(pad); }
            Assert.IsNull(user.Car, "still on foot");
            Assert.AreEqual(wreck.stats.hp, wreck.hp, 0.01f, "repaired to full");
            if (ShiftSync.Submit == null) Assert.Greater(session.cash, cash, "the repair paid");
            Debug.Log($"[Use29] repaired {wreck.stats.id} on foot, cash {cash} to {session.cash}");
        }
    }

    // Photos: run by name. The limo beside the Mechanic at night, and the Use hold at a wreck, from the game camera.
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class PlaytestV76z29Shots
    {
        [TearDown]
        public void End()
        {
            OnlineArrival.Clear(); LookChoice.Clear();
            MuggerOpening.AutoStart = true; GameClock.Frozen = false;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator LimoBesideTheMechanicAndUseAtAWreck()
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
            var rt = new RenderTexture(1280, 590, 24); var tex = new Texture2D(1280, 590, TextureFormat.RGB24, false);
            float bodyH = 0f;
            foreach (var r in motor.GetComponentsInChildren<SkinnedMeshRenderer>()) bodyH = Mathf.Max(bodyH, r.bounds.size.y);
            Debug.Log($"[Size29] player body height {bodyH:F2}");
            foreach (var kind in new[] { "limo", "luxury-sedan", "fire-engine", "school-bus" })
            {
                var m = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None).FirstOrDefault(x => x.kind == "parked car" && x.model == kind);
                if (m == null) { Debug.Log("[FixShot29] no parked " + kind); continue; }
                var box = m.GetComponent<BoxCollider>(); var t = m.transform;
                Vector3 c = t.TransformPoint(box.center);
                Vector3 side = Vector3.Dot(t.right, -c) > Vector3.Dot(-t.right, -c) ? t.right : -t.right;
                Vector3 stand = c + side * (box.size.x * 0.5f + 0.8f); stand.y = 0f;
                motor.Teleport(stand, Quaternion.LookRotation(-side).eulerAngles.y + 180f);
                Debug.Log($"[Size29] {kind} box {box.size.z:F2} x {box.size.x:F2} x {box.size.y:F2}");
                for (int i = 0; i < 45; i++) yield return null;
                yield return null;
                var snap = cam.gameObject.AddComponent<LateSnap>(); snap.cam = cam; snap.rt = rt;
                while (!snap.done) yield return null;
                Object.Destroy(snap);
                Playtest29.Shot("beside-" + kind, cam, rt, tex);
            }
            // the Use hold at the shift wreck
            CarController wreck = null;
            for (int i = 0; i < 600 && wreck == null; i++) { yield return null; wreck = Playtest29.Wreck(); }
            if (wreck != null)
            {
                var wb = wreck.GetComponent<BoxCollider>();
                motor.Teleport(wreck.transform.TransformPoint(wb.center) + wreck.transform.right * (wb.size.x * 0.5f + 0.9f), 0f);
                for (int i = 0; i < 45; i++) yield return null;
                var snap = cam.gameObject.AddComponent<LateSnap>(); snap.cam = cam; snap.rt = rt;
                while (!snap.done) yield return null; Object.Destroy(snap);
                Playtest29.Shot("wreck-before-use-" + wreck.stats.id + "-hp" + Mathf.RoundToInt(wreck.hp), cam, rt, tex);
                var pad = InputSystem.AddDevice<Gamepad>();
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
                float held = 0f; bool mid = false;
                while (held < 4f && wreck.hp < wreck.stats.hp)
                {
                    yield return null; held += Time.deltaTime;
                    if (!mid && held > 1.2f)
                    {
                        mid = true;
                        var s2 = cam.gameObject.AddComponent<LateSnap>(); s2.cam = cam; s2.rt = rt;
                        while (!s2.done) yield return null; Object.Destroy(s2);
                        Playtest29.Shot("wreck-holding-use-incar-" + (user.Car != null), cam, rt, tex);
                    }
                }
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null; InputSystem.RemoveDevice(pad);
                for (int i = 0; i < 10; i++) yield return null;
                var s3 = cam.gameObject.AddComponent<LateSnap>(); s3.cam = cam; s3.rt = rt;
                while (!s3.done) yield return null; Object.Destroy(s3);
                Playtest29.Shot("wreck-after-use-hp" + Mathf.RoundToInt(wreck.hp) + "-of" + Mathf.RoundToInt(wreck.stats.hp) + "-incar-" + (user.Car != null), cam, rt, tex);
                Debug.Log($"[Use29] after hold: in car {user.Car != null}, hp {wreck.hp} of {wreck.stats.hp}, prompt '{ShiftBoard.Prompt}'");
            }
            rt.Release();
        }
    }
}
