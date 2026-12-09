"""
Writes tests/CherryForge.Core.Tests/Fixtures/rig-layout.json: for a few fighters and frames, every joint of
the skeleton and where every part goes, worked out by tools/rig.py. The game's own version of the same
sums (CherryForge.Core.Rigs) is tested against it, so a live fighter can't drift from their baked frames.

    python tools/export_rig_check.py

Run it again after changing the maths in greybox.py or rig.py (and change the C# to match).
"""
import json
import os

from greybox import ROOT, skeleton
from rig import Rig, load_poses

CHECKS = {
    # one of everything: standing, a kick, lying down, a jump, an impact, a weapon, a big body
    "temper": ["stand-1", "high-kick-2", "lie-down-1", "jump-forward-2", "jab-2"],
    "hamon": ["stand-1", "air-cut-1", "crouch-1"],
    "kiln": ["stand-1", "win-4"],
    "cindrex-enforcer": ["baton-jab-2"],
}


def main():
    out = {}
    for fighter, sprites in CHECKS.items():
        rig = Rig.load(fighter)
        body, poses = load_poses(fighter)
        with open(os.path.join(ROOT, "content", "fighters", fighter, "fighter.json"), encoding="utf-8") as f:
            data = json.load(f)
        from rig import impact_sprites
        impacts = impact_sprites(data.get("animations", {}), data.get("moves", {}))
        entries = {}
        for sprite in sprites:
            p, active = poses[sprite]
            joints = {k: [round(v[0], 6), round(v[1], 6)] for k, v in skeleton(p, body).items()}
            parts = rig.layout(p, body, sprite, active, impact=sprite in impacts)
            entries[sprite] = {
                "impact": sprite in impacts,
                "joints": joints,
                "parts": [{**part, "x": round(part["x"], 6), "y": round(part["y"], 6),
                           "angle": round(part["angle"], 8), "scale": round(part["scale"], 8)} for part in parts],
            }
        out[fighter] = entries

    path = os.path.join(ROOT, "tests", "CherryForge.Core.Tests", "Fixtures", "rig-layout.json")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(out, f, indent=1)
        f.write("\n")
    print(f"{sum(len(v) for v in out.values())} frames -> {path}")


if __name__ == "__main__":
    main()
