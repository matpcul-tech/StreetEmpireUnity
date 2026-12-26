// Behind-camera shadow caster test for kit buildings. Color stays with Unity frustum culling: a
// renderer is never disabled just because the building is behind the camera, or a shadow it throws
// into the view would vanish. Shadow casting turns off only when the building is outside the
// camera frustum (with a margin) and its directional-light shadow volume cannot reach that frustum.
using UnityEngine;

namespace StreetEmpire.City
{
    public static class BuildingShadowCull
    {
        /// <summary>Meters added around the caster and its shadow so a turn does not pop a shadow beside or ahead of the player.</summary>
        public const float Margin = 16f;
        /// <summary>Ultra shadow distance. High is shorter, so keeping casters out to this range is conservative.</summary>
        public const float MaxShadowDistance = 120f;

        public static float ShadowLength(Bounds caster, Vector3 lightForward, float shadowDistance)
        {
            float reach = Mathf.Max(shadowDistance, 1f);
            var dir = lightForward.sqrMagnitude > 1e-8f ? lightForward.normalized : Vector3.down;
            float down = -dir.y;
            float len = down > 0.05f ? caster.size.y / down : reach;
            return Mathf.Min(len, reach);
        }

        public static Bounds ShadowVolume(Bounds caster, Vector3 lightForward, float length, float margin)
        {
            var dir = lightForward.sqrMagnitude > 1e-8f ? lightForward.normalized : Vector3.down;
            var shift = dir * Mathf.Max(length, 0f);
            var vol = caster;
            var c = caster.center; var e = caster.extents;
            for (int ix = -1; ix <= 1; ix += 2)
            for (int iy = -1; iy <= 1; iy += 2)
            for (int iz = -1; iz <= 1; iz += 2)
                vol.Encapsulate(c + new Vector3(e.x * ix, e.y * iy, e.z * iz) + shift);
            if (margin > 0f) vol.Expand(margin * 2f);
            return vol;
        }

        /// <summary>True when this building should keep casting shadows for the given camera frustum and light.</summary>
        public static bool KeepShadows(Bounds caster, Plane[] frustum, Vector3 lightForward, float shadowDistance, float margin)
        {
            if (frustum == null || frustum.Length == 0) return true;
            var padded = caster;
            if (margin > 0f) padded.Expand(margin * 2f);
            if (GeometryUtility.TestPlanesAABB(frustum, padded)) return true;
            float length = ShadowLength(caster, lightForward, shadowDistance) + Mathf.Max(margin, 0f);
            var vol = ShadowVolume(caster, lightForward, length, margin);
            return GeometryUtility.TestPlanesAABB(frustum, vol);
        }
    }
}
