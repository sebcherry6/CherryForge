"""
Bakes the game's bitmap fonts: a PNG atlas of white glyphs plus a .txt of where each one is, which
BitmapFont reads. All of them are under the SIL Open Font License.

  barlow-condensed-bold-22  everything small: menus, the HUD, move lists (Barlow Condensed Bold)
  metal-mania-64            everything big and loud: titles, ROUND 1, FIGHT!, K.O. (Metal Mania)
  inter-bold-20             the editor, and the WebCherry studio card (Inter - the WebCherry brand font)
  inter-display-bold-64     the WebCherry name on the studio card

The game fonts have printable ASCII. The arrows used for move inputs and a few symbols aren't in Barlow,
so those glyphs come from Inter at the same height.

    python tools/make_fonts.py path/to/fonts

where the folder has BarlowCondensed-Bold.ttf, MetalMania-Regular.ttf (both from Google Fonts) and the
Inter .otf files (https://rsms.me/inter - on Linux usually /usr/share/fonts/opentype/inter).
"""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "content", "fonts")

ARROWS = "←↑→↓↖↗↘↙"
SYMBOLS = "·•×"


def bake(font_file, size, name, chars, atlas_width=512, pad=2, fallback=None, fallback_chars=""):
    font = ImageFont.truetype(font_file, size)
    ascent, descent = font.getmetrics()
    # glyphs the font hasn't got come from another one, scaled to the same cap height
    spare = None
    if fallback:
        spare = ImageFont.truetype(fallback, size)
        ratio = font.getbbox("H")[3] - font.getbbox("H")[1]
        ratio /= max(1, spare.getbbox("H")[3] - spare.getbbox("H")[1])
        spare = ImageFont.truetype(fallback, max(6, round(size * ratio)))

    def font_for(ch):
        return spare if spare and ch in fallback_chars else font

    # lay the glyphs out in rows
    placed, x, y, row = [], pad, pad, 0
    for ch in chars:
        left, top, right, bottom = font_for(ch).getbbox(ch)
        w, h = right - left, max(0, bottom - top)
        if x + w + pad > atlas_width:
            x, y, row = pad, y + row + pad, 0
        placed.append((ch, x, y, w, h, left, top, round(font_for(ch).getlength(ch))))
        x += w + pad
        row = max(row, h)

    atlas = Image.new("RGBA", (atlas_width, y + row + pad), (0, 0, 0, 0))
    draw = ImageDraw.Draw(atlas)
    for ch, gx, gy, w, h, left, top, _ in placed:
        if w and h:
            draw.text((gx - left, gy - top), ch, font=font_for(ch), fill=(255, 255, 255, 255))
    atlas.save(os.path.join(OUT, name + ".png"))

    with open(os.path.join(OUT, name + ".txt"), "w", encoding="utf-8") as f:
        f.write("# CherryForge bitmap font: lineheight ascent\n")
        f.write(f"{ascent + descent} {ascent}\n")
        f.write("# char x y width height offsetx offsety advance\n")
        for ch, gx, gy, w, h, left, top, advance in placed:
            f.write(f"{ord(ch)} {gx} {gy} {w} {h} {left} {top} {advance}\n")
    print(f"{name}: {len(placed)} glyphs, atlas {atlas.size[0]}x{atlas.size[1]}")


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else "/usr/share/fonts/opentype/inter"
    inter = os.path.join(folder, "Inter-Bold.otf")
    if not os.path.exists(inter):
        inter = "/usr/share/fonts/opentype/inter/Inter-Bold.otf"
    ascii_chars = "".join(chr(c) for c in range(32, 127))
    bake(inter, 20, "inter-bold-20", ascii_chars + ARROWS + SYMBOLS)
    bake(os.path.join(folder, "BarlowCondensed-Bold.ttf"), 22, "barlow-condensed-bold-22",
         ascii_chars + ARROWS + SYMBOLS, fallback=inter, fallback_chars=ARROWS + SYMBOLS)
    bake(os.path.join(folder, "MetalMania-Regular.ttf"), 64, "metal-mania-64", ascii_chars, atlas_width=1024, pad=3)


if __name__ == "__main__":
    main()
