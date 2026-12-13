// Clients ask. The server checks ServerWorldState and copies the result into NetworkList / NetworkVariable.
using System;
using StreetEmpire.Game;
using Unity.Netcode;

namespace StreetEmpire.Multiplayer
{
    public struct SeatNet : IEquatable<SeatNet>, INetworkSerializeByMemcpy
    {
        public ulong ClientId;
        public int Role;
        public int Crew;
        public int Cash;
        public int Heat;
        public int Hp;
        public int Rank;
        public int Xp;
        public byte Alive;

        public bool Equals(SeatNet other) =>
            ClientId == other.ClientId && Role == other.Role && Crew == other.Crew && Cash == other.Cash
            && Heat == other.Heat && Hp == other.Hp && Rank == other.Rank && Xp == other.Xp && Alive == other.Alive;

        public override bool Equals(object obj) => obj is SeatNet other && Equals(other);
        public override int GetHashCode() => ClientId.GetHashCode();
    }

    public struct TurfNet : IEquatable<TurfNet>, INetworkSerializeByMemcpy
    {
        public int BlockId;
        public int Crew;

        public bool Equals(TurfNet other) => BlockId == other.BlockId && Crew == other.Crew;
        public override bool Equals(object obj) => obj is TurfNet other && Equals(other);
        public override int GetHashCode() => BlockId;
    }

    public class NetworkWorldBridge : NetworkBehaviour
    {
        public NetworkVariable<int> Revision = new NetworkVariable<int>(0);
        public NetworkVariable<int> LastReject = new NetworkVariable<int>(0);
        public NetworkList<SeatNet> Seats = new NetworkList<SeatNet>();
        public NetworkList<TurfNet> Turf = new NetworkList<TurfNet>();

        public MultiplayerSession Session { get; private set; }

        public void Bind(MultiplayerSession session) => Session = session;

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            if (Session == null) Session = new MultiplayerSession(RoomConfig.FromProcess());
            Publish();
        }

        public RoleSwitchResult LastRoleSwitch { get; private set; }

        public JoinResult ServerJoin(ulong clientId, CityRole role, string preferred)
        {
            if (Session == null) return JoinResult.Full;
            var result = Session.Join(clientId, role, preferred);
            if (result == JoinResult.Joined) CityPopulation.NoteSeated(Session.Roster.Count);
            if (IsSpawned && IsServer) Publish();
            return result;
        }

        public RoleSwitchResult ServerSwitch(ulong clientId, CityRole role, string preferred)
        {
            if (Session == null) return RoleSwitchResult.Unauthorized;
            LastRoleSwitch = Session.SwitchRole(clientId, clientId, role, preferred);
            if (LastRoleSwitch == RoleSwitchResult.Switched && IsSpawned && IsServer) Publish();
            return LastRoleSwitch;
        }

        public bool ServerLeave(ulong clientId)
        {
            if (Session == null) return false;
            bool left = Session.Leave(clientId);
            if (left) CityPopulation.NoteSeated(Session.Roster.Count);
            if (left && IsSpawned && IsServer) Publish();
            return left;
        }

        public RejectReason Submit(WorldRequest request)
        {
            if (!IsSpawned || !IsServer || Session == null) return RejectReason.Unauthorized;
            var reason = Session.World.TryApply(request);
            LastReject.Value = (int)reason;
            if (reason == RejectReason.None) Revision.Value = Revision.Value + 1;
            Publish();
            return reason;
        }

        public int CashOf(ulong clientId)
        {
            for (int i = 0; i < Seats.Count; i++)
                if (Seats[i].ClientId == clientId) return Seats[i].Cash;
            return -1;
        }

        public int RoleOf(ulong clientId)
        {
            for (int i = 0; i < Seats.Count; i++)
                if (Seats[i].ClientId == clientId) return Seats[i].Role;
            return -1;
        }

        public int CrewOf(ulong clientId)
        {
            for (int i = 0; i < Seats.Count; i++)
                if (Seats[i].ClientId == clientId) return Seats[i].Crew;
            return -1;
        }

        public int TurfCrew(int blockId)
        {
            for (int i = 0; i < Turf.Count; i++)
                if (Turf[i].BlockId == blockId) return Turf[i].Crew;
            return -1;
        }

        public void Republish()
        {
            if (IsSpawned && IsServer) Publish();
        }

        [Rpc(SendTo.Server)]
        public void JoinRpc(int role, string crew, RpcParams rpcParams = default)
        {
            var id = rpcParams.Receive.SenderClientId;
            if (!Enum.IsDefined(typeof(CityRole), role)) return;
            ServerJoin(id, (CityRole)role, crew);
        }

        [Rpc(SendTo.Server)]
        public void SwitchRoleRpc(int role, string crew, RpcParams rpcParams = default)
        {
            var id = rpcParams.Receive.SenderClientId;
            if (!Enum.IsDefined(typeof(CityRole), role)) return;
            ServerSwitch(id, (CityRole)role, crew);
        }

        [Rpc(SendTo.Server)]
        public void RequestClaimTurfRpc(int blockId, RpcParams rpcParams = default)
        {
            var id = rpcParams.Receive.SenderClientId;
            Submit(WorldRequest.Claim(id, blockId));
        }

        [Rpc(SendTo.Server)]
        public void RequestAddCashRpc(int amount, RpcParams rpcParams = default)
        {
            var id = rpcParams.Receive.SenderClientId;
            Submit(WorldRequest.AddCash(id, amount));
        }

        [Rpc(SendTo.Server)]
        public void RequestSpendCashRpc(int amount, RpcParams rpcParams = default)
        {
            var id = rpcParams.Receive.SenderClientId;
            Submit(WorldRequest.SpendCash(id, amount));
        }

        [Rpc(SendTo.Server)]
        public void RequestSetHeatRpc(int stars, RpcParams rpcParams = default)
        {
            var id = rpcParams.Receive.SenderClientId;
            Submit(WorldRequest.SetHeat(id, stars));
        }

        [Rpc(SendTo.Server)]
        public void RequestHitRpc(ulong targetId, int damage, RpcParams rpcParams = default)
        {
            var id = rpcParams.Receive.SenderClientId;
            Submit(WorldRequest.Hit(id, targetId, damage));
        }

        void Publish()
        {
            if (Session == null) return;
            while (Seats.Count > 0) Seats.RemoveAt(Seats.Count - 1);
            while (Turf.Count > 0) Turf.RemoveAt(Turf.Count - 1);
            var ids = Session.World.PlayerIds();
            for (int i = 0; i < ids.Length; i++)
            {
                if (!Session.World.TryGet(ids[i], out var seat)) continue;
                var progress = seat.Profile != null ? seat.Profile.Find(seat.Role) : null;
                Seats.Add(new SeatNet
                {
                    ClientId = ids[i],
                    Role = (int)seat.Role,
                    Crew = (int)seat.Crew,
                    Cash = seat.Cash,
                    Heat = seat.Heat,
                    Hp = seat.Hp,
                    Rank = progress != null ? progress.Rank : 1,
                    Xp = progress != null ? progress.Xp : 0,
                    Alive = seat.Alive ? (byte)1 : (byte)0,
                });
            }
            for (int b = 0; b < Session.World.BlockCount; b++)
            {
                var owner = Session.World.TurfOwner(b);
                if (owner == CrewId.None) continue;
                Turf.Add(new TurfNet { BlockId = b, Crew = (int)owner });
            }
        }
    }
}
