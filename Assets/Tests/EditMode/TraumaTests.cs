// EMS calls: a clock on the patient, a treatment per injury, transport to the clinic paid by condition.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class TraumaTests
    {
        static TraumaCase For(int injury, int cause = 0)
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var c = new TraumaCase(seed);
                if (c.InjuryKind == injury && c.CauseKind == cause) return c;
            }
            Assert.Fail("no seed for injury " + injury + " cause " + cause);
            return null;
        }

        [Test]
        public void EverySeedIsAValidPatient()
        {
            var seen = new bool[Injury.Count];
            for (int seed = 0; seed < 40; seed++)
            {
                var c = new TraumaCase(seed);
                seen[c.InjuryKind] = true;
                Assert.That(c.Condition, Is.InRange(60f, 85f));
            }
            CollectionAssert.DoesNotContain(seen, false, "every injury comes up");
        }

        [Test]
        public void TheClockRunsFromTheCall()
        {
            var c = For(Injury.Bleeding);
            float start = c.Condition;
            c.Tick(10f, false, false);
            Assert.AreEqual(start - 10f * TraumaCase.EnrouteDrain, c.Condition, 0.01f);
            c.Arrive();
            c.Tick(1f, false, false);
            Assert.AreEqual(start - 10f * TraumaCase.EnrouteDrain - 1.6f, c.Condition, 0.01f, "bleeding drains fast untreated");
        }

        [Test]
        public void BleedingPressureThenWrap()
        {
            var c = For(Injury.Bleeding);
            c.Arrive();
            float before = c.Condition;
            for (int i = 0; i < 30 && c.Step == 0; i++) c.Tick(0.1f, true, false);
            Assert.AreEqual(1, c.Step, "pressure held");
            Assert.AreEqual(before, c.Condition, 0.01f, "pressure stops the bleeding");
            for (int i = 0; i < TraumaCase.WrapTaps; i++) c.Tick(0.05f, false, true);
            Assert.AreEqual(TraumaStage.Load, c.Stage);
            Assert.AreEqual(TraumaEvent.Stable, c.Event);
        }

        [Test]
        public void CprOnTheBeatOnly()
        {
            var c = For(Injury.NotBreathing);
            c.Arrive();
            // a push off the beat costs him
            c.Tick(TraumaCase.Beat * 0.5f, false, false);
            Assert.IsFalse(c.OnBeat);
            float before = c.Condition;
            c.Tick(0f, false, true);
            Assert.AreEqual(TraumaEvent.Mistake, c.Event);
            Assert.Less(c.Condition, before);
            // pushes on the beat count
            c.Tick(TraumaCase.Beat * 0.5f, false, false);
            for (int i = 0; i < TraumaCase.Compressions; i++)
            {
                Assert.IsTrue(c.OnBeat);
                c.Tick(0f, false, true);
                c.Tick(TraumaCase.Beat, false, false);
            }
            Assert.AreEqual(1, c.Step, "compressions done, now breaths");
            for (int b = 0; b < TraumaCase.Breaths; b++)
            {
                for (int i = 0; i < 11; i++) c.Tick(0.1f, true, false);
                c.Tick(0.1f, false, false);
            }
            Assert.AreEqual(TraumaStage.Load, c.Stage);
        }

        [Test]
        public void BrokenLegLetGoAndYouDropHim()
        {
            var c = For(Injury.BrokenLeg);
            c.Arrive();
            for (int i = 0; i < 21; i++) c.Tick(0.1f, true, false);
            Assert.AreEqual(1, c.Step, "splinted");
            c.Tick(0.5f, true, false);
            float before = c.Condition;
            c.Tick(0.1f, false, false);
            Assert.AreEqual(TraumaEvent.Mistake, c.Event);
            Assert.Less(c.Condition, before - TraumaCase.DropCost + 0.1f);
            for (int i = 0; i < 16; i++) c.Tick(0.1f, true, false);
            Assert.AreEqual(TraumaStage.Load, c.Stage);
        }

        [Test]
        public void UnconsciousPickTheRightFix()
        {
            for (int cause = 0; cause < Cause.Count; cause++)
            {
                var c = For(Injury.Unconscious, cause);
                c.Arrive();
                for (int i = 0; i < 11; i++) c.Tick(0.1f, true, false);
                Assert.AreEqual(1, c.Step, "vitals checked");
                int wrong = (cause + 1) % Cause.Count;
                while (c.Showing != wrong) c.Tick(0.1f, false, false);
                float before = c.Condition;
                c.Tick(0f, false, true);
                Assert.AreEqual(TraumaEvent.Mistake, c.Event);
                Assert.Less(c.Condition, before - TraumaCase.WrongFixCost + 0.1f);
                while (c.Showing != cause) c.Tick(0.1f, false, false);
                c.Tick(0f, false, true);
                Assert.AreEqual(TraumaStage.Load, c.Stage, "cause " + cause);
            }
        }

        [Test]
        public void ClinicPaysByConditionAndCrashesCost()
        {
            var careful = For(Injury.BrokenLeg);
            careful.Arrive();
            for (int i = 0; i < 21; i++) careful.Tick(0.1f, true, false);
            for (int i = 0; i < 16; i++) careful.Tick(0.1f, true, false);
            careful.Loaded();
            Assert.AreEqual(TraumaStage.Transport, careful.Stage);
            var rough = For(Injury.BrokenLeg);
            rough.Condition = careful.Condition; rough.Stage = TraumaStage.Transport;
            rough.Crash(); rough.Crash();
            var good = careful.Deliver();
            var bad = rough.Deliver();
            Assert.Greater(good.Cash, bad.Cash);
            Assert.AreEqual(JobVerb.Transport, good.Verb);
            var again = JobPay.FromRequest(JobVerb.Transport, good.Meter, good.Flags);
            Assert.AreEqual(good.Cash, again.Cash, "the server pays the same");
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Ems, JobVerb.Transport));
            Assert.IsFalse(JobPay.RoleAllows(ShiftIds.CabDriver, JobVerb.Transport));
        }

        [Test]
        public void ALongDriveNeverKillsHim()
        {
            var c = new TraumaCase(0);
            for (int i = 0; i < 600; i++) c.Tick(1f, false, false);
            Assert.AreEqual(TraumaStage.Enroute, c.Stage, "still waiting for you");
            Assert.AreEqual(TraumaCase.EnrouteFloor, c.Condition, 0.01f, "bad, but there to be saved");
        }

        [Test]
        public void WaitTooLongAndHeIsLost()
        {
            var c = For(Injury.Bleeding);
            c.Arrive();
            for (int i = 0; i < 100 && !c.Done; i++) c.Tick(1f, false, false);
            Assert.AreEqual(TraumaStage.Lost, c.Stage);
            Assert.IsFalse(c.Deliver().Paid);
        }

        [Test]
        public void EveryThirdCallHasMoreThanOneHurt()
        {
            Assert.AreEqual(1, TraumaScene.SizeFor(0));
            Assert.AreEqual(1, TraumaScene.SizeFor(1));
            Assert.AreEqual(2, TraumaScene.SizeFor(2));
            Assert.AreEqual(3, TraumaScene.SizeFor(5));
            var scene = new TraumaScene(17, 3);
            Assert.AreEqual(3, scene.Cases.Count);
            Assert.AreEqual(3, new System.Collections.Generic.HashSet<int>(scene.Cases.ConvertAll(c => c.InjuryKind)).Count, "a different injury each");
        }

        [Test]
        public void EveryClockRunsButOnlyOneGetsTheButton()
        {
            var scene = new TraumaScene(17, 2);
            scene.Arrive();
            Assert.IsTrue(scene.OnScene);
            // work on one whose first step is a hold (not CPR, which is taps)
            int active = scene.Cases[0].InjuryKind == Injury.NotBreathing ? 1 : 0, other = 1 - active;
            Assert.AreNotEqual(Injury.NotBreathing, scene.Cases[active].InjuryKind);
            var before = scene.Cases.ConvertAll(c => c.Condition);
            scene.Tick(0.5f, active, true, false);
            Assert.Less(scene.Cases[other].Condition, before[other], "the other one keeps getting worse");
            if (scene.Cases[active].InjuryKind != Injury.Bleeding) Assert.Less(scene.Cases[active].Condition, before[active]);
            Assert.Greater(scene.Cases[active].Hold, 0f, "the one you work on gets the button");
            Assert.AreEqual(0f, scene.Cases[other].Hold, "the other does not");
        }

        [Test]
        public void LoadOnceNobodyIsLeftAndThePayIsPerPatient()
        {
            var scene = new TraumaScene(17, 2);
            scene.Arrive();
            Assert.IsFalse(scene.ReadyToLoad);
            scene.Cases[0].Stage = TraumaStage.Load;
            Assert.IsFalse(scene.ReadyToLoad, "one still on the ground");
            scene.Cases[1].Stage = TraumaStage.Lost;
            Assert.IsTrue(scene.ReadyToLoad, "the other was lost: go");
            scene.Load();
            Assert.IsTrue(scene.Riding);
            var two = new TraumaScene(17, 2);
            two.Arrive();
            foreach (var c in two.Cases) c.Stage = TraumaStage.Load;
            two.Load();
            Assert.AreEqual(2, two.Deliver().Count, "the clinic pays for each");
            Assert.AreEqual(1, scene.Deliver().Count);
            Assert.IsTrue(scene.Done);
            StringAssert.Contains("--", scene.Vitals());
        }

        [Test]
        public void WorstOffIsTheLowest()
        {
            var scene = new TraumaScene(17, 3);
            scene.Arrive();
            scene.Cases[0].Condition = 70f; scene.Cases[1].Condition = 30f; scene.Cases[2].Condition = 50f;
            Assert.AreEqual(1, scene.Worst());
            scene.Cases[1].Stage = TraumaStage.Load;
            Assert.AreEqual(2, scene.Worst(), "a stable one is not on the list");
        }

        [Test]
        public void HotSceneTurnsSafeThreeWays()
        {
            var wait = new HotScene();
            wait.Tick(HotScene.PoliceSeconds - 1f, false, false, false);
            Assert.IsTrue(wait.Hot);
            wait.Tick(1.1f, false, false, false);
            Assert.IsFalse(wait.Hot, "the police get there");
            Assert.AreEqual(1, wait.Event);
            Assert.IsTrue(wait.ByPolice);
            Assert.IsFalse(wait.WentInHot);

            var patrol = new HotScene();
            patrol.Tick(2f, true, false, false);
            Assert.IsFalse(patrol.Hot, "a patrol player secured it");
            Assert.IsTrue(patrol.ByPolice);

            var fought = new HotScene();
            fought.Tick(1f, false, false, true);
            Assert.IsTrue(fought.WentInHot, "treating while it is hot");
            fought.Tick(1f, false, true, true);
            Assert.IsFalse(fought.Hot);
            Assert.IsFalse(fought.ByPolice, "you put the crew down");
            fought.Tick(1f, false, true, true);
            Assert.AreEqual(0, fought.Event, "only once");
        }

        [Test]
        public void GoingInHotPaysOnce()
        {
            var calm = JobPay.Transport(70);
            var hot = JobPay.Transport(70, true);
            Assert.AreEqual(calm.Cash + JobPay.HotBonus, hot.Cash);
            Assert.AreEqual(hot.Cash, JobPay.FromRequest(JobVerb.Transport, hot.Meter, hot.Flags).Cash, "the server pays the same");
            var scene = new TraumaScene(17, 2);
            scene.Arrive();
            foreach (var c in scene.Cases) c.Stage = TraumaStage.Load;
            scene.Load();
            var pays = scene.Deliver(true);
            Assert.AreEqual(2, pays.Count);
            Assert.AreEqual(1, pays[0].Flags, "the bonus on the first");
            Assert.AreEqual(0, pays[1].Flags, "not on the second");
        }

        [Test]
        public void CardiacArrestIsForParamedics()
        {
            for (int seed = 0; seed < 60; seed++) Assert.AreNotEqual(Injury.Cardiac, new TraumaCase(seed).InjuryKind, "an EMT never gets one");
            TraumaCase c = null;
            for (int seed = 0; seed < 60 && c == null; seed++) { var t = new TraumaCase(seed, true); if (t.InjuryKind == Injury.Cardiac) c = t; }
            Assert.IsNotNull(c, "a paramedic does");
            c.Arrive();
            for (int shock = 0; shock < TraumaCase.Shocks; shock++)
            {
                for (int i = 0; i < 30 && c.Step == 0; i++) c.Tick(0.1f, true, false);
                Assert.AreEqual(1, c.Step, "charged");
                while (c.Shockable) c.Tick(0.05f, false, false);
                float before = c.Condition;
                c.Tick(0f, false, true);
                Assert.AreEqual(TraumaEvent.Mistake, c.Event, "no shock on a flat line");
                Assert.Less(c.Condition, before - TraumaCase.BadShockCost + 0.1f);
                while (!c.Shockable) c.Tick(0.05f, false, false);
                c.Tick(0f, false, true);
            }
            Assert.AreEqual(TraumaStage.Load, c.Stage);
        }

        [Test]
        public void ParamedicRankAndPay()
        {
            Assert.AreEqual("EMT", EmsRank.Name(0));
            Assert.AreEqual(EmsRank.ParamedicAt, EmsRank.ToGo(0));
            Assert.AreEqual("Paramedic", EmsRank.Name(EmsRank.ParamedicAt));
            var emt = JobPay.Transport(80);
            var medic = JobPay.Transport(80, false, true);
            Assert.AreEqual(emt.Cash * (100 + EmsRank.ParamedicPercent) / 100, medic.Cash);
            var both = JobPay.Transport(80, true, true);
            Assert.AreEqual(3, both.Flags);
            Assert.AreEqual(both.Cash, JobPay.FromRequest(JobVerb.Transport, both.Meter, both.Flags).Cash, "the server pays the same");
        }

        [Test]
        public void TreatmentLinesAreEmsOnly()
        {
            foreach (var line in new[] { "EMS: Hold pressure on the wound. [72%]", "EMS: PUSH! 3/12 [60%]", "EMS: Monitor: VF. SHOCK NOW! [55%]", "EMS: Scene is not safe at the Laundromat. Wait for police (20s) or go in hot for +$25. [70% 66%]", "Delivered to the clinic in 70% shape. $62.", "Lost him. Faster next time." })
            {
                Assert.IsTrue(ShiftGate.Allows(ShiftIds.Ems, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, line), line);
                Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, line), line);
            }
        }
    }
}
