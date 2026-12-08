"""
Paints first-pass pictures for the Survival Circuit endings: one shared picture of Crucible going
down, then two for every fighter - the moment at the Heart, and where they end up after. The
fighters are cut out of their own sprites, so you can tell who's who from the shape alone.
Same style and helpers as the story scenes. Each one is 1280x720.

    python tools/make_ending_scenes.py
"""
from make_prologue_scenes import *

ENDINGS = os.path.join(ROOT, "content", "survival", "endings")
FIGHTERS = os.path.join(ROOT, "content", "fighters")

HEART = (255, 96, 120)
DAWN = (255, 170, 110)
COLD = (120, 170, 230)
WHITE_HOT = (255, 236, 210)


# ---- the fighters, cut out of their sprites ----------------------------------------------------

def silhouette(fighter, sprite, height, flip=False):
    """The fighter's shape as a mask, cropped to the figure and scaled so it's `height` pixels tall."""
    image = Image.open(os.path.join(FIGHTERS, fighter, "sprites", sprite + ".png")).convert("RGBA")
    alpha = np.array(image.getchannel("A"))
    alpha[:30, :100] = 0  # the greybox frame label in the corner
    ys, xs = np.nonzero(alpha > 8)
    mask = Image.fromarray(alpha).crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    scale = height / mask.height
    mask = mask.resize((max(1, int(mask.width * scale)), int(height)), Image.LANCZOS)
    return mask.transpose(Image.FLIP_LEFT_RIGHT) if flip else mask


