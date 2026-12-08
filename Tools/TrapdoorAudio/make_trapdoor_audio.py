#!/usr/bin/env python3
"""
Cuts the trapdoor's knocks and rattle from a real recording of knuckles on a door (numpy needed):

    python3 Tools/TrapdoorAudio/make_trapdoor_audio.py path/to/0015.wav

The source is BigSoundBank's "Door" #0015 (https://bigsoundbank.com/door-s0015.html, CC0), downloaded as WAV.
  sw_knock_1..3        the Echo knocking under the trapdoor: knock knock knock / knock-knock ... knock / four slow
                       (Assets/Monster/Skinwalker/Audio, played by SkinwalkerSounds.Bang)
  trapdoor_rattle      the lid jumping in its frame and bouncing to rest when the bolt lets go
                       (Assets/Game/Audio/Trapdoor, played by TrapdoorLock). Its landings follow
                       HingedOpenable.Jolt's bounce, so the sound and the lid move together.
"""
import os
import random
import sys
import wave

import numpy as np

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
# where each knock starts in the recording (s): five single knocks, then knock knock knock
ONSETS = [0.15, 0.89, 1.53, 2.18, 2.85, 3.38, 3.61, 3.85]
# HingedOpenable.Jolt defaults: first flight (s) and restitution
FLIGHT, BOUNCE = 0.16, 0.55


def load(path):
    w = wave.open(path)
    if w.getframerate() != SR or w.getnchannels() != 1:
        sys.exit("expected 44.1 kHz mono")
    return np.frombuffer(w.readframes(w.getnframes()), dtype="<i2").astype(float) / 32768


def hit(x, i, length=0.22):
    o = int((ONSETS[i] - 0.004) * SR)
    s = x[o:o + int(length * SR)].copy()
    s[:int(0.002 * SR)] *= np.linspace(0, 1, int(0.002 * SR))
    f = int(0.05 * SR)
    s[-f:] *= np.linspace(1, 0, f) ** 2
    return s / np.abs(s).max()


def pitch(s, p):
    return np.interp(np.arange(0, len(s) - 1, p), np.arange(len(s)), s)


def place(out, s, t, gain):
    o = int(t * SR)
    n = min(len(s), len(out) - o)
    out[o:o + n] += s[:n] * gain


def knocks(x, hits, gaps, seed):
    rng = random.Random(seed)
    out = np.zeros(int((sum(gaps) + 0.3) * SR))
    t = 0.0
    for k, h in enumerate(hits):
        place(out, hit(x, h), t, rng.uniform(0.85, 1.0) * (1.1 if k == len(hits) - 1 else 1.0))
        if k < len(gaps):
            t += gaps[k]
    return out / np.abs(out).max() * 0.95


def rattle(x):
    """The lid jumps as the bolt lets go, then lands and bounces: each flight and each landing smaller than the last."""
    rng = random.Random(9)
    out = np.zeros(int(0.8 * SR))
    place(out, pitch(hit(x, 1, 0.12), 1.25), 0.0, 0.35)          # the jolt that lifts it
    t, flight, gain = 0.0, FLIGHT, 1.0
    for k in range(6):
        t += flight
        place(out, pitch(hit(x, rng.choice([0, 2, 3, 4]), 0.15), rng.uniform(1.1, 1.3)), t, gain)
        flight *= BOUNCE
        gain *= 0.62
    return out / np.abs(out).max() * 0.9


def save(path, y):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((np.clip(y, -1, 1) * 32767).astype("<i2").tobytes())
    print("wrote", os.path.relpath(path), f"({len(y) / SR:.2f} s)")


def main():
    x = load(sys.argv[1])
    sw = os.path.join(ROOT, "Assets", "Monster", "Skinwalker", "Audio")
    save(os.path.join(sw, "sw_knock_1.wav"), knocks(x, [5, 6, 7], [0.23, 0.24], 1))
    save(os.path.join(sw, "sw_knock_2.wav"), knocks(x, [0, 2, 4], [0.22, 0.48], 2))
    save(os.path.join(sw, "sw_knock_3.wav"), knocks(x, [1, 3, 0, 2], [0.30, 0.30, 0.30], 3))
    save(os.path.join(ROOT, "Assets", "Game", "Audio", "Trapdoor", "trapdoor_rattle.wav"), rattle(x))


if __name__ == "__main__":
    main()
