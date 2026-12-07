"""
Gives the fighters that already exist all six buttons standing, crouching and in the air, and moves
their special inputs to arrows only (down, forward instead of down, down-forward, forward) - without
regenerating them, so hitbox edits made in the editor stay.

A one-off: the make_*_greybox.py scripts include all of this from now on.

    python tools/add_six_buttons.py
"""
import json
import os
from greybox import ROOT, add_to_fighter, compact
import make_temper_greybox as temper
import make_grind_greybox as grind
import make_arc_greybox as arc
import make_kiln_greybox as kiln
import make_enforcer_greybox as enforcer


def main():
    for folder, module in (("temper", temper), ("grind", grind), ("arc", arc), ("kiln", kiln),
                           ("cindrex-enforcer", enforcer)):
        # the new normals, and every special again (same moves, new inputs, EX before Forge Arts)
        add_to_fighter(folder, module.BODY, module.NEW_ANIMATIONS, module.NEW_MOVES, module.SPECIALS)

        # the combos list again too (Temper's low kick moved)
        path = os.path.join(ROOT, "content", "fighters", folder, "fighter.json")
        with open(path, encoding="utf-8") as f:
            fighter = json.load(f)
        fighter["combos"] = module.COMBOS
        with open(path, "w", encoding="utf-8") as f:
            f.write(compact(fighter) + "\n")


if __name__ == "__main__":
    main()
