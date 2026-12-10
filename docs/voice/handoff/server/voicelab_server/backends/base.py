"""後端的介面。每個後端是一個類別；伺服器用「模組:類別」的字串載入（見 backends/__init__.py）。"""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any, Dict, List, Optional

import numpy as np

LANG_ALIASES = {
    "ja": "Japanese", "jp": "Japanese", "japanese": "Japanese",
    "en": "English", "english": "English",
    "zh": "Chinese", "chinese": "Chinese",
    "ko": "Korean", "korean": "Korean",
    "de": "German", "fr": "French", "ru": "Russian", "pt": "Portuguese", "es": "Spanish", "it": "Italian",
    "auto": "Auto", "": "Auto",
}


def canonical_language(lang: Optional[str]) -> str:
    if lang is None:
        return "Auto"
    return LANG_ALIASES.get(str(lang).strip().lower(), str(lang).strip())


@dataclass
class SpeechJob:
    """伺服器整理好、交給後端的一個請求。"""
    text: str
    language: str                       # 已經轉成 "Japanese" 這種寫法
    task_type: str                      # Base | VoiceDesign | CustomVoice
    seed: int
    voice: Optional[str] = None         # 註冊的或內建的聲音名
    voice_sample: Optional[np.ndarray] = None   # 註冊的聲音的參考音（Base 用）
    voice_sample_rate: int = 0
    voice_ref_text: str = ""
    ref_audio: Optional[np.ndarray] = None      # 臨時的參考音（data URI 解出來的）
    ref_audio_rate: int = 0
    ref_text: str = ""
    x_vector_only_mode: bool = False
    instructions: str = ""
    speed: float = 1.0
    max_new_tokens: Optional[int] = None
    gen_params: Dict[str, Any] = field(default_factory=dict)


@dataclass
class SpeechResult:
    wav: np.ndarray            # float32 mono, -1..1
    sample_rate: int
    task_type: str
    seed: int
    model: str                 # 模型的代號和版本
    ignored: List[str] = field(default_factory=list)


class TTSBackend:
    """語音合成後端。子類別要填 model_id 並實作 load()、synthesize()。"""

    model_id: str = "tts"
    task_types: List[str] = ["Base"]
    capabilities: List[str] = []        # instructions, seed, voices.upload, voices.design, speed
    languages: List[str] = ["Japanese"]
    sample_rate: int = 24000
    license: str = ""
    source: str = ""
    deterministic: Any = "unknown"
    default_voice: Optional[str] = None
    gen_param_keys: List[str] = []     # extra_params 允許的鍵

    def __init__(self, **options):
        self.options = options
        self._loaded = False

    # --- 生命週期 ---
    def load(self) -> None:
        self._loaded = True

    def loaded(self) -> bool:
        return self._loaded

    # --- 聲音 ---
    def builtin_voices(self) -> List[str]:
        return []

    def forget_voice(self, name: str) -> None:
        """註冊的聲音被刪除或覆蓋時呼叫（清掉後端自己的快取）。"""

    # --- 生成 ---
    def synthesize(self, job: SpeechJob) -> SpeechResult:
        raise NotImplementedError

    def design(self, description: str, ref_text: str, language: str, seed: int,
               gen_params: Dict[str, Any]) -> SpeechResult:
        raise NotImplementedError

    # --- 狀態 ---
    def info(self) -> dict:
        return {
            "id": self.model_id, "task_types": list(self.task_types), "loaded": self.loaded(),
            "sample_rate": self.sample_rate, "languages": list(self.languages),
            "capabilities": list(self.capabilities), "license": self.license, "source": self.source,
            "revision": self.options.get("revision", ""),
        }

    def gpu_info(self) -> Optional[dict]:
        return None


class ASRBackend:
    model_id: str = "asr"
    license: str = ""
    source: str = ""

    def __init__(self, **options):
        self.options = options
        self._loaded = False

    def load(self) -> None:
        self._loaded = True

    def loaded(self) -> bool:
        return self._loaded

    def transcribe(self, data: bytes, language: Optional[str], temperature: float) -> dict:
        """回傳 {"text", "language", "duration", "segments": [...]}。data 是上傳的檔案內容。"""
        raise NotImplementedError

    def info(self) -> dict:
        return {"id": self.model_id, "loaded": self.loaded(), "license": self.license, "source": self.source}
