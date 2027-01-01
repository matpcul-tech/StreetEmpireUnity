// A street brawler for the opening scuffle, the way engage() in state.js runs them: rush closes at 5.3 m/s,
// flank steps 2.6 m to the side first at 4.3; a tell (wind up) of 0.36 s for rush and 0.46 s for flank (a bat
// adds 0.08) with a short lunge, then 8 damage for fists or 14 for a bat within reach (1.85 m fists, 2.55 m bat)
// plus 0.45 m. Only the two nearest swing (strikeCap); the rest hold a ring 6.6 m out. Hitting them brings no heat.
using System.Collections.Generic;
using StreetEmpire.Player;
using UnityEngine;

namespace StreetEmpire.Game
{
    [RequireComponent(typeof(NpcBody), typeof(Health), typeof(HitReaction))]
    public class Brawler : MonoBehaviour
    {
        public enum Style { Rush, Flank, Retreat }
        public Style style = Style.Rush;
        public bool bat, leave;
        public int Swings { get; private set; }
        public int Hits { get; private set; }
        /// <summary>Seconds spent backing away from the player (the retreat style).</summary>
        public float BackOffs { get; private set; }
        public float Reach => bat ? 2.55f : 1.85f;
        /// <summary>Seconds left in the swing being wound up (CombatFx draws the warning ring), 0 when not swinging.</summary>
        public float Windup => doubt > 0f ? 0.5f * Mathf.Max(0.05f, 1f - doubt / Need) : windup;
        /// <summary>Peace: how long the player has stood up to him, and how long it takes.</summary>
        float doubt; float Need => health != null && health.max > 100f ? Peace.BossNerve : Peace.Nerve;
        public static readonly List<Brawler> All = new();
        // Turf guards (TurfWar): a posted brawler holds his post in the middle of his block and only comes for the
        // player once the player is within aggro of the post, or has hit him
        public bool posted; public Vector3 post; public float aggro = 14f;
        public bool Alerted { get; private set; }

