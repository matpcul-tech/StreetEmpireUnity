# Multiplayer server (phase 2)

Small on-demand rooms. One Linux process hosts one city room for 8 to 50 players. The server owns turf, cash, heat, and hits. Each player also has a city role for the shift they are on.

Offline single-player is still the normal way to launch. Continue, New Game, and Watch Opening do not sign in, do not open a socket, and do not call Unity Gaming Services. Online play starts only from the Online button on the title screen.

## Seeing each other

Each phone says where it is 10 times a second (`MoveRpc`, 16 bytes, unreliable). The server (`PlayerField`) answers each player 10 times a second with the 24 nearest others within 140 m, and once a second with everyone else, for the map. `PlayerSync` smooths the poses and `RemoteLooks` draws the bodies and cars. The server does not check speeds yet, so a changed client could still teleport. Hits between players are not wired yet. `RoomLoadTests` runs a server with 32 and 50 real connections and logs `[RoomLoad]`.

## Run it locally

Download the `StreetEmpire-LinuxServer` artifact from the **Build Linux Server** job, or produce the same files with the editor method `StreetEmpire.EditorTools.CIBuild.BuildLinuxServer` (StandaloneLinux64, server subtarget, so the player is compiled with `UNITY_SERVER`).

From the folder that contains the executable:

```
chmod +x StreetEmpireServer.x86_64
./StreetEmpireServer.x86_64 -batchmode -nographics -server -port 7777 -max-players 8
```

`-batchmode -nographics` keeps it headless. `-server` skips the title screen. A build made with the server subtarget also skips the title because `UNITY_SERVER` is set, even if `-server` is left off. Pass `-server` anyway so the same command works on a normal player build during dev.

A player build of the server loads the Eastside scene after it starts listening. Traffic, townies, and guards stay at the same counts as a full room, including when only 1 to 3 people have joined. The editor play mode used by tests does not load that scene, so the host tests stay on the Boot scene. NPC positions are not replicated to clients yet. Each side runs the city. The dedicated process is the one that must not go empty.

The process listens on every interface. A host's own client connects to 127.0.0.1 on that same port.

### Flags and environment

Command line wins over environment variables. Unparseable values are ignored. Sizes below 8 are raised to 8. Sizes above 50 are cut to 50.

| Input | Meaning | Default |
| --- | --- | --- |
| `-port` or `PORT` | UDP listen port | 7777 |
| `-max-players` or `MAX_PLAYERS` | Room size, 8 to 50 | 8 |
| `-room-id` or `ROOM_ID` | Room id | `local-room` |
| `-room-name` or `ROOM_NAME` | Room name | `Street Room` |
| `-tick` | Network tick rate, 10 to 60 | 30 |
| `-sync` | State refresh hint in seconds, 0.02 to 0.5 | 0.05 |
| `-websocket` | Listen with WebSockets instead of UDP | off |
| `-server` | Headless boot, no title | off outside a server build |

A room can play once 2 people have joined. That minimum is not a smaller room size. The city NPCs do not wait for that second person.

Example with the environment Edgegap sets:

```
PORT=7777 MAX_PLAYERS=12 ./StreetEmpireServer.x86_64 -batchmode -nographics -server
```

The container entry point copies `ARBITRIUM_PORT_GAMEPORT_INTERNAL` into `PORT` when Edgegap injects it. Do not print the process environment. A deployment can place a one-time delete token in it.

## Online play (the Online button)

The title screen adds Online next to Continue, New Game, and Watch Opening. That button is the only client path into Unity Gaming Services.

