// Crew attackers draw from each gang's full body list. A shuffle bag deals every face before it
// refills, and the same body never comes out twice in a row.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.EditorTools;
using StreetEmpire.Sim;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class CrewRosterTests
    {
        static readonly string[] Crews = { "reds", "blues", "golds", "greens", "purples", "teals", "locals", "orange" };

        [Test]
        public void ShuffleBagNeverRepeatsBackToBackAndUsesTheWholeRoster()
        {
            foreach (int n in new[] { 3, 4, 5, 6, 15 })
            {
                var bag = new ShuffleBag(n, 17u + (uint)n);
                int prev = -1;
                var seen = new HashSet<int>();
                for (int i = 0; i < n * 12; i++)
                {
                    int pick = bag.Next();
                    Assert.GreaterOrEqual(pick, 0);
                    Assert.Less(pick, n);
                    if (n > 1) Assert.AreNotEqual(prev, pick, $"pool {n} repeated {pick} at draw {i}");
                    seen.Add(pick);
                    prev = pick;
                }
                Assert.AreEqual(n, seen.Count, $"pool {n} never used every body");
            }
        }

        [Test]
        public void EachCrewRosterListsEveryAvailableGuardBody()
        {
            Assert.AreEqual(4, GameBuilder.GuardLooks("reds").Length, "Red Kings bodies on disk");
            Assert.AreEqual(6, GameBuilder.GuardLooks("blues").Length, "Blue Hand streetwear plus NPC v4");
            Assert.AreEqual(6, GameBuilder.GuardLooks("golds").Length, "Gold Line streetwear plus NPC v4");
            Assert.AreEqual(5, GameBuilder.GuardLooks("greens").Length);
            Assert.AreEqual(5, GameBuilder.GuardLooks("purples").Length);
            Assert.AreEqual(5, GameBuilder.GuardLooks("teals").Length);
            Assert.AreEqual(15, GameBuilder.GuardLooks("locals").Length);
            Assert.AreEqual(3, GameBuilder.GuardLooks("orange").Length, "orange hoodie stays an extra Orange body");

            CollectionAssert.AreEquivalent(
                new[] { "reds-m-3", "reds-f-2", "reds-m-4", "reds-f-3" },
                GameBuilder.GuardLooks("reds").Select(l => l.prefix).ToArray());
            CollectionAssert.AreEquivalent(
                new[] { "blue-rp-m-1", "blue-rp-f-1", "blues-m-4", "blues-f-3", "blues-m-3", "blues-f-2" },
                GameBuilder.GuardLooks("blues").Select(l => l.prefix).ToArray());
            CollectionAssert.AreEquivalent(
                new[] { "gold-rp-m-1", "gold-rp-f-1", "golds-f-3", "golds-m-4", "golds-m-3", "golds-f-2" },
                GameBuilder.GuardLooks("golds").Select(l => l.prefix).ToArray());
            CollectionAssert.AreEquivalent(
                new[] { "green-m-1", "green-f-1", "green-m-2", "green-f-2", "green-m-3" },
                GameBuilder.GuardLooks("greens").Select(l => l.prefix).ToArray());
            CollectionAssert.Contains(GameBuilder.GuardLooks("orange").Select(l => l.prefix).ToArray(), "orange-rp-m-3");

            foreach (var crew in Crews)
            {
                var looks = GameBuilder.GuardLooks(crew);
                CollectionAssert.AllItemsAreUnique(looks.Select(l => l.prefix).ToArray(), crew);
                Assert.IsTrue(looks.Any(l => l.prefix.Contains("-f-")), crew + " needs a woman in the pool");
                Assert.IsTrue(looks.Any(l => l.prefix.Contains("-m-")), crew + " needs a man in the pool");
                foreach (var look in looks)
                    Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "Art/Models/Characters/Crews", look.prefix + ".fbx")), look.prefix);
            }

            var crewsDir = Path.Combine(Application.dataPath, "Art/Models/Characters/Crews");
            foreach (var file in Directory.GetFiles(crewsDir, "*.fbx"))
            {
                string slug = Path.GetFileNameWithoutExtension(file);
                if (slug.StartsWith("orange-")) continue;
                bool listed = Crews.Any(c => GameBuilder.GuardLooks(c).Any(l => l.prefix == slug));
                Assert.IsTrue(listed, slug + " is a crew body that no guard pool uses");
            }
        }

        [Test]
        public void ManyDrawsPerCrewNeverRepeatBackToBackAndUseTheWholeRoster()
        {
            foreach (var crew in Crews)
            {
                int n = GameBuilder.GuardLooks(crew).Length;
                var bag = new ShuffleBag(n, (uint)(crew.GetHashCode() == 0 ? 1 : crew.GetHashCode()));
                int prev = -1;
                var seen = new HashSet<int>();
                for (int i = 0; i < n * 10; i++)
                {
                    int pick = bag.Next();
                    if (n > 1) Assert.AreNotEqual(prev, pick, crew + " repeated a body back to back");
                    seen.Add(pick);
                    prev = pick;
                }
                Assert.AreEqual(n, seen.Count, crew + " did not use every body");
            }
        }
    }
}
