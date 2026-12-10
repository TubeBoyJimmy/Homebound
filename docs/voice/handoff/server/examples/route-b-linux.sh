#!/usr/bin/env bash
# 路線 B（Linux）：voicelab-server 直接載入官方的 qwen-tts 套件（VoiceDesign＋Base 同一個行程）。【範本，沒有實測】
# 金鑰：export VOICELAB_API_KEY=<隨機長字串>（不要寫進這個檔）
set -euo pipefail
cd "$(dirname "$0")/.."
. .venv/bin/activate
python run_server.py --backend qwen3_tts \
  --backend-opt design_model=<VoiceDesign 模型的資料夾> \
  --backend-opt base_model=<Base 模型的資料夾> \
  --asr faster_whisper --asr-opt model=kotoba-tech/kotoba-whisper-v2.0-faster \
  --host <這台機器的區域網路位址> --port 8090 --data-dir ./voicelab-data
