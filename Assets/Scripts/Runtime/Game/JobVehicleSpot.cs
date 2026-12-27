// Clearance for a job car: the chassis box plus a driver-door pocket must sit in the open, not wedged
// against a wall, a curb prop, or another vehicle. Job spawners ask here before they leave a target
// where the playtester cannot reach the door.
using StreetEmpire.City;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class JobVehicleSpot
    {
        public const float ChassisPad = 0.28f;
        public const float DoorOut = 0.85f;
        public const float DoorRadius = 0.48f;
        static readonly Collider[] hits = new Collider[32];

        /// <summary>True when the chassis and the driver door are free of buildings, props and other cars.</summary>
        public static bool Clear(Vector3 at, Quaternion rot, Vector3 boxCenter, Vector3 boxSize, Transform ignore = null)
        {
            var half = boxSize * 0.5f + Vector3.one * ChassisPad;
            var center = at + rot * boxCenter;
            int n = Physics.OverlapBoxNonAlloc(center, half, hits, rot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Blocks(hits[i], ignore)) return false;
            var door = at + rot * new Vector3(-(boxSize.x * 0.5f + DoorOut), 0.7f, boxCenter.z);
            n = Physics.OverlapSphereNonAlloc(door, DoorRadius, hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Blocks(hits[i], ignore)) return false;
            return true;
        }

        public static bool Clear(CarController car)
        {
            if (car == null) return false;
            var box = car.GetComponent<BoxCollider>();
            if (box == null) return true;
            return Clear(car.transform.position, car.transform.rotation, box.center, box.size, car.transform);
        }

        public static bool Clear(PropMarker mark)
        {
            if (mark == null) return false;
            var box = mark.GetComponent<BoxCollider>();
            if (box == null) return false;
            return Clear(mark.transform.position, mark.transform.rotation, box.center, box.size, mark.transform);
        }

        /// <summary>Slide along the street and then try the open curb lane until the chassis and door fit.</summary>
        public static bool TryOpen(Vector3 near, float yaw, Vector3 boxCenter, Vector3 boxSize, Transform ignore, out Vector3 at, out float outYaw)
        {
            at = near; outYaw = yaw;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            if (Clear(near, rot, boxCenter, boxSize, ignore)) return true;
            var fwd = rot * Vector3.forward;
            var right = rot * Vector3.right;
            for (int i = 1; i <= 10; i++)
            {
                float step = 4.5f * i;
                for (int s = 0; s < 4; s++)
                {
                    var q = near + (s == 0 ? fwd : s == 1 ? -fwd : s == 2 ? right : -right) * step;
                    q.y = RoadGround.Height(q, ignore);
                    if (!Clear(q, rot, boxCenter, boxSize, ignore)) continue;
                    at = q; outYaw = yaw; return true;
                }
            }
            return false;
        }

        /// <summary>Put a job car on a verified open pose. Leaves it where it is when that pose is already clear.</summary>
        public static void EnsureClear(CarController car)
        {
            if (car == null) return;
            car.SeatOnRoad();
            if (Clear(car)) return;
            var box = car.GetComponent<BoxCollider>();
            var size = box != null ? box.size : new Vector3(1.8f, 1.4f, 4.5f);
            var center = box != null ? box.center : new Vector3(0f, 0.7f, 0f);
            float yaw = car.transform.eulerAngles.y;
            if (!TryOpen(car.transform.position, yaw, center, size, car.transform, out var at, out var outYaw)) return;
            car.Place(at, outYaw);
            car.SeatOnRoad();
        }

        static bool Blocks(Collider c, Transform ignore)
        {
            if (c == null) return false;
            if (ignore != null && (c.transform == ignore || c.transform.IsChildOf(ignore))) return false;
            if (c is CharacterController) return false;
            if (c.GetComponentInParent<NpcBody>() != null) return false;
            if (c.GetComponentInParent<BuildingMarker>() != null) return true;
            if (c.GetComponentInParent<CarController>() != null) return true;
            if (c.GetComponentInParent<JobCar>() != null) return true;
            var prop = c.GetComponentInParent<PropMarker>();
            if (prop != null) return true;
            return false;
        }
    }
}
