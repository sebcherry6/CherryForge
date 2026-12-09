"""
Makes Arc's greybox: Tess Okoro, the rooftop courier the Forge Protocol wired into the grid.
Fast rushdown - quick strikes, a lunging punch, a slide under things and a dive kick from the air.

Same mannequin as Temper, lighter and longer in the leg, in night-blue with an electric visor.
Run this again only to throw the folder away - it rewrites content/fighters/arc completely.

    python tools/make_arc_greybox.py
"""
from greybox import *

BODY = Body(
    thigh=90, shin=90, torso=104, head=23, upper_arm=64, forearm=62,
    width={"torso": 40, "thigh": 26, "shin": 21, "upper": 21, "fore": 18, "fist": 14, "foot": 13},
    back=(30, 36, 52, 255), main=(44, 58, 84, 255), front=(64, 86, 120, 255),
    visor=(110, 220, 255, 255))

# ---- poses --------------------------------------------------------------------------------
# up on the balls of her feet, bouncing - the knees bend and straighten between the two

ARC_A = pose(t=10, h=2, fs=50, fe=96, bs=34, be=108, fh=20, fk=-22, bh=-22, bk=-16)
ARC_B = dict(ARC_A, t=12, fh=24, fk=-34, bh=-20, bk=-28)

def arc_walk(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return dict(ARC_A, t=12 + 2 * s, fh=26 * s, fk=-14 - 30 * max(0, -c), bh=-26 * s, bk=-14 - 30 * max(0, c))

JAB = pose(t=14, h=2, fs=92, fe=0, bs=36, be=108, fh=22, fk=-18, bh=-24, bk=-10)
ELBOW_WIND = dict(ARC_A, t=4, bs=20, be=120)
ELBOW = pose(t=26, h=4, fs=46, fe=100, bs=88, be=54, fh=28, fk=-16, bh=-30, bk=-6)
SNAP_LIFT = pose(t=-4, h=4, fs=50, fe=96, bs=30, be=108, fh=74, fk=-104, bh=-12, bk=-6)
SNAP = pose(t=-10, h=6, fs=46, fe=96, bs=30, be=108, fh=92, fk=-4, bh=-10, bk=-4)
SPIN_WIND = pose(t=-10, h=0, fs=60, fe=110, bs=40, be=110, fh=-6, fk=-20, bh=50, bk=-120)
SPIN_KICK = pose(t=-28, h=10, fs=30, fe=90, bs=10, be=80, fh=-6, fk=-6, bh=112, bk=-4)

LOW_JAB = dict(CROUCH, t=34, fs=94, fe=0)
LOW_KICK = dict(CROUCH, t=36, fh=86, fk=-4, bh=40, bk=-140)
RISE_DIP = dict(CROUCH, t=20, fs=10, fe=130)
RISE = pose(t=-8, h=14, fs=164, fe=22, bs=30, be=110, fh=16, fk=-6, bh=-24, bk=-4)

AIR_ELBOW = dict(JUMP_TUCK, fs=112, fe=24, t=30)
AIR_KNEE = pose(t=-4, h=6, fs=40, fe=100, bs=30, be=100, fh=86, fk=-2, bh=14, bk=-110)

# Live Wire: a lunging straight punch, fist out at the end of a dash
LUNGE_WIND = pose(t=2, h=0, fs=24, fe=120, bs=14, be=120, fh=20, fk=-30, bh=-30, bk=-16)
LUNGE = pose(t=34, h=8, fs=96, fe=-4, bs=20, be=110, fh=56, fk=-12, bh=-46, bk=-4)
# Flashover: the heel goes up over her head and comes straight down
AXE_UP = pose(t=-22, h=6, fs=40, fe=90, bs=30, be=90, fh=158, fk=-4, bh=-14, bk=-6)
AXE_DOWN = pose(t=26, h=10, fs=50, fe=90, bs=30, be=100, fh=58, fk=-4, bh=-30, bk=-6)
# Ground Fault: leaning back, sliding feet first along the floor
SLIDE = pose(t=-56, h=24, fs=-20, fe=20, bs=-46, be=10, fh=84, fk=-2, bh=34, bk=-50)
# Lightning Rod: from the air, a straight-legged kick down and forward
DIVE_WIND = dict(JUMP_TUCK, t=14, fh=110, fk=-130)
DIVE = pose(t=18, h=10, fs=40, fe=100, bs=20, be=100, fh=40, fk=-2, bh=-16, bk=-96)
# Grounded (Meltdown): a hand on their chest and everything she's got goes through it
CHARGE = pose(t=-6, h=-10, fs=30, fe=130, bs=20, be=140, fh=30, fk=-26, bh=-30, bk=-20)
DISCHARGE = pose(t=30, h=6, fs=92, fe=-2, bs=40, be=110, fh=46, fk=-12, bh=-36, bk=-4)

# ---- animations ---------------------------------------------------------------------------

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    "stand": ([(ARC_A, 6, None), (mix(ARC_A, ARC_B, 0.5), 4, None), (ARC_B, 6, None), (mix(ARC_A, ARC_B, 0.5), 4, None)], 0),
    "walk-forward": (cycle(arc_walk, 8, 4), 0),
    "walk-back": (cycle(lambda t: arc_walk(1 - t), 8, 4), 0),

    # normals - quicker than anyone else's
    "jab": ([(mix(ARC_A, JAB, 0.5), 1, None), (JAB, 3, "f_fist"), (mix(ARC_A, JAB, 0.5), 3, None), (ARC_A, 2, None)], 0),
    "elbow": ([(ELBOW_WIND, 3, None), (ELBOW, 4, "b_fist"), (mix(ELBOW, ARC_A, 0.4), 6, None), (ARC_A, 4, None)], 0),
    "snap-kick": ([(SNAP_LIFT, 3, None), (SNAP, 4, "f_foot"), (SNAP_LIFT, 5, None), (ARC_A, 3, None)], 0),
    "spin-kick": ([(SPIN_WIND, 6, None), (SPIN_KICK, 5, "b_foot"), (mix(SPIN_KICK, ARC_A, 0.4), 8, None), (ARC_A, 5, None)], 0),
    "low-jab": ([(mix(CROUCH, LOW_JAB, 0.5), 1, None), (LOW_JAB, 3, "f_fist"), (CROUCH, 4, None)], 0),
    "low-kick": ([(dict(CROUCH, fh=70, fk=-130), 3, None), (LOW_KICK, 4, "f_foot"), (mix(LOW_KICK, CROUCH, 0.5), 6, None), (CROUCH, 4, None)], 0),
    "rising-palm": ([(RISE_DIP, 3, None), (mix(RISE_DIP, RISE, 0.5), 2, "f_fist"), (RISE, 5, "f_fist"),
                     (mix(RISE, ARC_A, 0.5), 9, None), (ARC_A, 5, None)], 0),
    "air-elbow": ([(mix(JUMP_TUCK, AIR_ELBOW, 0.5), 2, None), (AIR_ELBOW, 7, "f_fist"), (JUMP_TUCK, -1, None)], 0),
    "air-knee": ([(JUMP_TUCK, 2, None), (AIR_KNEE, 9, "f_foot"), (JUMP_UP, -1, None)], 0),

    # specials
    "live-wire": ([(LUNGE_WIND, 5, None), (mix(LUNGE_WIND, LUNGE, 0.5), 3, None), (LUNGE, 5, "f_fist"),
                   (dict(LUNGE, t=30), 10, None), (mix(LUNGE, ARC_A, 0.5), 6, None), (ARC_A, 3, None)], 0),
    "flashover": ([(mix(ARC_A, AXE_UP, 0.5), 5, None), (AXE_UP, 7, None), (AXE_DOWN, 5, "f_foot"),
                   (dict(AXE_DOWN, t=30), 10, None), (mix(AXE_DOWN, ARC_A, 0.5), 6, None)], 0),
    "ground-fault": ([(dict(CROUCH, t=10), 4, None), (SLIDE, 14, "f_foot"), (dict(SLIDE, t=-44), 8, None),
                      (CROUCH, 8, None)], 0),
    "lightning-rod": ([(DIVE_WIND, 4, None), (DIVE, -1, "f_foot")], 0),
    "overcurrent": ([(dict(ARC_A, h=-14), 6, None), (JAB, 3, "f_fist"), (ELBOW, 3, "b_fist"), (SNAP, 4, "f_foot"),
                     (JAB, 3, "f_fist"), (SPIN_WIND, 4, None), (SPIN_KICK, 6, "b_foot"),
                     (mix(SPIN_KICK, ARC_A, 0.4), 12, None), (ARC_A, 5, None)], 0),
    "blackout": ([(dict(ARC_A, h=-14), 8, None), (LUNGE_WIND, 4, None), (LUNGE, 3, "f_fist"),
                  (JAB, 3, "f_fist"), (ELBOW, 3, "b_fist"), (SNAP, 3, "f_foot"), (JAB, 3, "f_fist"), (ELBOW, 3, "b_fist"),
                  (RISE_DIP, 6, None), (RISE, 8, "f_fist"), (dict(RISE, h=20), 16, None), (ARC_A, 8, None)], 0),
    "grounded": ([(CHARGE, 12, None), (dict(CHARGE, fe=140, be=150), 12, "f_fist"), (DISCHARGE, 6, "f_fist"),
                  (dict(DISCHARGE, t=34, h=10), 50, "f_fist"), (mix(DISCHARGE, ARC_A, 0.4), 10, None), (ARC_A, 20, None)], 0),
})

