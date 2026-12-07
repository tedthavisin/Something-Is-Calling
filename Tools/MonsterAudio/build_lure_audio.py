#!/usr/bin/env python3
"""
Builds the Echo's lure cries (a lost man and a lost girl calling for help from far off in the trees, a little wrong)
into Assets/Monster/Skinwalker/Audio/Lure, from the takes in lure_takes/ (sources in lure_takes/sources.json).

    python3 Tools/MonsterAudio/build_lure_audio.py [--check DIR]

Each clip is made a little wrong and pushed far off by make_distant_cry.py (wavering pitch, a buzz, a catch; forest
reverb, air loss, gusts). Seeded, so a rebuild gives the same files. Written dry (no wind: the game has its own),
mono, at 22.05 kHz (everything above ~3 kHz is gone at this distance anyway).

  lure_man_far_1        "Hello? ... Anybody out there? ... I'm hurt! ... I'm over here!"
  lure_man_very_far_1   scraps: "Hello?" ... "here!" ... "Hello?" ... "here!" (the same take each time)
  lure_man_far_2        "Hello?! Can anybody hear me?!" ... "Help!" ... "Somebody help me!" ... "I can't move my leg!"
  lure_man_far_3        "Hey! ... Hey! Up there!" ... "Please!" ... "Over here! Over here!" ... "Please... I'm hurt..."
  lure_man_very_far_2   scraps: "Help!" ... "Hey!" ... "Help!" ... "Over here!" ... "Help!"
  lure_girl_far_1/2     "Hello?! Is anybody out there?!" ... "Help!" ... "Help me, please!" ... "I'm lost... I can't
                        find the trail..." ... "I'm over here!" ... "Please... don't leave me..." (1 Lyra, 2 Emma)
  lure_girl_very_far_1/2  scraps: "Help!" ... "I'm over here!" ... "Help!" ... "Please... don't leave me..."
  lure_girl_scream_1..5 a girl screaming, no words, far off
No names are ever heard: the player shouldn't know who it's meant to be.
With --check DIR, also compares each clip with the matching render in DIR (the samples the user picked from).
"""
import argparse
import os
import sys
import tempfile
import wave

import numpy as np
from scipy import signal

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import make_distant_cry as m  # noqa: E402

TAKES = os.path.join(HERE, "lure_takes")
OUT = os.path.join(HERE, "..", "..", "Assets", "Monster", "Skinwalker", "Audio", "Lure")
GAME_SR = 22050


def take(name):
    return m.decode(os.path.join(TAKES, name))


def c(x, a, b):
    return m.cut(x, a, b, pad=0.05)


def with_wind(rng, y):
    """The sample renders also drew a wind bed after each clip; drawing it here keeps the seeded random numbers in
    step, so the clips come out exactly as they were picked."""
    m.wind_bed(rng, len(y))


def man_and_girl_screams():
    rng = np.random.default_rng(2026)
    t1, t2 = take("man_take1.mp3"), take("man_take2.mp3")
    # word timings as ElevenLabs returned them for these takes
    hello_hear, help_, somebody, leg = c(t1, 0.55, 2.96), c(t1, 3.65, 3.84), c(t1, 4.45, 5.44), c(t1, 5.9, 7.2)
    hey1, over1 = c(t1, 7.9, 8.16), c(t1, 11.0, 11.84)
    hey_up, please, over_over, hurt = c(t2, 7.55, 9.72), c(t2, 9.95, 10.84), c(t2, 11.1, 13.2), c(t2, 13.55, 15.52)
    out = {}
    for name, parts, gaps, dist in (
            ("lure_man_far_2", [hello_hear, help_, somebody, leg], [2.5, 1.2, 2.8, 2.0], 0.85),
            ("lure_man_far_3", [hey_up, please, over_over, hurt], [2.6, 3.0, 2.4, 2.0], 0.85),
            ("lure_man_very_far_2", [help_, hey1, help_, over1, help_], [3.6, 3.8, 3.4, 4.0, 2.0], 1.0)):
        y = m.distant(m.uncanny(m.sequence(parts, gaps), rng, 1.8), rng, dist)
        with_wind(rng, y)
        out[name] = y
    for i in range(1, 5):
        x = take(f"girl_scream_sfx_{i}.mp3")
        y = m.distant(m.uncanny(x / np.max(np.abs(x)), rng, 1.2), rng, 0.8, wet=0.5 + 0.3 * 0.8)
        with_wind(rng, y)
        out[f"lure_girl_scream_{i + 1}"] = y
    return out


