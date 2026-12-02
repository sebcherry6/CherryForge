"""
Paints first-pass illustrations for The Protocol's chapter 1, "Fresh meat": the Forge from the
fighters' tunnel, Grind under the spotlight, and the locker room after. Same style and helpers as the
prologue's scenes. Each one is 1280x720.

    python tools/make_chapter1_scenes.py
"""
from make_prologue_scenes import *


def forge_gate():
    # looking out of the fighters' tunnel at the arena: tiers of crowd, the Heart in its cage above
    img = to_image(sky((8, 4, 6), (50, 14, 10), MOLTEN, 0.95, 0.9))
    d = ImageDraw.Draw(img)
    rng = np.random.default_rng(11)
    # the stands, row on row of heads
    for row in range(9):
        y = 210 + row * 34
        for x in range(-20, W + 20, 18):
            r = 7 + row * 0.7
            d.ellipse([x + rng.integers(-4, 4) - r, y - r, x + r, y + r], fill=(14 + row, 7, 7))
    # the arena floor and the molten channel across it
    d.polygon([(0, 560), (W, 560), (W, 720), (0, 720)], fill=(16, 9, 8))
    img = glow(img, lambda g: g.rectangle([0, 600, W, 626], fill=(255, 110, 40)), 18, 1.4)
    # the Heart in its cage
    img = glow(img, lambda g: g.ellipse([580, 110, 700, 230], fill=CRIMSON), 44, 1.8)
    d = ImageDraw.Draw(img)
    for i in range(7):
        x = 590 + i * 16
        d.line([(x, 60), (x, 250)], fill=(20, 8, 10), width=3)
    d.line([(590, 60), (686, 60)], fill=(20, 8, 10), width=5)
    d.polygon([(626, 140), (654, 140), (666, 172), (640, 208), (614, 172)], fill=(255, 90, 110))
    # the tunnel mouth framing it all, Kade walking out
    d.polygon([(0, 0), (W, 0), (W, 720), (1110, 720), (1080, 30), (200, 30), (170, 720), (0, 720)], fill=(5, 3, 4))
    person(d, 640, 780, 470, colour=(3, 2, 2))
    return vignette(grain(img))


def grind_spotlight():
    # one spotlight from above, a heavy man in a hood rolling his shoulders, the crowd in the dark
    img = to_image(sky((4, 3, 4), (16, 8, 8)))
    img = glow(img, lambda g: g.polygon([(560, 0), (720, 0), (900, 720), (380, 720)], fill=(150, 110, 80)), 30, 0.7)
    img = glow(img, lambda g: g.ellipse([430, 620, 850, 720], fill=(200, 150, 110)), 30, 0.8)
    d = ImageDraw.Draw(img)
    # Grind: wider than the standard silhouette, hood up, taped fists
    person(d, 640, 680, 470, colour=(8, 5, 4))
    d.ellipse([640 - 58, 680 - 470 - 10, 640 + 58, 680 - 470 + 92], fill=(8, 5, 4))
    d.polygon([(640 - 130, 680 - 400), (640 + 130, 680 - 400), (640 + 92, 680 - 230), (640 - 92, 680 - 230)], fill=(8, 5, 4))
    for x in (640 - 100, 640 + 100):
        d.ellipse([x - 20, 680 - 250, x + 20, 680 - 210], fill=(200, 190, 175))
    rng = np.random.default_rng(12)
    for _ in range(70):
        x = rng.integers(-20, W + 20)
        if 380 < x < 900:
            continue
        person(d, x, 760 + rng.integers(0, 40), rng.integers(220, 320), colour=(2, 2, 2))
    return vignette(grain(img, 8))


def locker_room():
    # a strip light, a bench, steam, and someone sitting with his head down
    img = to_image(sky((8, 9, 10), (18, 16, 16)))
    img = glow(img, lambda g: g.rectangle([300, 60, 980, 72], fill=(220, 210, 190)), 25, 1.2)
    d = ImageDraw.Draw(img)
    for i in range(9):
        x = 60 + i * 130
        d.rectangle([x, 140, x + 112, 520], fill=(24, 24, 26))
        d.rectangle([x + 8, 170, x + 104, 180], fill=(14, 14, 16))
        d.rectangle([x + 8, 200, x + 104, 210], fill=(14, 14, 16))
    d.rectangle([0, 520, W, 720], fill=(12, 11, 11))
    d.rectangle([260, 560, 1020, 586], fill=(30, 24, 20))
    # Grind sitting on the bench, Kade standing in the doorway light on the right
    d.ellipse([500, 400, 560, 456], fill=(5, 4, 4))
    d.polygon([(470, 440), (590, 440), (600, 570), (460, 570)], fill=(5, 4, 4))
    d.ellipse([462, 520, 498, 552], fill=(190, 180, 165))
    d.ellipse([562, 520, 598, 552], fill=(190, 180, 165))
    img = glow(img, lambda g: g.rectangle([1100, 160, 1240, 560], fill=(240, 110, 50)), 40, 0.9)
    d = ImageDraw.Draw(img)
    person(d, 1170, 560, 380, colour=(4, 3, 3))
    return vignette(grain(img, 6))


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, fn in (("forge-gate", forge_gate), ("grind", grind_spotlight), ("locker-room", locker_room)):
        # JPEG: these are paintings full of grain, which PNG stores very badly
        fn().save(os.path.join(OUT, name + ".jpg"), quality=90, subsampling=0, optimize=True)
        print("painted", name)


if __name__ == "__main__":
    main()
