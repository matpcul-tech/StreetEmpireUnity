// The detective's case: three people, clues that clear two of them, an interview with no clock, and what comes of it.
using NUnit.Framework;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Tests
{
    public class CaseTalkTests
    {
        [SetUp] public void Begin() => CaseMemory.Reset();
        [TearDown] public void End() => CaseMemory.Reset();

        static int Item(SceneSetup s, int tag) { for (int i = 0; i < s.Items.Length; i++) if (s.Items[i].Tag == tag) return i; return -1; }

        static void Play(SceneSetup s, CaseTalk t)
        {
            while (t.State == CaseTalk.Talking) { var c = t.Now; if (c.Answer == Claim.Accuse) t.Show(Item(s, c.Proof)); else t.Answer(c.Answer); Assert.AreEqual(CaseTalk.Right, t.Event, c.Ask); }
        }

        [Test]
        public void TheCluesLeaveOnePersonAndNoneGivesItAwayAlone()
        {
            var did = new int[6];
            for (int kind = 1; kind <= IncidentKind.Last; kind++)
                for (int seed = 0; seed < 400; seed++)
                {
                    var s = SceneSetup.For(kind, seed); string at = "kind " + kind + " seed " + seed; did[s.People[s.Culprit]]++;
                    Assert.AreEqual(3, new System.Collections.Generic.HashSet<int>(s.People).Count, at);
                    Assert.AreEqual(s.Crew, SceneSetup.Crews[Suspects.All[s.People[s.Culprit]].Crew], at);
                    for (int w = 0; w < 3; w++)
                    {
                        bool all = true; for (int i = 0; i < s.Items.Length; i++) all &= s.Fits(i, w);
                        Assert.AreEqual(w == s.Culprit, all, at + " person " + w);
                    }
                    for (int i = 0; i < s.Items.Length; i++) { int fit = 0; for (int w = 0; w < 3; w++) if (s.Fits(i, w)) fit++; Assert.GreaterOrEqual(fit, 2, at + ": one clue alone must not name him"); }
                    Assert.GreaterOrEqual(Item(s, ClueTag.Proof), 0); Assert.GreaterOrEqual(Item(s, ClueTag.Mark), 0);
                }
            foreach (int n in did) Assert.Greater(n, 100, "everybody does it sometimes");
        }

        [Test]
        public void EveryInterviewCanBeWonWithWhatIsInTheNotebook()
        {
            for (int kind = 1; kind <= IncidentKind.Last; kind++)
                for (int seed = 0; seed < 60; seed++)
                    for (int w = 0; w < 3; w++)
                        for (int tries = 0; tries < 3; tries++)
                        {
                            CaseMemory.Reset(); var s = SceneSetup.For(kind, seed); var t = new CaseTalk(s, w, tries); Play(s, t);
                            Assert.AreEqual(CaseTalk.Verdict, t.State); Assert.AreEqual(t.Guilty ? 2 : 0, t.Broken); Assert.AreEqual(CaseTalk.Patience, t.Left);
                            foreach (var c in t.Said) { Assert.IsFalse((c.Says + c.Gives).Contains("{"), c.Says); StringAssert.DoesNotContain("gun", c.Says + c.Gives + c.Ask); }
                        }
        }

        [Test]
        public void TheRightOneHasAReasonAndThreeEndings()
        {
            for (int choice = 0; choice < 3; choice++)
            {
                CaseMemory.Reset(); var s = SceneSetup.For(IncidentKind.Robbery, 11); var book = new CaseBook(s); CaseMemory.Raise(Suspects.All[s.People[s.Culprit]].Crew);
                var t = book.Bring(s.Culprit); Play(s, t); t.Decide(true);
                Assert.AreEqual(CaseTalk.Ending, t.State); Assert.Contains(t.Reply, Suspects.Motives);
                t.Finish(choice); Assert.AreEqual(CaseTalk.Closed, t.Outcome); Assert.IsFalse(book.Settle());
                Assert.AreEqual(0, CaseMemory.Heat(t.Card.Crew), "a closed case settles the crew");
                Assert.AreEqual(choice == CaseTalk.Inform ? s.People[s.Culprit] : -1, CaseMemory.Informant);
            }
        }

        [Test]
        public void TheInformantClearsSomebodyInnocentOnceOnly()
        {
            for (int seed = 0; seed < 60; seed++)
            {
                var s = SceneSetup.For(IncidentKind.StolenCar, seed); CaseMemory.Informant = s.People[(s.Culprit + 1 + seed % 2) % 3];
                var book = new CaseBook(s); int off = 0; for (int i = 0; i < 3; i++) if (book.Cleared[i]) { off++; Assert.AreNotEqual(s.Culprit, i); }
                Assert.AreEqual(1, off); Assert.IsNotEmpty(book.Tip); Assert.AreEqual(-1, CaseMemory.Informant); Assert.IsEmpty(new CaseBook(s).Tip);
            }
        }

        [Test]
        public void TheWrongNameMakesACrewSoreAndTheCaseNeedsMore()
        {
            var s = SceneSetup.For(IncidentKind.Fight, 5); var book = new CaseBook(s); int w = (s.Culprit + 1) % 3, crew = Suspects.All[s.People[w]].Crew;
            var t = book.Bring(w); Play(s, t); t.Decide(true);
            Assert.AreEqual(CaseTalk.Walked, t.Outcome); Assert.AreEqual(1, CaseMemory.Heat(crew)); Assert.IsTrue(book.Settle(), "new evidence first"); Assert.IsFalse(book.Open(w), "he is off the list"); Assert.IsTrue(book.Open(s.Culprit));
            Assert.AreEqual(CaseTalk.Patience - 1, new CaseTalk(s, w, 1).Left, "a sore crew calls the lawyer sooner");
            int items = s.Items.Length, lead = s.AddLead(0); Assert.AreEqual(items, lead); Assert.AreEqual(ClueTag.Lead, s.Items[lead].Tag); StringAssert.Contains(s.Crew, s.Items[lead].Line);
            var work = new SceneWork(s); s.AddLead(1); work.Grow(); Assert.AreEqual(s.Items.Length, work.Done.Length);
        }

        [Test]
        public void AnInnocentPersonGoesHomeForFree()
        {
            var s = SceneSetup.For(IncidentKind.Fight, 5); var book = new CaseBook(s); int w = (s.Culprit + 2) % 3; var t = book.Bring(w); Play(s, t); t.Decide(false);
            Assert.AreEqual(CaseTalk.LetGo, t.Outcome); Assert.IsFalse(book.Settle()); Assert.AreEqual(0, book.Misses); Assert.AreEqual(0, CaseMemory.Heat(t.Card.Crew)); Assert.IsTrue(book.Cleared[w]);
        }

        [Test]
        public void MistakesRunOutButADareIsFree()
        {
            var s = SceneSetup.For(IncidentKind.Crash, 8); var t = new CaseTalk(s, s.Culprit, 0);
            while (t.Now.Answer != Claim.Accuse) t.Answer(t.Now.Answer);
            t.Answer(Claim.Doubt); Assert.AreEqual(CaseTalk.Close, t.Event); Assert.AreEqual(CaseTalk.Patience, t.Left);
            for (int i = 0; i < s.Items.Length; i++) if (s.Items[i].Tag >= ClueTag.Place && s.Items[i].Tag <= ClueTag.Car) { t.Show(i); Assert.AreEqual(CaseTalk.Close, t.Event, "a clue that fits is no mistake"); }
            for (int i = 0; i < CaseTalk.Patience; i++) { Assert.AreEqual(CaseTalk.Talking, t.State); t.Answer(Claim.Truth); Assert.AreEqual(CaseTalk.Wrong, t.Event); }
            Assert.AreEqual(CaseTalk.Lawyer, t.Outcome);
        }

        [Test]
        public void AfterThreeMissesItGoesCold()
        {
            var s = SceneSetup.For(IncidentKind.Crash, 8); var book = new CaseBook(s);
            for (int i = 0; i < CaseBook.Tries; i++) { Assert.IsFalse(book.Cold); var t = book.Bring(s.Culprit); while (t.State == CaseTalk.Talking) t.Answer(t.Now.Answer == Claim.Truth ? Claim.Doubt : Claim.Truth); Assert.IsTrue(book.Settle()); }
            Assert.IsTrue(book.Cold); Assert.IsNull(book.Bring(s.Culprit));
        }

        [Test]
        public void TheDetectiveServesHisOwnWarrant()
        {
            Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Investigator, JobVerb.Solved)); Assert.IsTrue(JobPay.RoleAllows(ShiftIds.Investigator, JobVerb.Raid)); Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.Solved)); Assert.IsFalse(JobPay.RoleAllows(ShiftIds.Crew, JobVerb.Raid));
            Assert.IsTrue(ShiftGate.Allows(ShiftIds.Investigator, "Detective: open the notebook. Who did it?")); Assert.IsFalse(ShiftGate.Allows(ShiftIds.Crew, "Detective: open the notebook. Who did it?"));
            try { ShiftGate.OnWarrant = true; Assert.IsTrue(ShiftGate.Allows(ShiftIds.Investigator, "Raid the Red Kings spot.")); Assert.IsFalse(ShiftGate.Allows(ShiftIds.Ems, "Raid the Red Kings spot.")); } finally { ShiftGate.OnWarrant = false; }
            Assert.IsFalse(ShiftGate.Allows(ShiftIds.Investigator, "Raid the Red Kings spot."));
        }

        [Test]
        public void FourClosedCasesMeetAtOneDoorAndItIsAllKept()
        {
            for (int i = 0; i < CaseMemory.Lines; i++) { Assert.IsFalse(CaseMemory.BigReady); var s = SceneSetup.For(1 + i, 40 + i); var t = new CaseBook(s).Bring(s.Culprit); Play(s, t); t.Decide(true); t.Finish(CaseTalk.Arrest); Assert.AreEqual(i + 1, CaseMemory.Board.Count); Assert.AreEqual(s.People[s.Culprit], CaseMemory.Board[i].Person); }
            Assert.IsTrue(CaseMemory.BigReady); var n = new int[3]; foreach (var p in CaseMemory.Board) n[Suspects.All[p.Person].Crew]++; foreach (int c in n) Assert.LessOrEqual(c, n[CaseMemory.BigCrew]);
            CaseMemory.Raise(1); CaseMemory.Informant = 4; string kept = CaseMemory.Pack(); CaseMemory.Reset(); Assert.AreEqual(0, CaseMemory.Board.Count); CaseMemory.Unpack(kept);
            Assert.AreEqual(kept, CaseMemory.Pack()); Assert.AreEqual(1, CaseMemory.Heat(1)); Assert.AreEqual(4, CaseMemory.Informant); CaseMemory.BigDone(); Assert.AreEqual(1, CaseMemory.Bosses); Assert.IsFalse(CaseMemory.BigReady);
            foreach (var odd in new[] { "", "x", "1,2", "9,-4,1,77,-2,999,61" }) { CaseMemory.Unpack(odd); for (int c = 0; c < 3; c++) Assert.IsTrue(CaseMemory.Heat(c) >= 0 && CaseMemory.Heat(c) <= CaseMemory.Most); Assert.IsTrue(CaseMemory.Informant < Suspects.All.Length); }
        }

        [Test]
        public void EveryKindOfCallHasItsOwnWords()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int kind = 1; kind <= IncidentKind.Last; kind++) { var c = SceneSetup.Call(kind); Assert.IsTrue(seen.Add(c[1]), "kind " + kind); Assert.AreNotEqual("call", IncidentKind.Name(kind)); Assert.AreNotEqual(0, IncidentKind.Calls(kind, false) & IncidentKind.Bit(ShiftIds.Investigator)); }
            int ran = 0, stayed = 0; for (int seed = 0; seed < 300; seed++) { var s = SceneSetup.For(IncidentKind.Tagging, seed); if (s.Bolts(s.Culprit)) ran++; else stayed++; } Assert.Greater(ran, 40); Assert.Greater(stayed, ran);
        }
    }
}
