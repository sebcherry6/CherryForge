"""
Paints placeholder body parts for a fighter's rig and writes their rig.json, so the rig works end to
end before the real parts are drawn. The style is dark cartoon: flat colours, hard cel shading that
follows each part's shape, hatched shadows and a thick ink outline. Replace the PNGs in
art/fighters/<id>/parts with your own drawings (same pivot points, or update rig.json) and run
tools/bake_fighter.py <id>.

    python tools/make_rig_parts.py temper

    python tools/make_rig_parts.py            everyone

This overwrites the parts and rig.json, so don't run it once you've started drawing your own.
Temper's parts are drawn by hand below; everyone else comes from one kit sized to their own body.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

from greybox import compact
from rig import ART

PPU = 4        # part pixels per body unit
AA = 3         # drawn this much bigger, then shrunk, for smooth edges



# The look: dark cartoon. Flat colours, then hard-edged cel shading that follows each part's rounded shape
# (a deep shadow on the side away from the light, a highlight on the side facing it), hatching in the
# shadows and a thick ink outline. Anything drawn with glow=True (veins, lenses, hot fists) skips the
# shading and stays bright.
INK = (12, 9, 12, 255)
LIGHT = (0.62, -0.5, 0.6)          # where the painted light comes from: in front, a bit above, towards us
SHADOW = (0.24, 0.22, 0.30)        # shadow colour = base x this (deep and a little cold)
SHADOW_BELOW = 0.48                # how much a pixel has to face away before it's in shadow
HIGHLIGHT_ABOVE = 0.9              # ...and face the light before it's highlighted (a thin hard rim)


class Part:
    """A canvas for one part, in body units. (0, 0) is the joint; y goes down the bone."""

    def __init__(self, left=-70, top=-70, right=70, bottom=140):
        # drawn on a roomy canvas and cropped to the drawing in finish()
        self.left, self.top = left, top
        self.crop = (0, 0)
        self.w, self.h = right - left, bottom - top
        size = (int(self.w * PPU * AA), int(self.h * PPU * AA))
        self.image = Image.new("RGBA", size, (0, 0, 0, 0))
        self.glow_image = Image.new("RGBA", size, (0, 0, 0, 0))
        self.draw = ImageDraw.Draw(self.image)
        self.glow_draw = ImageDraw.Draw(self.glow_image)

    def px(self, x, y):
        return ((x - self.left) * PPU * AA, (y - self.top) * PPU * AA)

    def _target(self, glow):
        return self.glow_draw if glow else self.draw

    def polygon(self, points, colour, glow=False):
        self._target(glow).polygon([self.px(*p) for p in points], fill=colour)

    def ellipse(self, cx, cy, rx, ry, colour, glow=False):
        a, b = self.px(cx - rx, cy - ry), self.px(cx + rx, cy + ry)
        self._target(glow).ellipse([a, b], fill=colour)

    def taper(self, top_y, bottom_y, top_w, bottom_w, colour, x=0.0, lean=0.0, glow=False):
        """A limb segment: two round ends joined up, top_w wide at top_y and bottom_w at bottom_y."""
        self.ellipse(x, top_y, top_w / 2, top_w / 2, colour, glow)
        self.ellipse(x + lean, bottom_y, bottom_w / 2, bottom_w / 2, colour, glow)
        self.polygon([(x - top_w / 2, top_y), (x + top_w / 2, top_y),
                      (x + lean + bottom_w / 2, bottom_y), (x + lean - bottom_w / 2, bottom_y)], colour, glow)

    def line(self, points, colour, width, glow=False):
        self._target(glow).line([self.px(*p) for p in points], fill=colour, width=max(1, int(width * PPU * AA)))

    def ink(self, points, width=0.9):
        """A drawn ink line inside the part: folds, creases, seams."""
        self.line(points, INK, width)

    def finish(self, outline=2.0, hatch=True):
        flat = self.image
        W, H = flat.size
        alpha = flat.getchannel("A")

        # how far each pixel is from the outline, worked out at the finished size (quick), by shrinking
        # the shape one pixel at a time and counting how long each pixel survives
        small_size = (max(1, W // AA), max(1, H // AA))
        mask = alpha.resize(small_size, Image.BILINEAR).point(lambda v: 255 if v >= 128 else 0)
        distance = np.zeros((small_size[1], small_size[0]), np.float32)
        for _ in range(600):
            inside = np.asarray(mask) > 0
            if not inside.any():
                break
            distance += inside
            mask = mask.filter(ImageFilter.MinFilter(3))

        # treat the part as a rounded tube: high in the middle, falling away to the edges
        thick = max(1.0, float(distance.max()))
        t = np.minimum(1, distance / thick)
        height = smooth(smooth(np.sqrt(1 - (1 - t) ** 2)))
        gy, gx = np.gradient(height)
        steep = max(2.0, thick * 0.9)
        nx, ny = -gx * steep, -gy * steep
        n = np.sqrt(nx ** 2 + ny ** 2 + 1)
        lx, ly, lz = LIGHT
        ll = (lx ** 2 + ly ** 2 + lz ** 2) ** 0.5
        lit_small = (nx * lx + ny * ly + 1 * lz) / n / ll
        lit = np.asarray(Image.fromarray(lit_small.astype(np.float32), "F").resize((W, H), Image.BILINEAR))

        rgba = np.asarray(flat, np.float32)
        rgb = rgba[..., :3].copy()
        shadow = lit < SHADOW_BELOW
        rgb[shadow] *= np.array(SHADOW, np.float32)
        highlight = lit > HIGHLIGHT_ABOVE
        rgb[highlight] = rgb[highlight] * 1.16 + 22

        if hatch:
            # diagonal hatching across the shadows, like an inked comic, crossed where it's darkest
            yy, xx = np.mgrid[0:H, 0:W]
            lines = ((xx + yy) % (5 * AA)) < max(1, int(0.9 * AA))
            rgb[shadow & lines] *= 0.4
            cross = ((xx - yy) % (5 * AA)) < max(1, int(0.8 * AA))
            rgb[(lit < SHADOW_BELOW - 0.25) & cross] *= 0.5

        # grime: blotchy dirt worked into everything, so nothing looks clean
        rng = np.random.default_rng(W * 7919 + H)
        blotches = Image.fromarray((rng.random((max(2, H // (24 * AA)), max(2, W // (24 * AA)))) * 255).astype(np.uint8), "L")
        blotches = np.asarray(blotches.resize((W, H), Image.BICUBIC), np.float32) / 255
        rgb *= (0.78 + 0.22 * blotches)[..., None]
        specks = rng.random((H, W)) > 0.9985
        rgb[specks] *= 0.35

        body = Image.fromarray(np.dstack([np.clip(rgb, 0, 255), rgba[..., 3:]]).astype(np.uint8), "RGBA")
        body = Image.alpha_composite(body, self.glow_image)

        # the ink outline round everything
        grow = int(outline * PPU * AA) | 1
        ring = body.getchannel("A").filter(ImageFilter.MaxFilter(grow))
        out = Image.new("RGBA", (W, H), INK)
        out.putalpha(ring)
        out = Image.alpha_composite(out, body)

        # crop to the drawing (on whole output pixels), then shrink
        l, t, r, b = ring.getbbox()
        l, t = (l // AA) * AA, (t // AA) * AA
        r, b = -(-r // AA) * AA, -(-b // AA) * AA
        self.crop = (l / AA, t / AA)
        out = out.crop((l, t, r, b))
        return out.resize(((r - l) // AA, (b - t) // AA), Image.LANCZOS)

    def pivot(self, x=0.0, y=0.0):
        """A point in body units -> pixels in the finished (cropped) part. Call after finish()."""
        return [round((x - self.left) * PPU - self.crop[0], 1), round((y - self.top) * PPU - self.crop[1], 1)]


def angry_face(p, r, skin, glow=None, stubble=None, scar=False, maw=None, rng=None, beard=None):
    """A face that means it: brow crushed down into a V over a narrowed eye, a heavy jaw, a snarl showing
    teeth, the lines of a face that's been hit a lot. r = head radius; the face looks right (+x)."""
    dark = shade(skin, 0.62)
    # heavier jaw and a ridge over the eye, so the outline itself looks hard
    p.polygon([(r * 0.05, r * 0.5), (r * 0.92, r * 0.42), (r * 0.88, r * 0.84), (r * 0.38, r * 1.04), (-r * 0.2, r * 0.9)], beard or skin)
    p.ellipse(r * 0.72, -r * 0.1, r * 0.3, r * 0.13, skin)
    if stubble:
        rng = rng or np.random.default_rng(int(r * 100))
        for _ in range(int(r * 6)):
            x, y = rng.uniform(r * 0.1, r * 0.9), rng.uniform(r * 0.5, r * 1.0)
            p.ellipse(x, y, r * 0.025, r * 0.025, stubble)
    # the brow: a thick ink wedge, low at the nose and high at the temple
    p.polygon([(r * 0.28, -r * 0.4), (r * 1.0, -r * 0.1), (r * 1.0, r * 0.04), (r * 0.3, -r * 0.24)], INK)
    p.ink([(r * 0.93, -r * 0.34), (r * 0.88, -r * 0.18)], r * 0.035)            # furrows between the brows
    p.ink([(r * 1.0, -r * 0.3), (r * 0.97, -r * 0.14)], r * 0.03)
    # the eye, narrowed to a slit
    if glow:
        p.polygon([(r * 0.42, r * 0.05), (r * 0.86, r * 0.08), (r * 0.62, r * 0.17)], glow, glow=True)
    else:
        p.polygon([(r * 0.42, r * 0.05), (r * 0.86, r * 0.08), (r * 0.62, r * 0.17)], (226, 218, 206, 255))
        p.ellipse(r * 0.71, r * 0.1, r * 0.055, r * 0.05, INK)
    p.ink([(r * 0.4, r * 0.04), (r * 0.88, r * 0.06)], r * 0.04)              # the upper lid
    p.ink([(r * 0.5, r * 0.24), (r * 0.78, r * 0.22)], r * 0.025)             # a bag under it
    # nose, cheekbone and the fold from nose to mouth
    p.ink([(r * 1.04, r * 0.18), (r * 1.08, r * 0.36), (r * 0.9, r * 0.42)], r * 0.04)
    p.ink([(r * 0.3, r * 0.3), (r * 0.62, r * 0.36)], r * 0.03)
    p.ink([(r * 0.86, r * 0.42), (r * 0.6, r * 0.74)], r * 0.035)
    # the snarl: lips pulled back over clenched teeth, the corner dragged down
    p.polygon([(r * 0.62, r * 0.6), (r * 1.0, r * 0.55), (r * 0.98, r * 0.76), (r * 0.66, r * 0.8)], maw or (34, 10, 10, 255),
              glow=maw is not None)
    p.polygon([(r * 0.66, r * 0.61), (r * 0.98, r * 0.57), (r * 0.98, r * 0.64), (r * 0.67, r * 0.68)], (232, 224, 206, 255))
    p.polygon([(r * 0.7, r * 0.72), (r * 0.96, r * 0.69), (r * 0.95, r * 0.74), (r * 0.7, r * 0.77)], (210, 200, 182, 255))
    for x in (0.74, 0.82, 0.9):
        p.ink([(r * x, r * 0.58), (r * x, r * 0.66)], r * 0.02)
    p.ink([(r * 0.6, r * 0.6), (r * 1.0, r * 0.54)], r * 0.035)
    p.ink([(r * 0.64, r * 0.82), (r * 0.98, r * 0.77)], r * 0.03)
    p.ink([(r * 0.62, r * 0.6), (r * 0.58, r * 0.84)], r * 0.03)              # the dragged-down corner
    p.ink([(r * 0.3, r * 0.88), (r * 0.7, r * 1.0)], r * 0.035)              # under the jaw
    if scar:
        p.line([(r * 0.48, -r * 0.5), (r * 0.86, r * 0.4)], (110, 34, 34, 255), r * 0.06)
        for t in (0.25, 0.5, 0.75):
            x, y = r * (0.48 + 0.38 * t), r * (-0.5 + 0.9 * t)
            p.ink([(x - r * 0.07, y + r * 0.02), (x + r * 0.07, y - r * 0.02)], r * 0.02)
    return dark


