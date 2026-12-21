# Bakes the arenas' detailed surface textures into content/textures (numpy + Pillow):
#
#   python tools/make_arena_textures.py
#
# Every texture tiles (the noise is made in frequency space, and anything drawn near an edge is drawn again on
# the other side), so a material can repeat it across a whole floor. The arenas' scene materials point at
# these PNGs instead of the old small recipes: concrete, brick, rust, girder, lab tile, slag, wall panels and
# deck plate - stained, chipped, riveted and cracked, for the dark industrial look.

import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SIZE = 1024
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.environ.get("TEX_OUT", os.path.join(ROOT, "content", "textures"))


def fractal(seed, beta=2.0, size=SIZE, low=1):
    """Tileable noise with a 1/f^beta spectrum, 0-1."""
    rng = np.random.default_rng(seed)
    fy = np.fft.fftfreq(size)[:, None]
    fx = np.fft.fftfreq(size)[None, :]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1.0
    amplitude = 1.0 / f ** (beta / 2.0)
    amplitude[f < low / size] = 0
    phase = rng.random((size, size)) * math.tau
    field = np.real(np.fft.ifft2(amplitude * np.exp(1j * phase)))
    field -= field.min()
    return field / max(field.max(), 1e-9)


def blur_wrap(a, radius):
    """Gaussian blur that wraps round the edges (by blurring a 3x3 tiling and taking the middle)."""
    if radius <= 0:
        return a
    s = a.shape[0]
    big = np.tile(a, (3, 3)) if a.ndim == 2 else np.tile(a, (3, 3, 1))
    img = Image.fromarray(np.clip(big * 255, 0, 255).astype(np.uint8))
    img = img.filter(ImageFilter.GaussianBlur(radius))
    out = np.asarray(img, dtype=np.float64) / 255.0
    return out[s:2 * s, s:2 * s]


class Layer:
    """A greyscale layer to draw on that wraps round the edges."""

    def __init__(self, size=SIZE):
        self.size = size
        self.img = Image.new("L", (size, size))
        self.draw = ImageDraw.Draw(self.img)

    def _copies(self):
        s = self.size
        return [(dx, dy) for dx in (-s, 0, s) for dy in (-s, 0, s)]

    def line(self, points, value, width):
        for dx, dy in self._copies():
            self.draw.line([(x + dx, y + dy) for x, y in points], fill=int(value), width=int(width), joint="curve")

    def rect(self, box, value, outline=None):
        x0, y0, x1, y1 = box
        for dx, dy in self._copies():
            self.draw.rectangle([x0 + dx, y0 + dy, x1 + dx, y1 + dy], fill=None if value is None else int(value),
                                outline=None if outline is None else int(outline))

    def ellipse(self, box, value):
        x0, y0, x1, y1 = box
        for dx, dy in self._copies():
            self.draw.ellipse([x0 + dx, y0 + dy, x1 + dx, y1 + dy], fill=int(value))

    def array(self, blur=0.0):
        a = np.asarray(self.img, dtype=np.float64) / 255.0
        return blur_wrap(a, blur) if blur else a


def walk(rng, x, y, steps, step, turn):
    a = rng.random() * math.tau
    points = [(x, y)]
    for _ in range(steps):
        a += rng.normal(0, turn)
        x, y = x + math.cos(a) * step, y + math.sin(a) * step
        points.append((x, y))
    return points


def rgb(c):
    return np.array(c, dtype=np.float64)[None, None, :]


def shade(base, *layers):
    out = base
    for amount, layer in layers:
        out = out * (1 + amount * (layer[..., None] - 0.5))
    return out


def bevel(height, strength=1.0):
    """Light from the top left on a height map: brighter facing it, darker away."""
    gx = np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)
    gy = np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)
    return np.clip(1.0 + strength * (-gx - gy), 0.3, 1.8)


def save(name, image):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(np.clip(image, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name + ".png"))
    print("wrote", name)


