"""
Makes Grind's greybox: Dez Malloy, the fallen underground champion. A pressure boxer - hooks, body
shots and long combinations - with taped fists and a hunched, chin-down guard.

Same mannequin as Temper, heavier through the shoulders and shorter in the leg, in worn leather brown.
Run this again only to throw the folder away - it rewrites content/fighters/grind completely.

    python tools/make_grind_greybox.py
"""
from greybox import *

BODY = Body(
    thigh=80, shin=82, torso=104, head=24, upper_arm=64, forearm=60,
    width={"torso": 54, "thigh": 32, "shin": 25, "upper": 28, "fore": 24, "fist": 18, "foot": 14},
    back=(50, 40, 36, 255), main=(84, 62, 52, 255), front=(114, 88, 74, 255),
    visor=(255, 154, 77, 255), fists=(222, 214, 200, 255))

# ---- poses --------------------------------------------------------------------------------
# a boxer's guard: hands high, chin tucked, weight forward

BOX_A = pose(t=14, h=-8, fs=62, fe=118, bs=52, be=126, fh=18, fk=-18, bh=-20, bk=-12)
BOX_B = pose(t=17, h=-6, fs=58, fe=112, bs=48, be=120, fh=22, fk=-28, bh=-18, bk=-20)

def box_walk(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return dict(BOX_A, t=16 + 2 * s, fh=22 * s, fk=-12 - 26 * max(0, -c), bh=-22 * s, bk=-12 - 26 * max(0, c))

JAB = pose(t=18, h=-4, fs=90, fe=0, bs=52, be=126, fh=24, fk=-14, bh=-24, bk=-6)
CROSS_WIND = dict(BOX_A, t=6, bs=30, be=130)
CROSS = pose(t=28, h=-2, fs=56, fe=112, bs=94, be=-2, fh=30, fk=-14, bh=-32, bk=-4)
HOOK_WIND = dict(BOX_A, t=4, fs=40, fe=130)
HOOK = pose(t=22, h=-4, fs=84, fe=50, bs=50, be=126, fh=26, fk=-16, bh=-24, bk=-8)
BACK_HOOK = pose(t=24, h=-4, fs=58, fe=118, bs=86, be=50, fh=28, fk=-16, bh=-26, bk=-8)
OVER_WIND = pose(t=-6, h=-4, fs=60, fe=118, bs=150, be=60, fh=16, fk=-12, bh=-22, bk=-10)
OVERHAND = pose(t=36, h=8, fs=52, fe=112, bs=112, be=12, fh=34, fk=-18, bh=-36, bk=-4)

BODY_LEFT = pose(t=34, h=-4, fs=58, fe=40, bs=50, be=126, fh=40, fk=-40, bh=-26, bk=-14)
BODY_RIGHT = pose(t=36, h=-4, fs=50, fe=126, bs=62, be=36, fh=40, fk=-40, bh=-26, bk=-14)
DIP = dict(BOX_A, t=30, fh=36, fk=-44)

CROUCH_GUARD = dict(CROUCH, t=34, fs=66, fe=118, bs=56, be=126)
LOW_JAB = dict(CROUCH, t=38, fs=82, fe=4, bs=56, be=126)
LOW_HOOK = dict(CROUCH, t=46, h=-4, fs=60, fe=40, bs=56, be=126)
UPPER_DIP = dict(CROUCH, t=36, fs=20, fe=110, bs=56, be=126)
UPPERCUT = pose(t=-6, h=12, fs=164, fe=24, bs=48, be=120, fh=20, fk=-8, bh=-24, bk=-6)

AIR_HOOK = dict(JUMP_TUCK, fs=96, fe=40, t=30)
AIR_HAMMER_WIND = dict(JUMP_TUCK, bs=170, be=40, t=10)
AIR_HAMMER = dict(JUMP_TUCK, bs=100, be=20, t=40)

HAY_WIND = pose(t=-12, h=-8, fs=40, fe=120, bs=-26, be=96, fh=10, fk=-10, bh=-26, bk=-16)
HAYMAKER = pose(t=32, h=6, fs=40, fe=112, bs=90, be=40, fh=42, fk=-20, bh=-42, bk=-4)
RAGE = pose(t=-12, h=-24, fs=22, fe=70, bs=18, be=80, fh=22, fk=-20, bh=-24, bk=-16)
POUND = pose(t=10, h=10, fs=70, fe=100, bs=64, be=106, fh=18, fk=-14, bh=-20, bk=-10)

# ---- animations ---------------------------------------------------------------------------

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    # his own guard replaces the standard stance and walk
    "stand": ([(BOX_A, 8, None), (mix(BOX_A, BOX_B, 0.5), 6, None), (BOX_B, 8, None), (mix(BOX_A, BOX_B, 0.5), 6, None)], 0),
    "walk-forward": (cycle(box_walk, 8, 5), 0),
    "walk-back": (cycle(lambda t: box_walk(1 - t), 8, 5), 0),
    "guard-stand": ([(dict(BOX_A, t=4, h=-14, fs=70, fe=130, bs=62, be=134), -1, None)], 0),
    "guard-crouch": ([(CROUCH_GUARD, -1, None)], 0),

    # normals
    "jab": ([(mix(BOX_A, JAB, 0.4), 2, None), (JAB, 3, "f_fist"), (mix(BOX_A, JAB, 0.5), 4, None), (BOX_A, 3, None)], 0),
    "cross": ([(CROSS_WIND, 4, None), (CROSS, 4, "b_fist"), (mix(CROSS, BOX_A, 0.4), 7, None), (BOX_A, 5, None)], 0),
    "lead-hook": ([(HOOK_WIND, 4, None), (HOOK, 5, "f_fist"), (mix(HOOK, BOX_A, 0.4), 7, None), (BOX_A, 5, None)], 0),
    "overhand": ([(OVER_WIND, 8, None), (OVERHAND, 5, "b_fist"), (mix(OVERHAND, BOX_A, 0.4), 10, None), (BOX_A, 6, None)], 0),
    "low-jab": ([(mix(CROUCH_GUARD, LOW_JAB, 0.4), 2, None), (LOW_JAB, 4, "f_fist"), (CROUCH_GUARD, 5, None)], 0),
    "low-hook": ([(dict(CROUCH_GUARD, fs=40, fe=130), 5, None), (LOW_HOOK, 5, "f_fist"), (mix(LOW_HOOK, CROUCH_GUARD, 0.5), 8, None), (CROUCH_GUARD, 5, None)], 0),
    "uppercut": ([(UPPER_DIP, 4, None), (mix(UPPER_DIP, UPPERCUT, 0.5), 2, "f_fist"), (UPPERCUT, 6, "f_fist"),
                  (mix(UPPERCUT, BOX_A, 0.5), 10, None), (BOX_A, 6, None)], 0),
    "air-hook": ([(JUMP_TUCK, 3, None), (AIR_HOOK, 8, "f_fist"), (JUMP_TUCK, -1, None)], 0),
    "air-hammer": ([(AIR_HAMMER_WIND, 4, None), (AIR_HAMMER, 9, "b_fist"), (JUMP_TUCK, -1, None)], 0),

    # specials
    "body-shop": ([(DIP, 4, None), (BODY_LEFT, 4, "f_fist"), (DIP, 2, None), (BODY_RIGHT, 4, "b_fist"), (DIP, 3, None),
                   (dict(BODY_LEFT, t=30, fe=50), 5, "f_fist"), (mix(BODY_LEFT, BOX_A, 0.5), 10, None), (BOX_A, 5, None)], 0),
    "haymaker": ([(HAY_WIND, 12, None), (mix(HAY_WIND, HAYMAKER, 0.5), 3, None), (HAYMAKER, 5, "b_fist"),
                  (dict(HAYMAKER, t=36), 12, None), (mix(HAYMAKER, BOX_A, 0.5), 6, None), (BOX_A, 4, None)], 0),
    "ring-rust": ([(mix(BOX_A, RAGE, 0.5), 4, None), (RAGE, 16, None), (POUND, 6, "f_fist"), (dict(POUND, fe=90, be=96), 6, "f_fist"),
                   (POUND, 6, "f_fist"), (mix(POUND, BOX_A, 0.5), 6, None)], 0),
    "knuckle-furnace": ([(dict(BOX_A, h=-16), 8, None), (HOOK, 4, "f_fist"), (DIP, 2, None), (BACK_HOOK, 4, "b_fist"), (DIP, 2, None),
                         (HOOK, 4, "f_fist"), (HAY_WIND, 6, None), (HAYMAKER, 6, "b_fist"), (dict(HAYMAKER, t=36), 12, None), (BOX_A, 6, None)], 0),
    "last-round": ([(dict(BOX_A, h=-16), 10, None), (DIP, 4, None),
                    (JAB, 3, "f_fist"), (CROSS, 3, "b_fist"), (BODY_LEFT, 3, "f_fist"), (BODY_RIGHT, 3, "b_fist"),
                    (HOOK, 3, "f_fist"), (BACK_HOOK, 3, "b_fist"), (UPPER_DIP, 8, None), (UPPERCUT, 8, "f_fist"),
                    (dict(UPPERCUT, h=18), 16, None), (BOX_A, 8, None)], 0),
    # the Meltdown: a burning haymaker that carries them off their feet and through the wall
    "lights-out": ([(HAY_WIND, 16, None), (dict(HAY_WIND, bs=-34), 10, "b_fist"), (HAYMAKER, 6, "b_fist"),
                    (dict(HAYMAKER, t=38), 50, "b_fist"), (mix(HAYMAKER, BOX_A, 0.4), 10, None), (BOX_A, 20, None)], 0),
})

