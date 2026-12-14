// Authoritative room state for turf, cash, heat, and hits, plus the shift each player is on.
// This is not the offline sim. Single-player Turf and Simulation are not read or written here.
using System;
using System.Collections.Generic;
using StreetEmpire.Sim.Jobs;

namespace StreetEmpire.Multiplayer
{
    public enum RejectReason { None, Unauthorized, OutOfBounds, Negative, DeadPlayer }

    public enum WorldAction { ClaimTurf, AddCash, SpendCash, SetHeat, Hit, Job }

    public readonly struct WorldRequest
    {
        public ulong CallerId { get; }
        public ulong SubjectId { get; }
        public WorldAction Action { get; }
        public int BlockId { get; }
        public int Amount { get; }
        public ulong TargetId { get; }
        public int Extra { get; }
        public int Flags { get; }

        public WorldRequest(ulong caller, ulong subject, WorldAction action, int blockId, int amount, ulong target, int extra = 0, int flags = 0)
        {
            CallerId = caller;
            SubjectId = subject;
            Action = action;
            BlockId = blockId;
            Amount = amount;
            TargetId = target;
            Extra = extra;
            Flags = flags;
        }

        public static WorldRequest AddCash(ulong id, int amount) => new WorldRequest(id, id, WorldAction.AddCash, 0, amount, 0);
        public static WorldRequest SpendCash(ulong id, int amount) => new WorldRequest(id, id, WorldAction.SpendCash, 0, amount, 0);
        public static WorldRequest SetHeat(ulong id, int stars) => new WorldRequest(id, id, WorldAction.SetHeat, 0, stars, 0);
        public static WorldRequest Claim(ulong id, int block) => new WorldRequest(id, id, WorldAction.ClaimTurf, block, 0, 0);
        public static WorldRequest Hit(ulong id, ulong target, int damage) => new WorldRequest(id, id, WorldAction.Hit, 0, damage, target);

        /// <summary>Amount is the verb, BlockId is the meter, Extra is the token, Flags packs crashes and bonuses.</summary>
        public static WorldRequest Job(ulong id, int verb, int token, int meter, int flags, ulong target = 0) =>
            new WorldRequest(id, id, WorldAction.Job, meter, verb, target, token, flags);
    }

    public struct JobPing
    {
        public ulong Actor;
        public ulong Subject;
        public int Verb;
        public int Token;
        public int Cash;
        public int Xp;
        public int Meter;
        public int Flags;
        public int X;
        public int Z;
        public int Step;
    }

    public struct PlayerSeat
    {
        public ulong Id;
        public CityRole Role;
        public CrewId Crew;
        public int Cash;
        public int Heat;
        public int Hp;
        public bool Alive;
        public int Body;
        public PlayerProfile Profile;
    }

    public sealed class ServerWorldState
    {
        public const int DefaultBlocks = 9;
        public const int StartingCash = 150;
        public const int StartingHp = 100;
        public const int MaxHit = 100;
        public const int MaxHeat = 5;

        sealed class Seat
        {
            public ulong Id;
            public CityRole Role;
            public CrewId Crew;
            public int Cash;
            public int Heat;
            public int Hp;
            public bool Alive;
            public int Body;
            public PlayerProfile Profile;
            public int LastJobToken;
        }

        readonly Dictionary<ulong, Seat> seats = new Dictionary<ulong, Seat>();
        readonly CrewId[] owners;
        readonly List<JobPing> jobs = new List<JobPing>();

        public IReadOnlyList<JobPing> Jobs => jobs;

        public int BlockCount => owners.Length;
        public int PlayerCount => seats.Count;

        public ServerWorldState(int blockCount = DefaultBlocks)
        {
            if (blockCount < 1) blockCount = DefaultBlocks;
            owners = new CrewId[blockCount];
        }

