// One thing that happened in the city, and the calls it puts out to every role it touches (docs/ROLES.md).
// A fight, a robbery, a car taken or a crash is reported once. Each role it calls sees it until that role closes it.
// The detective and SWAT work its scene: tape, a victim, witnesses and evidence that come from what happened.
using System.Collections.Generic;

namespace StreetEmpire.Sim.Jobs
{
    public static class IncidentKind
    {
        public const int None = 0;
        public const int Fight = 1;
        public const int Robbery = 2;
        public const int StolenCar = 3;
        public const int Crash = 4;
        /// <summary>The detective's own, called in by the block: a mural painted over, a delivery that never made it inside.</summary>
        public const int Tagging = 5, Delivery = 6, Last = Delivery;

        public static string Name(int kind)
        {
            switch (kind)
            {
                case Fight: return "assault";
                case Robbery: return "robbery";
                case StolenCar: return "car break-in";
                case Crash: return "hit and run";
                case Tagging: return "ruined mural";
                case Delivery: return "missing delivery";
                default: return "call";
            }
        }

        /// <summary>The roles one incident calls, as bits of 1 &lt;&lt; ShiftIds. Hurt adds EMS.</summary>
        public static int Calls(int kind, bool hurt)
        {
            int bits = 0;
            if (kind >= Fight && kind <= Last) bits |= Bit(ShiftIds.Investigator) | Bit(ShiftIds.Swat);
            if (kind == Crash) bits |= Bit(ShiftIds.Mechanic);
            if (hurt) bits |= Bit(ShiftIds.Ems);
            return bits;
        }

        public static int Bit(int role) => role >= 0 && role < 31 ? 1 << role : 0;
    }

    public sealed class Incident
    {
        public int Id;
        public int Kind;
        public int Seed;
        public float X, Z;
        public float At;
        public bool Hurt;
        /// <summary>Roles still called, as bits of 1 &lt;&lt; ShiftIds.</summary>
        public int Open;

        /// <summary>A patrol officer got there first and taped it off.</summary>
        public bool Secured;
        /// <summary>A detective worked the scene: the crew is named and SWAT has a warrant.</summary>
        public bool Worked;

        public bool OpenFor(int role) => (Open & IncidentKind.Bit(role)) != 0;
    }

    public sealed class IncidentBoard
    {
        public const int Capacity = 8;
        /// <summary>Seconds an incident stays on the board.</summary>
        public const float Life = 300f;
        /// <summary>The same kind this close and this recent is the same incident (a fight is many punches).</summary>
        public const float MergeMeters = 14f;
        public const float MergeSeconds = 25f;

        readonly List<Incident> list = new List<Incident>();
        int next = 1;

        public IReadOnlyList<Incident> All => list;

        public void Clear() => list.Clear();

        public Incident Report(int kind, float x, float z, float now, bool hurt, int seed)
        {
            if (kind == IncidentKind.None) return null;
            Expire(now);
            for (int i = 0; i < list.Count; i++)
            {
                var old = list[i];
                if (old.Kind != kind || now - old.At > MergeSeconds) continue;
                float dx = old.X - x, dz = old.Z - z;
                if (dx * dx + dz * dz > MergeMeters * MergeMeters) continue;
                if (hurt && !old.Hurt) { old.Hurt = true; old.Open |= IncidentKind.Bit(ShiftIds.Ems); }
                return old;
            }
            if (list.Count >= Capacity) list.RemoveAt(0);
            var inc = new Incident { Id = next++, Kind = kind, Seed = seed, X = x, Z = z, At = now, Hurt = hurt, Open = IncidentKind.Calls(kind, hurt) };
            list.Add(inc);
            return inc;
        }

        /// <summary>The nearest incident still calling this role, within range.</summary>
        public Incident Nearest(int role, float x, float z, float now, float range)
        {
            Expire(now);
            Incident best = null;
            float bd = range * range;
            for (int i = 0; i < list.Count; i++)
            {
                var inc = list[i];
                if (!inc.OpenFor(role)) continue;
                // SWAT does not work scenes: a call is theirs once a detective has named the crew
                if (role == ShiftIds.Swat && !inc.Worked) continue;
                float dx = inc.X - x, dz = inc.Z - z, d = dx * dx + dz * dz;
                if (d <= bd) { bd = d; best = inc; }
            }
            return best;
        }

        /// <summary>This role has done its part. The detective works the scene; SWAT serves the warrant after.</summary>
        public void Close(Incident inc, int role)
        {
            if (inc == null) return;
            int bit = IncidentKind.Bit(role);
            inc.Open &= ~bit;
            if (inc.Open == 0) list.Remove(inc);
        }

