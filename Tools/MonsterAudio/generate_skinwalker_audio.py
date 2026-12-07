#!/usr/bin/env python3
"""
Synthesises the skinwalker's sounds into Assets/Monster/Skinwalker/Audio (standard library only, no numpy).

    python3 Tools/MonsterAudio/generate_skinwalker_audio.py

Every sound is generated from noise and oscillators with a fixed seed, so re-running it gives the same files.
  sw_step_1..4     heavy, four-limbed footfalls on the wooden stairs
  sw_claw_1..3     claws clicking and catching on wood and metal
  sw_breath_loop   ragged, wet panting with a growl under it and a thin whine on the in-breaths (loops)
  sw_shriek        the hiss and sinking growl it makes when a flashlight catches it
  sw_bang_1..2     a fist slamming the underside of the trapdoor, with the lid rattling in its frame
  sw_scratch       long claw drags on the underside of the trapdoor
  sw_bite          the jaws snapping shut
"""
import math
import os
import random
import struct
import wave

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Monster", "Skinwalker", "Audio")


# ----------------------------------------------------------------------------------------------------------- helpers
def zeros(seconds):
    return [0.0] * int(seconds * SR)


def noise(n, rng):
    return [rng.uniform(-1.0, 1.0) for _ in range(n)]


def biquad(x, kind, fc, q):
    """RBJ cookbook biquad: kind is 'lp', 'hp' or 'bp' (constant 0 dB peak)."""
    w0 = 2.0 * math.pi * fc / SR
    cw, sw = math.cos(w0), math.sin(w0)
    alpha = sw / (2.0 * q)
    if kind == "lp":
        b0, b1, b2 = (1 - cw) / 2, 1 - cw, (1 - cw) / 2
    elif kind == "hp":
        b0, b1, b2 = (1 + cw) / 2, -(1 + cw), (1 + cw) / 2
    else:
        b0, b1, b2 = alpha, 0.0, -alpha
    a0, a1, a2 = 1 + alpha, -2 * cw, 1 - alpha
    b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0
    y = [0.0] * len(x)
    x1 = x2 = y1 = y2 = 0.0
    for i, v in enumerate(x):
        o = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, v, y1, o
        y[i] = o
    return y


def mix_into(dst, src, at=0, gain=1.0):
    start = int(at * SR) if isinstance(at, float) else at
    for i, v in enumerate(src):
        j = start + i
        if 0 <= j < len(dst):
            dst[j] += v * gain


def decay(n, tau, attack=0.002):
    a = max(1, int(attack * SR))
    return [(i / a if i < a else 1.0) * math.exp(-i / (tau * SR)) for i in range(n)]


def mul(x, env):
    return [a * b for a, b in zip(x, env)]


def sweep_sine(n, f_start, f_end, curve=3.0, phase=0.0):
    out, ph = [0.0] * n, phase
    for i in range(n):
        f = f_end + (f_start - f_end) * math.exp(-curve * i / n)
        ph += 2 * math.pi * f / SR
        out[i] = math.sin(ph)
    return out


def soft_clip(x, drive=1.0):
    return [math.tanh(v * drive) for v in x]


def normalise(x, peak=0.9):
    m = max(1e-9, max(abs(v) for v in x))
    return [v * peak / m for v in x]


def fade_ends(x, fade_in=0.002, fade_out=0.02):
    n = len(x)
    fi, fo = max(1, int(fade_in * SR)), max(1, int(fade_out * SR))
    for i in range(min(fi, n)):
        x[i] *= i / fi
    for i in range(min(fo, n)):
        x[n - 1 - i] *= i / fo
    return x


def write(name, x):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, v)) * 32767)) for v in x))
    print(f"wrote {os.path.relpath(path)} ({len(x) / SR:.2f} s)")


# ------------------------------------------------------------------------------------------------------------ sounds
def step(seed):
    """A heavy hand or foot landing on a wooden stair tread: a low thud, the knock of the plank, a short rattle."""
    rng = random.Random(seed)
    n = int(0.5 * SR)
    out = [0.0] * n
    body = sweep_sine(n, rng.uniform(85, 110), rng.uniform(45, 58), curve=6.0)
    mix_into(out, mul(body, decay(n, rng.uniform(0.06, 0.09))), 0, 1.0)
    knock = noise(n, rng)
    knock = [a + b for a, b in zip(biquad(knock, "bp", rng.uniform(300, 420), 3.5),
                                   biquad(knock, "bp", rng.uniform(800, 1000), 5.0))]
    mix_into(out, mul(knock, decay(n, 0.03, 0.001)), 0, 1.4)
    rattle = biquad(noise(n, rng), "bp", rng.uniform(1300, 2400), 9.0)
    mix_into(out, mul(rattle, decay(n, 0.12, 0.01)), 0, 0.5)
    # the scuff of the limb sliding as it lands
    scuff_n = int(0.06 * SR)
    scuff = biquad(noise(scuff_n, rng), "bp", 2500, 1.2)
    env = [math.sin(math.pi * i / scuff_n) ** 2 for i in range(scuff_n)]
    mix_into(out, mul(scuff, env), int(rng.uniform(0.0, 0.02) * SR), 0.25)
    return fade_ends(normalise(soft_clip(out, 1.6), 0.95))


