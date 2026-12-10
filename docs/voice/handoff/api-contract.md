# 語音伺服器的 API 約定（voicelab speech API，草稿 v0.1）

> 寫於 2026-12-10。這份約定說明「開發用的電腦」要向「跑語音模型的伺服器」要什麼。
> 對齊兩個現成的介面，讓不同的伺服器軟體都接得上：
> - **OpenAI 的 Audio API**（`POST /v1/audio/speech`、`POST /v1/audio/transcriptions`、`GET /v1/models`）。
> - **vLLM-Omni 的 Speech API 擴充欄位**（`task_type`、`language`、`seed`、`ref_audio`、`ref_text`、`POST /v1/audio/voices`…，欄位名稱一字不改）。
>
> 在這兩個之外，本約定另外加了幾個「voicelab 擴充」（標 ★）：用文字設計聲音並存成有名字的聲音、健康檢查的內容、回應標頭裡的種子和耗時、請求編號。
> 用戶端內部只認自己的一套操作（§8），每一種伺服器寫一個「轉接」（adapter），所以伺服器不完全符合也接得上，只是少了某些功能。
>
> **建議的部署**：在跑模型的那台，對外的永遠是參考實作 voicelab-server（檢查金鑰、補齊 ★ 的部分）；後面可以是 vLLM-Omni（閘道模式，vLLM 只聽 127.0.0.1）或直接載入官方的 qwen-tts 套件。這樣用戶端只要一個轉接（voicelab），換伺服器軟體不用改工具。

### 這份約定和實作的關係（2026-12-10）

| 東西 | 在哪裡 | 測過嗎 |
|---|---|---|
| 參考實作 voicelab-server | 交接包 `server/` | HTTP 層、金鑰、錯誤、暫存、排隊：測過（測試音調後端、小引擎後端、閘道＋假的 vLLM-Omni） |
| Qwen3-TTS 後端（官方 qwen-tts 套件） | `server/voicelab_server/backends/qwen3_tts.py` | **沒測**（開發電腦不能載入大模型） |
| vLLM-Omni 閘道後端 | `server/voicelab_server/backends/vllm_omni.py` | 只對照官方欄位寫的**假的 vLLM-Omni** 測過 |
| 自我檢查 | 交接包 `selfcheck/selfcheck.py` | 對上面三種測過 |
| 用戶端的轉接 voicelab／vllm-omni／openai | 開發電腦那一側（不在交接包裡） | voicelab、vllm-omni（對假的）測過；openai 沒測 |

## 0. 名詞

| 詞 | 意思 |
|---|---|
| 伺服器 | 跑語音模型、提供 HTTP API 的程式（在另一台機器上） |
| 用戶端 | 開發電腦上的批次工具：讀台詞 → 呼叫 API → 存聲音檔 → 記帳本 → 檢查 → 試聽頁 |
| 後端（backend） | 伺服器裡實際跑模型的那一層，可以換（例：Qwen3-TTS） |
| 轉接（adapter） | 用戶端把自己的操作翻譯成某一種伺服器的 HTTP 請求的那一層 |
| 聲音（voice） | 一個有名字、固定的說話者。來源只能是：①用文字描述設計出來的合成聲音；②模型官方內建、授權允許的聲音 |
| 種子（seed） | 隨機數的起點。同樣的輸入＋同樣的種子＋同樣的模型版本，應該得到同樣（或幾乎一樣）的聲音 |

## 1. 共通規則

### 1.1 位址、格式

- 基本網址：`http://<伺服器的區域網路位址>:<連接埠>`。只在區域網路使用；不對外網開放。
- 請求和 JSON 回應一律 UTF-8。日文用原本的字（不做跳脫也可以）。
- 版本：回應標頭 `x-voicelab-api-version: 0.1`（★）。

### 1.2 金鑰

- 伺服器設了金鑰時，**每個端點**都要帶：`Authorization: Bearer <金鑰>`（和 OpenAI 一樣）。
- 金鑰由伺服器那一側產生，用環境變數或不進版本控制的檔案提供；不寫進任何會提交的檔案、不寫進記錄。
- 沒帶或錯誤 → `401`。

