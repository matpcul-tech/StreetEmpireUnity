// Authoritative room state for turf, cash, heat, and hits, plus the shift each player is on.
// This is not the offline sim. Single-player Turf and Simulation are not read or written here.
using System;
using System.Collections.Generic;

namespace StreetEmpire.Multiplayer
{
    public enum RejectReason { None, Unauthorized, OutOfBounds, Negative, DeadPlayer }

    public enum WorldAction { ClaimTurf, AddCash, SpendCash, SetHeat, Hit }

    public readonly struct WorldRequest
    {
        public ulong CallerId { get; }
        public ulong SubjectId { get; }
        public WorldAction Action { get; }
        public int BlockId { get; }
        public int Amount { get; }
        public ulong TargetId { get; }

        public WorldRequest(ulong caller, ulong subject, WorldAction action, int blockId, int amount, ulong target)
        {
            CallerId = caller;
            SubjectId = subject;
            Action = action;
            BlockId = blockId;
            Amount = amount;
            TargetId = target;
        }

        public static WorldRequest AddCash(ulong id, int amount) => new WorldRequest(id, id, WorldAction.AddCash, 0, amount, 0);
        public static WorldRequest SpendCash(ulong id, int amount) => new WorldRequest(id, id, WorldAction.SpendCash, 0, amount, 0);
        public static WorldRequest SetHeat(ulong id, int stars) => new WorldRequest(id, id, WorldAction.SetHeat, 0, stars, 0);
        public static WorldRequest Claim(ulong id, int block) => new WorldRequest(id, id, WorldAction.ClaimTurf, block, 0, 0);
        public static WorldRequest Hit(ulong id, ulong target, int damage) => new WorldRequest(id, id, WorldAction.Hit, 0, damage, target);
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
            public PlayerProfile Profile;
        }

        readonly Dictionary<ulong, Seat> seats = new Dictionary<ulong, Seat>();
        readonly CrewId[] owners;

        public int BlockCount => owners.Length;
        public int PlayerCount => seats.Count;

        public ServerWorldState(int blockCount = DefaultBlocks)
        {
            if (blockCount < 1) blockCount = DefaultBlocks;
            owners = new CrewId[blockCount];
        }

        public bool AddPlayer(ulong id, CityRole role, CrewId crew, PlayerProfile profile, int cash, int hp = StartingHp)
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
            Profile = seat.Profile,
        };
    }
}
