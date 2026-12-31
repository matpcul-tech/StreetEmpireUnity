// Starts one NGO server or host for a room and spawns the world bridge.
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    public static class RoomServer
    {
        static GameObject prefab;

        public static NetworkWorldBridge Start(RoomConfig config, bool host)
        {
            Stop();
            var session = new MultiplayerSession(config);
            var root = new GameObject("NetworkManager");
            Keep(root);
            var nm = root.AddComponent<NetworkManager>();
            var transport = root.AddComponent<UnityTransport>();
            TransportSetup.Apply(transport, config);
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                ForceSamePrefabs = false,
                TickRate = (uint)config.TickRate,
            };
            nm.ConnectionApprovalCallback = (_, response) =>
            {
                // Roster count, not the transport client list: that list is still being built while StartHost runs.
                response.Approved = session.Roster.Count < config.MaxPlayers;
                response.CreatePlayerObject = false;
                response.Pending = false;
            };

            prefab = new GameObject("WorldBridgePrefab");
            prefab.SetActive(false);
            Keep(prefab);
            var prefabObject = prefab.AddComponent<NetworkObject>();
            prefab.AddComponent<NetworkWorldBridge>();
            Stamp(prefabObject, 0x51EE1701);
            nm.AddNetworkPrefab(prefab);

            if (host) nm.StartHost();
            else nm.StartServer();

            var instance = Object.Instantiate(prefab);
            instance.name = "World";
            var bridge = instance.GetComponent<NetworkWorldBridge>();
            bridge.Bind(session);
            instance.SetActive(true);
            Keep(instance);
            var spawned = instance.GetComponent<NetworkObject>();
            Stamp(spawned, 0x51EE1701);
            spawned.Spawn();

            nm.OnClientDisconnectCallback += id =>
            {
                if (bridge != null) bridge.ServerLeave(id);
            };
            return bridge;
        }

        /// <summary>Joins a room that already published an address. The server spawns the world bridge.</summary>
        public static bool StartClient(RoomConfig config, string address)
        {
            Stop();
            var nm = MakeClient(config, address, out prefab);
            nm.StartClient();
            return nm.IsClient;
        }

        /// <summary>A client ready to start. The load test makes many of them in one process.</summary>
        public static NetworkManager MakeClient(RoomConfig config, string address, out GameObject prefab)
        {
            var root = new GameObject("NetworkManager");
            Keep(root);
            var nm = root.AddComponent<NetworkManager>();
            var transport = root.AddComponent<UnityTransport>();
            TransportSetup.ApplyRemote(transport, config, address);
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,   // the same as the server's, or it turns every client away ("Incomplete connection request")
                EnableSceneManagement = false,
                ForceSamePrefabs = false,
                TickRate = (uint)config.TickRate,
            };
            prefab = new GameObject("WorldBridgePrefab");
            prefab.SetActive(false);
            Keep(prefab);
            var prefabObject = prefab.AddComponent<NetworkObject>();
            prefab.AddComponent<NetworkWorldBridge>();
            Stamp(prefabObject, 0x51EE1701);
            nm.AddNetworkPrefab(prefab);
            return nm;
        }

        public static void Stop()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null)
            {
                if (nm.IsListening) nm.Shutdown();
                Object.Destroy(nm.gameObject);
            }
            if (prefab != null)
            {
                Object.Destroy(prefab);
                prefab = null;
            }
            var leftover = Object.FindObjectsByType<NetworkWorldBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < leftover.Length; i++)
                if (leftover[i] != null) Object.Destroy(leftover[i].gameObject);
        }

        static void Keep(GameObject go)
        {
            if (go != null) Object.DontDestroyOnLoad(go);
        }

        static void Stamp(NetworkObject obj, uint hash)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var hashField = typeof(NetworkObject).GetField("GlobalObjectIdHash", flags);
            if (hashField == null)
            {
                Debug.LogError("[Server] could not stamp the network prefab.");
                return;
            }
            hashField.SetValue(obj, hash);
            typeof(NetworkObject).GetField("PrefabGlobalObjectIdHash", flags)?.SetValue(obj, hash);
        }
    }
}
