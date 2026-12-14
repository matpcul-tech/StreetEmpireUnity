// Offline boot stays on the title with no network. A second test runs an NGO host in this same player.
using System.Collections;
using NUnit.Framework;
using StreetEmpire.Boot;
using StreetEmpire.Game;
using StreetEmpire.Multiplayer;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;

namespace StreetEmpire.Tests
{
    public class MultiplayerPlayTests
    {
        [UnitySetUp]
        public IEnumerator Before()
        {
            ServerLaunch.ForceDedicated = false;
            DedicatedServerHost.PortOverride = 0;
            DedicatedServerHost.LoadCityInEditor = false;
            OnlineLaunch.Starts = 0;
            OnlineArrival.Clear();
            CityPopulation.ReleaseServer();
            RoomServer.Stop();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator After()
        {
            ServerLaunch.ForceDedicated = false;
            DedicatedServerHost.PortOverride = 0;
            DedicatedServerHost.LoadCityInEditor = false;
            OnlineArrival.Clear();
            CityPopulation.ReleaseServer();
            var online = GameObject.Find("OnlineSession");
            if (online != null) UnityEngine.Object.Destroy(online);
            RoomServer.Stop();
            var hosts = UnityEngine.Object.FindObjectsByType<DedicatedServerHost>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < hosts.Length; i++)
                if (hosts[i] != null) UnityEngine.Object.Destroy(hosts[i].gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator OfflineBootShowsTheTitleWithoutNetworkOrUgs()
        {
            Assert.IsFalse(ServerLaunch.HasServerArg(System.Environment.GetCommandLineArgs()), "this player was started with -server");
            Assert.IsTrue(TitleScreen.ShouldShow(), "test runner URL skipped the title: " + Application.absoluteURL);
            var boot = new GameObject("boot");
            boot.AddComponent<BootScreen>();
            yield return null;
            Assert.IsNotNull(boot.GetComponent<TitleScreen>(), "offline launch still opens the title");
            Assert.IsNull(NetworkManager.Singleton, "offline launch does not start a session");
            Assert.AreEqual(0, OnlineLaunch.Starts, "offline launch does not start online play");
            Assert.AreEqual(0, UgsCalls(), "offline launch does not call Unity Gaming Services");
            Assert.IsFalse(OnlineArrival.Active);
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsByType<DedicatedServerHost>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            UnityEngine.Object.Destroy(boot);
        }

        [UnityTest]
        public IEnumerator HostSyncsCashAndRoleAndADedicatedFlagSkipsTheTitle()
        {
            var config = new RoomConfig("play-room", "Play Room", 8, 17778, 30, 0.05f, false);
            var bridge = RoomServer.Start(config, host: true);
            yield return WaitUntilListening();
            var nm = NetworkManager.Singleton;
            Assert.IsTrue(nm.IsServer);
            Assert.IsTrue(nm.IsHost);
            ulong id = NetworkManager.ServerClientId;
            Assert.AreEqual(JoinResult.Joined, bridge.ServerJoin(id, CityRole.Crew, "red"));
            Assert.AreEqual(RejectReason.None, bridge.Submit(WorldRequest.AddCash(id, 20)));
            yield return null;
            Assert.AreEqual(170, bridge.CashOf(id));
            Assert.Greater(bridge.Revision.Value, 0);
            Assert.AreEqual((int)CityRole.Crew, bridge.RoleOf(id));

            Assert.AreEqual(RoleSwitchResult.Switched, bridge.ServerSwitch(id, CityRole.BusDriver, null));
            yield return null;
            Assert.AreEqual((int)CityRole.BusDriver, bridge.RoleOf(id));
            Assert.AreEqual((int)CrewId.None, bridge.CrewOf(id));
            Assert.AreEqual(0, bridge.CashOf(id));

            RoomServer.Stop();
            yield return null;
            Assert.IsFalse(NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening);

            ServerLaunch.ForceDedicated = true;
            DedicatedServerHost.PortOverride = 17777;
            var boot = new GameObject("boot");
            boot.AddComponent<BootScreen>();
            yield return WaitUntilListening();
            Assert.IsNull(boot.GetComponent<TitleScreen>(), "a dedicated server does not draw the title");
            Assert.IsTrue(NetworkManager.Singleton.IsServer);
            Assert.IsFalse(NetworkManager.Singleton.IsClient);
            Assert.IsTrue(CityPopulation.HoldOpen, "a live room keeps the city running");
            Assert.IsTrue(CityPopulation.SameCity(1, 16));
            UnityEngine.Object.Destroy(boot);
        }

        static int UgsCalls()
        {
            var gate = System.Type.GetType("StreetEmpire.Multiplayer.UgsGate, StreetEmpire.Multiplayer.Ugs");
            if (gate == null) return 0;
            var field = gate.GetField("Calls");
            return field != null ? (int)field.GetValue(null) : 0;
        }

        static IEnumerator WaitUntilListening()
        {
            // Count frames. In batch mode the editor clock can stay at 0, and a time limit would wait forever.
            for (int i = 0; i < 180; i++)
            {
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) yield break;
                yield return null;
            }
            Assert.Fail("network session did not start listening");
        }
    }
}
