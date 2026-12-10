#!/usr/bin/env python3
"""語音伺服器的自我檢查（api-contract.md v0.1）。只用 Python 標準函式庫（3.9 以上）。

用法：
    python selfcheck.py --url http://<位址>:<連接埠>                 # 金鑰從環境變數 VOICELAB_API_KEY 讀
    python selfcheck.py --url http://127.0.0.1:8090 --key-env MY_KEY --out report.txt
    # 直接對 vLLM-Omni（沒有 voicelab 的閘道）：設計聲音和照參考音念是兩個服務
    python selfcheck.py --vllm-omni --design-url http://127.0.0.1:8091 --url http://127.0.0.1:8092

檢查：健康檢查、金鑰、列出模型和聲音、設計一個聲音、用它念三句日文（短、中、長）、
同樣的種子念兩次是否一樣、語氣指示、錯誤的請求要回合理的錯誤、請求編號的暫存、語音辨識（有的話）、
速度（念一秒的聲音要算幾秒）和顯示記憶體。輸出一份文字報告（和一份 JSON）。
結束碼：沒有 FAIL 就是 0。
"""
from __future__ import annotations

import argparse
import array
import base64
import hashlib
import io
import json
import os
import platform
import subprocess
import sys
import time
import urllib.error
import urllib.request
import uuid
import wave
from pathlib import Path

HERE = Path(__file__).resolve().parent
DEFAULT_SAMPLES = HERE.parent / "samples" / "samples.json"


# ---------------------------------------------------------------- HTTP
class Http:
    def __init__(self, base: str, key: str | None, timeout: float):
        self.base = base.rstrip("/")
        self.key = key
        self.timeout = timeout

    def request(self, method: str, path: str, body: bytes | None = None, ctype: str | None = None,
                headers: dict | None = None, auth: bool = True, timeout: float | None = None):
        h = {"User-Agent": "voicelab-selfcheck/0.1"}
        if ctype:
            h["Content-Type"] = ctype
        if auth and self.key:
            h["Authorization"] = "Bearer " + self.key
        h.update(headers or {})
        req = urllib.request.Request(self.base + path, data=body, method=method, headers=h)
        t0 = time.monotonic()
        try:
            with urllib.request.urlopen(req, timeout=timeout or self.timeout) as r:
                data = r.read()
                return r.status, {k.lower(): v for k, v in r.headers.items()}, data, time.monotonic() - t0
        except urllib.error.HTTPError as e:
            data = e.read() if e.fp else b""
            return e.code, {k.lower(): v for k, v in (e.headers or {}).items()}, data, time.monotonic() - t0

    def json(self, method: str, path: str, obj=None, **kw):
        body = json.dumps(obj, ensure_ascii=False).encode("utf-8") if obj is not None else None
        return self.request(method, path, body, "application/json" if body is not None else None, **kw)

    def multipart(self, path: str, fields: dict, files: dict, **kw):
        boundary = "----voicelab" + uuid.uuid4().hex
        out = io.BytesIO()
        for k, v in fields.items():
            out.write(f"--{boundary}\r\nContent-Disposition: form-data; name=\"{k}\"\r\n\r\n".encode())
            out.write(str(v).encode("utf-8") + b"\r\n")
        for k, (fname, data, ctype) in files.items():
            out.write(f"--{boundary}\r\nContent-Disposition: form-data; name=\"{k}\"; filename=\"{fname}\"\r\n"
                      f"Content-Type: {ctype}\r\n\r\n".encode())
            out.write(data + b"\r\n")
        out.write(f"--{boundary}--\r\n".encode())
        return self.request("POST", path, out.getvalue(), f"multipart/form-data; boundary={boundary}", **kw)


