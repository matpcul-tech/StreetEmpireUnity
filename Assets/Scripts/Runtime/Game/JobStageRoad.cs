// The mechanic's scenes on the street (Matthew, Dec 28: "can we do a better cinematic for the car breakdowns"): the very
// car he is fixing, cut like the chop shop cuts it (CarCut) so the hood lifts on its hinge over a real engine bay and a
// wheel comes off its hub, and the player in the body he wears doing the work.
//   Flat      down on the wheel with the lug wrench, a lug a tap, then the spare onto the hub
//   Battery   hood up, the booster's clamps onto the posts, then the switch: the engine shakes when it cranks
//   Overheat  hood up in the steam, coolant from the jug, the level climbing in the tank with its green band
//   Engine    the first quick repair: hood up, wrench in, the smoke thinning
//   Tow       the truck's wheel arm out under the car, its arms swung shut behind the front tires, then the nose goes up
// Like the other sets it only shows; the rules and clocks are in Sim/Jobs/Faults.cs and Tow.cs.
using System.Collections.Generic;
using StreetEmpire.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Game
{
    public partial class JobStage
    {
        Transform auto, hinge, badWheel, spare, wrench, jug, level, nut, jackPost, clampR, clampB, gear, truckAt; readonly List<Transform> lugs = new List<Transform>();
        LineRenderer wireR, wireB, pour; Light beamLamp; Material ready;
        float rHalf, rFront, rBack, rHoodBack, rHoodTop, rHoodLow, rSill, rRadius, engineTop, engineZ, hoodUp, lift, nextPuff, shudder; Vector3 rWheel;
        /// <summary>How far the hood is open (degrees), and how far the car's nose or wheel is off the road (m). Tests read them.</summary>
        public float HoodOpen => hoodUp;
        public float CarLift => lift;
        public bool HasHood => hinge != null;

        void ClearRoad()
        {
            auto = hinge = badWheel = spare = wrench = jug = level = nut = jackPost = clampR = clampB = gear = truckAt = null; wheelLift = null; lugs.Clear();
            foreach (var l in new[] { wireR, wireB, pour }) if (l != null) Destroy(l.gameObject);
            wireR = wireB = pour = null; beamLamp = null; ready = null; hoodUp = lift = nextPuff = shudder = nextSpark = jugTip = holdAge = 0f; homeOf = null;
        }

        void BuildRoad()
        {
            bool tow = view.Act == StageView.RoadTow; if (!BuildStreetPlate(tow)) Street(false);
            auto = new GameObject("Broken down car").transform; auto.SetParent(set, false);
            var cut = view.Car != null ? CarCut.From(view.Car) : null;
            if (cut != null)
            {
                rHalf = cut.Half; rFront = cut.Front; rBack = cut.Back; rHoodBack = cut.HoodBack; rHoodTop = cut.HoodTop; rHoodLow = cut.HoodLow; rSill = cut.Sill; rWheel = cut.WheelAt; rRadius = cut.WheelRadius;
                Pieces(cut, !tow);
            }
            else
            {
                rHalf = 0.9f; rFront = 2.2f; rBack = -2.2f; rHoodBack = 0.95f; rHoodTop = 0.95f; rHoodLow = 0.8f; rSill = 0.28f; rWheel = new Vector3(-0.9f, 0.33f, 1.4f); rRadius = 0.33f;
                if (view.Car != null) Copy(view.Car, auto);
            }
            var steel = M("steel", 0.4f, 0.42f, 0.45f, 0.6f); var dark = M("dark", 0.05f, 0.05f, 0.06f, 0.3f);
            if (tow) { auto.localPosition = new Vector3(0f, 0f, -3.4f); BuildTow(dark, steel); }
            else if (view.Act == Sim.Jobs.Fault.Flat) BuildFlat(cut, dark, steel);
            else BuildHood(dark, steel);
            float z = tow ? rFront - 2.4f : rFront;
            if (outside) StreetLight(z, tow); else { Spot(new Vector3(-2.7f, 2.9f, z + 1.3f), new Color(1f, 0.93f, 0.82f), 9f); Spot(new Vector3(2.4f, 2.7f, z + 0.4f), new Color(0.85f, 0.9f, 1f), tow ? 9f : 5f); Spot(new Vector3(-2.4f, 2.6f, z - 2.6f), new Color(1f, 0.9f, 0.75f), 4f); }
            // his toolbox on the road
            var box = new GameObject("Toolbox").transform; box.SetParent(set, false); box.localPosition = tow ? new Vector3(rHalf + 0.95f, 0f, hookZ - 1.15f) : view.Act == Sim.Jobs.Fault.Flat ? new Vector3(rWheel.x - 0.5f, 0f, rWheel.z - 1.25f) : new Vector3(-0.95f, 0f, z + 0.35f); box.localRotation = Quaternion.Euler(0f, 25f, 0f);
            if (Thing("toolbox", box) == null) { Box("Box", box, new Vector3(0f, 0.11f, 0f), new Vector3(0.48f, 0.2f, 0.22f), M("red", 0.62f, 0.07f, 0.06f, 0.4f)); Box("Lid", box, new Vector3(0f, 0.225f, 0f), new Vector3(0.49f, 0.03f, 0.23f), dark); Box("Grip", box, new Vector3(0f, 0.27f, 0f), new Vector3(0.2f, 0.03f, 0.03f), steel); }
            beamLamp = Spot(new Vector3(0f, 0.75f, z + 0.7f), new Color(1f, 0.95f, 0.8f), 0f);
            // where he starts, so he steps up to it
            Vector3 at = tow ? new Vector3(rHalf + 0.9f, 0f, hookZ - 0.8f) : view.Act == Sim.Jobs.Fault.Flat ? new Vector3(rWheel.x - 1.0f, 0f, rWheel.z - 0.5f) : new Vector3(0.3f, 0f, z + 0.75f);
            Me = new StageActor(set, "Mechanic", view.Player.transform, at, tow ? 300f : view.Act == Sim.Jobs.Fault.Flat ? 90f : 180f);
            if (outside) StreetShade(tow);
            PlayRoad();
        }

        /// <summary>The cut car, whole again: every piece where it was, the hood hung on its back edge and the front wheel loose.</summary>
        void Pieces(CarCut cut, bool open)
        {
            var sides = new Dictionary<Material, Material>(); float nearest = 1e6f;
            foreach (var p in cut.Pieces)
            {
                made.Add(p.Mesh);
                bool hood = open && p.Part == CarCut.Hood;
                if (hood && hinge == null) { hinge = new GameObject("Hood hinge").transform; hinge.SetParent(auto, false); hinge.localPosition = new Vector3(0f, rHoodTop, rHoodBack); }
                var go = new GameObject("Piece " + p.Part); go.transform.SetParent(hood ? hinge : auto, false); go.transform.localPosition = hood ? p.Center - hinge.localPosition : p.Center;
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var r = go.AddComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; var ms = new Material[p.Materials.Length];
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = p.Materials[i]; if (m == null) { ms[i] = M("trim", 0.09f, 0.09f, 0.1f, 0.25f); continue; }
                    if (!sides.TryGetValue(m, out var c)) { c = new Material(m) { name = m.name }; c.SetFloat("_Cull", (float)CullMode.Off); made.Add(c); sides[m] = c; }
                    ms[i] = c;
                }
                r.sharedMaterials = ms;
                if (p.Part != CarCut.Wheels) continue;
                float d = (p.Center - rWheel).magnitude; if (d < nearest) { nearest = d; badWheel = go.transform; }
            }
        }

        /// <summary>A vehicle as it is drawn in town, without its scripts. Gives back how far behind its middle it reaches.</summary>
        float Copy(Transform from, Transform to)
        {
            float tail = 0f;
            foreach (var r in from.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponentInParent<Vehicles.WheelLift>(true) != null) continue;   // the scene has its own, that moves
                bool shown = true; for (var up = r.transform; up != null && up != from; up = up.parent) shown &= up.gameObject.activeSelf; if (!shown) continue;   // a template is off as a whole: only its own parts count
                var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) continue;
                var lod = r.GetComponent<CarLod>(); if (!r.enabled && lod == null) continue;
                var go = new GameObject(r.gameObject.name); var t = go.transform; t.SetParent(to, false);
                t.localPosition = from.InverseTransformPoint(r.transform.position); t.localRotation = Quaternion.Inverse(from.rotation) * r.transform.rotation; t.localScale = r.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = lod != null && lod.lod0 != null ? lod.lod0 : f.sharedMesh;
                var c = go.AddComponent<MeshRenderer>(); c.sharedMaterials = r.sharedMaterials; c.shadowCastingMode = ShadowCastingMode.Off;
                var b = f.sharedMesh.bounds; for (int i = 0; i < 8; i++) tail = Mathf.Max(tail, -(t.localPosition + t.localRotation * Vector3.Scale(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z), t.localScale)).z);
            }
            return tail;
        }

        // ---------------------------------------------------------------- the props of each one

        void BuildFlat(CarCut cut, Material dark, Material steel)
        {
            for (int i = 0; i < Sim.Jobs.FaultJob.Lugs; i++) { var a = Lug(i); lugs.Add(Thing("lugnut", auto, a) ?? Can("Lug", auto, a, 0.03f, 0.03f, steel, Quaternion.Euler(0f, 0f, 90f))); }
            // the spare is the same wheel, stood by him until he lifts it on
            spare = new GameObject("Spare").transform; spare.SetParent(set, false);
            if (badWheel != null)
            {
                var g = new GameObject("Spare wheel"); g.transform.SetParent(spare, false);
                g.AddComponent<MeshFilter>().sharedMesh = badWheel.GetComponent<MeshFilter>().sharedMesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = badWheel.GetComponent<MeshRenderer>().sharedMaterials; r.shadowCastingMode = ShadowCastingMode.Off;
            }
            else Can("Spare wheel", spare, Vector3.zero, rRadius * 2f, 0.2f, dark, Quaternion.Euler(0f, 0f, 90f));
            var disk = Thing("rotor", auto, new Vector3(rWheel.x + 0.13f, rWheel.y, rWheel.z)); if (disk != null) disk.localScale = Vector3.one * (rRadius * 0.46f / 0.152f); else Can("Hub", auto, new Vector3(rWheel.x + 0.13f, rWheel.y, rWheel.z), rRadius * 0.9f, 0.05f, steel, Quaternion.Euler(0f, 0f, 90f));
            jackPost = new GameObject("Jack").transform; jackPost.SetParent(set, false); jackPost.localPosition = new Vector3(rWheel.x + 0.22f, 0f, rWheel.z - rRadius - 0.28f);
            var jack = Thing("jack", jackPost); if (jack != null) jack.localScale = new Vector3(1f, rSill / 0.28f, 1f); else { Box("Jack foot", jackPost, new Vector3(0f, 0.02f, 0f), new Vector3(0.24f, 0.04f, 0.24f), dark); Can("Jack post", jackPost, new Vector3(0f, rSill * 0.5f, 0f), 0.08f, rSill, M("red", 0.62f, 0.07f, 0.06f, 0.4f)); }
            wrench = Tool("Lug wrench", "lugwrench", steel, 0.36f);
        }

        /// <summary>The lugs round the hub, on the wheel's outer face, in the car's space.</summary>
        Vector3 Lug(int i) { float a = (0.5f + i / (float)Sim.Jobs.FaultJob.Lugs) * Mathf.PI * 2f, r = rRadius * 0.27f; return new Vector3(rWheel.x - 0.015f, rWheel.y + Mathf.Cos(a) * r, rWheel.z + Mathf.Sin(a) * r); }

        Transform Tool(string name, string model, Material m, float length)
        {
            var t = new GameObject(name).transform; t.SetParent(set, false); wrenchLong = length; if (Thing(model, t) != null) return t;
            Box("Shaft", t, new Vector3(0f, 0f, length * 0.5f), new Vector3(0.028f, 0.028f, length), m); Can("Socket", t, new Vector3(0f, 0f, length), 0.055f, 0.07f, m, Quaternion.Euler(0f, 0f, 90f)); return t;
        }

        void BuildHood(Material dark, Material steel)
        {
            // what is under the hood, sized to this car
            float wide = rHalf * 0.72f, e0 = rHoodBack + 0.1f, e1 = rFront - 0.3f, room = Mathf.Max(0.35f, e1 - e0), low = rSill; engineZ = (e0 + e1) * 0.5f; engineTop = Mathf.Max(low + 0.25f, rHoodLow - 0.14f);
            var iron = M("iron", 0.24f, 0.25f, 0.27f, 0.45f); var red = M("cover", 0.5f, 0.09f, 0.05f, 0.5f);
            Box("Engine bay", auto, new Vector3(0f, low + 0.02f, engineZ), new Vector3(wide * 2f, 0.04f, room + 0.2f), dark); Box("Firewall", auto, new Vector3(0f, (low + engineTop) * 0.5f, e0 - 0.04f), new Vector3(wide * 2f, engineTop - low, 0.04f), dark);
            nut = new GameObject("Engine").transform; nut.SetParent(auto, false); nut.localPosition = new Vector3(0f, engineTop, engineZ);
            // the motor itself; plain shapes only when it is not there
            if (MotorModel.Place(nut, new Vector3(0f, rHoodLow - 0.035f - engineTop, -0.02f), room * 0.94f, wide * 1.24f, (rHoodLow - 0.18f) * 1.35f) == null)
            {
                Box("Block", nut, new Vector3(0f, -(engineTop - low) * 0.5f, 0f), new Vector3(wide * 0.8f, engineTop - low, room * 0.72f), iron);
                foreach (float s in new[] { -1f, 1f }) { Box("Valve cover", nut, new Vector3(s * wide * 0.25f, 0.02f, 0f), new Vector3(wide * 0.24f, 0.08f, room * 0.62f), red, Quaternion.Euler(0f, 0f, s * -16f)); for (int i = 0; i < 4; i++) Can("Plug lead", nut, new Vector3(s * wide * 0.41f, -0.02f, (i - 1.5f) * room * 0.15f), 0.022f, 0.12f, dark, Quaternion.Euler(0f, 0f, s * 60f)); }
                Can("Air filter", nut, new Vector3(0f, 0.09f, -room * 0.06f), 0.28f, 0.08f, M("filter", 0.1f, 0.1f, 0.11f, 0.4f)); Can("Filter nut", nut, new Vector3(0f, 0.14f, -room * 0.06f), 0.04f, 0.03f, steel); Can("Belt wheel", nut, new Vector3(0f, -0.08f, room * 0.38f), 0.2f, 0.04f, steel, Quaternion.Euler(90f, 0f, 0f));
            }
            var hose = M("hose", 0.05f, 0.05f, 0.055f, 0.35f); if (Thing("hose", auto, new Vector3(-wide * 0.42f, engineTop - 0.05f, e1 - 0.06f), Quaternion.Euler(72f, -14f, 0f)) == null) Can("Hose", auto, new Vector3(-wide * 0.42f, engineTop - 0.05f, e1 - 0.06f), 0.05f, 0.26f, hose, Quaternion.Euler(72f, -14f, 0f));
            var core = Thing("radiator", auto, new Vector3(0f, (low + engineTop) * 0.5f, e1 + 0.06f)); if (core != null) core.localScale = new Vector3(wide * 1.5f / 1.2f, (engineTop - low) / 0.5f, 1f); else Box("Radiator", auto, new Vector3(0f, (low + engineTop) * 0.5f, e1 + 0.06f), new Vector3(wide * 1.5f, engineTop - low, 0.07f), M("radiator", 0.16f, 0.17f, 0.18f, 0.5f));
            neck = Thing("neck", auto, Neck() - Vector3.up * 0.02f); filler = Thing("radcap", auto, Neck() - Vector3.up * 0.02f, Quaternion.Euler(0f, 24f, 0f)); if (neck == null) Can("Filler", auto, Neck() - Vector3.up * 0.03f, 0.07f, 0.06f, steel);
            // the battery on the side he stands at, posts up
            var b = Battery(); if (Thing("battery", auto, b - Vector3.up * 0.083f) == null) { Box("Battery", auto, b - Vector3.up * 0.1f, new Vector3(0.26f, 0.18f, 0.17f), M("battery", 0.03f, 0.03f, 0.035f, 0.35f)); Box("Battery label", auto, b + new Vector3(0f, -0.008f, 0.03f), new Vector3(0.24f, 0.004f, 0.08f), M("yellow", 0.8f, 0.55f, 0.05f, 0.4f));
            foreach (float s in new[] { -1f, 1f }) Can("Post", auto, b + new Vector3(s * 0.08f, 0.005f, -0.03f), 0.03f, 0.04f, steel); }
            // the work light hung under the hood
            var lamp = Spot(new Vector3(-0.25f, rHoodTop + 0.42f, engineZ + 0.2f), new Color(1f, 0.95f, 0.85f), outside ? 0.45f : 1.6f); lamp.range = 3f;
            if (view.Act == Sim.Jobs.Fault.Battery)
            {
                gear = new GameObject("Booster").transform; gear.SetParent(set, false); gear.localPosition = new Vector3(rHalf + 0.12f, 0f, rFront + 0.32f);
                bool cart = Thing("charger", gear) != null;
                if (!cart) { Box("Cart", gear, new Vector3(0f, 0.42f, 0f), new Vector3(0.36f, 0.62f, 0.32f), M("yellow", 0.8f, 0.55f, 0.05f, 0.4f)); Box("Panel", gear, new Vector3(0f, 0.75f, 0f), new Vector3(0.34f, 0.05f, 0.3f), dark);
                foreach (float s in new[] { -1f, 1f }) Can("Cart wheel", gear, new Vector3(s * 0.2f, 0.1f, 0f), 0.2f, 0.05f, dark, Quaternion.Euler(0f, 0f, 90f)); }
                // the light that says when to crank; its own material, so it can change
                ready = new Material(Glow("booster", new Color(0.3f, 0.02f, 0.02f))); made.Add(ready); Shape(PrimitiveType.Sphere, "Crank light", gear, new Vector3(-0.07f, 0.768f, 0.03f), new Vector3(0.072f, 0.05f, 0.072f), ready);
                if (!cart) Can("Switch", gear, new Vector3(0.09f, 0.81f, 0f), 0.03f, 0.09f, steel);
                clampR = Thing("clamp-red", set) ?? Box("Red clamp", set, Vector3.zero, new Vector3(0.045f, 0.09f, 0.045f), M("red", 0.62f, 0.07f, 0.06f, 0.4f)); clampB = Thing("clamp-black", set) ?? Box("Black clamp", set, Vector3.zero, new Vector3(0.045f, 0.09f, 0.045f), M("grip", 0.14f, 0.14f, 0.15f, 0.4f));
                wireR = Line("Red cable", set, new Color(0.75f, 0.05f, 0.04f), 0.022f); wireB = Line("Black cable", set, new Color(0.03f, 0.03f, 0.035f), 0.022f);
            }
            else if (view.Act == Sim.Jobs.Fault.Overheat)
            {
                jug = new GameObject("Coolant").transform; jug.SetParent(set, false);
                if (Thing("jug", jug) == null) { Box("Jug", jug, new Vector3(0f, -0.02f, 0f), new Vector3(0.13f, 0.26f, 0.19f), M("bagblue", 0.12f, 0.4f, 0.6f, 0.5f)); Box("Label", jug, new Vector3(0f, -0.03f, 0f), new Vector3(0.134f, 0.1f, 0.15f), M("white", 0.9f, 0.9f, 0.9f, 0.1f)); Can("Spout", jug, new Vector3(0f, 0.14f, -0.06f), 0.05f, 0.07f, M("white", 0.9f, 0.9f, 0.9f, 0.1f)); }
                // the overflow tank on the camera's side, its level and the band to stop in
                var tank = new GameObject("Tank").transform; tank.SetParent(auto, false); tank.localPosition = new Vector3(-rHalf * 0.5f, engineTop - 0.08f, rFront - 0.42f); tank.localRotation = Quaternion.Euler(0f, -35f, 0f);
                bool bottle = Thing("tank", tank) != null; float gw = bottle ? 0.098f : 0.2f, gz = bottle ? 0f : 0f;
                if (!bottle) Box("Tank back", tank, new Vector3(0f, 0.17f, -0.03f), new Vector3(0.2f, 0.36f, 0.05f), M("white", 0.9f, 0.9f, 0.9f, 0.1f)); Box("Green band", tank, new Vector3(0f, 0.32f * 0.8f + 0.01f, 0.0f), new Vector3(gw, 0.32f * (Sim.Jobs.FaultJob.GreenHigh - Sim.Jobs.FaultJob.GreenLow), bottle ? 0.004f : 0.02f), Glow("band", new Color(0.05f, 0.7f, 0.15f)));
                level = new GameObject("Level").transform; level.SetParent(tank, false); level.localPosition = new Vector3(0f, 0.01f, bottle ? 0.002f : 0.015f); Box("Coolant level", level, new Vector3(0f, 0.16f, 0f), bottle ? new Vector3(0.06f, 0.32f, 0.004f) : new Vector3(0.09f, 0.32f, 0.02f), bottle ? Glow("coolant", new Color(0.02f, 0.26f, 0.62f)) : Glow("coolant", new Color(0.05f, 0.55f, 1.3f)));
                pour = Line("Pour", set, new Color(0.3f, 0.85f, 1.3f), 0.022f);
            }
            else wrench = Tool("Wrench", "wrench", steel, 0.235f);
        }

        Vector3 Neck() => new Vector3(0.02f, engineTop + 0.07f, rFront - 0.24f);
        Vector3 Battery() => new Vector3(rHalf * 0.46f, engineTop + 0.05f, rFront - 0.42f);

        Vehicles.WheelLift wheelLift; float hookZ, hookHalf, hookRadius;

        void BuildTow(Material dark, Material steel)
        {
            // the truck stands as far off as it does on the street, whatever size it is
            truckAt = new GameObject("Tow truck").transform; truckAt.SetParent(set, false); float tail = view.Truck != null ? Copy(view.Truck, truckAt) : 0f;
            truckAt.localPosition = new Vector3(0f, 0f, rFront - 3.4f + Sim.Jobs.TowJob.Gap + Mathf.Clamp(tail, 2f, 6f)); wheelLift = Vehicles.WheelLift.Fit(truckAt);
            hookHalf = Mathf.Abs(rWheel.x); hookRadius = rRadius; float front = rWheel.z; var from = view.Car != null ? view.Car.GetComponent<Vehicles.CarController>() : null; if (from != null) from.Axles(out front, out _, out hookHalf, out hookRadius); hookZ = front - 3.4f;
        }

        // ---------------------------------------------------------------- each frame

        void PlayRoad()
        {
            if (Me == null) return;
            bool on = view.Working && holdT <= 0f, done = holdT > 0f; float k = Mathf.Clamp01(view.K);
            Me.Left = Me.Right = null; Me.Look = 0f; Me.Twist = 0f; pointAt = null; shudder = Mathf.MoveTowards(shudder, 0f, dt * 1.6f);
            if (view.Act == StageView.RoadTow) PlayHook(on, done, k); else if (view.Act == Sim.Jobs.Fault.Flat) PlayFlat(on, done, k); else PlayHood(on, done, k);
            if (beamLamp != null) beamLamp.intensity = Mathf.MoveTowards(beamLamp.intensity, done && view.Act != StageView.RoadTow ? 6f : shudder * 4f, dt * 14f);
        }

        void PlayFlat(bool on, bool done, float k)
        {
            float push = Push(0.3f); int step = view.Step;
            // the corner sits down on the flat, comes up on the jack, and down again on the spare
            lift = Mathf.MoveTowards(lift, step == 0 ? 0f : done ? Mathf.Lerp(0.1f, 0f, holdAge / 0.9f) : 0.1f, dt * 0.16f);
            float sag = step == 0 ? 1.6f : 0f; auto.localRotation = Quaternion.Slerp(auto.localRotation, Quaternion.Euler(sag * 0.5f, 0f, sag), 1f - Mathf.Exp(-5f * dt)); auto.localPosition = new Vector3(0f, lift, 0f);
            jackPost.gameObject.SetActive(step > 0); jackPost.localScale = new Vector3(1f, 1f + lift / Mathf.Max(0.1f, rSill), 1f);
            var hub = new Vector3(rWheel.x, rWheel.y + lift, rWheel.z);
            bool off = step >= 2 || done;
            if (badWheel != null)
            {
                float go = off ? Mathf.SmoothStep(0f, 1f, clock / 0.7f) : 0f; if (done) go = 1f;
                // off the hub and laid on the road behind him
                Vector3 home = WheelHome(), away = new Vector3(rWheel.x - 0.75f, 0.13f - lift, rWheel.z + 1.05f);
                badWheel.localPosition = Vector3.Lerp(home + (off ? Vector3.left * 0.3f * Mathf.Clamp01(go * 4f) : Vector3.zero), away, go); badWheel.localRotation = Quaternion.Euler(0f, 0f, 90f * go); badWheel.localScale = new Vector3(1f, 0.93f, 1f);
            }
            for (int i = 0; i < lugs.Count; i++) { lugs[i].gameObject.SetActive(done || step == 0 || step == 1 && i >= view.Choice); lugs[i].localPosition = Lug(i); }
            spare.gameObject.SetActive(off); wrench.gameObject.SetActive(step < 2 && !done);
            Vector3 stand = new Vector3(rWheel.x - 0.62f, 0f, rWheel.z - 0.12f); bool there = Me.Go(stand, 1.4f, dt); if (there) Me.Turn(90f, dt);
            Me.Crouch = there ? 0.44f : 0f; Me.Lean = there ? 24f : 0f; Me.Nod = 10f;
            if (done)
            {
                float up = Mathf.Clamp01(holdAge / 0.8f); spare.localPosition = hub + SpareShift(); spare.localRotation = Quaternion.identity; Me.Crouch = Mathf.Lerp(0.44f, 0f, up); Me.Lean = Mathf.Lerp(24f, 4f, up);
                if (up < 0.7f) Me.Left = hub + new Vector3(-0.12f, rRadius * 0.7f, 0.12f);
            }
            else if (step >= 2)
            {
                float into = Mathf.SmoothStep(0f, 1f, k); var c = Vector3.Lerp(hub + new Vector3(-0.42f, 0.04f, 0f), hub, into); if (clock < 0.5f) c = Vector3.Lerp(new Vector3(rWheel.x - 0.45f, rRadius, rWheel.z - 0.25f), c, clock / 0.5f);
                spare.localPosition = c + SpareShift(); spare.localRotation = Quaternion.Euler((1f - into) * 20f, 0f, 0f); Me.Lean = 26f;
                if (there) { Me.Right = c + new Vector3(-0.1f, 0.02f, -rRadius * 0.92f); Me.Left = c + new Vector3(-0.1f, 0.02f, rRadius * 0.92f); }
            }
            else if (there)
            {
                // the wrench on the lug, thrown a quarter turn a tap; on the look over it, a hand along the tire
                var lug = Lug(Mathf.Clamp(view.Choice, 0, lugs.Count - 1)) + Vector3.up * lift; float a = (step == 0 ? 20f : 48f - 70f * push) * Mathf.Deg2Rad;
                if (step == 0) { Me.Left = hub + new Vector3(-0.08f, rRadius * 0.8f * Mathf.Cos(age * 1.8f), rRadius * 0.8f * Mathf.Sin(age * 1.8f)); Me.Right = new Vector3(rWheel.x - 0.35f, 0.62f, rWheel.z - 0.3f); }
                else { Me.Right = lug + new Vector3(-0.05f, Mathf.Sin(a) * 0.33f, -Mathf.Cos(a) * 0.33f); Me.Left = hub + new Vector3(-0.1f, rRadius * 0.75f, 0.14f); pointAt = lug; if (view.Tapped) { CombatFx.Sparks(set.TransformPoint(lug), 5); shake = 0.012f; } }
            }
            if (done) Look(new Vector3(rWheel.x - 2.7f, 1.45f, rWheel.z + 2.5f), new Vector3(-0.35f, 0.75f, rWheel.z - 0.3f), 50f);
            else if (step == 0) Look(new Vector3(rWheel.x - 2.3f, 1.35f, rWheel.z + 2.1f), new Vector3(rWheel.x - 0.2f, 0.62f, rWheel.z - 0.15f), 48f);
            else Look(new Vector3(rWheel.x - 1.55f, 1.0f, rWheel.z + 1.55f + Mathf.Sin(age * 0.3f) * 0.1f), new Vector3(rWheel.x - 0.2f, 0.62f, rWheel.z - 0.1f), 52f);
        }
        Vector3 wheelHome; Transform homeOf;
        Vector3 WheelHome() { if (homeOf != badWheel) { homeOf = badWheel; wheelHome = badWheel.localPosition; } return wheelHome; }
        /// <summary>From the outer face of the wheel to the middle of its mesh.</summary>
        Vector3 SpareShift() => badWheel != null ? WheelHome() - rWheel : new Vector3(0.1f, 0f, 0f);

        void PlayHood(bool on, bool done, float k)
        {
            int step = view.Step, act = view.Act; bool engine = act == StageView.RoadEngine; float push = Push(0.32f);
            float open = done ? holdAge > 0.7f ? 0f : 58f : engine || step > 0 ? 58f : 58f * Mathf.SmoothStep(0f, 1f, k * 1.25f);
            hoodUp = step == 0 && !engine && !done ? open : Mathf.MoveTowards(hoodUp, open, (done ? 130f : 90f) * dt);
            if (hinge != null) hinge.localRotation = Quaternion.Euler(-hoodUp, 0f, 0f);
            float ang = hoodUp * Mathf.Deg2Rad, len = rFront - rHoodBack - 0.1f; var lip = new Vector3(0f, rHoodTop + Mathf.Sin(ang) * len + (rHoodLow - rHoodTop) * Mathf.Cos(ang), rHoodBack + Mathf.Cos(ang) * len);
            // the engine rocks as it cranks, and runs with a tremble once it is fixed
            if (done && holdAge < 0.05f || view.Tapped && act == Sim.Jobs.Fault.Battery) { shudder = done ? 1f : 0.7f; shake = 0.015f; }
            float rock = Mathf.Sin(age * 58f) * (0.012f * shudder + (done ? 0.0025f : 0f)); if (nut != null) nut.localRotation = Quaternion.Euler(0f, 0f, rock * 90f); auto.localPosition = new Vector3(0f, rock * 0.35f, 0f);
            float side = act == Sim.Jobs.Fault.Battery ? rHalf * 0.5f : 0.3f; Vector3 stand = new Vector3(side, 0f, rFront + 0.36f); bool there = Me.Go(stand, 1.3f, dt); if (there) Me.Turn(180f, dt);
            Me.Crouch = 0.05f; Me.Lean = 26f; Me.Nod = 14f;
            if (!there) { Me.Lean = 0f; Me.Nod = 0f; }
            else if (done) { Me.Lean = 6f; Me.Nod = 6f; if (holdAge > 0.55f && holdAge < 1.3f) Me.Right = new Vector3(side - 0.18f, Mathf.Clamp(lip.y, 0.8f, 1.8f), Mathf.Min(lip.z + 0.04f, rFront)); }
            else if (step == 0 && !engine) { Me.Lean = Mathf.Lerp(24f, 4f, hoodUp / 58f); Me.Right = new Vector3(side - 0.2f, Mathf.Clamp(lip.y, 0.7f, 1.8f), lip.z + 0.03f); Me.Left = new Vector3(side + 0.22f, Mathf.Clamp(lip.y, 0.7f, 1.8f), lip.z + 0.03f); }
            else if (engine)
            {
                float a = on ? age * 9f : 0f; var at = nut.localPosition + new Vector3(0.12f, 0.03f, 0.12f); Me.Lean = 34f; pointAt = at;
                Me.Right = at + new Vector3(0.07f + Mathf.Sin(a) * 0.05f, 0.13f, 0.21f + Mathf.Cos(a) * 0.04f); Me.Left = new Vector3(side - 0.42f, engineTop + 0.12f, rFront - 0.12f);
                if (on && age > nextSpark) { nextSpark = age + 0.35f; CombatFx.Sparks(set.TransformPoint(at), 4); }
            }
            else if (act == Sim.Jobs.Fault.Battery) PlayCables(k, push);
            else PlayCoolant(on, k);
            // smoke or steam off it, thinning as the job goes
            float thick = done ? 0f : engine ? 1f - k : act == Sim.Jobs.Fault.Overheat ? 1f - 0.75f * (step > 0 ? k : 0f) : 0f;
            if (thick > 0.05f && age > nextPuff)
            {
                nextPuff = age + Mathf.Lerp(0.3f, 0.07f, thick); float g = engine ? 0.22f : 0.92f;
                CombatFx.Steam(set.TransformPoint(new Vector3(Mathf.Sin(age * 7f) * 0.25f, engineTop + 0.1f, Mathf.Min(engineZ + 0.25f, rFront - 0.2f))), new Color(g, g, g, 0.5f * thick));
            }
            // the cap comes off to pour, and goes back on
            if (filler != null) { bool off = act == Sim.Jobs.Fault.Overheat && step > 0 && !done; filler.localPosition = off ? Neck() + new Vector3(-0.13f, -0.055f, 0.03f) : Neck() - Vector3.up * 0.02f; }
            if (level != null) { level.localScale = new Vector3(1f, Mathf.Max(0.02f, done ? 0.8f : step > 0 ? k : 0.04f), 1f); }
            if (done) Look(new Vector3(-2.5f, 1.55f, rFront + 2.3f), new Vector3(0f, 0.95f, rFront - 0.4f), 50f);
            else if (step == 0 && !engine) Look(new Vector3(-2.2f, 1.55f, rFront + 1.7f), new Vector3(0.1f, 1.0f, rFront - 0.1f), 50f);
            else Look(new Vector3(-1.55f, 1.72f, rFront + 0.95f + Mathf.Sin(age * 0.3f) * 0.1f), new Vector3(act == Sim.Jobs.Fault.Battery ? 0.3f : 0.12f, engineTop + 0.2f, rFront - 0.18f), 54f);
        }
        float nextSpark, wrenchLong;

        void PlayCables(float k, float push)
        {
            Vector3 b = Battery(), red = b + new Vector3(0.08f, 0.06f, -0.03f), black = b + new Vector3(-0.08f, 0.06f, -0.03f), hold = new Vector3(b.x, b.y + 0.24f, b.z + 0.2f);
            bool on = view.Step >= 2; float r = on ? 1f : Mathf.SmoothStep(0f, 1f, k * 2.2f), l = on ? 1f : Mathf.SmoothStep(0f, 1f, k * 2.2f - 1.15f);
            clampR.localPosition = Vector3.Lerp(hold + Vector3.right * 0.13f, red, r); clampB.localPosition = Vector3.Lerp(hold - Vector3.right * 0.13f, black, l);
            // facing the car, his left hand is on the car's right
            if (!on) { Me.Left = clampR.localPosition + new Vector3(0f, 0.11f, 0.06f); Me.Right = clampB.localPosition + new Vector3(0f, 0.11f, 0.06f); if (k > 0.44f && k < 0.5f || k > 0.94f) { if (age > nextSpark) { nextSpark = age + 0.2f; CombatFx.Sparks(set.TransformPoint(k < 0.6f ? red : black), 6); } } return; }
            var sw = gear.localPosition + new Vector3(0.05f, 0.88f - push * 0.03f, 0f); Me.Lean = 14f; Me.Look = view.Beat ? -14f : -6f; Me.Left = sw; Me.Right = new Vector3(rHalf * 0.2f, engineTop + 0.14f, rFront - 0.1f);
            if (view.Tapped) CombatFx.Sparks(set.TransformPoint(view.Beat ? red : black), view.Beat ? 14 : 6);
        }

        void PlayCoolant(bool on, float k)
        {
            var n = Neck(); float tip = on ? 1f : 0f; Me.Lean = 20f;
            Me.Right = n + new Vector3(0.05f, 0.31f + 0.01f * Mathf.Sin(age * 3f), 0.2f); Me.Left = n + new Vector3(0.26f, 0.2f, 0.12f);
            jugTip = Mathf.MoveTowards(jugTip, tip, dt / 0.2f);
        }
        float jugTip;

        void PlayHook(bool on, bool done, float k)
        {
            float z = rFront - 3.4f, up = done ? 1f : Mathf.SmoothStep(0f, 1f, (k - 0.5f) * 2f); lift = 0.42f * up;
            // the nose goes up about the back wheels
            float pivot = rBack * 0.62f, deg = Mathf.Atan2(lift, rFront - pivot) * Mathf.Rad2Deg; var turn = Quaternion.Euler(-deg, 0f, 0f); auto.localRotation = turn; auto.localPosition = new Vector3(0f, 0f, -3.4f + pivot) + turn * new Vector3(0f, 0f, -pivot);
            // the arm comes out under the nose, he swings its arms shut behind the tires, then it lifts
            float reach = done ? 1f : Mathf.SmoothStep(0f, 1f, k * 4.5f), shut = done ? 1f : Mathf.SmoothStep(0f, 1f, (k - 0.2f) * 4.2f); var hubs = auto.localPosition + turn * new Vector3(0f, hookRadius, hookZ + 3.4f);
            wheelLift.Pose(hubs - truckAt.localPosition, 0f, hookHalf, hookRadius, reach, shut);
            bool low = k < 0.5f && !done; Vector3 stand = low ? new Vector3(rHalf + 0.6f, 0f, hookZ - 0.5f) : new Vector3(rHalf + 1f, 0f, hookZ - 0.75f); bool there = Me.Go(stand, 1.3f, dt);
            if (there) Me.Turn(low ? 318f : 320f, dt);
            if (low)
            {
                Me.Crouch = there ? 0.46f : 0f; Me.Lean = there ? 46f : 0f; Me.Nod = -6f;
                if (there) { Me.Right = truckAt.localPosition + wheelLift.ArmEnd(1) + new Vector3(0.03f, 0.08f, 0f); Me.Left = new Vector3(rHalf + 0.03f, 0.62f, hookZ - 0.18f); }
            }
            else
            {
                // clear of it, one hand up: bring it up, hold it there
                Me.Crouch = 0f; Me.Lean = 2f; Me.Nod = 6f; if (there) { float wave = done ? 0f : Mathf.Sin(age * 7f) * 0.07f; Me.Right = Me.At + new Vector3(-0.1f, 1.6f + wave, 0.42f); }
                if (on && age > nextSpark) { nextSpark = age + 0.3f; shake = 0.006f; }
            }
            // from his side: the truck's back, the wheel arm, the car's nose, and him at its front wheel
            Look(low ? new Vector3(3.5f, 1.2f, z + 1.15f) : new Vector3(4.1f, 1.45f, z + 1.5f), new Vector3(0.25f, low ? 0.6f : 0.85f, z - 0.3f), 54f);
        }

        void Chain(LineRenderer l, Vector3 a, Vector3 b, float slack)
        {
            const int n = 10; l.positionCount = n + 1;
            for (int i = 0; i <= n; i++) { float t = i / (float)n; l.SetPosition(i, Vector3.Lerp(a, b, t) - Vector3.up * slack * 4f * t * (1f - t)); }
        }

        /// <summary>After his pose: what he holds goes where his hands ended up, and the cables hang to it.</summary>
        void RoadProps()
        {
            if (wrench != null && wrench.gameObject.activeSelf)
            {
                // its head on what he turns, its handle through his palm
                var d = pointAt.HasValue ? set.TransformPoint(pointAt.Value) - Me.PalmR : Me.Root.forward - Vector3.up * 0.4f; if (d.sqrMagnitude > 1e-5f) wrench.SetPositionAndRotation(pointAt.HasValue ? set.TransformPoint(pointAt.Value) - d.normalized * Mathf.Max(wrenchLong, d.magnitude) : Me.PalmR, Quaternion.LookRotation(d));
            }
            if (jug != null)
            {
                bool held = view.Step > 0 && holdT <= 0f; jug.gameObject.SetActive(held); bool run = held && jugTip > 0.8f && view.Working; pour.enabled = run && CombatFx.Instance != null;
                if (held) { jug.localRotation = Quaternion.Euler(-95f * jugTip, 0f, 0f); jug.position = Me.PalmR - jug.TransformVector(new Vector3(0f, 0.06f, 0.095f)); }   // by its handle
                if (run) { var spout = set.InverseTransformPoint(jug.TransformPoint(new Vector3(0f, 0.18f, -0.06f))); Chain(pour, spout, Neck(), 0f); }
            }
            if (ready != null) ready.SetColor("_EmissionColor", view.Step >= 2 && view.Beat && holdT <= 0f || holdT > 0f ? new Color(0.1f, 3.4f, 0.4f) : new Color(0.7f, 0.04f, 0.03f));
            if (clampR != null && gear != null)
            {
                bool show = view.Step > 0 && holdAge < 0.4f; clampR.gameObject.SetActive(show); clampB.gameObject.SetActive(show); wireR.enabled = wireB.enabled = show && CombatFx.Instance != null;
                if (show) { Chain(wireR, gear.localPosition + new Vector3(-0.1f, 0.7f, -0.1f), clampR.localPosition + Vector3.up * 0.15f, 0.12f); Chain(wireB, gear.localPosition + new Vector3(-0.14f, 0.66f, -0.05f), clampB.localPosition + Vector3.up * 0.15f, 0.16f); }
            }
        }
    }
}
