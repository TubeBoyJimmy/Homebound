"""voicelab-server 的 HTTP 層（FastAPI）。約定見 api-contract.md。

一個行程裡：一個或多個語音合成後端（同一把鎖，一次生成一個）、可選的語音辨識後端、註冊的聲音、
照請求編號暫存的結果（只在記憶體）。記錄只寫中繼資料（不寫台詞、不寫聲音、不寫金鑰）。
"""
from __future__ import annotations

import asyncio
import base64
import hmac
import logging
import logging.handlers
import re
import secrets
import sys
import threading
import time
import uuid
from collections import OrderedDict
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Callable, Dict, List, Optional, Tuple

from fastapi import FastAPI, Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse, Response

from . import API_VERSION, __version__
from .audio import FORMATS, decode, decode_data_uri, duration, encode, resample
from .backends.base import ASRBackend, SpeechJob, TTSBackend, canonical_language
from .errors import ApiError, bad_request, not_found
from .voices import VoiceRecord, VoiceStore

log = logging.getLogger("voicelab")
RID_RE = re.compile(r"^[A-Za-z0-9_.:-]{1,128}$")

KNOWN_SPEECH_FIELDS = {
    "input", "model", "voice", "response_format", "speed", "instructions", "language", "task_type", "seed",
    "sample_rate", "ref_audio", "ref_text", "x_vector_only_mode", "max_new_tokens", "extra_params", "stream",
    # vLLM-Omni 有、這裡接受但不使用的欄位（會列在 x-voicelab-ignored）
    "stream_format", "non_streaming_mode", "initial_codec_chunk_frames", "cache_salt", "return_timestamps",
    # 生成參數的別名（vLLM-Omni 新版文件把 temperature 放在最上層）
    "temperature", "top_p", "top_k", "repetition_penalty",
}
GEN_ALIASES = ("temperature", "top_p", "top_k", "repetition_penalty")


@dataclass
class ServerConfig:
    api_key: Optional[str] = None
    data_dir: Path = Path("./voicelab-data")
    max_input_chars: int = 2000
    max_upload_bytes: int = 10 * 1024 * 1024
    max_asr_bytes: int = 25 * 1024 * 1024
    max_queue: int = 32
    queue_timeout_s: float = 600.0
    generation_timeout_s: float = 300.0
    cache_entries: int = 256
    cache_bytes: int = 128 * 1024 * 1024
    upload_policy: str = "synthetic-only"     # synthetic-only | any
    gpu_info: str = "auto"                    # auto | torch | nvidia-smi | none
    log_to_file: bool = True
    load_in_background: bool = True


class ResponseCache:
    """照請求編號暫存最近成功的回應（只在記憶體）。"""

    def __init__(self, max_entries: int, max_bytes: int):
        self.max_entries, self.max_bytes = max_entries, max_bytes
        self._d: "OrderedDict[Tuple[str, str], Tuple[bytes, str, dict, int]]" = OrderedDict()
        self._bytes = 0
        self._lock = threading.Lock()

    def get(self, kind: str, rid: str):
        with self._lock:
            v = self._d.get((kind, rid))
            if v is not None:
                self._d.move_to_end((kind, rid))
            return v

    def put(self, kind: str, rid: str, body: bytes, media_type: str, headers: dict, status: int = 200):
        if len(body) > self.max_bytes // 4:
            return
        with self._lock:
            old = self._d.pop((kind, rid), None)
            if old:
                self._bytes -= len(old[0])
            self._d[(kind, rid)] = (body, media_type, dict(headers), status)
            self._bytes += len(body)
            while self._d and (len(self._d) > self.max_entries or self._bytes > self.max_bytes):
                _, v = self._d.popitem(last=False)
                self._bytes -= len(v[0])


