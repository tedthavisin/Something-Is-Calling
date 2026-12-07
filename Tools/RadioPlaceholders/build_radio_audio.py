#!/usr/bin/env python3
"""Build Assets/RadioCalls/Audio/ from the ElevenLabs takes in takes/.

Every recorded line in Assets/RadioCalls/RadioScript.md has one ElevenLabs take (model eleven_v4) in
takes/<ID>.mp3. takes/takes.json lists the cast's voice ids and each take's generation id, so a line can be regenerated
on the same voice. This script turns the takes into the clips the game plays, and gives the same files on every run:

- Real calls (Ruth, Walt, Mom, and Dale's H02): radio filter, mic click, low hiss, squelch tail. The voice is levelled
  first, so the hiss never covers a word.
- Player lines (I02, I03, I05, I06, P01 to P36): dry. He's talking in the cab.
- H01: dry. It's never played; it's what Dale's fakes are cut from.
- Fakes (the X lines): cut from the takes named in the *Pieced from* column, at the word times in takes/words/<ID>.json
  (ElevenLabs Scribe), with each cut moved onto the nearest silence. Every piece keeps its own level and hiss, with dead
  air between pieces, and the channel just cuts at the end (no squelch). Pieces in the player's voice go through the
  radio first, since the Echo plays them back over the air.
- XH1: Dale far off, mixed into the pauses in W04, so W04.wav has him in it. XH1.wav is that Dale layer on its own.
- Hallucinations N01, N02 and N04. N03 replays the player's last reply at runtime, so it has no file.

Needs numpy and scipy (the .venv from setup.sh has both, or pip install numpy scipy) and macOS's afconvert or ffmpeg to
decode the MP3s:

    Tools/RadioPlaceholders/.venv/bin/python Tools/RadioPlaceholders/build_radio_audio.py [ID ...]

Pass IDs (XM1 W04 ...) to rebuild only those. To replace a take, overwrite takes/<ID>.mp3, and if other lines are cut
from it, also its takes/words/<ID>.json, then rerun.
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import wave
import zlib

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import make_placeholders as mp  # noqa: E402  (shares its radio sound: filter, hiss, click, squelch)

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SCRIPT = os.path.join(ROOT, "Assets", "RadioCalls", "RadioScript.md")
OUT = os.path.join(ROOT, "Assets", "RadioCalls", "Audio")
TAKES = os.path.join(HERE, "takes")
SR = mp.SR

PIECE_GAP = 0.32                         # dead air between a fake's pieces, in seconds
PIECE_GAINS_DB = [0, -4.5, 2.5, -2, 1.5]  # each piece at its own level, so the joins are audible
SLOW_TAPE = 0.86                         # one piece per fake plays slow and low, like a stretched vowel

# Where a piece's words occur more than once in its source, the first match is used, unless the piece ends in the
# same punctuation as a later match ("Walt?" vs "Walt,"). These pick a different one: (source, words) -> match index.
OCCURRENCE = {
    ("W01", "kid"): -1,    # "Evening, kid." rather than "the new kid up in Four"
    ("W02", "don't"): -1,  # "Don't even key up." rather than "you don't answer"
}

# A word that ends in a stop and then a hiss ("six") has a quiet gap inside it, which the end cut can land in. These
# move the start of the search for the end cut later by this many seconds: (source, words) -> seconds.
TAIL = {
    ("I01", "six"): 0.08,  # keep the final "s": the dip at the "k" is quieter than the gap before "towers"
}


# ---------------------------------------------------------------- reading things in

def decode(path):
    """An MP3 take as mono float samples at SR."""
    with tempfile.TemporaryDirectory() as tmp:
        wav = os.path.join(tmp, "take.wav")
        if shutil.which("afconvert"):
            cmd = ["afconvert", "-f", "WAVE", "-d", f"LEI16@{SR}", "-c", "1", path, wav]
        elif shutil.which("ffmpeg"):
            cmd = ["ffmpeg", "-loglevel", "error", "-i", path, "-ac", "1", "-ar", str(SR), wav]
        else:
            sys.exit("Needs afconvert (macOS) or ffmpeg to decode the MP3 takes.")
        subprocess.run(cmd, check=True)
        with wave.open(wav) as w:
            assert w.getframerate() == SR and w.getnchannels() == 1 and w.getsampwidth() == 2
            return np.frombuffer(w.readframes(w.getnframes()), "<i2") / 32768.0


_cache = {}


def take(cid):
    if cid not in _cache:
        path = os.path.join(TAKES, cid + ".mp3")
        if not os.path.exists(path):
            sys.exit(f"Missing take {path}")
        _cache[cid] = decode(path)
    return _cache[cid]


def spoken_words(cid):
    """The take's words as (normalized, raw, start, end), without the audio tags and pauses."""
    with open(os.path.join(TAKES, "words", cid + ".json")) as f:
        raw = json.load(f)
    words, in_tag = [], False
    for text, start, end in raw:
        if text.startswith("["):
            in_tag = True
        if in_tag:
            in_tag = not text.endswith("]")
            continue
        norm = normalize_word(text)
        if norm:
            words.append((norm, text, start, end))
    return words