def fighter(img, who, sprite, x, feet, height, rim=MOLTEN, side=(1, -0.4), fill=(4, 3, 3), flip=False, rim_strength=1.4):
    """Puts a fighter in the picture: a dark shape, lit round the edge from `side` in the `rim` colour."""
    mask = silhouette(who, sprite, height, flip)
    left, top = int(x - mask.width / 2), int(feet - mask.height)

    full = Image.new("L", img.size, 0)
    full.paste(mask, (left, top))
    body = np.asarray(full, np.float32) / 255

    # the rim: where the shape is, but not where it would be if it moved a little towards the light
    dx, dy = int(round(side[0] * height * 0.012)), int(round(side[1] * height * 0.012))
    shifted = np.roll(np.roll(body, -dy, axis=0), -dx, axis=1)
    edge = np.clip(body - shifted, 0, 1)
    edge = np.asarray(Image.fromarray((edge * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255

    a = np.asarray(img, np.float32)
    a = a * (1 - body[..., None]) + np.array(fill, np.float32) * body[..., None]
    a += np.array(rim, np.float32) * edge[..., None] * rim_strength
    return to_image(a)


def heart(img, cx, cy, size, colour=HEART, cage=True, strength=1.8, dark=False):
    """The Heart: a burning crystal, in its cage unless the cage has been opened."""
    if not dark:
        img = glow(img, lambda g: g.ellipse([cx - size, cy - size, cx + size, cy + size], fill=colour), size * 0.45, strength)
    d = ImageDraw.Draw(img)
    s = size * 0.3
    core = (40, 40, 52) if dark else tuple(min(255, c + 40) for c in colour)
    d.polygon([(cx - s, cy - s * 0.9), (cx + s, cy - s * 0.9), (cx + s * 1.4, cy), (cx, cy + s * 1.6), (cx - s * 1.4, cy)], fill=core)
    if cage:
        for i in range(-3, 4):
            d.line([(cx + i * s * 0.75, cy - size * 1.4), (cx + i * s * 0.75, cy + size * 1.1)], fill=(20, 8, 10), width=3)
        d.line([(cx - s * 2.4, cy - size * 1.4), (cx + s * 2.4, cy - size * 1.4)], fill=(20, 8, 10), width=5)
    return img


def crowd(d, top, rows, colour, rng, spacing=18, start=7):
    for row in range(rows):
        y = top + row * 30
        for x in range(-20, W + 20, spacing):
            r = start + row * 0.8
            d.ellipse([x + rng.integers(-4, 4) - r, y - r, x + r, y + r], fill=tuple(c + row for c in colour))


def stars(img, count, rng, top=0, bottom=360):
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x, y = int(rng.integers(0, W)), int(rng.integers(top, bottom))
        v = int(rng.integers(120, 255))
        d.point((x, y), fill=(v, v, min(255, v + 20)))
    return img


def skyline(d, rng, base, low, high, colour, count=150):
    for _ in range(count):
        x = int(rng.integers(-20, W))
        h = int(rng.integers(low, high))
        d.rectangle([x, base - h, x + int(rng.integers(12, 44)), H], fill=colour)


def finish(img, amount=7):
    return vignette(grain(img, amount))


# ---- shared ------------------------------------------------------------------------------------

def crucible_falls():
    # the Forge Floor after the last fight: Crucible on the floor, the cage open, the Heart burning white
    img = to_image(sky((10, 4, 6), (60, 16, 10), MOLTEN, 0.95, 0.9))
    d = ImageDraw.Draw(img)
    crowd(d, 230, 8, (14, 7, 7), np.random.default_rng(21))
    d.polygon([(0, 560), (W, 560), (W, H), (0, H)], fill=(16, 9, 8))
    img = glow(img, lambda g: g.rectangle([0, 598, W, 620], fill=(255, 110, 40)), 18, 1.2)
    img = heart(img, 640, 150, 90, WHITE_HOT, cage=False, strength=2.0)
    img = fighter(img, "crucible", "fall-4", 560, 650, 180, rim=WHITE_HOT, side=(0.3, -1), fill=(10, 5, 4))
    return finish(img)


# ---- one pair per fighter ----------------------------------------------------------------------

def temper_1():
    # under the Heart, fist up, about to put it out
    img = to_image(sky((8, 4, 6), (40, 10, 10), HEART, 0.25, 0.6))
    d = ImageDraw.Draw(img)
    d.polygon([(0, 600), (W, 600), (W, H), (0, H)], fill=(10, 6, 6))
    img = heart(img, 640, 170, 110, WHITE_HOT, cage=False, strength=2.2)
    img = fighter(img, "temper", "win-4", 640, 700, 470, rim=WHITE_HOT, side=(0, -1))
    return finish(img)


def temper_2():
    # Caldera dark for the first time: stars over the crater, one figure on the tower roof
    rng = np.random.default_rng(31)
    img = to_image(sky((4, 6, 16), (22, 28, 48)))
    img = stars(img, 900, rng, 0, 520)
    d = ImageDraw.Draw(img)
    skyline(d, rng, 620, 40, 220, (6, 7, 10))
    d.polygon([(0, 640), (W, 610), (W, H), (0, H)], fill=(3, 3, 4))
    img = fighter(img, "temper", "stand-1", 880, 625, 300, rim=COLD, side=(-1, -0.5), rim_strength=1.6)
    return finish(img, 5)


def arc_1():
    # the labs under the Forge, every tank open, Arc running down the line
    img = to_image(sky((4, 8, 10), (12, 16, 20)))
    d = ImageDraw.Draw(img)
    for i, x in enumerate(range(80, W, 190)):
        d.rectangle([x, 130, x + 110, 600], fill=(22, 18, 16))
        d.rectangle([x - 10, 90, x + 120, 130], fill=(14, 16, 18))
    img = glow(img, lambda g: [g.rectangle([x + 10, 140, x + 100, 590], fill=(140, 70, 40)) for x in range(80, W, 190)], 30, 0.6)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 600), (W, 600), (W, H), (0, H)], fill=(8, 9, 10))
    rng = np.random.default_rng(32)
    for x in range(140, 1180, 130):
        person(d, x + int(rng.integers(-20, 20)), 640, int(rng.integers(200, 250)), colour=(12, 10, 10))
    img = fighter(img, "arc", "run-2", 760, 700, 380, rim=COLD, side=(1, -0.3))
    return finish(img, 6)


def arc_2():
    # dawn outside Cindrex Tower, a long line of people walking out of the crater
    rng = np.random.default_rng(33)
    img = to_image(sky((40, 30, 50), (230, 130, 80), DAWN, 0.8, 0.6))
    d = ImageDraw.Draw(img)
    d.polygon([(590, 640), (608, 80), (640, 30), (672, 80), (690, 640)], fill=(30, 18, 22))
    img = glow(img, lambda g: g.ellipse([630, 40, 650, 60], fill=CRIMSON), 10, 1.5)
    d = ImageDraw.Draw(img)
    skyline(d, rng, 640, 30, 160, (40, 24, 28), 90)
    d.polygon([(0, 600), (W, 580), (W, H), (0, H)], fill=(20, 12, 14))
    for i in range(24):
        x = 100 + i * 40 + int(rng.integers(-10, 10))
        h = 70 + i * 6
        person(d, x, 590 + i * 4, h, colour=(14, 8, 10))
    img = fighter(img, "arc", "walk-forward-1", 1010, 700, 300, rim=DAWN, side=(-1, -0.6), fill=(10, 6, 8))
    return finish(img, 6)


