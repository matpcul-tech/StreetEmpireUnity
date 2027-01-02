// The detective's case after the scene is worked: three people it could be, a notebook that clears two of them, and an
// interview with no clock. The suspect says four things. The eyes stay on you when it is true. When they do not, something
// is being hidden, and if a clue in the notebook says otherwise you can prove it. Innocent people hide things too.
// Everything said comes from what the scene holds (Incidents.cs SceneSetup), so the notebook decides it, not luck.
using System.Collections.Generic;

namespace StreetEmpire.Sim.Jobs
{
    /// <summary>What a clue is worth. The first three are about the night of the three suspects (Fact) and clear one of them.</summary>
    public static class ClueTag
    {
        public const int Nothing = 0, Place = 1, Shoes = 2, Car = 3;
        /// <summary>Proof and Mark catch the right one in a lie. A Lead is found later, when a try at the case went wrong.</summary>
        public const int Proof = 4, Mark = 5, Lead = 6;
    }

    /// <summary>What the patrol log has on each suspect's night, and how each of it looks at a scene.</summary>
    public static class Fact
    {
        public const int Place = 0, Shoes = 1, Car = 2;
        public static readonly string[] Places = { "car wash", "scrapyard", "docks" };
        public static readonly string[] Traces = { "Car wash soap and wax", "Scrapyard rust and grease", "White dock salt" };
        public static readonly string[] Wears = { "Work boots", "White sneakers", "Dress shoes" };
        public static readonly string[] Prints = { "a heavy work boot", "a flat sneaker sole", "a smooth dress shoe" };
        public static readonly string[] Cars = { "red sedan", "white van", "blue coupe" };
    }

    public sealed class SuspectCard
    {
        public readonly string First, Last, Look; public readonly int Crew; public readonly bool Woman;
        public SuspectCard(string first, string last, int crew, bool woman, string look) { First = first; Last = last; Crew = crew; Woman = woman; Look = look; }
        public string Name => First + " " + Last;
        public string He => Woman ? "She" : "He";
        /// <summary>{He} {he} {him} {his} in a line become the right words.</summary>
        public string Say(string line) => line.Replace("{He}", He).Replace("{he}", Woman ? "she" : "he").Replace("{him}", Woman ? "her" : "him").Replace("{his}", Woman ? "her" : "his").Replace("{His}", Woman ? "Her" : "His").Replace("{Name}", First);
    }

    /// <summary>The people the detective keeps meeting: two from each crew, in the bodies that crew wears on the street.</summary>
    public static class Suspects
    {
        public static readonly SuspectCard[] All =
        {
            new SuspectCard("Trey", "Boone", 0, false, "reds-m-3"), new SuspectCard("Rosa", "Kane", 0, true, "reds-f-2"),
            new SuspectCard("Andre", "Vale", 1, false, "blue-rp-m-1"), new SuspectCard("Mona", "Reyes", 1, true, "blue-rp-f-1"),
            new SuspectCard("Jonah", "Pryce", 2, false, "gold-rp-m-1"), new SuspectCard("Nia", "Cole", 2, true, "gold-rp-f-1"),
        };
        public static readonly string[] CrewNames = { "Red Kings", "Blue Hand", "Gold Line" };
        public static readonly string[] Motives =
        {
            "\"My mother's clinic bill. They were going to send her home.\"",
            "\"I owed the crew. You don't get to owe the crew for long.\"",
            "\"They said do this one thing and you're one of us.\"",
            "\"I messed up last week. This was supposed to cover it.\"",
        };
    }

    /// <summary>What the town remembers between cases: how sore each crew is at this detective, and who owes him a word. A
    /// wrong name makes a crew sore and its people call a lawyer sooner. A closed case settles it some.</summary>
    public static class CaseMemory
    {
        public const int Most = 2;
        static readonly int[] heat = new int[3];
        /// <summary>The informant (an index into Suspects.All) who will clear somebody on the next case, or -1.</summary>
        public static int Informant = -1;
        public static int Heat(int crew) => crew >= 0 && crew < heat.Length ? heat[crew] : 0;
        public static void Raise(int crew) { if (crew >= 0 && crew < heat.Length && heat[crew] < Most) heat[crew]++; }
        public static void Cool(int crew) { if (crew >= 0 && crew < heat.Length && heat[crew] > 0) heat[crew]--; }
        public static void Reset() { for (int i = 0; i < heat.Length; i++) heat[i] = 0; Informant = -1; board.Clear(); Bosses = 0; }

