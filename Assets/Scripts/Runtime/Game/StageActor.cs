// A person on a job stage (JobStage): a copy of a real body from town (the player's own, a patient, a fare) with its
// scripts taken off, stood, sat, laid down or bent over the work, and its hands put on things. The clips have no sit,
// no treatment and no interview, so the pose is made on the rig after the Animator, the way the wrench work is.
using StreetEmpire.Player;
using UnityEngine;

namespace StreetEmpire.Game
{
    public sealed class StageActor
    {
        public readonly Transform Root;
        public readonly Animator Anim;
        public Vector3 At; public float Yaw;
        /// <summary>Hip height when he sits, 0 when he stands.</summary>
        public float Seat;
        /// <summary>Laid on his back at this height, his head toward Yaw; 0 when he is not.</summary>
        public float Lie;
        /// <summary>How far the hips come down (m), how far the back bends and the head drops (degrees), and the head's turn.</summary>
        public float Crouch, Lean, Nod, Look, Twist;
        /// <summary>Where each hand goes, in the stage's space; null leaves the arm to the clip.</summary>
        public Vector3? Left, Right;
        public float Speed { get; private set; }
        public bool Posed => hips != null;

        readonly UprightBody upright;
        readonly Transform hips, spine, chest, head, thL, thR, shL, shR, ftL, ftR, upL, upR, loL, loR, handL, handR;
        Quaternion headRest; bool knowsHead; Vector3 posedHips; bool posed; float wl, wr, crouch, lean, nod, look, twist; Vector3 atL, atR; float hipUp;
        static readonly int SpeedId = Animator.StringToHash("Speed"), GroundedId = Animator.StringToHash("Grounded");

        public Vector3 HandR => handR != null ? handR.position : Root.position + Vector3.up;
        public Vector3 HandL => handL != null ? handL.position : Root.position + Vector3.up;
        /// <summary>The middle of each palm: what he holds goes there, the bone itself is his wrist.</summary>
        public Vector3 PalmR => Palm(handR, loR, HandR);
        public Vector3 PalmL => Palm(handL, loL, HandL);
        static Vector3 Palm(Transform hand, Transform arm, Vector3 or) => hand == null || arm == null ? or : hand.position + (hand.position - arm.position).normalized * 0.085f;
        /// <summary>His left leg, below the knee.</summary>
        public Transform Knee => shL;
        public Transform Ankle => ftL;
        public Vector3 Head => head != null ? head.position : Root.position + Vector3.up * 1.6f;
        public Vector3 Hips => hips != null ? hips.position : Root.position + Vector3.up * 0.95f;

