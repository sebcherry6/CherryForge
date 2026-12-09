"""
Makes Crucible's greybox: what the Forge Protocol was built to make. The Heart's champion, the boss at
the top of the Survival Circuit and waiting at the end of the story. Story-only - "npc" keeps him off
the character select screen (the Combat Lab still lets you practise against him).

Bigger than Anvil, black iron with molten seams, white-hot visor and glowing fists. Armour on his heavy
attacks, a grab that can't be broken, a slow molten core he throws and slag that bursts out of the floor.
Run this again only to throw the folder away - it rewrites content/fighters/crucible completely.

    python tools/make_crucible_greybox.py
"""
from greybox import *

BODY = Body(
    thigh=94, shin=92, torso=132, neck=8, head=28, upper_arm=76, forearm=72,
    width={"torso": 90, "thigh": 46, "shin": 36, "upper": 40, "fore": 34, "fist": 26, "foot": 22},
    back=(34, 26, 24, 255), main=(66, 48, 42, 255), front=(100, 70, 58, 255),
    visor=(255, 240, 200, 255), fists=(255, 140, 60, 255))

# ---- poses --------------------------------------------------------------------------------
# upright and still, arms loose - he doesn't need a guard

CRUCIBLE_A = pose(t=4, h=6, fs=24, fe=30, bs=18, be=36, fh=18, fk=-12, bh=-18, bk=-8)
CRUCIBLE_B = dict(CRUCIBLE_A, h=10, fs=28, bs=22)

def crucible_walk(phase):
    s = math.sin(phase * math.tau)
    c = math.cos(phase * math.tau)
    return dict(CRUCIBLE_A, t=6 + 2 * s, fh=16 * s + 6, fk=-12 - 18 * max(0, -c), bh=-16 * s - 6, bk=-12 - 18 * max(0, c))

CORE_WIND = pose(t=-10, h=-6, fs=150, fe=60, bs=140, be=66, fh=16, fk=-14, bh=-20, bk=-10)
CORE_THROW = pose(t=24, h=6, fs=92, fe=-4, bs=86, be=0, fh=30, fk=-16, bh=-30, bk=-6)
REACH = pose(t=30, h=-4, fs=90, fe=10, bs=84, be=14, fh=36, fk=-20, bh=-32, bk=-8)
HOLD = pose(t=-4, h=-10, fs=160, fe=10, bs=154, be=14, fh=14, fk=-10, bh=-22, bk=-12)
SLAM = pose(t=54, h=12, fs=86, fe=8, bs=80, be=10, fh=50, fk=-50, bh=-36, bk=-12)
POUR_SET = pose(t=34, h=-12, fs=60, fe=110, bs=40, be=120, fh=34, fk=-34, bh=-30, bk=-16)
POUR = pose(t=46, h=-14, fs=56, fe=120, bs=30, be=120, fh=52, fk=-18, bh=-46, bk=-4)
STOMP_LIFT = pose(t=-6, h=0, fs=40, fe=60, bs=30, be=60, fh=80, fk=-100, bh=-14, bk=-8)
STOMP = pose(t=10, h=4, fs=60, fe=40, bs=50, be=44, fh=24, fk=-10, bh=-20, bk=-8)
ERUPT = pose(t=-16, h=16, fs=176, fe=4, bs=168, be=8, fh=14, fk=-8, bh=-20, bk=-6)