def normalize_word(text):
    return re.sub(r"[^a-z0-9']", "", text.lower().replace("’", "'")).strip("'")


def script_lines():
    """id -> row for every table row in the script that has an ID."""
    with open(SCRIPT) as f:
        return {r["ID"]: r for r in mp.table_rows(f.read()) if re.fullmatch(r"[A-Z]+\d+", r.get("ID", ""))}


def fake_pieces(row):
    """[(piece text, source id)] for a fake, from its Line and Pieced-from columns (or its notes)."""
    pieces = [p.strip() for p in row["Line"].split(" / ")]
    sources = row.get("Pieced from") or re.search(r"Pieced from ([A-Z]\d\d(?: / [A-Z]\d\d)*)", row["Notes"]).group(1)
    sources = [s.strip() for s in sources.split(" / ")]
    if len(sources) == 1:
        sources *= len(pieces)
    assert len(sources) == len(pieces), f"{row['ID']}: {len(pieces)} pieces but {len(sources)} sources"
    return list(zip(pieces, sources))


# ---------------------------------------------------------------- finding a piece in its source

def envelope(x):
    n = int(0.02 * SR)
    return np.sqrt(np.convolve(x ** 2, np.ones(n) / n, mode="same"))


def quietest(env, lo, hi):
    a, b = max(0, int(lo * SR)), min(len(env), int(hi * SR))
    return (a + int(np.argmin(env[a:b]))) / SR if b > a else (lo + hi) / 2


def locate(piece, cid):
    """(start, end) in seconds of piece's words in take cid, with both cuts moved onto the nearest silence."""
    words = spoken_words(cid)
    want = [normalize_word(w) for w in piece.split()]
    want = [w for w in want if w]
    hits = [i for i in range(len(words) - len(want) + 1) if [w[0] for w in words[i:i + len(want)]] == want]
    if not hits:
        sys.exit(f'"{piece}" not found in {cid}: {" ".join(w[1] for w in words)}')
    pick = OCCURRENCE.get((cid, " ".join(want)))
    if pick is None:
        end_mark = piece[-1] if piece[-1] in "?!.," else ""
        same = [i for i in hits if end_mark and words[i + len(want) - 1][1].endswith(end_mark)]
        i = (same or hits)[0]
    else:
        i = hits[pick]
    first, last = words[i], words[i + len(want) - 1]
    before = words[i - 1][3] if i > 0 else 0.0
    after = words[i + len(want)][2] if i + len(want) < len(words) else None
    env = envelope(take(cid))
    # Scribe's word ends can be ~0.1 s early, so look a little past them for the dip between words.
    start = quietest(env, max(before - 0.08, first[2] - 0.15), first[2] + 0.04)
    end_hi = after + 0.08 if after is not None else last[3] + 0.3
    end = quietest(env, last[3] - 0.04 + TAIL.get((cid, " ".join(want)), 0.0), min(end_hi, last[3] + 0.3))
    return start, end


# ---------------------------------------------------------------- sound

def rng_for(name):
    return np.random.default_rng(zlib.crc32(name.encode()))


def transmit(voice, rng):
    """A real transmission: (clip, where the voice starts in it, in samples)."""
    v = mp.radio_voice(voice, clean=False)
    lead = int(0.12 * SR)
    body = np.concatenate([np.zeros(lead), v, np.zeros(int(0.08 * SR))])
    body = body + mp.hiss(len(body), rng, mp.HISS)
    click = mp.mic_click(rng)
    return np.concatenate([click, body, mp.squelch_tail(rng), np.zeros(int(0.05 * SR))]), len(click) + lead


