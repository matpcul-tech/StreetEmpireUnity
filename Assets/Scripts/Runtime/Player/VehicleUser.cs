// Enter and exit cars like state.js: Use within 5 m takes the nearest free car, or a moving one off its driver
// (Carjack); leaving puts you
// 2.4 m out of the driver's door (the left side), or the right side if a wall is in the way.
using StreetEmpire.City;
using StreetEmpire.Vehicles;
using Unity.Cinemachine;
using UnityEngine;

namespace StreetEmpire.Player
{
    [RequireComponent(typeof(PlayerMotor))]
    [DefaultExecutionOrder(500)]   // after the body scripts that settle the spine and arms, so the riding pose is the last word
    public class VehicleUser : MonoBehaviour
    {
        public float enterRange = 5f, exitOffset = 2.4f;
        public CinemachineCamera followCamera;
        public Transform footCameraTarget;
        public float footRadius = CameraRig.FootRadius, carRadius = 6.2f;
        /// <summary>The pitch the camera takes on getting into a car: close and a little above, the car low in the frame and the road open over its roof.</summary>
        public const float CarPitch = 22f;

        public CarController Car { get; private set; }
        /// <summary>On a motorcycle: seated in the open, not hidden inside.</summary>
        public bool Riding { get; private set; }
        /// <summary>In a car with no roof: sat in its seat, not hidden inside (OpenSeat).</summary>
        public bool Open => open != null;
        /// <summary>He can be seen while he drives: on a bike or in an open car.</summary>
        public bool Shown => Riding || Open;
        OpenSeat open;
        /// <summary>Where his feet-level root sits on a bike, from the bike's own origin on the road (the seated clip
        /// drops his hips to chair height, so the root rides above the ground), and the camera distance.</summary>
        public Vector3 bikeSeat = new Vector3(0f, 0.3f, -0.14f);   // first photos: at -0.3 he sat on the tail, short of the bars
        /// <summary>How far he leans forward from the waist on the bike he rides, in degrees: the least that lets both hands close
        /// on the grips (BikeRiderFit gives where they are), found once the seated pose has settled. The seated clip is a
        /// car driver's: upright with the arms straight out, which on a bike left him high and upright with his hands
        /// in the air and his legs hanging (phone, build 4d5af48).</summary>
        public float Tuck { get; private set; }
        /// <summary>How far he sits forward of the seat point to reach the bars, in metres (0 to 0.12).</summary>
        public float Forward { get; private set; }
        /// <summary>Where he sits and holds on, for the bike he rides (null kind: the cruiser's).</summary>
        public BikeRiderFit Fit { get; private set; }
        Transform spine, head, hips, upL, loL, handL, upR, loR, handR, thL, shL, ftL, thR, shR, ftR, toeL, toeR;
        Quaternion lastSpineLocal; bool haveLast, fitted; float mountedAt;
        const float ArmReach = 0.96f;
        public float bikeRadius = 4.4f;
        public static readonly int RidingId = Animator.StringToHash("Riding");
        BikeLean lean;
        public bool scriptUse;

        PlayerMotor motor; CharacterController cc; Renderer[] renderers;

        void Awake() { motor = GetComponent<PlayerMotor>(); cc = GetComponent<CharacterController>(); renderers = GetComponentsInChildren<Renderer>(); }

        void Update()
        {
            if (StreetEmpire.Game.JobCutscene.Blocking || StreetEmpire.Game.JobCutscene.AtePointer || StreetEmpire.Game.OpeningVideo.Blocking) { scriptUse = false; return; }
            bool scripted = scriptUse;
            bool use = scriptUse || PlayerControls.Instance.UsePressed; scriptUse = false;
            if (!use) return;
            // a job scene is up (JobStage): Use is the work in it, not the car door
            if (!scripted && StreetEmpire.Game.JobStage.Active) return;
            // beside a contact with a job to give, Use talks to them
            if (Car == null && !scripted && StreetEmpire.Game.MissionRunner.TalkNear(transform.position)) return;
            // at a shift job in reach (a wreck to repair, a patient, a cuff or a clue), Use works the job: hold it, no car
            if (Car == null && !scripted && StreetEmpire.Game.ShiftDirector.UseClaimed) return;
            if (Car != null) Exit(); else TryEnter();
        }

