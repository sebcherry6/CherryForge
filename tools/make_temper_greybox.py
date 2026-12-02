"""
Makes Temper's greybox: a playable stand-in with simple placeholder frames.

Every frame is a posed mannequin drawn at Temper's real size (1280x960 drawing size, about 340 px tall),
with the animation name and frame number printed on it. Hurt boxes are worked out from the body and
hit boxes from the fist or foot that's attacking, so he plays properly straight away.

Draw over the frames one at a time: keep the file name and the feet on the same spot (the axis) and
the game picks your drawing up. Run this again only if you want to throw your fighter.json away -
it rewrites content/fighters/temper completely.

    python tools/make_temper_greybox.py
"""
import json
import math
import os
import shutil
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "content", "fighters", "temper")

SIZE = 600            # every frame is 600x600...
AXIS = (300, 560)     # ...with the feet here
SUPER = 2             # drawn at 2x and shrunk, for smooth edges

# body proportions in pixels at the 1280x960 drawing size
THIGH, SHIN, TORSO, NECK, HEAD = 86, 86, 110, 12, 25
UPPER_ARM, FOREARM = 66, 64
WIDTH = {"torso": 46, "thigh": 30, "shin": 24, "upper": 24, "fore": 20, "fist": 15, "foot": 14}

STEEL_BACK = (42, 42, 48, 255)
STEEL = (70, 70, 80, 255)
STEEL_LIGHT = (96, 96, 108, 255)
MOLTEN = (240, 91, 53, 255)
HEAT = (255, 224, 168, 255)
LABEL = (213, 208, 201, 150)

FONT = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf", 15 * SUPER)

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
GUARD_CROUCH = pose(CROUCH, fs=70, fe=124, bs=62, be=128) if False else dict(CROUCH, fs=70, fe=124, bs=62, be=128)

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

def mix(a, b, t):
    return {k: a[k] + (b[k] - a[k]) * t for k in BASE}

# ---- the skeleton -------------------------------------------------------------------------

def direction(angle_down):
    # an angle from straight down, positive forward -> a unit vector with y up
    r = math.radians(angle_down)
    return (math.sin(r), -math.cos(r))

def skeleton(p):
    hip = (p["dx"], 0.0)
    tr = math.radians(p["t"])
    shoulder = (hip[0] + TORSO * math.sin(tr), hip[1] + TORSO * math.cos(tr))
    hr = math.radians(p["t"] + p["h"])
    head = (shoulder[0] + (NECK + HEAD) * math.sin(hr), shoulder[1] + (NECK + HEAD) * math.cos(hr))

    def limb(start, a, bend, first, second):
        d1 = direction(a)
        joint = (start[0] + d1[0] * first, start[1] + d1[1] * first)
        d2 = direction(a + bend)
        end = (joint[0] + d2[0] * second, joint[1] + d2[1] * second)
        return joint, end

    s = {"hip": hip, "shoulder": shoulder, "head": head}
    s["f_elbow"], s["f_fist"] = limb(shoulder, p["fs"], p["fe"], UPPER_ARM, FOREARM)
    s["b_elbow"], s["b_fist"] = limb(shoulder, p["bs"], p["be"], UPPER_ARM, FOREARM)
    s["f_knee"], s["f_foot"] = limb(hip, p["fh"], p["fk"], THIGH, SHIN)
    s["b_knee"], s["b_foot"] = limb(hip, p["bh"], p["bk"], THIGH, SHIN)

    # put the lowest point of the body on the floor, so everything stands (or lies) on the axis
    lowest = min(
        s["f_foot"][1] - WIDTH["foot"], s["b_foot"][1] - WIDTH["foot"],
        s["f_knee"][1] - WIDTH["thigh"] / 2, s["b_knee"][1] - WIDTH["thigh"] / 2,
        s["hip"][1] - WIDTH["torso"] / 2, s["shoulder"][1] - WIDTH["torso"] / 2,
        s["head"][1] - HEAD, s["f_fist"][1] - WIDTH["fist"], s["b_fist"][1] - WIDTH["fist"])
    return {k: (v[0], v[1] - lowest) for k, v in s.items()}

def to_image(point):
    return ((AXIS[0] + point[0]) * SUPER, (AXIS[1] - point[1]) * SUPER)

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

