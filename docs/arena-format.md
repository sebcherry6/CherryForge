# The arena.json format

A CherryForge arena is a folder with an `arena.json` and, for a flat arena, its hand-drawn layers.
(The arenas that come with the game are all built in 3D instead - see [scene](#scene-3d-arenas) - but flat
layered arenas still work, and are the easiest way to add your own.)

```
content/arenas/forge-floor/
  arena.json
  layers/
    far-wall.png
    heart.png
    floor.png
    ...
```

Paint each layer as its own transparent PNG. The game stacks them back to front, slides each one by
its own amount as the camera moves (parallax), and draws the fighters between the back layers and the
front ones. Any folder in `content/arenas` shows up on the arena select screen after a build.

## Drawing size

Arenas are 16:9. Paint for a **1704x960** screen - four times the 426x240 screen the fight runs in -
and put that in `size`. Every number in `arena.json` is in those pixels.

- **x** is measured from the middle of the arena: `-852` is the left edge of the screen when the camera
  is centred, `852` the right edge.
- **y** is measured from the top of the screen down.
- A layer needs to be wider than the screen if the camera can move: at least `1704 + 2 x camera range x parallax`.

## The file

```jsonc
{
  "format": "cherryforge-arena",
  "version": 1,
  "name": "The Forge Floor",
  "author": "WebCherry",
  "order": 1,                // where it comes on the arena select (lowest first, default 100)
  "size": [1704, 960],
  "floor": 880,              // where the fighters' feet are
  "start": [-280, 280],      // where P1 and P2 start
  "bounds": [-1560, 1560],   // the walls - fighters can't go past these
  "camera": [-800, 800],     // how far the camera can move from the middle
  "screenEdge": 60,          // how close a fighter can get to the edge of the screen
  "layers": [ ... ],
  "embers": [ ... ]
}
```

## layers

Listed back to front.

```jsonc
{ "image": "layers/far-wall.png", "x": -1100, "y": 0, "parallax": 0.12 },
{ "image": "layers/heart-glow.png", "x": -550, "y": -40, "parallax": 0.18, "blend": "add", "pulse": [0.55, 1.0, 0.45] },
{ "image": "layers/molten-flow.png", "x": 0, "y": 730, "parallax": 0.8, "tile": true, "scrollX": 0.9 },
{ "image": "layers/floor.png", "x": -1752, "y": 0, "parallax": 1.0 },
{ "image": "layers/foreground.png", "x": 0, "y": 0, "parallax": 1.35, "tile": true, "front": true }
```

| Key | What it does |
| --- | --- |
| `image` | The PNG, relative to the arena folder. |
| `x`, `y` | Where the image's top-left corner sits when the camera is centred. |
| `parallax` | How much it moves with the camera. `0` stays put (sky, vignette), `1` moves with the floor, above `1` passes in front faster (foreground). |
| `front` | `true` to draw it over the fighters. |
| `tile` | `true` to repeat it left and right forever. |
| `scrollX` | Drifts sideways on its own, in pixels per tick. Only for tiled layers (molten metal, smoke, clouds). |
| `blend` | `"add"` makes the layer glow - light adds onto what's behind instead of covering it. Paint glows in full colour and use transparency for strength. |
| `pulse` | `[min, max, speed]`: the layer's opacity breathes between `min` and `max`, `speed` times a second. |

## embers

Areas that keep throwing up particles - embers by default, or the arena's weather.

```jsonc
"embers": [
  { "area": [-1700, 740, 1700, 800], "rate": 26 },              // behind the fighters
  { "area": [-1700, 900, 1700, 960], "rate": 5, "front": true }  // in front of them
]
```

`area` is `[left, top, right, bottom]` and `rate` is particles per second. `kind` says what they are:

| `kind` | What you get |
| --- | --- |
| `embers` (default) | Glowing specks that rise, cooling from white to orange |
| `ash` | Grey flakes drifting down and swaying (The Slag Pits) |
| `rain` | Fast slanted streaks - put the area above the screen so it falls through it (Cindrex Rooftop) |
| `sparks` | Bright bursts from one spot that fall under gravity - keep the rate low, each one is a handful (Sub-Level Nine) |
| `dust` | Slow pale motes hanging in the light (The Old Foundry, The Pit) |

```jsonc
{ "area": [-1800, -200, 1800, 800], "rate": 90, "kind": "rain" }
```

## lights and ambient

What lights the fighters. Every fighter drawn from a rig ([rig-format.md](rig-format.md)) is lit by these:
the side of each arm, leg and head facing a light catches its colour, turning as the fighter moves.

```jsonc
"ambient": [210, 198, 198],                                              // the fighters' own colours are multiplied by this
"lights": [
  { "at": [0, 150], "colour": [255, 90, 110], "strength": 0.4 },          // the Heart, high above the middle
  { "at": [0, 1100], "colour": [255, 120, 50], "strength": 0.45, "flicker": 0.15 },  // the molten channel, below
  { "at": [-1200, 600], "colour": [255, 140, 60], "strength": 0.25, "radius": 2600 } // furnaces, fading with distance
]
```

| Key | What it does |
| --- | --- |
| `at` | Where the light is, in drawing pixels like the layers (x from the middle, y from the top). Below the floor lights from underneath |
| `colour` | Red, green, blue, 0-255 |
| `strength` | How bright, about 0-1. Two or three lights adding up to around 1 looks right |
| `radius` | Fades to nothing this far away. Leave it out for a light that doesn't fade |
| `flicker` | 0 is steady, 1 flickers right down to nothing |

`ambient` is how much of the fighters' own colour shows, red, green and blue, 0-255. A little under white
makes the lights stand out, and tinting it sets the mood (the rooftop is a cold blue). Without any lights,
fighters are drawn exactly as painted.

## scene (3D arenas)

An arena can be built in 3D: boxes, cylinders, flat planes and gems, covered in materials and seen through
a camera that follows the fight. The camera is set up so the fight itself lines up exactly with a flat
arena - fighters stand on the 3D floor and nothing about the fight changes - while everything behind
moves with real perspective as the camera pans. Flat layers and particles still work on top. Every arena
that comes with the game is built this way.

Positions and sizes are in drawing pixels, but in 3D: **x** from the middle of the stage, **y up from the
floor**, **z towards the camera**. The fight happens at z = 0, so the scenery behind it has a negative z.

```jsonc
"scene": {
  "cameraDistance": 1600,          // how far back the camera is - closer means stronger perspective
  "cameraLift": 280,               // how far above the fight it sits, looking down onto the floor
  "background": [20, 8, 8],        // behind everything
  "fog": [38, 14, 12], "fogRange": [3200, 9600],
  "materials": {
    "floor": { "texture": "recipes/floor.recipe.json", "tile": 512 },
    "molten": { "texture": "recipes/molten.recipe.json", "tile": 768, "emissive": [255, 170, 90], "pulse": 0.15 }
  },
  "shapes": [
    { "plane": [0, 0, 140, 8000, 1720], "material": "floor" },
    { "box": [0, 0, -3400, 9600, 2600, 160], "material": "wall" },
    { "cylinder": [-1320, 0, -1680, 104, 2080], "material": "steel", "sides": 16 },
    { "cylinder": [0, 1800, -3280, 40, 9600], "material": "steel", "axis": "x" },
    { "diamond": [0, 880, -2280, 170], "material": "heart" }
  ]
}
```

| Shape | Numbers |
| --- | --- |
| `box` | `[x, y, z, width, height, depth]` - x, z are its middle, y its bottom. `rotate` turns it (degrees) |
| `cylinder` | `[x, y, z, radius, length]` - standing up from y by default; `"axis": "x"` or `"z"` lays it down, centred on x, y, z. `sides` = how round |
| `plane` | `[x, y, z, width, depth]` - flat and level at height y |
| `diamond` | `[x, y, z, size]` - an eight-sided gem round its middle. It turns slowly unless given a `spin` |

### Moving parts

Any shape can move. It's all worked out from the clock, so it never touches the fight itself.

| Key | What it does |
| --- | --- |
| `spin` | Turns round the upright line through it, degrees a second (fans, a radar dish, the Heart) |
| `swing` | `[degrees, seconds]` - rocks side to side from its top like a pendulum, one full swing every so many seconds |
| `from` | The height it swings from, when that isn't its own top. Give a chain and the lamp on the end of it the same `from` and `swing` and they move together |
| `bob` | `[pixels, seconds]` - rises and falls (a hammering press, the crowd) |
| `phase` | Seconds to start late by, so a row of the same thing doesn't move in step |

```jsonc
{ "cylinder": [-250, 840, -500, 10, 1360], "material": "chain", "swing": [6, 2.4], "from": 2200 },
{ "diamond": [-250, 810, -500, 26], "material": "bulb", "spin": 0, "swing": [6, 2.4], "from": 2200 },
{ "box": [-2100, 700, -1900, 360, 300, 300], "material": "rust", "bob": [200, 1.4] }
```

A material can scroll its texture with `"scroll": [u, v]`, in copies of the texture per second - the
molten channels and slag rivers flow this way, and the bubbles in the Sub-Level Nine tanks rise.

### Keeping it in view

The camera sits low and looks straight ahead, so less of the height shows the further back you go. At the
usual `cameraDistance` of 1600, anything much above 1000 pixels at z = -1500 or 1300 pixels at z = -3000
only shows when the fighters jump. Keep the interesting parts below that.

| Material | |
| --- | --- |
| `texture` | A PNG or a `.recipe.json` ([recipe-format.md](recipe-format.md)) |
| `tile` | How many drawing pixels one copy of the texture covers before it repeats |
| `tint` | Multiplies the texture's colour |
| `emissive` | Glows this colour with no light on it (molten metal, the Heart) |
| `pulse` | The glow breathes: 0 is steady, 1 goes right down to nothing |
| `scroll` | `[u, v]` - slides the texture along, in copies per second |

The arena's `lights` and `ambient` light the 3D shapes as well as the fighters (the first three lights).

## Making an arena in code

Every arena is built in 3D now. The Heart Chamber was written by hand; the other six come from
`tools/make_3d_arenas.py`, which writes each one's `scene`, haze and vignette into its `arena.json` and
leaves everything else (name, order, walls, camera, embers, lights) alone. Their textures are shared
recipes in `content/recipes/` - concrete, brick, rust, girder, molten, slag, the city at night, the crowd
and so on - so the arenas carry no image files at all. Edit the script and run it again, or edit an
`arena.json` by hand and don't run the script afterwards.
