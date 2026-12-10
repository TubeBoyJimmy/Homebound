"""啟動 voicelab-server。

例（測試用的音調後端，只聽本機）：
    python run_server.py --backend tone --port 8090

例（Qwen3-TTS，給區域網路用；金鑰從環境變數 VOICELAB_API_KEY 讀）：
    python run_server.py --backend qwen3_tts --host <這台的區域網路位址> --port 8090 \
        --backend-opt design_model=<VoiceDesign 模型的資料夾或 repo id> \
        --backend-opt base_model=<Base 模型的資料夾或 repo id> \
        --asr faster_whisper --asr-opt model=kotoba-tech/kotoba-whisper-v2.0-faster

安全：綁非本機的位址時，一定要有金鑰（--api-key-env 指的環境變數要有值），否則拒絕啟動。
"""
from __future__ import annotations

import argparse
import ipaddress
import os
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

from voicelab_server.app import ServerConfig, create_app  # noqa: E402
from voicelab_server.backends import load_class  # noqa: E402


def parse_opts(items):
    out = {}
    for it in items or []:
        if "=" not in it:
            raise SystemExit(f"--*-opt must be key=value: {it}")
        k, v = it.split("=", 1)
        if v.lower() in ("true", "false"):
            out[k] = v.lower() == "true"
        else:
            try:
                out[k] = int(v)
            except ValueError:
                try:
                    out[k] = float(v)
                except ValueError:
                    out[k] = v
    return out


def is_loopback(host: str) -> bool:
    if host in ("localhost",):
        return True
    try:
        return ipaddress.ip_address(host).is_loopback
    except ValueError:
        return False


def build_parser() -> argparse.ArgumentParser:
    p = argparse.ArgumentParser(description="voicelab-server (api v0.1)")
    p.add_argument("--host", default="127.0.0.1")
    p.add_argument("--port", type=int, default=8090)
    p.add_argument("--backend", action="append", default=None,
                   help="語音合成後端（可以給多個；第一個是預設）：qwen3_tts | vllm_omni | tone | module:Class")
    p.add_argument("--backend-opt", action="append", default=[],
                   help="後端的設定 key=value（給所有 --backend）；只給第 N 個（從 0 數）就寫 N:key=value")
    p.add_argument("--asr", default=None, help="語音辨識後端：faster_whisper | openai_asr | module:Class")
    p.add_argument("--asr-opt", action="append", default=[])
    p.add_argument("--data-dir", default=str(HERE / "voicelab-data"), help="註冊的聲音和記錄放這裡")
    p.add_argument("--api-key-env", default="VOICELAB_API_KEY", help="從哪個環境變數讀金鑰")
    p.add_argument("--insecure-no-key", action="store_true", help="（不建議）綁非本機位址但不設金鑰")
    p.add_argument("--upload-policy", default="synthetic-only", choices=["synthetic-only", "any"])
    p.add_argument("--max-queue", type=int, default=32)
    p.add_argument("--generation-timeout", type=float, default=300.0)
    p.add_argument("--gpu-info", default="auto", choices=["auto", "torch", "nvidia-smi", "none"])
    p.add_argument("--load-sync", action="store_true", help="先載完模型才開始聽（預設在背景載入，/health 會回 loading）")
    return p


def main(argv=None):
    args = build_parser().parse_args(argv)
    key = os.environ.get(args.api_key_env, "").strip() or None
    if not is_loopback(args.host) and not key and not args.insecure_no_key:
        raise SystemExit(f"拒絕啟動：要綁 {args.host}（不是本機）必須先設金鑰（環境變數 {args.api_key_env}）。")
    names = args.backend or ["tone"]
    common = parse_opts([o for o in args.backend_opt if not (o[:1].isdigit() and o[1:2] == ":")])
    tts = []
    for i, b in enumerate(names):
        own = parse_opts([o[2:] for o in args.backend_opt if o.startswith(f"{i}:")])
        tts.append(load_class(b)(**{**common, **own}))
    asr = load_class(args.asr)(**parse_opts(args.asr_opt)) if args.asr else None
    cfg = ServerConfig(api_key=key, data_dir=Path(args.data_dir), upload_policy=args.upload_policy,
                       max_queue=args.max_queue, generation_timeout_s=args.generation_timeout,
                       gpu_info=args.gpu_info, load_in_background=not args.load_sync)
    app = create_app(cfg, tts, asr)
    import uvicorn

    print(f"voicelab-server on http://{args.host}:{args.port}  backends={[b.model_id for b in tts]}  "
          f"asr={asr.model_id if asr else None}  key={'set' if key else 'none'}", flush=True)
    uvicorn.run(app, host=args.host, port=args.port, access_log=False, log_level="warning")


if __name__ == "__main__":
    main()
