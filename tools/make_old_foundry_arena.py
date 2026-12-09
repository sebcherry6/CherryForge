"""
Makes The Old Foundry - the works Cindrex shut down, where Kiln's crew worked and Anvil's team trained.
Cold now: tall broken windows with the dawn coming through, dead furnaces, a ladle tipped on its side,
chains, and dust turning in the shafts of light. The only arena that isn't burning.

    python tools/make_old_foundry_arena.py

It rewrites content/arenas/old-foundry completely.
"""
from arena_paint import *

C = Canvas("old-foundry", camera=700, seed=47)

DAWN = (255, 214, 160)


def windows():
    w = C.width_for(0.1)
    layer = rgba(w, H)
    layer[..., :3] = vertical_gradient(w, H, [(0, (16, 16, 20)), (0.6, (28, 26, 28)), (1, (18, 16, 16))])
    layer[..., 3] = 255

    def draw(d, img):
        rng = np.random.default_rng(1)
        for i in range(-4, 5):
            cx = w / 2 + i * 300
            # a tall arched window, the dawn sky behind it
            d.rectangle([cx - 90, 140, cx + 90, 620], fill=(200, 170, 130, 255))
            d.ellipse([cx - 90, 60, cx + 90, 220], fill=(200, 170, 130, 255))
            # the frame
            for x in range(-90, 91, 45):
                d.line([cx + x, 80, cx + x, 620], fill=(20, 20, 24, 255), width=6)
            for y in range(140, 621, 60):
                d.line([cx - 90, y, cx + 90, y], fill=(20, 20, 24, 255), width=6)
            # broken panes, dark
            for _ in range(int(rng.integers(2, 6))):
                px = cx - 90 + int(rng.integers(0, 4)) * 45
                py = 140 + int(rng.integers(0, 8)) * 60
                d.rectangle([px + 3, py + 3, px + 42, py + 57], fill=(30, 28, 30, 255))
    paint(layer, draw)
    # the sky is brighter at the bottom of each window
    return C.save(layer, "windows"), w


def light_shafts():
    # long diagonal beams from the windows down to the floor
    w = C.width_for(0.25)
    layer = rgba(w, H)
    for c, v in enumerate(DAWN):
        layer[..., c] = v
    mask = Image.new("L", (w, H), 0)
    d = ImageDraw.Draw(mask)
    for i in range(-5, 6):
        x = w / 2 + i * 330
        d.polygon([(x - 60, 100), (x + 60, 100), (x + 330, 900), (x + 150, 900)], fill=70)
    mask = mask.filter(ImageFilter.GaussianBlur(30))
    layer[..., 3] = np.asarray(mask, dtype=np.float32)
    return C.save(layer, "light-shafts"), w


def furnaces():
    w = C.width_for(0.45)
    layer = rgba(w, H)

    def draw(d, img):
        dark, rust = (22, 18, 18, 255), (70, 40, 28, 255)
        cx = w / 2
        rng = np.random.default_rng(3)
        for side in (-1, 1):
            for k in range(3):
                x = cx + side * (380 + k * 420)
                # a cold furnace: brick body, dead black mouth, a chimney into the dark
                d.rectangle([x - 110, 420, x + 110, 790], fill=dark)
                d.polygon([(x - 120, 420), (x, 340), (x + 120, 420)], fill=dark)
                d.rectangle([x - 26, 80, x + 26, 360], fill=dark)
                d.rectangle([x - 50, 600, x + 50, 720], fill=(8, 8, 8, 255))
                d.line([x - 110, 420, x + 110, 420], fill=rust, width=4)
                for y in range(440, 790, 40):
                    d.line([x - 110, y, x + 110, y], fill=(30, 24, 22, 255), width=2)
        # the great ladle tipped over in the middle, behind the fight
        d.chord([cx - 220, 560, cx + 220, 900], 180, 360, fill=dark)
        d.ellipse([cx - 220, 560, cx + 220, 640], outline=rust, width=6)
        d.rectangle([cx - 240, 600, cx - 220, 640], fill=rust)
        d.rectangle([cx + 220, 600, cx + 240, 640], fill=rust)
        # chains hanging from a beam
        d.rectangle([0, 60, w, 84], fill=dark)
        for x in range(160, w, 380):
            length = int(rng.integers(200, 420))
            for y in range(84, length, 26):
                d.ellipse([x - 8, y, x + 8, y + 26], outline=(36, 30, 28, 255), width=5)
            d.polygon([(x - 18, length), (x + 18, length), (x, length + 40)], fill=(36, 30, 28, 255))
    paint(layer, draw)
    return C.save(layer, "furnaces"), w


