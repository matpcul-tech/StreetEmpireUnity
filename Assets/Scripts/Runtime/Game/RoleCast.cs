// Bodies a picked shift wears. The scene build fills the lists. RoleWear copies one onto the player.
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
}
