# 語音伺服器的選項（兩台機器架構：伺服器軟體、建議組合、API 欄位）

> 寫於 2026-12-10，查證日期都是這一天。這一份先存出來給做約定（`api-contract.md`）和部署說明（`DEPLOY-5090.md`）的幫手用；同樣的內容會併進 `voice-plan-v2.md` 的「兩台機器的架構」那一章。
> 來源編號接著 `voice-plan-v2.md` 的〔N1〕–〔N30〕，這裡新增〔N31〕起，網址和原文在 §8。第一版的編號（〔M1〕〔J5〕…）在第一版的 `sources.md`。
> 只查資料：沒有安裝、下載、執行任何東西。寫「要實測」的都沒驗證。

---

## 1. 一段話的結論

- **最省事的一條路**：在 5090 那台用 **vLLM-Omni**（Apache-2.0）開 Qwen3-TTS 的服務。它直接提供 OpenAI 相容的 `POST /v1/audio/speech`，而且有我們要的延伸欄位：設計聲音（`task_type: VoiceDesign`＋`instructions`）、照參考音念（`ref_audio`／`ref_text`，或先用 `POST /v1/audio/voices` 註冊）、語氣指示（`instructions`）、種子（`seed`）、串流（`stream`）、批次（`/v1/audio/speech/batch`，一次 1–32 句）〔N31〕〔N32〕。同一套也支援第二個大模型 Fun-CosyVoice3、IndexTTS-2.5〔N34〕〔N39〕。
- **限制**：vLLM 只支援 Linux，Windows 要用 WSL〔N35〕；**一個服務只跑一個模型**，設計聲音（VoiceDesign）和照參考音念（Base）是兩個檢查點、要開兩個服務〔N31〕〔N32〕。
- **替代**：SGLang-Omni（Apache-2.0，同樣是 `/v1/audio/speech`，支援 Qwen3-TTS、Fish S2-Pro、Fun-CosyVoice3 等）〔N40〕；或自己寫一層很薄的 API 包住官方的 `qwen-tts` Python 套件（Windows 原生也能跑，但沒有合批）；或社群的 Qwen3-TTS OpenAI FastAPI（Apache-2.0，Docker，主要給 Linux）〔N42〕。
- **語音辨識**（念回來比對）：同一台用 vLLM 開 Whisper（`POST /v1/audio/transcriptions`）〔N38〕，或 Speaches（MIT，faster-whisper，OpenAI 相容）〔N47〕；日文可以用 kotoba-whisper v2.0（Apache-2.0）〔N48〕。
- **我們的約定建議**：開發電腦的工具只認一個「很薄的 OpenAI 相容子集」（§7），前面放一個檢查金鑰的小閘道。這樣後面換 vLLM-Omni、SGLang-Omni 或自己寫的伺服器都不用改工具。
- **不替你決定作業系統**：Linux 和 Windows 兩條都寫在 §6。

---

## 2. 每一個大模型候選的伺服器選項

