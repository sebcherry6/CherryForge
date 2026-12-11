"""Makes CherryForge's sound effects and music from scratch - pure synthesis, no samples, all original.

    python tools/make_audio.py            everything
    python tools/make_audio.py sounds     just the effects  (content/sounds/*.wav)
    python tools/make_audio.py music      just the music    (content/music/*.ogg - needs ffmpeg)

Needs numpy and scipy. Everything's seeded, so the same script makes the same files every time.

Effects come in numbered variations (hit_light_1.wav, hit_light_2.wav...) and the game picks one at random
each time, so repeated hits don't sound like a machine gun. Music is one loop per arena (named after the
arena's folder), plus menu.ogg, fight.ogg (for any arena without its own) and victory.ogg. Any of these can
be swapped for a real recording with the same name.
"""
import os
import subprocess
import sys
import tempfile

import numpy as np
from scipy import signal

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "content")
SOUNDS = os.path.join(ROOT, "sounds")
MUSIC = os.path.join(ROOT, "music")


# ---- building blocks ---------------------------------------------------------------------------------

def t_of(seconds):
    return np.arange(int(seconds * SR)) / SR


def env(n, attack=0.002, decay=0.2, curve=1.0):
    """attack then an exponential-ish fall, n samples long"""
    t = np.arange(n) / SR
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    d = np.exp(-np.maximum(t - attack, 0) / max(decay, 1e-4))
    return a * d ** curve


def sweep(f0, f1, seconds, shape=3.0):
    """a sine whose pitch slides from f0 to f1 (exponentially fast at first)"""
    t = t_of(seconds)
    k = np.exp(-shape * t / seconds)
    f = f1 + (f0 - f1) * k
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def noise(seconds, rng):
    return rng.uniform(-1, 1, int(seconds * SR))


def filt(x, kind, freq, order=2):
    nyq = SR / 2
    if kind == "band":
        lo, hi = freq
        sos = signal.butter(order, [lo / nyq, min(hi / nyq, 0.99)], btype="band", output="sos")
    else:
        sos = signal.butter(order, min(freq / nyq, 0.99), btype=kind, output="sos")
    return signal.sosfilt(sos, x)


def drive(x, amount):
    return np.tanh(x * amount) / np.tanh(amount)


def pad_to(x, n):
    return x[:n] if len(x) >= n else np.concatenate([x, np.zeros(n - len(x))])


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += p
    return out


def reverb(x, seconds=1.2, wet=0.25, rng=None, stereo=False):
    """a cheap room: decaying noise as the impulse response"""
    rng = rng or np.random.default_rng(7)
    n = int(seconds * SR)
    ir = rng.uniform(-1, 1, n) * np.exp(-np.arange(n) / (n / 5))
    ir = filt(ir, "low", 6000)
    ir /= np.sqrt(np.sum(ir ** 2))
    tail = signal.fftconvolve(x, ir)[: len(x) + n]
    return mix(x * (1 - wet), tail * wet)


def warp(x, speeds):
    """reads x faster and slower over time - turns filtered noise into a whoosh that sweeps"""
    speed = np.interp(np.linspace(0, 1, len(x)), np.linspace(0, 1, len(speeds)), speeds)
    pos = np.cumsum(speed)
    pos = pos[pos < len(x) - 1]
    return np.interp(pos, np.arange(len(x)), x)


def metal(base, partials, seconds, rng, decay=0.3):
    """inharmonic partials - anything metallic, from a clank to a bell"""
    t = t_of(seconds)
    out = np.zeros_like(t)
    for i, ratio in enumerate(partials):
        detune = 1 + rng.uniform(-0.004, 0.004)
        out += np.sin(2 * np.pi * base * ratio * detune * t + rng.uniform(0, 6)) * np.exp(-t / (decay / (1 + i * 0.35))) / (1 + i * 0.5)
    return out


def normalise(x, peak=0.89):
    m = np.max(np.abs(x))
    return x if m == 0 else x * (peak / m)


def write_wav(path, x):
    from scipy.io import wavfile
    x = normalise(np.asarray(x, dtype=np.float64))
    fade = min(len(x), int(0.004 * SR))
    x[-fade:] *= np.linspace(1, 0, fade)
    data = (x * 32767).astype(np.int16)
    wavfile.write(path, SR, data)