        public bool AddPlayer(ulong id, CityRole role, CrewId crew, PlayerProfile profile, int cash, int hp = StartingHp, int body = 0)
        {
            if (seats.ContainsKey(id) || profile == null) return false;
            if (cash < 0) cash = 0;
            if (hp < 1) hp = 1;
            var seat = new Seat
            {
                Id = id,
                Role = role,
                Crew = crew,
                Cash = cash,
                Heat = 0,
                Hp = hp,
                Alive = true,
                Body = body < 0 ? 0 : body,
                Profile = profile,
            };
            seats.Add(id, seat);
            MirrorCash(seat);
            return true;
        }

        public bool RemovePlayer(ulong id) => seats.Remove(id);

        public bool Contains(ulong id) => seats.ContainsKey(id);

        public bool TryGet(ulong id, out PlayerSeat view)
        {
            if (!seats.TryGetValue(id, out var seat))
            {
                view = default;
                return false;
            }
            view = ToView(seat);
            return true;
        }

        public CrewId TurfOwner(int blockId)
        {
            if (blockId < 0 || blockId >= owners.Length) return CrewId.None;
            return owners[blockId];
        }

        public ulong[] PlayerIds()
        {
            var ids = new ulong[seats.Count];
            int i = 0;
            foreach (var id in seats.Keys) ids[i++] = id;
            return ids;
        }

        /// <summary>Banks the live purse on the old shift and loads the new shift's purse.</summary>
        public bool CommitShift(ulong id, CityRole role, CrewId crew)
        {
            if (!seats.TryGetValue(id, out var seat)) return false;
            var previous = seat.Profile.Find(seat.Role);
            previous.Cash = seat.Cash;
            previous.Rank = RoleRules.RankFor(previous.Xp);
            seat.Role = role;
            seat.Crew = crew;
            var next = seat.Profile.Find(role);
            if (next.Cash < 0) next.Cash = 0;
            seat.Cash = next.Cash;
            next.Rank = RoleRules.RankFor(next.Xp);
            return true;
        }

        public RejectReason TryGrantXp(ulong caller, ulong subject, CityRole role, int amount)
        {
            if (!seats.TryGetValue(caller, out var seat)) return RejectReason.Unauthorized;
            if (caller != subject) return RejectReason.Unauthorized;
            if (!seat.Alive) return RejectReason.DeadPlayer;
            if (amount < 0) return RejectReason.Negative;
            if (!RoleRules.IsPlayable(role)) return RejectReason.OutOfBounds;
            var slot = seat.Profile.Find(role);
            if (amount > int.MaxValue - slot.Xp) return RejectReason.OutOfBounds;
            slot.Xp += amount;
            slot.Rank = RoleRules.RankFor(slot.Xp);
            return RejectReason.None;
        }

        public RejectReason TryApply(WorldRequest request)
        {
            if (!seats.TryGetValue(request.CallerId, out var caller)) return RejectReason.Unauthorized;
            if (request.CallerId != request.SubjectId) return RejectReason.Unauthorized;
            if (!caller.Alive) return RejectReason.DeadPlayer;

            switch (request.Action)
            {
                case WorldAction.ClaimTurf:
                    if (caller.Role != CityRole.Crew || caller.Crew == CrewId.None) return RejectReason.Unauthorized;
                    if (request.BlockId < 0 || request.BlockId >= owners.Length) return RejectReason.OutOfBounds;
                    owners[request.BlockId] = caller.Crew;
                    return RejectReason.None;
                case WorldAction.AddCash:
                    if (request.Amount < 0) return RejectReason.Negative;
                    if (request.Amount > int.MaxValue - caller.Cash) return RejectReason.OutOfBounds;
                    caller.Cash += request.Amount;
                    MirrorCash(caller);
                    return RejectReason.None;
                case WorldAction.SpendCash:
                    if (request.Amount < 0) return RejectReason.Negative;
                    if (request.Amount > caller.Cash) return RejectReason.OutOfBounds;
                    caller.Cash -= request.Amount;
                    MirrorCash(caller);
                    return RejectReason.None;
                case WorldAction.SetHeat:
                    if (request.Amount < 0) return RejectReason.Negative;
                    if (request.Amount > MaxHeat) return RejectReason.OutOfBounds;
                    caller.Heat = request.Amount;
                    return RejectReason.None;
                case WorldAction.Job:
                    return ApplyJob(caller, request);
                case WorldAction.Hit:
                    if (request.Amount < 0) return RejectReason.Negative;
                    if (request.Amount > MaxHit) return RejectReason.OutOfBounds;
                    if (request.TargetId == request.CallerId) return RejectReason.OutOfBounds;
                    if (!seats.TryGetValue(request.TargetId, out var target)) return RejectReason.OutOfBounds;
                    if (!target.Alive) return RejectReason.DeadPlayer;
                    int next = target.Hp - request.Amount;
                    if (next <= 0) { target.Hp = 0; target.Alive = false; }
                    else target.Hp = next;
                    return RejectReason.None;
                default:
                    return RejectReason.OutOfBounds;
            }
        }