ANIMATIONS = standard_animations()
ANIMATIONS.update(throw_animations())
ANIMATIONS.update({
    "stand": ([(CRUCIBLE_A, 16, None), (mix(CRUCIBLE_A, CRUCIBLE_B, 0.5), 12, None), (CRUCIBLE_B, 16, None),
               (mix(CRUCIBLE_A, CRUCIBLE_B, 0.5), 12, None)], 0),
    "walk-forward": (cycle(crucible_walk, 8, 7), 0),
    "walk-back": (cycle(lambda t: crucible_walk(1 - t), 8, 7), 0),

    "molten-core": ([(mix(CRUCIBLE_A, CORE_WIND, 0.5), 6, None), (CORE_WIND, 10, None), (CORE_THROW, 4, None),
                     (dict(CORE_THROW, t=28), 12, None), (mix(CORE_THROW, CRUCIBLE_A, 0.5), 8, None)], 0),
    "crucible-grip": ([(mix(CRUCIBLE_A, REACH, 0.5), 4, None), (REACH, 5, None), (HOLD, 18, None), (SLAM, 12, None),
                       (mix(SLAM, CRUCIBLE_A, 0.5), 10, None), (CRUCIBLE_A, 6, None)], 0),
    "pour": ([(POUR_SET, 8, None), (mix(POUR_SET, POUR, 0.5), 4, None), (POUR, 8, "f_fist"),
              (dict(POUR, t=42), 12, None), (mix(POUR, CRUCIBLE_A, 0.5), 8, None)], 0),
    # Eruption: he stamps and slag bursts up out of the floor in front of him
    "eruption": ([(STOMP_LIFT, 8, None), (STOMP, 4, None), (ERUPT, 8, "f_fist"), (dict(ERUPT, h=20), 12, None),
                  (mix(ERUPT, CRUCIBLE_A, 0.5), 8, None)], 0),
    "smelt": ([(dict(CRUCIBLE_A, h=-16), 6, None), (CORE_WIND, 8, None), (SLAM, 6, "f_fist"), (CORE_WIND, 6, None),
               (SLAM, 8, "f_fist"), (dict(SLAM, t=58), 14, None), (CRUCIBLE_A, 8, None)], 0),
    "heat-death": ([(dict(CRUCIBLE_A, h=-16), 12, None), (POUR_SET, 6, None), (POUR, 5, "f_fist"),
                    (CORE_WIND, 4, None), (SLAM, 4, "f_fist"), (CORE_WIND, 4, None), (SLAM, 4, "f_fist"),
                    (STOMP_LIFT, 6, None), (ERUPT, 10, "f_fist"), (dict(ERUPT, h=24), 18, None), (CRUCIBLE_A, 10, None)], 0),
    # the Meltdown: holds them up to the Heart in his chest until there's nothing left to hold
    "slag": ([(REACH, 12, None), (HOLD, 14, "f_fist"), (dict(HOLD, t=-8), 6, "f_fist"), (dict(HOLD, t=-10, h=-16), 56, "f_fist"),
              (mix(HOLD, CRUCIBLE_A, 0.4), 10, None), (CRUCIBLE_A, 20, None)], 0),
})

STAND = {"stance": "stand", "physics": "stand", "velocity": [0, 0]}

