// Where a rider's body meets each motorcycle, in the bike's own space (x right, y up, z forward, origin on the ground
// under the middle of the bike): the seat his hips sit on, the grips his hands close on, the pegs his feet stand on.
// Read from the meshes of the three bikes (bars from the tips of the steering part, seat and pegs from the body).
// VehicleUser poses the rider to these every frame. The test BikeTests reads the same numbers to check that his
// hands are on the grips and his feet on the pegs.
using UnityEngine;

namespace StreetEmpire.Player
{
    public readonly struct BikeRiderFit
    {
        /// <summary>The hip joint, on the seat.</summary>
        public readonly Vector3 hips;
        /// <summary>The middle of the right grip and peg (the left is the same with x negated), the lean over the tank to start
        /// from and the most he may lean forward, in degrees.</summary>
        public readonly Vector3 grip, peg; public readonly float baseTuck, maxTuck;

        BikeRiderFit(Vector3 hips, Vector3 grip, Vector3 peg, float baseTuck, float maxTuck) { this.hips = hips; this.grip = grip; this.peg = peg; this.baseTuck = baseTuck; this.maxTuck = maxTuck; }

        /// <summary>The wrist is this far behind the middle of the grip (toward him) and the ankle this far above and behind the
        /// middle of the peg, where the hand and the foot bones sit when the fingers close and the ball of the foot stands.</summary>
        public const float WristBack = 0.07f, AnkleUp = 0.09f, AnkleBack = 0.08f;

        public static BikeRiderFit For(string kind)
        {
            switch (kind)
            {
                // upright, low seat, bars up and back, pegs well forward
                default:
                case "cruiser": return new BikeRiderFit(new Vector3(0f, 0.88f, -0.30f), new Vector3(0.44f, 1.12f, 0.30f), new Vector3(0.24f, 0.30f, 0.10f), 12f, 34f);
                // standing height seat, high wide bars, pegs under him
                case "dirt-bike": return new BikeRiderFit(new Vector3(0f, 1.02f, -0.28f), new Vector3(0.42f, 1.21f, 0.25f), new Vector3(0.17f, 0.42f, -0.06f), 20f, 40f);
                // tucked over the tank, clip-ons low, rear sets high and back
                case "sport-bike": return new BikeRiderFit(new Vector3(0f, 0.95f, -0.34f), new Vector3(0.33f, 0.92f, 0.37f), new Vector3(0.25f, 0.46f, -0.40f), 28f, 45f);
            }
        }
    }
}
