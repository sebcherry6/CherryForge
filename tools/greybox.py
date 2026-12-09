"""
Shared code for greybox fighters: posed mannequins drawn at the 1280x960 drawing size, with their
hurt and hit boxes worked out from the body. make_temper_greybox.py and make_enforcer_greybox.py
describe a fighter (body, animations, moves) and this does the drawing and writes fighter.json.

A fighter with a painted rig (art/fighters/<id>/rig.json, see rig.py) is drawn from its body parts
instead of the mannequin - same poses, same boxes. Every pose is also saved to art/fighters/<id>/poses.json
so tools/bake_fighter.py can repaint the sprites later without rewriting fighter.json.
"""
import json
import math
import os
import shutil
from dataclasses import dataclass, field
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

SIZE = 600            # every frame is 600x600...
AXIS = (300, 560)     # ...with the feet here
SUPER = 2             # drawn at 2x and shrunk, for smooth edges

MOLTEN = (240, 91, 53, 255)
HEAT = (255, 224, 168, 255)
LABEL = (213, 208, 201, 150)

FONT = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf", 15 * SUPER)


# What a fighter's mannequin looks like. The defaults are Temper.
@dataclass
class Body:
    thigh: float = 86
    shin: float = 86
    torso: float = 110
    neck: float = 12
    head: float = 25
    upper_arm: float = 66
    forearm: float = 64
    width: dict = field(default_factory=lambda: {"torso": 46, "thigh": 30, "shin": 24, "upper": 24, "fore": 20, "fist": 15, "foot": 14})
    back: tuple = (42, 42, 48, 255)      # limbs on the far side
    main: tuple = (70, 70, 80, 255)      # torso
    front: tuple = (96, 96, 108, 255)    # limbs on the near side, head
    visor: tuple = MOLTEN
    weapon: float = 0                    # length of something held in the front hand (a baton), 0 = nothing
    weapon_colour: tuple = (30, 30, 34, 255)
    fists: tuple = None                  # hand wraps or gloves in their own colour, None = same as the arm

# ---- poses ------------------------------------------------------------------------------
# angles in degrees. Limbs: 0 = straight down, positive swings forward (towards the opponent).
# Torso: 0 = upright, positive leans forward. Elbows and knees are added to their upper limb.

BASE = dict(t=0, h=0, fs=0, fe=0, bs=0, be=0, fh=0, fk=0, bh=0, bk=0, dx=0)

def pose(**values):
    p = dict(BASE)
    p.update(values)
    return p

STAND_A = pose(t=6, h=4, fs=40, fe=100, bs=25, be=110, fh=14, fk=-12, bh=-16, bk=-8)
STAND_B = pose(t=9, h=7, fs=44, fe=94, bs=29, be=104, fh=16, fk=-20, bh=-14, bk=-14)
CROUCH = pose(t=30, h=-12, fs=58, fe=88, bs=42, be=100, fh=100, fk=-128, bh=38, bk=-132)
GUARD = pose(t=-2, h=-4, fs=64, fe=124, bs=56, be=128, fh=14, fk=-14, bh=-18, bk=-10)
GUARD_CROUCH = dict(CROUCH, fs=70, fe=124, bs=62, be=128)

def walk(phase):
    # phase 0..1 round the cycle: legs swing opposite, arms swing a little against them
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return pose(t=8, h=4, fs=40 - 8 * s, fe=100, bs=25 + 8 * s, be=110,
                fh=26 * s, fk=-10 - 30 * max(0, -c), bh=-26 * s, bk=-10 - 30 * max(0, c))

