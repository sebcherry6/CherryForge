"""
Makes The Pit - the underground fight club in the crater districts where Grind was champion for nine
years. A brick cellar, a crowd packed behind chain-link, bare bulbs on wires, and a ring painted on the
concrete. Smaller than the Forge Floor - the walls are closer.

    python tools/make_the_pit_arena.py

It rewrites content/arenas/the-pit completely.
"""
from arena_paint import *

C = Canvas("the-pit", camera=420, seed=31)

BULB = (255, 196, 120)


def brick_wall():
    w = C.width_for(0.1)
    layer = rgba(w, H)
    layer[..., :3] = vertical_gradient(w, H, [(0, (14, 10, 10)), (0.6, (34, 22, 18)), (1, (26, 18, 16))])
    layer[..., 3] = 255

    def draw(d, img):
        rng = np.random.default_rng(6)
        for row, y in enumerate(range(0, H, 34)):
            offset = 40 if row % 2 else 0
            for x in range(-offset, w, 80):
                shade = int(rng.integers(26, 44))
                d.rectangle([x + 2, y + 2, x + 78, y + 32], fill=(shade + 10, shade - 4, shade - 8, 255))
        # old paint on the wall: a big circle and a tally of fights
        cx = w / 2
        d.ellipse([cx - 160, 120, cx + 160, 440], outline=(120, 30, 34, 160), width=18)
        for i in range(9):
            d.line([cx - 300 + i * 18, 160, cx - 300 + i * 18, 240], fill=(190, 180, 160, 120), width=6)
        d.line([cx - 310, 230, cx - 140, 170], fill=(190, 180, 160, 120), width=6)
    paint(layer, draw)
    noise = C.noise(w, H, 60)
    layer[..., :3] *= (0.75 + noise * 0.35)[..., None]
    return C.save(layer, "bricks"), w


def crowd():
    w = C.width_for(0.35)
    layer = rgba(w, H)

    def draw(d, img):
        rng = np.random.default_rng(8)
        # three rows of people, the front ones bigger and lower
        for row, (base, size, shade) in enumerate(((560, 26, 18), (620, 32, 14), (690, 40, 10))):
            x = int(rng.integers(-20, 20))
            while x < w:
                s = size + int(rng.integers(-4, 6))
                y = base + int(rng.integers(-8, 8))
                c = (shade, shade - 2, shade, 255)
                d.ellipse([x - s * 0.45, y - s * 2.3, x + s * 0.45, y - s * 1.4], fill=c)
                d.rounded_rectangle([x - s * 0.8, y - s * 1.45, x + s * 0.8, y + s * 2], radius=int(s * 0.4), fill=c)
                if rng.random() < 0.25:
                    # a fist in the air
                    d.line([x + s * 0.6, y - s, x + s * 0.9, y - s * 2.6], fill=c, width=int(s * 0.35))
                x += int(s * 1.5 + rng.integers(0, 16))
    paint(layer, draw)
    light_from_below(layer, BULB, start=0.5, strength=0.25)
    return C.save(layer, "crowd"), w


def fence():
    w = C.width_for(0.6)
    layer = rgba(w, H)

    def draw(d, img):
        mesh = (70, 70, 74, 150)
        for x in range(-400, w + 400, 26):
            d.line([x, 420, x + 360, 790], fill=mesh, width=2)
            d.line([x + 360, 420, x, 790], fill=mesh, width=2)
        d.rectangle([0, 410, w, 424], fill=(40, 40, 44, 255))
        for x in range(0, w, 300):
            d.rectangle([x, 400, x + 14, 790], fill=(36, 36, 40, 255))
    paint(layer, draw)
    return C.save(layer, "fence"), w


def bulbs():
    w = C.width_for(0.8)
    layer = rgba(w, H)

    def draw(d, img):
        for x in range(80, w, 260):
            drop = 120 + (x * 7) % 90
            d.line([x, 0, x, drop], fill=(20, 18, 18, 255), width=3)
            d.rectangle([x - 8, drop, x + 8, drop + 12], fill=(30, 28, 28, 255))
            d.ellipse([x - 12, drop + 10, x + 12, drop + 36], fill=(255, 220, 150, 255))
    paint(layer, draw)
    return C.save(layer, "bulbs"), w