        // ---------------------------------------------------------------- the crime board

        /// <summary>Closed cases it takes before the lines on the board meet.</summary>
        public const int Lines = 4;
        static readonly List<Pin> board = new List<Pin>();
        public struct Pin { public int Person, Kind; }
        public static IReadOnlyList<Pin> Board => board;
        /// <summary>Times he went to the top of it.</summary>
        public static int Bosses;
        public static void Close(int person, int kind) { if (board.Count < 8) board.Add(new Pin { Person = person, Kind = kind }); }
        public static bool BigReady => board.Count >= Lines;
        /// <summary>The crew the most lines run to. Everybody on the board sold to the same people, and these are them.</summary>
        public static int BigCrew
        {
            get { var n = new int[3]; foreach (var p in board) n[Suspects.All[p.Person].Crew]++; int best = 0; for (int i = 1; i < 3; i++) if (n[i] > n[best]) best = i; return best; }
        }
        public static void BigDone() { board.Clear(); Bosses++; }

        /// <summary>As one line of text, to keep between visits.</summary>
        public static string Pack()
        {
            var s = heat[0] + "," + heat[1] + "," + heat[2] + "," + Informant + "," + Bosses; foreach (var p in board) s += "," + (p.Person * 10 + p.Kind); return s;
        }

        /// <summary>Back from that line. Anything odd in it and everything starts clean.</summary>
        public static void Unpack(string s)
        {
            Reset(); if (string.IsNullOrEmpty(s)) return; var part = s.Split(','); var n = new int[part.Length];
            for (int i = 0; i < part.Length; i++) if (!int.TryParse(part[i], out n[i])) return;
            if (n.Length < 5) return;
            for (int i = 0; i < 3; i++) heat[i] = n[i] < 0 ? 0 : n[i] > Most ? Most : n[i];
            Informant = n[3] >= 0 && n[3] < Suspects.All.Length ? n[3] : -1; Bosses = n[4] < 0 ? 0 : n[4];
            for (int i = 5; i < n.Length; i++) if (n[i] >= 0 && n[i] / 10 < Suspects.All.Length) Close(n[i] / 10, n[i] % 10);
        }
    }

    public sealed class Claim
    {
        public const int Truth = 0, Doubt = 1, Accuse = 2;
        /// <summary>What each button makes the detective say.</summary>
        public static readonly string[] Words = { "\"Okay. I believe you.\"", "\"You're leaving something out.\"", "\"That's a lie. Look at this.\"" };
        public string Ask, Says;
        /// <summary>Which of the three is right, and the clue (ClueTag) that proves it when it is Accuse.</summary>
        public int Answer, Proof;
        /// <summary>What comes of the right one.</summary>
        public string Gives;
        /// <summary>The eyes go somewhere else. They stay on the detective for the truth.</summary>
        public bool Shifty => Answer != Truth;
    }

    public sealed class CaseTalk
    {
        /// <summary>Mistakes before the lawyer is called.</summary>
        public const int Patience = 3, Claims = 4;
        /// <summary>What just happened. Close: no mistake, but it does not settle it either.</summary>
        public const int None = 0, Right = 1, Wrong = 2, Close = 3;
        public const int Talking = 0, Verdict = 1, Ending = 2, Over = 3;
        public const int Closed = 1, Walked = 2, Lawyer = 3, LetGo = 4;
        /// <summary>What to do with the right one.</summary>
        public const int Arrest = 0, MakeGood = 1, Inform = 2;