def run(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return pose(t=26, h=-6, fs=30 - 40 * s, fe=100, bs=30 + 40 * s, be=100,
                fh=48 * s, fk=-20 - 70 * max(0, -c), bh=-48 * s, bk=-20 - 70 * max(0, c))

JUMP_START = pose(t=16, h=-4, fs=30, fe=90, bs=20, be=100, fh=52, fk=-84, bh=22, bk=-86)
JUMP_UP = pose(t=4, h=4, fs=28, fe=92, bs=22, be=104, fh=64, fk=-112, bh=14, bk=-100)
JUMP_TUCK = pose(t=32, h=-10, fs=60, fe=110, bs=40, be=120, fh=104, fk=-140, bh=74, bk=-140)
JUMP_BACK = pose(t=-14, h=-6, fs=20, fe=80, bs=10, be=90, fh=60, fk=-100, bh=30, bk=-110)

HIT_LIGHT = pose(t=-12, h=-16, fs=14, fe=40, bs=-8, be=36, fh=10, fk=-14, bh=-20, bk=-8)
HIT_MEDIUM = pose(t=-20, h=-22, fs=0, fe=30, bs=-18, be=24, fh=6, fk=-24, bh=-22, bk=-14)
HIT_HARD = pose(t=-30, h=-28, fs=-16, fe=20, bs=-30, be=20, fh=2, fk=-36, bh=-26, bk=-24)
HIT_LOW = pose(t=26, h=14, fs=34, fe=124, bs=24, be=130, fh=22, fk=-30, bh=-10, bk=-22)
HIT_CROUCH = dict(CROUCH, t=12, h=-20, fs=20, fe=60, bs=0, be=50)

FALL = pose(t=-64, h=-10, fs=-60, fe=20, bs=-90, be=12, fh=64, fk=-24, bh=40, bk=-30)
LIE = pose(t=-90, h=4, fs=-100, fe=10, bs=-150, be=10, fh=92, fk=-4, bh=86, bk=-6)
SIT_UP = pose(t=-30, h=10, fs=-20, fe=20, bs=-40, be=10, fh=92, fk=-40, bh=80, bk=-90)

WIN = pose(t=2, h=8, fs=168, fe=6, bs=20, be=110, fh=20, fk=-6, bh=-20, bk=-6)
TAUNT = pose(t=4, h=10, fs=86, fe=70, bs=18, be=104, fh=16, fk=-10, bh=-18, bk=-8)
LOSE = pose(t=26, h=32, fs=6, fe=6, bs=-2, be=8, fh=10, fk=-26, bh=-14, bk=-20)

# attacks: wind up, hit, recover
JAB_OUT = pose(t=12, h=4, fs=90, fe=0, bs=30, be=110, fh=20, fk=-14, bh=-22, bk=-6)
STRAIGHT_WIND = pose(t=0, h=2, fs=30, fe=110, bs=10, be=120, fh=14, fk=-12, bh=-20, bk=-8)
STRAIGHT_OUT = pose(t=22, h=6, fs=48, fe=100, bs=92, be=-4, fh=26, fk=-10, bh=-30, bk=-4)
KICK_LIFT = pose(t=-4, h=4, fs=50, fe=100, bs=30, be=110, fh=70, fk=-100, bh=-10, bk=-4)
KICK_OUT = pose(t=-12, h=6, fs=40, fe=100, bs=20, be=110, fh=92, fk=-2, bh=-8, bk=-2)
HIGH_LIFT = pose(t=-14, h=6, fs=40, fe=100, bs=60, be=80, fh=-4, fk=-6, bh=70, bk=-110)
HIGH_OUT = pose(t=-30, h=10, fs=30, fe=100, bs=-20, be=60, fh=-8, fk=-4, bh=128, bk=-6)
CROUCH_JAB = dict(CROUCH, fs=92, fe=0, t=34)
SWEEP_WIND = dict(CROUCH, t=40, fh=70, fk=-140)
SWEEP_OUT = dict(CROUCH, t=44, h=-6, fh=96, fk=0, bh=40, bk=-140, fs=40, fe=60)
AIR_PUNCH = dict(JUMP_TUCK, fs=128, fe=0, t=36)
AIR_KICK = pose(t=-6, h=6, fs=40, fe=100, bs=30, be=100, fh=84, fk=0, bh=14, bk=-110)
PALM_WIND = pose(t=4, h=0, fs=20, fe=120, bs=10, be=120, fh=30, fk=-30, bh=-30, bk=-10)
PALM_OUT = pose(t=30, h=8, fs=90, fe=-2, bs=84, be=6, fh=44, fk=-10, bh=-38, bk=-4)
UPPER_WIND = dict(CROUCH, fs=10, fe=130, t=20)
POWER_UP = pose(t=-6, h=-14, fs=20, fe=140, bs=14, be=146, fh=30, fk=-26, bh=-30, bk=-20)
DAZED_A = pose(t=14, h=24, fs=10, fe=20, bs=2, be=14, fh=16, fk=-22, bh=-14, bk=-18)
DAZED_B = pose(t=4, h=-10, fs=18, fe=30, bs=-6, be=20, fh=10, fk=-16, bh=-20, bk=-12, dx=-4)
THRUST = pose(t=34, h=10, fs=96, fe=-4, bs=20, be=110, fh=50, fk=-12, bh=-40, bk=-4)
REDLINE = pose(t=10, h=0, fs=74, fe=64, bs=40, be=120, fh=34, fk=-30, bh=-34, bk=-14)
UPPER_OUT = pose(t=-8, h=14, fs=162, fe=26, bs=30, be=110, fh=16, fk=-6, bh=-24, bk=-4)

# throws: reach out with both hands, pull them in, then heave forward or over the shoulder
THROW_REACH = pose(t=22, h=2, fs=86, fe=8, bs=78, be=14, fh=26, fk=-16, bh=-28, bk=-6)
THROW_HOLD = pose(t=8, h=-4, fs=66, fe=70, bs=60, be=76, fh=18, fk=-14, bh=-22, bk=-10)
THROW_HEAVE = pose(t=34, h=8, fs=112, fe=8, bs=104, be=12, fh=40, fk=-12, bh=-40, bk=-4)
THROW_LIFT = pose(t=-18, h=-10, fs=150, fe=30, bs=140, be=34, fh=10, fk=-12, bh=-20, bk=-14)
THROW_OVER = pose(t=-36, h=-16, fs=196, fe=10, bs=188, be=14, fh=-6, fk=-8, bh=-30, bk=-16)
THROWN_A = pose(t=24, h=-18, fs=10, fe=50, bs=-4, be=40, fh=8, fk=-30, bh=-20, bk=-24)
THROWN_B = dict(THROWN_A, t=28, h=-24, fk=-36)

def mix(a, b, t):
    return {k: a[k] + (b[k] - a[k]) * t for k in BASE}


# ---- the skeleton -------------------------------------------------------------------------

def direction(angle_down):
    # an angle from straight down, positive forward -> a unit vector with y up
    r = math.radians(angle_down)
    return (math.sin(r), -math.cos(r))


# ---- lying on the floor ------------------------------------------------------------------------------

FLAT = 85   # a torso leaning this far (degrees, either way) is lying on the floor, not falling


def settle(p, body):
    """Lets the limbs drop onto the floor when the body is lying flat, so nothing sticks up stiffly.
    Each arm and leg keeps the side it was flung to (over the head, along the body) but swings down until
    its joints rest on the floor - the elbow or knee at its own thickness, the hand or foot at its size.
    Poses that aren't flat come back as they were."""
    if abs(p.get("t", 0)) < FLAT:
        return p

    raw = skeleton(p, body, on_floor=False)
    w = body.width
    # the floor is wherever the torso and head touch it
    floor = min(raw["hip"][1] - w["torso"] / 2, raw["shoulder"][1] - w["torso"] / 2, raw["head"][1] - body.head)

    def drop(root, first, second, angle, bend, near, far, fallback, side=None):
        # which side the limb was thrown to; straight up or down picks the fallback side
        if side is None:
            side_x = math.sin(math.radians(angle))
            side = (1 if side_x > 0 else -1) if abs(side_x) > 0.05 else fallback
        # first bone: down from the root until the middle joint rests on the floor
        dy = (floor + near) - root[1]
        a = side * math.degrees(math.acos(max(-1.0, min(1.0, -dy / first))))
        joint_y = root[1] + first * -math.cos(math.radians(a))
        # second bone: the same, carrying on the same way
        dy2 = (floor + far) - joint_y
        b = side * math.degrees(math.acos(max(-1.0, min(1.0, -dy2 / second))))
        return a, b - a

    settled = dict(p)
    shoulder, hip = raw["shoulder"], raw["hip"]
    # the near arm flops down along the body, so the two arms don't lie on top of each other
    settled["fs"], settled["fe"] = drop(shoulder, body.upper_arm, body.forearm, p["fs"], p["fe"],
                                        w["upper"] / 2, w["fist"], 1, side=1 if p["t"] < 0 else -1)
    settled["bs"], settled["be"] = drop(shoulder, body.upper_arm, body.forearm, p["bs"], p["be"],
                                        w["upper"] / 2, w["fist"], -1)
    settled["fh"], settled["fk"] = drop(hip, body.thigh, body.shin, p["fh"], p["fk"], w["thigh"] / 2, w["foot"], 1)
    settled["bh"], settled["bk"] = drop(hip, body.thigh, body.shin, p["bh"], p["bk"], w["thigh"] / 2, w["foot"], 1)
    return settled


def skeleton(p, body, on_floor=True):
    hip = (p["dx"], 0.0)
    tr = math.radians(p["t"])
    shoulder = (hip[0] + body.torso * math.sin(tr), hip[1] + body.torso * math.cos(tr))
    hr = math.radians(p["t"] + p["h"])
    head = (shoulder[0] + (body.neck + body.head) * math.sin(hr), shoulder[1] + (body.neck + body.head) * math.cos(hr))

    def limb(start, a, bend, first, second):
        d1 = direction(a)
        joint = (start[0] + d1[0] * first, start[1] + d1[1] * first)
        d2 = direction(a + bend)
        end = (joint[0] + d2[0] * second, joint[1] + d2[1] * second)
        return joint, end

    s = {"hip": hip, "shoulder": shoulder, "head": head}
    s["f_elbow"], s["f_fist"] = limb(shoulder, p["fs"], p["fe"], body.upper_arm, body.forearm)
    s["b_elbow"], s["b_fist"] = limb(shoulder, p["bs"], p["be"], body.upper_arm, body.forearm)
    s["f_knee"], s["f_foot"] = limb(hip, p["fh"], p["fk"], body.thigh, body.shin)
    s["b_knee"], s["b_foot"] = limb(hip, p["bh"], p["bk"], body.thigh, body.shin)

    # whatever's in the front hand carries on along the forearm
    if body.weapon:
        d = direction(p["fs"] + p["fe"])
        s["weapon"] = (s["f_fist"][0] + d[0] * body.weapon, s["f_fist"][1] + d[1] * body.weapon)

    if not on_floor:
        return s

    # put the lowest point of the body on the floor, so everything stands (or lies) on the axis
    w = body.width
    lowest = min(
        s["f_foot"][1] - w["foot"], s["b_foot"][1] - w["foot"],
        s["f_knee"][1] - w["thigh"] / 2, s["b_knee"][1] - w["thigh"] / 2,
        s["hip"][1] - w["torso"] / 2, s["shoulder"][1] - w["torso"] / 2,
        s["head"][1] - body.head, s["f_fist"][1] - w["fist"], s["b_fist"][1] - w["fist"])
    return {k: (v[0], v[1] - lowest) for k, v in s.items()}


def to_image(point):
    return ((AXIS[0] + point[0]) * SUPER, (AXIS[1] - point[1]) * SUPER)


def shade(colour, amount):
    return tuple(round(c * amount) for c in colour[:3]) + (colour[3],)


def capsule(draw, a, b, width, colour):
    a, b = to_image(a), to_image(b)
    w = width * SUPER
    draw.line([a, b], fill=colour, width=int(w))
    for c in (a, b):
        draw.ellipse([c[0] - w / 2, c[1] - w / 2, c[0] + w / 2, c[1] + w / 2], fill=colour)


def dot(draw, centre, radius, colour):
    c = to_image(centre)
    r = radius * SUPER
    draw.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r], fill=colour)


