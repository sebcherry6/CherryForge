"""
Gives every playable fighter ki moves and turns their Heartfire and Meltdown into cinematics.

    python tools/add_ki_and_cinematics.py

For each fighter it adds, without touching anything else in their fighter.json:
  - "charge"   - powering up (hold Forge + down). The game looks for this name.
  - "ki-blast" - a ball of ki from both hands (D, F, Forge - one bar of ki)
  - "ki-beam"  - a beam that keeps hitting (D, B, F, Forge - three bars of ki)
  - a "cinematic" on their Heartfire: once its first hit lands the fight stops and a scripted beat-down
    plays out, built from the fighter's own moves
  - a "cinematic" on their Meltdown: a worse beat-down that ends in the Meltdown's finish

Safe to run again: everything it adds is replaced, nothing else changes.
"""
import importlib
import json
import os
import sys

from greybox import ROOT, add_to_fighter, compact, mix, pose, skeleton, through

FIGHTERS = {
    # id: (greybox module, ki colour)
    "temper": ("make_temper_greybox", (255, 150, 70)),
    "grind": ("make_grind_greybox", (255, 60, 40)),
    "arc": ("make_arc_greybox", (90, 200, 255)),
    "kiln": ("make_kiln_greybox", (255, 110, 30)),
    "hamon": ("make_hamon_greybox", (210, 235, 255)),
    "solder": ("make_solder_greybox", (130, 255, 110)),
    "quench": ("make_quench_greybox", (140, 240, 255)),
    "alloy": ("make_alloy_greybox", (255, 60, 100)),
    "flux": ("make_flux_greybox", (190, 90, 255)),
    "anvil": ("make_anvil_greybox", (255, 190, 60)),
    "crucible": ("make_crucible_greybox", (255, 215, 90)),
}

# ---- poses --------------------------------------------------------------------------------------
# powering up: low wide stance, fists clenched down by the hips, head thrown back
CHARGE_A = pose(t=-6, h=-24, fs=-26, fe=104, bs=-30, be=110, fh=62, fk=-86, bh=16, bk=-84)
CHARGE_B = pose(t=-2, h=-32, fs=-32, fe=116, bs=-36, be=120, fh=66, fk=-94, bh=18, bk=-92)
# both hands cupped at the back hip, gathering it...
KI_GATHER = pose(t=-12, h=-6, fs=-46, fe=96, bs=-54, be=100, fh=34, fk=-30, bh=-36, bk=-16)
# ...and thrown forward with both palms
KI_THRUST = pose(t=20, h=6, fs=92, fe=-2, bs=86, be=4, fh=42, fk=-14, bh=-42, bk=-6)
KI_HOLD = dict(KI_THRUST, t=24, h=4, fk=-20)


def ki_animations():
    return {
        "charge": ([(CHARGE_A, 5, None), (CHARGE_B, 5, None), (mix(CHARGE_A, CHARGE_B, 0.5), 4, None)], 0),
        "ki-blast": ([(mix(KI_GATHER, pose(), 0.4), 4, None), (KI_GATHER, 8, None), (KI_THRUST, 4, None),
                      (KI_HOLD, 12, None), (mix(KI_HOLD, pose(t=6, h=4, fs=40, fe=100, bs=25, be=110), 0.5), 6, None)], 0),
        "ki-beam": ([(mix(KI_GATHER, pose(), 0.4), 4, None), (KI_GATHER, 22, None), (KI_THRUST, 4, None),
                     (KI_HOLD, 44, None), (mix(KI_HOLD, pose(t=6, h=4, fs=40, fe=100, bs=25, be=110), 0.5), 10, None)], 0),
    }


def hands(p, body):
    """Where the two fists meet in a pose, in the fighter's pixels from their feet (x forward, y down),
    pushed out by a fist's width so it's the palms, not the knuckles."""
    s = skeleton(p, body)
    x = (s["f_fist"][0] + s["b_fist"][0]) / 2 + body.width["fist"]
    y = (s["f_fist"][1] + s["b_fist"][1]) / 2
    return [round(x), -round(y)]


