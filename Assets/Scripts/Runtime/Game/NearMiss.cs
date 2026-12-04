// Fun audit 3: a close pass pays. Driving past a person or another car at speed with about a meter to spare, and
// not touching them, drops a little cash and one line. A run of them in a row pays more each time. Hitting someone
// pays nothing and brings heat as before, so missing is always the better deal.
using System.Collections.Generic;
using StreetEmpire.Player;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class NearMiss : MonoBehaviour
    {
        public static bool On = true;
        /// <summary>Slower than this (m/s, about 30 km/h) nothing counts: creeping past someone is not a close pass.</summary>
        public const float MinSpeed = 8.5f;
        /// <summary>How far to the side their middle may be as they go by (meters from the car's center line).</summary>
        public const float PersonNear = 2.0f, PersonTouch = 1.15f, CarNear = 3.0f, CarTouch = 1.95f;
        public const float ChainSeconds = 4f;
        public int Count { get; private set; }
        public int Chain { get; private set; }
        public int Paid { get; private set; }

        readonly Dictionary<int, float> ahead = new();    // who was ahead of the bumper last frame, and by how much
        readonly Dictionary<int, float> paidAt = new();
        NpcBody[] people = new NpcBody[0]; float scanT, chainT, speedWas;

        /// <summary>What one pass is worth: nothing if it was a touch, too wide or too slow.</summary>
        public static int Worth(float side, bool person, float speed, int chain)
        {
            side = Mathf.Abs(side);
            if (Mathf.Abs(speed) < MinSpeed) return 0;
            if (side < (person ? PersonTouch : CarTouch) || side > (person ? PersonNear : CarNear)) return 0;
            return Mathf.Min(25, 4 + Mathf.FloorToInt(Mathf.Abs(speed) / 6f) + 3 * Mathf.Max(0, chain));
        }

        void Update()
        {
            var s = GameSession.Instance; if (!On || s == null || s.player == null) return;
            if (chainT > 0f) { chainT -= Time.deltaTime; if (chainT <= 0f) Chain = 0; }
            var user = s.player.GetComponent<VehicleUser>(); var car = user != null ? user.Car : null;
            if (car == null) { ahead.Clear(); speedWas = 0f; return; }
            float speed = Mathf.Abs(car.Speed);
            // a hit scrubs speed: a sharp drop inside one frame voids whatever was about to be counted
            bool struck = speedWas > MinSpeed && speed < speedWas * 0.8f; speedWas = speed;
            if (struck) { ahead.Clear(); Chain = 0; return; }
            if (speed < MinSpeed) { ahead.Clear(); return; }
            scanT -= Time.deltaTime;
            if (scanT <= 0f) { scanT = 0.7f; people = FindObjectsByType<NpcBody>(FindObjectsSortMode.None); }
            var t = car.transform; Vector3 at = t.position, fwd = t.forward, right = t.right;
            foreach (var b in people)
            {
                if (b == null || !b.isActiveAndEnabled) continue;
                Judge(b.GetInstanceID(), b.transform.position - at, fwd, right, true, speed, b.InVehicleTumble, s);
            }
            foreach (var c in JobCar.All)
            {
                if (c == null || c.transform == t) continue;
                Judge(c.GetInstanceID(), c.transform.position - at, fwd, right, false, speed, false, s);
            }
        }

        void Judge(int id, Vector3 to, Vector3 fwd, Vector3 right, bool person, float speed, bool hit, GameSession s)
        {
            to.y = 0f;
            if (to.sqrMagnitude > 14f * 14f) { ahead.Remove(id); return; }
            float f = Vector3.Dot(to, fwd);
            bool was = ahead.TryGetValue(id, out float before);
            ahead[id] = f;
            // they were in front and are now level with the seat or behind it: this is the frame they went by
            if (!was || before <= 0f || f > 0f || hit) return;
            if (paidAt.TryGetValue(id, out float last) && Time.time - last < 6f) return;
            int pay = Worth(Vector3.Dot(to, right), person, speed, Chain);
            if (pay <= 0) return;
            paidAt[id] = Time.time; Count++; Chain++; chainT = ChainSeconds; Paid += pay;
            s.cash += pay;
            if (string.IsNullOrEmpty(s.Message)) s.Say(Chain > 1 ? $"Close pass x{Chain}. +${pay}" : $"Close pass. +${pay}", 1.4f);
        }
    }
}
