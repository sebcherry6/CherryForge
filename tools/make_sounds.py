# Builds the fight's sound effects (content/sounds/*.wav) from Kenney's CC0 sound packs, layered and
# processed with ffmpeg: punches with real weight under them, metal guards, crunchy knockdowns, wall
# clangs, energy blasts for ki. Whooshes are made here from shaped noise.
#
#   python tools/make_sounds.py <folder with the unzipped packs>
#
# The folder needs Kenney's impact-sounds, sci-fi-sounds, interface-sounds and ui-audio packs unzipped into
# subfolders of those names (kenney.nl - all CC0). Needs ffmpeg on the PATH, and numpy.

import math
import os
import shutil
import subprocess
import sys
import tempfile
import wave

import numpy as np

RATE = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.environ.get("SOUNDS_OUT", os.path.join(ROOT, "content", "sounds"))


def find(packs, name):
    for dirpath, _, files in os.walk(packs):
        if name + ".ogg" in files:
            return os.path.join(dirpath, name + ".ogg")
    raise FileNotFoundError(name)


def layer(name, gain=0.0, delay=0, pitch=1.0, cut=None, fx=""):
    """One sample in a mix: dB gain, ms delay, pitch (as a speed - lower is heavier), seconds to keep,
    and any extra ffmpeg filters."""
    return {"name": name, "gain": gain, "delay": delay, "pitch": pitch, "cut": cut, "fx": fx}


def mix(packs, out, layers, master="", length=None, peak=-1.0):
    """Mixes the layers down to one mono 16-bit wav, compressed and brought up to "peak" dBFS."""
    cmd = ["ffmpeg", "-v", "error", "-y"]
    chains = []
    for i, l in enumerate(layers):
        path = l["name"] if os.path.isabs(l["name"]) else find(packs, l["name"])
        cmd += ["-i", path]
        steps = ["aformat=channel_layouts=mono", f"aresample={RATE}"]
        if l["pitch"] != 1.0:
            steps += [f"asetrate={int(RATE * l['pitch'])}", f"aresample={RATE}"]
        if l["cut"]:
            steps += [f"atrim=0:{l['cut']}", f"afade=t=out:st={max(0.0, l['cut'] - 0.05):.3f}:d=0.05"]
        if l["fx"]:
            steps.append(l["fx"])
        steps += [f"volume={l['gain']}dB", f"adelay={l['delay']}"]
        chains.append(f"[{i}:a]" + ",".join(steps) + f"[l{i}]")
    inputs = "".join(f"[l{i}]" for i in range(len(layers)))
    tail = f"amix=inputs={len(layers)}:normalize=0:duration=longest,highpass=f=28"
    if master:
        tail += "," + master
    tail += ",acompressor=threshold=-18dB:ratio=3:attack=2:release=80:makeup=2"
    if length:
        tail += f",atrim=0:{length},afade=t=out:st={max(0.0, length - 0.08):.3f}:d=0.08"
    graph = ";".join(chains) + f";{inputs}{tail}[out]"
    with tempfile.TemporaryDirectory() as tmp:
        raw = os.path.join(tmp, "raw.wav")
        subprocess.run(cmd + ["-filter_complex", graph, "-map", "[out]", "-ac", "1", "-ar", str(RATE), raw], check=True)
        normalise(raw, out, peak)


def normalise(src, out, peak):
    with wave.open(src) as w:
        data = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float64) / 32768
    write(out, data / max(np.abs(data).max(), 1e-6) * 10 ** (peak / 20))


def write(path, samples):
    samples = np.clip(samples, -1, 1)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes((samples * 32767).astype(np.int16).tobytes())


def whoosh(path, length, low, high, seed, peak=-4.0, heavy=False):
    """Air torn by a fist: noise through a band that sweeps up then down, swelling and dying away."""
    rng = np.random.default_rng(seed)
    n = int(length * RATE)
    t = np.linspace(0, 1, n)
    noise = rng.normal(0, 1, n)
    # the band's centre swings up and back as the limb passes
    centre = low + (high - low) * np.sin(np.pi * np.clip(t * 1.15, 0, 1)) ** 1.5
    out = np.zeros(n)
    band, prev = 0.0, 0.0
    for i in range(n):
        # a two-pole resonant band-pass, tuned sample by sample
        f = 2 * math.sin(math.pi * centre[i] / RATE)
        q = 0.55
        prev += f * band
        hp = noise[i] - prev - q * band
        band += f * hp
        out[i] = band
    envelope = np.sin(np.pi * np.clip(t, 0, 1)) ** (1.4 if heavy else 2.0) * np.exp(-t * (1.0 if heavy else 2.0))
    out *= envelope
    if heavy:
        # a low thrum under the big swings
        out += 0.25 * np.sin(2 * np.pi * 70 * t * length) * envelope
    write(path, out / max(np.abs(out).max(), 1e-6) * 10 ** (peak / 20))


