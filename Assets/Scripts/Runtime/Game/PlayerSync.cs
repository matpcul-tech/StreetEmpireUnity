// Where the other players in the room are. The multiplayer assembly fills it from the network and reads our own pose from it;
// RemoteLooks and the minimap draw it. It knows nothing about the network, so it can be tested without one.
using System.Collections.Generic;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Game
{
    /// <summary>One player at one moment. Car is 0 on foot, else 1 + its place in PlayerSync.Cars.</summary>
    public struct PlayerPose
    {
        public ulong Id;
        public Vector3 At;
        public float Yaw;
        public int Car;
        public bool Down;
    }

    public static class PlayerSync
    {
        /// <summary>The cars a player can be in, by number on the wire. Only ever add to the end.</summary>
        public static readonly string[] Cars =
        {
            "sedan-clean", "sedan", "luxury-sedan", "coupe", "hatchback", "lowrider", "minivan", "pickup", "suv", "van",
            "supercar-hyper", "supercar-wedge", "supercar-gt", "luxury-coupe", "luxury-convertible", "luxury-suv",
            "city-bus", "tow-truck", "ambulance", "garbage-truck", "school-bus", "limo", "armored-truck", "dump-truck", "fire-engine", "swat-van", "semi-tractor",
            "cruiser", "dirt-bike", "sport-bike", "taxi",
        };
        /// <summary>A player not heard from for this long is not drawn as a body any more; the map keeps him for Forget.</summary>
        public const float Quiet = 0.7f, Forget = 6f;

        /// <summary>Moving from A, where he was drawn when the last word came, to B, over the time words have been taking.</summary>
        sealed class Track { public PlayerPose A, B; public float Since, Over; }
        static readonly Dictionary<ulong, Track> tracks = new Dictionary<ulong, Track>();
        static readonly List<ulong> gone = new List<ulong>();

        public static int Count => tracks.Count;
        public static void Clear() => tracks.Clear();

        /// <summary>1 + the car's number; a car the list does not know is sent as the family sedan.</summary>
        public static int CarCode(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return 1;
            int i = System.Array.IndexOf(Cars, kind);
            return i < 0 ? 1 : i + 1;
        }

        public static string CarName(int code) => code < 1 || code > Cars.Length ? null : Cars[code - 1];

        public static void Receive(PlayerPose pose, float now)
        {
            if (!tracks.TryGetValue(pose.Id, out var t)) { tracks[pose.Id] = new Track { A = pose, B = pose, Since = now, Over = 0.1f }; return; }
            // got in or out of a car, or was moved across town: go there, do not slide there
            bool jump = t.B.Car != pose.Car || (t.B.At - pose.At).sqrMagnitude > 20f * 20f || now - t.Since > Quiet;
            t.A = jump ? pose : Now(t, now); t.Over = jump ? 0.1f : Mathf.Lerp(t.Over, Mathf.Clamp(now - t.Since, 0.05f, 0.4f), 0.3f); t.B = pose; t.Since = now;
        }

        static PlayerPose Now(Track t, float now)
        {
            // carry on a little past the last word when the next one is late, then stop
            float k = Mathf.Clamp((now - t.Since) / t.Over, 0f, 1.5f); var p = t.B;
            p.At = Vector3.LerpUnclamped(t.A.At, t.B.At, k); p.Yaw = t.A.Yaw + Mathf.DeltaAngle(t.A.Yaw, t.B.Yaw) * k; return p;
        }

        /// <summary>The players we know of now, where to draw them, and whether they are fresh enough to draw as a body.</summary>
        public static void Read(float now, List<PlayerPose> into, List<bool> fresh)
        {
            into.Clear(); fresh.Clear(); gone.Clear();
            foreach (var pair in tracks)
            {
                var t = pair.Value;
                if (now - t.Since > Forget) { gone.Add(pair.Key); continue; }
                into.Add(Now(t, now)); fresh.Add(now - t.Since <= Quiet);
            }
            for (int i = 0; i < gone.Count; i++) tracks.Remove(gone[i]);
        }

        /// <summary>Our own pose, to send. False when there is no player in the city yet.</summary>
        public static bool TryLocal(out PlayerPose pose)
        {
            pose = default;
            var s = GameSession.Instance; if (s == null || s.player == null) return false;
            var t = s.player.transform; var user = s.player.GetComponent<StreetEmpire.Player.VehicleUser>(); var car = user != null ? user.Car : null;
            if (car != null)
            {
                string kind = car.stats != null ? car.stats.id : null;
                if (System.Array.IndexOf(Cars, kind) < 0) kind = CarLampSpots.KindOf(car.transform);
                t = car.transform; pose.Car = CarCode(kind);
            }
            pose.At = t.position; pose.Yaw = t.eulerAngles.y; pose.Down = s.playerHealth != null && s.playerHealth.Down;
            return true;
        }
    }
}
