# Multiplayer server (phase 2, first slice)

Small on-demand rooms. One Linux process hosts one city room for 8 to 16 players. The server owns turf, cash, heat, and hits. Each player also has a city role for the shift they are on. Offline single-player does not start a room, does not sign in, and is still the normal way to launch the game.

This slice does not deploy to Edgegap, does not sign in to Unity Gaming Services, and does not run role missions or role cards.

## Run it locally

Download the `StreetEmpire-LinuxServer` artifact from the **Build Linux Server** job, or produce the same files with the editor method `StreetEmpire.EditorTools.CIBuild.BuildLinuxServer` (StandaloneLinux64, server subtarget, so the player is compiled with `UNITY_SERVER`).

From the folder that contains the executable:

```
chmod +x StreetEmpireServer.x86_64
./StreetEmpireServer.x86_64 -batchmode -nographics -server -port 7777 -max-players 8
```

`-batchmode -nographics` keeps it headless. `-server` skips the title screen. A build made with the server subtarget also skips the title because `UNITY_SERVER` is set, even if `-server` is left off. Pass `-server` anyway so the same command works on a normal player build during dev.

The process stays on the Boot scene, draws no title, and listens on every interface. A host's own client connects to 127.0.0.1 on that same port. It does not load the Eastside city. Joining from a phone or a browser is a later slice.

### Flags and environment

Command line wins over environment variables. Unparseable values are ignored. Sizes below 8 are raised to 8. Sizes above 16 are cut to 16.

| Input | Meaning | Default |
| --- | --- | --- |
| `-port` or `PORT` | UDP listen port | 7777 |
| `-max-players` or `MAX_PLAYERS` | Room size, 8 to 16 | 8 |
| `-room-id` or `ROOM_ID` | Room id | `local-room` |
| `-room-name` or `ROOM_NAME` | Room name | `Street Room` |
| `-tick` | Network tick rate, 10 to 60 | 30 |
| `-sync` | State refresh hint in seconds, 0.02 to 0.5 | 0.05 |
| `-websocket` | Listen with WebSockets instead of UDP | off |
| `-server` | Headless boot, no title | off outside a server build |

A room can play once 2 people have joined. That minimum is not a smaller room size.

Example with the environment Edgegap will set later:

```
PORT=7777 MAX_PLAYERS=12 ./StreetEmpireServer.x86_64 -batchmode -nographics -server
```

## WebGL and WebSockets

Unity Transport 2.7.5 (already in this project, and required by Netcode for GameObjects 2.13.3) includes WebSockets. A WebGL player cannot use UDP and cannot host. On a WebGL build the transport uses WebSockets.

One transport is either UDP or WebSocket, not both. The dev server uses UDP so the editor, a Linux player, and Android can connect without extra flags. A room that includes a browser must be started with `-websocket`, and every other client in that room must use WebSockets too.

Netcode logs that Relay plus WebSockets is not available on a dedicated server build. This slice does not use Relay. Direct WebSocket listen is the browser path.

## What the server owns

Clients send requests. The server accepts or rejects them and replicates the result with `NetworkVariable` and `NetworkList`. The offline turf sim is not called.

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
| Crew | Red, Blue, Orange, or Gold | Any living player. Empty crew name auto-balances. An unknown name is refused. |
| Investigator | none | Any living player |
| BusDriver | none | Any living player |
| Mechanic | none | Any living player |
| Swat | none | Heat is 3 stars or higher, or a major turf raid is active on the room |
| Medic | none | Reserved. The value is in the enum and in the profile so a later shift does not renumber saves. It cannot be joined or switched to yet. |

Red, blue, and gold use the ids `reds`, `blues`, and `golds` from the offline crew list. Orange (`orange`) is a multiplayer crew only. The offline crews file is unchanged. Police, locals, and citizens are not player crews.

Switching shift is a server call. A downed player cannot switch. SWAT is refused when heat is under 3 and no major raid is set. Leaving the Crew shift clears the crew so the next auto-balance sees the open spot. Turf already taken stays with that crew.

Only the Crew shift can claim a block.

## Progress that later sessions can keep

`PlayerProfile` is a `JsonUtility` document: one slot per role, including the reserved Medic slot. Each slot has rank, XP, and cash. Rank is `1 + xp / 100`.

The live purse is the cash of the shift the player is on. A switch banks that purse onto the old role and loads the new role's purse. XP granted to a role stays on that role across a switch, a leave, and a rejoin in the same process. Cloud Save is not called yet. When a Unity Cloud project exists, the same JSON is the document to store. Tests do not need credentials.

New profiles start the first shift at 150 cash, the same starting purse as the offline game. A shift that has not been paid stays at 0 until something adds cash.

## Not in this slice

Follow-up work, not this PR:

- One-tap role cards on the phone.
- Daily Shift: 3 quick goals per day, tracked on the profile.
- Shared city events: a rush-hour surge, a high-heat warrant, and a turf flashpoint. `MajorRaid` and heat stars are the hooks a warrant or a flashpoint can set. They do not run on their own yet.
- Role missions for bus routes, investigations, SWAT callouts, or the shop.
- Anonymous sign-in, Lobby browse or join, and Cloud Save read or write. The packages are referenced and compile. Boot never calls them.
- Edgegap, movement sync, and car ownership. Each player will own their own movement later. The server will keep checking it.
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

`StreetEmpire.Multiplayer` references Netcode only. `StreetEmpire.Multiplayer.Ugs` references the four service assemblies so a bad package fails the compile. The single-player runtime does not reference either assembly. The dedicated host is started by name when `UNITY_SERVER` or `-server` is set.

## CI

The **Build Linux Server** job uses GameCI `unity-builder` v6, `targetPlatform: StandaloneLinux64`, and `StreetEmpire.EditorTools.CIBuild.BuildLinuxServer`. The artifact name is `StreetEmpire-LinuxServer` (14 days). It uses the same `UNITY_EMAIL` and `UNITY_PASSWORD` secrets as the other jobs. It does not need a new secret.

## Accounts and secrets to create or link next

Nothing new is required for this job to build. Matthew creates these when the next slice actually signs in or deploys. Do not put tokens in the repo.

Already used by CI (unchanged):

- `UNITY_EMAIL` and `UNITY_PASSWORD` on the GitHub repo (Actions secrets).
- Android release key secrets: `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`.

Next, in order:

1. **Unity ID** at https://id.unity.com if the Cloud project should use a different login than the CI seat. The CI seat can own the project. One login is enough.
2. **Unity Cloud / Unity Gaming Services project**, linked to this editor project from the Unity Dashboard (https://cloud.unity.com). Create or note:
   - Project ID (the UUID on the project).
   - Environment name. Use `production`, or add `development` and stay on that until a playtest.
   - Turn on **Authentication**, and enable the anonymous provider.
   - Turn on **Lobby**.
   - Turn on **Cloud Save**.
   These are dashboard switches. After the project is linked in the editor, the player reads the id from Unity's project settings. No service-account key goes in git for anonymous sign-in.
3. **Edgegap** at https://edgegap.com when a room should start near players instead of on a local machine.
   - Free trial, no card: 1.5 vCPU, 1 deployment, 60 minute cap.
   - API token. Store it later as the GitHub Actions secret `EDGEGAP_API_TOKEN`.
   - An application name and a version that point at this Linux server build.
   - The container should pass `PORT` (Edgegap sets this) and `MAX_PLAYERS`. The server already reads both.
   - A card only when playtests outgrow the trial.

Not used here: Photon, Relay, Matchmaker, and the old Multiplay host.
