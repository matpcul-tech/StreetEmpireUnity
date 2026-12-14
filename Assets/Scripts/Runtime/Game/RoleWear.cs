// On the player. Runs before PlayerMotor so the animator it caches is the shift's body.
// Offline play never sets OnlineArrival, so the crew body that was built with the player stays.
// An online room sets the role before Eastside loads.
using StreetEmpire.Boot;
using StreetEmpire.Player;
using UnityEngine;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(-200)]
    public class RoleWear : MonoBehaviour
    {
        void Awake()
        {
            if (!OnlineArrival.Active) return;
            var cast = RoleCast.Instance;
            if (cast == null) return;
            var tpl = cast.BodyFor(OnlineArrival.Role, OnlineArrival.BodyIndex);
            if (tpl == null) return;
            var inst = Instantiate(tpl);
            var model = inst.transform.Find("Model");
            if (model == null)
            {
                Destroy(inst);
                return;
            }
            var old = transform.Find("Model");
            model.SetParent(transform, false);
            model.name = "Model";
            model.gameObject.SetActive(true);
            var motor = GetComponent<PlayerMotor>();
            var anim = model.GetComponent<Animator>();
            if (motor != null && anim != null) motor.animator = anim;
            DestroyImmediate(inst);
            if (old != null) DestroyImmediate(old.gameObject);
        }
    }
}
