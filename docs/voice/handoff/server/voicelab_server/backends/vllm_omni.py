"""把請求轉給 vLLM-Omni 的後端（「閘道」用法）：voicelab-server 放在前面檢查金鑰、補齊約定的擴充，
後面接 vLLM-Omni 的兩個服務（VoiceDesign 一個、Base 一個；vLLM-Omni 一個服務只跑一個模型）。

【沒有實測真的 vLLM-Omni】寫這個檔的那台電腦不能跑大模型；欄位照 vLLM-Omni 的 Speech API 文件
（docs.vllm.ai/projects/vllm-omni，2026-11／12 的版本）寫，並用 mock-server 裡「假的 vLLM-Omni」測過接線。
真的那一個的回應若不一樣，以實際結果為準，改這個檔。

設定（--backend-opt key=value）：
  design_url        VoiceDesign 服務，例 http://127.0.0.1:8091（給空字串就沒有設計聲音）
  base_url          Base 服務，例 http://127.0.0.1:8092
  design_model      送給 VoiceDesign 服務的 model 欄位（不給就不送，用那個服務的預設）
  base_model        送給 Base 服務的 model 欄位
  upstream_key_env  vLLM 若用 --api-key 啟動，金鑰放在這個環境變數（預設不送）
  timeout           每個上游請求的秒數（預設 300）
  upstream_wait     啟動時等上游起來的秒數（預設 900；vLLM 載入要一段時間）
  model_id          這個後端對外的名字（預設 qwen3-tts）
  send_task_type    true（預設）| false：上游不是 Qwen3-TTS（例：Fun-CosyVoice3）時可能要關掉
  send_ref_audio    false（預設：先把參考音註冊到上游，之後用 voice 名字）| true：每次都把參考音放在 ref_audio 送
                    （上游不支援 /v1/audio/voices 時用；註冊失敗也會自動改用這個方式）

例：同一個閘道接 Qwen3-TTS（兩個服務）和 Fun-CosyVoice3（一個服務）
  --backend vllm_omni --backend vllm_omni \
  --backend-opt 0:design_url=http://127.0.0.1:8091 --backend-opt 0:base_url=http://127.0.0.1:8092 \
  --backend-opt 1:model_id=cosyvoice3 --backend-opt 1:design_url= --backend-opt 1:base_url=http://127.0.0.1:8094 \
  --backend-opt 1:send_task_type=false
"""
from __future__ import annotations

import base64
import hashlib
import io
import json
import os
import time
import urllib.error
import urllib.request
import uuid
from typing import Any, Dict, Optional, Tuple

import numpy as np

from ..audio import decode, encode
from ..errors import ApiError, bad_request
from .base import ASRBackend, SpeechJob, SpeechResult, TTSBackend


def _req(url: str, method: str = "GET", body: Optional[bytes] = None, ctype: Optional[str] = None,
         key: Optional[str] = None, timeout: float = 300.0) -> Tuple[int, dict, bytes]:
    h = {"User-Agent": "voicelab-gateway/0.1"}
    if ctype:
        h["Content-Type"] = ctype
    if key:
        h["Authorization"] = "Bearer " + key
    r = urllib.request.Request(url, data=body, method=method, headers=h)
    try:
        with urllib.request.urlopen(r, timeout=timeout) as resp:
            return resp.status, {k.lower(): v for k, v in resp.headers.items()}, resp.read()
    except urllib.error.HTTPError as e:
        return e.code, {k.lower(): v for k, v in (e.headers or {}).items()}, (e.read() if e.fp else b"")
    except (urllib.error.URLError, TimeoutError, ConnectionError, OSError) as e:
        raise ApiError(503, f"upstream not reachable: {type(e).__name__}", code="upstream_unavailable",
                       retry_after=10) from None


def _multipart(fields: Dict[str, str], files: Dict[str, Tuple[str, bytes, str]]) -> Tuple[bytes, str]:
    b = "----voicelab" + uuid.uuid4().hex
    out = io.BytesIO()
    for k, v in fields.items():
        out.write(f"--{b}\r\nContent-Disposition: form-data; name=\"{k}\"\r\n\r\n".encode() + str(v).encode() + b"\r\n")
    for k, (fn, data, ct) in files.items():
        out.write(f"--{b}\r\nContent-Disposition: form-data; name=\"{k}\"; filename=\"{fn}\"\r\nContent-Type: {ct}\r\n\r\n".encode())
        out.write(data + b"\r\n")
    out.write(f"--{b}--\r\n".encode())
    return out.getvalue(), f"multipart/form-data; boundary={b}"


