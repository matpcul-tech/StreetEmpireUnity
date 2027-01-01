// A moving vehicle and a person on foot. The car is not a rigidbody, so a character controller that overlaps
// the body gets shoved out along the bumper and rides there. This throws them to the side instead, and knocks
// them down once the car is actually moving. Nothing bloody: the same fall the fists already use.
using System.Collections.Generic;
using UnityEngine;

namespace StreetEmpire.Game
{
    public static class VehicleHit
    {
        /// <summary>Under this speed a contact only steps them aside. At this speed and over, they go down.</summary>
        public const float KnockSpeed = 3.2f;
        const float ShoveSpeed = 0.45f;
        static readonly Collider[] hits = new Collider[24];
        static readonly HashSet<int> seen = new();

        /// <summary>Anyone standing in the body is thrown clear. blamePlayer charges the existing run-over heat.</summary>
        public static void Strike(BoxCollider box, Vector3 pos, Quaternion rot, float speed, Vector3 heading, GameObject source, bool blamePlayer)
        {
            if (box == null || source == null || Mathf.Abs(speed) < ShoveSpeed) return;
            heading.y = 0f;
            if (heading.sqrMagnitude < 1e-6f) heading = rot * Vector3.forward;
            else heading.Normalize();
            var right = rot * Vector3.right; right.y = 0f;
            if (right.sqrMagnitude < 1e-6f) right = Vector3.Cross(Vector3.up, heading);
            right.Normalize();
            var center = pos + rot * box.center;
            var half = box.size * 0.5f + new Vector3(0.12f, 0.08f, 0.18f);
            int n = Physics.OverlapBoxNonAlloc(center, half, hits, rot, ~0, QueryTriggerInteraction.Ignore);
            seen.Clear();
            bool knock = !Peace.On && Mathf.Abs(speed) >= KnockSpeed;   // Peace: they jump out of the way
            for (int i = 0; i < n; i++)
            {
                var other = hits[i];
                if (other == null || other.transform.IsChildOf(source.transform)) continue;
                var body = other.GetComponent<NpcBody>() ?? other.GetComponentInParent<NpcBody>();
                if (body == null || !seen.Add(body.GetInstanceID())) continue;
                if (body.InVehicleTumble || body.IsDown) continue;
                var to = body.transform.position - center; to.y = 0f;
                float side = Vector3.Dot(to, right);
                float sign = Mathf.Abs(side) < 0.08f ? 1f : Mathf.Sign(side);
                var away = right * sign;
                var spot = center + away * (half.x + 1.2f) - heading * 0.45f;
                spot.y = body.transform.position.y;
                var health = body.GetComponent<Health>();
                if (knock && blamePlayer && health != null && !health.Down) ApplyHeat(body);
                float spd = Mathf.Abs(speed);
                var vel = away * Mathf.Clamp(spd * 0.5f, 4f, 8f);
                vel.y = Mathf.Clamp(spd * 0.12f, 1.2f, 2.4f);
                body.ThrowFromVehicle(spot, vel, knock, source);
            }
        }

        /// <summary>runOverPed and runOverOther from police.json. Crew fights and the opening brawl stay free of heat,
        /// the same as a punch.</summary>
        static void ApplyHeat(NpcBody body)
        {
            var s = GameSession.Instance;
            if (s == null || s.police == null || s.police.heatSources == null) return;
            if (body.GetComponent<Brawler>() != null || body.GetComponent<TurfGuard>() != null) return;
            string id = body.GetComponent<Cop>() != null ? "runOverOther" : "runOverPed";
            if (!s.police.heatSources.Exists(h => h.id == id)) return;
            s.AddHeat(id);
        }
    }
}
