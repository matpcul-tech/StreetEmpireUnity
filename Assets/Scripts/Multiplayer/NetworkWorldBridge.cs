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
        public int Body;

        public bool Equals(SeatNet other) =>
            ClientId == other.ClientId && Role == other.Role && Crew == other.Crew && Cash == other.Cash
            && Heat == other.Heat && Hp == other.Hp && Rank == other.Rank && Xp == other.Xp && Alive == other.Alive
            && Body == other.Body;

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
        public NetworkList<JobNet> Jobs = new NetworkList<JobNet>();

        public MultiplayerSession Session { get; private set; }

        public void Bind(MultiplayerSession session) => Session = session;

        public override void OnNetworkSpawn()
        {
            ShiftSync.PublishCity = ServerPostCity;
            if (!IsServer)
            {
                ShiftSync.RemoteCity = true;
                return;
            }
            ShiftSync.RemoteCity = false;
            if (Session == null) Session = new MultiplayerSession(RoomConfig.FromProcess());
            Publish();
        }

        public override void OnNetworkDespawn()
        {
            if (ShiftSync.PublishCity == ServerPostCity) ShiftSync.PublishCity = null;
            ShiftSync.RemoteCity = false;
            ShiftSync.RemoteCount = 0;
            ShiftSync.HasLocal = false;
            base.OnNetworkDespawn();
        }

        public RoleSwitchResult LastRoleSwitch { get; private set; }

        public JoinResult ServerJoin(ulong clientId, CityRole role, string preferred, int bodyCode = 0)
        {
            if (Session == null) return JoinResult.Full;
            var result = Session.Join(clientId, role, preferred, bodyCode);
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

        public RejectReason ServerJob(ulong id, int verb, int token, int meter, int flags, ulong target)
        {
            if (Session == null) return RejectReason.Unauthorized;
            var reason = Session.World.TryApply(WorldRequest.Job(id, verb, token, meter, flags, target));
            if (IsSpawned && IsServer)
            {
                LastReject.Value = (int)reason;
                if (reason == RejectReason.None) Revision.Value = Revision.Value + 1;
                Publish();
            }
            return reason;
        }

        public void ServerPostCity(ShiftPing[] pings, int count)
        {
            if (!IsSpawned || !IsServer || Session == null || pings == null) return;
            if (count < 0) count = 0;
            if (count > pings.Length) count = pings.Length;
            var incoming = new JobPing[count];
            for (int i = 0; i < count; i++)
            {
                incoming[i] = new JobPing
                {
                    Actor = ShiftSync.NpcActor,
                    Subject = pings[i].Subject,
                    Verb = pings[i].Verb,
                    Token = pings[i].Token,
                    Meter = pings[i].Meter,
                    Flags = pings[i].Flags,
                    X = (int)(pings[i].X * 10f),
                    Z = (int)(pings[i].Z * 10f),
                    Step = pings[i].Step,
                };
            }
            Session.World.ReplaceActor(ShiftSync.NpcActor, incoming, count);
            Publish();
        }

        [Rpc(SendTo.Server)]
        public void JoinRpc(int role, string crew, int body, RpcParams rpcParams = default)
        {
            var id = rpcParams.Receive.SenderClientId;
            if (!Enum.IsDefined(typeof(CityRole), role)) return;
            ServerJoin(id, (CityRole)role, crew, body);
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

        [Rpc(SendTo.Server)]
        public void RequestJobRpc(int verb, int token, int meter, int flags, ulong target, RpcParams rpcParams = default)
        {
            var id = rpcParams.Receive.SenderClientId;
            ServerJob(id, verb, token, meter, flags, target);
        }

        void Update()
        {
            if (!IsSpawned) return;
            CopyJobs();
            CopyRoles();
        }

        void CopyRoles()
        {
            var counts = new int[8];
            if (IsServer && Session != null)
            {
                var ids = Session.World.PlayerIds();
                for (int i = 0; i < ids.Length; i++)
                {
                    if (!Session.World.TryGet(ids[i], out var seat)) continue;
                    int role = (int)seat.Role;
                    if (role >= 0 && role < counts.Length) counts[role]++;
                }
            }
            else
            {
                for (int i = 0; i < Seats.Count; i++)
                {
                    int role = Seats[i].Role;
                    if (role >= 0 && role < counts.Length) counts[role]++;
                }
            }
            ulong wanted = 0;
            if (IsServer && Session != null)
            {
                var ids = Session.World.PlayerIds();
                for (int i = 0; i < ids.Length; i++)
                {
                    if (!Session.World.TryGet(ids[i], out var seat)) continue;
                    if (seat.Alive && seat.Role == CityRole.Crew && seat.Heat > 0) { wanted = seat.Id; break; }
                }
            }
            else
            {
                for (int i = 0; i < Seats.Count; i++)
                {
                    var seat = Seats[i];
                    if (seat.Alive != 0 && seat.Role == (int)CityRole.Crew && seat.Heat > 0) { wanted = seat.ClientId; break; }
                }
            }
            ShiftSync.WantedCrew = wanted;
            ShiftSync.PlayersOnRole = counts;
            ShiftSync.RemoteCity = !IsServer;
            var nm = NetworkManager.Singleton;
            if (nm != null && (nm.IsClient || nm.IsServer))
            {
                ShiftSync.HasLocal = nm.IsClient;
                if (nm.IsClient) ShiftSync.LocalId = nm.LocalClientId;
            }
            int remoteN = 0;
            if (IsServer && Session != null)
            {
                var ids = Session.World.PlayerIds();
                for (int i = 0; i < ids.Length && remoteN < ShiftSync.Remotes.Length; i++)
                {
                    if (!Session.World.TryGet(ids[i], out var seat)) continue;
                    ShiftSync.Remotes[remoteN++] = new RemoteSeat { Id = seat.Id, Code = seat.Body };
                }
            }
            else
            {
                for (int i = 0; i < Seats.Count && remoteN < ShiftSync.Remotes.Length; i++)
                    ShiftSync.Remotes[remoteN++] = new RemoteSeat { Id = Seats[i].ClientId, Code = Seats[i].Body };
            }
            ShiftSync.RemoteCount = remoteN;
        }

        void CopyJobs()
        {
            int n = Jobs.Count;
            if (n > ShiftSync.Seen.Length) n = ShiftSync.Seen.Length;
            for (int i = 0; i < n; i++)
            {
                var job = Jobs[i];
                var ping = new ShiftPing
                {
                    Actor = job.Actor,
                    Subject = job.Subject,
                    Verb = job.Verb,
                    Token = job.Token,
                    Cash = job.Cash,
                    Meter = job.Meter,
                    Flags = job.Flags,
                    X = job.X * 0.1f,
                    Z = job.Z * 0.1f,
                    Step = job.Step,
                };
                ShiftSync.Seen[i] = ping;
                if (job.Actor != ShiftSync.NpcActor && job.Token != 0)
                    JobBridge.NoteAccepted(job.Actor, job.Verb, job.Token, job.Meter, job.Flags, job.Subject);
            }
            ShiftSync.Count = n;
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
                    Body = seat.Body,
                });
            }
            for (int b = 0; b < Session.World.BlockCount; b++)
            {
                var owner = Session.World.TurfOwner(b);
                if (owner == CrewId.None) continue;
                Turf.Add(new TurfNet { BlockId = b, Crew = (int)owner });
            }
            while (Jobs.Count > 0) Jobs.RemoveAt(Jobs.Count - 1);
            var posted = Session.World.Jobs;
            for (int i = 0; i < posted.Count; i++)
            {
                var ping = posted[i];
                Jobs.Add(new JobNet
                {
                    Actor = ping.Actor,
                    Subject = ping.Subject,
                    Verb = ping.Verb,
                    Token = ping.Token,
                    Cash = ping.Cash,
                    Meter = ping.Meter,
                    Flags = ping.Flags,
                    X = ping.X,
                    Z = ping.Z,
                    Step = ping.Step,
                });
            }
        }
    }

    public struct JobNet : IEquatable<JobNet>, INetworkSerializeByMemcpy
    {
        public ulong Actor;
        public ulong Subject;
        public int Verb;
        public int Token;
        public int Cash;
        public int Meter;
        public int Flags;
        public int X;
        public int Z;
        public int Step;

        public bool Equals(JobNet other) =>
            Actor == other.Actor && Subject == other.Subject && Verb == other.Verb && Token == other.Token
            && Cash == other.Cash && Meter == other.Meter && Flags == other.Flags && X == other.X && Z == other.Z && Step == other.Step;

        public override bool Equals(object obj) => obj is JobNet other && Equals(other);
        public override int GetHashCode() => Token;
    }
}
