"""Builds the "scene" for every flat arena, turning them all into 3D sets like the Heart Chamber.

Everything is boxes, cylinders, planes and gems covered in recipe textures from content/recipes, so the
arenas need no image files at all. Run from anywhere:

    python tools/make_3d_arenas.py

It rewrites each arena.json in place: the name, order, start, bounds, camera, embers and lights are kept
as they are, the old picture layers are swapped for a haze layer and a vignette, and the scene is written
fresh. Numbers are drawing pixels like the rest of arena.json: x from the middle, y UP from the floor,
z towards the camera (the fight is at z = 0, so the set is all at negative z).
"""
import json
import math
import os
import random
import re

ROOT = os.path.normpath(os.path.join(os.path.dirname(__file__), '..', 'content', 'arenas'))
SHARED = '../../recipes/'


# ---- shape helpers --------------------------------------------------------------------------------------

def box(x, y, z, w, h, d, m, **extra):
    return {'box': [x, y, z, w, h, d], 'material': m, **extra}


def cyl(x, y, z, r, h, m, **extra):
    return {'cylinder': [x, y, z, r, h], 'material': m, **extra}


def plane(x, y, z, w, d, m, **extra):
    return {'plane': [x, y, z, w, d], 'material': m, **extra}


def gem(x, y, z, r, m, **extra):
    return {'diamond': [x, y, z, r], 'material': m, **extra}


def mat(texture, tile, tint=None, emissive=None, pulse=None, scroll=None):
    m = {'texture': SHARED + texture + '.recipe.json', 'tile': tile}
    if tint: m['tint'] = tint
    if emissive: m['emissive'] = emissive
    if pulse: m['pulse'] = pulse
    if scroll: m['scroll'] = scroll
    return m


def hanging(x, z, top, length, m_chain, thing, swing, time, phase):
    """A chain hanging from `top`, with whatever's on the end of it; both swing from the same point."""
    move = {'swing': [swing, time], 'phase': phase, 'from': top}
    shapes = [cyl(x, top - length, z, 10, length, m_chain, sides=6, **move)]
    for t in thing:
        t.update(move)
        shapes.append(t)
    return shapes


def layers(haze, pulse):
    return [
        {'image': SHARED + haze + '.recipe.json', 'x': -852, 'y': 0, 'parallax': 0, 'blend': 'add', 'pulse': pulse},
        {'image': SHARED + 'vignette.recipe.json', 'x': -852, 'y': 0, 'parallax': 0, 'front': True},
    ]


# ---- the arenas -----------------------------------------------------------------------------------------

def forge_floor():
    """The main floor of the Forge: a channel of molten metal, presses hammering, the Heart far behind."""
    materials = {
        'floor': mat('concrete', 512, [190, 170, 160]),
        'brick': mat('brick', 1024, [150, 120, 110]),
        'rust': mat('rust', 768),
        'girder': mat('girder', 256),
        'chain': mat('girder', 64, [120, 110, 110]),
        'molten': mat('molten', 768, [255, 200, 160], [255, 170, 90], 0.15, [0.05, 0.0]),
        'furnace': mat('ember', 300, [160, 80, 50], [255, 140, 60], 0.3),
        'heart': {'texture': '../heart-chamber/recipes/heart.recipe.json', 'tile': 360, 'tint': [120, 40, 60],
                  'emissive': [255, 90, 120], 'pulse': 0.35},
    }
    s = [
        plane(0, 0, 200, 10000, 1800, 'floor'),
        plane(0, -10, -920, 10000, 440, 'molten'),
        box(0, -40, -690, 10000, 56, 30, 'girder'),
        box(0, -40, -1150, 10000, 56, 30, 'girder'),
        plane(0, 0, -2650, 12000, 3000, 'floor'),
        box(0, 0, -4200, 14000, 3400, 200, 'brick'),
        box(0, 2300, -2400, 14000, 80, 100, 'girder'),
        box(0, 2300, -1400, 14000, 80, 100, 'girder'),
    ]
    # furnaces along the back wall, their mouths glowing
    for x in (-3000, 3000):
        s += [box(x, 0, -3700, 900, 1400, 800, 'brick'),
              box(x, 260, -3290, 520, 420, 20, 'furnace'),
              cyl(x, 1400, -3700, 160, 1800, 'rust', sides=12)]
    # the Heart, hanging in its cage at the back
    s += [gem(0, 900, -3300, 150, 'heart'),
          cyl(0, 600, -3300, 300, 20, 'girder', sides=24),
          cyl(0, 1200, -3300, 300, 20, 'girder', sides=24)]
    for i in range(8):
        a = i * math.pi / 4
        s.append(cyl(round(300 * math.cos(a)), 600, round(-3300 + 300 * math.sin(a)), 10, 620, 'girder', sides=6))
    # pillars
    for x in (-3400, -1300, 1300, 3400):
        s.append(cyl(x, 0, -1700, 90, 2400, 'girder', sides=12))
    # drop presses, hammering away
    for i, x in enumerate((-2100, 2100)):
        s += [box(x, 0, -1900, 520, 260, 420, 'rust'),
              box(x - 220, 260, -1900, 60, 1200, 60, 'girder'),
              box(x + 220, 260, -1900, 60, 1200, 60, 'girder'),
              box(x, 1400, -1900, 520, 100, 420, 'girder'),
              box(x, 700, -1900, 360, 300, 300, 'rust', bob=[200, 1.4], phase=i * 0.7)]
    # buckets of scrap on chains off the gantry, rocking
    for i, x in enumerate((-2600, -800, 900, 2500)):
        s += hanging(x, -1400, 2300, 1500, 'chain',
                     [box(x, 640, -1400, 180, 160, 180, 'rust')], 5, 3.4 + i * 0.3, i * 0.9)
    return {'cameraDistance': 1600, 'cameraLift': 280, 'background': [14, 6, 6], 'fog': [34, 14, 10],
            'fogRange': [3000, 9000], 'materials': materials, 'shapes': s}, layers('haze-fire', [0.55, 1.0, 0.45])


