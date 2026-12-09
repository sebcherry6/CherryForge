"""
Painted rigs: drawing a fighter from body parts instead of the greybox mannequin.

A fighter's rig lives in art/fighters/<id>/:

    rig.json     which picture goes on which bone, and where it's pinned
    parts/       the body parts, one PNG each, drawn hanging straight down
    frames/      optional: whole hand-drawn frames, named after the sprite they replace
    poses.json   every sprite's pose, written by the greybox scripts - don't edit it by hand

The skeleton and the poses are the same ones the greybox uses, so hit and hurt boxes, timing and
fighter.json don't change - only the pictures do. tools/bake_fighter.py repaints a fighter's sprites
from its rig without touching fighter.json.

How a part is pinned (all in the part's own pixels):
    pivot  - the point that sits on the joint (top of an upper arm = the shoulder)
    tip    - optional: the point that sits on the next joint (bottom of the upper arm = the elbow).
             With a tip the part is turned and scaled to fit the bone exactly. Without one it's turned
             to follow the bone and scaled by pixelsPerUnit.
Draw every part as if the fighter is standing facing right with the limb hanging straight down.

Swaps change a part for one frame:
    impact - on the frame an attack hits, the hand or foot doing it becomes this part instead
             ({"hand": "fist-impact", "foot": "foot-impact"}, or per side: "f_hand", "b_foot"...)
    swaps  - by sprite name, any slot to any part, "" to hide it: {"jab-2": {"f_hand": "fist-smear"}}
"""
import json
import math
import os
from dataclasses import asdict

from PIL import Image

from greybox import ROOT, SIZE, SUPER, AXIS, Body, skeleton, to_image

ART = os.path.join(ROOT, "art", "fighters")

# Back to front. b_ = the far side of the body, f_ = the near side. A slot with no part of its own
# uses the part without the prefix (b_forearm -> forearm), darkened by backShade on the far side.
ORDER = ["b_upper_arm", "b_forearm", "b_hand", "b_thigh", "b_shin", "b_foot",
         "torso", "pelvis", "head",
         "f_thigh", "f_shin", "f_foot",
         "f_upper_arm", "f_forearm", "weapon", "f_hand"]


# the greybox's attacking limb -> the slot whose part gets swapped on impact
IMPACT_SLOTS = {"f_fist": "f_hand", "b_fist": "b_hand", "f_foot": "f_foot", "b_foot": "b_foot"}


def impact_sprites(animations, moves):
    """The sprites where an attack lands: frames with a hit box, in an animation a hitting move uses.
    animations / moves as fighter.json has them. Intros and win poses have boxes too, but no move."""
    attacking = {m.get("animation") for m in moves.values() if m.get("hits")}
    return {frame["sprite"] for name, animation in animations.items() if name in attacking
            for frame in animation.get("frames", []) if frame.get("hit")}


def bones(s):
    """Every slot's bone: (start joint, direction it points, end joint or None) in skeleton space, y up."""
    def towards(a, b):
        dx, dy = b[0] - a[0], b[1] - a[1]
        length = math.hypot(dx, dy) or 1.0
        return (dx / length, dy / length)

    out = {
        "torso": (s["shoulder"], towards(s["shoulder"], s["hip"]), s["hip"]),
        "pelvis": (s["hip"], towards(s["shoulder"], s["hip"]), None),
        "head": (s["head"], towards(s["head"], s["shoulder"]), None),
    }
    for side in ("f", "b"):
        shoulder, elbow, fist = s["shoulder"], s[f"{side}_elbow"], s[f"{side}_fist"]
        hip, knee, foot = s["hip"], s[f"{side}_knee"], s[f"{side}_foot"]
        out[f"{side}_upper_arm"] = (shoulder, towards(shoulder, elbow), elbow)
        out[f"{side}_forearm"] = (elbow, towards(elbow, fist), fist)
        out[f"{side}_hand"] = (fist, towards(elbow, fist), None)
        out[f"{side}_thigh"] = (hip, towards(hip, knee), knee)
        out[f"{side}_shin"] = (knee, towards(knee, foot), foot)
        out[f"{side}_foot"] = (foot, towards(knee, foot), None)
    if "weapon" in s:
        out["weapon"] = (s["f_fist"], towards(s["f_fist"], s["weapon"]), s["weapon"])
    return out


