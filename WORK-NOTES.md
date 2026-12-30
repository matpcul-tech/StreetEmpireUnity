# Supercars and luxury cars progress (2026-12-30)

## What works so far
- Raw models checked from every side (rawviews/, ortho/, albedo/). All six match their refs.
- prep.py: imports raw.glb, scales to target length, puts bottom at 0, turns the car so the front faces glTF +Z. Output prep/<car>.glb. Front of the raw models is Blender -X, so the turn is +90 degrees about Z.
- Wheel split for supercar-wedge and supercar-hyper (rear wheels were fused to the body): wsplit.py grows the wheel from the hub inside a radius and returns painted body faces to the body. Output prep/<car>_split.glb. The other four cars already have four separate wheels.
- reorder.py: Blender writes the normal map as image 0, and Sovereign Assets takes image 0 as the base color. reorder.py moves the base color to image 0. Output sain/<car>.glb.
- Sovereign Assets se-car (sa_car.mjs, engine copy in sa-engine/ with node_modules from se-char-audit) run on sain/<car>.glb with frontConfirmed and the target length. Output sa/<car>.glb plus verdict.
  - supercar-gt, supercar-hyper, luxury-suv, luxury-convertible: READY.
  - supercar-wedge, luxury-coupe: NOT READY, only "Wheel cut edge" failed (Paired: no). Wheels are split and named.
  - Steps applied: turn X onto Z (raw only), scale to length, center, ground, weld, split four wheel islands and name wheel_fl/fr/rl/rr with hub pivots and kitWheel, wheel cylinder cut, resize textures to 1024, window mask on emissive with kitMask, complete mask, even glass, tail lamp check.
  - se-car drops the normal and metal/roughness maps and keeps base color plus mask.
  - se-car names wheel_fl on negative X. luxury-sedan on main has wheel_fl on positive X (left side when facing +Z). Swap names at the end if confirmed.
- Glass detection test: gcol/ renders faces darker than 0.22 and neutral in green.

## Left
- Glass and light parts as separate clean low-poly meshes with own materials, per car.
- Convertible plate text removal.
- Final GLB, renders, close-ups per car folder.
- Contact sheet, independent review, push asset-handoff/supercars-luxury, verify.

## Glass method
- panes.py builds separate overlay panes from a JSON polygon spec (raycast onto the body, offset outward, triangulate). Materials glass, headlight_lens, taillight_lens.
- matte.py sets glass to dark, roughness 0.62, low specular, so it renders dark instead of reflecting the studio white.
- close2.py renders tq, side, front, rear and glass/light close-ups.
- supercar-wedge glass tries: wedge2.glb (windshield spilled onto the cowl, rear pane landed on the deck), wedge3.glb / wedge3m.glb (third try, better). Windshield is mostly clean with small notches at the lower corners. Side glass is dark but red streaks remain on the A-pillar and roof rail, and the front of the side pane is uneven. Rear pane covers the upper rear glass; the lower rear glass is still the original blocky texture. Lights not separated yet. Headlights look clean; taillight bars are mostly clean.

## Per car
- supercar-wedge: LANDED in /workspace/meshy/street-empire/supercars-luxury-2026-12-30/supercar-wedge/supercar-wedge.glb plus front.png, tq.png, side.png, rear.png, glass_wind.png, glass_side.png, lights_front.png, lights_rear.png. Source glass/wedge3m.glb, wheel names swapped to match luxury-sedan (wheel_fl on +X), side glass names swapped so glass_side_l is +X. 19570 tris, length 4.55 m, faces +Z. Glass is separate parts but not fully clean: windshield mostly clean with small notches at the lower corners; side glass dark with red streaks on the A-pillar and roof rail and an uneven front edge; rear pane covers only the upper rear glass, lower rear glass is the original blocky texture. A fourth rear extension (wedge4) stuck out over the deck and was discarded. Headlights and taillights kept as original body geometry because they look clean; they are not separate lens parts. se-car wheel cut edge check failed (Paired: no).
- supercar-gt: se-car done, glass/lights not started.
- supercar-hyper: se-car done, glass/lights not started.
- luxury-suv: se-car done, glass/lights not started.
- luxury-coupe: se-car done, glass/lights not started.
- luxury-convertible: se-car done, glass/lights not started.
