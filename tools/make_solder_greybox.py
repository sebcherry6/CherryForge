"""
Makes Solder's greybox: Ilya Fen, the Cindrex maintenance engineer who laid half the wiring in the
Forge. Traps and tricks - a mine he leaves on the floor, a spit of molten tin, and a soldering lance
that whips their feet out from under them.

Same mannequin as Temper, in olive work gear with a green visor and a short lance in his front hand.
Run this again only to throw the folder away - it rewrites content/fighters/solder completely.

    python tools/make_solder_greybox.py
"""
from greybox import *

BODY = Body(
    thigh=86, shin=86, torso=108, head=25, upper_arm=64, forearm=62,
    width={"torso": 50, "thigh": 30, "shin": 24, "upper": 24, "fore": 21, "fist": 16, "foot": 15},
    back=(40, 44, 38, 255), main=(72, 80, 62, 255), front=(100, 110, 86, 255),
    visor=(120, 255, 150, 255), weapon=58, weapon_colour=(150, 150, 160, 255), fists=(54, 56, 52, 255))

# ---- poses --------------------------------------------------------------------------------
# a loose, low stance with the lance held across the body like a tool

SOLDER_A = pose(t=12, h=4, fs=50, fe=70, bs=30, be=110, fh=20, fk=-22, bh=-22, bk=-14)
SOLDER_B = dict(SOLDER_A, t=14, fs=54, fe=64, fk=-28, bk=-20)

def solder_walk(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return dict(SOLDER_A, t=14 + s, fh=24 * s, fk=-14 - 28 * max(0, -c), bh=-24 * s, bk=-14 - 28 * max(0, c))

# Spark Mine: crouches and presses it into the floor in front of him
KNEEL = dict(CROUCH, t=48, fs=40, fe=10, bs=30, be=40)
# Tin Spit: flicks a blob of molten tin off the lance tip
FLICK_WIND = pose(t=-4, h=0, fs=10, fe=140, bs=24, be=110, fh=18, fk=-16, bh=-22, bk=-10)
FLICK = pose(t=20, h=4, fs=96, fe=-10, bs=30, be=110, fh=28, fk=-16, bh=-28, bk=-6)
# Tripwire: drops low and whips the lance across their ankles
WHIP_WIND = dict(CROUCH, t=30, fs=-10, fe=60)
WHIP = dict(CROUCH, t=44, h=-4, fs=72, fe=-6, fh=70, fk=-120)
LANCE_JAB = pose(t=16, h=2, fs=90, fe=0, bs=30, be=110, fh=26, fk=-14, bh=-26, bk=-6)

# ---- animations ---------------------------------------------------------------------------

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    "stand": ([(SOLDER_A, 10, None), (mix(SOLDER_A, SOLDER_B, 0.5), 8, None), (SOLDER_B, 10, None), (mix(SOLDER_A, SOLDER_B, 0.5), 8, None)], 0),
    "walk-forward": (cycle(solder_walk, 8, 5), 0),
    "walk-back": (cycle(lambda t: solder_walk(1 - t), 8, 5), 0),

    "lance-jab": ([(mix(SOLDER_A, LANCE_JAB, 0.5), 2, None), (LANCE_JAB, 4, "f_fist"), (mix(SOLDER_A, LANCE_JAB, 0.5), 4, None), (SOLDER_A, 3, None)], 0),
    "spark-mine": ([(mix(SOLDER_A, KNEEL, 0.5), 4, None), (KNEEL, 8, None), (dict(KNEEL, fs=46, fe=0), 10, None),
                    (mix(KNEEL, SOLDER_A, 0.5), 6, None), (SOLDER_A, 4, None)], 0),
    "tin-spit": ([(FLICK_WIND, 6, None), (FLICK, 4, None), (dict(FLICK, t=24), 10, None), (mix(FLICK, SOLDER_A, 0.5), 6, None),
                  (SOLDER_A, 3, None)], 0),
    "tripwire": ([(WHIP_WIND, 5, None), (mix(WHIP_WIND, WHIP, 0.5), 2, "f_fist"), (WHIP, 6, "f_fist"),
                  (mix(WHIP, CROUCH, 0.5), 10, None), (CROUCH, 5, None)], 0),
    "flashpoint": ([(dict(SOLDER_A, h=-12), 6, None), (LANCE_JAB, 3, "f_fist"), (SOLDER_A, 2, None), (LANCE_JAB, 3, "f_fist"),
                    (SOLDER_A, 2, None), (LANCE_JAB, 3, "f_fist"), (FLICK_WIND, 5, None), (FLICK, 6, "f_fist"),
                    (dict(FLICK, t=26), 12, None), (SOLDER_A, 5, None)], 0),
    "meltwork": ([(dict(SOLDER_A, h=-12), 10, None), (WHIP_WIND, 4, None), (WHIP, 5, "f_fist"), (LANCE_JAB, 3, "f_fist"),
                  (FLICK, 3, "f_fist"), (LANCE_JAB, 3, "f_fist"), (FLICK, 3, "f_fist"), (UPPER_WIND, 8, None),
                  (UPPER_OUT, 8, "f_fist"), (dict(UPPER_OUT, h=20), 18, None), (SOLDER_A, 8, None)], 0),
    # the Meltdown: the lance goes in, the current goes through, and there's nothing left but smoke
    "cold-joint": ([(FLICK_WIND, 14, None), (LANCE_JAB, 8, "f_fist"), (dict(LANCE_JAB, t=22), 6, "f_fist"),
                    (dict(LANCE_JAB, t=24, h=8), 56, "f_fist"), (mix(LANCE_JAB, SOLDER_A, 0.4), 10, None), (SOLDER_A, 20, None)], 0),
})

