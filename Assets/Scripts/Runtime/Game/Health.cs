// Hit points for the player, officers and pedestrians. Whoever deals the damage is passed along so the
// heat rules (hitPed, hitCop, koPed, koCop in police.json) can be applied by the session.
using System;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class Health : MonoBehaviour
    {
        public float max = 100, hp = 100;
        /// <summary>Web parity: armor points from the shop. They soak damage before health does.</summary>
        public float armor;
        public bool Down => hp <= 0 || GaveUp;
        /// <summary>He backed down (Peace): out of it like a man on the ground, but on his feet and walking away.</summary>
        public bool GaveUp { get; private set; }
        public event Action<float, GameObject> Damaged;   // amount, source
        public event Action<GameObject> KnockedOut;       // source

        public void Damage(float amount, GameObject source)
        {
            if (Down || amount <= 0) return;
            // armor (the pawn shop's vest) takes the hit first, point for point, until it is gone
            float through = amount;
            if (armor > 0f) { float a = Mathf.Min(armor, through); armor -= a; through -= a; }
            hp = Mathf.Max(0, hp - through);
            Damaged?.Invoke(amount, source);
            if (hp <= 0) { KnockedOut?.Invoke(source); IncidentFeed.Knockout(this, source); }
            CombatFx.Report(this, amount, source);   // rings, numbers, sparks, dust
        }

        /// <summary>He backs down without a scratch. Everybody who waits for him to be out of it hears about it.</summary>
        public void GiveUp(GameObject source)
        {
            if (Down) return;
            GaveUp = true;
            KnockedOut?.Invoke(source);
        }

        public void Restore(float to = -1) => hp = to < 0 ? max : Mathf.Min(max, to);
    }
}