def render(p, active, label, body):
    s = skeleton(p, body)
    w = body.width
    image = Image.new("RGBA", (SIZE * SUPER, SIZE * SUPER), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)

    def fist(name, colour):
        hot = active == name
        if hot:
            dot(draw, s[name], w["fist"] + 9, (240, 91, 53, 90))
        dot(draw, s[name], w["fist"], HEAT if hot else colour)

    # back limbs first and darker, front limbs last and lighter
    capsule(draw, s["shoulder"], s["b_elbow"], w["upper"], body.back)
    capsule(draw, s["b_elbow"], s["b_fist"], w["fore"], body.back)
    fist("b_fist", MOLTEN if active else shade(body.fists, 0.6) if body.fists else body.back)
    capsule(draw, s["hip"], s["b_knee"], w["thigh"], body.back)
    capsule(draw, s["b_knee"], s["b_foot"], w["shin"], body.back)
    dot(draw, s["b_foot"], w["foot"], HEAT if active == "b_foot" else body.back)

    capsule(draw, s["hip"], s["shoulder"], w["torso"], body.main)
    dot(draw, s["head"], body.head, body.front)
    # a visor slit so you can tell which way they're facing
    hr = math.radians(p["t"] + p["h"])
    visor = (s["head"][0] + 12 * math.cos(hr), s["head"][1] - 12 * math.sin(hr) + 4)
    capsule(draw, (visor[0] - 6, visor[1]), (visor[0] + 8, visor[1]), 6, body.visor)

    capsule(draw, s["hip"], s["f_knee"], w["thigh"], body.front)
    capsule(draw, s["f_knee"], s["f_foot"], w["shin"], body.front)
    dot(draw, s["f_foot"], w["foot"], HEAT if active == "f_foot" else body.front)
    capsule(draw, s["shoulder"], s["f_elbow"], w["upper"], body.front)
    capsule(draw, s["f_elbow"], s["f_fist"], w["fore"], body.front)
    if body.weapon:
        capsule(draw, s["f_fist"], s["weapon"], 9, HEAT if active == "f_fist" else body.weapon_colour)
    fist("f_fist", MOLTEN if active else body.fists or body.front)

    draw.text((14 * SUPER, 12 * SUPER), label, font=FONT, fill=LABEL)
    return image.resize((SIZE, SIZE), Image.LANCZOS), s


