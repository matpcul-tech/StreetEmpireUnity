// A person in the driver's seat of a taxi or a bus. The body is one of the city templates, parented to
// the vehicle, playing the same seated clip the player uses. Getting out turns that clip off and walks.
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class SeatedDriver : MonoBehaviour
    {
        OpenSeat open; Transform ride; float turnWas, steer;

        /// <summary>In a car with no roof he is on show: his hands go on the wheel, and turn it round the corners.</summary>
        void LateUpdate()
        {
            if (open == null || ride == null) return;
            float yaw = ride.eulerAngles.y, rate = Time.deltaTime > 0f ? Mathf.DeltaAngle(turnWas, yaw) / Time.deltaTime : 0f; turnWas = yaw;
            steer = Mathf.Lerp(steer, Mathf.Clamp(rate / 60f, -0.4f, 0.4f), 1f - Mathf.Exp(-6f * Time.deltaTime)); open.Pose(ride, steer);
        }

        public static void Place(GameObject body, Transform vehicle, string kind)
        {
            if (body == null || vehicle == null) return;
            if (!DriverSeat.TryGet(kind, out var local)) return;
            var cc = body.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            var nb = body.GetComponent<NpcBody>();
            if (nb != null) nb.enabled = false;
            body.transform.SetParent(vehicle, false);
            body.transform.localPosition = local;
            body.transform.localRotation = Quaternion.identity;
            var seat = body.GetComponent<SeatedDriver>(); if (seat == null) seat = body.AddComponent<SeatedDriver>();
            body.SetActive(true);
            var anim = body.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                anim.SetBool(VehicleUser.RidingId, true);
                if (kind == OpenSeat.Kind) { anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   /* his seat is found from where the clip has his hips */ seat.ride = vehicle; seat.turnWas = vehicle.eulerAngles.y; seat.open = new OpenSeat(body.transform, anim); }
            }
        }

        /// <summary>Out of the seat, on foot, at a point beside the vehicle.</summary>
        public void StandUp(Vector3 at, float yaw)
        {
            var anim = GetComponentInChildren<Animator>(); if (open != null && anim != null) anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms; open = null;
            if (anim != null) anim.SetBool(VehicleUser.RidingId, false);
            transform.SetParent(null, true);
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = true;
            var nb = GetComponent<NpcBody>();
            if (nb != null) nb.enabled = true;
        }
    }
}
