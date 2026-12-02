"""
Bakes the game's bitmap fonts from Inter (the WebCherry brand font, SIL Open Font License):
a PNG atlas of white glyphs plus a .txt of where each one is, which BitmapFont reads.

inter-bold-20 has printable ASCII plus the arrows used for move inputs (move lists, Combat Lab)
and a few symbols. Needs the Inter .otf files (https://rsms.me/inter) - on Linux they're usually in
/usr/share/fonts/opentype/inter, or pass a folder: python tools/make_fonts.py path/to/inter
"""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "content", "fonts")

ARROWS = "←↑→↓↖↗↘↙"
SYMBOLS = "·•×"


def bake(font_file, size, name, chars, atlas_width=512, pad=2):
    font = ImageFont.truetype(font_file, size)
    ascent, descent = font.getmetrics()

    # lay the glyphs out in rows
    placed, x, y, row = [], pad, pad, 0
    for ch in chars:
        left, top, right, bottom = font.getbbox(ch)
        w, h = right - left, max(0, bottom - top)
        if x + w + pad > atlas_width:
            x, y, row = pad, y + row + pad, 0
        placed.append((ch, x, y, w, h, left, top, round(font.getlength(ch))))
        x += w + pad
        row = max(row, h)

    atlas = Image.new("RGBA", (atlas_width, y + row + pad), (0, 0, 0, 0))
    draw = ImageDraw.Draw(atlas)
    for ch, gx, gy, w, h, left, top, _ in placed:
        if w and h:
            draw.text((gx - left, gy - top), ch, font=font, fill=(255, 255, 255, 255))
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
    ascii_chars = "".join(chr(c) for c in range(32, 127))
    bake(os.path.join(folder, "Inter-Bold.otf"), 20, "inter-bold-20", ascii_chars + ARROWS + SYMBOLS)


if __name__ == "__main__":
    main()