        /// <summary>The incident of this kind at this spot (within the merge distance), or null. Rooms close and secure
        /// incidents by kind and place, since each phone numbers its own.</summary>
        public Incident Find(int kind, float x, float z)
        {
            Incident best = null;
            float bd = MergeMeters * MergeMeters;
            for (int i = 0; i < list.Count; i++)
            {
                var inc = list[i];
                if (inc.Kind != kind) continue;
                float dx = inc.X - x, dz = inc.Z - z, d = dx * dx + dz * dz;
                if (d <= bd) { bd = d; best = inc; }
            }
            return best;
        }

        /// <summary>The room's copy replaces this one.</summary>
        public void Replace(IReadOnlyList<Incident> room)
        {
            list.Clear();
            for (int i = 0; i < room.Count && list.Count < Capacity; i++) list.Add(room[i]);
        }

        public void Expire(float now)
        {
            for (int i = list.Count - 1; i >= 0; i--)
                if (now - list[i].At > Life) list.RemoveAt(i);
        }
    }

    public static class SceneItemType
    {
        public const int Evidence = 1;
        public const int Witness = 2;
    }

    public struct SceneItem
    {
        public int Type;
        public string Name;
        /// <summary>Where it sits, from the middle of the scene, in meters.</summary>
        public float Dx, Dz;
        /// <summary>What it says: the find, or a witness's words. The notebook keeps it.</summary>
        public string Line;
        /// <summary>What it is worth to the case (ClueTag).</summary>
        public int Tag;
    }

    /// <summary>What a scene holds. The same incident always stages the same scene.</summary>
    public sealed class SceneSetup
    {
        /// <summary>The rival crews witnesses can name. Not orange: that is the player's own color (or nobody's, once a
        /// player picks red, blue or gold), and every phone in a room must name the same crew.</summary>
        public static readonly string[] Crews = { "Red", "Blue", "Gold" };
        public const float TapeRadius = 4.6f;

        public int Kind;
        public bool VictimDown;
        public string VictimLine;
        /// <summary>The crew that did it. Nobody at the scene says so: the clues have to be put together.</summary>
        public string Crew;
        /// <summary>The three people it could be (indexes into Suspects.All), which of the three did it, and the patrol log of
        /// their night: where each was, in what shoes, in what car (Fact values).</summary>
        public int[] People; public int Culprit; public int[,] Night;
        /// <summary>What a witness noticed about the one who ran, and why it was done.</summary>
        public int Mark, Motive;

        /// <summary>Does this clue fit this one of the three? A clue that says nothing about the three fits them all.</summary>
        public bool Fits(int item, int who)
        {
            int fact = Items[item].Tag - 1;
            return fact < 0 || fact > 2 || Night[who, fact] == Night[Culprit, fact];
        }
        public SceneItem[] Items;

        /// <summary>The turf crew id for a crew color the witnesses name (crews.json).</summary>
        public static string TurfId(string color)
        {
            switch (color)
            {
                case "Red": return "reds";
                case "Blue": return "blues";
                case "Gold": return "golds";
                case "Orange": return "player";
                default: return "";
            }
        }

        /// <summary>Does this one see the badge and run? Some who did it, and some who only have another reason to.</summary>
        public bool Bolts(int who) => (Mark + Motive + who) % 3 == 0;

        /// <summary>What dispatch says: who is asking, and what happened.</summary>
        public static string[] Call(int kind)
        {
            switch (kind)
            {
                case IncidentKind.Fight: return new[] { "A man on the sidewalk", "\"Somebody jumped me and took off. I never saw it coming.\"" };
                case IncidentKind.Robbery: return new[] { "A woman walking home", "\"They got my wallet. My rent was in there.\"" };
                case IncidentKind.Crash: return new[] { "A driver with a bent door", "\"They hit me and kept going. Didn't even tap the brakes.\"" };
                case IncidentKind.Tagging: return new[] { "The whole block", "\"Somebody painted over our mural last night.\"" };
                case IncidentKind.Delivery: return new[] { "The corner store", "\"My delivery was signed for. Not by me.\"" };
                default: return new[] { "A car owner", "\"I was gone two minutes. Two.\"" };
            }
        }

        public int Count(int type)
        {
            int n = 0;
            for (int i = 0; i < Items.Length; i++) if (Items[i].Type == type) n++;
            return n;
        }

