// A drivable car: CarPhysics (the JS driving model) plus building and car collisions and ground following.
using System.Text.RegularExpressions;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Player;
using StreetEmpire.Sim;
using StreetEmpire.Sim.Data;
using UnityEngine;

namespace StreetEmpire.Vehicles
{
    [RequireComponent(typeof(BoxCollider))]
    public class CarController : MonoBehaviour
    {
        public VehicleData stats = new VehicleData { id = "sedan", maxSpeed = 28, accel = 16, hp = CarPhysics.SedanHp, wheelbase = 2.7f };
        public Transform cameraTarget;
        public float hp;
        public bool hasDriver;
        /// <summary>A motorcycle: its rider sits in the open (VehicleUser) and it leans into turns (BikeLean).</summary>
        public bool bike;
        /// <summary>On the tow truck's hitch: this body follows the truck and does not drive itself.</summary>
        public bool hauled;
        /// <summary>How fast it is pulled along then, for its back wheels.</summary>
        [System.NonSerialized] public float rolling;

        // scripted input for tests; null means read the player's controls while someone drives
        public float? scriptThrottle, scriptSteer;
        public bool scriptHandbrake;
        // AI drivers (police cruisers) set these every frame instead
        public bool aiDriven; public float aiThrottle, aiSteer;