def cindrex_rooftop():
    """The top of the Cindrex tower at night: rain, rusted roof kit, the city dropping away below."""
    rnd = random.Random(7)
    materials = {
        'pad': mat('helipad', 1024),
        'concrete': mat('concrete', 512, [120, 120, 130]),
        'rust': mat('rust', 512, [150, 150, 165]),
        'girder': mat('girder', 256),
        'city': mat('city', 900, [50, 50, 60], [230, 190, 150]),
        'city-far': mat('city', 1400, [40, 40, 50], [180, 150, 130]),
        'beacon': mat('beacon', 64, [200, 30, 40], [255, 40, 50], 0.85),
        'sign': mat('striplight', 400, [200, 40, 60], [255, 50, 80], 0.4),
    }
    s = [
        plane(0, 0, 0, 7600, 2500, 'pad'),
        box(0, -2400, -1250, 7600, 2520, 100, 'concrete'),
        box(0, 260, -1250, 7600, 24, 24, 'girder'),
    ]
    for x in range(-3600, 3601, 450):
        s.append(cyl(x, 0, -1250, 12, 270, 'girder', sides=6))
    # stair housing and a water tank on legs
    s += [box(-2800, 0, -700, 1000, 1000, 800, 'concrete'),
          box(-2800, 0, -290, 300, 600, 20, 'rust'),
          cyl(2800, 640, -800, 340, 700, 'rust', sides=16)]
    for dx, dz in ((-240, -240), (240, -240), (-240, 240), (240, 240)):
        s.append(cyl(2800 + dx, 0, -800 + dz, 18, 640, 'girder', sides=6))
    # air-con units with their fans going
    for i, x in enumerate((-1700, -1000, 1500)):
        s += [box(x, 0, -950, 360, 220, 280, 'rust'),
              box(x, 222, -950, 260, 12, 40, 'girder', spin=320 + i * 40, phase=i)]
    # radar mast, turning, with a warning light
    s += [cyl(2000, 0, -1150, 22, 760, 'girder', sides=8),
          box(2000, 760, -1150, 420, 50, 90, 'rust', spin=70),
          gem(2000, 860, -1150, 30, 'beacon', spin=0)]
    s += [cyl(-2400, 1000, -700, 16, 300, 'girder', sides=6),
          gem(-2400, 1340, -700, 30, 'beacon', spin=0)]
    # the city below: towers going down into the fog
    for i in range(40):
        z = -2600 - rnd.random() * 9000
        x = rnd.uniform(-9000, 9000)
        w = rnd.uniform(700, 1600)
        top = rnd.uniform(-2200, 300) + (z + 2600) * -0.06
        far = z < -7000
        s.append(box(round(x), -8000, round(z), round(w), round(top + 8000), round(w * rnd.uniform(0.6, 1.2)),
                     'city-far' if far else 'city'))
        if rnd.random() < 0.3:
            s.append(gem(round(x), round(top + 40), round(z), 26, 'beacon', spin=0))
    s.append(box(-1800, -300, -4200, 900, 260, 30, 'sign'))
    return {'cameraDistance': 1600, 'cameraLift': 320, 'background': [12, 12, 24], 'fog': [16, 18, 32],
            'fogRange': [3000, 15000], 'materials': materials, 'shapes': s}, layers('haze-cold', [0.5, 0.9, 0.15])


