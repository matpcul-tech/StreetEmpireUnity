// Compile-time check that the Unity Gaming Services packages resolve.
// Nothing in the title screen, the offline game, or the tests calls this, and it does not sign in.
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
