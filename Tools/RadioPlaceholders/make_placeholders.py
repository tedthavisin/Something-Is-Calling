#!/usr/bin/env python3
"""Make placeholder radio clips for Assets/RadioCalls/RadioScript.md with a local voice model (Qwen3-TTS on MLX).

Superseded: Assets/RadioCalls/Audio/ is now built from ElevenLabs takes by build_radio_audio.py, which imports this
file's radio sound (filter, levelling, hiss, mic click, squelch). The Qwen3 path below was written for the older draft
of the script (the one with Eli) and is kept only as an offline fallback. Don't run it over Audio/ as it is.

Needs an Apple Silicon Mac. One-time setup (about 5 GB, downloaded into this folder and git-ignored):

    Tools/RadioPlaceholders/setup.sh

Then, whenever the script changes:

    Tools/RadioPlaceholders/.venv/bin/python Tools/RadioPlaceholders/make_placeholders.py [ID ...]

How the voices work: each character in CAST was designed once from a written description, and that take is kept as a
short reference clip in voices/ (committed, so everyone gets the same cast). Every line is cloned from it. Real calls
copy the reference's whole delivery; the Caller's early fakes borrow only the voice and lose the feeling ("it learned
the words, not the meaning"). To recast someone, edit their description and run with --design NAME (needs
`setup.sh --design` for the 4.5 GB voice designer).

It writes Assets/RadioCalls/Audio/<ID>.wav, plus one file per variant (G06_Eli_North.wav, M03_0101.wav,
K02_Dispatch.wav, ...). Pass IDs (H01 XH8 G06 ...) to redo only those. Real transmissions get a mic click, hiss and a
squelch tail; fakes get the static code (S1 to S4) from the script's Tells column. Player lines (P) stay dry: that's
the player talking in the cab, not the radio. Takes are seeded by clip name, so a rerun gives the same clip; add
--take N to roll a different take of a line you don't like.
"""
import argparse
import os
import re
import sys
import time
import wave
import zlib

import numpy as np
from scipy.linalg import solve_toeplitz
from scipy.signal import butter, lfilter, sosfilt

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SCRIPT = os.path.join(ROOT, "Assets", "RadioCalls", "RadioScript.md")
OUT = os.path.join(ROOT, "Assets", "RadioCalls", "Audio")
VOICE_DIR = os.path.join(HERE, "voices")
MODELS = {
    "base": os.path.join(HERE, "models", "Qwen3-TTS-12Hz-1.7B-Base-bf16"),
    "design": os.path.join(HERE, "models", "Qwen3-TTS-12Hz-1.7B-VoiceDesign-bf16"),
}
SR = 24000  # the model's native rate

# The cast, as the voice designer hears them. `sample` is what they say in their reference clip.
CAST = {
    "Dispatch": {
        "describe": "A woman in her fifties from the American West, a veteran night dispatcher at a ranger station. "
                    "Low, slightly husky voice. Calm, dry and a little tired, with an even, efficient radio delivery, "
                    "as if she has said these words a thousand times.",
        "sample": "Ranger station, go ahead. Copy that, I've got you down for the north road. Nobody's moving on it "
                  "till the plows get through, so sit tight and keep your radio on.",
    },
    "Eli": {
        "describe": "A young American man in his early twenties, lost in a snowy forest at night. Terrified and out "
                    "of breath, shivering with cold, his voice shaking and catching, quick shallow breaths between "
                    "phrases, but still polite.",
        "sample": "Hello? Is anybody there? I'm sorry, I... I don't know where I am. It's so dark out here, and it's "
                  "really cold. Please, if you can hear me, I need help.",
    },
    "You": {
        "describe": "An ordinary American man in his late twenties, working alone in a fire lookout tower at night. "
                    "Plain, quiet voice, a little nervous, speaking clearly into a handheld radio.",
        "sample": "Dispatch, Tower Four. Copy. Nothing on the east side yet. I'll keep watching the trail and call you "
                  "if anything changes.",
    },
    "Walt": {
        "describe": "An old American man in his seventies from the rural mountain West, a lifelong local and search "
                    "volunteer, talking into a handheld radio outside in the snow. Deep, gravelly, weathered voice, "
                    "slow and deliberate, a little out of breath. Warm and fatherly, but grave.",
        "sample": "Dispatch, Haskins. I'm up past the old logging road, and the snow's starting to pile up. I've "
                  "walked these woods sixty years, son. You keep that stove going, and you keep your head down.",
    },
    "Mom": {
        "describe": "An American woman in her early fifties, a loving mother calling her grown son late at night. "
                    "Warm, gentle voice, worried and talking a little fast, with a nervous laugh in it. Soft, tender "
                    "and a little embarrassing.",
        "sample": "Hi, honey, it's me. I know it's late, I'm sorry. I just wanted to hear your voice. Did you eat "
                  "something? You always forget to eat when you're nervous. Okay. Okay, I'll let you go.",
    },
    "Dale": {
        "describe": "An American man in his fifties with a strong Southern accent and a slow, easy drawl, a hunter "
                    "from the rural South. Friendly, relaxed and a little loud, with a warm chuckle in his voice, "
                    "talking on a radio.",
        "sample": "Well, hey there. Yeah, this is Dale. I reckon I got myself turned around out past the creek, but "
                  "I'm doing all right. Y'all don't need to worry about me. I'll be home before you know it.",
    },
}
CALLER_VOICES = ["Eli", "Dispatch", "You"]
SLOTS = {"wall": ["north", "east", "south", "west"], "landmark": ["trailhead", "cabin", "lake", "mast", "ridge"]}
DIGITS = ["zero", "one", "two", "three", "four", "five", "six"]