@dataclass
class State:
    cfg: ServerConfig
    tts: List[TTSBackend]
    asr: Optional[ASRBackend]
    voices: VoiceStore
    cache: ResponseCache
    lock: threading.Lock = field(default_factory=threading.Lock)
    waiting: int = 0
    busy: int = 0
    counter_lock: threading.Lock = field(default_factory=threading.Lock)
    load_error: Optional[str] = None
    loading: bool = True
    executor: ThreadPoolExecutor = None  # type: ignore[assignment]

    def ready(self) -> bool:
        return (not self.loading) and self.load_error is None


def _setup_logging(cfg: ServerConfig) -> None:
    if getattr(log, "_voicelab_ready", False):
        return
    log.setLevel(logging.INFO)
    fmt = logging.Formatter("%(asctime)s %(levelname)s %(message)s")
    h = logging.StreamHandler(sys.stderr)
    h.setFormatter(fmt)
    log.addHandler(h)
    if cfg.log_to_file:
        (cfg.data_dir / "logs").mkdir(parents=True, exist_ok=True)
        fh = logging.handlers.RotatingFileHandler(cfg.data_dir / "logs" / "requests.log", maxBytes=5_000_000,
                                                  backupCount=3, encoding="utf-8")
        fh.setFormatter(fmt)
        log.addHandler(fh)
    log.propagate = False
    log._voicelab_ready = True  # type: ignore[attr-defined]


def _gpu_info(state: State) -> Optional[dict]:
    mode = state.cfg.gpu_info
    if mode == "none":
        return None
    for b in state.tts:
        try:
            g = b.gpu_info()
        except Exception:  # noqa: BLE001
            g = None
        if g:
            return g
    if mode in ("auto", "torch") and "torch" in sys.modules:
        try:
            import torch  # type: ignore

            if torch.cuda.is_available():
                free, total = torch.cuda.mem_get_info()
                return {"name": torch.cuda.get_device_name(0), "memory_total_mb": round(total / 2**20),
                        "memory_used_mb": round((total - free) / 2**20),
                        "torch_allocated_mb": round(torch.cuda.memory_allocated() / 2**20),
                        "torch_max_allocated_mb": round(torch.cuda.max_memory_allocated() / 2**20)}
        except Exception:  # noqa: BLE001
            return None
    if mode == "nvidia-smi":
        import subprocess

        try:
            out = subprocess.run(["nvidia-smi", "--query-gpu=name,memory.total,memory.used",
                                  "--format=csv,noheader,nounits"], capture_output=True, text=True, timeout=5)
            name, total, used = [x.strip() for x in out.stdout.strip().splitlines()[0].split(",")]
            return {"name": name, "memory_total_mb": int(total), "memory_used_mb": int(used)}
        except Exception:  # noqa: BLE001
            return None
    return None


def _rss_mb() -> Optional[int]:
    try:
        import psutil  # type: ignore

        return round(psutil.Process().memory_info().rss / 2**20)
    except Exception:  # noqa: BLE001
        return None