MOVES = {
    "taunt": {"animation": "taunt", **STAND},
    # Molten Core: a slow, huge ball of the Heart's fire
    "molten-core": {"animation": "molten-core", **STAND, "power": 50,
                    "projectile": {"frame": 3, "animation": "molten-core-flight", "offset": [210, -280], "velocity": [10, 0],
                                   "life": 200, "hit": hit(1, 80, "hard", -24, pause=(12, 14), hit_time=22, knockdown=True,
                                                           lift=-18, air=(-20, -20), chip=10)}},
    # Crucible Grip: can't be broken
    "crucible-grip": {"animation": "crucible-grip", **STAND, "power": 80,
                      "steps": [{"frame": 2, "velocity": [10, None]}, {"frame": 3, "velocity": [0, None]}],
                      "grab": command_grab(2, 200, velocity=(-18, -32), range=290)},
    # Pour: an armoured charge that walks through two hits
    "pour": {"animation": "pour", **STAND, "power": 60, "armour": armour(1, 3, hits=2),
             "steps": [{"frame": 2, "velocity": [24, None]}, {"frame": 4, "velocity": [2, None]}],
             "hits": [hit(3, 96, "hard", -30, pause=(14, 16), hit_time=22, knockdown=True, lift=-18, air=(-24, -20), chip=10,
                          wall_bounce=True)]},
    # Eruption: anti-air - slag bursts up out of the floor
    "eruption": {"animation": "eruption", **STAND, "power": 50,
                 "hits": [hit(3, 90, "up", -10, pause=(14, 16), hit_time=24, knockdown=True, lift=-44, air=(-10, -40), chip=8)]},
    "smelt": {"animation": "smelt", **STAND, "power": -1000, "superPause": 20, "armour": armour(1, 5, hits=3),
              "steps": [{"frame": 3, "velocity": [10, None]}, {"frame": 4, "velocity": [0, None]}],
              "hits": [hit(3, 80, "hard", -8, pause=(12, 14), hit_time=28, chip=8),
                       hit(5, 140, "hard", -40, pause=(18, 20), hit_time=30, knockdown=True, lift=-22, air=(-32, -24), chip=12,
                           wall_bounce=True)]},
    "heat-death": {"animation": "heat-death", **STAND, "power": -3000, "superPause": 50, "armour": armour(1, 3, hits=3),
                   "steps": [{"frame": 2, "velocity": [30, None]}, {"frame": 3, "velocity": [4, None]},
                             {"frame": 4, "velocity": [0, None]}],
                   "hits": [hit(3, 70, "hard", -4, pause=(10, 12), hit_time=36, chip=6),
                            hit(5, 60, "hard", -4, pause=(8, 10), hit_time=36, chip=6),
                            hit(7, 60, "hard", -4, pause=(8, 10), hit_time=36, chip=6),
                            hit(9, 180, "up", -16, pause=(24, 28), hit_time=36, knockdown=True, lift=-46, air=(-14, -44), chip=16)]},
    "slag": {"animation": "slag", **STAND, "finish": {"frame": 3, "effect": "melt", "range": 200}},
}
MOVES.update(throw_moves(damage=150))

NEW_ANIMATIONS, NEW_MOVES = full_normals(set(MOVES), CRUCIBLE_A, speed=1.1, power=1.2)
ANIMATIONS.update(NEW_ANIMATIONS)
MOVES.update(NEW_MOVES)
# his heavy punch and heavy kick are armoured on the wind-up - you can't just jab him out of them
for heavy in ("stand-z", "stand-c"):
    MOVES[heavy]["armour"] = armour(1, 2)

SPECIALS = [
    {"name": "Heat Death", "move": "heat-death", "power": 3000, "note": "Armoured as he charges in",
     "inputs": [{"command": "D, F, D, F, y", "time": 30}, {"command": "forge", "time": 1}]},
    {"name": "Smelt", "move": "smelt", "power": 1000, "note": "Armoured - walks through three hits",
     "inputs": [{"command": "D, B, x", "time": 15}, {"command": "forge", "time": 1}]},
    {"name": "Molten Core", "move": "molten-core", "note": "A slow ball of the Heart's fire - knocks down",
     "inputs": [{"command": "D, F, x", "time": 15}]},
    {"name": "Crucible Grip", "move": "crucible-grip", "note": "Command grab - can't be escaped",
     "inputs": [{"command": "D, B, a", "time": 15}]},
    {"name": "Pour", "move": "pour", "note": "Armoured charge - takes two hits and keeps going",
     "inputs": [{"command": "D, D, y", "time": 15}]},
    {"name": "Eruption", "move": "eruption", "note": "Slag bursts out of the floor - knocks jumpers down",
     "inputs": [{"command": "D, F, z", "time": 15}]},
    {"name": "Slag", "move": "slag", "meltdown": True, "inputs": [{"command": "F, B, F, y", "time": 20}]},
    {"name": "Dash", "move": "move-100", "inputs": [{"command": "F, F", "time": 10}]},
    {"name": "Hop back", "move": "move-105", "inputs": [{"command": "B, B", "time": 10}]},
]

