// Unity Transport 2.7 speaks UDP, and WebSockets for browsers.
// One transport is either UDP or WebSocket, not both. WebGL players cannot host.
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    public static class TransportSetup
    {
        /// <summary>WebGL players always use WebSockets. A dedicated server uses them only when asked (-websocket),
        /// because native clients on that same room must match.</summary>
        public static bool ShouldUseWebSockets(bool webGlPlayer, bool requested) => webGlPlayer || requested;

        public static void Apply(UnityTransport transport, RoomConfig config)
        {
            bool webGl = Application.platform == RuntimePlatform.WebGLPlayer;
            transport.MaxPacketQueueSize = 512;   // a full room sends every player his own packet in the same frame
            transport.UseWebSockets = ShouldUseWebSockets(webGl, config.WebSockets);
            // Listen on every interface. The host's own client connects to localhost.
            // A connect address of 0.0.0.0 makes StartHost wait on a socket that never completes.
            transport.SetConnectionData("127.0.0.1", config.Port, "0.0.0.0");
        }

        /// <summary>A client joins a published address. The listen address stays unset.</summary>
        public static void ApplyRemote(UnityTransport transport, RoomConfig config, string address)
        {
            bool webGl = Application.platform == RuntimePlatform.WebGLPlayer;
            transport.MaxPacketQueueSize = 512;   // a full room sends every player his own packet in the same frame
            transport.UseWebSockets = ShouldUseWebSockets(webGl, config.WebSockets);
            transport.SetConnectionData(string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address, config.Port);
        }
    }
}
