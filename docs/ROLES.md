# Roles: every job feeds another job

Matt, Dec 16, 2026: StreetEmpire is a GTA-style city where you pick your job: gang (by color), patrol officer, detective, SWAT, EMS, mechanic, bus or cab driver. Each job has to look like real work and still be fun, and it is fun when what one player does becomes another player's work. Full write-up with sources: the "StreetEmpire role design" doc.

Read this before changing a shift. New work for a role should come from an incident, not from a marker at a fixed offset.

## The rule

One thing that happens in the city (a fight, a robbery, a car taken, a crash) is an **incident**. It calls every role it touches. Each role works its own part at the same spot.

| Incident | Calls |
| --- | --- |
| Fight or knockout | Detective, then SWAT once the scene is worked, EMS when someone is down |
| Robbery | Detective, SWAT, EMS when someone is down |
| Car taken (carjack) | Detective, SWAT |
| Crash (a car hit hard enough to be a wreck) | Detective, SWAT, mechanic, EMS when someone is down |

Code: `Sim/Jobs/Incidents.cs` (board, kinds, scene setup, scene work), `Runtime/Game/IncidentFeed.cs` (where the city reports), `Runtime/Game/CrimeScene.cs` (tape, evidence tents, victim, witnesses).

When no player is in a role, AI does it, so a room with one player still works. Calls from real players come before AI calls.

## Each role

| Role | Steady loop (solo cash) | Calls it gets | Work it hands off |
| --- | --- | --- | --- |
| Gang | Corner sales, Unc's jobs, turf | Crew backup, rival crews on turf | Stolen cars to the chop shop; fights to EMS; crimes to cops |
| Patrol officer (new) | Beat, traffic stops | Crimes in progress, crashes | Scenes to detectives; wrecks to mechanics; hurt people to EMS |
| Detective | Cold cases | Fresh scenes from incidents | Warrants to SWAT |
| SWAT | Standoffs (a rival crew holed up on its block) | Warrants from worked scenes | Arrests |
| EMS | Hospital shift | Downed players and NPCs | Patients to bus or cab |
| Mechanic | Repairs, resprays | Tow a wreck, roadside, impound, chop shop drop | Parts to the black market |
| Bus / cab | Routes, fares | Player rides, released prisoners, witnesses | People to the work |

### Mechanic

Two businesses in one garage. Legit: repairs, resprays, tow and roadside calls from crashes, police impounds. Chop shop: a gang player drops a stolen car, the mechanic strips doors, hood, trunk and wheels in a short timed game, parts sell for dirty cash and the gang gets a cut. Contracts ("a blue hatchback by tonight") any gang player can fill. Hot cars raise the garage's heat; high heat brings a raid.

## Build order

1. **Incidents** and the detective and SWAT scene (done in this step: tape, victim, 2 or 3 witnesses with different stories, 3 pieces of evidence, each worked by holding Use).
2. **Mechanic**: tow and roadside calls from crash incidents, then the chop shop.
3. **Patrol officer** role.
4. **Warrants**: a worked scene names a crew, SWAT raids that crew's real spot.
5. **EMS**: downed players wait for a medic. Medic and EMS become one role.
6. **Gang colors**: rival crews, timed turf wars.
7. **Bus and cab**: player fares and rides that end at incidents.

Online: the room server keeps the incident list (NetworkWorldBridge.Incidents). Every report, close and secure goes to it, and every phone takes its list, so a crash on one phone is a call on every phone. Incidents are matched by kind and place (within 14 m), and the seed travels with them so every phone stages the same scene.

Dec 18, 2026: SWAT no longer works scenes; the detective does, and a worked scene is SWAT's warrant (Incident.Worked, shared in the room). Medic stays retired: EMS is the medic.

Dec 21, 2026: EMS calls are real work (Sim/Jobs/Trauma.cs). Each patient's condition drains from the moment the call comes in. The injury picks the treatment on the Use button: bleeding (hold pressure, tap to wrap), not breathing (CPR taps on the beat, then hold for breaths), broken leg (hold to splint, hold steady to lift, let go and you drop him), unconscious (hold to check vitals, tap when the right fix shows). Then load him into any vehicle and drive to the clinic; crashes cost him. The clinic pays by condition (JobPay.Transport). Next: the ambulance rig, multi-patient scenes, hot scenes, ranks.

Dec 21, 2026 (later): the EMS rig. A call that comes in with no rig close spawns an ambulance parked on a street near you (VehicleBuilder.BuildAmbulanceTemplate). Driving it to a call or to the clinic runs its roof lights (red and white, EmergencyLights), and traffic within 28 m pulls to the curb and waits (JobCar.Lights). Any vehicle still works for the clinic run. No siren sound yet: the project has no audio clips for it.

