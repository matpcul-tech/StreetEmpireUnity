# Street Empire distant downtown skyline texture kit v2

Improved texture kit for the distant downtown. The game repo was not edited, and kit/ was left unchanged.

## What changed from kit/

1. Window scale. stone_office and brick_midrise, which had giant windows, are gone. They are replaced by denser photographic high rise facades: stone_fin (ambientCG Facade021A), brick_pier (Facade022A) and concrete_highrise (Facade025A). Tile sizes are set so every facade has a floor height of about 3.6 m.
2. Night windows. Emission maps now have ceiling light gradients, brightness variation inside each window, dark mullions, blinds, partly lit windows, dim windows, and clusters by floor and tenant. Fewer windows are fully bright. Emission stays pixel aligned with the base color.
3. Surface character. Subtle photographic grain, vertical grime streaks, per floor and per pane tone variation, and large lighting gradients flattened so the maps stay neutral for a day and night cycle. Glass colors were slightly desaturated.
4. Ground. city_ground is a denser aerial view of low rise rooftops, parapets, rooftop units, alleys, streets, sidewalks and parked cars, with softer irregular street light pools at night.
5. Aircraft lights. The preview puts red lights only on the three tallest towers. Do the same in game.

Normal maps and metallic smoothness maps were dropped. At a few hundred meters they add little, and dropping them keeps the kit smaller and cheaper on mobile.

## Files in kit-v2/

All textures are 1024 x 1024 JPG.

Each of the 11 facades has:
- <name>_basecolor.jpg
- <name>_emission.jpg

Plus:
- city_ground_basecolor.jpg and city_ground_emission.jpg
- rooftop_gravel_basecolor.jpg and rooftop_membrane_basecolor.jpg, copied from kit/

| Name | What it is | Floors per tile | Tile size (m, square) |
|---|---|---|---|
| glass_blue | blue glass curtain wall | 7 | 25.2 x 25.2 |
| glass_bronze | bronze glass curtain wall | 4 | 14.4 x 14.4 |
| glass_green | green glass curtain wall | 5 | 18.0 x 18.0 |
| steel_dark | dark steel and glass with vertical piers | 7 | 25.2 x 25.2 |
| dark_glass | dark glass curtain wall, photographic | 10 | 36.0 x 36.0 |
| concrete_office | precast concrete office | 5 | 18.0 x 18.0 |
| concrete_highrise | dense concrete high rise, photographic | 12 | 43.2 x 43.2 |
| stone_fin | limestone high rise with vertical fins, photographic | 12 | 43.2 x 43.2 |
| brick_pier | brick pier high rise, photographic | 12 | 43.2 x 43.2 |
| residential_balcony | white residential high rise with balconies | 8 | 28.8 x 28.8 |
| residential_brick | tan brick apartment high rise | 8 | 28.8 x 28.8 |

Map each facade to a square area in meters so windows are not stretched. The old edge tower UVs are 16 m wide by 28 m tall, so rescale wall UVs before swapping textures.

Ground: 320 x 320 m per tile.
Roofs: 8 x 8 m per tile.

## Unity guidance

1. One URP Lit material per facade. Base map plus emission map. Drive emission with DayCycle, off by day and up at night. Suggested night emission strength in the preview was about 2.6 in Blender, so start near 1.5 to 3 in Unity and tune against the sky.
2. Glass: smoothness about 0.75, metallic about 0.2. Masonry: smoothness about 0.2, metallic 0. No mask maps are included.
3. Give each tower one facade, weighted toward glass in the back and masonry or residential nearer the front. Offset UVs by a random whole number of floors and bays so repeated facades do not show the same lit windows.
4. Shapes: stacked boxes with setbacks, stepped or tapered crowns, and podiums. Vary heights. Add a few landmark towers with stepped crowns and spires.
5. Red aircraft warning lights only on the tallest towers, not on every tower over 80 m. Three lights in a skyline cluster is enough.
6. Ground: city_ground on the plane between and behind the towers, 320 m per tile. Fade its emission in with DayCycle. Night ground emission in the preview was moderate so street lights stay soft pools.
7. Keep existing distance fog. It hides texture repetition.
8. Mobile: import at 1024 max, ASTC 6x6. Only base color and emission are needed.

## Sources

- glass_blue, glass_bronze, glass_green, steel_dark, concrete_office, residential_balcony, residential_brick: from kit/, originally generated for this kit, then given extra surface variation.
- dark_glass: ambientCG Facade001, CC0.
- concrete_highrise: ambientCG Facade025A, CC0.
- brick_pier: ambientCG Facade022A, CC0.
- stone_fin: ambientCG Facade021A, CC0.
- Ground and roofs: ambientCG Asphalt012, Concrete034 and Gravel022, CC0. https://ambientcg.com/license
- Emission maps: generated procedurally from window rectangles.

## Previews

- preview-v2/preview_day.png and preview-v2/preview_night.png: elevated view from a few hundred meters, day and night.
- preview-v2/contact_sheet.jpg: facades and ground, base color above emission.

Preview towers are not delivered meshes.

## Remaining weaknesses

- Day facades are more detailed than kit/, but glass towers still read as clean CG curtain walls rather than photographed buildings.
- The ground is denser and more aerial, but the street grid is still regular and the 320 m tile repeats.
- At skyline distance, interior gradients inside windows are only a few pixels, so many lit windows still read as small rectangles, though fewer are blown out.
- concrete_office is darker at night than the other facades.
- No normal maps, so close views will look flatter than kit/.