| 模型 | 官方附的 | 通用推論伺服器 | 社群包好的 | 備註 |
|---|---|---|---|---|
| **Qwen3-TTS**（Apache-2.0〔M1〕） | `qwen-tts-demo`：Gradio 網頁示範，不是 API；README 寫 vLLM-Omni「day-0」支援但「Online serving will be supported later」；另有阿里雲 DashScope 的線上 API〔N41〕 | **vLLM-Omni**：`vllm serve Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice --omni --port 8091`，VoiceDesign、Base 換檢查點名稱〔N32〕；**SGLang-Omni**：同一個 `/v1/audio/speech`〔N40〕 | groxaxo/Qwen3-TTS-Openai-Fastapi（Apache-2.0；`/v1/audio/speech`、`/v1/audio/voice-clone`、`/v1/voices`、`/health`；Docker；Linux x86_64＋Ampere 以後的 NVIDIA；作者在 RTX 3060 12 GB 測過；**沒有設計聲音的專用端點**）〔N42〕 | README 說「之後才支援線上服務」，vLLM-Omni 現在的文件已經有線上服務——兩邊說法不一，以 vLLM-Omni 的文件為準（要實測） |
| **Fun-CosyVoice 3**（Apache-2.0〔M3〕） | `runtime/python` 有 FastAPI、gRPC 的伺服器和 Docker（範例是舊的 300M 模型）；CosyVoice3 有 Triton＋TensorRT-LLM 的部署（`docker compose`）〔N43〕 | vLLM-Omni（輸出 24 kHz）〔N31〕〔N34〕；SGLang-Omni（「One reference clip; cloning, cross-lingual and instruction modes」）〔N40〕 | 沒查 | 官方的部署方式偏重 Linux＋Docker |
| **GPT-SoVITS**（MIT〔M4〕） | `api_v2.py`（FastAPI）：`GET/POST /tts`；預設綁 `127.0.0.1:9880`；**`ref_audio_path` 是伺服器上的檔案路徑**；一把全域鎖，一次只處理一個請求；`workers=1`〔N44〕 | 沒找到 | 沒查 | 沒有金鑰、沒有聲音清單；要放在閘道後面 |
| **IndexTTS 2.5**（bilibili 授權〔M8〕） | 官方是網頁示範（webui） | vLLM-Omni 的 recipe：`vllm serve IndexTeam/IndexTTS-2.5 --trust-remote-code --port 8092 --omni`；情緒用 `extra_params`（`emo_vector`、`emo_text`、`emo_audio`、`emo_alpha`）；輸出 22.05 kHz；驗證的設定是 8×H200，「Lower-memory profiles are not validated」〔N39〕 | bigsk1/index-tts-api（REST）；azhao1981/index-tts-vllm（自稱 OpenAI 相容，作者說可能還有 bug）〔N46〕 | 授權禁止用輸出改進其他 AI 模型〔M8〕：**不能拿來訓練小引擎** |
| **Fish（S2-Pro／Drama 3）** | `tools/api_server.py`：`POST /v1/tts`、`GET/POST /v1/health`、`POST /v1/references/add`、`GET /v1/references/list`、`DELETE /v1/references/delete`、`POST /v1/references/update`；`--api-key`（bearer）；`workers`（每個 worker 各載一份模型）〔N45〕 | vLLM-Omni 的文件列了 S2 Pro、Drama 3 的輸出取樣率（44.1 kHz）〔N31〕；SGLang-Omni 支援 S2-Pro、Drama 3〔N40〕 | — | S2-Pro 是 Research License（非商業）〔M5〕；Drama 3 是 35B 參數，單張 32 GB 放不下（推算）；Community License 寫「no license is granted under this Agreement to offer a Hosted Service」〔M5〕——自己用的伺服器算不算，要讀定義 |

---

## 3. 通用的推論伺服器

| 伺服器 | 授權 | 支援的語音模型（查到的） | 介面 | 作業系統 | 版本 |
|---|---|---|---|---|---|
| **vLLM-Omni** | Apache-2.0〔N34〕 | Qwen3-TTS（CustomVoice、VoiceDesign、Base）、Fun-CosyVoice3、IndexTTS-2.5、Fish S2 Pro、Drama 3 等〔N31〕〔N34〕〔N39〕 | OpenAI 相容 `POST /v1/audio/speech`＋延伸欄位；`/v1/audio/voices`；`/v1/audio/speech/batch`；WebSocket `/v1/audio/speech/stream`〔N31〕 | vLLM 本體：「OS: Linux」、「vLLM does not support Windows natively」（建議 WSL）〔N35〕 | 0.34.0（2026/11）；CUDA 用 13.2 的 wheel、Torch 2.14〔N33〕〔N34〕；Docker Hub 有 `vllm/vllm-omni` 的 nightly CUDA 映像〔N34〕 |
| **SGLang-Omni** | Apache-2.0〔N40〕 | Qwen3-TTS、Fish S2-Pro、Fish Drama 3、Fun-CosyVoice3、ZONOS2、MOSS-TTS 等〔N40〕 | `/v1/audio/speech`、`/v1/audio/speech/batch`、WebSocket；`references`（`audio_path`、`text`）〔N40〕 | 頁面沒寫；硬體表列 NVIDIA CUDA 為預設〔N40〕 | v0.2.0（2026/10），PyPI `sglang-omni`〔N40〕 |
| NVIDIA Triton＋TensorRT-LLM | （Triton 的授權沒查） | CosyVoice3 官方有部署（`docker compose`）〔N43〕 | Triton 自己的介面 | 以 Linux＋Docker 為主 | 沒查 |

**vLLM 本體**（Apache-2.0〔N37〕）也能開 Whisper 的語音辨識（下一節）。它的 `--api-key`（或 `VLLM_API_KEY`）「只保護 `/v1`、`/v2`、`/inference`、`/cohere` 開頭的路徑」，其他路徑（例如 `/invocations`）沒有保護；官方文件明寫「Do not rely on --api-key alone to secure vLLM.」〔N36〕。

---

## 4. 語音辨識（念回來比對）放在同一台