# ---- moves --------------------------------------------------------------------------------

STAND = {"stance": "stand", "physics": "stand", "velocity": [0, 0]}

MOVES = {
    "taunt": {"animation": "taunt", **STAND},

    # Spark Mine: stays on the floor for five seconds and trips whoever steps on it
    "spark-mine": {"animation": "spark-mine", **STAND, "power": 40,
                   "projectile": {"frame": 3, "animation": "spark-mine-armed", "offset": [190, -10], "velocity": [0, 0],
                                  "life": 300, "hit": hit(1, 60, "hard", -12, guard="L", height="trip", pause=(10, 12),
                                                          hit_time=20, chip=6)}},
    # Tin Spit: quick and short - a blob of molten tin that only flies about half the screen
    "tin-spit": {"animation": "tin-spit", **STAND, "power": 50,
                 "projectile": {"frame": 2, "animation": "tin-spit-blob", "offset": [220, -250], "velocity": [26, 0],
                                "life": 24, "hit": hit(1, 44, "medium", -16, pause=(8, 10), hit_time=16, chip=4)}},
    # Tripwire: long, low, trips them
    "tripwire": {"animation": "tripwire", "stance": "crouch", "physics": "crouch", "velocity": [0, 0], "power": 50,
                 "hits": [hit(2, 50, "hard", -10, guard="L", height="trip", pause=(10, 10), hit_time=20, chip=5)]},
    "flashpoint": {"animation": "flashpoint", **STAND, "power": -1000, "superPause": 20,
                   "steps": [{"frame": 2, "velocity": [12, None]}, {"frame": 6, "velocity": [8, None]},
                             {"frame": 8, "velocity": [0, None]}],
                   "hits": [hit(2, 30, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                            hit(4, 30, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                            hit(6, 30, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                            hit(8, 90, "hard", -34, pause=(14, 16), hit_time=26, knockdown=True, lift=-22, air=(-28, -22), chip=8,
                                wall_bounce=True)]},
    "meltwork": {"animation": "meltwork", **STAND, "power": -3000, "superPause": 45,
                 "steps": [{"frame": 2, "velocity": [36, None]}, {"frame": 3, "velocity": [6, None]},
                           {"frame": 8, "velocity": [0, None]}],
                 "hits": [hit(3, 40, "medium", -4, pause=(6, 8), hit_time=30, chip=4),
                          hit(4, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                          hit(5, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                          hit(6, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                          hit(7, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                          hit(9, 140, "up", -14, pause=(20, 24), hit_time=30, knockdown=True, lift=-42, air=(-12, -42), chip=12)]},
    "cold-joint": {"animation": "cold-joint", **STAND, "finish": {"frame": 3, "effect": "burn", "range": 200}},
}
MOVES.update(throw_moves(damage=105))

# the lance does the light punch; everything else is the standard set
OWN_NORMALS = {
    "stand-x": ("lance-jab", ANIMATIONS["lance-jab"][0], dict(STAND, hits=[hit(2, 24, "light", -16)])),
}
NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), SOLDER_A, power=0.95, own=OWN_NORMALS)
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)

SPECIALS = [
    {"name": "Meltwork", "move": "meltwork", "power": 3000,
     "inputs": [{"command": "D, F, D, F, x", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "Flashpoint", "move": "flashpoint", "power": 1000,
     "inputs": [{"command": "D, B, x", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Tin Spit", "move": "tin-spit", "note": "Molten tin - fast, but only flies about half the screen",
     "inputs": [{"command": "D, F, x", "time": 15}]},
    {"name": "Tripwire", "move": "tripwire", "note": "Long low whip with the lance - trips them",
     "inputs": [{"command": "D, B, a", "time": 15}]},
    {"name": "Spark Mine", "move": "spark-mine",
     "note": "Leaves a mine on the floor for 5 seconds - low, trips. No Tin Spit while it's down",
     "inputs": [{"command": "D, D, x", "time": 15}]},
    {"name": "Cold Joint", "move": "cold-joint", "meltdown": True, "inputs": [{"command": "F, B, F, x", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

STATS = {
    "life": 980, "power": 3000, "attack": 100, "defence": 100,
    "groundBack": 60, "groundFront": 62, "height": 238,
    "walkForward": 9.2, "walkBack": -8.8, "runForward": 18.4, "runBack": [-18, -15.2],
    "jumpUp": -33.6, "jumpForward": 10, "jumpBack": -10.2, "gravity": 1.76,
    "standFriction": 0.85, "crouchFriction": 0.82,
}

# Tin Spit EX: down, forward + LP + MP. A bigger blob that flies further and knocks them down.
_ex_spit = json.loads(json.dumps(MOVES["tin-spit"]["projectile"]))
_ex_spit.update({"velocity": [30, 0], "life": 40})
_ex_spit["hit"].update({"damage": 70, "knockdown": True, "groundVelocity": [-26, -18], "airVelocity": [-24, -20], "chip": 8})
MOVES["tin-spit-ex"] = enhanced_move(MOVES["tin-spit"], changes={"projectile": _ex_spit})
SPECIALS = special_order(insert_before(SPECIALS, "Tin Spit", enhanced_special("Tin Spit EX", "tin-spit-ex", "D, F, x+y")))

COMBOS = [
    {"name": "Jab, spit", "steps": ["stand-x", "Tin Spit"], "note": "The tin comes out point-blank"},
    {"name": "Low kick, tripwire", "steps": ["crouch-b", "Tripwire"], "note": "Two lows - they have to crouch"},
    {"name": "Flashpoint", "steps": ["stand-y", "forge"], "note": "Needs 1 bar - press Forge as the punch lands"},
]


def tin_spit_frames():
    """The Tin Spit in flight: a bright silver-orange blob with drips trailing off it."""
    from PIL import ImageFilter
    frames = []
    for i in range(3):
        size, axis = (160, 100), (80, 50)
        glow = Image.new("RGBA", size, (0, 0, 0, 0))
        ImageDraw.Draw(glow).ellipse([40, 24, 120, 76], fill=(255, 154, 77, 170))
        glow = glow.filter(ImageFilter.GaussianBlur(10))
        blob = Image.new("RGBA", size, (0, 0, 0, 0))
        d = ImageDraw.Draw(blob)
        d.ellipse([60, 32, 104, 68], fill=(210, 212, 220, 255))
        d.ellipse([72, 38, 96, 56], fill=(255, 240, 220, 255))
        for j in range(3):
            x = 50 - j * 12 - i * 3
            d.ellipse([x, 44 + (j % 2) * 6, x + 9, 53 + (j % 2) * 6], fill=(255, 154, 77, 220))
        frames.append((Image.alpha_composite(glow, blob), 3, [[-20, -18, 24, 18]]))
    return frames, axis


def spark_mine_frames():
    """The Spark Mine on the floor: a dark disc with a green light that blinks."""
    from PIL import ImageFilter
    frames = []
    for lit in (True, False):
        size, axis = (140, 60), (70, 50)
        image = Image.new("RGBA", size, (0, 0, 0, 0))
        if lit:
            glow = Image.new("RGBA", size, (0, 0, 0, 0))
            ImageDraw.Draw(glow).ellipse([40, 14, 100, 52], fill=(120, 255, 150, 120))
            image = glow.filter(ImageFilter.GaussianBlur(8))
        d = ImageDraw.Draw(image)
        d.ellipse([30, 36, 110, 56], fill=(30, 32, 30, 255))
        d.ellipse([38, 30, 102, 50], fill=(62, 66, 60, 255))
        d.ellipse([62, 32, 78, 42], fill=(120, 255, 150, 255) if lit else (40, 70, 48, 255))
        frames.append((image, 12, [[-36, -20, 36, 6]]))
    return frames, axis


def main():
    write_fighter(
        "solder",
        {"name": "Solder", "displayName": "Solder",
         "profile": {
             "forgeName": "SOLDER", "realName": "Ilya Fen", "style": "Traps and tricks",
             "bio": "A Cindrex maintenance engineer who knows every wire in the Forge, because he laid most of them. "
                    "He's seen the logs of what happens to the winners. He doesn't fight fair - he fights prepared."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Solder - frames painted from their rig in art/fighters/solder (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/solder/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/solder/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)
    for name, (frames, axis) in (("tin-spit-blob", tin_spit_frames()), ("spark-mine-armed", spark_mine_frames())):
        add_effect_animation("solder", name, frames, axis)


if __name__ == "__main__":
    main()