# ---- boxes --------------------------------------------------------------------------------

def box_around(points, pad):
    xs = [p[0] for p in points]
    ys = [p[1] for p in points]
    # fighter coordinates: x forward, y down from the feet
    return [round(min(xs) - pad), round(-max(ys) - pad), round(max(xs) + pad), round(-min(ys) + pad)]


def boxes_for(s, active, body):
    hurt = [box_around([s["hip"], s["shoulder"]] + [(s["head"][0], s["head"][1] + body.head)], 24),
            box_around([s["f_knee"], s["b_knee"], s["f_foot"], s["b_foot"], s["hip"]], 14)]
    hit = []
    if active:
        tip = s[active]
        joint = s["f_elbow" if active == "f_fist" else "b_elbow" if active == "b_fist" else
                  "f_knee" if active == "f_foot" else "b_knee"]
        hurt.append(box_around([joint, tip], 10))
        # a held weapon hits along its whole length, hand to tip - so it still connects up close
        if active == "f_fist" and body.weapon:
            hit.append(box_around([tip, s["weapon"]], 18))
        else:
            hit.append(box_around([tip, ((tip[0] * 2 + joint[0]) / 3, (tip[1] * 2 + joint[1]) / 3)], 18))
    return hurt, hit


# ---- animations ---------------------------------------------------------------------------
# each animation: list of (pose, ticks, active limb or None), plus where it loops

def cycle(fn, count, ticks):
    return [(fn(i / count), ticks, None) for i in range(count)]


def through(a, b, steps, ticks, active=None):
    return [(mix(a, b, (i + 1) / steps), ticks, active) for i in range(steps)]


# every animation the engine looks for, the same for any humanoid greybox
def standard_animations():
    return {
    "stand": ([(STAND_A, 10, None), (mix(STAND_A, STAND_B, 0.5), 8, None), (STAND_B, 12, None), (mix(STAND_A, STAND_B, 0.5), 8, None)], 0),
    "turn": ([(dict(STAND_A, t=0, fs=20, bs=20), 3, None), (STAND_A, 3, None)], 0),
    "stand-to-crouch": (through(STAND_A, CROUCH, 2, 2), 0),
    "crouch": ([(CROUCH, 14, None), (dict(CROUCH, t=33, h=-10), 14, None)], 0),
    "crouch-to-stand": (through(CROUCH, STAND_A, 2, 2), 0),
    "crouch-turn": ([(dict(CROUCH, t=20), 3, None), (CROUCH, 3, None)], 0),
    "walk-forward": (cycle(walk, 8, 5), 0),
    "walk-back": (cycle(lambda t: walk(1 - t), 8, 5), 0),
    "run": (cycle(run, 6, 4), 0),
    "hop-back": ([(JUMP_BACK, 6, None), (dict(JUMP_BACK, fh=40, bh=20), -1, None)], 0),
    "jump-start": ([(JUMP_START, 2, None), (dict(JUMP_START, fk=-70, bk=-70), 2, None)], 0),
    "jump-up": ([(JUMP_UP, 6, None), (mix(JUMP_UP, JUMP_TUCK, 0.4), 6, None), (dict(JUMP_UP, fk=-80, bk=-70), -1, None)], 0),
    "jump-forward": ([(JUMP_UP, 4, None), (JUMP_TUCK, 6, None), (dict(JUMP_TUCK, t=40), 6, None), (JUMP_UP, -1, None)], 0),
    "jump-back": ([(JUMP_BACK, 6, None), (dict(JUMP_BACK, t=-24), 6, None), (JUMP_UP, -1, None)], 0),
    "land": (through(JUMP_START, STAND_A, 2, 2), 0),
    "guard-stand": ([(GUARD, -1, None)], 0),
    "guard-crouch": ([(GUARD_CROUCH, -1, None)], 0),
    "guard-air": ([(dict(JUMP_UP, fs=64, fe=124, bs=56, be=128), -1, None)], 0),
    "guard-hit-stand": ([(dict(GUARD, t=-8, h=-8), 3, None), (GUARD, -1, None)], 0),
    "guard-hit-crouch": ([(dict(GUARD_CROUCH, t=20), 3, None), (GUARD_CROUCH, -1, None)], 0),
    "guard-hit-air": ([(dict(JUMP_UP, fs=64, fe=124, bs=56, be=128, t=-10), -1, None)], 0),
    "hit-high-light": ([(HIT_LIGHT, 3, None), (mix(HIT_LIGHT, STAND_A, 0.5), -1, None)], 0),
    "hit-high-medium": ([(HIT_MEDIUM, 4, None), (HIT_LIGHT, 4, None), (mix(HIT_LIGHT, STAND_A, 0.5), -1, None)], 0),
    "hit-high-hard": ([(HIT_HARD, 5, None), (HIT_MEDIUM, 5, None), (mix(HIT_LIGHT, STAND_A, 0.5), -1, None)], 0),
    "hit-low-light": ([(HIT_LOW, 3, None), (mix(HIT_LOW, STAND_A, 0.5), -1, None)], 0),
    "hit-low-medium": ([(dict(HIT_LOW, t=34), 4, None), (HIT_LOW, 4, None), (mix(HIT_LOW, STAND_A, 0.5), -1, None)], 0),
    "hit-low-hard": ([(dict(HIT_LOW, t=42, h=20), 5, None), (HIT_LOW, 5, None), (mix(HIT_LOW, STAND_A, 0.5), -1, None)], 0),
    "hit-crouch-light": ([(HIT_CROUCH, 3, None), (CROUCH, -1, None)], 0),
    "hit-crouch-medium": ([(dict(HIT_CROUCH, t=4), 4, None), (HIT_CROUCH, 4, None), (CROUCH, -1, None)], 0),
    "hit-crouch-hard": ([(dict(HIT_CROUCH, t=-4, h=-28), 5, None), (HIT_CROUCH, 5, None), (CROUCH, -1, None)], 0),
    "fall": ([(HIT_HARD, 4, None), (mix(HIT_HARD, FALL, 0.5), 4, None), (FALL, 6, None), (dict(FALL, t=-80), -1, None)], 0),
    "bounce": ([(dict(LIE, t=-80, fh=70, bh=60), 3, None), (LIE, -1, None)], 0),
    "lie-down": ([(LIE, -1, None)], 0),
    "get-up": ([(LIE, 4, None), (mix(LIE, SIT_UP, 0.5), 5, None), (SIT_UP, 6, None), (CROUCH, 6, None), (mix(CROUCH, STAND_A, 0.5), 5, None), (STAND_A, 4, None)], 0),
    "intro": ([(GUARD, 20, None), (mix(GUARD, TAUNT, 0.5), 5, None), (dict(TAUNT, fs=100, fe=90), 10, "f_fist"), (dict(TAUNT, fs=110, fe=80), 20, "f_fist"), (mix(TAUNT, STAND_A, 0.5), 6, None), (STAND_A, 20, None)], 0),
    "win": ([(STAND_A, 8, None), (mix(STAND_A, WIN, 0.5), 6, None), (WIN, 30, "f_fist"), (dict(WIN, h=14), -1, "f_fist")], 0),
    "lose-time-over": ([(mix(STAND_A, LOSE, 0.5), 10, None), (LOSE, -1, None)], 0),
    "dazed": ([(DAZED_A, 14, None), (mix(DAZED_A, DAZED_B, 0.5), 10, None), (DAZED_B, 14, None), (mix(DAZED_A, DAZED_B, 0.5), 10, None)], 0),
    "thrown": ([(THROWN_A, 6, None), (THROWN_B, 6, None)], 0),
    "taunt": ([(mix(STAND_A, TAUNT, 0.5), 5, None), (TAUNT, 8, "f_fist"), (dict(TAUNT, fe=40), 8, "f_fist"), (TAUNT, 8, "f_fist"), (dict(TAUNT, fe=40), 8, "f_fist"), (mix(STAND_A, TAUNT, 0.5), 6, None)], 0),
    }