def slag_pits():
    """The open slag pits: black glassy ground, a glowing river, cranes tipping buckets in the smog."""
    rnd = random.Random(11)
    materials = {
        'slag': mat('slag', 768),
        'rock': mat('slag', 1600, [130, 110, 100]),
        'molten': mat('molten', 900, [255, 190, 150], [255, 150, 70], 0.2, [0.03, 0.01]),
        'pool': mat('molten', 600, [255, 190, 150], [255, 130, 50], 0.3, [0.0, 0.02]),
        'girder': mat('girder', 256),
        'rust': mat('rust', 512),
        'chain': mat('girder', 64, [120, 110, 110]),
    }
    s = [
        plane(0, 0, 0, 10000, 2200, 'slag'),
        plane(0, -30, -1450, 12000, 700, 'molten'),
        box(0, -60, -2300, 14000, 280, 1000, 'rock'),
        plane(0, 222, -2300, 14000, 1000, 'slag'),
        box(0, 0, -3600, 16000, 900, 1400, 'rock'),
        box(0, 0, -5600, 20000, 1000, 2200, 'rock'),
        box(-5200, 0, -4800, 3000, 1300, 1200, 'rock', rotate=8),
        box(4800, 0, -4900, 2600, 1200, 1200, 'rock', rotate=-6),
    ]
    for x in (-2600, 600, 3400):
        s.append(plane(x, 226, -2300, 900, 500, 'pool'))
    for x in (-4000, 1800):
        s.append(plane(x, 904, -3600, 1400, 800, 'pool'))
    # boulders of cooled slag
    for _ in range(14):
        x = rnd.choice([-1, 1]) * rnd.uniform(1800, 4200)
        s.append(box(round(x), 0, round(rnd.uniform(-1050, -700)), round(rnd.uniform(160, 420)),
                     round(rnd.uniform(90, 260)), round(rnd.uniform(160, 380)), 'rock', rotate=round(rnd.uniform(0, 90))))
    # two cranes, buckets swinging on their cables
    for i, (x, dx) in enumerate(((-2900, 1), (3100, -1))):
        top = 1250
        s += [box(x, 220, -2400, 160, top - 220, 160, 'girder'),
              box(x + dx * 500, top, -2400, 1400, 90, 90, 'girder'),
              box(x - dx * 200, top - 200, -2400, 240, 240, 240, 'rust')]
        hx = x + dx * 1000
        s += hanging(hx, -2400, top, 520, 'chain',
                     [box(hx, top - 820, -2400, 300, 300, 280, 'rust')], 5, 4.2 + i, i * 1.3)
    # smokestacks on the skyline
    for x in (-3400, -1600, 2000, 3800):
        s += [cyl(x, 0, -6200, 220, 1500, 'rust', sides=14),
              cyl(x, 1500, -6200, 240, 60, 'pool', sides=14)]
    return {'cameraDistance': 1600, 'cameraLift': 300, 'background': [34, 16, 10], 'fog': [44, 22, 14],
            'fogRange': [2600, 9500], 'materials': materials, 'shapes': s}, layers('haze-fire', [0.5, 1.0, 0.3])


