"""
Makes Kiln's greybox: Otto Brennan, forty years on the Cindrex foundry furnaces. A heavyweight wall -
slow, huge, armoured through his big swings, with a molten brick to throw and a grab you can't break.

Same mannequin as Temper, much bigger everywhere, in brick red with iron fists and a furnace-glow visor.
Run this again only to throw the folder away - it rewrites content/fighters/kiln completely.

    python tools/make_kiln_greybox.py
"""
from greybox import *

BODY = Body(
    thigh=88, shin=88, torso=126, neck=8, head=28, upper_arm=72, forearm=68,
    width={"torso": 84, "thigh": 44, "shin": 34, "upper": 38, "fore": 32, "fist": 24, "foot": 20},
    back=(58, 34, 28, 255), main=(104, 56, 40, 255), front=(140, 80, 58, 255),
    visor=(255, 196, 96, 255), fists=(70, 68, 66, 255))

# ---- poses --------------------------------------------------------------------------------
# stands square and heavy, hands low and ready, breathing slow

KILN_A = pose(t=8, h=6, fs=36, fe=84, bs=28, be=92, fh=16, fk=-16, bh=-18, bk=-10)
KILN_B = dict(KILN_A, t=11, h=9, fs=40, fe=80, bs=31, be=88)

def kiln_walk(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return dict(KILN_A, t=10 + 3 * s, fh=16 * s + 4, fk=-12 - 20 * max(0, -c), bh=-16 * s - 4, bk=-12 - 20 * max(0, c))

SHOVE_WIND = dict(KILN_A, t=2, fs=20, fe=120)
SHOVE = pose(t=22, h=6, fs=88, fe=-2, bs=30, be=92, fh=26, fk=-14, bh=-26, bk=-6)
HAMMER_UP = pose(t=-8, h=-4, fs=164, fe=30, bs=30, be=92, fh=16, fk=-12, bh=-22, bk=-10)
HAMMER_DOWN = pose(t=26, h=8, fs=74, fe=8, bs=30, be=92, fh=30, fk=-18, bh=-30, bk=-6)
STOMP_LIFT = pose(t=-6, h=6, fs=40, fe=90, bs=30, be=96, fh=72, fk=-96, bh=-10, bk=-6)
STOMP = pose(t=-10, h=6, fs=36, fe=90, bs=28, be=96, fh=86, fk=-8, bh=-12, bk=-4)
CLUB_WIND = pose(t=-16, h=-8, fs=176, fe=20, bs=170, be=24, fh=14, fk=-12, bh=-24, bk=-12)
CLUB = pose(t=34, h=10, fs=86, fe=6, bs=80, be=10, fh=36, fk=-18, bh=-34, bk=-6)

LOW_PALM = dict(CROUCH, t=34, fs=90, fe=-2)
LOW_STOMP = dict(CROUCH, t=30, fh=84, fk=-10, bh=40, bk=-140)
HEAVE_DIP = dict(CROUCH, t=24, fs=6, fe=120, bs=4, be=120)
HEAVE = pose(t=-10, h=14, fs=160, fe=20, bs=150, be=26, fh=18, fk=-8, bh=-22, bk=-6)

AIR_FOREARM = dict(JUMP_TUCK, fs=100, fe=30, t=28)
AIR_SMASH_WIND = dict(JUMP_TUCK, fs=170, fe=30, bs=166, be=30, t=0)
AIR_SMASH = dict(JUMP_TUCK, fs=80, fe=10, bs=76, be=14, t=40)

# Firebrick: scoops a brick of slag off the floor and throws it underarm
SCOOP = dict(CROUCH, t=40, fs=10, fe=20, bs=0, be=30)
LOB = pose(t=10, h=0, fs=110, fe=-10, bs=30, be=92, fh=26, fk=-16, bh=-26, bk=-8)
# Bulwark: shoulder down, through whatever's in the way
CHARGE_SET = pose(t=30, h=-10, fs=70, fe=110, bs=40, be=120, fh=34, fk=-30, bh=-30, bk=-16)
SHOULDER = pose(t=44, h=-14, fs=60, fe=120, bs=30, be=120, fh=50, fk=-16, bh=-44, bk=-4)
# Kiln Lock: grabs them in both arms, holds them in the heat, slams them down
REACH = pose(t=26, h=2, fs=86, fe=10, bs=80, be=14, fh=30, fk=-18, bh=-30, bk=-6)
HUG = pose(t=6, h=-6, fs=70, fe=80, bs=64, be=86, fh=18, fk=-14, bh=-22, bk=-10)
HUG_LIFT = pose(t=-14, h=-12, fs=120, fe=60, bs=112, be=64, fh=12, fk=-10, bh=-24, bk=-12)
SLAM = pose(t=48, h=12, fs=90, fe=10, bs=84, be=12, fh=46, fk=-40, bh=-36, bk=-10)
# Stoke: arms out, the furnace in his chest roars up
STOKE = pose(t=-10, h=-22, fs=60, fe=60, bs=54, be=66, fh=24, fk=-20, bh=-26, bk=-16)
# Glaze (Meltdown): both hands on them and he doesn't let go
PRESS = pose(t=30, h=6, fs=90, fe=0, bs=86, be=4, fh=40, fk=-14, bh=-36, bk=-6)

# ---- animations ---------------------------------------------------------------------------

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    "stand": ([(KILN_A, 12, None), (mix(KILN_A, KILN_B, 0.5), 10, None), (KILN_B, 14, None), (mix(KILN_A, KILN_B, 0.5), 10, None)], 0),
    "walk-forward": (cycle(kiln_walk, 8, 6), 0),
    "walk-back": (cycle(lambda t: kiln_walk(1 - t), 8, 6), 0),

    # normals - slow to come out, but every one of them hurts
    "shove": ([(SHOVE_WIND, 3, None), (SHOVE, 4, "f_fist"), (mix(SHOVE, KILN_A, 0.5), 5, None), (KILN_A, 4, None)], 0),
    "hammer": ([(HAMMER_UP, 7, None), (HAMMER_DOWN, 5, "f_fist"), (mix(HAMMER_DOWN, KILN_A, 0.4), 9, None), (KILN_A, 6, None)], 0),
    "stomp-kick": ([(STOMP_LIFT, 6, None), (STOMP, 5, "f_foot"), (STOMP_LIFT, 7, None), (KILN_A, 5, None)], 0),
    "club": ([(mix(KILN_A, CLUB_WIND, 0.5), 4, None), (CLUB_WIND, 10, None), (CLUB, 6, "f_fist"),
              (dict(CLUB, t=38), 12, None), (mix(CLUB, KILN_A, 0.5), 8, None)], 0),
    "low-palm": ([(mix(CROUCH, LOW_PALM, 0.4), 3, None), (LOW_PALM, 4, "f_fist"), (CROUCH, 6, None)], 0),
    "low-stomp": ([(dict(CROUCH, fh=60, fk=-120), 5, None), (LOW_STOMP, 5, "f_foot"), (mix(LOW_STOMP, CROUCH, 0.5), 8, None), (CROUCH, 5, None)], 0),
    "heave": ([(HEAVE_DIP, 5, None), (mix(HEAVE_DIP, HEAVE, 0.5), 3, "f_fist"), (HEAVE, 6, "f_fist"),
               (mix(HEAVE, KILN_A, 0.5), 12, None), (KILN_A, 6, None)], 0),
    "air-forearm": ([(mix(JUMP_TUCK, AIR_FOREARM, 0.5), 3, None), (AIR_FOREARM, 8, "f_fist"), (JUMP_TUCK, -1, None)], 0),
    "air-smash": ([(AIR_SMASH_WIND, 5, None), (AIR_SMASH, 9, "f_fist"), (JUMP_TUCK, -1, None)], 0),

    # specials
    "firebrick": ([(mix(KILN_A, SCOOP, 0.5), 5, None), (SCOOP, 8, None), (mix(SCOOP, LOB, 0.5), 3, None), (LOB, 10, None),
                   (mix(LOB, KILN_A, 0.5), 8, None), (KILN_A, 4, None)], 0),
    "bulwark": ([(CHARGE_SET, 8, None), (mix(CHARGE_SET, SHOULDER, 0.5), 4, None), (SHOULDER, 8, "f_fist"),
                 (dict(SHOULDER, t=40), 12, None), (mix(SHOULDER, KILN_A, 0.5), 8, None)], 0),
    "kiln-lock": ([(mix(KILN_A, REACH, 0.5), 4, None), (REACH, 5, None), (HUG, 18, None), (HUG_LIFT, 8, None),
                   (SLAM, 12, None), (mix(SLAM, KILN_A, 0.5), 10, None), (KILN_A, 6, None)], 0),
    "stoke": ([(mix(KILN_A, STOKE, 0.5), 6, None), (STOKE, 24, None), (dict(STOKE, h=-26, fs=70, bs=64), 12, None),
               (mix(STOKE, KILN_A, 0.5), 8, None)], 0),
    "firing-line": ([(dict(KILN_A, h=-16), 6, None), (HAMMER_UP, 8, None), (HAMMER_DOWN, 5, "f_fist"), (SHOVE_WIND, 3, None),
                     (SHOVE, 5, "f_fist"), (CLUB_WIND, 8, None), (CLUB, 6, "f_fist"), (dict(CLUB, t=38), 14, None),
                     (KILN_A, 8, None)], 0),
    "kiln-door": ([(dict(KILN_A, h=-16), 10, None), (CHARGE_SET, 6, None), (SHOULDER, 6, "f_fist"),
                   (HAMMER_UP, 5, None), (HAMMER_DOWN, 4, "f_fist"), (HAMMER_UP, 5, None), (HAMMER_DOWN, 4, "f_fist"),
                   (CLUB_WIND, 10, None), (CLUB, 8, "f_fist"), (dict(CLUB, t=40, h=14), 18, None), (KILN_A, 10, None)], 0),
    # the Meltdown: holds them against himself until they run like glass
    "glaze": ([(REACH, 12, None), (PRESS, 14, "f_fist"), (dict(PRESS, t=34), 6, "f_fist"),
               (dict(PRESS, t=36, h=10), 56, "f_fist"), (mix(PRESS, KILN_A, 0.4), 12, None), (KILN_A, 20, None)], 0),
})

