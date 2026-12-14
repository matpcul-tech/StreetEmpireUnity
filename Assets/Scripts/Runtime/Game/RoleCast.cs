// Bodies a picked shift wears. The scene build fills the lists. Offline play never sets OnlineArrival,
// so the crew body that was built with the player stays. An online room sets the role before Eastside
// loads, and this swaps the model before the motor and the camera read it.
using StreetEmpire.Boot;
using StreetEmpire.Player;
using UnityEngine;

namespace StreetEmpire.Game
{
    public class RoleCast : MonoBehaviour
    {
        public static RoleCast Instance { get; private set; }
        public GameObject[] swat = new GameObject[0];
        public GameObject[] investigator = new GameObject[0];
        public GameObject[] busDriver = new GameObject[0];

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        public GameObject BodyFor(string role)
        {
            GameObject[] pool = null;
            if (role == "Swat") pool = swat;
            else if (role == "Investigator") pool = investigator;
            else if (role == "BusDriver") pool = busDriver;
            if (pool == null) return null;
            for (int i = 0; i < pool.Length; i++)
                if (pool[i] != null) return pool[i];
            return null;
        }
    }

    /// <summary>On the player. Runs before PlayerMotor so the animator it caches is the shift's body.</summary>
    [DefaultExecutionOrder(-200)]
    public class RoleWear : MonoBehaviour
    {
        void Awake()
        {
            if (!OnlineArrival.Active) return;
            var cast = RoleCast.Instance;
            if (cast == null) return;
            var tpl = cast.BodyFor(OnlineArrival.Role);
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
