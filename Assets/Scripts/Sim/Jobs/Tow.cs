// Tow calls for the mechanic: a car broken down out in town. Bring the tow truck (parked near you), stop it by the car,
// get out and hold Use to hook it up, get back in the truck, and stop in the garage bay to drop it; the tow pays by the
// distance, then it is a repair like any other. Every other job after the first repair is a tow call.
namespace StreetEmpire.Sim.Jobs
{
    public static class TowState
    {
        public const int Called = 0;
        public const int Hooked = 1;
        public const int Dropped = 2;
    }

    public sealed class TowJob
    {
        public const float HookSeconds = 2.6f;
        public const float HookMeters = 3.5f;
        public const float DropMeters = 12f;
        /// <summary>The truck has to be stopped this close to the car to hook it up (m), and be under this speed in the bay to
        /// drop it (m/s).</summary>
        public const float TruckMeters = 18f, DropSpeed = 3f;
        /// <summary>The gap between the truck's back (the tip of its boom) and the towed car's nose, room enough to turn in, and how high
        /// the wheel arm has the nose (m).</summary>
        public const float Gap = 0.35f, Lift = 0.42f;
        /// <summary>The most a towed car stands at an angle to the truck, in radians: past it the nose would meet the bed.</summary>
        public const float MostTurn = 0.66f;

        /// <summary>The way a towed car faces: its back wheels only roll, so it points from where they were to where its front axle is
        /// held now, and never past MostTurn from the truck. Radians, 0 along +z.</summary>
        public static float TrailYaw(float axleX, float axleZ, float rearX, float rearZ, float truckYaw)
        {
            float x = axleX - rearX, z = axleZ - rearZ; if (x * x + z * z < 1e-6f) return truckYaw;
            double off = System.Math.IEEERemainder(System.Math.Atan2(x, z) - truckYaw, System.Math.PI * 2.0);
            return truckYaw + (float)System.Math.Max(-MostTurn, System.Math.Min(MostTurn, off));
        }

        /// <summary>Is the next job a tow call, after this many repairs this shift? Never the first one.</summary>
        public static bool IsTowCall(int repairs) => repairs % 2 == 1;

        public int State;
        public float Hold;
        public int Event { get; private set; }

        /// <summary>On foot beside the car: hold to hook it up. Letting go keeps the work done so far (it used to start over).</summary>
        public void Hook(float dt, bool beside, bool holding)
        {
            Event = -1;
            if (State != TowState.Called) return;
            if (!beside || !holding) return;
            Hold += dt;
            if (Hold < HookSeconds) return;
            State = TowState.Hooked;
            Event = TowState.Hooked;
        }

        /// <summary>At the garage with it in tow: dropped, paid by how far it came.</summary>
        public PayLine Drop(float meters)
        {
            if (State != TowState.Hooked) return default;
            State = TowState.Dropped;
            return JobPay.Tow((int)(meters / 10f));
        }
    }
}
