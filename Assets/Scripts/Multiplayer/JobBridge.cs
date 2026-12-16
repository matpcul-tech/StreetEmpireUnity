// Local purse when no server is up. A live room sends the job to the server instead.
// Offline play writes the same profile JSON to PlayerPrefs. Online also saves to Cloud Save when the services are still up.
using System;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    public static class JobBridge
    {
        public const string LocalKey = SaveGame.ProfileKey;

        static PlayerProfile profile;
        static int boundGen;
        static readonly int[] seenTokens = new int[16];
        static int seenCount;
        static Action<string> cloud;
        static bool installed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (installed) return;
            installed = true;
            ShiftSync.Submit = Submit;
            ShiftSync.DailyText = Hud;
            WearFromDisk();
        }

        public static void Use(PlayerProfile loaded, Action<string> saveCloud)
        {
            Install();
            profile = loaded ?? PlayerProfile.Create(0);
            cloud = saveCloud;
            seenCount = 0;
            LookChoice.Set(profile.BodySlug);
            Bind();
        }

        static void WearFromDisk()
        {
            LoadIfNeeded();
            if (profile != null && !string.IsNullOrEmpty(profile.BodySlug))
                LookChoice.Set(profile.BodySlug);
        }

        public static PlayerProfile Current
        {
            get
            {
                LoadIfNeeded();
                return profile;
            }
        }

        /// <summary>The saved profile, or null when nothing is on disk and nothing is in memory. Does not create one.</summary>
        public static PlayerProfile Peek()
        {
            DropIfStale();
            if (profile != null) return profile;
            var json = PlayerPrefs.GetString(LocalKey, "");
            if (string.IsNullOrEmpty(json)) return null;
            try { return PlayerProfile.FromJson(json); }
            catch (Exception) { return null; }
        }

        /// <summary>Keeps a profile for the menu and the next launch. Does not call Cloud Save.</summary>
        public static void Remember(PlayerProfile loaded)
        {
            Install();
            profile = loaded ?? PlayerProfile.Create(0);
            var json = profile.ToJson();
            PlayerPrefs.SetString(LocalKey, json);
            PlayerPrefs.Save();
            LookChoice.Set(profile.BodySlug ?? "");
            Bind();
        }

        /// <summary>Drops the in-memory profile. Tests restore a previous save with this.</summary>
        public static void Forget()
        {
            profile = null;
            PlayerPrefs.DeleteKey(LocalKey);
            PlayerPrefs.Save();
            LookChoice.Clear();
            Bind();
        }

        static int Submit(int verb, int token, int meter, int flags, ulong target)
        {
            var bridge = Find();
            if (bridge != null && bridge.IsSpawned)
            {
                if (bridge.IsServer)
                {
                    ulong id = LocalId();
                    bridge.ServerJob(id == ulong.MaxValue ? 0UL : id, verb, token, meter, flags, target);
                }
                else bridge.RequestJobRpc(verb, token, meter, flags, target);
                return -1;
            }
            return ApplyLocal(verb, token, meter, flags, false);
        }

        public static int ApplyLocal(int verb, int token, int meter, int flags, bool queueCash)
        {
            var role = CurrentRole();
            if (!JobPay.RoleAllows((int)role, verb)) return 0;
            if (token > 0 && !Remember(token)) return 0;
            LoadIfNeeded();
            var pay = JobPay.FromRequest(verb, meter, flags);
            var day = DateTime.UtcNow;
            int before = profile.Find(role).Cash;
            JobWallet.Grant(profile, role, pay, day.Year, day.Month, day.Day);
            int delta = profile.Find(role).Cash - before;
            Save();
            if (queueCash && delta > 0) ShiftSync.PendingCash += delta;
            return delta;
        }

        public static void NoteAccepted(ulong actor, int verb, int token, int meter, int flags, ulong subject)
        {
            if (verb == JobVerb.Arrest && subject == LocalId() && token != 0 && token != ShiftSync.CuffToken)
            {
                ShiftSync.CuffToken = token;
                if (GameSession.Instance != null) GameSession.Instance.CuffHome();
            }
            if (actor != LocalId() || token == 0) return;
            ApplyLocal(verb, token, meter, flags, true);
        }

        static bool Remember(int token)
        {
            for (int i = 0; i < seenCount; i++)
                if (seenTokens[i] == token) return false;
            if (seenCount < seenTokens.Length) seenTokens[seenCount++] = token;
            else
            {
                for (int i = 1; i < seenTokens.Length; i++) seenTokens[i - 1] = seenTokens[i];
                seenTokens[seenTokens.Length - 1] = token;
            }
            return true;
        }

        static string Hud()
        {
            LoadIfNeeded();
            var role = CurrentRole();
            var day = DateTime.UtcNow;
            JobWallet.Ensure(profile, (int)role, day.Year, day.Month, day.Day);
            return JobWallet.Format(profile, role);
        }

        // A new game bumps SaveGame.Generation and deletes the disk copy. Drop the copy in memory too.
        static void DropIfStale()
        {
            if (boundGen == SaveGame.Generation) return;
            profile = null;
            boundGen = SaveGame.Generation;
        }

        static void Bind() => boundGen = SaveGame.Generation;

        static void LoadIfNeeded()
        {
            DropIfStale();
            if (profile != null) return;
            if (OnlineArrival.Active && !string.IsNullOrEmpty(OnlineArrival.ProfileJson))
            {
                try { profile = PlayerProfile.FromJson(OnlineArrival.ProfileJson); }
                catch (Exception) { profile = null; }
            }
            if (profile == null)
            {
                var json = PlayerPrefs.GetString(LocalKey, "");
                if (!string.IsNullOrEmpty(json))
                {
                    try { profile = PlayerProfile.FromJson(json); }
                    catch (Exception) { profile = null; }
                }
            }
            if (profile == null) profile = PlayerProfile.Create(0);
            Bind();
        }

        static void Save()
        {
            if (profile == null) return;
            var json = profile.ToJson();
            PlayerPrefs.SetString(LocalKey, json);
            PlayerPrefs.Save();
            cloud?.Invoke(json);
        }

        static CityRole CurrentRole()
        {
            if (!OnlineArrival.Active || string.IsNullOrEmpty(OnlineArrival.Role)) return CityRole.Crew;
            if (Enum.TryParse(OnlineArrival.Role, out CityRole role) && Enum.IsDefined(typeof(CityRole), role)) return role;
            return CityRole.Crew;
        }

        static ulong LocalId()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsClient) return ulong.MaxValue;
            return nm.LocalClientId;
        }

        static NetworkWorldBridge Find()
        {
            var all = UnityEngine.Object.FindObjectsByType<NetworkWorldBridge>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].IsSpawned) return all[i];
            return null;
        }
    }
}
