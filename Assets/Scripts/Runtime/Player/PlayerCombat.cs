// F, a click while the mouse is locked, J or the HIT button. Fists, from weapons.json: 2.7 m reach, 18 damage, 0.34 s between punches. Hits the nearest body in
// front of the player. Hitting people raises heat the way damage() does in state.js.
using StreetEmpire.Game;
using UnityEngine;

namespace StreetEmpire.Player
{
    [RequireComponent(typeof(PlayerMotor))]
    public class PlayerCombat : MonoBehaviour
    {
        public float range = 2.7f, damage = 18f, cooldown = 0.34f, knockback = 3.6f;
        /// <summary>Fun audit 7: the bat's numbers (weapons.json, baked by GameBuilder) and the bat in the fist, hidden until bought.</summary>
        public StreetEmpire.Sim.Data.WeaponData bat; public GameObject batProp;
        public string Weapon { get; private set; } = "fists";
        /// <summary>Puts a weapon in the player's hand. Only the bat for now.</summary>
        public bool Give(string id)
        {
            if (Peace.On || id != "bat" || bat == null || bat.range <= 0f) return false;
            Weapon = "bat"; range = bat.range; damage = bat.damage; cooldown = bat.cooldown; knockback = bat.knockback;
            if (batProp) batProp.SetActive(true);
            return true;
        }
        public bool scriptAttack;
        public int Punches { get; private set; }
        float cd; VehicleUser user; PlayerMotor motor; bool wasLocked;

        void Awake() { user = GetComponent<VehicleUser>(); motor = GetComponent<PlayerMotor>(); }

        void Update()
        {
            cd -= Time.deltaTime;
            if (Peace.On) { scriptAttack = false; return; }   // no fistfights in the contest build
            if (StreetEmpire.Game.JobCutscene.Blocking || StreetEmpire.Game.JobCutscene.AtePointer || StreetEmpire.Game.OpeningVideo.Blocking)
            {
                wasLocked = Cursor.lockState == CursorLockMode.Locked;
                return;
            }
            // as on the web, a click hits only while the mouse is locked (the click that locks it does not)
            var pc = PlayerControls.Instance;
            bool attack = scriptAttack || pc.AttackPressed || (pc.ClickPressed && wasLocked); scriptAttack = false;
            wasLocked = Cursor.lockState == CursorLockMode.Locked;
            var s = GameSession.Instance;
            if (!attack || cd > 0 || (user != null && user.Car != null) || (s != null && s.IsDown)) return;
            cd = cooldown; Punches++;
            CharacterAnim.Punch(motor.animator, Punches % 2);   // jab, cross, jab...
            Health best = null; float bd = range * range;
            foreach (var h in FindObjectsByType<Health>(FindObjectsSortMode.None))
            {
                if (h.gameObject == gameObject || h.Down) continue;
                var to = h.transform.position - transform.position; to.y = 0;
                if (to.sqrMagnitude > bd) continue;
                if (to.sqrMagnitude > 0.5f && Vector3.Dot(transform.forward, to.normalized) < 0.2f) continue;
                bd = to.sqrMagnitude; best = h;
            }
            if (best == null) return;
            var face = best.transform.position - transform.position; face.y = 0;
            if (face.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(face);
            bool cop = best.GetComponent<Cop>() != null, ped = best.GetComponent<Ped>() != null || best.GetComponent<Townie>() != null || best.GetComponent<JobPerson>() != null;
            best.Damage(damage, gameObject);
            // fun audit 1: the hit shoves them back (weapons.json knockback) and the scene holds for three frames
            var body = best.GetComponent<NpcBody>();
            if (body != null && face.sqrMagnitude > 1e-4f) body.Shove(face, knockback);
            CombatFx.HitStop(0.05f);
            if (s == null) return;
            if (cop) { s.AddHeat("hitCop"); if (best.Down) s.AddHeat("koCop"); }
            else if (ped) { s.AddHeat("hitPed"); if (best.Down) s.AddHeat("koPed"); }
        }
    }
}