def build(packs):
    os.makedirs(OUT, exist_ok=True)
    punch_m = [f"impactPunch_medium_00{i}" for i in range(5)]
    punch_h = [f"impactPunch_heavy_00{i}" for i in range(5)]
    soft_h = [f"impactSoft_heavy_00{i}" for i in range(5)]
    plate = [f"impactPlate_medium_00{i}" for i in range(5)]
    plate_h = [f"impactPlate_heavy_00{i}" for i in range(5)]
    metal_h = [f"impactMetal_heavy_00{i}" for i in range(5)]
    crunch = [f"explosionCrunch_00{i}" for i in range(5)]
    w = lambda name: os.path.join(OUT, name + ".wav")

    # light hits: a sharp punch with a soft body thump under it
    for k in range(4):
        mix(packs, w(f"hit_light_{k + 1}"), [layer(punch_m[k], 0, pitch=0.92), layer(soft_h[k], -9, pitch=0.8, cut=0.18)], length=0.35)
    # heavy hits: punch, a crunch of bone, a deep thud
    for k in range(4):
        mix(packs, w(f"hit_heavy_{k + 1}"), [layer(punch_h[k], 0, pitch=0.85), layer(crunch[k], -10, pitch=0.9, cut=0.3, fx="lowpass=f=2400"),
                                             layer(soft_h[k + 1], -4, pitch=0.6, cut=0.3)], length=0.55)
    # guards: a forearm on armour
    for k in range(3):
        mix(packs, w(f"block_{k + 1}"), [layer(plate[k], -1, pitch=0.9, cut=0.3), layer(soft_h[k], -10, pitch=0.9, cut=0.15)], length=0.35)
    # landing flat: body on a steel floor
    for k in range(3):
        mix(packs, w(f"land_{k + 1}"), [layer(soft_h[k + 2 if k + 2 < 5 else k], 0, pitch=0.65), layer(plate_h[k], -8, pitch=0.7, cut=0.4),
                                        layer("lowFrequency_explosion_000", -12, pitch=1.2, cut=0.35)], length=0.6)
    # bounced off the wall: a slam into sheet metal
    for k in range(2):
        mix(packs, w(f"wall_bounce_{k + 1}"), [layer(metal_h[k], 0, pitch=0.75), layer(punch_h[k + 2], -3, pitch=0.8), layer(crunch[k + 2], -8, cut=0.5)],
            length=0.9)
    # armour soaking a hit
    for k in range(2):
        mix(packs, w(f"armour_{k + 1}"), [layer(metal_h[k + 2], 0, pitch=0.7), layer(punch_m[k], -6, pitch=0.8)], length=0.6)
    # grabs: a fistful of collar and a shove
    for k in range(2):
        mix(packs, w(f"grab_{k + 1}"), [layer(soft_h[k + 3], 0, pitch=1.0, cut=0.25), layer(punch_m[k + 2], -8, pitch=0.7, cut=0.2)], length=0.35)
    mix(packs, w("escape"), [layer(plate[3], 0, pitch=1.1, cut=0.3), layer("forceField_000", -6, pitch=1.3, cut=0.3)], length=0.4)
    # the knockout: everything at once, with a long fall-off
    mix(packs, w("ko"), [layer(punch_h[4], 0, pitch=0.7), layer(crunch[4], -2, pitch=0.75), layer("lowFrequency_explosion_001", -2, pitch=0.8),
                         layer(metal_h[4], -8, pitch=0.5)], master="aecho=0.8:0.5:120|260:0.35|0.2", length=2.2)
    mix(packs, w("counter"), [layer("impactBell_heavy_000", -2, pitch=1.2, cut=0.8), layer(punch_h[1], 0, pitch=0.85)], length=0.9)
    # ki: energy, not whistles
    for k in range(3):
        mix(packs, w(f"ki_fire_{k + 1}"), [layer(f"laserLarge_00{k}", 0, pitch=0.7), layer(f"forceField_00{k + 1}", -6, pitch=0.8, cut=0.5),
                                           layer("lowFrequency_explosion_000", -10, pitch=1.3, cut=0.4)], length=0.9)
    mix(packs, w("ki_charge"), [layer("spaceEngineLarge_002", 0, pitch=0.8, cut=1.4, fx="afade=t=in:d=0.3"), layer("forceField_003", -5, pitch=0.6, cut=1.4)],
        length=1.4)
    for k in range(2):
        mix(packs, w(f"clash_{k + 1}"), [layer(f"forceField_00{k + 2}", 0, pitch=0.9), layer(metal_h[k + 1], -3, pitch=0.8), layer(crunch[k], -6)], length=0.9)
    mix(packs, w("super"), [layer("forceField_004", 0, pitch=0.7), layer("lowFrequency_explosion_000", -3, pitch=0.9),
                            layer("impactBell_heavy_002", -10, pitch=0.6)], master="aecho=0.8:0.4:90:0.3", length=1.6)
    mix(packs, w("cinematic_start"), [layer("lowFrequency_explosion_001", 0, pitch=0.7), layer("forceField_001", -4, pitch=0.5),
                                      layer("impactBell_heavy_003", -8, pitch=0.5)], master="aecho=0.8:0.5:150|300:0.3|0.2", length=2.4)
    for k in range(2):
        mix(packs, w(f"cinematic_impact_{k + 1}"), [layer(punch_h[k + 3], 0, pitch=0.6), layer(crunch[k + 3], -1, pitch=0.7),
                                                    layer("lowFrequency_explosion_000", -2, pitch=0.75)], master="aecho=0.7:0.4:110:0.25", length=1.6)
    mix(packs, w("overheat"), [layer("thrusterFire_002", 0, pitch=0.8, cut=1.0), layer("computerNoise_001", -8, pitch=0.7, cut=1.0)], length=1.0)
    mix(packs, w("meltdown"), [layer("lowFrequency_explosion_001", 0, pitch=0.6), layer("spaceEngineLow_002", -4, pitch=0.6, cut=2.5),
                               layer("forceField_002", -8, pitch=0.4)], master="aecho=0.8:0.5:200|400:0.3|0.2", length=3.0)
    # the announcer's beats: a struck bell for the round, a hit and a boom for FIGHT
    mix(packs, w("round"), [layer("impactBell_heavy_001", 0, pitch=0.55), layer("lowFrequency_explosion_000", -8, pitch=0.9)],
        master="aecho=0.8:0.5:180:0.3", length=2.0)
    mix(packs, w("fight"), [layer("impactBell_heavy_004", -2, pitch=0.7), layer(crunch[1], -2, pitch=0.7), layer("lowFrequency_explosion_001", 0, pitch=1.0)],
        master="aecho=0.8:0.5:140:0.3", length=1.8)
    # menus
    mix(packs, w("ui_move"), [layer("click_002", 0, pitch=0.8, cut=0.12), layer("tick_002" if has(packs, "tick_002") else "click_003", -12, cut=0.08)],
        length=0.15, peak=-8)
    mix(packs, w("ui_select"), [layer("confirmation_002", -2, pitch=0.8, cut=0.5), layer(metal_h[0], -14, pitch=1.2, cut=0.3)], length=0.5, peak=-5)
    mix(packs, w("ui_back"), [layer("back_002", 0, pitch=0.8, cut=0.4)], length=0.4, peak=-7)
    # whooshes
    for k in range(4):
        whoosh(w(f"swing_{k + 1}"), 0.22 + 0.03 * k, 500, 2600 + 300 * k, seed=10 + k)
    for k in range(3):
        whoosh(w(f"swing_heavy_{k + 1}"), 0.38 + 0.05 * k, 220, 1500 + 200 * k, seed=20 + k, heavy=True)


def has(packs, name):
    try:
        find(packs, name)
        return True
    except FileNotFoundError:
        return False


if __name__ == "__main__":
    if not shutil.which("ffmpeg"):
        sys.exit("ffmpeg isn't on the PATH")
    build(sys.argv[1] if len(sys.argv) > 1 else ".")
    print("sounds written to", OUT)
