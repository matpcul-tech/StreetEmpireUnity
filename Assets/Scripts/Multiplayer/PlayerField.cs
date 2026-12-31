// Where every player in the room is, and who should hear about whom. No Unity networking in here, so a full room can be tested
// without one. In a room of 50 where everyone hears about everyone, a pose costs 50 x 49 sends; here each player gets the
// nearest few often and the rest of the room once a second for his map.
using System;
using System.Collections.Generic;
using StreetEmpire.Game;
using Unity.Netcode;
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    /// <summary>One player's place on the wire, 16 bytes: 5 cm steps, out to 1.6 km from the middle of town.</summary>
    public struct PoseNet : INetworkSerializeByMemcpy
    {
        public const int Bytes = 16;
        const float Step = 0.05f;
        public uint Id;
        public short X, Y, Z, Spare;
        public ushort Yaw;
        public byte Car, Flags;

        public static PoseNet From(PlayerPose p) => new PoseNet
        {
            Id = (uint)p.Id, X = Pack(p.At.x), Y = Pack(p.At.y), Z = Pack(p.At.z),
            Yaw = (ushort)(Mathf.RoundToInt(Mathf.Repeat(p.Yaw, 360f) / 360f * 65536f) & 0xffff), Car = (byte)Mathf.Clamp(p.Car, 0, 255), Flags = (byte)(p.Down ? 1 : 0),
        };

        public PlayerPose ToPose() => new PlayerPose { Id = Id, At = At, Yaw = Yaw / 65536f * 360f, Car = Car, Down = (Flags & 1) != 0 };
        public Vector3 At => new Vector3(X * Step, Y * Step, Z * Step);
        static short Pack(float m) => (short)Mathf.Clamp(Mathf.RoundToInt(m / Step), short.MinValue, short.MaxValue);
    }

    public sealed class PlayerField
    {
        /// <summary>At most this many others are sent often, the closest ones, and none past NearRadius metres.</summary>
        public const int MaxNear = 24;
        public const float NearRadius = 140f, Stale = 5f;

        readonly Dictionary<ulong, PoseNet> poses = new Dictionary<ulong, PoseNet>();
        readonly Dictionary<ulong, float> heard = new Dictionary<ulong, float>();
        readonly List<ulong> gone = new List<ulong>();
        readonly List<(float d, PoseNet p)> order = new List<(float, PoseNet)>();
        static readonly Comparison<(float d, PoseNet p)> Closest = (a, b) => a.d != b.d ? a.d.CompareTo(b.d) : a.p.Id.CompareTo(b.p.Id);

        public int Count => poses.Count;

        public void Set(PoseNet pose, float now) { poses[pose.Id] = pose; heard[pose.Id] = now; }
        public void Remove(ulong id) { poses.Remove(id); heard.Remove(id); }
        public bool TryGet(ulong id, out PoseNet pose) => poses.TryGetValue(id, out pose);

        public void Expire(float now)
        {
            gone.Clear();
            foreach (var pair in heard) if (now - pair.Value > Stale) gone.Add(pair.Key);
            for (int i = 0; i < gone.Count; i++) Remove(gone[i]);
        }

        /// <summary>Who this player hears about: near ones now, and everyone else in far when it is asked for. Never himself.
        /// One who has not said where he is yet has everyone far.</summary>
        public void For(ulong viewer, List<PoseNet> near, List<PoseNet> far)
        {
            near.Clear(); far?.Clear(); order.Clear();
            bool placed = poses.TryGetValue(viewer, out var me); var at = me.At;
            foreach (var pair in poses) if (pair.Key != viewer) order.Add((placed ? (pair.Value.At - at).sqrMagnitude : float.MaxValue, pair.Value));
            order.Sort(Closest);
            for (int i = 0; i < order.Count; i++)
            {
                if (near.Count < MaxNear && order[i].d <= NearRadius * NearRadius) near.Add(order[i].p);
                else if (far != null) far.Add(order[i].p);
                else break;
            }
        }
    }
}