def ki_moves(colour, body):
    colour = list(colour)
    # the shot comes out of the palms in the pose that throws it, and gathers between them before that
    blast_from, beam_from = hands(KI_THRUST, body), hands(KI_HOLD, body)
    gather = hands(KI_GATHER, body)
    return {
        "ki-blast": {
            "animation": "ki-blast", "stance": "stand", "physics": "stand", "velocity": [0, 0],
            "projectile": {
                "frame": 3, "offset": blast_from, "velocity": [21, 0], "life": 110,
                "energy": {"colour": colour, "size": 34, "kind": "orb", "gather": gather},
                "box": [-34, -34, 34, 34],
                "hit": {"damage": 70, "chip": 10, "guard": "MA", "pause": [6, 10], "strength": "hard",
                        "hitTime": 18, "groundVelocity": [-9, 0], "airVelocity": [-5, -7]}
            }
        },
        "ki-beam": {
            "animation": "ki-beam", "stance": "stand", "physics": "stand", "velocity": [0, 0], "superPause": 10,
            "projectile": {
                "frame": 3, "offset": beam_from, "velocity": [24, 0], "life": 52,
                "energy": {"colour": colour, "size": 50, "kind": "beam", "gather": gather},
                "box": [-70, -50, 70, 50],
                "hits": 6, "every": 5,
                "hit": {"damage": 36, "chip": 6, "guard": "MA", "pause": [3, 5], "strength": "hard",
                        "hitTime": 14, "groundVelocity": [-5, 0], "airVelocity": [-8, -9], "knockdown": True}
            }
        },
    }


KI_SPECIALS = [
    {"name": "Ki Beam", "move": "ki-beam", "ki": 3000, "note": "A beam that keeps hitting - three bars of ki",
     "inputs": [{"command": "D, B, F, forge", "time": 25}]},
    {"name": "Ki Blast", "move": "ki-blast", "ki": 1000, "note": "A ball of ki - one bar",
     "inputs": [{"command": "D, F, forge", "time": 20}]},
]


# ---- cinematics ---------------------------------------------------------------------------------

def beat(ticks, attacker=None, victim=None, gap=0, lift=0, attacker_lift=0, glide=4, damage=0, fx=(), zoom=1.0):
    b = {"ticks": int(ticks)}
    if attacker: b["attacker"] = attacker
    if victim: b["victim"] = victim
    if gap: b["gap"] = gap
    if lift: b["lift"] = lift
    if attacker_lift: b["attackerLift"] = attacker_lift
    if glide != 4: b["glide"] = glide
    if damage: b["damage"] = int(damage)
    if fx: b["fx"] = list(fx)
    if zoom != 1.0: b["zoom"] = zoom
    return b


def share(total, weights):
    """Splits total damage across the beats by weight, whole numbers that add up exactly."""
    raw = [total * w / sum(weights) for w in weights]
    out = [int(r) for r in raw]
    out[-1] += total - sum(out)
    return out


def heartfire_cinematic(fighter, heartfire, forge_art):
    moves, anims = fighter["moves"], fighter["animations"]

    def anim(move):
        return moves[move]["animation"] if move in moves else None

    def length(name, at_least=10):
        return max(at_least, sum(f["ticks"] for f in anims[name]["frames"])) if name in anims else at_least

    hits = [h["damage"] for h in heartfire.get("hits", [])]
    first = hits[0] if hits else 0
    total = max(220, sum(hits) - first) if hits else 300
    d = share(total, [9, 4, 5, 6, 14, 6, 12, 16, 28])

    heavy, jab, straight = anim("stand-z"), anim("stand-x"), anim("stand-y")
    low, uppercut = anim("crouch-b"), anim("crouch-z")
    air_kick, air_punch = anim("air-c"), anim("air-z")
    art = anim(forge_art) if forge_art else heavy

    return {
        "launch": [-14, -15],
        "beats": [
            beat(length(heavy), heavy, "hit-high-hard", gap=95, damage=d[0], fx=["blackout", "flash", "zoom"], zoom=1.35),
            beat(length(jab), jab, "hit-high-light", gap=85, damage=d[1], fx=["shake"], zoom=1.4),
            beat(length(straight), straight, "hit-high-medium", gap=85, damage=d[2], fx=["shake", "blood"], zoom=1.4),
            beat(length(low), low, "hit-low-hard", gap=90, damage=d[3], fx=["shake", "blood"], zoom=1.4),
            beat(length(art, 24), art, "hit-high-hard", gap=100, damage=d[4], fx=["flash", "speedlines", "blood"], zoom=1.5),
            beat(length(uppercut), uppercut, "fall", gap=75, lift=60, glide=6, damage=d[5], fx=["shake", "blood"], zoom=1.35),
            beat(14, "jump-up", "fall", gap=60, lift=300, attacker_lift=270, glide=12, fx=["speedlines"], zoom=1.25),
            beat(length(air_kick), air_kick, "fall", gap=70, lift=310, attacker_lift=290, glide=3, damage=d[6],
                 fx=["impact", "flash", "blood"], zoom=1.45),
            beat(28, air_punch, "bounce", gap=70, lift=0, attacker_lift=110, glide=5, damage=d[7],
                 fx=["slam", "impact", "xray", "blood"], zoom=1.65),
            beat(length("ki-blast") + 12, "ki-blast", "fall", gap=140, attacker_lift=0, lift=20, glide=8, damage=d[8],
                 fx=["energy", "flash", "impact", "blackout"], zoom=1.25),
        ],
    }


