// Traffic stops as police work: run the plate, make the right call.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class PlateTests
    {
        static PlateCheck Ran(int status)
        {
            var p = new PlateCheck(status);
            Assert.AreEqual(status, p.Status);
            for (int i = 0; i < 15 && p.Step == 0; i++) p.Tick(0.1f, true, false);
            Assert.AreEqual(1, p.Step, "plate run");
            return p;
        }

        static void TapWhen(PlateCheck p, int call)
        {
            for (int i = 0; i < 200 && p.Showing != call; i++) p.Tick(0.1f, false, false);
            Assert.AreEqual(call, p.Showing);
            p.Tick(0f, false, true);
        }

        [Test]
        public void TheRightCallForEachDriver()
        {
            for (int status = 0; status < Plate.Count; status++)
            {
                var p = Ran(status);
                TapWhen(p, StopCall.Right(status));
                if (status == Plate.Contraband)
                {
                    Assert.IsFalse(p.Done, "a search is a hold");
                    for (int i = 0; i < 25 && !p.Done; i++) p.Tick(0.1f, true, false);
                    Assert.AreEqual(PlateCheck.Found, p.Event);
                }
                Assert.IsTrue(p.Done && p.Good, "status " + status);
                Assert.Greater(p.Pay().Length, 0);
            }
        }

        [Test]
        public void TheWrongCallPaysNothing()
        {
            var clean = Ran(Plate.Clean);
            TapWhen(clean, StopCall.Search);
            Assert.AreEqual(PlateCheck.WrongCall, clean.Event);
            Assert.IsFalse(clean.Good);
            Assert.AreEqual(0, clean.Pay().Length);
            StringAssert.Contains("complaint", clean.Outcome());
            var wanted = Ran(Plate.Warrant);
            TapWhen(wanted, StopCall.Warning);
            StringAssert.Contains("drives off", wanted.Outcome());
        }

        [Test]
        public void ASeizurePaysOnTopOfTheArrest()
        {
            var p = Ran(Plate.Contraband);
            TapWhen(p, StopCall.Search);
            for (int i = 0; i < 25 && !p.Done; i++) p.Tick(0.1f, true, false);
            var pays = p.Pay();
            Assert.AreEqual(2, pays.Length);
            Assert.AreEqual(JobVerb.Seizure, pays[0].Verb);
            Assert.AreEqual(JobVerb.Arrest, pays[1].Verb);
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Investigator, JobVerb.Seizure));
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Investigator, JobVerb.Warning));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.Seizure));
        }

        [Test]
        public void PatrolLinesStayWithThePolice()
        {
            foreach (var line in new[] { "Patrol: Hold to run the plate.", "Patrol: License expired three months ago. Tap your call: Ticket" })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Investigator, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }
    }
}
