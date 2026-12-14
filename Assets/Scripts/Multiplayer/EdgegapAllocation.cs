// Lobby fields for a dedicated server address. The game client does not call Edgegap.
// The API token would own the whole account, so a later slice asks a backend, then the
// lobby host writes the address and port here for everyone else in the room.
using System.Collections.Generic;
using System.Globalization;

namespace StreetEmpire.Multiplayer
{
    public sealed class ServerEndpoint
    {
        public string Address = "";
        public int Port;
        public string DeploymentId = "";
        public bool Ready;
    }

    public static class EdgegapAllocation
    {
        public const string AddressKey = "address";
        public const string PortKey = "port";
        public const string DeploymentKey = "deployment";
        public const string HeatKey = "heat";
        public const string RaidKey = "raid";
        public const string GameKey = "game";
        public const string GameId = "street-empire";
        public const string NotAssigned = "The room has no dedicated server yet.";

        /// <summary>False on purpose. PR 3 adds a backend the lobby host can call. This build never sends the API token.</summary>
        public const bool ClientRequestsDeployment = false;

        public static Dictionary<string, string> LobbyData(string address, int port, string deploymentId)
        {
            return new Dictionary<string, string>
            {
                { AddressKey, address ?? "" },
                { PortKey, port.ToString(CultureInfo.InvariantCulture) },
                { DeploymentKey, deploymentId ?? "" },
            };
        }

        public static bool TryRead(IDictionary<string, string> data, out ServerEndpoint endpoint)
        {
            endpoint = new ServerEndpoint();
            if (data == null) return false;
            data.TryGetValue(AddressKey, out var address);
            data.TryGetValue(PortKey, out var portText);
            data.TryGetValue(DeploymentKey, out var deployment);
            int port = 0;
            if (!string.IsNullOrEmpty(portText))
                int.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out port);
            endpoint.Address = address ?? "";
            endpoint.Port = port;
            endpoint.DeploymentId = deployment ?? "";
            endpoint.Ready = LooksLikeAddress(endpoint.Address) && port > 0 && port <= 65535;
            return endpoint.Ready;
        }

        public static void ReadHeat(IDictionary<string, string> data, out int heat, out bool majorRaid)
        {
            heat = 0;
            majorRaid = false;
            if (data == null) return;
            if (data.TryGetValue(HeatKey, out var heatText))
                int.TryParse(heatText, NumberStyles.Integer, CultureInfo.InvariantCulture, out heat);
            if (heat < 0) heat = 0;
            if (heat > 5) heat = 5;
            if (data.TryGetValue(RaidKey, out var raidText))
                majorRaid = raidText == "1" || raidText == "true";
        }

        public static bool LooksLikeAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address) || address.Length > 253) return false;
            for (int i = 0; i < address.Length; i++)
            {
                char c = address[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == ':' || c == '-';
                if (!ok) return false;
            }
            return true;
        }
    }
}
