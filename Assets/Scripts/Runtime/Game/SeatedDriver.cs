// A person in the driver's seat of a taxi or a bus. The body is one of the city templates, parented to
// the vehicle, playing the same seated clip the player uses. Getting out turns that clip off and walks.
using StreetEmpire.Player;
using StreetEmpire.Vehicles;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class SeatedDriver : MonoBehaviour
    {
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
            if (body.GetComponent<SeatedDriver>() == null) body.AddComponent<SeatedDriver>();
            body.SetActive(true);
            var anim = body.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                anim.SetBool(VehicleUser.RidingId, true);
            }
        }

        /// <summary>Out of the seat, on foot, at a point beside the vehicle.</summary>
        public void StandUp(Vector3 at, float yaw)
        {
            var anim = GetComponentInChildren<Animator>();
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