def kiln_1():
    # Kiln with the Heart in both hands, the heat coming off him
    img = to_image(sky((10, 4, 4), (70, 20, 8), MOLTEN, 0.6, 1.0))
    d = ImageDraw.Draw(img)
    d.polygon([(0, 610), (W, 610), (W, H), (0, H)], fill=(14, 7, 5))
    img = fighter(img, "kiln", "stand-1", 640, 700, 500, rim=(255, 140, 60), side=(0, -1))
    img = heart(img, 700, 360, 70, (255, 140, 70), cage=False, strength=2.4)
    return finish(img)


def kiln_2():
    # the foundry gate in spring, a new sign over it and a wall of names
    img = to_image(sky((60, 70, 90), (190, 170, 150), DAWN, 0.9, 0.3))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 240, W, H], fill=(52, 40, 36))
    d.rectangle([420, 320, 860, H], fill=(18, 14, 14))
    d.rectangle([380, 220, 900, 300], fill=(30, 22, 20))
    img = glow(img, lambda g: g.rectangle([470, 245, 810, 275], fill=(255, 130, 60)), 10, 1.4)
    d = ImageDraw.Draw(img)
    rng = np.random.default_rng(34)
    # forty names cut into the stone either side of the gate
    for side in (60, 900):
        for row in range(20):
            w = int(rng.integers(120, 300))
            d.rectangle([side, 330 + row * 18, side + w, 336 + row * 18], fill=(90, 74, 66))
    img = fighter(img, "kiln", "stand-1", 640, 700, 300, rim=DAWN, side=(0, -1), fill=(14, 10, 10), rim_strength=1.6)
    return finish(img, 5)


def hamon_1():
    # blade down, Crucible at her feet, the Heart left alone behind her
    img = to_image(sky((8, 4, 8), (40, 12, 20), HEART, 0.3, 0.5))
    img = heart(img, 950, 180, 80, HEART)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 600), (W, 600), (W, H), (0, H)], fill=(10, 6, 8))
    img = fighter(img, "crucible", "fall-4", 840, 670, 150, rim=HEART, side=(1, -1), fill=(8, 4, 4))
    img = fighter(img, "hamon", "stand-1", 420, 700, 460, rim=HEART, side=(1, -0.4))
    return finish(img)


def hamon_2():
    # the old sword school open again: a forge at the back, students kneeling in rows
    img = to_image(sky((20, 14, 12), (60, 34, 24)))
    d = ImageDraw.Draw(img)
    for x in range(0, W, 160):
        d.rectangle([x, 0, x + 20, 600], fill=(30, 20, 16))
    d.rectangle([0, 100, W, 120], fill=(30, 20, 16))
    d.rectangle([560, 300, 720, 460], fill=(20, 12, 10))
    img = glow(img, lambda g: g.rectangle([590, 360, 690, 440], fill=(255, 130, 50)), 26, 1.6)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 520), (W, 520), (W, H), (0, H)], fill=(44, 30, 22))
    for row in range(3):
        for col in range(7):
            x = 200 + col * 140 + row * 30
            y = 600 + row * 50
            person(d, x, y, 120 + row * 20, colour=(12, 8, 6))
    img = fighter(img, "hamon", "stand-1", 1080, 620, 300, rim=(255, 140, 60), side=(-1, -0.3), fill=(10, 6, 6))
    return finish(img, 6)


def grind_1():
    # the board in the Forge, a name painted back on where it was scratched off
    img = to_image(sky((6, 6, 8), (20, 14, 14)))
    img = glow(img, lambda g: g.rectangle([300, 80, 980, 520], fill=(90, 40, 30)), 50, 0.7)
    d = ImageDraw.Draw(img)
    d.rectangle([320, 100, 960, 500], fill=(26, 18, 16))
    rng = np.random.default_rng(35)
    for row in range(10):
        y = 130 + row * 36
        w = int(rng.integers(200, 420))
        colour = (255, 150, 70) if row == 4 else (70, 56, 50)
        d.rectangle([360, y, 360 + w, y + 14], fill=colour)
    img = glow(img, lambda g: g.rectangle([360, 274, 760, 288], fill=(255, 130, 50)), 10, 1.2)
    img = fighter(img, "grind", "stand-1", 640, 760, 520, rim=(255, 140, 70), side=(0, -1))
    return finish(img)


