// Headless listener. Boot calls this only when UNITY_SERVER is set or the process was started with -server.
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    public class DedicatedServerHost : MonoBehaviour
    {
        /// <summary>Tests set a free port. 0 means use the room config.</summary>
        public static ushort PortOverride;

        NetworkWorldBridge bridge;

        void Start()
        {
            var config = RoomConfig.FromProcess();
            if (PortOverride != 0) config = config.WithPort(PortOverride);
            bridge = RoomServer.Start(config, host: false);
            Debug.Log("[Server] listening on " + config.Port + " for up to " + config.MaxPlayers + " players, room " + config.RoomId);
        }

        void OnDestroy()
        {
            if (bridge != null) RoomServer.Stop();
        }
    }
}
