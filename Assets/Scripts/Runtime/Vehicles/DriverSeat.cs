// Where a driver sits in a vehicle that already drives the streets. The root is in the vehicle's own
// space. VehicleUser plays Driving_Loop for a seated driver (the Riding state). These offsets put that
// same pose in the left seat. They were read from the vehicle meshes: the front axle, the glass band,
// and the left side of the center line. Positive Z is the nose.
using UnityEngine;

namespace StreetEmpire.Vehicles
{
    public static class DriverSeat
    {
        public static bool TryGet(string kind, out Vector3 root)
        {
            switch (kind)
            {
                // Taxi nose is about 2.4 m forward, front axle at 1.59 m. The seat is left of center.
                case "taxi":
                    root = new Vector3(-0.38f, 0f, 0.45f);
                    return true;
                // City bus nose is about 6.2 m forward, front axle at 3.81 m, glass from 1.33 m up.
                case "city-bus":
                    root = new Vector3(-0.62f, 0.85f, 4.70f);
                    return true;
                // School bus nose is about 6.0 m forward, front axle at 4.85 m.
                case "school-bus":
                    root = new Vector3(-0.52f, 0.90f, 4.20f);
                    return true;
                // open to the sky: OpenSeat sits him in it every frame, this is only where he starts
                case OpenSeat.Kind:
                    root = new Vector3(OpenSeat.Hips.x, 0f, OpenSeat.Hips.z);
                    return true;
                default:
                    root = default;
                    return false;
            }
        }
    }
}
