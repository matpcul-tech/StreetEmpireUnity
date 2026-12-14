// Drives the online flow from the title screen. Destroying this object stops the heartbeat.
// It does not run on Continue, New Game, or Watch Opening.
using System.Collections;
using StreetEmpire.Boot;
using StreetEmpire.Sim.Jobs;
using UnityEngine;

namespace StreetEmpire.Multiplayer
{
    public class OnlineSession : MonoBehaviour
    {
        TitleScreen title;
        OnlineFlow flow;
        UgsOnlineServices services;
        bool closed;
        bool pickingCrew;
        bool pickingBody;
        int pendingRole;
        Coroutine heartbeat;

        public void Open(TitleScreen screen)
        {
            title = screen;
            DontDestroyOnLoad(gameObject);
            services = new UgsOnlineServices();
            flow = new OnlineFlow(services);
            flow.OnRole = ShowRoles;
            flow.OnFailed = FailToTitle;
            flow.OnCity = EnterCity;
            flow.Start();
        }

        void OnDestroy()
        {
            closed = true;
            if (heartbeat != null) StopCoroutine(heartbeat);
        }

        void ShowRoles()
        {
            if (closed || title == null) return;
            pickingCrew = false;
            pickingBody = false;
            if (heartbeat == null && flow.IsHost && !string.IsNullOrEmpty(flow.LobbyId))
                heartbeat = StartCoroutine(Beat());
            var labels = new string[LaunchRoles.Offered.Length];
            for (int i = 0; i < labels.Length; i++)
                labels[i] = LaunchRoles.Label(LaunchRoles.Offered[i], flow.Heat, flow.MajorRaid);
            title.Banner = "Pick a shift.";
            title.ShowRoles(labels, OnRoleButton);
        }

        void OnRoleButton(int index)
        {
            if (closed || title == null || flow == null) return;
            if (pickingCrew)
            {
                if (index < 0 || index >= LaunchRoles.Crews.Length) return;
                if (flow.Choose(CityRole.Crew, LaunchRoles.Crews[index], flow.Heat, flow.MajorRaid))
                    title.Banner = "Saving...";
                else title.Banner = "That shift is not open.";
                return;
            }
            if (pickingBody)
            {
                var picked = (CityRole)pendingRole;
                var resolved = LaunchRoles.Resolve(picked, flow.Heat, flow.MajorRaid);
                var bodies = RoleLineup.Bodies((int)resolved);
                if (index < 0 || index >= bodies.Length) return;
                if (flow.Choose(picked, CrewId.None, flow.Heat, flow.MajorRaid, index))
                    title.Banner = "Saving...";
                else title.Banner = "That shift is not open.";
                return;
            }
            if (index < 0 || index >= LaunchRoles.Offered.Length) return;
            var role = LaunchRoles.Offered[index];
            if (role == CityRole.Crew)
            {
                pickingCrew = true;
                var labels = new string[LaunchRoles.Crews.Length];
                for (int i = 0; i < labels.Length; i++) labels[i] = LaunchRoles.CrewLabel(LaunchRoles.Crews[i]);
                title.Banner = "Pick a crew.";
                title.ShowRoles(labels, OnRoleButton);
                return;
            }
            var lookRole = LaunchRoles.Resolve(role, flow.Heat, flow.MajorRaid);
            var looks = RoleLineup.Bodies((int)lookRole);
            if (looks.Length == 0)
            {
                if (flow.Choose(role, CrewId.None, flow.Heat, flow.MajorRaid))
                    title.Banner = "Saving...";
                else title.Banner = "That shift is not open.";
                return;
            }
            pickingBody = true;
            pendingRole = (int)role;
            var bodyLabels = new string[looks.Length];
            for (int i = 0; i < looks.Length; i++) bodyLabels[i] = RoleLineup.BodyLabel(looks[i]);
            title.Banner = "Pick a look.";
            title.ShowRoles(bodyLabels, OnRoleButton);
        }

        void FailToTitle()
        {
            if (closed) return;
            closed = true;
            var message = flow != null ? flow.Notice : "Online play is unavailable.";
            if (title != null) title.ShowOnlineFailure(message);
            Destroy(gameObject);
        }

        void EnterCity()
        {
            if (closed || title == null || flow == null || flow.Profile == null) return;
            var role = flow.Role;
            var slot = flow.Profile.Find(role);
            JobBridge.Use(flow.Profile, json => services.SaveProfile(json, _ => { }));
            OnlineArrival.Set(role.ToString(), CrewIds.ToId(flow.Crew), LaunchRoles.BeamLabel(role, flow.Crew), slot.Cash, LaunchRoles.Offset(role), flow.BodyIndex, flow.Profile.ToJson());
            if (!flow.Endpoint.Ready) OnlineArrival.Note = EdgegapAllocation.NotAssigned;
            else RoomClient.TryStart(flow.Endpoint.Address, flow.Endpoint.Port);
            title.EnterCity();
        }

        IEnumerator Beat()
        {
            var wait = new WaitForSeconds(10f);
            while (!closed && flow != null && flow.IsHost)
            {
                services.Ping(flow.LobbyId);
                yield return wait;
            }
        }
    }
}