def claw(seed):
    """Three to six claw tips clicking down and catching, then a short scrape."""
    rng = random.Random(seed)
    n = int(0.35 * SR)
    out = [0.0] * n
    t = 0.0
    for _ in range(rng.randint(3, 6)):
        cn = int(0.02 * SR)
        click = biquad(biquad(noise(cn, rng), "hp", 2500, 0.7), "bp", rng.uniform(3500, 6000), 6.0)
        mix_into(out, mul(click, decay(cn, 0.004, 0.0003)), int(t * SR), rng.uniform(0.6, 1.0))
        t += rng.uniform(0.015, 0.05)
    sn = int(rng.uniform(0.08, 0.15) * SR)
    scrape = biquad(noise(sn, rng), "bp", rng.uniform(2200, 3200), 2.0)
    grit = [1.0 if rng.random() < 0.35 else 0.2 for _ in range(sn)]
    grit = biquad(grit, "lp", 120, 0.7)
    env = [math.sin(math.pi * i / sn) for i in range(sn)]
    mix_into(out, [a * b * c for a, b, c in zip(scrape, grit, env)], int(t * SR), 0.6)
    return fade_ends(normalise(out, 0.9))


def breath_loop():
    """About five seconds of ragged panting that loops seamlessly (every breath starts and ends in silence)."""
    rng = random.Random(7)
    total = 5.2
    out = zeros(total)
    t = 0.05
    # (kind, seconds): uneven, too-fast panting with one long, wet in-breath
    pattern = [("in", 0.32), ("out", 0.38), ("in", 0.26), ("out", 0.45), ("gap", 0.18), ("in", 0.75), ("out", 0.62),
               ("in", 0.24), ("out", 0.34), ("in", 0.28), ("out", 0.55), ("gap", 0.2)]
    for kind, dur in pattern:
        n = int(dur * SR)
        if kind == "gap":
            t += dur
            continue
        env = [math.sin(math.pi * i / n) ** 1.5 for i in range(n)]
        src = noise(n, rng)
        if kind == "in":
            air = biquad(biquad(src, "bp", rng.uniform(1300, 1700), 1.3), "hp", 600, 0.7)
            # a thin, almost-human whine riding the in-breath
            ph, whine = 0.0, [0.0] * n
            f0 = rng.uniform(950, 1250)
            for i in range(n):
                f = f0 * (1 + 0.04 * math.sin(2 * math.pi * 5.5 * i / SR)) * (1 + 0.15 * i / n)
                ph += 2 * math.pi * f / SR
                whine[i] = math.sin(ph) + 0.3 * math.sin(2.01 * ph)
            sig = [a * 0.9 + b * 0.10 for a, b in zip(air, whine)]
        else:
            air = biquad(src, "bp", rng.uniform(500, 750), 0.9)
            # a growl under the out-breath: a jittery sawtooth with vocal-fry flutter
            ph, growl = 0.0, [0.0] * n
            f0 = rng.uniform(55, 70)
            for i in range(n):
                f = f0 * (1 + 0.08 * (rng.random() - 0.5))
                ph = (ph + f / SR) % 1.0
                flutter = 0.55 + 0.45 * math.sin(2 * math.pi * 23 * i / SR + rng.random() * 0.4)
                growl[i] = (2 * ph - 1) * flutter
            growl = biquad(growl, "lp", 380, 0.9)
            # wet crackle: sparse clicks of saliva
            crackle = [rng.uniform(-1, 1) if rng.random() < 0.004 else 0.0 for _ in range(n)]
            crackle = biquad(crackle, "bp", 2800, 3.0)
            sig = [a * 0.8 + b * 0.55 + c * 2.5 for a, b, c in zip(air, growl, crackle)]
        mix_into(out, mul(sig, env), int(t * SR), 1.0)
        t += dur * rng.uniform(0.92, 1.0)
    return normalise(soft_clip(out, 1.3), 0.85)


def falling_growl(n, rng, f_start, f_end, lp=320):
    """A jittery sawtooth with vocal-fry flutter that sinks from f_start to f_end."""
    ph, out = 0.0, [0.0] * n
    for i in range(n):
        f = (f_end + (f_start - f_end) * (1 - i / n) ** 1.5) * (1 + 0.1 * (rng.random() - 0.5))
        ph = (ph + f / SR) % 1.0
        out[i] = (2 * ph - 1) * (0.55 + 0.45 * math.sin(2 * math.pi * 19 * i / SR))
    return biquad(biquad(out, "lp", lp, 0.8), "hp", 35, 0.7)


