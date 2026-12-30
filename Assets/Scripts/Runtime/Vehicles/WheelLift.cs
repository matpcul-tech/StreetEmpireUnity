// The tow truck's wheel arm (Matthew, Dec 29: "Wheel arm instead of chain"): a beam out from under the bed, a bar across its end in front
// of the car's tires, and an arm at each side that swings round behind them. The car hangs from it by its front wheels and trails like a
// trailer (TowHitch), so its nose never goes into the truck. Folded against the bed when nothing is on it.
using System.Collections.Generic;
using StreetEmpire.City;
using StreetEmpire.Sim.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace StreetEmpire.Vehicles
{
    public class WheelLift : MonoBehaviour
    {
        /// <summary>Where the beam comes out from under the bed, in the truck's own space (tools/cars/tow_truck_back.py cleared the model there).</summary>
        static readonly Vector3 Root = new(0f, 0.6f, -2.85f);
        const float FoldedZ = -3.42f, FoldedY = 0.62f, Thick = 0.1f;
        Transform sleeve, beam, ram, head, bar, knuckle; readonly Transform[] arm = new Transform[2], side = new Transform[2], toe = new Transform[2], pin = new Transform[2], lamp = new Transform[2];
        static Material steel, paint, bright, red; static readonly Dictionary<(float, float), Mesh> bars = new();
        /// <summary>How far round behind the tires the arms are, 0 to 1.</summary>
        public float Shut { get; private set; }

        /// <summary>The arm on a truck: made once, folded.</summary>
        public static WheelLift Fit(Transform truck)
        {
            var have = truck.GetComponentInChildren<WheelLift>(true); if (have != null) return have;
            var go = new GameObject("Wheel lift"); go.transform.SetParent(truck, false); go.layer = truck.gameObject.layer; var l = go.AddComponent<WheelLift>(); l.Build(); l.Fold(); return l;
        }

        static Material Skin(string name, Color c, float smooth, float metal) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); return m; }

        void Build()
        {
            if (steel == null) steel = Skin("lift steel", new Color(0.1f, 0.103f, 0.11f), 0.48f, 0.55f); if (paint == null) paint = Skin("lift paint", new Color(0.4f, 0.03f, 0.025f), 0.55f, 0f); if (bright == null) bright = Skin("lift ram", new Color(0.62f, 0.64f, 0.66f), 0.8f, 0.9f); if (red == null) red = Skin("lift reflector", new Color(0.75f, 0.03f, 0.02f), 0.7f, 0f);
            sleeve = Bar("Sleeve", transform, 0.24f, 0.18f, paint); beam = Bar("Beam", transform, 0.17f, 0.12f, steel); ram = Bar("Ram", transform, 0.06f, 0.06f, bright);
            head = new GameObject("Head").transform; head.SetParent(transform, false); bar = Bar("Crossbar", head, 0.13f, Thick, steel); knuckle = Bar("Knuckle", head, 0.3f, 0.2f, paint);
            for (int i = 0; i < 2; i++)
            {
                arm[i] = new GameObject("Arm").transform; arm[i].SetParent(head, false); side[i] = Bar("Side", arm[i], 0.075f, Thick, steel); toe[i] = Bar("Toe", arm[i], 0.09f, 0.085f, steel);
                pin[i] = Bar("Pin", arm[i], 0.12f, 0.12f, paint); lamp[i] = Bar("Reflector", arm[i], 0.012f, 0.05f, red);
            }
        }

        Transform Bar(string name, Transform on, float wide, float tall, Material m)
        {
            var go = new GameObject(name); go.layer = gameObject.layer; go.transform.SetParent(on, false); go.AddComponent<MeshFilter>().sharedMesh = Section(wide, tall); var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.On; return go.transform;
        }

        /// <summary>A steel section one metre long from 0 along z, its long edges cut at 45 degrees so they catch the light.</summary>
        static Mesh Section(float w, float h)
        {
            if (bars.TryGetValue((w, h), out var have) && have != null) return have;
            float x = w / 2f, y = h / 2f, c = Mathf.Min(w, h) * 0.18f; var ring = new[] { new Vector2(-x + c, -y), new Vector2(x - c, -y), new Vector2(x, -y + c), new Vector2(x, y - c), new Vector2(x - c, y), new Vector2(-x + c, y), new Vector2(-x, y - c), new Vector2(-x, -y + c) };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % 8]; var o = new Vector3(b.y - a.y, a.x - b.x, 0f).normalized; int k = v.Count;
                v.Add(new Vector3(a.x, a.y, 0f)); v.Add(new Vector3(b.x, b.y, 0f)); v.Add(new Vector3(a.x, a.y, 1f)); v.Add(new Vector3(b.x, b.y, 1f)); for (int q = 0; q < 4; q++) n.Add(o); t.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
            }
            for (int e = 0; e < 2; e++) { int k = v.Count; foreach (var p in ring) { v.Add(new Vector3(p.x, p.y, e)); n.Add(e == 0 ? Vector3.back : Vector3.forward); } for (int i = 1; i < 7; i++) t.AddRange(e == 0 ? new[] { k, k + i + 1, k + i } : new[] { k, k + i, k + i + 1 }); }
            var m = new Mesh { name = "lift section" }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); bars[(w, h)] = m; return m;
        }

        static void Span(Transform t, Vector3 a, Vector3 b) { var d = b - a; float l = d.magnitude; t.localPosition = a; if (l > 1e-4f) t.localRotation = Quaternion.LookRotation(d); t.localScale = new Vector3(1f, 1f, Mathf.Max(0.001f, l)); }

        /// <summary>Folded up under the boom.</summary>
        public void Fold() => Set(new Vector3(0f, FoldedY, FoldedZ), 0f, 0.62f, 0.33f, 0f);

        /// <summary>At a car's front tires: the middle between their hubs in the truck's space, how the car stands against the truck, half the
        /// width between the tires and their size. Reach is how far out it is from folded, shut how far the arms are round behind them.</summary>
        public void Pose(Vector3 hubs, float turn, float half, float radius, float reach, float shut)
        {
            float low = hubs.y - radius * 0.7f, ahead = radius * 0.714f + 0.05f; var q = Quaternion.Euler(0f, turn, 0f); var at = new Vector3(hubs.x, low, hubs.z) + q * new Vector3(0f, 0f, ahead);
            Set(Vector3.Lerp(new Vector3(0f, FoldedY, FoldedZ), at, reach), turn * reach, Mathf.Lerp(0.62f, half, reach), radius, shut);
        }

        void Set(Vector3 at, float turn, float half, float radius, float shut)
        {
            Shut = shut; head.localPosition = at; head.localRotation = Quaternion.Euler(0f, turn, 0f); float x = half + 0.17f, back = radius * 1.428f + 0.1f;
            Span(bar, new Vector3(-x, 0f, 0f), new Vector3(x, 0f, 0f)); Span(knuckle, new Vector3(0f, 0.01f, -0.09f), new Vector3(0f, 0.01f, 0.13f));
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f; arm[i].localPosition = new Vector3(s * x, 0f, 0f); arm[i].localRotation = Quaternion.Euler(0f, s * 86f * (1f - shut), 0f);   // folded, they lie along the bar
                Span(side[i], Vector3.zero, new Vector3(0f, 0f, -back)); Span(toe[i], new Vector3(s * 0.037f, 0f, -back), new Vector3(-s * 0.36f, 0f, -back)); Span(pin[i], new Vector3(0f, -0.075f, 0f), new Vector3(0f, 0.075f, 0f)); Span(lamp[i], new Vector3(s * 0.042f, 0f, -back * 0.62f), new Vector3(s * 0.042f, 0f, -back * 0.42f));
            }
            var end = at + Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 0f, 0.08f); Span(beam, Root, end); var d = end - Root; Span(sleeve, Root + Vector3.forward * 0.3f, Root + d.normalized * Mathf.Min(d.magnitude * 0.62f, 0.75f));
            Span(ram, Root + new Vector3(0f, 0.2f, 0.05f), Root + d * 0.8f + new Vector3(0f, 0.08f, 0f));
        }

        /// <summary>The end of an arm (1 the truck's right), in the truck's space: where his hand is as he swings it shut.</summary>
        public Vector3 ArmEnd(int which) => transform.localPosition + head.localPosition + head.localRotation * (arm[which].localPosition + arm[which].localRotation * new Vector3(0f, 0f, -0.5f));
    }

    /// <summary>A car on the wheel arm: its front wheels held behind the truck, its back wheels on the road, coming along the way a trailer does.</summary>
    public static class TowHitch
    {
        /// <summary>The way the two meet: how far behind the truck's middle the car's front axle hangs.</summary>
        public static float AxleBehind(CarController truck, CarController car)
        {
            var t = truck.GetComponent<BoxCollider>(); var c = car.GetComponent<BoxCollider>(); car.Axles(out float front, out _, out _, out _);
            float tail = t != null ? t.size.z * 0.5f - t.center.z : 2.3f, nose = c != null ? c.size.z * 0.5f + c.center.z : 2.3f; return tail + TowJob.Gap + nose - front;
        }

        /// <summary>Put the car where the truck has it now. At once when it goes on or when something moved the truck across town.</summary>
        public static void Hang(CarController truck, CarController car, WheelLift lift, bool now, float dt)
        {
            if (truck == null || car == null || truck == car) return;
            car.Axles(out float front, out float rear, out float half, out float radius); var box = car.GetComponent<BoxCollider>(); float nose = box != null ? box.size.z * 0.5f + box.center.z : front + 0.8f;
            var f = truck.transform.forward; f.y = 0f; if (f.sqrMagnitude < 1e-6f) f = Vector3.forward; else f.Normalize(); float yaw = Mathf.Atan2(f.x, f.z), wheelbase = Mathf.Max(1f, front - rear), behind = AxleBehind(truck, car);
            var axle = truck.transform.position - f * behind; var was = car.transform.position + Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f) * new Vector3(0f, 0f, rear);
            float turn = now || (new Vector2(was.x - axle.x, was.z - axle.z)).magnitude > wheelbase + 6f ? yaw : TowJob.TrailYaw(axle.x, axle.z, was.x, was.z, yaw);
            if (truck.Speed < -0.2f) turn = Mathf.MoveTowardsAngle(turn * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 45f * dt) * Mathf.Deg2Rad;   // backing up, it is held straight: nobody has to steer a trailer
            float up = TowJob.Lift * wheelbase / Mathf.Max(wheelbase, nose - rear); var flat = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)); var foot = axle - flat * wheelbase; foot.y = truck.transform.position.y; foot.y = RoadGround.Height(foot, car.transform);
            float tip = Mathf.Atan2(truck.transform.position.y + up - foot.y, wheelbase) * Mathf.Rad2Deg; var q = Quaternion.Euler(-tip, turn * Mathf.Rad2Deg, 0f); var at = foot - q * new Vector3(0f, 0f, rear);
            car.hauled = true; car.rolling = truck.Speed; car.transform.SetPositionAndRotation(at, q); car.state.x = at.x; car.state.z = at.z; car.state.yaw = car.state.heading = turn; car.state.v = 0f;
            if (lift != null) lift.Pose(truck.transform.InverseTransformPoint(at + q * new Vector3(0f, radius, front)), Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, turn * Mathf.Rad2Deg), half, radius, 1f, 1f);
        }
    }
}