        NpcBody body; Health health; float windup, cd, downT, leaveT, backOff, brave; bool flanked;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        void Awake() { body = GetComponent<NpcBody>(); health = GetComponent<Health>(); }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        void Update()
        {
            float dt = Time.deltaTime;
            var s = GameSession.Instance; if (s == null || s.player == null) return;
            if (health.GaveUp)
            {
                doubt = 0f; leaveT += dt;
                var off = Flat(transform.position - s.player.transform.position);
                body.Move(off.sqrMagnitude > 1e-4f ? off.normalized * 3f : Vector3.zero, dt);
                if (leaveT > 7f || off.magnitude > 45f) Destroy(gameObject);
                return;
            }
            if (health.Down) { windup = 0; downT += dt;   // HitReaction plays the fall
                if (downT > 6f) Destroy(gameObject); return; }
            var p = s.player.transform.position;
            var to = Flat(p - transform.position); float d = to.magnitude;
            // after a WASTED or BUSTED they are gone, not waiting at the respawn; a guard goes back to his post
            if (s.IsDown) { if (posted) Alerted = false; else leave = true; }
            if (leave)
            {
                leaveT += dt; body.Move(Flat(transform.position - p).normalized * 3.2f, dt);
                if (leaveT > 6f || d > 45f) Destroy(gameObject);
                return;
            }
            if (posted && !Alerted)
            {
                if (!s.IsDown && (Flat(p - post).magnitude < aggro || health.hp < health.max)) Alerted = true;
                else
                {
                    var back = Flat(post - transform.position);
                    body.Move(back.magnitude > 0.7f ? back.normalized * 2.6f : Vector3.zero, dt);
                    return;
                }
            }
            var user = s.player.GetComponent<VehicleUser>();
            bool inCar = user != null && user.Car != null;
            if (Peace.On) { StandOff(s, p, to, d, inCar, dt); return; }
            cd -= dt;
            if (windup > 0)
            {
                windup -= dt; body.Face(p);
                body.Move(d > Reach * 0.7f ? to / Mathf.Max(d, 0.01f) * (style == Style.Rush ? 2.2f : 1.05f) : Vector3.zero, dt);
                if (windup <= 0)
                {
                    Swings++;
                    if (!inCar && d <= Reach + 0.45f) { s.playerHealth.Damage(bat ? 14f : 8f, gameObject); Hits++; }
                    if (style == Style.Retreat) { backOff = 1.25f; brave = 3.1f; }   // he swings and gets out of reach
                }
                return;
            }
            if (inCar) { body.Move(Vector3.zero, dt); return; }
            // the retreat style: back off after every swing, and when hurt (under 45 percent) with the player close,
            // then find the nerve to come in again after about three seconds
            if (brave > 0) brave -= dt;
            if (backOff <= 0 && style == Style.Retreat && health.hp < health.max * 0.45f && brave <= 0 && d < 5.5f) { backOff = 1.35f; brave = 3.2f; }
            if (backOff > 0)
            {
                backOff -= dt; BackOffs += dt;
                body.Move(d < 6.8f ? -to / Mathf.Max(d, 0.01f) * 3.6f : Vector3.zero, dt);
                return;
            }
            if (!Aggressor(p))
            {
                // hold a ring round the fight until one of the two in front goes down
                var ring = p + Flat(transform.position - p).normalized * 6.6f;
                var go = Flat(ring - transform.position);
                body.Move(go.magnitude > 0.5f ? go.normalized * 3.6f : Vector3.zero, dt);
                if (go.magnitude <= 0.5f) body.Face(p);
                return;
            }
            var dest = p;
            if (style == Style.Flank && d > Reach + 0.15f && !flanked)
            {
                var side = Vector3.Cross(Vector3.up, to / Mathf.Max(d, 0.01f)) * (GetInstanceID() % 2 == 0 ? 1f : -1f);
                dest = p + side * 2.6f;
                if (Flat(dest - transform.position).magnitude < 1.25f) flanked = true;
            }
            if (dest == p && d <= Reach && cd <= 0)
            {
                windup = (bat ? 0.08f : 0f) + (style == Style.Rush ? 0.36f : style == Style.Flank ? 0.46f : 0.52f);
                cd = windup + (bat ? 0.85f : 0.62f);
                CharacterAnim.Punch(body.animator, Swings % 2);
                body.Move(Vector3.zero, dt);
                return;
            }
            var step = Flat(dest - transform.position);
            if (step.magnitude > 0.45f) body.Move(step.normalized * (dest == p ? (style == Style.Rush ? 5.3f : style == Style.Flank ? 4.3f : 3.7f) : 4.2f), dt);
            else { body.Face(p); body.Move(Vector3.zero, dt); }
        }

        /// <summary>No fists: he comes up, squares off, and the nearest one thinks better of it while the player stays close.</summary>
        void StandOff(GameSession s, Vector3 p, Vector3 to, float d, bool inCar, float dt)
        {
            windup = 0f;
            if (inCar) { doubt = 0f; body.Move(Vector3.zero, dt); return; }
            int nearer = Nearer(p);
            float gap = 2.1f + 1.1f * Mathf.Min(nearer, 3);
            if (d > gap + 0.4f) body.Move(to / Mathf.Max(d, 0.01f) * (style == Style.Rush ? 4.6f : 3.7f), dt);
            else { body.Face(p); body.Move(Vector3.zero, dt); }
            if (d > Peace.Close || nearer > 0) { if (d > Peace.Close) doubt = Mathf.Max(0f, doubt - dt); return; }
            if ((doubt += dt) < Need) return;
            s.Say("\"" + Peace.BackDown() + "\"", 2f);
            health.GiveUp(s.player.gameObject);
        }

        /// <summary>One of the two nearest standing brawlers (only they close in and swing).</summary>
        bool Aggressor(Vector3 p) => Nearer(p) < 2;

        /// <summary>How many standing brawlers are closer to the player than this one.</summary>
        int Nearer(Vector3 p)
        {
            float mine = Flat(transform.position - p).sqrMagnitude; int nearer = 0;
            foreach (var b in All)
            {
                if (b == this || b.leave || b.health == null || b.health.Down || (b.posted && !b.Alerted)) continue;
                if (Flat(b.transform.position - p).sqrMagnitude < mine) nearer++;
            }
            return nearer;
        }
    }
}
