# The soundtrack: dark industrial tracks for the menus and every arena, made from scratch (numpy + scipy,
# ffmpeg to write the .ogg files). Pounding kicks, distorted bass that ducks under them, clanging metal
# percussion, cold pads and the odd siren stab - built bar by bar from each track's tempo, key and recipe.
#
#   python tools/make_music.py [track ...]
#
# Writes content/music/<track>.ogg. Any track can be swapped for a real recording: drop an .ogg of the same
# name in content/music (see "Sound and music" in instructions.md).

import os
import subprocess
import sys
import tempfile
import wave

import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt

RATE = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.environ.get("MUSIC_OUT", os.path.join(ROOT, "content", "music"))

PHRYGIAN = [0, 1, 3, 5, 7, 8, 10]
MINOR = [0, 2, 3, 5, 7, 8, 10]

# tempo, root note (MIDI), scale, bars, and how hard each part goes (0-1)
TRACKS = {
    "menu":            dict(bpm=100, root=38, scale=MINOR, bars=48, seed=1, kick=0.6, bass=0.6, metal=0.4, pad=1.0, lead=0.3, hats=0.5, grit=0.5),
    "fight":           dict(bpm=138, root=40, scale=MINOR, bars=64, seed=2, kick=1.0, bass=1.0, metal=0.7, pad=0.6, lead=0.6, hats=1.0, grit=0.8),
    "forge-floor":     dict(bpm=136, root=38, scale=PHRYGIAN, bars=64, seed=3, kick=1.0, bass=1.0, metal=1.0, pad=0.5, lead=0.5, hats=0.9, grit=0.9),
    "cindrex-rooftop": dict(bpm=140, root=41, scale=MINOR, bars=64, seed=4, kick=1.0, bass=0.9, metal=0.5, pad=0.7, lead=0.9, hats=1.0, grit=0.6),
    "slag-pits":       dict(bpm=128, root=36, scale=PHRYGIAN, bars=56, seed=5, kick=1.0, bass=1.0, metal=0.8, pad=0.5, lead=0.3, hats=0.7, grit=1.0),
    "sub-level-nine":  dict(bpm=124, root=45, scale=MINOR, bars=56, seed=6, kick=0.8, bass=0.8, metal=0.6, pad=1.0, lead=0.5, hats=0.8, grit=0.5),
    "the-pit":         dict(bpm=145, root=40, scale=PHRYGIAN, bars=64, seed=7, kick=1.0, bass=1.0, metal=0.9, pad=0.4, lead=0.6, hats=1.0, grit=1.0),
    "old-foundry":     dict(bpm=132, root=43, scale=MINOR, bars=64, seed=8, kick=1.0, bass=0.9, metal=1.0, pad=0.6, lead=0.4, hats=0.8, grit=0.8),
    "heart-chamber":   dict(bpm=120, root=35, scale=PHRYGIAN, bars=56, seed=9, kick=1.0, bass=1.0, metal=0.7, pad=1.0, lead=0.7, hats=0.7, grit=0.9),
}


def hz(note):
    return 440.0 * 2 ** ((note - 69) / 12)


def lowpass(x, cutoff, order=2):
    cutoff = min(max(cutoff, 20), RATE / 2 - 100)
    return sosfilt(butter(order, cutoff, "low", fs=RATE, output="sos"), x)


def highpass(x, cutoff, order=2):
    return sosfilt(butter(order, cutoff, "high", fs=RATE, output="sos"), x)


def bandpass(x, low, high, order=2):
    return sosfilt(butter(order, [low, high], "band", fs=RATE, output="sos"), x)


def saw(freq, n, phase=0.0):
    t = np.arange(n) / RATE
    return 2 * ((t * freq + phase) % 1.0) - 1


# ---- drums -------------------------------------------------------------------------------------------

def kick(grit):
    n = int(0.45 * RATE)
    t = np.arange(n) / RATE
    freq = 42 + 120 * np.exp(-t * 32)
    body = np.sin(2 * np.pi * np.cumsum(freq) / RATE) * np.exp(-t * 7)
    click = np.random.default_rng(0).normal(0, 1, n) * np.exp(-t * 400) * 0.4
    return np.tanh((body + click) * (1.5 + 2.5 * grit)) * 0.9