# ---- moves --------------------------------------------------------------------------------
# numbers are at the 1280x960 drawing size: 4x the classic 320x240 values

MOVES = {
    "stand-x": {"animation": "shove", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 30, "light", -20)]},
    "stand-y": {"animation": "hammer", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 62, "medium", -24, pause=(11, 11), hit_time=16, slide=10)]},
    "stand-a": {"animation": "stomp-kick", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 50, "medium", -26, hit_time=15, slide=10)]},
    # the club: both fists from over his head. Armoured on the wind-up, blocks standing only
    "stand-b": {"animation": "club", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "armour": armour(1, 2),
                "hits": [hit(3, 86, "hard", -34, guard="HA", pause=(14, 14), hit_time=20, slide=14)]},
    "crouch-x": {"animation": "low-palm", "stance": "crouch", "physics": "crouch", "velocity": [0, 0],
                 "hits": [hit(2, 26, "light", -14, guard="L", height="low")]},
    "crouch-y": {"animation": "heave", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                 "hits": [hit(2, 66, "up", -10, pause=(12, 12), hit_time=20, knockdown=True, lift=-34, air=(-12, -32))]},
    "crouch-a": {"animation": "low-stomp", "stance": "crouch", "physics": "crouch", "velocity": [0, 0],
                 "hits": [hit(2, 46, "medium", -18, guard="L", height="low", hit_time=16)]},
    "air-x": {"animation": "air-forearm", "stance": "air", "physics": "air",
              "hits": [hit(2, 40, "medium", -14, guard="HA")]},
    "air-a": {"animation": "air-smash", "stance": "air", "physics": "air",
              "hits": [hit(2, 60, "hard", -20, guard="HA", pause=(12, 12))]},
    "taunt": {"animation": "taunt", "stance": "stand", "physics": "stand", "velocity": [0, 0]},

    # Firebrick: a slow, heavy lump of molten slag at hip height - too low to duck, so block it or jump it
    "firebrick": {"animation": "firebrick", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": 50,
                  "projectile": {"frame": 4, "animation": "firebrick-flight", "offset": [190, -150], "velocity": [12, 0],
                                 "life": 170, "hit": hit(1, 64, "hard", -20, pause=(10, 12), hit_time=20, chip=8)}},
    # Bulwark: an armoured shoulder charge - walks through one hit and knocks them flat
    "bulwark": {"animation": "bulwark", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": 60,
                "armour": armour(1, 3),
                "steps": [{"frame": 2, "velocity": [24, None]}, {"frame": 4, "velocity": [4, None]}],
                "hits": [hit(3, 88, "hard", -30, pause=(14, 16), hit_time=22, knockdown=True, lift=-16, air=(-24, -18), chip=8)]},
    # Kiln Lock: a command grab - can't be broken, and it hurts more than a throw
    "kiln-lock": {"animation": "kiln-lock", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": 80,
                  "steps": [{"frame": 2, "velocity": [10, None]}, {"frame": 3, "velocity": [0, None]}],
                  "grab": command_grab(2, 170, velocity=(-20, -34), range=290)},
    # Stoke: the furnace roars - takes a third less damage and hits harder for eight seconds
    "stoke": {"animation": "stoke", "stance": "stand", "physics": "stand", "velocity": [0, 0],
              "buff": {"ticks": 480, "speed": 100, "damage": 110, "defence": 150}},
    "firing-line": {"animation": "firing-line", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": -1000,
                    "superPause": 20, "armour": armour(1, 7, hits=2),
                    "steps": [{"frame": 3, "velocity": [10, None]}, {"frame": 5, "velocity": [10, None]},
                              {"frame": 6, "velocity": [0, None]}],
                    "hits": [hit(3, 50, "hard", -8, pause=(10, 12), hit_time=26, chip=5),
                             hit(5, 44, "medium", -8, pause=(8, 10), hit_time=26, chip=5),
                             hit(7, 110, "hard", -36, pause=(16, 18), hit_time=28, knockdown=True, lift=-20, air=(-30, -22),
                                 chip=10, wall_bounce=True)]},
    "kiln-door": {"animation": "kiln-door", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": -3000,
                  "superPause": 45, "armour": armour(1, 3, hits=3),
                  "steps": [{"frame": 2, "velocity": [30, None]}, {"frame": 3, "velocity": [4, None]},
                            {"frame": 4, "velocity": [0, None]}],
                  "hits": [hit(3, 70, "hard", -4, pause=(10, 12), hit_time=34, chip=6),
                           hit(5, 54, "medium", -4, pause=(8, 10), hit_time=34, chip=5),
                           hit(7, 54, "medium", -4, pause=(8, 10), hit_time=34, chip=5),
                           hit(9, 150, "hard", -38, pause=(22, 26), hit_time=34, knockdown=True, lift=-26, air=(-32, -26), chip=14,
                               wall_bounce=True)]},
    "glaze": {"animation": "glaze", "stance": "stand", "physics": "stand", "velocity": [0, 0],
              "finish": {"frame": 3, "effect": "melt", "range": 200}},
}
MOVES.update(throw_moves(damage=130))

