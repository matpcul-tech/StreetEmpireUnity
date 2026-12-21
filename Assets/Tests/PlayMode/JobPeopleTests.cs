// The jobs about meeting someone end at a person standing on the sidewalk (a door, a shop front, beside a parked
// car), not at a point on the road: the person is a body with health, the yellow beam stands on them and follows
// them, and walking (or driving) up to them is what moves the job on.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class JobPeopleTests
    {
        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        /// <summary>Meters from the nearest street center line, read straight off the session's street lines.</summary>
        static float FromCenterLine(Vector3 q)
        {
            var s = GameSession.Instance; float best = float.MaxValue;
            foreach (var x in s.streetX) best = Mathf.Min(best, Mathf.Abs(q.x - x));
            foreach (var z in s.streetZ) best = Mathf.Min(best, Mathf.Abs(q.z - z));
            return best;
        }

        static void AssertPerson(Transform who, MissionRunner runner, string kind, bool beam = true)
        {
            Assert.IsNotNull(who, kind + ": somebody to meet");
            Assert.IsNotNull(who.GetComponent<NpcBody>(), kind + ": a body");
            Assert.IsNotNull(who.GetComponent<Health>(), kind + ": a person, with health");
            Assert.Greater(FromCenterLine(who.position), JobSpots.RoadHalf, $"{kind}: {who.name} at {who.position} stands off the road");
            Assert.IsFalse(JobSpots.OnRoad(who.position), $"{kind}: {who.name} is not on the asphalt");
            if (!beam) return;
            Assert.IsTrue(runner.marker.gameObject.activeSelf, kind + ": the yellow beam is up");
            Assert.Less(Flat(runner.marker.position, who.position), 0.5f, kind + ": the beam is on them");
        }

        static IEnumerator Start(JobBoard board, MissionRunner runner, PlayerMotor player, string kind)
        {
            int idx = -1;
            for (int i = 1; i < board.missions.Count; i++) if (board.missions[i].kind == kind) { idx = i; break; }
            Assert.GreaterOrEqual(idx, 1, kind);
            board.SkipTo(idx); yield return null;
            var g = runner.giver;
            player.Teleport(g.position + g.forward * 2f, g.eulerAngles.y + 180f);
            board.scriptTalk = true; yield return null; yield return null;
            JobCutscene.Release();
            Assert.IsTrue(board.Running, kind + " is running (a side hustle on the board: " + (SideHustles.Instance != null && SideHustles.Instance.Busy) + ")");
            yield return null; yield return null;
        }

        /// <summary>Walk up from the side (they turn to you) and hand over; the job moves on by one.</summary>
        static IEnumerator Meet(JobPerson jp, PlayerMotor player, MissionRunner runner, GameSession s, string kind)
        {
            // the beam follows them: a step along the sidewalk
            var side = Vector3.Cross(Vector3.up, jp.homeFace).normalized;
            jp.GetComponent<NpcBody>().Teleport(jp.transform.position + side * 1.2f + Vector3.up * 0.05f);
            yield return null; yield return null;
            Assert.Less(Flat(runner.marker.position, jp.transform.position), 0.5f, kind + ": the beam follows them");
            Assert.IsFalse(jp.HandedOff, kind + ": nothing handed over before the player is there");
            player.Teleport(jp.transform.position + side * 2f + Vector3.up * 0.1f, Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg);
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(jp.HandedOff, kind + ": the handoff");
            Assert.IsTrue(jp.ItemShown, kind + ": something changes hands");
            StringAssert.Contains(jp.line, s.Message, kind + ": their line on screen");
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(jp.FacingDot(player.transform.position), 0.8f, kind + ": they turn to the player");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator OnFootJobsEndAtAPerson()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var s = GameSession.Instance; var player = Object.FindFirstObjectByType<PlayerMotor>();
            var runner = Object.FindFirstObjectByType<MissionRunner>(); var board = JobBoard.Instance;
            Assert.IsNotNull(board); Assert.IsNotNull(runner); Assert.IsNotNull(player);
            for (int i = 0; i < 5; i++) yield return null;

            // collect: each stop is a person (a shopkeeper or a neighbor at their door), never the same spot twice
            yield return Start(board, runner, player, "collect");
            var m = board.Current; var seen = new List<Vector3>();
            for (int n = 0; n < m.need; n++)
            {
                var jp = board.Person;
                AssertPerson(jp != null ? jp.transform : null, runner, "collect " + (n + 1));
                Assert.IsTrue(seen.All(q => Flat(q, jp.home) > 2f), "a new person for each stop");
                seen.Add(jp.home);
                int before = board.Progress;
                yield return Meet(jp, player, runner, s, "collect " + (n + 1));
                Assert.AreEqual(before + 1, board.Progress, "the stop counts");
                if (n < m.need - 1)
                {
                    // the handoff line and the HUD line for the next stop say the same count: stops made so far
                    string made = JobBoard.Collected(board.Progress, m.need);
                    StringAssert.Contains(made, s.Message, "the handoff line counts the stop");
                    StringAssert.Contains(made, runner.Objective, "the HUD line says the same count");
                    StringAssert.DoesNotContain(JobBoard.Collected(board.Progress + 1, m.need), runner.Objective, "the HUD line does not run ahead of the handoff line");
                }
                Assert.AreNotSame(jp, board.Person, "on to the next one");
            }
            Assert.AreEqual(MissionRunner.State.ReturnBag, runner.Stage, "every stop made");
            int done = board.Done;
            player.Teleport(runner.giver.position + runner.giver.forward * 2f, 0); yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(done + 1, board.Done, "back to the contact: the job is done");

            // fetch: the courier hands over the package
            yield return Start(board, runner, player, "fetch");
            var courier = board.Person;
            AssertPerson(courier != null ? courier.transform : null, runner, "fetch");
            Assert.AreEqual("Courier", courier.role);
            yield return Meet(courier, player, runner, s, "fetch");
            Assert.AreEqual(MissionRunner.State.ReturnBag, runner.Stage, "got the package");
            done = board.Done;
            player.Teleport(runner.giver.position + runner.giver.forward * 2f, 0); yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(done + 1, board.Done, "fetch done");

            // take: the block flips, then its shopkeeper settles up, and that ends the job
            yield return Start(board, runner, player, "take");
            var turf = TurfWar.Instance; Assert.IsNotNull(turf); Assert.GreaterOrEqual(board.BlockId, 0, "a block to take");
            Assert.IsNull(board.Person, "nobody to meet until the block is yours");
            turf.State.Block(board.BlockId).owner = StreetEmpire.Sim.Turf.You;
            yield return null; yield return null;
            var keeper = board.Person;
            AssertPerson(keeper != null ? keeper.transform : null, runner, "take");
            done = board.Done;
            yield return Meet(keeper, player, runner, s, "take");
            Assert.AreEqual(done + 1, board.Done, "the shopkeeper's handoff ends the take");

            // hit: the mark waits on a stoop of the rival block; a knockdown ends it
            yield return Start(board, runner, player, "hit");
            Assert.AreEqual(1, board.Hostiles.Count, "the mark");
            var mark = board.Hostiles[0];
            AssertPerson(mark.transform, runner, "hit");
            player.Teleport(mark.transform.position + (JobBoard.NearestStreet(mark.transform.position) - mark.transform.position).normalized * 10f + Vector3.up * 0.1f, 0f);
            yield return null; yield return null;
            StringAssert.Contains(JobLines.Line(board.Current, 0), s.Message, "the mark says his line");
            done = board.Done; mark.Damage(9999f, player.gameObject); yield return null; yield return null;
            Assert.AreEqual(done + 1, board.Done, "he is down");

            // beat: one of the crew per knockout asked for, each on a stoop of their block, the beam on the nearest
            yield return Start(board, runner, player, "beat");
            m = board.Current;
            Assert.AreEqual(m.need, board.Hostiles.Count, "a man of the crew for each knockout");
            var crew = board.Hostiles.ToList();
            foreach (var h in crew) Assert.IsFalse(JobSpots.OnRoad(h.transform.position), h.name + " is on the sidewalk");
            var near = crew.OrderBy(h => Flat(h.transform.position, player.transform.position)).First();
            AssertPerson(near.transform, runner, "beat");
            done = board.Done;
            for (int i = 0; i < crew.Count; i++)
            {
                if (board.Done > done) break;
                if (crew[i] != null && !crew[i].Down) crew[i].Damage(9999f, player.gameObject);
                yield return null; yield return null;
            }
            Assert.AreEqual(done + 1, board.Done, "the crew is down: the job is done");
            s.heat = 0f;
        }

        /// <summary>Into a car of one of the kinds (a parked one swapped for a car that drives), or any free car.</summary>
        /// <summary>A car parked more than `away` meters from the person: one parked within the job's car reach of them hands the
        /// job off the moment you get in, before the beam can be checked (it failed that way on Dec 20 and 21).</summary>
        static IEnumerator GetIn(PlayerMotor player, string[] kinds, List<CarController> got, Vector3 avoid, float away)
        {
            var user = player.GetComponent<VehicleUser>();
            var parked = Object.FindObjectsByType<PropMarker>(FindObjectsSortMode.None)
                .Where(pm => pm.kind == "parked car" && kinds.Contains(pm.model) && Flat(pm.transform.position, avoid) > away)
                .OrderBy(pm => Flat(pm.transform.position, player.transform.position)).Take(8).ToList();
            foreach (var pm in parked)
            {
                if (pm == null) continue;
                foreach (var side in new[] { 1f, -1f })
                {
                    player.Teleport(pm.transform.position + pm.transform.right * 2.0f * side + Vector3.up * 0.1f, 0f);
                    yield return null;
                    if (user.TryEnter() && user.Car != null && user.Car.stats != null && kinds.Contains(user.Car.stats.id)) { got.Add(user.Car); yield break; }
                    if (user.Car != null) { user.Exit(); yield return null; }
                }
            }
            if (parked.Count > 0) yield break;
            // none of that kind in town: the job takes any car
            var free = Object.FindObjectsByType<CarController>(FindObjectsSortMode.None).FirstOrDefault(c => !c.hasDriver && !c.bike);
            if (free == null) yield break;
            player.Teleport(free.transform.position + free.transform.right * 2.2f, free.transform.eulerAngles.y);
            yield return null;
            if (user.TryEnter() && user.Car != null) got.Add(user.Car);
        }

        static IEnumerator DriveUp(JobBoard board, MissionRunner runner, PlayerMotor player, string kind, string[] kinds)
        {
            var jp = board.Person;
            AssertPerson(jp != null ? jp.transform : null, runner, kind, false);
            var got = new List<CarController>();
            yield return GetIn(player, kinds, got, jp.transform.position, board.carReach + 6f);
            Assert.AreEqual(1, got.Count, kind + ": a car for the job");
            yield return null; yield return null;
            AssertPerson(jp.transform, runner, kind);
            int done = board.Done;
            // pull up on the street in front of them
            var to = jp.transform.position + jp.homeFace * 5.5f; to.y = got[0].transform.position.y;
            got[0].Place(to, Mathf.Atan2(jp.homeFace.z, -jp.homeFace.x) * Mathf.Rad2Deg);
            yield return null; yield return null; yield return null;
            Assert.AreEqual(done + 1, board.Done, kind + ": pulling up to them ends the job");
            Assert.IsTrue(jp == null || jp.HandedOff, kind + ": the handoff");
            var user = player.GetComponent<VehicleUser>();
            if (user.Car != null) user.Exit();
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator DrivingJobsEndAtAPerson()
        {
            Time.timeScale = 1f; MuggerOpening.AutoStart = false; SideHustles.AutoStart = false; SceneManager.LoadScene("Eastside");
            yield return null; yield return null;
            var s = GameSession.Instance; var player = Object.FindFirstObjectByType<PlayerMotor>();
            var runner = Object.FindFirstObjectByType<MissionRunner>(); var board = JobBoard.Instance;
            for (int i = 0; i < 5; i++) yield return null;

            // deliver: the buyer waits on the sidewalk; the beam moves to them once you are in the right car
            yield return Start(board, runner, player, "deliver");
            Assert.AreEqual("Buyer", board.Person != null ? board.Person.role : null, "a buyer to deliver to");
            yield return DriveUp(board, runner, player, "deliver", new[] { "lowrider" });

            // chop: the chop shop man at the chop shop front
            bool shop = Object.FindObjectsByType<BuildingMarker>(FindObjectsSortMode.None).Any(b => b.model != null && b.model.Contains("chop"));
            yield return Start(board, runner, player, "chop");
            if (shop)
            {
                Assert.IsNotNull(board.Person, "the chop shop man");
                Assert.AreEqual("Chop shop man", board.Person.role);
                yield return DriveUp(board, runner, player, "chop", new[] { "coupe", "lowrider" });
            }
            s.heat = 0f;
        }
    }
}