# ---- moves --------------------------------------------------------------------------------
# numbers are at the 1280x960 drawing size: 4x the classic 320x240 values

MOVES = {
    "stand-x": {"animation": "jab", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 22, "light", -14)]},
    "stand-y": {"animation": "cross", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 48, "medium", -22, pause=(10, 10), hit_time=15, slide=10)]},
    "stand-a": {"animation": "lead-hook", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 42, "medium", -20, hit_time=15, slide=9)]},
    # an overhand: comes down from above, so it has to be blocked standing
    "stand-b": {"animation": "overhand", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "steps": [{"frame": 2, "velocity": [10, None]}, {"frame": 3, "velocity": [0, None]}],
                "hits": [hit(2, 68, "hard", -28, guard="HA", pause=(12, 12), hit_time=18, slide=12)]},
    "crouch-x": {"animation": "low-jab", "stance": "crouch", "physics": "crouch", "velocity": [0, 0],
                 "hits": [hit(2, 20, "light", -14, guard="L", height="low")]},
    "crouch-y": {"animation": "uppercut", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                 "hits": [hit(2, 60, "up", -10, pause=(12, 12), hit_time=20, knockdown=True, lift=-34, air=(-10, -32))]},
    "crouch-a": {"animation": "low-hook", "stance": "crouch", "physics": "crouch", "velocity": [0, 0],
                 "hits": [hit(2, 40, "medium", -18, guard="L", height="low", hit_time=16)]},
    "air-x": {"animation": "air-hook", "stance": "air", "physics": "air",
              "hits": [hit(2, 32, "medium", -14, guard="HA")]},
    "air-a": {"animation": "air-hammer", "stance": "air", "physics": "air",
              "hits": [hit(2, 48, "hard", -18, guard="HA", pause=(10, 10))]},
    "taunt": {"animation": "taunt", "stance": "stand", "physics": "stand", "velocity": [0, 0]},

    # Body Shop: three hooks to the ribs while walking them down
    "body-shop": {"animation": "body-shop", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": 60,
                  "steps": [{"frame": 1, "velocity": [16, None]}, {"frame": 6, "velocity": [6, None]}, {"frame": 7, "velocity": [0, None]}],
                  "hits": [hit(2, 28, "medium", -6, pause=(8, 8), hit_time=18, chip=3),
                           hit(4, 28, "medium", -6, pause=(8, 8), hit_time=18, chip=3),
                           hit(6, 46, "hard", -26, pause=(12, 12), hit_time=18, chip=5)]},
    # Haymaker: slow, obvious and enormous - and off the wall if they're near one
    "haymaker": {"animation": "haymaker", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": 80,
                 "steps": [{"frame": 2, "velocity": [20, None]}, {"frame": 4, "velocity": [2, None]}],
                 "hits": [hit(3, 110, "hard", -40, pause=(16, 18), hit_time=24, knockdown=True, lift=-18, air=(-32, -20), chip=10,
                             wall_bounce=True)]},
    # Ring Rust: the old champion gets angry - 25% more damage for eight seconds
    "ring-rust": {"animation": "ring-rust", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                  "buff": {"ticks": 480, "speed": 100, "damage": 125}},
    "knuckle-furnace": {"animation": "knuckle-furnace", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": -1000,
                        "superPause": 20,
                        "steps": [{"frame": 1, "velocity": [14, None]}, {"frame": 7, "velocity": [12, None]}, {"frame": 9, "velocity": [0, None]}],
                        "hits": [hit(2, 34, "medium", -6, pause=(8, 10), hit_time=22, chip=4),
                                 hit(4, 34, "medium", -6, pause=(8, 10), hit_time=22, chip=4),
                                 hit(6, 34, "medium", -6, pause=(8, 10), hit_time=22, chip=4),
                                 hit(8, 90, "hard", -34, pause=(14, 16), hit_time=26, knockdown=True, lift=-20, air=(-26, -22), chip=8,
                                     wall_bounce=True)]},
    "last-round": {"animation": "last-round", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": -3000,
                   "superPause": 45,
                   "steps": [{"frame": 2, "velocity": [34, None]}, {"frame": 3, "velocity": [5, None]}, {"frame": 9, "velocity": [0, None]}],
                   "hits": [hit(3, 28, "light", -4, pause=(6, 8), hit_time=30, chip=3),
                            hit(4, 30, "medium", -4, pause=(6, 8), hit_time=30, chip=3),
                            hit(5, 30, "medium", -4, pause=(6, 8), hit_time=30, chip=3),
                            hit(6, 30, "medium", -4, pause=(6, 8), hit_time=30, chip=3),
                            hit(7, 32, "medium", -4, pause=(6, 8), hit_time=30, chip=3),
                            hit(8, 32, "medium", -4, pause=(6, 8), hit_time=30, chip=3),
                            hit(10, 130, "up", -20, pause=(20, 24), hit_time=30, knockdown=True, lift=-40, air=(-14, -40), chip=12)]},
    "lights-out": {"animation": "lights-out", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                   "steps": [{"frame": 2, "velocity": [18, None]}, {"frame": 4, "velocity": [0, None]}],
                   "finish": {"frame": 3, "effect": "burn", "range": 200}},
}
MOVES.update(throw_moves(damage=120))

