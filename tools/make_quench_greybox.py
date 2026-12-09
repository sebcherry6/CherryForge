"""
Makes Quench's greybox: Silvan Roth, a kickboxer who waits for you to commit and then makes you pay.
Counter kickboxing - a push kick, a counter stance that turns into a spinning kick, a rising heel.

Same mannequin as Temper, long in the leg, in cold steel blue with an ice-white visor.
Run this again only to throw the folder away - it rewrites content/fighters/quench completely.

    python tools/make_quench_greybox.py
"""
from greybox import *

BODY = Body(
    thigh=92, shin=92, torso=104, head=24, upper_arm=62, forearm=60,
    width={"torso": 44, "thigh": 28, "shin": 22, "upper": 22, "fore": 19, "fist": 15, "foot": 14},
    back=(30, 44, 52, 255), main=(46, 70, 82, 255), front=(70, 100, 114, 255),
    visor=(190, 240, 255, 255))

# ---- poses --------------------------------------------------------------------------------
# tall and upright, hands high by the face, weight on the back leg ready to kick

QUENCH_A = pose(t=2, h=4, fs=60, fe=118, bs=52, be=124, fh=16, fk=-10, bh=-18, bk=-8)
QUENCH_B = dict(QUENCH_A, t=4, fh=20, fk=-16, bk=-14)

def quench_walk(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return dict(QUENCH_A, t=4 + s, fh=20 * s, fk=-10 - 24 * max(0, -c), bh=-20 * s, bk=-10 - 24 * max(0, c))

TEEP_LIFT = pose(t=-6, h=4, fs=58, fe=118, bs=50, be=124, fh=80, fk=-110, bh=-12, bk=-6)
TEEP = pose(t=-16, h=6, fs=56, fe=116, bs=48, be=120, fh=94, fk=0, bh=-8, bk=-2)
BODY_KICK_WIND = pose(t=-6, h=2, fs=60, fe=118, bs=40, be=110, fh=-6, fk=-10, bh=50, bk=-90)
BODY_KICK = pose(t=-24, h=8, fs=60, fe=110, bs=30, be=100, fh=-4, fk=-6, bh=96, bk=-4)
# Cold Snap: hands low, daring them - then a spinning back kick
DARE = pose(t=-4, h=-6, fs=20, fe=40, bs=14, be=46, fh=18, fk=-18, bh=-20, bk=-12)
SPIN_WIND = pose(t=20, h=10, fs=40, fe=100, bs=30, be=110, fh=10, fk=-20, bh=40, bk=-110)
SPIN_KICK = pose(t=-30, h=14, fs=30, fe=90, bs=20, be=90, fh=-6, fk=-4, bh=116, bk=-2)
# Rising Heel: the kicking leg goes straight up past their chin
HEEL_DIP = dict(CROUCH, t=20, fs=60, fe=118, bs=52, be=124)
HEEL = pose(t=-26, h=10, fs=60, fe=110, bs=40, be=110, fh=168, fk=-2, bh=-14, bk=-4)

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    "stand": ([(QUENCH_A, 10, None), (mix(QUENCH_A, QUENCH_B, 0.5), 8, None), (QUENCH_B, 10, None), (mix(QUENCH_A, QUENCH_B, 0.5), 8, None)], 0),
    "walk-forward": (cycle(quench_walk, 8, 5), 0),
    "walk-back": (cycle(lambda t: quench_walk(1 - t), 8, 5), 0),
    "body-kick": ([(BODY_KICK_WIND, 4, None), (BODY_KICK, 5, "b_foot"), (mix(BODY_KICK, QUENCH_A, 0.4), 7, None), (QUENCH_A, 4, None)], 0),

    "steam-kick": ([(TEEP_LIFT, 6, None), (mix(TEEP_LIFT, TEEP, 0.5), 2, None), (TEEP, 6, "f_foot"), (TEEP_LIFT, 8, None),
                    (QUENCH_A, 5, None)], 0),
    "cold-snap": ([(mix(QUENCH_A, DARE, 0.5), 3, None), (DARE, 20, None), (mix(DARE, QUENCH_A, 0.5), 10, None)], 0),
    "cold-snap-kick": ([(SPIN_WIND, 3, None), (SPIN_KICK, 6, "b_foot"), (mix(SPIN_KICK, QUENCH_A, 0.4), 10, None), (QUENCH_A, 5, None)], 0),
    "rising-heel": ([(HEEL_DIP, 4, None), (mix(HEEL_DIP, HEEL, 0.5), 2, "f_foot"), (HEEL, 7, "f_foot"),
                     (mix(HEEL, QUENCH_A, 0.5), 10, None), (QUENCH_A, 6, None)], 0),
    "flash-freeze": ([(dict(QUENCH_A, h=-12), 6, None), (TEEP, 3, "f_foot"), (BODY_KICK_WIND, 2, None), (BODY_KICK, 3, "b_foot"),
                      (TEEP_LIFT, 2, None), (TEEP, 3, "f_foot"), (BODY_KICK, 3, "b_foot"), (SPIN_WIND, 4, None),
                      (SPIN_KICK, 6, "b_foot"), (mix(SPIN_KICK, QUENCH_A, 0.4), 12, None), (QUENCH_A, 5, None)], 0),
    "hard-water": ([(dict(QUENCH_A, h=-12), 10, None), (TEEP_LIFT, 4, None), (TEEP, 4, "f_foot"),
                    (BODY_KICK, 3, "b_foot"), (TEEP, 3, "f_foot"), (BODY_KICK, 3, "b_foot"), (TEEP, 3, "f_foot"),
                    (HEEL_DIP, 6, None), (HEEL, 8, "f_foot"), (dict(HEEL, h=16), 18, None), (QUENCH_A, 8, None)], 0),
    # the Meltdown: one kick to the head, then they freeze solid and break
    "quenched": ([(BODY_KICK_WIND, 14, None), (dict(BODY_KICK, bh=120), 8, "b_foot"), (dict(BODY_KICK, bh=124, t=-28), 6, "b_foot"),
                  (dict(BODY_KICK, bh=124, t=-28), 56, "b_foot"), (mix(BODY_KICK, QUENCH_A, 0.4), 10, None), (QUENCH_A, 20, None)], 0),
})