        void LateUpdate()
        {
            if (Car == null) return;
            if (Riding)
            {
                // in the saddle, leaning with the bike about the line its tyres stand on
                var ct = Car.transform; var roll = Quaternion.Euler(0f, 0f, lean != null ? lean.Roll : 0f);
                var rot = ct.rotation * roll;
                transform.SetPositionAndRotation(BikeToWorld(bikeSeat), rot);
                // the seated clip puts the hips on a chair; bring them to the seat of this bike
                if (hips != null) transform.position += BikeToWorld(Fit.hips) - hips.position;
                transform.position += rot * Vector3.forward * Forward;
                PoseRider(rot);
            }
            else if (open != null) open.Pose(Car.transform, Car.state.steer);
            else transform.SetPositionAndRotation(Car.transform.position, Car.transform.rotation);
        }

        Vector3 BikeToWorld(Vector3 local)
        {
            var ct = Car.transform;
            return ct.position + ct.rotation * (Quaternion.Euler(0f, 0f, lean != null ? lean.Roll : 0f) * local);
        }

        /// <summary>Where each wrist and each ankle belongs, in the world, for the bike he rides right now.</summary>
        public void Holds(out Vector3 wristL, out Vector3 wristR, out Vector3 ankleL, out Vector3 ankleR)
        {
            var g = Fit.grip; var p = Fit.peg;
            wristL = BikeToWorld(new Vector3(-g.x, g.y, g.z - BikeRiderFit.WristBack)); wristR = BikeToWorld(new Vector3(g.x, g.y, g.z - BikeRiderFit.WristBack));
            ankleL = BikeToWorld(new Vector3(-p.x, p.y + BikeRiderFit.AnkleUp, p.z - BikeRiderFit.AnkleBack)); ankleR = BikeToWorld(new Vector3(p.x, p.y + BikeRiderFit.AnkleUp, p.z - BikeRiderFit.AnkleBack));
        }
        /// <summary>How far the wrist is from the grip it should hold, and the ankle from its peg, in metres (for tests).</summary>
        public float HandOffGrip(bool left) { if (!Riding || handL == null) return float.MaxValue; Holds(out var wl, out var wr, out _, out _); return Vector3.Distance(left ? handL.position : handR.position, left ? wl : wr); }
        public float FootOffPeg(bool left) { if (!Riding || ftL == null) return float.MaxValue; Holds(out _, out _, out var al, out var ar); return Vector3.Distance(left ? ftL.position : ftR.position, left ? al : ar); }

        void FindBones()
        {
            var a = motor.animator; if (a == null || !a.isHuman) return;
            Transform B(HumanBodyBones b) => a.GetBoneTransform(b);
            spine = B(HumanBodyBones.Spine); head = B(HumanBodyBones.Head); hips = B(HumanBodyBones.Hips);
            upL = B(HumanBodyBones.LeftUpperArm); loL = B(HumanBodyBones.LeftLowerArm); handL = B(HumanBodyBones.LeftHand);
            upR = B(HumanBodyBones.RightUpperArm); loR = B(HumanBodyBones.RightLowerArm); handR = B(HumanBodyBones.RightHand);
            thL = B(HumanBodyBones.LeftUpperLeg); shL = B(HumanBodyBones.LeftLowerLeg); ftL = B(HumanBodyBones.LeftFoot); toeL = B(HumanBodyBones.LeftToes);
            thR = B(HumanBodyBones.RightUpperLeg); shR = B(HumanBodyBones.RightLowerLeg); ftR = B(HumanBodyBones.RightFoot); toeR = B(HumanBodyBones.RightToes);
        }

        bool HaveRig => spine != null && hips != null && upL != null && loL != null && handL != null && upR != null && loR != null && handR != null
                        && thL != null && shL != null && ftL != null && thR != null && shR != null && ftR != null;