SPECIALS = [
    # the Forge button fires whichever of these the meter can pay for, Heartfire first
    {"name": "Last Round", "move": "last-round", "power": 3000,
     "inputs": [{"command": "D, F, D, F, y", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "Knuckle Furnace", "move": "knuckle-furnace", "power": 1000,
     "inputs": [{"command": "D, F, y", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Body Shop", "move": "body-shop", "inputs": [{"command": "D, F, x", "time": 15}]},
    {"name": "Haymaker", "move": "haymaker", "inputs": [{"command": "D, B, y", "time": 15}]},
    {"name": "Ring Rust", "move": "ring-rust", "inputs": [{"command": "D, D, x", "time": 15}]},
    # only works in the "STRIKE WHILE IT'S HOT" window after winning the match
    {"name": "Lights Out", "move": "lights-out", "meltdown": True, "inputs": [{"command": "F, B, F, y", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

# tougher than Temper and quick on his feet going forward, slow going back, and a short jump
STATS = {
    "life": 1050, "power": 3000, "attack": 100, "defence": 100,
    "groundBack": 62, "groundFront": 68, "height": 232,
    "walkForward": 9.2, "walkBack": -7.6, "runForward": 19.6, "runBack": [-16, -13.6],
    "jumpUp": -31.2, "jumpForward": 9.4, "jumpBack": -9.4, "gravity": 1.76,
    "standFriction": 0.85, "crouchFriction": 0.82,
}


# Body Shop EX: down, down-forward, forward + LP + MP. Harder hooks, and the last one knocks them
# down and off the wall.
MOVES["body-shop-ex"] = enhanced_move(
    MOVES["body-shop"], damage=[34, 34, 60],
    last_hit={"knockdown": True, "wallBounce": True, "groundVelocity": [-30, -18], "airVelocity": [-26, -20],
              "pause": [14, 14], "chip": 8})
SPECIALS = insert_before(SPECIALS, "Body Shop", enhanced_special("Body Shop EX", "body-shop-ex", "D, F, x+y"))

# shown in the pause menu's move list
COMBOS = [
    {"name": "Body work", "steps": ["crouch-x", "Body Shop"], "note": "Low jab, then walk them down"},
    {"name": "Lead hook, haymaker", "steps": ["stand-a", "Haymaker"], "note": "Near the edge it bounces them back to you"},
    {"name": "Furnace", "steps": ["stand-y", "forge"], "note": "Needs 1 bar - press Forge as the cross lands"},
]


# every fighter has all six buttons standing, crouching and in the air - this fills in any the moves
# above don't cover, in their own stance
NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), BOX_A, speed=1.0, power=1.05)
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)
SPECIALS = special_order(SPECIALS)


def main():
    return write_fighter(
        "grind",
        {"name": "Grind", "displayName": "Grind",
         "profile": {
             "forgeName": "GRIND", "realName": "Dez Malloy", "style": "Brawling boxer",
             "bio": "Undefeated in the pits for nine years, then one fight against a Cindrex test subject took "
                    "everything: his title, his money, his name. He's in the Forge to prove he's still the best "
                    "fighter alive."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Grind - frames painted from their rig in art/fighters/grind (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/grind/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/grind/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)


if __name__ == "__main__":
    main()
