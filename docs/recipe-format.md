# Image recipes

A recipe is an image written down as the steps that make it, instead of its pixels. A 256x256 texture
is a few hundred bytes of JSON. The game runs each recipe the first time it's needed and keeps the
result in a cache folder (`%LocalAppData%\CherryForge\cache` on Windows), so it only ever happens once.
Change a recipe and it's made again; leave it alone and the cached picture is used.

Recipes are files ending in `.recipe.json`. Anywhere an arena takes a picture - a layer's `image`, or a
3D material's `texture` - you can give it a recipe instead. The Heart Chamber is built entirely from them.

```jsonc
{
  "size": [256, 256],   // up to 2048x2048
  "seed": 11,           // change it for a different version of the same thing
  "tile": true,         // noise, blur and warp wrap round the edges, so it repeats without a seam
  "steps": [
    { "op": "fill", "colour": [54, 50, 52] },
    { "op": "noise", "scale": 4, "octaves": 5, "from": [30, 26, 28], "to": [86, 80, 78] },
    { "op": "lines", "spacing": 128, "width": 3, "colour": [14, 12, 14] },
    { "op": "bevel", "amount": 1.4 }
  ]
}
```

Colours are `[r, g, b]` or `[r, g, b, a]`, 0-255. Positions and sizes are in the image's own pixels.
Textures for 3D shapes should be a power of two wide and high (128, 256, 512) so every graphics card
can repeat them.

## Steps that paint

Each of these paints a layer, then blends it onto the image. Every one takes `"blend"` (`normal`, `add`,
`multiply` or `screen`) and `"opacity"` (0-1).

| `op` | What it paints |
| --- | --- |
| `fill` | `colour` everywhere |
| `gradient` | `from` to `to`. `direction`: `vertical`, `horizontal` or `radial` (with `centre` [0-1, 0-1] and `radius`) |
| `noise` | Soft cloudy noise between `from` and `to`. `scale` = blobs across, `octaves` = finer detail on top, `contrast`, `stretch` [x, y] for streaks |
| `cells` | Stone or crust: cells shaded between `from` and `to`, with `edge` coloured cracks `width` wide. `scale` = cells across |
| `rect` / `ellipse` | `colour` over `area` [x, y, w, h]. `repeat` [stepX, stepY] stamps it all over (rivets, bolts, windows) |
| `lines` | `colour` lines every `spacing` pixels, `width` thick. `direction`: `horizontal` or `vertical`, `offset` to move them |
| `bricks` | Mortar lines in a brick pattern: `size` [w, h], `mortar` thickness, `colour` |

## Steps that change the image

| `op` | What it does |
| --- | --- |
| `blur` | Softens everything by `radius` |
| `glow` | Takes everything brighter than `threshold` (0-1), blurs it by `radius` and adds it back `amount` times - for molten metal and lit windows |
| `warp` | Pushes pixels around by a noise field: `scale`, `amount` in pixels - wobbly cracks, swirls |
| `levels` | `multiply` [r, g, b] (1 = no change), `add` [r, g, b], `contrast` |
| `bevel` | Treats brightness as height and lights it from the top left - turns lines into grooves and dots into rivets |
| `vignette` | Darkens towards the edges by `amount`, in `colour` |

Every recipe gives exactly the same picture on every machine.