class Clip:
    def __init__(self, name, voice, text, real, codes=(), minute=None):
        self.name = name
        self.voice = voice          # key of CAST, or None for a voiceless clip
        self.text = text
        self.real = real
        self.codes = set(codes)     # static codes S1..S4 (fakes only)
        self.minute = minute        # in-game minutes after midnight, None when it can play any time
        self.dry = name.startswith("P")


# ---------------------------------------------------------------- reading the script

def table_rows(md):
    rows, header = [], None
    for line in md.splitlines():
        if not line.startswith("|"):
            header = None
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        if all(set(c) <= set("-: ") for c in cells):
            continue
        if header is None:
            header = cells
            continue
        rows.append(dict(zip(header, cells)))
    return rows


def to_minutes(time_text):
    m = re.fullmatch(r"(\d\d):(\d\d)", time_text)
    return int(m.group(1)) * 60 + int(m.group(2)) if m else None


def caller_codes(voice):
    # Reaction lines: your own voice sounds too clean (in the room); the others stop dead.
    return {"S3"} if voice == "You" else {"S1"}


def variants(line):
    """'{Wall} window.' becomes ('_North', 'North window.'), ... A line without a {slot} comes back as it is."""
    m = re.search(r"\{(wall|landmark)\}", line, re.IGNORECASE)
    if not m:
        return [("", line)]
    slot = m.group(1).lower()
    return [("_" + word.capitalize(),
             line.replace("{" + slot + "}", word).replace("{" + slot.capitalize() + "}", word.capitalize()))
            for word in SLOTS[slot]]


def clips_from(rows):
    clips = []
    for r in rows:
        cid = r.get("ID", "")
        if not re.fullmatch(r"[A-Z]{1,2}\d+", cid):
            continue
        line = r.get("Line", "")
        if "Real/Fake" in r:  # the night's tables
            voice = r["Voice"].replace(" (replayed)", "")
            clips.append(Clip(cid, None if voice == "(none)" else voice, line, r["Real/Fake"] == "Real",
                              re.findall(r"S[1-4]", r.get("Tells", "")), to_minutes(r["Time"])))
        elif cid == "M03":
            base = line.split("Dispatch clear")[0]
            for h in range(1, 6):
                clips.append(Clip(f"M03_0{h}01", "Dispatch", f"{base}Dispatch clear, zero-{DIGITS[h]}-zero-one.", True))
        elif cid.startswith("M"):
            clips.append(Clip(cid, "Dispatch", line, True))
        elif cid[0] in "GK":  # the Caller's reactions; K lines come in every borrowed voice
            voices = [v.strip() for v in r["Voice"].split(",")] if "Voice" in r else CALLER_VOICES
            for v in voices:
                for suffix, text in variants(line):
                    name = cid + ("" if len(voices) == 1 else "_" + v) + suffix
                    clips.append(Clip(name, v, text, False, caller_codes(v)))
    return clips


# ---------------------------------------------------------------- the performance

