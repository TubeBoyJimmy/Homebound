"""聲音的編碼、解碼、重新取樣。只用 numpy＋soundfile（scipy 有的話重新取樣用它）。"""
from __future__ import annotations

import base64
import io
from typing import Tuple

import numpy as np
import soundfile as sf

from .errors import bad_request

FORMATS = {
    "wav": "audio/wav",
    "flac": "audio/flac",
    "pcm": "audio/L16",
}


def to_mono_float32(x) -> np.ndarray:
    a = np.asarray(x, dtype=np.float32)
    if a.ndim > 1:
        a = a.mean(axis=-1) if a.shape[-1] <= 8 else a.mean(axis=0)
    a = np.nan_to_num(a, nan=0.0, posinf=0.0, neginf=0.0)
    return a.reshape(-1)


def resample(wav: np.ndarray, sr: int, target: int) -> np.ndarray:
    if target == sr or wav.size == 0:
        return wav
    try:
        from math import gcd

        from scipy.signal import resample_poly  # type: ignore

        g = gcd(int(sr), int(target))
        return resample_poly(wav, target // g, sr // g).astype(np.float32)
    except Exception:  # noqa: BLE001 - scipy 不在就用線性內插
        n = int(round(wav.size * target / sr))
        xs = np.linspace(0, wav.size - 1, n)
        return np.interp(xs, np.arange(wav.size), wav).astype(np.float32)


def encode(wav: np.ndarray, sr: int, fmt: str) -> Tuple[bytes, str]:
    """回傳 (bytes, content-type)。wav/flac 是 16 位元；pcm 是 16 位元小端序、沒有檔頭。"""
    if fmt not in FORMATS:
        raise bad_request(f"response_format '{fmt}' is not supported (supported: {', '.join(FORMATS)})",
                          param="response_format", code="unsupported_format")
    clipped = np.clip(wav, -1.0, 1.0)
    if fmt == "pcm":
        return (clipped * 32767.0).astype("<i2").tobytes(), FORMATS[fmt]
    buf = io.BytesIO()
    sf.write(buf, clipped, sr, format=fmt.upper(), subtype="PCM_16")
    return buf.getvalue(), FORMATS[fmt]


def decode(data: bytes) -> Tuple[np.ndarray, int]:
    try:
        wav, sr = sf.read(io.BytesIO(data), dtype="float32", always_2d=False)
    except Exception as e:  # noqa: BLE001
        raise bad_request(f"cannot decode audio ({type(e).__name__}); use wav or flac", param="audio",
                          code="invalid_audio") from None
    return to_mono_float32(wav), int(sr)


def decode_data_uri(s: str, max_bytes: int) -> Tuple[np.ndarray, int]:
    if not s.startswith("data:"):
        raise bad_request("ref_audio must be a data URI (data:audio/wav;base64,...); URLs are not fetched by this server",
                          param="ref_audio", code="ref_audio_not_data_uri")
    try:
        raw = base64.b64decode(s.split(",", 1)[1], validate=False)
    except Exception:  # noqa: BLE001
        raise bad_request("ref_audio is not valid base64", param="ref_audio", code="invalid_audio") from None
    if len(raw) > max_bytes:
        raise bad_request("ref_audio is too large", param="ref_audio", code="too_large")
    return decode(raw)


def duration(wav: np.ndarray, sr: int) -> float:
    return float(wav.size) / float(sr) if sr else 0.0
