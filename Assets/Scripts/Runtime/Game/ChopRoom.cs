// The inside of the chop shop, for real (Matthew, Dec 27: "an in-game play version that shows the mechanic character in
// the chop shop cutting the car down"). A garage built here out of plain shapes under the town, the very car he brought
// in cut into its parts (CarCut), and the mechanic himself in the body he wears, with a grinder. He walks round the car
// on the stick; Use runs the cut along the part's edge, and Use from across the room walks him to the next one. A part
// that is free drops off and goes to the wall, and what is under it shows: seats, dash, engine.
// The player's own body stays at the shop door in town, so nobody else sees him vanish: this one is a copy of it.
using System.Collections.Generic;
using StreetEmpire.City;
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(970)]
    public partial class ChopRoom : MonoBehaviour
    {
        /// <summary>How far under the street the shop is, and how high the car stands on its jacks.</summary>
        public const float Depth = 45f, Lift = 0.3f;
        public const float RollSeconds = 1.8f, Reach = 0.6f, Walk = 2.4f, WallHeight = 3.7f;

        /// <summary>The car is in and up on its jacks: he can work.</summary>
        public bool RolledIn => age >= RollSeconds;
        /// <summary>The part he is at or on his way to, -1 for none.</summary>
        public int Part { get; private set; } = -1;
        /// <summary>He stands at that part, so the cut runs.</summary>
        public bool Ready { get; private set; }
        public bool Finished { get; private set; }
        public CarCut Car { get; private set; }
        public Animator Mechanic => anim;
        public Vector3 MechanicAt => man != null ? man.localPosition : Vector3.zero;
        /// <summary>The end of the tool, and where it should be on the car (tests read them).</summary>
        public Vector3 CutPoint { get; private set; }
        public Vector3 ToolTip => tool != null ? tool.position + tool.forward * ToolLength : Vector3.zero;
        public bool Cutting { get; private set; }

        const float ToolLength = 0.3f;
        const int L = CarCut.LeftDoor, R = CarCut.RightDoor, H = CarCut.Hood, W = CarCut.Wheels;

        sealed class Loose { public Transform t; public Vector3 from, to; public Quaternion turn; public float at; public Vector3 pop; }

        readonly List<Object> made = new List<Object>();
        readonly List<Loose> loose = new List<Loose>();
        readonly List<Transform>[] pieces = { new List<Transform>(), new List<Transform>(), new List<Transform>(), new List<Transform>() };
        readonly bool[] off = new bool[4];
        // the wheels come off one at a time: which are gone, and the one he is at
        readonly List<bool> wheelOff = new List<bool>(); int wheel, wheelsGone;
        readonly List<Transform> jacks = new List<Transform>();
        /// <summary>How many wheels are on the stack.</summary>
        public int WheelsOff => wheelsGone;
        readonly Dictionary<Material, Material> twoSided = new Dictionary<Material, Material>();
        Transform car, man, door, tool, disc, engine;
        Animator anim; UprightBody upright;
        LineRenderer seam; Light arc;
        float halfX, halfZ, a, front, back, age, hold, nextSpark, speed, weight, doneAt = -1f, doorHeight;
        bool wantWork; Vector2 stick;

        // ---------------------------------------------------------------- open and close

        /// <summary>Build the shop round this car. Null when the car's mesh cannot be read (the caller goes on without it).</summary>
        public static ChopRoom Open(CarController source, PlayerMotor player)
        {
            if (source == null || player == null) return null;
            var cut = CarCut.From(source.transform);
            if (cut == null) { Debug.LogWarning("[ChopRoom] the car mesh cannot be read"); return null; }
            var go = new GameObject("Chop Shop Room");
            go.transform.position = new Vector3(source.transform.position.x, -Depth, source.transform.position.z);
            var room = go.AddComponent<ChopRoom>();
            room.Build(cut, source, player);
            Debug.Log($"[ChopRoom] open, {cut.Pieces.Count} pieces");
            return room;
        }

        public void Close() { Restore(); if (gameObject != null) Destroy(gameObject); }

        void OnDestroy()
        {
            Restore();
            foreach (var o in made) if (o != null) Destroy(o);
            if (Car != null) foreach (var p in Car.Pieces) if (p.Mesh != null) Destroy(p.Mesh);
        }

        void Build(CarCut cut, CarController source, PlayerMotor player)
        {
            Car = cut;
            a = cut.Half * 0.87f; front = cut.Front; back = cut.Back;
            halfX = Mathf.Max(4.7f, cut.Half + 3.7f); halfZ = Mathf.Max(5.6f, (front - back) * 0.5f + 3.2f);
            if (!BuildPlateShop()) BuildShop();
            BuildCar();
            BuildMan(player);
            if (Plated) PlateShadows();
            BuildTool();
            TakeCamera();
            Step(0f, Vector2.zero, false, 0f, null, 0);
        }

        // ---------------------------------------------------------------- each frame

        /// <summary>One frame of play: the stick, whether he is working, how far the cut is (0 to 1) and which parts are off.</summary>
        public void Step(float dt, Vector2 move, bool working, float progress, bool[] done, int wheels)
        {
            stick = move; wantWork = working && !Finished; hold = Mathf.Clamp01(progress);
            age += dt;
            while (wheelsGone < wheels && wheelsGone < wheelOff.Count) TakeWheel();
            if (done != null) for (int i = 0; i < 4 && i < done.Length; i++) if (done[i] && !off[i]) TakeOff(i);
            RollIn();
            MovePieces(dt);
            Move(dt);
        }

        /// <summary>The last part is off: he puts the tool down and the camera draws back over the shell.</summary>
        public void Finish() { Finished = true; doneAt = age; Part = -1; Ready = false; }

        void RollIn()
        {
            float k = Mathf.Clamp01(age / (RollSeconds * 0.7f)); k = 1f - (1f - k) * (1f - k);
            float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RollSeconds * 0.72f, RollSeconds, age));
            car.localPosition = new Vector3(0f, Lift * up, Mathf.Lerp(-halfZ - 1.5f, 0f, k));
            foreach (var j in jacks) j.localScale = new Vector3(1f, Mathf.Max(0.01f, up), 1f);
            // the roll door comes down behind it
            float shut = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RollSeconds * 0.45f, RollSeconds, age));
            door.localPosition = new Vector3(0f, doorHeight * 0.5f + (1f - shut) * doorHeight, -halfZ + 0.02f);
        }

        void TakeOff(int part)
        {
            off[part] = true;
            if (part == W) { while (wheelsGone < wheelOff.Count) TakeWheel(); return; }
            float side = part == L ? -1f : 1f;
            foreach (var t in pieces[part])
            {
                Vector3 now = transform.InverseTransformPoint(t.position);
                t.SetParent(transform, true);
                var size = t.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                var l = new Loose { t = t, from = now, at = age, turn = Quaternion.identity };
                if (part == L || part == R)
                {
                    // leaned on the wall on its own side
                    l.pop = new Vector3(side * 0.35f, 0.05f, 0f);
                    l.to = new Vector3(side * (halfX - 0.3f - size.x * 0.5f), size.y * 0.5f + 0.02f, now.z);
                    l.turn = Quaternion.Euler(0f, 0f, side * -9f);
                }
                else
                {
                    if (engine != null) engine.gameObject.SetActive(true);
                    // up off the engine and stood against the front wall
                    l.pop = new Vector3(0f, 0.45f, 0.2f);
                    l.to = new Vector3(-halfX * 0.45f, size.z * 0.5f + 0.02f, halfZ - 0.45f);
                    l.turn = Quaternion.Euler(-80f, 0f, 0f);
                }
                loose.Add(l);
            }
            CombatFx.Sparks(CutPoint, 14);
        }

        /// <summary>The wheel he is at comes off its hub and goes on the stack in the corner.</summary>
        void TakeWheel()
        {
            int i = wheel; if (i < 0 || i >= wheelOff.Count || wheelOff[i]) i = wheelOff.IndexOf(false);
            if (i < 0) return;
            wheelOff[i] = true;
            var t = pieces[W][i]; Vector3 now = transform.InverseTransformPoint(t.position);
            t.SetParent(transform, true);
            float wide = t.GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
            loose.Add(new Loose { t = t, from = now, at = age, pop = new Vector3(Mathf.Sign(now.x) * 0.45f, 0f, 0f), to = new Vector3(-halfX + 0.75f, wide * (wheelsGone + 0.5f), halfZ - 1.5f), turn = Quaternion.Euler(0f, 0f, 90f) });
            wheelsGone++;
            CombatFx.Sparks(CutPoint, 14);
        }

        /// <summary>The nearest wheel still on the car.</summary>
        int NearWheel(Vector3 from)
        {
            int best = wheel; float bd = 1e6f; int was = wheel;
            for (int i = 0; i < wheelOff.Count; i++)
            {
                if (wheelOff[i]) continue;
                wheel = i; float d = (Spot(W, 0f) - from).magnitude; if (d < bd) { bd = d; best = i; }
            }
            wheel = was; return best;
        }

        void MovePieces(float dt)
        {
            foreach (var l in loose)
            {
                if (l.t == null) continue;
                float t = age - l.at; if (t < 0f) continue;
                float pop = Mathf.SmoothStep(0f, 1f, t / 0.25f), go = Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.8f);
                var p = Vector3.Lerp(l.from + l.pop * pop, l.to, go); p.y += Mathf.Sin(go * Mathf.PI) * 0.35f;
                l.t.localPosition = p; l.t.localRotation = Quaternion.Slerp(Quaternion.identity, l.turn, go);
            }
        }

        Vector3[] Path(int part) => part == W && wheel >= 0 && wheel < Car.WheelPaths.Count ? Car.WheelPaths[wheel] : Car.Paths[part];

        /// <summary>Where the cut is on a part's edge, in the shop's space.</summary>
        Vector3 On(int part, float k)
        {
            var path = Path(part); float f = Mathf.Clamp01(k) * (path.Length - 1); int i = Mathf.Min((int)f, path.Length - 2);
            return Vector3.Lerp(path[i], path[i + 1], f - i) + Vector3.up * Lift;
        }

        /// <summary>Where he stands to cut there: an arm's length off the body, beside it or ahead of the nose.</summary>
        Vector3 Spot(int part, float k)
        {
            var p = On(part, k);
            if (part == H) return new Vector3(Mathf.Clamp(p.x, -a * 0.6f, a * 0.6f), 0f, front + 0.5f);
            float side = p.x > 0f ? 1f : -1f;
            return new Vector3(side * (Mathf.Abs(p.x) + Reach), 0f, p.z);
        }

        int Next(bool nearest, Vector3 from)
        {
            int best = -1; float bd = 1e6f;
            for (int i = 0; i < 4; i++)
            {
                if (off[i]) continue;
                if (!nearest) return i;
                float d = (Spot(i, 0f) - from).magnitude; if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        void Move(float dt)
        {
            Vector3 was = man.localPosition, at = was; Ready = false;
            if (RolledIn && !Finished)
            {
                bool steering = stick.sqrMagnitude > 0.04f && !(wantWork && hold > 0f);
                if (hold <= 0f && wheelOff.Count > 0 && (Part != W || steering || wheelOff[wheel])) wheel = NearWheel(at);
                if (steering)
                {
                    var f = Vector3.ProjectOnPlane(cam != null ? cam.transform.forward : Vector3.forward, Vector3.up).normalized;
                    at += (f * stick.y + Vector3.Cross(Vector3.up, f) * stick.x) * Walk * dt;
                    int n = Next(true, at); Part = n >= 0 && (Spot(n, 0f) - at).magnitude < 1.3f ? n : -1;
                }
                else if (wantWork)
                {
                    if (Part < 0 || off[Part]) { int n = Next(true, at); Part = n >= 0 && (Spot(n, 0f) - at).magnitude < 1.3f ? n : Next(false, at); }
                    if (Part >= 0)
                    {
                        var to = Spot(Part, hold);
                        float left = (to - at).magnitude;
                        at = left < 0.02f ? to : Vector3.MoveTowards(at, Way(at, to), Walk * dt);
                        // once the cut has begun he follows it along; only the first step up to the car has to be finished
                        Ready = (to - at).magnitude < (hold > 0f ? 0.8f : 0.12f);
                    }
                }
                else if (Part >= 0 && off[Part]) Part = -1;
            }
            at = Clear(at); at.y = 0f;
            var step = at - was; float v = dt > 1e-5f ? step.magnitude / dt : 0f;
            speed = Mathf.MoveTowards(speed, v, 12f * dt);
            Vector3 face = Ready ? On(Part, hold) - at : step; face.y = 0f;
            if (Ready || v > 0.3f)
                if (face.sqrMagnitude > 1e-6f) man.localRotation = Quaternion.RotateTowards(man.localRotation, Quaternion.LookRotation(face), 480f * dt);
            man.localPosition = at;
            if (anim != null) { anim.SetFloat(SpeedId, speed); anim.SetBool(GroundedId, true); }
            if (upright != null) upright.speed = speed;
            Cutting = Ready && wantWork;
            weight = Mathf.MoveTowards(weight, Cutting ? 1f : 0f, dt / 0.2f);
            if (Part >= 0) CutPoint = transform.TransformPoint(On(Part, hold));
        }

        /// <summary>Out of the car and inside the walls.</summary>
        Vector3 Clear(Vector3 p)
        {
            float x = a + 0.36f, f = front + 0.36f, b = back - 0.36f;
            if (RolledIn && Mathf.Abs(p.x) < x && p.z < f && p.z > b)
            {
                float dx = x - Mathf.Abs(p.x), df = f - p.z, db = p.z - b;
                if (dx <= df && dx <= db) p.x = p.x < 0f ? -x : x; else if (df < db) p.z = f; else p.z = b;
            }
            p.x = Mathf.Clamp(p.x, -halfX + 0.7f, halfX - 0.7f); p.z = Mathf.Clamp(p.z, -halfZ + 0.5f, halfZ - 0.8f);
            return p;
        }

        bool Open(Vector3 p, Vector3 q)
        {
            for (int i = 1; i < 16; i++) { var m = Vector3.Lerp(p, q, i / 16f); if (Mathf.Abs(m.x) < a + 0.34f && m.z < front + 0.34f && m.z > back - 0.34f) return false; }
            return true;
        }

        /// <summary>The next point on the way round the car to a spot: straight there, or the best corner first.</summary>
        Vector3 Way(Vector3 p, Vector3 to)
        {
            if (Open(p, to)) return to;
            Vector3 best = to; float bd = 1e6f;
            for (int i = 0; i < 4; i++)
            {
                var c = Corner(i); if (!Open(p, c) || (c - p).magnitude < 0.05f) continue;
                float d = (c - p).magnitude, rest = 1e5f;
                if (Open(c, to)) rest = (to - c).magnitude;
                else for (int j = 0; j < 4; j++) if (j != i && Open(c, Corner(j)) && Open(Corner(j), to)) rest = Mathf.Min(rest, (Corner(j) - c).magnitude + (to - Corner(j)).magnitude);
                if (d + rest < bd) { bd = d + rest; best = c; }
            }
            return best;
        }

        Vector3 Corner(int i) => new Vector3((i & 1) == 0 ? -(a + 0.6f) : a + 0.6f, 0f, (i & 2) == 0 ? front + 0.6f : back - 0.6f);

        // ---------------------------------------------------------------- the pose, the tool and the sparks

        static readonly int SpeedId = Animator.StringToHash("Speed"), GroundedId = Animator.StringToHash("Grounded");
        Transform hips, spine, chest, head, thL, thR, shL, shR, ftL, ftR, upL, upR, loL, loR, handL, handR;
        Vector3 posedHips; bool posed;

        void LateUpdate()
        {
            Pose();
            Tool();
            Shoot();
        }

        void Pose()
        {
            if (hips == null || weight <= 0.001f) { posed = false; return; }
            if (posed && hips.localPosition == posedHips) return;   // the Animator did not write this frame: do not add up
            float w = Mathf.SmoothStep(0f, 1f, weight); Vector3 right = man.right, up = Vector3.up;
            // the lower the cut, the deeper he crouches and the more his back bends
            float low = Mathf.InverseLerp(1.15f, 0.4f, CutPoint.y - transform.position.y);
            float drop = Mathf.Lerp(0.05f, 0.44f, low) * w;
            float len = thL != null && shL != null && ftL != null ? Vector3.Distance(thL.position, shL.position) + Vector3.Distance(shL.position, ftL.position) : 0.85f;
            float bend = Mathf.Acos(Mathf.Clamp(1f - drop / Mathf.Max(0.3f, len), 0.2f, 1f)) * Mathf.Rad2Deg;
            RepairWork.Turn(thL, -bend, right); RepairWork.Turn(thR, -bend, right); RepairWork.Turn(shL, 2f * bend, right); RepairWork.Turn(shR, 2f * bend, right);
            RepairWork.Turn(ftL, -bend, right); RepairWork.Turn(ftR, -bend, right);
            hips.position -= up * drop;
            float lean = Mathf.Lerp(14f, 34f, low);
            RepairWork.Turn(spine, lean * 0.6f * w, right); RepairWork.Turn(chest != null ? chest : spine, lean * 0.4f * w, right); RepairWork.Turn(head, 12f * w, right);
            // both hands on the grinder, which reaches from them to the cut and shakes as it bites
            float t = Time.time; Vector3 shake = new Vector3(Mathf.Sin(t * 71f), Mathf.Sin(t * 83f), Mathf.Sin(t * 67f)) * 0.004f;
            Vector3 from = (chest != null ? chest.position : man.position + up * 1.2f) + right * 0.12f;
            Vector3 aim = (CutPoint - from).normalized;
            Vector3 rear = CutPoint - aim * ToolLength + shake;
            RepairWork.Arm(upR, loR, handR, rear, right, w);
            RepairWork.Arm(upL, loL, handL, rear + aim * 0.13f - right * 0.09f + up * 0.03f, -right, w);
            posedHips = hips.localPosition; posed = true;
        }

        void Tool()
        {
            if (tool == null || handR == null) return;
            bool show = !Finished; if (tool.gameObject.activeSelf != show) tool.gameObject.SetActive(show);
            Vector3 along = handR.position - (loR != null ? loR.position : man.position + Vector3.up);
            if (weight > 0.5f) along = CutPoint - handR.position;
            if (along.sqrMagnitude > 1e-6f) tool.SetPositionAndRotation(handR.position, Quaternion.LookRotation(along.normalized, Vector3.up + man.forward * 0.01f));
            bool bite = Cutting && weight > 0.7f;
            if (bite && disc != null) disc.Rotate(0f, 1700f * Time.deltaTime, 0f, Space.Self);
            if (arc != null)
            {
                arc.enabled = bite;
                if (bite) { arc.transform.position = CutPoint + (man.position + Vector3.up - CutPoint).normalized * 0.25f; arc.intensity = Random.Range(1.2f, 3.2f) * (Plated ? (Part == W ? 0.12f : 0.4f) : 1f);   // a bare rim right under the light burns out }
            }
            if (bite && Time.time >= nextSpark) { nextSpark = Time.time + 0.04f; CombatFx.Sparks(CutPoint, 4); }
            Seam(bite);
        }

        /// <summary>The cut glows behind the tool: from where it began to where it is.</summary>
        void Seam(bool bite)
        {
            if (seam == null) return;
            bool show = Part >= 0 && !off[Part] && hold > 0.01f; seam.enabled = show; if (!show) return;
            var path = Path(Part); int n = Mathf.Clamp(Mathf.FloorToInt(hold * (path.Length - 1)) + 1, 1, path.Length);
            seam.positionCount = n + 1;
            for (int i = 0; i < n; i++) seam.SetPosition(i, path[i] + Vector3.up * Lift);
            seam.SetPosition(n, On(Part, hold));
        }

        // ---------------------------------------------------------------- the camera

        Camera cam; CinemachineBrain brain; bool brainWas, taken; float fovWas, farWas, nearWas, orbitWas; CameraRig rig;
        readonly List<Light> suns = new List<Light>(); Vector3 camAt, camLook; bool camSet;

        void TakeCamera()
        {
            cam = Camera.main; if (cam == null) return;
            brain = cam.GetComponent<CinemachineBrain>(); if (brain != null) { brainWas = brain.enabled; brain.enabled = false; }
            fovWas = cam.fieldOfView; farWas = cam.farClipPlane; nearWas = cam.nearClipPlane;
            rig = FindFirstObjectByType<CameraRig>(); if (rig != null && rig.orbit != null) orbitWas = rig.orbit.HorizontalAxis.Value;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && !l.transform.IsChildOf(transform)) suns.Add(l);
            sunsWere = new bool[suns.Count]; for (int i = 0; i < suns.Count; i++) sunsWere[i] = suns[i].enabled;
            taken = true;
        }
        bool[] sunsWere;

        void Restore()
        {
            if (!taken) return; taken = false;
            for (int i = 0; i < suns.Count; i++) if (suns[i] != null) suns[i].enabled = sunsWere[i];
            if (cam != null) { cam.fieldOfView = fovWas; cam.farClipPlane = farWas; cam.nearClipPlane = nearWas; }
            if (brain != null) brain.enabled = brainWas;
        }

        /// <summary>The camera stands off his shoulder on the outside of the car, so he and the cut are both in the picture. A drag
        /// swings it, as it does on the street. It opens wide on the car rolling in, and draws back over the shell at the end.</summary>
        void Shoot()
        {
            if (!taken || cam == null) return;
            foreach (var l in suns) if (l != null && l.enabled) l.enabled = false;   // no sun under the street, whatever the clock says
            if (brain != null && brain.enabled) brain.enabled = false;
            if (Plated) JobStage.RoomAir(0.16f);
            Vector3 want, look; float ease = 3.2f;
            if (!RolledIn) { want = new Vector3(halfX - 0.6f, 2.3f, halfZ - 0.7f); look = new Vector3(0f, 0.7f, -0.6f); }
            else if (Finished)
            {
                float k = Mathf.Clamp01((age - doneAt) / 2.6f), ang = Mathf.Lerp(35f, 75f, k) * Mathf.Deg2Rad;
                want = new Vector3(Mathf.Sin(ang) * (halfX - 0.5f), 2.5f, Mathf.Cos(ang) * (halfZ - 0.6f)); look = new Vector3(0f, 0.6f, 0f); ease = 2.2f;
            }
            else
            {
                var p = man.localPosition; bool ahead = p.z > front && Mathf.Abs(p.x) < a + 0.5f, behind = p.z < back && Mathf.Abs(p.x) < a + 0.5f;
                Vector3 outward = ahead ? Vector3.forward : behind ? Vector3.back : new Vector3(p.x < 0f ? -1f : 1f, 0f, 0f);
                Vector3 along = ahead || behind ? Vector3.right : Vector3.forward;
                float swing = rig != null && rig.orbit != null ? Mathf.Clamp(Mathf.DeltaAngle(orbitWas, rig.orbit.HorizontalAxis.Value), -80f, 80f) : 0f;
                want = p + Quaternion.Euler(0f, swing, 0f) * (outward * 1.45f + along * 1.75f) + Vector3.up * 1.62f;
                var cut = Part >= 0 ? On(Part, hold) : Vector3.up * 0.8f + Vector3.Scale(p, new Vector3(0.4f, 0f, 0.8f));
                look = Vector3.Lerp(p + Vector3.up * 1.05f, cut, 0.45f);
            }
            want.x = Mathf.Clamp(want.x, -halfX + 0.35f, halfX - 0.35f); want.z = Mathf.Clamp(want.z, -halfZ + 0.35f, halfZ - 0.35f);
            float e = camSet ? 1f - Mathf.Exp(-ease * Time.deltaTime) : 1f; camSet = true;
            camAt = Vector3.Lerp(camAt, want, e); camLook = Vector3.Lerp(camLook, look, e);
            cam.fieldOfView = 58f; cam.nearClipPlane = 0.08f; cam.farClipPlane = 40f;
            cam.transform.SetPositionAndRotation(transform.TransformPoint(camAt), Quaternion.LookRotation(camLook - camAt));
        }

        // ---------------------------------------------------------------- building it

        Shader lit;
        Material Mat(string name, Color c, float smooth = 0.2f, float metal = 0f, Texture2D tex = null, Vector2 tile = default, Color? glow = null)
        {
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) foreach (var p in Car.Pieces) foreach (var m0 in p.Materials) if (lit == null && m0 != null) lit = m0.shader;
            var m = new Material(lit) { name = "Shop " + name }; made.Add(m);
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tile); }
            if (glow.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", glow.Value); }
            return m;
        }

        Transform Shape(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 size, Material m, Quaternion? turn = null)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name;
            var col = go.GetComponent<Collider>(); if (col != null) { col.enabled = false; Destroy(col); }
            go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localRotation = turn ?? Quaternion.identity; go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }
        Transform Box(string name, Transform parent, Vector3 at, Vector3 size, Material m, Quaternion? turn = null) => Shape(PrimitiveType.Cube, name, parent, at, size, m, turn);
        // a unity cylinder is 2 tall and 1 across
        Transform Can(string name, Transform parent, Vector3 at, float across, float tall, Material m, Quaternion? turn = null) => Shape(PrimitiveType.Cylinder, name, parent, at, new Vector3(across, tall * 0.5f, across), m, turn);

        /// <summary>Concrete with stains and joints, or block with its mortar lines: drawn here so nothing ships with the game.</summary>
        Texture2D Paint(string name, bool block)
        {
            const int n = 256; var px = new Color32[n * n]; var rnd = new System.Random(block ? 11 : 7);
            float ox = (float)rnd.NextDouble() * 50f;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float v = 0.80f + 0.16f * (Mathf.PerlinNoise(ox + x * 0.03f, y * 0.03f) - 0.5f) + 0.07f * ((float)rnd.NextDouble() - 0.5f);
                if (block)
                {
                    int row = y / 32, col = x + (row % 2) * 32; if (y % 32 < 2 || col % 64 < 2) v *= 0.62f;
                    v *= Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(0f, 70f, y));   // grime near the floor
                }
                else
                {
                    v *= Mathf.Lerp(0.45f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 0.42f, Mathf.PerlinNoise(9f + x * 0.018f, 3f + y * 0.018f))));   // oil
                    if (x < 2 || y < 2) v *= 0.55f;
                }
                byte b = (byte)Mathf.Clamp(v * 255f, 0f, 255f); px[y * n + x] = new Color32(b, b, b, 255);
            }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            t.SetPixels32(px); t.Apply(true, true); made.Add(t); return t;
        }

        void Lamp(Vector3 at, float power, Material tube, Material housing)
        {
            Box("Lamp housing", transform, at + Vector3.up * 0.06f, new Vector3(0.28f, 0.07f, 1.7f), housing);
            Box("Lamp tube", transform, at, new Vector3(0.14f, 0.05f, 1.55f), tube);
            var l = new GameObject("Shop light").AddComponent<Light>(); l.transform.SetParent(transform, false); l.transform.localPosition = at - Vector3.up * 0.25f;
            l.type = LightType.Point; l.color = new Color(1f, 0.9f, 0.74f); l.intensity = power; l.range = 13f; l.shadows = LightShadows.None;
        }

        void BuildShop()
        {
            float w = halfX * 2f, d = halfZ * 2f, h = WallHeight;
            var floor = Mat("floor", new Color(0.36f, 0.35f, 0.34f), 0.42f, 0f, Paint("Shop floor", false), new Vector2(w / 3.2f, d / 3.2f));
            var wallTex = Paint("Shop block", true);
            var wallX = Mat("block side", new Color(0.44f, 0.42f, 0.38f), 0.08f, 0f, wallTex, new Vector2(d / 1.7f, h / 1.7f));
            var wallZ = Mat("block end", new Color(0.44f, 0.42f, 0.38f), 0.08f, 0f, wallTex, new Vector2(w / 1.7f, h / 1.7f));
            var roof = Mat("roof", new Color(0.11f, 0.11f, 0.12f), 0.1f); var steel = Mat("steel", new Color(0.33f, 0.34f, 0.37f), 0.5f, 0.6f);
            var dark = Mat("dark", new Color(0.05f, 0.05f, 0.055f), 0.25f); var red = Mat("red", new Color(0.5f, 0.05f, 0.04f), 0.55f);
            var wood = Mat("wood", new Color(0.32f, 0.2f, 0.11f), 0.15f); var yellow = Mat("yellow", new Color(0.75f, 0.52f, 0.05f), 0.3f);
            var tube = Mat("tube", Color.white, 0.1f, 0f, null, default, new Color(3.2f, 2.8f, 2.1f));
            Box("Floor", transform, new Vector3(0f, -0.05f, 0f), new Vector3(w, 0.1f, d), floor);
            Box("Roof", transform, new Vector3(0f, h + 0.05f, 0f), new Vector3(w, 0.1f, d), roof);
            Box("Wall left", transform, new Vector3(-halfX - 0.05f, h * 0.5f, 0f), new Vector3(0.1f, h, d), wallX);
            Box("Wall right", transform, new Vector3(halfX + 0.05f, h * 0.5f, 0f), new Vector3(0.1f, h, d), wallX);
            Box("Wall front", transform, new Vector3(0f, h * 0.5f, halfZ + 0.05f), new Vector3(w, h, 0.1f), wallZ);
            // the back wall round the roll door, and the night past it while it is still up
            float dw = Mathf.Min(w - 1.2f, Car.Half * 2f + 1.2f); doorHeight = Mathf.Min(h - 0.2f, Mathf.Max(2.7f, Car.Height + 0.3f));
            float jamb = (w - dw) * 0.5f;
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Wall back", transform, new Vector3(s * (dw + jamb) * 0.5f, h * 0.5f, -halfZ - 0.05f), new Vector3(jamb, h, 0.1f), wallZ);
                Box("Door post", transform, new Vector3(s * dw * 0.5f, doorHeight * 0.5f, -halfZ + 0.04f), new Vector3(0.12f, doorHeight, 0.14f), yellow);
            }
            Box("Lintel", transform, new Vector3(0f, (doorHeight + h) * 0.5f, -halfZ - 0.02f), new Vector3(dw, h - doorHeight, 0.22f), wallZ);
            Box("Alley", transform, new Vector3(0f, h * 0.5f, -halfZ - 7f), new Vector3(w, h + 2f, 0.1f), dark);
            Box("Alley floor", transform, new Vector3(0f, -0.06f, -halfZ - 3.5f), new Vector3(w, 0.1f, 7f), dark);
            door = new GameObject("Roll door").transform; door.SetParent(transform, false);
            for (float y = 0.09f; y < doorHeight; y += 0.18f) Box("Slat", door, new Vector3(0f, y - doorHeight * 0.5f, 0f), new Vector3(dw, 0.165f, 0.05f), steel);
            for (float z = -halfZ + 1.4f; z < halfZ; z += 2.6f) Box("Beam", transform, new Vector3(0f, h - 0.14f, z), new Vector3(w, 0.22f, 0.14f), steel);
            Lamp(new Vector3(-a - 0.75f, h - 0.5f, 0.7f), 9f, tube, dark); Lamp(new Vector3(a + 0.75f, h - 0.5f, 0.7f), 9f, tube, dark);
            Lamp(new Vector3(0f, h - 0.5f, halfZ - 1.6f), 6f, tube, dark);

            // the bench along the front wall with a board of tools over it
            float bz = halfZ - 0.42f, bx = halfX * 0.42f;
            Box("Bench top", transform, new Vector3(bx, 0.9f, bz), new Vector3(2.6f, 0.08f, 0.7f), wood);
            foreach (float s in new[] { -1f, 1f }) Box("Bench leg", transform, new Vector3(bx + s * 1.2f, 0.44f, bz), new Vector3(0.1f, 0.88f, 0.6f), steel);
            Box("Bench shelf", transform, new Vector3(bx, 0.25f, bz), new Vector3(2.4f, 0.05f, 0.55f), wood);
            Box("Vise", transform, new Vector3(bx - 0.9f, 1.03f, bz - 0.15f), new Vector3(0.16f, 0.18f, 0.3f), steel);
            Box("Tool board", transform, new Vector3(bx, 1.75f, halfZ - 0.03f), new Vector3(2.5f, 1f, 0.05f), wood);
            for (int i = 0; i < 9; i++) Box("Hung tool", transform, new Vector3(bx - 1.05f + i * 0.26f, 1.8f - 0.05f * (i % 3), halfZ - 0.075f), new Vector3(0.045f, 0.3f + 0.12f * (i % 3), 0.03f), i % 4 == 1 ? red : steel);
            // the chest of drawers, on the right by the door
            float cx = halfX - 0.4f, cz = back - 0.4f; cz = Mathf.Max(cz, -halfZ + 0.9f);
            Box("Tool chest", transform, new Vector3(cx, 0.6f, cz), new Vector3(0.62f, 1.05f, 1.1f), red);
            for (int i = 0; i < 5; i++) Box("Drawer", transform, new Vector3(cx - 0.32f, 0.25f + i * 0.2f, cz), new Vector3(0.02f, 0.025f, 0.9f), steel);
            // painted bay lines and the dark the car throws on the floor
            foreach (float s in new[] { -1f, 1f }) Box("Bay line", transform, new Vector3(s * (a + 1.35f), 0.003f, 0f), new Vector3(0.09f, 0.008f, front - back + 0.8f), yellow);
            Box("Under the car", transform, new Vector3(0f, 0.002f, 0f), new Vector3(a * 1.7f, 0.006f, (front - back) * 0.86f), Mat("shade", new Color(0.12f, 0.115f, 0.11f), 0.1f));
            // a dark band painted round the walls, and what a shop keeps on them: shelves of cans, hung belts, an extinguisher
            var band = Mat("band", new Color(0.13f, 0.17f, 0.2f), 0.3f);
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Band", transform, new Vector3(s * (halfX - 0.005f), 0.55f, 0f), new Vector3(0.02f, 1.1f, d), band);
                Box("Band", transform, new Vector3(s * (dw + jamb) * 0.5f, 0.55f, -halfZ + 0.005f), new Vector3(jamb - 0.12f, 1.1f, 0.02f), band);
                for (int k = 0; k < 2; k++)
                {
                    float y = 1.55f + k * 0.55f, z0 = -halfZ * 0.35f;
                    Box("Shelf", transform, new Vector3(s * (halfX - 0.17f), y, z0), new Vector3(0.32f, 0.04f, 2.2f), wood);
                    for (int i = 0; i < 7; i++)
                    {
                        if ((i + k) % 5 == 4) continue;
                        float tall = 0.16f + 0.07f * ((i * 3 + k) % 3);
                        Can("Can", transform, new Vector3(s * (halfX - 0.17f), y + 0.02f + tall * 0.5f, z0 - 0.95f + i * 0.31f), 0.13f + 0.03f * (i % 2), tall, i % 3 == 0 ? red : i % 3 == 1 ? steel : yellow);
                    }
                }
                for (int i = 0; i < 3; i++) Can("Belt", transform, new Vector3(s * (halfX - 0.03f), 1.95f, halfZ * 0.18f + i * 0.5f), 0.34f + 0.06f * (i % 2), 0.04f, dark, Quaternion.Euler(0f, 0f, 90f));
            }
            Can("Extinguisher", transform, new Vector3(dw * 0.5f + 0.35f, 1.2f, -halfZ + 0.13f), 0.17f, 0.5f, red);
            // the jacks
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { DoorZ(true), DoorZ(false) })
                Can("Jack", transform, new Vector3(x * a * 0.72f, (Lift + 0.12f) * 0.5f, z), 0.16f, Lift + 0.12f, red);
            Junk();
        }

        float DoorZ(bool ahead) => ahead ? Car.DoorFront - 0.15f : back * 0.36f;

        /// <summary>Real props from the street, where the town has them: tires, barrels and crates along the walls.</summary>
        void Junk()
        {
            var inst = FindFirstObjectByType<PropInstancer>(); if (inst == null || inst.batches == null) return;
            void Put(string kind, Vector3 at, float yaw)
            {
                foreach (var b in inst.batches)
                {
                    if (b == null || b.lod0 == null || b.name == null || !b.name.StartsWith(kind)) continue;
                    var go = new GameObject("Shop " + kind); go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = b.lod0; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = b.materials; r.shadowCastingMode = ShadowCastingMode.Off;
                    go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    go.transform.localPosition = at - Vector3.up * b.lod0.bounds.min.y;
                    return;
                }
            }
            float lx = -halfX + 0.55f, rx = halfX - 0.55f, bk = -halfZ + 0.7f;
            Put("barrel", new Vector3(lx, 0f, bk), 20f); Put("barrel", new Vector3(lx + 0.7f, 0f, bk - 0.1f), 130f);
            Put("crate", new Vector3(lx, 0f, bk + 1.1f), 12f); Put("cardboard-box", new Vector3(rx, 0f, halfZ - 1.6f), -15f);
            Put("tyre", new Vector3(rx, 0f, halfZ - 2.5f), 40f);
        }

        Material TwoSided(Material m)
        {
            if (m == null) return Mat("plain", new Color(0.3f, 0.3f, 0.3f));
            if (twoSided.TryGetValue(m, out var c)) return c;
            c = new Material(m) { name = m.name }; c.SetFloat("_Cull", (float)CullMode.Off); c.doubleSidedGI = true; c.SetShaderPassEnabled("ShadowCaster", false);
            made.Add(c); twoSided[m] = c; return c;
        }

        void BuildCar()
        {
            car = new GameObject("Car on the jacks").transform; car.SetParent(transform, false);
            foreach (var p in Car.Pieces)
            {
                var go = new GameObject(p.Part == CarCut.Shell ? "Shell" : "Part " + p.Part); go.transform.SetParent(car, false); go.transform.localPosition = p.Center;
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var r = go.AddComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off;
                var mats = new Material[p.Materials.Length]; for (int i = 0; i < mats.Length; i++) mats[i] = TwoSided(p.Materials[i]);   // cut open, the inside of the sheet shows
                r.sharedMaterials = mats;
                if (p.Part < 4) pieces[p.Part].Add(go.transform);
                if (p.Part == W) wheelOff.Add(false);
            }
            // a jack stand under each corner of the floor: they rise with the car and hold the shell up once the wheels are gone
            var post = Mat("jack", new Color(0.62f, 0.07f, 0.05f), 0.4f); var foot = Mat("jack foot", new Color(0.09f, 0.09f, 0.1f), 0.3f);
            float jy = Lift + Car.Sill - 0.03f;
            foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { Car.DoorFront - 0.2f, back * 0.42f })
            {
                var j = new GameObject("Jack stand").transform; j.SetParent(transform, false); j.localPosition = new Vector3(s * Car.Half * 0.62f, 0f, z); jacks.Add(j);
                Box("Foot", j, new Vector3(0f, 0.02f, 0f), new Vector3(0.26f, 0.04f, 0.26f), foot);
                Box("Post", j, new Vector3(0f, jy * 0.5f, 0f), new Vector3(0.09f, jy, 0.09f), post);
                Box("Saddle", j, new Vector3(0f, jy - 0.02f, 0f), new Vector3(0.17f, 0.04f, 0.1f), foot);
            }
            // what a stripped car has inside: floor, seats, dash and wheel, and the engine under the hood
            var pan = Mat("pan", new Color(0.07f, 0.07f, 0.075f), 0.2f); var cloth = Mat("seat", new Color(0.17f, 0.14f, 0.12f), 0.12f);
            var iron = Mat("engine", new Color(0.24f, 0.25f, 0.27f), 0.45f, 0.7f); var cover = Mat("valve cover", new Color(0.45f, 0.08f, 0.05f), 0.5f);
            float hh = Car.Height, low = Car.Sill, wide = Car.Half * 0.72f, df = Car.DoorFront, db = Car.DoorBack;
            Box("Floor pan", car, new Vector3(0f, low, (df + back * 0.55f) * 0.5f), new Vector3(wide * 2f, 0.05f, df - back * 0.55f), pan);
            Box("Dash", car, new Vector3(0f, hh * 0.5f, df - 0.14f), new Vector3(wide * 1.9f, hh * 0.16f, 0.3f), pan);
            float sz = Mathf.Lerp(db, df, 0.34f);
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Seat", car, new Vector3(s * wide * 0.5f, low + 0.16f, sz + 0.12f), new Vector3(wide * 0.72f, 0.18f, 0.48f), cloth);
                Box("Seat back", car, new Vector3(s * wide * 0.5f, low + 0.46f, sz - 0.17f), new Vector3(wide * 0.68f, 0.58f, 0.13f), cloth, Quaternion.Euler(-14f, 0f, 0f));
            }
            Can("Steering wheel", car, new Vector3(-wide * 0.5f, hh * 0.53f, df - 0.38f), 0.36f, 0.03f, pan, Quaternion.Euler(-62f, 0f, 0f));
            engine = new GameObject("Under the hood").transform; engine.SetParent(car, false); engine.gameObject.SetActive(false);   // seen once the hood is off
            float e0 = Car.HoodBack + 0.12f, e1 = front - 0.36f, room = Mathf.Max(0.3f, e1 - e0), ez = (e0 + e1) * 0.5f, top = Mathf.Max(low + 0.2f, Car.HoodLow - 0.22f);
            Box("Engine bay", engine, new Vector3(0f, low - 0.02f, ez), new Vector3(wide * 1.7f, 0.04f, room), pan);
            Box("Engine", engine, new Vector3(0f, (low + top) * 0.5f, ez), new Vector3(wide * 0.62f, top - low, room * 0.7f), iron);
            foreach (float s in new[] { -1f, 1f }) Box("Valve cover", engine, new Vector3(s * wide * 0.2f, top, ez), new Vector3(wide * 0.2f, 0.09f, room * 0.62f), cover, Quaternion.Euler(0f, 0f, s * -18f));
            Can("Air filter", engine, new Vector3(0f, top + 0.07f, ez), 0.3f, 0.08f, pan);
            Box("Battery", engine, new Vector3(wide * 0.62f, top - 0.12f, e1 - 0.12f), new Vector3(0.2f, 0.2f, 0.17f), pan);
            Box("Radiator", engine, new Vector3(0f, (low + top) * 0.5f, e1 + 0.05f), new Vector3(wide * 1.3f, top - low, 0.05f), pan);
        }

        void BuildMan(PlayerMotor player)
        {
            man = new GameObject("Shop mechanic").transform; man.SetParent(transform, false);
            man.localPosition = new Vector3(-(a + 1.3f), 0f, 0.4f); man.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var src = player.animator; if (src == null) return;
            // the whole body under the player: its top object, not only the one with the Animator
            var top = src.transform; while (top.parent != null && top.parent != player.transform) top = top.parent;
            man.gameObject.SetActive(false);
            var body = Instantiate(top.gameObject, man, false);
            body.transform.localPosition = top.localPosition; body.transform.localRotation = top.localRotation; body.transform.localScale = top.localScale;
            foreach (var b in body.GetComponentsInChildren<MonoBehaviour>(true)) if (b != null) DestroyImmediate(b);
            foreach (var c in body.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            body.SetActive(true);
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;
            anim = body.GetComponentInChildren<Animator>(true);
            man.gameObject.SetActive(true);
            if (anim == null) return;
            anim.enabled = true; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; anim.SetBool(GroundedId, true);
            upright = man.gameObject.AddComponent<UprightBody>(); upright.animator = anim;
            if (!anim.isHuman) return;
            Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
            hips = B(HumanBodyBones.Hips); spine = B(HumanBodyBones.Spine); chest = B(HumanBodyBones.Chest); head = B(HumanBodyBones.Head);
            thL = B(HumanBodyBones.LeftUpperLeg); thR = B(HumanBodyBones.RightUpperLeg); shL = B(HumanBodyBones.LeftLowerLeg); shR = B(HumanBodyBones.RightLowerLeg);
            ftL = B(HumanBodyBones.LeftFoot); ftR = B(HumanBodyBones.RightFoot);
            upL = B(HumanBodyBones.LeftUpperArm); upR = B(HumanBodyBones.RightUpperArm); loL = B(HumanBodyBones.LeftLowerArm); loR = B(HumanBodyBones.RightLowerArm);
            handL = B(HumanBodyBones.LeftHand); handR = B(HumanBodyBones.RightHand);
        }

        void BuildTool()
        {
            var body = Mat("grinder", new Color(0.72f, 0.4f, 0.04f), 0.35f); var grip = Mat("grip", new Color(0.05f, 0.05f, 0.05f), 0.2f); var steel = Mat("blade", new Color(0.5f, 0.5f, 0.52f), 0.6f, 0.8f);
            tool = new GameObject("Grinder").transform; tool.SetParent(transform, false);
            Can("Body", tool, new Vector3(0f, 0f, 0.06f), 0.075f, 0.2f, body, Quaternion.Euler(90f, 0f, 0f));
            Box("Head", tool, new Vector3(0f, 0f, 0.18f), new Vector3(0.07f, 0.07f, 0.08f), grip);
            Can("Handle", tool, new Vector3(-0.09f, 0.02f, 0.15f), 0.032f, 0.13f, grip, Quaternion.Euler(0f, 0f, 90f));
            disc = Can("Disc", tool, new Vector3(0f, -0.03f, 0.225f), 0.15f, 0.006f, steel);
            arc = new GameObject("Cut light").AddComponent<Light>(); arc.transform.SetParent(transform, false);
            arc.type = LightType.Point; arc.color = new Color(1f, 0.62f, 0.25f); arc.range = 3.5f; arc.shadows = LightShadows.None; arc.enabled = false;
            // the glow is unlit, on the same material as the sparks (a line has no normals to light)
            var fx = CombatFx.Instance; if (fx == null || fx.particleMat == null) return;
            var hot = new Material(fx.particleMat) { name = "Shop hot cut" }; made.Add(hot);
            hot.SetTexture("_BaseMap", Texture2D.whiteTexture); hot.SetColor("_BaseColor", new Color(4.5f, 1.7f, 0.3f, 1f));
            seam = new GameObject("Cut seam").AddComponent<LineRenderer>(); seam.transform.SetParent(transform, false);
            seam.useWorldSpace = false; seam.sharedMaterial = hot; seam.widthMultiplier = 0.022f; seam.numCapVertices = 2; seam.shadowCastingMode = ShadowCastingMode.Off; seam.enabled = false;
        }
    }
}
