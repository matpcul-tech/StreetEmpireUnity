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
            transport.UseWebSockets = ShouldUseWebSockets(webGl, config.WebSockets);
            transport.SetConnectionData("0.0.0.0", config.Port, "0.0.0.0");
        }
    }
}
