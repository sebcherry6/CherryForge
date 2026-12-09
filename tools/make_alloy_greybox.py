"""
Makes Alloy's greybox: Maren Holt, a cage fighter who's good at everything and great at taking you
down. Mixed martial arts - a takedown, a leaping punch from range, and leg kicks.

Same mannequin as Temper, compact and square, in worn bronze with red gloves and a gold visor.
Run this again only to throw the folder away - it rewrites content/fighters/alloy completely.

    python tools/make_alloy_greybox.py
"""
from greybox import *

BODY = Body(
    thigh=84, shin=84, torso=106, head=24, upper_arm=62, forearm=60,
    width={"torso": 50, "thigh": 32, "shin": 25, "upper": 25, "fore": 22, "fist": 17, "foot": 14},
    back=(54, 44, 34, 255), main=(96, 78, 58, 255), front=(128, 106, 80, 255),
    visor=(255, 214, 120, 255), fists=(176, 56, 48, 255))

# ---- poses --------------------------------------------------------------------------------
# low and wide, hands open, ready to strike or shoot in for the legs

ALLOY_A = pose(t=16, h=-2, fs=56, fe=104, bs=46, be=114, fh=26, fk=-32, bh=-26, bk=-20)
ALLOY_B = dict(ALLOY_A, t=18, fk=-38, bk=-26)

def alloy_walk(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return dict(ALLOY_A, t=18 + s, fh=26 * s + 4, fk=-20 - 26 * max(0, -c), bh=-24 * s - 4, bk=-20 - 26 * max(0, c))

# Double Leg: drops under and drives through the hips
SHOOT = pose(t=60, h=-20, fs=70, fe=40, bs=64, be=44, fh=70, fk=-90, bh=-30, bk=-70)
LIFT = pose(t=20, h=-10, fs=100, fe=70, bs=96, be=74, fh=30, fk=-40, bh=-30, bk=-20)
SLAM = pose(t=64, h=10, fs=80, fe=20, bs=76, be=24, fh=80, fk=-100, bh=-20, bk=-80)
# Superman Punch: a hop off the back foot, the punch thrown in the air
SUPER_HOP = pose(t=10, h=0, fs=40, fe=100, bs=20, be=120, fh=60, fk=-40, bh=-50, bk=-20)
SUPER_PUNCH = pose(t=26, h=6, fs=30, fe=100, bs=110, be=-4, fh=40, fk=-30, bh=-60, bk=-10)
# Leg Kick: a chopping shin into the thigh
LEG_KICK_WIND = pose(t=8, h=0, fs=60, fe=110, bs=40, be=110, fh=10, fk=-20, bh=30, bk=-60)
LEG_KICK = pose(t=-12, h=6, fs=60, fe=100, bs=30, be=100, fh=-4, fk=-8, bh=60, bk=-6)

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    "stand": ([(ALLOY_A, 10, None), (mix(ALLOY_A, ALLOY_B, 0.5), 8, None), (ALLOY_B, 10, None), (mix(ALLOY_A, ALLOY_B, 0.5), 8, None)], 0),
    "walk-forward": (cycle(alloy_walk, 8, 5), 0),
    "walk-back": (cycle(lambda t: alloy_walk(1 - t), 8, 5), 0),

    "double-leg": ([(mix(ALLOY_A, SHOOT, 0.5), 3, None), (SHOOT, 5, None), (dict(SHOOT, t=54), 16, None), (LIFT, 8, None),
                    (SLAM, 12, None), (mix(SLAM, ALLOY_A, 0.5), 10, None), (ALLOY_A, 6, None)], 0),
    "superman-punch": ([(SUPER_HOP, 6, None), (dict(SUPER_HOP, t=16), 6, None), (SUPER_PUNCH, 8, "b_fist"),
                        (dict(SUPER_PUNCH, t=22), -1, None)], 0),
    "leg-kick": ([(LEG_KICK_WIND, 4, None), (LEG_KICK, 5, "b_foot"), (mix(LEG_KICK, ALLOY_A, 0.4), 8, None), (ALLOY_A, 4, None)], 0),
    "ground-game": ([(dict(ALLOY_A, h=-12), 6, None), (JAB_OUT, 3, "f_fist"), (STRAIGHT_OUT, 3, "b_fist"), (LEG_KICK_WIND, 3, None),
                     (LEG_KICK, 4, "b_foot"), (JAB_OUT, 3, "f_fist"), (UPPER_WIND, 4, None), (UPPER_OUT, 6, "f_fist"),
                     (mix(UPPER_OUT, ALLOY_A, 0.5), 12, None), (ALLOY_A, 5, None)], 0),
    "title-shot": ([(dict(ALLOY_A, h=-12), 10, None), (SUPER_HOP, 4, None), (SUPER_PUNCH, 4, "b_fist"),
                    (JAB_OUT, 3, "f_fist"), (STRAIGHT_OUT, 3, "b_fist"), (LEG_KICK, 3, "b_foot"), (JAB_OUT, 3, "f_fist"),
                    (STRAIGHT_OUT, 3, "b_fist"), (UPPER_WIND, 6, None), (UPPER_OUT, 8, "f_fist"), (dict(UPPER_OUT, h=20), 18, None),
                    (ALLOY_A, 8, None)], 0),
    # the Meltdown: a choke that doesn't let go until there's nothing left to hold
    "tap-out": ([(SHOOT, 12, None), (LIFT, 14, "f_fist"), (dict(LIFT, t=16), 6, "f_fist"), (dict(LIFT, t=12, h=-14), 56, "f_fist"),
                 (mix(LIFT, ALLOY_A, 0.4), 10, None), (ALLOY_A, 20, None)], 0),
})