def grind_2():
    # in the ring under the spotlight, arm up, the whole Forge on its feet
    img = to_image(sky((4, 4, 6), (12, 8, 8)))
    d = ImageDraw.Draw(img)
    crowd(d, 300, 9, (12, 8, 8), np.random.default_rng(36))
    img = glow(img, lambda g: g.polygon([(560, 0), (720, 0), (860, 700), (420, 700)], fill=(120, 100, 80)), 30, 0.8)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 600), (W, 600), (W, H), (0, H)], fill=(22, 14, 12))
    for y in (470, 520, 570):
        d.line([(0, y), (W, y + 20)], fill=(70, 20, 24), width=4)
    img = fighter(img, "grind", "win-4", 640, 690, 470, rim=WHITE_HOT, side=(0, -1))
    return finish(img)


def solder_1():
    # under the Heart's cage with a panel open, cutting wires
    img = to_image(sky((4, 6, 8), (20, 14, 14), HEART, 0.1, 0.6))
    img = heart(img, 640, 60, 70, HEART)
    d = ImageDraw.Draw(img)
    d.rectangle([380, 200, 900, 620], fill=(18, 18, 20))
    d.rectangle([420, 240, 860, 580], fill=(8, 8, 10))
    rng = np.random.default_rng(37)
    for _ in range(26):
        y = int(rng.integers(260, 560))
        colour = [(200, 60, 60), (60, 160, 90), (60, 110, 200), (220, 190, 60)][int(rng.integers(0, 4))]
        d.line([(430, y), (850, y + int(rng.integers(-30, 30)))], fill=colour, width=3)
    img = glow(img, lambda g: [g.ellipse([x - 8, y - 8, x + 8, y + 8], fill=(255, 230, 160))
                               for x, y in ((560, 380), (600, 420), (700, 330))], 14, 2.0)
    img = fighter(img, "solder", "crouch-1", 560, 720, 330, rim=(120, 220, 160), side=(1, -0.6))
    return finish(img, 6)


def solder_2():
    # every screen in Caldera showing the same thing
    rng = np.random.default_rng(38)
    img = to_image(sky((4, 4, 8), (16, 10, 14)))
    d = ImageDraw.Draw(img)
    skyline(d, rng, H, 160, 520, (8, 8, 10), 60)
    screens = []
    for _ in range(36):
        x, y = int(rng.integers(0, W - 80)), int(rng.integers(80, 520))
        w = int(rng.integers(40, 140))
        screens.append((x, y, w, int(w * 0.56)))
    img = glow(img, lambda g: [g.rectangle([x, y, x + w, y + h], fill=(220, 50, 70)) for x, y, w, h in screens], 18, 1.0)
    d = ImageDraw.Draw(img)
    for x, y, w, h in screens:
        d.rectangle([x, y, x + w, y + h], fill=(150, 30, 46))
        d.rectangle([x + w * 0.1, y + h * 0.3, x + w * 0.7, y + h * 0.4], fill=(255, 200, 200))
        d.rectangle([x + w * 0.1, y + h * 0.55, x + w * 0.5, y + h * 0.62], fill=(255, 160, 170))
    for x in range(60, W, 90):
        person(d, x + int(rng.integers(-20, 20)), 760, int(rng.integers(220, 290)), colour=(3, 3, 4))
    return finish(img, 6)


def quench_1():
    # a cell under the Forge: an old man on a cot, Quench down on one knee beside him
    img = to_image(sky((6, 8, 10), (16, 18, 20)))
    img = glow(img, lambda g: g.polygon([(600, 0), (680, 0), (900, 720), (380, 720)], fill=(140, 150, 160)), 40, 0.6)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 590), (W, 590), (W, H), (0, H)], fill=(14, 15, 16))
    d.rectangle([580, 500, 980, 540], fill=(30, 30, 32))
    d.rectangle([590, 540, 606, 600], fill=(20, 20, 22))
    d.rectangle([954, 540, 970, 600], fill=(20, 20, 22))
    # the old man lying on it
    d.ellipse([600, 460, 650, 505], fill=(12, 12, 14))
    d.polygon([(650, 470), (940, 470), (940, 505), (650, 505)], fill=(12, 12, 14))
    img = fighter(img, "quench", "crouch-1", 430, 640, 300, rim=(190, 200, 220), side=(1, -1), rim_strength=1.1)
    return finish(img, 6)


