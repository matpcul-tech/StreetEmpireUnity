// Walkable height under a car or a person. The town's driveable ground is the asphalt box (top at 0) and the
// sidewalk slabs (top at 0.22). Cars used to raycast only 3 m up and 6 m down, skip a short list, and fall
// back to y = 0 when the ray missed. A body that started inside a slab, or that the CharacterController
// pushed under the asphalt, then had no floor. This samples from well above, keeps the highest walkable
// hit, and never returns a height below the road.
using StreetEmpire.City;
using StreetEmpire.Game;
using UnityEngine;

namespace StreetEmpire.Vehicles
{
    public static class RoadGround
    {
        public const float StreetY = 0f;
        public const float SidewalkY = 0.22f;
        public const float RecoverBelow = 0.85f;
        const float RayUp = 10f;
        const float RayLen = 24f;
        static readonly RaycastHit[] hits = new RaycastHit[24];

        /// <summary>Highest walkable surface under xz. Cars, people, props and buildings are not ground.</summary>
        public static float Height(Vector3 at, Transform ignore = null)
        {
            float best = float.NegativeInfinity;
            var origin = new Vector3(at.x, Mathf.Max(at.y, StreetY) + RayUp, at.z);
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, hits, RayLen, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.normal.y < 0.45f) continue;
                if (Skip(h.collider, ignore)) continue;
                if (h.point.y > best) best = h.point.y;
            }
            if (float.IsNegativeInfinity(best)) return StreetY;
            return Mathf.Max(StreetY, best);
        }

        /// <summary>True when y is far enough under the walkable surface that the body is in the void.</summary>
        public static bool Below(Vector3 at, Transform ignore = null)
            => at.y < Height(at, ignore) - RecoverBelow;

        /// <summary>A point on the walkable surface, lifted so a CharacterController sits on top of a slab.</summary>
        public static Vector3 Stand(Vector3 at, Transform ignore = null, float lift = 0.08f)
        {
            at.y = Height(at, ignore) + lift;
            return at;
        }

        static bool Skip(Collider c, Transform ignore)
        {
            if (ignore != null && (c.transform == ignore || c.transform.IsChildOf(ignore))) return true;
            if (c is CharacterController) return true;
            if (c.GetComponentInParent<BuildingMarker>() != null) return true;
            if (c.GetComponentInParent<PropMarker>() != null) return true;
            if (c.GetComponentInParent<CarController>() != null) return true;
            if (c.GetComponentInParent<JobCar>() != null) return true;
            if (c.GetComponentInParent<NpcBody>() != null) return true;
            return false;
        }
    }
}
