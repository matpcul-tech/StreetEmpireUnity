// Bus and cab bodies kept inactive in the scene. Traffic seats a copy in each bus and taxi.
using UnityEngine;

namespace StreetEmpire.Game
{
    public class CityDrivers : MonoBehaviour
    {
        public static CityDrivers Instance { get; private set; }
        public GameObject[] bus = new GameObject[0];
        public GameObject[] cab = new GameObject[0];
        int busN, cabN;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Seat(GameObject vehicle, string kind)
        {
            if (vehicle == null || string.IsNullOrEmpty(kind)) return;
            if (vehicle.GetComponentInChildren<SeatedDriver>(true) != null) return;
            GameObject[] pool;
            if (kind == "taxi" || kind == StreetEmpire.Vehicles.OpenSeat.Kind) pool = cab;   // no roof: an empty one looked like it drove itself
            else if (kind == "city-bus" || kind == "school-bus") pool = bus;
            else return;
            if (pool == null || pool.Length == 0) return;
            int n = pool == cab ? cabN++ : busN++;
            GameObject tpl = null;
            for (int i = 0; i < pool.Length && tpl == null; i++) tpl = pool[(n + i) % pool.Length];
            if (tpl == null) return;
            var who = Instantiate(tpl);
            who.name = kind == "taxi" ? "Cab driver" : pool == cab ? "Driver" : "Bus driver";
            SeatedDriver.Place(who, vehicle.transform, kind);
        }
    }
}
