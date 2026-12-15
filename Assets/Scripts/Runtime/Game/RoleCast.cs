// Bodies a picked shift wears. The scene build fills the lists. RoleWear copies one onto the player.
// Wakes before RoleWear so the lists are ready on the first frame.
using StreetEmpire.Boot;
using UnityEngine;

namespace StreetEmpire.Game
{
    [DefaultExecutionOrder(-400)]
    public class RoleCast : MonoBehaviour
    {
        public static RoleCast Instance { get; private set; }
        public GameObject[] swat = new GameObject[0];
        public GameObject[] investigator = new GameObject[0];
        public GameObject[] patrol = new GameObject[0];
        public GameObject[] busDriver = new GameObject[0];
        public GameObject[] cabDriver = new GameObject[0];
        public GameObject[] ems = new GameObject[0];
        public GameObject[] mechanic = new GameObject[0];
        public GameObject[] crowd = new GameObject[0];
        public GameObject[] crew = new GameObject[0];

        void Awake() => Instance = this;

        public void Wake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        public GameObject BodyForSlug(string slug)
        {
            if (string.IsNullOrEmpty(slug)) return null;
            GameObject[][] pools =
            {
                swat, investigator, patrol, busDriver, cabDriver, ems, mechanic, crowd, crew,
            };
            for (int p = 0; p < pools.Length; p++)
            {
                var pool = pools[p];
                if (pool == null) continue;
                for (int i = 0; i < pool.Length; i++)
                {
                    var body = pool[i];
                    if (body == null) continue;
                    var id = body.GetComponent<LookId>();
                    if (id != null && id.slug == slug) return body;
                    var rend = body.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    var name = rend != null && rend.sharedMaterial != null ? rend.sharedMaterial.name : body.name;
                    if (LookChoice.Same(name, slug) || body.name == slug) return body;
                }
            }
            return null;
        }

        public GameObject BodyFor(string role) => BodyFor(role, 0);

        public GameObject BodyFor(string role, int index)
        {
            var pool = Pool(role);
            if (pool == null || pool.Length == 0) return null;
            if (index < 0) index = 0;
            int start = index % pool.Length;
            for (int n = 0; n < pool.Length; n++)
            {
                var body = pool[(start + n) % pool.Length];
                if (body != null) return body;
            }
            return null;
        }

        GameObject[] Pool(string role)
        {
            if (role == "Swat") return swat;
            if (role == "Investigator") return Join(investigator, patrol);
            if (role == "BusDriver") return busDriver;
            if (role == "CabDriver") return cabDriver;
            if (role == "Ems") return ems;
            if (role == "Mechanic") return mechanic;
            return null;
        }

        static GameObject[] Join(GameObject[] a, GameObject[] b)
        {
            int na = a != null ? a.Length : 0;
            int nb = b != null ? b.Length : 0;
            if (nb == 0) return a ?? new GameObject[0];
            if (na == 0) return b;
            var both = new GameObject[na + nb];
            for (int i = 0; i < na; i++) both[i] = a[i];
            for (int i = 0; i < nb; i++) both[na + i] = b[i];
            return both;
        }
    }
}
