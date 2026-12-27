// Where a job's person stands on the sidewalk by a place, and where a car pulls up for them. They used to stand 10.6 m
// out from the street's center line, which is past the sidewalk and inside the front of the building (phone, Dec 27:
// "Everything I pull up he is in the wall"). The sidewalk runs from the curb at 7.25 m to the lot at 9 m, so its middle
// it is, slid along the walk until nothing stands there.
using StreetEmpire.City;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class StreetSpot
    {
        /// <summary>The middle of the sidewalk from a street's center line (center lines are 29 m from the block centers).</summary>
        public const float WalkOut = 29f - JobSpots.Sidewalk;
        public const float WalkY = 0.22f;
        /// <summary>The room a person needs, standing or lying.</summary>
        public const float Room = 0.4f;
        static readonly Collider[] hits = new Collider[24];

        /// <summary>The lane spot beside a place on its nearest street, and the clear sidewalk spot level with it.</summary>
        public static Vector3 Curb(Vector3 near, float lane, float[] streetX, float[] streetZ, out Vector3 walk)
        {
            walk = near;
            if (streetX == null || streetZ == null || streetX.Length == 0 || streetZ.Length == 0) return near;
            float bx = streetX[0], bz = streetZ[0];
            foreach (var x in streetX) if (Mathf.Abs(x - near.x) < Mathf.Abs(bx - near.x)) bx = x;
            foreach (var z in streetZ) if (Mathf.Abs(z - near.z) < Mathf.Abs(bz - near.z)) bz = z;
            Vector3 line, side;
            if (Mathf.Abs(bx - near.x) < Mathf.Abs(bz - near.z)) { line = new Vector3(bx, 0f, near.z); side = new Vector3(near.x < bx ? -1f : 1f, 0f, 0f); }
            else { line = new Vector3(near.x, 0f, bz); side = new Vector3(0f, 0f, near.z < bz ? -1f : 1f); }
            walk = Slide(line + side * WalkOut + Vector3.up * WalkY, Vector3.Cross(Vector3.up, side));
            // the car pulls up level with where they really stand
            return new Vector3(walk.x, 0f, walk.z) - side * (WalkOut - lane);
        }

        /// <summary>Along the sidewalk, from the lane spot and the walk spot level with it.</summary>
        public static Vector3 Along(Vector3 lane, Vector3 walk)
        {
            var side = walk - lane; side.y = 0f;
            return side.sqrMagnitude < 0.01f ? Vector3.right : Vector3.Cross(Vector3.up, side.normalized);
        }

        /// <summary>The nearest clear spot along the walk, up to 14 m either way; the spot itself when there is none.</summary>
        public static Vector3 Slide(Vector3 at, Vector3 along)
        {
            for (int i = 0; i <= 20; i++)
                foreach (float s in new[] { 1f, -1f })
                {
                    var p = at + along * (s * 0.7f * i);
                    if (Clear(p) && !JobSpots.OnRoad(p)) return p;
                    if (i == 0) break;
                }
            return at;
        }

        /// <summary>No building, prop or car where a person would stand.</summary>
        public static bool Clear(Vector3 at)
        {
            int n = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * (Room + 0.1f), at + Vector3.up * 1.5f, Room, hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i]; if (c == null) continue;
                if (c.GetComponentInParent<BuildingMarker>() != null || c.GetComponentInParent<PropMarker>() != null || c.GetComponentInParent<CarController>() != null) return false;
            }
            return true;
        }
    }
}
