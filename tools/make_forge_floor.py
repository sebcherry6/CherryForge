"""
Makes The Forge Floor, arena 01 - the tournament's main stage inside the Cindrex tower.

A first pass at the arena, painted in code: a black foundry, the crimson Heart hanging in its cage,
pistons and molten pipes, a channel of molten metal and a steel floor. Each layer is its own PNG,
so any of them can be repainted by hand later without touching the others.

    python tools/make_forge_floor.py

It rewrites content/arenas/forge-floor completely.
"""
import json
import math
import os
import shutil
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "content", "arenas", "forge-floor")

W, H = 1704, 960          # drawing size: 4x the 426x240 screen
FLOOR = 880               # where the fighters stand
CAMERA = 800              # the camera can move this far either way
RNG = np.random.default_rng(2096)

OBSIDIAN = (23, 23, 25)
MOLTEN = (240, 91, 53)
EMBER = (255, 154, 77)
HEAT = (255, 224, 168)
CRIMSON = (227, 50, 85)


def width_for(parallax, extra=0):
    # wide enough that the camera never runs off the edge of this layer
    return int(W + 2 * CAMERA * parallax + 200 + extra)


def rgba(w, h):
    return np.zeros((h, w, 4), dtype=np.float32)


def save(array, name):
    data = np.clip(array, 0, 255).astype(np.uint8)
    Image.fromarray(data, "RGBA").save(os.path.join(OUT, "layers", name + ".png"), optimize=True)
    return f"layers/{name}.png"


def vertical_gradient(w, h, stops):
    # stops: [(y fraction, (r, g, b)), ...]
    ys = np.linspace(0, 1, h)
    out = np.zeros((h, 3), dtype=np.float32)
    for c in range(3):
        out[:, c] = np.interp(ys, [s[0] for s in stops], [s[1][c] for s in stops])
    return np.repeat(out[:, None, :], w, axis=1)


