// Shared on-foot body for officers and pedestrians: CharacterController movement with gravity, smooth
// turning toward where it walks, the locomotion blend matched to the real speed, and the knockdown clip.
using UnityEngine;

namespace StreetEmpire.Game
{
    [RequireComponent(typeof(CharacterController))]
    public class NpcBody : MonoBehaviour
    {
        public Animator animator;
        public Transform model;
        /// <summary>Ground speed of the CC0 UAL loops on a 1.75 m body (measured from the clips' foot contacts:
        /// walk about 1.2 m/s, jog about 3.1 m/s). The blend thresholds in Player.controller are 1.8, 5 and 9.</summary>
        public float walkClipSpeed = 1.2f, jogClipSpeed = 3.1f, sprintClipSpeed = 6f;
        /// <summary>How far the model's rest pose leans forward (degrees, measured from hips to neck when the
        /// scene is built). Humanoid retargeting treats the rest pose as straight, so the Meshy ped rigs (8 to
        /// 11 degrees bent in their rest pose) walked hunched over. Kept for reference; LateUpdate measures the
        /// posed lean every frame instead.</summary>
        public float restLean;
        public float turnRate = 300f;
        CharacterController cc; float vy, animParam; Transform spine, neck, head; Quaternion headRest;
        /// <summary>The face is kept between these limits, degrees up from level. Straightening the spine carries the
        /// head back with it, and how far differs by model: measured walking, most end within 7 degrees of level, the
        /// woman in the white shirt 25 up and the woman in teal 49 up (phone, build 4d5af48: "the woman's head is back
        /// again"). Holding the clip's own head facing instead left most of them staring at the ground, 20 degrees down.</summary>
        public static bool HoldHead = true;
        /// <summary>The head in the rest pose, where the face looks straight ahead; null before he has been up.</summary>
        public Quaternion? HeadRest => head != null ? headRest : (Quaternion?)null;
        public const float FaceUpMax = 3f, FaceDownMax = 8f;
        /// <summary>How far the face is tipped up from level, degrees (down is negative), as drawn this frame, and
        /// what it would have been had the head ridden the straightened spine.</summary>
        public float HeadPitch { get; private set; }
        public float HeadPitchRidden { get; private set; }
        static readonly int SpeedId = Animator.StringToHash("Speed"), GroundedId = Animator.StringToHash("Grounded");
        public CharacterController Controller => cc != null ? cc : cc = GetComponent<CharacterController>();
        public float Speed { get; private set; }
        public bool IsDown { get; private set; }
        Vector3 pin, modelRest;
        /// <summary>Where the model sits on this body when it is standing (a knocked down one has it moved to the ground).</summary>
        public Vector3 ModelRest => pinned || model == null ? modelRest : model.localPosition;
        float groundY;
        bool pinned, cullingSaved;
        AnimatorCullingMode cullingWas;
        /// <summary>Thrown clear of a vehicle this moment. Move requests are ignored until it lands.</summary>
        public bool InVehicleTumble => tumbleT > 0f;
        float tumbleT, floorY; Vector3 tumbleV; bool vehicleHold;
        static readonly Collider[] vehicleHits = new Collider[8];
        /// <summary>Upper body lean (hips to neck, degrees, positive forward) as drawn this frame.</summary>
        public float Lean { get; private set; }

        void Awake()
        {
            ShoulderCorrective.Ensure(gameObject);
            if (animator != null && animator.isHuman)
            {
                spine = animator.GetBoneTransform(HumanBodyBones.Spine); neck = animator.GetBoneTransform(HumanBodyBones.Neck); head = animator.GetBoneTransform(HumanBodyBones.Head);
                // the rest pose looks straight ahead: the head's facing is read against it
                if (head != null) headRest = Quaternion.Inverse(transform.rotation) * head.rotation;
            }
        }

        void Update()
        {
            if (tumbleT > 0f)
            {
                float dt = Time.deltaTime;
                tumbleT -= dt;
                tumbleV.y -= 14f * dt;
                var p = transform.position + tumbleV * dt;
                if (p.y < floorY) { p.y = floorY; tumbleV.y = 0f; tumbleV.x *= 0.8f; tumbleV.z *= 0.8f; }
                transform.position = p;
                if (tumbleT > 0f) return;
                pin = transform.position;
                groundY = pin.y;
                vehicleHold = true;
            }
            if (!vehicleHold && shove.sqrMagnitude > 0.01f)
            {
                // a hit carries the body back a little: its own short slide, on top of whatever its brain asks for
                var sc = Controller; float sdt = Time.deltaTime;
                if (sc != null && sc.enabled) sc.Move(shove * sdt);
                shove *= Mathf.Exp(-ShoveDecay * sdt);
            }
            if (!vehicleHold) return;
            if (TouchingVehicle()) return;
            var c = Controller;
            if (c != null && !c.enabled && !IsDown) c.enabled = true;
            vehicleHold = false;
        }

