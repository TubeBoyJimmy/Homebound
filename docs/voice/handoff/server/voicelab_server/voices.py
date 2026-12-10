"""註冊的聲音：<data_dir>/voices/<name>/sample.wav ＋ meta.json。重開伺服器會自動讀回來。"""
from __future__ import annotations

import json
import re
import shutil
import threading
import time
from dataclasses import asdict, dataclass, field
from pathlib import Path
from typing import Dict, List, Optional

import numpy as np
import soundfile as sf

from .errors import ApiError, bad_request, not_found

NAME_RE = re.compile(r"^[A-Za-z0-9_-]{1,64}$")


@dataclass
class VoiceRecord:
    name: str
    consent: str
    created_at: int
    ref_text: str = ""
    speaker_description: str = ""
    source: str = "uploaded"           # uploaded | designed
    design: Optional[dict] = None      # {"description", "seed", "model", "language"}
    sample_rate: int = 0
    duration_seconds: float = 0.0
    file_size: int = 0
    mime_type: str = "audio/wav"
    extra: dict = field(default_factory=dict)

    def public(self) -> dict:
        d = asdict(self)
        d.pop("extra", None)
        return d


class VoiceStore:
    def __init__(self, root: Path):
        self.root = Path(root)
        self.root.mkdir(parents=True, exist_ok=True)
        self._lock = threading.Lock()
        self._voices: Dict[str, VoiceRecord] = {}
        for meta in sorted(self.root.glob("*/meta.json")):
            try:
                d = json.loads(meta.read_text(encoding="utf-8"))
                self._voices[d["name"]] = VoiceRecord(**d)
            except Exception:  # noqa: BLE001 - 壞掉的就略過
                continue

    @staticmethod
    def check_name(name: str) -> None:
        if not NAME_RE.match(name or ""):
            raise bad_request("name must be 1-64 characters of A-Z a-z 0-9 _ -", param="name", code="invalid_name")

    def names(self) -> List[str]:
        with self._lock:
            return sorted(self._voices)

    def all(self) -> List[VoiceRecord]:
        with self._lock:
            return [self._voices[n] for n in sorted(self._voices)]

    def get(self, name: str) -> Optional[VoiceRecord]:
        with self._lock:
            return self._voices.get(name)

    def require(self, name: str) -> VoiceRecord:
        v = self.get(name)
        if v is None:
            raise not_found(f"voice '{name}' not found", param="voice", code="voice_not_found")
        return v

    def sample_path(self, name: str) -> Path:
        return self.root / name / "sample.wav"

    def load_sample(self, name: str):
        wav, sr = sf.read(self.sample_path(name), dtype="float32", always_2d=False)
        if wav.ndim > 1:
            wav = wav.mean(axis=-1)
        return wav.astype(np.float32), int(sr)

    def save(self, rec: VoiceRecord, wav: np.ndarray, sr: int, overwrite: bool) -> VoiceRecord:
        self.check_name(rec.name)
        with self._lock:
            if rec.name in self._voices and not overwrite:
                raise ApiError(409, f"voice '{rec.name}' already exists (use overwrite)", code="voice_exists", param="name")
            d = self.root / rec.name
            tmp = self.root / (rec.name + ".tmp")
            if tmp.exists():
                shutil.rmtree(tmp)
            tmp.mkdir(parents=True)
            sf.write(tmp / "sample.wav", np.clip(wav, -1, 1), sr, subtype="PCM_16")
            rec.sample_rate = int(sr)
            rec.duration_seconds = round(float(len(wav)) / sr, 3)
            rec.file_size = (tmp / "sample.wav").stat().st_size
            rec.created_at = rec.created_at or int(time.time())
            (tmp / "meta.json").write_text(json.dumps(asdict(rec), ensure_ascii=False, indent=1), encoding="utf-8")
            if d.exists():
                shutil.rmtree(d)
            tmp.rename(d)
            self._voices[rec.name] = rec
            return rec

    def delete(self, name: str) -> None:
        with self._lock:
            if name not in self._voices:
                raise not_found(f"voice '{name}' not found", param="name", code="voice_not_found")
            shutil.rmtree(self.root / name, ignore_errors=True)
            del self._voices[name]
