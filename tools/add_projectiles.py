"""
Adds the Cindrex Enforcer's Stun Round (the first projectile) to the existing Enforcer without
regenerating him - his shooting animation, the bolt itself, the move and its input.
A one-off: make_enforcer_greybox.py includes it from now on.

    python tools/add_projectiles.py
"""
from greybox import add_to_fighter, add_effect_animation
import make_enforcer_greybox as enforcer


def main():
    special = next(s for s in enforcer.SPECIALS if s["move"] == "stun-round")
    add_to_fighter("cindrex-enforcer", enforcer.BODY, {"stun-shot": enforcer.ANIMATIONS["stun-shot"]},
                   {"stun-round": enforcer.MOVES["stun-round"]}, [special])
    frames, axis = enforcer.stun_round_frames()
    add_effect_animation("cindrex-enforcer", "stun-round-bolt", frames, axis)


if __name__ == "__main__":
    main()