1. Initialize Services against the linked cloud project, environment `production`.
2. Sign in with the built-in anonymous provider. There is no email or password screen.
3. Quick-join a public lobby whose indexed `game` value is `street-empire` and that still has a free seat. If none is open, create one for 8 players (the on-demand floor; the server still clamps 8 to 50).
4. The player who created the lobby sends a heartbeat every 10 seconds so the lobby stays up.
5. Load `player-profile` from Cloud Save. A missing document starts a new profile. Rank, XP, and cash are one slot per role, including the reserved Medic slot. Rank is `1 + xp / 100`.
6. One tap picks a shift. The offer is exactly three: Crew, Investigator, and Bus Driver. Mechanic and Medic stay in the enum and are not shown. Crew then asks for Red, Blue, Orange, or Gold. Investigator becomes SWAT when the lobby heat is 3 or higher, or when the lobby says a major turf raid is on. Until a server publishes heat, that stays at 0, so the button reads Investigator.
7. Save the profile, then load Eastside. The opening clip and the scuffle do not run. The on-screen objective beam points at a spot for that shift (a block, a case, a call, or a stop). Full role missions come later.
8. Any failure (offline, sign-in, lobby, or Cloud Save) returns to the title and shows a short message. BACK does the same during the connecting and role screens.

The live purse for a brand new shift starts at 150, the same as the offline game. A shift that already has XP or cash keeps those numbers.

Lobby data keys, all strings:

| Key | Who can read it | Meaning |
| --- | --- | --- |
| `game` | public, indexed as S1 | `street-empire`, so quick join does not enter some other game |
| `address` | members | dedicated server address, empty until a deployment exists |
| `port` | members | UDP port, `0` until a deployment exists |
| `deployment` | members | Edgegap deployment id, empty until one exists |
| `heat` | members | star string `0` to `5`, used for the SWAT check |
| `raid` | members | `1` when a major turf raid is on |

When `address` and `port` are present and look like a host and a port, the client starts a Netcode connection to them and still loads the city. When they are empty, the player still enters the city. The dedicated server is not required for the profile and the role beam.

## Cloud project

Unity Gaming Services reads the project from `ProjectSettings/ProjectSettings.asset` and the environment from `ProjectSettings/Packages/com.unity.services.core/Settings.json`.

| Field | Value |
| --- | --- |
| Organization | matpcul (`20067686028506`) |
| Project | Street Empire |
| Project ID | `7336d6c9-3b02-4709-a01e-68088ca92f49` |
| Environment | `production` (`2596c028-117c-4fbe-bd67-864075152455`) |

Lobby and Cloud Save are enabled on that project. Authentication uses anonymous sign-in. The player also passes the environment name `production` at initialize time. No service-account key is stored in git.

## Edgegap

Application name: `street-empire`. Registry host: `registry.edgegap.com`. The image path is `registry.edgegap.com/<EDGEGAP_REGISTRY_PROJECT>/street-empire:<version>`.

`server/Dockerfile` packages the **Build Linux Server** output (`build/StandaloneLinux64`). It exposes UDP 7777. `server/entrypoint.sh` reads `PORT` and `MAX_PLAYERS` (default 8) and, when Edgegap set it, `ARBITRIUM_PORT_GAMEPORT_INTERNAL`.

`tools/edgegap/deploy.sh` is the deploy step. The **Deploy Edgegap** job runs it after **Build Linux Server**.

Version name:

- A release tag `v1.2.3` (or `refs/tags/v1.2.3`) becomes `1.2.3`.
- Any other commit becomes `sha-` plus the first 7 characters of the commit.
- The name `latest` is renamed to `not-latest`. Edgegap caches that tag, so this repo does not use it.

The script creates the app when `GET /v1/app/street-empire` returns 404 (`POST /v1/app`). It creates the version with `POST /v1/app/street-empire/version`, or updates it with `PATCH /v1/app/street-empire/version/<version>` when that version already exists. The request uses `Authorization: token <EDGEGAP_API_TOKEN>`. The token is written into a curl config file that is deleted on exit. The script does not echo the token, the registry token, or the response body. A version response repeats the registry token, so the body stays off the log. On failure it prints the HTTP status and a `message` field only.

The version asks for 1536 vCPU units (1.5 vCPU) and 3072 MB, which is the free trial ceiling (1 deployment, 60 minutes). `max_duration` is 60. The port is UDP 7777, name `gameport`, protocol check off. `MAX_PLAYERS=8` is injected. `verify_image` is on. Restart policy is `on_failure`.