def snare(rng):
    n = int(0.3 * RATE)
    t = np.arange(n) / RATE
    noise = bandpass(rng.normal(0, 1, n), 900, 7000) * np.exp(-t * 16)
    tone = np.sin(2 * np.pi * 190 * t) * np.exp(-t * 30)
    # a clap: the noise struck three times in quick succession
    clap = np.zeros(n)
    for k, at in enumerate((0, 0.011, 0.023)):
        i = int(at * RATE)
        burst = bandpass(rng.normal(0, 1, n - i), 1100, 3500) * np.exp(-np.arange(n - i) / RATE * (60 if k < 2 else 14))
        clap[i:] += burst
    return np.tanh((noise * 0.8 + tone * 0.7 + clap * 0.5) * 1.6) * 0.7


def hat(rng, open_=False):
    n = int((0.25 if open_ else 0.06) * RATE)
    t = np.arange(n) / RATE
    return highpass(rng.normal(0, 1, n), 7000) * np.exp(-t * (14 if open_ else 70)) * 0.35


def clang(rng, base):
    """Struck metal: a cluster of inharmonic partials, ringing out, with a scrape of noise."""
    n = int(0.9 * RATE)
    t = np.arange(n) / RATE
    out = np.zeros(n)
    for ratio, decay, amp in ((1.0, 4, 1.0), (1.47, 6, 0.7), (2.09, 8, 0.6), (2.76, 11, 0.45), (3.41, 15, 0.35), (5.2, 22, 0.25)):
        out += amp * np.sin(2 * np.pi * base * ratio * t + rng.random() * 6.28) * np.exp(-t * decay)
    out += highpass(rng.normal(0, 1, n), 3000) * np.exp(-t * 40) * 0.5
    return np.tanh(out * 0.9) * 0.5


# ---- melody parts ----------------------------------------------------------------------------------------

def bass_note(freq, n, grit, cutoff):
    t = np.arange(n) / RATE
    tone = saw(freq, n) * 0.6 + saw(freq * 1.005, n, 0.3) * 0.4 + np.sin(2 * np.pi * freq * t) * 0.3
    env = np.minimum(1, t * 400) * np.exp(-t * 14)
    tone = lowpass(tone * env, cutoff, 2)
    return np.tanh(tone * (1.5 + 2 * grit)) * 0.35


def pad_chord(freqs, n, rng):
    t = np.arange(n) / RATE
    left, right = np.zeros(n), np.zeros(n)
    for f in freqs:
        for detune, pan in ((0.996, 0.8), (1.0, 0.5), (1.004, 0.2)):
            s = saw(f * detune, n, rng.random())
            left += s * pan
            right += s * (1 - pan)
    attack = min(1.0, n / RATE * 0.4)
    env = np.minimum(1, t / attack) * np.minimum(1, (t[-1] - t) / attack + 0.05)
    left = lowpass(left * env, 900, 2) * 0.12
    right = lowpass(right * env, 900, 2) * 0.12
    return left, right


def stab(freq, n, rng):
    """A siren-ish lead stab: a detuned square, filtered down."""
    t = np.arange(n) / RATE
    sq = np.sign(np.sin(2 * np.pi * freq * t)) * 0.5 + np.sign(np.sin(2 * np.pi * freq * 1.01 * t + 1)) * 0.5
    env = np.minimum(1, t * 200) * np.exp(-t * 5)
    return lowpass(sq * env, 2400, 2) * 0.22


# ---- putting a track together ---------------------------------------------------------------------------

def place(track, sound, at, gain=1.0, pan=0.5):
    i = int(at * RATE)
    if i >= track.shape[1]:
        return
    end = min(track.shape[1], i + len(sound))
    track[0, i:end] += sound[:end - i] * gain * (1 - pan) * 2
    track[1, i:end] += sound[:end - i] * gain * pan * 2