def smooth(values):
    """A 3x3 average, to take the steps out of the distance."""
    padded = np.pad(values, 1, mode="edge")
    total = sum(padded[dy:dy + values.shape[0], dx:dx + values.shape[1]] for dy in range(3) for dx in range(3))
    return total / 9


# ---- Temper -----------------------------------------------------------------------------------
# Kade Vorhal: ex-Cindrex security. Sleeveless dark vest over a grey undershirt, tactical trousers,
# boots, wrapped hands, a molten-orange band round his forehead.

SKIN = (176, 128, 98, 255)
SKIN_DARK = (150, 104, 80, 255)
VEST = (52, 54, 62, 255)
VEST_TRIM = (240, 91, 53, 255)
TROUSERS = (58, 60, 70, 255)
BOOT = (30, 30, 34, 255)
WRAP = (222, 214, 198, 255)
HAIR = (34, 26, 24, 255)
BAND = (240, 91, 53, 255)
GLOW = (255, 224, 168, 255)


def temper():
    parts = {}

    # torso: shoulder joint at the pivot, hip 110 below
    p = Part()
    p.polygon([(-26, -16), (24, -16), (31, 8), (26, 60), (20, 112), (-20, 112), (-24, 60), (-28, 8)], VEST)
    p.ellipse(-1, -8, 27, 14, VEST)
    p.polygon([(4, -18), (16, -18), (22, 14), (10, 10)], SKIN_DARK)          # the neck opening
    p.line([(22, 10), (24, 70), (18, 110)], VEST_TRIM, 2.2)                   # trim down the front
    p.line([(-18, 40), (12, 44)], (40, 42, 48, 255), 1.4)                     # vest seams
    p.line([(-18, 76), (14, 78)], (40, 42, 48, 255), 1.4)
    parts["torso"] = (p, (0, 0), (0, 110))

    # pelvis: belt and hips, hanging from the hip joint
    p = Part()
    p.taper(0, 18, 44, 40, TROUSERS)
    p.polygon([(-22, -6), (24, -6), (24, 4), (-22, 4)], (36, 30, 28, 255))     # belt
    p.polygon([(14, -7), (22, -7), (22, 5), (14, 5)], (180, 160, 120, 255))    # buckle
    parts["pelvis"] = (p, (0, 0), None)

    # head: centre of the head at the pivot, the neck runs down the bone towards the shoulders
    p = Part()
    p.taper(4, 34, 18, 20, SKIN_DARK)                                         # neck
    p.ellipse(0, 0, 23, 25, SKIN)
    p.polygon([(14, -4), (28, 6), (14, 12)], SKIN)                            # nose and jaw forward
    p.ellipse(-4, -13, 24, 15, HAIR)                                          # hair, cut short
    p.polygon([(-26, -8), (-18, 12), (-26, 8)], HAIR)
    p.polygon([(-23, -14), (22, -14), (22, -8), (-23, -8)], BAND)             # the band
    p.polygon([(-26, -12), (-35, -2), (-31, 2), (-22, -8)], BAND)             # its knot, trailing behind
    angry_face(p, 24, SKIN, stubble=shade(SKIN, 0.55), scar=True)              # brow down, teeth showing
    p.polygon([(-23, -14), (22, -14), (22, -8), (-23, -8)], BAND)             # the band, back over the brow
    p.ellipse(-4, 2, 5, 6.5, SKIN_DARK)                                       # ear
    p.ink([(-5, -1), (-2, 2), (-4, 6)], 0.7)
    parts["head"] = (p, (0, 0), None)

    # arms: bare, with the vest's shoulder over the top of the upper arm
    p = Part()
    p.taper(0, 66, 26, 20, SKIN)
    p.ellipse(2, 11, 17, 13, SKIN)                                            # shoulder
    p.ellipse(8, 34, 10, 16, SKIN)                                            # bicep
    p.ellipse(-7, 30, 9, 15, SKIN)                                            # tricep
    p.ink([(1, 21), (13, 20)], 0.6)
    p.ellipse(0, -2, 16, 13, VEST)
    parts["upper_arm"] = (p, (0, 0), (0, 66))

    p = Part()
    p.taper(0, 64, 21, 17, SKIN)
    p.ellipse(1, 18, 13, 14, SKIN)                                            # forearm muscle
    p.ink([(7, 8), (4, 32)], 0.5)
    for y in range(36, 66, 6):                                                # wraps up the wrist
        p.line([(-10, y), (10, y + 3)], WRAP, 2.8)
    parts["forearm"] = (p, (0, 0), (0, 64))

    # hand: a wrapped fist, knuckles at the bottom (where the forearm points)
    p = Part()
    p.ellipse(0, 2, 14, 15, WRAP)
    p.polygon([(-13, 6), (13, 6), (11, 16), (-11, 16)], WRAP)
    for y in (-4, 4, 11):
        p.ink([(-11, y), (11, y + 2)], 0.7)
    parts["hand"] = (p, (0, 0), None)

    # the impact fist: hot, with a smear trailing back up the arm
    p = Part()
    p.polygon([(-8, -42), (8, -42), (13, 0), (-13, 0)], (255, 150, 80, 110), glow=True)
    p.ellipse(0, 2, 15, 16, GLOW, glow=True)
    p.polygon([(-14, 6), (14, 6), (12, 17), (-12, 17)], GLOW, glow=True)
    for y in (-4, 4, 11):
        p.line([(-11, y), (11, y + 2)], (255, 170, 90, 255), 1.2, glow=True)
    parts["fist-impact"] = (p, (0, 0), None)

    # legs: trousers down to the boot
    p = Part()
    p.taper(0, 86, 34, 26, TROUSERS)
    p.line([(10, 20), (12, 60)], (44, 46, 54, 255), 1.4)                      # crease
    p.polygon([(-16, 40), (-6, 40), (-6, 56), (-16, 56)], (48, 50, 58, 255))  # side pocket
    parts["thigh"] = (p, (0, 0), (0, 86))

    p = Part()
    p.taper(0, 86, 26, 22, TROUSERS)
    p.taper(56, 88, 26, 24, BOOT)                                             # boot top
    p.line([(-12, 58), (12, 58)], (70, 70, 76, 255), 1.6)
    parts["shin"] = (p, (0, 0), (0, 86))

    # foot: the boot, toes forward, sole along the bottom
    p = Part()
    p.polygon([(-12, -12), (10, -12), (14, 0), (30, 4), (32, 13), (-14, 13)], BOOT)
    p.polygon([(-14, 10), (32, 10), (32, 14), (-14, 14)], (16, 16, 18, 255))  # sole
    p.line([(4, -6), (14, 2)], (70, 70, 76, 255), 1.4)                        # laces
    parts["foot"] = (p, (0, 0), None)

    # the impact boot: the sole glowing hot
    p = Part()
    p.polygon([(-12, -12), (10, -12), (14, 0), (30, 4), (32, 13), (-14, 13)], BOOT)
    p.polygon([(-14, 9), (34, 7), (34, 15), (-14, 15)], GLOW, glow=True)
    parts["foot-impact"] = (p, (0, 0), None)

    impact = {"hand": "fist-impact", "foot": "foot-impact"}
    return parts, impact