# ---------------------------------------------------------------- 聲音
def wav_info(data: bytes) -> dict:
    """讀 16 位元 PCM 的 WAV：秒數、取樣率、峰值、RMS、無聲的比例、PCM 的雜湊值。"""
    with wave.open(io.BytesIO(data)) as w:
        sr, ch, sw, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
        frames = w.readframes(n)
    if sw != 2:
        return {"sample_rate": sr, "channels": ch, "duration": n / sr if sr else 0, "note": f"sample width {sw}"}
    a = array.array("h")
    a.frombytes(frames)
    if sys.byteorder == "big":
        a.byteswap()
    if ch > 1:
        a = array.array("h", a[::ch])
    peak = max((abs(x) for x in a), default=0) / 32768.0
    rms = (sum(x * x for x in a) / max(1, len(a))) ** 0.5 / 32768.0
    win = max(1, sr // 50)  # 20 ms
    silent = 0
    total = 0
    for i in range(0, len(a), win):
        seg = a[i:i + win]
        if not seg:
            continue
        total += 1
        if (sum(x * x for x in seg) / len(seg)) ** 0.5 / 32768.0 < 0.003:
            silent += 1
    clipped = sum(1 for x in a if abs(x) >= 32760)
    return {"sample_rate": sr, "channels": ch, "duration": round(len(a) / sr, 3), "peak": round(peak, 4),
            "rms": round(rms, 4), "silent_ratio": round(silent / max(1, total), 3), "clipped_samples": clipped,
            "pcm_sha256": hashlib.sha256(frames).hexdigest(), "samples": a}


def correlation(a, b) -> float:
    n = min(len(a), len(b))
    if n == 0:
        return 0.0
    sa = sum(a[i] for i in range(n)) / n
    sb = sum(b[i] for i in range(n)) / n
    num = sum((a[i] - sa) * (b[i] - sb) for i in range(n))
    da = sum((a[i] - sa) ** 2 for i in range(n)) ** 0.5
    db = sum((b[i] - sb) ** 2 for i in range(n)) ** 0.5
    return num / (da * db) if da and db else 0.0


def kana_len(text: str) -> int:
    return sum(1 for c in text if not c.isspace() and c not in "、。，．,.！？!?…「」『』（）()・ー〜～")


# ---------------------------------------------------------------- 報告
class Report:
    def __init__(self):
        self.items = []
        self.facts = {}

    def add(self, status: str, name: str, detail: str = ""):
        self.items.append({"status": status, "check": name, "detail": detail})
        print(f"[{status:4}] {name}" + (f" — {detail}" if detail else ""), flush=True)

    def failed(self) -> int:
        return sum(1 for i in self.items if i["status"] == "FAIL")

    def text(self) -> str:
        lines = ["# 語音伺服器自我檢查報告（voicelab api v0.1）", "",
                 f"時間：{time.strftime('%Y-%m-%d %H:%M:%S')}", f"執行的機器：{platform.system()} {platform.release()}，"
                 f"Python {platform.python_version()}", ""]
        counts = {}
        for i in self.items:
            counts[i["status"]] = counts.get(i["status"], 0) + 1
        lines.append("結果：" + "、".join(f"{k} {v}" for k, v in sorted(counts.items())))
        lines.append("")
        for i in self.items:
            lines.append(f"- [{i['status']}] {i['check']}" + (f"：{i['detail']}" if i["detail"] else ""))
        lines += ["", "## 量到的數字", ""]
        for k, v in self.facts.items():
            lines.append(f"- {k}: {v}")
        lines += ["", "（PASS＝符合約定；WARN＝能用但和約定不一樣或要人看；SKIP＝伺服器沒有這個能力；FAIL＝要修）"]
        return "\n".join(lines) + "\n"


def err_code(data: bytes) -> str:
    try:
        return json.loads(data.decode("utf-8")).get("error", {}).get("code", "") or ""
    except Exception:  # noqa: BLE001
        return ""


# ---------------------------------------------------------------- 主流程
def main(argv=None) -> int:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--url", required=True, help="伺服器的網址（vLLM-Omni 模式時是 Base 那一個）")
    p.add_argument("--key-env", default="VOICELAB_API_KEY", help="從哪個環境變數讀金鑰（不要把金鑰寫在指令裡）")
    p.add_argument("--samples", default=str(DEFAULT_SAMPLES))
    p.add_argument("--model", default=None, help="要測的模型代號（預設：伺服器的預設模型）")
    p.add_argument("--voice-name", default="vl-selfcheck")
    p.add_argument("--keep-voice", action="store_true", help="檢查完不刪掉設計出來的聲音")
    p.add_argument("--timeout", type=float, default=300.0)
    p.add_argument("--out", default="selfcheck-report.txt")
    p.add_argument("--save-audio", default=None, help="把生成的聲音存到這個資料夾（給人聽）")
    p.add_argument("--local-gpu", action="store_true", help="在伺服器那台機器上跑時，用 nvidia-smi 量顯示記憶體")
    p.add_argument("--vllm-omni", action="store_true", help="直接測 vLLM-Omni（沒有 voicelab 閘道）")
    p.add_argument("--design-url", default=None, help="vLLM-Omni 模式：VoiceDesign 那一個服務的網址")
    args = p.parse_args(argv)

    key = os.environ.get(args.key_env, "").strip() or None
    samples = json.loads(Path(args.samples).read_text(encoding="utf-8"))
    http = Http(args.url, key, args.timeout)
    design_http = Http(args.design_url, key, args.timeout) if args.design_url else None
    rep = Report()
    save = Path(args.save_audio) if args.save_audio else None
    if save:
        save.mkdir(parents=True, exist_ok=True)
    caps: set = set()
    lang = samples.get("language", "Japanese")

    # 1. 健康檢查
    st, hd, data, _ = http.request("GET", "/health")
    health = {}
    if st == 200:
        try:
            health = json.loads(data.decode("utf-8") or "{}")
        except Exception:  # noqa: BLE001
            health = {}
        if health.get("status") == "ok":
            caps = set(health.get("capabilities", []))
            rep.add("PASS", "GET /health", f"status ok, api_version {health.get('api_version')}, "
                                           f"能力：{', '.join(sorted(caps))}")
        else:
            rep.add("WARN", "GET /health", "200 但沒有 voicelab 的 JSON（vLLM 系的伺服器是這樣）")
    elif st == 503:
        rep.add("FAIL", "GET /health", "503：模型還在載入或載入失敗：" + data.decode("utf-8", "replace")[:300])
    else:
        rep.add("FAIL", "GET /health", f"HTTP {st}")
    if args.vllm_omni:
        caps |= {"speech", "seed", "instructions", "voices.list", "voices.upload"}
        if design_http:
            caps.add("voices.design")

    # 2. 金鑰
    if key:
        st2, _, _, _ = http.request("GET", "/v1/audio/voices", auth=False)
        if st2 == 401:
            rep.add("PASS", "金鑰：沒帶金鑰的請求被拒絕", "401")
        else:
            rep.add("FAIL", "金鑰：沒帶金鑰的請求沒有被拒絕", f"HTTP {st2}（應該是 401）")
        st3, _, _, _ = http.request("GET", "/v1/audio/voices", auth=False,
                                    headers={"Authorization": "Bearer wrong-" + uuid.uuid4().hex})
        rep.add("PASS" if st3 == 401 else "FAIL", "金鑰：錯的金鑰被拒絕", f"HTTP {st3}")
    else:
        rep.add("WARN", "金鑰", f"環境變數 {args.key_env} 沒有值：只有伺服器綁 127.0.0.1 時可以接受")

    # 3. 模型、聲音
    st, _, data, _ = http.request("GET", "/v1/models")
    if st == 200:
        ids = [m.get("id") for m in json.loads(data.decode("utf-8")).get("data", [])]
        rep.add("PASS", "GET /v1/models", ", ".join(map(str, ids)))
        rep.facts["models"] = ids
    else:
        rep.add("WARN", "GET /v1/models", f"HTTP {st}")
    st, _, data, _ = http.request("GET", "/v1/audio/voices")
    if st == 200:
        v = json.loads(data.decode("utf-8"))
        rep.add("PASS", "GET /v1/audio/voices", f"{len(v.get('voices', []))} 個聲音")
    else:
        rep.add("WARN" if "voices.list" not in caps else "FAIL", "GET /v1/audio/voices", f"HTTP {st}")

    # 4. 設計一個聲音
    desc = samples["voice_descriptions"][0]
    voice = None
    if "voices.design" in caps:
        name = args.voice_name
        http.request("DELETE", f"/v1/audio/voices/{name}")
        t0 = time.monotonic()
        if args.vllm_omni:
            st, hd, data, _ = design_http.json("POST", "/v1/audio/speech", {
                "input": samples["reference_text"], "task_type": "VoiceDesign", "instructions": desc["text"],
                "language": lang, "seed": 1234, "response_format": "wav"})
            ok = st == 200
            ref = data if ok else b""
            if ok:
                st, _, d2, _ = http.multipart("/v1/audio/voices", {
                    "name": name, "consent": "synthetic:voice-design", "ref_text": samples["reference_text"],
                    "speaker_description": desc["text"]}, {"audio_sample": ("ref.wav", ref, "audio/wav")})
                ok = st in (200, 201)
                data = d2
        else:
            st, hd, data, _ = http.json("POST", "/v1/audio/voices/design", {
                "name": name, "description": desc["text"], "ref_text": samples["reference_text"],
                "language": lang, "seed": 1234, "overwrite": True})
            ok = st in (200, 201)
            ref = base64.b64decode(json.loads(data.decode("utf-8"))["sample"]["audio_base64"]) if ok else b""
        wall = time.monotonic() - t0
        if ok:
            info = wav_info(ref)
            voice = name
            rep.add("PASS" if 1.0 < info["duration"] < 40 else "WARN", "設計聲音",
                    f"「{desc['name']}」→ {name}，參考音 {info['duration']} 秒，耗時 {wall:.1f} 秒")
            if save:
                (save / "design_reference.wav").write_bytes(ref)
        else:
            rep.add("FAIL", "設計聲音", f"HTTP {st} {data[:300]!r}")
    else:
        rep.add("SKIP", "設計聲音", "伺服器沒有 voices.design 能力")

    # 5. 念三句（短、中、長）
    rtfs = []
    produced = {}
    for i, line in enumerate(samples["test_lines"][:3]):
        req = {"input": line["ja"], "language": lang, "seed": 42, "response_format": "wav"}
        if args.model:
            req["model"] = args.model
        if voice:
            req.update(voice=voice, task_type="Base")
        elif samples.get("fallback_voice"):
            req["voice"] = samples["fallback_voice"]
        st, hd, data, wall = http.json("POST", "/v1/audio/speech", req,
                                       headers={"X-Request-Id": f"selfcheck-{uuid.uuid4().hex}"})
        if st != 200:
            rep.add("FAIL", f"念第 {i + 1} 句（{line['length']}）", f"HTTP {st} {data[:300]!r}")
            continue
        info = wav_info(data)
        produced[i] = (req, data, info)
        gen_s = float(hd.get("x-voicelab-generation-seconds") or wall)
        rtf = gen_s / info["duration"] if info["duration"] else float("inf")
        rtfs.append(rtf)
        n = kana_len(line["ja"])
        problems = []
        if info["duration"] < 0.25 + n * 0.05:
            problems.append("太短（可能漏念）")
        if info["duration"] > 2.0 + n * 0.5:
            problems.append("太長（可能卡住或重複）")
        if info.get("silent_ratio", 0) > 0.85:
            problems.append("幾乎整段無聲")
        if info.get("clipped_samples", 0) > 10:
            problems.append(f"破音 {info['clipped_samples']} 個取樣點")
        rep.add("WARN" if problems else "PASS", f"念第 {i + 1} 句（{line['length']}）",
                f"{info['duration']} 秒、{info['sample_rate']} Hz、峰值 {info.get('peak')}、"
                f"速度 RTF {rtf:.3f}（念 1 秒要算 {rtf:.3f} 秒）" + ("；" + "、".join(problems) if problems else ""))
        if save:
            (save / f"line{i + 1}.wav").write_bytes(data)
    if rtfs:
        rep.facts["RTF（念一秒的聲音要算幾秒，三句平均）"] = round(sum(rtfs) / len(rtfs), 3)

    # 6. 同樣的種子念兩次
    if 2 in produced or produced:
        k = 2 if 2 in produced else sorted(produced)[0]
        req, data1, info1 = produced[k]
        st, hd, data2, _ = http.json("POST", "/v1/audio/speech", req,
                                     headers={"X-Request-Id": f"selfcheck-{uuid.uuid4().hex}"})
        if st == 200:
            info2 = wav_info(data2)
            if info1["pcm_sha256"] == info2["pcm_sha256"]:
                rep.add("PASS", "同樣的種子念兩次", "完全一樣（位元組相同）")
            else:
                c = correlation(info1["samples"], info2["samples"])
                rep.add("WARN", "同樣的種子念兩次", f"不完全一樣：長度 {info1['duration']} vs {info2['duration']} 秒、"
                                             f"波形相關 {c:.3f}。請在報告裡說明（顯示卡的運算不一定可重現）")
        else:
            rep.add("FAIL", "同樣的種子念兩次", f"HTTP {st}")

    # 7. 語氣指示（VoiceDesign 直接念）
    if "instructions" in caps:
        line = samples["test_lines"][0]
        req = {"input": line["ja"], "language": lang, "seed": 7, "task_type": "VoiceDesign",
               "instructions": desc["text"] + " " + samples["mood_instruction"]}
        target = design_http if (args.vllm_omni and design_http) else http
        st, hd, data, _ = target.json("POST", "/v1/audio/speech", req)
        if st == 200:
            rep.add("PASS", "語氣指示（VoiceDesign＋描述）", f"{wav_info(data)['duration']} 秒；"
                                                    "語氣對不對要人聽" + (f"（忽略的欄位：{hd.get('x-voicelab-ignored')}）"
                                                                    if hd.get("x-voicelab-ignored") else ""))
            if save:
                (save / "instructions_tired.wav").write_bytes(data)
        else:
            rep.add("WARN", "語氣指示（VoiceDesign＋描述）", f"HTTP {st} {data[:200]!r}")
    else:
        rep.add("SKIP", "語氣指示", "伺服器沒有 instructions 能力")

    # 8. 錯誤的請求
    checks = [
        ("空的 input → 400", {"input": "", "language": lang}, {400, 422}),
        ("不存在的聲音 → 404", {"input": "テスト。", "voice": "no-such-voice-" + uuid.uuid4().hex[:6],
                                 "task_type": "Base", "language": lang}, {404, 400}),
        ("不支援的 response_format → 400", {"input": "テスト。", "response_format": "xyz", "language": lang}, {400, 422}),
    ]
    for name, body, expect in checks:
        st, _, data, _ = http.json("POST", "/v1/audio/speech", body)
        rep.add("PASS" if st in expect else "FAIL", "錯誤：" + name, f"HTTP {st} {err_code(data)}")
    st, _, data, _ = http.request("POST", "/v1/audio/speech", b"{not json", "application/json")
    rep.add("PASS" if st in (400, 422) else "FAIL", "錯誤：壞掉的 JSON → 400", f"HTTP {st} {err_code(data)}")

    # 9. 請求編號的暫存
    if "request_id_cache" in caps and produced:
        rid = f"selfcheck-cache-{uuid.uuid4().hex}"
        req = produced[sorted(produced)[0]][0]
        st1, h1, d1, w1 = http.json("POST", "/v1/audio/speech", req, headers={"X-Request-Id": rid})
        st2, h2, d2, w2 = http.json("POST", "/v1/audio/speech", req, headers={"X-Request-Id": rid})
        ok = st1 == st2 == 200 and d1 == d2 and h2.get("x-voicelab-cached") == "true"
        rep.add("PASS" if ok else "WARN", "同一個請求編號重送 → 回暫存的同一份", f"第二次 {w2:.2f} 秒（第一次 {w1:.2f}）")
    else:
        rep.add("SKIP", "請求編號的暫存", "伺服器沒有 request_id_cache 能力")

    # 10. 語音辨識
    if "transcriptions" in caps and produced:
        req, data, info = produced[max(produced)]
        st, hd, d, wall = http.multipart("/v1/audio/transcriptions", {"language": "ja", "response_format": "json"},
                                         {"file": ("a.wav", data, "audio/wav")})
        if st == 200:
            text = json.loads(d.decode("utf-8")).get("text", "")
            import difflib

            want = "".join(c for c in req["input"] if c.isalnum())
            got = "".join(c for c in text if c.isalnum())
            ratio = difflib.SequenceMatcher(None, want, got).ratio()
            rep.add("PASS" if ratio > 0.6 else "WARN", "語音辨識（念回來）",
                    f"「{text}」（和原文的相似度 {ratio:.2f}；辨識本身也會錯，只是線索）")
        else:
            rep.add("WARN", "語音辨識", f"HTTP {st}")
    else:
        rep.add("SKIP", "語音辨識", "伺服器沒有 transcriptions 能力（開發電腦可以自己跑）")

    # 11. 顯示記憶體
    st, _, data, _ = http.request("GET", "/health")
    if st == 200:
        try:
            g = json.loads(data.decode("utf-8")).get("gpu")
        except Exception:  # noqa: BLE001
            g = None
        if g:
            rep.facts["顯示記憶體（伺服器回報）"] = g
    if args.local_gpu:
        try:
            out = subprocess.run(["nvidia-smi", "--query-gpu=name,memory.total,memory.used",
                                  "--format=csv,noheader"], capture_output=True, text=True, timeout=10)
            rep.facts["顯示記憶體（nvidia-smi）"] = out.stdout.strip()
        except Exception as e:  # noqa: BLE001
            rep.facts["顯示記憶體（nvidia-smi）"] = f"量不到：{e}"

    # 12. 收拾
    if voice and not args.keep_voice:
        st, _, _, _ = http.request("DELETE", f"/v1/audio/voices/{voice}")
        rep.add("PASS" if st == 200 else "WARN", "刪掉檢查用的聲音", f"HTTP {st}")

    text = rep.text()
    Path(args.out).write_text(text, encoding="utf-8")
    Path(args.out).with_suffix(".json").write_text(json.dumps({"items": rep.items, "facts": rep.facts},
                                                              ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"\n報告：{Path(args.out).resolve()}（FAIL {rep.failed()} 項）")
    return 1 if rep.failed() else 0


if __name__ == "__main__":
    sys.exit(main())
