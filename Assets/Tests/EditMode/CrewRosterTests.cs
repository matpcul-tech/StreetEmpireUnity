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
            Assert.AreEqual(15, GameBuilder.GuardLooks("reds").Length, "Red Kings bodies");
            Assert.AreEqual(15, GameBuilder.GuardLooks("blues").Length, "Blue Hand bodies");
            Assert.AreEqual(15, GameBuilder.GuardLooks("golds").Length, "Gold Line bodies");
            Assert.AreEqual(15, GameBuilder.GuardLooks("greens").Length);
            Assert.AreEqual(15, GameBuilder.GuardLooks("purples").Length);
            Assert.AreEqual(15, GameBuilder.GuardLooks("teals").Length);
            Assert.AreEqual(15, GameBuilder.GuardLooks("locals").Length);
            Assert.AreEqual(15, GameBuilder.GuardLooks("orange").Length, "orange hoodie stays an extra Orange body");

            CollectionAssert.AreEquivalent(
                new[] { "reds-m-3", "reds-f-2", "reds-m-4", "reds-f-3", "reds-m-5", "reds-m-6", "reds-m-7", "reds-m-8", "reds-m-9", "reds-m-10", "reds-f-4", "reds-f-5", "reds-f-6", "reds-f-7", "reds-f-8" },
                GameBuilder.GuardLooks("reds").Select(l => l.prefix).ToArray());
            CollectionAssert.AreEquivalent(
                new[] { "blue-rp-m-1", "blue-rp-f-1", "blues-m-4", "blues-f-3", "blues-m-3", "blues-f-2", "blues-m-5", "blues-m-6", "blues-m-7", "blues-m-8", "blues-m-9", "blues-f-4", "blues-f-5", "blues-f-6", "blues-f-7" },
                GameBuilder.GuardLooks("blues").Select(l => l.prefix).ToArray());
            CollectionAssert.AreEquivalent(
                new[] { "gold-rp-m-1", "gold-rp-f-1", "golds-f-3", "golds-m-4", "golds-m-3", "golds-f-2", "golds-m-5", "golds-m-6", "golds-m-7", "golds-m-8", "golds-m-9", "golds-f-4", "golds-f-5", "golds-f-6", "golds-f-7" },
                GameBuilder.GuardLooks("golds").Select(l => l.prefix).ToArray());
            CollectionAssert.AreEquivalent(
                new[] { "green-m-1", "green-m-2", "green-m-3", "green-f-1", "green-f-2", "green-m-4", "green-m-5", "green-m-6", "green-m-7", "green-m-8", "green-f-3", "green-f-4", "green-f-5", "green-f-6", "green-f-7" },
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
        public void EveryCrewBodyUsesItsOwnColorMapAndIsVisuallyDistinct()
        {
            foreach (var crew in Crews)
            {
                var looks = GameBuilder.GuardLooks(crew);
                var hashes = new List<string>();
                foreach (var look in looks)
                {
                    if (GameBuilder.Wave5CrewLooks.Any(w => w.prefix == look.prefix))
                        Assert.AreEqual($"Assets/Art/Models/Characters/Crews/{look.prefix}_basecolor.jpg", look.Albedo, look.prefix + " uses its own color map");
                    if (look.dir != "Crews") continue;
                    string path = Path.Combine(Application.dataPath, look.Albedo.Substring("Assets/".Length));
                    Assert.IsTrue(File.Exists(path), look.Albedo);
                    using (var sha = System.Security.Cryptography.SHA256.Create())
                    {
                        string hash = System.BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
                        CollectionAssert.DoesNotContain(hashes, hash, crew + " has two bodies with the same color map: " + look.prefix);
                        hashes.Add(hash);
                    }
                }
            }
        }

        [Test]
        public void EveryCrewHasEightMenAndSevenWomen()
        {
            foreach (var crew in Crews)
            {
                var slugs = GameBuilder.GuardLooks(crew).Select(l => l.prefix).ToArray();
                Assert.AreEqual(15, slugs.Length, crew);
                Assert.AreEqual(7, slugs.Count(x => x.Contains("-f-")), crew + " women");
                Assert.AreEqual(8, slugs.Count(x => x.Contains("-m-")), crew + " men");
            }
        }

        [Test]
        public void Wave5BodiesExistWithTheirTexturesAndEveryCrewPoolHasFifteenDistinctBodies()
        {
            var wave5 = new[]
            {
                "blues-f-4", "blues-f-5", "blues-f-6", "blues-f-7", "blues-m-5", "blues-m-6",
                "blues-m-7", "blues-m-8", "blues-m-9", "golds-f-4", "golds-f-5", "golds-f-6",
                "golds-f-7", "golds-m-5", "golds-m-6", "golds-m-7", "golds-m-8", "golds-m-9",
                "green-f-3", "green-f-4", "green-f-5", "green-f-6", "green-f-7", "green-m-4",
                "green-m-5", "green-m-6", "green-m-7", "green-m-8", "orange-f-2", "orange-f-3",
                "orange-f-4", "orange-f-5", "orange-f-6", "orange-f-7", "orange-m-9", "orange-m-4",
                "orange-m-5", "orange-m-6", "orange-m-7", "orange-m-8", "purple-f-3", "purple-f-4",
                "purple-f-5", "purple-f-6", "purple-f-7", "purple-m-4", "purple-m-5", "purple-m-6",
                "purple-m-7", "purple-m-8", "reds-f-4", "reds-f-5", "reds-f-6", "reds-f-7",
                "reds-f-8", "reds-m-10", "reds-m-5", "reds-m-6", "reds-m-7", "reds-m-8",
                "reds-m-9", "teal-f-3", "teal-f-4", "teal-f-5", "teal-f-6", "teal-f-7",
                "teal-m-4", "teal-m-5", "teal-m-6", "teal-m-7", "teal-m-8"
            };
            Assert.AreEqual(71, wave5.Length);
            string dir = Path.Combine(Application.dataPath, "Art/Models/Characters/Crews");
            foreach (var slug in wave5)
            {
                Assert.IsTrue(File.Exists(Path.Combine(dir, slug + ".fbx")), slug + " fbx");
                Assert.IsTrue(File.Exists(Path.Combine(dir, slug + "_basecolor.jpg")), slug + " basecolor");
                Assert.IsTrue(File.Exists(Path.Combine(dir, slug + "_normal.jpg")), slug + " normal");
                bool listed = Crews.Any(c => GameBuilder.GuardLooks(c).Any(l => l.prefix == slug));
                Assert.IsTrue(listed, slug + " is not in any crew pool");
            }
            foreach (var crew in Crews)
                Assert.AreEqual(15, GameBuilder.GuardLooks(crew).Select(l => l.prefix).Distinct().Count(), crew + " distinct bodies");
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