# ---- everyone else: one kit, dressed differently ------------------------------------------------
# The rest of the roster is built from their own body (art/fighters/<id>/poses.json - the same bone
# lengths and widths as their greybox) and a Look: skin, hair, what they wear and what glows.

def shade(colour, amount):
    """Lighter (amount > 1) or darker (< 1), keeping the alpha."""
    r, g, b = (max(0, min(255, int(c * amount))) for c in colour[:3])
    return (r, g, b, colour[3] if len(colour) > 3 else 255)


class Look:
    def __init__(self, skin, hair=None, hair_style="short", top="tank", top_colour=None, trim=None,
                 sleeves="none", sleeve_colour=None, hands="bare", hand_colour=None, legs="trousers",
                 leg_colour=None, feet="boots", boot_colour=(30, 30, 34, 255), boot_height=0.35,
                 belt=None, headgear=None, headgear_colour=None, beard=None, glow=None,
                 veins=None, kneepads=None, weapon=None, heavy=False, seed=1, stubble=True, scar=False):
        self.skin = skin
        self.hair = hair
        self.hair_style = hair_style            # short, buzz, long, ponytail, bald, mohawk
        self.top = top                          # tank, gi, jacket, coveralls, apron, singlet, armour, bodysuit, bare, rashguard, rock
        self.top_colour = top_colour or (60, 60, 66, 255)
        self.trim = trim
        self.sleeves = sleeves                  # none, short, long
        self.sleeve_colour = sleeve_colour or self.top_colour
        self.hands = hands                      # bare, wraps, gloves
        self.hand_colour = hand_colour
        self.legs = legs                        # trousers, shorts, long-shorts
        self.leg_colour = leg_colour or (50, 52, 60, 255)
        self.feet = feet                        # boots, bare, shoes
        self.boot_colour = boot_colour
        self.boot_height = boot_height          # how far up the shin the boot comes, 0-1
        self.belt = belt
        self.headgear = headgear                # band, goggles, visor, helmet, hood, None
        self.headgear_colour = headgear_colour
        self.beard = beard
        self.glow = glow                        # impact colour (defaults to the greybox's visor)
        self.veins = veins                      # colour of glowing lines over the skin and clothes
        self.kneepads = kneepads
        self.weapon = weapon                    # blade, wrench, baton
        self.heavy = heavy                      # a belly and a thicker neck
        self.seed = seed
        self.stubble = stubble                  # a few days' growth on the jaw
        self.scar = scar                        # a scar across the eye