def bulb_glow(w):
    return C.glow_from("bulbs", "bulb-glow", BULB, lambda src: (src[..., 0] > 220) & (src[..., 1] > 180), blur=36, boost=1.6)


def concrete():
    w = C.width_for(1.0)
    top = 790
    layer = rgba(w, H)
    layer[top:, :, :3] = vertical_gradient(w, H - top, [(0, (70, 64, 58)), (0.4, (52, 48, 44)), (1, (26, 24, 22))])
    layer[top:, :, 3] = 255

    def draw(d, img):
        cx = w / 2
        d.rectangle([0, top, w, top + 5], fill=(30, 28, 26, 255))
        # the ring painted on the floor, worn
        d.ellipse([cx - 900, 805, cx + 900, 975], outline=(150, 40, 40, 200), width=10)
        d.line([cx, 812, cx, 960], fill=(150, 40, 40, 140), width=6)
        # stains
        rng = np.random.default_rng(12)
        for _ in range(30):
            x, y = int(rng.integers(0, w)), int(rng.integers(top + 20, H))
            r = int(rng.integers(10, 50))
            d.ellipse([x - r, y - r // 3, x + r, y + r // 3], fill=(40, 34, 30, 50))
    paint(layer, draw)
    # the bulbs' light pooling on the floor
    pool = np.clip(1 - np.arange(H - top) / 120, 0, 1)[:, None] ** 2
    for c, v in enumerate(BULB):
        layer[top:, :, c] += pool * v * 0.12
    return C.save(layer, "concrete"), w


def cage_front():
    # the cage's corner posts, just off each side of the screen - they slide in at the edges
    # when the fight moves towards them, never over the middle
    w, h = 2800, 960
    lay = rgba(w, h)

    def draw(d, img):
        for x in (w / 2 - 1170, w / 2 + 1130):
            d.rectangle([x, 0, x + 40, 960], fill=(14, 14, 16, 255))
            for y in range(40, 960, 160):
                d.rectangle([x - 8, y, x + 48, y + 16], fill=(20, 20, 22, 255))
    paint(lay, draw, blur=3)
    return C.save(lay, "foreground"), w


def main():
    wall, wall_w = brick_wall()
    people, people_w = crowd()
    mesh, mesh_w = fence()
    bulb_img, bulb_w = bulbs()
    bglow, _ = bulb_glow(bulb_w)
    flr, flr_w = concrete()
    fore, fore_w = cage_front()
    vig, _ = C.vignette(0.8)

    layers = [
        layer(wall, wall_w, 0.1),
        layer(people, people_w, 0.35),
        layer(mesh, mesh_w, 0.6),
        layer(bulb_img, bulb_w, 0.8),
        layer(bglow, bulb_w, 0.8, blend="add", pulse=[0.75, 1.0, 0.7]),
        layer(flr, flr_w, 1.0),
        layer(fore, fore_w, 1.4, front=True),
        layer(vig, W, 0, front=True),
    ]
    particles = [
        {"area": [-1200, 100, 1200, 780], "rate": 10, "kind": "dust"},
        {"area": [-1200, 100, 1200, 900], "rate": 3, "kind": "dust", "front": True},
    ]
    # what lights the fighters: two bare bulbs over the ring
    lights = [{"at": [-250, 150], "colour": [255, 205, 140], "strength": 0.45, "flicker": 0.08}, {"at": [500, 150], "colour": [255, 205, 140], "strength": 0.3, "flicker": 0.1}]
    C.write("The Pit", layers, particles, order=5, bounds=1150, start=(-260, 260),
            note="The Pit - original WebCherry arena, first pass painted by tools/make_the_pit_arena.py.",
            lights=lights, ambient=(185, 165, 145))


if __name__ == "__main__":
    main()