# ---- throws -------------------------------------------------------------------------------
# Every fighter gets the same two throws: light punch + light kick close up, and the same with back
# held to throw them the other way. The grab happens on frame 2; they're held while they get a chance
# to escape, then thrown.

def throw_animations():
    return {
        "throw": ([(mix(STAND_A, THROW_REACH, 0.5), 2, None), (THROW_REACH, 3, None), (THROW_HOLD, 12, None),
                   (mix(THROW_HOLD, THROW_HEAVE, 0.5), 3, None), (THROW_HEAVE, 10, None),
                   (mix(THROW_HEAVE, STAND_A, 0.5), 8, None), (STAND_A, 6, None)], 0),
        "throw-back": ([(mix(STAND_A, THROW_REACH, 0.5), 2, None), (THROW_REACH, 3, None), (THROW_HOLD, 10, None),
                        (THROW_LIFT, 4, None), (THROW_OVER, 10, None),
                        (mix(THROW_OVER, STAND_A, 0.5), 8, None), (STAND_A, 6, None)], 0),
    }


def throw_moves(damage=110):
    def grab(behind):
        return {"frame": 2, "range": 260, "damage": damage,
                "velocity": [-18, -30] if behind else [-22, -26], "behind": behind}
    return {
        "throw": {"animation": "throw", "stance": "stand", "physics": "stand", "velocity": [0, 0], "grab": grab(False)},
        "throw-back": {"animation": "throw-back", "stance": "stand", "physics": "stand", "velocity": [0, 0], "grab": grab(True)},
    }


# ---- enhanced specials ----------------------------------------------------------------------
# The EX version of a special: same animation and motion, two punches instead of one, a bar of meter,
# a short flash, and more of everything.

def enhanced_move(move, damage=(), changes=None, last_hit=None):
    """A copy of a move for its enhanced version. damage = new damage for each hit in order;
    last_hit = extra fields for the final hit (knockdown, wall bounce...)."""
    import copy
    ex = copy.deepcopy(move)
    ex["power"] = 0
    ex["superPause"] = 8
    for hit, amount in zip(ex.get("hits", []), damage):
        hit["damage"] = amount
    if last_hit and ex.get("hits"):
        ex["hits"][-1].update(last_hit)
    ex.update(changes or {})
    return ex


def enhanced_special(name, move, command):
    return {"name": name, "move": move, "power": 1000, "enhanced": True,
            "inputs": [{"command": command, "time": 15}]}


def insert_before(specials, base_name, special):
    """Puts the enhanced special just before the plain one, so two buttons pick it first."""
    specials = [s for s in specials if s["name"] != special["name"]]
    index = next(i for i, s in enumerate(specials) if s["name"] == base_name)
    return specials[:index] + [special] + specials[index:]


# ---- the six buttons ------------------------------------------------------------------------
# Every fighter has all 18 normals: standing, crouching and in the air, on light / medium / heavy
# punch (x y z) and light / medium / heavy kick (a b c). full_normals() fills in whichever ones a
# fighter doesn't have its own version of, posed from their stance so they still look like them.