def veins(p, look, top, bottom, half_width, rng, count=3):
    """Glowing lines running down a part - Arc's wiring, Flux's cracks, Crucible's molten seams."""
    if not look.veins:
        return
    for _ in range(count):
        x = rng.uniform(-half_width * 0.6, half_width * 0.6)
        y = rng.uniform(top, top + (bottom - top) * 0.3)
        points = [(x, y)]
        while y < bottom:
            y += rng.uniform(6, 14)
            x = max(-half_width * 0.7, min(half_width * 0.7, x + rng.uniform(-4, 4)))
            points.append((x, min(y, bottom)))
        p.line(points, look.veins, 1.3, glow=True)


def head_part(body, look, rng):
    r = body["head"]
    neck = body["neck"] + r
    p = Part()
    neck_w = r * (1.1 if look.heavy else 0.8)
    p.taper(r * 0.2, neck + 4, neck_w, neck_w * 1.1, shade(look.skin, 0.85))
    p.ellipse(0, 0, r * 0.92, r, look.skin)
    p.polygon([(r * 0.55, -r * 0.15), (r * 1.12, r * 0.25), (r * 0.6, r * 0.5)], look.skin)   # nose and jaw
    p.polygon([(r * 0.1, r * 0.55), (r * 0.8, r * 0.45), (r * 0.55, r * 0.9), (-r * 0.1, r * 0.85)], look.skin)

    if look.beard:
        p.polygon([(-r * 0.3, r * 0.35), (r * 0.85, r * 0.45), (r * 0.7, r * 1.05), (0, r * 1.15), (-r * 0.45, r * 0.7)], look.beard)

    hair = look.hair
    if hair and look.hair_style != "bald":
        style = look.hair_style
        if style in ("short", "ponytail", "long"):
            p.ellipse(-r * 0.15, -r * 0.45, r * 0.95, r * 0.62, hair)
            p.polygon([(-r * 0.95, -r * 0.4), (-r * 0.55, r * 0.55), (-r * 0.95, r * 0.4)], hair)
        if style == "buzz":
            p.ellipse(-r * 0.1, -r * 0.5, r * 0.88, r * 0.52, hair)
        if style == "mohawk":
            p.polygon([(-r * 0.6, -r * 0.7), (r * 0.4, -r * 1.25), (r * 0.6, -r * 0.8), (-r * 0.4, -r * 0.5)], hair)
        if style == "ponytail":
            p.taper(-r * 0.3, r * 1.4, r * 0.45, r * 0.25, hair, x=-r * 1.05, lean=-r * 0.25)
        if style == "long":
            p.polygon([(-r * 0.95, -r * 0.3), (-r * 0.2, -r * 0.2), (-r * 0.3, r * 1.6), (-r * 1.1, r * 1.5)], hair)

    eye = (r * 0.62, r * 0.1)
    gear = look.headgear
    colour = look.headgear_colour or look.glow
    if gear == "helmet":
        p.ellipse(-r * 0.05, -r * 0.15, r * 1.08, r * 1.0, colour)
        p.polygon([(-r * 1.1, 0), (r * 0.9, 0), (r * 0.9, r * 0.7), (-r * 1.05, r * 0.95)], colour)
        p.polygon([(r * 0.05, -r * 0.18), (r * 1.15, -r * 0.1), (r * 1.1, r * 0.22), (r * 0.05, r * 0.2)], look.glow, glow=True)
        return p
    if gear == "hood":
        p.polygon([(-r * 1.15, -r * 0.3), (-r * 0.4, -r * 1.15), (r * 0.6, -r * 1.05), (r * 0.95, -r * 0.4),
                   (r * 0.35, -r * 0.55), (-r * 0.5, r * 0.3), (-r * 0.8, r * 1.6), (-r * 1.3, r * 1.4)], colour)
    if gear == "band":
        p.polygon([(-r * 0.92, -r * 0.55), (r * 0.9, -r * 0.55), (r * 0.9, -r * 0.32), (-r * 0.92, -r * 0.32)], colour)
    if gear == "goggles":
        # pushed up on the forehead
        p.polygon([(-r * 0.92, -r * 0.62), (r * 0.9, -r * 0.62), (r * 0.9, -r * 0.42), (-r * 0.92, -r * 0.42)], (30, 28, 30, 255))
        p.ellipse(r * 0.5, -r * 0.55, r * 0.34, r * 0.24, colour, glow=True)
    if gear == "visor":
        p.polygon([(r * 0.2, -r * 0.12), (r * 1.08, -r * 0.05), (r * 1.05, r * 0.25), (r * 0.2, r * 0.22)], colour, glow=True)
        return p

    # the face: angry, hit too often and not finished yet
    glowing = look.veins and look.top in ("rock", "bodysuit")
    angry_face(p, r, look.skin, glow=look.glow if glowing else None,
               stubble=shade(look.skin, 0.55) if look.stubble else None, scar=look.scar,
               maw=look.glow if look.top == "rock" else None, rng=rng, beard=look.beard)
    if look.hair_style != "bald" or look.top == "rock":
        p.ellipse(-r * 0.12, r * 0.08, r * 0.2, r * 0.27, shade(look.skin, 0.85))
        p.ink([(-r * 0.15, -r * 0.05), (-r * 0.05, r * 0.08), (-r * 0.14, r * 0.22)], r * 0.03)
    return p


