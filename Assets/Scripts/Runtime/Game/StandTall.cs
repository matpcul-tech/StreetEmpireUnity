// The upper back and neck of a man standing still. The pack's idle rounds the shoulders and pushes the head out in
// front of them, and UprightBody only set the average lean from hips to neck: the low back was turned back to make up
// for the round top, so he stood belly out, shoulders humped and chin forward (phone, build 2f947fe). After the
// Animator has posed the bones, the bend at the chest and at the neck are each brought down to a limit and the face
// is held level. Standing or near it only; the walk and run stay as authored. Every step moves toward a limit and
// stops there, so a frame the Animator did not write (a culled body) cannot add up.
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class StandTall
    {
        public static bool On = true;
        /// <summary>The most the upper back bends forward of the low back, and the neck forward of the upper back, degrees.</summary>
        public static float MaxRound = 9f, MaxCrane = 14f;
        /// <summary>The face is kept this close to level, degrees.</summary>
        public const float FaceUp = 2f, FaceDown = 4f;
        static readonly int Locomotion = Animator.StringToHash("Locomotion"), Speed = Animator.StringToHash("Speed");

        public static void Apply(Animator a, Quaternion? headRest)
        {
            if (!On || a == null || !a.isHuman || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) return;
            if (a.GetCurrentAnimatorStateInfo(0).shortNameHash != Locomotion || a.IsInTransition(0)) return;
            float w = 1f - Mathf.Clamp01(a.GetFloat(Speed) / ArmRest.FadeSpeed);
            if (w <= 0.01f) return;
            var chest = a.GetBoneTransform(HumanBodyBones.Chest); var upper = a.GetBoneTransform(HumanBodyBones.UpperChest); if (upper == null) upper = chest;
            var neck = a.GetBoneTransform(HumanBodyBones.Neck); var head = a.GetBoneTransform(HumanBodyBones.Head);
            if (chest == null || neck == null || head == null) return;
            var t = a.transform; var (round, crane) = Bends(a);
            if (round > MaxRound) { float by = (round - MaxRound) * w; Back(chest, by * 0.5f, t); Back(upper, by * 0.5f, t); crane = Bends(a).crane; }
            if (crane > MaxCrane) Back(neck, (crane - MaxCrane) * w, t);
            if (headRest == null) return;
            float pitch = Pitch(a, headRest.Value), over = pitch > FaceUp ? pitch - FaceUp : pitch < -FaceDown ? pitch + FaceDown : 0f;
            if (over != 0f) Back(head, -over * w, t);
        }

        static void Back(Transform bone, float deg, Transform t) => bone.rotation = Quaternion.AngleAxis(-deg, t.right) * bone.rotation;

        /// <summary>How far the upper back bends forward of the low back, and the neck of the upper back, seen from the side.</summary>
        public static (float round, float crane) Bends(Animator a)
        {
            Transform hips = a.GetBoneTransform(HumanBodyBones.Hips), chest = a.GetBoneTransform(HumanBodyBones.Chest), neck = a.GetBoneTransform(HumanBodyBones.Neck), head = a.GetBoneTransform(HumanBodyBones.Head);
            var side = a.transform.right; Vector3 Flat(Transform from, Transform to) => Vector3.ProjectOnPlane(to.position - from.position, side);
            Vector3 low = Flat(hips, chest), back = Flat(chest, neck), up = Flat(neck, head);
            return (Vector3.SignedAngle(low, back, side), Vector3.SignedAngle(back, up, side));
        }

        /// <summary>Degrees the face looks up from level, against the way it faced in the rest pose.</summary>
        public static float Pitch(Animator a, Quaternion headRest)
        {
            var f = Quaternion.Inverse(a.transform.rotation) * a.GetBoneTransform(HumanBodyBones.Head).rotation * Quaternion.Inverse(headRest) * Vector3.forward;
            return Mathf.Atan2(f.y, new Vector2(f.x, f.z).magnitude) * Mathf.Rad2Deg;
        }
    }
}
