"""Qwen3-TTS 後端：官方的 qwen-tts 套件（Apache-2.0），一個行程同時放 VoiceDesign 和 Base。

【沒有實測】寫這個檔的那台電腦不能載入大模型；照官方套件 qwen-tts 0.1.1 的原始碼寫的
（Qwen3TTSModel.from_pretrained、generate_voice_design、create_voice_clone_prompt、generate_voice_clone）。
請在有顯示卡的機器上用 selfcheck 驗證；和這裡寫的不一樣，以官方文件和實際結果為準。

設定（--backend-opt key=value）：
  design_model   VoiceDesign 的資料夾或 repo id（預設 Qwen/Qwen3-TTS-12Hz-1.7B-VoiceDesign）；給 "none" 就不載入
  base_model     Base 的資料夾或 repo id（預設 Qwen/Qwen3-TTS-12Hz-1.7B-Base）
  device         cuda:0（預設）
  dtype          bfloat16（預設）| float16 | float32
  attn           sdpa（預設）| flash_attention_2（要另外裝 flash-attn）| eager
  model_id       這個後端對外的名字（預設 qwen3-tts）
"""
from __future__ import annotations

import random
import threading
from typing import Any, Dict, List, Optional

import numpy as np

from ..errors import bad_request
from .base import SpeechJob, SpeechResult, TTSBackend

GEN_KEYS = ["do_sample", "top_k", "top_p", "temperature", "repetition_penalty", "subtalker_dosample",
            "subtalker_top_k", "subtalker_top_p", "subtalker_temperature", "max_new_tokens"]