def create_app(cfg: ServerConfig, tts: List[TTSBackend], asr: Optional[ASRBackend] = None,
               extra_middleware: Optional[List[Callable]] = None) -> FastAPI:
    cfg.data_dir = Path(cfg.data_dir)
    cfg.data_dir.mkdir(parents=True, exist_ok=True)
    _setup_logging(cfg)
    if not tts:
        raise ValueError("at least one TTS backend is required")
    state = State(cfg=cfg, tts=tts, asr=asr, voices=VoiceStore(cfg.data_dir / "voices"),
                  cache=ResponseCache(cfg.cache_entries, cfg.cache_bytes))
    state.executor = ThreadPoolExecutor(max_workers=cfg.max_queue + 4, thread_name_prefix="voicelab")
    app = FastAPI(title="voicelab-server", version=__version__, docs_url=None, redoc_url=None, openapi_url=None)
    app.state.voicelab = state

    # ---------- 載入模型 ----------
    def _load_all():
        try:
            for b in tts:
                log.info("loading backend %s", b.model_id)
                b.load()
            if asr is not None:
                log.info("loading asr %s", asr.model_id)
                asr.load()
            log.info("all backends loaded")
        except Exception as e:  # noqa: BLE001
            state.load_error = f"{type(e).__name__}: {e}"
            log.exception("backend load failed")
        finally:
            state.loading = False

    if cfg.load_in_background:
        threading.Thread(target=_load_all, name="voicelab-load", daemon=True).start()
    else:
        _load_all()

    # ---------- 中介層：金鑰、請求編號、記錄 ----------
    @app.middleware("http")
    async def _mw(request: Request, call_next):
        t0 = time.monotonic()
        rid = request.headers.get("x-request-id", "")
        if not RID_RE.match(rid or ""):
            rid = uuid.uuid4().hex
        request.state.rid = rid
        request.state.log = {}
        if cfg.api_key:
            auth = request.headers.get("authorization", "")
            ok = auth.startswith("Bearer ") and hmac.compare_digest(auth[7:].strip().encode(), cfg.api_key.encode())
            if not ok:
                err = ApiError(401, "missing or invalid API key (Authorization: Bearer <key>)", code="invalid_api_key")
                resp = JSONResponse(err.body(), status_code=401)
                _finish(resp, request, t0)
                return resp
        try:
            resp = await call_next(request)
        except Exception:  # noqa: BLE001
            log.exception("unhandled error")
            resp = JSONResponse(ApiError(500, "internal server error", code="internal_error").body(), status_code=500)
        _finish(resp, request, t0)
        return resp

    def _finish(resp, request: Request, t0: float):
        resp.headers["x-voicelab-api-version"] = API_VERSION
        resp.headers["x-voicelab-request-id"] = request.state.rid
        extra = " ".join(f"{k}={v}" for k, v in request.state.log.items())
        log.info("rid=%s %s %s -> %s %.2fs %s", request.state.rid, request.method, request.url.path,
                 resp.status_code, time.monotonic() - t0, extra)

    for mw in extra_middleware or []:
        mw(app)

    # ---------- 錯誤 ----------
    @app.exception_handler(ApiError)
    async def _api_error(request: Request, exc: ApiError):
        return JSONResponse(exc.body(), status_code=exc.status, headers=exc.headers())

    @app.exception_handler(RequestValidationError)
    async def _validation(request: Request, exc: RequestValidationError):
        return JSONResponse(bad_request("invalid request: " + str(exc.errors()[:3])).body(), status_code=400)

    # ---------- 工具 ----------
    def _require_ready():
        if state.load_error:
            raise ApiError(503, "backend failed to load: " + state.load_error, code="backend_error", retry_after=60)
        if state.loading:
            raise ApiError(503, "models are loading", code="loading", retry_after=10)

    async def run_exclusive(fn: Callable[[], Any]) -> Tuple[Any, float, float]:
        with state.counter_lock:
            if state.waiting >= cfg.max_queue:
                raise ApiError(429, "server is busy (queue full)", code="queue_full", retry_after=5)
            state.waiting += 1
        t_enq = time.monotonic()

        def work():
            got = state.lock.acquire(timeout=cfg.queue_timeout_s)
            with state.counter_lock:
                state.waiting -= 1
                if got:
                    state.busy += 1
            if not got:
                raise ApiError(503, "timed out waiting in queue", code="queue_timeout", retry_after=10)
            try:
                t1 = time.monotonic()
                res = fn()
                return res, t1 - t_enq, time.monotonic() - t1
            finally:
                with state.counter_lock:
                    state.busy -= 1
                state.lock.release()

        loop = asyncio.get_running_loop()
        fut = loop.run_in_executor(state.executor, work)
        try:
            return await asyncio.wait_for(asyncio.shield(fut), timeout=cfg.queue_timeout_s + cfg.generation_timeout_s)
        except asyncio.TimeoutError:
            raise ApiError(504, "generation timed out", code="generation_timeout") from None

    def _backend(model: Optional[str]) -> TTSBackend:
        if not model:
            return tts[0]
        for b in tts:
            if model == b.model_id or model in getattr(b, "aliases", []):
                return b
        raise not_found(f"model '{model}' not found", param="model", code="model_not_found")

    def _cached(kind: str, request: Request):
        hit = state.cache.get(kind, request.state.rid)
        if hit is None:
            return None
        body, media, headers, status = hit
        headers = dict(headers)
        headers["x-voicelab-cached"] = "true"
        request.state.log["cached"] = "1"
        return Response(content=body, media_type=media, headers=headers, status_code=status)

    async def _json(request: Request) -> dict:
        try:
            body = await request.json()
        except Exception:  # noqa: BLE001
            raise bad_request("request body must be JSON", code="invalid_json") from None
        if not isinstance(body, dict):
            raise bad_request("request body must be a JSON object", code="invalid_json")
        return body

    # ---------- 端點 ----------
    @app.get("/health")
    async def health():
        caps = {"speech", "voices.list", "request_id_cache"}
        for b in tts:
            caps.update(b.capabilities)
        if asr is not None:
            caps.add("transcriptions")
        status = "ok" if state.ready() else ("error" if state.load_error else "loading")
        det = [b.deterministic for b in tts]
        body = {
            "status": status, "api_version": API_VERSION,
            "server": {"name": "voicelab-server", "version": __version__},
            "capabilities": sorted(caps),
            "models": [b.info() for b in tts],
            "asr": asr.info() if asr else None,
            "deterministic": det[0] if len(set(map(str, det))) == 1 else "mixed",
            "gpu": _gpu_info(state),
            "queue": {"waiting": state.waiting, "busy": state.busy, "max": cfg.max_queue},
            "process": {"rss_mb": _rss_mb()},
        }
        if state.load_error:
            body["error"] = state.load_error
        code = 200 if status == "ok" else 503
        headers = {} if code == 200 else {"Retry-After": "10"}
        return JSONResponse(body, status_code=code, headers=headers)

    @app.get("/v1/models")
    async def models():
        data = [{"id": b.model_id, "object": "model", "created": 0, "owned_by": "voicelab", "voicelab": b.info()}
                for b in tts]
        if asr is not None:
            data.append({"id": asr.model_id, "object": "model", "created": 0, "owned_by": "voicelab",
                         "voicelab": asr.info()})
        return {"object": "list", "data": data}

    @app.get("/v1/audio/voices")
    async def list_voices():
        builtin: List[str] = []
        for b in tts:
            builtin += b.builtin_voices()
        regs = state.voices.all()
        return {"voices": builtin + [v.name for v in regs], "uploaded_voices": [v.public() for v in regs]}

    @app.post("/v1/audio/voices")
    async def upload_voice(request: Request):
        form = await request.form()
        f = form.get("audio_sample")
        name = str(form.get("name") or "")
        consent = str(form.get("consent") or "")
        if f is None or not hasattr(f, "read"):
            raise bad_request("audio_sample (file) is required", param="audio_sample", code="missing_audio")
        VoiceStore.check_name(name)
        if not consent:
            raise bad_request("consent is required", param="consent", code="missing_consent")
        if cfg.upload_policy == "synthetic-only" and not consent.startswith("synthetic:"):
            raise bad_request("this server only accepts synthetic reference audio: consent must start with "
                              "'synthetic:' (a designed voice, not a recording of a real person)",
                              param="consent", code="consent_not_synthetic")
        data = await f.read()
        if len(data) > cfg.max_upload_bytes:
            raise ApiError(413, "audio_sample is too large", code="too_large", param="audio_sample")
        wav, sr = decode(data)
        if wav.size < sr * 0.5:
            raise bad_request("audio_sample is shorter than 0.5 s", param="audio_sample", code="audio_too_short")
        overwrite = str(form.get("overwrite") or "").lower() in ("1", "true", "yes")
        rec = VoiceRecord(name=name, consent=consent, created_at=int(time.time()),
                          ref_text=str(form.get("ref_text") or ""),
                          speaker_description=str(form.get("speaker_description") or ""), source="uploaded")
        rec = state.voices.save(rec, wav, sr, overwrite=overwrite)
        for b in tts:
            b.forget_voice(name)
        request.state.log["voice"] = name
        return JSONResponse({"success": True, "voice": rec.public()}, status_code=201)

    @app.delete("/v1/audio/voices/{name}")
    async def delete_voice(name: str):
        state.voices.delete(name)
        for b in tts:
            b.forget_voice(name)
        return {"success": True}

    @app.get("/v1/audio/voices/{name}/sample")
    async def voice_sample(name: str):
        state.voices.require(name)
        return Response(content=state.voices.sample_path(name).read_bytes(), media_type="audio/wav")

    @app.post("/v1/audio/voices/design")
    async def design_voice(request: Request):
        hit = _cached("design", request)
        if hit is not None:
            return hit
        _require_ready()
        body = await _json(request)
        name = str(body.get("name") or "")
        description = str(body.get("description") or "").strip()
        ref_text = str(body.get("ref_text") or "").strip()
        VoiceStore.check_name(name)
        if not description:
            raise bad_request("description is required", param="description", code="missing_description")
        if not ref_text:
            raise bad_request("ref_text is required", param="ref_text", code="missing_ref_text")
        if len(ref_text) > cfg.max_input_chars or len(description) > cfg.max_input_chars:
            raise ApiError(413, "text too long", code="input_too_long")
        overwrite = bool(body.get("overwrite", False))
        if state.voices.get(name) and not overwrite:
            raise ApiError(409, f"voice '{name}' already exists (use overwrite)", code="voice_exists", param="name")
        backend = _backend(body.get("model"))
        if "voices.design" not in backend.capabilities:
            raise bad_request(f"model '{backend.model_id}' cannot design voices", param="model",
                              code="design_not_supported")
        seed = _seed(body.get("seed"))
        lang = canonical_language(body.get("language"))
        gen = _gen_params(body, backend, [])
        res, q_s, g_s = await run_exclusive(lambda: backend.design(description, ref_text, lang, seed, gen))
        rec = VoiceRecord(name=name, consent="synthetic:voice-design", created_at=int(time.time()), ref_text=ref_text,
                          speaker_description=description, source="designed",
                          design={"description": description, "seed": res.seed, "model": res.model, "language": lang})
        rec = state.voices.save(rec, res.wav, res.sample_rate, overwrite=overwrite)
        for b in tts:
            b.forget_voice(name)
        wav_bytes, _ = encode(res.wav, res.sample_rate, "wav")
        out = {"success": True, "voice": rec.public(),
               "sample": {"format": "wav", "sample_rate": res.sample_rate,
                          "duration_seconds": round(duration(res.wav, res.sample_rate), 3),
                          "audio_base64": base64.b64encode(wav_bytes).decode("ascii")},
               "seed": res.seed, "generation_seconds": round(g_s, 3), "queue_seconds": round(q_s, 3),
               "model": res.model}
        import json as _json_mod

        raw = _json_mod.dumps(out, ensure_ascii=False).encode("utf-8")
        state.cache.put("design", request.state.rid, raw, "application/json", {}, status=201)
        request.state.log.update(voice=name, gen_s=f"{g_s:.2f}")
        return Response(content=raw, media_type="application/json", status_code=201)

    def _seed(v) -> int:
        if v is None or v == "":
            return secrets.randbelow(2**31 - 1)
        try:
            s = int(v)
        except (TypeError, ValueError):
            raise bad_request("seed must be an integer", param="seed") from None
        if not 0 <= s <= 2**31 - 1:
            raise bad_request("seed must be between 0 and 2147483647", param="seed")
        return s

    def _gen_params(body: dict, backend: TTSBackend, ignored: List[str]) -> Dict[str, Any]:
        gen: Dict[str, Any] = {}
        extra = body.get("extra_params") or {}
        if not isinstance(extra, dict):
            raise bad_request("extra_params must be an object", param="extra_params")
        for k in GEN_ALIASES:
            if k in body and body[k] is not None:
                extra = dict(extra)
                extra.setdefault(k, body[k])
        for k, v in extra.items():
            if k in backend.gen_param_keys:
                gen[k] = v
            else:
                ignored.append(f"extra_params.{k}")
        return gen

    @app.post("/v1/audio/speech")
    async def speech(request: Request):
        hit = _cached("speech", request)
        if hit is not None:
            return hit
        _require_ready()
        body = await _json(request)
        ignored: List[str] = [k for k in body if k not in KNOWN_SPEECH_FIELDS]
        for k in ("stream_format", "non_streaming_mode", "initial_codec_chunk_frames", "cache_salt",
                  "return_timestamps"):
            if k in body and body[k] not in (None, False):
                ignored.append(k)
        text = body.get("input")
        if not isinstance(text, str) or not text.strip():
            raise bad_request("input must be a non-empty string", param="input", code="empty_input")
        if len(text) > cfg.max_input_chars:
            raise ApiError(413, f"input is longer than {cfg.max_input_chars} characters", code="input_too_long",
                           param="input")
        if body.get("stream"):
            raise bad_request("stream=true is not supported by this server (api v0.1)", param="stream",
                              code="stream_not_supported")
        fmt = str(body.get("response_format") or "wav").lower()
        if fmt not in FORMATS:
            raise bad_request(f"response_format '{fmt}' is not supported (supported: {', '.join(FORMATS)})",
                              param="response_format", code="unsupported_format")
        try:
            speed = float(body.get("speed", 1.0) if body.get("speed") is not None else 1.0)
        except (TypeError, ValueError):
            raise bad_request("speed must be a number", param="speed") from None
        if not 0.25 <= speed <= 4.0:
            raise bad_request("speed must be between 0.25 and 4.0", param="speed")
        sr_req = body.get("sample_rate")
        if sr_req is not None:
            try:
                sr_req = int(sr_req)
            except (TypeError, ValueError):
                raise bad_request("sample_rate must be an integer", param="sample_rate") from None
            if not 8000 <= sr_req <= 48000:
                raise bad_request("sample_rate must be between 8000 and 48000", param="sample_rate")
        backend = _backend(body.get("model"))
        lang = canonical_language(body.get("language"))
        if lang != "Auto" and backend.languages and lang not in backend.languages:
            raise bad_request(f"language '{lang}' is not supported by '{backend.model_id}' "
                              f"(supported: {', '.join(backend.languages)})", param="language",
                              code="unsupported_language")
        voice = body.get("voice") or None
        instructions = str(body.get("instructions") or "")
        ref_audio_s = body.get("ref_audio")
        task = body.get("task_type")
        registered = state.voices.get(voice) if voice else None
        builtin = backend.builtin_voices()
        if voice and registered is None and voice not in builtin:
            raise not_found(f"voice '{voice}' not found", param="voice", code="voice_not_found")
        if not task:
            if registered is not None or ref_audio_s:
                task = "Base"
            elif voice in builtin:
                task = "CustomVoice" if "CustomVoice" in backend.task_types else backend.task_types[0]
            elif instructions and "VoiceDesign" in backend.task_types:
                task = "VoiceDesign"
            else:
                task = backend.task_types[0]
                voice = voice or backend.default_voice
        if task not in backend.task_types:
            raise bad_request(f"task_type '{task}' is not supported by '{backend.model_id}' "
                              f"(supported: {', '.join(backend.task_types)})", param="task_type",
                              code="unsupported_task_type")
        if task == "VoiceDesign" and not instructions:
            raise bad_request("instructions (the voice description) is required for task_type VoiceDesign",
                              param="instructions", code="missing_instructions")
        if task == "Base" and registered is None and not ref_audio_s:
            raise bad_request("task_type Base needs a registered voice or ref_audio", param="voice",
                              code="missing_voice")
        if task == "VoiceDesign" and voice:
            ignored.append("voice")
        job = SpeechJob(text=text, language=lang, task_type=task, seed=_seed(body.get("seed")), voice=voice,
                        instructions=instructions, speed=speed,
                        x_vector_only_mode=bool(body.get("x_vector_only_mode") or False),
                        ref_text=str(body.get("ref_text") or ""))
        if body.get("max_new_tokens") is not None:
            try:
                job.max_new_tokens = max(16, min(8192, int(body["max_new_tokens"])))
            except (TypeError, ValueError):
                raise bad_request("max_new_tokens must be an integer", param="max_new_tokens") from None
        job.gen_params = _gen_params(body, backend, ignored)
        if task == "Base":
            if ref_audio_s:
                job.ref_audio, job.ref_audio_rate = decode_data_uri(str(ref_audio_s), cfg.max_upload_bytes)
            else:
                job.voice_sample, job.voice_sample_rate = state.voices.load_sample(registered.name)
                job.voice_ref_text = registered.ref_text
        res, q_s, g_s = await run_exclusive(lambda: backend.synthesize(job))
        ignored += res.ignored
        wav, sr = res.wav, res.sample_rate
        if sr_req and sr_req != sr:
            wav, sr = resample(wav, sr, sr_req), sr_req
        data, media = encode(wav, sr, fmt)
        dur = duration(wav, sr)
        headers = {
            "x-audio-sample-rate": str(sr), "x-audio-channels": "1", "x-audio-duration-seconds": f"{dur:.3f}",
            "x-voicelab-seed": str(res.seed), "x-voicelab-model": res.model, "x-voicelab-task-type": res.task_type,
            "x-voicelab-generation-seconds": f"{g_s:.3f}", "x-voicelab-queue-seconds": f"{q_s:.3f}",
        }
        if ignored:
            headers["x-voicelab-ignored"] = ",".join(sorted(set(ignored)))
        state.cache.put("speech", request.state.rid, data, media, headers)
        request.state.log.update(chars=len(text), audio_s=f"{dur:.2f}", gen_s=f"{g_s:.2f}", task=res.task_type)
        return Response(content=data, media_type=media, headers=headers)

    @app.post("/v1/audio/transcriptions")
    async def transcriptions(request: Request):
        if asr is None:
            raise not_found("this server has no speech recognition backend", code="asr_not_available")
        _require_ready()
        form = await request.form()
        f = form.get("file")
        if f is None or not hasattr(f, "read"):
            raise bad_request("file is required", param="file", code="missing_file")
        data = await f.read()
        if len(data) > cfg.max_asr_bytes:
            raise ApiError(413, "file is too large", code="too_large", param="file")
        language = form.get("language") or None
        fmt = str(form.get("response_format") or "json")
        try:
            temperature = float(form.get("temperature") or 0.0)
        except ValueError:
            raise bad_request("temperature must be a number", param="temperature") from None
        res, q_s, g_s = await run_exclusive(lambda: asr.transcribe(data, language, temperature))
        request.state.log.update(asr_s=f"{g_s:.2f}")
        headers = {"x-voicelab-generation-seconds": f"{g_s:.3f}", "x-voicelab-model": asr.model_id}
        if fmt == "text":
            return Response(content=res["text"], media_type="text/plain; charset=utf-8", headers=headers)
        if fmt == "verbose_json":
            return JSONResponse(res, headers=headers)
        return JSONResponse({"text": res["text"]}, headers=headers)

    return app
