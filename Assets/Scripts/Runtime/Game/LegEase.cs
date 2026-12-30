// Legs on a walk. The pack's walk loop is a crouched march: measured in the source clip the standing leg keeps its
// knee bent 16 to 34 degrees the whole time it carries the body, and the hips ride up to 7 cm lower than standing
// (phone, build 4d5af48: "pedestrians still with the weird walk"). A real walk passes over a near straight leg.
// After the Animator has posed the bones, the hips are lifted until the more stretched leg is nearly straight, and
// both legs are solved again to the same footprints, so no foot moves or slides. Walking only: standing needs
// nothing and the run is left as authored. The lift moves toward a limit and stops there, so a frame the Animator
// did not write (a culled body) cannot add up.
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class LegEase
    {
        public static bool On = true;
        /// <summary>How far of its full length the carrying leg is stretched (0.992 leaves the knee about 14 degrees).</summary>
        public const float Reach = 0.992f;
        /// <summary>The most the hips are lifted, as a share of the leg's length.</summary>
        public const float MaxLift = 0.07f;
        static readonly int Locomotion = Animator.StringToHash("Locomotion"), Speed = Animator.StringToHash("Speed");

        public static void Apply(Animator a)
        {
            if (!On || a == null || !a.isHuman || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) return;
            if (a.GetCurrentAnimatorStateInfo(0).shortNameHash != Locomotion || a.IsInTransition(0)) return;
            float s = a.GetFloat(Speed);
            float w = Mathf.InverseLerp(0.3f, 1.2f, s) * (1f - Mathf.InverseLerp(2.5f, 4.5f, s));
            if (w <= 0.01f) return;
            var hips = a.GetBoneTransform(HumanBodyBones.Hips);
            var upL = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg); var lowL = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg); var footL = a.GetBoneTransform(HumanBodyBones.LeftFoot);
            var upR = a.GetBoneTransform(HumanBodyBones.RightUpperLeg); var lowR = a.GetBoneTransform(HumanBodyBones.RightLowerLeg); var footR = a.GetBoneTransform(HumanBodyBones.RightFoot);
            if (hips == null || upL == null || lowL == null || footL == null || upR == null || lowR == null || footR == null) return;
            var t = a.transform; Vector3 up = t.up;
            float lift = Mathf.Min(Room(upL, lowL, footL, up, out float len), Room(upR, lowR, footR, up, out _));
            lift = Mathf.Clamp(lift, 0f, MaxLift * len) * w;
            if (lift < 1e-4f) return;
            Vector3 pL = footL.position, pR = footR.position; Quaternion qL = footL.rotation, qR = footR.rotation;
            hips.position += up * lift;
            Solve(upL, lowL, footL, pL, qL, t.right); Solve(upR, lowR, footR, pR, qR, t.right);
        }

        /// <summary>How far the hip could rise before this leg is stretched to Reach.</summary>
        static float Room(Transform upper, Transform lower, Transform foot, Vector3 up, out float len)
        {
            len = (lower.position - upper.position).magnitude + (foot.position - lower.position).magnitude;
            Vector3 d = foot.position - upper.position;
            float down = -Vector3.Dot(d, up), flat2 = d.sqrMagnitude - down * down, most = Reach * len;
            if (most * most <= flat2) return 0f;
            return Mathf.Sqrt(most * most - flat2) - down;
        }

        /// <summary>Knee bend in degrees, 0 a straight leg.</summary>
        public static float Knee(Animator a, bool left)
        {
            var u = a.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            var l = a.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            var f = a.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            if (u == null || l == null || f == null) return 0f;
            return Vector3.Angle(l.position - u.position, f.position - l.position);
        }

        internal static void Solve(Transform upper, Transform lower, Transform foot, Vector3 target, Quaternion footRot, Vector3 right)
        {
            Vector3 thigh = lower.position - upper.position, shin = foot.position - lower.position;
            float a = thigh.magnitude, b = shin.magnitude;
            if (a < 1e-4f || b < 1e-4f) return;
            float c = Mathf.Clamp((target - upper.position).magnitude, 0.05f * (a + b), 0.9995f * (a + b));
            float inside = Mathf.Acos(Mathf.Clamp((a * a + b * b - c * c) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            float bend = 180f - inside, now = Vector3.Angle(thigh, shin);
            Vector3 axis = Vector3.Cross(thigh, shin);
            axis = axis.sqrMagnitude > 1e-8f ? axis.normalized : right;
            lower.rotation = Quaternion.AngleAxis(bend - now, axis) * lower.rotation;
            Vector3 reach = foot.position - upper.position;
            upper.rotation = Quaternion.FromToRotation(reach, target - upper.position) * upper.rotation;
            foot.rotation = footRot;
        }
    }
}