class Qwen3TTSBackend(TTSBackend):
    model_id = "qwen3-tts"
    task_types = ["Base", "VoiceDesign"]
    capabilities = ["instructions", "seed", "voices.upload", "voices.design"]
    languages = ["Japanese", "Chinese", "English", "Korean", "German", "French", "Russian", "Portuguese",
                 "Spanish", "Italian"]
    sample_rate = 24000
    license = "Apache-2.0"
    source = "https://github.com/QwenLM/Qwen3-TTS"
    deterministic = "unknown"
    gen_param_keys = GEN_KEYS

    def __init__(self, **options):
        super().__init__(**options)
        self.model_id = options.get("model_id", "qwen3-tts")
        self.aliases = ["Qwen/Qwen3-TTS-12Hz-1.7B-Base", "Qwen/Qwen3-TTS-12Hz-1.7B-VoiceDesign"]
        self.design_path = options.get("design_model", "Qwen/Qwen3-TTS-12Hz-1.7B-VoiceDesign")
        self.base_path = options.get("base_model", "Qwen/Qwen3-TTS-12Hz-1.7B-Base")
        self.device = options.get("device", "cuda:0")
        self.dtype_name = options.get("dtype", "bfloat16")
        self.attn = options.get("attn", "sdpa")
        self.design = None
        self.base = None
        self._prompts: Dict[str, Any] = {}
        self._prompt_lock = threading.Lock()
        if str(self.design_path).lower() == "none":
            self.task_types = ["Base"]
            self.capabilities = ["seed", "voices.upload"]

    # ---------------------------------------------------------------- 載入
    def load(self) -> None:
        import torch
        from qwen_tts import Qwen3TTSModel

        self.torch = torch
        dtype = {"bfloat16": torch.bfloat16, "float16": torch.float16, "float32": torch.float32}[self.dtype_name]
        kw = dict(device_map=self.device, dtype=dtype, attn_implementation=self.attn)
        if "VoiceDesign" in self.task_types:
            self.design = Qwen3TTSModel.from_pretrained(self.design_path, **kw)
        self.base = Qwen3TTSModel.from_pretrained(self.base_path, **kw)
        langs = None
        try:
            langs = self.base.model.get_supported_languages()
        except Exception:  # noqa: BLE001
            pass
        if langs:
            self.languages = sorted({str(x).capitalize() for x in langs if str(x).lower() != "auto"})
        self.options["revision"] = f"design={self.design_path} base={self.base_path} dtype={self.dtype_name} attn={self.attn}"
        self._loaded = True

    # ---------------------------------------------------------------- 工具
    def _seed(self, seed: int) -> None:
        random.seed(seed)
        np.random.seed(seed % (2**32))
        self.torch.manual_seed(seed)
        if self.torch.cuda.is_available():
            self.torch.cuda.manual_seed_all(seed)

    @staticmethod
    def _lang(lang: str) -> str:
        return "Auto" if not lang else lang

    def _gen(self, job_params: Dict[str, Any], max_new_tokens: Optional[int]) -> Dict[str, Any]:
        kw = {k: v for k, v in job_params.items() if k in GEN_KEYS}
        if max_new_tokens:
            kw["max_new_tokens"] = int(max_new_tokens)
        return kw

    def forget_voice(self, name: str) -> None:
        with self._prompt_lock:
            self._prompts.pop(name, None)

    def _prompt(self, job: SpeechJob):
        if job.ref_audio is not None:
            return self.base.create_voice_clone_prompt(ref_audio=(job.ref_audio, job.ref_audio_rate),
                                                       ref_text=job.ref_text or None,
                                                       x_vector_only_mode=job.x_vector_only_mode or not job.ref_text)
        key = f"{job.voice}|{job.x_vector_only_mode}"
        with self._prompt_lock:
            p = self._prompts.get(key)
        if p is None:
            xvec = job.x_vector_only_mode or not job.voice_ref_text
            p = self.base.create_voice_clone_prompt(ref_audio=(job.voice_sample, job.voice_sample_rate),
                                                    ref_text=job.voice_ref_text or None, x_vector_only_mode=xvec)
            with self._prompt_lock:
                self._prompts[key] = p
        return p

    # ---------------------------------------------------------------- 生成
    def synthesize(self, job: SpeechJob) -> SpeechResult:
        ignored: List[str] = []
        if job.speed != 1.0:
            ignored.append("speed")
        gen = self._gen(job.gen_params, job.max_new_tokens)
        self._seed(job.seed)
        if job.task_type == "VoiceDesign":
            if self.design is None:
                raise bad_request("VoiceDesign model is not loaded on this server", param="task_type",
                                  code="unsupported_task_type")
            wavs, sr = self.design.generate_voice_design(text=job.text, instruct=job.instructions,
                                                         language=self._lang(job.language), **gen)
            model = f"{self.design_path}"
        elif job.task_type == "Base":
            if job.instructions:
                ignored.append("instructions")   # Base 不接受語氣指示（官方的模型表）
            prompt = self._prompt(job)
            wavs, sr = self.base.generate_voice_clone(text=job.text, language=self._lang(job.language),
                                                      voice_clone_prompt=prompt, **gen)
            model = f"{self.base_path}"
        else:
            raise bad_request(f"task_type '{job.task_type}' is not supported", param="task_type",
                              code="unsupported_task_type")
        wav = np.asarray(wavs[0], dtype=np.float32).reshape(-1)
        return SpeechResult(wav=wav, sample_rate=int(sr), task_type=job.task_type, seed=job.seed, model=model,
                            ignored=ignored)

    def design(self, description: str, ref_text: str, language: str, seed: int,
               gen_params: Dict[str, Any]) -> SpeechResult:
        if self.design is None:
            raise bad_request("VoiceDesign model is not loaded on this server", code="design_not_supported")
        self._seed(seed)
        wavs, sr = self.design.generate_voice_design(text=ref_text, instruct=description,
                                                     language=self._lang(language), **self._gen(gen_params, None))
        return SpeechResult(wav=np.asarray(wavs[0], dtype=np.float32).reshape(-1), sample_rate=int(sr),
                            task_type="VoiceDesign", seed=seed, model=str(self.design_path))

    def gpu_info(self) -> Optional[dict]:
        if not self._loaded:
            return None
        t = self.torch
        if not t.cuda.is_available():
            return None
        free, total = t.cuda.mem_get_info()
        return {"name": t.cuda.get_device_name(0), "memory_total_mb": round(total / 2**20),
                "memory_used_mb": round((total - free) / 2**20),
                "torch_allocated_mb": round(t.cuda.memory_allocated() / 2**20),
                "torch_max_allocated_mb": round(t.cuda.max_memory_allocated() / 2**20)}