        public static SceneSetup For(int kind, int seed)
        {
            uint s = (uint)seed * 2654435761u + 0x9E3779B9u;
            uint Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
            float Unit() => (Next() & 0xFFFF) / 65535f;

            var setup = new SceneSetup { Kind = kind };
            setup.VictimDown = kind == IncidentKind.Fight || kind == IncidentKind.Robbery;
            setup.VictimLine = Victim(kind);
            // what happened comes first: three people, one of them did it, and every pair of them has one thing in common. The
            // two things he shares are the two the scene tells, so each clears one of the others and neither names him alone.
            var people = new[] { 0, 1, 2, 3, 4, 5 };
            for (int i = 0; i < 3; i++) { int j = i + (int)(Next() % (uint)(6 - i)); int keep = people[i]; people[i] = people[j]; people[j] = keep; }
            setup.People = new[] { people[0], people[1], people[2] };
            int him = setup.Culprit = (int)(Next() % 3u), one = (him + 1) % 3, two = (him + 2) % 3;
            int silent = (int)(Next() % 3u), shareOne = (silent + 1) % 3, shareTwo = (silent + 2) % 3;
            setup.Night = new int[3, 3];
            for (int f = 0; f < 3; f++)
            {
                int most = (int)(Next() % 3u), odd = (most + 1 + (int)(Next() % 2u)) % 3, alone = f == silent ? him : f == shareOne ? two : one;
                for (int w = 0; w < 3; w++) setup.Night[w, f] = w == alone ? odd : most;
            }
            setup.Crew = Crews[Suspects.All[setup.People[him]].Crew];
            setup.Mark = (int)(Next() % 3u); setup.Motive = (int)(Next() % (uint)Suspects.Motives.Length); if (kind == IncidentKind.Tagging && setup.Motive == 0) setup.Motive = 2;   // nobody paints over a wall for a clinic bill

            var items = new List<SceneItem>();
            string[] marks = Evidence(kind);
            float turn = Unit() * 6.2832f;
            for (int i = 0; i < 3; i++)
            {
                float a = turn + i * 2.0944f + (Unit() - 0.5f) * 0.6f;
                float r = 1.8f + Unit() * 1.6f;
                int tag = i == 0 && silent != Fact.Place ? ClueTag.Place : i == 1 ? ClueTag.Proof : i == 2 && silent != Fact.Shoes ? ClueTag.Shoes : ClueTag.Nothing;
                string line = i == 0 ? (tag == ClueTag.Place ? Fact.Traces[setup.Night[him, Fact.Place]] + " on the " + marks[0] + "." : "The " + marks[0] + " is the victim's own. Nothing on it.")
                    : i == 1 ? Proof(kind)
                    : tag == ClueTag.Shoes ? "One fresh shoe print: " + Fact.Prints[setup.Night[him, Fact.Shoes]] + "." : "Shoe prints on shoe prints. Half the block walked through here.";
                items.Add(new SceneItem { Type = SceneItemType.Evidence, Name = marks[i], Dx = r * Cos(a), Dz = r * Sin(a), Tag = tag, Line = line });
            }
            int witnesses = 2 + (int)(Next() % 2u);
            float wturn = Unit() * 6.2832f;
            for (int i = 0; i < witnesses; i++)
            {
                float a = wturn + i * (6.2832f / witnesses);
                float r = TapeRadius + 1.4f;
                int tag = i == 0 ? ClueTag.Mark : i == 1 && silent != Fact.Car ? ClueTag.Car : ClueTag.Nothing;
                string line = i == 0 ? Saw(setup.Mark) : i == 1 ? (tag == ClueTag.Car ? "A " + Fact.Cars[setup.Night[him, Fact.Car]] + " pulled off right after. I didn't see who drove." : "I heard a car pull off. I never saw it.")
                    : "I only came out for the sirens. Sorry, detective.";
                items.Add(new SceneItem { Type = SceneItemType.Witness, Name = "witness", Dx = r * Cos(a), Dz = r * Sin(a), Tag = tag, Line = "Witness: \"" + line + "\"" });
            }
            setup.Items = items.ToArray();
            return setup;
        }

