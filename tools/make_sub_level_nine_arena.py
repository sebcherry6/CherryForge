"""
Makes Sub-Level Nine - the lab under Cindrex Tower where the Forge Protocol is done to people. White
tiles and cold light, a row of tanks full of crimson Heart fluid with shapes floating in them, and in
the middle the one from the prologue, cracked from the inside. Torn cables spit sparks; the ceiling
lights flicker.

    python tools/make_sub_level_nine_arena.py

It rewrites content/arenas/sub-level-nine completely.
"""
from arena_paint import *

C = Canvas("sub-level-nine", camera=600, seed=9)

COLD = (170, 200, 220)


def back_wall():
    w = C.width_for(0.15)
    layer = rgba(w, H)
    layer[..., :3] = vertical_gradient(w, H, [(0, (14, 16, 20)), (0.5, (30, 34, 40)), (1, (20, 22, 26))])
    layer[..., 3] = 255

    def draw(d, img):
        # big wall tiles
        for x in range(0, w, 120):
            d.line([x, 0, x, H], fill=(22, 24, 30, 255), width=3)
        for y in range(0, H, 120):
            d.line([0, y, w, y], fill=(22, 24, 30, 255), width=3)
        # the sign over everything
        cx = w / 2
        d.rectangle([cx - 160, 90, cx + 160, 150], fill=(26, 28, 34, 255))
        d.rectangle([cx - 150, 100, cx + 150, 140], outline=(120, 30, 40, 255), width=3)
        for i in range(9):
            d.rectangle([cx - 120 + i * 28, 110, cx - 104 + i * 28, 130], fill=(160, 40, 52, 255))
    paint(layer, draw)
    return C.save(layer, "back-wall"), w


