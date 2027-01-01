// On-demand room size. A room holds 8 to 50 players (default 8). 50 is what RoomLoadTests runs.
// MinPlayers (2) is the smallest group that can play once people have joined.
// It is not a smaller room: a requested size below 8 is raised to 8.
using System;
using System.Globalization;

namespace StreetEmpire.Multiplayer
{
    public sealed class RoomConfig
    {
        public const int MinPlayers = 2;
        public const int MinCapacity = 8;
        public const int DefaultMaxPlayers = 8;
        public const int MaxCapacity = 50;
        public const ushort DefaultPort = 7777;
        public const int DefaultTickRate = 30;
        public const float DefaultSyncSeconds = 0.05f;
        public const int MinTickRate = 10;
        public const int MaxTickRate = 60;
        public const float MinSyncSeconds = 0.02f;
        public const float MaxSyncSeconds = 0.5f;
        public const string DefaultRoomId = "local-room";
        public const string DefaultRoomName = "Street Room";

        public string RoomId { get; }
        public string RoomName { get; }
        public int MaxPlayers { get; }
        public ushort Port { get; }
        public int TickRate { get; }
        public float SyncSeconds { get; }
        public bool WebSockets { get; }

        public RoomConfig(string roomId, string roomName, int maxPlayers, ushort port, int tickRate, float syncSeconds, bool webSockets)
        {
            RoomId = CleanId(roomId);
            RoomName = CleanName(roomName);
            MaxPlayers = ClampMaxPlayers(maxPlayers);
            Port = port == 0 ? DefaultPort : port;
            TickRate = ClampTick(tickRate);
            SyncSeconds = ClampSync(syncSeconds);
            WebSockets = webSockets;
        }

        public RoomConfig WithPort(ushort port) => new RoomConfig(RoomId, RoomName, MaxPlayers, port, TickRate, SyncSeconds, WebSockets);

        public static int ClampMaxPlayers(int requested)
        {
            if (requested < MinCapacity) return MinCapacity;
            if (requested > MaxCapacity) return MaxCapacity;
            return requested;
        }

        public static RoomConfig FromProcess() => FromArgs(Environment.GetCommandLineArgs(), Environment.GetEnvironmentVariable);

        /// <summary>CLI flags win over environment variables. Unparseable values are ignored.
        /// Flags: -port, -max-players, -room-id, -room-name, -tick, -sync, -websocket.
        /// Environment: PORT, MAX_PLAYERS, ROOM_ID, ROOM_NAME.</summary>
        public static RoomConfig FromArgs(string[] args, Func<string, string> env)
        {
            int max = DefaultMaxPlayers;
            int port = DefaultPort;
            int tick = DefaultTickRate;
            float sync = DefaultSyncSeconds;
            string id = null;
            string name = null;
            bool sockets = false;
            if (args == null) args = Array.Empty<string>();

            ApplyMax(Env(env, "MAX_PLAYERS"), ref max);
            ApplyPort(Env(env, "PORT"), ref port);
            ApplyTick(Env(env, "TICK_RATE"), ref tick);
            ApplySync(Env(env, "SYNC_SECONDS"), ref sync);
            var envId = Env(env, "ROOM_ID");
            var envName = Env(env, "ROOM_NAME");
            if (!string.IsNullOrWhiteSpace(envId)) id = envId;
            if (!string.IsNullOrWhiteSpace(envName)) name = envName;

            for (int i = 0; i < args.Length; i++)
            {
                string flag = args[i];
                if (flag == "-websocket") { sockets = true; continue; }
                if (i + 1 >= args.Length) continue;
                string value = args[i + 1];
                if (string.IsNullOrEmpty(value) || value[0] == '-') continue;
                if (flag == "-max-players") { ApplyMax(value, ref max); i++; }
                else if (flag == "-port") { ApplyPort(value, ref port); i++; }
                else if (flag == "-tick") { ApplyTick(value, ref tick); i++; }
                else if (flag == "-sync") { ApplySync(value, ref sync); i++; }
                else if (flag == "-room-id") { id = value; i++; }
                else if (flag == "-room-name") { name = value; i++; }
            }

            if (port < 1 || port > 65535) port = DefaultPort;
            return new RoomConfig(id, name, max, (ushort)port, tick, sync, sockets);
        }

        static string Env(Func<string, string> env, string key)
        {
            if (env == null) return null;
            return env(key);
        }

        static void ApplyMax(string text, ref int max)
        {
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) max = v;
        }

        static void ApplyPort(string text, ref int port)
        {
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) port = v;
        }

        static void ApplyTick(string text, ref int tick)
        {
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) tick = v;
        }

        static void ApplySync(string text, ref float sync)
        {
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) sync = v;
        }

        static int ClampTick(int tick)
        {
            if (tick < MinTickRate) return MinTickRate;
            if (tick > MaxTickRate) return MaxTickRate;
            return tick;
        }

        static float ClampSync(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < MinSyncSeconds) return MinSyncSeconds;
            if (seconds > MaxSyncSeconds) return MaxSyncSeconds;
            return seconds;
        }

        static string CleanId(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return DefaultRoomId;
            raw = raw.Trim();
            if (raw.Length > 32) raw = raw.Substring(0, 32);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_';
                if (!ok) return DefaultRoomId;
            }
            return raw;
        }

        static string CleanName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return DefaultRoomName;
            raw = raw.Trim();
            if (raw.Length > 48) raw = raw.Substring(0, 48);
            var chars = raw.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (char.IsControl(chars[i])) chars[i] = ' ';
            return new string(chars);
        }
    }
}