# ---- the textures -------------------------------------------------------------------------------------

def concrete():
    rng = np.random.default_rng(1)
    mottle, fine, stains = fractal(11, 2.2), fractal(12, 0.6), fractal(13, 3.0)
    image = shade(rgb([92, 90, 88]) * np.ones((SIZE, SIZE, 1)), (0.35, mottle), (0.18, fine))
    # slab joints every 512: a dark groove with a lit lip
    joints = Layer()
    for k in range(0, SIZE, 512):
        joints.line([(k, 0), (k, SIZE)], 255, 6)
        joints.line([(0, k), (SIZE, k)], 255, 6)
    groove = joints.array(1.2)
    image *= (1 - 0.6 * groove[..., None]) * bevel(-groove * 0.6, 1.0)[..., None]
    # cracks
    cracks = Layer()
    for _ in range(26):
        cracks.line(walk(rng, rng.random() * SIZE, rng.random() * SIZE, 16, 14, 0.3), 255, 1 + rng.integers(0, 2))
    c = cracks.array(0.7)
    image *= 1 - 0.55 * c[..., None]
    # oil and water stains, pits
    oil = np.clip((stains - 0.62) * 3.0, 0, 1)
    image = image * (1 - 0.45 * oil[..., None]) + rgb([20, 18, 16]) * 0.2 * oil[..., None]
    pits = (rng.random((SIZE, SIZE)) > 0.996).astype(np.float64)
    image *= 1 - 0.5 * blur_wrap(pits, 0.8)[..., None]
    save("concrete", image)