        /// <summary>Which of the scene's three.</summary>
        public readonly int Who;
        public readonly SuspectCard Card;
        public readonly bool Guilty;
        public readonly Claim[] Said;
        readonly SceneSetup scene;
        public int At { get; private set; }
        public int Left { get; private set; }
        public int State { get; private set; }
        public int Event { get; private set; }
        /// <summary>Set once it is over.</summary>
        public int Outcome { get; private set; }
        public int Choice { get; private set; } = -1;
        public string Reply { get; private set; } = "";
        public int Broken { get; private set; }

        public Claim Now => State == Talking ? Said[At] : null;

        public CaseTalk(SceneSetup scene, int who, int attempt)
        {
            this.scene = scene; Who = who; Card = Suspects.All[scene.People[who]]; Guilty = who == scene.Culprit;
            Left = Patience - CaseMemory.Heat(Card.Crew); if (Left < 1) Left = 1;
            Said = Write(scene, scene.People[who], Guilty, attempt);
            foreach (var c in Said) { c.Says = Card.Say(c.Says); c.Gives = Card.Say(c.Gives); }
        }

        /// <summary>Truth or Doubt.</summary>
        public void Answer(int pick)
        {
            Event = None;
            if (State != Talking || pick == Claim.Accuse) return;
            var c = Said[At];
            if (pick == c.Answer) { Hit(c); return; }
            // a lie you could prove, and you only doubt it: that is a dare, and it is free
            if (pick == Claim.Doubt && c.Answer == Claim.Accuse) { Event = Close; Reply = "\"You don't believe me? Then prove it.\""; return; }
            Miss(pick == Claim.Truth ? "{He} almost smiles. \"Good. Are we done here?\" That one got past you." : "\"I'm telling you the truth. Why are you riding me?\"");
        }

        /// <summary>Accuse, with this piece of the scene (an index into SceneSetup.Items) on the table.</summary>
        public void Show(int item)
        {
            Event = None;
            if (State != Talking || item < 0 || item >= scene.Items.Length) return;
            var c = Said[At]; int tag = scene.Items[item].Tag;
            if (c.Answer == Claim.Accuse && tag == c.Proof) { Broken++; Hit(c); return; }
            // it does put this one near the scene, but it does not answer what was just said
            if (c.Answer == Claim.Accuse && (tag == ClueTag.Lead || tag >= ClueTag.Place && tag <= ClueTag.Car)) { Event = Close; Reply = "\"That could be anybody.\" It fits, but it doesn't catch {him} on this. Another clue does."; Reply = Card.Say(Reply); return; }
            Miss(c.Answer == Claim.Truth ? "\"That's got nothing to do with me.\" {He} doesn't blink." : "\"So what? That don't prove a thing.\"");
        }

        void Hit(Claim c)
        {
            Event = Right; Reply = c.Gives; At++;
            if (At >= Said.Length) State = Verdict;
        }

        void Miss(string line)
        {
            Event = Wrong; Left--; Reply = Card.Say(line);
            if (Left > 0) return;
            Reply = "\"That's it. I want my lawyer.\" The interview is over.";
            End(Lawyer);
        }

        /// <summary>Everything is answered. Charge, or open the door.</summary>
        public void Decide(bool charge)
        {
            if (State != Verdict) return;
            if (charge && Guilty) { State = Ending; Reply = Suspects.Motives[scene.Motive % Suspects.Motives.Length]; return; }
            Reply = Card.Say(charge ? "The story held up, and you charged {him} anyway. {He} is out in an hour." : Guilty ? "You had {him}, and {he} walks out the door." : "You shake hands. {Name} is clear.");
            End(charge ? Walked : LetGo);
        }

        /// <summary>The right one, and the reason is on the table: Arrest, MakeGood or Inform.</summary>
        public void Finish(int choice)
        {
            if (State != Ending) return;
            Choice = choice;
            Reply = Card.Say(choice == Arrest ? "{Name} puts both hands on the table." : choice == MakeGood ? "\"I'll take it all back tonight. I'll say sorry to their face.\"" : "\"You didn't hear it from me. But you will hear it.\"");
            if (choice == Inform) CaseMemory.Informant = scene.People[Who];
            End(Closed);
        }