def sub_level_nine():
    """Protocol's lab, nine floors down: tanks of something red, flickering tubes, a centrifuge turning."""
    materials = {
        'tile': mat('labtile', 512),
        'wall': mat('labtile', 768, [130, 140, 140]),
        'tank': mat('tank', 700, [200, 120, 130], [200, 30, 60], 0.25, [0.0, -0.12]),
        'steel': mat('girder', 256, [170, 180, 190]),
        'rust': mat('rust', 512, [140, 150, 160]),
        'strip': mat('striplight', 300, [220, 240, 255], [220, 240, 255], 0.7),
        'chain': mat('girder', 64),
    }
    s = [
        plane(0, 0, -200, 7000, 3200, 'tile'),
        box(0, 0, -1900, 7000, 2800, 100, 'wall'),
        box(-3300, 0, -900, 100, 2800, 2000, 'wall'),
        box(3300, 0, -900, 100, 2800, 2000, 'wall'),
        cyl(0, 940, -1790, 50, 7000, 'rust', axis='x', sides=10),
        cyl(0, 1060, -1790, 30, 7000, 'steel', axis='x', sides=8),
    ]
    # the tanks
    for x in (-2300, -1400, 1400, 2300):
        s += [box(x, 0, -1450, 420, 120, 420, 'steel'),
              cyl(x, 120, -1450, 170, 900, 'tank', sides=20),
              cyl(x, 1020, -1450, 190, 80, 'steel', sides=20),
              cyl(x, 1100, -1450, 30, 400, 'rust', sides=8)]
    # the centrifuge in the middle, arms turning with a pod on each end
    s += [cyl(0, 0, -1450, 160, 600, 'steel', sides=16),
          box(0, 600, -1450, 1000, 40, 70, 'steel', spin=150),
          box(0, 600, -1450, 70, 40, 1000, 'steel', spin=150)]
    # strip lights hanging on chains from the ceiling, swaying
    for i, x in enumerate((-1800, -600, 600, 1800)):
        s += hanging(x, -900, 2000, 1120, 'chain',
                     [box(x, 840, -900, 520, 40, 70, 'strip')], 3, 2.6 + i * 0.4, i * 0.6)
    # a gurney left where it was
    s += [box(-900, 260, -1100, 600, 40, 260, 'steel'),
          cyl(-1150, 0, -1100, 12, 260, 'steel', sides=6),
          cyl(-650, 0, -1100, 12, 260, 'steel', sides=6)]
    return {'cameraDistance': 1600, 'cameraLift': 260, 'background': [6, 8, 10], 'fog': [10, 14, 18],
            'fogRange': [2200, 7000], 'materials': materials, 'shapes': s}, layers('haze-blood', [0.55, 0.8, 3.5])


def the_pit():
    """The Pit: a ring painted on concrete, a cage round it, the crowd packed in and baying."""
    materials = {
        'ring': mat('ring', 2600),
        'concrete': mat('concrete', 512, [150, 140, 130]),
        'brick': mat('brick', 900, [130, 100, 90]),
        'girder': mat('girder', 256),
        'crowd': mat('crowd', 600, [230, 200, 180]),
        'bulb': mat('bulb', 64, [255, 220, 160], [255, 220, 150], 0.1),
        'chain': mat('girder', 64),
    }
    s = [
        plane(0, 0, 0, 6000, 2200, 'ring'),
        box(0, 0, -1150, 5000, 300, 80, 'concrete'),
        box(0, 300, -1150, 5000, 24, 24, 'girder'),
        box(0, 800, -1150, 5000, 24, 24, 'girder'),
        box(0, 0, -3000, 8000, 3000, 100, 'brick'),
        box(-2700, 0, -1500, 100, 3000, 3000, 'brick'),
        box(2700, 0, -1500, 100, 3000, 3000, 'brick'),
    ]
    for x in range(-2400, 2401, 400):
        s.append(cyl(x, 300, -1150, 12, 520, 'girder', sides=6))
    # the stands, stepping up, and the crowd on them - every block rocks to its own beat
    for tier in range(5):
        y = tier * 230
        z = -1400 - tier * 300
        s.append(box(0, 0, z - 150, 6000, y + 120, 300, 'concrete'))
        for j, x in enumerate(range(-2400, 2401, 800)):
            s.append(box(x, y + 120, z - 80, 800, 300, 40, 'crowd',
                         bob=[22, 0.45 + 0.07 * ((tier + j) % 4)], phase=round(0.13 * (tier * 7 + j * 3), 2)))
    # two bare bulbs on long flex, swinging
    for i, x in enumerate((-250, 500)):
        s += hanging(x, -500, 2200, 1360, 'chain', [gem(x, 810, -500, 26, 'bulb', spin=0)], 6, 2.4 + i * 0.5, i * 0.8)
    return {'cameraDistance': 1500, 'cameraLift': 300, 'background': [8, 6, 6], 'fog': [18, 12, 10],
            'fogRange': [2000, 6000], 'materials': materials, 'shapes': s}, layers('haze-dust', [0.75, 1.0, 0.7])


