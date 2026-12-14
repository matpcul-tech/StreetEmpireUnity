// Connects to an address the lobby already published. A missing address does not open a socket.
using System;
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    public static class RoomClient
    {
        public static bool TryStart(string address, int port)
        {
            if (!EdgegapAllocation.LooksLikeAddress(address) || port < 1 || port > 65535) return false;
            try
            {
                bool sockets = Application.platform == RuntimePlatform.WebGLPlayer;
                var config = new RoomConfig(
                    "online-room",
                    "Street Room",
                    RoomConfig.DefaultMaxPlayers,
                    (ushort)port,
                    RoomConfig.DefaultTickRate,
                    RoomConfig.DefaultSyncSeconds,
                    sockets);
                return RoomServer.StartClient(config, address);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] could not start the client: " + e.GetType().Name);
                return false;
            }
        }
    }
}