def _upstream_error(st: int, body: bytes, where: str) -> ApiError:
    msg = body[:300].decode("utf-8", "replace")
    try:
        msg = json.loads(body.decode("utf-8")).get("error", {}).get("message", msg)
    except Exception:  # noqa: BLE001
        pass
    if st in (400, 404, 422):
        return ApiError(400, f"{where}: {msg}", code="upstream_rejected")
    return ApiError(503 if st in (502, 503) else 500, f"{where} HTTP {st}: {msg}", code="upstream_error",
                    retry_after=5 if st in (429, 502, 503) else None)


class VllmOmniBackend(TTSBackend):
    model_id = "qwen3-tts"
    task_types = ["Base", "VoiceDesign"]
    capabilities = ["instructions", "seed", "voices.upload", "voices.design"]
    languages = ["Japanese", "Chinese", "English", "Korean", "German", "French", "Russian", "Portuguese",
                 "Spanish", "Italian"]
    sample_rate = 24000
    license = "（看上游的模型：Qwen3-TTS 是 Apache-2.0）"
    source = "vLLM-Omni（https://github.com/vllm-project/vllm-omni）"
    gen_param_keys = ["temperature", "top_p", "top_k", "repetition_penalty", "max_new_tokens"]

    def __init__(self, **options):
        super().__init__(**options)
        self.model_id = options.get("model_id", "qwen3-tts")
        self.design_url = str(options.get("design_url", "http://127.0.0.1:8091")).rstrip("/")
        self.base_url = str(options.get("base_url", "http://127.0.0.1:8092")).rstrip("/")
        self.design_model = options.get("design_model") or None
        self.base_model = options.get("base_model") or None
        env = options.get("upstream_key_env") or ""
        self.key = os.environ.get(env, "").strip() or None if env else None
        self.timeout = float(options.get("timeout", 300))
        self.wait = float(options.get("upstream_wait", 900))
        self.send_task_type = str(options.get("send_task_type", True)).lower() not in ("false", "0", "no")
        self.send_ref_audio = str(options.get("send_ref_audio", False)).lower() in ("true", "1", "yes")
        self._uploaded: Dict[str, str] = {}
        self._upload_broken = False
        if not self.design_url:
            self.task_types = ["Base"]
            self.capabilities = ["seed", "voices.upload"]

    def load(self) -> None:
        deadline = time.monotonic() + self.wait
        urls = [self.base_url] + ([self.design_url] if self.design_url else [])
        for u in urls:
            while True:
                try:
                    st, _, _ = _req(u + "/health", timeout=10, key=self.key)
                    if st == 200:
                        break
                except ApiError:
                    pass
                if time.monotonic() > deadline:
                    raise RuntimeError(f"upstream {u} did not become healthy within {self.wait:.0f}s")
                time.sleep(5)
        self.options["revision"] = f"design={self.design_url} base={self.base_url}"
        self._loaded = True

    def forget_voice(self, name: str) -> None:
        self._uploaded.pop(name, None)

    def _speech(self, url: str, body: Dict[str, Any]) -> Tuple[np.ndarray, int, dict]:
        st, hd, data = _req(url + "/v1/audio/speech", "POST", json.dumps(body, ensure_ascii=False).encode("utf-8"),
                            "application/json", self.key, self.timeout)
        if st != 200:
            raise _upstream_error(st, data, "vllm-omni speech")
        wav, sr = decode(data)
        return wav, sr, hd

    def _ensure_uploaded(self, job: SpeechJob) -> None:
        wav_bytes, _ = encode(job.voice_sample, job.voice_sample_rate, "wav")
        digest = hashlib.sha256(wav_bytes + job.voice_ref_text.encode("utf-8")).hexdigest()
        if self._uploaded.get(job.voice) == digest:
            return
        _req(self.base_url + f"/v1/audio/voices/{job.voice}", "DELETE", key=self.key, timeout=30)
        fields = {"name": job.voice, "consent": "synthetic:voice-design"}
        if job.voice_ref_text:
            fields["ref_text"] = job.voice_ref_text
        body, ct = _multipart(fields, {"audio_sample": ("reference.wav", wav_bytes, "audio/wav")})
        st, _, data = _req(self.base_url + "/v1/audio/voices", "POST", body, ct, self.key, 60)
        if st not in (200, 201):
            raise _upstream_error(st, data, "vllm-omni voice upload")
        self._uploaded[job.voice] = digest

    def synthesize(self, job: SpeechJob) -> SpeechResult:
        body: Dict[str, Any] = {"input": job.text, "language": job.language or "Auto", "seed": job.seed,
                                "response_format": "wav"}
        body.update({k: v for k, v in job.gen_params.items() if k in self.gen_param_keys})
        if job.max_new_tokens:
            body["max_new_tokens"] = job.max_new_tokens
        ignored = []
        if job.speed != 1.0:
            body["speed"] = job.speed
        if job.task_type == "VoiceDesign":
            if not self.design_url:
                raise bad_request("no VoiceDesign upstream configured", param="task_type", code="unsupported_task_type")
            body.update(task_type="VoiceDesign", instructions=job.instructions)
            if self.design_model:
                body["model"] = self.design_model
            wav, sr, hd = self._speech(self.design_url, body)
            model = f"vllm-omni:{self.design_model or 'VoiceDesign'}"
        else:
            if self.send_task_type:
                body["task_type"] = "Base"
            if job.instructions:
                body["instructions"] = job.instructions   # Base 吃不吃要實測；上游不理會也不會錯
            if self.base_model:
                body["model"] = self.base_model
            ref, ref_rate, ref_text = job.ref_audio, job.ref_audio_rate, job.ref_text
            if ref is None and not (self.send_ref_audio or self._upload_broken):
                try:
                    self._ensure_uploaded(job)
                    body["voice"] = job.voice
                except ApiError as e:
                    if e.status != 400:
                        raise
                    self._upload_broken = True   # 上游不收註冊：之後都改用 ref_audio
            if "voice" not in body:
                if ref is None:
                    ref, ref_rate, ref_text = job.voice_sample, job.voice_sample_rate, job.voice_ref_text
                wav_bytes, _ = encode(ref, ref_rate, "wav")
                body["ref_audio"] = "data:audio/wav;base64," + base64.b64encode(wav_bytes).decode("ascii")
                if ref_text:
                    body["ref_text"] = ref_text
                if job.x_vector_only_mode or not ref_text:
                    body["x_vector_only_mode"] = True
            wav, sr, hd = self._speech(self.base_url, body)
            model = f"vllm-omni:{self.base_model or 'Base'}"
        return SpeechResult(wav=wav, sample_rate=sr, task_type=job.task_type, seed=job.seed, model=model,
                            ignored=ignored)

    def design(self, description: str, ref_text: str, language: str, seed: int,
               gen_params: Dict[str, Any]) -> SpeechResult:
        if not self.design_url:
            raise bad_request("no VoiceDesign upstream configured", code="design_not_supported")
        body = {"input": ref_text, "task_type": "VoiceDesign", "instructions": description,
                "language": language or "Auto", "seed": seed, "response_format": "wav"}
        body.update({k: v for k, v in gen_params.items() if k in self.gen_param_keys})
        if self.design_model:
            body["model"] = self.design_model
        wav, sr, _ = self._speech(self.design_url, body)
        return SpeechResult(wav=wav, sample_rate=sr, task_type="VoiceDesign", seed=seed,
                            model=f"vllm-omni:{self.design_model or 'VoiceDesign'}")


