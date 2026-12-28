// The chop shop (docs/ROLES.md, step 2).
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class ChopTests
    {
        [Test]
        public void EachPartPaysOnceAndTheCarEnds()
        {
            var work = new ChopWork();
            Assert.IsFalse(work.Tick(5f, 0, false).Paid, "not holding");
            Assert.IsFalse(work.Tick(ChopWork.HoldPart * 0.5f, 0, true).Paid, "half a part");
            Assert.IsFalse(work.Tick(ChopWork.HoldPart * 0.4f, 1, true).Paid, "moving to another part starts over");
            int total = 0;
            for (int i = 0; i < ChopWork.Parts.Length; i++)
            {
                // the wheels are four cuts and pay with the last
                if (i == ChopWork.Wheels)
                    for (int w = 1; w < ChopWork.WheelCount; w++)
                    {
                        Assert.IsFalse(work.Tick(ChopWork.HoldWheel + 0.1f, i, true).Paid, "wheel " + w);
                        Assert.AreEqual(w, work.WheelsOff); Assert.IsFalse(work.Done[i]);
                    }
                var pay = work.Tick(ChopWork.HoldPart + 0.1f, i, true);
                Assert.IsTrue(pay.Paid, ChopWork.Parts[i]);
                Assert.AreEqual(JobVerb.Chop, pay.Verb);
                Assert.AreEqual(i, work.Finished);
                total += pay.Cash;
                Assert.IsFalse(work.Tick(ChopWork.HoldPart + 0.1f, i, true).Paid, "no second pay");
            }
            Assert.IsTrue(work.Complete);
            Assert.AreEqual(JobPay.ChopCash * ChopWork.Parts.Length, total);
        }

        [Test]
        public void OnlyTheRightRolesGetPaid()
        {
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Mechanic, JobVerb.Chop));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.Chop));
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.ChopSale));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Mechanic, JobVerb.ChopSale));
            Assert.AreEqual(JobPay.ChopSaleCash, JobPay.FromRequest(JobVerb.ChopSale, 0, 0).Cash);
        }

        [Test]
        public void PartSpotsSitAroundTheCar()
        {
            for (int i = 0; i < ChopWork.Parts.Length; i++)
            {
                ChopWork.Spot(i, 4.4f, 1.9f, out float x, out float z);
                bool outside = System.Math.Abs(x) > 0.95f || System.Math.Abs(z) > 2.2f;
                Assert.IsTrue(outside, ChopWork.Parts[i] + " is outside the body");
            }
        }

        [Test]
        public void ChopPromptsStayOnTheirShift()
        {
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Mechanic, "Hold to strip the hood."));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Mechanic, "Strip the hot car. 3 parts left."));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, "Hold to strip the hood."));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Crew, "Stop in the bay. The chop shop pays $120."));
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Mechanic, "Stop in the bay. The chop shop pays $120."));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Mechanic, "Reach the wreck. Crash call."));
        }
    }
}
