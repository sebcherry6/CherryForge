"""
Makes Hamon's greybox: Sayo Mibu, the last student of a sword school Cindrex bought and closed.
Precision blade - the longest reach in the Forge, a cut that flies, a parry and a rising slash.

Same mannequin as Temper, slimmer, in deep plum with a white visor and a long blade in her front hand.
Her punch buttons are all blade cuts; her kicks are kicks.
Run this again only to throw the folder away - it rewrites content/fighters/hamon completely.

    python tools/make_hamon_greybox.py
"""
from greybox import *

BODY = Body(
    thigh=88, shin=88, torso=106, head=23, upper_arm=64, forearm=62,
    width={"torso": 42, "thigh": 27, "shin": 22, "upper": 22, "fore": 19, "fist": 14, "foot": 13},
    back=(40, 30, 44, 255), main=(70, 48, 76, 255), front=(98, 72, 108, 255),
    visor=(240, 240, 255, 255), weapon=128, weapon_colour=(196, 204, 214, 255))

# ---- poses --------------------------------------------------------------------------------
# side-on, blade held out in front pointing at their eyes

HAMON_A = pose(t=6, h=2, fs=64, fe=40, bs=30, be=100, fh=22, fk=-20, bh=-24, bk=-12)
HAMON_B = dict(HAMON_A, t=8, fs=62, fe=44, fk=-26, bk=-18)