| 選項 | 授權 | 介面 | 備註 |
|---|---|---|---|
| vLLM＋`openai/whisper-large-v3` | vLLM Apache-2.0〔N37〕 | `POST /v1/audio/transcriptions`（multipart，`language`、`response_format`）；上傳上限預設 25 MB〔N38〕 | Linux |
| Speaches（以前叫 faster-whisper-server） | MIT〔N47〕 | 「OpenAI API-compatible」，faster-whisper〔N47〕 | 有 CUDA、CPU 的 Docker Compose；Windows 沒寫〔N47〕 |
| whisper.cpp 的 server | MIT〔N49〕 | `POST /inference`（multipart `file`）；`--inference-path` 可以改路徑；文件沒說 OpenAI 相容〔N49〕 | C++，Windows 也能編（沒查證） |
| **kotoba-whisper v2.0**（模型） | Apache-2.0〔N48〕 | 有 faster-whisper 版（`kotoba-tech/kotoba-whisper-v2.0-faster`）和 whisper.cpp 版〔N48〕 | 日文專用的蒸餾版；比 large-v3 快 6.3 倍；CER：JSUT 8.4（large-v3 7.1）、CommonVoice 9.2（8.5）〔N48〕 |

建議：檢查我們生成的日文，large-v3 和 kotoba-whisper 都試，挑錯誤少的（要實測）。語音辨識自己也會錯，結果只是線索。

---

## 5. 在 RTX 5090 上的條件

- **顯示卡**：RTX 5090 是 32 GB GDDR7〔N50〕；和 5080 一樣是 Blackwell，PyTorch 要 2.7 以上、CUDA 12.8 以上〔M20〕。vLLM 的預編譯程式是 CUDA 13.0（0.33 起只出 `cu130`）〔N35〕，vLLM-Omni 用 CUDA 13.2 的 wheel〔N33〕——**驅動程式要夠新，能跑 CUDA 13**（確切版本號要查，要實測）。
- **顯示記憶體**（要實測）：Qwen3-TTS 1.7B Base 的權重 3.86 GB（BF16）〔M1〕；VoiceDesign 同樣是 1.7B（推算差不多）；Fun-CosyVoice3 是 0.5B〔M3〕；kotoba-whisper 約 0.8B（BF16 約 1.5 GB，推算）〔N48〕。32 GB 放得下「Base＋VoiceDesign＋語音辨識」，但 vLLM 系的伺服器會照設定先保留顯示記憶體（IndexTTS 的 recipe 每個階段保留 0.4〔N39〕），同時開兩三個服務要逐一設上限。
- **同時處理幾個請求**：vLLM-Omni 會把請求合批，`max_num_seqs` 設大於 1 可以提高吞吐；批次端點一次 1–32 句〔N31〕。GPT-SoVITS 的 `api_v2` 一次只處理一個〔N44〕。Fish 的伺服器可以開多個 worker，但每個 worker 各載一份模型〔N45〕。
- **速度**（官方數字，硬體各不相同；5090 上的數字查不到，要實測）：
  - Qwen3-TTS：「first audio packet immediately after a single character」、端到端延遲最低 97 ms〔M1〕〔N41〕。
  - Fun-CosyVoice 3：串流延遲最低 150 ms〔M3〕。
  - Fish S2-Pro：單張 H200 上 RTF 0.195、第一段聲音約 100 ms〔M5〕。
  - GPT-SoVITS：4090 上 RTF 0.014〔M4〕。
- **Docker**：`vllm/vllm-omni`（nightly）〔N34〕；groxaxo 的 Qwen3-TTS FastAPI 有 compose，要 NVIDIA Container Toolkit 和支援 CUDA 12.8 的驅動〔N42〕；CosyVoice3 的 Triton 部署用 `docker compose`〔N43〕；Speaches 有 CUDA 的 compose〔N47〕。映像檔的大小沒查（通常數 GB 以上）。

---

## 6. 建議的組合和「要準備的清單」

### 6.1 5090 那台跑什麼

| 服務 | 模型 | 什麼時候開 | 下載（模型權重） |
|---|---|---|---|
| 照參考音念（主力） | `Qwen/Qwen3-TTS-12Hz-1.7B-Base` | 批次生成的時候一直開 | 4.54 GB〔M1〕 |
| 設計聲音 | `Qwen/Qwen3-TTS-12Hz-1.7B-VoiceDesign` | 只在設計、換聲音的時候開 | 約 4.5 GB（推算） |
| 語音辨識 | `kotoba-tech/kotoba-whisper-v2.0-faster` 或 `openai/whisper-large-v3` | 檢查的時候 | kotoba 約 1.5 GB（推算）；large-v3 沒查 |
| （選）第二個大模型 | `FunAudioLLM/Fun-CosyVoice3-0.5B-2512` | 對照、補演技 | 沒查 |
| （選）內建聲音 | `Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice` | 只有想用內建聲音時 | 約 4.5 GB（推算） |

