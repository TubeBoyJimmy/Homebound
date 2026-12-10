# voicelab-server（參考實作）

照 `../api-contract.md`（v0.1）提供語音合成 API 的一層薄包裝（FastAPI）。後端是外掛式的：

| 後端（`--backend`） | 做什麼 | 在寫這份的機器上測過嗎 |
|---|---|---|
| `tone` | 測試用的音調，不需要任何模型 | **測過**（自我檢查全過） |
| `vllm_omni` | 「閘道」：檢查金鑰、補齊約定，把請求轉給後面的 vLLM-Omni 服務（VoiceDesign 一個、Base 一個） | **只對「假的 vLLM-Omni」測過**（欄位照官方文件模擬）；真的 vLLM-Omni 沒測 |
| `qwen3_tts` | 直接載入官方的 `qwen-tts` 套件（VoiceDesign＋Base 放在同一個行程） | **沒測**（那台電腦不能載入大模型）；照 qwen-tts 0.1.1 的原始碼寫 |
| `faster_whisper`（`--asr`） | 語音辨識 | 同一個程式庫在 CPU 上跑過；這個後端本身沒在伺服器模式測過 |
| `openai_asr`（`--asr`） | 把語音辨識轉給另一個 OpenAI 相容的服務 | 沒測 |

小引擎（CPU）的後端不在這裡（它們放在開發電腦那一側），但用的是同一個 `voicelab_server.app`，所以 HTTP 層、金鑰、錯誤、請求編號的暫存都在那邊實際跑過、用故意出錯的假伺服器測過重試和中斷。

## 先確認接線（不需要顯示卡、不需要模型）

```bash
python -m venv .venv && . .venv/bin/activate        # Windows：.venv\Scripts\activate
pip install -r requirements-base.txt
python run_server.py --backend tone --port 8090      # 只聽 127.0.0.1
python ../selfcheck/selfcheck.py --url http://127.0.0.1:8090
```

## 啟動參數

- `--host`：預設 `127.0.0.1`。綁區域網路位址時**一定要有金鑰**（`--api-key-env` 指的環境變數，預設 `VOICELAB_API_KEY`），否則拒絕啟動。
- `--port`：預設 8090。
- `--backend`：可以給多次（第一個是預設模型）；`--backend-opt key=value` 給所有後端，`--backend-opt N:key=value` 只給第 N 個（從 0 數）。
- `--asr`、`--asr-opt`：語音辨識（選配）。
- `--data-dir`：註冊的聲音（`voices/<名字>/sample.wav＋meta.json`）和記錄（`logs/requests.log`）放這裡。
- `--upload-policy`：預設 `synthetic-only`（註冊聲音時 `consent` 必須是 `synthetic:` 開頭；本專案只用合成的參考音）。
- `--load-sync`：先載完模型才開始聽（預設在背景載入，期間 `/health` 回 503）。
- `--gpu-info`：`/health` 的顯示記憶體怎麼量（`auto`／`torch`／`nvidia-smi`／`none`）。

## 記錄和資料

- 記錄只有中繼資料：時間、請求編號、端點、狀態、字數、聲音秒數、生成秒數。不記台詞、聲音、金鑰。
- 生成的聲音不落地；請求編號的暫存只在記憶體（最多 256 筆、128 MB）。
- 刪掉整個伺服器：停掉行程、刪掉這個資料夾（和 `--data-dir`）、刪掉虛擬環境和模型快取。

## 檔案

```
run_server.py                 啟動
voicelab_server/app.py        HTTP 層（端點、金鑰、錯誤、排隊、暫存、記錄）
voicelab_server/voices.py     註冊的聲音
voicelab_server/audio.py      編碼、解碼、重新取樣
voicelab_server/backends/     tone、qwen3_tts、vllm_omni（＋openai_asr）、faster_whisper_asr
requirements-*.txt            相依套件（base／qwen3tts／asr）
examples/                     啟動腳本和開機自動啟動的範本（有 <角括號> 的地方要換成實際值）
```
