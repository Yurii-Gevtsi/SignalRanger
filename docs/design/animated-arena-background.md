# Animated arena background

## Goal

Arena skies are packaged as one reusable prefab instead of rebuilding visual layers for every map.

## Sky1 template

`AnimatedSkyBackground.prefab` is a single arena-level object at `Y = 1` with a root scale of `1.5 × 1.2`. Its runtime component creates:

- one static `sky4` desert-and-sky layer;
- four looping cloud instances derived from two cloud textures, with different sizes, heights, directions and speeds;
- one small planet following an elliptical orbit around the large planet in the static layer;
- one station with a slow vertical idle motion.

The component owns only decorative renderers and does not participate in terrain collision, aiming, simulation or camera bounds. The arena visual theme selects the prefab by Resources path, so another arena can reuse the same template through one configuration value.

## Extension

Future sky sets should use a sibling Resources folder and a prefab with the same responsibility boundary. Arena-specific foreground terrain remains a separate destructible visual layer.

## Tidal kill zone

Laguna uses turquoise foreground water and Kraken uses cool blue. Both arena themes tint the same strip with a SpriteRenderer. A new water arena can choose a green or other tint via `KillZoneAnimation.Water`. The painted horizon stays in the background.

Three overlapping crests travel along the surface, with the middle crest moving in the opposite direction. A broken foam fleck, a surfacing bubble and two small droplets are baked into the same 24-frame loop. Regenerate the 1536 × 128 RGBA sheet with `python tools/arena-assets/build_tidal_water.py`. A single tiled renderer advances every 0.12 seconds. The Android import uses ETC2 RGBA8 without mipmaps or a readable CPU copy.

The mean surface and fall-death threshold share a fixed height 0.48 world units above the camera frame bottom. The painted crests are decorative. Campaign captures on both arenas confirmed the strip and fall-death threshold at world Y −7.62 in the full view and at maximum zoom against the lower camera limit. See the [original waterline studies](../../art_source/concepts/arena_lower_boundary/water_studies/).

## Laguna cloud motion

Implemented and captured in campaign combat. Four cloud layers drift left to right over the Laguna backdrop. Two compact silhouettes from the existing sky art are reused at four heights, widths and speeds (0.9–2.0% of the backdrop width per second). Their transforms inherit the background fit when the camera changes aspect. Each wraps after its trailing edge leaves the sky. The baked cloud banks at the horizon stay with the distant islands.

The full-view battle recording and the zoomed-in view are in `Captures/laguna-cloud-motion/`. Each campaign sector opens directly from the star atlas with its own planets. The sector map fits all its planets between the safe-area edges and the mission panel.

## Arena ambience and fall boundaries

The two desert skies share the layered sky prefab. Static backdrops read the per-arena catalogue in `Visuals/Arenas/Ambience`. Satellite and island silhouettes are extracted from the existing painting. A small stationary sky patch covers each old silhouette. The patches and moving details share one atlas. Rebuild it and its normalized coordinates with `python tools/arena-assets/build_ambient_details.py` (Pillow, NumPy, SciPy, scikit-image). All motion uses scaled game time and decorative renderers without colliders.

| Arena | Motion in the backdrop | Lower boundary |
| --- | --- | --- |
| Training meadow | Four clouds, a floating station and an orbiting moon | Red pulse and skulls |
| Desert canyon | The layered desert sky and station above a lowered canyon floor | Red pulse and skulls |
| Bones | Four clouds over the fossil shore. The island sits deeper in the water | Pale green water |
| Forest | Eight clouds at different heights and three floating islets behind them | Red pulse and skulls |
| City | Three high clouds and cyan navigation lights on three towers | Red pulse and skulls |
| Grib | A drifting island, an orbiting moon, two star glints and faint clouds | Open fall |
| Laguna | A 120-second satellite orbit and four clouds. Two distant island turrets fire upwards | Turquoise water |
| Vines | High and low clouds, an orbiting satellite and two hovering islands | Open fall |
| Monument | Five clouds at staggered heights and a moon orbiting the ringed giant | Red pulse and skulls |
| Kraken | Three small tentacles surface at two distant points behind the arena, with an inclined moon orbit and coastal clouds | Cool blue water |
| Robots | Three clouds, two floating rocks and a moon | Red pulse and skulls |
| Hunter | Six clouds at upper and lower levels around the floating structures | Open fall |
| Salvage | A tug emerges from the wreck with a trailing plate and exits at the left. A smaller craft and mist drift overhead | Open fall |
| Quarry miner | A cable cabin travels up and down, three high clouds drift, and two amber mine lights pulse | Red pulse and skulls |

