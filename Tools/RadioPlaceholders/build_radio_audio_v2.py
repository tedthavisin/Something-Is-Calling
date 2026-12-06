#!/usr/bin/env python3
"""Build the v2 placeholder clips in Assets/RadioCalls/AudioV2/ from the ElevenLabs takes in takes_v2/.

RadioScript_v2.md reuses 21 clips from the first script (copied into AudioV2 as they were). The other lines have one
ElevenLabs take each (model eleven_v4, text exactly as in the v2 script, tags included) in takes_v2/<ID>.mp3, listed
with their generation ids in takes_v2/takes.json. takes_v2/D06.mp3 is the first script's D05 take (the same line), so
the fakes can be cut from it.

This uses the radio sound and the fake cutter from build_radio_audio.py, so the clips match the first set:

- Ruth's lines: radio filter, mic click, hiss, squelch tail.
- Player lines: dry (he's in the cab).
- XY1, the player's voice played back by the Echo: performed whole, then sent over the radio like Ruth's lines.
- XD1 to XD6: cut from the takes named in their Pieced-from column, at the Scribe word times in takes_v2/words/<ID>.json.
- N04: Ruth's "Tower Four, Dispatch" from D01, very quiet, off the hour.

    python Tools/RadioPlaceholders/build_radio_audio_v2.py [ID ...]
"""
import argparse
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_radio_audio as bra  # noqa: E402
import make_placeholders as mp  # noqa: E402

bra.SCRIPT = os.path.join(bra.ROOT, "Assets", "RadioCalls", "RadioScript_v2.md")
bra.OUT = os.path.join(bra.ROOT, "Assets", "RadioCalls", "AudioV2")
bra.TAKES = os.path.join(HERE, "takes_v2")
SR = bra.SR


def build_n04():
    rng = bra.rng_for("N04")
    a, b = bra.locate("Tower Four, Dispatch", "D01")
    clip, offset = bra.on_air("D01")
    call = bra.fades(clip[offset + int(a * SR): offset + int(b * SR)], 10) * 10 ** (-14 / 20)
    body = np.concatenate([np.zeros(int(0.9 * SR)), call, np.zeros(int(1.2 * SR))])
    bed = mp.hiss(len(body), rng, mp.HISS)
    ramp = np.minimum(1, np.minimum(np.arange(len(body)), len(body) - np.arange(len(body))) / (0.4 * SR))
    return body + bed * ramp


def main():
    ap = argparse.ArgumentParser(description="Build the v2 radio clips from the ElevenLabs takes.")
    ap.add_argument("ids", nargs="*", help="only build these (default: every take, fake and N04)")
    args = ap.parse_args()

    rows = bra.script_lines()
    with open(os.path.join(bra.TAKES, "takes.json")) as f:
        takes = json.load(f)["takes"]
    missing = [i for i in takes if not os.path.exists(os.path.join(bra.TAKES, i + ".mp3"))]
    if missing:
        sys.exit(f"Missing takes: {' '.join(missing)}")
    fakes = [i for i in rows if i.startswith("X") and i not in takes]
    everything = list(takes) + fakes + ["N04"]
    todo = args.ids or everything
    unknown = [i for i in todo if i not in everything]
    if unknown:
        sys.exit(f"Not a line built here: {' '.join(unknown)}")

    os.makedirs(bra.OUT, exist_ok=True)
    report = []
    for cid in todo:
        if cid == "N04":
            clip = build_n04()
        elif cid in fakes:
            clip = bra.build_fake(cid, bra.fake_pieces(rows[cid]), report)
        elif takes[cid]["voice"] == "You" and cid != "XY1":
            clip = bra.dry(bra.take(cid))
        else:
            clip = bra.transmit(mp.trim(bra.take(cid)), bra.rng_for(cid))[0]
        mp.write_wav(os.path.join(bra.OUT, cid + ".wav"), clip)
        print(f"{cid}.wav  {len(clip) / SR:5.1f} s")
    if report:
        print("Cuts (seconds into each source take):")
        print("\n".join(report))


if __name__ == "__main__":
    main()
