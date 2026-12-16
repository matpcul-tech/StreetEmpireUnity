// The patrol officer (docs/ROLES.md, step 3).
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class PatrolTests
    {
        [Test]
        public void StayBehindACarAndItPullsOver()
        {
            var stop = new TrafficStop(); stop.Begin(false);
            stop.Tick(PatrolRule.FollowSeconds * 0.6f, 6f, false, false);
            Assert.AreEqual(1, stop.Phase);
            stop.Tick(1f, 40f, false, false);
            Assert.AreEqual(1, stop.Phase, "dropping back loses ground");
            for (int i = 0; i < 10 && stop.Phase == 1; i++) stop.Tick(0.5f, 6f, false, false);
            Assert.AreEqual(2, stop.Phase);
        }

        [Test]
        public void ATicketPaysAtTheWindow()
        {
            var stop = new TrafficStop(); stop.Begin(false);
            stop.Tick(PatrolRule.FollowSeconds + 0.1f, 5f, false, false);
            Assert.AreEqual(StopEvent.PulledOver, stop.Event);
            Assert.IsFalse(stop.Tick(5f, 2f, false, true).Paid, "not at the window");
            Assert.IsFalse(stop.Tick(PatrolRule.HoldTicket * 0.5f, 2f, true, true).Paid);
            var pay = stop.Tick(PatrolRule.HoldTicket, 2f, true, true);
            Assert.IsTrue(pay.Paid);
            Assert.AreEqual(JobVerb.Ticket, pay.Verb);
            Assert.AreEqual(StopEvent.Ticketed, stop.Event);
            Assert.AreEqual(4, stop.Phase);
        }

        [Test]
        public void ARunnerIsCaughtOrLost()
        {
            var stop = new TrafficStop(); stop.Begin(true);
            stop.Tick(PatrolRule.FollowSeconds + 0.1f, 5f, false, false);
            stop.Tick(0.1f, 2f, true, false);
            Assert.AreEqual(StopEvent.Ran, stop.Event);
            stop.Tick(PatrolRule.CatchSeconds * 0.6f, 5f, false, false);
            stop.Tick(0.5f, 30f, false, false);
            Assert.AreEqual(0f, stop.Close, "falling back resets the catch");
            var pay = stop.Tick(PatrolRule.CatchSeconds + 0.1f, 4f, false, false);
            Assert.AreEqual(StopEvent.Caught, stop.Event);
            Assert.AreEqual(JobVerb.Arrest, pay.Verb);

            var lost = new TrafficStop(); lost.Begin(true);
            lost.Tick(PatrolRule.FollowSeconds + 0.1f, 5f, false, false);
            lost.Tick(0.1f, 2f, true, false);
            lost.Tick(PatrolRule.GiveUpSeconds + 1f, 60f, false, false);
            Assert.AreEqual(StopEvent.Lost, lost.Event);
            Assert.AreEqual(4, lost.Phase);
        }

        [Test]
        public void PatrolUniformsArePatrolAndPayAsCaseWork()
        {
            Assert.IsTrue(PatrolRule.IsPatrolBody("cop-rp-m-1"));
            Assert.IsTrue(PatrolRule.IsPatrolBody("cop-rp-f-1"));
            Assert.IsFalse(PatrolRule.IsPatrolBody("det-m-1"));
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Investigator, JobVerb.Ticket));
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Investigator, JobVerb.Secure));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.Ticket));
            foreach (var line in new[] { "Pull over the car. Stay behind it.", "Walk up to the driver.", "Hold to write the ticket.", "Stay on him.", "Respond to the call: robbery.", "Hold to secure the scene." })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Investigator, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.BusDriver, line), line);
            }
        }
    }
}
