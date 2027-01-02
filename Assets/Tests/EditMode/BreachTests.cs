// SWAT raids start at the door, and every other one has a hostage inside.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class BreachTests
    {
        static Breach Blown(int raid)
        {
            var b = new Breach(raid);
            b.Tick(1f, false, true, false);
            Assert.AreEqual(0f, b.Charge, "not away from the door");
            for (int i = 0; i < 20 && b.State == BreachState.Stack; i++) b.Tick(0.1f, true, true, false);
            Assert.AreEqual(BreachState.Fuse, b.State, "charge set");
            for (int i = 0; i < 30 && b.State == BreachState.Fuse; i++) b.Tick(0.1f, false, false, false);
            Assert.AreEqual(BreachState.In, b.State);
            return b;
        }

        [Test]
        public void EveryOtherRaidHasAHostage()
        {
            Assert.AreEqual(HostageState.None, new Breach(0).Hostage);
            Assert.AreEqual(HostageState.Held, new Breach(1).Hostage);
            Assert.AreEqual(HostageState.None, new Breach(2).Hostage);
        }

        [Test]
        public void TheRaidIsDoneWhenTheCrewIsCuffedAndTheHostageIsOut()
        {
            var b = Blown(1);
            Assert.IsFalse(b.Done(0), "the hostage is still in there");
            for (int i = 0; i < 12 && b.Hostage == HostageState.Held; i++) b.Tick(0.1f, false, true, true);
            Assert.AreEqual(HostageState.Rescued, b.Hostage);
            Assert.IsFalse(b.Done(1), "one still standing");
            Assert.IsTrue(b.Done(0));
            Assert.AreEqual(JobPay.RescueCash, JobPay.For(JobVerb.Rescue, 1).Cash);
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Swat, JobVerb.Rescue));
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Investigator, JobVerb.Rescue), "the detective goes in on his own warrant");
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.Rescue));
        }

        [Test]
        public void TakeTooLongAndTheyDragThemOff()
        {
            var b = Blown(1);
            for (int i = 0; i < 60 && b.Hostage == HostageState.Held; i++) b.Tick(1f, false, false, false);
            Assert.AreEqual(HostageState.Lost, b.Hostage);
            Assert.IsTrue(b.Done(0), "lost still ends the raid");
        }

        [Test]
        public void NoHostageNoWait()
        {
            var b = Blown(0);
            Assert.IsTrue(b.Done(0));
        }

        [Test]
        public void BreachLinesAreSwatOnly()
        {
            foreach (var line in new[] { "Hold to set the breaching charge.", "Charge set. Stand back! 2", "Hold to lead the hostage out. 30s" })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Swat, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }
    }
}
