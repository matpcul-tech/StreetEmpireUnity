// The cab and the bus in Matthew's pictures (Dec 29): each is cut into layers (tools/ride_plate.py) that stand one behind the other
// before the spot it was taken from, with the people between them and his street behind the windows. Live in it: who drives, who
// rides, the wheel, the meter and the money, and the street going by.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StreetEmpire.Game
{
    public partial class JobStage
    {
        // which of the two is up; both look back through the vehicle (-z), a little down, so the right of the picture is -x
        int ride; Transform rideStreet; Vector3 rideEye; float rideLens, rideDown, rideLow; const float BusFloor = 0.45f, RideFar = 7f;
        static readonly Texture2D[] ridePics = new Texture2D[3]; static int rideKept;
        /// <summary>Riding in the pictures: 1 the car, 2 the bus.</summary>
        public int Riding => ride;

        /// <summary>Have the pictures and the street ready before they get in. Only one of the two is kept.</summary>
        public static void WarmRide(int which)
        {
            if (Active) return;
            RideLoad(which); StreetPlate(NightAt(GameClock.Hour));
        }

        static bool RideLoad(int which)
        {
            if (rideKept != which) { for (int i = 0; i < 3; i++) if (ridePics[i] != null) { Destroy(ridePics[i]); ridePics[i] = null; } rideKept = which; }
            string name = which == 1 ? "plate-cab-" : "plate-bus-"; bool all = true; for (int i = 0; i < 3; i++) all &= Plate(ref ridePics[i], name + (i == 0 ? "back" : i == 1 ? "mid" : "near")) != null; return all;
        }

        Vector3 RideForward => new Vector3(0f, -Mathf.Sin(rideDown), -Mathf.Cos(rideDown)); Vector3 RideUp => new Vector3(0f, Mathf.Cos(rideDown), -Mathf.Sin(rideDown));
        /// <summary>Where a point of the picture is, that far in front of its camera.</summary>
        Vector3 InRide(float x, float y, float away) => rideEye + (RideForward + Vector3.left * ((x - 640f) / rideLens) + RideUp * ((360f - y) / rideLens)) * away;

        void RideLayer(int i, float away, Color tint)
        {
            var m = new Material(CombatFx.Instance.particleMat) { name = "Stage ride " + i, renderQueue = i == 0 ? 2950 : 2994 + i }; made.Add(m); m.SetTexture("_BaseMap", ridePics[i]); m.SetColor("_BaseColor", tint); m.SetFloat("_Cull", 0f);
            Shown("Ride layer " + i, set, new[] { InRide(0f, 720f, away), InRide(1280f, 720f, away), InRide(0f, 0f, away), InRide(1280f, 0f, away) }, new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, new[] { 0, 2, 1, 1, 2, 3 }, m);
        }

        /// <summary>The car (1) or the bus (2) from his pictures. False when they are not there (the plain one stands in).</summary>
        bool BuildRide(int which)
        {
            streetNight = NightAt(GameClock.Hour); if (CombatFx.Instance == null || CombatFx.Instance.particleMat == null || !RideLoad(which) || StreetPlate(streetNight) == null) return false;
            ride = which; plated = true; set.position += Vector3.right * 2000f; bool cab = which == 1;
            rideEye = cab ? new Vector3(0f, 1.41f, 0.85f) : new Vector3(0f, BusFloor + 1.22f, 2.03f); rideLens = cab ? 800f : 520f; rideDown = Mathf.Atan(cab ? 110f / 800f : 100f / 520f);
            // the street, blown up round the camera so that all of it stands behind the picture: it looks just the same from there
            StreetMesh(!cab, 0f); rideStreet = set.Find("Street"); rideStreet.localScale *= RideFar; RideAlong(0f);
            var tint = streetNight ? (cab ? new Color(0.72f, 0.66f, 0.6f) : new Color(1.2f, 1.2f, 1.2f)) : (cab ? new Color(1.35f, 1.33f, 1.3f) : new Color(1.55f, 1.52f, 1.48f));
            RideLayer(0, cab ? 2.7f : 6f, tint); RideLayer(1, cab ? 1.07f : 2.01f, tint); RideLayer(2, cab ? 0.3f : 1f, tint);

            var key = new GameObject("Ride light").AddComponent<Light>(); key.transform.SetParent(set, false); key.type = LightType.Directional; key.shadows = LightShadows.Soft; key.shadowStrength = 0.7f; key.GetUniversalAdditionalLightData().usePipelineSettings = false; key.shadowBias = 1.4f; key.shadowNormalBias = 1.8f;
            if (cab)
            {
                // by day through the windshield and the side; by night the street lamps, and the small lamp in the roof
                key.transform.localRotation = Quaternion.LookRotation(streetNight ? new Vector3(0.5f, -0.9f, -0.5f) : new Vector3(0.45f, -0.8f, -0.8f)); key.color = streetNight ? new Color(1f, 0.7f, 0.42f) : new Color(1f, 0.96f, 0.9f); key.intensity = streetNight ? 0.45f : 0.95f;
                Spot(new Vector3(0f, 1.5f, -0.55f), new Color(1f, 0.86f, 0.66f), streetNight ? 0.5f : 0.35f).range = 2f; SeatCab();
            }
            else
            {
                key.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.12f, -1f, -0.35f)); key.color = new Color(0.94f, 0.97f, 1f); key.intensity = streetNight ? 0.8f : 1f;
                for (int i = 0; i < 2; i++) Spot(new Vector3(0f, BusFloor + 2f, 0.9f - i * 1.9f), new Color(0.93f, 0.97f, 1f), 1.6f).range = 4f; BoardBus();
            }
            Grade(set, made);
            return true;
        }

        /// <summary>The street, this far along behind them.</summary>
        void RideAlong(float z) { var p = new Vector3(0f, 0f, z); rideStreet.localPosition = rideEye + (p - rideEye) * RideFar; }

        void SeatCab()
        {
            var him = Extra(0, "Passenger", new Vector3(0.2f, CarFloor, -0.92f), 0f); him.Seat = SeatTop - CarFloor + 0.06f;
            Me = new StageActor(set, "Driver", view.Player.transform, new Vector3(-0.39f, CarFloor, -0.02f), 0f) { Seat = SeatTop - CarFloor };
            var trim = M("wheel", 0.045f, 0.045f, 0.05f, 0.35f); Solid(Hoop(new Vector3(-0.39f, 1.09f, 0.35f), 0.19f, 0.016f, trim, 24f));
            // on the dash: the cab's meter, or his phone when it is his own car
            bool own = view.Act == 1; var at = InRide(640f, own ? 556f : 562f, 0.62f); Box("Meter", set, at, own ? new Vector3(0.125f, 0.062f, 0.012f) : new Vector3(0.13f, 0.05f, 0.07f), M("dark", 0.05f, 0.05f, 0.06f, 0.3f));
            hot = Glow("meter", new Color(0.4f, 0.05f, 0.03f)); Box("Meter face", set, at + new Vector3(0f, 0f, own ? 0.007f : 0.036f), own ? new Vector3(0.115f, 0.053f, 0.002f) : new Vector3(0.105f, 0.027f, 0.002f), hot);
            cash = Box("Cash", set, Vector3.zero, new Vector3(0.14f, 0.012f, 0.07f), M("cash", 0.28f, 0.5f, 0.28f, 0.1f)); cash.gameObject.SetActive(false);
        }

        /// <summary>As PlayCab, for the seats and the camera of the picture.</summary>
        void PlayCabRide()
        {
            var v = view; var him = Others[0]; float t = age; Color on = v.Act == 1 ? new Color(0.35f, 1.1f, 2.2f) : new Color(3.2f, 0.45f, 0.12f);
            Me.Left = new Vector3(-0.55f, 1.17f, 0.36f); Me.Right = new Vector3(-0.24f, 1.17f, 0.36f); Me.Lean = 2f; him.Lean = 6f; him.Left = him.Right = null; him.Look = -10f; him.Nod = 0f;
            float back = Bump(t, 0.5f, 2.1f); Me.Look = 58f * back; Me.Twist = 14f * back;
            if (v.Step == 0)
            {
                float slide = Mathf.SmoothStep(0f, 1f, t / 0.9f); him.At.x = Mathf.Lerp(0.62f, 0.19f, slide);
                him.Lean = Mathf.Lerp(26f, 6f, slide) + 10f * Bump(t, 1f, 2.4f); him.Right = Bump(t, 0.9f, 2.4f) > 0.05f ? new Vector3(0.3f, 1.2f + 0.05f * Mathf.Sin(t * 9f), -0.45f) : (Vector3?)null;
                bool set2 = t > 2.45f; if (t > 2.2f && t < 2.8f) Me.Right = InRide(660f, 540f, 0.66f); hot.SetColor("_EmissionColor", set2 ? on : on * 0.12f);
                // and off they go: it sits them back a little
                float go = Mathf.Max(0f, t - 2.7f); RideAlong(-Mathf.Min(3.6f, 0.9f * go * go)); him.Lean -= 5f * Mathf.Clamp01(go * 3f);
                return;
            }
            // the last of the way, and it stops
            float stop = Mathf.Clamp01(1f - t / 0.8f); RideAlong(1.1f * stop * stop);
            hot.SetColor("_EmissionColor", on * (Mathf.Repeat(t, 0.5f) < 0.3f ? 1f : 0.3f));
            float give = Bump(t, 0.35f, 2.6f); him.Lean = 6f + 20f * give + 6f * Bump(t, 0f, 0.8f); him.Left = Vector3.Lerp(new Vector3(0.12f, 0.95f, -0.6f), new Vector3(0.03f, 1.16f, -0.3f), give);
            bool took = t > 1.5f; if (t > 0.6f && t < 2.5f) Me.Right = took ? Vector3.Lerp(new Vector3(-0.02f, 1.16f, -0.16f), new Vector3(-0.2f, 1.05f, 0.25f), (t - 1.5f) / 0.7f) : new Vector3(-0.02f, 1.16f, -0.16f);
            cash.gameObject.SetActive(t > 0.4f && t < 2.5f); cashIn = took ? Me : him;
            him.Nod = v.Choice >= 4 ? 8f * Mathf.Sin(t * 5f) * Bump(t, 1.4f, 2.6f) : 0f; if (v.Choice < 4 && t > 1.6f) him.Look = 26f * Mathf.Sin((t - 1.6f) * 6f) * Mathf.Exp(-(t - 1.6f));
        }

        // where they come in at the door, and the fare box beside it
        static readonly Vector3 BusDoor = new Vector3(1.3f, 0f, 0.62f), FareTop = new Vector3(1.04f, BusFloor + 1f, 0.78f);

        void BoardBus()
        {
            Me = view.Act == 0 ? new StageActor(set, "Driver", view.Player.transform, new Vector3(-1.03f, BusFloor, 0.6f), 0f) { Seat = 0.55f }
                : new StageActor(set, "Driver", view.Player.transform, new Vector3(-0.35f, BusFloor, 0.6f), 70f);
            int n = view.Others != null ? view.Others.Length : 0;
            for (int i = 0; i < n; i++) Extra(i, view.Act == 0 ? "Rider" : "Rowdy", view.Act == 0 ? new Vector3(2.6f + i * 0.7f, BusFloor, BusDoor.z) : new Vector3(0.28f, BusFloor, 0.6f), -90f);
            hot = Glow("fare", new Color(0.1f, 0.5f, 0.2f)); Box("Fare light", set, InRide(196f, 389f, 0.97f), new Vector3(0.07f, 0.009f, 0.004f), hot, Quaternion.Euler(0f, 0f, -5f));
            foreach (var o in Others) ChopRoom.Shade(ref streetSoft, made, o.Root, Vector3.zero, new Vector2(0.8f, 0.8f), 0.55f); if (view.Act != 0) ChopRoom.Shade(ref streetSoft, made, Me.Root, Vector3.zero, new Vector2(0.8f, 0.8f), 0.55f);
        }

        void PlayBusRide()
        {
            const float fl = BusFloor; if (view.Act == 1) { PlayRowdyRide(); return; }
            Me.Left = new Vector3(-1.19f, fl + 1.02f, 0.94f); Me.Right = new Vector3(-0.85f, fl + 1.06f, 0.94f); Me.Lean = 3f;
            float greet = 0f; bool paid = false;
            for (int i = 0; i < Others.Count; i++)
            {
                // in at the door, a tap on the fare box, down the aisle, and a seat by it: the second row on their left first
                var r = Others[i]; float t = age - i * 1.05f; r.Right = null; if (t < 0f) continue;
                float side = i % 4 == 0 || i % 4 == 2 ? 1f : -1f; bool second = i % 4 == 0 || i % 4 == 3; float row = (second ? -0.5f : 0.2f) - i / 4 * 1.5f;
                if (r.Seat > 0f) { r.Turn(0f, dt); r.Look = 14f * Mathf.Sin(age * 0.5f + i * 2f); continue; }
                if (r.At.x > 0.72f && r.At.z > 0.45f) { r.Go(new Vector3(0.7f, 0f, BusDoor.z), 1.9f, dt); if (r.At.x < 1.45f) { r.Right = FareTop; greet = 1f; } paid |= r.At.x < 1.1f; }
                else if (r.At.z > row + 0.06f && Mathf.Abs(r.At.x) > 0.06f) r.Go(new Vector3(0f, 0f, Mathf.Max(row + 0.05f, 0.35f)), 1.6f, dt);
                else if (r.At.z > row + 0.06f) r.Go(new Vector3(0f, 0f, row + 0.05f), 1.6f, dt);
                else if (r.Go(new Vector3(side * 0.5f, 0f, row), 1.3f, dt)) r.Seat = 0.5f;
            }
            hot.SetColor("_EmissionColor", paid ? new Color(0.4f, 3f, 0.8f) : new Color(0.05f, 0.25f, 0.1f));
            Me.Look = 56f * greet; Me.Nod = 7f * Mathf.Sin(age * 6f) * greet;
        }

        /// <summary>He shoves him back to the door a bit at a time, and out.</summary>
        void PlayRowdyRide()
        {
            const float fl = BusFloor, z = 0.6f; var him = Others.Count > 0 ? Others[0] : null; bool done = holdT > 0f; float k = done ? 1f : view.K;
            float x = done && good ? Mathf.Min(2.9f, 1.0f + holdAge * 1.9f) : Mathf.Lerp(0.28f, 1.0f, k);
            if (him != null)
            {
                him.At = new Vector3(x + (view.Working ? Mathf.Sin(age * 17f) * 0.012f : 0f), x > 1.45f ? 0.15f : fl, z); him.Turn(-90f, dt);
                bool swing = !view.Working && !done; him.Lean = view.Working ? -8f : 8f; him.Right = swing ? new Vector3(x - 0.42f, fl + 1.35f + 0.12f * Mathf.Sin(age * 7f), z + 0.1f) : new Vector3(x - 0.3f, fl + 1.2f, z + 0.15f); him.Left = new Vector3(x - 0.3f, fl + 1.15f, z - 0.17f);
            }
            float mx = Mathf.Min(x, 1.0f) - 0.66f; Me.At = new Vector3(mx, fl, z); Me.Turn(90f, dt); Me.Lean = view.Working ? 20f : 4f;
            if (!done) { Me.Right = new Vector3(mx + 0.5f, fl + 1.22f, z - 0.13f); Me.Left = new Vector3(mx + 0.5f, fl + 1.22f, z + 0.13f); } else { Me.Right = new Vector3(mx + 0.4f, fl + 1.35f, z - 0.15f); Me.Left = null; }
        }

        /// <summary>The camera stays where the picture was taken from and always inside its edges: as wide as the screen lets it be, higher
        /// or lower where a wide screen cuts it, and slowly out.</summary>
        void RideShoot()
        {
            if (streetNight || ride == 2) { RoomAir(0.12f); var a = ride == 2 ? new Color(0.24f, 0.25f, 0.27f) : new Color(0.15f, 0.125f, 0.105f); RenderSettings.ambientSkyColor = a; RenderSettings.ambientEquatorColor = a * 0.85f; RenderSettings.ambientGroundColor = a * 0.5f; }
            else { RenderSettings.ambientSkyColor = new Color(0.4f, 0.42f, 0.45f); RenderSettings.ambientEquatorColor = new Color(0.36f, 0.355f, 0.345f); RenderSettings.ambientGroundColor = new Color(0.2f, 0.19f, 0.18f); RenderSettings.reflectionIntensity = 0.25f; }
            RenderSettings.fogStartDistance = 5000f; RenderSettings.fogEndDistance = 6000f;   // the street out there is blown up; its air is in the picture (DayCycle puts the town's back)
            shake = Mathf.MoveTowards(shake, 0f, dt * 0.25f); float t = Time.time;
            float half = Mathf.Min(640f / Mathf.Max(0.5f, cam.aspect), 360f) * (0.95f - 0.06f * Mathf.Exp(-0.8f * age)), mid = Mathf.Clamp(ride == 1 ? 345f : view.Act == 1 ? 285f : 315f, half + 10f, 710f - half);
            cam.fieldOfView = 2f * Mathf.Atan(half / rideLens) * Mathf.Rad2Deg; cam.nearClipPlane = 0.05f; cam.farClipPlane = 420f;
            var hand = new Vector3(Mathf.Sin(t * 0.9f), Mathf.Sin(t * 1.3f), 0f) * (ride == 1 ? 0.0025f : 0.005f) + new Vector3(Mathf.Sin(t * 61f), Mathf.Sin(t * 73f), 0f) * shake * 0.3f;
            cam.transform.SetPositionAndRotation(set.TransformPoint(rideEye + hand), Quaternion.LookRotation(RideForward + RideUp * ((360f - mid) / rideLens)));
        }

        /// <summary>A round steering wheel with its spokes, tipped back.</summary>
        Transform Hoop(Vector3 at, float radius, float thick, Material m, float tip)
        {
            const int n = 48, k = 10; var v = new Vector3[(n + 1) * (k + 1)]; var tri = new int[n * k * 6];
            for (int i = 0, q = 0; i <= n; i++) for (int j = 0; j <= k; j++, q++) { float a = i / (float)n * Mathf.PI * 2f, b = j / (float)k * Mathf.PI * 2f, r = radius + thick * Mathf.Cos(b); v[q] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, thick * Mathf.Sin(b)); }
            for (int i = 0, q = 0; i < n; i++) for (int j = 0; j < k; j++) { int a = i * (k + 1) + j; tri[q++] = a; tri[q++] = a + k + 1; tri[q++] = a + 1; tri[q++] = a + 1; tri[q++] = a + k + 1; tri[q++] = a + k + 2; }
            var mesh = new Mesh { name = "Wheel", vertices = v, triangles = tri }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); made.Add(mesh);
            var go = new GameObject("Wheel"); go.transform.SetParent(set, false); go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(tip, 0f, 0f); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = m;
            Box("Hub", go.transform, new Vector3(0f, -0.01f, 0.01f), new Vector3(radius * 0.7f, radius * 0.5f, 0.03f), m); Box("Spoke", go.transform, new Vector3(0f, 0f, 0.008f), new Vector3(radius * 1.95f, 0.028f, 0.014f), m); Box("Spoke", go.transform, new Vector3(0f, -radius * 0.5f, 0.008f), new Vector3(0.03f, radius, 0.014f), m);
            return go.transform;
        }
    }
}
