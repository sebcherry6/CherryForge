"""
Adds the throw animations ("throw", "throw-back", and "thrown" for being thrown) and the two throw
moves to the greybox fighters that already exist, without regenerating them - so anything tuned
in the hitbox editor stays as it is. A one-off for fighters made before throws existed; the
make_*_greybox.py scripts include throws from now on.

    python tools/add_throws.py
"""
from greybox import add_to_fighter, throw_animations, throw_moves, standard_animations
import make_temper_greybox as temper
import make_grind_greybox as grind
import make_enforcer_greybox as enforcer


def main():
    for folder, module, damage in (("temper", temper, 110), ("grind", grind, 120), ("cindrex-enforcer", enforcer, 80)):
        animations = throw_animations()
        animations["thrown"] = standard_animations()["thrown"]
        add_to_fighter(folder, module.BODY, animations, throw_moves(damage))


if __name__ == "__main__":
    main()