- **第二個大模型要不要放**：建議先放 Fun-CosyVoice3（Apache-2.0、輸出可以拿去訓練小引擎、vLLM-Omni 和 SGLang-Omni 都支援）。IndexTTS 2.5 的情緒控制最細，但輸出不能拿去訓練模型〔M8〕、單卡的設定沒驗證過〔N39〕；Fish S2-Pro 是非商業授權〔M5〕。
- **加起來**：權重約 15 GB（估算），加上 Docker 映像和快取，磁碟留 50–100 GB（估算）。

### 6.2 要準備的清單

共同：
1. 這台的區域網路 IP 固定（路由器保留位址）。
2. NVIDIA 驅動程式：夠新、能跑 CUDA 13（vLLM 系）；Python 原生的路線至少要能跑 CUDA 12.8〔M20〕。
3. 防火牆：語音服務的連接埠**只允許開發電腦的 IP**，不要在路由器做連接埠轉送。
4. 一把 API 金鑰（隨機產生的長字串），兩台都放在環境變數或系統的認證管理，不寫進任何檔案（§9）。
5. 磁碟 50–100 GB（估算）。
6. Hugging Face 不用登入就能下載這些模型（都是公開的；要不要登入在你的機器上照你的習慣）。

**Linux（例如 Ubuntu）**：
- Docker＋NVIDIA Container Toolkit，跑 `vllm/vllm-omni` 的映像；或照 vLLM-Omni 的說明從原始碼安裝〔N33〕。
- 一個服務一個模型：Base、VoiceDesign、語音辨識各一個連接埠；前面放一個檢查金鑰的小閘道（例如反向代理）——因為 vLLM 的 `--api-key` 不保護所有路徑〔N36〕。

**Windows**：
- **路線一**：WSL2 裡裝 Linux，再照 Linux 的方式跑 vLLM-Omni（vLLM 官方的建議〔N35〕）。WSL2 裡用 GPU 的條件這一輪沒查，要實測。
- **路線二**：不用 vLLM，Windows 上直接用 Python 跑官方的 `qwen-tts` 套件，外面包一層自己寫的 API（試聽台的幫手在寫參考實作）。沒有合批，一次一句；FlashAttention 2 是官方「建議」不是必要〔M1〕。
- 不管哪一條，都要讓服務綁在區域網路的位址，並在 Windows 防火牆只開給開發電腦。

---

## 7. 我們需要的 API 欄位

### 7.1 最低需求（沒有就做不了）

| 需求 | 建議的欄位（照 OpenAI＋vLLM-Omni 的寫法） |
|---|---|
| 文字 → 聲音 | `POST /v1/audio/speech`，`input` |
| 日文 | `language: "Japanese"`（或 `"Auto"`；vLLM-Omni 的值要實測）〔N31〕 |
| 固定的聲音 | `voice: "<註冊過的名字>"`（Base 檢查點；先 `POST /v1/audio/voices` 註冊）或每次帶 `ref_audio`＋`ref_text`〔N31〕 |
| 格式 | `response_format: "wav"`、`sample_rate: 24000`（Qwen3-TTS 原生 24 kHz）〔N31〕 |
| 認證 | `Authorization: Bearer <金鑰>`，**所有路徑**都要（由閘道檢查） |
| 健康檢查 | `GET /health`（閘道自己回；vLLM-Omni 文件沒有專用的，可以用 `GET /v1/audio/voices` 代替〔N31〕） |
| 錯誤 | HTTP 狀態碼＋JSON 訊息；逾時要能重試 |

### 7.2 進階需求

| 需求 | 建議的欄位 | 用在哪裡 |
|---|---|---|
| 設計聲音 | `task_type: "VoiceDesign"`＋`instructions: "<描述>"`（打 VoiceDesign 的服務）〔N31〕 | 選聲音、做參考音 |
| 註冊／列出／刪除聲音 | `POST /v1/audio/voices`（`audio_sample`、`name`、`ref_text`、`consent`）、`GET /v1/audio/voices`、`DELETE /v1/audio/voices/{name}`〔N31〕 | 聲音卡 |
| 語氣指示 | `instructions: "<疲れた、小さな声で>"` | 心情標記；**Base 檢查點吃不吃這個欄位要實測** |
| 種子 | `seed`（合批時要 `seeded_isolation=true` 才可重現）〔N31〕 | 帳本記下種子，重做時同一個 take |
| 取樣 | `temperature` | 調 take |
| 批次 | `POST /v1/audio/speech/batch`（1–32 句）〔N31〕 | 批次生成 |
| 串流 | `stream: true`＋`stream_format: "audio"`、`response_format: "pcm"`〔N31〕〔N32〕 | 形式 (g)（遊戲在執行時要聲音） |
| 模型和版本 | 回應的標頭帶模型名稱、版本、種子（閘道加） | 帳本 |
| 時間戳 | 查到的伺服器**都沒有**提供每個音的時間 | 嘴型改用 uLipSync 直接分析聲音（第一版 §7.6） |