        /// <summary>Leans him over the bike from the waist, then puts both hands on the grips and both feet on the pegs.</summary>
        void PoseRider(Quaternion rot)
        {
            if (!HaveRig) return;
            var right = rot * Vector3.right; var fwd = rot * Vector3.forward; var up = rot * Vector3.up;
            Holds(out var wl, out var wr, out var al, out var ar);
            // the animator wrote the spine this frame (when it was culled the last tuck is still on it: do not compound)
            bool fresh = !haveLast || spine.localRotation != lastSpineLocal;
            if (fresh)
            {
                var sBase = spine.rotation; var hBase = head != null ? head.rotation : Quaternion.identity;
                if (!fitted && Time.time - mountedAt > 0.35f)
                {
                    // the least lean (and the least shuffle forward on the seat) from which both arms reach their grips
                    float lenL = Vector3.Distance(upL.position, loL.position) + Vector3.Distance(loL.position, handL.position);
                    float lenR = Vector3.Distance(upR.position, loR.position) + Vector3.Distance(loR.position, handR.position);
                    float bestT = Fit.maxTuck, bestS = 0.12f; bool found = false;
                    for (float s = 0f; s <= 0.121f && !found; s += 0.04f)
                        for (float t = Fit.baseTuck; t <= Fit.maxTuck + 0.01f && !found; t += 2f)
                        {
                            Lean(t, right, sBase, hBase);
                            var dz = fwd * (s - Forward);
                            if (Vector3.Distance(upL.position + dz, wl) <= ArmReach * lenL && Vector3.Distance(upR.position + dz, wr) <= ArmReach * lenR) { bestT = t; bestS = s; found = true; }
                        }
                    Tuck = bestT; Forward = bestS; fitted = true;
                    transform.position += fwd * (Forward - 0f);   // the first shift (it was 0 until now)
                    Debug.Log($"[VehicleUser] {Car.stats.id} fitted: tuck {Tuck:0} deg, forward {Forward:0.00} m, reach found {found}, arm lengths {lenL:0.00} {lenR:0.00}");
                }
                Lean(Tuck, right, sBase, hBase);
                lastSpineLocal = spine.localRotation; haveLast = true;
            }
            Holds(out wl, out wr, out al, out ar);
            Vector3 down = -up;
            TwoBone(upL, loL, handL, wl, -right * 0.5f + down * 0.8f - fwd * 0.2f);
            TwoBone(upR, loR, handR, wr, right * 0.5f + down * 0.8f - fwd * 0.2f);
            TwoBone(thL, shL, ftL, al, fwd - right * 0.3f + up * 0.1f);
            TwoBone(thR, shR, ftR, ar, fwd + right * 0.3f + up * 0.1f);
            // the ball of each foot on its peg: toes along the bike, a touch down
            var want = (fwd * 0.97f - up * 0.2f).normalized;
            if (toeL != null) ftL.rotation = Quaternion.FromToRotation(toeL.position - ftL.position, want) * ftL.rotation;
            if (toeR != null) ftR.rotation = Quaternion.FromToRotation(toeR.position - ftR.position, want) * ftR.rotation;
        }

        void Lean(float t, Vector3 right, Quaternion sBase, Quaternion hBase)
        {
            // bends him at the waist only: tipping the whole body hung his legs straight down past the pegs
            spine.rotation = Quaternion.AngleAxis(t, right) * sBase;
            // eyes up the road: the head keeps a quarter of the lean. hBase is where the head pointed before the spine
            // turned, so tipping it back from there by any share of the lean craned his face at the sky (CI frames of
            // main a7eb236: 27 degrees up on the sport bike).
            if (head != null) head.rotation = Quaternion.AngleAxis(t * 0.25f, right) * hBase;
        }

        /// <summary>Bends a limb (shoulder, elbow, hand or hip, knee, ankle) so its end lands on the target, with the middle joint
        /// toward the pole direction. A limb too short for the target stretches straight toward it.</summary>
        internal static void TwoBone(Transform root, Transform mid, Transform end, Vector3 target, Vector3 pole)
        {
            Vector3 a = root.position, b = mid.position, c = end.position;
            float l1 = (b - a).magnitude, l2 = (c - b).magnitude; if (l1 < 1e-4f || l2 < 1e-4f) return;
            Vector3 to = target - a; if (to.sqrMagnitude < 1e-6f) return;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.005f);
            Vector3 dir = to.normalized;
            float x = (l1 * l1 - l2 * l2 + d * d) / (2f * d), h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            Vector3 p = Vector3.ProjectOnPlane(pole, dir); if (p.sqrMagnitude < 1e-6f) p = Vector3.ProjectOnPlane(b - a, dir);
            p.Normalize();
            Vector3 newMid = a + dir * x + p * h;
            root.rotation = Quaternion.FromToRotation(b - a, newMid - a) * root.rotation;
            Vector3 m = mid.position;
            mid.rotation = Quaternion.FromToRotation(end.position - m, a + dir * d - m) * mid.rotation;
        }

        CarController wanted; int wantedFrame = -10;
        /// <summary>The job wants him in this one: when its body is in reach it is the one he gets in, whatever stands nearer.
        /// Called each frame it holds.</summary>
        public void Prefer(CarController c) { wanted = c; wantedFrame = Time.frameCount; }

        bool InReach(CarController c)
        {
            var b = c.GetComponent<BoxCollider>(); var p = b != null ? b.ClosestPoint(transform.position) : c.transform.position;
            p.y = transform.position.y; return (p - transform.position).sqrMagnitude < enterRange * enterRange;
        }

        /// <summary>The car he was in last: his to get back into at a taped scene, where the other cars are left alone.</summary>
        CarController last;