def torso_part(body, look, rng):
    L, W = body["torso"], body["width"]["torso"]
    p = Part(bottom=170)
    shoulder, waist, hip = W * 0.62, W * 0.46, W * 0.48
    belly = W * (0.62 if look.heavy else 0.5)
    outline = [(-shoulder * 0.9, -L * 0.12), (shoulder * 0.85, -L * 0.12), (shoulder, L * 0.06), (belly, L * 0.55),
               (hip, L + 2), (-hip, L + 2), (-waist, L * 0.55), (-shoulder, L * 0.06)]
    bare = look.top in ("bare", "apron", "singlet", "tank")
    base = look.skin if bare else look.top_colour
    p.polygon(outline, base)
    p.ellipse(0, -L * 0.04, shoulder * 0.95, L * 0.12, base)

    top, trim = look.top_colour, look.trim
    if look.top == "tank":
        p.polygon([(-waist * 0.95, L * 0.05), (-waist * 0.4, -L * 0.1), (waist * 0.2, -L * 0.1), (shoulder * 0.7, L * 0.12),
                   (belly, L * 0.55), (hip, L + 2), (-hip, L + 2), (-waist, L * 0.55)], top)
    if look.top == "singlet":
        p.polygon([(-waist * 0.7, -L * 0.1), (-waist * 0.3, -L * 0.1), (shoulder * 0.3, L * 0.18), (shoulder * 0.45, L * 0.04),
                   (shoulder * 0.7, L * 0.04), (belly, L * 0.55), (hip, L + 2), (-hip, L + 2), (-waist, L * 0.55)], top)
        if trim:
            p.line([(belly * 0.95, L * 0.5), (hip * 0.95, L)], trim, 2.4)
    if look.top == "apron":
        p.polygon([(-W * 0.1, L * 0.15), (belly * 0.95, L * 0.12), (belly * 1.02, L * 0.55), (hip * 1.05, L + 10), (-W * 0.15, L + 10)], top)
        p.line([(-W * 0.1, L * 0.15), (-shoulder * 0.6, -L * 0.08)], shade(top, 0.7), 3)
        p.line([(-W * 0.3, L * 0.5), (belly, L * 0.5)], shade(top, 0.7), 2.5)
    if look.top == "gi":
        p.polygon([(shoulder * 0.05, -L * 0.12), (shoulder * 0.6, -L * 0.12), (belly * 0.95, L * 0.45), (belly * 0.7, L * 0.5)], look.skin)
        p.line([(shoulder * 0.05, -L * 0.12), (belly * 0.75, L * 0.5), (hip * 0.9, L)], trim or shade(top, 1.4), 3)
    if look.top in ("jacket", "coveralls", "bodysuit", "rashguard"):
        p.polygon([(shoulder * 0.2, -L * 0.13), (shoulder * 0.6, -L * 0.13), (shoulder * 0.55, -L * 0.02), (shoulder * 0.25, -L * 0.02)], look.skin)
        if trim:
            p.line([(shoulder * 0.62, -L * 0.05), (belly * 0.96, L * 0.55), (hip * 0.96, L)], trim, 2.2)
    if look.top == "jacket":
        p.polygon([(shoulder * 0.1, -L * 0.16), (shoulder * 0.75, -L * 0.14), (shoulder * 0.8, -L * 0.02), (shoulder * 0.05, -L * 0.04)], shade(top, 0.75))
    if look.top == "coveralls":
        p.polygon([(belly * 0.2, L * 0.2), (belly * 0.75, L * 0.2), (belly * 0.75, L * 0.38), (belly * 0.2, L * 0.38)], shade(top, 0.82))
        p.line([(belly * 0.4, L * 0.2), (belly * 0.4, L * 0.38)], (200, 200, 200, 255), 1.2)  # a pen in the pocket
    if look.top == "armour":
        p.polygon([(-W * 0.2, L * 0.02), (belly * 0.95, L * 0.0), (belly, L * 0.45), (-W * 0.15, L * 0.5)], shade(top, 1.25))
        for y in (0.58, 0.72, 0.86):
            p.line([(-waist * 0.9, L * y), (hip * 0.95, L * y)], shade(top, 0.7), 1.5)
        p.line([(belly * 0.7, L * 0.1), (belly * 0.75, L * 0.4)], look.glow, 2)
    if look.top in ("bare", "rock") or (look.top == "apron"):
        # a chest that's been worked: the pec swelling out at the front, the line under it, the ribs and abs
        p.ellipse(belly * 0.55, L * 0.16, W * 0.34, L * 0.16, look.skin if look.top != "apron" else look.skin)
        p.ink([(shoulder * 0.05, L * 0.3), (belly * 0.7, L * 0.33), (belly * 1.0, L * 0.26)], 1.0)
        for row in range(3):
            y = L * (0.46 + row * 0.13)
            p.ink([(belly * 0.35, y), (belly * 0.75, y - 1)], 0.7)
        p.ink([(belly * 0.55, L * 0.4), (belly * 0.55, L * 0.86)], 0.7)
        for k in range(3):                                                         # serratus, down the side
            y = L * (0.32 + k * 0.08)
            p.ink([(belly * 0.05, y), (belly * 0.22, y + 3)], 0.5)
    if not bare and look.top not in ("rock",):
        p.ink([(belly * 0.3, L * 0.62), (belly * 0.5, L * 0.7)], 0.7)          # creases where the cloth bunches
        p.ink([(-waist * 0.4, L * 0.35), (-waist * 0.1, L * 0.42)], 0.7)
    veins(p, look, -L * 0.05, L, W * 0.5, rng, count=5)
    return p, (0, 0), (0, L)


def pelvis_part(body, look):
    W = body["width"]["torso"]
    wt = body["width"]["thigh"]
    p = Part()
    width = max(W * 0.95, wt * 1.6)
    colour = look.leg_colour
    if look.top in ("singlet", "bodysuit", "coveralls", "rock"):
        colour = look.top_colour if look.top != "rock" else shade(look.skin, 0.8)
    depth = wt * 0.6
    p.polygon([(-width / 2, -6), (width / 2, -6), (width * 0.47, depth), (-width * 0.47, depth)], colour)
    p.ellipse(0, depth, width * 0.47, wt * 0.35, colour)
    if look.top == "apron":
        p.polygon([(-W * 0.15, -4), (width * 0.55, -4), (width * 0.55, wt * 1.4), (-W * 0.1, wt * 1.4)], look.top_colour)
    if look.belt:
        p.polygon([(-width * 0.5, -5), (width * 0.5, -5), (width * 0.5, 4), (-width * 0.5, 4)], look.belt)
        p.polygon([(width * 0.3, -6), (width * 0.45, -6), (width * 0.45, 5), (width * 0.3, 5)], (180, 160, 120, 255))
    if look.top == "coveralls":
        # tool belt pouches
        p.polygon([(-width * 0.45, 3), (-width * 0.1, 3), (-width * 0.12, 16), (-width * 0.42, 16)], (70, 56, 40, 255))
    return p


