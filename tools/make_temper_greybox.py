"""
Makes Temper's greybox: a playable stand-in with simple placeholder frames.

Every frame is a posed mannequin drawn at Temper's real size (1280x960 drawing size, about 340 px tall),
with the animation name and frame number printed on it. Hurt boxes are worked out from the body and
hit boxes from the fist or foot that's attacking, so he plays properly straight away.

He has a painted rig (art/fighters/temper), so his frames are drawn from body parts rather than the
mannequin - see tools/rig.py. To change how he looks, edit the parts and run tools/bake_fighter.py temper.
Run this again only if you want to throw your fighter.json away - it rewrites content/fighters/temper
completely (and forgets any hitboxes tuned in the editor).

    python tools/make_temper_greybox.py
"""
from greybox import *

BODY = Body()

# Temper's own animations on top of the standard set every fighter has
ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    # the Meltdown: fist heats up, drives through, holds while the opponent cools and cracks, then pulls out
    "tempered": ([(PALM_WIND, 10, None), (dict(PALM_WIND, fs=10, fe=140), 16, "f_fist"), (THRUST, 6, "f_fist"),
                  (dict(THRUST, t=36, h=4), 50, "f_fist"), (mix(THRUST, STAND_A, 0.4), 10, None), (STAND_A, 20, None)], 0),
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
})

# ---- moves --------------------------------------------------------------------------------
# numbers are at the 1280x960 drawing size: 4x the classic 320x240 values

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
    # the sweep is on heavy kick; light kick gets the standard quick low kick below
    "crouch-c": {"animation": "sweep", "stance": "crouch", "physics": "crouch", "velocity": [0, 0],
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
MOVES.update(throw_moves(damage=110))

SPECIALS = [
    # the Forge button fires whichever of these the meter can pay for, Heartfire first
    {"name": "Protocol Breach", "move": "protocol-breach", "power": 3000,
     "inputs": [{"command": "D, F, D, F, x", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "White Heat", "move": "white-heat", "power": 1000,
     "inputs": [{"command": "D, B, x", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Breaker", "move": "breaker", "inputs": [{"command": "D, F, x", "time": 15}]},
    {"name": "Redline", "move": "redline", "inputs": [{"command": "D, B, y", "time": 15}]},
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


# Breaker EX: down, down-forward, forward + LP + MP. Hits harder, lunges further and wall-bounces.
MOVES["breaker-ex"] = enhanced_move(
    MOVES["breaker"], damage=[125],
    changes={"steps": [{"frame": 2, "velocity": [32, None]}, {"frame": 4, "velocity": [4, None]}]},
    last_hit={"wallBounce": True, "pause": [14, 16], "chip": 12})
SPECIALS = insert_before(SPECIALS, "Breaker", enhanced_special("Breaker EX", "breaker-ex", "D, F, x+y"))

# shown in the pause menu's move list
COMBOS = [
    {"name": "Low into palm", "steps": ["crouch-a", "Breaker"], "note": "Cancel the low kick into Breaker as it hits"},
    {"name": "Jab, palm", "steps": ["stand-x", "Breaker"], "note": "Quick and safe up close"},
    {"name": "White heat", "steps": ["stand-y", "forge"], "note": "Needs 1 bar - press Forge as the punch lands"},
]


# every fighter has all six buttons standing, crouching and in the air - this fills in any the moves
# above don't cover, in their own stance
NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), STAND_A, speed=1.0, power=1.0)
NEW_MOVES["crouch-c"] = MOVES["crouch-c"]  # the sweep moved here from light kick
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)
SPECIALS = special_order(SPECIALS)


def main():
    return write_fighter(
        "temper",
        {"name": "Temper", "displayName": "Temper",
         "profile": {
             "forgeName": "TEMPER", "realName": "Kade Vorhal", "style": "Balanced martial arts",
             "bio": "Former Cindrex security officer. He saw what the Forge Protocol does to the people it tests, "
                    "walked out, and came back as a fighter. He's in the Forge to reach the Heart and destroy it."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Temper - frames painted from his rig in art/fighters/temper (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/temper/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/temper/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)


if __name__ == "__main__":
    main()
