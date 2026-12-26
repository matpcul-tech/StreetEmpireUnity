// Mechanic repairs as real work: diagnose, then the fix for that fault.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class FaultTests
    {
        static FaultJob Diagnosed(int kind)
        {
            var f = new FaultJob(kind);
            Assert.AreEqual(kind, f.Kind);
            for (int i = 0; i < 20 && !f.Diagnosed; i++) f.Tick(0.1f, true, false);
            Assert.IsTrue(f.Diagnosed, "the diagnostic ran");
            f.Tick(0.05f, false, false);
            return f;
        }

        [Test]
        public void EverySeedIsAFault()
        {
            var seen = new bool[Fault.Count];
            for (int s = 0; s < 9; s++) seen[new FaultJob(s).Kind] = true;
            CollectionAssert.DoesNotContain(seen, false);
        }

        [Test]
        public void FlatTapTheLugsThenHoldTheSpare()
        {
            var f = Diagnosed(Fault.Flat);
            for (int i = 0; i < FaultJob.Lugs; i++) f.Tick(0.05f, false, true);
            Assert.AreEqual(2, f.Step, "lugs off");
            for (int i = 0; i < 20 && !f.Done; i++) f.Tick(0.1f, true, false);
            Assert.IsTrue(f.Done);
            Assert.IsTrue(f.Clean);
            Assert.AreEqual(1f, f.Progress);
        }

        [Test]
        public void BatteryCrankOnTheWindowOrItFloods()
        {
            var f = Diagnosed(Fault.Battery);
            for (int i = 0; i < 15 && f.Step == 1; i++) f.Tick(0.1f, true, false);
            Assert.AreEqual(2, f.Step, "clamped");
            f.Tick(0.05f, false, false);
            while (f.CrankOn) f.Tick(0.05f, false, false);
            f.Tick(0f, false, true);
            Assert.AreEqual(2, f.Event, "off the window: flooded");
            Assert.AreEqual(1, f.Mistakes);
            while (!f.CrankOn) f.Tick(0.05f, false, false);
            f.Tick(0f, false, true);
            Assert.IsTrue(f.Done);
            Assert.IsFalse(f.Clean, "a mistake on the way");
        }

        [Test]
        public void CoolantLetGoInTheGreen()
        {
            var f = Diagnosed(Fault.Overheat);
            // pour past full: it spills
            for (int i = 0; i < 40 && f.Mistakes == 0; i++) f.Tick(0.1f, true, false);
            Assert.AreEqual(1, f.Mistakes, "spilled");
            f.Tick(0.1f, false, false);
            Assert.IsFalse(f.Done, "letting go low does nothing");
            while (f.Gauge < FaultJob.GreenLow + 0.05f) f.Tick(0.05f, true, false);
            Assert.LessOrEqual(f.Gauge, FaultJob.GreenHigh);
            f.Tick(0.05f, false, false);
            Assert.IsTrue(f.Done, "let go in the green");
        }

        [Test]
        public void CleanFixPaysTheMechanic()
        {
            var bonus = JobPay.For(JobVerb.CleanFix, 1);
            Assert.AreEqual(JobPay.CleanFixCash, bonus.Cash);
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Mechanic, JobVerb.CleanFix));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Ems, JobVerb.CleanFix));
            foreach (var line in new[] { "Mechanic: Hold to run the diagnostic.", "Mechanic: CRANK!", "Repaired. Clean job, +$10." })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Mechanic, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }
    }
}
