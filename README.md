# Street Empire (Unity)

The Unity 6 port of Street Empire, an open city crime game: turf, crews, jobs, cars and police.

**The current game is the Three.js version at [matpcul-tech/StreetEmpire](https://github.com/matpcul-tech/StreetEmpire), playable at https://matpcul-tech.github.io/StreetEmpire/. It stays live and stays the game people play until this port matches it.** Nothing here changes that repo.

Status (Dec 2026): playable on Android as test prereleases. Port Calder is an open 3D town with turf, crews, cars, police and online rooms. You pick a job and every job feeds the others. A gold line on the road and the radar leads to the next goal. See [docs/ROLES.md](docs/ROLES.md) for the role design and [docs/PLAN.md](docs/PLAN.md) for the roadmap.

## Jobs

| Job | The work |
| --- | --- |
| Crew (Red, Blue, Gold, Orange) | Hold turf, sell hot cars to the chop shop, drive Ryde fares and street races on the side |
| Patrol officer | Answer calls, secure scenes, chase runners on foot, traffic stops where you run the plate and make the call (warning, ticket, search or arrest) |
| Detective | Work crime scenes (tape, evidence, witnesses, a lookout to cuff), then name the crew the evidence points to |
| SWAT | Serve warrants from worked scenes: breach the door, take down the crew, get any hostage out |
| EMS | Calls on a clock: treat the injury (pressure and bandage, CPR on the beat, splint and lift, vitals and the right fix), load the patient, drive him to the clinic; pay is by his condition on arrival |
| Mechanic | Fix breakdowns with the hood up or a wheel off (flat, battery, overheating), bring the tow truck for tow calls, boost ordered cars and strip them in the chop shop before the beat cop arrives |
| Cab driver | Real fares at real places with moods (hurry, calm, errands), a star rating that brings premium fares; some skip out and have to be caught |
| Bus driver | A four-stop route with riders waiting and getting off; now and then a rider starts a fight at the door |

Every job plays its big moment as a 3D scene with your own character in it: the chop shop, the back of the ambulance, the driver's window, the cab, the bus, the interview room, the breach and the back room. Use still does the work.

Incidents (fights, robberies, stolen cars, crashes) are shared by everyone in the room, so one player's crime is another player's call.

## Test builds

Each test build is a GitHub prerelease named `v76z..-test` with `StreetEmpire.apk` attached. Download it on the phone from the [Releases](https://github.com/matpcul-tech/StreetEmpireUnity/releases) page and install over the last one (every APK is signed with the same release key).

To publish one: Actions > **Prerelease** > Run workflow, with the id of a green Unity CI run on main, a tag, a title and notes. It takes that run's Android build, attaches the APK and puts its SHA256 in the notes. Every push to main also leaves the APK as the **StreetEmpire-Android** artifact on its Actions run.

## Stack

| | |
| --- | --- |
| Editor | Unity 6.3 LTS, 6000.3.28f1 |
| Rendering | URP 17.3.0 |
| Input | Input System 1.20.1 |
| Camera | Cinemachine 3.1.7 |
| Models | glTFast 6.21.0 (GLB) |
| Multiplayer | Netcode for GameObjects 2.13.3, Unity Transport 2.7.5, Services Core 1.19.1, Authentication 3.9.1, Lobby 1.3.0, Cloud Save 3.4.2 |
| CI | GameCI (unity-test-runner v4, unity-builder v6), Android, WebGL, a Linux dedicated server, and an Edgegap image job that skips until its secret exists |

## Layout

```
Assets/
  Data/                 ported game data as JSON (source of truth for now)
  Scripts/
    Sim/                pure C# simulation, no UnityEngine (StreetEmpire.Sim.asmdef)
    Runtime/            Unity side: data loading, ScriptableObject definitions, Boot (StreetEmpire.Runtime.asmdef)
    Multiplayer/        on-demand rooms and the server-authoritative world (StreetEmpire.Multiplayer.asmdef)
    Editor/             project bootstrap, data asset builder, CI build entry (StreetEmpire.Editor.asmdef)
  Tests/EditMode/       parity tests against the JS game
  Art/Models|Textures|Audio, Scenes/, Settings/
Packages/manifest.json
ProjectSettings/ProjectVersion.txt
tools/                  the JS to JSON export scripts
docs/                   plan, CI license setup, multiplayer server, porting notes
```

The simulation mirrors `src/state.js`: `Simulation.CreateState` is `createState`, `Simulation.Step` is `step`, and `LocalSession` is the seam from `net.js`. Keeping the sim free of UnityEngine lets the same code run in the client, on a headless NGO server, and in tests.

## Data

`Assets/Data/*.json` was generated from StreetEmpire `src/state.js` at commit a915d2b (v0.29):

- `crews.json`: 7 crews with colors
- `weapons.json`: 5 weapons and aim assist
- `vehicles.json`: 9 car types, 3 bike models, garages, ramps, wreck and blast numbers
- `jobs.json`: 4 contacts, 19 story jobs with briefs, fares, courier, 3 races, street calls, stashes, dice
- `police.json`: 5 star levels, helicopter, heat decay, heat sources, bust and bail
- `world.json`: grid and block sizes, districts, 81 hustles, costs, shops, safehouses

Regenerate after the JS changes:

```
node tools/dump_state.mjs ../StreetEmpire/src/state.js > /tmp/se.json
python3 tools/port_data.py /tmp/se.json Assets/Data
```

Positions stay in the source three.js space. Convert through `WorldSpace.FromSource` (X is negated, the same way glTFast imports GLB).

In the Editor, **Street Empire > Build Data Assets** writes one ScriptableObject per crew, weapon, vehicle, job and contact under `Assets/Data/Definitions`.

## First open

Open the folder in Unity Hub (Add project from disk) with Unity 6000.3.28f1. `ProjectBootstrap` and `GameBuilder` (Editor) build the URP assets, the database and the scenes; CI runs the same builders.

## CI

`.github/workflows/unity-ci.yml` runs EditMode and PlayMode tests, then builds Android (APK), WebGL, and a Linux dedicated server. It runs on every pull request and every push to main (about 40 minutes); a pull request merges only when tests and builds are green. It uses the UNITY_EMAIL and UNITY_PASSWORD secrets; see [docs/CI-LICENSE.md](docs/CI-LICENSE.md). The Menu captures job only takes screenshots and does not block a merge. Deploy Edgegap pushes the Linux server image for online rooms. `.github/workflows/prerelease.yml` publishes test builds (see Test builds above). How to run the server, and the full secret list, is in [docs/multiplayer-server.md](docs/multiplayer-server.md).

## Git LFS

Art, audio and video go through Git LFS (`.gitattributes`). Run `git lfs install` once before adding any model, texture or sound.