### 1.3 送出去的東西（隱私）

- 請求裡只有：台詞的文字、語言、聲音的名字、語氣的描述、種子和生成參數、（註冊聲音時）合成出來的參考音。
- **不送**：用戶端電腦上的路徑、使用者的名字、專案或遊戲的名字、帳號。聲音的名字用中性的代號（例 `vl-d1`）。

### 1.4 錯誤的格式（和 OpenAI 一樣）

```json
{"error": {"message": "voice 'vl-d9' not found", "type": "not_found_error", "param": "voice", "code": "voice_not_found"}}
```

| 狀態碼 | `type` | 什麼時候 | 用戶端怎麼做 |
|---|---|---|---|
| 400 | `invalid_request_error` | 欄位不合法（空的 `input`、不支援的格式、`stream: true`、語言不支援） | 不重試，記錄錯誤 |
| 401 | `authentication_error` | 沒帶金鑰或金鑰錯 | 不重試，停下整批 |
| 404 | `not_found_error` | 不認得的 `model`、`voice` | 不重試 |
| 409 | `conflict_error` | 註冊的聲音名字已經存在（沒有要求覆蓋） | 不重試 |
| 413 | `invalid_request_error` | 文字或上傳的檔案太大 | 不重試 |
| 429 | `rate_limit_error` | 排隊的請求太多 | 照 `Retry-After` 等，再重試 |
| 500 | `server_error` | 伺服器內部錯誤（例如模型丟例外） | 重試（有上限） |
| 503 | `unavailable_error` | 模型還在載入、暫時不能服務 | 照 `Retry-After` 等，再重試 |
| 504 | `timeout_error` | 生成超過伺服器的上限 | 重試一次；再失敗就記錄 |

FastAPI 這一類框架預設對欄位驗證錯誤回 `422`；本約定的參考實作改成回 `400`。用戶端兩個都當成「不重試」。

### 1.5 逾時和重試（用戶端）

- 連線逾時 10 秒；讀取逾時可設定（大模型預設 240 秒，小引擎 60 秒）。
- 會重試的情況：連不上、連線中斷、讀取逾時、`429`、`500`、`502`、`503`、`504`。最多 4 次，指數退避（1、2、4、8 秒，加一點隨機），有 `Retry-After` 就照它。
- **請求編號**（★）：用戶端每個請求帶 `X-Request-Id`（由「這一個聲音檔的輸入」算出來的雜湊值，重試時不變）。伺服器**應該**把最近完成的結果照編號暫存（只放記憶體），同一個編號再來就直接回同一份聲音，並加標頭 `x-voicelab-cached: true`。這樣「伺服器做完了、回傳時斷線」重試時不會再生成一次。

### 1.6 伺服器的記錄

- 每個請求只記：時間、請求編號、端點、狀態碼、字數、聲音的秒數、生成的秒數。
- **不記**：台詞全文、聲音內容、金鑰、用戶端的任何資訊。
- 伺服器只保存「註冊的聲音」（參考音和描述）；生成的聲音不落地（請求編號的暫存只在記憶體裡）。

### 1.7 上限（參考實作的預設值，可以改）

| 項目 | 上限 |
|---|---|
| `input` | 2,000 字 |
| `ref_audio`、上傳的參考音 | 10 MB |
| 語音辨識的檔案 | 25 MB |
| 排隊中的請求 | 32 個（超過回 `429`） |
| 一次生成 | 300 秒（超過回 `504`） |

---

## 2. 最低需求（第一級）：丟文字進去，拿回聲音檔

**只要有這一個端點，用戶端就能用**（例如 OpenAI 相容的現成伺服器）。

### `POST /v1/audio/speech`

請求（JSON）：

| 欄位 | 型別 | 必填 | 預設 | 說明 |
|---|---|---|---|---|
| `input` | string | 是 | — | 要念的文字（1–2,000 字） |
| `model` | string | 否 | 伺服器的預設模型 | 模型的代號（`GET /v1/models` 列出的 `id`） |
| `voice` | string | 視模型 | 伺服器的預設聲音 | 聲音的名字（內建或註冊的） |
| `response_format` | string | 否 | `wav` | `wav`（**一定要支援**）；`flac`、`pcm`（應該支援）；`mp3`、`opus`（可以支援） |
| `speed` | number | 否 | `1.0` | 0.25–4.0。模型不支援時見 §3.1 的「忽略的欄位」 |
| `instructions` | string | 否 | `""` | 語氣、情緒的描述（OpenAI 的欄位名） |

