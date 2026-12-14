// Starts the online flow by name. The single-player runtime does not reference Unity Gaming Services,
// so Continue, New Game, and Watch Opening never load that code.
using System;
using UnityEngine;

namespace StreetEmpire.Boot
{
    public static class OnlineLaunch
    {
        /// <summary>How many times Online was started. Offline boot leaves this at 0.</summary>
        public static int Starts;

        public static bool Begin(TitleScreen title)
        {
            Starts++;
            const string typeName = "StreetEmpire.Multiplayer.OnlineSession, StreetEmpire.Multiplayer.Ugs";
            var type = Type.GetType(typeName);
            if (type == null)
            {
                Debug.LogError("[Online] session type is not loaded.");
                if (title != null) title.ShowOnlineFailure("Online play is not in this build.");
                return false;
            }
            var existing = GameObject.Find("OnlineSession");
            if (existing != null) UnityEngine.Object.Destroy(existing);
            var go = new GameObject("OnlineSession");
            var session = go.AddComponent(type);
            var method = type.GetMethod("Open");
            if (method == null)
            {
                UnityEngine.Object.Destroy(go);
                if (title != null) title.ShowOnlineFailure("Online play is not in this build.");
                return false;
            }
            method.Invoke(session, new object[] { title });
            return true;
        }

        public static void Cancel()
        {
            var existing = GameObject.Find("OnlineSession");
            if (existing != null) UnityEngine.Object.Destroy(existing);
        }
    }
}