def hamon_walk(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return dict(HAMON_A, t=8 + s, fh=22 * s, fk=-12 - 26 * max(0, -c), bh=-22 * s, bk=-12 - 26 * max(0, c))

# blade cuts - the front hand holds the blade, so the hit is at its tip
THRUST = pose(t=16, h=2, fs=90, fe=0, bs=30, be=100, fh=30, fk=-14, bh=-30, bk=-6)
SLASH_WIND = pose(t=-4, h=0, fs=10, fe=130, bs=24, be=100, fh=18, fk=-16, bh=-22, bk=-10)
SLASH = pose(t=20, h=4, fs=100, fe=-14, bs=30, be=100, fh=30, fk=-16, bh=-30, bk=-6)
OVER_WIND = pose(t=-12, h=-4, fs=172, fe=16, bs=40, be=100, fh=16, fk=-14, bh=-24, bk=-10)
OVER_CUT = pose(t=30, h=8, fs=74, fe=-16, bs=30, be=100, fh=40, fk=-16, bh=-36, bk=-6)
LOW_THRUST = dict(CROUCH, t=36, fs=94, fe=6)
SHIN_CUT = dict(CROUCH, t=40, fs=74, fe=-4)
RISE_WIND = dict(CROUCH, t=20, fs=20, fe=-20)
RISE_CUT = pose(t=-10, h=12, fs=150, fe=10, bs=30, be=100, fh=16, fk=-6, bh=-24, bk=-4)
AIR_CUT = dict(JUMP_TUCK, fs=70, fe=10, t=40)
AIR_CUT_WIND = dict(JUMP_TUCK, fs=170, fe=20, t=4)

# Edge Line: a lunge so long the blade arrives before she does
LUNGE_WIND = pose(t=0, h=0, fs=30, fe=60, bs=20, be=110, fh=20, fk=-30, bh=-30, bk=-16)
LUNGE = pose(t=30, h=6, fs=92, fe=-4, bs=-30, be=20, fh=64, fk=-14, bh=-50, bk=-4)
# Wind Cut: a cut so fast the air keeps going
WIND_SET = pose(t=-6, h=0, fs=-20, fe=100, bs=20, be=110, fh=18, fk=-16, bh=-22, bk=-10)
WIND_CUT = pose(t=26, h=4, fs=110, fe=-20, bs=-10, be=60, fh=34, fk=-16, bh=-32, bk=-6)
# Mirror Guard: blade upright in front of her face, waiting
MIRROR = pose(t=-2, h=-6, fs=40, fe=130, bs=40, be=120, fh=18, fk=-16, bh=-22, bk=-10)
# Crescent: a rising cut that lifts her off her heels
CRESCENT_DIP = dict(CROUCH, t=26, fs=30, fe=-40)
CRESCENT = pose(t=-14, h=14, fs=178, fe=4, bs=20, be=90, fh=10, fk=-4, bh=-20, bk=-4)

# ---- animations ---------------------------------------------------------------------------

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    "stand": ([(HAMON_A, 10, None), (mix(HAMON_A, HAMON_B, 0.5), 8, None), (HAMON_B, 10, None), (mix(HAMON_A, HAMON_B, 0.5), 8, None)], 0),
    "walk-forward": (cycle(hamon_walk, 8, 5), 0),
    "walk-back": (cycle(lambda t: hamon_walk(1 - t), 8, 5), 0),
    "guard-stand": ([(MIRROR, -1, None)], 0),

    "thrust": ([(mix(HAMON_A, THRUST, 0.5), 2, None), (THRUST, 4, "f_fist"), (mix(HAMON_A, THRUST, 0.5), 5, None), (HAMON_A, 3, None)], 0),
    "slash": ([(SLASH_WIND, 4, None), (SLASH, 5, "f_fist"), (mix(SLASH, HAMON_A, 0.4), 7, None), (HAMON_A, 5, None)], 0),
    "overhead-cut": ([(mix(HAMON_A, OVER_WIND, 0.5), 3, None), (OVER_WIND, 6, None), (OVER_CUT, 5, "f_fist"),
                      (mix(OVER_CUT, HAMON_A, 0.4), 10, None), (HAMON_A, 6, None)], 0),
    "low-thrust": ([(mix(CROUCH, LOW_THRUST, 0.5), 2, None), (LOW_THRUST, 4, "f_fist"), (CROUCH, 5, None)], 0),
    "shin-cut": ([(dict(CROUCH, fs=20, fe=60), 3, None), (SHIN_CUT, 5, "f_fist"), (mix(SHIN_CUT, CROUCH, 0.5), 6, None), (CROUCH, 4, None)], 0),
    "rising-cut": ([(RISE_WIND, 4, None), (mix(RISE_WIND, RISE_CUT, 0.5), 2, "f_fist"), (RISE_CUT, 6, "f_fist"),
                    (mix(RISE_CUT, HAMON_A, 0.5), 10, None), (HAMON_A, 6, None)], 0),
    "air-cut": ([(AIR_CUT_WIND, 4, None), (AIR_CUT, 9, "f_fist"), (JUMP_TUCK, -1, None)], 0),

    "edge-line": ([(LUNGE_WIND, 5, None), (mix(LUNGE_WIND, LUNGE, 0.5), 3, None), (LUNGE, 6, "f_fist"),
                   (dict(LUNGE, t=26), 10, None), (mix(LUNGE, HAMON_A, 0.5), 6, None), (HAMON_A, 3, None)], 0),
    "wind-cut": ([(WIND_SET, 8, None), (WIND_CUT, 4, None), (dict(WIND_CUT, t=30), 12, None),
                  (mix(WIND_CUT, HAMON_A, 0.5), 8, None), (HAMON_A, 4, None)], 0),
    "mirror-guard": ([(mix(HAMON_A, MIRROR, 0.5), 3, None), (MIRROR, 22, None), (mix(MIRROR, HAMON_A, 0.5), 10, None)], 0),
    "mirror-cut": ([(SLASH_WIND, 2, None), (SLASH, 6, "f_fist"), (dict(SLASH, t=24), 10, None), (HAMON_A, 6, None)], 0),
    "crescent": ([(CRESCENT_DIP, 4, None), (mix(CRESCENT_DIP, CRESCENT, 0.5), 3, "f_fist"), (CRESCENT, 8, "f_fist"),
                  (dict(CRESCENT, h=20), 12, None), (mix(CRESCENT, HAMON_A, 0.5), 8, None)], 0),
    "thousand-folds": ([(dict(HAMON_A, h=-12), 6, None), (SLASH, 3, "f_fist"), (SLASH_WIND, 2, None), (SLASH, 3, "f_fist"),
                        (OVER_WIND, 3, None), (OVER_CUT, 3, "f_fist"), (THRUST, 3, "f_fist"), (RISE_WIND, 3, None),
                        (RISE_CUT, 6, "f_fist"), (mix(RISE_CUT, HAMON_A, 0.5), 12, None), (HAMON_A, 5, None)], 0),
    "final-edge": ([(dict(HAMON_A, h=-12), 10, None), (LUNGE_WIND, 4, None), (LUNGE, 4, "f_fist"),
                    (SLASH, 3, "f_fist"), (OVER_CUT, 3, "f_fist"), (SLASH, 3, "f_fist"), (OVER_CUT, 3, "f_fist"), (THRUST, 3, "f_fist"),
                    (OVER_WIND, 10, None), (OVER_CUT, 8, "f_fist"), (dict(OVER_CUT, t=36), 18, None), (HAMON_A, 8, None)], 0),
    # the Meltdown: one cut, then she sheathes the blade and they fall apart
    "clean-cut": ([(LUNGE_WIND, 14, None), (LUNGE, 8, "f_fist"), (dict(LUNGE, t=24), 6, "f_fist"),
                   (dict(HAMON_A, fs=20, fe=20), 56, "f_fist"), (mix(HAMON_A, MIRROR, 0.3), 10, None), (HAMON_A, 20, None)], 0),
})

