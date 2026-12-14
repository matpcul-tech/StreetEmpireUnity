// Tells the room which body this player picked, once the client is actually connected.
using Unity.Netcode;
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    public class LookAnnounce : MonoBehaviour
    {
        CityRole role;
        string crew;
        int code;
        float left = 8f;

        public static void Begin(CityRole role, string crew, int code)
        {
            var go = new GameObject("Look Announce");
            DontDestroyOnLoad(go);
            var announce = go.AddComponent<LookAnnounce>();
            announce.role = role;
            announce.crew = crew ?? "";
            announce.code = code;
        }

        void Update()
        {
            left -= Time.deltaTime;
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsConnectedClient)
            {
                var bridges = Object.FindObjectsByType<NetworkWorldBridge>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < bridges.Length; i++)
                {
                    if (bridges[i] == null || !bridges[i].IsSpawned) continue;
                    if (bridges[i].IsServer)
                        bridges[i].ServerJoin(nm.LocalClientId, role, crew, code);
                    else
                        bridges[i].JoinRpc((int)role, crew, code);
                    Destroy(gameObject);
                    return;
                }
            }
            if (left <= 0f) Destroy(gameObject);
        }
    }
}