### Allocation (stubbed for the next slice)

Edgegap's own docs say not to put the API token in a game client. This build follows that.

What is implemented:

- The lobby can carry `address`, `port`, and `deployment`.
- If those fields are already filled, the client connects.
- The host calls `RequestDeployment`, which returns "The room has no dedicated server yet" and does not open a connection to `api.edgegap.com`.

What the next slice should add, outside the player:

1. The lobby host asks a backend you control (not the phone) to create a deployment: `POST https://api.edgegap.com/v1/deploy` with the app `street-empire` and the version from the release tag.
2. The backend waits until the deployment is ready and returns the public IP and the external port. The external port changes every deployment. Players use that port, not 7777. 7777 is the port inside the container.
3. The lobby host writes the IP and external port with `UpdateLobbyAsync` (the `PublishServer` method already does this when it is given an address).
4. Other clients read the lobby and connect.

Until that backend exists, Online still signs in, joins a lobby, saves the profile, and loads the city with the role beam.

## WebGL and WebSockets

Unity Transport 2.7.5 (already in this project, and required by Netcode for GameObjects 2.13.3) includes WebSockets. A WebGL player cannot use UDP and cannot host. On a WebGL build the transport uses WebSockets.

One transport is either UDP or WebSocket, not both. The dev server and the Edgegap version use UDP so the editor, a Linux player, and Android can connect. A room that includes a browser must be started with `-websocket`, and every other client in that room must use WebSockets too. The current Edgegap version does not open a WebSocket port.

Netcode logs that Relay plus WebSockets is not available on a dedicated server build. This slice does not use Relay.

## What the server owns

Clients send requests. The server accepts or rejects them and replicates the result with `NetworkVariable` and `NetworkList`. The offline turf sim is not called for those checks.

Rejected requests:

- Unauthorized: the caller is not in the room, or is acting as someone else, or a non-crew shift tries to take a block.
- Out of bounds: bad block, heat above 5, a hit above 100 damage, a spend the purse cannot cover, XP that would overflow, or XP for a role that is not playable.
- Negative: a negative cash change, heat value, hit, or XP grant.
- Dead player: a downed player (0 hp) cannot act, and a hit on a downed player is refused.

Valid changes apply: turf ownership, cash, heat stars from 0 to 5, and hits that can drop hp to 0.

## City roles

Every seated player has a `CityRole` and a `CrewId`.

| Role | Crew | When it can be taken |
| --- | --- | --- |
| Crew | Red, Blue, Orange, or Gold | Any living player. Empty crew name auto-balances on the server. The Online button asks for a color instead. An unknown name is refused. |
| Investigator | none | Any living player. This is one of the three launch buttons. |
| BusDriver | none | Any living player. This is one of the three launch buttons. |
| Mechanic | none | Any living player on the server. Not offered on the Online button. |
| Swat | none | Heat is 3 stars or higher, or a major turf raid is active. The Investigator button switches to this when the lobby says so. |
| Medic | none | Reserved. The value is in the enum and in the profile so a later shift does not renumber saves. It cannot be joined or switched to yet. |

Red, blue, and gold use the ids `reds`, `blues`, and `golds` from the offline crew list. Orange (`orange`) is a multiplayer crew only. The offline crews file is unchanged. Police, locals, and citizens are not player crews.

Switching shift is a server call. A downed player cannot switch. SWAT is refused when heat is under 3 and no major raid is set. Leaving the Crew shift clears the crew so the next auto-balance sees the open spot. Turf already taken stays with that crew.

Only the Crew shift can claim a block.

## Progress that later sessions can keep

`PlayerProfile` is a `JsonUtility` document: one slot per role, including the reserved Medic slot. Each slot has rank, XP, and cash. Rank is `1 + xp / 100`.

The live purse is the cash of the shift the player is on. A switch banks that purse onto the old role and loads the new role's purse. XP granted to a role stays on that role across a switch, a leave, and a rejoin in the same process.

