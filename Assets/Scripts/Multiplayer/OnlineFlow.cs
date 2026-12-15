// Online play, one step at a time. Services are injected so tests never sign in or open a socket.
// The player reaches the role list only after initialize, anonymous sign-in, a lobby, and a profile load.
using System;
using System.Collections.Generic;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Multiplayer
{
    public enum OnlinePhase
    {
        Idle,
        Initialize,
        SignIn,
        Lobby,
        Profile,
        Role,
        City,
        Failed,
    }

    public sealed class ServiceResult
    {
        public bool Ok;
        public string Message = "";
        public string PlayerId = "";
        public string LobbyId = "";
        public bool Host;
        public string ProfileJson = "";
        public Dictionary<string, string> LobbyData;
    }

    public interface IOnlineServices
    {
        void Initialize(Action<ServiceResult> done);
        void SignIn(Action<ServiceResult> done);
        void JoinOrCreate(Action<ServiceResult> done);
        void LoadProfile(Action<ServiceResult> done);
        void SaveProfile(string json, Action<ServiceResult> done);
        void RequestDeployment(string lobbyId, Action<ServiceResult> done);
        void PublishServer(string lobbyId, string address, int port, string deploymentId, Action<ServiceResult> done);
    }

    public sealed class OnlineFlow
    {
        public const string EnvironmentName = "production";
        public const string ProfileKey = "player-profile";
        public const string OfflineMessage = "Could not reach online services. Check your connection and try again.";

        public OnlinePhase Phase { get; private set; } = OnlinePhase.Idle;
        public string Notice { get; private set; } = "";
        public string PlayerId { get; private set; } = "";
        public string LobbyId { get; private set; } = "";
        public bool IsHost { get; private set; }
        public int Heat { get; private set; }
        public bool MajorRaid { get; private set; }
        public PlayerProfile Profile { get; private set; }
        public CityRole Role { get; private set; }
        public CrewId Crew { get; private set; }
        public int BodyIndex { get; private set; }
        public ServerEndpoint Endpoint { get; private set; } = new ServerEndpoint();
        public string ServerNote { get; private set; } = "";
        public bool EnteredCity { get; private set; }
        public bool BackToTitle => Phase == OnlinePhase.Failed;

        public Action OnRole;
        public Action OnFailed;
        public Action OnCity;

        readonly IOnlineServices services;

        public OnlineFlow(IOnlineServices services)
        {
            this.services = services ?? throw new ArgumentNullException(nameof(services));
        }

        public void Start()
        {
            if (Phase != OnlinePhase.Idle && Phase != OnlinePhase.Failed) return;
            EnteredCity = false;
            Notice = "Connecting...";
            Phase = OnlinePhase.Initialize;
            services.Initialize(OnInitialized);
        }

        public bool Choose(CityRole role, CrewId crew, int heat, bool majorRaid, int bodyIndex = 0)
        {
            if (Phase != OnlinePhase.Role || Profile == null) return false;
            if (!LaunchRoles.IsOffered(role)) return false;
            var resolved = LaunchRoles.Resolve(role, heat, majorRaid);
            if (resolved == CityRole.Swat && !RoleRules.CanDeploySwat(heat, majorRaid)) return false;
            if (resolved == CityRole.Crew)
            {
                if (!CrewIds.IsPlayable(crew)) return false;
            }
            else crew = CrewId.None;

            Role = resolved;
            Crew = crew;
            BodyIndex = bodyIndex < 0 ? 0 : bodyIndex;
            string slug = "";
            if (resolved != CityRole.Crew)
            {
                var looks = RoleLineup.Bodies((int)resolved);
                if (looks.Length > 0) slug = looks[BodyIndex % looks.Length];
            }
            Profile.BodySlug = slug;
            Profile.LastRole = (int)resolved;
            var slot = Profile.Find(resolved);
            if (slot.Xp == 0 && slot.Cash == 0) slot.Cash = ServerWorldState.StartingCash;
            Normalize(Profile);
            Notice = "Saving...";
            services.SaveProfile(Profile.ToJson(), OnSaved);
            return true;
        }

        public void Fail(string message)
        {
            Phase = OnlinePhase.Failed;
            EnteredCity = false;
            Notice = string.IsNullOrWhiteSpace(message) ? "Online play is unavailable." : message;
            OnFailed?.Invoke();
        }

        void OnInitialized(ServiceResult result)
        {
            if (result == null || !result.Ok)
            {
                Fail(result != null && !string.IsNullOrWhiteSpace(result.Message) ? result.Message : OfflineMessage);
                return;
            }
            Phase = OnlinePhase.SignIn;
            services.SignIn(OnSignedIn);
        }

        void OnSignedIn(ServiceResult result)
        {
            if (result == null || !result.Ok || string.IsNullOrWhiteSpace(result.PlayerId))
            {
                Fail(result != null && !string.IsNullOrWhiteSpace(result.Message) ? result.Message : "Sign in failed. Try again in a moment.");
                return;
            }
            PlayerId = result.PlayerId;
            Phase = OnlinePhase.Lobby;
            services.JoinOrCreate(OnLobby);
        }

        void OnLobby(ServiceResult result)
        {
            if (result == null || !result.Ok || string.IsNullOrWhiteSpace(result.LobbyId))
            {
                Fail(result != null && !string.IsNullOrWhiteSpace(result.Message) ? result.Message : "Could not join a room. Try again in a moment.");
                return;
            }
            LobbyId = result.LobbyId;
            IsHost = result.Host;
            EdgegapAllocation.ReadHeat(result.LobbyData, out var heat, out var raid);
            Heat = heat;
            MajorRaid = raid;
            if (EdgegapAllocation.TryRead(result.LobbyData, out var endpoint)) Endpoint = endpoint;
            if (Endpoint.Ready || !IsHost)
            {
                LoadTheProfile();
                return;
            }
            services.RequestDeployment(LobbyId, OnDeployment);
        }

        void OnDeployment(ServiceResult result)
        {
            if (result != null && result.Ok && EdgegapAllocation.TryRead(result.LobbyData, out var endpoint))
            {
                Endpoint = endpoint;
                services.PublishServer(LobbyId, endpoint.Address, endpoint.Port, endpoint.DeploymentId, _ => LoadTheProfile());
                return;
            }
            ServerNote = EdgegapAllocation.NotAssigned;
            LoadTheProfile();
        }

        void LoadTheProfile()
        {
            Phase = OnlinePhase.Profile;
            services.LoadProfile(OnProfile);
        }

        void OnProfile(ServiceResult result)
        {
            if (result == null || !result.Ok)
            {
                Fail(result != null && !string.IsNullOrWhiteSpace(result.Message) ? result.Message : "Could not load your profile. Try again in a moment.");
                return;
            }
            PlayerProfile profile = null;
            if (!string.IsNullOrWhiteSpace(result.ProfileJson))
            {
                try { profile = PlayerProfile.FromJson(result.ProfileJson); }
                catch (Exception) { profile = null; }
            }
            if (!string.IsNullOrWhiteSpace(result.ProfileJson) && profile == null)
            {
                Fail("Could not read the saved profile.");
                return;
            }
            if (profile == null) profile = PlayerProfile.Create(0);
            profile.PlayerKey = PlayerId;
            Profile = profile;
            Phase = OnlinePhase.Role;
            Notice = "Pick a shift.";
            OnRole?.Invoke();
        }

        void OnSaved(ServiceResult result)
        {
            if (result == null || !result.Ok)
            {
                Fail(result != null && !string.IsNullOrWhiteSpace(result.Message) ? result.Message : "Could not save your profile. Try again in a moment.");
                return;
            }
            Phase = OnlinePhase.City;
            EnteredCity = true;
            Notice = ServerNote ?? "";
            OnCity?.Invoke();
        }

        public static void Normalize(PlayerProfile profile)
        {
            if (profile == null || profile.Roles == null) return;
            for (int i = 0; i < profile.Roles.Length; i++)
            {
                var slot = profile.Roles[i];
                if (slot == null) continue;
                if (slot.Xp < 0) slot.Xp = 0;
                if (slot.Cash < 0) slot.Cash = 0;
                slot.Rank = RoleRules.RankFor(slot.Xp);
            }
        }
    }
}
