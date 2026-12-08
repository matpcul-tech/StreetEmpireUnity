// The job people's lines and roles (plain, nothing rough, no long dashes) and the road test their spots must pass.
using System.Linq;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Sim.Data;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class JobPeopleLineTests
    {
        static readonly string[] Rough = { "blood", "kill", "dead", "die", "gun", "shoot", "stab", "knife", "gore" };

        [Test]
        public void LinesArePlainAndClean()
        {
            var lines = JobLines.All().ToList();
            Assert.Greater(lines.Count, 10);
            foreach (var l in lines)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(l));
                Assert.IsTrue(l.IndexOf('\u2014') < 0 && l.IndexOf('\u2013') < 0, "no long dashes: " + l);
                var words = l.ToLowerInvariant().Split(' ', '.', ',', '?', '!');
                foreach (var r in Rough) Assert.IsFalse(words.Contains(r), $"\"{r}\" in: {l}");
            }
        }

        [Test]
        public void EveryPersonKindHasARole()
        {
            foreach (var k in new[] { "collect", "fetch", "deliver", "chop", "take" })
            {
                var role = JobLines.Role(new MissionData { kind = k, by = "Unc", title = "Corner Collection" }, true);
                Assert.IsFalse(string.IsNullOrEmpty(role), k);
                Assert.AreNotEqual("Contact", role, k + " has its own role");
            }
            Assert.AreEqual("Dock hand", JobLines.Role(new MissionData { kind = "collect", by = "Sal", title = "Dock Pickup" }, true));
            Assert.AreEqual("Receiver", JobLines.Role(new MissionData { kind = "deliver", home = true }, false));
        }

        [Test]
        public void TheRoadIsTheAsphaltBetweenTheCurbs()
        {
            // two streets each way, 58 m apart, the block between them centered on 0
            var xs = new[] { -29f, 29f }; var zs = new[] { -29f, 29f };
            var span = new Vector2(-29f, 29f);
            Assert.IsFalse(JobSpots.OnRoad(0f, 0f, xs, zs, span, span), "the middle of the block");
            Assert.IsTrue(JobSpots.OnRoad(29f, 0f, xs, zs, span, span), "a center line");
            Assert.IsTrue(JobSpots.OnRoad(29f - 7f, 0f, xs, zs, span, span), "the lane by the curb");
            Assert.IsFalse(JobSpots.OnRoad(JobSpots.Sidewalk, 0f, xs, zs, span, span), "the sidewalk");
            Assert.IsFalse(JobSpots.OnRoad(0f, -JobSpots.Sidewalk, xs, zs, span, span), "the sidewalk on the other side");
        }
    }
}
