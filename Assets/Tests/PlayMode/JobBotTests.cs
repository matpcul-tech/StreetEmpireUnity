// Plays the working shifts from the first prompt to the pay, the way somebody would who only reads the screen: goes to
// the marker, gets in and out when told, and holds or taps USE as the line says. Long, so it is run by name only:
// JobBotTests.EmsTreatsAndDelivers, .TheMechanicFixesAndTows, .TheBusRunsItsRoute, .TheCabTakesFares
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using StreetEmpire.Boot;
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
    [Category("Photos")]
    [PrebuildSetup(typeof(SceneSetup))]
    public class JobBotTests
    {
        readonly Dictionary<int, int> paid = new(); static readonly Regex Verb = new(@"\[Shift\] job verb (\d+) ");
        int Paid(int verb) => paid.TryGetValue(verb, out int n) ? n : 0;
        void Hear(string line, string stack, LogType type) { var m = Verb.Match(line); if (m.Success) { int v = int.Parse(m.Groups[1].Value); paid[v] = Paid(v) + 1; } }

        [SetUp] public void Begin()
        {
            SaveGame.Wipe(); SideHustles.AutoStart = false; StreetCalls.AutoStart = false; BlockLife.AutoStart = false; MuggerOpening.AutoStart = false; TrafficFlow.AutoStart = true;
            ShiftDirector.SpawnBodies = true; Peace.On = true; paid.Clear(); Application.logMessageReceived += Hear;
        }

        [TearDown] public void End()
        {
            Application.logMessageReceived -= Hear; ShiftDirector.SpawnBodies = false; TrafficFlow.AutoStart = false; OnlineArrival.Clear(); SaveGame.Wipe(); Time.timeScale = 1f;
        }

        static object Field(ShiftDirector d, string name) => typeof(ShiftDirector).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(d);

        /// <summary>What the line asks of the button: null is nothing, true is hold, false is one tap now.</summary>
        static bool? Asks(string p, ShiftDirector d)
        {
            if (p.Contains("CPR")) return null; if (p.Contains("PUSH!")) return false;
            if (p.Contains("CRANK!")) return false; if (p.Contains("Tap to crank")) return null;
            if (p.Contains("SHOCK NOW")) return false; if (p.Contains("no shockable")) return null;
            if (p.Contains("Tap on the fix"))
            {
                var t = (TraumaScene)Field(d, "trauma"); return t != null && t.Cases.Any(c => p.Contains(Cause.Vitals(c.CauseKind)) && p.Contains("Tap on the fix: " + Cause.Fix(c.CauseKind))) ? false : null;
            }
            if (p.Contains("coolant")) { var g = Regex.Match(p, @"Gauge (\d+)%"); return g.Success && int.Parse(g.Groups[1].Value) >= 76 ? null : true; }
            if (p.Contains("Tap to")) return false;
            return p.Contains("Hold") || p.Contains("hold steady") ? true : null;
        }

        IEnumerator Play(string role, Func<bool> done, float limit)
        {
            OnlineArrival.Set(role, "", role, 150, Vector3.zero); SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var s = GameSession.Instance; var d = s.GetComponent<ShiftDirector>(); var user = s.player.GetComponent<VehicleUser>(); int mine = PlayingShift.Role();
            var pad = InputSystem.AddDevice<Gamepad>(); bool down = false; float held = 0f, t = 0f, moved = -10f, same = 0f; string last = "";
            void Button(bool on) { if (on == down) return; down = on; held = 0f; InputSystem.QueueStateEvent(pad, on ? new GamepadState().WithButton(GamepadButton.North) : new GamepadState()); }
            try
            {
                float until = Time.realtimeSinceStartup + limit;
                while (!done() && Time.realtimeSinceStartup < until)
                {
                    yield return null; t += Time.deltaTime; held += Time.deltaTime; same += Time.deltaTime; var p = ShiftBoard.Prompt ?? "";
                    Assert.IsTrue(ShiftGate.Allows(mine, p), role + " cannot see his own line: " + p);
                    Assert.AreEqual(0, s.Stars, role + " is wanted for doing his job");
                    string plain = Regex.Replace(p, @"\d+", "#"); if (plain != last) { last = plain; same = 0f; Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[JobBot] {0}s {1} {2} | {3} | {4} | {5}", t.ToString("0.0"), role, user.Car != null ? "in " + user.Car.name : "on foot", p, ShiftBoard.HasJob ? ShiftBoard.Label : "-", s.Message); }

                    // getting in and out is a tap of its own, once the button is up
                    bool inCar = user.Car != null, outNow = inCar && (p.Contains("Get out") || p.Contains("get out")), inNow = !inCar && ShiftBoard.HasJob && ShiftBoard.Label is "RIG" or "TOW TRUCK" or "BUS" or "CAB" or "BOOST" && !inCar;
                    bool shop = (bool)Field(d, "chopInside"); var ask = shop ? true : JobStage.Active || !(outNow || inNow) ? Asks(p, d) : null;
                    if (ask == true) { if (down && held > 3.5f) Button(false); else if (!down && held > 0.12f) Button(true); }
                    else if (ask == false) { if (down && held > 0.08f) Button(false); else if (!down && held > 0.1f) Button(true); }
                    else if (down) { if (held > 0.06f) Button(false); }
                    if (shop || JobStage.Active || !ShiftBoard.HasJob || t - moved < 0.6f) continue;

                    var at = s.player.transform.position; if (inCar) at = user.Car.transform.position; var to = ShiftBoard.Point - at; to.y = 0f;
                    if (outNow && to.magnitude < 9f) { user.Car.state.v = 0f; if (!down && held > 0.2f) { Button(true); moved = t; } continue; }
                    if (inCar)
                    {
                        // driven there: set down on the near side of the marker, stopped (the driving itself has its own tests)
                        float stand = ShiftBoard.Label is "PATIENT" or "TOW" ? 6f : 1.5f;
                        if (to.magnitude > stand + 1.2f) { user.Car.Place(new Vector3(ShiftBoard.Point.x, at.y, ShiftBoard.Point.z) - to.normalized * stand, user.Car.transform.eulerAngles.y); moved = t; }
                        user.Car.state.v = 0f; continue;
                    }
                    if (to.magnitude > 1.9f) { s.player.Teleport(new Vector3(ShiftBoard.Point.x, 0f, ShiftBoard.Point.z) - to.normalized * (inNow ? 1.8f : 1.1f) + Vector3.up * 0.15f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg); moved = t; continue; }
                    if (inNow && !down && held > 0.2f) { Button(true); moved = t; }
                }
                Debug.Log("[JobBot] " + role + " after " + t.ToString("0") + "s paid: " + string.Join(", ", paid.Select(k => k.Key + "x" + k.Value)));
                Assert.IsTrue(done(), role + " not finished after " + t.ToString("0") + "s: stuck " + same.ToString("0") + "s on '" + ShiftBoard.Prompt + "' | " + (user.Car != null ? "in " + user.Car.name : "on foot") + " | " + s.Message);
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        [UnityTest, Timeout(400000)] public IEnumerator EmsTreatsAndDelivers() { yield return Play("Ems", () => Paid(JobVerb.Transport) >= 2, 260f); }
        [UnityTest, Timeout(600000)] public IEnumerator TheMechanicFixesAndTows() { yield return Play("Mechanic", () => Paid(JobVerb.Repair) >= 2 && Paid(JobVerb.Tow) >= 1, 420f); }
        [UnityTest, Timeout(400000)] public IEnumerator TheBusRunsItsRoute() { yield return Play("BusDriver", () => Paid(JobVerb.BusFare) + Paid(JobVerb.BusStop) >= 4, 260f); }
        [UnityTest, Timeout(400000)] public IEnumerator TheCabTakesFares() { yield return Play("CabDriver", () => Paid(JobVerb.CabDrop) >= 3, 260f); }
    }
}
