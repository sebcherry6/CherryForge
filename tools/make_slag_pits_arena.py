"""
Makes The Slag Pits - the open mine in the bottom of the crater where Cindrex dumps what the Heart
burns off. Terraced pit walls, cranes with slag buckets, a molten river, cracked black ground, and ash
coming down all the time.

    python tools/make_slag_pits_arena.py

It rewrites content/arenas/slag-pits completely.
"""
from arena_paint import *

C = Canvas("slag-pits", camera=800, seed=23)


def sky():
    w = C.width_for(0.06)
    layer = rgba(w, H)
    layer[..., :3] = vertical_gradient(w, H, [(0, (26, 16, 14)), (0.4, (58, 30, 20)), (0.75, (110, 52, 26)), (1, (150, 70, 30))])
    layer[..., 3] = 255
    # heavy smoke rolling across
    smoke = C.noise(w, H, 220, 4)
    for c, v in enumerate((20, 14, 12)):
        layer[..., c] = layer[..., c] * (1 - smoke * 0.55) + v * smoke * 0.55
    return C.save(layer, "sky"), w


def pit_walls():
    # the terraced walls of the pit, stepping down towards us, with pools glowing on the ledges
    w = C.width_for(0.2)
    layer = rgba(w, H)

    def draw(d, img):
        rng = np.random.default_rng(4)
        for step, (y, shade) in enumerate(((380, 34), (470, 28), (560, 22), (650, 17))):
            points = [(0, H)]
            for x in range(0, w + 60, 60):
                points.append((x, y + int(rng.integers(-18, 18))))
            points.append((w, H))
            d.polygon(points, fill=(shade + 14, shade + 4, shade - 4, 255))
            # a lip of lighter rock along each terrace
            d.line(points[1:-1], fill=(shade + 40, shade + 22, shade + 10, 255), width=3)
            # a few small pools of slag sitting on the ledge, and runs of it down the face
            for _ in range(3):
                i = int(rng.integers(1, len(points) - 2))
                px, py = points[i]
                r = int(rng.integers(18, 40))
                d.ellipse([px - r, py + 2, px + r, py + 2 + max(5, r // 5)], fill=(240, 110, 40, 255))
                d.line([px, py + 6, px + int(rng.integers(-6, 6)), py + int(rng.integers(30, 70))], fill=(200, 80, 30, 255), width=3)
    paint(layer, draw)
    return C.save(layer, "pit-walls"), w


def pools_glow(w):
    return C.glow_from("pit-walls", "pools-glow", EMBER, lambda src: (src[..., 0] > 190) & (src[..., 2] < 90), blur=12, boost=1.5)


def cranes():
    w = C.width_for(0.45)
    layer = rgba(w, H)

    def draw(d, img):
        dark = (16, 12, 12, 255)
        cx = w / 2
        for side in (-1, 1):
            base = cx + side * 700
            # the tower, a lattice
            d.rectangle([base - 30, 140, base + 30, 800], fill=dark)
            for y in range(150, 790, 50):
                d.line([base - 30, y, base + 30, y + 50], fill=(40, 28, 24, 255), width=4)
            # the jib, reaching over the middle
            tip = base - side * 620
            d.polygon([(base, 140), (tip, 170), (tip, 186), (base, 190)], fill=dark)
            d.line([base, 60, tip, 170], fill=dark, width=6)
            d.rectangle([base - 8, 40, base + 8, 150], fill=dark)
            # cable and a slag bucket hanging off it, still dripping
            bx = tip + side * 120
            d.line([bx, 186, bx, 420], fill=dark, width=4)
            d.polygon([(bx - 70, 420), (bx + 70, 420), (bx + 50, 520), (bx - 50, 520)], fill=dark)
            d.ellipse([bx - 70, 410, bx + 70, 432], fill=(240, 120, 50, 255))
            for k in range(3):
                d.line([bx - 20 + k * 20, 520, bx - 22 + k * 20, 560 + k * 12], fill=(240, 120, 50, 255), width=4)
        # a conveyor running across in front of the pit
        d.rectangle([0, 700, w, 720], fill=dark)
        for x in range(0, w, 120):
            d.rectangle([x, 720, x + 14, 800], fill=dark)
    paint(layer, draw)
    light_from_below(layer, MOLTEN, start=0.5, strength=0.4)
    return C.save(layer, "cranes"), w


def cranes_glow(w):
    return C.glow_from("cranes", "slag-glow", EMBER, lambda src: (src[..., 0] > 200) & (src[..., 2] < 100), blur=14, boost=2.5)


def slag_river():
    # a tile of slow molten slag, crusted dark on top
    w, h = 1024, 90
    layer = rgba(w, h)
    n = C.noise(w, h, 70, 4)
    n = (n + n[:, ::-1]) / 2
    crust = np.clip(n * 1.8 - 0.6, 0, 1)
    edge = np.sin(np.linspace(0, math.pi, h))[:, None] ** 0.5
    hot = np.stack([235 + 0 * n, 90 + 90 * (1 - crust), 30 + 40 * (1 - crust)], axis=-1)
    dark = np.array([30, 18, 14], dtype=np.float32)
    colour = hot * (1 - crust[..., None] * 0.85) + dark * crust[..., None] * 0.85
    layer[..., :3] = colour * edge[..., None]
    layer[..., 3] = 255 * edge
    return C.save(layer, "slag-river"), w


def ground():
    w = C.width_for(1.0)
    top = 790
    layer = rgba(w, H)
    layer[top:, :, :3] = vertical_gradient(w, H - top, [(0, (36, 24, 20)), (0.4, (24, 18, 16)), (1, (12, 10, 10))])
    layer[top:, :, 3] = 255

    def draw(d, img):
        rng = np.random.default_rng(9)
        d.rectangle([0, top, w, top + 5], fill=(255, 130, 60, 255))
        # cracks through the crust with the heat showing
        for _ in range(60):
            x = int(rng.integers(0, w))
            y = int(rng.integers(top + 20, H - 10))
            pts = [(x, y)]
            for _ in range(5):
                x += int(rng.integers(-40, 40))
                y += int(rng.integers(-6, 10))
                pts.append((x, min(H - 2, max(top + 10, y))))
            d.line(pts, fill=(250, 110, 40, 255), width=int(rng.integers(2, 4)))
        # rocks
        for _ in range(40):
            x = int(rng.integers(0, w))
            y = int(rng.integers(top + 30, H))
            r = int(rng.integers(6, 20))
            d.ellipse([x - r, y - r // 2, x + r, y + r // 2], fill=(18, 14, 13, 255))
    paint(layer, draw)
    return C.save(layer, "ground"), w


def cracks_glow(w):
    return C.glow_from("ground", "cracks-glow", MOLTEN, lambda src: (src[..., 0] > 200) & (src[..., 2] < 90), blur=8, boost=1.8)


def rocks_front():
    w, h = 1500, 960
    lay = rgba(w, h)

    def draw(d, img):
        d.polygon([(0, 960), (0, 880), (90, 850), (200, 900), (260, 960)], fill=(8, 6, 6, 255))
        d.polygon([(900, 960), (980, 900), (1120, 880), (1200, 960)], fill=(8, 6, 6, 255))
    paint(lay, draw, blur=3)
    return C.save(lay, "foreground"), w


def main():
    sky_img, sky_w = sky()
    walls, walls_w = pit_walls()
    pglow, _ = pools_glow(walls_w)
    crane, crane_w = cranes()
    cglow, _ = cranes_glow(crane_w)
    river, _ = slag_river()
    flr, flr_w = ground()
    crack, _ = cracks_glow(flr_w)
    fore, _ = rocks_front()
    vig, _ = C.vignette(0.8)

    layers = [
        layer(sky_img, sky_w, 0.06, scrollX=0),
        layer(walls, walls_w, 0.2),
        layer(pglow, walls_w, 0.2, blend="add", pulse=[0.5, 1.0, 0.3]),
        layer(crane, crane_w, 0.45),
        layer(cglow, crane_w, 0.45, blend="add", pulse=[0.6, 1.0, 0.5]),
        tiled(river, 0.8, y=724, scrollX=0.35, pulse=[0.85, 1.0, 0.25]),
        layer(flr, flr_w, 1.0),
        layer(crack, flr_w, 1.0, blend="add", pulse=[0.3, 0.9, 0.4]),
        tiled(fore, 1.35, front=True),
        layer(vig, W, 0, front=True),
    ]
    particles = [
        {"area": [-1800, -100, 1800, 700], "rate": 30, "kind": "ash"},
        {"area": [-1800, -100, 1800, 900], "rate": 10, "kind": "ash", "front": True},
        {"area": [-1700, 720, 1700, 800], "rate": 18},
    ]
    # what lights the fighters: the slag river glowing up from below, the cracks in the ground, a hazy orange sky
    lights = [{"at": [0, 1150], "colour": [255, 110, 40], "strength": 0.55, "flicker": 0.12}, {"at": [-300, 900], "colour": [255, 140, 60], "strength": 0.2, "radius": 1400}, {"at": [-800, -200], "colour": [255, 170, 120], "strength": 0.15}]
    C.write("The Slag Pits", layers, particles, order=3,
            note="The Slag Pits - original WebCherry arena, first pass painted by tools/make_slag_pits_arena.py.",
            lights=lights, ambient=(205, 180, 170))


if __name__ == "__main__":
    main()