回應：

- `200`，本體是聲音檔，`Content-Type` 是 `audio/wav`（或對應的格式）。
- `pcm` 是 16 位元、有號、小端序、單聲道，取樣率看 `x-audio-sample-rate`。
- 錯誤見 §1.4。

例：

```bash
curl -X POST "$URL/v1/audio/speech" -H "Authorization: Bearer $KEY" -H "Content-Type: application/json" \
  -d '{"model":"qwen3-tts","input":"また明日。","voice":"vl-d1","response_format":"wav"}' --output out.wav
```

### `GET /v1/models`（最低需求裡是「最好有」）

OpenAI 的格式：`{"object":"list","data":[{"id":"qwen3-tts","object":"model","owned_by":"..."}]}`。

---

## 3. 進階需求（第二級）：品質和流程會好很多

### 3.1 `POST /v1/audio/speech` 的擴充欄位（和 vLLM-Omni 同名）

| 欄位 | 型別 | 預設 | 說明 |
|---|---|---|---|
| `language` | string | `"Auto"` | `"Japanese"`（vLLM-Omni／Qwen3-TTS 的寫法）。參考實作也接受 `"ja"` |
| `task_type` | string | 自動判斷 | `"Base"`（照註冊的聲音／參考音念）、`"VoiceDesign"`（照 `instructions` 的描述設計聲音直接念）、`"CustomVoice"`（模型內建的聲音）。沒給時：`voice` 是註冊的聲音 → `Base`；沒有 `voice` 但有 `instructions` → `VoiceDesign` |
| `seed` | integer | 伺服器隨機挑 | 0–2147483647。伺服器在回應標頭 `x-voicelab-seed` 回報**實際用的種子**（★），沒給種子時也要回報，之後才能重現 |
| `sample_rate` | integer | 模型原生 | 要求重新取樣 |
| `ref_audio` | string | — | 臨時的參考音（不註冊）：`data:audio/wav;base64,...`。vLLM-Omni 也接受 http 網址；**參考實作只接受 data URI**（伺服器不替人去抓網址） |
| `ref_text` | string | — | `ref_audio` 的逐字稿（有它品質較好） |
| `x_vector_only_mode` | boolean | `false` | 只用說話者特徵、不用逐字稿 |
| `max_new_tokens` | integer | 模型預設 | 生成長度的上限（防止卡住一直念） |
| `extra_params` | object | — | 模型專屬的生成參數，例：`{"temperature":0.9,"top_p":1.0,"top_k":50,"repetition_penalty":1.05}`。參考實作只接受白名單裡的鍵 |
| `temperature`、`top_p`、`top_k`、`repetition_penalty` | number | 模型預設 | `extra_params` 同名鍵的別名（vLLM-Omni 新版文件把 `temperature` 放在最上層；穩定版文件的欄位表沒有它）。兩邊都給時以 `extra_params` 為準 |
| `stream` | boolean | `false` | 本約定 v0.1 不用串流；`true` 回 `400` |

**忽略的欄位**（★）：模型不支援的欄位（例：Qwen3-TTS 的 `Base` 不吃 `instructions`；沒有語速控制的模型收到 `speed≠1`），伺服器**不報錯、照常生成**，在標頭 `x-voicelab-ignored` 列出被忽略的欄位（逗號分隔）。用戶端把它記進帳本、在試聽頁標出來。

**回應標頭**：