def stage_directions(clip):
    """Pull the (directions) out of a line. Returns the text to speak, with {ms} silences, and the effects to apply."""
    text = clip.text
    fx = {d: d in text for d in ("(breaking up)", "(cuts out)", "(whisper)", "(slowly, flat)",
                                 "(then the static breathes")}
    text = text.replace("(pause)", " {700} ").replace("(beat)", " {700} ")
    text = re.sub(r"\([^)]*\)", " ", text)
    text = re.sub(r"(?<=\w)-(?=\w)", " ", text)  # "zero-one-zero-one" reads better as separate words
    if fx["(slowly, flat)"]:
        text = re.sub(r"([.?!])\s+", r"\1 {500} ", text)
    return re.sub(r"\s+", " ", text).strip(), fx


def acted(clip, fx):
    """True: copy the reference's delivery too. False: borrow only the voice, like the Caller before it gets good."""
    if clip.real or clip.name == "XN2":  # XN2 is a replay of Eli's real call
        return True
    if fx["(slowly, flat)"] or fx["(whisper)"]:
        return False
    if clip.minute is None:  # G and K lines: as good as the Caller is in the hours the game uses that voice
        return clip.voice == "You"
    return clip.minute >= 240  # by 4 AM it's nearly perfect


def odd_pause(clip, rng, text):
    """Before 3 AM the Caller pauses in odd places, mid-phrase."""
    if clip.real or clip.minute is None or clip.minute >= 180 or clip.name == "XN2":
        return text
    words = text.split()
    if len(words) > 5:
        i = int(rng.integers(2, len(words) - 2))
        if not re.search(r"[.,?!}]$", words[i - 1]) and not words[i].startswith("{"):
            words.insert(i, "{450}")
    return " ".join(words)


# ---------------------------------------------------------------- speech

_models = {}


def model(kind):
    if kind not in _models:
        try:
            from mlx_audio.tts.utils import load_model
        except ImportError:
            sys.exit("mlx-audio isn't installed here. Run Tools/RadioPlaceholders/setup.sh, then run this with "
                     "Tools/RadioPlaceholders/.venv/bin/python.")
        if not os.path.isdir(MODELS[kind]):
            sys.exit(f"{os.path.basename(MODELS[kind])} isn't downloaded. Run Tools/RadioPlaceholders/setup.sh"
                     + (" --design" if kind == "design" else "") + " first.")
        _models[kind] = load_model(MODELS[kind])
    return _models[kind]


def run(kind, seed, **kwargs):
    import mlx.core as mx
    mx.random.seed(seed % 2 ** 32)
    results = list(model(kind).generate(lang_code="english", verbose=False, **kwargs))
    return trim(np.concatenate([np.array(r.audio, dtype=np.float64) for r in results]))


def design(name, take=0):
    """Make a cast member's reference clip from their description."""
    c = CAST[name]
    audio = run("design", zlib.crc32(name.encode()) + take, text=c["sample"], instruct=c["describe"])
    os.makedirs(VOICE_DIR, exist_ok=True)
    write_wav(os.path.join(VOICE_DIR, name + ".wav"), normalize(audio, 0.8))
    with open(os.path.join(VOICE_DIR, name + ".txt"), "w", encoding="utf-8") as f:
        f.write(c["sample"] + "\n")


def reference(name):
    wav, txt = (os.path.join(VOICE_DIR, name + ext) for ext in (".wav", ".txt"))
    if not os.path.exists(wav):
        print(f"\nDesigning {name}'s voice")
        design(name)
    with open(txt, encoding="utf-8") as f:
        return wav, f.read().strip()


def say(voice, text, acted_take, seed):
    """One stretch of speech, retried if it comes out implausibly fast or slow (the model occasionally rambles)."""
    wav, transcript = reference(voice)
    words = len(re.findall(r"[\w']+", text))
    lo, hi = words / 5.0, words / 1.4 + 1.0
    best = None
    for attempt in range(4):
        audio = run("base", seed + attempt * 7919, text=text, ref_audio=wav,
                    ref_text=transcript if acted_take else None, max_tokens=int(hi * 12.5) + 25)
        seconds = len(audio) / SR
        if lo <= seconds <= hi:
            return audio
        miss = min(abs(seconds - lo), abs(seconds - hi))
        if best is None or miss < best[0]:
            best = (miss, audio, seconds)
    print(f"\n  check this one: \"{text[:50]}\" came out {best[2]:.1f} s long after 4 tries")
    return best[1]


def speak(voice, text, acted_take, seed):
    """Say the text in pieces split at {ms} silences, then stitch them back together."""
    out = []
    for i, part in enumerate(re.split(r"(\{\d+\})", text)):
        part = part.strip()
        if re.fullmatch(r"\{\d+\}", part):
            out.append(np.zeros(int(int(part[1:-1]) / 1000 * SR)))
        elif re.search(r"\w", part):
            piece = say(voice, part, acted_take, seed + i * 104729)
            out.append(piece / (np.sqrt(np.mean(piece ** 2)) + 1e-9) * 0.1)  # match loudness across pieces
    return np.concatenate(out) if out else np.zeros(1)