def render(p, active, label):
    s = skeleton(p)
    image = Image.new("RGBA", (SIZE * SUPER, SIZE * SUPER), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)

    def fist(name, colour):
        hot = active == name
        if hot:
            dot(draw, s[name], WIDTH["fist"] + 9, (240, 91, 53, 90))
        dot(draw, s[name], WIDTH["fist"], HEAT if hot else colour)

    # back limbs first and darker, front limbs last and lighter
    capsule(draw, s["shoulder"], s["b_elbow"], WIDTH["upper"], STEEL_BACK)
    capsule(draw, s["b_elbow"], s["b_fist"], WIDTH["fore"], STEEL_BACK)
    fist("b_fist", MOLTEN if active else STEEL_BACK)
    capsule(draw, s["hip"], s["b_knee"], WIDTH["thigh"], STEEL_BACK)
    capsule(draw, s["b_knee"], s["b_foot"], WIDTH["shin"], STEEL_BACK)
    dot(draw, s["b_foot"], WIDTH["foot"], HEAT if active == "b_foot" else STEEL_BACK)

    capsule(draw, s["hip"], s["shoulder"], WIDTH["torso"], STEEL)
    dot(draw, s["head"], HEAD, STEEL_LIGHT)
    # a molten visor slit so you can tell which way he's facing
    hr = math.radians(p["t"] + p["h"])
    visor = (s["head"][0] + 12 * math.cos(hr), s["head"][1] - 12 * math.sin(hr) + 4)
    capsule(draw, (visor[0] - 6, visor[1]), (visor[0] + 8, visor[1]), 6, MOLTEN)

    capsule(draw, s["hip"], s["f_knee"], WIDTH["thigh"], STEEL_LIGHT)
    capsule(draw, s["f_knee"], s["f_foot"], WIDTH["shin"], STEEL_LIGHT)
    dot(draw, s["f_foot"], WIDTH["foot"], HEAT if active == "f_foot" else STEEL_LIGHT)
    capsule(draw, s["shoulder"], s["f_elbow"], WIDTH["upper"], STEEL_LIGHT)
    capsule(draw, s["f_elbow"], s["f_fist"], WIDTH["fore"], STEEL_LIGHT)
    fist("f_fist", MOLTEN if active else STEEL_LIGHT)

    draw.text((14 * SUPER, 12 * SUPER), label, font=FONT, fill=LABEL)
    return image.resize((SIZE, SIZE), Image.LANCZOS), s

# ---- boxes --------------------------------------------------------------------------------

def box_around(points, pad):
    xs = [p[0] for p in points]
    ys = [p[1] for p in points]
    # fighter coordinates: x forward, y down from the feet
    return [round(min(xs) - pad), round(-max(ys) - pad), round(max(xs) + pad), round(-min(ys) + pad)]

def boxes_for(s, active):
    body = [s["hip"], s["shoulder"], s["head"], s["f_knee"], s["b_knee"], s["f_foot"], s["b_foot"]]
    body = [p for p in body if not (active and active.endswith("foot") and p == s[active])]
    hurt = [box_around([s["hip"], s["shoulder"]] + [(s["head"][0], s["head"][1] + HEAD)], 24),
            box_around([s["f_knee"], s["b_knee"], s["f_foot"], s["b_foot"], s["hip"]], 14)]
    hit = []
    if active:
        tip = s[active]
        joint = s["f_elbow" if active == "f_fist" else "b_elbow" if active == "b_fist" else
                  "f_knee" if active == "f_foot" else "b_knee"]
        hurt.append(box_around([joint, tip], 10))
        hit.append(box_around([tip, ((tip[0] * 2 + joint[0]) / 3, (tip[1] * 2 + joint[1]) / 3)], 18))
    return hurt, hit

# ---- animations ---------------------------------------------------------------------------
# each animation: list of (pose, ticks, active limb or None), plus where it loops

def cycle(fn, count, ticks):
    return [(fn(i / count), ticks, None) for i in range(count)]

def through(a, b, steps, ticks, active=None):
    return [(mix(a, b, (i + 1) / steps), ticks, active) for i in range(steps)]

