"""
Adds each greybox fighter's suggested combos (shown in the pause menu's move list) to its
fighter.json, leaving everything else alone. A one-off: the make_*_greybox scripts include them now.

    python tools/add_combos.py
"""
import json
import os
from greybox import ROOT, compact
import make_temper_greybox as temper
import make_grind_greybox as grind
import make_enforcer_greybox as enforcer


def main():
    for folder, module in (("temper", temper), ("grind", grind), ("cindrex-enforcer", enforcer)):
        path = os.path.join(ROOT, "content", "fighters", folder, "fighter.json")
        with open(path, encoding="utf-8") as f:
            fighter = json.load(f)
        fighter["combos"] = module.COMBOS
        with open(path, "w", encoding="utf-8") as f:
            f.write(compact(fighter) + "\n")
        print(f"{folder}: {len(module.COMBOS)} combos")


if __name__ == "__main__":
    main()
