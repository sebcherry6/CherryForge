"""
Makes Cindrex Rooftop - the helipad on top of Cindrex Tower, at night, in the rain. Caldera spread out
below in the crater, its glow lighting the clouds orange from underneath.

    python tools/make_rooftop_arena.py

It rewrites content/arenas/cindrex-rooftop completely.
"""
from arena_paint import *

C = Canvas("cindrex-rooftop", camera=800, seed=11)


def sky():
    w = C.width_for(0.05)
    layer = rgba(w, H)
    layer[..., :3] = vertical_gradient(w, H, [(0, (8, 9, 16)), (0.45, (20, 18, 30)), (0.7, (70, 34, 30)), (1, (120, 52, 34))])
    layer[..., 3] = 255
    # low clouds, lit orange from the city underneath
    clouds = C.noise(w, H, 260, 4)
    band = np.clip(1 - np.abs(np.linspace(0, 1, H)[:, None] - 0.35) / 0.3, 0, 1)
    for c, v in enumerate((150, 70, 46)):
        layer[..., c] += clouds * band * v * 0.35
    return C.save(layer, "sky"), w


def city():
    # the crater rim and Caldera's towers, every window lit
    w = C.width_for(0.15)
    layer = rgba(w, H)

    def draw(d, img):
        rng = np.random.default_rng(3)
        # the far rim of the crater
        points = [(0, 600)]
        for x in range(0, w + 80, 80):
            points.append((x, 560 + int(rng.integers(-30, 30))))
        points += [(w, 700), (0, 700)]
        d.polygon(points, fill=(16, 14, 20, 255))
        # towers in front of it
        x = 0
        while x < w:
            tw = int(rng.integers(40, 110))
            top = int(rng.integers(330, 600))
            d.rectangle([x, top, x + tw, 760], fill=(12, 12, 18, 255))
            for wy in range(top + 10, 740, 14):
                for wx in range(x + 6, x + tw - 6, 10):
                    if rng.random() < 0.35:
                        lit = (255, 190, 120) if rng.random() < 0.8 else (200, 220, 255)
                        d.rectangle([wx, wy, wx + 4, wy + 6], fill=lit + (int(rng.integers(120, 230)),))
            if rng.random() < 0.3:
                d.rectangle([x + tw // 2 - 2, top - 40, x + tw // 2 + 2, top], fill=(12, 12, 18, 255))
            x += tw + int(rng.integers(0, 24))
    paint(layer, draw)
    return C.save(layer, "city"), w


def city_glow(w):
    # the windows again, blurred, so the city breathes a little
    return C.glow_from("city", "city-glow", EMBER, lambda src: (src[..., 0] > 180) & (src[..., 3] > 100), blur=10, boost=1.4)


def roof_kit():
    # what's on the roof behind the helipad: aircon units, a water tank, the antenna mast
    w = C.width_for(0.5)
    layer = rgba(w, H)

    def draw(d, img):
        dark, edge = (20, 20, 26, 255), (54, 50, 58, 255)
        cx = w / 2
        rng = np.random.default_rng(5)
        for side in (-1, 1):
            # aircon blocks
            for i in range(4):
                x = cx + side * (520 + i * 230)
                d.rectangle([x - 80, 640, x + 80, 790], fill=dark)
                d.rectangle([x - 80, 640, x + 80, 648], fill=edge)
                d.ellipse([x - 50, 660, x + 50, 760], outline=edge, width=4)
                for a in range(0, 180, 45):
                    r = math.radians(a)
                    d.line([x - 46 * math.cos(r), 710 - 46 * math.sin(r), x + 46 * math.cos(r), 710 + 46 * math.sin(r)],
                           fill=edge, width=3)
        # the water tank, on legs
        tx = cx - 1350
        d.rectangle([tx - 120, 380, tx + 120, 600], fill=dark)
        d.ellipse([tx - 120, 350, tx + 120, 410], fill=dark)
        for lx in (-100, -30, 40, 110):
            d.rectangle([tx + lx, 600, tx + lx + 12, 790], fill=dark)
        # the antenna mast, with its warning lights
        mx = cx + 1350
        d.polygon([(mx - 60, 790), (mx + 60, 790), (mx + 6, 120), (mx - 6, 120)], fill=dark)
        for y in range(160, 780, 60):
            d.line([mx - 4 - (y - 120) * 0.08, y, mx + 4 + (y - 120) * 0.08, y + 50], fill=edge, width=3)
            d.line([mx + 4 + (y - 120) * 0.08, y, mx - 4 - (y - 120) * 0.08, y + 50], fill=edge, width=3)
        for y in (120, 380):
            d.ellipse([mx - 9, y - 9, mx + 9, y + 9], fill=(255, 40, 40, 255))
        # railing along the edge of the roof
        d.rectangle([0, 700, w, 706], fill=edge)
        for x in range(0, w, 70):
            d.rectangle([x, 700, x + 5, 790], fill=edge)
    paint(layer, draw)
    light_from_below(layer, (120, 60, 40), start=0.6, strength=0.3)
    return C.save(layer, "roof-kit"), w


def beacons(kit_w):
    # the red warning lights, glowing and blinking
    return C.glow_from("roof-kit", "beacons", (255, 50, 40),
                       lambda src: (src[..., 0] > 200) & (src[..., 1] < 80), blur=18, boost=3)


def helipad():
    w = C.width_for(1.0)
    top = 790
    layer = rgba(w, H)
    layer[top:, :, :3] = vertical_gradient(w, H - top, [(0, (36, 34, 42)), (0.4, (24, 24, 30)), (1, (14, 14, 18))])
    layer[top:, :, 3] = 255

    def draw(d, img):
        cx = w / 2
        d.rectangle([0, top, w, top + 4], fill=(70, 66, 74, 255))
        # the yellow H and the circle round it, squashed by the angle
        d.ellipse([cx - 520, 812, cx + 520, 958], outline=(170, 150, 60, 255), width=8)
        d.rectangle([cx - 140, 840, cx - 110, 930], fill=(170, 150, 60, 255))
        d.rectangle([cx + 110, 840, cx + 140, 930], fill=(170, 150, 60, 255))
        d.rectangle([cx - 110, 878, cx + 110, 892], fill=(170, 150, 60, 255))
        # edge lights along the pad
        for x in range(int(cx) % 160, w, 160):
            d.ellipse([x - 4, 800, x + 4, 806], fill=(120, 200, 255, 255))
    paint(layer, draw)

    # it's wet: the city's orange smeared in long streaks down the floor
    streaks = C.noise(w, H - top, 40, 3)
    streaks = np.clip(streaks * 1.6 - 0.7, 0, 1) ** 2
    fade = np.clip(1 - np.arange(H - top) / (H - top), 0, 1)[:, None]
    for c, v in enumerate((255, 140, 80)):
        layer[top:, :, c] += streaks * fade * v * 0.22
    return C.save(layer, "helipad"), w


def rain_front():
    # a wet pipe running across the front, a tile that repeats
    w, h = 1400, 260
    lay = rgba(w, h)

    def draw(d, img):
        d.rectangle([0, 0, w, 34], fill=(10, 10, 14, 255))
        for x in (300, 1000):
            d.rectangle([x, 34, x + 26, 150], fill=(10, 10, 14, 255))
            d.ellipse([x - 8, 140, x + 34, 170], fill=(10, 10, 14, 255))
    paint(lay, draw, blur=2)
    return C.save(lay, "foreground"), w


def main():
    sky_img, sky_w = sky()
    city_img, city_w = city()
    cglow, _ = city_glow(city_w)
    kit, kit_w = roof_kit()
    beacon, _ = beacons(kit_w)
    pad, pad_w = helipad()
    fore, _ = rain_front()
    vig, _ = C.vignette()

    layers = [
        layer(sky_img, sky_w, 0.05),
        layer(city_img, city_w, 0.15),
        layer(cglow, city_w, 0.15, blend="add", pulse=[0.5, 0.9, 0.15]),
        layer(kit, kit_w, 0.5),
        layer(beacon, kit_w, 0.5, blend="add", pulse=[0.0, 1.0, 0.6]),
        layer(pad, pad_w, 1.0),
        tiled(fore, 1.35, front=True),
        layer(vig, W, 0, front=True),
    ]
    particles = [
        {"area": [-1800, -200, 1800, 800], "rate": 90, "kind": "rain"},
        {"area": [-1800, -200, 1800, 900], "rate": 40, "kind": "rain", "front": True},
    ]
    # what lights the fighters: the city glowing low behind, the red warning beacons, cold moonlight from above
    lights = [{"at": [-1500, 700], "colour": [255, 150, 100], "strength": 0.3}, {"at": [1100, 250], "colour": [255, 50, 60], "strength": 0.4, "flicker": 0.6}, {"at": [600, -600], "colour": [150, 180, 255], "strength": 0.35}]
    C.write("Cindrex Rooftop", layers, particles, order=2,
            note="Cindrex Rooftop - original WebCherry arena, first pass painted by tools/make_rooftop_arena.py.",
            lights=lights, ambient=(170, 178, 205))


if __name__ == "__main__":
    main()