STAND = {"stance": "stand", "physics": "stand", "velocity": [0, 0]}

MOVES = {
    "taunt": {"animation": "taunt", **STAND},
    # Double Leg: a takedown - grabs from further than a throw, but it can be broken like one
    "double-leg": {"animation": "double-leg", **STAND, "power": 80,
                   "steps": [{"frame": 2, "velocity": [14, None]}, {"frame": 3, "velocity": [0, None]}],
                   "grab": {"frame": 2, "range": 300, "damage": 150, "velocity": [-10, -20], "behind": False}},
    # Superman Punch: hops in and punches down from above - has to be blocked standing
    "superman-punch": {"animation": "superman-punch", "stance": "stand", "physics": "air", "velocity": [0, 0], "power": 50,
                       "steps": [{"frame": 2, "velocity": [16, -18]}],
                       "hits": [hit(3, 72, "hard", -24, guard="HA", pause=(12, 12), hit_time=18, slide=12, chip=6)]},
    # Leg Kick: low, and it hurts
    "leg-kick": {"animation": "leg-kick", **STAND, "power": 50,
                 "hits": [hit(2, 56, "hard", -14, guard="L", height="low", pause=(10, 10), hit_time=18, chip=5)]},
    "ground-game": {"animation": "ground-game", **STAND, "power": -1000, "superPause": 20,
                    "steps": [{"frame": 2, "velocity": [14, None]}, {"frame": 6, "velocity": [6, None]},
                              {"frame": 8, "velocity": [0, None]}],
                    "hits": [hit(2, 28, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                             hit(3, 28, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                             hit(5, 30, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                             hit(6, 28, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                             hit(8, 84, "up", -12, pause=(14, 16), hit_time=26, knockdown=True, lift=-38, air=(-12, -36), chip=8)]},
    "title-shot": {"animation": "title-shot", **STAND, "power": -3000, "superPause": 45,
                   "steps": [{"frame": 2, "velocity": [36, None]}, {"frame": 4, "velocity": [6, None]},
                             {"frame": 9, "velocity": [0, None]}],
                   "hits": [hit(3, 40, "medium", -4, pause=(6, 8), hit_time=30, chip=4),
                            hit(4, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(5, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(6, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(7, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(8, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(10, 140, "up", -14, pause=(20, 24), hit_time=30, knockdown=True, lift=-42, air=(-12, -42), chip=12)]},
    "tap-out": {"animation": "tap-out", **STAND, "finish": {"frame": 3, "effect": "burn", "range": 160}},
}
MOVES.update(throw_moves(damage=115))

NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), ALLOY_A)
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)

SPECIALS = [
    {"name": "Title Shot", "move": "title-shot", "power": 3000,
     "inputs": [{"command": "D, F, D, F, y", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "Ground Game", "move": "ground-game", "power": 1000,
     "inputs": [{"command": "D, B, x", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Double Leg", "move": "double-leg", "note": "Takedown - reaches further than a throw, can be broken like one",
     "inputs": [{"command": "D, F, a", "time": 15}]},
    {"name": "Leg Kick", "move": "leg-kick", "note": "Low chopping kick",
     "inputs": [{"command": "D, B, b", "time": 15}]},
    {"name": "Superman Punch", "move": "superman-punch", "note": "Hops in and punches down - only blocks standing",
     "inputs": [{"command": "D, D, z", "time": 15}]},
    {"name": "Tap Out", "move": "tap-out", "meltdown": True, "inputs": [{"command": "F, B, F, a", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

STATS = {
    "life": 1000, "power": 3000, "attack": 100, "defence": 100,
    "groundBack": 60, "groundFront": 64, "height": 232,
    "walkForward": 9.6, "walkBack": -8.8, "runForward": 19.2, "runBack": [-18, -15.2],
    "jumpUp": -33.2, "jumpForward": 10, "jumpBack": -10.2, "gravity": 1.76,
    "standFriction": 0.85, "crouchFriction": 0.82,
}

# Superman Punch EX: down, down + MP + HP. Further, harder, and it knocks them down off the wall.
MOVES["superman-punch-ex"] = enhanced_move(
    MOVES["superman-punch"], damage=[100],
    changes={"steps": [{"frame": 2, "velocity": [20, -18]}]},
    last_hit={"knockdown": True, "wallBounce": True, "groundVelocity": [-30, -20], "airVelocity": [-28, -22],
              "pause": [14, 16], "chip": 10})
SPECIALS = special_order(insert_before(SPECIALS, "Superman Punch",
                                       enhanced_special("Superman Punch EX", "superman-punch-ex", "D, D, y+z")))

COMBOS = [
    {"name": "Jab, leg kick", "steps": ["stand-x", "Leg Kick"], "note": "High then low - cancel the jab as it lands"},
    {"name": "Low kick, superman", "steps": ["crouch-b", "Superman Punch"], "note": "Low, then over the top"},
    {"name": "Ground game", "steps": ["stand-y", "forge"], "note": "Needs 1 bar - press Forge as the punch lands"},
]


def main():
    write_fighter(
        "alloy",
        {"name": "Alloy", "displayName": "Alloy",
         "profile": {
             "forgeName": "ALLOY", "realName": "Maren Holt", "style": "Mixed martial arts",
             "bio": "Undefeated in Caldera's cage league until the league became a Cindrex sponsorship. She was "
                    "told to sign or retire. She tore up both contracts, and now she's in the Forge to win the wish "
                    "and buy the league back."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Alloy - frames painted from their rig in art/fighters/alloy (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/alloy/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/alloy/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)


if __name__ == "__main__":
    main()
