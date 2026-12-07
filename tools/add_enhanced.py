"""
Adds the enhanced (EX) specials - Temper's Breaker EX and Grind's Body Shop EX - to the existing
fighters, leaving everything else in their fighter.json alone (so hitbox edits survive).
A one-off: the make_*_greybox scripts include them now.

    python tools/add_enhanced.py
"""
import json
import os
from greybox import ROOT, compact, insert_before
import make_temper_greybox as temper
import make_grind_greybox as grind


def add(folder, module, move, base_name):
    path = os.path.join(ROOT, "content", "fighters", folder, "fighter.json")
    with open(path, encoding="utf-8") as f:
        fighter = json.load(f)

    fighter["moves"][move] = module.MOVES[move]
    special = next(s for s in module.SPECIALS if s["move"] == move)
    fighter["specials"] = insert_before(fighter["specials"], base_name, special)

    with open(path, "w", encoding="utf-8") as f:
        f.write(compact(fighter) + "\n")
    print(f"{folder}: + {special['name']}")


def main():
    add("temper", temper, "breaker-ex", "Breaker")
    add("grind", grind, "body-shop-ex", "Body Shop")


if __name__ == "__main__":
    main()
