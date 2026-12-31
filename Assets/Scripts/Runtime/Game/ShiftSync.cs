// What the city shift shows, and the hook the multiplayer assembly fills in.
using System;

namespace StreetEmpire.Game
{
    public struct RemoteSeat
    {
        public ulong Id;
        public int Code;
        /// <summary>CrewId's number: 0 none, 1 red, 2 blue, 3 orange, 4 gold.</summary>
        public int Crew;
    }

    public struct ShiftPing
    {
        public ulong Actor;
        public ulong Subject;
        public int Verb;
        public int Token;
        public int Cash;
        public int Meter;
        public int Flags;
        public float X;
        public float Z;
        public int Step;
    }

    public static class ShiftSync
    {
        public const ulong NpcActor = ulong.MaxValue;

        public static ShiftPing[] Seen = new ShiftPing[24];
        public static int Count;
        public static int PendingCash;
        public static int CuffToken;
        public static bool HasLocal;
        public static ulong LocalId;
        public static RemoteSeat[] Remotes = new RemoteSeat[64];
        public static int RemoteCount;
        public static ulong WantedCrew;
        public static bool RemoteCity;
        public static int[] PlayersOnRole = new int[8];

        public static Func<int, int, int, int, ulong, int> Submit;
        public static Func<string> DailyText;
        public static Action<ShiftPing[], int> PublishCity;
    }

    public static class ShiftBoard
    {
        public static bool HasJob;
        public static UnityEngine.Vector3 Point;
        public static string Label = "";
        public static string Prompt = "";
    }
}