Dec 21, 2026: hot scenes and triage. Every third EMS call has two or three hurt (TraumaScene); every clock runs, the beam points at the worst off. A fight call is hot (HotScene): two of the crew are still there. Wait back for the police (25 s, or sooner when a patrol player secures the incident, which goes on the room's board), knock them down yourself, or go in hot and treat under fire for +$25.

Dec 21, 2026: EMS ranks (EmsRank). EMT to Paramedic after 8 patients delivered to the clinic (kept on the phone). A paramedic gets cardiac arrest calls (hold to charge the paddles, shock only when the monitor shows VF, twice) and 20 percent more from the clinic.

Dec 22, 2026: trouble on the bus (BusTrouble). At every fourth stop from the third, a rider starts a fight at the door and the bus does not leave until it is dealt with. Get out, get to him, hold Use to put him off ($15). Leave it 20 s and it spills over: two riders hurt (their fares gone), and a fight goes on the room's board for patrol and EMS.

Dec 23, 2026: mechanic tow calls (Sim/Jobs/Tow.cs). After the first repair, every other job is a car broken down out in town. A tow truck is parked near you (VehicleBuilder.BuildTowTemplate); any vehicle tows. Get out by the car and hold Use to hook it, drive it to the garage and it drops in the bay. The tow pays by distance ($15 plus $2 per 10 m, up to $75), then it is a repair like any other.

Dec 23, 2026: mechanic faults (Sim/Jobs/Faults.cs). After the first repair of a shift, a repair is a real fault: hold to run the diagnostic, then fix it its way. A flat: tap to break the lugs, hold to fit the spare. A dead battery: hold to clamp the cables, tap to crank on the CRANK window (off it floods). Overheating: hold to pour coolant, let go with the gauge in the green (past full it spills). A clean job (no mistakes) adds $10 (CleanFix). The first repair of a shift stays the tap-and-hold repair.

Dec 23, 2026: cab passengers (CabMood, CabRating). Fares come in turn as hurry (beat the clock shown on the meter for the tip), calm (every bump costs two stars), errand (a stop on the way, wait for them while the meter runs) and normal. Each drop is rated 1 to 5 stars; the driver's rating is kept on the phone. Under 3.5 after three rides dispatch makes you wait for fares; 4.8 and up after five rides brings premium fares across town (a longer meter).

Dec 24, 2026: traffic stops as police work (PlateCheck). At the window of a driver who is not running, hold to run the plate; what comes back decides the right call: clean (warning, $10), expired license (ticket), warrant (arrest) or contraband (search the car, a hold, then the seizure pays $30 on top of the arrest). The calls cycle on the prompt; tap the right one. A wrong call ends the stop with nothing: a clean driver you search files a complaint, a wanted one you wave off drives away. One stop in four the driver still runs, as before.

Dec 24, 2026: the detective names the crew (Accusation). One piece of evidence at every scene carries a crew tag; the witnesses mostly agree, one may not. Once the scene is worked the crews cycle on the prompt: tap the one the tag and most witnesses point to. Right: case closed (+$25, verb Solved) and the warrant goes to SWAT. Wrong: the case goes cold, no warrant.

Dec 25, 2026: SWAT breaches (Breach). A raid starts at the door: stack up, hold to set the breaching charge, back off for the two-second fuse (too close and the blast hurts). Every other raid has a hostage inside on a 45 s clock: get to them and hold to lead them out (+$30, verb Rescue) before the crew drags them off the back. The raid is done when the crew is cuffed and the hostage is out or gone.

Dec 26, 2026: street races, a crew side gig (StreetRace). Every third side-gig offer while driving is a rival crew throwing down a time instead of a Ryde fare. Stop at the start line, count down from three, hit four checkpoints at real places in order under their time (the straight course at 15 m/s plus 6 s). Winning pays $60 (verb RaceWin).

Dec 27, 2026: the chop shop as a job and a cinematic. Three drops in four are boost orders, starting with the first (Dec 27 playtest: a car was already sitting at the bay when the shift began, so the steal never happened); every fourth an NPC crew drops one off, and the prompt says so. A boost order: a buyer wants a model, there is one parked in town, the mechanic steals it and drives it to the shop door. Any car he drives up to the door and stops goes in to be stripped; an ordered one pays $25 more (BoostOrder). Inside is the shop in 3D (ChopRoom, from the playtest ask for "an in-game play version that shows the mechanic character in the chop shop cutting the car down"): the car he brought rolls in and goes up on jacks, the mechanic in the body he wears walks round it on the stick with a grinder, and Use cuts the part he is at or walks him to the next one. The parts are cut out of the real car mesh (CarCut: doors, hood, wheels, shell), a cut glows along the edge as it runs (3.2 s a part), and a freed part goes to the wall. The camera ends on the shell. The room sits 45 m under the street and the player's own body stays at the shop door in town. Beside a hot car at the door, Use rolls it in and never puts him in the driver seat (the bug from the Dec 27 playtest). Towed cars now go to the fix bay, the first garage, not the chop bay.

## Job scenes (Dec 27)

Matthew: "I like the cinematic I want that for every job." The mechanic's is the chop shop (ChopRoom). Every other job plays its big moment on a small 3D set under the town (JobStage, StageActor), with the player in the body he wears and the real patient, fare or suspect across from him. The scene only shows the work: the rules, clocks and pay are the same as before.

| Job | Scene | When |
| --- | --- | --- |
| EMS | The back of the rig: pressure, bandage, CPR on the beat, splint, paddles, the right fix | Treating a patient (not while a hot scene is still hot) |
| Patrol | At the driver's window, lights behind: plate, call, search | On foot at a stopped car |
| Cab | The cabin from the dash: the fare gets in, and pays at the end | Pickup and drop, in the cab |
| Bus | The front of the bus: riders come up, pay and sit; a rowdy one goes out the door | At a stop with riders; trouble at the door |
| Detective | The interview room, three crews on the board | Naming the crew |
| SWAT | Stacked at the door: set the charge, tap Use for cover, the blast | The breach |
| Crew | Ryde: the cabin of his own car. The back room: the money for a hot car | Pickup and drop; selling at the chop bay |

Use does the same work as before. Pushing the stick steps away from a scene that can be left. A finished scene stays up a moment and the shift waits for it; a tap on Use skips that.

Dec 27, from the phone ("Everything I pull up he is in the wall"): people for EMS, cab, Ryde and bus stood 10.6 m from the street's center line, inside the building fronts. StreetSpot puts them in the middle of the sidewalk (8.1 m), slid along it until the spot is clear, and the car's spot moves with them. A fallen body is no longer lifted more than 0.6 m onto whatever is over it. The drive to a patient never takes him under 40 percent, and the fixes for an unconscious one change every 2 seconds (was 1.4).

Same day, next build ("still floating", "it kept half starting and pulling right back out", "never placed in the vehicle"): a fallen body is laid down by its bones, not by its padded skin bounds, which held it 0.8 m up. A scene only reads the stick as stepping away after the stick has been let go since it opened (StepAway), and Use brings him back in. Once the last patient is stable in the scene, he is in the rig, which is at the curb: get in and drive.

Dec 28, 2026: the tow call, the way there, and the breakdowns. (1) In the playtest Use put the mechanic in the broken-down car on the hook, not the truck, and the game towed that car behind itself, backwards and very fast. A car on the hook can no longer be driven, Use picks the truck when it is in reach, and only the tow truck tows. The truck has to be within 18 m to hook up, letting go of the hold keeps the work done, the prompts stay up until the step is done, and the car drops when the truck stops in the bay. (2) Gold chevrons on the road lead to the current goal (RouteLine, over the streets by StreetRoute), with a beam of light on it, the same way on the radar, and a marker near twice the size. A job that is only on offer keeps just the marker. (3) Breakdowns play on the real car (JobStageRoad): hood up on its hinge over an engine, booster cables, coolant with the level in a tank, a flat changed lug by lug, and the chains and lift for a tow. The first quick repair of a shift has its scene too.

Dec 28, 2026, later: the way to a job is on the map only. The gold line on the road, the beam and the floating yellow marker are gone (JobRoute).

Jan 1, 2027: The Badge. New Game asks which side: THE STREET (Unc's 19 jobs, as before) or THE BADGE, an eight chapter police story (Sim/Jobs/BadgeFile.cs, Runtime/Game/BadgeStory.cs): two on patrol, two as a detective, two with SWAT, then one more of each. A chapter is the work those shifts already do with a reason and a count; each paid job counts, a card briefs and closes each chapter, and a change of unit loads the city again in that uniform. Both sides end now (StoryEnding). The patrol officer has his own police car with roof lights (ShiftDirector.EnsureCruiser); he used to borrow a parked one. Until the Meshy awards are judged the police side has no beating and no guns (Matthew, Jan 1): in a raid the blast leaves one on the floor to cuff and one runs, and a lookout at a scene runs instead of swinging.

Jan 2, 2027: the crew accusation is gone. A case is three named people out of the crews (Sim/Jobs/CaseTalk.cs, Suspects). What happened is decided first: every pair of the three shares one fact about the night (place, shoes, car), and the scene tells the two facts the right one shares, so each clue clears one person and none names anybody alone. The clues go in the notebook (Runtime/Game/CaseDesk.cs). The detective brings one in and answers four things they say with Truth, Doubt or Accuse, with no clock; Accuse wants the clue that proves it. Right: a reason, then arrest (cuffs, and the detective serves the warrant with SWAT), make it right, or informant. Wrong: that crew is sore, and a new piece of evidence has to be found. Three misses and it goes cold.