ANIMATIONS = {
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
    # the Meltdown: fist heats up, drives through, holds while the opponent cools and cracks, then pulls out
    "tempered": ([(PALM_WIND, 10, None), (dict(PALM_WIND, fs=10, fe=140), 16, "f_fist"), (THRUST, 6, "f_fist"),
                  (dict(THRUST, t=36, h=4), 50, "f_fist"), (mix(THRUST, STAND_A, 0.4), 10, None), (STAND_A, 20, None)], 0),
    "taunt": ([(mix(STAND_A, TAUNT, 0.5), 5, None), (TAUNT, 8, "f_fist"), (dict(TAUNT, fe=40), 8, "f_fist"), (TAUNT, 8, "f_fist"), (dict(TAUNT, fe=40), 8, "f_fist"), (mix(STAND_A, TAUNT, 0.5), 6, None)], 0),
    # normals
    "jab": ([(mix(STAND_A, JAB_OUT, 0.4), 2, None), (JAB_OUT, 4, "f_fist"), (mix(STAND_A, JAB_OUT, 0.5), 4, None), (STAND_A, 3, None)], 0),
    "straight": ([(STRAIGHT_WIND, 4, None), (STRAIGHT_OUT, 5, "b_fist"), (mix(STRAIGHT_OUT, STAND_A, 0.4), 6, None), (STAND_A, 5, None)], 0),
    "front-kick": ([(KICK_LIFT, 4, None), (KICK_OUT, 5, "f_foot"), (KICK_LIFT, 6, None), (STAND_A, 4, None)], 0),
    "high-kick": ([(HIGH_LIFT, 6, None), (HIGH_OUT, 5, "b_foot"), (mix(HIGH_OUT, STAND_A, 0.4), 8, None), (STAND_A, 6, None)], 0),
    "crouch-jab": ([(mix(CROUCH, CROUCH_JAB, 0.4), 2, None), (CROUCH_JAB, 4, "f_fist"), (CROUCH, 5, None)], 0),
    "sweep": ([(SWEEP_WIND, 5, None), (SWEEP_OUT, 6, "f_foot"), (mix(SWEEP_OUT, CROUCH, 0.5), 8, None), (CROUCH, 6, None)], 0),
    "air-punch": ([(mix(JUMP_TUCK, AIR_PUNCH, 0.5), 3, None), (AIR_PUNCH, 8, "f_fist"), (JUMP_TUCK, -1, None)], 0),
    "air-kick": ([(JUMP_TUCK, 3, None), (AIR_KICK, 10, "f_foot"), (JUMP_UP, -1, None)], 0),
    # specials
    "breaker": ([(PALM_WIND, 6, None), (mix(PALM_WIND, PALM_OUT, 0.5), 3, None), (PALM_OUT, 6, "f_fist"),
                 (dict(PALM_OUT, t=26), 10, None), (mix(PALM_OUT, STAND_A, 0.5), 6, None), (STAND_A, 4, None)], 0),
    "white-heat": ([(STRAIGHT_WIND, 5, None), (JAB_OUT, 4, "f_fist"), (STRAIGHT_WIND, 3, None), (STRAIGHT_OUT, 4, "b_fist"),
                    (UPPER_WIND, 4, None), (UPPER_OUT, 7, "f_fist"), (mix(UPPER_OUT, STAND_A, 0.5), 10, None), (STAND_A, 6, None)], 0),
    "overdrive": ([(mix(STAND_A, POWER_UP, 0.5), 4, None), (POWER_UP, 6, None), (dict(POWER_UP, h=-20, fe=150, be=150), 18, "f_fist"),
                   (POWER_UP, 6, "f_fist"), (mix(POWER_UP, STAND_A, 0.5), 6, None)], 0),
    # Redline: frame 2 is the counter window - get hit then and the strike comes out instead
    "redline": ([(mix(STAND_A, REDLINE, 0.5), 3, None), (REDLINE, 24, None), (mix(REDLINE, STAND_A, 0.5), 10, None)], 0),
    "redline-strike": ([(PALM_WIND, 2, None), (PALM_OUT, 6, "f_fist"), (dict(PALM_OUT, t=26), 10, None), (STAND_A, 6, None)], 0),
    "protocol-breach": ([(GUARD, 10, None), (PALM_WIND, 4, None),
                         (JAB_OUT, 3, "f_fist"), (STRAIGHT_OUT, 3, "b_fist"), (JAB_OUT, 3, "f_fist"), (STRAIGHT_OUT, 3, "b_fist"),
                         (UPPER_WIND, 4, None), (UPPER_OUT, 5, "f_fist"), (PALM_WIND, 8, None), (PALM_OUT, 8, "f_fist"),
                         (dict(PALM_OUT, t=24), 14, None), (STAND_A, 8, None)], 0),
}

