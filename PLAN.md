# Street Empire Supercars and Luxury Vehicles Plan (2026-12-30)

## God Mode Size
Big (6 original 3D vehicle assets, real-game glass/lights pipeline fix in Blender, Sovereign Assets se-car finish, independent visual review on exported GLBs, orphan branch handoff).

## Existing Vehicle Inventory Checked
- main branch Assets/Art/Models/Cars/V2/ already has 25 vehicles: ambulance, armored-truck, city-bus, coupe, cruiser, dirt-bike, dump-truck, fire-engine, garbage-truck, hatchback, ice-cream-truck, limo, lowrider, luxury-sedan, minivan, pickup, police, school-bus, sedan-clean, sedan, semi-tractor, semi-trailer, sport-bike, suv, swat-van, taxi, tow-truck, van.
- Because luxury-sedan.glb and limo.glb already exist on main, both are skipped to avoid duplicates.
- /workspace/meshy/street-empire/wave1-vehicles/ has an unmerged raw veh-supercar-exotic.glb.

## Final 6-Car Lineup and Reference Images
All 6 clean studio reference images (no logos, no badges, no text) are saved in /workspace/meshy/street-empire/supercars-luxury-2026-12-30/refs/:
1. supercar-wedge (target length 4.55 m): mid-engine crimson wedge supercar.
2. supercar-gt (target length 4.70 m): long-hood sapphire blue grand tourer.
3. supercar-hyper (target length 4.65 m): pearl white track hypercar with roof scoop and large swan-neck rear wing.
4. luxury-suv (target length 5.15 m): obsidian black flagship full-size luxury SUV.
5. luxury-coupe (target length 4.95 m): champagne silver two-door luxury grand coupe.
6. luxury-convertible (target length 5.05 m): emerald green two-door luxury drophead convertible with open tan cabin.

## 5 Objective Pass/Fail Checks
1. Glass and light topology: On every exported GLB, windshield/side/rear glass and headlight/taillight lenses are separate clean low-poly mesh parts with dedicated materials (no jagged triangle stair-stepping or mosaic bleed), verified by close-up Blender renders.
2. Triangle budget and scale: Each exported GLB is 15,000 to 20,000 triangles and fits a 5.5 m curb spot at real-world meters (4.5 m to 5.2 m length), facing +Z with bottom at Y=0.
3. Wheel separation and naming: Four separate wheel nodes named wheel_fl, wheel_fr, wheel_rl, wheel_rr pivoting at their hubs.
4. Paint and texture hygiene: Paint is its own material/part or clean mask, tidy UV layout (no noisy mosaic), zero logos, badges, or readable text.
5. Handoff integrity: All 6 folders, renders, contact sheet, README, and SHA256SUMS pushed to orphan branch asset-handoff/supercars-luxury on matpcul-tech/StreetEmpireUnity with verified SHA-256 match and zero touches to main.

## Real-Game Glass and Lights Pipeline Fix
- Why old cars broke: Meshy bakes glass and lamp borders into a single triangulated body mesh with a mosaic UV atlas, so color edges tear along triangle diagonals.
- Real-game fix in Blender (/home/box/apps/blender-4.2.23-linux-x64/blender):
  1. Keep original clean painted body panels, wheel arches, and good details untouched.
  2. Cut or extract window openings and recessed headlight/taillight pockets along clean boundary loops; replace broken glass and lamp areas with smooth, low-poly separate sub-meshes (glass, headlight_lens, taillight_lens) with clean planar/box UVs and dedicated URP-friendly materials (dark blue-gray tinted glass roughness ~0.30-0.35; clear/amber headlight lenses; ruby red taillight lenses).
  3. Run Sovereign Assets (/workspace/sa-a642bef) se-car preset in Node for wheel splitting, validation, and finishing checks; document any steps handled in Blender vs se-car.

## Next Step (Requires Signed-In Browser on meshy.ai)
1. Upload each of the 6 refs in /workspace/meshy/street-empire/supercars-luxury-2026-12-30/refs/*.jpg to Meshy 7.1 Flagship Image-to-3D on meshy.ai (confirm any browser dialog), run free Remesh to ~17k-19k triangles with textures kept, download each GLB into /workspace/meshy/street-empire/supercars-luxury-2026-12-30/<car>/raw.glb, and record credits spent and remaining.
2. Run Blender glass/lights rebuild + wheel separation + Sovereign Assets se-car + multi-view and close-up renders + contact sheet + independent review pass.
3. Push to orphan branch asset-handoff/supercars-luxury with README and SHA256SUMS.