### 7.3 各個伺服器支援到哪裡

✓＝文件有寫；✗＝沒有；？＝沒查到；「要實測」＝文件有寫但細節不確定。

| 欄位 | vLLM-Omni＋Qwen3-TTS〔N31〕〔N32〕 | SGLang-Omni〔N40〕 | groxaxo FastAPI〔N42〕 | Fish 本機伺服器〔N45〕 | GPT-SoVITS `api_v2`〔N44〕 | vLLM-Omni＋IndexTTS-2.5〔N39〕 |
|---|---|---|---|---|---|---|
| 文字 | ✓ `input` | ✓ `input` | ✓ | ✓ `/v1/tts` | ✓ `text` | ✓ `input` |
| 語言 | ✓ `language` | ？ | ？ | ？ | ✓ `text_lang`（必填） | ✓ `extra_params.lang`（`ja`） |
| 固定的聲音 | ✓ `voice` | ✓ `voice` | ✓（OpenAI 的名字對應到 Qwen 的聲音） | ✓ 參考的 id（欄位名稱沒查到） | ✗（每次給伺服器上的路徑） | ✓ `voice`（上傳的） |
| 臨時給參考音 | ✓ `ref_audio`（網址、base64、`file://`）＋`ref_text` | ✓ `references` 或 `ref_audio`／`ref_text` | ✓ `/v1/audio/voice-clone` | ✓ `references`（細節沒查到） | ✓ `ref_audio_path`＋`prompt_text` | ✓ `ref_audio` |
| 註冊聲音 | ✓ `POST /v1/audio/voices` | ？ | ？ | ✓ `/v1/references/add` | ✗ | ✓（要 `consent`） |
| 列出聲音 | ✓ | ？ | ✓ `/v1/voices` | ✓ `/v1/references/list` | ✗ | ✓ |
| 刪除聲音 | ✓ | ？ | ？ | ✓ `/v1/references/delete` | ✗ | 要實測 |
| 設計聲音 | ✓（VoiceDesign 服務） | ✓ | ✗（沒有專用端點） | ✗ | ✗ | ✗ |
| 語氣指示 | ✓ `instructions` | ✓ `instructions` | ？ | 寫在文字裡的標記（`[whisper]` 等）〔M5〕 | ✗ | ✓ `extra_params` 的情緒 |
| 種子 | ✓ `seed` | ？ | ？ | ？ | ✓ `seed` | ？ |
| 格式 | wav／mp3／flac／pcm／opus | wav／mp3／flac／pcm／aac／opus | ✓（mp3 等要 FFmpeg） | ✓（串流只限 wav） | wav／raw／ogg／aac | wav |
| 取樣率 | 24 kHz（可轉 8 kHz） | ？ | ？ | 44.1 kHz（S2 Pro，vLLM-Omni 文件寫的） | ？ | 22.05 kHz |
| 串流 | ✓ SSE 或原始位元組；WebSocket | ✓；WebSocket | ？ | ✓ | ✓ `streaming_mode` | ？ |
| 批次 | ✓ 1–32 句 | ✓ | ？ | ？ | `batch_size`（一個請求裡） | ？ |
| 時間戳 | ✗ | ？ | ？ | ？（雲端版有，本機版沒查到） | ✗ | ✗ |
| 健康檢查 | 沒有專用的 | ？ | ✓ `/health` | ✓ `/v1/health` | ✗ | 沒有專用的 |
| 金鑰 | vLLM 的 `--api-key`（不保護所有路徑〔N36〕；omni 是否相同要實測） | ？ | ？ | ✓ `--api-key`（bearer） | ✗ | 同左 |
| 同時處理 | 合批（`max_num_seqs`） | ？ | ？ | 多個 worker，各載一份模型 | 一次一個 | 合批 |

---

## 8. 伺服器軟體的授權：為什麼這裡可以比較寬

