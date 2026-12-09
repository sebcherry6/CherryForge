"""
Makes Anvil's greybox: Abel Dane, a former foundry wrestler who lifts things for a living - mostly
people. Heavy grappler - two grabs that can't be broken, an armoured shoulder block, and a Heartfire
that's one long, very bad hug.

Same mannequin as Temper and as big as Kiln, in cast-iron grey with black gloves and an orange visor.
Run this again only to throw the folder away - it rewrites content/fighters/anvil completely.

    python tools/make_anvil_greybox.py
"""
from greybox import *

BODY = Body(
    thigh=90, shin=88, torso=128, neck=8, head=28, upper_arm=74, forearm=70,
    width={"torso": 88, "thigh": 46, "shin": 36, "upper": 40, "fore": 34, "fist": 25, "foot": 21},
    back=(40, 40, 44, 255), main=(72, 72, 78, 255), front=(102, 102, 110, 255),
    visor=(255, 154, 77, 255), fists=(30, 30, 32, 255))

# ---- poses --------------------------------------------------------------------------------
# a wrestler's stance: bent forward, arms out wide and low, ready to grab

ANVIL_A = pose(t=24, h=-14, fs=70, fe=50, bs=60, be=56, fh=30, fk=-36, bh=-26, bk=-22)
ANVIL_B = dict(ANVIL_A, t=26, fs=74, bs=64, fk=-40, bk=-26)

def anvil_walk(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return dict(ANVIL_A, t=24 + 2 * s, fh=18 * s + 8, fk=-24 - 18 * max(0, -c), bh=-18 * s - 8, bk=-24 - 18 * max(0, c))

REACH = pose(t=34, h=-8, fs=90, fe=10, bs=84, be=14, fh=36, fk=-24, bh=-34, bk=-8)
HUG = pose(t=8, h=-8, fs=70, fe=84, bs=64, be=88, fh=20, fk=-16, bh=-22, bk=-12)
PRESS_UP = pose(t=-20, h=-14, fs=176, fe=4, bs=170, be=8, fh=14, fk=-12, bh=-24, bk=-14)
PRESS_DOWN = pose(t=50, h=12, fs=80, fe=10, bs=74, be=12, fh=50, fk=-50, bh=-36, bk=-12)
# Hammerlock: steps through, wraps an arm and throws them over his hip behind him
HIP_TURN = pose(t=4, h=-10, fs=100, fe=60, bs=-20, be=80, fh=10, fk=-14, bh=-30, bk=-10)
HIP_THROW = pose(t=-30, h=-20, fs=-60, fe=30, bs=-80, be=20, fh=16, fk=-20, bh=-20, bk=-20)
# Shoulder Block
BLOCK_SET = pose(t=34, h=-14, fs=60, fe=110, bs=40, be=120, fh=34, fk=-34, bh=-30, bk=-16)
BLOCK = pose(t=46, h=-16, fs=56, fe=120, bs=30, be=120, fh=52, fk=-18, bh=-46, bk=-4)
HAMMER_UP = pose(t=-8, h=-6, fs=168, fe=24, bs=160, be=28, fh=16, fk=-12, bh=-22, bk=-10)
HAMMER = pose(t=34, h=10, fs=86, fe=6, bs=80, be=10, fh=36, fk=-18, bh=-34, bk=-6)

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    "stand": ([(ANVIL_A, 14, None), (mix(ANVIL_A, ANVIL_B, 0.5), 10, None), (ANVIL_B, 14, None), (mix(ANVIL_A, ANVIL_B, 0.5), 10, None)], 0),
    "walk-forward": (cycle(anvil_walk, 8, 7), 0),
    "walk-back": (cycle(lambda t: anvil_walk(1 - t), 8, 7), 0),

    # both grabs hold them for longer than the escape window before the throw - not that it helps
    "forge-press": ([(mix(ANVIL_A, REACH, 0.5), 5, None), (REACH, 5, None), (HUG, 16, None), (PRESS_UP, 14, None),
                     (PRESS_DOWN, 12, None), (mix(PRESS_DOWN, ANVIL_A, 0.5), 10, None), (ANVIL_A, 6, None)], 0),
    "hammerlock": ([(mix(ANVIL_A, REACH, 0.5), 4, None), (REACH, 5, None), (HIP_TURN, 16, None), (HIP_THROW, 12, None),
                    (mix(HIP_THROW, ANVIL_A, 0.5), 10, None), (ANVIL_A, 6, None)], 0),
    "shoulder-block": ([(BLOCK_SET, 8, None), (mix(BLOCK_SET, BLOCK, 0.5), 4, None), (BLOCK, 8, "f_fist"),
                        (dict(BLOCK, t=42), 12, None), (mix(BLOCK, ANVIL_A, 0.5), 8, None)], 0),
    "strike-the-anvil": ([(dict(ANVIL_A, h=-16), 6, None), (HAMMER_UP, 10, None), (HAMMER, 6, "f_fist"), (HAMMER_UP, 6, None),
                          (HAMMER, 8, "f_fist"), (dict(HAMMER, t=40), 14, None), (ANVIL_A, 8, None)], 0),
    "final-weld": ([(dict(ANVIL_A, h=-16), 10, None), (REACH, 8, None), (HUG, 20, None), (PRESS_UP, 10, None),
                    (PRESS_DOWN, 8, None), (PRESS_UP, 10, None), (PRESS_DOWN, 16, None), (mix(PRESS_DOWN, ANVIL_A, 0.5), 12, None),
                    (ANVIL_A, 8, None)], 0),
    # the Meltdown: lifts them overhead and brings them down so hard they break
    "cast-iron": ([(REACH, 12, None), (PRESS_UP, 14, "f_fist"), (PRESS_DOWN, 6, "f_fist"), (dict(PRESS_DOWN, t=54), 56, "f_fist"),
                   (mix(PRESS_DOWN, ANVIL_A, 0.4), 10, None), (ANVIL_A, 20, None)], 0),
})