# ---- the effects -------------------------------------------------------------------------------------

def swing(rng, heavy=False):
    length = 0.36 if heavy else 0.22
    base = filt(noise(length * 2.2, rng), "band", (300, 1400) if heavy else (900, 3200), order=2)
    whoosh = warp(base, [0.7, 1.7, 2.2, 1.2, 0.8] if heavy else [0.9, 2.4, 2.8, 1.3])
    whoosh = pad_to(whoosh, int(length * SR))
    shape = np.sin(np.linspace(0, np.pi, len(whoosh))) ** 1.6
    return whoosh * shape


def hit_light(rng):
    thump = sweep(rng.uniform(190, 230), 60, 0.12) * env(int(0.12 * SR), 0.001, 0.035)
    crack = filt(noise(0.05, rng), "high", 2500) * env(int(0.05 * SR), 0.0005, 0.008)
    body = filt(noise(0.09, rng), "band", (350, 1600)) * env(int(0.09 * SR), 0.001, 0.02)
    return drive(mix(thump * 1.0, crack * 0.55, body * 0.7), 2.2)


def hit_heavy(rng):
    thump = sweep(rng.uniform(140, 170), 42, 0.35) * env(int(0.35 * SR), 0.001, 0.09)
    crunch = filt(noise(0.16, rng), "band", (200, 2600)) * env(int(0.16 * SR), 0.001, 0.035)
    crack = filt(noise(0.06, rng), "high", 3000) * env(int(0.06 * SR), 0.0005, 0.01)
    x = drive(mix(thump * 1.2, crunch * 0.9, crack * 0.5), 3.0)
    return reverb(x, 0.6, 0.18, rng)


def block(rng):
    clank = metal(rng.uniform(480, 560), [1, 2.76, 5.4, 8.93], 0.35, rng, decay=0.09)
    click = filt(noise(0.02, rng), "high", 3000) * env(int(0.02 * SR), 0.0003, 0.004)
    thud = sweep(160, 80, 0.08) * env(int(0.08 * SR), 0.001, 0.02)
    return mix(clank * 0.7, click * 0.6, thud * 0.6)


def ko(rng):
    boom = sweep(110, 28, 1.2, 2.0) * env(int(1.2 * SR), 0.002, 0.35)
    rumble = filt(noise(1.6, rng), "low", 220) * env(int(1.6 * SR), 0.01, 0.5)
    crack = filt(noise(0.1, rng), "high", 2000) * env(int(0.1 * SR), 0.0005, 0.02)
    x = drive(mix(boom * 1.2, rumble * 1.4, crack * 0.6), 2.5)
    return reverb(x, 2.2, 0.35, rng)


def stab_chord(freqs, seconds, rng, cutoff=2400):
    t = t_of(seconds)
    out = np.zeros_like(t)
    for f in freqs:
        for d in (-0.006, 0, 0.007):
            out += signal.sawtooth(2 * np.pi * f * (1 + d) * t + rng.uniform(0, 6))
    return filt(out, "low", cutoff) * env(len(t), 0.004, seconds / 3)


def fight(rng):
    # a brass-ish stab on a big hit - the "FIGHT!" moment
    chord = stab_chord([110, 164.8, 220, 261.6, 329.6], 1.4, rng)
    hit = hit_heavy(rng)
    x = mix(chord * 0.6, hit * 0.9)
    return reverb(x, 1.8, 0.3, rng)


def round_call(rng):
    bell = metal(330, [1, 2.0, 2.76, 4.07, 5.4], 1.8, rng, decay=0.7)
    return reverb(bell, 1.5, 0.25, rng)


def ki_charge(rng):
    secs = 1.3
    t = t_of(secs)
    f = 70 + 160 * (t / secs) ** 1.5
    hum = signal.sawtooth(2 * np.pi * np.cumsum(f) / SR) * (0.6 + 0.4 * np.sin(2 * np.pi * 9 * t))
    hum = filt(hum, "low", 1200)
    crackle = filt(noise(secs, rng), "high", 3500) * (rng.uniform(0, 1, len(t)) > 0.985) * 3
    shimmer = filt(noise(secs, rng), "band", (5000, 9000)) * (t / secs) ** 2
    x = mix(hum * 0.8, crackle * 0.5, shimmer * 0.4) * np.clip(t / 0.15, 0, 1) * np.clip((secs - t) / 0.2, 0, 1)
    return x