def quench_2():
    # Silvan's gym at night, every bag taken, Quench watching from the door
    img = to_image(sky((20, 16, 14), (40, 30, 24)))
    d = ImageDraw.Draw(img)
    img = glow(img, lambda g: [g.ellipse([x - 40, 40, x + 40, 90], fill=(255, 200, 130)) for x in (260, 640, 1020)], 30, 1.2)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 560), (W, 560), (W, H), (0, H)], fill=(36, 26, 20))
    rng = np.random.default_rng(39)
    for x in range(180, 1100, 160):
        d.line([(x, 0), (x, 300)], fill=(20, 16, 14), width=3)
        d.rounded_rectangle([x - 30, 300, x + 30, 460], 20, fill=(70, 30, 24))
        person(d, x + 70, 600, int(rng.integers(220, 260)), colour=(10, 8, 8))
    d.rectangle([0, 0, 160, H], fill=(6, 5, 5))
    img = fighter(img, "quench", "stand-1", 120, 720, 460, rim=(255, 200, 140), side=(1, -0.3), fill=(4, 4, 4))
    return finish(img, 6)


def alloy_1():
    # the league's cage, empty, a sponsor banner coming down in her hands
    img = to_image(sky((6, 6, 8), (24, 18, 16)))
    img = glow(img, lambda g: g.ellipse([340, 200, 940, 700], fill=(140, 110, 80)), 60, 0.7)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 600), (W, 600), (W, H), (0, H)], fill=(24, 20, 18))
    for i in range(0, W, 24):
        d.line([(i, 140), (i + 120, 600)], fill=(40, 36, 34), width=1)
        d.line([(i + 120, 140), (i, 600)], fill=(40, 36, 34), width=1)
    d.polygon([(760, 300), (1120, 330), (1080, 470), (800, 520)], fill=(120, 26, 36))
    d.rectangle([820, 380, 1020, 400], fill=(220, 200, 200))
    img = fighter(img, "alloy", "win-4", 520, 700, 470, rim=(255, 190, 120), side=(1, -0.6))
    return finish(img)


def alloy_2():
    # a kid from the crater on the pads, Alloy holding them
    img = to_image(sky((26, 20, 18), (60, 44, 34)))
    img = glow(img, lambda g: g.rectangle([0, 0, W, 60], fill=(255, 220, 170)), 40, 0.8)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 580), (W, 580), (W, H), (0, H)], fill=(50, 34, 26))
    img = fighter(img, "alloy", "guard-stand-1", 760, 700, 420, rim=(255, 210, 160), side=(-0.4, -1), flip=True, fill=(8, 6, 6))
    img = fighter(img, "arc", "jab-2", 440, 700, 330, rim=(255, 210, 160), side=(0.4, -1), fill=(12, 8, 8))
    return finish(img, 5)


def flux_1():
    # a hand on the Heart, and the Heart going cold
    img = to_image(sky((4, 6, 12), (14, 20, 34), COLD, 0.4, 0.5))
    img = heart(img, 820, 300, 120, COLD, cage=False, strength=1.6)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 600), (W, 600), (W, H), (0, H)], fill=(6, 8, 12))
    img = fighter(img, "flux", "light-punch-2", 520, 700, 470, rim=COLD, side=(1, -0.2))
    return finish(img, 6)


