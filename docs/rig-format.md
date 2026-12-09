# Painted rigs

A fighter can be drawn two ways:

- **Frame by frame** - a PNG for every frame, as [fighter-format.md](fighter-format.md) describes.
- **From a rig** - each body part drawn once, then posed into every frame by a script. Every
  fighter in the game is drawn this way for now, with placeholder parts painted in code by
  `tools/make_rig_parts.py` (dark, hatched and grimy, with snarling faces and muscle shapes).

A rig works with frame by frame, not instead of it. Any frame can still be replaced by a
hand-drawn one, so the big moments (an impact, a Heartfire, a Meltdown) can be drawn properly while
walking, crouching and blocking come from the rig.

In a fight the game draws a rigged fighter live: it poses their parts into each frame itself and lights
them with the arena's lights (see `lights` in [arena-format.md](arena-format.md)). Each part is lit as if it
were rounded, worked out from nothing but its outline, so a part you draw flat still picks up light along
the edge facing the Heart or the furnace. The parts turn with the body and the light stays where it is.

Live fighters also move between their frames. On the loose, looping moves - standing, walking, jumping,
crouching, getting up, dashing, intros and wins - each pose slides into the next one instead of jumping to
it, and standing, crouching and guarding fighters breathe: the chest rises and falls and the head and fists
sway a little. Attacks and hits keep their hard snaps, so a punch still arrives all at once. None of this
touches the fight: the frames, their timing and their boxes are exactly the same.

`tools/bake_fighter.py` still paints the fighter's normal sprites from the rig too. Those are what the
menus show, what the game falls back to (a frame drawn by hand, gore turned off, F4 in a fight), and the
frames, their timing and hitboxes in `fighter.json` stay exactly the same either way. After changing a
rig, bake again so the two match.

## The folder

```
art/fighters/temper/
  rig.json       which part goes on which bone
  parts/         the body parts, one PNG each
  frames/        optional: whole hand-drawn frames
  poses.json     the pose behind every sprite - written by the tools, don't edit it
```

## Drawing a part

Draw each part on its own transparent PNG, **as if the fighter is standing facing right with the
limb hanging straight down**. The shoulder of an upper arm is at the top and the elbow at the
bottom. A foot has its toes pointing right. A head faces right, with the neck running down.

Draw at any size. Then mark two points in `rig.json`, in the part's own pixels:

- `pivot` - the point that sits on the joint (the shoulder, for an upper arm).
- `tip` - the point that sits on the next joint (the elbow). The part is turned and stretched to
  fit the bone exactly. Hands, feet, the head and the pelvis have no next joint, so they only have
  a pivot and are scaled by `pixelsPerUnit` instead.

Leave a little overlap at the joints, so the parts still meet when a limb bends.

## The slots

Parts are drawn back to front in this order. `b_` is the far side of the body and `f_` the near side:

| | |
| --- | --- |
| Far side | `b_upper_arm`, `b_forearm`, `b_hand`, `b_thigh`, `b_shin`, `b_foot` |
| Middle | `torso` (shoulders to hips), `pelvis`, `head` |
| Near side | `f_thigh`, `f_shin`, `f_foot`, `f_upper_arm`, `f_forearm`, `weapon`, `f_hand` |

A part named without the prefix (`forearm`) is used on both sides. The far side is darkened by
`backShade`. Give a slot its own part (`b_forearm`) when the two sides should look different, like a
watch on one wrist. `weapon` is only needed by fighters who hold something.

## rig.json

```json
{
  "pixelsPerUnit": 4,
  "backShade": 0.62,
  "parts": {
    "upper_arm": { "file": "parts/upper_arm.png", "pivot": [67, 63], "tip": [67, 327] },
    "hand": { "file": "parts/hand.png", "pivot": [59, 55] },
    "fist-impact": { "file": "parts/fist-impact.png", "pivot": [63, 171] },
    "fist-smear": { "file": "parts/fist-smear.png", "pivot": [60, 40] }
  },
  "impact": { "hand": "fist-impact", "foot": "foot-impact" },
  "swaps": {
    "straight-2": { "b_hand": "fist-smear" },
    "crouch-1": { "f_hand": "" }
  }
}
```

| Key | What it does |
| --- | --- |
| `pixelsPerUnit` | How many part pixels make one unit of the body. A fighter is about 340 units tall, so 4 means a part drawn for a 1,360-pixel-tall fighter. |
| `backShade` | How much the far-side limbs are darkened (1 = not at all). A part can opt out with `"shade": false`. |
| `lightBands` | How the arena's light falls on the parts in a fight: `0` = smooth, or a number of hard steps. `3` matches the cel-shaded cartoon look. |
| `parts` | Every part, by name. |
| `impact` | On the frame an attack lands, the hand or foot doing it becomes this part. Use `hand` / `foot` for both sides, or `f_hand`, `b_foot` and so on for one. |
| `swaps` | Changes for single frames, by sprite name: any slot to any part, or `""` to hide it. |

## Lying on the floor

When a fighter's body is lying flat (knocked down, getting up), the tools let their arms and legs drop
onto the floor instead of holding the pose in the air: each limb keeps the side it was thrown to, the
near arm flops down along the body, and every elbow, hand, knee and foot comes to rest at its own
thickness above the floor. This happens to the poses themselves, so baked and live frames both get it.

## Hand-drawn frames

To replace one frame completely, save a 600x600 PNG with the sprite's name in `frames/`, for
example `frames/tempered-4.png`. The feet go at (300, 560), the same as every other frame. It's
used exactly as drawn, and its hitboxes stay the ones in `fighter.json`.

## Painting it

```
python tools/bake_fighter.py temper            every frame
python tools/bake_fighter.py temper jab        just the frames whose name starts with "jab"
python tools/bake_fighter.py temper --check    check the rig, paint nothing
python tools/bake_fighter.py temper --sheet    also save every frame on one sheet, in tools/out
```

`--check` lists anything wrong: a part file that's missing, a slot with nothing to draw, a swap
for a sprite that doesn't exist. Delete a fighter's `rig.json` and bake again to put them back to
the greybox.
