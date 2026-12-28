# Sovereign Assets mesh integrity (buildings and vehicles)

Every Street Empire building and vehicle GLB runs this pass before it goes into the game.
The offline tool is `tools/sa_mesh_integrity.py`. Unity repeats the same glass rules at scene
build in `MeshIntegrityFix`, then `VehicleMeshFix` welds and lifts car glass.

## Steps by asset type

| Asset | Sovereign Assets steps |
|---|---|
| Buildings | Window pane check, hull fill of torn planar panes, outward faces, coherent pane UVs, uncompressed mesh save. No LODGroup, no static batching, no decimate inside 200 m. |
| Vehicles | Glass and lamp check, outward glass faces, small trim, marking and lamp hole fill, torn lamp and stripe UV snap, LOD1 keeps near glass, lights and marking. Mesh compression stays off. |
| Props and signs | Existing Unity prop finish. This pass does not rewrite prop meshes. |
| Characters | Existing Humanoid import rules. This pass does not rewrite character FBX files. |

## What the checks fail

- A planar window or glass pane covers less than 90 percent of its convex hull
- A glass shard longer than 8 cm
- More than 2 percent of building glass triangles face inward
- An atlas building pane whose UVs jump across the chart
- A pane with its picture stretched out of shape over more than 10 percent of the glass (added Dec 28)

## Clinic and ambulance (this run)

The white clinic (`civic-clinic`) had torn `windows_lit` panes (hull cover 0.82) and window UVs
scattered across the shared atlas, which read as jagged black triangles on the lit window.
The ambulance roof only runs back from about z 1.27 m. The EMS blocks were placed at 36 percent
of the collider length toward the nose, so they floated over the windshield. LOD1 had also cut
the red `marking` stripe from 212 triangles to 63.

Repair: fill the clinic panes, face the glass out, keep ambulance marking on LOD1, and seat the
siren blocks on the box roof behind the cab.

## Dec 28: what this pass got wrong

The Dec 27 repair gave each corner of a rebuilt pane the UV of the nearest torn point. Those points sit on unrelated
spots of the atlas, so wall paint was stretched over the clinic's glass in shards, and the check passed the file because
every point was near the pane's median. A rebuilt pane now takes one glass texel, and the check fails stretched panes.
The scene build also puts no picture on the glass of the wave A and B buildings. The clinic's panes, door strip and sign
were redone by `tools/clinic_front.py`.

## Commands

```
python3 tools/sa_mesh_integrity.py check Assets/Art/Models/Buildings Assets/Art/Models/Cars/V2
python3 tools/sa_mesh_integrity.py repair Assets/Art/Models/Buildings Assets/Art/Models/Cars/V2
python3 tools/sa_keep_lod_panes.py Assets/Art/Models/Cars/V2/ambulance.glb Assets/Art/Models/Cars/V2/LOD1/ambulance.glb
```
