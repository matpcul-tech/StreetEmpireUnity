// The chop shop (docs/ROLES.md, step 2). A crew player sells a jacked car at the garage; the mechanic strips it part
// by part. Each part pays, and every hot car raises the garage's heat until the police take an interest.
namespace StreetEmpire.Sim.Jobs
{
    public static class ChopRule
    {
        /// <summary>Every other drop, from the second, the mechanic boosts the car himself: a buyer orders a model, he
        /// steals one parked in town and drives it into the bay.</summary>
        public static bool IsBoostOrder(int drops) => drops % 4 != 3;
        /// <summary>Stopped this close to the bay with a car: it goes in to be stripped.</summary>
        public const float BayMeters = 5f;
        /// <summary>Within this of the hot car, Use strips (it never gets you in the car).</summary>
        public const float ClaimMeters = 4f;
        /// <summary>Seconds a jacked car has to sit still in the bay before the chop shop takes it.</summary>
        public const float SellSeconds = 2f;
        /// <summary>Hot cars before word gets out and the police come looking.</summary>
        public const int CarsPerRaid = 4;
        /// <summary>Seconds between hot cars an NPC crew drops off when no player brings one.</summary>
        public const float CrewDropEvery = 90f;
    }

    public sealed class ChopWork
    {
        public static readonly string[] Parts = { "left door", "right door", "hood", "wheels" };
        public const float HoldPart = 3.2f;

        public readonly bool[] Done = new bool[Parts.Length];
        public float Hold;
        int on = -1;

        public int Finished { get; private set; } = -1;

        public int Left
        {
            get { int n = 0; for (int i = 0; i < Done.Length; i++) if (!Done[i]) n++; return n; }
        }

        public bool Complete => Left == 0;

        /// <summary>Where he stands for a part, in the car's own frame (x right, z forward), from its length and width.</summary>
        public static void Spot(int part, float length, float width, out float x, out float z)
        {
            float side = width * 0.5f + 0.7f;
            switch (part)
            {
                case 0: x = -side; z = length * 0.08f; return;
                case 1: x = side; z = length * 0.08f; return;
                case 2: x = 0f; z = length * 0.5f + 0.8f; return;
                default: x = -side; z = -length * 0.3f; return;
            }
        }

        public PayLine Tick(float dt, int near, bool holding)
        {
            Finished = -1;
            if (near < 0 || near >= Done.Length || Done[near] || !holding) { Hold = 0f; on = -1; return default; }
            if (near != on) { on = near; Hold = 0f; }
            Hold += dt;
            if (Hold < HoldPart) return default;
            Hold = 0f;
            on = -1;
            Done[near] = true;
            Finished = near;
            return JobPay.For(JobVerb.Chop, 1);
        }
    }
}
