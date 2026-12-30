# Street Empire supercars and luxury cars (work in progress, Dec 30, 2026)

Six original cars with no real brands. They are not finished. This branch hands them to Claude for the rest of the cleanup.

Each folder in cars/ has:
- <car>-meshy-raw.glb: the original Meshy 7.5 Flagship model, remeshed to 18,000 triangles, with base color, normal, and metal/roughness textures.
- <car>-current.glb: the latest processed version. It is scaled to real length, sits on the ground, faces +Z, and has wheels split and named wheel_fl, wheel_fr, wheel_rl, wheel_rr with hub pivots. Sovereign Assets se-car has been run on it, which drops the normal and metal/roughness maps and keeps base color plus a window mask.
- reference.jpg: the design reference.
- PNG renders where they exist.

Status per car:
- supercar-wedge (red, 4.55 m): furthest along. It has separate glass parts, but the renders still show jagged dark and red triangle shards around the front wheel arch, the door behind it, the side intake, and across the roof and A-pillar. The lower rear glass still uses the original texture. Headlights and taillights are original body geometry, not separate lenses. The Sovereign Assets wheel cut edge check fails.
- supercar-gt (blue, 4.70 m): glass work started, renders included. Not reviewed.
- supercar-hyper (white, 4.65 m): Sovereign Assets READY. Glass and lights not started.
- luxury-suv (black, 5.15 m): Sovereign Assets READY. Glass and lights not started.
- luxury-coupe (silver, 4.95 m): the Sovereign Assets wheel cut edge check fails. Glass and lights not started.
- luxury-convertible (green, 5.05 m): Sovereign Assets READY. Glass and lights not started. The plate text still needs removing.

Still to do: find and fix the cause of the triangle shards (likely texture bleed at UV seams after the 1024 resize, or faces pointing at the wrong UV island). Build glass and headlight and taillight lenses as separate clean low-poly parts with their own materials. Fix the wheel cut edges. Then do the final renders and one review.

Rules: cars should be 15k to 20k triangles and under 5.5 m long. Paint goes on its own part or behind a mask. No logos or baked-in text. Keep the original parts that already look right.

See WORK-NOTES.md and PLAN.md for details and the scripts used. Meshy spend was 210 credits.
