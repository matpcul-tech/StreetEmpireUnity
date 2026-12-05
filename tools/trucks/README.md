# Truck patches

Specs for `tools/bus_dress.mjs`, run on the finished near and far models:

    node bus_dress.mjs garbage-truck.glb out.glb trucks/garbage-truck.json

- `garbage-truck.json`: the glass tool had sheeted the whole upper cab, the gap behind it and a wedge of the
  hopper in glass. This drops every pane behind the cab and lays a painted cab back, rear post, door skin,
  header and front pillar on each side, a hopper front wall and the two hopper side fills.