SPECIALS = [
    # the Forge button fires whichever of these the meter can pay for, Heartfire first
    {"name": "Kiln Door", "move": "kiln-door", "power": 3000, "note": "Armoured as he charges in",
     "inputs": [{"command": "D, F, D, F, y", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "Firing Line", "move": "firing-line", "power": 1000, "note": "Armoured - walks through two hits",
     "inputs": [{"command": "D, F, y", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Firebrick", "move": "firebrick", "note": "Throws molten slag - slow and heavy",
     "inputs": [{"command": "D, F, x", "time": 15}]},
    {"name": "Kiln Lock", "move": "kiln-lock", "note": "Command grab - up close, can't be escaped",
     "inputs": [{"command": "B, D, F, a", "time": 25}]},
    {"name": "Bulwark", "move": "bulwark", "note": "Armoured charge - takes a hit and keeps going",
     "inputs": [{"command": "D, B, y", "time": 15}]},
    {"name": "Stoke", "move": "stoke", "note": "Takes less damage and hits harder for 8 seconds",
     "inputs": [{"command": "D, D, y", "time": 15}]},
    # only works in the "STRIKE WHILE IT'S HOT" window after winning the match
    {"name": "Glaze", "move": "glaze", "meltdown": True, "inputs": [{"command": "F, B, F, x", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

# the most life and the slowest feet in the Forge, and he barely leaves the ground
STATS = {
    "life": 1200, "power": 3000, "attack": 100, "defence": 105,
    "groundBack": 72, "groundFront": 78, "height": 252,
    "walkForward": 6.8, "walkBack": -5.6, "runForward": 14.4, "runBack": [-12, -10.4],
    "jumpUp": -28.8, "jumpForward": 7.6, "jumpBack": -7.6, "gravity": 1.84,
    "standFriction": 0.82, "crouchFriction": 0.8,
}

# Bulwark EX: down, down-back, back + LP + MP. Soaks up two hits, hits harder and off the wall.
MOVES["bulwark-ex"] = enhanced_move(
    MOVES["bulwark"], damage=[120],
    changes={"armour": armour(1, 3, hits=2),
             "steps": [{"frame": 2, "velocity": [30, None]}, {"frame": 4, "velocity": [4, None]}]},
    last_hit={"wallBounce": True, "pause": [16, 18], "chip": 12})
SPECIALS = insert_before(SPECIALS, "Bulwark", dict(enhanced_special("Bulwark EX", "bulwark-ex", "D, B, x+y"),
                                                   note="Two buttons - soaks up two hits, bounces them off the wall"))

# shown in the pause menu's move list
COMBOS = [
    {"name": "Hammer, brick", "steps": ["stand-y", "Firebrick"], "note": "The brick comes out point-blank"},
    {"name": "Low palm, charge", "steps": ["crouch-x", "Bulwark"], "note": "Cancel the low palm into the charge"},
    {"name": "Firing line", "steps": ["stand-y", "forge"], "note": "Needs 1 bar - press Forge as the hammer lands"},
]


def firebrick_frames():
    """The Firebrick in flight: a glowing block of slag with a heat haze round it, tumbling over."""
    from PIL import ImageFilter
    frames = []
    for i, angle in enumerate((0, 30, 60, 90)):
        size, axis = (220, 160), (110, 80)
        glow = Image.new("RGBA", size, (0, 0, 0, 0))
        g = ImageDraw.Draw(glow)
        g.ellipse([30, 30, 190, 130], fill=(240, 91, 53, 160))
        glow = glow.filter(ImageFilter.GaussianBlur(16))

        brick = Image.new("RGBA", (120, 120), (0, 0, 0, 0))
        d = ImageDraw.Draw(brick)
        d.rounded_rectangle([20, 34, 100, 86], radius=8, fill=(150, 52, 30, 255))
        d.rounded_rectangle([28, 42, 92, 78], radius=6, fill=(240, 91, 53, 255))
        # cracks of white heat across the middle
        d.line([(34, 60), (52, 52), (66, 64), (86, 54)], fill=(255, 224, 168, 255), width=4)
        d.line([(48, 46), (56, 70)], fill=(255, 224, 168, 220), width=3)
        brick = brick.rotate(angle, resample=Image.BICUBIC)

        frame = glow.copy()
        frame.alpha_composite(brick, (50, 20))
        # drips of slag falling off behind it
        d = ImageDraw.Draw(frame)
        for j in range(3):
            x = 34 + j * 14 - i * 3
            y = 92 + ((i + j) % 3) * 8
            d.ellipse([x, y, x + 8, y + 10], fill=(255, 154, 77, 220))
        frames.append((frame, 4, [[-44, -30, 44, 30]]))
    return frames, axis


# every fighter has all six buttons standing, crouching and in the air - this fills in any the moves
# above don't cover, in their own stance (slower than the standard set)
NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), KILN_A, speed=1.2, power=1.15)
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)
SPECIALS = special_order(SPECIALS)


def main():
    write_fighter(
        "kiln",
        {"name": "Kiln", "displayName": "Kiln",
         "profile": {
             "forgeName": "KILN", "realName": "Otto Brennan", "style": "Heavyweight wall",
             "bio": "Forty years on the Cindrex foundry furnaces. When the company sealed the works with his crew "
                    "still inside, he walked out through the fire on his own. He doesn't hurry and he doesn't stop, "
                    "and he's in the Forge to make Cindrex answer for every one of them."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Kiln - frames painted from their rig in art/fighters/kiln (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/kiln/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/kiln/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)
    frames, axis = firebrick_frames()
    add_effect_animation("kiln", "firebrick-flight", frames, axis)


if __name__ == "__main__":
    main()
