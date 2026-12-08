"""Draws the README's artwork in the WebCherry style: the banner, section headers, the fighter
cards, the mode list and the footer. Writes SVGs to docs/readme/.

Text is turned into outlines, so GitHub shows the real brand fonts whatever the viewer has
installed. Headings use Space Grotesk if tools/fonts/SpaceGrotesk-Bold.ttf is there (Inter Display
otherwise), labels use JetBrains Mono.

    python tools/make_readme_art.py      (needs fontTools: pip install fonttools)
"""
import os
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.ttLib import TTFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "docs", "readme")

# WebCherry colours
BG = "#101115"
CHERRY = "#E33255"
PINK = "#FF5575"
TEXT = "#E8E9EF"
MUTED = "#8B8D98"
PANEL = "#17181E"
LINE = "#262832"


def first_font(*paths):
    for path in paths:
        if os.path.exists(path):
            return path
    raise SystemExit("none of these fonts are installed: " + ", ".join(paths))


HEADING = first_font(os.path.join(ROOT, "tools", "fonts", "SpaceGrotesk-Bold.ttf"),
                     "/usr/share/fonts/opentype/inter/InterDisplay-Bold.otf",
                     "/usr/share/fonts/opentype/inter/Inter-Bold.otf")
BODY = first_font(os.path.join(ROOT, "tools", "fonts", "Inter-Medium.ttf"),
                  "/usr/share/fonts/opentype/inter/Inter-Medium.otf")
MONO = first_font(os.path.join(ROOT, "tools", "fonts", "JetBrainsMono-Bold.ttf"),
                  "/mnt/skills/examples/canvas-design/canvas-fonts/JetBrainsMono-Bold.ttf")


class Font:
    def __init__(self, path):
        self.tt = TTFont(path)
        self.glyphs = self.tt.getGlyphSet()
        self.cmap = self.tt.getBestCmap()
        self.upm = self.tt["head"].unitsPerEm
        self.key = os.path.splitext(os.path.basename(path))[0].replace(" ", "")

    def glyph(self, ch):
        return self.cmap.get(ord(ch)) or self.cmap.get(ord("?"))

    def width(self, text, size, spacing=0):
        units = sum(self.tt["hmtx"][self.glyph(c)][0] for c in text)
        return units * size / self.upm + spacing * max(0, len(text) - 1)


FONTS = {name: Font(path) for name, path in (("heading", HEADING), ("body", BODY), ("mono", MONO))}


class Svg:
    """One SVG. Glyph outlines go in <defs> once and every letter is a <use>, which keeps files small."""

    def __init__(self, width, height):
        self.width, self.height = width, height
        self.defs = {}
        self.parts = []

    def add(self, markup):
        self.parts.append(markup)

    def text(self, text, x, y, size, fill=TEXT, font="heading", spacing=0.0, anchor="start", opacity=1.0):
        f = FONTS[font]
        if anchor == "middle":
            x -= f.width(text, size, spacing) / 2
        elif anchor == "end":
            x -= f.width(text, size, spacing)

        scale = size / f.upm
        uses = []
        for ch in text:
            name = f.glyph(ch)
            gid = f"{f.key}-{name}".replace(".", "_")
            if gid not in self.defs:
                pen = SVGPathPen(f.glyphs)
                f.glyphs[name].draw(pen)
                self.defs[gid] = f'<path id="{gid}" d="{pen.getCommands()}"/>'
            if ch != " ":
                uses.append(f'<use href="#{gid}" transform="translate({x:.1f} {y:.1f}) scale({scale:.5f} {-scale:.5f})"/>')
            x += f.tt["hmtx"][name][0] * scale + spacing
        self.add(f'<g fill="{fill}" opacity="{opacity}">' + "".join(uses) + "</g>")
        return x

    def save(self, name):
        body = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{self.width}" height="{self.height}" '
                f'viewBox="0 0 {self.width} {self.height}">'
                f'<defs>{"".join(self.defs.values())}</defs>' + "".join(self.parts) + "</svg>")
        with open(os.path.join(OUT, name), "w") as file:
            file.write(body)
        print(f"{name}: {len(body) // 1024} KB")