        RejectReason ApplyJob(Seat caller, WorldRequest request)
        {
            int verb = request.Amount;
            int token = request.Extra;
            if (token <= 0 || token == caller.LastJobToken) return RejectReason.OutOfBounds;
            if (!JobPay.RoleAllows((int)caller.Role, verb)) return RejectReason.Unauthorized;
            if (verb == JobVerb.Arrest && request.TargetId != 0)
            {
                if (request.TargetId == caller.Id) return RejectReason.OutOfBounds;
                if (!seats.TryGetValue(request.TargetId, out var target)) return RejectReason.OutOfBounds;
                if (!target.Alive) return RejectReason.DeadPlayer;
                if (target.Role != CityRole.Crew) return RejectReason.Unauthorized;
                target.Heat = 0;
                target.Hp = StartingHp;
                target.Alive = true;
            }
            var pay = JobPay.FromRequest(verb, request.BlockId, request.Flags);
            if (pay.Cash < 0 || pay.Xp < 0) return RejectReason.Negative;
            var day = DateTime.UtcNow;
            int before = caller.Cash;
            JobWallet.Grant(caller.Profile, caller.Role, pay, day.Year, day.Month, day.Day);
            caller.Cash = caller.Profile.Find(caller.Role).Cash;
            if (caller.Cash < before) return RejectReason.OutOfBounds;
            caller.LastJobToken = token;
            NoteJob(new JobPing
            {
                Actor = caller.Id,
                Subject = request.TargetId,
                Verb = verb,
                Token = token,
                Cash = caller.Cash - before,
                Xp = pay.Xp,
                Meter = request.BlockId,
                Flags = request.Flags,
                Step = request.BlockId,
            });
            return RejectReason.None;
        }

        public void NoteJob(JobPing ping)
        {
            jobs.Add(ping);
            while (jobs.Count > 24) jobs.RemoveAt(0);
        }

        /// <summary>Drops earlier posts from one actor, then adds the new ones. Player payouts from other actors stay.</summary>
        public void ReplaceActor(ulong actor, JobPing[] incoming, int count)
        {
            for (int i = jobs.Count - 1; i >= 0; i--)
                if (jobs[i].Actor == actor) jobs.RemoveAt(i);
            if (incoming == null || count <= 0) return;
            if (count > incoming.Length) count = incoming.Length;
            for (int i = 0; i < count; i++) NoteJob(incoming[i]);
        }

        static void MirrorCash(Seat seat)
        {
            var slot = seat.Profile.Find(seat.Role);
            slot.Cash = seat.Cash;
        }

        static PlayerSeat ToView(Seat seat) => new PlayerSeat
        {
            Id = seat.Id,
            Role = seat.Role,
            Crew = seat.Crew,
            Cash = seat.Cash,
            Heat = seat.Heat,
            Hp = seat.Hp,
            Alive = seat.Alive,
            Body = seat.Body,
            Profile = seat.Profile,
        };
    }
}
