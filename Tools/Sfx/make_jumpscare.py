"""Builds Assets/Game/Audio/Jumpscare_Scream.wav: the Echo's scream for the lost-night jumpscare.

A hit (low boom and a crack) under a shrieking, wavering voice: several detuned buzzy oscillators sweeping up into a
screech, pushed through vocal formants and hard distortion, with a hiss of breath on top. Procedural so it can be
tuned here; run it again after changing anything.

    python3 Tools/Sfx/make_jumpscare.py
"""
import os
import numpy as np
from scipy import signal
from scipy.io import wavfile

SR = 44100
DUR = 1.35
rng = np.random.default_rng(7)
t = np.arange(int(SR * DUR)) / SR


def bandpass(x, lo, hi, order=2):
    sos = signal.butter(order, [lo, hi], btype="band", fs=SR, output="sos")
    return signal.sosfilt(sos, x)


def env(attack, hold, release):
    e = np.ones_like(t)
    e[t < attack] = t[t < attack] / attack
    tail = t > attack + hold
    e[tail] = np.exp(-(t[tail] - attack - hold) / release)
    return e


# the screech: pitch jumps up fast, then wavers and slides
f0 = 420 + 520 * (1 - np.exp(-t / 0.05))           # 420 -> ~940 Hz in a blink
f0 *= 1 + 0.07 * np.sin(2 * np.pi * 11 * t) + 0.04 * np.sin(2 * np.pi * 3.3 * t + 1)
f0 *= 1 - 0.18 * np.clip((t - 0.7) / 0.6, 0, 1)    # sags at the end
voice = np.zeros_like(t)
for detune in (-0.035, -0.012, 0.0, 0.017, 0.04):
    phase = 2 * np.pi * np.cumsum(f0 * (1 + detune)) / SR
    voice += signal.sawtooth(phase + rng.uniform(0, 6.28)) * (1 + 0.3 * rng.standard_normal())
# a growl an octave and a half down, under it
sub_phase = 2 * np.pi * np.cumsum(f0 * 0.37) / SR
voice += 0.8 * signal.square(sub_phase) * (1 + 0.5 * np.sin(2 * np.pi * 37 * t))
# vocal formants: an open "aah" turning to "eee"
formed = (bandpass(voice, 700, 1300) * 1.0 + bandpass(voice, 2200, 3400) * 0.9 + bandpass(voice, 3800, 5200) * 0.5)
formed = np.tanh(formed * 4.0)                       # tear it
breath = bandpass(rng.standard_normal(len(t)), 2500, 9000) * 0.35
scream = (formed + breath) * env(0.012, 0.85, 0.22)

# the hit: a boom and a crack right at the start
boom = np.sin(2 * np.pi * (55 + 80 * np.exp(-t / 0.03)) * t) * np.exp(-t / 0.18)
crack = bandpass(rng.standard_normal(len(t)), 1500, 12000) * np.exp(-t / 0.035)
hit = np.tanh(2.5 * boom) * 1.1 + crack * 0.9

mix = scream * 0.9 + hit
mix = np.tanh(mix * 1.6)
mix /= np.max(np.abs(mix)) / 0.93
# a few ms fade-out so it doesn't click at the cut
mix[-200:] *= np.linspace(1, 0, 200)

out = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Game", "Audio", "Jumpscare_Scream.wav")
wavfile.write(os.path.normpath(out), SR, (mix * 32767).astype(np.int16))
print("wrote", os.path.normpath(out), f"{DUR:.2f}s")