def arm_parts(body, look, rng):
    ua, fa = body["upper_arm"], body["forearm"]
    wu, wf = body["width"]["upper"], body["width"]["fore"]
    upper = Part()
    upper.taper(0, ua, wu + 3, wu * 0.85, look.skin)
    # muscle: the shoulder cap, the bicep swelling at the front, the tricep at the back - the outline
    # bulges, so the cel shading picks the shapes up on its own
    upper.ellipse(wu * 0.08, ua * 0.16, wu * 0.66, ua * 0.2, look.skin)
    upper.ellipse(wu * 0.3, ua * 0.52, wu * 0.4, ua * 0.25, look.skin)
    upper.ellipse(-wu * 0.28, ua * 0.45, wu * 0.36, ua * 0.24, look.skin)
    upper.ink([(wu * 0.05, ua * 0.32), (wu * 0.5, ua * 0.3)], 0.6)              # where the shoulder meets the bicep
    upper.ink([(-wu * 0.5, ua * 0.3), (-wu * 0.38, ua * 0.62)], 0.5)
    sleeve = {"long": ua + 4, "short": ua * 0.5}.get(look.sleeves)
    if look.top in ("armour",):
        upper.taper(0, ua + 4, wu + 5, wu * 0.95, look.sleeve_colour)
        upper.ellipse(0, -2, wu * 0.75, wu * 0.6, shade(look.top_colour, 1.2))
    elif sleeve:
        upper.taper(0, sleeve, wu + 5, wu * 0.95, look.sleeve_colour)
    elif look.top in ("jacket", "coveralls", "gi", "bodysuit", "rashguard"):
        upper.ellipse(0, -2, wu * 0.65, wu * 0.5, look.top_colour)
    upper.ink([(wu * 0.15, ua * 0.86), (wu * 0.42, ua * 0.95)], 0.7)          # the crease inside the elbow
    veins(upper, look, 0, ua, wu * 0.5, rng, 2)

    fore = Part()
    fore.taper(0, fa, wf + 2, wf * 0.85, look.skin)
    fore.ellipse(wf * 0.05, fa * 0.28, wf * 0.64, fa * 0.22, look.skin)          # the forearm swelling under the elbow
    fore.ink([(wf * 0.35, fa * 0.12), (wf * 0.2, fa * 0.5)], 0.5)
    if look.sleeves == "long" or look.top == "armour":
        fore.taper(0, fa * (0.95 if look.top == "armour" else 0.8), wf + 4, wf * 0.95, look.sleeve_colour)
    if look.hands == "wraps":
        for y in np.arange(fa * 0.6, fa, 5.5):
            fore.line([(-wf * 0.45, y), (wf * 0.45, y + 2.5)], look.hand_colour or (222, 214, 198, 255), 2.4)
    if look.hands == "gloves":
        fore.taper(fa * 0.75, fa, wf + 3, wf * 1.05, look.hand_colour)
    fore.ink([(-wf * 0.3, fa * 0.25), (-wf * 0.1, fa * 0.45)], 0.6)            # a tendon line
    veins(fore, look, 0, fa * 0.9, wf * 0.5, rng, 2)
    return (upper, (0, 0), (0, ua)), (fore, (0, 0), (0, fa))


def hand_part(body, look, glow=None):
    f = body["width"]["fist"]
    colour = glow or (look.hand_colour if look.hands in ("gloves", "wraps") else look.skin)
    p = Part()
    hot = bool(glow)
    if glow:
        p.polygon([(-f * 0.4, -f * 2.8), (f * 0.4, -f * 2.8), (f * 0.85, 0), (-f * 0.85, 0)], glow[:3] + (110,), glow=True)
    p.ellipse(0, f * 0.1, f * 0.95, f * 1.02, colour, glow=hot)
    p.polygon([(-f * 0.85, f * 0.35), (f * 0.85, f * 0.35), (f * 0.72, f * 1.1), (-f * 0.72, f * 1.1)], colour, glow=hot)
    # the knuckles and the thumb across the front
    for y in (0.3, 0.62, 0.92):
        p.line([(-f * 0.7, f * y), (f * 0.7, f * y + 0.8)], INK if not hot else shade(colour, 0.7), 0.8, glow=hot)
    p.line([(f * 0.6, -f * 0.3), (f * 0.2, f * 0.2), (f * 0.75, f * 0.25)], INK if not hot else shade(colour, 0.7), 0.8, glow=hot)
    return p


def leg_parts(body, look, rng):
    th, sh = body["thigh"], body["shin"]
    wt, ws = body["width"]["thigh"], body["width"]["shin"]
    thigh = Part()
    shorts = look.legs in ("shorts", "long-shorts")
    rock = look.top == "rock"          # nothing to wear - the legs are the same slag as the rest
    bare_thigh = shorts or rock
    thigh.taper(0, th, wt + 4, wt * 0.85, look.skin if bare_thigh else look.leg_colour)
    # the quad at the front of the thigh and the hamstring behind
    thigh.ellipse(wt * 0.2, th * 0.55, wt * 0.42, th * 0.3, look.skin if bare_thigh else look.leg_colour)
    thigh.ellipse(-wt * 0.22, th * 0.4, wt * 0.38, th * 0.28, look.skin if bare_thigh else look.leg_colour)
    if bare_thigh:
        thigh.ink([(wt * 0.1, th * 0.82), (wt * 0.42, th * 0.7)], 0.6)
    if look.top == "singlet":
        thigh.taper(0, th * 0.4, wt + 5, wt * 0.95, look.top_colour)
    elif look.top == "bodysuit":
        thigh.taper(0, th + 2, wt + 5, wt * 0.9, look.top_colour)
    elif shorts and not rock:
        thigh.taper(0, th * (0.75 if look.legs == "long-shorts" else 0.5), wt + 6, wt * 1.05, look.leg_colour)
        if look.trim:
            y = th * (0.75 if look.legs == "long-shorts" else 0.5)
            thigh.line([(-wt * 0.5, y), (wt * 0.55, y - 1)], look.trim, 2)
    elif not rock:
        thigh.line([(wt * 0.3, th * 0.2), (wt * 0.35, th * 0.75)], shade(look.leg_colour, 0.8), 1.3)
    for y in (0.35, 0.62):                                                     # cloth folds
        thigh.ink([(-wt * 0.35, th * y), (-wt * 0.05, th * y + 3)], 0.6)
    veins(thigh, look, 0, th, wt * 0.5, rng, 2)

    shin = Part()
    bare_shin = shorts or rock or look.top == "singlet"
    shin_colour = look.skin if bare_shin else (look.top_colour if look.top == "bodysuit" else look.leg_colour)
    shin.taper(0, sh, ws + 2, ws * 0.9, shin_colour)
    shin.ellipse(-ws * 0.22, sh * 0.32, ws * 0.58, sh * 0.2, shin_colour)        # the calf
    if bare_shin:
        shin.ellipse(ws * 0.12, ws * 0.1, ws * 0.42, ws * 0.38, shin_colour)      # the kneecap
        shin.ink([(-ws * 0.55, sh * 0.42), (-ws * 0.2, sh * 0.5)], 0.5)
    if look.kneepads:
        shin.taper(-ws * 0.1, sh * 0.55, ws + 5, ws * 0.95, look.kneepads)
    if look.feet != "bare":
        top = sh * (1 - look.boot_height)
        shin.taper(top, sh + 2, ws + 3, ws * 1.05, look.boot_colour)
        shin.line([(-ws * 0.5, top + 1), (ws * 0.5, top + 1)], shade(look.boot_colour, 1.8), 1.4)
    shin.ink([(ws * 0.1, ws * 0.15), (ws * 0.4, ws * 0.3)], 0.6)                # the knee
    veins(shin, look, 0, sh, ws * 0.5, rng, 2)
    return (thigh, (0, 0), (0, th)), (shin, (0, 0), (0, sh))


