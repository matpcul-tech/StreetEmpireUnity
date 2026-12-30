// The upper back and neck of a man standing still. The pack's idle rounds the shoulders and pushes the head out in
// front of them, and UprightBody only set the average lean from hips to neck: the low back was turned back to make up
// for the round top, so he stood belly out, shoulders humped and chin forward (phone, build 2f947fe). After the
// Animator has posed the bones, the bend at the chest and at the neck are each brought down to a limit and the face
// is held level. His feet are put flat on the ground too: the idle left the heels up and the toes down ("he is on his
// tip toes"). Standing or near it only; the walk and run stay as authored. Every step moves toward a limit and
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
        public const float FaceUp = -1f, FaceDown = 6f;
        /// <summary>How much of a leg's length it stands on, how far ahead of the ankles the hips stay, and the most the hips rise, meters.</summary>
        const float Reach = 0.997f, Ahead = 0.035f, MaxRise = 0.06f;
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

        /// <summary>A body as it was built, before the Animator has moved it: the soles flat, the face straight ahead.</summary>
        public class Rest
        {
            public Quaternion? head;
            public (float high, Quaternion foot, Quaternion? toes)[] feet;

            public static Rest Of(Animator a)
            {
                var r = new Rest(); var back = Quaternion.Inverse(a.transform.rotation); var h = a.GetBoneTransform(HumanBodyBones.Head); if (h != null) r.head = back * h.rotation;
                var f = new (float, Quaternion, Quaternion?)[2];
                for (int i = 0; i < 2; i++)
                {
                    var foot = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot); var toes = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes); if (foot == null) return r;
                    f[i] = (foot.position.y - a.transform.position.y, back * foot.rotation, toes != null ? toes.localRotation : (Quaternion?)null);
                }
                r.feet = f; return r;
            }
        }

        /// <summary>Both feet flat at the height they were built to stand at, turned out as the idle has them, the hips over
        /// them at the height that leaves the legs near straight, the knees forward.</summary>
        public static void Plant(Animator a, Rest rest)
        {
            if (!On || rest?.feet == null || a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) return;
            if (a.GetCurrentAnimatorStateInfo(0).shortNameHash != Locomotion || a.IsInTransition(0)) return;
            float w = 1f - Mathf.Clamp01(a.GetFloat(Speed) / ArmRest.FadeSpeed); if (w <= 0.01f) return;
            var hips = a.GetBoneTransform(HumanBodyBones.Hips); var t = a.transform; if (hips == null) return;
            var legs = new (Transform up, Transform low, Transform foot, Vector3 at, Quaternion turn, Vector3 toe)[2]; float drop = -MaxRise; Vector3 feet = default, over = default;
            for (int i = 0; i < 2; i++)
            {
                var up = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg); var low = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg); var foot = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                if (up == null || low == null || foot == null) return;
                var (high, flat, _) = rest.feet[i]; var ahead = Vector3.ProjectOnPlane(foot.rotation * Quaternion.Inverse(flat) * Vector3.forward, t.up);
                var turn = Quaternion.LookRotation(ahead.sqrMagnitude > 1e-4f ? ahead : t.forward, t.up) * flat;
                var at = foot.position; at.y = t.position.y + high; at = Vector3.Lerp(foot.position, at, w); legs[i] = (up, low, foot, at, Quaternion.Slerp(foot.rotation, turn, w), ahead.sqrMagnitude > 1e-4f ? ahead.normalized : t.forward); feet += at * 0.5f; over += up.position * 0.5f;
            }
            float lead = Vector3.Dot(over - feet, t.forward); if (lead > Ahead) hips.position -= t.forward * ((lead - Ahead) * w);
            // how far each hip joint has to come down (or can go up) for its leg to stand on its footprint near straight
            float Down((Transform up, Transform low, Transform foot, Vector3 at, Quaternion turn, Vector3 toe) leg)
            {
                var d = leg.at - leg.up.position; float len = Reach * ((leg.low.position - leg.up.position).magnitude + (leg.foot.position - leg.low.position).magnitude), aside = d.x * d.x + d.z * d.z;
                return len * len > aside ? -d.y - Mathf.Sqrt(len * len - aside) : 0f;
            }
            // the idle tips the hips to one side, and then one leg stands and the other bends: level them, the back as it was
            float uneven = Down(legs[1]) - Down(legs[0]), wide = Vector3.Distance(legs[0].up.position, legs[1].up.position); var spine = a.GetBoneTransform(HumanBodyBones.Spine);
            if (wide > 0.01f && spine != null)
            {
                var back = spine.rotation; hips.rotation = Quaternion.AngleAxis(-Mathf.Clamp(Mathf.Atan2(uneven, wide) * Mathf.Rad2Deg, -8f, 8f) * w, t.forward) * hips.rotation; spine.rotation = back;
            }
            drop = Mathf.Max(drop, Down(legs[0]), Down(legs[1]));
            hips.position -= t.up * (drop > 0f ? drop : drop * w);
            for (int i = 0; i < 2; i++)
            {
                var (up, low, foot, at, turn, toe) = legs[i]; Step(up, low, foot, at, toe); foot.rotation = turn;
                var toes = a.GetBoneTransform(i == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes); if (toes != null && rest.feet[i].toes != null) toes.localRotation = Quaternion.Slerp(toes.localRotation, rest.feet[i].toes.Value, w);
            }
        }

        /// <summary>The leg to its footprint with the knee over the toes.</summary>
        static void Step(Transform up, Transform low, Transform foot, Vector3 at, Vector3 toe)
        {
            float a = (low.position - up.position).magnitude, b = (foot.position - low.position).magnitude; if (a < 1e-4f || b < 1e-4f) return;
            var d = at - up.position; float c = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + 1e-3f, a + b - 1e-4f); d.Normalize();
            float cos = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f); var pole = Vector3.ProjectOnPlane(toe, d).normalized;
            var knee = up.position + d * (a * cos) + pole * (a * Mathf.Sqrt(1f - cos * cos));
            up.rotation = Quaternion.FromToRotation(low.position - up.position, knee - up.position) * up.rotation;
            low.rotation = Quaternion.FromToRotation(foot.position - low.position, at - low.position) * low.rotation;
        }

        /// <summary>How far the knee is ahead of the line from hip to ankle, meters.</summary>
        public static float Knee(Animator a, bool left)
        {
            Vector3 P(HumanBodyBones b) => a.GetBoneTransform(b).position;
            Vector3 up = P(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg), low = P(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), foot = P(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            return Vector3.Dot(Vector3.ProjectOnPlane(low - up, (foot - up).normalized), a.transform.forward);
        }

        /// <summary>How far each sole points down from flat (heel up), and how far the ankle is over where it should be, meters.</summary>
        public static (float tip, float over) Foot(Animator a, Rest rest, bool left)
        {
            var foot = a.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot); var (high, flat, _) = rest.feet[left ? 0 : 1];
            return (Mathf.Asin(Mathf.Clamp(-(foot.rotation * Quaternion.Inverse(flat) * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg, foot.position.y - a.transform.position.y - high);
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