        /// <summary>A car or a bike connected. Knocked down, they leave the bumper and tumble to the side.
        /// A slow contact only steps them out, so they are not pushed along in front of the bumper.</summary>
        public void ThrowFromVehicle(Vector3 spot, Vector3 velocity, bool knockDown, GameObject source)
        {
            if (tumbleT > 0.05f) return;
            var c = Controller;
            if (knockDown)
            {
                var health = GetComponent<Health>();
                if (health != null && !health.Down) health.Damage(Mathf.Max(health.hp, 1f), source);
                floorY = transform.position.y;
                tumbleV = velocity;
                tumbleT = 0.62f;
                if (c != null && c.enabled) c.enabled = false;
                vehicleHold = true;
                spot.y = floorY;
                transform.position = spot;
                SetDown(true);
            }
            else
            {
                if (vehicleHold) return;
                bool on = c != null && c.enabled;
                if (on) c.enabled = false;
                spot.y = transform.position.y;
                transform.position = spot;
                if (on) c.enabled = true;
            }
        }

        bool TouchingVehicle()
        {
            var p = transform.position + Vector3.up * 0.8f;
            int n = Physics.OverlapSphereNonAlloc(p, 0.4f, vehicleHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = vehicleHits[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;
                if (col.GetComponentInParent<StreetEmpire.Vehicles.CarController>() != null) return true;
                if (col.GetComponentInParent<JobCar>() != null) return true;
            }
            return false;
        }

        Vector3 shove;
        /// <summary>How fast a shove dies away, per second. A 3.6 m/s punch carries about 0.4 m.</summary>
        public const float ShoveDecay = 9f;
        /// <summary>Fun audit 1: pushed back by a hit (weapons.json knockback, meters per second at the start).</summary>
        public void Shove(Vector3 dir, float speed)
        {
            dir.y = 0f; if (dir.sqrMagnitude < 1e-6f || speed <= 0f || tumbleT > 0f || vehicleHold) return;
            shove = dir.normalized * speed;
        }

        public void Move(Vector3 planarVelocity, float dt)
        {
            if (tumbleT > 0f || vehicleHold) return;
            var c = Controller;
            if (!c.enabled) return;
            if (c.isGrounded && vy < 0) vy = -2f;
            vy += -20f * dt;
            if (planarVelocity.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(planarVelocity), turnRate * dt);
            c.Move((planarVelocity + Vector3.up * vy) * dt);
            var v = c.velocity; Speed = new Vector2(v.x, v.z).magnitude;
            if (animator)
            {
                // a full walk cycle played slower or faster to match the feet, instead of a walk half blended
                // with idle (feet barely moving while the body slides)
                float target = BlendFor(Speed, out float playRate);
                animParam = Mathf.MoveTowards(animParam, target, 12f * dt);
                animator.SetFloat(SpeedId, animParam); animator.SetBool(GroundedId, true);
                animator.speed = Mathf.MoveTowards(animator.speed, playRate, 3f * dt);
            }
        }

        /// <summary>Blend parameter and playback rate for a ground speed.</summary>
        public float BlendFor(float speed, out float playRate)
        {
            playRate = 1f;
            if (speed < 0.15f) return 0f;
            if (speed <= walkClipSpeed * 1.3f) { playRate = Mathf.Clamp(speed / walkClipSpeed, 0.6f, 1.3f); return 1.8f; }
            if (speed <= jogClipSpeed) return Mathf.Lerp(1.8f, 5f, (speed - walkClipSpeed * 1.3f) / (jogClipSpeed - walkClipSpeed * 1.3f));
            return Mathf.Lerp(5f, 9f, Mathf.Clamp01((speed - jogClipSpeed) / (sprintClipSpeed - jogClipSpeed)));
        }

        /// <summary>Average forward lean the upper body is brought to (degrees). The UAL walk itself carries
        /// about 12 degrees of torso tilt on top of the rig's rest lean; the stride's own sway is kept.</summary>
        public float uprightLean = 3f;
        /// <summary>The lean a walk is brought to instead. Held as upright as a man standing, the walkers looked to be
        /// leaning back against their own stride, the legs reaching out ahead of a bolt upright body (phone, build
        /// 4d5af48: "pedestrians still with the weird walk"). A real walk carries the chest a little ahead of the hips.</summary>
        public float walkLean = 7f;
        /// <summary>A lean this far from the running average is a change of gait, not the stride's sway (degrees).</summary>
        public const float GaitGap = 6f;
        Quaternion corrected; bool hasCorrected, hasAvg; float avgLean;

        void LateUpdate()
        {
            if (IsDown && tumbleT <= 0f) SettleDown();
            else Body();
            LegEase.Apply(animator);
            ArmRest.Apply(animator);
        }

        void Body()
        {
            // After the Animator has posed the bones, turn the spine back so the upper body's average lean
            // is uprightLean. Only on frames the Animator wrote the spine: a culled Animator
            // (CullUpdateTransforms, off screen or no camera) leaves last frame's corrected pose, and turning
            // it again would add up.
            if (spine != null && !IsDown && !(hasCorrected && spine.localRotation == corrected))
            {
                float raw = ShotDirector.Lean(animator, transform);
                // the average follows the stride's sway slowly (half a second), but a change of gait (a stop, a start,
                // a turn into a run) moves the lean by more than the sway ever does, and then it catches up at once:
                // following that slowly left him hunched 16 degrees for the first half second of every walk
                float gap = Mathf.Abs(raw - avgLean);
                avgLean = hasAvg ? Mathf.Lerp(avgLean, raw, 1f - Mathf.Exp(-Time.deltaTime / (gap > GaitGap ? 0.06f : 0.5f))) : raw; hasAvg = true;
                float gait = animator != null ? Mathf.Clamp01(animator.GetFloat(SpeedId) / 1.8f) : 0f;
                float turn = Mathf.Clamp(avgLean - Mathf.Lerp(uprightLean, walkLean, gait), -5f, 35f);
                spine.rotation = Quaternion.AngleAxis(-turn, transform.right) * spine.rotation;
                // the hips to spine segment does not turn with the spine, so the lean drops by less than the
                // turn; measure how much it did drop and turn the rest of the way
                if (Mathf.Abs(turn) > 1f)
                {
                    float r = (raw - ShotDirector.Lean(animator, transform)) / turn;
                    if (r > 0.3f && r < 1f)
                        spine.rotation = Quaternion.AngleAxis(-Mathf.Min(turn * (1f / r - 1f), 20f), transform.right) * spine.rotation;
                }
                if (head != null) HeadPitchRidden = Pitch();
                corrected = spine.localRotation; hasCorrected = true;
            }
            // The face hold runs on its own. It aims the measured facing at the limit, so it still works when that
            // facing is turned away from straight ahead, where a turn around the body's right barely changes the pitch.
            // It reads the pitch as drawn, so a frame the Animator skipped is already inside the limits and is left alone.
            if (head != null && !IsDown) HoldFace();
            Lean = ShotDirector.Lean(animator, transform);
            if (head != null) HeadPitch = Pitch();
        }

        void HoldFace()
        {
            if (!HoldHead) return;
            float pitch = Pitch();
            float over = pitch > FaceUpMax ? pitch - FaceUpMax : pitch < -FaceDownMax ? pitch + FaceDownMax : 0f;
            if (over == 0f) return;
            if (neck != null) neck.rotation = Quaternion.AngleAxis(over * 0.35f, transform.right) * neck.rotation;
            pitch = Pitch();
            float target = over > 0f ? FaceUpMax : -FaceDownMax;
            var f = Facing();
            var flat = new Vector3(f.x, 0f, f.z);
            if (flat.sqrMagnitude < 1e-6f)
            {
                head.rotation = Quaternion.AngleAxis(pitch - target, transform.right) * head.rotation;
                return;
            }
            flat.Normalize();
            float rad = target * Mathf.Deg2Rad;
            var want = flat * Mathf.Cos(rad) + Vector3.up * Mathf.Sin(rad);
            var turn = Quaternion.FromToRotation(f, want);
            head.rotation = transform.rotation * turn * Quaternion.Inverse(transform.rotation) * head.rotation;
        }

        Vector3 Facing()
        {
            return (Quaternion.Inverse(transform.rotation) * head.rotation * Quaternion.Inverse(headRest)) * Vector3.forward;
        }

        float Pitch()
        {
            var f = Facing();
            return Mathf.Atan2(f.y, new Vector2(f.x, f.z).magnitude) * Mathf.Rad2Deg;
        }

        public void Face(Vector3 at)
        {
            var d = at - transform.position; d.y = 0;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d);
        }