def ki_fire(rng):
    zap = sweep(rng.uniform(1600, 2000), 180, 0.3, 4) * env(int(0.3 * SR), 0.001, 0.09)
    hiss = filt(noise(0.3, rng), "band", (1500, 6000)) * env(int(0.3 * SR), 0.001, 0.06)
    return reverb(drive(mix(zap, hiss * 0.5), 2.0), 0.5, 0.2, rng)


def clash(rng):
    t = t_of(0.6)
    ring = np.sin(2 * np.pi * 700 * t) * np.sin(2 * np.pi * 1130 * t) * env(len(t), 0.001, 0.12)
    burst = filt(noise(0.6, rng), "band", (800, 7000)) * env(len(t), 0.001, 0.07)
    return reverb(drive(mix(ring, burst, hit_heavy(rng) * 0.6), 2.0), 0.8, 0.25, rng)


def grab(rng):
    thud = sweep(130, 60, 0.15) * env(int(0.15 * SR), 0.002, 0.04)
    cloth = filt(noise(0.18, rng), "band", (400, 2500)) * env(int(0.18 * SR), 0.01, 0.05)
    return mix(thud, cloth * 0.6)


def escape(rng):
    snap = filt(noise(0.03, rng), "high", 2500) * env(int(0.03 * SR), 0.0003, 0.006)
    return mix(snap * 1.2, swing(rng) * 0.6)


def wall_bounce(rng):
    x = hit_heavy(rng)
    rattle = np.zeros(int(0.5 * SR))
    for i, at in enumerate([0.05, 0.11, 0.16, 0.22, 0.27, 0.33]):
        start = int(at * SR)
        click = metal(rng.uniform(250, 420), [1, 2.3, 3.9], 0.08, rng, decay=0.03) * 0.5 / (1 + i * 0.4)
        rattle[start:start + len(click)] += click[: len(rattle) - start]
    return mix(x, rattle)


def counter(rng):
    shing = metal(2100, [1, 1.5, 2.43, 3.6], 0.6, rng, decay=0.2)
    return reverb(mix(shing * 0.6, hit_heavy(rng) * 0.8), 0.9, 0.25, rng)


def super_freeze(rng):
    secs = 0.7
    riser = filt(noise(secs, rng), "band", (400, 4000)) * np.linspace(0, 1, int(secs * SR)) ** 2
    drop = sweep(220, 45, 0.5, 2) * env(int(0.5 * SR), 0.002, 0.2)
    x = np.concatenate([riser, np.zeros(int(0.5 * SR))])
    x[int(0.6 * SR):int(0.6 * SR) + len(drop)] += drop * 1.3
    return reverb(drive(x, 2.0), 1.2, 0.3, rng)


def cinematic_start(rng):
    secs = 1.1
    t = t_of(secs)
    riser = signal.sawtooth(2 * np.pi * np.cumsum(60 + 260 * (t / secs) ** 2) / SR)
    riser = filt(riser, "low", 2500) * (t / secs) ** 1.5
    air = filt(noise(secs, rng), "high", 3000) * (t / secs) ** 3
    x = np.concatenate([mix(riser * 0.6, air * 0.4), np.zeros(int(1.5 * SR))])
    impact = ko(rng)
    x = mix(x, np.concatenate([np.zeros(int(secs * SR)), impact]))
    return x


def cinematic_impact(rng):
    return mix(ko(rng) * 0.9, hit_heavy(rng), stab_chord([55, 82.4, 110], 1.2, rng, 900) * 0.5)


def meltdown(rng):
    secs = 2.6
    t = t_of(secs)
    drone = np.zeros_like(t)
    for f in (41.2, 43.65, 61.7, 82.4, 87.3):  # a nasty little cluster
        drone += signal.sawtooth(2 * np.pi * f * t + rng.uniform(0, 6))
    drone = filt(drone, "low", 900) * env(len(t), 0.25, 1.2)
    return reverb(drive(mix(drone * 0.7, ko(rng) * 0.7), 2.0), 2.0, 0.35, rng)


