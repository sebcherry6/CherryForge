"""
Makes Flux's greybox: Subject 00, the first person the Forge Protocol ever tested on the Heart.
Nobody knows what's left of who they were. Unknown - teleports, shards of the Heart, and an
overclock that makes them faster than they should be able to move.

Same mannequin as Temper, tall and too thin, nearly black with a Heart-crimson visor and hands.
Run this again only to throw the folder away - it rewrites content/fighters/flux completely.

    python tools/make_flux_greybox.py
"""
from greybox import *

BODY = Body(
    thigh=92, shin=92, torso=108, head=22, upper_arm=66, forearm=64,
    width={"torso": 38, "thigh": 24, "shin": 20, "upper": 19, "fore": 17, "fist": 15, "foot": 12},
    back=(22, 18, 22, 255), main=(40, 30, 36, 255), front=(60, 46, 54, 255),
    visor=(227, 50, 85, 255), fists=(255, 85, 117, 255))

# ---- poses --------------------------------------------------------------------------------
# no guard at all - arms hanging, head tilted, swaying like something's wrong

FLUX_A = pose(t=-4, h=18, fs=14, fe=24, bs=6, be=30, fh=10, fk=-8, bh=-12, bk=-6)
FLUX_B = dict(FLUX_A, t=-2, h=26, fs=18, bs=2)

def flux_walk(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return dict(FLUX_A, h=18 + 6 * s, fh=18 * s, fk=-8 - 22 * max(0, -c), bh=-18 * s, bk=-8 - 22 * max(0, c))

CAST_WIND = pose(t=-8, h=10, fs=-20, fe=60, bs=10, be=30, fh=12, fk=-10, bh=-14, bk=-8)
CAST = pose(t=18, h=4, fs=96, fe=-6, bs=10, be=30, fh=26, fk=-14, bh=-26, bk=-6)
# a phase: folds in on itself, is gone, unfolds somewhere else
FOLD = pose(t=30, h=30, fs=-30, fe=150, bs=-30, be=150, fh=40, fk=-80, bh=-10, bk=-60)
OVERCLOCK = pose(t=-20, h=-30, fs=150, fe=20, bs=140, be=26, fh=14, fk=-10, bh=-16, bk=-8)

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    "stand": ([(FLUX_A, 12, None), (mix(FLUX_A, FLUX_B, 0.5), 10, None), (FLUX_B, 14, None), (mix(FLUX_A, FLUX_B, 0.5), 10, None)], 0),
    "walk-forward": (cycle(flux_walk, 8, 6), 0),
    "walk-back": (cycle(lambda t: flux_walk(1 - t), 8, 6), 0),

    "heart-shard": ([(CAST_WIND, 6, None), (CAST, 4, None), (dict(CAST, t=22), 12, None), (mix(CAST, FLUX_A, 0.5), 6, None),
                     (FLUX_A, 3, None)], 0),
    "phase": ([(FOLD, 5, None), (FOLD, 9, None), (mix(FOLD, FLUX_A, 0.5), 5, None), (FLUX_A, 5, None)], 0),
    "overclock": ([(mix(FLUX_A, OVERCLOCK, 0.5), 5, None), (OVERCLOCK, 20, None), (dict(OVERCLOCK, h=-36), 10, None),
                   (mix(OVERCLOCK, FLUX_A, 0.5), 6, None)], 0),
    "arrhythmia": ([(FOLD, 6, None), (FOLD, 6, None), (CAST, 3, "f_fist"), (STRAIGHT_OUT, 3, "b_fist"), (CAST, 3, "f_fist"),
                    (UPPER_WIND, 4, None), (UPPER_OUT, 7, "f_fist"), (mix(UPPER_OUT, FLUX_A, 0.5), 12, None), (FLUX_A, 5, None)], 0),
    "flatline": ([(dict(FLUX_A, h=-12), 10, None), (FOLD, 6, None), (CAST, 3, "f_fist"), (STRAIGHT_OUT, 3, "b_fist"),
                  (CAST, 3, "f_fist"), (STRAIGHT_OUT, 3, "b_fist"), (FOLD, 6, None), (CAST, 3, "f_fist"), (UPPER_WIND, 6, None),
                  (UPPER_OUT, 8, "f_fist"), (dict(UPPER_OUT, h=20), 18, None), (FLUX_A, 8, None)], 0),
    # the Meltdown: a hand on their chest and the Heart pours through until they run like wax
    "feedback": ([(CAST_WIND, 14, None), (CAST, 8, "f_fist"), (dict(CAST, t=22), 6, "f_fist"), (dict(CAST, t=24, h=14), 56, "f_fist"),
                  (mix(CAST, FLUX_A, 0.4), 10, None), (FLUX_A, 20, None)], 0),
})
# the phases and Arrhythmia's opening use the same fold, each in its own animation
ANIMATIONS["phase-step"] = ANIMATIONS["phase"]
ANIMATIONS["phase-back"] = ANIMATIONS.pop("phase")