| 標頭 | 來源 | 說明 |
|---|---|---|
| `x-audio-sample-rate`、`x-audio-channels`、`x-audio-duration-seconds` | vLLM-Omni | 取樣率、聲道、秒數 |
| `x-voicelab-seed` ★ | | 實際用的種子 |
| `x-voicelab-model` ★ | | 模型的代號和版本（例 `Qwen/Qwen3-TTS-12Hz-1.7B-Base@fd4b254`） |
| `x-voicelab-task-type` ★ | | 實際走的模式 |
| `x-voicelab-generation-seconds` ★ | | 模型生成花的秒數（不含排隊）——用來算速度 |
| `x-voicelab-queue-seconds` ★ | | 排隊等了幾秒 |
| `x-voicelab-ignored` ★ | | 被忽略的欄位 |
| `x-voicelab-request-id` ★ | | 請求編號（回傳用戶端給的，沒給就伺服器產生） |
| `x-voicelab-cached` ★ | | `true` 表示是照請求編號暫存回傳的 |

**重現性**：同一台伺服器、同一個模型版本、同樣的輸入和種子，應該得到同樣的聲音。顯示卡的運算不一定完全可重現；伺服器在 `GET /health` 的 `deterministic` 欄位老實寫（`true`／`false`／`"unknown"`），自我檢查會實際比對兩次的結果。vLLM-Omni 合批時要重現，文件說要在 WebSocket 設定 `seeded_isolation=true`（本約定不用合批，一次一句）。小引擎 Supertonic 3 在開發電腦上實測：同樣的輸入兩次長度一樣、波形不一樣（它的生成有隨機性，種子不影響）。

### 3.2 聲音的管理（和 vLLM-Omni 同格式）

**`GET /v1/audio/voices`** → 

```json
{"voices": ["vl-d1"],
 "uploaded_voices": [{"name": "vl-d1", "consent": "synthetic:voice-design", "created_at": 1765350000,
                      "mime_type": "audio/wav", "file_size": 312044, "ref_text": "…", "speaker_description": "…",
                      "source": "designed", "design": {"description": "…", "seed": 1234, "model": "…"}}]}
```

`source`、`design` 是 ★ 擴充（vLLM-Omni 沒有）。

**`POST /v1/audio/voices`**（multipart，註冊一段參考音）：

| 欄位 | 必填 | 說明 |
|---|---|---|
| `audio_sample` | 是 | 參考音檔（wav、flac；≤ 10 MB） |
| `name` | 是 | 聲音的名字：英數、`-`、`_`，1–64 字 |
| `consent` | 是 | vLLM-Omni 的「同意紀錄編號」。**本約定規定填 `synthetic:<說明>`**，表示參考音是合成出來的、不是真人錄音。參考實作預設**只接受 `synthetic:` 開頭的值** |
| `ref_text` | 否 | 參考音的逐字稿（有它品質較好） |
| `speaker_description` | 否 | 聲音的描述（只存起來，回傳給列表） |

回應 `201`：`{"success": true, "voice": {…同上…}}`。名字已存在 → `409`（參考實作可以帶 `overwrite=true` 覆蓋）。

**`DELETE /v1/audio/voices/{name}`** → `{"success": true}`；沒有 → `404`。

**`GET /v1/audio/voices/{name}/sample`** ★ → 存著的參考音（`audio/wav`）。用戶端拿它放進試聽頁、交給第二個大模型當參考音。

### 3.3 用文字設計聲音 ★ `POST /v1/audio/voices/design`

一步做完「用描述設計 → 存成有名字的聲音」，之後 `voice` 填這個名字就是固定的聲音。

請求（JSON）：

| 欄位 | 必填 | 說明 |
|---|---|---|
| `name` | 是 | 新聲音的名字（同 §3.2） |
| `description` | 是 | 聲音的描述（自然語言；**要寫明年齡，例：24 歲的成年女性**） |
| `ref_text` | 是 | 設計時要念的那一句（會變成這個聲音的參考音和逐字稿；5–15 秒的長度最好） |
| `language` | 否 | 同 §3.1 |
| `seed` | 否 | 同 §3.1（同樣的描述換種子會得到不同的人） |
| `overwrite` | 否 | 預設 `false` |
| `extra_params` | 否 | 同 §3.1 |

回應 `201`：

```json
{"success": true,
 "voice": {"name": "vl-d1", "source": "designed", "...": "同 §3.2"},
 "sample": {"format": "wav", "sample_rate": 24000, "duration_seconds": 7.4, "audio_base64": "UklGR..."},
 "seed": 1234, "generation_seconds": 5.1}
```

