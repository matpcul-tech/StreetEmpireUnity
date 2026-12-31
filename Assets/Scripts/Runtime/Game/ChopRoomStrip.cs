// How a part comes off the car in the chop shop (Matthew, Dec 29: "try to get the mechanic actually stripping the car, not
// outlining in a yellow sharpie"). Each part goes the way it does for real, along the work's 0 to 1:
//   door   he pulls it open by the handle, steps in to the hinges, takes the upper bolt out and the lower, and lifts it off
//   hood   from the fender: up on its hinges, the two bolts at the glass, then off
//   wheel  four lugs off with the wrench, then both hands on the tire and out
// Then he has it in his arms and carries it to the wall, and the next one waits until his hands are free.
using System.Collections.Generic;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Game
{
    public partial class ChopRoom
    {
        sealed class Load { public Transform t; public Vector3 to, stand, start, hold; public Quaternion turn, startTurn, held; public float up, down = -1f; public int part; }
        sealed class Bolt { public Transform t; public Vector3 v; }

        Load carry; readonly List<Bolt> bolts = new List<Bolt>(); readonly Transform[] hinges = new Transform[3]; readonly float[] open = new float[3]; readonly bool[] begun = new bool[3];
        float hoodSide = -1f; int boltsOut = -1, boltsOf = -1; Light faceLight; Cubemap shopShine; Texture shineWas;
        // where the hands take over from the wrench: opening it, and lifting it off
        const float Opened = 0.18f, Freed = 0.82f, LugsOff = 0.72f;
        const float DoorSwing = 72f, HoodSwing = 56f;

        float SideOf(int part) => part == L ? -1f : 1f;
        float HingeY(int n) => Car.Sill + (n == 0 ? 0.44f : 0.14f);
        /// <summary>The wrench is on something at this point of the work; otherwise his hands are.</summary>
        static bool Bolting(int part, float k) => part == W ? k < LugsOff : k >= Opened && k < Freed;
        /// <summary>Bolts in a part, and how many are out by now.</summary>
        static int BoltCount(int part) => part == W ? 4 : 2;
        static float BoltShare(int part, float k) => part == W ? k / LugsOff * 4f : (k - Opened) / (Freed - Opened) * 2f;
        /// <summary>The wrench hammers on a bolt for most of its share, then moves on to the next.</summary>
        bool Hammering { get { float f = Mathf.Repeat(BoltShare(Part, hold), 1f); return f > 0.22f && f < 0.9f; } }

        // ---------------------------------------------------------------- hanging them, so they can open

        /// <summary>The doors on their front hinges, the hood on its back edge, a card inside each door, and light on his face.</summary>
        void HangParts()
        {
            var card = Mat("door card", new Color(0.13f, 0.12f, 0.115f), 0.15f); var pull = Mat("door pull", new Color(0.05f, 0.05f, 0.05f), 0.35f);
            for (int i = 0; i < 3; i++)
            {
                if (pieces[i].Count == 0) continue; float side = SideOf(i);
                var box = pieces[i][0].GetComponent<MeshFilter>().sharedMesh.bounds; var c = pieces[i][0].localPosition;
                var h = new GameObject(i == H ? "Hood hinge" : "Door hinge").transform; h.SetParent(car, false); hinges[i] = h;
                h.localPosition = i == H ? new Vector3(0f, Car.HoodTop - 0.02f, Car.HoodBack) : new Vector3(side * (Mathf.Abs(c.x) + box.extents.x - 0.09f), 0f, Car.DoorFront);
                if (i != H && CabinKit.Warm()) CabinKit.Door(Car, pieces[i][0], c, side, box.size.z);
                else if (i != H)
                {
                    float x = -side * (box.extents.x - 0.045f) * 0.2f, len = box.size.z * 0.86f;
                    Box("Card", pieces[i][0], new Vector3(x, -box.extents.y * 0.42f, 0f), new Vector3(0.035f, box.size.y * 0.46f, len), card);
                    Box("Arm rest", pieces[i][0], new Vector3(x - side * 0.035f, -box.extents.y * 0.3f, -0.05f), new Vector3(0.06f, 0.05f, len * 0.5f), pull); Box("Map pocket", pieces[i][0], new Vector3(x - side * 0.02f, -box.extents.y * 0.72f, 0.05f), new Vector3(0.03f, 0.12f, len * 0.6f), pull);
                }
                foreach (var t in pieces[i]) t.SetParent(h, true);
            }
            if (!Plated) return;
            faceLight = new GameObject("Face light").AddComponent<Light>(); faceLight.transform.SetParent(transform, false); faceLight.type = LightType.Point; faceLight.color = new Color(1f, 0.86f, 0.7f); faceLight.intensity = 2.4f; faceLight.range = 5.5f; faceLight.shadows = LightShadows.None;
            shopShine = Shine(); made.Add(shopShine);
        }

        /// <summary>What the paint mirrors in here: two warm lamps and a tube on a dark ceiling, brick at eye height, the lit floor.</summary>
        static Cubemap Shine()
        {
            const int n = 64; var cube = new Cubemap(n, TextureFormat.RGBAHalf, true) { name = "Shop shine" }; var px = new Color[n * n];
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = 1f - (y + 0.5f) / n * 2f;
                    var d = (f == 0 ? new Vector3(1f, v, -u) : f == 1 ? new Vector3(-1f, v, u) : f == 2 ? new Vector3(u, 1f, -v) : f == 3 ? new Vector3(u, -1f, v) : f == 4 ? new Vector3(u, v, 1f) : new Vector3(-u, v, -1f)).normalized;
                    var c = d.y < 0f ? Color.Lerp(new Color(0.07f, 0.05f, 0.035f), new Color(0.26f, 0.19f, 0.12f), -d.y) : Color.Lerp(new Color(0.075f, 0.05f, 0.038f), new Color(0.02f, 0.018f, 0.017f), d.y * 1.6f);
                    foreach (float s in new[] { -1f, 1f }) c += new Color(5f, 3.7f, 2.3f) * Mathf.Exp(-((d - new Vector3(s * 0.52f, 0.84f, 0.05f).normalized).sqrMagnitude) / 0.022f);
                    if (d.y > 0.3f) c += new Color(1.5f, 1.3f, 1.05f) * Mathf.Exp(-Mathf.Pow(d.x / d.y / 0.09f, 2f)) * Mathf.SmoothStep(0f, 1f, (d.y - 0.3f) / 0.2f);   // the long light down the middle: a line along the roof and hood
                    c += new Color(0.1f, 0.2f, 0.42f) * Mathf.Exp(-(d - new Vector3(0.1f, -0.1f, -1f).normalized).sqrMagnitude / 0.1f);
                    c.a = 1f; px[y * n + x] = c;
                }
                cube.SetPixels(px, (CubemapFace)f);
            }
            cube.Apply(true, true); return cube;
        }

        // ---------------------------------------------------------------- where the work is

        /// <summary>The point of the work on a part, in the shop's space: the handle, the bolt, the middle of it.</summary>
        Vector3 On(int part, float k)
        {
            var lift = Vector3.up * Lift;
            if (part == W)
            {
                var ring = wheel >= 0 && wheel < Car.WheelPaths.Count ? Car.WheelPaths[wheel] : Car.Paths[W]; var mid = (ring[0] + ring[12]) * 0.5f;
                if (k >= LugsOff) return mid + lift;
                float a = (Mathf.Min(3, (int)BoltShare(W, k)) * 0.25f + 0.125f) * Mathf.PI * 2f, r = (ring[0] - mid).magnitude * 0.6f; return mid + new Vector3(0f, Mathf.Cos(a) * r, Mathf.Sin(a) * r) + lift;
            }
            if (part == H)
            {
                if (k < Opened) return Lip(hoodSide * 0.5f) ;
                if (k < Freed) return new Vector3(hoodSide * Car.Half * 0.6f, Car.HoodTop - 0.01f, Car.HoodBack + (BoltShare(H, k) < 1f ? 0.03f : 0.1f)) + lift;
                return Lip(hoodSide * 0.5f);
            }
            float s = SideOf(part);
            if (k < Opened) return Handle(part);
            var h = hinges[part] != null ? hinges[part].localPosition : new Vector3(s * Car.Half * 0.9f, 0f, Car.DoorFront);
            return new Vector3(h.x, k < Freed ? HingeY(BoltShare(part, k) < 1f ? 0 : 1) : HingeY(0) + 0.1f, h.z - 0.02f) + lift;
        }

        /// <summary>A point on something hung on a hinge, moving with it, in the shop's space.</summary>
        Vector3 Hung(int part, Vector3 inCar) { var h = hinges[part]; return h == null ? inCar + Vector3.up * Lift : transform.InverseTransformPoint(h.TransformPoint(inCar - h.localPosition)); }
        Vector3 Handle(int part) => Hung(part, new Vector3(SideOf(part) * (Car.Half * 0.88f + 0.02f), Car.Height * 0.55f, Car.DoorBack + 0.13f));
        Vector3 Lip(float x) => Hung(H, new Vector3(x * Car.Half, Car.HoodLow, front - 0.3f));

        /// <summary>How close he has to be to the spot of the work for the cut to count. The first step up to the part has to be finished
        /// (12 cm). Once the work has begun he follows it along: on a door he starts at the handle by its back edge and then steps in to the
        /// hinges at its front edge, and on a long door those two places are more than 0.8 m apart. With a flat 0.8 m he was out of reach the
        /// moment the door swung open, the cut started over, and the open door never came off (Matthew, Dec 31: the executive sedan).</summary>
        float FollowReach(int part, float k)
        {
            if (k <= 0f) return 0.12f;
            float reach = 0.8f;
            if (part < 0 || part > W) return reach;
            var first = Spot(part, 0f);
            for (int i = 1; i <= 10; i++) reach = Mathf.Max(reach, (Spot(part, i / 10f) - first).magnitude + 0.25f);
            return reach;
        }

        /// <summary>Where he stands for it.</summary>
        Vector3 Spot(int part, float k)
        {
            if (part == H) return new Vector3(hoodSide * (a + 0.46f), 0f, k < Opened ? front - 0.45f : k < Freed ? Mathf.Lerp(Car.HoodBack, front, 0.3f) : Mathf.Lerp(Car.HoodBack, front, 0.55f));
            if (part == W) { var p = On(W, 0.99f); return new Vector3((p.x > 0f ? 1f : -1f) * (Mathf.Abs(p.x) + 0.58f), 0f, p.z); }
            float s = SideOf(part);
            // clear of the door as it swings, then in between it and the car
            return k < Opened * 0.9f ? new Vector3(s * (a + 0.58f), 0f, Car.DoorBack - 0.16f) : new Vector3(s * (a + 0.46f), 0f, Car.DoorFront - 0.72f);
        }

        // ---------------------------------------------------------------- moving them

        void MoveParts(float dt)
        {
            if (Part == H && hold <= 0f && !Cutting) hoodSide = man.localPosition.x > 0f ? 1f : -1f;
            for (int i = 0; i < 3; i++)
            {
                if (hinges[i] == null || off[i]) continue;
                bool mine = Part == i && hold > 0f; if (mine && hold > Opened * 0.5f) begun[i] = true;
                float want = mine ? Mathf.SmoothStep(0f, 1f, (hold - 0.04f) / (Opened - 0.04f)) : 0f; if (begun[i]) want = Mathf.Max(want, mine && hold < Opened ? open[i] : 1f);
                open[i] = Mathf.MoveTowards(open[i], want, dt * 2.4f);
                // on its last bolt it sags and shakes loose
                float loose = mine && hold > Freed ? Mathf.Sin(age * 23f) * 0.9f : mine && hold > 0.6f ? -0.8f : 0f;
                hinges[i].localRotation = i == H ? Quaternion.Euler(-HoodSwing * open[i], 0f, loose * 0.5f) : Quaternion.Euler(0f, -SideOf(i) * DoorSwing * open[i], loose);
                if (i == H && open[i] > 0.05f && engine != null && !engine.gameObject.activeSelf) engine.gameObject.SetActive(true);
            }
            if (Part == W && hold > LugsOff && wheel < pieces[W].Count && !wheelOff[wheel])
            {
                // rocked off the studs
                float o = Mathf.InverseLerp(LugsOff, 1f, hold); var t = pieces[W][wheel]; var home = Car.Pieces.FindAll(p => p.Part == W)[wheel].Center;
                t.localPosition = home + new Vector3(Mathf.Sign(home.x) * 0.14f * o, Mathf.Sin(age * 15f) * 0.008f, 0f); t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(age * 13f) * 3f * o);
            }
            // each bolt that is out drops to the floor
            if (Cutting)
            {
                int key = Part * 10 + (Part == W ? wheel : 0); if (key != boltsOf) { boltsOf = key; boltsOut = 0; }
                int n = Mathf.Clamp((int)(BoltShare(Part, hold) + 0.1f), 0, BoltCount(Part));
                if (n > boltsOut) { boltsOut = n; DropBolt(); }
            }
            for (int i = 0; i < bolts.Count; i++)
            {
                var b = bolts[i]; if (b.t == null || b.v == Vector3.zero) continue;
                b.v += Vector3.down * 9.8f * dt; var p = b.t.localPosition + b.v * dt; b.t.Rotate(720f * dt, 0f, 500f * dt);
                if (p.y < 0.012f) { p.y = 0.012f; b.v = b.v.y < -1.4f ? new Vector3(b.v.x * 0.5f, -b.v.y * 0.3f, b.v.z * 0.5f) : Vector3.zero; if (b.v == Vector3.zero) b.t.localRotation = Quaternion.Euler(90f, i * 57f, 0f); }
                b.t.localPosition = p;
            }
        }

        void DropBolt()
        {
            var t = Can("Bolt", transform, transform.InverseTransformPoint(CutPoint), 0.022f, 0.045f, Mat("bolt", new Color(0.42f, 0.42f, 0.44f), 0.55f, 0.7f)); if (bolts.Count > 40) return;
            var outward = man.localPosition - t.localPosition; outward.y = 0f; bolts.Add(new Bolt { t = t, v = outward.normalized * 0.7f + Vector3.up * 0.8f + new Vector3(Mathf.Sin(bolts.Count * 2.1f), 0f, Mathf.Cos(bolts.Count * 1.7f)) * 0.3f });
        }

        void TakeOff(int part)
        {
            off[part] = true;
            if (part == W) { while (wheelsGone < wheelOff.Count) TakeWheel(); return; }
            foreach (var t in pieces[part])
            {
                var size = t.GetComponent<MeshFilter>().sharedMesh.bounds.size; float side = SideOf(part);
                if (part == H) PickUp(t, part, new Vector3(-halfX * 0.45f, size.z * 0.5f + 0.02f, halfZ - 0.45f), Quaternion.Euler(-80f, 0f, 0f), new Vector3(-halfX * 0.45f, 0f, halfZ - 1.25f));
                else { float z = transform.InverseTransformPoint(t.position).z - 0.2f; PickUp(t, part, new Vector3(side * (halfX - 0.3f - size.x * 0.5f), size.y * 0.5f + 0.02f, z), Quaternion.Euler(0f, 0f, side * -9f), new Vector3(side * (halfX - 1.15f), 0f, z)); }
            }
        }

        /// <summary>The wheel he is at comes off its hub and goes down by the wall on its own side.</summary>
        void TakeWheel()
        {
            int i = wheel; if (i < 0 || i >= wheelOff.Count || wheelOff[i]) i = wheelOff.IndexOf(false);
            if (i < 0) return;
            wheelOff[i] = true; wheelsGone++;
            var t = pieces[W][i]; var now = transform.InverseTransformPoint(t.position); float s = Mathf.Sign(now.x), wide = t.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, z = now.z + (now.z > 0f ? 0.7f : -0.25f);
            PickUp(t, W, new Vector3(s * (halfX - 0.85f), wide * 0.5f, z), Quaternion.Euler(0f, 0f, 90f), new Vector3(s * (halfX - 1.6f), 0f, z));
        }

        /// <summary>Into his arms. If they were still full, what was in them is down already.</summary>
        void PickUp(Transform t, int part, Vector3 to, Quaternion turn, Vector3 stand)
        {
            if (carry != null) { carry.t.localPosition = carry.to; carry.t.localRotation = carry.turn; }
            t.SetParent(transform, true); float side = SideOf(part);
            carry = new Load { t = t, part = part, to = to, turn = turn, stand = stand, start = t.localPosition, startTurn = t.localRotation,
                hold = part == W ? new Vector3(0f, 0.92f, 0.4f) : part == H ? new Vector3(0f, 1.02f, 0.42f) : new Vector3(0f, 0.98f, 0.44f),
                held = part == H ? Quaternion.Euler(78f, 0f, 0f) : Quaternion.Euler(0f, part == W ? -90f : side * -90f, 0f) };
        }

        /// <summary>He has hold of it, walks it over and sets it down.</summary>
        Vector3 Carry(Vector3 at, float dt)
        {
            var c = carry; c.up += dt; Part = -1;
            if (c.down < 0f && c.up > 0.4f)
            {
                at = Vector3.MoveTowards(at, Way(at, c.stand), 1.9f * dt);
                if ((c.stand - at).magnitude < 0.08f || c.up > 6f) { c.down = 0f; c.start = c.t.localPosition; c.startTurn = c.t.localRotation; }
            }
            if (c.down >= 0f)
            {
                c.down += dt; float k = Mathf.SmoothStep(0f, 1f, c.down / 0.5f);
                c.t.localPosition = Vector3.Lerp(c.start, c.to, k); c.t.localRotation = Quaternion.Slerp(c.startTurn, c.turn, k);
                if (c.down >= 0.5f) { CombatFx.Bump(transform.TransformPoint(new Vector3(c.to.x, 0.05f, c.to.z))); carry = null; }
                return at;
            }
            // up out of the car and to his chest, then with him, swaying a little with his steps
            float u = Mathf.SmoothStep(0f, 1f, c.up / 0.45f); var turnTo = man.localRotation * c.held; var to = man.localPosition + man.localRotation * c.hold + Vector3.up * 0.015f * Mathf.Sin(age * 9f) * Mathf.Clamp01(speed);
            c.t.localPosition = Vector3.Lerp(c.start, to, u) + Vector3.up * 0.1f * Mathf.Sin(u * Mathf.PI); c.t.localRotation = Quaternion.Slerp(c.startTurn, turnTo, u);
            return at;
        }

        /// <summary>His hands when they are on the part and not the wrench, in the world.</summary>
        bool Hands(out Vector3 r, out Vector3 l, out bool both)
        {
            r = l = Vector3.zero; both = true;
            if (carry != null)
            {
                float wide = carry.part == W ? 0.29f : carry.part == H ? 0.44f : 0.36f, low = carry.part == W ? 0f : -0.12f; var c = carry.t.position - man.forward * 0.05f;
                r = c + man.right * wide + Vector3.up * low; l = c - man.right * wide + Vector3.up * low; return true;
            }
            if (Part < 0 || Bolting(Part, hold)) return false;
            var at = CutPoint;
            if (Part == W) { float o = Mathf.InverseLerp(LugsOff, 1f, hold) * 0.14f; at += (man.position - at).normalized * o * 0.8f; r = at + man.right * 0.3f; l = at - man.right * 0.3f; return true; }
            if (Part == H) { r = at + man.right * 0.12f; l = at - man.right * 0.2f; both = hold > 0.04f; return true; }
            if (hold < Opened) { r = at; both = false; return true; }
            // the loose door by its window sill and its underside
            r = transform.TransformPoint(Hung(Part, new Vector3(SideOf(Part) * Car.Half * 0.86f, Car.Height * 0.62f, Car.DoorFront - 0.5f))); l = transform.TransformPoint(Hung(Part, new Vector3(SideOf(Part) * Car.Half * 0.86f, Car.Sill + 0.12f, Car.DoorFront - 0.35f)));
            if (SideOf(Part) > 0f) (r, l) = (l, r);
            return true;
        }
    }
}