def brick():
    rng = np.random.default_rng(2)
    bw, bh, mortar = 256, 96, 10
    rows = SIZE // bh + 1
    image = np.zeros((SIZE, SIZE, 3))
    height = Layer()
    colours = Layer()
    for r in range(rows):
        y = r * bh * SIZE / (rows * bh)
        y0 = int(r * SIZE / rows)
        y1 = int((r + 1) * SIZE / rows)
        offset = (bw // 2) * (r % 2)
        for c in range(-1, SIZE // bw + 1):
            x0 = c * bw + offset
            v = int(100 + rng.random() * 155)
            colours.rect((x0 + mortar / 2, y0 + mortar / 2, x0 + bw - mortar / 2, y1 - mortar / 2), v)
            height.rect((x0 + mortar / 2, y0 + mortar / 2, x0 + bw - mortar / 2, y1 - mortar / 2), 255)
    h = height.array(1.5)
    tone = colours.array()
    mottle, soot = fractal(21, 2.0), fractal(22, 2.6)
    base = rgb([92, 52, 42]) * (0.72 + 0.45 * tone[..., None])
    base = shade(base, (0.4, mottle))
    image = base * h[..., None] + rgb([40, 36, 34]) * (1 - h[..., None])
    image *= bevel(h * 1.6, 0.9)[..., None]
    # soot from the furnaces, heavier in patches; pale salt bloom in the mortar
    s = np.clip(soot * 1.5 - 0.25, 0, 1)
    image *= (1 - 0.65 * s[..., None])
    # chips knocked out of the brick faces
    chips = np.clip((fractal(24, 0.9) - 0.78) * 6, 0, 1) * h
    image *= (1 - 0.35 * chips[..., None])
    bloom = np.clip(fractal(23, 1.2) - 0.7, 0, 1) * 2 * (1 - h)
    image += rgb([150, 150, 140]) * 0.4 * bloom[..., None]
    save("brick", image)


def rivets(layer, spacing, inset, radius, size=SIZE, plate=512):
    for px in range(0, size, plate):
        for py in range(0, size, plate):
            for k in range(inset, plate, spacing):
                for x, y in ((px + k, py + inset), (px + k, py + plate - inset), (px + inset, py + k), (px + plate - inset, py + k)):
                    layer.ellipse((x - radius, y - radius, x + radius, y + radius), 255)


def rust():
    rng = np.random.default_rng(3)
    plates = Layer()
    for k in range(0, SIZE, 512):
        plates.line([(k, 0), (k, SIZE)], 255, 5)
        plates.line([(0, k), (SIZE, k)], 255, 5)
    seam = plates.array(1.0)
    bolts = Layer()
    rivets(bolts, 48, 22, 7)
    b = bolts.array(1.0)
    corrosion = fractal(31, 2.0)
    fine = fractal(32, 0.8)
    metal = rgb([74, 70, 68])
    rusty = rgb([128, 60, 28])
    k = np.clip((corrosion - 0.35) * 2.2, 0, 1)[..., None]
    image = metal * (1 - k) + rusty * k
    image = shade(image, (0.35, fine))
    # streaks running down from the rivets and seams
    streak = np.asarray(Image.fromarray((np.clip(b + seam * 0.5, 0, 1) * 255).astype(np.uint8))
                        .filter(ImageFilter.BoxBlur(1)), dtype=np.float64) / 255
    run = np.zeros_like(streak)
    for shift in range(1, 90, 3):
        run = np.maximum(run, np.roll(streak, shift, axis=0) * (1 - shift / 90.0))
    run = blur_wrap(run * (0.5 + fractal(33, 1.0)), 1.5)
    image = image * (1 - 0.35 * run[..., None]) + rgb([110, 48, 20]) * 0.35 * run[..., None]
    height = b * 1.0 - seam * 0.8
    image *= bevel(height, 1.4)[..., None]
    image *= 1 - 0.5 * seam[..., None]
    save("rust", image)


def girder():
    rng = np.random.default_rng(4)
    paint = rgb([34, 33, 37])
    chips = np.clip((fractal(41, 1.6) - 0.62) * 4, 0, 1)[..., None]
    rusty = rgb([104, 50, 26])
    image = paint * (1 - chips) + rusty * chips
    image = shade(image, (0.25, fractal(42, 2.0)), (0.12, fractal(43, 0.7)))
    # the flange: a raised band across, riveted
    band = Layer()
    for y in (0, 512):
        band.rect((0, y + 200, SIZE, y + 312), 255)
    bolts = Layer()
    for y in (0, 512):
        for x in range(32, SIZE, 64):
            bolts.ellipse((x - 9, y + 256 - 9, x + 9, y + 256 + 9), 255)
    h = band.array(2.0) * 0.6 + bolts.array(1.0)
    image *= bevel(h, 1.6)[..., None]
    # scratches through the paint
    scratch = Layer()
    for _ in range(160):
        x, y, a = rng.random() * SIZE, rng.random() * SIZE, rng.normal(0, 0.3)
        length = 10 + rng.random() * 60
        scratch.line([(x, y), (x + math.cos(a) * length, y + math.sin(a) * length)], 120 + rng.random() * 135, 1)
    image += rgb([120, 116, 110]) * 0.35 * scratch.array(0.5)[..., None]
    save("girder", image)


def labtile():
    rng = np.random.default_rng(5)
    tile = 128
    grout = Layer()
    for k in range(0, SIZE, tile):
        grout.line([(k, 0), (k, SIZE)], 255, 5)
        grout.line([(0, k), (SIZE, k)], 255, 5)
    g = grout.array(1.0)
    tone = Layer()
    broken = Layer()
    for tx in range(0, SIZE, tile):
        for ty in range(0, SIZE, tile):
            tone.rect((tx, ty, tx + tile, ty + tile), int(150 + rng.random() * 105))
            if rng.random() < 0.06:
                broken.rect((tx + 3, ty + 3, tx + tile - 3, ty + tile - 3), 255)
            elif rng.random() < 0.12:
                broken.line(walk(rng, tx + rng.random() * tile, ty + rng.random() * tile, 8, 12, 0.7), 255, 1)
    t = tone.array()
    image = rgb([178, 190, 188]) * (0.82 + 0.25 * t[..., None])
    image = shade(image, (0.18, fractal(51, 2.0)))
    # grime in the grout and creeping across the tiles
    dirt = np.clip(fractal(52, 2.2) * 1.3 - 0.35, 0, 1)
    image *= 1 - 0.4 * dirt[..., None]
    image = image * (1 - 0.7 * g[..., None]) + rgb([40, 44, 42]) * 0.7 * g[..., None]
    gone = broken.array(0.6)
    image = image * (1 - 0.75 * gone[..., None]) + rgb([30, 32, 34]) * 0.75 * gone[..., None]
    # old blood, mopped and smeared
    smear = Layer()
    for _ in range(5):
        x, y = rng.random() * SIZE, rng.random() * SIZE
        a = rng.random() * math.tau
        for k in range(6):
            smear.line([(x + k * 5 * math.sin(a), y - k * 5 * math.cos(a)),
                        (x + math.cos(a) * 160 + k * 5 * math.sin(a), y + math.sin(a) * 160 - k * 5 * math.cos(a))], 140, 6)
    s = smear.array(4.0) * fractal(53, 1.0)
    image = image * (1 - 0.6 * s[..., None]) + rgb([70, 10, 12]) * 0.6 * s[..., None]
    image *= bevel(-g * 0.5, 0.8)[..., None]
    save("labtile", image)


def slag():
    rng = np.random.default_rng(6)
    # lumpy cells of cooled slag
    points = rng.random((90, 2)) * SIZE
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    best = np.full((SIZE, SIZE), 1e9, dtype=np.float32)
    second = np.full((SIZE, SIZE), 1e9, dtype=np.float32)
    for px, py in points:
        dx = np.abs(xx - px)
        dx = np.minimum(dx, SIZE - dx)
        dy = np.abs(yy - py)
        dy = np.minimum(dy, SIZE - dy)
        d = np.sqrt(dx * dx + dy * dy)
        second = np.minimum(second, np.maximum(best, d))
        best = np.minimum(best, d)
    edge = np.clip((second - best) / 18.0, 0, 1)
    lump = 1 - np.clip(best / 90.0, 0, 1)
    height = lump * 0.6 + fractal(61, 2.0) * 0.5
    image = rgb([46, 40, 38]) * (0.6 + 0.6 * height[..., None])
    image = shade(image, (0.3, fractal(62, 0.8)))
    image *= (0.35 + 0.65 * edge[..., None])
    image *= bevel(height * 2.0, 1.2)[..., None]
    # a little cooling colour left in the seams
    seam = (1 - edge) * np.clip(fractal(63, 1.5) * 1.6 - 0.5, 0, 1)
    image += rgb([110, 30, 10]) * 0.5 * seam[..., None]
    save("slag", image)


def panels():
    rng = np.random.default_rng(7)
    seams = Layer()
    raised = Layer()
    vents = Layer()
    hazard = Layer()
    hazard_area = Layer()
    # panels of a few sizes on a 128 grid
    filled = np.zeros((8, 8), dtype=bool)
    for gy in range(8):
        for gx in range(8):
            if filled[gy, gx]:
                continue
            w = min(8 - gx, rng.choice([1, 2, 2, 3, 4]))
            h = min(8 - gy, rng.choice([1, 2, 2, 3]))
            if filled[gy:gy + h, gx:gx + w].any():
                w, h = 1, 1
            filled[gy:gy + h, gx:gx + w] = True
            x0, y0, x1, y1 = gx * 128, gy * 128, (gx + w) * 128, (gy + h) * 128
            seams.rect((x0, y0, x1, y1), None, outline=255)
            raised.rect((x0 + 6, y0 + 6, x1 - 6, y1 - 6), int(120 + rng.random() * 135))
            kind = rng.random()
            if kind < 0.15 and w >= 2:
                for k in range(int(y0 + 24), int(y1 - 20), 14):
                    vents.rect((x0 + 24, k, x1 - 24, k + 6), 255)
            elif kind < 0.22:
                for k in range(-int(h * 128), int(w * 128), 40):
                    hazard.line([(x0 + k, y1), (x0 + k + h * 128, y0)], 255, 14)
                hazard_area.rect((x0 + 10, y0 + 10, x1 - 10, y1 - 10), 255)
            for x, y in ((x0 + 14, y0 + 14), (x1 - 14, y0 + 14), (x0 + 14, y1 - 14), (x1 - 14, y1 - 14)):
                raised.ellipse((x - 5, y - 5, x + 5, y + 5), 255)
    s = seams.array(1.0)
    r = raised.array(1.2)
    v = vents.array(0.7)
    hz = hazard.array(0.5) * np.clip(r * 3, 0, 1)
    image = rgb([62, 66, 72]) * (0.7 + 0.5 * r[..., None])
    image = shade(image, (0.3, fractal(71, 2.0)), (0.12, fractal(72, 0.6)))
    stripes = rgb([190, 150, 40]) * (1 - hz[..., None]) + rgb([24, 22, 20]) * hz[..., None]
    has_hazard = hazard_area.array() > 0.5
    image = np.where(has_hazard[..., None], stripes * (0.6 + 0.4 * r[..., None]) * (0.75 + 0.5 * fractal(74, 2.0)[..., None]), image)
    image *= (1 - 0.8 * v[..., None])
    image *= bevel(r * 0.8 - s * 0.6, 1.3)[..., None]
    image *= 1 - 0.6 * s[..., None]
    # grime running down
    drip = np.clip(fractal(73, 2.4) * 1.5 - 0.6, 0, 1)
    drip = blur_wrap(drip, 2)
    run = np.zeros_like(drip)
    for shift in range(0, 120, 6):
        run = np.maximum(run, np.roll(drip, shift, axis=0) * (1 - shift / 120))
    image *= 1 - 0.35 * run[..., None]
    save("panels", image)


def deckplate():
    rng = np.random.default_rng(8)
    # diamond tread
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float64)
    period = 32
    u = ((xx + yy) % period) / period
    v = ((xx - yy) % period) / period
    tread = np.clip(1 - np.abs(u - 0.5) * 6, 0, 1) * np.clip(1 - np.abs(v - 0.5) * 2.2, 0, 1)
    tread = np.maximum(tread, np.clip(1 - np.abs(v - 0.5) * 6, 0, 1) * np.clip(1 - np.abs(u - 0.5) * 2.2, 0, 1) * 0.0)
    seams = Layer()
    for k in range(0, SIZE, 512):
        seams.line([(k, 0), (k, SIZE)], 255, 6)
        seams.line([(0, k), (SIZE, k)], 255, 6)
    s = seams.array(1.0)
    bolts = Layer()
    rivets(bolts, 128, 20, 8)
    b = bolts.array(1.0)
    image = rgb([70, 72, 76]) * np.ones((SIZE, SIZE, 1))
    image = shade(image, (0.3, fractal(81, 2.0)), (0.15, fractal(82, 0.6)))
    wear = np.clip(fractal(83, 1.6) * 1.4 - 0.4, 0, 1)
    image *= bevel(tread * 0.7 + b - s * 0.8, 1.2)[..., None]
    # the tread's tops worn shiny where people walk
    image += rgb([60, 60, 62]) * (tread * wear)[..., None] * 0.6
    oil = np.clip((fractal(84, 3.0) - 0.6) * 3, 0, 1)
    image = image * (1 - 0.5 * oil[..., None])
    image *= 1 - 0.55 * s[..., None]
    save("deckplate", image)


if __name__ == "__main__":
    wanted = sys.argv[1:] or ["concrete", "brick", "rust", "girder", "labtile", "slag", "panels", "deckplate"]
    for name in wanted:
        globals()[name]()