def code_cherry(svg, cx, cy, size):
    """The WebCherry mark: a cherry between code brackets."""
    s = size / 2
    t = max(2, s * 0.18)
    svg.add(f'<g fill="none" stroke="{PINK}" stroke-width="{t:.1f}" stroke-linecap="round" stroke-linejoin="round">'
            f'<polyline points="{cx - s * 1.1:.1f},{cy - s * .55:.1f} {cx - s * 1.55:.1f},{cy:.1f} {cx - s * 1.1:.1f},{cy + s * .55:.1f}"/>'
            f'<polyline points="{cx + s * 1.1:.1f},{cy - s * .55:.1f} {cx + s * 1.55:.1f},{cy:.1f} {cx + s * 1.1:.1f},{cy + s * .55:.1f}"/></g>')
    r = s * 0.42
    by = cy + s * 0.18
    svg.add(f'<path d="M{cx:.1f},{by - r * .8:.1f} Q{cx + s * .05:.1f},{cy - s * .5:.1f} {cx + s * .3:.1f},{cy - s * .78:.1f}" '
            f'fill="none" stroke="{TEXT}" stroke-width="{max(1.5, s * .09):.1f}" stroke-linecap="round"/>')
    svg.add(f'<circle cx="{cx:.1f}" cy="{by:.1f}" r="{r * 2.3:.1f}" fill="url(#cherryGlow)"/>')
    svg.add(f'<circle cx="{cx:.1f}" cy="{by:.1f}" r="{r:.1f}" fill="{CHERRY}"/>')
    svg.add(f'<circle cx="{cx - r * .35:.1f}" cy="{by - r * .35:.1f}" r="{r * .28:.1f}" fill="{PINK}"/>')


GLOW = (f'<radialGradient id="cherryGlow"><stop offset="0" stop-color="{CHERRY}" stop-opacity=".45"/>'
        f'<stop offset="1" stop-color="{CHERRY}" stop-opacity="0"/></radialGradient>')


def frame(svg, radius=14):
    svg.add(f'<rect width="{svg.width}" height="{svg.height}" rx="{radius}" fill="{BG}"/>')


def grid(svg, step=32, opacity=0.35):
    lines = "".join(f'<path d="M{x},0V{svg.height}"/>' for x in range(step, svg.width, step))
    lines += "".join(f'<path d="M0,{y}H{svg.width}"/>' for y in range(step, svg.height, step))
    svg.add(f'<g stroke="{LINE}" stroke-width="1" opacity="{opacity}">{lines}</g>')


# ---- banner -------------------------------------------------------------------------------

def banner():
    svg = Svg(1280, 420)
    svg.add(f'<defs>{GLOW}'
            f'<radialGradient id="heat" cx=".72" cy="1" r=".75"><stop offset="0" stop-color="{CHERRY}" stop-opacity=".38"/>'
            f'<stop offset=".55" stop-color="{CHERRY}" stop-opacity=".06"/><stop offset="1" stop-color="{CHERRY}" stop-opacity="0"/></radialGradient>'
            f'<linearGradient id="word" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FFFFFF"/>'
            f'<stop offset="1" stop-color="{TEXT}"/></linearGradient>'
            f'<clipPath id="round"><rect width="1280" height="420" rx="16"/></clipPath></defs>')
    svg.add('<g clip-path="url(#round)">')
    svg.add(f'<rect width="1280" height="420" fill="{BG}"/>')
    grid(svg, 40, 0.5)
    svg.add('<rect width="1280" height="420" fill="url(#heat)"/>')

    # embers drifting up from the bottom right
    import random
    rnd = random.Random(7)
    for _ in range(70):
        x = rnd.uniform(560, 1280)
        y = rnd.uniform(140, 420)
        r = rnd.uniform(0.8, 2.6)
        colour = rnd.choice([CHERRY, PINK, "#FF9A4D"])
        svg.add(f'<circle cx="{x:.0f}" cy="{y:.0f}" r="{r:.1f}" fill="{colour}" opacity="{rnd.uniform(.25, .9):.2f}"/>')

    # code comment in the corner, like the rest of the WebCherry apps
    svg.text("// github.com/sebcherry6/CherryForge", 72, 70, 15, MUTED, "mono")

    code_cherry(svg, 112, 140, 56)
    svg.text("WEBCHERRY PRESENTS", 164, 147, 17, PINK, "mono", spacing=4)
    svg.text("CHERRYFORGE", 68, 292, 118, "url(#word)", "heading", spacing=-2)
    svg.add(f'<rect x="74" y="318" width="64" height="5" rx="2.5" fill="{CHERRY}"/>')
    svg.text("Forged in fire. Proven in combat.", 154, 326, 26, TEXT, "body", opacity=0.85)

    # tags along the bottom
    x = 74
    for label in ("2D FIGHTING", "HAND-DRAWN HD", "PC", "EARLY DEVELOPMENT"):
        w = FONTS["mono"].width(label, 13, 1.5) + 28
        svg.add(f'<rect x="{x}" y="356" width="{w:.0f}" height="30" rx="15" fill="none" stroke="{LINE}" stroke-width="1.5"/>')
        svg.text(label, x + 14, 376, 13, TEXT if label != "EARLY DEVELOPMENT" else PINK, "mono", spacing=1.5)
        x += w + 10

    svg.add(f'<rect x="0" y="414" width="1280" height="6" fill="{CHERRY}"/>')
    svg.add("</g>")
    svg.save("banner.svg")