def old_foundry():
    """The old foundry, shut for years: dawn through broken windows, dead furnaces, chains still swinging."""
    materials = {
        'floor': mat('concrete', 512, [150, 140, 135]),
        'wood': mat('wood', 400),
        'brick': mat('brick', 1024, [140, 115, 105]),
        'window': mat('dawn', 600, [120, 100, 90], [210, 170, 140]),
        'girder': mat('girder', 256),
        'rust': mat('rust', 512),
        'chain': mat('girder', 64),
        'embers': mat('ember', 300, [80, 30, 20], [90, 30, 10], 0.5),
    }
    s = [
        plane(0, 0, -400, 9000, 3800, 'floor'),
        box(0, 0, -2900, 10000, 3600, 120, 'brick'),
    ]
    for x in (-2400, -1200, 0, 1200, 2400):
        s.append(box(x, 420, -2830, 640, 900, 20, 'window'))
    for x in (-3000, 3000):
        s += [box(x, 0, -2300, 900, 1500, 800, 'brick'),
              box(x, 200, -1890, 440, 380, 20, 'embers'),
              cyl(x, 1500, -2300, 180, 2100, 'rust', sides=12)]
    for z in (-2200, -1300):
        s.append(box(0, 1300, z, 10000, 90, 90, 'girder'))
    for x in (-3600, -1800, 1800, 3600):
        s.append(cyl(x, 0, -1700, 80, 2900, 'girder', sides=10))
    # a ladle left on its side, crates, a pile of scrap
    s += [cyl(900, 260, -1500, 260, 520, 'rust', axis='z', sides=16),
          box(-1500, 0, -1300, 300, 300, 300, 'wood', rotate=12),
          box(-1260, 0, -1150, 240, 240, 240, 'wood', rotate=-20),
          box(-1400, 300, -1260, 220, 220, 220, 'wood', rotate=30)]
    # chains and hooks off the roof beams, moving in the draught
    for i, x in enumerate((-2200, -300, 1500, 2600)):
        length = 1800 + i * 120
        s += hanging(x, -1300, 2800, length, 'chain',
                     [box(x, 2800 - length - 120, -1300, 80, 120, 40, 'rust')], 3, 5 + i * 0.5, i * 1.1)
    return {'cameraDistance': 1600, 'cameraLift': 280, 'background': [22, 20, 24], 'fog': [52, 46, 48],
            'fogRange': [2600, 8000], 'materials': materials, 'shapes': s}, layers('haze-dust', [0.7, 1.0, 0.08])


ARENAS = {
    'forge-floor': forge_floor,
    'cindrex-rooftop': cindrex_rooftop,
    'slag-pits': slag_pits,
    'sub-level-nine': sub_level_nine,
    'the-pit': the_pit,
    'old-foundry': old_foundry,
}


# ---- writing it out -------------------------------------------------------------------------------------

def compact(value):
    return json.dumps(value, separators=(', ', ': '))


def write(folder, scene, new_layers):
    path = os.path.join(ROOT, folder, 'arena.json')
    text = re.sub(r'(?m)^\s*//.*$', '', open(path, encoding='utf-8').read())
    arena = json.loads(text)
    arena['layers'] = new_layers
    arena.pop('scene', None)
    head = json.dumps(arena, indent=2)[:-2]  # everything but the closing brace
    lines = ['  "scene": {']
    for key in ('cameraDistance', 'cameraLift', 'background', 'fog', 'fogRange'):
        lines.append(f'    "{key}": {compact(scene[key])},')
    lines.append('    "materials": {')
    mats = list(scene['materials'].items())
    for i, (name, m) in enumerate(mats):
        lines.append(f'      "{name}": {compact(m)}' + (',' if i < len(mats) - 1 else ''))
    lines.append('    },')
    lines.append('    "shapes": [')
    for i, shape in enumerate(scene['shapes']):
        lines.append('      ' + compact(shape) + (',' if i < len(scene['shapes']) - 1 else ''))
    lines.append('    ]')
    lines.append('  }')
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write(head + ',\n' + '\n'.join(lines) + '\n}\n')
    print(f'{folder}: {len(scene["shapes"])} shapes, {len(scene["materials"])} materials')


if __name__ == '__main__':
    for folder, build in ARENAS.items():
        scene, new_layers = build()
        write(folder, scene, new_layers)
