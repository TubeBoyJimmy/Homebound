"""語音辨識後端：faster-whisper（MIT）。日文建議 kotoba-tech/kotoba-whisper-v2.0-faster。

設定（--asr-opt key=value）：
  model         模型的 repo id 或資料夾（預設 kotoba-tech/kotoba-whisper-v2.0-faster）
  device        cuda | cpu（預設 cuda）
  compute_type  float16（預設，顯示卡）| int8（CPU）
  beam_size     預設 5
"""
from __future__ import annotations

from math import gcd
from typing import Optional

import numpy as np

from ..audio import decode
from .base import ASRBackend


class FasterWhisperBackend(ASRBackend):
    license = "faster-whisper MIT；kotoba-whisper-v2.0-faster MIT（Hugging Face 的 metadata）"
    source = "https://github.com/SYSTRAN/faster-whisper"

    def __init__(self, **options):
        super().__init__(**options)
        self.model_name = options.get("model", "kotoba-tech/kotoba-whisper-v2.0-faster")
        self.model_id = options.get("model_id", "whisper-ja")
        self.device = options.get("device", "cuda")
        self.compute_type = options.get("compute_type", "float16" if self.device == "cuda" else "int8")
        self.beam = int(options.get("beam_size", 5))

    def load(self) -> None:
        from faster_whisper import WhisperModel

        self.model = WhisperModel(self.model_name, device=self.device, compute_type=self.compute_type)
        self._loaded = True

    def transcribe(self, data: bytes, language: Optional[str], temperature: float) -> dict:
        wav, sr = decode(data)
        if sr != 16000:
            from scipy.signal import resample_poly

            g = gcd(sr, 16000)
            wav = resample_poly(wav, 16000 // g, sr // g).astype(np.float32)
        segs, info = self.model.transcribe(wav, language=(language or "ja"), beam_size=self.beam,
                                           temperature=temperature, condition_on_previous_text=False,
                                           vad_filter=False)
        segs = list(segs)
        return {"text": "".join(s.text for s in segs).strip(), "language": info.language,
                "duration": round(float(info.duration), 3),
                "segments": [{"id": i, "start": round(s.start, 2), "end": round(s.end, 2), "text": s.text,
                              "avg_logprob": round(s.avg_logprob, 3), "no_speech_prob": round(s.no_speech_prob, 3)}
                             for i, s in enumerate(segs)]}
