"""
Makes the Cindrex Enforcer's greybox - the armoured security troops of the story's gauntlets.

Same mannequin as Temper but bulkier, in Cindrex slate grey with a red visor and a baton.
He's an NPC: he fights in The Protocol but isn't on the character select screen.

    python tools/make_enforcer_greybox.py
"""
from greybox import *

BODY = Body(
    torso=106, upper_arm=64, forearm=62,
    width={"torso": 56, "thigh": 34, "shin": 27, "upper": 28, "fore": 23, "fist": 16, "foot": 16},
    back=(36, 40, 48, 255), main=(58, 64, 76, 255), front=(84, 92, 106, 255),
    visor=(227, 50, 85, 255), weapon=74)

# baton swings
BATON_JAB = pose(t=14, h=4, fs=86, fe=-6, bs=30, be=110, fh=22, fk=-14, bh=-22, bk=-6)
BATON_UP = pose(t=-6, h=-4, fs=168, fe=20, bs=20, be=110, fh=16, fk=-12, bh=-22, bk=-8)
BATON_DOWN = pose(t=26, h=8, fs=70, fe=10, bs=20, be=110, fh=30, fk=-16, bh=-30, bk=-6)
BUTT_WIND = pose(t=-4, h=0, fs=40, fe=130, bs=10, be=130, fh=14, fk=-14, bh=-20, bk=-10)
BUTT_UP = pose(t=-12, h=10, fs=150, fe=30, bs=40, be=100, fh=10, fk=-4, bh=-26, bk=-4)

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    "baton-jab": ([(mix(STAND_A, BATON_JAB, 0.4), 3, None), (BATON_JAB, 4, "f_fist"), (mix(STAND_A, BATON_JAB, 0.5), 5, None), (STAND_A, 4, None)], 0),
    "baton-swing": ([(mix(STAND_A, BATON_UP, 0.5), 4, None), (BATON_UP, 5, None), (BATON_DOWN, 5, "f_fist"),
                     (mix(BATON_DOWN, STAND_A, 0.4), 8, None), (STAND_A, 5, None)], 0),
    "front-kick": ([(KICK_LIFT, 5, None), (KICK_OUT, 5, "f_foot"), (KICK_LIFT, 6, None), (STAND_A, 4, None)], 0),
    "low-poke": ([(mix(CROUCH, CROUCH_JAB, 0.4), 3, None), (dict(CROUCH_JAB, fe=-4), 5, "f_fist"), (CROUCH, 6, None)], 0),
    "butt-strike": ([(BUTT_WIND, 7, None), (BUTT_UP, 5, "f_fist"), (mix(BUTT_UP, STAND_A, 0.5), 10, None), (STAND_A, 6, None)], 0),
})

MOVES = {
    "stand-x": {"animation": "baton-jab", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 30, "light", -18)]},
    "stand-y": {"animation": "baton-swing", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(3, 50, "medium", -22, pause=(10, 10), hit_time=15, slide=10)]},
    "stand-a": {"animation": "front-kick", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 35, "medium", -22, hit_time=14)]},
    "stand-b": {"animation": "butt-strike", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 55, "up", -12, pause=(12, 12), hit_time=20, knockdown=True, lift=-34, air=(-10, -30))]},
    "crouch-x": {"animation": "low-poke", "stance": "crouch", "physics": "crouch", "velocity": [0, 0],
                 "hits": [hit(2, 25, "light", -14, guard="L", height="low")]},
    "taunt": {"animation": "taunt", "stance": "stand", "physics": "stand", "velocity": [0, 0]},
}
MOVES.update(throw_moves(damage=80))

SPECIALS = [
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

# a bit slower and a lot less life than a real fighter - you fight several in a row
STATS = {
    "life": 450, "power": 3000, "attack": 100, "defence": 100,
    "groundBack": 64, "groundFront": 68, "height": 240,
    "walkForward": 8.4, "walkBack": -7.6, "runForward": 16, "runBack": [-16, -14],
    "jumpUp": -31, "jumpForward": 9, "jumpBack": -9, "gravity": 1.76,
    "standFriction": 0.85, "crouchFriction": 0.82,
}


def main():
    return write_fighter(
        "cindrex-enforcer",
        {"name": "Cindrex Enforcer", "displayName": "Cindrex Enforcer",
         "profile": {
             "forgeName": "CINDREX ENFORCER", "realName": "", "style": "Security trooper", "npc": True,
             "bio": "Commander Brask's armoured security troops. They guard the Forge Trials, the labs and "
                    "anyone Cindrex wants kept quiet."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Cindrex Enforcer greybox - placeholder frames made by tools/make_enforcer_greybox.py.\n"
        "Original WebCherry content.\n")


if __name__ == "__main__":
    main()