# ---- section headers ----------------------------------------------------------------------

def header(name, title, number):
    svg = Svg(1280, 80)
    svg.add(f'<defs><linearGradient id="fade" x1="0" x2="1"><stop offset="0" stop-color="{CHERRY}"/>'
            f'<stop offset="1" stop-color="{CHERRY}" stop-opacity="0"/></linearGradient></defs>')
    x = svg.text(f"{number:02d}", 0, 50, 16, PINK, "mono", spacing=2)
    svg.add(f'<polyline points="{x + 18},32 {x + 10},42 {x + 18},52" fill="none" stroke="{PINK}" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/>')
    end = svg.text(title, x + 30, 56, 40, TEXT, "heading", spacing=1)
    svg.add(f'<polyline points="{end + 10},32 {end + 18},42 {end + 10},52" fill="none" stroke="{PINK}" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/>')
    svg.add(f'<rect x="{end + 40:.0f}" y="41" width="{1280 - end - 40:.0f}" height="2" fill="url(#fade)" opacity=".7"/>')
    svg.save(f"header-{name}.svg")


# ---- the fighters -------------------------------------------------------------------------

FIGHTERS = [
    ("TEMPER", "Kade Vorhal", "Balanced martial arts", True),
    ("ARC", "Tess Okoro", "Fast rushdown", True),
    ("KILN", "Otto Brennan", "Heavyweight wall", True),
    ("HAMON", "Sayo Mibu", "Precision blade", True),
    ("GRIND", "Dez Malloy", "Brawling boxer", True),
    ("SOLDER", "Ilya Fen", "Traps and tricks", True),
    ("QUENCH", "Silvan Roth", "Counter kickboxing", True),
    ("ALLOY", "Maren Holt", "Mixed martial arts", True),
    ("FLUX", "Subject 00", "Unknown", True),
    ("ANVIL", "Abel Dane", "Heavy grappler", True),
]