def trim(x, margin=0.03):
    loud = np.flatnonzero(np.abs(x) > 0.01 * (np.abs(x).max() + 1e-9))
    if not loud.size:
        return x
    m = int(margin * SR)
    x = x[max(0, loud[0] - m):loud[-1] + 1 + m].copy()
    fade = min(int(0.005 * SR), len(x) // 2)
    x[:fade] *= np.linspace(0, 1, fade)
    x[len(x) - fade:] *= np.linspace(1, 0, fade)
    return x


def slow_tape(x, factor):
    """Play back slower and lower, like a recording run slow."""
    return np.interp(np.arange(0, len(x) - 1, factor), np.arange(len(x)), x)


def whisperize(x, rng, order=20):
    """Swap the voice's buzz for breath: keep each 25 ms frame's mouth shape (LPC) but excite it with noise."""
    x = lfilter([1.0, -0.95], [1.0], x)  # pre-emphasis, so the model keeps the mouth and drops the throat's low buzz
    n = int(0.025 * SR)
    hop = n // 2
    win = np.hanning(n)
    out = np.zeros(len(x) + n)
    for start in range(0, len(x) - n, hop):
        frame = x[start:start + n] * win
        r = np.correlate(frame, frame, "full")[n - 1:n + order]
        if r[0] < 1e-8:
            continue
        r[0] *= 1.001
        a = solve_toeplitz(r[:order], -r[1:order + 1])
        error = max(r[0] + np.dot(a, r[1:order + 1]), 1e-12)
        out[start:start + n] += lfilter([np.sqrt(error / n)], np.concatenate([[1.0], a]),
                                        rng.standard_normal(n)) * win
    return out[:len(x)]


# ---------------------------------------------------------------- radio sound

def band(x, lo, hi, order=4):
    return sosfilt(butter(order, [lo, hi], btype="band", fs=SR, output="sos"), x)


def normalize(x, peak):
    return x / (np.abs(x).max() + 1e-9) * peak


HISS = 0.012              # steady radio hiss, kept well under the voice so every word stays clear
HISS_BREAKING_UP = 0.02


def level(v, target=0.12, floor_db=-45):
    """Even out the voice, so whispers and trailing-off words sit as far above the hiss as the rest."""
    n = int(0.05 * SR)
    env = np.sqrt(np.convolve(v ** 2, np.ones(n) / n, mode="same"))
    speech = env > env.max() * 10 ** (floor_db / 20)  # leave the silences alone
    gain = np.where(speech, np.clip((target / (env + 1e-9)) ** 0.6, 0.5, 4.0), 1.0)
    n = int(0.12 * SR)
    return v * np.convolve(gain, np.ones(n) / n, mode="same")


def radio_voice(v, clean):
    v = normalize(level(normalize(v, 0.8)), 0.8)
    if clean:  # S3: no radio colour at all, like it's in the room
        return band(v, 120, 7000, 2)
    v = band(v, 250, 3400)
    return np.tanh(v * 1.6) / np.tanh(1.6) * 0.8


def hiss(n, rng, level):
    h = band(rng.standard_normal(n), 400, 4500, 2)
    return h / (h.std() + 1e-9) * level


def breathing(n, rate_hz=0.22):
    t = np.arange(n) / SR
    return 0.25 + 1.4 * (0.5 - 0.5 * np.cos(2 * np.pi * rate_hz * t)) ** 1.5


def mic_click(rng):
    n = int(0.008 * SR)
    pulse = np.exp(-np.linspace(0, 6, n)) * 0.4 * rng.choice([-1.0, 1.0])
    return np.concatenate([pulse + rng.standard_normal(n) * 0.04, np.zeros(int(0.02 * SR))])


def squelch_tail(rng):
    n = int(0.22 * SR)
    burst = band(rng.standard_normal(n), 700, 5000, 2)
    burst /= burst.std() + 1e-9
    env = np.exp(-np.linspace(0, 5, n))
    env[: int(0.01 * SR)] *= np.linspace(0, 1, int(0.01 * SR))
    return burst * env * 0.12


def dropout_gate(n, rng):
    gate = np.ones(n)
    t = int(rng.uniform(0.6, 1.2) * SR)
    while t < n:
        gap = int(rng.uniform(0.05, 0.16) * SR)
        gate[t:t + gap] = 0.12
        t += gap + int(rng.uniform(0.8, 1.9) * SR)
    ramp = np.ones(int(0.004 * SR)) / int(0.004 * SR)
    return np.convolve(gate, ramp, mode="same")


def pad(x, before, after):
    return np.concatenate([np.zeros(int(before * SR)), x, np.zeros(int(after * SR))])


# ---------------------------------------------------------------- putting a clip together

def render(clip, take=0):
    seed = zlib.crc32(clip.name.encode()) + take * 1000003
    rng = np.random.default_rng(seed)
    text, fx = stage_directions(clip)
    text = odd_pause(clip, rng, text)

    if clip.voice is None:  # an open channel with nobody talking
        voice = np.zeros(int(7.0 * SR))
    else:
        voice = speak(clip.voice, text, acted(clip, fx), seed)
        if clip.name == "XN2":  # the production note: H01 replayed about 10 percent slow
            voice = slow_tape(voice, 0.9)
        if fx["(whisper)"]:
            voice = normalize(whisperize(voice, rng), 0.6)
        if fx["(cuts out)"]:
            voice = voice[: max(0, len(voice) - int(0.18 * SR))]

    if clip.dry:  # the player in the cab, not on the radio
        return pad(normalize(voice, 0.8), 0.05, 0.05)

    codes = clip.codes
    perfect = clip.real or not codes  # a fake with no static tell sounds exactly like a real call
    if "S3" in codes:
        out = pad(radio_voice(voice, clean=True) if not fx["(whisper)"] else band(voice, 250, 7000, 2), 0.05, 0.05)
    else:
        voice = radio_voice(voice, clean=False) if clip.voice else voice
        if perfect:
            tail = 0.08
        elif "S2" in codes:
            tail = 3.0
        elif "S4" in codes:
            tail = 1.5
        else:  # S1: stops dead
            tail = 0.02
        body = np.concatenate([np.zeros(int(0.12 * SR)), voice, np.zeros(int(tail * SR))])
        static = hiss(len(body), rng, HISS_BREAKING_UP if fx["(breaking up)"] else HISS)
        if "S4" in codes:
            static *= breathing(len(body))
        if fx["(breaking up)"]:
            gate = dropout_gate(len(body), rng)
            body *= gate
            static *= 1 + (1 - gate)
        out = np.concatenate([mic_click(rng), body + static])
        if perfect:
            out = np.concatenate([out, squelch_tail(rng), np.zeros(int(0.05 * SR))])

    if fx["(then the static breathes"]:  # G02: the channel stays open, breathing
        n = int(3.0 * SR)
        out = np.concatenate([out, hiss(n, rng, HISS) * breathing(n)])
    return out


def write_wav(path, x):
    peak = np.abs(x).max()
    if peak > 0.95:  # only turn down what would clip, so every clip keeps the same hiss and voice levels
        x = x * (0.95 / peak)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())


