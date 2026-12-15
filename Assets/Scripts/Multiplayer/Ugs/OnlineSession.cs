// Drives the online flow from the title screen. Destroying this object stops the heartbeat.
// It does not run on Continue, New Game, or Watch Opening.
using System;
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
            flow.OnPortal = ShowPortal;
            flow.StartPortal();
        }

        void ShowPortal()
        {
            if (closed || title == null || flow == null) return;
            var rooms = flow.Rooms ?? new MenuRoom[0];
            var lines = new string[rooms.Length];
            var ids = new string[rooms.Length];
            for (int i = 0; i < rooms.Length; i++)
            {
                lines[i] = MenuShell.RoomText(rooms[i]);
                ids[i] = rooms[i].Id ?? "";
            }
            string note = rooms.Length == 0 ? (string.IsNullOrEmpty(flow.Notice) ? MenuShell.EmptyRooms : flow.Notice) : flow.Notice;
            title.QuickJoin = () => BeginRoom(() => flow.QuickJoin(), "Joining...");
            title.CreateRoom = () => BeginRoom(() => flow.CreateRoom(), "Creating...");
            title.JoinListed = id => BeginRoom(() => flow.JoinRoom(id), "Joining...");
            title.Banner = "";
            title.ShowPortal(lines, ids, note);
        }

        void BeginRoom(Func<bool> go, string banner)
        {
            if (closed || title == null || flow == null || go == null) return;
            title.Banner = banner;
            title.PortalReady = false;
            go();
        }

        void OnDestroy()
        {
            closed = true;
            if (heartbeat != null) StopCoroutine(heartbeat);
        }

        void ShowRoles()
        {
            if (closed || title == null || flow == null || flow.Profile == null) return;
            pickingCrew = false;
            pickingBody = false;
            if (heartbeat == null && flow.IsHost && !string.IsNullOrEmpty(flow.LobbyId))
                heartbeat = StartCoroutine(Beat());
            bool swat = LaunchRoles.Resolve(CityRole.Investigator, flow.Heat, flow.MajorRaid) == CityRole.Swat;
            var ranks = new int[8];
            var values = (CityRole[])System.Enum.GetValues(typeof(CityRole));
            for (int i = 0; i < values.Length && (int)values[i] < ranks.Length; i++)
                ranks[(int)values[i]] = flow.Profile.Find(values[i]).Rank;
            var built = RoleMenu.Build(swat, ranks);
            var views = new RoleCardView[built.Length];
            for (int i = 0; i < built.Length; i++)
            {
                views[i] = new RoleCardView
                {
                    Title = built[i].Name,
                    Blurb = built[i].Blurb,
                    Pay = built[i].Pay,
                    Rank = built[i].RankLine,
                    Accent = built[i].Accent,
                    Portrait = built[i].Portrait,
                };
            }
            title.Banner = "Pick a shift.";
            title.LookAsked = OnLookAsk;
            title.ShowCards(views, HighlightRole(), OnRoleCard, null, null);
        }

        void OnLookAsk(int index)
        {
            OpenLooks(index);
        }

        int HighlightRole()
        {
            int role = flow.Profile.LastRole;
            if (role == (int)CityRole.Swat) role = (int)CityRole.Investigator;
            for (int i = 0; i < LaunchRoles.Offered.Length; i++)
                if ((int)LaunchRoles.Offered[i] == role) return i;
            return -1;
        }

        void OnRoleCard(int index)
        {
            if (closed || title == null || flow == null) return;
            if (index < 0 || index >= LaunchRoles.Offered.Length) return;
            var role = LaunchRoles.Offered[index];
            int body = SavedBody(role);
            var crew = role == CityRole.Crew ? LaunchRoles.Crews[0] : CrewId.None;
            bool ok = flow.Choose(role, crew, flow.Heat, flow.MajorRaid, body);
            title.Banner = ok ? "Saving..." : "That shift is not open.";
        }

        int SavedBody(CityRole role)
        {
            if (role == CityRole.Crew || flow == null || flow.Profile == null) return 0;
            var slugs = RoleLineup.Bodies((int)role);
            var saved = flow.Profile.BodySlug;
            if (string.IsNullOrEmpty(saved)) return 0;
            for (int i = 0; i < slugs.Length; i++)
                if (slugs[i] == saved) return i;
            return 0;
        }

        void OpenLooks(int index)
        {
            if (closed || title == null || flow == null) return;
            if (index < 0 || index >= LaunchRoles.Offered.Length) return;
            var role = LaunchRoles.Offered[index];
            pendingRole = (int)role;
            bool swat = LaunchRoles.Resolve(role, flow.Heat, flow.MajorRaid) == CityRole.Swat;
            pickingCrew = role == CityRole.Crew;
            pickingBody = true;
            string[] names;
            string[] slugs;
            if (pickingCrew)
            {
                names = new string[LaunchRoles.Crews.Length];
                for (int i = 0; i < names.Length; i++) names[i] = LaunchRoles.CrewLabel(LaunchRoles.Crews[i]);
                slugs = names;
            }
            else
            {
                var resolved = swat ? CityRole.Swat : role;
                slugs = RoleLineup.Bodies((int)resolved);
                names = new string[slugs.Length];
                for (int i = 0; i < slugs.Length; i++) names[i] = RoleLineup.BodyLabel(slugs[i]);
            }
            int highlight = 0;
            if (!pickingCrew && !string.IsNullOrEmpty(flow.Profile.BodySlug))
            {
                for (int i = 0; i < slugs.Length; i++)
                    if (slugs[i] == flow.Profile.BodySlug) highlight = i;
            }
            title.Banner = pickingCrew ? "Pick a crew." : "Pick a look.";
            title.ShowLooks(names, highlight, OnLook, OnPlay, ShowRoles, slugs);
        }

        void OnLook(int index) => title.LookIndex = index;

        void OnPlay()
        {
            if (closed || title == null || flow == null) return;
            int index = title.LookIndex < 0 ? 0 : title.LookIndex;
            bool ok;
            if (pickingCrew)
            {
                if (index >= LaunchRoles.Crews.Length) return;
                ok = flow.Choose(CityRole.Crew, LaunchRoles.Crews[index], flow.Heat, flow.MajorRaid);
            }
            else
            {
                var role = (CityRole)pendingRole;
                ok = flow.Choose(role, CrewId.None, flow.Heat, flow.MajorRaid, index);
            }
            title.Banner = ok ? "Saving..." : "That shift is not open.";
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
            LookChoice.Set(flow.Profile.BodySlug);
            OnlineArrival.Set(role.ToString(), CrewIds.ToId(flow.Crew), LaunchRoles.BeamLabel(role, flow.Crew), slot.Cash, LaunchRoles.Offset(role), flow.BodyIndex, flow.Profile.ToJson());
            if (!flow.Endpoint.Ready) OnlineArrival.Note = EdgegapAllocation.NotAssigned;
            else if (RoomClient.TryStart(flow.Endpoint.Address, flow.Endpoint.Port))
                LookAnnounce.Begin(role, CrewIds.ToId(flow.Crew), RoleLineup.Code(flow.Profile.BodySlug));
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