HP_WIND = pose(t=-6, h=0, fs=30, fe=110, bs=-14, be=124, fh=14, fk=-14, bh=-22, bk=-10)
HP_OUT = pose(t=30, h=8, fs=40, fe=100, bs=96, be=-2, fh=40, fk=-12, bh=-36, bk=-4)
RH_WIND = pose(t=-10, h=4, fs=50, fe=100, bs=40, be=100, fh=-10, fk=-10, bh=60, bk=-110)
RH_OUT = pose(t=-34, h=12, fs=40, fe=90, bs=20, be=90, fh=-4, fk=-6, bh=118, bk=-6)
C_PUNCH = dict(CROUCH, t=38, fs=70, fe=50)
C_UPPER_WIND = dict(CROUCH, t=20, fs=10, fe=130)
C_UPPER = pose(t=-8, h=14, fs=162, fe=26, bs=30, be=110, fh=16, fk=-6, bh=-24, bk=-4)
C_KICK_WIND = dict(CROUCH, fh=70, fk=-130)
C_KICK = dict(CROUCH, t=36, fh=84, fk=-6, bh=40, bk=-140)
C_LIGHT_KICK = dict(CROUCH, t=32, fh=78, fk=-30, bh=40, bk=-140)
C_SWEEP_WIND = dict(CROUCH, t=40, fh=70, fk=-140)
C_SWEEP = dict(CROUCH, t=44, h=-6, fh=96, fk=0, bh=40, bk=-140, fs=40, fe=60)
A_LIGHT_PUNCH = dict(JUMP_TUCK, fs=120, fe=4, t=34)
A_MID_PUNCH = dict(JUMP_TUCK, fs=100, fe=30, t=30)
A_HEAVY_WIND = dict(JUMP_TUCK, bs=170, be=40, t=6)
A_HEAVY_PUNCH = dict(JUMP_TUCK, bs=104, be=10, fs=40, t=42)
A_LIGHT_KICK = pose(t=-6, h=6, fs=40, fe=100, bs=30, be=100, fh=80, fk=-10, bh=14, bk=-110)
A_MID_KICK = pose(t=-10, h=6, fs=44, fe=96, bs=30, be=100, fh=90, fk=-2, bh=20, bk=-120)
A_HEAVY_KICK_WIND = pose(t=10, h=0, fs=50, fe=100, bs=30, be=100, fh=60, fk=-120, bh=40, bk=-130)
A_HEAVY_KICK = pose(t=-22, h=8, fs=40, fe=90, bs=30, be=90, fh=24, fk=-100, bh=100, bk=-4)

NORMAL_SLOTS = ["stand-x", "stand-y", "stand-z", "stand-a", "stand-b", "stand-c",
                "crouch-x", "crouch-y", "crouch-z", "crouch-a", "crouch-b", "crouch-c",
                "air-x", "air-y", "air-z", "air-a", "air-b", "air-c"]


def _generic_normal(slot, stand, crouch):
    """(animation name, frames, move) for one normal, posed from this fighter's stance."""
    S, C, J = stand, crouch, JUMP_TUCK
    stand_move = {"stance": "stand", "physics": "stand", "velocity": [0, 0]}
    crouch_move = {"stance": "crouch", "physics": "crouch", "velocity": [0, 0]}
    air_move = {"stance": "air", "physics": "air"}
    table = {
        "stand-x": ("light-punch", [(mix(S, JAB_OUT, 0.4), 2, None), (JAB_OUT, 4, "f_fist"), (mix(S, JAB_OUT, 0.5), 4, None), (S, 3, None)],
                    dict(stand_move, hits=[hit(2, 24, "light", -16)])),
        "stand-y": ("medium-punch", [(STRAIGHT_WIND, 4, None), (STRAIGHT_OUT, 5, "b_fist"), (mix(STRAIGHT_OUT, S, 0.4), 6, None), (S, 5, None)],
                    dict(stand_move, hits=[hit(2, 44, "medium", -22, pause=(10, 10), hit_time=15, slide=10)])),
        "stand-z": ("heavy-punch", [(mix(S, HP_WIND, 0.5), 3, None), (HP_WIND, 5, None), (HP_OUT, 5, "b_fist"),
                                    (mix(HP_OUT, S, 0.4), 10, None), (S, 6, None)],
                    dict(stand_move, steps=[{"frame": 3, "velocity": [8, None]}, {"frame": 4, "velocity": [0, None]}],
                         hits=[hit(3, 70, "hard", -30, pause=(13, 13), hit_time=18, slide=12)])),
        "stand-a": ("light-kick", [(KICK_LIFT, 3, None), (KICK_OUT, 4, "f_foot"), (KICK_LIFT, 5, None), (S, 3, None)],
                    dict(stand_move, hits=[hit(2, 30, "light", -18, hit_time=12)])),
        "stand-b": ("medium-kick", [(HIGH_LIFT, 5, None), (dict(HIGH_OUT, bh=100), 5, "b_foot"), (mix(HIGH_OUT, S, 0.4), 7, None), (S, 5, None)],
                    dict(stand_move, hits=[hit(2, 46, "medium", -24, pause=(10, 10), hit_time=15, slide=10)])),
        "stand-c": ("roundhouse", [(mix(S, RH_WIND, 0.5), 3, None), (RH_WIND, 5, None), (RH_OUT, 5, "b_foot"),
                                   (mix(RH_OUT, S, 0.4), 10, None), (S, 6, None)],
                    dict(stand_move, hits=[hit(3, 74, "hard", -32, pause=(13, 13), hit_time=18, slide=12)])),
        "crouch-x": ("crouch-light-punch", [(mix(C, CROUCH_JAB, 0.4), 2, None), (CROUCH_JAB, 4, "f_fist"), (C, 5, None)],
                     dict(crouch_move, hits=[hit(2, 20, "light", -14, guard="L", height="low")])),
        "crouch-y": ("crouch-punch", [(mix(C, C_PUNCH, 0.5), 2, None), (C_PUNCH, 4, "f_fist"), (mix(C_PUNCH, C, 0.5), 5, None), (C, 3, None)],
                     dict(crouch_move, hits=[hit(2, 38, "medium", -16, hit_time=14)])),
        "crouch-z": ("rising-punch", [(C_UPPER_WIND, 4, None), (mix(C_UPPER_WIND, C_UPPER, 0.5), 2, "f_fist"), (C_UPPER, 6, "f_fist"),
                                      (mix(C_UPPER, S, 0.5), 10, None), (S, 6, None)],
                     dict(stand_move, hits=[hit(2, 64, "up", -10, pause=(12, 12), hit_time=20, knockdown=True, lift=-34, air=(-10, -32))])),
        "crouch-a": ("crouch-light-kick", [(mix(C, C_LIGHT_KICK, 0.5), 2, None), (C_LIGHT_KICK, 4, "f_foot"), (C, 5, None)],
                     dict(crouch_move, hits=[hit(2, 22, "light", -12, guard="L", height="low", hit_time=14)])),
        "crouch-b": ("crouch-kick", [(C_KICK_WIND, 3, None), (C_KICK, 4, "f_foot"), (mix(C_KICK, C, 0.5), 6, None), (C, 4, None)],
                     dict(crouch_move, hits=[hit(2, 36, "medium", -16, guard="L", height="low", hit_time=15)])),
        "crouch-c": ("low-sweep", [(C_SWEEP_WIND, 5, None), (C_SWEEP, 6, "f_foot"), (mix(C_SWEEP, C, 0.5), 8, None), (C, 6, None)],
                     dict(crouch_move, hits=[hit(2, 52, "hard", -10, guard="L", height="trip", pause=(10, 10), hit_time=20)])),
        "air-x": ("air-light-punch", [(mix(J, A_LIGHT_PUNCH, 0.5), 2, None), (A_LIGHT_PUNCH, 7, "f_fist"), (J, -1, None)],
                  dict(air_move, hits=[hit(2, 26, "light", -12, guard="HA")])),
        "air-y": ("air-medium-punch", [(mix(J, A_MID_PUNCH, 0.5), 3, None), (A_MID_PUNCH, 8, "f_fist"), (J, -1, None)],
                  dict(air_move, hits=[hit(2, 36, "medium", -14, guard="HA")])),
        "air-z": ("air-heavy-punch", [(A_HEAVY_WIND, 4, None), (A_HEAVY_PUNCH, 9, "b_fist"), (J, -1, None)],
                  dict(air_move, hits=[hit(2, 52, "hard", -18, guard="HA", pause=(12, 12))])),
        "air-a": ("air-light-kick", [(J, 2, None), (A_LIGHT_KICK, 8, "f_foot"), (JUMP_UP, -1, None)],
                  dict(air_move, hits=[hit(2, 28, "light", -12, guard="HA")])),
        "air-b": ("air-medium-kick", [(J, 3, None), (A_MID_KICK, 9, "f_foot"), (JUMP_UP, -1, None)],
                  dict(air_move, hits=[hit(2, 40, "medium", -16, guard="HA")])),
        "air-c": ("air-heavy-kick", [(A_HEAVY_KICK_WIND, 4, None), (A_HEAVY_KICK, 9, "b_foot"), (JUMP_UP, -1, None)],
                  dict(air_move, hits=[hit(2, 56, "hard", -20, guard="HA", pause=(12, 12))])),
    }
    return table[slot]