def foot_part(body, look, glow=None):
    f = body["width"]["foot"]
    p = Part()
    colour = look.skin if look.feet == "bare" else look.boot_colour
    toe = f * (2.2 if look.feet != "bare" else 2.0)
    p.polygon([(-f * 0.85, -f * 0.9), (f * 0.7, -f * 0.9), (f * 1.0, 0), (toe, f * 0.25), (toe + f * 0.15, f * 0.95), (-f, f * 0.95)], colour)
    if look.feet == "bare":
        for x in (0.55, 0.75, 0.95):
            p.line([(toe * x, f * 0.5), (toe * x + 1.5, f * 0.95)], shade(colour, 0.75), 0.8)
    else:
        p.polygon([(-f, f * 0.72), (toe + f * 0.15, f * 0.72), (toe + f * 0.15, f), (-f, f)], shade(colour, 0.55))
    if glow:
        p.polygon([(-f, f * 0.6), (toe + f * 0.4, f * 0.5), (toe + f * 0.4, f * 1.1), (-f, f * 1.1)], glow, glow=True)
    elif look.feet != "bare":
        p.ink([(f * 0.2, -f * 0.6), (f * 1.0, f * 0.1)], 0.7)        # laces
    return p


def weapon_part(body, look):
    L = body["weapon"]
    p = Part(top=-30, bottom=L + 40)
    if look.weapon == "blade":
        p.taper(-10, 16, 6, 6, (40, 30, 44, 255))                                        # the wrapped grip
        for y in range(-8, 16, 4):
            p.line([(-3, y), (3, y + 2)], (110, 90, 120, 255), 1)
        p.polygon([(-9, 16), (9, 16), (9, 20), (-9, 20)], (190, 160, 90, 255))           # guard
        p.polygon([(-3.2, 20), (3.2, 20), (2.6, L - 10), (0, L + 1), (-2.6, L - 14)], (214, 220, 230, 255))
        p.line([(1.6, 22), (1.4, L - 12)], (250, 252, 255, 255), 1)                      # the edge catching light
    if look.weapon == "wrench":
        p.taper(-6, L - 12, 7, 8, (150, 150, 160, 255))
        p.ellipse(0, L - 4, 11, 9, (160, 160, 170, 255))
        p.polygon([(-4, L - 2), (4, L - 2), (4, L + 8), (-4, L + 8)], (0, 0, 0, 0))
        p.draw.polygon([p.px(-4, L - 3), p.px(4, L - 3), p.px(4, L + 9), p.px(-4, L + 9)], fill=(0, 0, 0, 0))
        p.taper(-6, 18, 9, 9, (60, 30, 28, 255))                                         # rubber grip
    if look.weapon == "baton":
        p.taper(-8, L, 7, 6, (34, 34, 38, 255))
        p.taper(-8, 18, 9, 9, (20, 20, 22, 255))
        p.taper(L - 8, L + 1, 7, 7, look.glow, glow=True)                                            # the charged tip
    return p, (0, 0), (0, L)


def kit(fighter, look):
    """Every part for one fighter, sized from their recorded body."""
    from rig import load_poses
    body_obj, _ = load_poses(fighter)
    body = {k: getattr(body_obj, k) for k in ("thigh", "shin", "torso", "neck", "head", "upper_arm", "forearm", "width", "weapon")}
    look.glow = look.glow or body_obj.visor
    rng = np.random.default_rng(look.seed)

    parts = {}
    p, a, b = torso_part(body, look, rng)
    parts["torso"] = (p, a, b)
    parts["pelvis"] = (pelvis_part(body, look), (0, 0), None)
    parts["head"] = (head_part(body, look, rng), (0, 0), None)
    parts["upper_arm"], parts["forearm"] = arm_parts(body, look, rng)
    parts["hand"] = (hand_part(body, look), (0, 0), None)
    parts["fist-impact"] = (hand_part(body, look, glow=look.glow), (0, 0), None)
    parts["thigh"], parts["shin"] = leg_parts(body, look, rng)
    parts["foot"] = (foot_part(body, look), (0, 0), None)
    parts["foot-impact"] = (foot_part(body, look, glow=look.glow), (0, 0), None)
    if body["weapon"]:
        parts["weapon"] = weapon_part(body, look)
    return parts, {"hand": "fist-impact", "foot": "foot-impact"}


