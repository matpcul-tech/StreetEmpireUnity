// Civilian job looks: Ryde riders, bus riders, cab fares, and crime scene people draw from the full pedestrian
// roster, not the original four faces.
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using StreetEmpire.EditorTools;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class CivilianLookTests
    {
        static readonly string[] OldFour = { "office-f-1", "ped-m-1", "vendor-m-1", "elder-f-1" };

        static readonly string[] AllPeds =
        {
            "ped-m-1", "ped-m-2", "ped-m-3", "ped-m-4", "ped-m-5",
            "ped-f-1", "ped-f-2", "ped-f-3", "ped-f-4", "ped-f-5",
            "ped-rp-m-1", "ped-rp-m-2", "ped-rp-m-3", "ped-rp-m-4",
            "ped-rp-f-1", "ped-rp-f-2", "ped-rp-f-3", "ped-rp-f-4",
            "elder-f-1", "office-f-1", "vendor-m-1", "mech-m-1", "ems-m-1",
        };

        [Test]
        public void CivilianRosterIsEveryPedExceptTheEmsUniform()
        {
            Assert.AreEqual(58, GameBuilder.PedLooks.Length);
            Assert.AreEqual(22, CivilianLooks.Count);
            CollectionAssert.DoesNotContain(CivilianLooks.All, CivilianLooks.EmsUniform);
            var ped = new HashSet<string>();
            foreach (var look in GameBuilder.PedLooks) ped.Add(look.prefix);
            foreach (var slug in AllPeds)
            {
                if (slug == "ped-m-1" || slug == "ped-m-2")
                {
                    Assert.IsFalse(ped.Contains(slug), slug + " is off the sidewalks");
                    CollectionAssert.DoesNotContain(CivilianLooks.All, slug);
                    continue;
                }
                Assert.IsTrue(ped.Contains(slug), slug + " is in PedLooks");
                if (slug == CivilianLooks.EmsUniform) continue;
                CollectionAssert.Contains(CivilianLooks.All, slug);
            }
            foreach (var slug in CivilianLooks.All)
                Assert.IsTrue(ped.Contains(slug), slug + " is a real pedestrian model");
        }

        [Test]
        public void RydeRidersRotatePastTheOldFourLooks()
        {
            AssertBroadPool(RydeLooks(48), "Ryde riders");
        }

        [Test]
        public void BusRidersRotatePastTheOldFourLooksAndDoNotShareALookAtOneStop()
        {
            var seen = new HashSet<string>();
            for (int stop = 0; stop < 24; stop++)
            {
                int n = 1 + (stop % 3);
                var taken = new string[n];
                for (int k = 0; k < n; k++)
                {
                    taken[k] = CivilianLooks.OtherThan(stop + k, taken, k);
                    seen.Add(taken[k]);
                    Assert.AreNotEqual(CivilianLooks.EmsUniform, taken[k]);
                }
                Assert.AreEqual(n, new HashSet<string>(taken).Count, "stop " + stop + " riders each have their own look");
            }
            AssertBroadPool(seen, "bus riders");
        }

        [Test]
        public void CabFaresRotatePastTheOldFourLooks()
        {
            AssertBroadPool(CabLooks(48), "cab fares");
        }

        [Test]
        public void CrimeSceneWitnessesAndVictimUseTheCivilianRosterWithoutSharingALook()
        {
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 40; seed++)
            {
                var setup = SceneSetup.For(IncidentKind.Robbery, seed);
                int witnesses = setup.Count(SceneItemType.Witness);
                Assert.GreaterOrEqual(witnesses, 2);
                var looks = new string[witnesses + 1];
                CivilianLooks.FillScene(seed, witnesses, looks);
                var group = new HashSet<string>();
                for (int i = 0; i < looks.Length; i++)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(looks[i]), "scene " + seed + " look " + i);
                    Assert.AreNotEqual(CivilianLooks.EmsUniform, looks[i]);
                    CollectionAssert.Contains(CivilianLooks.All, looks[i]);
                    Assert.IsTrue(group.Add(looks[i]), "scene " + seed + " reused " + looks[i]);
                    seen.Add(looks[i]);
                }
            }
            AssertBroadPool(seen, "crime scene witnesses and victims");
        }

        [Test]
        public void JobSpawnCodeUsesTheCivilianRosterAndLeavesEmsPatientsAlone()
        {
            string shift = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Runtime/Game/ShiftDirector.cs"));
            string scene = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Runtime/Game/CrimeScene.cs"));
            StringAssert.Contains("CivilianLooks.At(salt)", shift);
            StringAssert.Contains("CivilianLooks.OtherThan(i + k, taken, k)", shift);
            StringAssert.Contains("CivilianLooks.FillScene(Incident.Seed, witnesses, looks)", scene);
            StringAssert.DoesNotContain("string[] looks = { \"office-f-1\", \"ped-m-1\", \"vendor-m-1\", \"elder-f-1\" }", shift);
            StringAssert.DoesNotContain("string[] looks = { \"elder-f-1\", \"office-f-1\", \"ped-m-1\", \"vendor-m-1\" }", shift);
            StringAssert.DoesNotContain("string[] looks = { \"ped-m-1\", \"office-f-1\", \"elder-f-1\", \"vendor-m-1\" }", shift);
            StringAssert.DoesNotContain("string[] looks = { \"office-f-1\", \"vendor-m-1\", \"elder-f-1\", \"ped-m-1\" }", scene);
            StringAssert.DoesNotContain("Setup.VictimDown ? \"ped-m-1\" : \"office-f-1\"", scene);
            StringAssert.Contains("static readonly string[] PatientLooks", shift);
            StringAssert.Contains("PatientLooks[(medicCalls * 3 + i) % PatientLooks.Length]", shift);
            StringAssert.DoesNotContain("CivilianLooks.At(medicCalls)", shift);
        }

        [Test]
        public void CreditsListAllTwentyNinePedestrianModels()
        {
            string credits = File.ReadAllText(Path.Combine(Application.dataPath, "Art/CREDITS.md"));
            foreach (var slug in AllPeds)
                StringAssert.Contains(slug, credits, slug + " is credited");
            StringAssert.Contains("29 rigged T-pose models", credits);
        }

        static HashSet<string> RydeLooks(int n)
        {
            var seen = new HashSet<string>();
            for (int salt = 1; salt <= n; salt++) seen.Add(CivilianLooks.At(salt));
            return seen;
        }

        static HashSet<string> CabLooks(int n)
        {
            var seen = new HashSet<string>();
            for (int salt = 1; salt <= n; salt++) seen.Add(CivilianLooks.At(salt));
            return seen;
        }

        static void AssertBroadPool(HashSet<string> seen, string job)
        {
            Assert.Greater(seen.Count, OldFour.Length, job + " use more than the old four looks");
            Assert.GreaterOrEqual(seen.Count, 12, job + " cover a wide civilian set");
            foreach (var slug in seen)
            {
                CollectionAssert.Contains(CivilianLooks.All, slug, job);
                Assert.AreNotEqual(CivilianLooks.EmsUniform, slug, job);
            }
            bool beyondOld = false;
            foreach (var slug in seen)
                if (System.Array.IndexOf(OldFour, slug) < 0) beyondOld = true;
            Assert.IsTrue(beyondOld, job + " include looks outside office-f-1, ped-m-1, vendor-m-1, elder-f-1");
        }
    }
}
