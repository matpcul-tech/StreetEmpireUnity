// The driver's seat of a car with no roof (Matthew, Dec 30: "if you get in the convertible car you disappear so it looks like the
// car is driving itself"). In every other car the driver is hidden by its roof and dark glass; here he is on show, so he is
// sat in the seat, his back against it, his hands on the wheel's rim and his feet at the pedals. The player and the people in
// traffic use the same one. The places were measured on the model, in the car's own space.
using StreetEmpire.Player;
using UnityEngine;

namespace StreetEmpire.Vehicles
{
    public sealed class OpenSeat
    {
        public const string Kind = "luxury-convertible";
        /// <summary>Where his hips go, the middle of the wheel, its rim, and the pedals (left foot, right foot).</summary>
        public static readonly Vector3 Hips = new Vector3(-0.42f, 0.6f, -0.17f), Wheel = new Vector3(-0.42f, 0.91f, 0.275f), WheelUp = new Vector3(0f, 0.96f, 0.28f), Foot = new Vector3(-0.42f, 0.47f, 0.54f);
        public const float Rim = 0.185f, Back = 12f;

        readonly Transform root, spine, head, hips, upL, loL, handL, upR, loR, handR, thL, shL, ftL, thR, shR, ftR; Quaternion last; bool haveLast;
        public bool Ready { get; }
        public Transform HipBone => hips; public Transform HandL => handL; public Transform HandR => handR;

        /// <summary>A car whose driver can be seen: by its own name, or by the body it wears (one taken out of traffic).</summary>
        public static bool Is(CarController car) => car != null && !car.bike && (car.stats != null && car.stats.id == Kind || CarLampSpots.KindOf(car.transform) == Kind);

        public OpenSeat(Transform root, Animator a)
        {
            this.root = root; if (a == null || !a.isHuman) return; Transform B(HumanBodyBones b) => a.GetBoneTransform(b);
            spine = B(HumanBodyBones.Spine); head = B(HumanBodyBones.Head); hips = B(HumanBodyBones.Hips);
            upL = B(HumanBodyBones.LeftUpperArm); loL = B(HumanBodyBones.LeftLowerArm); handL = B(HumanBodyBones.LeftHand); upR = B(HumanBodyBones.RightUpperArm); loR = B(HumanBodyBones.RightLowerArm); handR = B(HumanBodyBones.RightHand);
            thL = B(HumanBodyBones.LeftUpperLeg); shL = B(HumanBodyBones.LeftLowerLeg); ftL = B(HumanBodyBones.LeftFoot); thR = B(HumanBodyBones.RightUpperLeg); shR = B(HumanBodyBones.RightLowerLeg); ftR = B(HumanBodyBones.RightFoot);
            Ready = spine != null && hips != null && upL != null && loL != null && handL != null && upR != null && loR != null && handR != null && thL != null && shL != null && ftL != null && thR != null && shR != null && ftR != null;
        }

        /// <summary>Where a wrist belongs: behind the rim, a little round with it as he steers.</summary>
        public static Vector3 Grip(Transform car, bool left, float steer)
        {
            float a = Mathf.Clamp(steer * 1.2f, -0.45f, 0.45f), x = left ? -Rim : Rim, y = 0.03f, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return car.TransformPoint(Wheel + Vector3.right * (x * c + y * s) + WheelUp * (y * c - x * s) + new Vector3(left ? -0.01f : 0.01f, -0.03f, -0.08f));
        }

        /// <summary>After the Animator (the seated clip): the whole body to the seat, then the limbs to what they hold.</summary>
        public void Pose(Transform car, float steer)
        {
            root.SetPositionAndRotation(car.position, car.rotation); if (!Ready) { root.position = car.TransformPoint(new Vector3(Hips.x, 0f, Hips.z)); return; }
            root.position += car.TransformPoint(Hips) - hips.position;
            Vector3 right = car.right, up = car.up, fwd = car.forward;
            // back against the seat, eyes on the road; once a frame, or an Animator that skipped one would leave it leaning twice
            if (!haveLast || spine.localRotation != last)
            {
                var h = head != null ? head.rotation : Quaternion.identity; spine.rotation = Quaternion.AngleAxis(-Back, right) * spine.rotation; if (head != null) head.rotation = h; last = spine.localRotation; haveLast = true;
            }
            VehicleUser.TwoBone(upL, loL, handL, Grip(car, true, steer), -right * 0.7f - up * 0.7f - fwd * 0.2f); VehicleUser.TwoBone(upR, loR, handR, Grip(car, false, steer), right * 0.7f - up * 0.7f - fwd * 0.2f);
            VehicleUser.TwoBone(thL, shL, ftL, car.TransformPoint(Foot + new Vector3(-0.12f, 0f, 0f)), up - right * 0.35f + fwd * 0.2f); VehicleUser.TwoBone(thR, shR, ftR, car.TransformPoint(Foot + new Vector3(0.10f, 0f, 0.02f)), up + right * 0.2f + fwd * 0.2f);
        }
    }
}