STAND = {"stance": "stand", "physics": "stand", "velocity": [0, 0]}

MOVES = {
    "taunt": {"animation": "taunt", **STAND},
    # Heart Shard: a splinter of the Heart, thrown at chest height
    "heart-shard": {"animation": "heart-shard", **STAND, "power": 50,
                    "projectile": {"frame": 2, "animation": "heart-shard-flight", "offset": [200, -260], "velocity": [18, 0],
                                   "life": 90, "hit": hit(1, 48, "medium", -16, pause=(8, 10), hit_time=16, chip=5)}},
    # Phase Step / Phase Back: gone on frame 2 and back a long way forward (or back) - nothing can hit them in between
    "phase-step": {"animation": "phase-step", "stance": "stand", "physics": "none", "velocity": [0, 0], "power": 30,
                   "steps": [{"frame": 2, "move": [240, None]}]},
    "phase-back": {"animation": "phase-back", "stance": "stand", "physics": "none", "velocity": [0, 0], "power": 30,
                   "steps": [{"frame": 2, "move": [-240, None]}]},
    # Overclock: a quarter faster and a tenth harder for five seconds
    "overclock": {"animation": "overclock", **STAND, "buff": {"ticks": 300, "speed": 125, "damage": 110}},
    "arrhythmia": {"animation": "arrhythmia", **STAND, "power": -1000, "superPause": 20,
                   "steps": [{"frame": 2, "move": [180, None]}],
                   "hits": [hit(3, 30, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                            hit(4, 30, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                            hit(5, 30, "medium", -6, pause=(6, 8), hit_time=22, chip=3),
                            hit(7, 86, "up", -12, pause=(14, 16), hit_time=26, knockdown=True, lift=-38, air=(-12, -36), chip=8)]},
    "flatline": {"animation": "flatline", **STAND, "power": -3000, "superPause": 45,
                 "steps": [{"frame": 2, "move": [200, None]}, {"frame": 7, "move": [60, None]}],
                 "hits": [hit(3, 40, "medium", -4, pause=(6, 8), hit_time=34, chip=4),
                          hit(4, 34, "medium", -4, pause=(5, 6), hit_time=34, chip=3),
                          hit(5, 34, "medium", -4, pause=(5, 6), hit_time=34, chip=3),
                          hit(6, 34, "medium", -4, pause=(5, 6), hit_time=34, chip=3),
                          hit(8, 34, "medium", -4, pause=(5, 6), hit_time=34, chip=3),
                          hit(10, 140, "up", -14, pause=(20, 24), hit_time=30, knockdown=True, lift=-42, air=(-12, -42), chip=12)]},
    "feedback": {"animation": "feedback", **STAND, "finish": {"frame": 3, "effect": "melt", "range": 180}},
}
MOVES.update(throw_moves(damage=100))

NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), FLUX_A, speed=0.95)
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)