        public bool TryEnter()
        {
            // working a scene with the tape up: USE there is for the scene, and the only car it opens is the one he came in
            if (StreetEmpire.Game.CrimeScene.Working(transform.position)) { if (last == null || last.hasDriver || last.hauled || !InReach(last)) return false; wanted = last; wantedFrame = Time.frameCount; }
            CarController best = null; float bd = enterRange * enterRange;
            if (wanted != null && Time.frameCount - wantedFrame <= 2 && !wanted.hasDriver && !wanted.hauled && InReach(wanted)) best = wanted;
            else
            foreach (var c in FindObjectsByType<CarController>(FindObjectsSortMode.None))
            {
                if (c.hasDriver || c.hauled) continue;   // a car on the hook is not one to drive (it chased its own tail backwards)
                float d = (c.transform.position - transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = c; }
            }
            // no car that already drives in reach: take a parked one (ParkedCars swaps it for a car that drives)
            if (best == null) { var parked = ParkedCars.Nearest(transform.position, enterRange * 0.6f); if (parked != null) best = ParkedCars.Take(parked); }
            // nothing free: pull somebody out of the traffic
            if (best == null) { var theirs = StreetEmpire.Game.Carjack.Nearest(transform.position, enterRange); if (theirs != null && !StreetEmpire.Game.PlayingShift.IsCrew()) { StreetEmpire.Game.GameSession.Instance?.Say("You are on the job. Leave people in their cars.", 2f); return false; } if (theirs != null) best = StreetEmpire.Game.Carjack.Take(theirs, transform); }
            if (best == null) return false;
            best.SeatOnRoad();
            Car = best; Car.hasDriver = true;
            motor.enabled = false; cc.enabled = false;
            // in a car he is out of sight; on a motorcycle he is on show, seated with his hands out on the bars
            Riding = Car.bike; lean = Riding ? Car.GetComponent<BikeLean>() : null;
            Fit = BikeRiderFit.For(Car.stats != null ? Car.stats.id : null);
            Tuck = Riding ? Fit.baseTuck : 0f; Forward = 0f; fitted = false; haveLast = false; mountedAt = Time.time;
            if (Riding && spine == null) FindBones();
            open = OpenSeat.Is(Car) ? new OpenSeat(transform, motor.animator) : null;
            if (!Shown) foreach (var r in renderers) r.enabled = false;
            if (motor.animator != null) motor.animator.SetBool(RidingId, Shown);
            if (!Shown) StreetEmpire.Game.JobPose.On(motor).Door(true);
            // the camera backs off for a long vehicle
            var body = Car.GetComponent<BoxCollider>();
            SetCamera(Car.cameraTarget != null ? Car.cameraTarget : Car.transform, Riding ? bikeRadius : Mathf.Max(carRadius, body != null ? body.size.z * 0.95f + 1.9f : carRadius), CarPitch);
            return true;
        }

        public void Exit()
        {
            var car = Car; if (car == null) return;
            bool stepOut = !Riding && !car.bike;
            car.hasDriver = false; Car = null; last = car;
            Riding = false; open = null; Tuck = 0f; Forward = 0f; lean = null; if (motor.animator != null) motor.animator.SetBool(RidingId, false);
            var t = car.transform;
            car.SeatOnRoad();
            Vector3 pos = t.position - t.right * exitOffset;
            if (Blocked(pos)) pos = t.position + t.right * exitOffset;
            if (Blocked(pos)) pos = t.position - t.forward * (exitOffset + 0.6f);
            foreach (var r in renderers) r.enabled = true;
            motor.enabled = true;
            motor.Teleport(StreetEmpire.Vehicles.RoadGround.Stand(pos, car.transform), t.eulerAngles.y);
            if (stepOut) StreetEmpire.Game.JobPose.On(motor).Door(false);
            SetCamera(footCameraTarget, footRadius, CameraRig.FootPitch);
        }

        static bool Blocked(Vector3 p)
        {
            foreach (var c in Physics.OverlapSphere(p + Vector3.up, 0.5f, ~0, QueryTriggerInteraction.Ignore))
                if (c.GetComponentInParent<BuildingMarker>() != null || c.GetComponentInParent<CarController>() != null) return true;
            return false;
        }

        void SetCamera(Transform target, float radius, float pitch)
        {
            if (followCamera == null) return;
            followCamera.Follow = target; followCamera.LookAt = target;
            var orbit = followCamera.GetComponent<CinemachineOrbitalFollow>();
            if (orbit != null) { orbit.Radius = radius; orbit.VerticalAxis.Value = Mathf.Clamp(pitch, orbit.VerticalAxis.Range.x, orbit.VerticalAxis.Range.y); }
            var rig = followCamera.GetComponent<CameraRig>();
            if (rig != null) { rig.alignTo = Car != null ? Car.transform : null; rig.radius = radius; }
        }
    }
}