        void End(int outcome)
        {
            Outcome = outcome; State = Over;
            if (outcome == Closed) { CaseMemory.Cool(Card.Crew); CaseMemory.Close(scene.People[Who], scene.Kind); }
            else if (!Guilty && outcome != LetGo) CaseMemory.Raise(Card.Crew);
        }

        // ---------------------------------------------------------------- what is said

        static Claim[] Write(SceneSetup scene, int person, bool guilty, int attempt)
        {
            int v = scene.Mark * 7 + scene.Kind * 3 + person + attempt;   // the same scene asks the same things on every phone
            string place = Fact.Places[scene.Night[System.Array.IndexOf(scene.People, person), Fact.Place]]; bool odd = (v & 1) == 1;
            var first = odd
                ? True("The log has you at the " + place + ".", "\"Yeah. Me and thirty other people.\"", "\"Ask anybody there. They all know me.\"")
                : True("You know why you're here?", "\"" + Heard(scene.Kind) + " It's all over the street.\"", "\"Everybody on the block heard about it.\"");
            var with = guilty
                ? Hidden(odd ? "\"Nobody. Some people. I don't remember.\"" : "\"I was home. By myself. All night.\"", "{He} breathes out. \"Alright. I was out. With my crew. That's all you get.\"")
                : Hidden(odd ? "\"I was out. That's all you need to know.\"" : "\"That's personal.\"", odd ? "{He} laughs. \"Dance class. Okay? Don't tell nobody.\"" : "\"My grandmother's. Losing to her at cards. Happy?\"");
            var thing = Thing(scene.Kind, guilty); var mark = Body(scene.Mark, guilty);
            switch (((v / 2) % 4 + 4) % 4)
            {
                case 0: return new[] { first, with, thing, mark };
                case 1: return new[] { first, thing, with, mark };
                case 2: return new[] { mark, first, with, thing };
                default: return new[] { first, mark, thing, with };
            }
        }

        static string Heard(int kind)
        {
            switch (kind)
            {
                case IncidentKind.Fight: return "Somebody got jumped.";
                case IncidentKind.Robbery: return "Somebody got robbed.";
                case IncidentKind.Crash: return "Somebody got hit and the driver ran.";
                case IncidentKind.Tagging: return "Somebody painted over the mural.";
                case IncidentKind.Delivery: return "The store's delivery walked off.";
                default: return "Somebody's car got broken into.";
            }
        }

        static Claim Thing(int kind, bool lie)
        {
            switch (kind)
            {
                case IncidentKind.Fight:
                    return lie ? Proved(ClueTag.Proof, "Where's your phone?", "\"Broke it. Last week.\"", "You put the phone on the table. It lights up with {his} own face. {He} goes quiet.")
                        : True("Where's your phone?", "\"Front desk has it. Your officer took it off me.\"", "You check. It's there, and it was never lost.");
                case IncidentKind.Crash:
                    return lie ? Proved(ClueTag.Proof, "You drive last night?", "\"No. The car's been parked all week.\"", "You read three numbers off the plate. {He} knows the other three.")
                        : True("You drive last night?", "\"I did. It's out front. Not a scratch on it, go look.\"", "You look. Not a scratch.");
                case IncidentKind.Tagging:
                    return lie ? Proved(ClueTag.Proof, "You paint?", "\"Me? I can't draw a straight line.\"", "You lay the print off the stencil next to {his}. They match. There is still paint under the nail.")
                        : True("You paint?", "\"My kitchen, once. Print my hands, go ahead.\"", "You do. They don't match.");
                case IncidentKind.Delivery:
                    return lie ? Proved(ClueTag.Proof, "You sign for a delivery?", "\"I never signed nothing for nobody.\"", "You ask for a signature and put the slip next to it. Same hand. {He} puts the pen down.")
                        : True("You sign for a delivery?", "\"No. Give me a pen, I'll show you.\"", "It's nothing like the slip.");
                case IncidentKind.Robbery:
                    return lie ? Proved(ClueTag.Proof, "You ever see this wallet?", "\"Never touched it in my life.\"", "You lay the two prints side by side. They match. {He} pulls {his} hands off the table.")
                        : True("You ever see this wallet?", "\"No. Print my hands. I'll wait.\"", "You do. They don't match.");
                default:
                    return lie ? Proved(ClueTag.Proof, "You touch that car?", "\"Never laid a hand on it.\"", "You lay the two prints side by side. They match. {He} pulls {his} hands off the table.")
                        : True("You touch that car?", "\"No. Print my hands. I'll wait.\"", "You do. They don't match.");
            }
        }