def meltdown_cinematic(fighter, meltdown, forge_art):
    moves, anims = fighter["moves"], fighter["animations"]

    def anim(move):
        return moves[move]["animation"] if move in moves else None

    def length(name, at_least=10):
        return max(at_least, sum(f["ticks"] for f in anims[name]["frames"])) if name in anims else at_least

    finish = moves[meltdown].get("finish", {})
    finisher = moves[meltdown]["animation"]
    # the Meltdown's own killing animation goes last; its finish frame is where the effect would fire
    frames = anims[finisher]["frames"]
    upto = finish.get("frame", len(frames))
    finish_ticks = max(20, sum(f["ticks"] for f in frames[:upto]) + 16)
    gap = finish.get("range", 120)

    heavy, knee, uppercut = anim("stand-z"), anim("stand-b"), anim("crouch-z")
    throw = anim("throw")
    art = anim(forge_art) if forge_art else heavy

    return {
        "beats": [
            beat(20, "taunt" if "taunt" in anims else None, "dazed", gap=110, fx=["blackout", "zoom"], zoom=1.5),
            beat(length(heavy), heavy, "hit-high-hard", gap=90, fx=["xray", "impact", "blood"], zoom=1.75),
            beat(length(uppercut), uppercut, "hit-crouch-hard", gap=80, fx=["shake", "blood"], zoom=1.5),
            beat(length(knee), knee, "hit-high-hard", gap=80, fx=["xray", "impact", "blood"], zoom=1.8),
            beat(max(28, length(throw)), throw, "thrown", gap=70, lift=40, glide=8, fx=["slam", "shake", "blood"], zoom=1.4),
            beat(length(art, 24), art, "hit-high-hard", gap=100, lift=0, fx=["flash", "speedlines", "blood"], zoom=1.55),
            beat(finish_ticks, finisher, "dazed", gap=gap, fx=["energy", "flash", "impact", "blackout"], zoom=1.6),
        ],
    }


# --json: only rewrite the ki moves' numbers in fighter.json, without redrawing any sprites
JSON_ONLY = "--json" in sys.argv


def patch_ki_moves(folder, moves):
    path = os.path.join(ROOT, "content", "fighters", folder, "fighter.json")
    with open(path, encoding="utf-8") as f:
        fighter = json.load(f)
    fighter["moves"].update(moves)
    with open(path, "w", encoding="utf-8") as f:
        f.write(compact(fighter) + "\n")
    print(f"{folder}: ki moves from {moves['ki-beam']['projectile']['offset']}")


def main():
    for folder, (module_name, colour) in FIGHTERS.items():
        module = importlib.import_module(module_name)
        if JSON_ONLY:
            patch_ki_moves(folder, ki_moves(colour, module.BODY))
            continue
        add_to_fighter(folder, module.BODY, ki_animations(), ki_moves(colour, module.BODY), KI_SPECIALS)

        path = os.path.join(ROOT, "content", "fighters", folder, "fighter.json")
        with open(path, encoding="utf-8") as f:
            fighter = json.load(f)
        specials = fighter["specials"]
        heartfire = next((s["move"] for s in specials if s.get("power") == 3000), None)
        meltdown = next((s["move"] for s in specials if s.get("meltdown")), None)
        forge_art = next((s["move"] for s in specials if s.get("power") == 1000 and not s.get("enhanced")), None)

        if heartfire:
            fighter["moves"][heartfire]["cinematic"] = heartfire_cinematic(fighter, fighter["moves"][heartfire], forge_art)
        if meltdown:
            fighter["moves"][meltdown]["cinematic"] = meltdown_cinematic(fighter, meltdown, forge_art)

        with open(path, "w", encoding="utf-8") as f:
            f.write(compact(fighter) + "\n")
        print(f"{folder}: ki moves, cinematics on {heartfire} and {meltdown}")


if __name__ == "__main__":
    main()
