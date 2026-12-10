"""測試用的後端：不載入任何模型，用音調代替說話（每個字一個短音）。

用途：在沒有顯示卡、還沒下載模型時，先把伺服器、金鑰、用戶端、自我檢查從頭到尾接通。
支援「設計聲音」（描述的雜湊值決定音高）和「照註冊的聲音念」（用參考音的平均音高），結果只由種子和文字決定。
"""
from __future__ import annotations

import hashlib
from typing import Any, Dict, List

import numpy as np

from .base import SpeechJob, SpeechResult, TTSBackend


def _tones(text: str, base_hz: float, seed: int, sr: int, speed: float = 1.0) -> np.ndarray:
    rng = np.random.default_rng(seed)
    chars = [c for c in text if not c.isspace()]
    out: List[np.ndarray] = [np.zeros(int(0.15 * sr), np.float32)]
    for c in chars:
        if c in "、，,":
            out.append(np.zeros(int(0.18 * sr / speed), np.float32))
            continue
        if c in "。．.！!？?…":
            out.append(np.zeros(int(0.30 * sr / speed), np.float32))
            continue
        n = int((0.11 + 0.03 * rng.random()) * sr / speed)
        t = np.arange(n) / sr
        hz = base_hz * (1.0 + 0.25 * ((ord(c) % 7) - 3) / 3.0)
        env = np.minimum(1.0, np.minimum(t / 0.01, (n / sr - t) / 0.02))
        out.append((0.25 * np.sin(2 * np.pi * hz * t) * env).astype(np.float32))
    out.append(np.zeros(int(0.15 * sr), np.float32))
    return np.concatenate(out)


class ToneBackend(TTSBackend):
    model_id = "tone-test"
    task_types = ["Base", "VoiceDesign", "CustomVoice"]
    capabilities = ["instructions", "seed", "speed", "voices.upload", "voices.design"]
    languages = ["Japanese", "English", "Chinese"]
    sample_rate = 24000
    license = "（測試用，不是模型）"
    source = "voicelab_server/backends/tone.py"
    deterministic = True
    default_voice = "tone-a"
    gen_param_keys = ["temperature", "top_p", "top_k"]

    def builtin_voices(self) -> List[str]:
        return ["tone-a", "tone-b"]

    @staticmethod
    def _hz_from(s: str) -> float:
        h = int(hashlib.sha256(s.encode("utf-8")).hexdigest()[:8], 16)
        return 180.0 + (h % 120)

    def synthesize(self, job: SpeechJob) -> SpeechResult:
        if job.task_type == "VoiceDesign":
            hz = self._hz_from(job.instructions)
        elif job.task_type == "Base":
            ref = job.voice_sample if job.voice_sample is not None else job.ref_audio
            hz = 150.0 + float(np.abs(ref).mean() * 1000) % 150 if ref is not None else 200.0
        else:
            hz = 200.0 if job.voice in (None, "tone-a") else 260.0
        wav = _tones(job.text, hz, job.seed, self.sample_rate, job.speed)
        return SpeechResult(wav=wav, sample_rate=self.sample_rate, task_type=job.task_type, seed=job.seed,
                            model=f"{self.model_id}@0")

    def design(self, description: str, ref_text: str, language: str, seed: int,
               gen_params: Dict[str, Any]) -> SpeechResult:
        wav = _tones(ref_text, self._hz_from(description), seed, self.sample_rate)
        return SpeechResult(wav=wav, sample_rate=self.sample_rate, task_type="VoiceDesign", seed=seed,
                            model=f"{self.model_id}@0")
