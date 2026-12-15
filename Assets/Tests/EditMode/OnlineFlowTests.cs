// Online flow with services mocked: no sign-in, no socket, no token.
using System.Collections.Generic;
using NUnit.Framework;
using StreetEmpire.Game;
using StreetEmpire.Multiplayer;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Tests
{
    public class OnlineFlowTests
    {
        [Test]
        public void OffersTheLaunchRoles()
        {
            Assert.AreEqual(6, LaunchRoles.Offered.Length);
            CollectionAssert.AreEqual(
                new[] { CityRole.Crew, CityRole.Investigator, CityRole.BusDriver, CityRole.CabDriver, CityRole.Ems, CityRole.Mechanic },
                LaunchRoles.Offered);
            Assert.IsTrue(LaunchRoles.IsOffered(CityRole.Mechanic));
            Assert.IsTrue(LaunchRoles.IsOffered(CityRole.CabDriver));
            Assert.IsTrue(LaunchRoles.IsOffered(CityRole.Ems));
            Assert.IsFalse(LaunchRoles.IsOffered(CityRole.Medic));
            Assert.IsFalse(LaunchRoles.IsOffered(CityRole.Swat));
            Assert.AreEqual(CityRole.Investigator, LaunchRoles.Resolve(CityRole.Investigator, 2, false));
            Assert.AreEqual(CityRole.Swat, LaunchRoles.Resolve(CityRole.Investigator, 3, false));
            Assert.AreEqual(CityRole.Swat, LaunchRoles.Resolve(CityRole.Investigator, 0, true));
            Assert.AreEqual("SWAT", LaunchRoles.Label(CityRole.Investigator, 3, false));
            Assert.AreEqual("INVESTIGATOR", LaunchRoles.Label(CityRole.Investigator, 0, false));
        }

        [Test]
        public void FailureReturnsToTheTitleWithoutLaterCalls()
        {
            var services = new MemoryServices { FailInit = true };
            var flow = new OnlineFlow(services);
            flow.Start();
            Assert.AreEqual(OnlinePhase.Failed, flow.Phase);
            Assert.IsTrue(flow.BackToTitle);
            Assert.AreEqual(OnlineFlow.OfflineMessage, flow.Notice);
            CollectionAssert.AreEqual(new[] { "init" }, services.Calls);
            Assert.IsFalse(flow.EnteredCity);
        }

        [Test]
        public void HostWithoutADeploymentStillReachesTheRoleList()
        {
            var services = new MemoryServices();
            var flow = new OnlineFlow(services);
            flow.Start();
            Assert.AreEqual(OnlinePhase.Role, flow.Phase);
            Assert.IsTrue(flow.IsHost);
            Assert.IsFalse(flow.Endpoint.Ready);
            Assert.AreEqual(EdgegapAllocation.NotAssigned, flow.ServerNote);
            CollectionAssert.Contains(services.Calls, "deploy");
            Assert.AreEqual(0, services.PublishCount);
            Assert.IsFalse(flow.Choose(CityRole.Medic, CrewId.None, 0, false));
            Assert.AreEqual(OnlinePhase.Role, flow.Phase);
            Assert.IsTrue(flow.Choose(CityRole.Investigator, CrewId.None, 0, false));
            Assert.AreEqual(OnlinePhase.City, flow.Phase);
            Assert.AreEqual(CityRole.Investigator, flow.Role);
            Assert.IsTrue(flow.EnteredCity);
        }

        [Test]
        public void InvestigatorDeploysAsSwatWhenTheRoomAllowsIt()
        {
            var services = new MemoryServices();
            var flow = new OnlineFlow(services);
            flow.Start();
            Assert.IsTrue(flow.Choose(CityRole.Investigator, CrewId.None, 4, true));
            Assert.AreEqual(CityRole.Swat, flow.Role);
            Assert.AreEqual(CrewId.None, flow.Crew);
        }

        [Test]
        public void ProfileSaveAndLoadRoundTripKeepsRankXpAndCash()
        {
            var services = new MemoryServices();
            var flow = new OnlineFlow(services);
            flow.Start();
            flow.Profile.Find(CityRole.Crew).Xp = 250;
            flow.Profile.Find(CityRole.Crew).Cash = 40;
            flow.Profile.Find(CityRole.BusDriver).Xp = 50;
            flow.Profile.Find(CityRole.BusDriver).Cash = 80;
            Assert.IsTrue(flow.Choose(CityRole.Crew, CrewId.Red, 0, false));
            Assert.IsFalse(string.IsNullOrEmpty(services.StoredJson));

            var again = new OnlineFlow(services);
            again.Start();
            Assert.AreEqual("player-1", again.Profile.PlayerKey);
            var crew = again.Profile.Find(CityRole.Crew);
            Assert.AreEqual(250, crew.Xp);
            Assert.AreEqual(3, crew.Rank);
            Assert.AreEqual(40, crew.Cash);
            var bus = again.Profile.Find(CityRole.BusDriver);
            Assert.AreEqual(50, bus.Xp);
            Assert.AreEqual(1, bus.Rank);
            Assert.AreEqual(80, bus.Cash);
            Assert.AreEqual(0, again.Profile.Find(CityRole.Medic).Cash);
        }

        [Test]
        public void NewProfileStartsTheChosenShiftAtTheOfflinePurse()
        {
            var services = new MemoryServices();
            var flow = new OnlineFlow(services);
            flow.Start();
            Assert.IsTrue(flow.Choose(CityRole.BusDriver, CrewId.None, 0, false));
            Assert.AreEqual(ServerWorldState.StartingCash, flow.Profile.Find(CityRole.BusDriver).Cash);
            Assert.AreEqual(0, flow.Profile.Find(CityRole.Crew).Cash);
        }

        [Test]
        public void APublishedDeploymentIsWrittenOntoTheLobby()
        {
            var services = new MemoryServices { DeploymentOk = true, DeployAddress = "203.0.113.10", DeployPort = 7777 };
            var flow = new OnlineFlow(services);
            flow.Start();
            Assert.IsTrue(flow.Endpoint.Ready);
            Assert.AreEqual("203.0.113.10", flow.Endpoint.Address);
            Assert.AreEqual(7777, flow.Endpoint.Port);
            Assert.AreEqual(1, services.PublishCount);
            Assert.AreEqual("", flow.ServerNote);
        }

        [Test]
        public void AnEmptyRoomListStaysOnThePortalUntilQuickJoin()
        {
            var services = new MemoryServices();
            var flow = new OnlineFlow(services);
            flow.StartPortal();
            Assert.AreEqual(OnlinePhase.Portal, flow.Phase);
            Assert.AreEqual(0, flow.Rooms.Length);
            Assert.AreEqual(MenuShell.EmptyRooms, flow.Notice);
            CollectionAssert.Contains(services.Calls, "query");
            Assert.IsFalse(services.Calls.Contains("lobby"));
            Assert.IsFalse(services.Calls.Contains("create"));
            Assert.IsTrue(flow.QuickJoin());
            Assert.AreEqual(OnlinePhase.Role, flow.Phase);
            CollectionAssert.Contains(services.Calls, "lobby");
        }

        [Test]
        public void CreateRoomSkipsQuickJoinAndAFailedListIsNotAnEmptyRoom()
        {
            var failed = new MemoryServices { FailQuery = true };
            var flow = new OnlineFlow(failed);
            flow.StartPortal();
            Assert.AreEqual(OnlinePhase.Portal, flow.Phase);
            Assert.AreEqual("Could not list rooms.", flow.Notice);
            Assert.AreNotEqual(MenuShell.EmptyRooms, flow.Notice);
            Assert.IsFalse(flow.Notice.Contains("0/"));

            var services = new MemoryServices();
            var created = new OnlineFlow(services);
            created.StartPortal();
            Assert.IsTrue(created.CreateRoom());
            CollectionAssert.Contains(services.Calls, "create");
            Assert.IsFalse(services.Calls.Contains("lobby"));
            Assert.AreEqual("lobby-new", created.LobbyId);
            Assert.AreEqual(OnlinePhase.Role, created.Phase);
        }

        [Test]
        public void ListedRoomKeepsMeasuredFieldsOnly()
        {
            var bare = new MenuRoom { Name = "Street Room", Players = -1, Capacity = -1, PingMs = 0 };
            Assert.AreEqual("Street Room", MenuShell.RoomText(bare));
            Assert.IsFalse(MenuShell.RoomText(bare).Contains("ms"));
            var counted = new MenuRoom { Name = "Street Room", HasPlayers = true, Players = 2, Capacity = 8 };
            Assert.AreEqual("Street Room  2/8", MenuShell.RoomText(counted));
            var measured = counted;
            measured.Region = "east";
            measured.HasPing = true;
            measured.PingMs = 40;
            StringAssert.Contains("east", MenuShell.RoomText(measured));
            StringAssert.Contains("40 ms", MenuShell.RoomText(measured));
        }

        [Test]
        public void SmallRoomsUseTheSameCityBudgetAsAFullRoom()
        {
            Assert.AreEqual(0, CityPopulation.BudgetFor(0).Townies);
            Assert.IsTrue(CityPopulation.SameCity(1, 3));
            Assert.IsTrue(CityPopulation.SameCity(1, 16));
            Assert.IsTrue(CityPopulation.SameCity(2, 8));
            var one = CityPopulation.BudgetFor(1);
            Assert.AreEqual(CityPopulation.FullTownies, one.Townies);
            Assert.AreEqual(CityPopulation.FullTraffic, one.Traffic);
            Assert.AreEqual(CityPopulation.FullGuards, one.Guards);
            CityPopulation.HoldForServer();
            try
            {
                Assert.IsTrue(CityPopulation.HoldOpen);
                CityPopulation.NoteSeated(2);
                Assert.AreEqual(2, CityPopulation.Seated);
                Assert.IsTrue(CityPopulation.HoldOpen);
            }
            finally { CityPopulation.ReleaseServer(); }
            Assert.IsFalse(CityPopulation.HoldOpen);
        }

        sealed class MemoryServices : IOnlineServices
        {
            public readonly List<string> Calls = new List<string>();
            public string StoredJson;
            public bool FailInit;
            public bool DeploymentOk;
            public string DeployAddress;
            public int DeployPort;
            public int PublishCount;

            public void Initialize(System.Action<ServiceResult> done)
            {
                Calls.Add("init");
                done(FailInit
                    ? new ServiceResult { Ok = false, Message = OnlineFlow.OfflineMessage }
                    : new ServiceResult { Ok = true });
            }

            public void SignIn(System.Action<ServiceResult> done)
            {
                Calls.Add("sign");
                done(new ServiceResult { Ok = true, PlayerId = "player-1" });
            }

            public void JoinOrCreate(System.Action<ServiceResult> done)
            {
                Calls.Add("lobby");
                done(new ServiceResult { Ok = true, LobbyId = "lobby-1", Host = true });
            }

            public void LoadProfile(System.Action<ServiceResult> done)
            {
                Calls.Add("load");
                done(new ServiceResult { Ok = true, ProfileJson = StoredJson });
            }

            public void SaveProfile(string json, System.Action<ServiceResult> done)
            {
                Calls.Add("save");
                StoredJson = json;
                done(new ServiceResult { Ok = true });
            }

            public void RequestDeployment(string lobbyId, System.Action<ServiceResult> done)
            {
                Calls.Add("deploy");
                if (!DeploymentOk)
                {
                    done(new ServiceResult { Ok = false, Message = EdgegapAllocation.NotAssigned });
                    return;
                }
                done(new ServiceResult
                {
                    Ok = true,
                    LobbyData = EdgegapAllocation.LobbyData(DeployAddress, DeployPort, "dep-1"),
                });
            }

            public void PublishServer(string lobbyId, string address, int port, string deploymentId, System.Action<ServiceResult> done)
            {
                Calls.Add("publish");
                PublishCount++;
                Assert.AreEqual("lobby-1", lobbyId);
                Assert.AreEqual(DeployAddress, address);
                Assert.AreEqual(DeployPort, port);
                done(new ServiceResult { Ok = true });
            }

            public bool FailQuery;
            public MenuRoom[] Listed = new MenuRoom[0];

            public void QueryRooms(System.Action<RoomQuery> done)
            {
                Calls.Add("query");
                if (FailQuery) done(new RoomQuery { Ok = false, Message = "Could not list rooms." });
                else done(new RoomQuery { Ok = true, Rooms = Listed });
            }

            public void CreateRoom(System.Action<ServiceResult> done)
            {
                Calls.Add("create");
                done(new ServiceResult { Ok = true, LobbyId = "lobby-new", Host = true });
            }

            public void JoinRoom(string lobbyId, System.Action<ServiceResult> done)
            {
                Calls.Add("join");
                done(new ServiceResult { Ok = true, LobbyId = lobbyId, Host = false });
            }
        }
    }

    public class EdgegapDeployTests
    {
        const string SampleToken = "sample-api-token-not-real";
        const string SampleRegistry = "sample-registry-token-not-real";

        [Test]
        public void MissingApiTokenSkipsAndDoesNotMentionASecretValue()
        {
            var plan = EdgegapDeploy.Plan(null, null, null, null, "v1.2.3");
            Assert.AreEqual(DeployStep.Skip, plan.Step);
            Assert.AreEqual(EdgegapDeploy.SkipNotice, plan.Notice);
            StringAssert.Contains("EDGEGAP_API_TOKEN", plan.Notice);
            Assert.IsFalse(plan.Notice.Contains("1.2.3"));

            var blank = EdgegapDeploy.Plan("   ", "user", SampleRegistry, "project", "v1");
            Assert.AreEqual(DeployStep.Skip, blank.Step);
            Assert.IsFalse(blank.Notice.Contains(SampleRegistry));
        }

        [Test]
        public void MissingRegistrySecretsSkipWithoutPrintingThem()
        {
            var plan = EdgegapDeploy.Plan(SampleToken, "", "", "", "v9");
            Assert.AreEqual(DeployStep.Skip, plan.Step);
            StringAssert.Contains("EDGEGAP_REGISTRY_USERNAME", plan.Notice);
            StringAssert.Contains("EDGEGAP_REGISTRY_TOKEN", plan.Notice);
            StringAssert.Contains("EDGEGAP_REGISTRY_PROJECT", plan.Notice);
            Assert.IsFalse(plan.Notice.Contains(SampleToken));
            Assert.AreEqual("", plan.Image);
        }

        [Test]
        public void AReleaseTagPlansAPushWithoutTheToken()
        {
            var plan = EdgegapDeploy.Plan(SampleToken, "robot$org", SampleRegistry, "my-project", "v1.2.3");
            Assert.AreEqual(DeployStep.Push, plan.Step);
            Assert.AreEqual("1.2.3", plan.Version);
            Assert.AreEqual("registry.edgegap.com/my-project/street-empire:1.2.3", plan.Image);
            Assert.IsFalse(plan.Notice.Contains(SampleToken));
            Assert.IsFalse(plan.Image.Contains(SampleRegistry));
            Assert.IsFalse(plan.Notice.Contains(SampleRegistry));
        }

        [Test]
        public void VersionNamesStaySafe()
        {
            Assert.AreEqual("1.2.3", EdgegapDeploy.SanitizeVersion("refs/tags/v1.2.3"));
            Assert.AreEqual("sha-abc1234", EdgegapDeploy.SanitizeVersion("sha-abc1234"));
            Assert.AreEqual("not-latest", EdgegapDeploy.SanitizeVersion("latest"));
            Assert.AreEqual("untagged", EdgegapDeploy.SanitizeVersion("  "));
        }

        [Test]
        public void LobbyCarriesAServerAndTheClientDoesNotCallEdgegap()
        {
            Assert.IsFalse(EdgegapAllocation.ClientRequestsDeployment);
            var data = EdgegapAllocation.LobbyData("203.0.113.10", 7777, "dep-1");
            Assert.IsTrue(EdgegapAllocation.TryRead(data, out var endpoint));
            Assert.AreEqual("203.0.113.10", endpoint.Address);
            Assert.AreEqual(7777, endpoint.Port);
            Assert.AreEqual("dep-1", endpoint.DeploymentId);
            Assert.IsFalse(EdgegapAllocation.TryRead(EdgegapAllocation.LobbyData("", 0, ""), out _));
            Assert.IsFalse(EdgegapAllocation.LooksLikeAddress("http://example.com/x"));
        }

        [Test]
        public void ProjectSettingsPointAtTheProductionCloudProject()
        {
            var root = System.IO.Path.GetDirectoryName(Application.dataPath);
            var project = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "ProjectSettings/ProjectSettings.asset"));
            StringAssert.Contains("cloudProjectId: 7336d6c9-3b02-4709-a01e-68088ca92f49", project);
            StringAssert.Contains("organizationId: 20067686028506", project);
            StringAssert.Contains("projectName: Street Empire", project);
            StringAssert.Contains("cloudEnabled: 1", project);
            var env = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "ProjectSettings/Packages/com.unity.services.core/Settings.json"));
            StringAssert.Contains("\"EnvironmentName\": \"production\"", env);
            StringAssert.Contains("2596c028-117c-4fbe-bd67-864075152455", env);
            Assert.AreEqual("production", OnlineFlow.EnvironmentName);
        }
    }
}