        public void Teleport(Vector3 p) { var c = Controller; c.enabled = false; transform.position = p; c.enabled = true; vy = 0; }

        /// <summary>Knocked down: the Death01 fall clip (CharacterAnim Down). The body stays where it fell.
        /// The capsule is off so it cannot drag the mesh, and the mesh is held on the ground instead of in it.</summary>
        public void SetDown(bool down)
        {
            if (down == IsDown)
            {
                if (down) CharacterAnim.SetDown(animator, true);
                return;
            }
            IsDown = down;
            CharacterAnim.SetDown(animator, down);
            if (animator) { animator.SetFloat(SpeedId, 0); animator.speed = 1f; }
            animParam = 0; hasAvg = false;
            shove = Vector3.zero;
            if (down) BeginDown();
            else EndDown();
        }

        /// <summary>The most a fallen body is lifted to lie on what is under it (a curb, a step).</summary>
        public const float MaxStepUp = 0.6f;

        void BeginDown()
        {
            pin = transform.position;
            groundY = pin.y;
            if (Physics.Raycast(pin + Vector3.up * 1.6f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)
                && (hit.collider == null || !hit.collider.transform.IsChildOf(transform)))
                // a ledge, a porch roof or a wall over him is not the ground: that hung a patient chest high on a building
                groundY = hit.point.y > pin.y + MaxStepUp ? pin.y : hit.point.y;
            pin.y = groundY;
            var c = Controller;
            if (c != null && c.enabled) c.enabled = false;
            if (animator != null)
            {
                animator.applyRootMotion = false;
                if (!cullingSaved) { cullingWas = animator.cullingMode; cullingSaved = true; }
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            if (model != null) modelRest = model.localPosition;
            pinned = true;
        }

        void EndDown()
        {
            if (model != null && pinned) model.localPosition = modelRest;
            if (pinned) transform.position = new Vector3(pin.x, groundY, pin.z);
            pinned = false;
            var c = Controller;
            if (c != null && !c.enabled) c.enabled = true;
            if (animator != null && cullingSaved) { animator.cullingMode = cullingWas; cullingSaved = false; }
            tumbleT = 0f;
            vehicleHold = false;
            vy = 0f;
        }

        /// <summary>Keep the fallen mesh on the spot and on the surface. The fall clip slides the hips, and a body
        /// left in the ground reads as the pavement.</summary>
        void SettleDown()
        {
            var p = transform.position;
            p.x = pin.x;
            p.z = pin.z;
            if (p.y < groundY) p.y = groundY;
            transform.position = p;
            if (animator == null || model == null || !animator.isHuman) return;
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (hips != null)
            {
                var d = new Vector3(pin.x - hips.position.x, 0f, pin.z - hips.position.z);
                if (d.sqrMagnitude > 1e-6f) model.position += d;
            }
            float need = groundY + 0.01f - Lowest();
            if (Mathf.Abs(need) > 0.005f) model.position += Vector3.up * need;
        }

        // Each bone and how much body is under it. The skin's own bounds cannot say where the body is: they are the bind pose
        // grown 0.8 m each way so an arm thrown wide is not culled (GameBuilder), and laying that box on the ground held
        // everyone who fell 0.8 m up in the air (phone, Dec 27: "He is still floating").
        static readonly (HumanBodyBones bone, float under)[] Underside =
        {
            (HumanBodyBones.Hips, 0.11f), (HumanBodyBones.Spine, 0.11f), (HumanBodyBones.Chest, 0.12f), (HumanBodyBones.Head, 0.08f),
            (HumanBodyBones.LeftLowerLeg, 0.06f), (HumanBodyBones.RightLowerLeg, 0.06f), (HumanBodyBones.LeftFoot, 0.05f), (HumanBodyBones.RightFoot, 0.05f),
            (HumanBodyBones.LeftLowerArm, 0.04f), (HumanBodyBones.RightLowerArm, 0.04f), (HumanBodyBones.LeftHand, 0.03f), (HumanBodyBones.RightHand, 0.03f),
        };

        /// <summary>The lowest point of the body as it is posed now.</summary>
        float Lowest()
        {
            float y = float.MaxValue;
            foreach (var (bone, under) in Underside)
            {
                var t = animator.GetBoneTransform(bone);
                if (t != null) y = Mathf.Min(y, t.position.y - under);
            }
            return y < float.MaxValue ? y : transform.position.y;
        }
    }
}