## Ambient refinement pass

The painted depth of each strip fills the area between the fall threshold and the camera pan floor. The sprite stretches about its lethal seam. Open-fall arenas keep their terrain fall limit. The Bones terrain sits 0.58 units lower and the canyon floor 0.68 units lower. Destructible terrain and its spawn anchors share the offset. The repeated forest/city cloud note was applied to both maps.

The live battle recordings cover 14 arenas at overview and the camera's lower limit at close zoom. Eleven were opened via campaign or boss selection. City, Grib and Desert used direct arena selection for the running battle because their campaign entries were unavailable. Eight focused EditMode tests passed. Device frame time was not measured.

- [Battle GIFs](../../Captures/arena-atmospheres/) and [complete Laguna orbit at 15× playback](../../Captures/arena-atmospheres/laguna-orbit.gif)
- [Distant details in motion](../../Captures/arena-atmospheres/distant-details.gif), [terrain before and after](../../Captures/arena-atmospheres/terrain-seating.jpg) and [lower pan limit](../../Captures/arena-atmospheres/lower-edge.jpg)

The [flyby concept sheet](../../art_source/concepts/arena_ambient/passing-events.png) shows four reusable decorative encounters: a flock for coastal or wooded arenas, a gliding sky ray for floating worlds, a maintenance drone for industrial arenas and a pale-gold meteor for open skies. The implemented versions are listed below.

## Rare flybys

One scheduled decorative event can be in flight at a time. The first appears after 14–24 seconds of scaled battle time. Subsequent events wait 24–46 seconds after the previous event finishes. Birds, rays and drones sometimes take a route near the visible player. Meteors cross the upper part of the view. Grib alternates between the ray and meteor after a random first pick.

- Birds appear on Laguna, Kraken, Bones and Forest.
- Rays appear on Vines, Grib and Hunter.
- Drones appear on Robots, Quarry miner, Salvage and City.
- Meteors appear on Monument, Desert canyon, Grib and Training meadow.

All four use one 256 by 96 RGBA atlas. Each arena keeps one renderer in reserve, or three for the flock. The flyby uses its own random generator, game-time motion and no simulation component. The quarry cable repair restores the two sloping wires inside the original backdrop atlas where the old trolley was erased. The cabin still travels along its original path.

The [running battle clips](../../Captures/arena-flybys/index.md) and [editor frame timings](../../Captures/arena-flybys/timings.txt) are outside the game resources. The running battle comparison covered all fourteen arenas in the editor. The Android ARM64 test APK built with zero errors and passed archive and signature validation. The build report counted 24,576 bytes of flyby texture data plus 144 bytes of metadata. Mobile hardware frame times are pending a connected device.

### Creature flyby refinement

Opaque birds and sky rays cross in front of the terrain and behind the combatants. Each flight randomly picks left-to-right or right-to-left and keeps that heading through the exit. Horizontal position is monotonic. A polynomial gives the route variable grade, bow and skew. A 65-entry distance table separates the route shape from pace, and five alternating speed targets vary pace continuously. Some passes are anchored near the player. Routes use world coordinates fixed at takeoff.

The bird and ray scale is half the previous scale at each zoom. The new rounded birds have short wings, three timed wingbeats on a smooth climb and a longer glide with outstretched wings. Birds in a pair or flock are slightly out of phase. The renderer pool still picks one to three birds. Both creatures fit within the original 256 by 96 atlas.

The [battle recordings](../../Captures/arena-creature-gliding/) cover one, two and three birds on Laguna and both directions on Vines. All five measured crossings kept a fixed facing and monotonic horizontal position. An independent Unity sampler checked 128 paths per creature with no backward steps. The recorded flock had about 2.7 to 2.8 seconds of uninterrupted glide between climbs.

The sky ray uses the same climb and glide envelope with two broader wingbeats and a 5.2 to 6.4 second cycle. Its altitude changes on top of the side-to-side route while its horizontal heading stays fixed. The scope is the ray cadence, pitch and lift. The existing atlas and battle simulation are shared with the preceding pass. [Recorded Vines battles](../../Captures/arena-ray-glide/) verified a fixed heading and a visible descent with spread wings in both directions. The measured glides stayed on screen for 2.6 and 3.5 seconds and descended by 6.8% and 13.6% of the viewport height.