Qwen3-TTS 的做法（官方建議的流程）：VoiceDesign 模型照描述念 `ref_text` → 這段聲音和 `ref_text` 交給 Base 模型做成「照這個聲音念」的提示 → 之後 `task_type: "Base"`、`voice: "vl-d1"` 都用它。

**vLLM-Omni 沒有這個端點**：用戶端的 vllm-omni 轉接用兩台（或兩個連接埠的）伺服器模擬——對 VoiceDesign 那一台 `POST /v1/audio/speech`（`task_type: "VoiceDesign"`、`instructions`＝描述、`input`＝`ref_text`）拿到聲音，再對 Base 那一台 `POST /v1/audio/voices` 註冊。

### 3.4 健康檢查 ★ `GET /health`

- 可以服務：`200`；模型還在載入：`503`＋`Retry-After`。本體：

```json
{"status": "ok", "api_version": "0.1",
 "server": {"name": "voicelab-server", "version": "0.1.0"},
 "capabilities": ["speech", "instructions", "seed", "voices.list", "voices.upload", "voices.design", "transcriptions"],
 "models": [{"id": "qwen3-tts", "task_types": ["VoiceDesign", "Base"], "loaded": true, "sample_rate": 24000,
             "languages": ["Japanese", "..."], "revision": "...", "license": "Apache-2.0"}],
 "deterministic": "unknown",
 "gpu": {"name": "...", "memory_total_mb": 32607, "memory_used_mb": 11234, "torch_allocated_mb": 9800, "torch_max_allocated_mb": 10400},
 "queue": {"waiting": 0, "max": 32},
 "process": {"rss_mb": 5200}}
```

vLLM 系列的 `/health` 只回 `200`、沒有本體：轉接把它當成 `status: ok`、其他欄位不知道。

### 3.5 語音辨識（念回來比對用）`POST /v1/audio/transcriptions`

OpenAI 的格式（multipart）：`file`（必填）、`model`、`language`（例 `ja`）、`response_format`（`json` 預設、`text`、`verbose_json`）、`temperature`。

回應：`{"text": "..."}`；`verbose_json` 另外有 `language`、`duration`、`segments`（`start`、`end`、`text`、`avg_logprob`、`no_speech_prob`）。

可以在同一台伺服器，也可以是另一個服務（用戶端可以分開設定網址）；用戶端也能在開發電腦上用 CPU 自己跑小的辨識模型，所以這一項不是必要的。

### 3.6 每個音的時間（做嘴型用；保留，v0.1 不要求）

目前的大模型多半給不出來。保留的寫法：`POST /v1/audio/speech` 帶 `"return_timestamps": true`，伺服器若支援，改回 JSON：`{"audio_base64", "format", "sample_rate", "timestamps": [{"text", "start", "end"}]}`；不支援就忽略（列在 `x-voicelab-ignored`）。遊戲裡的嘴型可以改用分析聲音檔的方式（例如 uLipSync），不依賴這一項。

---

## 4. 一次看完：端點和等級

| 端點 | 第一級 | 第二級 | OpenAI | vLLM-Omni | 參考實作 |
|---|---|---|---|---|---|
| `POST /v1/audio/speech`（基本欄位） | ✔ | ✔ | ✔ | ✔ | ✔ |
| 同上的擴充欄位（§3.1） | | ✔ | ✕ | ✔ | ✔ |
| 回應標頭 ★（種子、耗時、忽略的欄位） | | ✔ | ✕ | 部分（取樣率、秒數） | ✔ |
| `GET /v1/models` | 最好有 | ✔ | ✔ | 沒寫在文件 | ✔ |
| `GET/POST/DELETE /v1/audio/voices` | | ✔ | ✕ | ✔ | ✔ |
| `GET /v1/audio/voices/{name}/sample` ★ | | ✔ | ✕ | ✕ | ✔ |
| `POST /v1/audio/voices/design` ★ | | ✔ | ✕ | ✕（轉接模擬） | ✔ |
| `GET /health`（JSON） ★ | | ✔ | ✕ | 只有 200 | ✔ |
| `POST /v1/audio/transcriptions` | | 可以沒有 | ✔ | 另一個服務 | ✔（選配） |
| `X-Request-Id` 暫存 ★ | | 最好有 | ✕ | ✕ | ✔ |
| 金鑰 `Authorization: Bearer` | 建議 | 建議 | ✔ | vLLM 的 `--api-key`（要實測） | ✔ |

