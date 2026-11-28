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
    public class VehicleUser : MonoBehaviour
    {
        public float enterRange = 5f, exitOffset = 2.4f;
        public CinemachineCamera followCamera;
        public Transform footCameraTarget;
        public float footRadius = CameraRig.FootRadius, carRadius = 8.5f;

        public CarController Car { get; private set; }
        /// <summary>On a motorcycle: seated in the open, not hidden inside.</summary>
        public bool Riding { get; private set; }
        /// <summary>Where his feet-level root sits on a bike, from the bike's own origin on the road (the seated clip
        /// drops his hips to chair height, so the root rides above the ground), and the camera distance.</summary>
        public Vector3 bikeSeat = new Vector3(0f, 0.3f, -0.14f);   // first photos: at -0.3 he sat on the tail, short of the bars
        /// <summary>How far he tips forward from the seat on a sport bike, in degrees, and how far forward of bikeSeat
        /// he sits there. The seated clip is a car driver's: upright with the arms straight out, which on the sport bike
        /// left him on the tail with his hands a forearm short of the bars (phone, build 001608c).</summary>
        public float sportTuck = 24f, sportForward = 0.28f;
        /// <summary>The same for the cruiser and the dirt bike. On the cruiser he sat back on the rear fender, upright,
        /// with his hands a forearm short of the bars (phone, build 4d5af48: "the rider is not leaned in with hands on
        /// the bars"): a little lean, and the seat well forward.</summary>
        public float cruiserTuck = 9f, cruiserForward = 0.26f, dirtTuck = 13f, dirtForward = 0.2f;
        /// <summary>How far forward of bikeSeat he sits on the bike he is riding.</summary>
        public float Forward { get; private set; }
        Transform tuckSpine, tuckHead; Quaternion tuckedSpine; bool tucked;
        /// <summary>The forward tip in use on the bike he is riding.</summary>
        public float Tuck { get; private set; }
        public float bikeRadius = 5.4f;
        public static readonly int RidingId = Animator.StringToHash("Riding");
        BikeLean lean;
        public bool scriptUse;

        PlayerMotor motor; CharacterController cc; Renderer[] renderers;

        void Awake() { motor = GetComponent<PlayerMotor>(); cc = GetComponent<CharacterController>(); renderers = GetComponentsInChildren<Renderer>(); }

        void Update()
        {
            bool scripted = scriptUse;
            bool use = scriptUse || PlayerControls.Instance.UsePressed; scriptUse = false;
            if (!use) return;
            // beside a contact with a job to give, Use talks to them
            if (Car == null && !scripted && StreetEmpire.Game.MissionRunner.TalkNear(transform.position)) return;
            if (Car != null) Exit(); else TryEnter();
        }

        void LateUpdate()
        {
            if (Car == null) return;
            if (Riding)
            {
                // in the saddle, leaning with the bike about the line its tyres stand on
                var ct = Car.transform; var roll = Quaternion.Euler(0f, 0f, lean != null ? lean.Roll : 0f);
                var seat = bikeSeat + Vector3.forward * Forward;
                transform.SetPositionAndRotation(ct.position + ct.rotation * (roll * seat), ct.rotation * roll);
                // the tuck bends him at the waist only: tipping the whole body hung his legs straight down past the pegs
                if (Tuck > 0f && tuckSpine != null && !(tucked && tuckSpine.localRotation == tuckedSpine))
                {
                    tuckSpine.rotation = Quaternion.AngleAxis(Tuck, transform.right) * tuckSpine.rotation;
                    if (tuckHead != null) tuckHead.rotation = Quaternion.AngleAxis(-Tuck * 0.6f, transform.right) * tuckHead.rotation;   // eyes up the road
                    tuckedSpine = tuckSpine.localRotation; tucked = true;
                }
            }
            else transform.SetPositionAndRotation(Car.transform.position, Car.transform.rotation);
        }

        public bool TryEnter()
        {
            CarController best = null; float bd = enterRange * enterRange;
            foreach (var c in FindObjectsByType<CarController>(FindObjectsSortMode.None))
            {
                if (c.hasDriver) continue;
                float d = (c.transform.position - transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = c; }
            }
            // no car that already drives in reach: take a parked one (ParkedCars swaps it for a car that drives)
            if (best == null) { var parked = ParkedCars.Nearest(transform.position, enterRange * 0.6f); if (parked != null) best = ParkedCars.Take(parked); }
            // nothing free: pull somebody out of the traffic
            if (best == null) { var theirs = StreetEmpire.Game.Carjack.Nearest(transform.position, enterRange); if (theirs != null) best = StreetEmpire.Game.Carjack.Take(theirs, transform); }
            if (best == null) return false;
            Car = best; Car.hasDriver = true;
            motor.enabled = false; cc.enabled = false;
            // in a car he is out of sight; on a motorcycle he is on show, seated with his hands out on the bars
            Riding = Car.bike; lean = Riding ? Car.GetComponent<BikeLean>() : null;
            string bikeKind = Riding && Car.stats != null ? Car.stats.id : null;
            Tuck = bikeKind == "sport-bike" ? sportTuck : bikeKind == "cruiser" ? cruiserTuck : bikeKind == "dirt-bike" ? dirtTuck : 0f;
            Forward = bikeKind == "sport-bike" ? sportForward : bikeKind == "cruiser" ? cruiserForward : bikeKind == "dirt-bike" ? dirtForward : 0f;
            tucked = false;
            if (Tuck > 0f && tuckSpine == null && motor.animator != null && motor.animator.isHuman)
            { tuckSpine = motor.animator.GetBoneTransform(HumanBodyBones.Spine); tuckHead = motor.animator.GetBoneTransform(HumanBodyBones.Head); }
            if (!Riding) foreach (var r in renderers) r.enabled = false;
            if (motor.animator != null) motor.animator.SetBool(RidingId, Riding);
            // the camera backs off for a long vehicle
            var body = Car.GetComponent<BoxCollider>();
            SetCamera(Car.cameraTarget != null ? Car.cameraTarget : Car.transform, Riding ? bikeRadius : Mathf.Max(carRadius, body != null ? body.size.z * 1.25f + 2f : carRadius));
            return true;
        }

        public void Exit()
        {
            var car = Car; if (car == null) return;
            car.hasDriver = false; Car = null;
            Riding = false; Tuck = 0f; Forward = 0f; lean = null; if (motor.animator != null) motor.animator.SetBool(RidingId, false);
            var t = car.transform;
            Vector3 pos = t.position - t.right * exitOffset;
            if (Blocked(pos)) pos = t.position + t.right * exitOffset;
            foreach (var r in renderers) r.enabled = true;
            motor.enabled = true;
            motor.Teleport(pos + Vector3.up * 0.1f, t.eulerAngles.y);
            SetCamera(footCameraTarget, footRadius);
        }

        static bool Blocked(Vector3 p)
        {
            foreach (var c in Physics.OverlapSphere(p + Vector3.up, 0.5f, ~0, QueryTriggerInteraction.Ignore))
                if (c.GetComponent<BuildingMarker>() != null || c.GetComponentInParent<CarController>() != null) return true;
            return false;
        }

        void SetCamera(Transform target, float radius)
        {
            if (followCamera == null) return;
            followCamera.Follow = target; followCamera.LookAt = target;
            var orbit = followCamera.GetComponent<CinemachineOrbitalFollow>();
            if (orbit != null) orbit.Radius = radius;
            var rig = followCamera.GetComponent<CameraRig>();
            if (rig != null) { rig.alignTo = Car != null ? Car.transform : null; rig.radius = radius; }
        }
    }
}