# ---- moves --------------------------------------------------------------------------------
# numbers are at the 1280x960 drawing size: 4x the classic 320x240 values

def hit(frame, damage, strength, push, guard="MA", height="high", pause=(8, 8), hit_time=12, slide=8,
        knockdown=False, air=(-12, -16), lift=0, chip=0):
    h = {"frame": frame, "damage": damage, "guard": guard, "pause": list(pause), "height": height,
         "strength": strength, "hitTime": hit_time, "slideTime": slide,
         "groundVelocity": [push, lift], "airVelocity": list(air)}
    if chip:
        h["chip"] = chip
    if knockdown:
        h["knockdown"] = True
    return h

MOVES = {
    "stand-x": {"animation": "jab", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 25, "light", -16)]},
    "stand-y": {"animation": "straight", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 45, "medium", -22, pause=(10, 10), hit_time=15, slide=10)]},
    "stand-a": {"animation": "front-kick", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 40, "medium", -22, hit_time=14, slide=9)]},
    "stand-b": {"animation": "high-kick", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 60, "hard", -28, pause=(12, 12), hit_time=17, slide=12)]},
    "crouch-x": {"animation": "crouch-jab", "stance": "crouch", "physics": "crouch", "velocity": [0, 0],
                 "hits": [hit(2, 20, "light", -14, guard="L", height="low")]},
    "crouch-a": {"animation": "sweep", "stance": "crouch", "physics": "crouch", "velocity": [0, 0],
                 "hits": [hit(2, 50, "hard", -10, guard="L", height="trip", pause=(10, 10), hit_time=20)]},
    "air-x": {"animation": "air-punch", "stance": "air", "physics": "air",
              "hits": [hit(2, 30, "medium", -14, guard="HA")]},
    "air-a": {"animation": "air-kick", "stance": "air", "physics": "air",
              "hits": [hit(2, 45, "hard", -18, guard="HA", pause=(10, 10))]},
    "taunt": {"animation": "taunt", "stance": "stand", "physics": "stand", "velocity": [0, 0]},
    "breaker": {"animation": "breaker", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": 60,
                "steps": [{"frame": 2, "velocity": [26, None]}, {"frame": 4, "velocity": [4, None]}],
                "hits": [hit(3, 90, "hard", -28, pause=(12, 14), hit_time=20, knockdown=True, lift=-20, air=(-16, -22), chip=8)]},
    "overdrive": {"animation": "overdrive", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                  "buff": {"ticks": 360, "speed": 120, "damage": 115}},
    "redline": {"animation": "redline", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "counter": {"frames": [2, 2], "move": "redline-strike"}},
    "redline-strike": {"animation": "redline-strike", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                       "steps": [{"frame": 1, "velocity": [20, None]}],
                       "hits": [hit(2, 80, "hard", -26, pause=(14, 16), hit_time=22, knockdown=True, lift=-24, air=(-16, -24))]},
    "tempered": {"animation": "tempered", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                 "finish": {"frame": 3, "effect": "shatter", "range": 190}},
    "white-heat": {"animation": "white-heat", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": -1000,
                   "superPause": 20,
                   "steps": [{"frame": 4, "move": [24, None]}, {"frame": 6, "move": [16, None]}],
                   "hits": [hit(2, 40, "medium", -8, pause=(8, 10), hit_time=20, chip=4),
                            hit(4, 40, "medium", -8, pause=(8, 10), hit_time=20, chip=4),
                            hit(6, 80, "up", -18, pause=(14, 16), hit_time=24, knockdown=True, lift=-36, air=(-12, -34), chip=8)]},
    "protocol-breach": {"animation": "protocol-breach", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": -3000,
                        "superPause": 45,
                        "steps": [{"frame": 2, "velocity": [36, None]}, {"frame": 3, "velocity": [6, None]}],
                        "hits": [hit(3, 35, "light", -4, pause=(6, 8), hit_time=30, chip=4),
                                 hit(4, 35, "medium", -4, pause=(6, 8), hit_time=30, chip=4),
                                 hit(5, 35, "light", -4, pause=(6, 8), hit_time=30, chip=4),
                                 hit(6, 35, "medium", -4, pause=(6, 8), hit_time=30, chip=4),
                                 hit(8, 60, "up", -6, pause=(10, 10), hit_time=30, chip=6),
                                 hit(10, 120, "hard", -34, pause=(20, 24), hit_time=30, knockdown=True, lift=-28, air=(-28, -26), chip=12)]},
}

