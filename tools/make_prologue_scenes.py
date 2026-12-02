"""
Paints first-pass illustrations for The Protocol's prologue: silhouettes and light, no detail -
enough to set the mood until the real panels are drawn. Each one is 1280x720.

    python tools/make_prologue_scenes.py
"""
import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "content", "story", "scenes")
W, H = 1280, 720
RNG = np.random.default_rng(9)

MOLTEN = (240, 91, 53)
CRIMSON = (227, 50, 85)


def sky(top, bottom, glow=None, glow_y=0.85, glow_strength=0.6):
    ys = np.linspace(0, 1, H)[:, None, None]
    img = np.array(top, np.float32) * (1 - ys) + np.array(bottom, np.float32) * ys
    img = np.repeat(img, W, axis=1)
    if glow:
        d = np.clip(1 - np.abs(np.linspace(0, 1, H) - glow_y) / 0.45, 0, 1)[:, None, None] ** 2
        img += np.array(glow, np.float32) * d * glow_strength
    return img


def to_image(arr):
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")


def glow(img, draw_fn, blur, strength=1.0):
    # draw light shapes on their own layer, blur them, and add them on top
    layer = Image.new("RGB", img.size, (0, 0, 0))
    draw_fn(ImageDraw.Draw(layer))
    layer = layer.filter(ImageFilter.GaussianBlur(blur))
    a = np.asarray(img, np.float32) + np.asarray(layer, np.float32) * strength
    return to_image(a)


def grain(img, amount=7):
    a = np.asarray(img, np.float32) + RNG.normal(0, amount, (H, W, 1))
    return to_image(a)


def vignette(img):
    yy, xx = np.mgrid[0:H, 0:W]
    d = np.sqrt(((xx - W / 2) / (W * 0.6)) ** 2 + ((yy - H / 2) / (H * 0.65)) ** 2)
    k = np.clip(1.15 - d * 0.75, 0.25, 1)[..., None]
    return to_image(np.asarray(img, np.float32) * k)


def person(d, x, feet, height, colour=(6, 6, 8), coat=False):
    # a standing silhouette, x = centre, feet = y of the feet
    h = height
    d.ellipse([x - h * 0.06, feet - h, x + h * 0.06, feet - h * 0.88], fill=colour)
    body = [(x - h * 0.11, feet - h * 0.86), (x + h * 0.11, feet - h * 0.86), (x + h * 0.09, feet - h * 0.45), (x - h * 0.09, feet - h * 0.45)]
    d.polygon(body, fill=colour)
    if coat:
        d.polygon([(x - h * 0.1, feet - h * 0.5), (x + h * 0.1, feet - h * 0.5), (x + h * 0.15, feet - h * 0.12), (x - h * 0.15, feet - h * 0.12)], fill=colour)
    d.polygon([(x - h * 0.09, feet - h * 0.46), (x - h * 0.01, feet - h * 0.46), (x - h * 0.03, feet), (x - h * 0.1, feet)], fill=colour)
    d.polygon([(x + h * 0.01, feet - h * 0.46), (x + h * 0.09, feet - h * 0.46), (x + h * 0.1, feet), (x + h * 0.03, feet)], fill=colour)
    d.polygon([(x - h * 0.11, feet - h * 0.84), (x - h * 0.16, feet - h * 0.84), (x - h * 0.15, feet - h * 0.42), (x - h * 0.11, feet - h * 0.42)], fill=colour)
    d.polygon([(x + h * 0.11, feet - h * 0.84), (x + h * 0.16, feet - h * 0.84), (x + h * 0.15, feet - h * 0.42), (x + h * 0.11, feet - h * 0.42)], fill=colour)


def caldera():
    img = to_image(sky((6, 5, 8), (40, 14, 10), MOLTEN, 0.9, 0.9))
    d = ImageDraw.Draw(img)
    # crater walls
    d.polygon([(0, 380), (260, 470), (420, 520), (0, 720)], fill=(12, 8, 8))
    d.polygon([(W, 360), (1000, 470), (860, 520), (W, 720)], fill=(12, 8, 8))
    # the city: towers packed into the crater, the Cindrex tower in the middle
    rng = np.random.default_rng(3)
    for _ in range(140):
        x = rng.integers(140, W - 140)
        w = rng.integers(14, 46)
        h = rng.integers(60, 260) * (1.4 - abs(x - W / 2) / W)
        d.rectangle([x, 640 - h, x + w, 720], fill=(10, 8, 9))
    d.polygon([(610, 640), (622, 120), (640, 60), (658, 120), (670, 640)], fill=(8, 6, 7))
    img = glow(img, lambda g: g.ellipse([200, 600, 1080, 860], fill=(200, 70, 30)), 80, 0.9)
    # windows
    d = ImageDraw.Draw(img)
    for _ in range(900):
        x, y = rng.integers(160, W - 160), rng.integers(420, 700)
        if img.getpixel((int(x), int(y)))[0] < 40:
            d.point((int(x), int(y)), fill=(255, 170, 90))
    img = glow(img, lambda g: g.ellipse([628, 50, 652, 74], fill=CRIMSON), 10, 1.5)
    return vignette(grain(img))


