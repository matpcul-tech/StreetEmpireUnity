# Art credits

| File | Source |
| --- | --- |
| Models/Buildings/*.glb | Original Street Empire town buildings made for this project (matpcul-tech/StreetEmpire public/models/kit/buildings). Not third-party downloads. M5: apt-01, apt-02, house-02 and house-03 replaced with the fixed versions from the Eastside buildings v2 pass (existing-fixed), same names. house-01 stays the original (the fixed one had faceted normals) with metallic set to 0. Far LODs made with tools/decimate_far.py, textures extracted with tools/extract_building_textures.mjs. |
| Models/Buildings/ (M5 new: store-bodega, store-laundromat, store-barber, store-pawn, store-takeout, shop-auto-garage, shop-gas-station, civic-church, house-rowhouse-pair, house-wood-duplex, house-shotgun, house-boarded, apt-mixed-use, apt-motel-style) | Eastside buildings v2, Meshy generations made for this project (about 58k triangles, 1024 textures, metallic 0, front +Z). Not third-party downloads. |
| Models/Cars/sedan.glb | Street Empire kit sedan (public/models/kit/cars/sedan-v11.glb). |

Converted for Unity glTFast with tools/convert_glb.mjs: meshopt decoded, dequantized, WebP textures re-encoded as JPEG (PNG where there is alpha).
| Models/Characters/Player/player.fbx and textures | Street Empire player v2 character (Meshy generation made earlier for this project, Mixamo rig). Converted from GLB to FBX in Blender (tools/glb_to_fbx.py) and set to a T-pose rest (tools/tpose_fbx.py) so Unity Humanoid retargets cleanly. |
| Animations/ual-clips.fbx | Universal Animation Library by Quaternius, CC0 (public domain). Idle, walk, jog, sprint and jump clips, plus (M5) Punch_Jab, Punch_Cross, Hit_Chest and Death01 for punches, flinches and knockdowns. |
| Models/Characters/Unc/unc.fbx and textures | Street Empire Unc v2 (Meshy generation made earlier for this project, character-v2-2026-11-13 sovereign run, Mixamo rig). Same Blender conversion as the player (tools/convert_character.sh). |
| Models/Characters/Cops/cop-m-1.fbx, cop-m-2.fbx and textures | Street Empire police roster cop-m-1 (1.82 m) and cop-m-2 (1.76 m, gray hair), Meshy generations made earlier for this project. Same conversion. |
| Models/Characters/Peds/*.fbx and textures | Street Empire pedestrian roster, 29 rigged T-pose models, Meshy generations made for this project. Same conversion. Locals: ped-m-1, ped-m-2, ped-m-3, ped-m-4, ped-m-5, ped-f-1, ped-f-2, ped-f-3, ped-f-4, ped-f-5. Streetwear: ped-rp-m-1, ped-rp-m-2, ped-rp-m-3, ped-rp-m-4, ped-rp-f-1, ped-rp-f-2, ped-rp-f-3, ped-rp-f-4. City crowd: elder-f-1, office-f-1, vendor-m-1, mech-m-1, ems-m-1. Extra civilians: ems-f-1, const-m-1, ped-m-6, ped-f-6, ped-m-7, ped-f-7. |
| Models/Characters/Peds/ems-f-1, const-m-1, ped-m-6, ped-f-6, ped-m-7, ped-f-7 (.fbx and textures) | Extra civilians, December 21, 2026: Meshy Ultra generations made for this project and finished in Sovereign Assets (15,000 triangles, 52 Mixamo bones, 1.80 m T pose). ems-f-1 is the woman paramedic and joins ems-m-1 as an EMS body. const-m-1 is the hi-vis construction worker. Textures re-encoded as baseline RGB JPEG at 1024, the same as the December 13 city role characters. UI/RolePortraits/ems-f-1.png is rendered by tools/render_role_portraits.py on the EMS card. |
| Models/Characters/Peds/barber-m-1, courier-m-1, elder-m-1, firefighter-m-1, firefighter-f-1, guard-m-1, mech-f-1; Named/boss-chopshop, contact-bondsman, contact-harbor; Crews/orange-rp-m-3, locals-m-3 (.fbx and textures) | Wave 1 characters, December 28, 2026: Meshy generations made for this project, converted from their rigged FBX by tools/convert_character.sh (12,000 triangles, 52 Mixamo bones). Textures are baseline RGB JPEG at 1024. |
| Models/Characters/Peds/office-m-1, ped-artist-f-1, ped-biker-m-1, ped-business-m-2, ped-commuter-m-1, ped-elder-f-1, ped-jogger-f-1, ped-jogger-m-1, ped-man-casual-1, ped-nightlife-f-1, ped-nightlife-m-1, ped-skater-f-1, ped-skater-m-1, ped-tourist-m-1, ped-woman-casual-1, ped-woman-office-1, worker-barista-f-1, worker-chef-m-1, worker-construction-m-1, worker-dock-m-1, worker-nurse-f-1, worker-paramedic-f-1; Crews/blues-m-4, golds-f-3, reds-m-4 (.fbx and textures) | Wave 2 characters, December 28, 2026: Meshy generations made for this project, converted from their rigged FBX by tools/convert_character.sh (12,000 triangles). golds-f-3 came without toe bones, so its two toe bones were added and weighted from the feet. Textures are baseline RGB JPEG at 1024. |
| Models/Characters/Peds/ped-elder-m-2, ped-delivery-f-1, ped-elder-f-2, ped-gym-m-1, ped-hiphop-m-1, ped-mechanic-m-2, ped-punk-f-1, ped-shopper-f-1, ped-streetwear-m-1, ped-student-f-1, ped-student-m-1, ped-suit-f-1, ped-teen-f-1, ped-teen-m-1, worker-janitor-m-1, worker-postal-m-1, worker-security-f-1, worker-vendor-f-1, worker-waitress-f-1, worker-warehouse-m-1; Crews/blues-f-3, golds-m-4, reds-f-3 (.fbx and textures) | Wave 3 characters, December 28, 2026: Meshy generations made for this project, converted from their rigged FBX by tools/convert_character.sh (12,000 triangles). The Wave 3 Red Kings woman was delivered as reds-f-2, so she is saved as reds-f-3. Textures are baseline RGB JPEG at 1024. |
| Models/Cars/police.glb | Street Empire kit police cruiser (public/models/kit/cars/police-v7.glb, made from the Meshy police-01 model). Converted with tools/convert_glb.mjs. |
| Models/Cars/sedan_paint_6a2420.jpg | The sedan atlas repainted deep red by tools/paint_car.mjs, the same rule kit.js uses for car paint. |
| Textures/Cars/police_* | Extracted from Models/Cars/police.glb by tools/extract_car_textures.mjs (metallic-roughness rewritten for URP) so Unity compresses them. |

## Eastside build-out (November 2026)

Every prop below was finished, exported and checked in Sovereign Asset (/asset.html in Sovereign-draft, "game" preset, keep format, ground and center, Fix normals) before it came into Unity. The finished files are Models/Props/*.glb; the Sovereign Asset reports and verdicts are in docs/sovereign-assets/props. Textures were pulled out of the finished files by tools/extract_prop_textures.mjs (Textures/Props, with manifest.json) so Unity compresses them.

| File | Source |
| --- | --- |
| Models/Props/hydrant.glb, hydrant-aged.glb | Poly Haven "Fire Hydrant" (fire_hydrant), CC0 1.0 (public domain). polyhaven.com/a/fire_hydrant |
| Models/Props/bench.glb | Poly Haven "Painted Wooden Bench" (painted_wooden_bench), CC0 1.0 |
| Models/Props/trash-can.glb, trash-can-rust.glb | Poly Haven "Metal Trash Can" (metal_trash_can, plain and rust variants), CC0 1.0 |
| Models/Props/street-lamp-1.glb | Poly Haven "Street Lamp 01" (street_lamp_01), CC0 1.0 |
| Models/Props/utility-box-1.glb, utility-box-2.glb | Poly Haven "Utility Box 01" and "Utility Box 02", CC0 1.0 |
| Models/Props/manhole.glb | Poly Haven "Water Manhole Cover" (water_manhole_cover), CC0 1.0 |
| Models/Props/trashbag.glb | Poly Haven "Trash Bag" (trashbag), CC0 1.0 |
| Models/Props/barrel.glb | Poly Haven "Barrel 03" (barrel_03), CC0 1.0 |
| Models/Props/tyre.glb | Poly Haven "Old Tyre" (old_tyre), CC0 1.0 |
| Models/Props/road-barrier.glb | Poly Haven "Concrete Road Barrier" (concrete_road_barrier), CC0 1.0 |
| Models/Props/security-light.glb | Poly Haven "Security Light" (security_light), CC0 1.0 |
| Models/Props/cardboard-box.glb | Poly Haven "Cardboard Box 01" (cardboard_box_01), CC0 1.0 |
| Models/Props/crate.glb | Poly Haven "Plastic Crate 02" (plastic_crate_02), CC0 1.0 |
| Models/Props/chainlink-panel.glb, chainlink-post.glb | Poly Haven "Modular Chainlink Fence" (modular_chainlink_fence), CC0 1.0 |
| Models/Props/aircon.glb | Poly Haven "Exterior Aircon Unit" (exterior_aircon_unit), CC0 1.0 |
| Models/Props/covered-car.glb | Poly Haven "Covered Car" (covered_car), CC0 1.0 (finished, not placed yet) |
| Models/Props/stop-sign, sign-post, street-blade-0..7, traffic-signal, mailbox, newspaper-box, dumpster, utility-pole, wood-fence, bus-stop-sign, bus-shelter | Modeled for this project in Blender (own work, no third-party source). Sign faces and grime textures drawn for this project with PIL. The street names are made up for the game. |
| Models/Props/tree-maple, tree-elm, tree-young, hedge, bush | Modeled for this project in Blender (own work), leaf and bark textures generated for this project. |
| Models/Props/palm-tall, palm-short | Modeled for this project (own work, tools/model_palms.py) after the original web game's procedural Eastside palm: tapered trunk, nine drooping alpha frond planes. Frond and bark textures drawn for this project with PIL in the web palette. Sovereign Asset Game ready, both READY. |
| Models/Props/dry-shrub, dry-hedge | Modeled for this project (own work, tools/model_plants.py): crossed blade cards with a dry olive and straw blade texture drawn with PIL, in place of the round hedge and bush blobs. Sovereign Asset Game ready, READY. |
| Models/Props/decal-set (decal atlas) | Drawn for this project with PIL (tools/draw_decals.py): asphalt cracks, oil stains, litter and four graffiti pieces. The lettering uses the Bangers font by Vernon Adams (SIL Open Font License 1.1). Sovereign Asset Game ready, READY. |
| Textures/Ground/worn_asphalt, concrete_pavement, sparse_grass, leafy_grass, park_dirt, cracked_concrete | Poly Haven textures of the same names, CC0 1.0 (1k diffuse and OpenGL normal maps). |

| Resources/Music/kingrando_*.ogg | Nine songs written and first recorded by King Rando (Matthew Culwell), then reproduced with Suno on his paid plan. Played on the car radio. |
| Resources/Music/street_empire_*.ogg | Original Street Empire instrumental loops made for this project on the owner's ElevenLabs plan, licensed for indie game use. Palm City, After Dark, Sunset Cruise, Night Blocks, Take the City. |

Poly Haven assets are CC0: no attribution is required; it is given here anyway.
| Models/Characters/Crews/green-f-1..2, green-m-1..3, purple-f-1..2, purple-m-1..3, teal-f-1..2, teal-m-1..3, locals-f-2..7, locals-m-4..8 (.fbx and textures) | Wave 4 characters, December 28, 2026: Meshy generations made for this project, converted from their rigged FBX by tools/convert_character.sh (52+ Mixamo bones, baseline RGB JPEG textures at 1024). Activates Green Street, Purple Crown, and Teal Dock rival crews and expands the Locals defender pool to 15 bodies. |
| Models/Characters/Crews/reds-m-5..10, reds-f-4..8, blues-m-5..9, blues-f-4..7, golds-m-5..9, golds-f-4..7, green-m-4..8, green-f-3..7, purple-m-4..8, purple-f-3..7, teal-m-4..8, teal-f-3..7, orange-m-4..8, orange-f-2..7 (.fbx and textures) | Wave 5 characters, December 30, 2026: 70 Meshy characters made for this project, converted from their rigged FBX by tools/convert_character.sh and checked with Sovereign Assets se-character (52 Mixamo bones, about 15,000 triangles, baseline RGB JPEG textures at 1024). Brings Red Kings, Blue Hand, Gold Line, Green Street, Purple Crown, Teal Dock, and Orange to 15 distinct bodies each. blues-f-5 came without toe bones, so its two toe bones were added and weighted from the feet; green-f-6 had its toe bones under helper names, so they were renamed to the Mixamo toe names. orange-m-9 is the earlier baggy orange hoodie body restored from git history, where it had been stored under orange-rp-m-1 before that slot received a different body. |
