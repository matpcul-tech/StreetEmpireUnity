// Stepping away from a job scene with the stick. He runs up to a patient with the stick pushed, so the push he arrives
// with is not an answer: the stick has to come back to the middle first (phone, Dec 27: "it kept half starting and
// pulling right back out").
namespace StreetEmpire.Sim.Jobs
{
    public sealed class StepAway
    {
        public const float Seconds = 0.6f, Push = 0.6f, Rest = 0.2f;
        bool rested; float t;

        public void Reset() { rested = false; t = 0f; }

        /// <summary>True when he has let the stick go since the scene opened and then pushed it long enough.</summary>
        public bool Tick(float dt, float stick, bool can)
        {
            if (stick < Rest) rested = true;
            t = can && rested && stick > Push ? t + dt : 0f;
            return t >= Seconds;
        }
    }
}