def lab():
    img = to_image(sky((4, 8, 10), (10, 14, 16)))
    d = ImageDraw.Draw(img)
    tanks = [(250, 0.8), (640, 1.0), (1030, 0.8)]
    for x, s in tanks:
        w, top, bottom = 150 * s, 120, 640
        d.rectangle([x - w / 2 - 14, top - 40, x + w / 2 + 14, top], fill=(14, 16, 18))
        d.rectangle([x - w / 2 - 14, bottom, x + w / 2 + 14, bottom + 50], fill=(14, 16, 18))
        d.rectangle([x - w / 2, top, x + w / 2, bottom], fill=(40, 24, 18))
    img = glow(img, lambda g: [g.rectangle([x - 75 * s, 120, x + 75 * s, 640], fill=(220, 90, 40)) for x, s in tanks], 30, 0.8)
    d = ImageDraw.Draw(img)
    # figures in the tanks, one with a hand on the glass
    for x, s in tanks:
        person(d, x, 600, 360 * s, colour=(30, 10, 6))
    d.line([(700, 330), (712, 300), (720, 360), (706, 395)], fill=(255, 230, 200), width=3)
    # Kade and the doctor in the foreground, backs to us
    person(d, 360, 760, 520, colour=(3, 3, 4))
    person(d, 920, 760, 470, colour=(3, 3, 4), coat=True)
    return vignette(grain(img, 6))


def alarm():
    img = to_image(sky((70, 8, 12), (26, 3, 5)))
    d = ImageDraw.Draw(img)
    # a corridor running away from us
    d.polygon([(0, 0), (520, 260), (520, 470), (0, 720)], fill=(30, 5, 7))
    d.polygon([(W, 0), (760, 260), (760, 470), (W, 720)], fill=(30, 5, 7))
    d.polygon([(0, 720), (520, 470), (760, 470), (W, 720)], fill=(18, 3, 4))
    img = glow(img, lambda g: [g.ellipse([cx - 30, cy - 12, cx + 30, cy + 12], fill=(255, 40, 50))
                               for cx, cy in ((200, 130), (420, 220), (1080, 130), (860, 220))], 22, 1.6)
    d = ImageDraw.Draw(img)
    # Enforcers at the end of the corridor, Kade in front
    for x in (580, 640, 700):
        person(d, x, 470, 150, colour=(10, 2, 3))
        d.rectangle([x - 6, 470 - 150 * 0.93, x + 6, 470 - 150 * 0.91], fill=(255, 60, 80))
    person(d, 640, 800, 620, colour=(2, 1, 1))
    return vignette(grain(img, 8))


def broadcast():
    img = to_image(sky((4, 4, 6), (12, 8, 10), CRIMSON, 0.5, 0.25))
    img = glow(img, lambda g: g.rectangle([200, 80, 1080, 560], fill=(120, 40, 50)), 60, 0.8)
    d = ImageDraw.Draw(img)
    d.rectangle([220, 100, 1060, 540], fill=(40, 12, 18))
    d.rectangle([220, 100, 1060, 540], outline=(90, 30, 40), width=4)
    # Sera Vane on the screen: a sharp silhouette and a big FORGE sign
    person(d, 760, 600, 520, colour=(12, 4, 6))
    img = glow(img, lambda g: g.rectangle([300, 160, 560, 180], fill=MOLTEN), 8, 1.5)
    d = ImageDraw.Draw(img)
    d.rectangle([300, 200, 520, 214], fill=(160, 60, 40))
    d.rectangle([300, 230, 480, 244], fill=(120, 44, 30))
    # crowd in front of the screen
    rng = np.random.default_rng(5)
    for _ in range(80):
        x = rng.integers(-20, W + 20)
        person(d, x, 760 + rng.integers(0, 40), rng.integers(200, 300), colour=(2, 2, 3))
    return vignette(grain(img, 6))


def rooftop():
    img = to_image(sky((5, 4, 8), (60, 20, 12), MOLTEN, 1.0, 0.8))
    d = ImageDraw.Draw(img)
    rng = np.random.default_rng(8)
    for _ in range(160):
        x = rng.integers(0, W)
        h = rng.integers(40, 200)
        d.rectangle([x, 560 - h, x + rng.integers(10, 40), 720], fill=(14, 7, 6))
    # the tower roof edge and Temper standing on it
    d.polygon([(0, 600), (W, 560), (W, 720), (0, 720)], fill=(4, 3, 3))
    person(d, 830, 575, 330, colour=(3, 2, 2))
    # embers rising past
    d = ImageDraw.Draw(img)
    for _ in range(120):
        x, y = rng.integers(0, W), rng.integers(0, 600)
        r = rng.integers(1, 3)
        d.ellipse([x - r, y - r, x + r, y + r], fill=(255, 150 + rng.integers(0, 80), 70))
    return vignette(grain(img))


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, fn in (("caldera", caldera), ("lab", lab), ("alarm", alarm), ("broadcast", broadcast), ("rooftop", rooftop)):
        # JPEG: these are paintings full of grain, which PNG stores very badly
        fn().save(os.path.join(OUT, name + ".jpg"), quality=90, subsampling=0, optimize=True)
        print("painted", name)


if __name__ == "__main__":
    main()