- 伺服器軟體只在你自己的機器上跑，**不跟著遊戲散布**。GPL 的條件是在「散布」時才發生；AGPL 多了「透過網路提供服務」——但用這個服務的只有你自己。所以伺服器這一側用 GPL／AGPL 的軟體，不會讓遊戲要公開原始碼（條件的原文見 `voice-plan-v2.md` 的〔N28〕）。
- **但模型權重的授權照樣要看**：它決定生成的聲音能不能用、能不能散布、能不能拿去訓練小引擎（Qwen3-TTS、CosyVoice3 可以；IndexTTS 不行〔M8〕；Fish S2-Pro 非商業〔M5〕）。
- Fish 的 Community License 有一句「no license is granted under this Agreement to offer a Hosted Service, regardless of purpose or revenue」〔M5〕——「Hosted Service」的定義這一輪沒讀到，自己用的伺服器算不算要確認。
- 這一份列的伺服器軟體：vLLM-Omni Apache-2.0〔N34〕、vLLM Apache-2.0〔N37〕、SGLang-Omni Apache-2.0〔N40〕、groxaxo FastAPI Apache-2.0〔N42〕、GPT-SoVITS MIT〔M4〕、Speaches MIT〔N47〕、whisper.cpp MIT〔N49〕。

---

## 9. 安全（約定裡要寫進去的）

1. **只在區域網路**：服務綁在區域網路的位址；防火牆只開給開發電腦的 IP；路由器不做連接埠轉送。GPT-SoVITS 預設只綁 `127.0.0.1`〔N44〕——改綁之前一定要先有閘道和防火牆。
2. **每個請求都帶金鑰**：`Authorization: Bearer <金鑰>`。vLLM 的 `--api-key` 不保護所有路徑〔N36〕，所以前面要放一個「所有路徑都檢查金鑰」的閘道。
3. **送出去的只有台詞和參數**：日文、聲音的名字、語氣、種子、格式。不送檔案路徑、使用者名字、專案名稱、Unity 的任何東西。參考音只送一次（是合成出來的聲音，不是任何人的錄音）。
4. **金鑰不寫進任何檔案**：放在兩台的環境變數或系統的認證管理；不進版本控制、不進 Unity 專案、不進遊戲的建置。
5. 伺服器的紀錄檔會留下台詞——在你自己的機器上，沒關係，但不要把紀錄檔分享出去。

---

## 10. 這一份新增的來源（查證日期 2026-12-10）

**N31 vLLM-Omni 的 Speech API**（https://docs.vllm.ai/projects/vllm-omni/en/latest/serving/speech_api/ ；頁面日期 2026-12-09）
- 欄位：`input`、`model`、`voice`、`response_format`（wav、mp3、flac、pcm、opus）、`speed`、`sample_rate`（Qwen3-TTS 8000 或 24000）、`task_type`（`CustomVoice`、`VoiceDesign`、`Base`）、`instructions`、`language`（預設 `"Auto"`）、`max_new_tokens`、`temperature`、`seed`、`ref_audio`（HTTP 網址、base64 data URL、`file://`）、`ref_text`、`x_vector_only_mode`、`stream`、`stream_format`。
- `seed`：合批時要重現，需要 WebSocket 的 `seeded_isolation=true`。
- 聲音：`GET /v1/audio/voices`、`POST /v1/audio/voices`（multipart：`audio_sample`、`consent`、`name`，可選 `ref_text`、`speaker_description`）、`DELETE /v1/audio/voices/{name}`。
- 批次：`POST /v1/audio/speech/batch` 1–32 筆；WebSocket `/v1/audio/speech/stream`。
- 沒有專用的健康檢查端點（疑難排解建議用 `GET /v1/audio/voices`）。
- 輸出取樣率：Qwen3-TTS 24 kHz；Fish Speech S2 Pro、Fish Audio Drama 3 44.1 kHz；CosyVoice3 24 kHz。
- 「TTS model did not produce audio output」通常是 task type 和檢查點不合。

**N32 vLLM-Omni 的 TTS 線上服務範例**（https://docs.vllm.ai/projects/vllm-omni/en/latest/user_guide/examples/online_serving/text_to_speech/ ）
- `vllm serve Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice --omni --port 8091`；`./qwen3_tts/run_server.sh VoiceDesign`、`./qwen3_tts/run_server.sh Base`。
- 設計聲音用 `--task-type VoiceDesign` 和 `--instructions`；照參考音念用 `--task-type Base`、`--ref-audio`、`--ref-text`。
- 「For Qwen3-TTS, uploaded voices are Base voice-cloning inputs and require a Base checkpoint.」
- 串流範例：`"stream": true, "stream_format": "audio", "response_format": "pcm"`；串流時不支援 `speed`。
- 每個變體（CustomVoice、VoiceDesign、Base）各自一個檢查點、各自啟動。