def dry(voice):
    return mp.pad(mp.normalize(mp.trim(voice), 0.8), 0.05, 0.05)


def fades(x, ms=2):
    x = x.copy()
    n = min(int(ms / 1000 * SR), len(x) // 2)
    x[:n] *= np.linspace(0, 1, n)
    x[len(x) - n:] *= np.linspace(1, 0, n)
    return x


def distant(x):
    """Someone hollering a long way off: muffled, thin, with a little echo off the trees."""
    x = mp.band(x, 300, 1800, 2)
    out = x.copy()
    for delay, gain in [(0.045, 0.35), (0.11, 0.2), (0.19, 0.1)]:
        d = int(delay * SR)
        out[d:] += x[:-d] * gain
    return out


_on_air = {}


def on_air(cid):
    """A source take as it sounded over the radio, untrimmed so the word times still line up: (clip, voice offset)."""
    if cid not in _on_air:
        _on_air[cid] = transmit(take(cid), rng_for("source " + cid))
    return _on_air[cid]


ECHO_PITCH = [(0.66, 0.84), (1.2, 1.45)]   # each word lands low or high, never near its own pitch
ECHO_STUTTER = 0.22                          # chance a word catches and repeats its start
ECHO_RING_MIX = 0.45                         # ring modulation: the metallic buzz under every word
ECHO_GHOST_DB = -7                           # an octave-and-a-bit down copy, grainy, under the voice
ECHO_CRUSH_MIX = 0.35                        # bit-crushed, sample-held copy blended in


def tape(x, factor):
    """Played faster (factor > 1: higher, shorter) or slower, like a tape at the wrong speed."""
    n = max(2, int(len(x) / factor))
    return np.interp(np.linspace(0, len(x) - 1, n), np.arange(len(x)), x)


def grain_shift(x, factor, grain=0.04):
    """Pitch-shifted by factor without changing length: overlapping grains, each played at the new speed."""
    g = int(grain * SR)
    hop = g // 2
    win = np.hanning(g)
    out = np.zeros(len(x) + g)
    for at in range(0, len(x) - g, hop):
        piece = tape(x[at:at + int(g * factor) + 1], factor)[:g]
        if len(piece) < g:
            piece = np.pad(piece, (0, g - len(piece)))
        out[at:at + g] += piece * win
    return out[:len(x)]


def echo_voice(cut, bounds, rng):
    """The Echo's way of saying it: every word at its own wrong pitch and speed, now and then catching on itself,
    then ring-modulated, doubled far below and bit-crushed, so it's plainly not a person on the radio.
    bounds: sample positions in cut between words."""
    edges = [0] + [b for b in bounds if 0 < b < len(cut)] + [len(cut)]
    words = []
    for a, b in zip(edges[:-1], edges[1:]):
        w = cut[a:b]
        if len(w) < int(0.03 * SR):
            words.append(w)
            continue
        lo, hi = ECHO_PITCH[rng.integers(len(ECHO_PITCH))]
        w = fades(tape(w, rng.uniform(lo, hi)), 3)
        if rng.random() < ECHO_STUTTER and len(w) > int(0.2 * SR):
            catch = fades(w[:int(rng.uniform(0.06, 0.11) * SR)], 2)
            w = np.concatenate([catch, catch, w])
        words.append(w * 10 ** (rng.uniform(-3, 3) / 20))
    x = np.concatenate(words)
    t = np.arange(len(x)) / SR
    ring = np.sin(2 * np.pi * rng.uniform(38, 72) * t)
    x = x * (1 - ECHO_RING_MIX) + x * ring * ECHO_RING_MIX
    x = x + grain_shift(x, 0.55) * 10 ** (ECHO_GHOST_DB / 20)
    held = np.repeat(x[::4], 4)[:len(x)]
    crushed = np.round(held * 24) / 24
    x = x * (1 - ECHO_CRUSH_MIX) + crushed * ECHO_CRUSH_MIX
    return mp.band(x, 180, 4200, 2)


def quiet_bounds(x, floor=0.12, min_gap=0.16):
    """Sample positions of the dips between words, found from the loudness alone (for takes with no word times)."""
    env = envelope(x)
    quiet = env < floor * env.max()
    bounds, i = [], 0
    while i < len(quiet):
        if quiet[i]:
            j = i
            while j < len(quiet) and quiet[j]:
                j += 1
            mid = (i + j) // 2
            if (not bounds or mid - bounds[-1] > min_gap * SR) and 0 < i and j < len(quiet):
                bounds.append(mid)
            i = j
        else:
            i += 1
    return bounds


def word_bounds(cid, a, b, offset):
    """Sample positions, in a cut taken from on_air(cid) between a and b seconds, halfway between its words."""
    words = [w for w in spoken_words(cid) if w[2] >= a - 0.05 and w[3] <= b + 0.05]
    return [int(((words[i][3] + words[i + 1][2]) / 2 - a) * SR) for i in range(len(words) - 1)]


def build_fake(fid, pieces, report):
    rng = rng_for(fid)
    slow_at = len(pieces) // 2
    out = [mp.mic_click(rng)]
    for k, (text, cid) in enumerate(pieces):
        a, b = locate(text, cid)
        clip, offset = on_air(cid)
        cut = clip[offset + int(a * SR): offset + int(b * SR)].copy()
        if k == slow_at:
            cut = mp.slow_tape(cut, SLOW_TAPE)
        cut = echo_voice(cut, word_bounds(cid, a, b, offset) if k != slow_at else [], rng)
        cut = fades(cut) * 10 ** (PIECE_GAINS_DB[k % len(PIECE_GAINS_DB)] / 20)
        out += [cut] + ([np.zeros(int(PIECE_GAP * SR))] if k < len(pieces) - 1 else [])
        report.append(f"  {fid} {k + 1}: {cid} {a:6.2f}-{b:6.2f}  \"{text}\"")
    body = np.concatenate(out)
    # the channel's hiss runs under the whole thing, joins and all
    return mp.normalize(body + mp.hiss(len(body), rng, mp.HISS), 0.85)


def dale_far_off(report):
    """XH1: Dale's pieces from H01, far off and quiet, no radio of their own. [(piece audio, text)]."""
    pieces = []
    for text, cid in fake_pieces(script_lines()["XH1"]):
        a, b = locate(text, cid)
        pieces.append((fades(distant(take(cid)[int(a * SR):int(b * SR)]), 5), text))
        report.append(f"  XH1: {cid} {a:6.2f}-{b:6.2f}  \"{text}\"")
    return pieces


def build_w04_with_dale(report):
    """W04 with XH1 in its pauses, as if Walt's mic picks Dale up; and the Dale layer alone.

    Walt's longest pauses are stretched to fit Dale's pieces, so he stops, Dale is heard far off, and Walt goes on."""
    words = spoken_words("W04")
    pieces = dale_far_off(report)
    gaps = sorted(((words[i + 1][2] - words[i][3], words[i][3]) for i in range(len(words) - 1)), reverse=True)
    gaps = sorted(gaps[:len(pieces)], key=lambda g: g[1])
    voice = mp.radio_voice(take("W04"), clean=False)
    speech_rms = np.sqrt(np.mean(voice[envelope(voice) > 0.05] ** 2))
    parts, placed, done, shift = [], [], 0, 0
    for (piece, text), (length, t) in zip(pieces, gaps):
        split = int((t + min(0.05, length / 2)) * SR)  # just after Walt's word ends
        extra = max(0, len(piece) + int(0.35 * SR) - int(length * SR))
        piece = piece / (np.sqrt(np.mean(piece[envelope(piece) > 0.02 * np.abs(piece).max()] ** 2)) + 1e-9)
        placed.append((int((t + 0.1) * SR) + shift, piece * speech_rms * 10 ** (-13 / 20)))
        parts += [voice[done:split], np.zeros(extra)]
        report.append(f"  W04: Walt's pause after {t:.2f} s gets {extra / SR:.2f} s longer for Dale's \"{text}\"")
        done, shift = split, shift + extra
    parts.append(voice[done:])
    walt = np.concatenate(parts)
    layer = np.zeros(len(walt) + int(2 * SR))
    for at, piece in placed:
        layer[at:at + len(piece)] += piece
    layer = mp.band(layer, 250, 3400)  # it reaches us through Walt's radio
    mixed = mp.trim(np.concatenate([walt, np.zeros(len(layer) - len(walt))]) + layer, margin=0.05)
    rng = rng_for("W04")
    lead = int(0.12 * SR)
    body = np.concatenate([np.zeros(lead), mixed, np.zeros(int(0.08 * SR))])
    body = body + mp.hiss(len(body), rng, mp.HISS)
    w04 = np.concatenate([mp.mic_click(rng), body, mp.squelch_tail(rng), np.zeros(int(0.05 * SR))])
    alone = [np.zeros(int(0.1 * SR))]
    for piece, _ in pieces:
        alone += [piece * 0.25 / (np.abs(piece).max() + 1e-9), np.zeros(int(PIECE_GAP * SR))]
    return w04, np.concatenate(alone)


def build_hallucination(nid):
    rng = rng_for(nid)
    if nid == "N01":  # a click, then an open channel, nobody there
        n = int(3.5 * SR)
        return np.concatenate([mp.mic_click(rng), mp.hiss(n, rng, mp.HISS) * mp.breathing(n, 0.35),
                               mp.squelch_tail(rng)])
    if nid == "N02":  # people talking far away under the static: cast lines reversed and muffled
        n = int(5.5 * SR)
        murmur = np.zeros(n)
        for k, cid in enumerate(["D02", "W01", "F01", "D08"]):
            voice = mp.trim(take(cid))[::-1]
            seg = voice[int(0.5 * SR):int(0.5 * SR) + n]
            at = int(k * 0.6 * SR)
            seg = mp.band(seg, 150, 700, 2)[: n - at]
            murmur[at:at + len(seg)] += seg / (np.std(seg) + 1e-9) * [1.0, 0.7, 0.8, 0.5][k]
        murmur = mp.band(murmur, 250, 3400) / (np.std(murmur) + 1e-9) * 0.02
        ramp = np.minimum(1, np.minimum(np.arange(n), n - np.arange(n)) / (0.8 * SR))
        body = murmur * ramp + mp.hiss(n, rng, mp.HISS_BREAKING_UP)
        return np.concatenate([mp.mic_click(rng), body, mp.squelch_tail(rng)])
    if nid == "N04":  # Mom's "Sprout?" once, very quietly, out of nowhere
        a, b = locate("Sprout?", "F01")
        clip, offset = on_air("F01")
        sprout = fades(clip[offset + int(a * SR): offset + int(b * SR)], 10) * 10 ** (-14 / 20)
        before, after = int(0.9 * SR), int(1.2 * SR)
        body = np.concatenate([np.zeros(before), sprout, np.zeros(after)])
        bed = mp.hiss(len(body), rng, mp.HISS)
        ramp = np.minimum(1, np.minimum(np.arange(len(body)), len(body) - np.arange(len(body))) / (0.4 * SR))
        return body + bed * ramp
    raise ValueError(nid)


# ---------------------------------------------------------------- putting it together

def main():
    ap = argparse.ArgumentParser(description="Build the radio clips from the ElevenLabs takes.")
    ap.add_argument("ids", nargs="*", help="only build these, e.g. XM1 W04 (default: everything)")
    args = ap.parse_args()

    rows = script_lines()
    with open(os.path.join(TAKES, "takes.json")) as f:
        takes = json.load(f)["takes"]
    missing = [i for i in takes if not os.path.exists(os.path.join(TAKES, i + ".mp3"))]
    if missing:
        sys.exit(f"Missing takes: {' '.join(missing)}")
    fakes = [i for i in rows if i.startswith("X")]
    halluc = [i for i in rows if i.startswith("N") and i != "N03"]
    everything = list(takes) + fakes + halluc
    todo = args.ids or everything
    unknown = [i for i in todo if i not in everything]
    if unknown:
        sys.exit(f"Not a line with audio: {' '.join(unknown)}")

    os.makedirs(OUT, exist_ok=True)
    report = []
    w04 = None
    for cid in todo:
        if cid in ("W04", "XH1"):
            if w04 is None:
                w04 = build_w04_with_dale(report)
            clip = w04[0] if cid == "W04" else w04[1]
        elif cid in takes:
            voice = takes[cid]["voice"]
            if voice == "You" or cid == "H01":
                clip = dry(take(cid))
            else:
                clip = transmit(mp.trim(take(cid)), rng_for(cid))[0]
        elif cid in fakes:
            clip = build_fake(cid, fake_pieces(rows[cid]), report)
        else:
            clip = build_hallucination(cid)
        mp.write_wav(os.path.join(OUT, cid + ".wav"), clip)
        print(f"{cid}.wav  {len(clip) / SR:5.1f} s")
    if report:
        print("Cuts (seconds into each source take):")
        print("\n".join(report))


if __name__ == "__main__":
    main()
