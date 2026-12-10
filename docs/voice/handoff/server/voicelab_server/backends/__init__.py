"""後端的載入：用「模組:類別」或內建的簡稱。

內建的簡稱：
  qwen3_tts      Qwen3-TTS（官方 qwen-tts 套件；VoiceDesign＋Base）
  vllm_omni      轉給 vLLM-Omni 的服務（設計聲音和照參考音念是兩個服務）
  tone           測試用的音調（不需要任何模型；用來測接線）
  faster_whisper 語音辨識（faster-whisper）
  openai_asr     轉給另一個 OpenAI 相容的語音辨識服務
"""
from __future__ import annotations

import importlib

BUILTIN = {
    "qwen3_tts": "voicelab_server.backends.qwen3_tts:Qwen3TTSBackend",
    "vllm_omni": "voicelab_server.backends.vllm_omni:VllmOmniBackend",
    "tone": "voicelab_server.backends.tone:ToneBackend",
    "faster_whisper": "voicelab_server.backends.faster_whisper_asr:FasterWhisperBackend",
    "openai_asr": "voicelab_server.backends.vllm_omni:OpenAIASRBackend",
}


def load_class(spec: str):
    spec = BUILTIN.get(spec, spec)
    if ":" not in spec:
        raise ValueError(f"backend spec must be 'module:Class' or one of {sorted(BUILTIN)}: {spec}")
    mod, cls = spec.split(":", 1)
    return getattr(importlib.import_module(mod), cls)
