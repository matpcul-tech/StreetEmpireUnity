# Bus dressing

How the school bus and the city bus are rebuilt from the sculpted originals (kept in git history, commit 815fb7b).

1. `python3 tools/bus/school.py <body map in> <body map out> <spec.json>` (or `city.py`): paints colour swatches and
   lettering into free space of the body's colour map and writes the list of flat quads to lay on the model.
2. `node tools/flat_glass.mjs`: the side windows, both with `CAP=1` (school: `RAISE=0.34`, pane 0.72 with the map;
   city: `NORAIL=1 HEADER=0.10 SILL=0.12 PAINT_UV=<black swatch>`, pane 1.45, from the original white map), then the ends (`ENDS=-`: both buses' rears are at -z).
3. School bus only: `ONE_SIDE=1 node tools/bus_stop_sign.mjs`.
4. `node tools/bus_dress.mjs in.glb out.glb spec.json`.

Run each for the near model and for `LOD1/`. The tools need `@gltf-transform/core`, `@gltf-transform/extensions`,
`meshoptimizer` and `sharp`.
