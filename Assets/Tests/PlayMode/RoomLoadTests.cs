// A room of real connections in one process: a server and fifty clients on this machine's network, everyone walking about.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StreetEmpire.City;
using StreetEmpire.Game;
using StreetEmpire.Multiplayer;
using StreetEmpire.Vehicles;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    [PrebuildSetup(typeof(SceneSetup))]
    public class RoomLoadTests
    {
        readonly List<NetworkManager> clients = new List<NetworkManager>(); readonly List<GameObject> prefabs = new List<GameObject>();

        [UnityTearDown]
        public IEnumerator After()
        {
            for (int i = 0; i < clients.Count; i++) { if (clients[i] != null) clients[i].Shutdown(); if (i % 5 == 4) yield return null; }
            yield return null; yield return null;
            foreach (var c in clients) if (c != null) Object.Destroy(c.gameObject);
            foreach (var p in prefabs) if (p != null) Object.Destroy(p);
            clients.Clear(); prefabs.Clear(); RoomServer.Stop(); yield return null; yield return null;
            Assert.IsNull(IncidentFeed.Send, "a closed room lets go of the city, or the next knockout is reported to nobody");
            NetworkWorldBridge.FakePlayers = false; PlayerSync.Clear(); ShiftSync.HasLocal = false; ShiftSync.RemoteCount = 0; MuggerOpening.AutoStart = true;
        }

        static NetworkWorldBridge BridgeOf(NetworkManager nm) => nm.SpawnManager == null ? null : nm.SpawnManager.SpawnedObjectsList.Select(o => o.GetComponent<NetworkWorldBridge>()).FirstOrDefault(b => b != null);

        [UnityTest, Timeout(240000)]
        public IEnumerator ThirtyTwoPlayersShareARoom() { yield return Room(32, 17790); }

        [UnityTest, Timeout(240000)]
        public IEnumerator FiftyPlayersShareARoom() { yield return Room(50, 17791); }

        IEnumerator Room(int players, int port)
        {
            NetworkWorldBridge.FakePlayers = true; var config = new RoomConfig("load", "Load", players, (ushort)port, 30, 0.05f, false);
            var server = RoomServer.Start(config, host: false); float t0 = Time.realtimeSinceStartup;
            while (!NetworkManager.Singleton.IsListening && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            for (int i = 0; i < players; i++) { clients.Add(RoomServer.MakeClient(config, "127.0.0.1", out var prefab)); prefabs.Add(prefab); clients[i].StartClient(); if (i % 5 == 4) yield return null; }
            t0 = Time.realtimeSinceStartup; while (clients.Any(c => !c.IsConnectedClient || BridgeOf(c) == null) && Time.realtimeSinceStartup - t0 < 40f) yield return null;
            Assert.AreEqual(players, clients.Count(c => c.IsConnectedClient && BridgeOf(c) != null), "everyone gets in"); float inAfter = Time.realtimeSinceStartup - t0;
            var bridges = clients.Select(BridgeOf).ToArray(); for (int i = 0; i < players; i++) bridges[i].JoinRpc((int)CityRole.Crew, "", 0);
            t0 = Time.realtimeSinceStartup; while (bridges.Any(b => b.Seats.Count < players) && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            Assert.IsTrue(bridges.All(b => b.Seats.Count == players), "every phone has every seat: " + bridges.Min(b => b.Seats.Count) + " of " + players);

            // half of them fight over one corner, half are spread over the town
            float started = Time.realtimeSinceStartup, next = 0f; double worst = 0, sum = 0; int rounds = 0; var before = bridges.Select(b => (b.PosesHeard, b.PoseBytes)).ToArray(); const float Run = 6f; int frames = 0;
            while (Time.realtimeSinceStartup - started < Run)
            {
                float now = Time.realtimeSinceStartup - started;
                if (now >= next)
                {
                    next = now + 0.1f;
                    for (int i = 0; i < players; i++) { bool corner = i % 2 == 0; float a = now * 0.6f + i; var home = corner ? Vector3.zero : new Vector3((i % 7 - 3) * 90f, 0f, (i / 7 - 3) * 90f); bridges[i].MoveRpc(PoseNet.From(new PlayerPose { Id = 0, At = home + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (corner ? 14f : 25f), Yaw = a * 57f })); }
                }
                yield return null; frames++; worst = System.Math.Max(worst, server.LastRoundMs); sum += server.LastRoundMs; rounds++;
            }
            float ran = Time.realtimeSinceStartup - started; var rate = bridges.Select((b, i) => (b.PoseBytes - before[i].PoseBytes) / ran / 1024f).ToArray();
            Debug.Log($"[RoomLoad] {players} players: all in after {inAfter:0.0} s, {frames / ran:0} frames a second for the server and all {players} clients together; a phone gets {rate.Average():0.0} KB a second of players, {rate.Max():0.0} at most; the server's round takes {sum / rounds:0.00} ms, {worst:0.0} at worst, ten times a second");
            Assert.AreEqual(players, clients.Count(c => c.IsConnectedClient), "nobody dropped"); Assert.Greater(rate.Min(), 0.05f, "everyone hears about someone"); Assert.Less(rate.Max(), 6f, "and no phone is flooded");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator AnotherPlayerWalksAndDrivesInMyCity()
        {
            MuggerOpening.AutoStart = false; Time.timeScale = 1f; SceneManager.LoadScene("Eastside"); yield return null; yield return null;
            var looks = Object.FindFirstObjectByType<RemoteLooks>(); Assert.IsNotNull(looks); var me = GameSession.Instance.player.transform; ShiftSync.HasLocal = true; ShiftSync.LocalId = 1; PlayerSync.Clear();
            Assert.IsTrue(PlayerSync.TryLocal(out var mine)); Assert.Less((mine.At - me.position).magnitude, 0.01f); Assert.AreEqual(0, mine.Car);
            var from = me.position + new Vector3(4f, 0f, 0f); float t0 = Time.unscaledTime, next = 0f; Vector3 half = Vector3.zero;
            while (Time.unscaledTime - t0 < 2f)
            {
                float t = Time.unscaledTime - t0; if (t >= next) { next = t + 0.1f; PlayerSync.Receive(new PlayerPose { Id = 9, At = from + Vector3.forward * t * 3f }, Time.unscaledTime); PlayerSync.Receive(new PlayerPose { Id = 1, At = from }, Time.unscaledTime); PlayerSync.Receive(new PlayerPose { Id = 12, At = from + Vector3.right * 500f }, Time.unscaledTime); }
                yield return null; if (half == Vector3.zero && t > 1f) half = looks.BodyOf(9).position;
            }
            Assert.AreEqual(1, looks.Drawn, "one body: not me, and not the man across town"); var body = looks.BodyOf(9); Assert.Greater((body.position - half).z, 2f, "he walks"); Assert.Greater(body.GetComponentInChildren<Animator>().GetFloat("Speed"), 1f, "with his legs"); Assert.IsNull(looks.CarOf(9));
            for (int i = 0; i < 6; i++) { PlayerSync.Receive(new PlayerPose { Id = 9, At = from, Car = PlayerSync.CarCode("coupe") }, Time.unscaledTime); yield return new WaitForSeconds(0.1f); }
            var car = looks.CarOf(9); Assert.IsNotNull(car, "he has a car"); StringAssert.StartsWith("car-coupe", car.GetComponentInChildren<MeshFilter>().sharedMesh.name); Assert.IsFalse(looks.BodyOf(9).gameObject.activeSelf, "and is inside it");
            yield return new WaitForSeconds(1.5f); Assert.AreEqual(0, looks.Drawn, "gone when we stop hearing of him");
        }
    }
}
