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

    /// <summary>One incident as the room shares it (docs/ROLES.md): a crash on one phone is a call on every phone.</summary>
    public struct IncidentNet : IEquatable<IncidentNet>, INetworkSerializeByMemcpy
    {
        public int Id;
        public int Kind;
        public int Seed;
        public int Open;
        public float X, Z, At;
        public byte Hurt;
        public byte Secured;
        public byte Worked;

        public bool Equals(IncidentNet o) =>
            Id == o.Id && Kind == o.Kind && Seed == o.Seed && Open == o.Open && X == o.X && Z == o.Z && At == o.At && Hurt == o.Hurt && Secured == o.Secured && Worked == o.Worked;

        public override bool Equals(object obj) => obj is IncidentNet other && Equals(other);
        public override int GetHashCode() => Id;
    }

    public class NetworkWorldBridge : NetworkBehaviour
    {
        public NetworkVariable<int> Revision = new NetworkVariable<int>(0);
        public NetworkVariable<int> LastReject = new NetworkVariable<int>(0);
        public NetworkList<SeatNet> Seats = new NetworkList<SeatNet>();
        public NetworkList<TurfNet> Turf = new NetworkList<TurfNet>();
        public NetworkList<JobNet> Jobs = new NetworkList<JobNet>();
        public NetworkList<IncidentNet> Incidents = new NetworkList<IncidentNet>();
        readonly StreetEmpire.Sim.Jobs.IncidentBoard roomIncidents = new StreetEmpire.Sim.Jobs.IncidentBoard();
        float incidentCheck;

        public MultiplayerSession Session { get; private set; }

        public void Bind(MultiplayerSession session) => Session = session;

        /// <summary>Load tests put a whole room of players in one process: only the server's bridge may touch the city's statics.</summary>
        public static bool FakePlayers;
        /// <summary>This bridge feeds the city. Set at spawn: by the time it is taken down it no longer knows it was the server.</summary>
        bool hooked;

        public override void OnNetworkSpawn()
        {
            if (FakePlayers && !IsServer) return;
            hooked = true;
            PlayerSync.Clear();
            IncidentFeed.Clock = () => NetworkManager != null ? NetworkManager.ServerTime.TimeAsFloat : UnityEngine.Time.time;
            IncidentFeed.Send = (kind, x, z, hurt, seed) => ReportIncidentRpc(kind, x, z, hurt, seed);
            IncidentFeed.SendClose = (kind, x, z, role) => CloseIncidentRpc(kind, x, z, role);
            IncidentFeed.SendSecure = (kind, x, z) => SecureIncidentRpc(kind, x, z);
            IncidentFeed.SendWork = (kind, x, z) => WorkIncidentRpc(kind, x, z);
            Incidents.OnListChanged += OnIncidents;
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
            Unhook();
            base.OnNetworkDespawn();
        }

        public override void OnDestroy() { Unhook(); base.OnDestroy(); }

        /// <summary>The city goes back to playing alone, however the room ended.</summary>
        void Unhook()
        {
            if (!hooked) return;
            hooked = false;
            PlayerSync.Clear();
            Incidents.OnListChanged -= OnIncidents;
            IncidentFeed.Clock = null;
            IncidentFeed.Send = null;
            IncidentFeed.SendClose = null;
            IncidentFeed.SendSecure = null;
            IncidentFeed.SendWork = null;
            if (ShiftSync.PublishCity == ServerPostCity) ShiftSync.PublishCity = null;
            ShiftSync.RemoteCity = false;
            ShiftSync.RemoteCount = 0;
            ShiftSync.HasLocal = false;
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
            field.Remove(clientId);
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
            if (!IsSpawned || !hooked) return;
            SendPoses();
            CopyJobs();
            CopyRoles();
            // old incidents drop off the room's list
            if (IsServer && roomIncidents.All.Count > 0 && UnityEngine.Time.unscaledTime >= incidentCheck)
            {
                incidentCheck = UnityEngine.Time.unscaledTime + 5f;
                int before = roomIncidents.All.Count;
                roomIncidents.Expire(RoomNow());
                if (roomIncidents.All.Count != before) PublishIncidents();
            }
        }

        // ---- where everyone is (PlayerField decides who hears about whom) ----
        /// <summary>Times a second we say where we are, and the server answers with who is near. The rest of the room comes once a second.</summary>
        public const float PoseRate = 10f, FarRate = 1f;
        readonly PlayerField field = new PlayerField();
        readonly System.Collections.Generic.List<PoseNet> nearList = new System.Collections.Generic.List<PoseNet>(), farList = new System.Collections.Generic.List<PoseNet>();
        float poseAt, nearAt, farAt;
        /// <summary>For the load test: poses this client was sent, the bytes they took, and how long the server's last round took.</summary>
        public int PosesHeard { get; private set; }
        public int PoseBytes { get; private set; }
        public double LastRoundMs { get; private set; }

        void SendPoses()
        {
            float now = UnityEngine.Time.unscaledTime;
            if (IsClient && now >= poseAt && PlayerSync.TryLocal(out var mine))
            {
                poseAt = now + 1f / PoseRate; mine.Id = NetworkManager.LocalClientId; MoveRpc(PoseNet.From(mine));
            }
            if (!IsServer || now < nearAt) return;
            nearAt = now + 1f / PoseRate; bool far = now >= farAt; if (far) farAt = now + 1f / FarRate;
            var watch = System.Diagnostics.Stopwatch.StartNew(); field.Expire(now);
            var ids = NetworkManager.ConnectedClientsIds;
            for (int i = 0; i < ids.Count; i++)
            {
                field.For(ids[i], nearList, far ? farList : null);
                if (nearList.Count > 0) PosesRpc(nearList.ToArray(), RpcTarget.Single(ids[i], RpcTargetUse.Temp));
                if (far && farList.Count > 0) PosesRpc(farList.ToArray(), RpcTarget.Single(ids[i], RpcTargetUse.Temp));
            }
            LastRoundMs = watch.Elapsed.TotalMilliseconds;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        public void MoveRpc(PoseNet pose, RpcParams rpcParams = default)
        {
            pose.Id = (uint)rpcParams.Receive.SenderClientId;   // he can only speak for himself
            field.Set(pose, UnityEngine.Time.unscaledTime);
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        void PosesRpc(PoseNet[] poses, RpcParams rpcParams = default)
        {
            PosesHeard += poses.Length; PoseBytes += poses.Length * PoseNet.Bytes;
            if (!hooked) return;
            float now = UnityEngine.Time.unscaledTime;
            for (int i = 0; i < poses.Length; i++) PlayerSync.Receive(poses[i].ToPose(), now);
        }

        float RoomNow() => NetworkManager.ServerTime.TimeAsFloat;

        [Rpc(SendTo.Server)]
        public void ReportIncidentRpc(int kind, float x, float z, bool hurt, int seed)
        {
            if (kind <= StreetEmpire.Sim.Jobs.IncidentKind.None || kind > StreetEmpire.Sim.Jobs.IncidentKind.Crash) return;
            roomIncidents.Report(kind, x, z, RoomNow(), hurt, seed);
            PublishIncidents();
        }

        [Rpc(SendTo.Server)]
        public void CloseIncidentRpc(int kind, float x, float z, int role)
        {
            var inc = roomIncidents.Find(kind, x, z);
            if (inc == null) return;
            roomIncidents.Close(inc, role);
            PublishIncidents();
        }

        [Rpc(SendTo.Server)]
        public void SecureIncidentRpc(int kind, float x, float z)
        {
            var inc = roomIncidents.Find(kind, x, z);
            if (inc == null || inc.Secured) return;
            inc.Secured = true;
            PublishIncidents();
        }

        [Rpc(SendTo.Server)]
        public void WorkIncidentRpc(int kind, float x, float z)
        {
            var inc = roomIncidents.Find(kind, x, z);
            if (inc == null || inc.Worked) return;
            inc.Worked = true;
            PublishIncidents();
        }

        void PublishIncidents()
        {
            var all = roomIncidents.All; incidentsNow.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                var inc = all[i];
                incidentsNow.Add(new IncidentNet { Id = inc.Id, Kind = inc.Kind, Seed = inc.Seed, Open = inc.Open, X = inc.X, Z = inc.Z, At = inc.At, Hurt = (byte)(inc.Hurt ? 1 : 0), Secured = (byte)(inc.Secured ? 1 : 0), Worked = (byte)(inc.Worked ? 1 : 0) });
            }
            Match(Incidents, incidentsNow);
        }

        /// <summary>Every phone takes the room's list as its own board.</summary>
        void OnIncidents(NetworkListEvent<IncidentNet> change)
        {
            var copy = new System.Collections.Generic.List<StreetEmpire.Sim.Jobs.Incident>(Incidents.Count);
            for (int i = 0; i < Incidents.Count; i++)
            {
                var n = Incidents[i];
                copy.Add(new StreetEmpire.Sim.Jobs.Incident { Id = n.Id, Kind = n.Kind, Seed = n.Seed, Open = n.Open, X = n.X, Z = n.Z, At = n.At, Hurt = n.Hurt != 0, Secured = n.Secured != 0, Worked = n.Worked != 0 });
            }
            IncidentFeed.Board.Replace(copy);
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
                    ShiftSync.Remotes[remoteN++] = new RemoteSeat { Id = seat.Id, Code = seat.Body, Crew = (int)seat.Crew };
                }
            }
            else
            {
                for (int i = 0; i < Seats.Count && remoteN < ShiftSync.Remotes.Length; i++)
                    ShiftSync.Remotes[remoteN++] = new RemoteSeat { Id = Seats[i].ClientId, Code = Seats[i].Body, Crew = Seats[i].Crew };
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
            seatsNow.Clear(); turfNow.Clear(); jobsNow.Clear();
            var ids = Session.World.PlayerIds();
            for (int i = 0; i < ids.Length; i++)
            {
                if (!Session.World.TryGet(ids[i], out var seat)) continue;
                var progress = seat.Profile != null ? seat.Profile.Find(seat.Role) : null;
                seatsNow.Add(new SeatNet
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
                turfNow.Add(new TurfNet { BlockId = b, Crew = (int)owner });
            }
            var posted = Session.World.Jobs;
            for (int i = 0; i < posted.Count; i++)
            {
                var ping = posted[i];
                jobsNow.Add(new JobNet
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
            Match(Seats, seatsNow); Match(Turf, turfNow); Match(Jobs, jobsNow);
        }

        readonly System.Collections.Generic.List<SeatNet> seatsNow = new System.Collections.Generic.List<SeatNet>();
        readonly System.Collections.Generic.List<TurfNet> turfNow = new System.Collections.Generic.List<TurfNet>();
        readonly System.Collections.Generic.List<JobNet> jobsNow = new System.Collections.Generic.List<JobNet>();
        readonly System.Collections.Generic.List<IncidentNet> incidentsNow = new System.Collections.Generic.List<IncidentNet>();

        /// <summary>Brings a shared list to what it should be by changing only the rows that differ. Every change used to empty all
        /// the lists and fill them again, so one player earning a dollar sent every phone the whole room.</summary>
        static void Match<T>(NetworkList<T> list, System.Collections.Generic.List<T> want) where T : unmanaged, IEquatable<T>
        {
            while (list.Count > want.Count) list.RemoveAt(list.Count - 1);
            for (int i = 0; i < want.Count; i++)
            {
                if (i >= list.Count) list.Add(want[i]);
                else if (!list[i].Equals(want[i])) list[i] = want[i];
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