**N33 vLLM-Omni 的安裝**（https://docs.vllm.ai/projects/vllm-omni/en/latest/getting_started/installation/ ）
- 「CUDA uses the commit-scoped CUDA 13.2 wheel.」；CUDA 的 Dockerfile 針對「Torch 2.14 runtime」；從原始碼安裝 `uv pip install -e '.[dev,demo]'`；作業系統沒寫。

**N34 vLLM-Omni 的 GitHub**（https://github.com/vllm-project/vllm-omni ）
- Apache License 2.0；0.34.0（2026/11，對應 vLLM 0.34.0）；README 列的 TTS：Qwen3-TTS、Tencent AuK、Breeze-TTS-2、CosyVoice3、Chatterbox；Docker Hub `vllm/vllm-omni` 有 nightly 的 CUDA 映像。

**N35 vLLM 的 GPU 安裝**（https://docs.vllm.ai/en/latest/getting_started/installation/gpu.html ）
- 「OS: Linux」；「vLLM does not support Windows natively」（建議 WSL 或社群的分支）；Python 3.11–3.14；compute capability 7.5 以上；預編譯是 CUDA 13.0，0.33.0 只出 `cu130`；Blackwell 至少 CUDA 12.8。

**N36 vLLM 的 `--api-key`**（https://docs.vllm.ai/en/latest/serving/online_serving/openai_compatible_server/ ，搜尋摘要；Red Hat 的參數說明 https://docs.redhat.com/en/documentation/red_hat_ai_inference_server/3.2/html-single/vllm_server_arguments/index ）
- 「If provided, the server will require this key to be presented in the header.」；最新的文件說它只驗證 `/v1`、`/v2`、`/inference`、`/cohere` 開頭的路徑，`/invocations` 等沒有；「Do not rely on --api-key alone to secure vLLM.」

**N37 vLLM 的授權**（https://github.com/vllm-project/vllm ；API 回傳 SPDX `Apache-2.0`）

**N38 vLLM 的語音辨識**（https://docs.vllm.ai/en/latest/serving/online_serving/speech_to_text/ ，搜尋摘要）
- `pip install vllm[audio]`；`vllm serve openai/whisper-large-v3`；`POST /v1/audio/transcriptions`（multipart）；`VLLM_MAX_AUDIO_CLIP_FILESIZE_MB` 預設 25 MB。

**N39 vLLM 的 IndexTTS-2.5 recipe**（https://recipes.vllm.ai/IndexTeam/IndexTTS-2.5 ）
- 「served through vLLM-Omni's OpenAI-compatible speech API」；需要 vLLM 0.27.0 以上；`vllm serve IndexTeam/IndexTTS-2.5 --trust-remote-code --port 8092 --omni`；`POST /v1/audio/voices` 要 `consent`；`extra_params.lang` 含 `ja`；情緒 `emo_vector`（happy、angry、sad、afraid、disgusted、melancholic、surprised、calm）、`use_emo_text`＋`emo_text`、`emo_audio`、`emo_alpha`；標準設定每個階段保留 0.4 的顯示記憶體；「Lower-memory profiles are not validated」；驗證的設定是 8× H200；輸出 22.05 kHz；日文的數字、日期要先寫成文字。

**N40 SGLang-Omni**（文件 https://sgl-project.github.io/sglang-omni/_sources/basic_usage/tts.md ；GitHub https://github.com/sgl-project/sglang-omni ）
- Apache-2.0；v0.2.0（2026/10），`uv pip install --prerelease=allow "sglang-omni==0.2.0"`。
- 「Use the OpenAI-compatible `/v1/audio/speech` interface to synthesize text.」；`/v1/audio/speech/batch`；WebSocket `/v1/audio/speech/stream`；`references` 每一筆有 `audio_path`、`text`，`ref_audio`／`ref_text` 是第一筆的簡寫；Qwen3-TTS 的 VoiceDesign 要 `"task_type": "VoiceDesign"` 和非空的 `instructions`。
- 支援：Qwen3-TTS、Fish Speech S2-Pro、Fish Audio Drama 3、Fun-CosyVoice3、ZONOS2、MOSS-TTS、Higgs Audio v3、Voxtral TTS 等。

**N41 Qwen3-TTS 的 README（服務的部分）**（https://github.com/QwenLM/Qwen3-TTS ）
- 「simply install the `qwen-tts` package and run `qwen-tts-demo`」（Gradio 示範）；vLLM-Omni「day-0」支援，「Online serving will be supported later」；DashScope 有即時 API；「a single model supports both streaming and non-streaming generation」；「can output the first audio packet immediately after a single character is input」。