## 5. 安全（伺服器那一側）

1. 預設只綁 `127.0.0.1`。要給區域網路用，明確指定區域網路的位址；**沒有設金鑰就拒絕綁非本機的位址**（參考實作的行為）。
   vLLM 的 `--api-key` 只保護 `/v1`、`/v2`、`/inference`、`/cohere` 開頭的路徑，官方文件寫 "Do not rely on --api-key alone to secure vLLM."——所以 vLLM 系的服務只聽 `127.0.0.1`，對外由參考實作（每個路徑都檢查金鑰）出面。
2. 不設任何對外的通道（轉發、隧道、公開分享連結）。防火牆只開給區域網路。
3. 不替請求去抓外部網址（`ref_audio` 只收 data URI）。
4. 記錄只寫 §1.6 的內容。
5. 收到的台詞不送到任何外部服務。

## 6. 版本相容

- 新增欄位或端點不改版本的主號；用戶端忽略不認得的欄位和標頭。
- 改既有欄位的意思才升主號。`GET /health` 的 `api_version` 給用戶端判斷。

## 7. 和現成伺服器的對照（轉接要處理的差異）

| 項目 | 本約定 | vLLM-Omni（Speech API 文件，2026-11） | 一般的 OpenAI 相容伺服器 |
|---|---|---|---|
| 一台伺服器幾個模型 | 參考實作：一個行程同時放 VoiceDesign＋Base | 一個 `vllm serve` 一個模型 → 設計和照參考音念要兩個連接埠 | 看軟體 |
| 設計聲音 | `POST /v1/audio/voices/design` | 用 VoiceDesign 那一台的 `/v1/audio/speech` ＋ Base 那一台的 `POST /v1/audio/voices` | 通常沒有 |
| 語言的寫法 | `Japanese`（也收 `ja`） | `Japanese` | 通常沒有這個欄位 |
| 實際用的種子 | `x-voicelab-seed` | 沒有（要自己給種子才知道） | 沒有 |
| 生成耗時 | `x-voicelab-generation-seconds` | 沒有（用戶端用總耗時估） | 沒有 |
| 健康檢查 | `GET /health` JSON | `200` 沒有本體 | 不一定 |

## 8. 用戶端內部的操作（轉接要實作的）

| 操作 | 意思 | voicelab 轉接 | vllm-omni 轉接 | openai 轉接 |
|---|---|---|---|---|
| `health()` | 伺服器能不能用、有哪些能力 | `GET /health` | `GET /health`（只看 200）＋`GET /v1/audio/voices` | `GET /v1/models` |
| `list_models()` | 模型 | `GET /v1/models` | 同左（可能沒有） | 同左 |
| `list_voices()` | 聲音 | `GET /v1/audio/voices` | 同左 | 不支援 |
| `design_voice(name, description, ref_text, language, seed)` | 設計並註冊 | `POST /v1/audio/voices/design` | 兩步模擬（§3.3） | 不支援 |
| `upload_voice(name, audio, ref_text, description)` | 註冊參考音 | `POST /v1/audio/voices` | 同左 | 不支援 |
| `voice_sample(name)` | 拿回參考音 | `GET /v1/audio/voices/{name}/sample` | 用戶端自己留著設計時拿到的那份 | 不支援 |
| `synthesize(text, voice, language, instructions, seed, task_type, ...)` | 念 | `POST /v1/audio/speech` | 同左（依 `task_type` 送到對應的那一台） | 只送基本欄位 |
| `transcribe(audio, language)` | 念回來 | `POST /v1/audio/transcriptions` | 另設網址 | 同左 |

用戶端照 `health()` 回報的能力決定要做哪些區（例：沒有 `voices.design` 就不做「聲音的方向」那一區，試聽頁寫原因）。