def fighters():
    cols, card_w, card_h, gap = 5, 238, 150, 15
    svg = Svg(1280, 2 * card_h + gap + 120)
    svg.add(f'<defs>{GLOW}<linearGradient id="hot" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{CHERRY}" stop-opacity=".22"/>'
            f'<stop offset="1" stop-color="{CHERRY}" stop-opacity="0"/></linearGradient></defs>')
    frame(svg)

    for i, (forge, real, style, playable) in enumerate(FIGHTERS):
        x = 15 + (i % cols) * (card_w + gap)
        y = 15 + (i // cols) * (card_h + gap)
        svg.add(f'<rect x="{x}" y="{y}" width="{card_w}" height="{card_h}" rx="10" fill="{PANEL}" '
                f'stroke="{CHERRY if playable else LINE}" stroke-width="{2 if playable else 1.5}"/>')
        if playable:
            svg.add(f'<rect x="{x}" y="{y}" width="{card_w}" height="{card_h}" rx="10" fill="url(#hot)"/>')
        svg.text(f"{i + 1:02d}", x + 18, y + 32, 13, MUTED, "mono", spacing=1)
        status = "PLAYABLE" if playable else "IN THE FORGE"
        svg.text(status, x + card_w - 18, y + 32, 11, PINK if playable else MUTED, "mono", spacing=1.2, anchor="end")
        svg.text(forge, x + 18, y + 86, 34, TEXT, "heading", spacing=1)
        svg.text(real, x + 18, y + 113, 15, TEXT, "body", opacity=0.75)
        svg.text(style, x + 18, y + 135, 13, PINK, "body", opacity=0.9)

    # the boss, across the bottom
    y = 15 + 2 * (card_h + gap)
    svg.add(f'<rect x="15" y="{y}" width="1250" height="90" rx="10" fill="#0B0C0F" stroke="{CHERRY}" stroke-width="1.5" stroke-dasharray="6 6"/>')
    svg.add(f'<circle cx="74" cy="{y + 45}" r="34" fill="url(#cherryGlow)"/>')
    svg.add(f'<circle cx="74" cy="{y + 45}" r="13" fill="{CHERRY}"/>')
    svg.text("WAITING AT THE TOP OF THE CIRCUIT", 120, y + 38, 13, PINK, "mono", spacing=2)
    svg.text("CRUCIBLE", 120, y + 72, 30, TEXT, "heading", spacing=4)
    svg.text("THE BOSS", 1245, y + 52, 13, MUTED, "mono", spacing=2, anchor="end")
    svg.save("fighters.svg")


# ---- game modes ---------------------------------------------------------------------------

MODES = [
    ("GRUDGE MATCH", "You against the CPU, or a friend on the same PC", "PLAYABLE"),
    ("COMBAT LAB", "Training: a dummy, hitboxes, frame data and combos", "PLAYABLE"),
    ("THE PROTOCOL", "The story campaign", "CHAPTER 1"),
    ("SURVIVAL CIRCUIT", "Arcade ladder: eight fights, your rival, your shadow and Crucible", "PLAYABLE"),
    ("LIVE FIRE", "Online rooms against other players", "COMING"),
    ("THE LADDER", "Ranked online play and leaderboards", "COMING"),
    ("FORGE TRIALS", "Tournaments you create and run yourself", "COMING"),
]


def modes():
    row = 62
    svg = Svg(1280, 30 + row * len(MODES))
    frame(svg)
    for i, (name, detail, status) in enumerate(MODES):
        y = 15 + i * row
        live = status in ("PLAYABLE", "CHAPTER 1")
        soon = status == "NEXT UPDATE"
        if i:
            svg.add(f'<rect x="30" y="{y}" width="1220" height="1" fill="{LINE}"/>')
        svg.add(f'<rect x="30" y="{y + 18}" width="4" height="26" rx="2" fill="{CHERRY if live else PINK if soon else LINE}"/>')
        svg.text(name, 54, y + 40, 22, TEXT if live or soon else MUTED, "heading", spacing=1)
        svg.text(detail, 380, y + 38, 16, TEXT, "body", opacity=0.8 if live or soon else 0.5)
        w = FONTS["mono"].width(status, 12, 1.5) + 26
        colour = CHERRY if live else PINK if soon else LINE
        fill = CHERRY if live else "none"
        svg.add(f'<rect x="{1250 - w:.0f}" y="{y + 17}" width="{w:.0f}" height="28" rx="14" fill="{fill}" stroke="{colour}" stroke-width="1.5"/>')
        svg.text(status, 1250 - w / 2, y + 36, 12, TEXT if live else colour if soon else MUTED, "mono", spacing=1.5, anchor="middle")
    svg.save("modes.svg")


# ---- footer -------------------------------------------------------------------------------

def footer():
    svg = Svg(1280, 120)
    svg.add(f"<defs>{GLOW}</defs>")
    frame(svg)
    grid(svg, 40, 0.4)
    code_cherry(svg, 90, 60, 44)
    svg.text("WEBCHERRY", 140, 58, 26, TEXT, "heading", spacing=3)
    svg.text("Games and apps", 140, 82, 14, MUTED, "body")
    svg.text("CHERRYFORGE", 1240, 58, 18, PINK, "mono", spacing=3, anchor="end")
    svg.text("Everything burns. Legends don't.", 1240, 82, 14, MUTED, "body", anchor="end")
    svg.save("footer.svg")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    banner()
    for n, (name, title) in enumerate([("story", "THE STORY"), ("fighters", "THE FIGHTERS"), ("modes", "GAME MODES"),
                                        ("playing", "HOW TO PLAY"), ("build", "BUILD IT YOURSELF"), ("mods", "MODS"),
                                        ("credits", "CREDITS")], start=1):
        header(name, title, n)
    fighters()
    modes()
    footer()