def overheat(rng):
    secs = 1.1
    hiss = filt(noise(secs, rng), "high", 3000) * env(int(secs * SR), 0.03, 0.35)
    sizzle = filt(noise(secs, rng), "band", (6000, 12000)) * (rng.uniform(0, 1, int(secs * SR)) > 0.9) * env(int(secs * SR), 0.05, 0.4)
    return mix(hiss, sizzle * 0.8)


def armour(rng):
    clang = metal(rng.uniform(170, 200), [1, 2.1, 3.3, 4.8], 0.4, rng, decay=0.12)
    return mix(clang * 0.8, hit_light(rng) * 0.6)


def land(rng):
    thud = sweep(110, 50, 0.12) * env(int(0.12 * SR), 0.002, 0.03)
    dust = filt(noise(0.12, rng), "low", 900) * env(int(0.12 * SR), 0.003, 0.03)
    return mix(thud, dust * 0.5)


def ui_move(rng):
    t = t_of(0.05)
    return np.sin(2 * np.pi * 1800 * t) * env(len(t), 0.0005, 0.01) + filt(noise(0.05, rng), "high", 4000) * env(len(t), 0.0003, 0.004) * 0.4


def ui_select(rng):
    t = t_of(0.18)
    a = np.sin(2 * np.pi * 660 * t) * env(len(t), 0.001, 0.05)
    b = np.sin(2 * np.pi * 990 * t) * env(len(t), 0.001, 0.07)
    b = np.concatenate([np.zeros(int(0.05 * SR)), b])[: len(t)]
    return mix(a, b, hit_light(rng) * 0.35)


def ui_back(rng):
    t = t_of(0.16)
    return sweep(700, 330, 0.16, 2) * env(len(t), 0.001, 0.05)


EFFECTS = {
    # name: (maker, variations)
    "swing": (lambda r: swing(r), 4),
    "swing_heavy": (lambda r: swing(r, heavy=True), 3),
    "hit_light": (hit_light, 4),
    "hit_heavy": (hit_heavy, 4),
    "block": (block, 3),
    "ko": (ko, 1),
    "fight": (fight, 1),
    "round": (round_call, 1),
    "ki_charge": (ki_charge, 1),
    "ki_fire": (ki_fire, 3),
    "clash": (clash, 2),
    "grab": (grab, 2),
    "escape": (escape, 1),
    "wall_bounce": (wall_bounce, 2),
    "counter": (counter, 1),
    "super": (super_freeze, 1),
    "cinematic_start": (cinematic_start, 1),
    "cinematic_impact": (cinematic_impact, 2),
    "meltdown": (meltdown, 1),
    "overheat": (overheat, 1),
    "armour": (armour, 2),
    "land": (land, 3),
    "ui_move": (ui_move, 1),
    "ui_select": (ui_select, 1),
    "ui_back": (ui_back, 1),
}


def make_sounds():
    os.makedirs(SOUNDS, exist_ok=True)
    # the old single files are replaced by the numbered sets
    for old in os.listdir(SOUNDS):
        if old.endswith(".wav"):
            os.remove(os.path.join(SOUNDS, old))
    for seed, (name, (maker, count)) in enumerate(EFFECTS.items()):
        for i in range(count):
            rng = np.random.default_rng(1000 + seed * 37 + i)
            path = os.path.join(SOUNDS, f"{name}.wav" if count == 1 else f"{name}_{i + 1}.wav")
            write_wav(path, maker(rng))
    print(f"effects: {sum(c for _, c in EFFECTS.values())} files in {SOUNDS}")



# ---- music -------------------------------------------------------------------------------------------
#
# A tiny sequencer: each track is a key, a tempo, a chord progression (minor-key scale degrees, one chord
# every two bars), and 16-step patterns for drums, bass and an arpeggio. The song runs
#   groove (8 bars) -> groove + arp (8) -> peak (8) -> breakdown (4)
# and loops back to the start; the reverb tail at the end is folded onto the beginning so the loop is
# seamless.