def tanks():
    w = C.width_for(0.4)
    layer = rgba(w, H)
    cx = w / 2

    def tank(d, x, top, broken=False):
        # the casing, the glass, the fluid, and someone floating in it
        d.rectangle([x - 90, top - 40, x + 90, top], fill=(36, 38, 44, 255))
        d.rectangle([x - 90, 760, x + 90, 800], fill=(36, 38, 44, 255))
        d.rectangle([x - 76, top, x + 76, 760], fill=(90, 14, 30, 255))
        for y in range(top + 20, 760, 40):
            d.ellipse([x - 8 + (y % 3) * 6, y, x + 2 + (y % 3) * 6, y + 10], fill=(200, 60, 80, 200))
        if not broken:
            # a shape floating, arms out
            d.ellipse([x - 16, top + 140, x + 16, top + 176], fill=(40, 6, 14, 255))
            d.rectangle([x - 14, top + 176, x + 14, top + 300], fill=(40, 6, 14, 255))
            d.line([x - 14, top + 190, x - 46, top + 260], fill=(40, 6, 14, 255), width=10)
            d.line([x + 14, top + 190, x + 46, top + 260], fill=(40, 6, 14, 255), width=10)
            d.line([x - 8, top + 300, x - 16, top + 400], fill=(40, 6, 14, 255), width=12)
            d.line([x + 8, top + 300, x + 16, top + 400], fill=(40, 6, 14, 255), width=12)
        else:
            # empty, the glass smashed outwards, the fluid gone to a puddle
            d.rectangle([x - 76, top, x + 76, 760], fill=(20, 22, 26, 255))
            d.rectangle([x - 76, 700, x + 76, 760], fill=(90, 14, 30, 255))
            for a, length in ((-60, 140), (-20, 180), (25, 160), (70, 120), (120, 150), (160, 110)):
                r = math.radians(a)
                d.line([x, top + 260, x + length * math.cos(r), top + 260 + length * math.sin(r)], fill=(200, 230, 240, 200), width=3)
            d.polygon([(x - 30, top + 230), (x + 10, top + 250), (x - 10, top + 290)], fill=(200, 230, 240, 120))
        # glass highlight
        d.line([x - 60, top + 10, x - 60, 750], fill=(230, 240, 255, 60), width=6)

    def draw(d, img):
        for i in range(-6, 7):
            x = cx + i * 250
            tank(d, x, 300, broken=(i == 0))
        # pipes and cables along the top
        d.rectangle([0, 200, w, 216], fill=(30, 32, 38, 255))
        d.rectangle([0, 230, w, 240], fill=(30, 32, 38, 255))
        rng = np.random.default_rng(2)
        for _ in range(16):
            x = int(rng.integers(0, w))
            sag = int(rng.integers(40, 120))
            d.arc([x, 210 - sag // 2, x + 200, 210 + sag], 0, 180, fill=(14, 14, 18, 255), width=5)
    paint(layer, draw)
    return C.save(layer, "tanks"), w


def tank_glow(w):
    return C.glow_from("tanks", "tank-glow", CRIMSON, lambda src: (src[..., 0] > 80) & (src[..., 1] < 40) & (src[..., 3] > 200),
                       blur=30, boost=0.9)


def ceiling_lights():
    # cold strip lights hanging over the floor; the glow layer flickers
    w = C.width_for(0.7)
    layer = rgba(w, H)

    def draw(d, img):
        for x in range(100, w, 340):
            d.line([x, 0, x, 60], fill=(30, 32, 38, 255), width=3)
            d.line([x + 140, 0, x + 140, 60], fill=(30, 32, 38, 255), width=3)
            d.rectangle([x - 10, 60, x + 150, 76], fill=(40, 44, 50, 255))
            d.rectangle([x, 72, x + 140, 80], fill=(230, 245, 255, 255))
    paint(layer, draw)
    return C.save(layer, "lights"), w


def lights_glow(w):
    return C.glow_from("lights", "lights-glow", COLD, lambda src: (src[..., 0] > 200) & (src[..., 2] > 220), blur=40, boost=1.2)


def lab_floor():
    w = C.width_for(1.0)
    top = 790
    layer = rgba(w, H)
    layer[top:, :, :3] = vertical_gradient(w, H - top, [(0, (120, 128, 136)), (0.35, (80, 86, 94)), (1, (40, 44, 50))])
    layer[top:, :, 3] = 255

    def draw(d, img):
        centre = w / 2
        d.rectangle([0, top, w, top + 6], fill=(30, 32, 36, 255))
        for i in range(-40, 41):
            d.line([centre + i * 110, top + 6, centre + i * 170, H], fill=(60, 64, 70, 255), width=2)
        for y in (830, 880, 940):
            d.line([0, y, w, y], fill=(60, 64, 70, 255), width=2)
        # drains, and crimson where the tank fluid ran out across the floor
        for gx in range(-2, 3):
            d.ellipse([centre + gx * 500 - 26, 860, centre + gx * 500 + 26, 876], fill=(30, 30, 34, 255))
        d.ellipse([centre - 260, 800, centre + 200, 860], fill=(120, 18, 36, 220))
        d.ellipse([centre - 120, 840, centre + 340, 900], fill=(110, 16, 32, 200))
    paint(layer, draw)
    # cold reflections of the lights in the polish
    shine = np.clip(1 - np.abs(np.arange(H - top) - 30) / 40, 0, 1)[:, None] ** 2
    for c, v in enumerate(COLD):
        layer[top:, :, c] += shine * v * 0.15
    return C.save(layer, "floor"), w


def cables_front():
    w, h = 1300, 400
    lay = rgba(w, h)

    def draw(d, img):
        for x, drop in ((200, 260), (260, 180), (900, 330)):
            d.line([x, 0, x + 20, drop], fill=(8, 8, 10, 255), width=8)
            d.line([x + 20, drop, x + 40, drop + 20], fill=(8, 8, 10, 255), width=6)
    paint(lay, draw, blur=2)
    return C.save(lay, "foreground"), w


def main():
    wall, wall_w = back_wall()
    tank_img, tank_w = tanks()
    tglow, _ = tank_glow(tank_w)
    lights, lights_w = ceiling_lights()
    lglow, _ = lights_glow(lights_w)
    flr, flr_w = lab_floor()
    fore, _ = cables_front()
    vig, _ = C.vignette(0.7)

    layers = [
        layer(wall, wall_w, 0.15),
        layer(tank_img, tank_w, 0.4),
        layer(tglow, tank_w, 0.4, blend="add", pulse=[0.5, 0.9, 0.2]),
        layer(lights, lights_w, 0.7),
        # a fast, shallow pulse reads as fluorescent flicker
        layer(lglow, lights_w, 0.7, blend="add", pulse=[0.55, 0.8, 3.5]),
        layer(flr, flr_w, 1.0),
        tiled(fore, 1.3, front=True),
        layer(vig, W, 0, front=True),
    ]
    particles = [
        {"area": [-1400, 200, 1400, 260], "rate": 1.5, "kind": "sparks"},
        {"area": [-1400, 20, 1400, 300], "rate": 0.8, "kind": "sparks", "front": True},
        {"area": [-1400, 300, 1400, 800], "rate": 6, "kind": "dust"},
    ]
    # what lights the fighters: the crimson tanks behind, the flickering strip lights overhead
    lights = [{"at": [0, 450], "colour": [230, 50, 80], "strength": 0.4}, {"at": [0, -150], "colour": [200, 230, 255], "strength": 0.45, "flicker": 0.4}]
    C.write("Sub-Level Nine", layers, particles, order=4, bounds=1300,
            note="Sub-Level Nine - original WebCherry arena, first pass painted by tools/make_sub_level_nine_arena.py.",
            lights=lights, ambient=(165, 182, 192))


if __name__ == "__main__":
    main()