# a boss: more life than anyone, harder hits, and he barely flinches
STATS = {
    "life": 1600, "power": 3000, "attack": 110, "defence": 110,
    "groundBack": 76, "groundFront": 80, "height": 256,
    "walkForward": 7.2, "walkBack": -6, "runForward": 15.2, "runBack": [-12, -10.4],
    "jumpUp": -28.8, "jumpForward": 7.6, "jumpBack": -7.6, "gravity": 1.84,
    "standFriction": 0.8, "crouchFriction": 0.78,
}

# Molten Core EX: down, forward + LP + MP. Faster, and it hurts more.
_ex_core = json.loads(json.dumps(MOVES["molten-core"]["projectile"]))
_ex_core.update({"velocity": [16, 0]})
_ex_core["hit"].update({"damage": 120, "wallBounce": True, "chip": 14})
MOVES["molten-core-ex"] = enhanced_move(MOVES["molten-core"], changes={"projectile": _ex_core})
SPECIALS = special_order(insert_before(SPECIALS, "Molten Core", enhanced_special("Molten Core EX", "molten-core-ex", "D, F, x+y")))

COMBOS = [
    {"name": "Punch, core", "steps": ["stand-y", "Molten Core"], "note": "The core comes out point-blank"},
    {"name": "Low kick, pour", "steps": ["crouch-b", "Pour"], "note": "Cancel the low kick into the charge"},
    {"name": "Smelt", "steps": ["stand-y", "forge"], "note": "Needs 1 bar - press Forge as the punch lands"},
]


def molten_core_frames():
    """The Molten Core in flight: a big white-hot ball inside an orange glow, dripping as it goes."""
    from PIL import ImageFilter
    frames = []
    for i in range(4):
        size, axis = (260, 220), (130, 110)
        glow = Image.new("RGBA", size, (0, 0, 0, 0))
        ImageDraw.Draw(glow).ellipse([40, 30, 220, 190], fill=(240, 91, 53, 170))
        glow = glow.filter(ImageFilter.GaussianBlur(20))
        core = Image.new("RGBA", size, (0, 0, 0, 0))
        d = ImageDraw.Draw(core)
        wobble = (i % 2) * 4
        d.ellipse([76 - wobble, 56, 184 + wobble, 164], fill=(255, 140, 60, 255))
        d.ellipse([96, 74 + wobble, 164, 142 - wobble], fill=(255, 224, 168, 255))
        d.ellipse([112, 90, 148, 126], fill=(255, 250, 235, 255))
        for j in range(3):
            x = 60 - j * 16 - i * 4
            d.ellipse([x, 104 + (j % 2) * 10, x + 12, 118 + (j % 2) * 10], fill=(255, 154, 77, 220))
        frames.append((Image.alpha_composite(glow, core), 4, [[-48, -48, 48, 48]]))
    return frames, axis


def main():
    write_fighter(
        "crucible",
        {"name": "Crucible", "displayName": "Crucible",
         "profile": {
             "forgeName": "CRUCIBLE", "realName": "Unknown", "style": "The Heart's champion", "npc": True,
             "bio": "What the Forge Protocol was built to make. Every fighter who lost in the Forge went into him. "
                    "He stands between the winner and the Heart, and nobody has ever got past."}},
        BODY, ANIMATIONS, STATS, MOVES, SPECIALS,
        "Crucible - frames painted from their rig in art/fighters/crucible (tools/bake_fighter.py).\n"
        "Original WebCherry content. Redraw the parts in art/fighters/crucible/parts, or put a whole\n"
        "hand-drawn frame in art/fighters/crucible/frames under the sprite's name, then bake again.\n",
        combos=COMBOS)
    frames, axis = molten_core_frames()
    add_effect_animation("crucible", "molten-core-flight", frames, axis)


if __name__ == "__main__":
    main()
