// Dedicated server gate. Offline single-player does not set UNITY_SERVER and does not pass -server,
// so this stays false and the title screen remains the launch path.
using System;
using UnityEngine;

namespace StreetEmpire.Boot
{
    public static class ServerLaunch
    {
        /// <summary>PlayMode tests set this. Production leaves it false.</summary>
        public static bool ForceDedicated;

        public static bool HasServerArg(string[] args)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], "-server", StringComparison.Ordinal)) return true;
            return false;
        }

        public static bool IsDedicated
        {
            get
            {
#if UNITY_SERVER
                return true;
#else
                return ForceDedicated || HasServerArg(Environment.GetCommandLineArgs());
#endif
            }
        }

        /// <summary>Starts the headless listener. The multiplayer assembly is loaded by name so the
        /// single-player runtime does not take a compile-time reference on Netcode.</summary>
        public static void Begin()
        {
            const string typeName = "StreetEmpire.Multiplayer.DedicatedServerHost, StreetEmpire.Multiplayer";
            var type = Type.GetType(typeName);
            if (type == null)
            {
                Debug.LogError("[Server] dedicated server host is not loaded.");
                return;
            }
            var go = new GameObject("DedicatedServer");
            go.AddComponent(type);
        }
    }
}
