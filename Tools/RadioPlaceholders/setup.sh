#!/bin/sh
# One-time setup for make_placeholders.py (needs an Apple Silicon Mac): a Python venv with mlx-audio, and the
# Qwen3-TTS 1.7B Base voice model (Apache-2.0, about 4.5 GB) from huggingface.co/mlx-community. Add --design to also
# get the VoiceDesign model (another 4.5 GB), which is only needed to recast a voice. Everything stays in this folder
# and is git-ignored.
set -eu
cd "$(dirname "$0")"

[ -d .venv ] || python3 -m venv .venv
.venv/bin/python -m pip install --quiet --upgrade pip
.venv/bin/python -m pip install --quiet -r requirements.txt

MODELS="Qwen3-TTS-12Hz-1.7B-Base-bf16"
if [ "${1:-}" = "--design" ]; then
    MODELS="$MODELS Qwen3-TTS-12Hz-1.7B-VoiceDesign-bf16"
fi
for m in $MODELS; do
    echo "Downloading $m (resumes if interrupted)"
    .venv/bin/python -I -c 'import sys; from huggingface_hub import snapshot_download
snapshot_download("mlx-community/" + sys.argv[1], local_dir="models/" + sys.argv[1])' "$m"
done
echo "Ready. Run: Tools/RadioPlaceholders/.venv/bin/python Tools/RadioPlaceholders/make_placeholders.py"
