#!/usr/bin/env bash
# 路線 A（Linux 或 WSL2）：vLLM-Omni 跑模型（只聽 127.0.0.1），voicelab-server 當閘道（聽區域網路、檢查金鑰）。
# 【範本，沒有實測】<角括號> 的地方換成實際值；版本、旗標以 vLLM-Omni 官方文件當下的寫法為準。
# 金鑰：export VOICELAB_API_KEY=<隨機長字串>（不要寫進這個檔，也不要提交到版本控制）
set -euo pipefail

MODELS_DIR=<放模型的資料夾>               # 例：用 `hf download <repo> --revision <commit> --local-dir ...` 下載
LAN_IP=<這台機器的區域網路位址>
VOICELAB_DIR=<這個交接包的資料夾>/server

# 1) VoiceDesign 服務（8091）和 Base 服務（8092），只綁本機；顯示記憶體各自設上限，兩個才放得下。
#    （官方範例：vllm serve <model> --deploy-config vllm_omni/deploy/qwen3_tts.yaml --omni --port 8091 --trust-remote-code
#      --stage-overrides '{"0":{"enforce_eager":true},"1":{"enforce_eager":true}}'；顯示記憶體上限的旗標名稱請查官方文件）
vllm serve "$MODELS_DIR/Qwen3-TTS-12Hz-1.7B-VoiceDesign" --omni --host 127.0.0.1 --port 8091 --trust-remote-code \
  <官方建議的其他旗標> &
vllm serve "$MODELS_DIR/Qwen3-TTS-12Hz-1.7B-Base" --omni --host 127.0.0.1 --port 8092 --trust-remote-code \
  <官方建議的其他旗標> &

# 2) 閘道：聽區域網路，所有路徑都要金鑰；等上游起來（最多 900 秒）。
python "$VOICELAB_DIR/run_server.py" --backend vllm_omni \
  --backend-opt design_url=http://127.0.0.1:8091 --backend-opt base_url=http://127.0.0.1:8092 \
  --host "$LAN_IP" --port 8090 --data-dir "$VOICELAB_DIR/voicelab-data"