        public readonly CarState state = new CarState();
        float nextHurt;
        public float Speed => state.v;
        /// <summary>Put the car somewhere, stopped (tests, and anything that has to set a car down).</summary>
        public void Place(Vector3 at, float yawDegrees)
        {
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yawDegrees, 0f));
            state.x = at.x; state.z = at.z; state.yaw = yawDegrees * Mathf.Deg2Rad; state.heading = state.yaw; state.v = 0f; state.steer = 0f; state.slip = 0f;
            SeatOnRoad();
        }
        /// <summary>Drop the body onto the walkable surface under it. Used on enter, exit, spawn and recovery.</summary>
        public void SeatOnRoad()
        {
            float y = RoadGround.Height(transform.position, transform);
            var p = transform.position; p.y = y;
            transform.position = p;
            state.x = p.x; state.z = p.z;
        }
        /// <summary>Slowing with the pedal or the handbrake: the tail lamps brighten (CarFx).</summary>
        public bool Braking { get; private set; }
        /// <summary>Out of hp: the engine is dead. Only the player's cars wreck; a cruiser keeps coming.</summary>
        public bool Wrecked => hp <= 0f && !aiDriven;

        BoxCollider box;
        Transform[] wheels;
        static readonly Regex Wheel = new Regex(@"^(?!.*steer)(?=.*(?:^|[^a-z])(wheel|tire|tyre|rim))", RegexOptions.IgnoreCase);
        readonly Collider[] hits = new Collider[32];
        readonly RaycastHit[] castHits = new RaycastHit[16];

        void Awake()
        {
            box = GetComponent<BoxCollider>();
            if (stats != null) stats.hp = CarPhysics.MigratedHp(stats.hp);
            hp = stats.hp;
            state.x = transform.position.x; state.z = transform.position.z; state.yaw = transform.eulerAngles.y * Mathf.Deg2Rad;
            var all = GetComponentsInChildren<Transform>();
            wheels = System.Array.FindAll(all, t => t != transform && Wheel.IsMatch(t.name) && t.GetComponentInChildren<Renderer>() != null);
            if (GetComponent<CarFx>() == null) gameObject.AddComponent<CarFx>();
        }

        /// <summary>Where its wheels are: the front and back axle along it, half the width between the front ones, and their size.</summary>
        public void Axles(out float front, out float rear, out float half, out float radius)
        {
            var b = box != null ? box : GetComponent<BoxCollider>(); front = b.center.z + b.size.z * 0.29f; rear = b.center.z - b.size.z * 0.29f; half = b.size.x * 0.42f; radius = 0.34f; if (wheels == null || wheels.Length < 2) return;
            float hi = -1e6f, lo = 1e6f; foreach (var w in wheels) { float z = transform.InverseTransformPoint(w.position).z; hi = Mathf.Max(hi, z); lo = Mathf.Min(lo, z); }
            if (hi - lo < 1f) return; front = hi; rear = lo; foreach (var w in wheels) { var p = transform.InverseTransformPoint(w.position); if (p.z > hi - 0.3f && Mathf.Abs(p.x) > 0.3f) { half = Mathf.Abs(p.x); if (p.y > 0.2f && p.y < 0.8f) radius = p.y; } }
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float throttle = 0, steer = 0; bool hb = false;
            if (hasDriver)
            {
                // a job shot has the camera: the car stays put until the shot gives the sticks back
                if (JobCutscene.Blocking || OpeningVideo.Blocking) { throttle = 0f; steer = 0f; hb = false; }
                else
                {
                    var c = PlayerControls.Instance;
                    var m = c.Move;
                    throttle = scriptThrottle ?? Throttle(m.y, c.Gas, c.Reverse, PlayerControls.TouchPedals); steer = scriptSteer ?? m.x; hb = scriptHandbrake || c.Sprint;
                }
            }
            else if (aiDriven) { throttle = aiThrottle; steer = aiSteer; }
            if (Wrecked) throttle = 0f;
            if (hauled)
            {
                state.x = transform.position.x; state.z = transform.position.z;
                state.yaw = transform.eulerAngles.y * Mathf.Deg2Rad; state.heading = state.yaw; state.v = 0f;
                // the wheel arm has it (TowHitch): its nose is up, and only its back wheels turn
                foreach (var w in wheels) if (transform.InverseTransformPoint(w.position).z < 0f) w.Rotate(rolling / 0.34f * Mathf.Rad2Deg * dt, 0, 0, Space.Self);
                return;
            }
            Braking = hb || (throttle < -0.1f && state.v > 0.5f) || (throttle > 0.1f && state.v < -0.5f);
            CarPhysics.Drive(state, stats, throttle, steer, hb, dt);
            Collide();
            float y = RoadGround.Height(new Vector3(state.x, transform.position.y, state.z), transform);
            if (transform.position.y < y - RoadGround.RecoverBelow) y = RoadGround.Height(new Vector3(state.x, y, state.z), transform);
            transform.SetPositionAndRotation(new Vector3(state.x, y, state.z), Quaternion.Euler(0, state.yaw * Mathf.Rad2Deg, 0));
            foreach (var w in wheels) w.Rotate(state.v / 0.34f * Mathf.Rad2Deg * dt, 0, 0, Space.Self);
        }

        /// <summary>Pedals win over the stick. On a phone the stick only steers, so a thumb that drifts up or
        /// down while turning does not speed up, brake or back the car up. REV brakes first, then reverses.</summary>
        public static float Throttle(float stickY, bool gas, bool reverse, bool pedalsOnly)
        {
            if (gas || reverse || pedalsOnly) return (gas ? 1f : 0f) - (reverse ? 1f : 0f);
            return stickY;
        }

        void Collide()
        {
            var rot = Quaternion.Euler(0, state.yaw * Mathf.Rad2Deg, 0);
            var oldPos = transform.position;
            var pos = new Vector3(state.x, oldPos.y, state.z);
            // a fence is a few centimeters thick and a lamp post is thinner than one step at speed, so the
            // overlap at the end of the step misses them. Sweep the body from where it was.
            bool bumped = SweepSolids(oldPos, pos, rot);
            pos = new Vector3(state.x, oldPos.y, state.z);
            for (int pass = 0; pass < 3; pass++) ResolveOverlap(ref pos, rot, pass == 0 && !bumped);
            float face = state.v >= 0f ? state.heading : state.heading + Mathf.PI;
            var heading = new Vector3(Mathf.Sin(face), 0f, Mathf.Cos(face));
            VehicleHit.Strike(box, pos, rot, state.v, heading, gameObject, hasDriver && !aiDriven);
        }

        /// <summary>Buildings, other cars, and street props (fences, lamps, poles, signs, hydrants and the rest
        /// of what PropBuilder gives a collider). People are not walls: VehicleHit throws them clear.
        /// Parked cars stay solid only for a car the player drives. A cruiser held at a curb never reaches them.</summary>
        bool BlocksCar(Collider other)
        {
            if (other == null || other == box || other.transform.IsChildOf(transform)) return false;
            if (other is CharacterController) return false;
            if (other.GetComponentInParent<NpcBody>() != null) return false;
            if (other.GetComponentInParent<BuildingMarker>() != null || other.GetComponentInParent<TownEdge>() != null) return true;
            // the car on his own hook does not stop him backing up
            var car = other.GetComponentInParent<CarController>(); if (car != null) return !(car.hauled && hasDriver && !aiDriven);
            if (!aiDriven && other.GetComponentInParent<JobCar>() != null) return true;
            var prop = other.GetComponentInParent<PropMarker>();
            if (prop == null) return false;
            if (prop.kind == "parked car") return !aiDriven;
            return true;
        }

        bool SweepSolids(Vector3 oldPos, Vector3 pos, Quaternion rot)
        {
            var delta = new Vector3(pos.x - oldPos.x, 0f, pos.z - oldPos.z);
            float dist = delta.magnitude;
            if (dist < 1e-4f) return false;
            var dir = delta / dist;
            // a thin plate just past the leading face, then swept by this step. It sits outside this
            // body, so the cast does not start inside its own collider, and it stays clear of the road slab.
            Vector3 half = box.size * 0.5f;
            var ax = rot * Vector3.right; var az = rot * Vector3.forward;
            float support = Mathf.Abs(Vector3.Dot(ax, dir)) * half.x + Mathf.Abs(Vector3.Dot(az, dir)) * half.z;
            bool lateral = Mathf.Abs(Vector3.Dot(dir, az)) < 0.55f;
            var castHalf = lateral
                ? new Vector3(0.06f, Mathf.Max(0.28f, half.y - 0.18f), half.z * 0.98f)
                : new Vector3(half.x * 0.98f, Mathf.Max(0.28f, half.y - 0.18f), 0.06f);
            float castSupport = Mathf.Abs(Vector3.Dot(ax, dir)) * castHalf.x + Mathf.Abs(Vector3.Dot(az, dir)) * castHalf.z;
            var origin = oldPos + rot * box.center + dir * (support + castSupport + 0.03f) + Vector3.up * 0.2f;
            int n = Physics.BoxCastNonAlloc(origin, castHalf, dir, castHits, rot, dist + 0.05f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; int pick = -1;
            for (int i = 0; i < n; i++)
            {
                var h = castHits[i];
                if (!BlocksCar(h.collider) || h.normal.y > 0.65f) continue;
                if (h.distance < best) { best = h.distance; pick = i; }
            }
            if (pick < 0) return false;
            var hit = castHits[pick];
            float stop = Mathf.Max(0f, hit.distance - 0.04f);
            state.x = oldPos.x + dir.x * stop;
            state.z = oldPos.z + dir.z * stop;
            var nrm = hit.normal; nrm.y = 0f;
            if (nrm.sqrMagnitude < 1e-6f) nrm = -dir; else nrm.Normalize();
            float was = state.v;
            ApplyImpact(nrm.x, nrm.z);
            if (Mathf.Abs(was) > 2.5f) CombatFx.Bump(hit.point);
            return true;
        }

        void ResolveOverlap(ref Vector3 pos, Quaternion rot, bool damage)
        {
            var center = pos + rot * box.center;
            int n = Physics.OverlapBoxNonAlloc(center, box.size * 0.5f, hits, rot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var other = hits[i];
                if (!BlocksCar(other)) continue;
                if (Physics.ComputePenetration(box, pos, rot, other, other.transform.position, other.transform.rotation, out var dir, out var dist))
                {
                    dir.y = 0; if (dir.sqrMagnitude < 1e-6f) continue; dir.Normalize();
                    state.x += dir.x * (dist + 0.02f); state.z += dir.z * (dist + 0.02f);
                    pos = new Vector3(state.x, pos.y, state.z);
                    if (damage) ApplyImpact(dir.x, dir.z);
                }
            }
        }

        /// <summary>One crash charges the body once. A body left inside a wall used to pay HitWall on every physics step.</summary>
        void ApplyImpact(float nx, float nz)
        {
            float dmg = CarPhysics.HitWall(state, nx, nz);
            if (dmg <= 0f || Time.fixedTime < nextHurt) return;
            nextHurt = Time.fixedTime + CarPhysics.HurtGap;
            float was = hp;
            hp -= dmg;
            // the hit that makes it a wreck is a crash the city hears about (tow, report)
            if (stats != null && was > stats.hp * StreetEmpire.Sim.Jobs.WreckRule.Damaged && hp <= stats.hp * StreetEmpire.Sim.Jobs.WreckRule.Damaged)
                IncidentFeed.Report(StreetEmpire.Sim.Jobs.IncidentKind.Crash, transform.position, false);
        }

    }
}