Online play reads and writes that same JSON to Cloud Save under the key `player-profile`. Tests use a stand-in store. They do not need credentials.

New profiles start the first shift at 150 cash, the same starting purse as the offline game. A shift that has not been paid stays at 0 until something adds cash.

## Not in this slice

Follow-up work, not this PR:

- Daily Shift: 3 quick goals per day, tracked on the profile.
- Shared city events: a rush-hour surge, a high-heat warrant, and a turf flashpoint. `MajorRaid` and heat stars are the hooks a warrant or a flashpoint can set. They do not run on their own yet.
- Role missions for bus routes, investigations, SWAT callouts, or the shop. The beam is a direction, not a mission.
- Replicating traffic, townies, and guards from the server to the phone. The server runs them. The phone still runs its own city scene.
- The Edgegap allocation backend described above. The client method is a stub on purpose.
- Movement sync and car ownership. Each player will own their own movement later. The server will keep checking it.
- Wiring this room state into the offline `Turf` and `Simulation` objects. Those stay the single-player game.

## Packages

Pinned in `Packages/manifest.json`:

| Package | Version |
| --- | --- |
| `com.unity.netcode.gameobjects` | 2.13.3 (already in the project, needs Unity 6000.0 or newer and Transport 2.6.0 or newer) |
| `com.unity.transport` | 2.7.5 (already in the project, WebSockets included) |
| `com.unity.services.core` | 1.19.1 |
| `com.unity.services.authentication` | 3.9.1 (depends on core 1.19.1) |
| `com.unity.services.lobby` | 1.3.0 |
| `com.unity.services.cloudsave` | 3.4.2 |

`StreetEmpire.Multiplayer` references Netcode and the single-player runtime (so the dedicated process can keep the city awake). `StreetEmpire.Multiplayer.Ugs` references the four service assemblies and is loaded only when Online is pressed. The offline runtime does not reference either assembly. The dedicated host is started by name when `UNITY_SERVER` or `-server` is set.

## CI

The **Build Linux Server** job uses GameCI `unity-builder` v6, `targetPlatform: StandaloneLinux64`, and `StreetEmpire.EditorTools.CIBuild.BuildLinuxServer`. The artifact name is `StreetEmpire-LinuxServer` (14 days). It uses the same `UNITY_EMAIL` and `UNITY_PASSWORD` secrets as the other jobs.

The **Deploy Edgegap** job needs that artifact only when it is actually going to push. If `EDGEGAP_API_TOKEN` is missing, or the registry secrets are missing, the job prints a notice and exits 0. CI stays green before those secrets exist.

## Secrets

Do not put tokens in the repo, in a log, or in the player.

Already used by CI:

- `UNITY_EMAIL` and `UNITY_PASSWORD` on the GitHub repo (Actions secrets).
- Android release key secrets: `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`.

Needed before an image is pushed. All four are Actions secrets. The first one alone is not enough to push, and the job still passes without them.

| Secret | Where it comes from |
| --- | --- |
| `EDGEGAP_API_TOKEN` | Edgegap dashboard, User Settings, Tokens. Sent as `Authorization: token <value>`. |
| `EDGEGAP_REGISTRY_USERNAME` | Edgegap dashboard, Container Registry. Looks like `robot$<org>+client-push`. This is not your Edgegap login. |
| `EDGEGAP_REGISTRY_TOKEN` | The same Container Registry page. The password for `docker login registry.edgegap.com`. |
| `EDGEGAP_REGISTRY_PROJECT` | The project path on that page. It is the middle of `registry.edgegap.com/<project>/street-empire:<tag>`. |

The registry username, token, and project are not returned by the public version API in a form this job can reuse, and this repo does not guess them. Edgegap's current docs (Container Registry, and the GitHub Actions guide) list those three values separately from the API token. Images on `registry.edgegap.com` still need them so this job can `docker login` and so the app version can pull.

No Photon, Relay, or Matchmaker secret is used.
