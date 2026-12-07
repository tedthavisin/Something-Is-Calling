#!/usr/bin/env python3
"""
Turns a voice take into a cry heard from far off in the forest at night, for the Echo to lure the player outside.

    python3 Tools/MonsterAudio/make_distant_cry.py OUT_DIR

    python3 Tools/MonsterAudio/make_distant_cry.py OUT_DIR --input scream.wav [--distance 0.4] [--wrong 1.0]
        (any recording, e.g. one downloaded from Freesound: made a little wrong, and further away if --distance > 0)

First it's made a little wrong, at the source (the thing doing the calling isn't a man):
  - the pitch drifts and wavers, slow and uneven, a few percent either way
  - a buzz under the voice (ring modulation, mixed in faintly) and a little grit (saturation)
  - once or twice a phrase, a fragment catches and repeats, like a skipped record
What makes it sound far away, in order:
  - air and trees take the highs (low-pass) and a small voice loses its chest (high-pass): thin and dull at once
  - very little of it arrives straight: most is the forest's reverb, smeared and late
  - gusts of wind swell and drop it, so words come and go
  - quiet, with the night's wind over it in the "in the wind" mix
Needs numpy and scipy, and afconvert (macOS) or ffmpeg to decode the MP3 takes.
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile
import wave

import numpy as np
from scipy import signal

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
TAKES = os.path.join(ROOT, "Tools", "RadioPlaceholders", "takes")


def decode(path):
    with tempfile.TemporaryDirectory() as tmp:
        wav = os.path.join(tmp, "t.wav")
        if shutil.which("afconvert"):
            cmd = ["afconvert", "-f", "WAVE", "-d", f"LEI16@{SR}", "-c", "1", path, wav]
        else:
            cmd = ["ffmpeg", "-loglevel", "error", "-i", path, "-ac", "1", "-ar", str(SR), wav]
        subprocess.run(cmd, check=True)
        with wave.open(wav) as w:
            return np.frombuffer(w.readframes(w.getnframes()), "<i2") / 32768.0


def words(cid):
    with open(os.path.join(TAKES, "words", cid + ".json")) as f:
        return json.load(f)


def cut(x, start, end, pad=0.06):
    a, b = max(0, int((start - pad) * SR)), min(len(x), int((end + pad * 3) * SR))
    y = x[a:b].copy()
    f = int(0.015 * SR)
    y[:f] *= np.linspace(0, 1, f)
    y[-f * 3:] *= np.linspace(1, 0, f * 3)
    return y


def phrase(x, ws, first, last):
    """The take from word `first` to word `last` (as Scribe timed them; tags skipped)."""
    spoken = [w for w in ws if not w[0].startswith("[") and w[0] != "..." and not w[0].endswith("]")]
    return cut(x, spoken[first][1], spoken[last][2])


def uncanny(x, rng, amount=1.0):
    """A voice made a little wrong: wavering pitch, a faint buzz under it, some grit, and a catch or two where a
    fragment repeats. amount 0 = untouched, 1 = noticeable but still a person (on a second listen)."""
    if amount <= 0:
        return x
    n = len(x)
    t = np.arange(n) / SR
    # pitch: a slow uneven drift plus a faster tremble; read the take at a varying rate
    k = int(n / SR * 2) + 4
    drift = np.interp(np.linspace(0, k - 1, n), np.arange(k), rng.uniform(-1, 1, k))
    drift = signal.sosfiltfilt(signal.butter(1, 0.8, "lp", fs=SR, output="sos"), drift)
    drift /= max(1e-9, np.max(np.abs(drift)))
    cents = amount * (70 * drift + 18 * np.sin(2 * np.pi * 6.5 * t + rng.uniform(0, 6.3))) - 40 * amount
    rate = 2 ** (cents / 1200)
    pos = np.cumsum(rate)
    pos = pos[pos < n - 1]
    y = np.interp(pos, np.arange(n), x)
    # a catch: a short fragment repeats once or twice
    for _ in range(int(rng.integers(1, 3))):
        loud = np.flatnonzero(np.abs(y) > 0.3 * np.max(np.abs(y)))
        if len(loud) < SR // 5:
            break
        at = int(rng.choice(loud[: -SR // 10]))
        frag_len = int(rng.uniform(0.05, 0.09) * SR)
        frag = y[at: at + frag_len].copy()
        f = int(0.004 * SR)
        frag[:f] *= np.linspace(0, 1, f)
        frag[-f:] *= np.linspace(1, 0, f)
        reps = np.tile(frag, int(rng.integers(1, 3)))
        y = np.concatenate([y[: at + frag_len], reps, y[at + frag_len:]])
    # a buzz under the voice (ring modulation, faint) and a little grit
    t = np.arange(len(y)) / SR
    ring = y * np.sin(2 * np.pi * rng.uniform(38, 55) * t)
    y = y + ring * 0.35 * amount
    peak = max(1e-9, np.max(np.abs(y)))
    drive = 1 + 2.5 * amount
    return np.tanh(y / peak * drive) / np.tanh(drive) * peak


def forest_ir(rng, seconds=2.2, rt60=1.5):
    n = int(seconds * SR)
    t = np.arange(n) / SR
    tail = rng.standard_normal(n) * np.exp(-6.9 * t / rt60)
    tail = signal.sosfilt(signal.butter(2, 1800, "lp", fs=SR, output="sos"), tail)
    tail *= np.clip(t / 0.06, 0, 1)                        # the diffuse tail builds up, it doesn't start at once
    for _ in range(14):                                     # trunks and the slope: a scatter of early reflections
        d = rng.uniform(0.02, 0.25)
        tail[int(d * SR)] += rng.uniform(0.2, 0.6) * np.exp(-d * 4)
    return tail / np.sqrt(np.sum(tail ** 2))


def gusts(rng, n, depth_db=9.0, rate=0.6):
    """Slow, uneven swells and drops (wind carrying the sound, then taking it)."""
    k = int(n / SR * rate * 4) + 4
    pts = rng.uniform(-1, 1, k)
    curve = np.interp(np.linspace(0, k - 1, n), np.arange(k), pts)
    curve = signal.sosfiltfilt(signal.butter(1, rate, "lp", fs=SR, output="sos"), curve)
    curve /= max(1e-9, np.max(np.abs(curve)))
    return 10 ** (curve * depth_db / 20)


def wind_bed(rng, n):
    w = np.cumsum(rng.standard_normal(n))
    w = signal.sosfilt(signal.butter(2, [60, 700], "bp", fs=SR, output="sos"), w)
    w /= np.max(np.abs(w))
    return w * gusts(rng, n, 7.0, 0.3)


def distant(x, rng, distance=1.0, wet=0.8):
    """distance 0..1: how far (0 = across a clearing, 1 = deep in the trees)."""
    lp = 3200 - 1700 * distance
    y = signal.sosfilt(signal.butter(2, [260 + 120 * distance, lp], "bp", fs=SR, output="sos"), x)
    y = np.concatenate([y, np.zeros(int(2.4 * SR))])
    rev = signal.fftconvolve(y, forest_ir(rng))[: len(y)]
    rev = signal.sosfilt(signal.butter(1, lp * 0.7, "lp", fs=SR, output="sos"), rev)
    pre = int(rng.uniform(0.02, 0.04) * SR)                 # the sound arrives a touch before its echo
    rev = np.concatenate([np.zeros(pre), rev])[: len(y)]
    direct_gain = (1 - wet) * (1 - 0.5 * distance)
    out = y * direct_gain / max(1e-9, np.max(np.abs(y))) + rev * wet / max(1e-9, np.max(np.abs(rev)))
    return out * gusts(rng, len(out), 6 + 5 * distance)


def sequence(parts, gaps):
    out = [np.zeros(int(0.4 * SR))]
    for p, g in zip(parts, gaps):
        out += [p, np.zeros(int(g * SR))]
    return np.concatenate(out)


def write(path, x, peak):
    x = x / max(1e-9, np.max(np.abs(x))) * peak
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print(f"wrote {path} ({len(x) / SR:.1f} s)")


def from_file(path, out_dir, distance, wrong, start=0.0, end=0.0, name=None, wind=False):
    """A recording (any MP3 or WAV; stereo is mixed down) made a little wrong, and further off if distance > 0.
    start/end (seconds) cut out the part to use."""
    rng = np.random.default_rng(666)
    x = decode(path)
    if end > start:
        x = cut(x, start, end, pad=0.0)
    y = uncanny(x / max(1e-9, np.max(np.abs(x))), rng, wrong)
    if distance > 0:
        y = distant(y, rng, distance, wet=0.5 + 0.3 * distance)
    name = name or os.path.splitext(os.path.basename(path))[0][:40] + "_wrong"
    write(os.path.join(out_dir, name + ".wav"), y, 0.7)
    if wind:
        mix = y / np.max(np.abs(y)) * 0.32 + wind_bed(rng, len(y)) * 0.22
        write(os.path.join(out_dir, name + "_in_wind.wav"), mix, 0.7)


def main(out_dir, wrong=1.8):
    os.makedirs(out_dir, exist_ok=True)
    rng = np.random.default_rng(1987)
    x, ws = decode(os.path.join(TAKES, "H01.mp3")), words("H01")
    # spoken words of H01: 0 Hello? 1 Anybody 2 out 3 there? 4 It's 5 Dale! 6 Dale 7 Pruitt! 8 I'm 9 hurt! 10 I'm
    # 11 over 12 here! 13 Walt? ... (never the names: the player shouldn't hear who it is)
    hello, anybody, hurt, over_here, here = (phrase(x, ws, 0, 0), phrase(x, ws, 1, 3), phrase(x, ws, 8, 9),
                                             phrase(x, ws, 10, 12), phrase(x, ws, 12, 12))
    takes = {
        # A: a lost man calling from the trees, a long way off
        "cry_A_far": (sequence([hello, anybody, hurt, over_here], [2.2, 3.0, 1.4, 2.0]), 0.85),
        # B: further still, only scraps reach the tower, and they repeat a little too exactly
        "cry_B_very_far": (sequence([hello, here, hello, here], [3.5, 4.0, 3.5, 2.0]), 1.0),
        # C: A's words, nearer the tower (the edge of the clearing): the distortion is easier to hear
        "cry_C_closer": (sequence([hello, anybody, hurt, over_here], [2.2, 3.0, 1.4, 2.0]), 0.2),
    }
    for name, (seq, dist) in takes.items():
        dry = distant(uncanny(seq, rng, wrong), rng, dist)   # strong enough to survive the distance
        write(os.path.join(out_dir, name + ".wav"), dry, 0.5)
        n = len(dry)
        mix = dry / np.max(np.abs(dry)) * 0.32 + wind_bed(rng, n) * 0.22
        write(os.path.join(out_dir, name + "_in_wind.wav"), mix, 0.7)


if __name__ == "__main__":
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("out_dir", nargs="?", default=os.path.join(ROOT, "Tools", "MonsterAudio", "out"))
    ap.add_argument("--input", help="process this recording instead of building the Dale cries")
    ap.add_argument("--start", type=float, default=0.0, help="use the recording from here (seconds)")
    ap.add_argument("--end", type=float, default=0.0, help="... to here (0 = to the end)")
    ap.add_argument("--name", help="output file name (no extension)")
    ap.add_argument("--wind", action="store_true", help="also write a version with night wind over it")
    ap.add_argument("--distance", type=float, default=0.0, help="0 = leave as recorded, 1 = deep in the trees")
    ap.add_argument("--wrong", type=float, default=None,
                    help="how distorted: 0 = not at all, 1 = a little (default 1 for --input, 1.8 for the cries)")
    a = ap.parse_args()
    os.makedirs(a.out_dir, exist_ok=True)
    if a.input:
        from_file(a.input, a.out_dir, a.distance, 1.0 if a.wrong is None else a.wrong, a.start, a.end, a.name, a.wind)
    else:
        main(a.out_dir, 1.8 if a.wrong is None else a.wrong)