def shriek():
    """What the light does to it: it flinches with a sharp, breathy hiss (a cornered cat, but bigger) over a low
    growl that sinks as it backs away. Was a ring-modulated shriek; that read as too harsh (and a bit mechanical)."""
    rng = random.Random(21)
    n = int(1.8 * SR)
    out = [0.0] * n
    hiss = biquad(biquad(noise(n, rng), "bp", 2300, 0.6), "lp", 6000, 0.7)
    env = [min(1.0, i / (0.025 * SR)) * (1.0 if i < 0.25 * SR else math.exp(-(i - 0.25 * SR) / (0.35 * SR)))
           for i in range(n)]
    mix_into(out, mul(hiss, env), 0, 1.0)
    m = int(1.6 * SR)
    growl = falling_growl(m, rng, 75, 42)
    growl_env = [min(1.0, i / (0.15 * SR)) * math.exp(-i / (0.6 * SR)) for i in range(m)]
    mix_into(out, mul(growl, growl_env), int(0.08 * SR), 0.9)
    # wet crackle in the hiss
    crackle = biquad([rng.uniform(-1, 1) if rng.random() < 0.003 else 0.0 for _ in range(n)], "bp", 2600, 3.0)
    mix_into(out, mul(crackle, env), 0, 2.0)
    return fade_ends(normalise(soft_clip(out, 1.2), 0.85), 0.003, 0.15)


def bang(seed):
    """A fist slamming the underside of the trapdoor: a deep boom, the crack of the boards, the lid rattling."""
    rng = random.Random(seed)
    n = int(1.0 * SR)
    out = [0.0] * n
    boom = sweep_sine(n, rng.uniform(75, 90), 38, curve=5.0)
    mix_into(out, mul(boom, decay(n, 0.13)), 0, 1.0)
    crack = biquad(noise(n, rng), "bp", rng.uniform(260, 340), 2.0)
    mix_into(out, mul(crack, decay(n, 0.05, 0.001)), 0, 1.5)
    rattle = noise(n, rng)
    rattle = [a + b for a, b in zip(biquad(rattle, "bp", 180, 6.0), biquad(rattle, "bp", 1150, 8.0))]
    trem = [0.5 + 0.5 * math.sin(2 * math.pi * 21 * i / SR) ** 2 for i in range(n)]
    mix_into(out, [a * b * c for a, b, c in zip(rattle, trem, decay(n, 0.3, 0.01))], int(0.02 * SR), 0.9)
    return fade_ends(normalise(soft_clip(out, 2.0), 0.97), 0.001, 0.08)


def scratch():
    """Long, slow claw drags across the underside of the trapdoor, stick-slipping on the grain."""
    rng = random.Random(23)
    out = zeros(2.6)
    t = 0.05
    while t < 2.2:
        dur = rng.uniform(0.3, 0.7)
        n = int(dur * SR)
        src = noise(n, rng)
        lo, hi = rng.uniform(1500, 2000), rng.uniform(2800, 3600)
        # sweep the resonance by filtering in short blocks
        sig, block = [], 512
        for b in range(0, n, block):
            fc = lo + (hi - lo) * b / n
            sig.extend(biquad(src[b:b + block], "bp", fc, 3.0))
        slip_rate = rng.uniform(40, 90)
        slip = [0.25 + 0.75 * (1.0 if math.sin(2 * math.pi * slip_rate * i / SR + rng.random() * 0.8) > 0.3 else 0.0)
                for i in range(n)]
        slip = biquad(slip, "lp", 300, 0.7)
        env = [math.sin(math.pi * i / n) ** 0.7 for i in range(n)]
        mix_into(out, [a * b * c for a, b, c in zip(sig, slip, env)], int(t * SR), rng.uniform(0.6, 1.0))
        t += dur + rng.uniform(0.05, 0.3)
    return fade_ends(normalise(out, 0.85), 0.01, 0.1)


def bite():
    """The jaws snapping shut: a wet crunch of clicks over a low thump."""
    rng = random.Random(31)
    n = int(0.9 * SR)
    out = [0.0] * n
    thump = sweep_sine(n, 120, 50, curve=7.0)
    mix_into(out, mul(thump, decay(n, 0.08)), 0, 1.0)
    for _ in range(40):
        at = rng.uniform(0.0, 0.25) ** 1.5 * 1.6
        cn = int(0.015 * SR)
        c = biquad(noise(cn, rng), "bp", rng.uniform(900, 3500), 4.0)
        mix_into(out, mul(c, decay(cn, 0.004, 0.0002)), int(at * SR), rng.uniform(0.3, 0.9))
    squelch = biquad(noise(n, rng), "lp", 700, 1.5)
    env = [min(1.0, i / (0.03 * SR)) * math.exp(-i / (0.18 * SR)) for i in range(n)]
    mix_into(out, mul(squelch, env), int(0.02 * SR), 0.9)
    return fade_ends(normalise(soft_clip(out, 1.8), 0.97), 0.001, 0.1)


def main():
    for i in range(4):
        write(f"sw_step_{i + 1}", step(100 + i))
    for i in range(3):
        write(f"sw_claw_{i + 1}", claw(200 + i))
    write("sw_breath_loop", breath_loop())
    write("sw_shriek", shriek())
    for i in range(2):
        write(f"sw_bang_{i + 1}", bang(300 + i))
    write("sw_scratch", scratch())
    write("sw_bite", bite())


if __name__ == "__main__":
    main()
