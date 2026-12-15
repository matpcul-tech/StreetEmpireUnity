# Mechanic standard

Matthew likes how the Mechanic is built and how he moves. Playing that body is what cleared the earlier complaints about character movement and look. This note compares him with the other playable bodies and says how to bring the rest up to that standard.

The looks stay. All 16 playable bodies stay. The default crew body stays the one the scene already builds. Only rig, animation, and movement setup may change.

## What could be played

This machine does not have Unity, so the game was not run in the editor or as a Linux or WebGL build. There are no side by side clips. The comparison is from the FBX files and from the code that builds the player.

## What is already the same

Every body the player wears is parented onto the same player root (`RoleWear`). That root owns the movement.

| Piece | Mechanic | Detective A (`det-m-1`) | A crew body (`player.fbx`) | The other 15 role bodies |
| --- | --- | --- | --- | --- |
| Animator controller | `Assets/Art/Animations/Player.controller` | same | same | same |
| Clips | CC0 in-place idle, walk, jog, sprint, jump, punch, hit, fall | same | same | same |
| Root motion | off | off | off | off |
| Capsule | player capsule, height 1.8, radius 0.32, center y 0.92 | same, because the mesh is swapped onto that root | same | same while worn |
| Camera | one follow camera on the player root | same | same | same |
| Lean correction | `UprightBody` on the player, after the animator | same | same | same |
| Speeds | walk 1.8, jog 5, sprint 9, turn 720 deg/s, jump 1.1 m | same | same | same |

Nothing in the controller, the capsule, or the camera is special to the Mechanic. Copying those from him onto the others would not change anything. They already use his setup.

## What is different

The difference is the mesh and the humanoid avatar Unity builds from that mesh.

Counts below are read from the FBX. Vertex counts are the vertex array length divided by 3. Bone counts are the distinct `mixamorig:` names in the file. Rest-pose lean (hips to neck) needs the imported avatar in the editor, so it is not measured here.

| Body | Bones | Vertices | Height target in `GameBuilder` |
| --- | --- | --- | --- |
| `mech-m-1` | 52 | 10868 | 1.78 m |
| `det-m-1` | 52 | 10799 | 1.80 m |
| `det-f-1` | 52 | 11141 | 1.68 m |
| `ems-m-1` | 52 | 10887 | 1.80 m |
| `swat-m-1` | 52 | 11813 | 1.82 m |
| `swat-m-2` | 34 | (shorter hand rig) | 1.80 m |
| `bus-m-1` | 52 | 11054 | 1.80 m |
| `cab-m-1` | 52 | 10449 | 1.80 m |
| `cop-rp-m-1` | 52 | 11121 | 1.80 m |
| `vendor-m-1` | 52 | 10632 | 1.72 m |
| `office-f-1` | 52 | 10599 | 1.68 m |
| `elder-f-1` | 52 | 10738 | 1.60 m |
| `player.fbx` (default crew) | 65 | 15620 | file height, not rescaled |

The 52-bone set is the Mixamo body plus three finger bones per finger, and it has no fingertip end bones and no `HeadTop_End`. The default crew file adds those end bones (65 names). `swat-m-2` is the short one: 34 bones, thumbs and middle fingers only. The import test already allows that, because the shared clips do not need the missing fingers.

Mesh density is not the gap. The Mechanic, Detective A, and the other role bodies are all about 10,400 to 11,800 vertices. The default crew mesh is the denser one, and it is the one that felt worse.

Humanoid retargeting treats each file's rest pose as straight. The shared clips were authored in place with root motion locked. A rest pose that is already close to a straight Mixamo stance takes those clips cleanly. A rest pose that leans (the ped notes in `NpcBody` put other Meshy bodies at about 8 to 11 degrees, hips to neck) comes out hunched, and `UprightBody` then has to unwind the spine after the fact. That unwind is the same for every worn body. It looks right when the bind pose was already close, and it looks stiff when the shoulders, arms, or head were bound in a different pose.

That is the Mechanic's advantage: the same controller on a 52-bone Mixamo body whose bind pose agrees with the clips. Not a private animation set, not a different capsule, and not a different camera.

## Plan

Do this in the editor, one body at a time, against the Mechanic as the reference. Do not change textures, materials, or the mesh silhouette. Do not change who the default character is.

1. Measure `GameBuilder.RestLean` on `mech-m-1` in the bind pose, then on idle and on walk. Write the three numbers here. That band is the target.
2. Measure the same three numbers for the other 15 playable bodies and for `player.fbx`.
3. For any body outside the Mechanic's band, straighten the spine in the source bind pose and reimport. Humanoid, `CreateFromThisModel`, scale 1, file scale on. Do not rescale the mesh to 1.78. Each body keeps its height target (women 1.68, elder 1.60, vendor 1.72, Mechanic 1.78, and the rest as listed above).
4. Keep the bone map the Mechanic already has: the 52 Mixamo names, body plus fingers, no end bones. `swat-m-2` stays on the bones it actually has. Do not add finger bones it does not have, and do not point the reduced streetwear hand chains (`Bone_012` and the rest) at finger slots. Those four files already have an explicit body map in `ModelImportRules`.
5. Leave `Player.controller`, root motion off, and the in-place clip locks as they are. Do not give any body its own controller.
6. Leave the player capsule and the follow camera on the root. Do not add a per-character camera offset.
7. After each reimport, wear that body and the Mechanic and compare walk, sprint, turn, jump, hit, and getting into and out of a car. The Mechanic is the picture of done.

## What this build changed

No character file, avatar, scale, capsule, camera, or material was changed. The shared movement setup is already the Mechanic's setup, and copying his avatar onto the other meshes would break their skin. The steps above need the editor.
