"""
Bakes the game's bitmap fonts: a PNG atlas of glyphs plus a .txt of where each one is, which BitmapFont
reads. All of them are under the SIL Open Font License.

  rajdhani-bold-24     everything small: menus, the HUD, move lists (Rajdhani Bold)
  orbitron-black-64    everything big: titles, names, the timer - white, tinted when it's drawn (Orbitron Black)
  orbitron-metal-64    the same, pre-coloured as brushed chrome with a bevel and a dark edge: ROUND 1, FIGHT!,
                       K.O., screen titles - drawn in white so the metal shows as it is
  inter-bold-20        the editor, and the WebCherry studio card (Inter - the WebCherry brand font)
  inter-display-bold-64 the WebCherry name on the studio card

The game fonts have printable ASCII. The arrows used for move inputs and a few symbols aren't in Rajdhani,
so those glyphs come from Inter at the same height.

    python tools/make_fonts.py path/to/fonts

where the folder has, from Google Fonts (github.com/google/fonts, ofl/...): Rajdhani-Bold.ttf,
Orbitron[wght].ttf and Inter[opsz,wght].ttf.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "content", "fonts")

ARROWS = "←↑→↓↖↗↘↙"
SYMBOLS = "·•×"


def load(path, size, weight=None, optical=None):
    font = ImageFont.truetype(path, size)
    # a static font (Rajdhani) has no axes, and Pillow throws rather than saying so
    try:
        axes = font.get_variation_axes()
    except (OSError, AttributeError):
        axes = []
    if axes:
        values = []
        for axis in axes:
            name = axis["name"].decode() if isinstance(axis["name"], bytes) else axis["name"]
            if name.lower().startswith("weight"):
                values.append(weight or axis["default"])
            elif name.lower().startswith("optical"):
                values.append(optical or axis["default"])
            else:
                values.append(axis["default"])
        font.set_variation_by_axes(values)
    return font


def metal(mask, edge):
    """A glyph as brushed chrome: steel gradient with a bright band, light bevel on top, shade underneath,
    and a dark outline round it."""
    h, w = mask.shape
    m = mask / 255.0
    y = np.linspace(0, 1, h)[:, None]
    # steel: light at the top, a bright band just below the middle, dark at the foot
    tone = 0.92 - 0.55 * y + 0.38 * np.exp(-((y - 0.56) / 0.07) ** 2)
    rng = np.random.default_rng(3)
    brushed = np.repeat(rng.normal(0, 0.035, (h, 1)), w, axis=1) + rng.normal(0, 0.015, (h, w))
    tone = np.clip(tone + brushed, 0.12, 1.0)
    # bevel: where the glyph's top edge is (the mask a pixel up is empty) light, bottom edge dark
    above = np.pad(m, ((2, 0), (0, 0)))[:-2]
    below = np.pad(m, ((0, 2), (0, 0)))[2:]
    tone = tone + 0.35 * np.clip(m - above, 0, 1) - 0.35 * np.clip(m - below, 0, 1)
    rgb = np.stack([tone * 228, tone * 233, tone * 245], axis=-1)
    # the outline: the glyph grown by the edge, in near-black
    grown = np.asarray(Image.fromarray(mask).filter(ImageFilter.MaxFilter(edge * 2 + 1)), dtype=np.float64) / 255.0
    out = np.zeros((h, w, 4))
    out[..., :3] = rgb * m[..., None] + np.array([10, 11, 14]) * (1 - m[..., None])
    out[..., 3] = np.clip(np.maximum(m, grown * 0.95), 0, 1) * 255
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")


def bake(font, name, chars, atlas_width=512, pad=2, spare=None, spare_chars="", style=None, edge=3, size=1.0):
    # size: how big the game draws it compared with how it's baked - baked big and drawn smaller stays crisp,
    # and lets a wide font fit the room a narrower one had
    # glyphs the font hasn't got come from another one
    def font_for(ch):
        return spare if spare is not None and ch in spare_chars else font

    ascent, descent = font.getmetrics()
    grow = edge if style == "metal" else 0
    placed, x, y, row = [], pad, pad, 0
    for ch in chars:
        left, top, right, bottom = font_for(ch).getbbox(ch)
        w, h = right - left + grow * 2, max(0, bottom - top) + grow * 2
        if x + w + pad > atlas_width:
            x, y, row = pad, y + row + pad, 0
        placed.append((ch, x, y, w, h, left - grow, top - grow, round(font_for(ch).getlength(ch))))
        x += w + pad
        row = max(row, h)

    atlas = Image.new("RGBA", (atlas_width, y + row + pad), (0, 0, 0, 0))
    draw = ImageDraw.Draw(atlas)
    for ch, gx, gy, w, h, left, top, _ in placed:
        if not (w and h):
            continue
        if style == "metal":
            cell = Image.new("L", (w, h), 0)
            ImageDraw.Draw(cell).text((-left, -top), ch, font=font_for(ch), fill=255)
            atlas.alpha_composite(metal(np.asarray(cell, dtype=np.uint8), edge), (gx, gy))
        else:
            draw.text((gx - left, gy - top), ch, font=font_for(ch), fill=(255, 255, 255, 255))
    atlas.save(os.path.join(OUT, name + ".png"))

    with open(os.path.join(OUT, name + ".txt"), "w", encoding="utf-8") as f:
        f.write("# CherryForge bitmap font: lineheight ascent size(thousandths)\n")
        f.write(f"{ascent + descent} {ascent} {round(size * 1000)}\n")
        f.write("# char x y width height offsetx offsety advance\n")
        for ch, gx, gy, w, h, left, top, advance in placed:
            f.write(f"{ord(ch)} {gx} {gy} {w} {h} {left} {top} {advance}\n")
    print(f"{name}: {len(placed)} glyphs, atlas {atlas.size[0]}x{atlas.size[1]}")


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else "."
    inter_file = os.path.join(folder, "Inter[opsz,wght].ttf")
    ascii_chars = "".join(chr(c) for c in range(32, 127))

    bake(load(inter_file, 20, 700, 20), "inter-bold-20", ascii_chars + ARROWS + SYMBOLS)
    bake(load(inter_file, 64, 700, 32), "inter-display-bold-64", ascii_chars, atlas_width=1024, pad=3)

    small = load(os.path.join(folder, "Rajdhani-Bold.ttf"), 24)
    # Inter's arrows at Rajdhani's cap height
    cap = small.getbbox("H")[3] - small.getbbox("H")[1]
    probe = load(inter_file, 24, 700, 20)
    inter_cap = probe.getbbox("H")[3] - probe.getbbox("H")[1]
    arrows = load(inter_file, max(8, round(24 * cap / max(1, inter_cap))), 700, 20)
    # Rajdhani is wider than the old Barlow Condensed: drawn at 0.82 it takes the same room
    bake(small, "rajdhani-bold-24", ascii_chars + ARROWS + SYMBOLS, spare=arrows, spare_chars=ARROWS + SYMBOLS, size=0.82)

    orbitron = os.path.join(folder, "Orbitron[wght].ttf")
    # and Orbitron is far wider than Metal Mania was: 0.66 keeps titles inside the room they had
    bake(load(orbitron, 64, 900), "orbitron-black-64", ascii_chars, atlas_width=1024, pad=3, size=0.66)
    bake(load(orbitron, 64, 900), "orbitron-metal-64", ascii_chars, atlas_width=1024, pad=3, style="metal", edge=3, size=0.66)


if __name__ == "__main__":
    main()