class Rig:
    def __init__(self, folder, data):
        self.folder = folder
        self.data = data
        self.ppu = float(data.get("pixelsPerUnit", 4))
        self.back_shade = float(data.get("backShade", 0.62))
        self.parts = data.get("parts", {})
        self.swaps = data.get("swaps", {})
        self.impact = data.get("impact", {})
        self._images = {}

    @staticmethod
    def path(fighter):
        return os.path.join(ART, fighter, "rig.json")

    @classmethod
    def load(cls, fighter):
        """The fighter's rig, or None if they haven't got one (they stay a greybox)."""
        path = cls.path(fighter)
        if not os.path.exists(path):
            return None
        with open(path, encoding="utf-8") as f:
            return cls(os.path.dirname(path), json.load(f))

    # ---- checking ----

    def problems(self, sprites=()):
        """Everything wrong with the rig, as readable lines. sprites = the sprite names it'll be used for."""
        found = []
        for name, part in self.parts.items():
            if "file" not in part or "pivot" not in part:
                found.append(f"part '{name}' needs a file and a pivot")
            elif not os.path.exists(os.path.join(self.folder, part["file"])):
                found.append(f"part '{name}': {part['file']} isn't there")
        for slot in ORDER:
            if slot != "weapon" and self.part_for(slot) is None:
                found.append(f"nothing to draw on '{slot}' - add a part called '{slot}' or '{slot[2:]}'")
        for slot, part in self.impact.items():
            if part not in self.parts:
                found.append(f"impact for '{slot}': there's no part called '{part}'")
        sprites = set(sprites)
        for sprite, swap in self.swaps.items():
            if sprites and sprite not in sprites:
                found.append(f"swap for '{sprite}', but the fighter has no sprite with that name")
            for slot, part in swap.items():
                if slot not in ORDER:
                    found.append(f"swap for '{sprite}': '{slot}' isn't a slot ({', '.join(ORDER)})")
                elif part and part not in self.parts:
                    found.append(f"swap for '{sprite}': there's no part called '{part}'")
        return found

    def part_for(self, slot, sprite=None, hitting=None):
        """The part name drawn on a slot in this sprite ("" = nothing), or None if the rig has nothing for it.
        hitting = the slot that's landing an attack on this frame, if any."""
        swap = self.swaps.get(sprite, {}) if sprite else {}
        if slot in swap:
            return swap[slot] or ""
        if slot == hitting:
            for key in (slot, slot[2:]):
                if key in self.impact:
                    return self.impact[key]
        if slot in self.parts:
            return slot
        if slot[:2] in ("f_", "b_") and slot[2:] in self.parts:
            return slot[2:]
        return None

    # ---- drawing ----

    def image(self, name):
        if name not in self._images:
            self._images[name] = Image.open(os.path.join(self.folder, self.parts[name]["file"])).convert("RGBA")
        return self._images[name]

    def drawn_frame(self, sprite):
        """A whole hand-drawn frame for this sprite, if there is one."""
        path = os.path.join(self.folder, "frames", sprite + ".png")
        if not os.path.exists(path):
            return None
        frame = Image.open(path).convert("RGBA")
        if frame.size != (SIZE, SIZE):
            raise ValueError(f"{path} is {frame.size[0]}x{frame.size[1]} - drawn frames are {SIZE}x{SIZE}, feet at {AXIS}")
        return frame

    def render(self, p, body, sprite=None, active=None, impact=False):
        """One frame: every part placed on the skeleton for pose p. Returns (image, skeleton).
        active = the limb attacking (f_fist, b_foot...); impact = this frame actually hits."""
        s = skeleton(p, body)
        drawn = self.drawn_frame(sprite) if sprite else None
        if drawn is not None:
            return drawn, s

        canvas = Image.new("RGBA", (SIZE * SUPER, SIZE * SUPER), (0, 0, 0, 0))
        placed = bones(s)
        hitting = IMPACT_SLOTS.get(active) if impact else None
        for slot in ORDER:
            if slot not in placed:
                continue
            name = self.part_for(slot, sprite, hitting)
            if name is None:
                if slot == "weapon":
                    raise ValueError(f"{os.path.basename(self.folder)} holds a weapon, but the rig has no 'weapon' part")
                raise ValueError(f"{os.path.basename(self.folder)}'s rig has nothing for '{slot}'")
            if name == "":
                continue
            part = self.parts[name]
            image = self.image(name)
            if slot.startswith("b_") and part.get("shade", True):
                image = darken(image, self.back_shade)
            self.place(canvas, image, part, placed[slot])

        return canvas.resize((SIZE, SIZE), Image.LANCZOS), s

    def placement(self, part, bone):
        """Where a part goes: (its pivot's spot on the 2x canvas, angle in radians, scale). The game does the
        same sums (CherryForge.Core.Rigs.RigLayout) at 1x, so the numbers here are what its tests check against."""
        start, direction, end = bone
        pivot = part["pivot"]
        a = to_image(start)
        # the bone in canvas pixels (y down there)
        dx, dy = direction[0], -direction[1]

        if "tip" in part and end is not None:
            b = to_image(end)
            tip = part["tip"]
            vp = (tip[0] - pivot[0], tip[1] - pivot[1])
            vo = (b[0] - a[0], b[1] - a[1])
            angle = math.atan2(vo[1], vo[0]) - math.atan2(vp[1], vp[0])
            scale = math.hypot(*vo) / (math.hypot(*vp) or 1)
        else:
            # straight down in the picture follows the bone
            angle = math.atan2(-dx, dy)
            scale = SUPER / self.ppu
        return a, angle, scale

    def layout(self, p, body, sprite=None, active=None, impact=False):
        """Every part this frame draws, back to front, at 1x: [{slot, part, x, y, angle, scale, back}]."""
        placed = bones(skeleton(p, body))
        hitting = IMPACT_SLOTS.get(active) if impact else None
        out = []
        for slot in ORDER:
            if slot not in placed:
                continue
            name = self.part_for(slot, sprite, hitting)
            if not name:
                continue
            part = self.parts[name]
            a, angle, scale = self.placement(part, placed[slot])
            out.append({"slot": slot, "part": name, "x": a[0] / SUPER, "y": a[1] / SUPER, "angle": angle,
                        "scale": scale / SUPER, "back": slot.startswith("b_") and part.get("shade", True)})
        return out

    def place(self, canvas, image, part, bone):
        pivot = part["pivot"]
        a, angle, scale = self.placement(part, bone)

        cos, sin = math.cos(angle), math.sin(angle)

        def forward(x, y):
            x, y = x - pivot[0], y - pivot[1]
            return (a[0] + scale * (cos * x - sin * y), a[1] + scale * (sin * x + cos * y))

        w, h = image.size
        corners = [forward(x, y) for x, y in ((0, 0), (w, 0), (0, h), (w, h))]
        left = math.floor(min(c[0] for c in corners))
        top = math.floor(min(c[1] for c in corners))
        right = math.ceil(max(c[0] for c in corners))
        bottom = math.ceil(max(c[1] for c in corners))
        if right <= left or bottom <= top:
            return

        # PIL wants the other way round: for each pixel of the patch, where it comes from in the part
        k = 1 / scale
        data = (k * cos, k * sin, pivot[0] + k * (cos * (left - a[0]) + sin * (top - a[1])),
                -k * sin, k * cos, pivot[1] + k * (-sin * (left - a[0]) + cos * (top - a[1])))
        patch = image.transform((right - left, bottom - top), Image.AFFINE, data, resample=Image.BICUBIC)

        # paste onto the canvas, cropping whatever hangs off the edge
        x0, y0 = max(0, left), max(0, top)
        x1, y1 = min(canvas.width, right), min(canvas.height, bottom)
        if x1 <= x0 or y1 <= y0:
            return
        patch = patch.crop((x0 - left, y0 - top, x1 - left, y1 - top))
        canvas.alpha_composite(patch, (x0, y0))