def full_normals(have, stand, crouch=CROUCH, speed=1.0, power=1.0, own=None):
    """The animations and moves for every normal this fighter is missing.
    have  = move names they already have (left alone)
    stand = their standing pose, so the moves start and end in their own stance
    speed = multiplies every frame's ticks (1.2 = slower, 0.85 = quicker)
    power = multiplies the damage
    own   = {slot: (animation name, frames, move)} for the ones they do their own way"""
    animations, moves = {}, {}
    for slot in NORMAL_SLOTS:
        if slot in have:
            continue
        name, frames, move = (own or {}).get(slot) or _generic_normal(slot, stand, crouch)
        frames = [(p, ticks if ticks < 0 else max(1, round(ticks * speed)), active) for p, ticks, active in frames]
        move = json.loads(json.dumps(move))
        move["animation"] = name
        for h in move.get("hits", []):
            h["damage"] = round(h["damage"] * power)
        animations[name] = (frames, 0)
        moves[slot] = {"animation": name, **{k: v for k, v in move.items() if k != "animation"}}
    return animations, moves


def special_order(specials):
    """Heartfires first, then EX specials, then Forge Arts, then everything else - so an EX's two
    buttons aren't read as a Forge Art on the same motion with one of them."""
    def rank(s):
        if s.get("power", 0) >= 3000 and not s.get("enhanced"):
            return 0
        if s.get("enhanced"):
            return 1
        if s.get("power", 0) > 0:
            return 2
        return 3
    return sorted(specials, key=rank)


# ---- armour and command grabs ----------------------------------------------------------------

def armour(first, last, hits=1):
    """Soaks up `hits` hits while the move is on frames first..last (they still do damage)."""
    return {"frames": [first, last], "hits": hits}


def command_grab(frame, damage, velocity=(-24, -30), range=280, behind=False):
    """A grab on a special: like a throw, but it can't be escaped."""
    return {"frame": frame, "range": range, "damage": damage, "velocity": list(velocity), "behind": behind,
            "escape": False}


# ---- moves --------------------------------------------------------------------------------

def hit(frame, damage, strength, push, guard="MA", height="high", pause=(8, 8), hit_time=12, slide=8,
        knockdown=False, air=(-12, -16), lift=0, chip=0, wall_bounce=False):
    h = {"frame": frame, "damage": damage, "guard": guard, "pause": list(pause), "height": height,
         "strength": strength, "hitTime": hit_time, "slideTime": slide,
         "groundVelocity": [push, lift], "airVelocity": list(air)}
    if chip:
        h["chip"] = chip
    if knockdown:
        h["knockdown"] = True
    if wall_bounce:
        h["wallBounce"] = True
    return h


# ---- writing it out -----------------------------------------------------------------------