def iron_floor():
    w = C.width_for(1.0)
    top = 790
    layer = rgba(w, H)
    layer[top:, :, :3] = vertical_gradient(w, H - top, [(0, (64, 52, 44)), (0.4, (46, 38, 34)), (1, (22, 18, 16))])
    layer[top:, :, 3] = 255

    def draw(d, img):
        centre = w / 2
        d.rectangle([0, top, w, top + 5], fill=(30, 24, 22, 255))
        for i in range(-40, 41):
            d.line([centre + i * 100, top + 5, centre + i * 160, H], fill=(36, 28, 24, 255), width=3)
        for y in (830, 880, 940):
            d.line([0, y, w, y], fill=(36, 28, 24, 255), width=3)
        # sand drifted in through the doors
        rng = np.random.default_rng(15)
        for _ in range(26):
            x, y = int(rng.integers(0, w)), int(rng.integers(top + 15, H))
            r = int(rng.integers(30, 120))
            d.ellipse([x - r, y - r // 5, x + r, y + r // 5], fill=(110, 92, 70, 40))
    paint(layer, draw)
    # rust and wear
    wear = C.noise(w, H - top, 90)
    layer[top:, :, 0] += wear * 18
    layer[top:, :, 1] += wear * 8
    # the dawn falling across the floor in bands under the windows
    bands = (np.sin(np.linspace(0, w / 330 * math.tau, w)) * 0.5 + 0.5)[None, :] ** 4
    fade = np.clip(1 - np.arange(H - top) / 170, 0, 1)[:, None]
    for c, v in enumerate(DAWN):
        layer[top:, :, c] += bands * fade * v * 0.12
    return C.save(layer, "floor"), w


def chain_front():
    w, h = 1500, 600
    lay = rgba(w, h)

    def draw(d, img):
        for x, length in ((300, 520), (1100, 380)):
            for y in range(0, length, 34):
                d.ellipse([x - 12, y, x + 12, y + 36], outline=(10, 9, 9, 255), width=8)
    paint(lay, draw, blur=3)
    return C.save(lay, "foreground"), w


def main():
    win, win_w = windows()
    shafts, shafts_w = light_shafts()
    furn, furn_w = furnaces()
    flr, flr_w = iron_floor()
    fore, _ = chain_front()
    vig, _ = C.vignette(0.7)

    layers = [
        layer(win, win_w, 0.1),
        layer(shafts, shafts_w, 0.25, blend="add", pulse=[0.7, 1.0, 0.08]),
        layer(furn, furn_w, 0.45),
        layer(flr, flr_w, 1.0),
        tiled(fore, 1.35, front=True),
        layer(vig, W, 0, front=True),
    ]
    particles = [
        {"area": [-1600, 150, 1600, 800], "rate": 14, "kind": "dust"},
        {"area": [-1600, 150, 1600, 900], "rate": 4, "kind": "dust", "front": True},
    ]
    # what lights the fighters: dawn through the windows up on the left, a cold fill from the right
    lights = [{"at": [-1400, -100], "colour": [255, 190, 140], "strength": 0.6}, {"at": [1200, 500], "colour": [120, 150, 210], "strength": 0.25}]
    C.write("The Old Foundry", layers, particles, order=6, bounds=1450,
            note="The Old Foundry - original WebCherry arena, first pass painted by tools/make_old_foundry_arena.py.",
            lights=lights, ambient=(170, 170, 185))


if __name__ == "__main__":
    main()