def darken(image, amount):
    r, g, b, a = image.split()
    r, g, b = (channel.point(lambda v: int(v * amount)) for channel in (r, g, b))
    return Image.merge("RGBA", (r, g, b, a))


# ---- poses.json ---------------------------------------------------------------------------------

def poses_path(fighter):
    return os.path.join(ART, fighter, "poses.json")


def save_poses(fighter, body, frames, replace=False):
    """Records the pose behind every sprite, so the fighter can be repainted later without its script.
    frames = {sprite: (pose, active)}. Adds to what's there unless replace is True."""
    path = poses_path(fighter)
    sprites = {}
    if not replace and os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            sprites = json.load(f).get("sprites", {})
    for sprite, (p, active) in frames.items():
        sprites[sprite] = {"pose": {k: round(v, 4) for k, v in p.items() if isinstance(v, (int, float))},
                           "active": active}

    os.makedirs(os.path.dirname(path), exist_ok=True)
    body_data = {k: list(v) if isinstance(v, tuple) else v for k, v in asdict(body).items()}
    with open(path, "w", encoding="utf-8") as f:
        # one sprite per line, so a diff shows which poses changed
        f.write('{\n  "note": "Written by the greybox scripts - the pose behind every sprite. Don\'t edit by hand.",\n')
        f.write('  "body": ' + json.dumps(body_data) + ',\n  "sprites": {\n')
        f.write(",\n".join(f"    {json.dumps(name)}: {json.dumps(sprites[name])}" for name in sorted(sprites)))
        f.write("\n  }\n}\n")


def load_poses(fighter):
    """(body, {sprite: (pose, active)}) from poses.json."""
    with open(poses_path(fighter), encoding="utf-8") as f:
        data = json.load(f)
    body_data = {k: tuple(v) if isinstance(v, list) else v for k, v in data["body"].items()}
    body = Body(**body_data)
    return body, {name: (entry["pose"], entry.get("active")) for name, entry in data["sprites"].items()}
