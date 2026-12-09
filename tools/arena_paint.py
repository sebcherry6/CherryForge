"""
Shared painting kit for the arena generators (make_*_arena.py): the 1704x960 canvas, layers as float
RGBA arrays, gradients, noise, drawing with PIL on top, and writing arena.json.

The Forge Floor (make_forge_floor.py) came first and has its own copy of these - it's left alone so
regenerating it gives exactly the same arena.
"""
import json
import math
import os
import shutil
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

W, H = 1704, 960          # drawing size: 4x the 426x240 screen
FLOOR = 880               # where the fighters stand

OBSIDIAN = (23, 23, 25)
MOLTEN = (240, 91, 53)
EMBER = (255, 154, 77)
HEAT = (255, 224, 168)
CRIMSON = (227, 50, 85)


class Canvas:
    """One arena being painted: where its layers go and how far its camera moves."""

    def __init__(self, folder, camera=800, seed=1):
        self.folder = folder
        self.out = os.path.join(ROOT, "content", "arenas", folder)
        self.camera = camera
        self.rng = np.random.default_rng(seed)
        if os.path.isdir(self.out):
            shutil.rmtree(self.out)
        os.makedirs(os.path.join(self.out, "layers"))

    def width_for(self, parallax, extra=0):
        # wide enough that the camera never runs off the edge of this layer
        return int(W + 2 * self.camera * parallax + 200 + extra)

    def save(self, array, name):
        data = np.clip(array, 0, 255).astype(np.uint8)
        Image.fromarray(data, "RGBA").save(os.path.join(self.out, "layers", name + ".png"), optimize=True)
        return f"layers/{name}.png"

    def noise(self, w, h, scale, octaves=3):
        # cheap value noise: random grids blown up and stacked
        total = np.zeros((h, w), dtype=np.float32)
        amp, size = 1.0, scale
        for _ in range(octaves):
            gw, gh = max(2, int(w / size) + 2), max(2, int(h / size) + 2)
            grid = self.rng.random((gh, gw)).astype(np.float32)
            img = Image.fromarray((grid * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
            total += np.asarray(img, dtype=np.float32) / 255 * amp
            amp *= 0.5
            size /= 2
        return total / total.max()

    def vignette(self, strength=0.75):
        layer = rgba(W, H)
        yy, xx = np.mgrid[0:H, 0:W]
        d = np.sqrt(((xx - W / 2) / (W * 0.62)) ** 2 + ((yy - H * 0.55) / (H * 0.75)) ** 2)
        a = np.clip(d - 0.55, 0, 1) ** 1.5 * 1.6
        layer[..., 3] = np.clip(a, 0, strength) * 255
        return self.save(layer, "vignette"), W

    def glow_from(self, source_name, name, colour, pick, blur=24, boost=2.2):
        """An additive glow layer made from the bright bits of another layer.
        pick(rgb array) -> bool mask of the pixels that glow."""
        src = np.asarray(Image.open(os.path.join(self.out, "layers", source_name + ".png")), dtype=np.float32)
        h, w = src.shape[:2]
        mask = Image.fromarray((pick(src) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(blur))
        layer = rgba(w, h)
        for c, v in enumerate(colour):
            layer[..., c] = v
        layer[..., 3] = np.clip(np.asarray(mask, dtype=np.float32) / 255 * boost, 0, 1) * 255
        return self.save(layer, name), w

    def write(self, name, layers, particles, order, note, start=(-280, 280), bounds=1560, screen_edge=60,
              lights=(), ambient=(255, 255, 255)):
        # lights and ambient light the fighters (see docs/arena-format.md)
        arena = {
            "format": "cherryforge-arena", "version": 1,
            "name": name, "author": "WebCherry", "order": order,
            "size": [W, H],
            "floor": FLOOR,
            "start": list(start),
            "bounds": [-bounds, bounds],
            "camera": [-self.camera, self.camera],
            "screenEdge": screen_edge,
            "layers": layers,
            "embers": particles,
            "ambient": list(ambient),
            "lights": list(lights),
        }
        with open(os.path.join(self.out, "arena.json"), "w", encoding="utf-8") as f:
            json.dump(arena, f, indent=2)
            f.write("\n")
        with open(os.path.join(self.out, "LICENSE-NOTE.txt"), "w", encoding="utf-8") as f:
            f.write(note + "\n")
        print(name, "->", self.out)


def rgba(w, h):
    return np.zeros((h, w, 4), dtype=np.float32)


def vertical_gradient(w, h, stops):
    # stops: [(y fraction, (r, g, b)), ...]
    ys = np.linspace(0, 1, h)
    out = np.zeros((h, 3), dtype=np.float32)
    for c in range(3):
        out[:, c] = np.interp(ys, [s[0] for s in stops], [s[1][c] for s in stops])
    return np.repeat(out[:, None, :], w, axis=1)


def paint(layer, draw_fn, blur=0):
    # draw with PIL onto a separate image, optionally blur, then lay it over the array
    h, w = layer.shape[:2]
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(img), img)
    if blur:
        img = img.filter(ImageFilter.GaussianBlur(blur))
    over = np.asarray(img, dtype=np.float32)
    a = over[..., 3:4] / 255
    layer[..., :3] = layer[..., :3] * (1 - a) + over[..., :3] * a
    layer[..., 3:4] = np.maximum(layer[..., 3:4], over[..., 3:4])


def light_from_below(layer, colour, start=0.55, strength=0.35):
    # warm (or cold) light coming up from the floor onto whatever's painted
    h = layer.shape[0]
    under = np.clip((np.linspace(0, 1, h)[:, None] - start) / (1 - start), 0, 1) ** 1.6
    mask = layer[..., 3] / 255
    for c, v in enumerate(colour):
        layer[..., c] += under * v * strength * mask


def layer(image, w, parallax, y=0, **extra):
    """A layer entry centred on the arena (x = minus half its width)."""
    entry = {"image": image, "x": -w / 2, "y": y, "parallax": parallax}
    entry.update(extra)
    return entry


def tiled(image, parallax, y=0, **extra):
    entry = {"image": image, "x": 0, "y": y, "parallax": parallax, "tile": True}
    entry.update(extra)
    return entry
