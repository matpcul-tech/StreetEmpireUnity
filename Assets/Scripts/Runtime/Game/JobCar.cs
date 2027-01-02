// A car that drives itself around the town's streets for a job: the one you tail ("Shadow") and the one you stop
// ("Repo"). It keeps to the street center lines the session knows (a lane to the right of the line) and turns at some
// crossings, round a curve from its lane into the next one. At the last crossing it always turns, so it never goes on to
// the wall round the town (Matthew, Dec 30: "cars drive to the wall and then uturn", "weird wide turns"). No physics: it is a marked car to follow or ram, and the player's
// car treats it as solid (CarController).
using System.Linq;
using StreetEmpire.City;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class JobCar : MonoBehaviour
    {
        public float speed = 8f;
        public bool stopped;
        public Vector3 Position => alongZ ? new Vector3(line, 0, along) : new Vector3(along, 0, line);

        /// <summary>Traffic (TrafficFlow) keeps the rules of the road; a job's marked car does not.</summary>
        public bool obeyLights;
        /// <summary>A shift route moves this car itself. The street wander stays off.</summary>
        public bool routed;
        /// <summary>Somebody's car, there to be taken (traffic). A job's own car is not.</summary>
        public bool jackable;
        public float Speed => v;
        static Vector3 zone; static int zoneFrame = -10;
        /// <summary>The player is at work on foot here this frame: traffic waits for him.</summary>
        public static void WorkZone(Vector3 at) { zone = at; zoneFrame = Time.frameCount; }
        /// <summary>How long it has stood in front of a taped scene (TrafficFlow takes it away once nobody is looking).</summary>
        public float HeldByTape => heldT; float heldT;
        public static readonly System.Collections.Generic.List<JobCar> All = new();
        /// <summary>An emergency vehicle running with its lights on (the EMS rig): traffic near it pulls to the curb and waits.</summary>
        public static Transform Lights;
        public const float YieldMeters = 28f, CurbShift = 2.2f;
        /// <summary>Degrees per second traffic may yaw. Slow enough that a crossing turn is a swing, not a snap.</summary>
        public const float TurnRate = 95f;
        bool yielding;
        public bool Yielding => yielding;

        bool alongZ; int dir = 1; float line, along, slow, v, signAt = float.NaN, signT, waitT, pushT;
        const float Lane = 2.2f, StopNear = 11.5f, StopFar = 14.5f;
        static TrafficSignalCycle lights;

        /// <summary>A marked car on the street nearest to a point, wearing a parked sedan's body.</summary>
        public static JobCar Spawn(Vector3 at, float speed, PropBatch body = null)
        {
            var s = GameSession.Instance; if (s == null || s.streetX == null || s.streetX.Length == 0 || s.streetZ.Length == 0) return null;
            var go = new GameObject("Job car");
            Mesh mesh = null; Material[] mats = null; Mesh far = null; float lod1At = 15f;
            if (body != null && body.lod0 != null) { mesh = body.lod0; mats = body.materials; far = body.lod1; lod1At = body.lod1Distance; }
            var inst = mesh == null ? Object.FindFirstObjectByType<PropInstancer>() : null;
            if (inst != null && inst.batches != null)
            {
                PropBatch pick = null;
                foreach (var b in inst.batches)
                {
                    if (b == null || b.name == null || b.lod0 == null || !b.name.StartsWith("car-")) continue;
                    if (b.name.StartsWith("car-sedan")) { pick = b; break; }
                    if (pick == null && (b.name.StartsWith("car-coupe") || b.name.StartsWith("car-hatchback") || b.name.StartsWith("car-luxury"))) pick = b;
                }
                if (pick != null) { mesh = pick.lod0; mats = pick.materials; far = pick.lod1; lod1At = pick.lod1Distance; }
            }
            var box = go.AddComponent<BoxCollider>();
            if (mesh != null)
            {
                var model = new GameObject("Model"); model.transform.SetParent(go.transform, false);
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                // layer 3 like every other car: without it traffic missed the day fill
                var mr = model.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats; mr.renderingLayerMask |= 4u;
                StreetEmpire.Vehicles.CarLod.Attach(model, mesh, far, lod1At);
                box.center = mesh.bounds.center; box.size = mesh.bounds.size;
            }
            else
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(cube.GetComponent<Collider>());
                cube.transform.SetParent(go.transform, false); cube.transform.localPosition = new Vector3(0, 0.75f, 0); cube.transform.localScale = new Vector3(1.8f, 1.4f, 4.4f);
                box.center = new Vector3(0, 0.75f, 0); box.size = new Vector3(1.8f, 1.4f, 4.4f);
            }
            var car = go.AddComponent<JobCar>(); car.speed = speed;
            go.AddComponent<StreetEmpire.Vehicles.CarLamps>();
            float nx = Nearest(s.streetX, at.x), nz = Nearest(s.streetZ, at.z);
            car.alongZ = Mathf.Abs(at.x - nx) <= Mathf.Abs(at.z - nz);
            car.line = car.alongZ ? nx : nz; car.along = car.alongZ ? at.z : at.x;
            car.dir = Random.value < 0.5f ? 1 : -1; car.body = box.size.z;
            car.FaceTown(s); car.Place(true); Physics.SyncTransforms();
            // clear of every parked car, driven car and other traffic car: slid along its street until it is, or not made
            for (int tries = 0; tries < 8 && !Clear(go, box); tries++)
            {
                var span = car.alongZ ? s.spanZ : s.spanX; float lo = Mathf.Min(span.x, span.y) + 3f, hi = Mathf.Max(span.x, span.y) - 3f;
                car.along = Mathf.Clamp(car.along + (tries % 2 == 0 ? 1 : -1) * 6.5f * (1 + tries / 2), lo, hi);
                car.FaceTown(s); car.Place(true); Physics.SyncTransforms();
            }
            if (!Clear(go, box)) { Object.Destroy(go); return null; }
            return car;
        }

        /// <summary>True when the body box of a car touches no parked car, no driven car, no other traffic car and no building.</summary>
        public static bool Clear(GameObject self, BoxCollider box)
        {
            if (self == null || box == null) return true;
            var t = self.transform; var half = Vector3.Scale(box.size, t.lossyScale) * 0.48f;
            foreach (var h in Physics.OverlapBox(t.TransformPoint(box.center), half, t.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.transform.IsChildOf(t)) continue;
                var pm = h.GetComponent<PropMarker>();
                if (h.GetComponentInParent<StreetEmpire.Vehicles.CarController>() != null || h.GetComponentInParent<JobCar>() != null || (pm != null && pm.kind == "parked car")) return false;
                if (h.GetComponentInParent<BuildingMarker>() != null) return false;
            }
            return true;
        }

        /// <summary>With no crossing left in front (or the last one too close to turn at), it starts the other way.</summary>
        void FaceTown(GameSession s)
        {
            var cross = alongZ ? s.streetZ : s.streetX;
            if (!Next(cross, along, dir, out var c, out var d) || d < 11f && !Next(cross, c + dir * 0.5f, dir, out _, out _)) dir = -dir;
        }

        static float Nearest(float[] lines, float v) { float best = lines[0]; foreach (var l in lines) if (Mathf.Abs(l - v) < Mathf.Abs(best - v)) best = l; return best; }

        /// <summary>Rammed: it crawls for a moment.</summary>
        public void Bump() => slow = 1.6f;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            if (routed) return;
            var s = GameSession.Instance; if (s == null) return;
            float dt = Time.deltaTime; if (slow > 0) slow -= dt;
            float want = stopped ? 0f : speed * (slow > 0 ? 0.3f : 1f);
            // the next crossing: which way it goes there is settled on the way up to it, and it slows down for a corner
            float to = float.MaxValue; bool ahead = !turning && Next(alongZ ? s.streetZ : s.streetX, along, dir, out planNext, out to);
            if (ahead && to < DecideFrom && !Mathf.Approximately(planAt, planNext)) { planAt = planNext; plan = Choose(s, planNext, to); leftT = 0f; }
            if (ahead && !Mathf.Approximately(planAt, planNext)) plan = 0;
            if (turning || ahead && plan != 0 && to < CurveFrom(plan) + 8f) want = Mathf.Min(want, CornerSpeed(plan));
            if (obeyLights)
            {
                // traffic waits at lights and stop signs and behind whatever is in its lane, and eases on and off
                if (!stopped && (!turning && Held(s, dt) || Blocked(s, dt))) want = 0f;
                yielding = Lights != null && Lights.gameObject.activeInHierarchy && (Lights.position - transform.position).sqrMagnitude < YieldMeters * YieldMeters;
                if (yielding) want = 0f;
                v = Mathf.MoveTowards(v, want, (want < v ? 14f : 5f) * dt);
            }
            else v = stopped ? 0f : Mathf.MoveTowards(v, want, 30f * dt);
            if (v <= 0.001f) { if (!turning) Place(false); return; }
            if (turning) { Curve(v * dt); Touch(); return; }
            along += dir * v * dt;
            // round the corner it picked, once it is where that curve begins
            if (ahead && plan != 0 && (planAt - along) * dir <= CurveFrom(plan)) { Begin(); Curve(0f); }
            else
            {
                // only a car set down past the last crossing gets here
                var span = alongZ ? s.spanZ : s.spanX; float lo = Mathf.Min(span.x, span.y) + 3f, hi = Mathf.Max(span.x, span.y) - 3f;
                if (along > hi || along < lo) { dir = -dir; along = Mathf.Clamp(along, lo, hi); }
                Place(false);
            }
            Touch();
        }

        void Touch()
        {
            // the same contact as a driven car: a person is thrown clear instead of riding the bumper
            var box = GetComponent<BoxCollider>();
            if (box != null && v > 0.45f) VehicleHit.Strike(box, transform.position, transform.rotation, v, transform.forward, gameObject, false);
        }

        /// <summary>Stopped short of the next crossing: a light that is not green for this street, or a stop sign's pause.</summary>
        bool Held(GameSession s, float dt)
        {
            var cross = alongZ ? s.streetZ : s.streetX; var own = alongZ ? s.streetX : s.streetZ;
            float c = 0f, d = float.MaxValue;
            foreach (var x in cross) { float dx = (x - along) * dir; if (dx > 0f && dx < d) { d = dx; c = x; } }
            if (d < StopNear || d > StopFar) return false;
            // lights hang over the crossings inside the town; the ones round its edge have stop signs (PropBuilder)
            bool Inner(float[] lines, float val) => Mathf.Abs(val - lines.Min()) > 1f && Mathf.Abs(val - lines.Max()) > 1f;
            if (lights == null) lights = Object.FindFirstObjectByType<TrafficSignalCycle>();
            if (lights != null && Inner(cross, c) && Inner(own, line)) { if (lights.Phase(Time.time) != (alongZ ? 0 : 3)) return true; }
            else
            {
                if (!Mathf.Approximately(signAt, c)) { signAt = c; signT = 1.2f; }
                if (signT > 0f) { signT -= dt; return true; }
            }
            // across the other lane only when nobody is coming in it, but not for ever
            if (plan < 0 && leftT < 5f && Oncoming(c)) { leftT += dt; return true; }
            return false;
        }

        bool Oncoming(float c)
        {
            foreach (var o in All)
            {
                if (o == this || o.turning || o.alongZ != alongZ || o.dir == dir || !Mathf.Approximately(o.line, line) || o.v < 1f) continue;
                float past = (o.along - c) * dir; if (past > -4f && past < 24f) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- corners

        /// <summary>How tight the two curves are (m), and how far before a crossing it makes up its mind.</summary>
        public const float RightRadius = 5f, LeftRadius = 7.5f; const float DecideFrom = 24f;
        int plan; float planAt = float.NaN, planNext, leftT; bool turning; float turnS, turnR, turnTo; Vector3 turnFrom, turnH, turnSide, turnOff; bool turnHalf; int turnDir; float body = 4.5f;
        /// <summary>Going round a corner.</summary>
        public bool Turning => turning;

        // a bus swings wider than a car
        float Radius(int side) => (side > 0 ? RightRadius : LeftRadius) + (body > 7f ? 1.8f : 0f);
        /// <summary>How far before the middle of the crossing the curve begins, so that it comes out in the lane of the other street.</summary>
        float CurveFrom(int side) => Radius(side) + side * Lane;
        float CornerSpeed(int side) => Mathf.Clamp(speed * 0.55f, 4f, 7.5f) + (side < 0 ? 1.5f : 0f);

        /// <summary>The nearest crossing in front, and how far off it is.</summary>
        static bool Next(float[] lines, float from, int dir, out float at, out float d)
        {
            at = 0f; d = float.MaxValue; foreach (var x in lines) { float dx = (x - from) * dir; if (dx > 0f && dx < d) { d = dx; at = x; } }
            return d < float.MaxValue;
        }

        Vector3 Heading => alongZ ? new Vector3(0, 0, dir) : new Vector3(dir, 0, 0);
        /// <summary>Which way along the other street a turn to this side goes.</summary>
        int After(int side) => alongZ ? dir * side : -dir * side;

        /// <summary>1 right, -1 left, 0 straight on: only onto streets that go on to another crossing, never out to the edge.</summary>
        int Choose(GameSession s, float c, float to)
        {
            var cross = alongZ ? s.streetZ : s.streetX; var own = alongZ ? s.streetX : s.streetZ;
            bool on = Next(cross, c + dir * 0.5f, dir, out _, out _), r = Next(own, line + After(1) * 0.5f, After(1), out _, out _), l = Next(own, line + After(-1) * 0.5f, After(-1), out _, out _);
            if (on && (to < CurveFrom(1) || Random.value >= 0.4f)) return 0;
            if (r && l) return Random.value < 0.5f ? 1 : -1;
            return r ? 1 : l ? -1 : 0;
        }

        void Begin()
        {
            turning = true; turnHalf = false; turnS = 0f; turnR = Radius(plan); turnTo = planAt; turnH = Heading; var right = Vector3.Cross(Vector3.up, turnH); turnSide = right * plan; turnDir = After(plan);
            float a = planAt - dir * CurveFrom(plan); turnFrom = (alongZ ? new Vector3(line, 0f, a) : new Vector3(a, 0f, line)) + right * Lane;
            // wherever it really was (over at the curb, a step past), it eases onto the curve
            turnOff = transform.position - turnFrom; turnOff.y = 0f;
        }

        /// <summary>On along the curve: a quarter circle from one lane to the other, the nose always the way it is going.</summary>
        void Curve(float step)
        {
            turnS += step; float a = Mathf.Min(turnS / turnR, Mathf.PI * 0.5f), done = a / (Mathf.PI * 0.5f);
            var p = turnFrom + turnH * (turnR * Mathf.Sin(a)) + turnSide * (turnR * (1f - Mathf.Cos(a)));
            if (!turnHalf && done >= 0.5f) { turnHalf = true; alongZ = !alongZ; line = turnTo; dir = turnDir; }
            along = alongZ ? p.z : p.x;
            var q = p + turnOff * (1f - Mathf.SmoothStep(0f, 1f, done)); q.y = StreetEmpire.Vehicles.RoadGround.Height(new Vector3(q.x, transform.position.y, q.z), transform);
            var nose = turnH * Mathf.Cos(a) + turnSide * Mathf.Sin(a); transform.SetPositionAndRotation(q, Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(nose), 200f * Time.deltaTime));
            if (done >= 1f) { turning = false; plan = 0; planAt = float.NaN; signAt = float.NaN; }
        }

        /// <summary>Something in the lane just ahead: another marked or traffic car, or the player. It will not wait for ever.</summary>
        bool Blocked(GameSession s, float dt)
        {
            Vector3 h = turning ? transform.forward : Heading, right = Vector3.Cross(Vector3.up, h), at = transform.position;
            bool Ahead(Vector3 q, float reach) { var rel = q - at; float f = Vector3.Dot(rel, h); return f > 0.5f && f < reach && Mathf.Abs(Vector3.Dot(rel, right)) < 2.1f; }
            // a taped scene in the road, and a person standing there: it waits as long as it takes, and is never pushed through
            bool tape = false; foreach (var c in CrimeScene.All) { var rel = c.Center - at; float f = Vector3.Dot(rel, h); if (f > 0f && f < SceneSetup.TapeRadius + 8f && Mathf.Abs(Vector3.Dot(rel, right)) < SceneSetup.TapeRadius + 1.2f) { tape = true; break; } }
            // and somebody working in the road, on a patient or a wreck
            if (!tape && Time.frameCount - zoneFrame <= 2) { var rel = zone - at; float f = Vector3.Dot(rel, h); tape = f > 0f && f < 12f && Mathf.Abs(Vector3.Dot(rel, right)) < 3.2f; }
            heldT = tape ? heldT + dt : 0f; if (tape) return true;
            if (s.player != null && s.player.enabled && Ahead(s.player.transform.position, 8f)) { waitT = 0f; pushT = 0f; return true; }
            if (pushT > 0f) { pushT -= dt; return false; }
            bool hit = s.player != null && Ahead(s.player.transform.position, 8f);
            for (int i = 0; i < All.Count && !hit; i++) if (All[i] != this && Ahead(All[i].transform.position, 9f)) hit = true;
            if (!hit) { waitT = 0f; return false; }
            waitT += dt; if (waitT > 6f) { waitT = 0f; pushT = 2.5f; return false; }
            return true;
        }

        void Place(bool snap)
        {
            // heading, and a lane to the right of the center line
            Vector3 h = alongZ ? new Vector3(0, 0, dir) : new Vector3(dir, 0, 0);
            Vector3 right = Vector3.Cross(Vector3.up, h);
            // the body glides to its lane, so a turn at a crossing is a swing and not a jump
            var to = Position + right * (Lane + (yielding ? CurbShift : 0f));
            to.y = StreetEmpire.Vehicles.RoadGround.Height(to, transform);
            transform.position = snap ? to : Vector3.MoveTowards(transform.position, to, Mathf.Max(v, 3f) * 1.8f * Time.deltaTime);
            var want = Quaternion.LookRotation(h);
            // 240 deg/s read as a snap when traffic swung round a crossing to miss the player
            transform.rotation = snap ? want : Quaternion.RotateTowards(transform.rotation, want, TurnRate * Time.deltaTime);
        }
    }
}
