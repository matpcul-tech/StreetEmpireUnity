// Real Unity Gaming Services calls. Constructed only after the player presses Online.
// RequestDeployment does not call Edgegap. The API token is not in the player.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using StreetEmpire.Sim.Jobs;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    public sealed class UgsOnlineServices : IOnlineServices
    {
        public void Initialize(Action<ServiceResult> done)
        {
            UgsGate.Calls++;
            Run(InitAsync(), done, OnlineFlow.OfflineMessage);
        }

        public void SignIn(Action<ServiceResult> done)
        {
            UgsGate.Calls++;
            Run(SignInAsync(), done, "Sign in failed. Try again in a moment.");
        }

        public void JoinOrCreate(Action<ServiceResult> done)
        {
            UgsGate.Calls++;
            Run(JoinAsync(), done, "Could not join a room. Try again in a moment.");
        }

        public void LoadProfile(Action<ServiceResult> done)
        {
            UgsGate.Calls++;
            Run(LoadAsync(), done, "Could not load your profile. Try again in a moment.");
        }

        public void SaveProfile(string json, Action<ServiceResult> done)
        {
            UgsGate.Calls++;
            Run(SaveAsync(json), done, "Could not save your profile. Try again in a moment.");
        }

        public void RequestDeployment(string lobbyId, Action<ServiceResult> done)
        {
            UgsGate.Calls++;
            // Stub for the next slice. A backend will create the Edgegap deployment and return
            // the address. This player never sends Authorization headers and never reads a token.
            if (done != null) done(new ServiceResult { Ok = false, Message = EdgegapAllocation.NotAssigned });
        }

        public void PublishServer(string lobbyId, string address, int port, string deploymentId, Action<ServiceResult> done)
        {
            UgsGate.Calls++;
            Run(PublishAsync(lobbyId, address, port, deploymentId), done, "Could not publish the server address.");
        }

        public void Ping(string lobbyId)
        {
            if (string.IsNullOrEmpty(lobbyId)) return;
            UgsGate.Calls++;
            _ = PingAsync(lobbyId);
        }

        public void QueryRooms(Action<RoomQuery> done)
        {
            UgsGate.Calls++;
            RunQuery(QueryAsync(), done);
        }

        public void CreateRoom(Action<ServiceResult> done)
        {
            UgsGate.Calls++;
            Run(CreateAsync(), done, "Could not create a room. Try again in a moment.");
        }

        public void JoinRoom(string lobbyId, Action<ServiceResult> done)
        {
            UgsGate.Calls++;
            Run(JoinByIdAsync(lobbyId), done, "Could not join that room. Try again in a moment.");
        }

        static async Task<ServiceResult> InitAsync()
        {
            var options = new InitializationOptions();
            options.SetOption("com.unity.services.core.environment-name", OnlineFlow.EnvironmentName);
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
                await UnityServices.InitializeAsync(options);
            else if (UnityServices.State != ServicesInitializationState.Initialized)
                return Fail(OnlineFlow.OfflineMessage);
            return new ServiceResult { Ok = true };
        }

        static async Task<ServiceResult> SignInAsync()
        {
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            var id = AuthenticationService.Instance.PlayerId;
            if (string.IsNullOrEmpty(id)) return Fail("Sign in failed. Try again in a moment.");
            return new ServiceResult { Ok = true, PlayerId = id };
        }

        static async Task<ServiceResult> JoinAsync()
        {
            var filters = new List<QueryFilter>
            {
                new QueryFilter(field: QueryFilter.FieldOptions.S1, value: EdgegapAllocation.GameId, op: QueryFilter.OpOptions.EQ),
                new QueryFilter(field: QueryFilter.FieldOptions.AvailableSlots, value: "0", op: QueryFilter.OpOptions.GT),
            };
            Lobby lobby = null;
            try
            {
                lobby = await LobbyService.Instance.QuickJoinLobbyAsync(new QuickJoinLobbyOptions { Filter = filters });
            }
            catch (Exception e)
            {
                Debug.Log("[Online] no open room (" + e.GetType().Name + "), creating one");
            }
            bool created = false;
            if (lobby == null)
            {
                var options = new CreateLobbyOptions { IsPrivate = false, Data = FreshLobbyData() };
                lobby = await LobbyService.Instance.CreateLobbyAsync("Street Room", RoomConfig.DefaultMaxPlayers, options);
                created = true;
            }
            var playerId = AuthenticationService.Instance.PlayerId ?? "";
            bool host = created || (!string.IsNullOrEmpty(lobby.HostId) && lobby.HostId == playerId);
            return new ServiceResult { Ok = true, LobbyId = lobby.Id, Host = host, LobbyData = Copy(lobby) };
        }

        static async Task<RoomQuery> QueryAsync()
        {
            var filters = new List<QueryFilter>
            {
                new QueryFilter(field: QueryFilter.FieldOptions.S1, value: EdgegapAllocation.GameId, op: QueryFilter.OpOptions.EQ),
            };
            var response = await LobbyService.Instance.QueryLobbiesAsync(new QueryLobbiesOptions { Count = 25, Filters = filters });
            var list = new List<MenuRoom>();
            if (response != null && response.Results != null)
            {
                for (int i = 0; i < response.Results.Count; i++)
                    list.Add(ToRoom(response.Results[i]));
            }
            return new RoomQuery { Ok = true, Rooms = list.ToArray() };
        }

        static MenuRoom ToRoom(Lobby lobby)
        {
            var room = new MenuRoom();
            if (lobby == null) return room;
            room.Id = lobby.Id ?? "";
            room.Name = string.IsNullOrEmpty(lobby.Name) ? RoomConfig.DefaultRoomName : lobby.Name;
            if (lobby.Players != null)
            {
                room.HasPlayers = true;
                room.Players = lobby.Players.Count;
            }
            if (lobby.MaxPlayers > 0) room.Capacity = lobby.MaxPlayers;
            // Region and ping stay unset. This client does not measure them, and it does not copy a guess from lobby data.
            return room;
        }

        static async Task<ServiceResult> CreateAsync()
        {
            var options = new CreateLobbyOptions { IsPrivate = false, Data = FreshLobbyData() };
            var lobby = await LobbyService.Instance.CreateLobbyAsync(RoomConfig.DefaultRoomName, RoomConfig.DefaultMaxPlayers, options);
            var playerId = AuthenticationService.Instance.PlayerId ?? "";
            bool host = lobby != null && (string.IsNullOrEmpty(lobby.HostId) || lobby.HostId == playerId);
            return new ServiceResult { Ok = true, LobbyId = lobby != null ? lobby.Id : "", Host = host, LobbyData = Copy(lobby) };
        }

        static async Task<ServiceResult> JoinByIdAsync(string lobbyId)
        {
            var lobby = await LobbyService.Instance.JoinLobbyByIdAsync(lobbyId);
            var playerId = AuthenticationService.Instance.PlayerId ?? "";
            bool host = lobby != null && !string.IsNullOrEmpty(lobby.HostId) && lobby.HostId == playerId;
            return new ServiceResult { Ok = true, LobbyId = lobby != null ? lobby.Id : "", Host = host, LobbyData = Copy(lobby) };
        }

        static async Task<ServiceResult> LoadAsync()
        {
            var keys = new HashSet<string> { OnlineFlow.ProfileKey };
            var data = await CloudSaveService.Instance.Data.Player.LoadAsync(keys);
            string json = "";
            if (data != null && data.TryGetValue(OnlineFlow.ProfileKey, out var item) && item != null && item.Value != null)
                json = item.Value.GetAs<string>() ?? "";
            return new ServiceResult { Ok = true, ProfileJson = json };
        }

        static async Task<ServiceResult> SaveAsync(string json)
        {
            var body = new Dictionary<string, object> { { OnlineFlow.ProfileKey, json ?? "" } };
            await CloudSaveService.Instance.Data.Player.SaveAsync(body);
            return new ServiceResult { Ok = true };
        }

        static async Task<ServiceResult> PublishAsync(string lobbyId, string address, int port, string deploymentId)
        {
            var data = new Dictionary<string, DataObject>
            {
                { EdgegapAllocation.AddressKey, new DataObject(DataObject.VisibilityOptions.Member, address ?? "") },
                { EdgegapAllocation.PortKey, new DataObject(DataObject.VisibilityOptions.Member, port.ToString(System.Globalization.CultureInfo.InvariantCulture)) },
                { EdgegapAllocation.DeploymentKey, new DataObject(DataObject.VisibilityOptions.Member, deploymentId ?? "") },
            };
            await LobbyService.Instance.UpdateLobbyAsync(lobbyId, new UpdateLobbyOptions { Data = data });
            return new ServiceResult { Ok = true };
        }

        static async Task PingAsync(string lobbyId)
        {
            try { await LobbyService.Instance.SendHeartbeatPingAsync(lobbyId); }
            catch (Exception e) { Debug.LogWarning("[Online] heartbeat failed: " + e.GetType().Name); }
        }

        static Dictionary<string, DataObject> FreshLobbyData()
        {
            return new Dictionary<string, DataObject>
            {
                { EdgegapAllocation.GameKey, new DataObject(DataObject.VisibilityOptions.Public, EdgegapAllocation.GameId, DataObject.IndexOptions.S1) },
                { EdgegapAllocation.AddressKey, new DataObject(DataObject.VisibilityOptions.Member, "") },
                { EdgegapAllocation.PortKey, new DataObject(DataObject.VisibilityOptions.Member, "0") },
                { EdgegapAllocation.DeploymentKey, new DataObject(DataObject.VisibilityOptions.Member, "") },
                { EdgegapAllocation.HeatKey, new DataObject(DataObject.VisibilityOptions.Member, "0") },
                { EdgegapAllocation.RaidKey, new DataObject(DataObject.VisibilityOptions.Member, "0") },
            };
        }

        static Dictionary<string, string> Copy(Lobby lobby)
        {
            var map = new Dictionary<string, string>();
            if (lobby == null || lobby.Data == null) return map;
            foreach (var pair in lobby.Data)
                map[pair.Key] = pair.Value != null ? (pair.Value.Value ?? "") : "";
            return map;
        }

        static async void RunQuery(Task<RoomQuery> task, Action<RoomQuery> done)
        {
            RoomQuery result;
            try { result = await task; }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] room list failed: " + e.GetType().Name);
                result = new RoomQuery { Ok = false, Message = "Could not list rooms." };
            }
            if (done != null) done(result);
        }

        static async void Run(Task<ServiceResult> task, Action<ServiceResult> done, string fallback)
        {
            ServiceResult result;
            try { result = await task; }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] service call failed: " + e.GetType().Name);
                result = Fail(fallback);
            }
            if (done != null) done(result);
        }

        static ServiceResult Fail(string message) => new ServiceResult { Ok = false, Message = message };
    }
}