**N42 groxaxo/Qwen3-TTS-Openai-Fastapi**（https://github.com/groxaxo/Qwen3-TTS-Openai-Fastapi ）
- 「This repository's API and deployment additions retain the Apache-2.0 license.」；從 QwenLM/Qwen3-TTS 分出來；端點 `/v1/audio/speech`、`/v1/audio/voice-clone`（要 Base）、`/v1/models`、`/v1/voices`、`/health`、`/docs`；沒有設計聲音的專用端點；Docker compose 要 NVIDIA Container Toolkit 和支援 CUDA 12.8 的驅動；Linux x86_64、Ampere 以後；「Tested on an RTX 3060 12 GB」；Python 3.10–3.12；沒有 release。

**N43 CosyVoice 的部署**（官方 https://github.com/FunAudioLLM/CosyVoice 的 `runtime/`，搜尋摘要，內容來自鏡像）
- `runtime/python` 可以建 Docker、跑 gRPC 或 FastAPI 的伺服器（範例是 CosyVoice-300M）；CosyVoice3 有 Triton＋TensorRT-LLM 的部署（`docker compose -f docker-compose.cosyvoice3.yml up`）。

**N44 GPT-SoVITS 的 `api_v2.py`**（https://github.com/RVC-Boss/GPT-SoVITS/blob/main/api_v2.py ）
- 端點：`GET/POST /tts`、`GET /control`、`GET /set_gpt_weights`、`GET /set_sovits_weights`（還有沒寫進說明的 `GET /set_refer_audio`）。
- `/tts` 必填：`text`、`text_lang`、`ref_audio_path`、`prompt_lang`；其他：`prompt_text`、`top_k`、`top_p`、`temperature`、`text_split_method`、`batch_size`、`speed_factor`、`streaming_mode`、`seed`、`media_type`（wav、raw、ogg、aac）等。
- 預設 `127.0.0.1`、連接埠 `9880`；一把全域鎖（`_tts_pipeline_lock`）讓請求排隊，串流期間一直佔著；uvicorn `workers=1`。

**N45 Fish Speech 的本機伺服器**（https://github.com/fishaudio/fish-speech/blob/main/tools/server/views.py 、 https://github.com/fishaudio/fish-speech/blob/main/tools/api_server.py ）
- 路由：`/ui`、`/v1/health`、`GET /v1/tts/defaults`、`POST /v1/vqgan/encode`、`POST /v1/vqgan/decode`、`POST /v1/tts`、`POST /v1/references/add`（`id`、`audio`、`text`）、`GET /v1/references/list`、`DELETE /v1/references/delete`、`POST /v1/references/update`。
- 串流要 WAV；`--api-key` 用 bearer 驗證，錯了回 401；`workers` 每個各自一份記憶體（模型不共用）。

**N46 IndexTTS 的社群伺服器**（https://github.com/bigsk1/index-tts-api 、 https://github.com/azhao1981/index-tts-vllm ，搜尋摘要）
- index-tts-api：FastAPI 的 REST；index-tts-vllm：加了 `/audio/speech`、`/audio/voices`，作者說 OpenAI 相容的介面「may still have bugs」。授權、維護狀況沒查。

**N47 Speaches**（https://github.com/speaches-ai/speaches ）
- MIT；「an OpenAI API-compatible server supporting streaming transcription, translation, and speech generation」；STT 用 faster-whisper，TTS 用 kokoro、piper；有 `compose.cuda.yaml`、`compose.cpu.yaml`；Windows 沒寫。

**N48 kotoba-whisper v2.0**（https://huggingface.co/kotoba-tech/kotoba-whisper-v2.0 ）
- 「License: apache-2.0」；Whisper large-v3 的編碼器＋兩層解碼器，用 ReazonSpeech 訓練；756M 參數（large-v3 1550M）；「6.3x faster than large-v3」；CER：CommonVoice 8 9.2（large-v3 8.5）、JSUT Basic 5000 8.4（7.1）、ReazonSpeech 11.6（14.9）；有 `kotoba-tech/kotoba-whisper-v2.0-faster` 和 whisper.cpp 版。

**N49 whisper.cpp 的 server**（https://github.com/ggml-org/whisper.cpp/tree/master/examples/server ；授權 API 回傳 SPDX `MIT`）
- 「Simple http server.」；`/inference`（multipart `file`、`temperature`、`response_format` 等）、`/load`；`--inference-path`；語言用啟動參數 `-l`。

**N50 RTX 5090 的規格**（https://www.nvidia.com/en-us/geforce/graphics-cards/50-series/rtx-5090/ ，搜尋摘要）
- 32 GB GDDR7、512-bit。
