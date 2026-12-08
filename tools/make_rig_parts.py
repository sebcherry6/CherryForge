"""
Paints placeholder body parts for a fighter's rig and writes their rig.json, so the rig works end to
end before the real parts are drawn. Every part is a flat-shaded shape with an outline - replace the
PNGs in art/fighters/<id>/parts with your own drawings (same pivot points, or update rig.json) and run
tools/bake_fighter.py <id>.

    python tools/make_rig_parts.py temper

This overwrites the parts and rig.json, so don't run it once you've started drawing your own.
Only Temper has a placeholder set so far.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

from greybox import compact
from rig import ART

PPU = 4        # part pixels per body unit
AA = 3         # drawn this much bigger, then shrunk, for smooth edges

OUTLINE = (18, 14, 14, 255)


class Part:
    """A canvas for one part, in body units. (0, 0) is the joint; y goes down the bone."""

    def __init__(self, left=-70, top=-70, right=70, bottom=140):
        # drawn on a roomy canvas and cropped to the drawing in finish()
        self.left, self.top = left, top
        self.crop = (0, 0)
        self.w, self.h = right - left, bottom - top
        self.image = Image.new("RGBA", (int(self.w * PPU * AA), int(self.h * PPU * AA)), (0, 0, 0, 0))
        self.draw = ImageDraw.Draw(self.image)

    def px(self, x, y):
        return ((x - self.left) * PPU * AA, (y - self.top) * PPU * AA)

    def polygon(self, points, colour):
        self.draw.polygon([self.px(*p) for p in points], fill=colour)

    def ellipse(self, cx, cy, rx, ry, colour):
        a, b = self.px(cx - rx, cy - ry), self.px(cx + rx, cy + ry)
        self.draw.ellipse([a, b], fill=colour)

    def taper(self, top_y, bottom_y, top_w, bottom_w, colour, x=0.0, lean=0.0):
        """A limb segment: two round ends joined up, top_w wide at top_y and bottom_w at bottom_y."""
        self.ellipse(x, top_y, top_w / 2, top_w / 2, colour)
        self.ellipse(x + lean, bottom_y, bottom_w / 2, bottom_w / 2, colour)
        self.polygon([(x - top_w / 2, top_y), (x + top_w / 2, top_y),
                      (x + lean + bottom_w / 2, bottom_y), (x + lean - bottom_w / 2, bottom_y)], colour)

    def line(self, points, colour, width):
        self.draw.line([self.px(*p) for p in points], fill=colour, width=int(width * PPU * AA))

    def finish(self, light=0.18, shadow=0.34, outline=1.2):
        """Light on the front edge (right), shadow on the back, a dark outline round it all."""
        rgba = np.asarray(self.image, np.float32)
        h, w = rgba.shape[:2]
        across = np.linspace(-1, 1, w)[None, :, None]           # -1 = back edge, 1 = front edge
        darker = np.clip(-across, 0, 1) * shadow
        lighter = np.clip(across - 0.3, 0, 1) * light
        rgb = rgba[..., :3] * (1 - darker) + 255 * lighter
        body = Image.fromarray(np.dstack([np.clip(rgb, 0, 255), rgba[..., 3:]]).astype(np.uint8), "RGBA")

        grow = int(outline * PPU * AA) | 1
        ring = body.getchannel("A").filter(ImageFilter.MaxFilter(grow))
        out = Image.new("RGBA", (w, h), OUTLINE)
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
    p.line([(10, -2), (19, -3)], (40, 26, 22, 255), 1.2)                      # brow
    p.ellipse(15, 3, 2.6, 2.2, (30, 20, 18, 255))                             # eye
    parts["head"] = (p, (0, 0), None)

    # arms: bare, with the vest's shoulder over the top of the upper arm
    p = Part()
    p.taper(0, 66, 26, 20, SKIN)
    p.ellipse(0, -2, 16, 13, VEST)
    parts["upper_arm"] = (p, (0, 0), (0, 66))

    p = Part()
    p.taper(0, 64, 21, 17, SKIN)
    for y in range(36, 66, 6):                                                # wraps up the wrist
        p.line([(-10, y), (10, y + 3)], WRAP, 2.8)
    parts["forearm"] = (p, (0, 0), (0, 64))

    # hand: a wrapped fist, knuckles at the bottom (where the forearm points)
    p = Part()
    p.ellipse(0, 2, 14, 15, WRAP)
    p.polygon([(-13, 6), (13, 6), (11, 16), (-11, 16)], WRAP)
    for y in (-4, 4, 11):
        p.line([(-11, y), (11, y + 2)], (190, 180, 165, 255), 1.0)
    parts["hand"] = (p, (0, 0), None)

    # the impact fist: hot, with a smear trailing back up the arm
    p = Part()
    p.polygon([(-8, -42), (8, -42), (13, 0), (-13, 0)], (255, 150, 80, 110))
    p.ellipse(0, 2, 15, 16, GLOW)
    p.polygon([(-14, 6), (14, 6), (12, 17), (-12, 17)], GLOW)
    for y in (-4, 4, 11):
        p.line([(-11, y), (11, y + 2)], (255, 170, 90, 255), 1.2)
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
    p.polygon([(-14, 9), (34, 7), (34, 15), (-14, 15)], GLOW)
    parts["foot-impact"] = (p, (0, 0), None)

    impact = {"hand": "fist-impact", "foot": "foot-impact"}
    return parts, impact


FIGHTERS = {"temper": temper}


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
