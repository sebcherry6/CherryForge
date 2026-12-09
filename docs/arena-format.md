# The arena.json format

A CherryForge arena is a folder with an `arena.json` and its hand-drawn layers:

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

## Making an arena in code

The six arenas were first painted in code by `tools/make_*_arena.py` (the Forge Floor by
`tools/make_forge_floor.py`), using the shared kit in `tools/arena_paint.py`. Each layer is its own PNG,
so any of them can be repainted by hand later - just don't run the script again afterwards, it rewrites
the folder.