def compose(name, bpm, root, scale, bars, seed, kick=1.0, bass=1.0, metal=1.0, pad=1.0, lead=0.5, hats=1.0, grit=0.8):
    rng = np.random.default_rng(seed)
    beat = 60.0 / bpm
    sixteenth = beat / 4
    bar = beat * 4
    length = bars * bar
    n = int(length * RATE) + RATE
    drums = np.zeros((2, n))
    music = np.zeros((2, n))
    send = np.zeros((2, n))
    duck = np.ones(n)

    k = kick and globals()["kick"](grit)
    sn = snare(rng)
    hats_c = [hat(rng) for _ in range(4)]
    hat_o = hat(rng, True)
    clangs = [clang(rng, hz(root + 24 + d)) for d in (0, 5, 7, 10)]

    def note(degree, octave=0):
        return root + scale[degree % len(scale)] + 12 * (degree // len(scale) + octave)

    # a riff and a chord run for the track: minor and grim
    riff = [rng.choice([0, 0, 0, 1, 2, 4, 6, -1]) for _ in range(16)]
    hits = [rng.random() < 0.55 or i % 4 == 0 for i in range(16)]
    chords = [[0, 2, 4], [5, 7, 9], [3, 5, 7], [6, 8, 10]] if rng.random() < 0.5 else [[0, 2, 4], [6, 8, 10], [5, 7, 9], [4, 6, 8]]
    metal_steps = [i for i in range(16) if rng.random() < 0.18 and i % 4 != 0] or [6, 14]

    sections = []
    # intro (8), build (8), drive (16), break (8), drive with stabs (16), out (rest)
    plan = [("intro", 8), ("build", 8), ("drive", 16), ("break", 8), ("peak", 16)]
    used = sum(b for _, b in plan)
    if bars > used:
        plan.append(("drive", bars - used))
    for part, count in plan:
        sections += [part] * count
    sections = sections[:bars]

    for b, part in enumerate(sections):
        start = b * bar
        full = part in ("drive", "peak")
        # kick: four on the floor once things get going, half-time in the build
        if kick and part != "intro" and part != "break":
            for q in range(4):
                if part == "build" and q % 2:
                    continue
                at = start + q * beat
                place(drums, k, at, 0.9 * kick)
                i = int(at * RATE)
                m = min(n - i, int(beat * RATE))
                duck[i:i + m] = np.minimum(duck[i:i + m], 1 - 0.85 * np.exp(-np.arange(m) / RATE * 7))
        if full:
            for q in (1, 3):
                place(drums, sn, start + q * beat, 0.8, 0.5)
                place(send, sn, start + q * beat, 0.25)
        if hats and part != "intro":
            for s in range(16):
                if s % 2 == 1 or (full and rng.random() < 0.35):
                    place(drums, hats_c[s % 4], start + s * sixteenth, 0.5 * hats * (1.0 if s % 4 == 2 else 0.7), 0.35 + 0.3 * rng.random())
            if full:
                place(drums, hat_o, start + 3.5 * beat, 0.4 * hats, 0.6)
        if metal:
            for s in metal_steps:
                if part != "intro" or b % 2 == 1:
                    c = clangs[(s + b) % len(clangs)]
                    place(drums, c, start + s * sixteenth, 0.55 * metal, 0.25 if s % 2 else 0.75)
                    place(send, c, start + s * sixteenth, 0.35 * metal)
        # bass: the riff in sixteenths, ducking under the kick
        if bass and part in ("build", "drive", "peak"):
            for s in range(16):
                if not hits[s] or (part == "build" and s % 2):
                    continue
                freq = hz(note(riff[s], -2))
                tone = bass_note(freq, int(sixteenth * RATE * 0.7), grit, 500 + 700 * bass * (1.3 if part == "peak" else 1.0))
                place(music, tone, start + s * sixteenth, 0.6 * bass)
        # pads: a chord a bar, through everything but held over in the intro and break
        if pad:
            chord = chords[(b // 2) % len(chords)]
            left, right = pad_chord([hz(note(d, 0)) for d in chord], int(bar * RATE), rng)
            gain = pad * (1.3 if part in ("intro", "break") else 0.55)
            i = int(start * RATE)
            end = min(n, i + len(left))
            music[0, i:end] += left[:end - i] * gain
            music[1, i:end] += right[:end - i] * gain
            send[0, i:end] += left[:end - i] * gain * 0.6
            send[1, i:end] += right[:end - i] * gain * 0.6
        # stabs: a high call every other bar at the peak
        if lead and part == "peak" and b % 2 == 0:
            for s in (0, 3, 6, 10):
                st = stab(hz(note(riff[s] + 7, 1)), int(sixteenth * 2.5 * RATE), rng)
                place(music, st, start + s * sixteenth, lead, 0.3 + 0.4 * rng.random())
                place(send, st, start + s * sixteenth, lead * 0.7)
        # a rising sweep into each change of section
        if b + 1 < len(sections) and sections[b + 1] != part:
            m = int(bar * RATE)
            t = np.arange(m) / RATE
            sweep = highpass(rng.normal(0, 1, m), 400) * (t / t[-1]) ** 2 * 0.25
            place(send, sweep, start, 0.7)
            place(music, sweep, start, 0.4)

    music *= duck[None, :]
    # the room: a long dark tail on everything sent to it
    ir_n = int(1.6 * RATE)
    t = np.arange(ir_n) / RATE
    ir = np.random.default_rng(seed + 100).normal(0, 1, (2, ir_n)) * np.exp(-t * 3.2)[None, :]
    ir[:, 0] = 0
    room = np.stack([lowpass(fftconvolve(send[c], ir[c])[:n], 5000) for c in range(2)]) * 0.06
    mixdown = drums + music + room
    mixdown = np.stack([highpass(mixdown[c], 30) for c in range(2)])
    # glue: gentle saturation, then up to a safe level
    mixdown = np.tanh(mixdown * 0.8) / np.tanh(0.8)
    mixdown = mixdown[:, :int(length * RATE)]
    mixdown /= max(np.abs(mixdown).max(), 1e-6) / 0.89
    return mixdown


def victory():
    """The end of a fight: one big chord struck over a boom, ringing out."""
    rng = np.random.default_rng(99)
    n = int(9 * RATE)
    track = np.zeros((2, n))
    k = kick(1.0)
    for at in (0.0, 0.42, 0.84):
        place(track, k, at, 1.0)
    for d, at in ((0, 0.0), (5, 0.42), (7, 0.84)):
        place(track, clang(rng, hz(38 + 24 + d)), at, 0.8, 0.5)
    left, right = pad_chord([hz(n_) for n_ in (50, 53, 57, 62)], int(8 * RATE), rng)
    track[0, int(0.84 * RATE):int(0.84 * RATE) + len(left)] += left[:n - int(0.84 * RATE)] * 2
    track[1, int(0.84 * RATE):int(0.84 * RATE) + len(right)] += right[:n - int(0.84 * RATE)] * 2
    ir_n = int(2.5 * RATE)
    t = np.arange(ir_n) / RATE
    ir = rng.normal(0, 1, (2, ir_n)) * np.exp(-t * 2)[None, :]
    track += np.stack([fftconvolve(track[c], ir[c])[:n] for c in range(2)]) * 0.04
    fade = np.ones(n)
    fade[-int(2.5 * RATE):] = np.linspace(1, 0, int(2.5 * RATE))
    track = np.tanh(track * 1.1) * fade
    return track / max(np.abs(track).max(), 1e-6) * 0.89


def save(name, track):
    os.makedirs(OUT, exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        raw = os.path.join(tmp, name + ".wav")
        with wave.open(raw, "wb") as w:
            w.setnchannels(2)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes((np.clip(track.T, -1, 1) * 32767).astype(np.int16).tobytes())
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", raw, "-c:a", "libvorbis", "-q:a", "5",
                        os.path.join(OUT, name + ".ogg")], check=True)
    print("wrote", name)


if __name__ == "__main__":
    wanted = sys.argv[1:] or list(TRACKS) + ["victory"]
    for name in wanted:
        save(name, victory() if name == "victory" else compose(name, **TRACKS[name]))