LOOKS = {
    # rooftop courier, the grid wired into her nerves: navy jacket, cyan lines, goggles, running shoes
    "arc": Look(stubble=False, skin=(116, 76, 54, 255), hair=(24, 18, 16, 255), hair_style="ponytail", top="jacket",
                top_colour=(44, 58, 84, 255), trim=(110, 220, 255, 255), sleeves="long", hands="gloves",
                hand_colour=(30, 32, 40, 255), leg_colour=(36, 44, 62, 255), feet="shoes",
                boot_colour=(220, 226, 232, 255), boot_height=0.1, headgear="goggles",
                veins=(110, 220, 255, 255), seed=2),
    # forty years on the furnaces: leather apron over bare arms, heavy gloves, amber goggles, grey beard
    "kiln": Look(scar=True, skin=(168, 112, 86, 255), hair=(150, 146, 140, 255), hair_style="bald", top="apron",
                 top_colour=(96, 56, 36, 255), hands="gloves", hand_colour=(76, 72, 68, 255),
                 leg_colour=(70, 52, 42, 255), boot_colour=(36, 30, 28, 255), boot_height=0.42,
                 belt=(40, 30, 26, 255), headgear="goggles", headgear_colour=(255, 196, 96, 255),
                 beard=(170, 166, 160, 255), heavy=True, seed=3),
    # the last student of the sword school: dark violet gi, white trim, long ponytail, the blade
    "hamon": Look(stubble=False, scar=True, skin=(222, 186, 160, 255), hair=(20, 16, 22, 255), hair_style="ponytail", top="gi",
                  top_colour=(70, 48, 76, 255), trim=(236, 232, 240, 255), sleeves="short",
                  leg_colour=(40, 30, 44, 255), boot_colour=(26, 22, 28, 255), boot_height=0.25,
                  belt=(236, 232, 240, 255), headgear="band", headgear_colour=(236, 232, 240, 255),
                  weapon="blade", seed=4),
    # nine years in the pits: bare chest, long boxing shorts, taped fists, high boxing boots
    "grind": Look(scar=True, skin=(150, 100, 74, 255), hair=(30, 22, 18, 255), hair_style="buzz", top="bare",
                  hands="gloves", hand_colour=(222, 214, 200, 255), legs="long-shorts",
                  leg_colour=(114, 40, 34, 255), trim=(255, 154, 77, 255), boot_colour=(36, 30, 28, 255),
                  boot_height=0.45, belt=(255, 154, 77, 255), beard=(40, 30, 24, 255), seed=5),
    # the maintenance engineer: olive coveralls, tool belt, green-lensed goggles, the big wrench
    "solder": Look(skin=(206, 168, 140, 255), hair=(90, 60, 40, 255), hair_style="short", top="coveralls",
                   top_colour=(72, 80, 62, 255), trim=(120, 255, 150, 255), sleeves="long", hands="gloves",
                   hand_colour=(54, 56, 52, 255), legs="trousers", leg_colour=(72, 80, 62, 255),
                   boot_colour=(40, 36, 30, 255), boot_height=0.38, headgear="goggles",
                   headgear_colour=(120, 255, 150, 255), kneepads=(54, 56, 52, 255), weapon="wrench", seed=6),
    # the kickboxer who never throws first: tank top, Thai shorts, wraps, bare feet
    "quench": Look(skin=(196, 150, 118, 255), hair=(36, 30, 28, 255), hair_style="short", top="tank",
                   top_colour=(46, 70, 82, 255), hands="wraps", hand_colour=(190, 240, 255, 255),
                   legs="shorts", leg_colour=(46, 70, 82, 255), trim=(190, 240, 255, 255), feet="bare",
                   seed=7),
    # the cage league champion: rash guard, fight shorts, red open-finger gloves, bare feet
    "alloy": Look(stubble=False, skin=(214, 170, 140, 255), hair=(120, 50, 30, 255), hair_style="ponytail", top="rashguard",
                  top_colour=(96, 78, 58, 255), trim=(255, 214, 120, 255), sleeves="short",
                  sleeve_colour=(96, 78, 58, 255), hands="gloves", hand_colour=(176, 56, 48, 255),
                  legs="shorts", leg_colour=(54, 44, 34, 255), feet="bare", seed=8),
    # Subject 00: a torn lab suit, skin gone grey, crimson running through all of it
    "flux": Look(stubble=False, skin=(170, 160, 166, 255), hair=(232, 228, 232, 255), hair_style="buzz", top="bodysuit",
                 top_colour=(40, 30, 36, 255), hands="bare", feet="bare",
                 veins=(227, 50, 85, 255), seed=9),
    # the foundry wrestling champion: singlet, tall wrestling boots, taped hands, beard
    "anvil": Look(skin=(190, 140, 110, 255), hair=(44, 32, 26, 255), hair_style="short", top="singlet",
                  top_colour=(72, 72, 78, 255), trim=(255, 154, 77, 255), hands="wraps",
                  hand_colour=(40, 40, 44, 255), boot_colour=(30, 30, 32, 255), boot_height=0.55,
                  beard=(44, 32, 26, 255), heavy=True, seed=10),
    # what the Forge was built to make: cooled slag for skin, molten underneath
    "crucible": Look(stubble=False, skin=(66, 48, 42, 255), top="rock", top_colour=(66, 48, 42, 255), hands="bare",
                     feet="bare", veins=(255, 150, 70, 255), glow=(255, 200, 120, 255), heavy=True, seed=11),
    # Commander Brask's troops: slate armour, red visor, the stun baton
    "cindrex-enforcer": Look(skin=(190, 150, 120, 255), top="armour", top_colour=(58, 64, 76, 255),
                             sleeve_colour=(58, 64, 76, 255), hands="gloves", hand_colour=(36, 40, 48, 255),
                             leg_colour=(48, 54, 64, 255), boot_colour=(28, 30, 36, 255), boot_height=0.45,
                             belt=(30, 32, 38, 255), headgear="helmet", headgear_colour=(58, 64, 76, 255),
                             kneepads=(70, 78, 92, 255), weapon="baton", seed=12),
}

FIGHTERS = {"temper": temper, **{name: (lambda name=name: kit(name, LOOKS[name])) for name in LOOKS}}


def write(fighter):
    parts, impact = FIGHTERS[fighter]()
    folder = os.path.join(ART, fighter)
    os.makedirs(os.path.join(folder, "parts"), exist_ok=True)

    rig_parts = {}
    for name, (part, pivot, tip) in parts.items():
        file = f"parts/{name}.png"
        part.finish().save(os.path.join(folder, file))
        entry = {"file": file, "pivot": part.pivot(*pivot)}
        if tip:
            entry["tip"] = part.pivot(*tip)
        rig_parts[name] = entry

    rig = {
        "note": "Which part goes on which bone. Pivot = the point on the joint, tip = the point on the next joint, "
                "in the part's own pixels. Parts are drawn hanging straight down, facing right.",
        "pixelsPerUnit": PPU,
        "backShade": 0.62,
        "lightBands": 3,
        "parts": rig_parts,
        "impact": impact,
        "swaps": {},
    }
    with open(os.path.join(folder, "rig.json"), "w", encoding="utf-8") as f:
        f.write(compact(rig) + "\n")
    print(f"{fighter}: {len(rig_parts)} parts -> {folder}")


if __name__ == "__main__":
    names = sys.argv[1:] or list(FIGHTERS)
    for name in names:
        if name not in FIGHTERS:
            print(f"No placeholder parts for '{name}' yet - only {', '.join(FIGHTERS)}.")
            sys.exit(1)
        write(name)