        /// <summary>A copy of the body under this object (the player, someone in town or a look template). An empty actor when
        /// there is none.</summary>
        public StageActor(Transform stage, string name, Transform source, Vector3 at, float yaw)
        {
            Root = new GameObject(name).transform; Root.SetParent(stage, false);
            At = at; Yaw = yaw; Place();
            if (source == null) return;
            var from = source.GetComponentInChildren<Animator>(true); if (from == null) return;
            var top = from.transform; while (top.parent != null && top != source && top.parent != source) top = top.parent;
            Root.gameObject.SetActive(false);
            var body = Object.Instantiate(top.gameObject, Root, false);
            // the Animator can sit on the person itself: then the copy starts at our feet, not where he stands in town
            body.transform.localPosition = top == source ? Vector3.zero : top.localPosition;
            body.transform.localRotation = top == source ? Quaternion.identity : top.localRotation;
            var npc = source.GetComponent<NpcBody>(); if (npc != null && npc.model == top && top != source) body.transform.localPosition = npc.ModelRest;
            body.transform.localScale = top.localScale;
            // last added first: a script comes after the ones it needs, and those cannot go before it
            var scripts = body.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = scripts.Length - 1; i >= 0; i--) if (scripts[i] != null) Object.DestroyImmediate(scripts[i]);
            foreach (var c in body.GetComponentsInChildren<Collider>(true)) if (c != null) Object.DestroyImmediate(c);
            body.SetActive(true);
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { r.updateWhenOffscreen = true; r.enabled = true; }
            Anim = body.GetComponentInChildren<Animator>(true);
            Root.gameObject.SetActive(true);
            if (Anim == null) return;
            Anim.enabled = true; Anim.applyRootMotion = false; Anim.speed = 1f; Anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; Anim.SetBool(GroundedId, true); Anim.SetFloat(SpeedId, 0f);
            upright = Root.gameObject.AddComponent<UprightBody>(); upright.animator = Anim;
            if (!Anim.isHuman) return;
            Transform B(HumanBodyBones b) => Anim.GetBoneTransform(b);
            hips = B(HumanBodyBones.Hips); spine = B(HumanBodyBones.Spine); chest = B(HumanBodyBones.Chest); head = B(HumanBodyBones.Head);
            thL = B(HumanBodyBones.LeftUpperLeg); thR = B(HumanBodyBones.RightUpperLeg); shL = B(HumanBodyBones.LeftLowerLeg); shR = B(HumanBodyBones.RightLowerLeg);
            ftL = B(HumanBodyBones.LeftFoot); ftR = B(HumanBodyBones.RightFoot);
            upL = B(HumanBodyBones.LeftUpperArm); upR = B(HumanBodyBones.RightUpperArm); loL = B(HumanBodyBones.LeftLowerArm); loR = B(HumanBodyBones.RightLowerArm);
            handL = B(HumanBodyBones.LeftHand); handR = B(HumanBodyBones.RightHand);
            // someone from town: how his head sits when he looks straight ahead. A look that was never up is still in its rest pose.
            if (npc != null && head != null) { headRest = npc.HeadRest ?? Quaternion.Inverse(Root.rotation) * head.rotation; knowsHead = true; }
        }

        /// <summary>Walk toward a spot; true once there.</summary>
        public bool Go(Vector3 to, float speed, float dt)
        {
            var d = to - At; d.y = 0f; float step = speed * dt; bool there = d.magnitude <= Mathf.Max(0.02f, step);
            if (there) At = new Vector3(to.x, At.y, to.z); else { At += d.normalized * step; Turn(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dt); }
            Speed = Mathf.MoveTowards(Speed, there ? 0f : speed, 8f * dt);
            return there;
        }

        public void Turn(float yaw, float dt) => Yaw = Mathf.MoveTowardsAngle(Yaw, yaw, 420f * dt);

        void Place()
        {
            Root.localPosition = At + (Lie > 0f ? Vector3.up * Lie : Vector3.zero);
            var flat = Quaternion.Euler(0f, Yaw, 0f);
            Root.localRotation = Lie > 0f ? Quaternion.LookRotation(Vector3.up, flat * Vector3.forward) : flat;
        }

        /// <summary>Before the Animator: where he is and how fast he walks.</summary>
        public void Step()
        {
            Place();
            if (Anim != null) { Anim.SetFloat(SpeedId, Speed); Anim.SetBool(GroundedId, true); }
            if (upright != null) { upright.speed = Speed; if (upright.enabled == Lie > 0f) upright.enabled = Lie <= 0f; }
        }