def write_fighter(folder, info, body, animations, stats, moves, specials, note, combos=None):
    """Draws every frame and writes content/fighters/<folder>. info = name, displayName, profile."""
    out = os.path.join(ROOT, "content", "fighters", folder)
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(os.path.join(out, "sprites"))

    sprites, written, sheet = draw_animations(out, body, animations, replace_poses=True, moves=moves)

    fighter = {"format": "cherryforge-fighter", "version": 1}
    fighter.update(info)
    fighter.update({"author": "WebCherry", "localSize": [1280, 960],
                    "stats": stats, "sprites": sprites, "animations": written,
                    "moves": moves, "specials": specials})
    if combos:
        fighter["combos"] = combos
    # keep the profile near the top where it's easy to find
    if "profile" in info:
        fighter = {k: fighter[k] for k in ["format", "version", "name", "displayName", "author", "localSize", "profile"]
                   + [k for k in fighter if k not in ("format", "version", "name", "displayName", "author", "localSize", "profile")]}

    with open(os.path.join(out, "fighter.json"), "w", encoding="utf-8") as f:
        f.write(compact(fighter) + "\n")
    with open(os.path.join(out, "LICENSE-NOTE.txt"), "w", encoding="utf-8") as f:
        f.write(note)

    print(f"{len(sprites)} frames, {len(written)} animations, {len(moves)} moves -> {out}")
    return sheet


def draw_animations(out, body, animations, replace_poses=False, moves=None):
    """Draws the frames of these animations into out/sprites. Returns the sprite list, the animations
    as fighter.json wants them, and the images (for contact sheets). Uses the fighter's painted rig if
    they've got one, and records every pose in their poses.json either way."""
    from rig import Rig, save_poses
    fighter = os.path.basename(out)
    rig = Rig.load(fighter)
    # animations a hitting move uses, so the rig knows which frames are impacts
    attacking = {m.get("animation") for m in (moves or {}).values() if m.get("hits")}

    sprites, written, sheet, poses = [], {}, [], {}
    for name, (frames, loop_start) in animations.items():
        out_frames = []
        for i, (p, ticks, active) in enumerate(frames):
            sprite = f"{name}-{i + 1}"
            p = settle(p, body)
            if rig:
                image, s = rig.render(p, body, sprite, active, impact=bool(active) and name in attacking)
            else:
                image, s = render(p, active, f"{name}  {i + 1}/{len(frames)}", body)
            poses[sprite] = (p, active)
            image.save(os.path.join(out, "sprites", sprite + ".png"))
            sheet.append(image)
            sprites.append({"name": sprite, "file": f"sprites/{sprite}.png", "axis": list(AXIS)})

            hurt, hits = boxes_for(s, active, body)
            frame = {"sprite": sprite, "ticks": ticks, "hurt": hurt}
            if hits:
                frame["hit"] = hits
            out_frames.append(frame)
        written[name] = {"loopStart": loop_start, "frames": out_frames}

    save_poses(fighter, body, poses, replace=replace_poses)
    return sprites, written, sheet


def add_to_fighter(folder, body, animations, moves, specials=()):
    """Adds animations and moves to a fighter that's already there, leaving everything else in its
    fighter.json alone - so hitboxes tuned in the editor survive. Anything with the same name is replaced."""
    out = os.path.join(ROOT, "content", "fighters", folder)
    path = os.path.join(out, "fighter.json")
    with open(path, encoding="utf-8") as f:
        fighter = json.load(f)

    sprites, written, _ = draw_animations(out, body, animations, moves={**fighter["moves"], **moves})
    new_names = {s["name"] for s in sprites}
    fighter["sprites"] = [s for s in fighter["sprites"] if s["name"] not in new_names] + sprites
    fighter["animations"].update(written)
    fighter["moves"].update(moves)
    # new specials go first (so they're checked before shorter inputs), replacing any with the same name
    names = {s["name"] for s in specials}
    fighter["specials"] = list(specials) + [s for s in fighter.get("specials", []) if s["name"] not in names]

    with open(path, "w", encoding="utf-8") as f:
        f.write(compact(fighter) + "\n")
    print(f"{folder}: +{len(sprites)} frames, +{len(written)} animations, +{len(moves)} moves")


def add_effect_animation(folder, name, frames, axis):
    """Adds an animation made of ready-drawn images (a projectile, an effect) rather than mannequin
    poses. frames = [(image, ticks, hit boxes)], boxes in the image's own pixels around the axis."""
    out = os.path.join(ROOT, "content", "fighters", folder)
    path = os.path.join(out, "fighter.json")
    with open(path, encoding="utf-8") as f:
        fighter = json.load(f)

    sprites, written = [], []
    for i, (image, ticks, hits) in enumerate(frames):
        sprite = f"{name}-{i + 1}"
        image.save(os.path.join(out, "sprites", sprite + ".png"))
        sprites.append({"name": sprite, "file": f"sprites/{sprite}.png", "axis": list(axis)})
        frame = {"sprite": sprite, "ticks": ticks, "hurt": []}
        if hits:
            frame["hit"] = hits
        written.append(frame)

    names = {s["name"] for s in sprites}
    fighter["sprites"] = [s for s in fighter["sprites"] if s["name"] not in names] + sprites
    fighter["animations"][name] = {"loopStart": 0, "frames": written}
    with open(path, "w", encoding="utf-8") as f:
        f.write(compact(fighter) + "\n")
    print(f"{folder}: +{len(sprites)} frames for {name}")


# same layout as the game's own writer: short things on one line, long things broken up
def compact(node, indent=0, used=0):
    inline = compact_inline(node)
    if not isinstance(node, (dict, list)) or indent + used + len(inline) <= 110 or not node:
        return inline
    pad = " " * (indent + 2)
    if isinstance(node, dict):
        parts = [pad + json.dumps(k) + ": " + compact(v, indent + 2, len(json.dumps(k)) + 2) for k, v in node.items()]
        return "{\n" + ",\n".join(parts) + "\n" + " " * indent + "}"
    parts = [pad + compact(v, indent + 2, 0) for v in node]
    return "[\n" + ",\n".join(parts) + "\n" + " " * indent + "]"


def compact_inline(node):
    if isinstance(node, dict):
        return "{ " + ", ".join(json.dumps(k) + ": " + compact_inline(v) for k, v in node.items()) + " }" if node else "{}"
    if isinstance(node, list):
        return "[" + ", ".join(compact_inline(v) for v in node) + "]"
    return json.dumps(node, ensure_ascii=False)
