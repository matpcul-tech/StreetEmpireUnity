// Headless listener. Boot calls this only when UNITY_SERVER is set or the process was started with -server.
// The city scene stays loaded on that process so traffic, townies, and guards keep running for a small room.
using StreetEmpire.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StreetEmpire.Multiplayer
{
    public class DedicatedServerHost : MonoBehaviour
    {
        /// <summary>Tests set a free port. 0 means use the room config.</summary>
        public static ushort PortOverride;

        /// <summary>PlayMode tests leave this false so they do not load Eastside. A player build loads it.</summary>
        public static bool LoadCityInEditor;

        NetworkWorldBridge bridge;
        bool mutedOpening;
        bool previousOpening;
        bool previousPersist;

        void Start()
        {
            var config = RoomConfig.FromProcess();
            if (PortOverride != 0) config = config.WithPort(PortOverride);
            bridge = RoomServer.Start(config, host: false);
            CityPopulation.HoldForServer();
            Debug.Log("[Server] listening on " + config.Port + " for up to " + config.MaxPlayers + " players, room " + config.RoomId);
            if (Application.isEditor && !LoadCityInEditor) return;
            previousOpening = MuggerOpening.AutoStart;
            previousPersist = TurfWar.Persist;
            mutedOpening = true;
            MuggerOpening.AutoStart = false;
            TurfWar.Persist = false;
            Debug.Log("[Server] loading the city so traffic, townies, and guards stay up");
            SceneManager.LoadSceneAsync("Eastside");
        }

        void OnDestroy()
        {
            if (mutedOpening)
            {
                MuggerOpening.AutoStart = previousOpening;
                TurfWar.Persist = previousPersist;
            }
            CityPopulation.ReleaseServer();
            if (bridge != null) RoomServer.Stop();
        }
    }
}