# ---- moves --------------------------------------------------------------------------------
# numbers are at the 1280x960 drawing size: 4x the classic 320x240 values

MOVES = {
    "stand-x": {"animation": "jab", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 20, "light", -14)]},
    "stand-y": {"animation": "elbow", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "steps": [{"frame": 2, "velocity": [6, None]}],
                "hits": [hit(2, 40, "medium", -20, pause=(9, 9), hit_time=14, slide=9)]},
    "stand-a": {"animation": "snap-kick", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 34, "medium", -20, hit_time=13, slide=8)]},
    "stand-b": {"animation": "spin-kick", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                "hits": [hit(2, 56, "hard", -30, pause=(11, 11), hit_time=16, slide=12)]},
    "crouch-x": {"animation": "low-jab", "stance": "crouch", "physics": "crouch", "velocity": [0, 0],
                 "hits": [hit(2, 18, "light", -12, guard="L", height="low")]},
    "crouch-y": {"animation": "rising-palm", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                 "hits": [hit(2, 52, "up", -10, pause=(10, 10), hit_time=18, knockdown=True, lift=-32, air=(-10, -30))]},
    "crouch-a": {"animation": "low-kick", "stance": "crouch", "physics": "crouch", "velocity": [0, 0],
                 "hits": [hit(2, 34, "medium", -16, guard="L", height="low", hit_time=15)]},
    "air-x": {"animation": "air-elbow", "stance": "air", "physics": "air",
              "hits": [hit(2, 28, "medium", -14, guard="HA")]},
    "air-a": {"animation": "air-knee", "stance": "air", "physics": "air",
              "hits": [hit(2, 40, "hard", -18, guard="HA", pause=(10, 10))]},
    "taunt": {"animation": "taunt", "stance": "stand", "physics": "stand", "velocity": [0, 0]},

    # Live Wire: crosses most of the screen in a blink, fist first
    "live-wire": {"animation": "live-wire", "stance": "stand", "physics": "none", "velocity": [0, 0], "power": 50,
                  "steps": [{"frame": 2, "velocity": [36, None]}, {"frame": 4, "velocity": [4, None]},
                            {"frame": 5, "velocity": [0, None]}],
                  "hits": [hit(3, 70, "hard", -24, pause=(10, 12), hit_time=18, slide=10, chip=6)]},
    # Flashover: an axe kick - comes down from above, so it has to be blocked standing
    "flashover": {"animation": "flashover", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": 50,
                  "steps": [{"frame": 2, "velocity": [10, None]}, {"frame": 3, "velocity": [2, None]}],
                  "hits": [hit(3, 62, "hard", -18, guard="HA", pause=(12, 12), hit_time=20, slide=10, chip=5)]},
    # Ground Fault: slides in feet first - low, and it trips them
    "ground-fault": {"animation": "ground-fault", "stance": "crouch", "physics": "none", "velocity": [0, 0], "power": 50,
                     "steps": [{"frame": 2, "velocity": [26, None]}, {"frame": 3, "velocity": [8, None]},
                               {"frame": 4, "velocity": [0, None]}],
                     "hits": [hit(2, 55, "hard", -10, guard="L", height="trip", pause=(10, 10), hit_time=20, chip=5)]},
    # Lightning Rod: from a jump, straight down at them at an angle
    "lightning-rod": {"animation": "lightning-rod", "stance": "air", "physics": "air", "power": 40,
                      "steps": [{"frame": 2, "velocity": [18, 26]}],
                      "hits": [hit(2, 46, "hard", -16, guard="HA", pause=(10, 12), hit_time=18)]},
    "overcurrent": {"animation": "overcurrent", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": -1000,
                    "superPause": 20,
                    "steps": [{"frame": 2, "velocity": [16, None]}, {"frame": 5, "velocity": [10, None]},
                              {"frame": 7, "velocity": [0, None]}],
                    "hits": [hit(2, 30, "light", -6, pause=(6, 8), hit_time=22, chip=3),
                             hit(3, 30, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                             hit(4, 30, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                             hit(5, 30, "light", -6, pause=(6, 8), hit_time=22, chip=3),
                             hit(7, 80, "hard", -32, pause=(14, 16), hit_time=26, knockdown=True, lift=-22, air=(-26, -24), chip=8)]},
    "blackout": {"animation": "blackout", "stance": "stand", "physics": "stand", "velocity": [0, 0], "power": -3000,
                 "superPause": 45,
                 "steps": [{"frame": 3, "velocity": [40, None]}, {"frame": 4, "velocity": [6, None]},
                           {"frame": 9, "velocity": [0, None]}],
                 "hits": [hit(3, 34, "medium", -4, pause=(6, 8), hit_time=30, chip=3),
                          hit(4, 26, "light", -4, pause=(5, 6), hit_time=30, chip=3),
                          hit(5, 26, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                          hit(6, 26, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                          hit(7, 26, "light", -4, pause=(5, 6), hit_time=30, chip=3),
                          hit(8, 26, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                          hit(10, 140, "up", -14, pause=(20, 24), hit_time=30, knockdown=True, lift=-42, air=(-12, -42), chip=12)]},
    # the Meltdown: the charge goes through them until there's nothing left but embers
    "grounded": {"animation": "grounded", "stance": "stand", "physics": "stand", "velocity": [0, 0],
                 "finish": {"frame": 3, "effect": "burn", "range": 180}},
}
MOVES.update(throw_moves(damage=100))

SPECIALS = [
    # the Forge button fires whichever of these the meter can pay for, Heartfire first
    {"name": "Blackout", "move": "blackout", "power": 3000,
     "inputs": [{"command": "D, F, D, F, a", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "Overcurrent", "move": "overcurrent", "power": 1000,
     "inputs": [{"command": "D, B, x", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Live Wire", "move": "live-wire", "note": "Dashes in fist first - goes almost full screen",
     "inputs": [{"command": "D, F, x", "time": 15}]},
    {"name": "Ground Fault", "move": "ground-fault", "note": "A slide - low, trips them, and ducks under high attacks",
     "inputs": [{"command": "D, B, a", "time": 15}]},
    {"name": "Flashover", "move": "flashover", "note": "Axe kick - only blocks standing",
     "inputs": [{"command": "D, D, a", "time": 15}]},
    {"name": "Lightning Rod", "move": "lightning-rod", "air": True, "note": "In the air: dive kick down at them",
     "inputs": [{"command": "D, F, a", "time": 15}]},
    # only works in the "STRIKE WHILE IT'S HOT" window after winning the match
    {"name": "Grounded", "move": "grounded", "meltdown": True, "inputs": [{"command": "F, B, F, a", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

# light and quick: the least life, the fastest feet and the highest jump
STATS = {
    "life": 900, "power": 3000, "attack": 100, "defence": 100,
    "groundBack": 54, "groundFront": 58, "height": 236,
    "walkForward": 11.2, "walkBack": -9.6, "runForward": 23.2, "runBack": [-20, -16],
    "jumpUp": -35.2, "jumpForward": 11.6, "jumpBack": -11, "gravity": 1.84,
    "standFriction": 0.85, "crouchFriction": 0.82,
}

# Live Wire EX: down, down-forward, forward + LP + MP. Further, harder, and off the wall.
MOVES["live-wire-ex"] = enhanced_move(
    MOVES["live-wire"], damage=[100],
    changes={"steps": [{"frame": 2, "velocity": [44, None]}, {"frame": 4, "velocity": [4, None]},
                       {"frame": 5, "velocity": [0, None]}]},
    last_hit={"knockdown": True, "wallBounce": True, "groundVelocity": [-32, -20], "airVelocity": [-28, -22],
              "pause": [14, 16], "chip": 10})
SPECIALS = insert_before(SPECIALS, "Live Wire", enhanced_special("Live Wire EX", "live-wire-ex", "D, F, x+y"))

# shown in the pause menu's move list
COMBOS = [
    {"name": "Jab, live wire", "steps": ["stand-x", "Live Wire"], "note": "Cancel the jab as it lands"},
    {"name": "Low kick, slide", "steps": ["crouch-a", "Ground Fault"], "note": "Two lows in a row - they have to crouch"},
    {"name": "Overcurrent", "steps": ["stand-y", "forge"], "note": "Needs 1 bar - press Forge as the elbow lands"},
]


# every fighter has all six buttons standing, crouching and in the air - this fills in any the moves
# above don't cover, in their own stance (quicker than the standard set)
NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), ARC_A, speed=0.85, power=0.9)
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)
SPECIALS = special_order(SPECIALS)


def main():
    return write_fighter(
        "arc",
        {"name": "Arc", "displayName": "Arc",
         "profile": {
             "forgeName": "ARC", "realName": "Tess Okoro", "style": "Fast rushdown",
             "bio": "A rooftop courier who outran Cindrex drones across Caldera for three years. When they finally "
                    "caught her, the Forge Protocol wired her nerves into the grid. Now she's faster than anything "
                    "they own, and she's going back for the people still in the labs."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Arc - frames painted from their rig in art/fighters/arc (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/arc/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/arc/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)


if __name__ == "__main__":
    main()