MINOR = [0, 2, 3, 5, 7, 8, 10]


def midi(n):
    return 440.0 * 2 ** ((n - 69) / 12)


def chord_notes(root, degree, octave=0):
    """the minor-key triad on a scale degree (0-6), as midi numbers"""
    notes = []
    for step in (0, 2, 4):
        d = degree + step
        notes.append(root + 12 * octave + MINOR[d % 7] + 12 * (d // 7))
    return notes


class Kit:
    """the drums and the instruments one track plays, made once and reused"""

    def __init__(self, rng, style):
        self.rng = rng
        self.style = style
        n = lambda s: int(s * SR)
        tune = style.get("kick_tune", 1.0)
        self.kick = drive(mix(sweep(150 * tune, 45 * tune, 0.3, 4) * env(n(0.3), 0.001, 0.11),
                              filt(noise(0.01, rng), "high", 3000) * env(n(0.01), 0.0003, 0.002) * 0.4), 1.8)
        self.snare = mix(sweep(230, 170, 0.12) * env(n(0.12), 0.001, 0.03) * 0.6,
                         filt(noise(0.25, rng), "band", (1200, 9000)) * env(n(0.25), 0.001, 0.06))
        clap = np.zeros(n(0.2))
        for at in (0, 0.011, 0.022):
            burst = filt(noise(0.2, rng), "band", (900, 5000)) * env(n(0.2), 0.0005, 0.02 if at < 0.02 else 0.07)
            clap[n(at):] += burst[: len(clap) - n(at)]
        self.clap = clap
        self.hat = filt(noise(0.05, rng), "high", 7000) * env(n(0.05), 0.0005, 0.012)
        self.open_hat = filt(noise(0.3, rng), "high", 6500) * env(n(0.3), 0.001, 0.09)
        self.clang = metal(style.get("clang", 380), [1, 2.76, 5.4, 8.93], 0.5, rng, decay=0.16)
        self.cache = {}

    def bass(self, note, seconds):
        key = ("bass", note, round(seconds, 3))
        if key not in self.cache:
            t = t_of(seconds)
            f = midi(note)
            wave = signal.sawtooth(2 * np.pi * f * t) * 0.6 + signal.square(2 * np.pi * f / 2 * t) * 0.5
            cutoff_env = np.exp(-t / 0.09)
            # a filter sweep per note: two filters blended by the envelope
            bright = filt(wave, "low", self.style.get("bass_bright", 1400))
            dark = filt(wave, "low", 220)
            x = dark + (bright - dark) * cutoff_env
            x = drive(x * env(len(t), 0.003, seconds * 0.8, 0.5), self.style.get("bass_drive", 2.5))
            self.cache[key] = x
        return self.cache[key]

    def pad(self, notes, seconds):
        key = ("pad", tuple(notes), round(seconds, 3))
        if key not in self.cache:
            t = t_of(seconds)
            left, right = np.zeros_like(t), np.zeros_like(t)
            for note in notes:
                f = midi(note)
                left += signal.sawtooth(2 * np.pi * f * 0.997 * t + 1.1) + signal.sawtooth(2 * np.pi * f * 1.004 * t)
                right += signal.sawtooth(2 * np.pi * f * 1.003 * t + 2.3) + signal.sawtooth(2 * np.pi * f * 0.996 * t)
            cut = self.style.get("pad_cut", 1300)
            shape = np.clip(t / 0.6, 0, 1) * np.clip((seconds - t) / 0.4, 0, 1)
            self.cache[key] = (filt(left, "low", cut) * shape, filt(right, "low", cut) * shape)
        return self.cache[key]

    def arp(self, note, seconds):
        key = ("arp", note, round(seconds, 3))
        if key not in self.cache:
            t = t_of(seconds)
            f = midi(note)
            wave = signal.square(2 * np.pi * f * t, duty=0.3) * 0.7 + signal.sawtooth(2 * np.pi * f * 2.002 * t) * 0.25
            self.cache[key] = filt(wave, "low", self.style.get("arp_cut", 3200)) * env(len(t), 0.002, seconds * 0.5)
        return self.cache[key]

    def lead(self, note, seconds):
        t = t_of(seconds)
        f = midi(note) * (1 + 0.006 * np.sin(2 * np.pi * 5.5 * t) * np.clip(t / 0.25, 0, 1))
        wave = signal.sawtooth(2 * np.pi * np.cumsum(f) / SR) + signal.sawtooth(2 * np.pi * np.cumsum(f * 1.006) / SR)
        return filt(wave, "low", 2600) * env(len(t), 0.02, seconds, 0.4) * np.clip((seconds - t) / 0.05, 0, 1)


def place(buffer, sound, at, gain=1.0, pan=0.0):
    """adds a mono (or (left, right)) sound into the stereo buffer at sample `at`"""
    if isinstance(sound, tuple):
        left, right = sound
    else:
        left = right = sound
    n = min(len(left), buffer.shape[1] - at)
    if n <= 0:
        return
    lg, rg = gain * min(1, 1 - pan), gain * min(1, 1 + pan)
    buffer[0, at:at + n] += left[:n] * lg
    buffer[1, at:at + n] += right[:n] * rg


def hits(pattern):
    return [i for i, c in enumerate(pattern) if c != "."]


def master(out, level):
    """sets the loudness (RMS around -16 dBFS, so the effects sit on top) and rounds off the odd peak"""
    rms = np.sqrt(np.mean(out ** 2))
    if rms > 0:
        out = out * (level / rms)
    return np.tanh(out)


def render_track(style, seed):
    rng = np.random.default_rng(seed)
    kit = Kit(rng, style)
    bpm = style["bpm"]
    step = 60.0 / bpm / 4
    bar = step * 16
    sections = style.get("sections", [("groove", 8), ("arp", 8), ("peak", 8), ("break", 4)])
    bars = sum(b for _, b in sections)
    total = int(bars * bar * SR)
    tail = int(2.5 * SR)
    dry = np.zeros((2, total + tail))
    wet = np.zeros((2, total + tail))
    root = style["root"]
    progression = style["chords"]

    bar_index = 0
    for name, count in sections:
        for b in range(count):
            start = bar_index * bar
            degree = progression[(bar_index // 2) % len(progression)]
            chord = chord_notes(root, degree)
            last = b == count - 1
            at = lambda s: int((start + s * step) * SR)

            drums = name != "break" or (last and style.get("fill", True))
            if drums:
                for s in hits(style["kick"]) if name != "break" else []:
                    place(dry, kit.kick, at(s), 1.0)
                snare_pattern = style["snare"] if not (last and name == "break") else "..x.x.x.xxxxxxxx"
                for s in hits(snare_pattern):
                    place(dry, kit.snare if style.get("snare_kind", "snare") == "snare" else kit.clap, at(s),
                          0.55 if name != "break" else 0.25 + 0.03 * s, 0.1)
                hat = style["hat"] if name != "peak" else style.get("hat_peak", style["hat"])
                for s in hits(hat):
                    place(dry, kit.open_hat if hat[s] == "o" else kit.hat, at(s), 0.22 + (0.08 if s % 4 == 2 else 0), -0.3)
                for s in hits(style.get("perc", "")):
                    place(dry, kit.clang, at(s), 0.22, 0.45)
                    place(wet, kit.clang, at(s), 0.15, 0.45)

            # bass on the chord's root, following its pattern (numbers = octave jumps)
            bass_pattern = style["bass"] if name != "break" else style.get("bass_break", "x.......x.......")
            for s in hits(bass_pattern):
                length = step * style.get("bass_len", 0.9)
                note = chord[0] - 12 + (12 if bass_pattern[s] == "o" else 0) + (7 if bass_pattern[s] == "f" else 0)
                place(dry, kit.bass(note, length), at(s), 0.55)

            # the pad holds the chord for the bar
            if b % 2 == 0 or name == "break":
                pad_notes = [n + 12 for n in chord]
                place(dry, kit.pad(pad_notes, bar * (1 if name == "break" else 2)), at(0), style.get("pad_gain", 0.16))
                place(wet, kit.pad(pad_notes, bar * (1 if name == "break" else 2)), at(0), style.get("pad_gain", 0.16) * 1.2)

            # the arpeggio climbs the chord
            if name in ("arp", "peak"):
                arp_notes = [n + 24 for n in chord] + [chord[0] + 36]
                for i, s in enumerate(hits(style["arp"])):
                    note = arp_notes[(i + bar_index) % len(arp_notes)]
                    sound = kit.arp(note, step * 0.9)
                    place(dry, sound, at(s), style.get("arp_gain", 0.13), 0.35 if i % 2 else -0.35)
                    place(wet, sound, at(s) + int(step * 3 * SR), style.get("arp_gain", 0.13) * 0.6, -0.35 if i % 2 else 0.35)

            # the lead plays the chord's notes as a slow line in the peak
            if name == "peak" and style.get("lead"):
                line = style["lead"]
                for i, (s, length, which) in enumerate(line):
                    note = chord[which % 3] + 24 + (12 if which >= 3 else 0)
                    sound = kit.lead(note, step * length)
                    place(dry, sound, at(s), style.get("lead_gain", 0.1))
                    place(wet, sound, at(s), style.get("lead_gain", 0.1) * 0.8)
            bar_index += 1

    # reverb on the wet send, then everything glued with a soft clip
    for ch in (0, 1):
        wet[ch] = pad_to(reverb(wet[ch], 2.4, 1.0, np.random.default_rng(seed + ch)), wet.shape[1])
    out = dry + wet * style.get("wet", 0.5)
    # the tail past the end wraps round to the start, so the loop doesn't jump
    if style.get("loop", True):
        out[:, :tail] += out[:, total:total + tail]
        out = out[:, :total]
    return master(out, style.get("level", 0.15))


STYLES = {
    # the menus: slow and dark, nothing to fight to yet
    "menu": dict(bpm=84, root=45, chords=[0, 5, 3, 6], kick="x.......x.......", snare="................",
                 hat="....x.......x...", bass="x...............", arp="x..x..x...x..x..", pad_gain=0.22,
                 sections=[("groove", 8), ("arp", 8), ("arp", 8)], wet=0.7, level=0.12, bass_drive=1.5, clang=300,
                 perc="..............x."),
    # the fallback for any arena without its own
    "fight": dict(bpm=136, root=40, chords=[0, 5, 2, 6], kick="x...x...x...x...", snare="....x.......x...",
                  hat="..x...x...x...x.", hat_peak="xxoxxxoxxxoxxxox", bass="x.xox.xox.xox.xo", arp="x.xxx.xxx.xxx.xx",
                  lead=[(0, 6, 0), (6, 2, 1), (8, 8, 2)]),
    "forge-floor": dict(bpm=138, root=40, chords=[0, 0, 5, 6], kick="x...x...x...x...", snare="....x.......x...",
                        hat="..x...x...x...x.", hat_peak="xxoxxxoxxxoxxxox", bass="xxoxxxoxxxoxxxox", arp="x.x.x.x.x.x.x.x.",
                        perc="......x.......x.", clang=420, bass_drive=3.5, lead=[(0, 4, 0), (4, 4, 2), (8, 8, 1)]),
    "old-foundry": dict(bpm=118, root=38, chords=[0, 3, 5, 4], kick="x.....x...x.....", snare="........x.......",
                        hat="x.x.x.x.x.x.x.x.", bass="x.....o...x...f.", arp="x...x...x...x...", perc="..x.......x..x..",
                        clang=260, kick_tune=0.85, bass_drive=3.0, pad_gain=0.2, lead=[(0, 8, 0), (8, 8, 4)]),
    "slag-pits": dict(bpm=146, root=41, chords=[0, 1, 0, 6], kick="x..x..x...x..x..", snare="....x.......x...",
                      hat="xxxxxxxxxxxxxxxx", hat_peak="xoxoxoxoxoxoxoxo", bass="xxxxxxxxxxxxxxxx", arp="xxxxxxxxxxxxxxxx",
                      bass_drive=4.5, bass_bright=1900, arp_cut=4200, perc="...x.......x....", clang=510,
                      lead=[(0, 3, 0), (3, 3, 1), (6, 2, 2), (8, 8, 4)]),
    "heart-chamber": dict(bpm=96, root=36, chords=[0, 5, 0, 4], kick="x..x............", snare="........x.......",
                          hat="....x.......x...", bass="x..x............", arp="x.....x.....x...", pad_gain=0.24,
                          pad_cut=900, kick_tune=0.8, wet=0.75, level=0.13, clang=210, perc="...........x....",
                          lead=[(0, 16, 0)]),
    "sub-level-nine": dict(bpm=128, root=45, chords=[0, 3, 4, 0], kick="x...x...x...x...", snare="....x.......x...",
                           snare_kind="clap", hat="..o...o...o...o.", hat_peak="xxoxxxoxxxoxxxox", bass="..x...x...x...x.",
                           arp="x.xx.xx.x.xx.xx.", arp_cut=5000, clang=640, perc=".x...........x..",
                           lead=[(0, 2, 0), (2, 2, 1), (4, 2, 2), (6, 2, 4), (8, 8, 2)]),
    "the-pit": dict(bpm=152, root=43, chords=[0, 6, 5, 6], kick="x.....x..x......", snare="....x..x....x...",
                    hat="x.xxx.xxx.xxx.xx", hat_peak="xoxxxoxxxoxxxoxx", bass="x.ox..x.ox..x.of", arp="x.x.xx.xx.x.xx.x",
                    bass_drive=4.0, perc="..x...x.......x.", clang=480, lead=[(0, 4, 0), (4, 4, 1), (8, 4, 2), (12, 4, 4)]),
    "cindrex-rooftop": dict(bpm=132, root=47, chords=[0, 5, 2, 6], kick="x...x...x...x...", snare="....x.......x...",
                            snare_kind="clap", hat="..x...x...x...x.", hat_peak="x.xxx.xxx.xxx.xx", bass="x.ox.xo.x.ox.xo.",
                            arp="x.x.x.x.x.x.x.x.", pad_gain=0.2, lead_gain=0.14, clang=700,
                            lead=[(0, 3, 0), (3, 3, 1), (6, 2, 2), (8, 6, 4), (14, 2, 2)]),
}


def victory(seed=99):
    rng = np.random.default_rng(seed)
    secs = 6.0
    t = t_of(secs)
    # a major chord rising out of the minor - the only bright thing in the game
    chord = np.zeros((2, len(t)))
    for i, note in enumerate((52, 56, 59, 64, 68)):
        f = midi(note)
        start = int(i * 0.08 * SR)
        tone = signal.sawtooth(2 * np.pi * f * t[: len(t) - start]) + signal.sawtooth(2 * np.pi * f * 1.005 * t[: len(t) - start])
        tone = filt(tone, "low", 2200) * env(len(t) - start, 0.05, 2.2)
        chord[i % 2, start:] += tone * 0.5
        chord[(i + 1) % 2, start:] += tone * 0.3
    for at in (0.0, 0.33, 0.66):
        k = hit_heavy(rng)
        s = int(at * SR)
        n = min(len(k), len(t) - s)
        chord[:, s:s + n] += k[:n] * 0.6
    for ch in (0, 1):
        chord[ch] = pad_to(reverb(chord[ch], 2.2, 0.35, np.random.default_rng(seed + ch)), len(t))
    chord[:, -int(0.8 * SR):] *= np.linspace(1, 0, int(0.8 * SR))
    return master(chord, 0.16)


def write_ogg(path, stereo):
    from scipy.io import wavfile
    data = (np.clip(stereo, -1, 1).T * 32767).astype(np.int16)
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tmp:
        wavfile.write(tmp.name, SR, data)
        name = tmp.name
    try:
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", name, "-c:a", "libvorbis", "-q:a", "4", path], check=True)
    finally:
        os.remove(name)


def make_music():
    os.makedirs(MUSIC, exist_ok=True)
    for seed, (name, style) in enumerate(STYLES.items()):
        write_ogg(os.path.join(MUSIC, f"{name}.ogg"), render_track(style, 500 + seed))
        print("music:", name)
    write_ogg(os.path.join(MUSIC, "victory.ogg"), victory())
    print("music: victory")


if __name__ == "__main__":
    what = sys.argv[1] if len(sys.argv) > 1 else "all"
    if what in ("all", "sounds"):
        make_sounds()
    if what in ("all", "music"):
        make_music()
