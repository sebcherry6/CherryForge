"""
Repaints a fighter's sprites from their painted rig (art/fighters/<id>/rig.json), using the poses
saved in art/fighters/<id>/poses.json. fighter.json isn't touched, so timing and any hitboxes tuned
in the editor stay exactly as they are - only the pictures change.

    python tools/bake_fighter.py temper            repaint every posed sprite
    python tools/bake_fighter.py temper jab        just the sprites whose name starts with "jab"
    python tools/bake_fighter.py temper --check    only check the rig, draw nothing
    python tools/bake_fighter.py temper --sheet    also save a contact sheet to tools/out/<id>-sheet.png

Without a rig.json the fighter is repainted as the greybox mannequin, so this also puts a fighter
back to greybox if you delete their rig.

Sprites that aren't posed (projectiles, effects) are left alone. A frame in art/fighters/<id>/frames
with a sprite's name replaces that sprite completely - that's how hand-drawn frames go in.
"""
import json
import os
import sys

from PIL import Image

from greybox import ROOT, render
from rig import Rig, impact_sprites, load_poses, poses_path


def main(args):
    if not args:
        print(__doc__)
        return 1
    fighter = args[0]
    check_only = "--check" in args
    sheet = "--sheet" in args
    prefixes = [a for a in args[1:] if not a.startswith("--")]

    out = os.path.join(ROOT, "content", "fighters", fighter)
    fighter_json = os.path.join(out, "fighter.json")
    if not os.path.exists(fighter_json):
        print(f"There's no fighter called '{fighter}' in content/fighters.")
        return 1
    if not os.path.exists(poses_path(fighter)):
        print(f"{fighter} has no poses.json yet - run their make_*_greybox.py once to record it.")
        return 1

    with open(fighter_json, encoding="utf-8") as f:
        data = json.load(f)
    in_fighter = {s["name"] for s in data["sprites"]}
    impacts = impact_sprites(data.get("animations", {}), data.get("moves", {}))
    body, poses = load_poses(fighter)
    missing = sorted(set(poses) - in_fighter)
    if missing:
        print(f"poses.json has sprites fighter.json doesn't: {', '.join(missing[:8])}" + (" ..." if len(missing) > 8 else ""))
        return 1

    rig = Rig.load(fighter)
    if rig:
        problems = rig.problems(in_fighter)
        if problems:
            print(f"{fighter}'s rig has problems:")
            for line in problems:
                print("  - " + line)
            return 1
    if check_only:
        print(f"{fighter}: " + ("rig is fine" if rig else "no rig, greybox") + f", {len(poses)} posed sprites")
        return 0

    names = [n for n in sorted(poses) if not prefixes or any(n.startswith(p) for p in prefixes)]
    images = []
    for name in names:
        p, active = poses[name]
        if rig:
            image, _ = rig.render(p, body, name, active, impact=name in impacts)
        else:
            image, _ = render(p, active, label_for(name, poses), body)
        image.save(os.path.join(out, "sprites", name + ".png"))
        images.append(image)

    print(f"{fighter}: repainted {len(names)} sprites " + ("from the rig" if rig else "as the greybox"))
    if sheet and images:
        path = os.path.join(ROOT, "tools", "out", f"{fighter}-sheet.png")
        os.makedirs(os.path.dirname(path), exist_ok=True)
        contact_sheet(images).save(path)
        print(f"contact sheet -> {path}")
    return 0


def label_for(sprite, poses):
    # the greybox prints "jab  2/4" on every frame
    animation, _, number = sprite.rpartition("-")
    count = sum(1 for n in poses if n.rpartition("-")[0] == animation)
    return f"{animation}  {number}/{count}"


def contact_sheet(images, columns=12, cell=150):
    rows = (len(images) + columns - 1) // columns
    sheet = Image.new("RGBA", (columns * cell, rows * cell), (40, 40, 44, 255))
    for i, image in enumerate(images):
        sheet.alpha_composite(image.resize((cell, cell), Image.LANCZOS), ((i % columns) * cell, (i // columns) * cell))
    return sheet


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