STAND = {"stance": "stand", "physics": "stand", "velocity": [0, 0]}

MOVES = {
    "taunt": {"animation": "taunt", **STAND},
    # Steam Kick: a push kick that drives forward and shoves them across the screen
    "steam-kick": {"animation": "steam-kick", **STAND, "power": 50,
                   "steps": [{"frame": 2, "velocity": [18, None]}, {"frame": 4, "velocity": [2, None]}],
                   "hits": [hit(3, 66, "hard", -40, pause=(10, 12), hit_time=18, slide=16, chip=6)]},
    # Cold Snap: get hit while he's daring you and he answers with a spinning back kick
    "cold-snap": {"animation": "cold-snap", **STAND, "counter": {"frames": [2, 2], "move": "cold-snap-kick"}},
    "cold-snap-kick": {"animation": "cold-snap-kick", **STAND, "steps": [{"frame": 1, "velocity": [12, None]}],
                       "hits": [hit(2, 86, "hard", -30, pause=(14, 16), hit_time=22, knockdown=True, lift=-22, air=(-18, -24))]},
    # Rising Heel: anti-air
    "rising-heel": {"animation": "rising-heel", **STAND, "power": 50,
                    "hits": [hit(2, 74, "up", -10, pause=(12, 14), hit_time=22, knockdown=True, lift=-40, air=(-10, -36), chip=6)]},
    "flash-freeze": {"animation": "flash-freeze", **STAND, "power": -1000, "superPause": 20,
                     "steps": [{"frame": 2, "velocity": [14, None]}, {"frame": 6, "velocity": [8, None]},
                               {"frame": 9, "velocity": [0, None]}],
                     "hits": [hit(2, 28, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                              hit(4, 28, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                              hit(6, 28, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                              hit(7, 28, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                              hit(9, 86, "hard", -34, pause=(14, 16), hit_time=26, knockdown=True, lift=-22, air=(-28, -22), chip=8)]},
    "hard-water": {"animation": "hard-water", **STAND, "power": -3000, "superPause": 45,
                   "steps": [{"frame": 2, "velocity": [36, None]}, {"frame": 3, "velocity": [6, None]},
                             {"frame": 8, "velocity": [0, None]}],
                   "hits": [hit(3, 40, "medium", -4, pause=(6, 8), hit_time=30, chip=4),
                            hit(4, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(5, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(6, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(7, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(9, 140, "up", -14, pause=(20, 24), hit_time=30, knockdown=True, lift=-42, air=(-12, -42), chip=12)]},
    "quenched": {"animation": "quenched", **STAND, "finish": {"frame": 3, "effect": "shatter", "range": 200}},
}
MOVES.update(throw_moves(damage=100))

# a kickboxer: his medium kick is the round body kick
OWN_NORMALS = {
    "stand-b": ("body-kick", ANIMATIONS["body-kick"][0],
                dict(STAND, hits=[hit(2, 50, "medium", -26, pause=(10, 10), hit_time=15, slide=10)])),
}
NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), QUENCH_A, own=OWN_NORMALS)
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)

SPECIALS = [
    {"name": "Hard Water", "move": "hard-water", "power": 3000,
     "inputs": [{"command": "D, F, D, F, c", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "Flash Freeze", "move": "flash-freeze", "power": 1000,
     "inputs": [{"command": "D, B, a", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Steam Kick", "move": "steam-kick", "note": "Push kick - drives them back across the screen",
     "inputs": [{"command": "D, F, a", "time": 15}]},
    {"name": "Cold Snap", "move": "cold-snap", "note": "Counter - get hit while he dares you and he spins and kicks",
     "inputs": [{"command": "D, B, b", "time": 15}]},
    {"name": "Rising Heel", "move": "rising-heel", "note": "Kick straight up - knocks jumpers down",
     "inputs": [{"command": "D, D, c", "time": 15}]},
    {"name": "Quenched", "move": "quenched", "meltdown": True, "inputs": [{"command": "F, B, F, c", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

STATS = {
    "life": 960, "power": 3000, "attack": 100, "defence": 100,
    "groundBack": 56, "groundFront": 60, "height": 244,
    "walkForward": 10, "walkBack": -9.2, "runForward": 20, "runBack": [-18.4, -15.6],
    "jumpUp": -34.4, "jumpForward": 10.4, "jumpBack": -10.4, "gravity": 1.76,
    "standFriction": 0.85, "crouchFriction": 0.82,
}

# Steam Kick EX: down, forward + LK + MK. Harder, and it knocks them down off the wall.
MOVES["steam-kick-ex"] = enhanced_move(
    MOVES["steam-kick"], damage=[96],
    last_hit={"knockdown": True, "wallBounce": True, "groundVelocity": [-34, -20], "airVelocity": [-28, -22],
              "pause": [14, 16], "chip": 10})
SPECIALS = special_order(insert_before(SPECIALS, "Steam Kick", enhanced_special("Steam Kick EX", "steam-kick-ex", "D, F, a+b")))

COMBOS = [
    {"name": "Jab, push kick", "steps": ["stand-x", "Steam Kick"], "note": "Cancel the jab as it lands"},
    {"name": "Low kick, push kick", "steps": ["crouch-b", "Steam Kick"], "note": "Low first, then shove them away"},
    {"name": "Flash freeze", "steps": ["stand-b", "forge"], "note": "Needs 1 bar - press Forge as the body kick lands"},
]


def main():
    write_fighter(
        "quench",
        {"name": "Quench", "displayName": "Quench",
         "profile": {
             "forgeName": "QUENCH", "realName": "Silvan Roth", "style": "Counter kickboxing",
             "bio": "A kickboxing champion who never threw the first strike. Cindrex paid him to lose one fight; he "
                    "didn't, and his trainer disappeared the next morning. He's in the Forge to find out where they "
                    "took him."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Quench - frames painted from their rig in art/fighters/quench (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/quench/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/quench/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)


if __name__ == "__main__":
    main()