def flux_2():
    # a door in the crater districts, light coming out of it, two people in the doorway
    img = to_image(sky((10, 10, 16), (24, 20, 26)))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 160, W, H], fill=(22, 18, 20))
    for x in range(0, W, 220):
        d.rectangle([x + 20, 220, x + 120, 320], fill=(14, 12, 14))
    d.rectangle([540, 260, 740, 620], fill=(10, 8, 10))
    img = glow(img, lambda g: g.rectangle([560, 280, 720, 620], fill=DAWN), 30, 1.4)
    d = ImageDraw.Draw(img)
    d.rectangle([560, 280, 720, 620], fill=(255, 210, 160))
    d.polygon([(560, 620), (720, 620), (900, H), (380, H)], fill=(120, 90, 70))
    person(d, 680, 620, 300, colour=(20, 14, 14))
    d.polygon([(0, 620), (W, 620), (W, H), (900, H), (720, 620), (560, 620), (380, H), (0, H)], fill=(14, 12, 14))
    img = fighter(img, "flux", "stand-1", 600, 640, 320, rim=DAWN, side=(0.6, -0.4), fill=(8, 6, 8))
    return finish(img, 6)


def anvil_1():
    # Anvil in the Forge, telling Sera Vane's camera what the wish is for
    img = to_image(sky((6, 4, 6), (30, 12, 12), CRIMSON, 0.5, 0.3))
    img = heart(img, 1000, 160, 70, HEART)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 600), (W, 600), (W, H), (0, H)], fill=(12, 6, 6))
    # the camera, big in the foreground
    d.rectangle([60, 360, 300, 520], fill=(10, 8, 8))
    d.ellipse([260, 390, 360, 490], fill=(14, 10, 10))
    img = glow(img, lambda g: g.ellipse([100, 370, 120, 390], fill=(255, 40, 50)), 6, 2.0)
    img = fighter(img, "anvil", "stand-1", 700, 700, 500, rim=HEART, side=(1, -0.6))
    return finish(img)


def anvil_2():
    # a truck full of trophies outside the foundry gym, Anvil at the wheel
    img = to_image(sky((70, 80, 100), (200, 150, 110), DAWN, 0.9, 0.4))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 300, W, H], fill=(50, 38, 32))
    d.rectangle([700, 330, 1200, 560], fill=(30, 22, 20))
    img = glow(img, lambda g: g.rectangle([740, 370, 1160, 520], fill=(255, 150, 70)), 24, 1.0)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 560), (W, 560), (W, H), (0, H)], fill=(30, 24, 22))
    # the truck
    d.rectangle([140, 380, 560, 600], fill=(14, 12, 12))
    d.polygon([(560, 440), (680, 440), (720, 520), (720, 600), (560, 600)], fill=(14, 12, 12))
    d.polygon([(580, 455), (665, 455), (695, 515), (580, 515)], fill=(110, 100, 90))
    for x in (230, 470, 640):
        d.ellipse([x - 40, 570, x + 40, 650], fill=(6, 6, 6))
    # trophies sticking up out of the back
    rng = np.random.default_rng(40)
    for i in range(10):
        x = 170 + i * 38
        h = int(rng.integers(40, 90))
        d.rectangle([x, 380 - h, x + 12, 380], fill=(200, 160, 70))
        d.ellipse([x - 10, 370 - h - 18, x + 22, 370 - h + 8], fill=(220, 180, 80))
    img = glow(img, lambda g: g.rectangle([160, 280, 560, 330], fill=(255, 200, 90)), 20, 0.6)
    img = fighter(img, "anvil", "stand-1", 920, 720, 360, rim=DAWN, side=(-1, -0.5), fill=(12, 10, 10))
    return finish(img, 6)


SCENES = {
    "crucible-falls": crucible_falls,
    "temper-1": temper_1, "temper-2": temper_2,
    "arc-1": arc_1, "arc-2": arc_2,
    "kiln-1": kiln_1, "kiln-2": kiln_2,
    "hamon-1": hamon_1, "hamon-2": hamon_2,
    "grind-1": grind_1, "grind-2": grind_2,
    "solder-1": solder_1, "solder-2": solder_2,
    "quench-1": quench_1, "quench-2": quench_2,
    "alloy-1": alloy_1, "alloy-2": alloy_2,
    "flux-1": flux_1, "flux-2": flux_2,
    "anvil-1": anvil_1, "anvil-2": anvil_2,
}


def main(only=None):
    os.makedirs(ENDINGS, exist_ok=True)
    for name, paint in SCENES.items():
        if only and not name.startswith(only):
            continue
        paint().save(os.path.join(ENDINGS, name + ".jpg"), quality=90, subsampling=0, optimize=True)
        print("painted", name)


if __name__ == "__main__":
    import sys
    main(sys.argv[1] if len(sys.argv) > 1 else None)