class OpenAIASRBackend(ASRBackend):
    """把 /v1/audio/transcriptions 轉給另一個 OpenAI 相容的語音辨識服務（vLLM 的 Whisper、Speaches…）。"""
    model_id = "asr-upstream"

    def __init__(self, **options):
        super().__init__(**options)
        self.url = str(options.get("url", "http://127.0.0.1:8093")).rstrip("/")
        self.model = options.get("model") or None
        env = options.get("upstream_key_env") or ""
        self.key = os.environ.get(env, "").strip() or None if env else None
        self.model_id = options.get("model_id", self.model or "asr-upstream")
        self.source = self.url

    def transcribe(self, data: bytes, language: Optional[str], temperature: float) -> dict:
        fields = {"response_format": "json", "temperature": str(temperature)}
        if language:
            fields["language"] = language
        if self.model:
            fields["model"] = self.model
        body, ct = _multipart(fields, {"file": ("audio.wav", data, "audio/wav")})
        st, _, resp = _req(self.url + "/v1/audio/transcriptions", "POST", body, ct, self.key, 300)
        if st != 200:
            raise _upstream_error(st, resp, "asr upstream")
        d = json.loads(resp.decode("utf-8"))
        return {"text": d.get("text", ""), "language": language, "duration": None, "segments": d.get("segments", [])}