        /// <summary>After the Animator: the pose over the clip, eased so a change of work is a move and not a jump.</summary>
        public void Pose(Transform stage, float dt)
        {
            if (hips == null) return;
            // the Animator did not write this frame: do not add up. A still clip writes the same hips again, and then the back and
            // the arms are the clip's own; going by the hips alone left his arms hanging (the handshake, Jan 2).
            if (posed && hips.localPosition == posedHips && Same(spine, posedSpine) && Same(upL, posedL) && Same(upR, posedR)) return;
            Quaternion s0 = Turned(spine), l0 = Turned(upL), r0 = Turned(upR); var h0 = hips.localPosition;
            float e = 1f - Mathf.Exp(-9f * dt); if (dt <= 0f) e = 1f;
            crouch = Mathf.Lerp(crouch, Crouch, e); lean = Mathf.Lerp(lean, Lean, e); nod = Mathf.Lerp(nod, Nod, e); look = Mathf.Lerp(look, Look, e); twist = Mathf.Lerp(twist, Twist, e);
            Vector3 right = Root.right, up = Vector3.up;
            if (Lie <= 0f && Seat > 0f)
            {
                // thighs level, shins straight down, and the hips on the seat
                Straight(thL, shL, Root.forward - right * 0.12f - up * 0.05f); Straight(thR, shR, Root.forward + right * 0.12f - up * 0.05f);
                Straight(shL, ftL, -up + Root.forward * 0.12f); Straight(shR, ftR, -up + Root.forward * 0.12f);
                hips.position += up * (Root.position.y + Seat - hips.position.y);
            }
            else if (Lie <= 0f && crouch > 0.001f)
            {
                float len = Vector3.Distance(thL.position, shL.position) + Vector3.Distance(shL.position, ftL.position);
                float a = Mathf.Acos(Mathf.Clamp(1f - crouch / Mathf.Max(0.3f, len), 0.2f, 1f)) * Mathf.Rad2Deg;
                RepairWork.Turn(thL, -a, right); RepairWork.Turn(thR, -a, right); RepairWork.Turn(shL, 2f * a, right); RepairWork.Turn(shR, 2f * a, right);
                RepairWork.Turn(ftL, -a, right); RepairWork.Turn(ftR, -a, right);
                hips.position -= up * crouch;
            }
            if (Lie <= 0f)
            {
                // straightening the back tips some of them up at the ceiling, as in town (NpcBody.HoldFace): level first
                if (knowsHead) RepairWork.Turn(head, Mathf.Asin(Mathf.Clamp((Quaternion.Inverse(Root.rotation) * head.rotation * Quaternion.Inverse(headRest) * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg, right);
                RepairWork.Turn(spine, lean * 0.6f, right); RepairWork.Turn(chest != null ? chest : spine, lean * 0.4f, right);
                RepairWork.Turn(spine, twist, up); RepairWork.Turn(head, look, up); RepairWork.Turn(head, nod - lean * 0.6f, right);
            }
            Hand(stage, ref wl, ref atL, Left, upL, loL, handL, -right, dt, e);
            Hand(stage, ref wr, ref atR, Right, upR, loR, handR, right, dt, e);
            posedHips = hips.localPosition; posedSpine = Turned(spine); posedL = Turned(upL); posedR = Turned(upR);
            posed = h0 != posedHips || !Same(spine, s0) || !Same(upL, l0) || !Same(upR, r0);   // nothing was changed: nothing to add up
        }

        void Hand(Transform stage, ref float w, ref Vector3 at, Vector3? want, Transform up, Transform lo, Transform hand, Vector3 outward, float dt, float e)
        {
            if (up == null || lo == null || hand == null) return;
            if (want.HasValue) at = w <= 0.01f ? want.Value : Vector3.Lerp(at, want.Value, Mathf.Min(1f, e * 2f));
            w = dt <= 0f ? (want.HasValue ? 1f : 0f) : Mathf.MoveTowards(w, want.HasValue ? 1f : 0f, dt / 0.25f);
            if (w <= 0.001f) return;
            var to = Vector3.Lerp(hand.position, stage.TransformPoint(at), Mathf.SmoothStep(0f, 1f, w));
            VehicleUser.TwoBone(up, lo, hand, to, outward * 0.6f + Vector3.down * 0.8f);
        }

        Quaternion posedSpine, posedL, posedR;
        static Quaternion Turned(Transform t) => t != null ? t.localRotation : Quaternion.identity;
        static bool Same(Transform t, Quaternion q) { if (t == null) return true; var a = t.localRotation; return a.x == q.x && a.y == q.y && a.z == q.z && a.w == q.w; }

        static void Straight(Transform bone, Transform tip, Vector3 along)
        {
            if (bone == null || tip == null) return;
            bone.rotation = Quaternion.FromToRotation(tip.position - bone.position, along) * bone.rotation;
        }
    }
}
