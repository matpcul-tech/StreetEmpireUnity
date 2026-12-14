// Compile-time check that the Unity Gaming Services packages resolve.
// The offline title never calls into these types. Online play uses UgsOnlineServices after the Online button.
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using Unity.Services.Lobbies;

namespace StreetEmpire.Multiplayer
{
    public static class UgsPackageProbe
    {
        public static string Describe()
        {
            return typeof(UnityServices).Name
                + "," + typeof(AuthenticationService).Name
                + "," + typeof(LobbyService).Name
                + "," + typeof(CloudSaveService).Name;
        }
    }
}
