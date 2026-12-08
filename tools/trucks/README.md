# Truck patches

Specs for `tools/bus_dress.mjs`, run on the finished near and far models:

    node bus_dress.mjs garbage-truck.glb out.glb trucks/garbage-truck.json

- `garbage-truck.json`: the glass tool had sheeted the whole upper cab, the gap behind it and a wedge of the
  hopper in glass. This drops every pane behind the cab and lays a painted cab back, rear post, door skin,
  header and front pillar on each side, a hopper front wall and the two hopper side fills.
- Minivan: `minivan-drop.json` (bus_dress) drops the side shards and the patchwork tailgate glass from the original
  model; `minivan_panes.py` then writes the pane spec for `pane.mjs` from a dump of that model: a rear side pane that
  lies on the skin point by point and two even tailgate panes. Run it for the near and the far model each. The first
  try, flat leaning panes, stood proud of the body and read as black boards in the game (phone, build 622753b).
- The fire engine's and ice cream truck's far models took their body parts from the near ones with
  `tools/lod_part_from_near.mjs` (the simplifier had torn holes in them).
