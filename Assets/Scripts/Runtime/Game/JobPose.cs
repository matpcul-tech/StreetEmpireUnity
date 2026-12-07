// Poses for job moments the locomotion set does not cover. Every clip is already on the player
// controller, from Assets/Art/Animations/ual-clips.fbx (Quaternius Universal Animation Library, CC0,
// credited in Assets/Art/CREDITS.md): idle and walk for a handoff and for leaving the chop shop,
// sprint for a race start, Driving_Loop for getting in and out of a car.
// Nothing here is downloaded, and nothing is added to the APK beyond this script.
using System.Collections;
using StreetEmpire.Player;
using UnityEngine;

namespace StreetEmpire.Game
{
    /// <summary>Short poses on the player during a job shot or a driving job. Root motion stays off unless the
    /// player is still standing where the shot started, so a test teleport is left alone.</summary>
    [DefaultExecutionOrder(400)]
    public class JobPose : MonoBehaviour
    {
        public static JobPose On(PlayerMotor p)
        {
            if (p == null) return null;
            return p.GetComponent<JobPose>() ?? p.gameObject.AddComponent<JobPose>();
        }

        PlayerMotor motor;
        VehicleUser user;
        Animator anim;
        Transform model;
        Vector3 modelHome;
        bool haveHome;
        Coroutine door;
        bool doorExit;

        bool race, burst, reach, walkOff, trackHome;
        Vector3 home, walkDir, reachAt;
        Transform reachGiver;

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            user = GetComponent<VehicleUser>();
            anim = motor != null ? motor.animator : GetComponentInChildren<Animator>();
            model = transform.Find("Model");
            if (model != null) { modelHome = model.localPosition; haveHome = true; }
        }

        public void Cancel()
        {
            race = burst = reach = walkOff = false;
            if (motor != null) { motor.scriptMove = null; motor.scriptSprint = false; }
            StopDoor(true);
        }

        /// <summary>Face the first marker, then sprint on the spot once the briefing gives way to the start.</summary>
        public void RaceStart(Vector3 toward)
        {
            Cancel();
            race = true; trackHome = true; home = transform.position;
            var d = toward - home; d.y = 0f;
            walkDir = d.sqrMagnitude > 1f ? d.normalized : transform.forward;
        }

        public void SetBurst(bool on) => burst = on;

        /// <summary>Both arms out toward the giver: the bag, the package, the envelopes.</summary>
        public void Handoff(Transform giver, Vector3 at)
        {
            Cancel();
            reach = true; reachGiver = giver; reachAt = at; trackHome = true; home = transform.position;
        }

        /// <summary>Walk off the chop shop apron. The shop stays in the background of the shot.</summary>
        public void Leave(Vector3 shop)
        {
            Cancel();
            walkOff = true; trackHome = true; home = transform.position;
            var d = transform.position - shop; d.y = 0f;
            walkDir = d.sqrMagnitude > 0.25f ? d.normalized : transform.forward;
        }

        /// <summary>Step in through the driver's door, or step back out. Only while a driving job is running,
        /// and only on a car (a bike already has its own seated pose).</summary>
        public void Door(bool entering)
        {
            if (!JobCutscene.DrivingNow()) return;
            if (user != null && user.Riding) return;
            if (JobCutscene.Blocking) return;
            StopDoor(true);
            doorExit = !entering;
            door = StartCoroutine(DoorSlide(entering));
        }

        void StopDoor(bool reset)
        {
            if (door != null) { StopCoroutine(door); door = null; }
            doorExit = false;
            if (reset) ResetModel();
            if (anim != null && (user == null || !user.Riding)) anim.SetBool(VehicleUser.RidingId, false);
        }

        void ResetModel()
        {
            if (haveHome && model != null) model.localPosition = modelHome;
        }

        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        bool Near() => !trackHome || Flat(transform.position, home) < 6f;

        void Update()
        {
            if (motor == null) return;
            if (JobCutscene.Holding) { motor.scriptMove = null; motor.scriptSprint = false; return; }
            bool near = Near();
            if (race && near)
            {
                if (walkDir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(walkDir), 720f * Time.deltaTime);
                motor.scriptSprint = burst;
                if (burst) motor.scriptMove = new Vector2(0f, 1f);
                else motor.scriptMove = null;
            }
            else if (walkOff && near)
            {
                if (walkDir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(walkDir), 540f * Time.deltaTime);
                motor.scriptSprint = false;
                motor.scriptMove = new Vector2(0f, 0.28f);
            }
            else if (reach && near && reachGiver != null)
            {
                var d = reachGiver.position - transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.04f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 360f * Time.deltaTime);
                motor.scriptMove = null; motor.scriptSprint = false;
            }
            else if (race || walkOff || reach)
            {
                motor.scriptMove = null; motor.scriptSprint = false;
            }
            if (doorExit && anim != null) anim.SetFloat("Speed", 1.8f);
        }

        void LateUpdate()
        {
            if (!reach || anim == null || !anim.isHuman || !Near()) return;
            Vector3 at = reachGiver != null ? reachGiver.position + Vector3.up * 1.15f : reachAt + Vector3.up * 1.15f;
            Reach(anim, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, at + transform.right * 0.1f);
            Reach(anim, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, at - transform.right * 0.1f);
            if (reachGiver != null)
            {
                var ga = reachGiver.GetComponentInChildren<Animator>();
                if (ga != null && ga.isHuman)
                {
                    Vector3 back = transform.position + Vector3.up * 1.2f;
                    Reach(ga, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, back);
                }
            }
        }

        static void Reach(Animator a, HumanBodyBones upper, HumanBodyBones lower, Vector3 point)
        {
            var sh = a.GetBoneTransform(upper); var el = a.GetBoneTransform(lower);
            if (sh == null || el == null) return;
            Vector3 limb = el.position - sh.position; if (limb.sqrMagnitude < 1e-6f) return;
            Vector3 want = point - sh.position; if (want.sqrMagnitude < 1e-6f) return;
            sh.rotation = Quaternion.FromToRotation(limb, want) * sh.rotation;
        }

        IEnumerator DoorSlide(bool entering)
        {
            if (model == null) yield break;
            var rends = GetComponentsInChildren<Renderer>(true);
            Vector3 from = entering ? new Vector3(-1.45f, 0f, 0.15f) : new Vector3(-0.7f, 0.02f, 0f);
            Vector3 to = haveHome ? modelHome : Vector3.zero;
            model.localPosition = from;
            for (int i = 0; i < rends.Length; i++) rends[i].enabled = true;
            if (anim != null && entering) anim.SetBool(VehicleUser.RidingId, true);
            float dur = entering ? 0.55f : 0.42f, t = 0f;
            while (t < dur)
            {
                if (JobCutscene.Blocking) break;
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                model.localPosition = Vector3.Lerp(from, to, k);
                yield return null;
            }
            ResetModel();
            if (anim != null && (user == null || !user.Riding)) anim.SetBool(VehicleUser.RidingId, false);
            if (entering && user != null && user.Car != null && !user.Riding)
                for (int i = 0; i < rends.Length; i++) if (rends[i] != null) rends[i].enabled = false;
            door = null; doorExit = false;
        }
    }
}