def girl_cries():
    rng = np.random.default_rng(31)
    timings = {
        1: ("girl_lyra.mp3", dict(hello=(0.08, 2.8), help1=(3.75, 4.08), helpme=(4.75, 5.92), lost=(6.45, 9.52),
                                  over=(10.48, 11.84), leave=(12.38, 14.16))),
        2: ("girl_emma.mp3", dict(hello=(0.08, 2.88), help1=(3.42, 4.08), helpme=(4.78, 5.84), lost=(6.38, 9.44),
                                  over=(10.36, 11.28), leave=(12.33, 14.16))),
    }
    out = {}
    for n, (f, t) in timings.items():
        x = take(f)
        p = {k: c(x, *v) for k, v in t.items()}
        for name, parts, gaps, dist in (
                (f"lure_girl_far_{n}", [p["hello"], p["help1"], p["helpme"], p["lost"], p["over"], p["leave"]],
                 [2.4, 1.2, 2.6, 2.6, 2.2, 2.0], 0.85),
                (f"lure_girl_very_far_{n}", [p["help1"], p["over"], p["help1"], p["leave"]], [3.6, 3.8, 3.4, 2.0], 1.0)):
            y = m.distant(m.uncanny(m.sequence(parts, gaps), rng, 1.8), rng, dist)
            with_wind(rng, y)
            out[name] = y
    return out


def from_render(path):
    with wave.open(path) as w:
        return np.frombuffer(w.readframes(w.getnframes()), "<i2") / 32768.0


def first_cries():
    """A and B, cut from the first script's H01 take by make_distant_cry's own run, and the Freesound girl scream."""
    out = {}
    with tempfile.TemporaryDirectory() as tmp:
        m.main(tmp, 1.8)
        out["lure_man_far_1"] = from_render(os.path.join(tmp, "cry_A_far.wav"))
        out["lure_man_very_far_1"] = from_render(os.path.join(tmp, "cry_B_very_far.wav"))
        m.from_file(os.path.join(TAKES, "freesound_671198_girl_scream.mp3"), tmp, 0.8, 1.2, 0.9, 7.5, "scream", True)
        out["lure_girl_scream_1"] = from_render(os.path.join(tmp, "scream.wav"))
    return out


def write_game(path, y):
    y = signal.resample_poly(y, 1, 2)
    y = y / max(1e-9, np.max(np.abs(y))) * 0.7
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(GAME_SR)
        w.writeframes((np.clip(y, -1, 1) * 32767).astype("<i2").tobytes())


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", help="folder of the sample renders, to confirm the clips match them")
    a = ap.parse_args()
    clips = {**first_cries(), **man_and_girl_screams(), **girl_cries()}
    os.makedirs(OUT, exist_ok=True)
    for name, y in sorted(clips.items()):
        write_game(os.path.join(OUT, name + ".wav"), y)
        print(f"wrote {name}.wav ({len(y) / m.SR:.1f} s)")
    if a.check:
        rendered = {"lure_man_far_1": "cry_v3/cry_A_far", "lure_man_very_far_1": "cry_v3/cry_B_very_far",
                    "lure_man_far_2": "new_cries/cry_D_far", "lure_man_far_3": "new_cries/cry_E_far",
                    "lure_man_very_far_2": "new_cries/cry_F_very_far", "lure_girl_scream_1": "girl/girl_scream_far",
                    **{f"lure_girl_scream_{i + 1}": f"new_cries/girl_scream_{i}" for i in range(1, 5)},
                    "lure_girl_far_1": "new_cries/girl_cry_far_lyra", "lure_girl_very_far_1": "new_cries/girl_cry_very_far_lyra",
                    "lure_girl_far_2": "new_cries/girl_cry_far_emma", "lure_girl_very_far_2": "new_cries/girl_cry_very_far_emma"}
        for name, rel in sorted(rendered.items()):
            ref = from_render(os.path.join(a.check, rel + ".wav"))
            y = clips[name]
            y = y / np.max(np.abs(y)) * np.max(np.abs(ref))
            same = len(ref) == len(y) and np.max(np.abs(ref - y)) < 2e-4
            print(f"{'same' if same else 'DIFFERENT'}  {name}  vs {rel}")


if __name__ == "__main__":
    main()