SPECIALS = [
    # the Forge button fires whichever of these the meter can pay for, Heartfire first
    {"name": "Protocol Breach", "move": "protocol-breach", "power": 3000,
     "inputs": [{"command": "D, DF, F, D, DF, F, x", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "White Heat", "move": "white-heat", "power": 1000,
     "inputs": [{"command": "D, DB, B, x", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Breaker", "move": "breaker", "inputs": [{"command": "D, DF, F, x", "time": 15}]},
    {"name": "Redline", "move": "redline", "inputs": [{"command": "D, DB, B, y", "time": 15}]},
    {"name": "Overdrive", "move": "overdrive", "inputs": [{"command": "D, D, y", "time": 15}]},
    # only works in the "STRIKE WHILE IT'S HOT" window after winning the match
    {"name": "Tempered", "move": "tempered", "meltdown": True, "inputs": [{"command": "F, D, F, x", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

STATS = {
    "life": 1000, "power": 3000, "attack": 100, "defence": 100,
    "groundBack": 60, "groundFront": 64, "height": 240,
    "walkForward": 9.6, "walkBack": -8.8, "runForward": 18.4, "runBack": [-18, -15.2],
    "jumpUp": -33.6, "jumpForward": 10, "jumpBack": -10.2, "gravity": 1.76,
    "standFriction": 0.85, "crouchFriction": 0.82,
}

# ---- writing it out -----------------------------------------------------------------------

def main():
    if os.path.isdir(OUT):
        shutil.rmtree(OUT)
    os.makedirs(os.path.join(OUT, "sprites"))

    sprites, animations, sheet = [], {}, []
    for name, (frames, loop_start) in ANIMATIONS.items():
        out_frames = []
        for i, (p, ticks, active) in enumerate(frames):
            sprite = f"{name}-{i + 1}"
            image, s = render(p, active, f"{name}  {i + 1}/{len(frames)}")
            image.save(os.path.join(OUT, "sprites", sprite + ".png"))
            sheet.append(image)
            sprites.append({"name": sprite, "file": f"sprites/{sprite}.png", "axis": list(AXIS)})

            hurt, hits = boxes_for(s, active)
            frame = {"sprite": sprite, "ticks": ticks, "hurt": hurt}
            if hits:
                frame["hit"] = hits
            out_frames.append(frame)
        animations[name] = {"loopStart": loop_start, "frames": out_frames}

    fighter = {
        "format": "cherryforge-fighter", "version": 1,
        "name": "Temper", "displayName": "Temper", "author": "WebCherry",
        "localSize": [1280, 960],
        "profile": {
            "forgeName": "TEMPER", "realName": "Kade Vorhal", "style": "Balanced martial arts",
            "bio": "Former Cindrex security officer. He saw what the Forge Protocol does to the people it tests, "
                   "walked out, and came back as a fighter. He's in the Forge to reach the Heart and destroy it."
        },
        "stats": STATS, "sprites": sprites, "animations": animations,
        "moves": MOVES, "specials": SPECIALS,
    }

    with open(os.path.join(OUT, "fighter.json"), "w", encoding="utf-8") as f:
        f.write(compact(fighter) + "\n")

    with open(os.path.join(OUT, "LICENSE-NOTE.txt"), "w", encoding="utf-8") as f:
        f.write("Temper greybox - placeholder frames made by tools/make_temper_greybox.py.\n"
                "Original WebCherry content. Replace each PNG with the hand-drawn frame of the same name.\n")

    print(f"{len(sprites)} frames, {len(animations)} animations, {len(MOVES)} moves -> {OUT}")
    return sheet

# same layout as the game's own writer: short things on one line, long things broken up
def compact(node, indent=0, used=0):
    inline = json.dumps(node, ensure_ascii=False, separators=(", ", ": "))
    if isinstance(node, dict):
        inline = "{ " + ", ".join(json.dumps(k) + ": " + compact_inline(v) for k, v in node.items()) + " }" if node else "{}"
    elif isinstance(node, list):
        inline = "[" + ", ".join(compact_inline(v) for v in node) + "]"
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

if __name__ == "__main__":
    main()