SPECIALS = [
    {"name": "Flatline", "move": "flatline", "power": 3000,
     "inputs": [{"command": "D, F, D, F, z", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "Arrhythmia", "move": "arrhythmia", "power": 1000,
     "inputs": [{"command": "D, B, x", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Heart Shard", "move": "heart-shard", "note": "Throws a splinter of the Heart across the screen",
     "inputs": [{"command": "D, F, x", "time": 15}]},
    {"name": "Phase Step", "move": "phase-step", "note": "Vanishes and reappears a long way forward - can go through them",
     "inputs": [{"command": "D, F, a", "time": 15}]},
    {"name": "Phase Back", "move": "phase-back", "note": "Vanishes and reappears a long way back",
     "inputs": [{"command": "D, B, a", "time": 15}]},
    {"name": "Overclock", "move": "overclock", "note": "A quarter faster and hits harder for 5 seconds",
     "inputs": [{"command": "D, D, y", "time": 15}]},
    {"name": "Feedback", "move": "feedback", "meltdown": True, "inputs": [{"command": "F, B, F, x", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

STATS = {
    "life": 940, "power": 3000, "attack": 100, "defence": 100,
    "groundBack": 52, "groundFront": 56, "height": 248,
    "walkForward": 8.8, "walkBack": -8.8, "runForward": 18.4, "runBack": [-18, -15.2],
    "jumpUp": -34.4, "jumpForward": 10.4, "jumpBack": -10.4, "gravity": 1.68,
    "standFriction": 0.85, "crouchFriction": 0.82,
}

# Heart Shard EX: down, forward + LP + MP. Faster, harder, and it knocks them down.
_ex_shard = json.loads(json.dumps(MOVES["heart-shard"]["projectile"]))
_ex_shard.update({"velocity": [24, 0]})
_ex_shard["hit"].update({"damage": 76, "knockdown": True, "groundVelocity": [-26, -18], "airVelocity": [-24, -20], "chip": 8})
MOVES["heart-shard-ex"] = enhanced_move(MOVES["heart-shard"], changes={"projectile": _ex_shard})
SPECIALS = special_order(insert_before(SPECIALS, "Heart Shard", enhanced_special("Heart Shard EX", "heart-shard-ex", "D, F, x+y")))

COMBOS = [
    {"name": "Jab, shard", "steps": ["stand-x", "Heart Shard"], "note": "The shard comes out point-blank"},
    {"name": "Phase in, sweep", "steps": ["Phase Step", "crouch-c"], "note": "Reappear next to them and sweep before they react"},
    {"name": "Arrhythmia", "steps": ["stand-y", "forge"], "note": "Needs 1 bar - press Forge as the punch lands"},
]

# frames where Flux isn't there: no hurt boxes, and the drawing fades almost to nothing
VANISHED = {"phase-step": [2], "phase-back": [2], "arrhythmia": [2], "flatline": [2, 7]}


def heart_shard_frames():
    """The Heart Shard in flight: a jagged crimson crystal with a pink glow."""
    from PIL import ImageFilter
    frames = []
    for i in range(3):
        size, axis = (200, 120), (100, 60)
        glow = Image.new("RGBA", size, (0, 0, 0, 0))
        ImageDraw.Draw(glow).ellipse([40, 30, 160, 90], fill=(227, 50, 85, 170))
        glow = glow.filter(ImageFilter.GaussianBlur(12))
        shard = Image.new("RGBA", size, (0, 0, 0, 0))
        d = ImageDraw.Draw(shard)
        tip = 150 + i * 4
        d.polygon([(60, 60), (100, 40), (tip, 58), (100, 80)], fill=(227, 50, 85, 255))
        d.polygon([(80, 60), (104, 48), (tip - 14, 58), (104, 70)], fill=(255, 85, 117, 255))
        d.line([(30 - i * 3, 60), (60, 60)], fill=(255, 85, 117, 140), width=4)
        frames.append((Image.alpha_composite(glow, shard), 3, [[-30, -18, 50, 18]]))
    return frames, axis


def vanish(folder):
    """Clears the hurt boxes on the vanished frames and fades their drawings to a ghost."""
    path = os.path.join(ROOT, "content", "fighters", folder, "fighter.json")
    with open(path, encoding="utf-8") as f:
        fighter = json.load(f)
    for animation, frames in VANISHED.items():
        for number in frames:
            frame = fighter["animations"][animation]["frames"][number - 1]
            frame["hurt"] = []
            sprite = os.path.join(ROOT, "content", "fighters", folder, "sprites", frame["sprite"] + ".png")
            image = Image.open(sprite).convert("RGBA")
            alpha = image.getchannel("A").point(lambda a: a * 18 // 100)
            image.putalpha(alpha)
            image.save(sprite)
    with open(path, "w", encoding="utf-8") as f:
        f.write(compact(fighter) + "\n")


def main():
    write_fighter(
        "flux",
        {"name": "Flux", "displayName": "Flux",
         "profile": {
             "forgeName": "FLUX", "realName": "Subject 00", "style": "Unknown",
             "bio": "The first person the Forge Protocol ever tested on the Heart. The records say they died on the "
                    "table. They didn't. Whatever walked out of sub-level nine doesn't remember a name - only the "
                    "Forge, and the way back to the Heart."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Flux - frames painted from their rig in art/fighters/flux (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/flux/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/flux/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)
    frames, axis = heart_shard_frames()
    add_effect_animation("flux", "heart-shard-flight", frames, axis)
    vanish("flux")


if __name__ == "__main__":
    main()