        /// <summary>New evidence, after a try at the case went wrong: a few steps outside the tape, and it says who was there
        /// plainly enough. Returns its place in Items.</summary>
        public int AddLead(int n)
        {
            var who = Suspects.All[People[Culprit]]; float a = Mark * 2f + n * 2.4f, r = TapeRadius + 4.5f;
            var list = new List<SceneItem>(Items);
            list.Add(new SceneItem { Type = SceneItemType.Evidence, Tag = ClueTag.Lead, Dx = r * Cos(a), Dz = r * Sin(a), Name = n % 2 == 0 ? "store camera tape" : "dropped key",
                Line = n % 2 == 0 ? "The store camera, 9:38. Somebody in " + Crews[who.Crew] + ", running to a " + Fact.Cars[Night[Culprit, Fact.Car]] + "." : "A locker key from the " + Fact.Places[Night[Culprit, Fact.Place]] + ". The tag says " + who.First + "." });
            Items = list.ToArray();
            return Items.Length - 1;
        }

        static string Victim(int kind)
        {
            switch (kind)
            {
                case IncidentKind.Fight: return "Victim: \"He jumped me out of nowhere.\"";
                case IncidentKind.Robbery: return "Victim: \"They took everything I had.\"";
                case IncidentKind.StolenCar: return "Owner: \"I was gone two minutes.\"";
                case IncidentKind.Crash: return "Driver: \"They hit me and kept going.\"";
                case IncidentKind.Tagging: return "Neighbor: \"My kids helped paint that wall.\"";
                case IncidentKind.Delivery: return "Store owner: \"Forty boxes. Gone in ten minutes.\"";
                default: return "";
            }
        }

        static string[] Evidence(int kind)
        {
            switch (kind)
            {
                case IncidentKind.Fight: return new[] { "torn sleeve", "dropped phone", "shoe print" };
                case IncidentKind.Robbery: return new[] { "dropped cap", "empty wallet", "shoe print" };
                case IncidentKind.Crash: return new[] { "bumper piece", "broken headlight", "shoe print" };
                case IncidentKind.Tagging: return new[] { "spray can", "torn stencil", "shoe print" };
                case IncidentKind.Delivery: return new[] { "empty box", "delivery slip", "shoe print" };
                default: return new[] { "dropped glove", "pried lock", "shoe print" };
            }
        }

        static string Proof(int kind)
        {
            switch (kind)
            {
                case IncidentKind.Fight: return "Not the victim's phone. It called out at 9:40, from right here.";
                case IncidentKind.Robbery: return "One clean thumbprint on the empty wallet. Not the victim's.";
                case IncidentKind.Crash: return "A corner of a license plate by the broken headlight. Three numbers.";
                case IncidentKind.Tagging: return "One clean thumbprint on the torn stencil, in wet paint.";
                case IncidentKind.Delivery: return "The delivery slip is signed. The name is fake. The handwriting isn't.";
                default: return "One clean thumbprint on the pried lock. Not the owner's.";
            }
        }

        static string Saw(int mark)
        {
            switch (mark)
            {
                case 0: return "Whoever it was ran with a limp. Left leg.";
                case 1: return "Somebody was whistling. Same three notes, over and over.";
                default: return "I heard coughing all the way down the block.";
            }
        }

        static float Cos(float a) => (float)System.Math.Cos(a);
        static float Sin(float a) => (float)System.Math.Sin(a);
    }

    /// <summary>Working one scene: bag each piece of evidence, hear each witness. Each one pays a clue.</summary>
    public sealed class SceneWork
    {
        public const float HoldEvidence = 1.2f;
        public const float HoldWitness = 0.6f;

        public readonly SceneSetup Setup;
        public bool[] Done { get; private set; }
        public float Hold;
        int on = -1;

        public SceneWork(SceneSetup setup)
        {
            Setup = setup;
            Done = new bool[setup.Items.Length];
        }

        public int Left
        {
            get { int n = 0; for (int i = 0; i < Done.Length; i++) if (!Done[i]) n++; return n; }
        }

        public bool Complete => Left == 0;

        /// <summary>The scene got a new piece of evidence (SceneSetup.AddLead).</summary>
        public void Grow() { var d = Done; System.Array.Resize(ref d, Setup.Items.Length); Done = d; }

        /// <summary>The item finished on the last tick that paid, or -1.</summary>
        public int Finished { get; private set; } = -1;

        public PayLine Tick(float dt, int near, bool holding)
        {
            Finished = -1;
            if (near < 0 || near >= Done.Length || Done[near] || !holding) { Hold = 0f; on = -1; return default; }
            if (near != on) { on = near; Hold = 0f; }
            Hold += dt;
            float need = Setup.Items[near].Type == SceneItemType.Witness ? HoldWitness : HoldEvidence;
            if (Hold < need) return default;
            Hold = 0f;
            on = -1;
            Done[near] = true;
            Finished = near;
            return JobPay.For(JobVerb.Clue, 1);
        }
    }
}