        static Claim Body(int mark, bool lie)
        {
            switch (mark)
            {
                case 0:
                    return lie ? Proved(ClueTag.Mark, "How's that leg?", "\"My leg? Fine. I run five miles a day.\"", "\"Somebody saw that limp,\" you say. {He} stops rubbing {his} knee.")
                        : True("How's that leg?", "\"Good. Watch me walk.\" {He} does, straight as a line.", "No limp.");
                case 1:
                    return lie ? Proved(ClueTag.Mark, "You like music?", "\"Nah. Can't even whistle.\"", "You whistle the three notes back. {He} shuts {his} eyes.")
                        : True("You like music?", "\"Drums, at my church. Can't whistle, though.\"", "{He} tries. {He} really can't.");
                default:
                    return lie ? Proved(ClueTag.Mark, "You feeling alright?", "\"Never been sick a day in my life.\"", "\"They heard you coughing down the block,\" you say. {He} coughs.")
                        : True("You feeling alright?", "\"I'm fine. Just tired. It's late.\"", "Clear voice. No cough.");
            }
        }

        static Claim Hidden(string says, string gives) => new Claim { Answer = Claim.Doubt, Ask = "Who were you with last night?", Says = says, Gives = gives };
        static Claim Proved(int tag, string ask, string says, string gives) => new Claim { Answer = Claim.Accuse, Proof = tag, Ask = ask, Says = says, Gives = gives };
        static Claim True(string ask, string says, string gives) => new Claim { Answer = Claim.Truth, Ask = ask, Says = says, Gives = gives };
    }

    /// <summary>One case from the worked scene to its end: who is off the list, how often it went wrong, and when new evidence
    /// has to be found before the next try.</summary>
    public sealed class CaseBook
    {
        public const int Tries = 3;
        public readonly SceneSetup Scene;
        /// <summary>Off the list for certain: talked to and let go, or the informant's word. Crossed is the player's own pen.</summary>
        public readonly bool[] Cleared = new bool[3], Crossed = new bool[3];
        /// <summary>The informant's text, or empty.</summary>
        public readonly string Tip = "";
        public int Misses { get; private set; }
        public int Talks { get; private set; }
        public CaseTalk Talk { get; private set; }
        public bool Cold => Misses >= Tries;

        public CaseBook(SceneSetup scene)
        {
            Scene = scene;
            int from = CaseMemory.Informant; if (from < 0) return;
            CaseMemory.Informant = -1;
            for (int i = 1; i < 3; i++)
            {
                int w = (scene.Culprit + i) % 3; if (scene.People[w] == from) continue;
                Cleared[w] = true; Tip = "Text from " + Suspects.All[from].First + ": \"It wasn't " + Suspects.All[scene.People[w]].First + ". Now we're even.\""; return;
            }
        }

        public bool Open(int who) => who >= 0 && who < 3 && !Cleared[who] && !Cold;

        public CaseTalk Bring(int who) => Open(who) ? Talk = new CaseTalk(Scene, who, Talks++) : null;

        /// <summary>The talk is over. True when the case needs new evidence before the next one (a lead is then out there,
        /// unless it has gone cold). Letting an innocent one go costs nothing: off the list.</summary>
        public bool Settle()
        {
            var t = Talk; Talk = null;
            if (t == null || t.State != CaseTalk.Over || t.Outcome == CaseTalk.Closed) return false;
            if (!t.Guilty) Cleared[t.Who] = true;
            if (t.Outcome == CaseTalk.LetGo && !t.Guilty) return false;
            Misses++;
            return true;
        }
    }
}