# ---- moves --------------------------------------------------------------------------------
# numbers are at the 1280x960 drawing size: 4x the classic 320x240 values

STAND = {"stance": "stand", "physics": "stand", "velocity": [0, 0]}
CROUCHING = {"stance": "crouch", "physics": "crouch", "velocity": [0, 0]}

MOVES = {
    "taunt": {"animation": "taunt", **STAND},

    # Edge Line: crosses half the screen blade first
    "edge-line": {"animation": "edge-line", "stance": "stand", "physics": "none", "velocity": [0, 0], "power": 50,
                  "steps": [{"frame": 2, "velocity": [30, None]}, {"frame": 4, "velocity": [4, None]},
                            {"frame": 5, "velocity": [0, None]}],
                  "hits": [hit(3, 72, "hard", -24, pause=(10, 12), hit_time=18, slide=10, chip=6)]},
    # Wind Cut: the cut flies on across the screen
    "wind-cut": {"animation": "wind-cut", **STAND, "power": 50,
                 "projectile": {"frame": 2, "animation": "wind-cut-wave", "offset": [240, -250], "velocity": [20, 0],
                                "life": 80, "hit": hit(1, 50, "medium", -16, pause=(8, 10), hit_time=16, chip=5)}},
    # Mirror Guard: a parry - hit her on frame 2 and she cuts straight back
    "mirror-guard": {"animation": "mirror-guard", **STAND, "counter": {"frames": [2, 2], "move": "mirror-cut"}},
    "mirror-cut": {"animation": "mirror-cut", **STAND, "steps": [{"frame": 1, "velocity": [16, None]}],
                   "hits": [hit(2, 82, "hard", -26, pause=(14, 16), hit_time=22, knockdown=True, lift=-22, air=(-16, -24))]},
    # Crescent: rising cut - knocks jumpers down
    "crescent": {"animation": "crescent", **STAND, "power": 50,
                 "hits": [hit(2, 80, "up", -10, pause=(12, 14), hit_time=22, knockdown=True, lift=-40, air=(-10, -36), chip=6)]},
    "thousand-folds": {"animation": "thousand-folds", **STAND, "power": -1000, "superPause": 20,
                       "steps": [{"frame": 2, "velocity": [14, None]}, {"frame": 6, "velocity": [6, None]},
                                 {"frame": 9, "velocity": [0, None]}],
                       "hits": [hit(2, 28, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                                hit(4, 28, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                                hit(6, 28, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                                hit(7, 28, "light", -6, pause=(6, 8), hit_time=22, chip=3),
                                hit(9, 86, "up", -12, pause=(14, 16), hit_time=26, knockdown=True, lift=-38, air=(-12, -36), chip=8)]},
    "final-edge": {"animation": "final-edge", **STAND, "power": -3000, "superPause": 45,
                   "steps": [{"frame": 3, "velocity": [40, None]}, {"frame": 4, "velocity": [6, None]},
                             {"frame": 9, "velocity": [0, None]}],
                   "hits": [hit(3, 40, "medium", -4, pause=(6, 8), hit_time=30, chip=4),
                            hit(4, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(5, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(6, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(7, 30, "medium", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(8, 30, "light", -4, pause=(5, 6), hit_time=30, chip=3),
                            hit(10, 140, "hard", -36, pause=(22, 26), hit_time=30, knockdown=True, lift=-26, air=(-30, -26), chip=12)]},
    "clean-cut": {"animation": "clean-cut", **STAND, "finish": {"frame": 3, "effect": "shatter", "range": 220}},
}
MOVES.update(throw_moves(damage=100))

# her punches are cuts with the blade - the reach is the point
OWN_NORMALS = {
    "stand-x": ("thrust", ANIMATIONS["thrust"][0], dict(STAND, hits=[hit(2, 24, "light", -16)])),
    "stand-y": ("slash", ANIMATIONS["slash"][0], dict(STAND, hits=[hit(2, 46, "medium", -22, pause=(10, 10), hit_time=15, slide=10)])),
    "stand-z": ("overhead-cut", ANIMATIONS["overhead-cut"][0],
                dict(STAND, hits=[hit(3, 74, "hard", -30, pause=(13, 13), hit_time=18, slide=12)])),
    "crouch-x": ("low-thrust", ANIMATIONS["low-thrust"][0], dict(CROUCHING, hits=[hit(2, 20, "light", -14, guard="L", height="low")])),
    "crouch-y": ("shin-cut", ANIMATIONS["shin-cut"][0],
                 dict(CROUCHING, hits=[hit(2, 38, "medium", -16, guard="L", height="low", hit_time=15)])),
    "crouch-z": ("rising-cut", ANIMATIONS["rising-cut"][0],
                 dict(STAND, hits=[hit(2, 62, "up", -10, pause=(12, 12), hit_time=20, knockdown=True, lift=-34, air=(-10, -32))])),
    "air-z": ("air-cut", ANIMATIONS["air-cut"][0], {"stance": "air", "physics": "air",
                                                   "hits": [hit(2, 52, "hard", -18, guard="HA", pause=(12, 12))]}),
}
NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), HAMON_A, own=OWN_NORMALS)
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)

SPECIALS = [
    {"name": "Final Edge", "move": "final-edge", "power": 3000,
     "inputs": [{"command": "D, F, D, F, y", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "Thousand Folds", "move": "thousand-folds", "power": 1000,
     "inputs": [{"command": "D, B, x", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Edge Line", "move": "edge-line", "note": "A lunge - the blade reaches half the screen",
     "inputs": [{"command": "D, F, x", "time": 15}]},
    {"name": "Wind Cut", "move": "wind-cut", "note": "The cut flies on across the screen",
     "inputs": [{"command": "D, F, z", "time": 15}]},
    {"name": "Mirror Guard", "move": "mirror-guard", "note": "Parry - get hit as she raises the blade and she cuts back",
     "inputs": [{"command": "D, B, y", "time": 15}]},
    {"name": "Crescent", "move": "crescent", "note": "Rising cut - knocks jumpers down",
     "inputs": [{"command": "D, D, z", "time": 15}]},
    {"name": "Clean Cut", "move": "clean-cut", "meltdown": True, "inputs": [{"command": "F, B, F, y", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

STATS = {
    "life": 950, "power": 3000, "attack": 100, "defence": 100,
    "groundBack": 56, "groundFront": 60, "height": 240,
    "walkForward": 10, "walkBack": -9.2, "runForward": 20, "runBack": [-18.4, -15.2],
    "jumpUp": -33.6, "jumpForward": 10.4, "jumpBack": -10.4, "gravity": 1.76,
    "standFriction": 0.85, "crouchFriction": 0.82,
}

# Edge Line EX: down, forward + LP + MP. Further, harder, and off the wall.
MOVES["edge-line-ex"] = enhanced_move(
    MOVES["edge-line"], damage=[100],
    changes={"steps": [{"frame": 2, "velocity": [38, None]}, {"frame": 4, "velocity": [4, None]},
                       {"frame": 5, "velocity": [0, None]}]},
    last_hit={"knockdown": True, "wallBounce": True, "groundVelocity": [-30, -20], "airVelocity": [-28, -22],
              "pause": [14, 16], "chip": 10})
SPECIALS = special_order(insert_before(SPECIALS, "Edge Line", enhanced_special("Edge Line EX", "edge-line-ex", "D, F, x+y")))

COMBOS = [
    {"name": "Thrust, lunge", "steps": ["stand-x", "Edge Line"], "note": "Cancel the thrust into Edge Line as it lands"},
    {"name": "Shin cut, wind", "steps": ["crouch-y", "Wind Cut"], "note": "Low, then the cut flies out point-blank"},
    {"name": "Thousand folds", "steps": ["stand-y", "forge"], "note": "Needs 1 bar - press Forge as the slash lands"},
]


def wind_cut_frames():
    """The Wind Cut in flight: a thin white-blue crescent with a faint trail."""
    from PIL import ImageFilter
    frames = []
    for i in range(3):
        size, axis = (240, 220), (120, 110)
        glow = Image.new("RGBA", size, (0, 0, 0, 0))
        ImageDraw.Draw(glow).arc([40, 20, 170, 200], -70, 70, fill=(150, 190, 255, 200), width=26)
        glow = glow.filter(ImageFilter.GaussianBlur(10))
        wave = Image.new("RGBA", size, (0, 0, 0, 0))
        d = ImageDraw.Draw(wave)
        d.arc([30 - i * 4, 24, 160 - i * 4, 196], -64, 64, fill=(170, 200, 255, 120), width=10)
        d.arc([46, 28, 176, 192], -62, 62, fill=(240, 244, 255, 255), width=8)
        frames.append((Image.alpha_composite(glow, wave), 3, [[-20, -80, 56, 80]]))
    return frames, axis


def main():
    write_fighter(
        "hamon",
        {"name": "Hamon", "displayName": "Hamon",
         "profile": {
             "forgeName": "HAMON", "realName": "Sayo Mibu", "style": "Precision blade",
             "bio": "The last student of a sword school Cindrex bought and closed. They made her head of security, "
                    "until she found out what the school's old forge was being used for. She has never missed a cut "
                    "she meant to make."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Hamon - frames painted from their rig in art/fighters/hamon (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/hamon/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/hamon/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)
    frames, axis = wind_cut_frames()
    add_effect_animation("hamon", "wind-cut-wave", frames, axis)


if __name__ == "__main__":
    main()