def main():
    ap = argparse.ArgumentParser(description="Render placeholder radio clips from RadioScript.md.")
    ap.add_argument("ids", nargs="*", help="only render these lines, e.g. H01 G06 (default: all of them)")
    ap.add_argument("--design", nargs="+", choices=list(CAST), metavar="NAME",
                    help="redesign these cast voices from their descriptions first (Dispatch, Eli, You)")
    ap.add_argument("--take", type=int, default=0, help="roll a different take of the lines or voices you name")
    args = ap.parse_args()

    for name in args.design or []:
        print(f"Designing {name}'s voice")
        design(name, args.take)
    with open(SCRIPT, encoding="utf-8") as f:
        clips = clips_from(table_rows(f.read()))
    if args.ids:
        clips = [c for c in clips if any(c.name == i or c.name.startswith(i + "_") for i in args.ids)]
        if not clips:
            sys.exit(f"No lines in the script match {' '.join(args.ids)}.")
    os.makedirs(OUT, exist_ok=True)
    started = time.time()
    for i, clip in enumerate(clips, 1):
        print(f"\r[{i}/{len(clips)}] {clip.name:<20}", end="", flush=True)
        write_wav(os.path.join(OUT, clip.name + ".wav"), render(clip, args.take if args.ids else 0))
    print(f"\rWrote {len(clips)} clips to {os.path.relpath(OUT, ROOT)} in {time.time() - started:.0f} s")


if __name__ == "__main__":
    main()
