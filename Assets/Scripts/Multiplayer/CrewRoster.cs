// Room seats (8 to 16, every role) and crew balance (only players whose shift is Crew).
using System.Collections.Generic;

namespace StreetEmpire.Multiplayer
{
    public enum JoinResult { Joined, AlreadyJoined, Full, UnknownCrew, NotPlayable, Locked }

    public sealed class CrewRoster
    {
        readonly HashSet<ulong> seats = new HashSet<ulong>();
        readonly Dictionary<ulong, CrewId> crewOf = new Dictionary<ulong, CrewId>();

        public int Capacity { get; }
        public int Count => seats.Count;

        public CrewRoster(int capacity)
        {
            Capacity = RoomConfig.ClampMaxPlayers(capacity);
        }

        public bool Contains(ulong clientId) => seats.Contains(clientId);

        public CrewId CrewOf(ulong clientId) => crewOf.TryGetValue(clientId, out var crew) ? crew : CrewId.None;

        public int CountOf(CrewId crew)
        {
            int n = 0;
            foreach (var pair in crewOf)
                if (pair.Value == crew) n++;
            return n;
        }

        public JoinResult TryTakeSeat(ulong clientId)
        {
            if (seats.Contains(clientId)) return JoinResult.AlreadyJoined;
            if (seats.Count >= Capacity) return JoinResult.Full;
            seats.Add(clientId);
            return JoinResult.Joined;
        }

        /// <summary>None picks the smaller crew. Ties keep the order Red, Blue, Orange, Gold.</summary>
        public bool Assign(ulong clientId, CrewId preferred, out CrewId assigned)
        {
            assigned = CrewId.None;
            if (!seats.Contains(clientId)) return false;
            if (preferred == CrewId.None) assigned = Auto();
            else if (!CrewIds.IsPlayable(preferred)) return false;
            else assigned = preferred;
            crewOf[clientId] = assigned;
            return true;
        }

        public void ClearCrew(ulong clientId) => crewOf.Remove(clientId);

        public bool Leave(ulong clientId)
        {
            crewOf.Remove(clientId);
            return seats.Remove(clientId);
        }

        CrewId Auto()
        {
            int best = int.MaxValue;
            var choice = CrewIds.Playable[0];
            for (int i = 0; i < CrewIds.Playable.Length; i++)
            {
                int n = CountOf(CrewIds.Playable[i]);
                if (n < best) { best = n; choice = CrewIds.Playable[i]; }
            }
            return choice;
        }
    }
}