STAND = {"stance": "stand", "physics": "stand", "velocity": [0, 0]}

MOVES = {
    "taunt": {"animation": "taunt", **STAND},
    # Forge Press: lifts them overhead and slams them - can't be broken
    "forge-press": {"animation": "forge-press", **STAND, "power": 80,
                    "steps": [{"frame": 2, "velocity": [8, None]}, {"frame": 3, "velocity": [0, None]}],
                    "grab": command_grab(2, 190, velocity=(-14, -26), range=280)},
    # Hammerlock: throws them over his hip to land behind him - can't be broken
    "hammerlock": {"animation": "hammerlock", **STAND, "power": 80,
                   "steps": [{"frame": 2, "velocity": [8, None]}, {"frame": 3, "velocity": [0, None]}],
                   "grab": command_grab(2, 150, velocity=(-20, -30), range=270, behind=True)},
    # Shoulder Block: short, armoured, knocks them flat
    "shoulder-block": {"animation": "shoulder-block", **STAND, "power": 60, "armour": armour(1, 3),
                       "steps": [{"frame": 2, "velocity": [20, None]}, {"frame": 4, "velocity": [2, None]}],
                       "hits": [hit(3, 84, "hard", -28, pause=(14, 16), hit_time=22, knockdown=True, lift=-16, air=(-22, -18), chip=8)]},
    "strike-the-anvil": {"animation": "strike-the-anvil", **STAND, "power": -1000, "superPause": 20,
                         "armour": armour(1, 5, hits=2),
                         "steps": [{"frame": 3, "velocity": [10, None]}, {"frame": 4, "velocity": [0, None]}],
                         "hits": [hit(3, 70, "hard", -8, pause=(12, 14), hit_time=28, chip=6),
                                  hit(5, 120, "hard", -36, pause=(16, 18), hit_time=28, knockdown=True, lift=-20, air=(-30, -22),
                                      chip=10, wall_bounce=True)]},
    # Final Weld: the Heartfire is a grab - up close, and nothing gets you out of it
    "final-weld": {"animation": "final-weld", **STAND, "power": -3000, "superPause": 45,
                   "steps": [{"frame": 2, "velocity": [22, None]}, {"frame": 3, "velocity": [0, None]}],
                   "grab": command_grab(2, 360, velocity=(-18, -34), range=320)},
    "cast-iron": {"animation": "cast-iron", **STAND, "finish": {"frame": 3, "effect": "shatter", "range": 170}},
}
MOVES.update(throw_moves(damage=140))

NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), ANVIL_A, speed=1.2, power=1.15)
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)

SPECIALS = [
    {"name": "Final Weld", "move": "final-weld", "power": 3000, "note": "A grab - up close, can't be escaped",
     "inputs": [{"command": "D, F, D, F, a", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "Strike the Anvil", "move": "strike-the-anvil", "power": 1000, "note": "Armoured - walks through two hits",
     "inputs": [{"command": "D, B, y", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Forge Press", "move": "forge-press", "note": "Command grab - lifts and slams, can't be escaped",
     "inputs": [{"command": "D, F, z", "time": 15}]},
    {"name": "Hammerlock", "move": "hammerlock", "note": "Command grab - throws them behind him, can't be escaped",
     "inputs": [{"command": "D, B, a", "time": 15}]},
    {"name": "Shoulder Block", "move": "shoulder-block", "note": "Armoured - takes a hit and keeps going",
     "inputs": [{"command": "D, D, y", "time": 15}]},
    {"name": "Cast Iron", "move": "cast-iron", "meltdown": True, "inputs": [{"command": "F, B, F, z", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

# the most life in the Forge and the slowest feet
STATS = {
    "life": 1250, "power": 3000, "attack": 100, "defence": 105,
    "groundBack": 76, "groundFront": 80, "height": 240,
    "walkForward": 6.4, "walkBack": -5.2, "runForward": 13.6, "runBack": [-11.2, -10],
    "jumpUp": -28, "jumpForward": 7.2, "jumpBack": -7.2, "gravity": 1.84,
    "standFriction": 0.8, "crouchFriction": 0.78,
}

# Shoulder Block EX: down, down + LP + MP. Soaks up two hits and bounces them off the wall.
MOVES["shoulder-block-ex"] = enhanced_move(
    MOVES["shoulder-block"], damage=[112],
    changes={"armour": armour(1, 3, hits=2),
             "steps": [{"frame": 2, "velocity": [26, None]}, {"frame": 4, "velocity": [2, None]}]},
    last_hit={"wallBounce": True, "pause": [16, 18], "chip": 12})
SPECIALS = special_order(insert_before(SPECIALS, "Shoulder Block", dict(
    enhanced_special("Shoulder Block EX", "shoulder-block-ex", "D, D, x+y"), note="Two buttons - soaks up two hits, off the wall")))

COMBOS = [
    {"name": "Punch, shoulder", "steps": ["stand-y", "Shoulder Block"], "note": "Cancel the punch into the charge"},
    {"name": "Low punch, block", "steps": ["crouch-x", "Shoulder Block"], "note": "Low, then the charge knocks them flat"},
    {"name": "Strike the anvil", "steps": ["stand-y", "forge"], "note": "Needs 1 bar - press Forge as the punch lands"},
]


def main():
    write_fighter(
        "anvil",
        {"name": "Anvil", "displayName": "Anvil",
         "profile": {
             "forgeName": "ANVIL", "realName": "Abel Dane", "style": "Heavy grappler",
             "bio": "The foundry wrestling champion three years running, back when the foundry had a team. Cindrex "
                    "closed it and kept the trophies. He's in the Forge for the wish, and he hasn't told anyone what "
                    "he's going to use it for."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Anvil - frames painted from their rig in art/fighters/anvil (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/anvil/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/anvil/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)


if __name__ == "__main__":
    main()