def noise(w, h, scale, octaves=3):
    # cheap value noise: random grids blown up and stacked
    total = np.zeros((h, w), dtype=np.float32)
    amp, size = 1.0, scale
    for _ in range(octaves):
        gw, gh = max(2, int(w / size) + 2), max(2, int(h / size) + 2)
        grid = RNG.random((gh, gw)).astype(np.float32)
        img = Image.fromarray((grid * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
        total += np.asarray(img, dtype=np.float32) / 255 * amp
        amp *= 0.5
        size /= 2
    return total / total.max()


def paint(layer, draw_fn, blur=0):
    # draw with PIL onto a separate image, optionally blur, then lay it over the array
    h, w = layer.shape[:2]
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(img), img)
    if blur:
        img = img.filter(ImageFilter.GaussianBlur(blur))
    over = np.asarray(img, dtype=np.float32)
    a = over[..., 3:4] / 255
    layer[..., :3] = layer[..., :3] * (1 - a) + over[..., :3] * a
    layer[..., 3:4] = np.maximum(layer[..., 3:4], over[..., 3:4])


# ---- 1. the far wall ----------------------------------------------------------------------

def far_wall():
    w = width_for(0.12)
    layer = rgba(w, H)
    layer[..., :3] = vertical_gradient(w, H, [(0, (6, 6, 8)), (0.5, (12, 10, 12)), (0.78, (34, 18, 14)), (1, (60, 26, 14))])
    layer[..., 3] = 255

    # huge arches and girders, barely there in the dark
    def arches(d, img):
        for i in range(-3, 4):
            cx = w / 2 + i * 520
            d.rectangle([cx - 40, 0, cx + 40, H], fill=(16, 14, 16, 255))
            d.arc([cx - 300, 120, cx + 300, 720], 180, 360, fill=(20, 17, 18, 255), width=26)
        for y in (90, 230):
            d.rectangle([0, y, w, y + 18], fill=(15, 13, 15, 255))
    paint(layer, arches)

    # haze from the molten metal below, rising unevenly
    haze = noise(w, H, 300)
    glow = np.clip((np.linspace(0, 1, H)[:, None] - 0.45) / 0.55, 0, 1) ** 2.2
    for c, v in enumerate(MOLTEN):
        layer[..., c] += glow * haze * v * 0.45
    return save(layer, "far-wall"), w


# ---- 2. the Heart ---------------------------------------------------------------------------

def heart_glow():
    w, h = 1100, 900
    layer = rgba(w, h)
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.sqrt(((xx - w / 2) / (w / 2)) ** 2 + ((yy - h * 0.42) / (h / 2)) ** 2)
    a = np.clip(1 - d, 0, 1) ** 2.4
    layer[..., 0], layer[..., 1], layer[..., 2] = CRIMSON[0], CRIMSON[1] * 0.7, CRIMSON[2] * 0.6
    # glow layers keep full colour; alpha says how strong the glow is at each pixel
    layer[..., 3] = a * 255
    return save(layer, "heart-glow"), w


def heart():
    w, h = 700, 760
    layer = rgba(w, h)
    cx, cy = w / 2, 470   # centre of the crystal

    def cage(d, img):
        # chains from the ceiling and a ring cage round the crystal
        for x in (cx - 150, cx + 150):
            for y in range(0, int(cy - 120), 22):
                d.ellipse([x - 7, y, x + 7, y + 20], outline=(40, 34, 36, 255), width=4)
        d.line([cx - 150, cy - 120, cx - 200, cy], fill=(46, 40, 42, 255), width=10)
        d.line([cx + 150, cy - 120, cx + 200, cy], fill=(46, 40, 42, 255), width=10)
        d.ellipse([cx - 210, cy - 170, cx + 210, cy + 190], outline=(52, 44, 46, 255), width=14)
        d.ellipse([cx - 230, cy - 20, cx + 230, cy + 40], outline=(60, 50, 50, 255), width=10)
    paint(layer, cage)

    def crystal(d, img):
        # a faceted cherry: round body, a shard for a stem
        r = 150
        points = [(cx + r * math.cos(a), cy + 20 + r * 0.95 * math.sin(a)) for a in np.linspace(0, math.tau, 13)[:-1]]
        d.polygon(points, fill=(120, 14, 34, 255))
        for i in range(12):
            a, b = points[i], points[(i + 1) % 12]
            shade = 90 + int(70 * (0.5 + 0.5 * math.cos(i / 12 * math.tau - 2.2)))
            d.polygon([(cx - 20, cy - 10), a, b], fill=(shade + 60, 22 + shade // 6, 50 + shade // 8, 255))
        d.polygon([(cx - 20, cy - 10), points[8], points[9]], fill=(255, 120, 140, 255))
        # the stem shard
        d.polygon([(cx + 8, cy - r + 10), (cx + 70, cy - r - 120), (cx + 92, cy - r - 112), (cx + 30, cy - r + 14)],
                  fill=(150, 24, 46, 255))
        d.polygon([(cx + 70, cy - r - 120), (cx + 92, cy - r - 112), (cx + 50, cy - r - 40)], fill=(240, 90, 110, 255))
    paint(layer, crystal)

    # bright core and rim, blurred a little so it glows
    def core(d, img):
        d.ellipse([cx - 70, cy - 40, cx + 50, cy + 70], fill=(255, 140, 160, 150))
        d.ellipse([cx - 30, cy - 10, cx + 20, cy + 40], fill=(255, 230, 235, 200))
    paint(layer, core, blur=14)
    return save(layer, "heart"), w


# ---- 3. machines ------------------------------------------------------------------------------

def machines():
    w = width_for(0.45)
    layer = rgba(w, H)

    def draw(d, img):
        dark, rim = (14, 14, 16, 255), (58, 40, 32, 255)
        rng = np.random.default_rng(7)
        x = 40
        while x < w - 120:
            # keep the middle clear so the Heart can be seen behind
            if abs(x + 100 - w / 2) < 330:
                x = int(w / 2 + 330)
                continue
            kind = rng.integers(0, 3)
            if kind == 0:
                # a piston: housing, rod, head
                top = int(rng.integers(260, 420))
                d.rectangle([x, top, x + 90, 800], fill=dark)
                d.rectangle([x + 30, top - 160, x + 60, top], fill=(26, 26, 30, 255))
                d.rectangle([x - 10, top - 190, x + 100, top - 150], fill=dark)
                d.line([x + 90, top, x + 90, 800], fill=rim, width=3)
                x += 150
            elif kind == 1:
                # a furnace with a glowing mouth
                top = int(rng.integers(380, 520))
                d.rectangle([x, top, x + 200, 800], fill=dark)
                d.polygon([(x - 10, top), (x + 100, top - 80), (x + 210, top)], fill=dark)
                d.rectangle([x + 50, 640, x + 150, 720], fill=(110, 36, 14, 255))
                d.rectangle([x + 64, 654, x + 136, 720], fill=(240, 110, 50, 255))
                for bar in range(x + 74, x + 136, 14):
                    d.rectangle([bar, 654, bar + 4, 720], fill=(60, 20, 10, 255))
                x += 260
            else:
                # pipes running up into the dark, one of them carrying molten metal
                for i in range(3):
                    px = x + i * 34
                    d.rectangle([px, 80, px + 22, 800], fill=(18, 18, 21, 255))
                d.rectangle([x + 34 + 6, 80, x + 34 + 16, 800], fill=(150, 50, 20, 255))
                x += 140
            x += int(rng.integers(30, 120))
        # the catwalk across the whole thing
        d.rectangle([0, 600, w, 616], fill=(20, 20, 23, 255))
        for i in range(0, w, 60):
            d.line([i, 616, i + 30, 660], fill=(20, 20, 23, 255), width=5)
        d.rectangle([0, 790, w, 812], fill=(12, 12, 14, 255))
    paint(layer, draw)

    # warm light from below on everything
    under = np.clip((np.linspace(0, 1, H)[:, None] - 0.55) / 0.45, 0, 1) ** 1.6
    mask = layer[..., 3:4] / 255
    for c, v in enumerate(MOLTEN):
        layer[..., c] += (under * v * 0.35)[..., None][..., 0] * mask[..., 0]
    return save(layer, "machines"), w


def furnace_glow(machines_width):
    # the furnace mouths and molten pipe again, blurred, for an additive pulsing glow
    w = machines_width
    layer = rgba(w, H)
    src = np.asarray(Image.open(os.path.join(OUT, "layers", "machines.png")), dtype=np.float32)
    hot = (src[..., 0] > 140) & (src[..., 1] < 140)
    glow = Image.fromarray((hot * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(26))
    a = np.asarray(glow, dtype=np.float32) / 255
    a = np.clip(a * 2.2, 0, 1)
    for c, v in enumerate(EMBER):
        layer[..., c] = v
    layer[..., 3] = a * 255
    return save(layer, "furnace-glow"), w


# ---- 4. molten channel --------------------------------------------------------------------------

def molten_flow():
    # one tile of flowing metal, scrolled sideways by the game
    w, h = 1024, 120
    layer = rgba(w, h)
    n = noise(w, h, 90, 4)
    # make the noise wrap left-right so the tile repeats seamlessly
    n = (n + n[:, ::-1]) / 2
    streak = np.clip(n * 1.4 - 0.2, 0, 1)
    edge = np.sin(np.linspace(0, math.pi, h))[:, None] ** 0.6
    colour = np.stack([
        240 + 15 * streak,
        60 + 150 * streak ** 2,
        30 + 120 * streak ** 3,
    ], axis=-1)
    layer[..., :3] = colour * edge[..., None]
    layer[..., 3] = 255 * edge
    return save(layer, "molten-flow"), w


# ---- 5. the floor ---------------------------------------------------------------------------------

def floor():
    w = width_for(1.0)
    top = 790
    layer = rgba(w, H)

    plate = vertical_gradient(w, H - top, [(0, (30, 26, 26)), (0.3, (22, 21, 23)), (1, (12, 12, 14))])
    layer[top:, :, :3] = plate
    layer[top:, :, 3] = 255

    def draw(d, img):
        # a glowing seam where the floor meets the molten channel
        d.rectangle([0, top, w, top + 6], fill=(255, 140, 70, 255))
        d.rectangle([0, top + 6, w, top + 12], fill=(140, 50, 24, 255))
        # plates and their joins, running towards the camera
        centre = w / 2
        for i in range(-40, 41):
            x0 = centre + i * 90
            x1 = centre + i * 150
            d.line([x0, top + 12, x1, H], fill=(10, 10, 12, 255), width=3)
        for y in (826, 870, 930):
            d.line([0, y, w, y], fill=(10, 10, 12, 255), width=3)
        # grates near the middle
        for gx in range(-3, 4):
            x = centre + gx * 600
            d.rectangle([x - 120, 840, x + 120, 900], fill=(8, 8, 10, 255))
            for bar in range(-110, 120, 16):
                d.line([x + bar, 840, x + bar, 900], fill=(34, 32, 34, 255), width=5)
        # bolts
        rng = np.random.default_rng(11)
        # bolts along the plate joins
        for y in (826, 870, 930):
            for x in range(int(rng.integers(0, 40)), w, 110):
                d.ellipse([x - 3, y - 6, x + 3, y], fill=(38, 35, 36, 255))
    paint(layer, draw)

    # orange reflection from the channel fading down the floor, plus wear
    reflect = np.clip(1 - (np.arange(H - top) / 80), 0, 1)[:, None] ** 2
    wear = noise(w, H - top, 120)
    for c, v in enumerate(MOLTEN):
        layer[top:, :, c] += reflect * v * 0.35 + wear * 6
    return save(layer, "floor"), w


# ---- 6. foreground ---------------------------------------------------------------------------------

def foreground():
    # chains and a girder hanging in front, one tile that repeats
    w, h = 1300, 420
    layer = rgba(w, h)

    def draw(d, img):
        d.rectangle([0, 0, w, 46], fill=(8, 8, 9, 255))
        for x in range(0, w, 90):
            d.polygon([(x, 46), (x + 45, 46), (x + 22, 80)], fill=(8, 8, 9, 255))
        for x, length in ((180, 320), (240, 250), (860, 380), (930, 290)):
            for y in range(46, length, 26):
                d.ellipse([x - 9, y, x + 9, y + 28], outline=(14, 13, 14, 255), width=6)
        d.rectangle([1080, 46, 1110, 230], fill=(10, 10, 11, 255))
        d.polygon([(1040, 230), (1150, 230), (1095, 300)], fill=(10, 10, 11, 255))
    paint(layer, draw, blur=2)
    return save(layer, "foreground"), w


def vignette():
    layer = rgba(W, H)
    yy, xx = np.mgrid[0:H, 0:W]
    d = np.sqrt(((xx - W / 2) / (W * 0.62)) ** 2 + ((yy - H * 0.55) / (H * 0.75)) ** 2)
    a = np.clip(d - 0.55, 0, 1) ** 1.5 * 1.6
    layer[..., 3] = np.clip(a, 0, 0.75) * 255
    return save(layer, "vignette"), W


# ---- the arena file ---------------------------------------------------------------------------------

def main():
    if os.path.isdir(OUT):
        shutil.rmtree(OUT)
    os.makedirs(os.path.join(OUT, "layers"))

    far, far_w = far_wall()
    hglow, hglow_w = heart_glow()
    hrt, hrt_w = heart()
    mach, mach_w = machines()
    fglow, _ = furnace_glow(mach_w)
    flow, _ = molten_flow()
    flr, flr_w = floor()
    fore, _ = foreground()
    vig, _ = vignette()

    layers = [
        {"image": far, "x": -far_w / 2, "y": 0, "parallax": 0.12},
        {"image": hglow, "x": -hglow_w / 2, "y": -40, "parallax": 0.18, "blend": "add", "pulse": [0.55, 1.0, 0.45]},
        {"image": hrt, "x": -hrt_w / 2, "y": -40, "parallax": 0.18},
        {"image": mach, "x": -mach_w / 2, "y": 0, "parallax": 0.45},
        {"image": fglow, "x": -mach_w / 2, "y": 0, "parallax": 0.45, "blend": "add", "pulse": [0.6, 1.0, 0.8]},
        {"image": flow, "x": 0, "y": 730, "parallax": 0.8, "tile": True, "scrollX": 0.9, "pulse": [0.85, 1.0, 0.3]},
        {"image": flr, "x": -flr_w / 2, "y": 0, "parallax": 1.0},
        {"image": fore, "x": 0, "y": 0, "parallax": 1.35, "tile": True, "front": True},
        {"image": vig, "x": -W / 2, "y": 0, "parallax": 0, "front": True},
    ]

    arena = {
        "format": "cherryforge-arena", "version": 1,
        "name": "The Forge Floor", "author": "WebCherry", "order": 1,
        "size": [W, H],
        "floor": FLOOR,
        "start": [-280, 280],
        "bounds": [-1560, 1560],
        "camera": [-CAMERA, CAMERA],
        "screenEdge": 60,
        "layers": layers,
        "embers": [
            {"area": [-1700, 740, 1700, 800], "rate": 26},
            {"area": [-1700, 900, 1700, 960], "rate": 5, "front": True},
        ],
        # what lights the fighters: the Heart above, the molten channel below, the furnaces off to the left
        "ambient": [210, 198, 198],
        "lights": [{"at": [0, 150], "colour": [255, 90, 110], "strength": 0.4}, {"at": [0, 1100], "colour": [255, 120, 50], "strength": 0.45, "flicker": 0.15}, {"at": [-1200, 600], "colour": [255, 140, 60], "strength": 0.25, "radius": 2600}],
    }
    with open(os.path.join(OUT, "arena.json"), "w", encoding="utf-8") as f:
        json.dump(arena, f, indent=2)
        f.write("\n")
    with open(os.path.join(OUT, "LICENSE-NOTE.txt"), "w", encoding="utf-8") as f:
        f.write("The Forge Floor - original WebCherry arena, first pass painted by tools/make_forge_floor.py.\n")

    print("The Forge Floor ->", OUT)


if __name__ == "__main__":
    main()
