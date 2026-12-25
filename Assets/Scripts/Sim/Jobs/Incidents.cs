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

        public static string Name(int kind)
        {
            switch (kind)
            {
                case Fight: return "assault";
                case Robbery: return "robbery";
                case StolenCar: return "car break-in";
                case Crash: return "hit and run";
                default: return "call";
            }
        }

        /// <summary>The roles one incident calls, as bits of 1 &lt;&lt; ShiftIds. Hurt adds EMS.</summary>
        public static int Calls(int kind, bool hurt)
        {
            int bits = 0;
            if (kind == Fight || kind == Robbery || kind == StolenCar || kind == Crash) bits |= Bit(ShiftIds.Investigator) | Bit(ShiftIds.Swat);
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
        /// <summary>What a witness says.</summary>
        public string Line;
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
        /// <summary>The crew most witnesses saw.</summary>
        public string Crew;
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
            int truth = (int)(Next() % (uint)Crews.Length);
            setup.Crew = Crews[truth];

            var items = new List<SceneItem>();
            string[] marks = Evidence(kind);
            float turn = Unit() * 6.2832f;
            for (int i = 0; i < marks.Length; i++)
            {
                float a = turn + i * 2.0944f + (Unit() - 0.5f) * 0.6f;
                float r = 1.8f + Unit() * 1.6f;
                items.Add(new SceneItem { Type = SceneItemType.Evidence, Name = marks[i], Dx = r * Cos(a), Dz = r * Sin(a) });
            }
            int witnesses = 2 + (int)(Next() % 2u);
            float wturn = Unit() * 6.2832f;
            for (int i = 0; i < witnesses; i++)
            {
                // the first two saw it right; a third is less sure and names another crew
                string crew = i < 2 ? Crews[truth] : Crews[(truth + 1 + (int)(Next() % (uint)(Crews.Length - 1))) % Crews.Length];
                float a = wturn + i * (6.2832f / witnesses);
                float r = TapeRadius + 1.4f;
                items.Add(new SceneItem { Type = SceneItemType.Witness, Name = "witness", Dx = r * Cos(a), Dz = r * Sin(a), Line = Line(kind, i, crew) });
            }
            // one piece of evidence points at the crew too (a tag, a color), so the call does not rest on witnesses alone
            if (marks.Length > 0)
            {
                var tag = items[0];
                tag.Line = "Near the " + marks[0] + ": a " + Crews[truth] + " crew tag sprayed on the wall.";
                items[0] = tag;
            }
            setup.Items = items.ToArray();
            return setup;
        }

        static string Victim(int kind)
        {
            switch (kind)
            {
                case IncidentKind.Fight: return "Victim: \"He jumped me out of nowhere.\"";
                case IncidentKind.Robbery: return "Victim: \"They took everything I had.\"";
                case IncidentKind.StolenCar: return "Owner: \"I was gone two minutes.\"";
                case IncidentKind.Crash: return "Driver: \"They hit me and kept going.\"";
                default: return "";
            }
        }

        static string[] Evidence(int kind)
        {
            switch (kind)
            {
                case IncidentKind.Fight: return new[] { "dropped phone", "broken bottle", "torn sleeve" };
                case IncidentKind.Robbery: return new[] { "empty wallet", "dropped cap", "shoe print" };
                case IncidentKind.StolenCar: return new[] { "broken glass", "dropped glove", "pried lock" };
                case IncidentKind.Crash: return new[] { "skid marks", "broken headlight", "bumper piece" };
                default: return new[] { "dropped cap" };
            }
        }

        static string Line(int kind, int i, string crew)
        {
            if (i >= 2) return "Witness: \"Maybe " + crew + "? I only saw the back of him.\"";
            if (kind == IncidentKind.Crash)
                return i == 0 ? "Witness: \"The other car had " + crew + " colors hanging off the mirror.\"" : "Witness: \"Driver in " + crew + " never even slowed down.\"";
            if (kind == IncidentKind.StolenCar)
                return i == 0 ? "Witness: \"Kid in " + crew + " was trying doors all night.\"" : "Witness: \"I heard glass, then saw " + crew + " running.\"";
            return i == 0 ? "Witness: \"" + crew + " colors. He ran for the alley.\"" : "Witness: \"Guy in " + crew + " was yelling at him, then took off.\"";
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
        public readonly bool[] Done;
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

    /// <summary>A worked scene ends with the detective naming the crew: the crews cycle on the prompt, tap the one the
    /// evidence and most witnesses point to. Right: the case is closed (a bonus) and the warrant goes out. Wrong: the
    /// case goes cold, no warrant.</summary>
    public sealed class Accusation
    {
        public const float CycleSeconds = 1.3f;
        public const int Right = 1, Wrong = 2;

        public readonly int Truth;
        public float Clock;
        public bool Done;
        public bool Good;
        public int Event { get; private set; }

        public Accusation(string crew)
        {
            Truth = System.Array.IndexOf(SceneSetup.Crews, crew);
            if (Truth < 0) Truth = 0;
        }

        public int Showing => (int)(Clock / CycleSeconds) % SceneSetup.Crews.Length;
        public string ShowingName => SceneSetup.Crews[Showing];

        public void Tick(float dt, bool tapped)
        {
            Event = -1;
            if (Done) return;
            Clock += dt;
            if (!tapped) return;
            Done = true;
            Good = Showing == Truth;
            Event = Good ? Right : Wrong;
        }
    }
}
