// The pay and counter wording the job screens share (JobBoard.Pay, Offer, Earned and Collected): real pay reads "$200", a job that
// pays nothing shows no figure at all (never "$000" or "$0"), and the collect counter is one phrase for the HUD and the handoff line.
using System.IO;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Sim.Data;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class JobPayTextTests
    {
        [Test]
        public void PayIsTheRealFigureOrNothing()
        {
            Assert.AreEqual("$120", JobBoard.Pay(120));
            Assert.AreEqual("$200", JobBoard.Pay(200));
            Assert.AreEqual("$2000", JobBoard.Pay(2000));
            Assert.AreEqual("", JobBoard.Pay(0), "no empty figure for a job that pays nothing");
            Assert.AreEqual("", JobBoard.Pay(-5));
        }

        [Test]
        public void OfferAndEarnedDropTheFigureWhenThereIsNoPay()
        {
            var paid = new MissionData { title = "Corner Collection", reward = 200 };
            var free = new MissionData { title = "Favor", reward = 0 };
            Assert.AreEqual("Corner Collection, $200", JobBoard.Offer(paid));
            Assert.AreEqual(" +$200", JobBoard.Earned(paid));
            Assert.AreEqual("Favor", JobBoard.Offer(free));
            Assert.AreEqual("", JobBoard.Earned(free));
            Assert.AreEqual("", JobBoard.Offer(null));
            Assert.AreEqual("", JobBoard.Earned(null));
        }

        [Test]
        public void EveryJobInJobsJsonOffersItsOwnPayAndNeverAnEmptyOne()
        {
            string R(string n) => File.ReadAllText(Path.Combine(Application.dataPath, "Data", n + ".json"));
            var data = GameDataLoader.FromJson(R("crews"), R("weapons"), R("vehicles"), R("jobs"), R("police"), R("world"));
            Assert.Greater(data.Jobs.missions.Count, 0);
            foreach (var m in data.Jobs.missions)
            {
                Assert.Greater(m.reward, 0, m.title + " has a pay in jobs.json");
                StringAssert.Contains(m.title + ", $" + m.reward, JobBoard.Offer(m), m.title);
                StringAssert.DoesNotContain("$000", JobBoard.Offer(m) + JobBoard.Earned(m), m.title);
                StringAssert.DoesNotContain("$0 ", JobBoard.Offer(m) + JobBoard.Earned(m) + " ", m.title);
            }
        }

        [Test]
        public void CollectCounterIsStopsMadeSoFar()
        {
            Assert.AreEqual("Collected 0 of 3", JobBoard.Collected(0, 3));
            Assert.AreEqual("Collected 1 of 3", JobBoard.Collected(1, 3));
            Assert.AreEqual("Collected 2 of 3", JobBoard.Collected(2, 3));
        }
    }
}
