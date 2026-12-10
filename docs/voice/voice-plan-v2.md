# 她的聲音——規劃第二版：大模型＋小引擎

> 寫於 2026-12-10，查證日期都是這一天。同一天補上你 11:25 的新條件（大模型移到另一台 RTX 5090）：新的一章是 **§0A**，一頁結論也跟著改了；伺服器的完整調查在同一個資料夾的 `serving-options.md`。
> **這一版取代第一版的建議**。第一版的三個檔（`voice-plan.md`、`sources.md`、`open-questions.md`）原封不動；裡面查到的條文和網址仍然有效，這裡用〔J5〕〔M1〕這種編號引用它們。這一版新查的來源編成〔N1〕〔N2〕…，網址、重點、條文原文都在 §10。
> 只查資料、只寫文件：沒有安裝、下載、執行任何東西。**試聽台**（實際安裝和生成）另一位幫手在做，它的回報寫這一版的時候還沒出來；出來之後，**它在這台電腦上量到的數字比這裡查到的可靠**。
> 估算的數字標「估算」或「推算」；寫「要實測」的都還沒驗證。

---

## 0. 一頁結論

**你要的**（11:00 的回答）：用開源模型生成她的聲音。**關鍵的對話＝大模型先生成、調好、聽過的聲音檔；其他比較隨機的聲音＝一個放得進遊戲的小引擎。**只先做日文。只有你自己玩、給朋友看架構、不販售，也許免費公開分享——授權照「免費公開分享」這個最嚴的情況看。

**11:25 的新條件：兩台機器**（§0A）：大模型不在開發這台（RTX 5080，記憶體要留給 Unity）跑，改到另一台（RTX 5090、64 GB 記憶體）開 API，開發電腦的工具打 API 拿聲音。查到的結果：
- **vLLM-Omni**（Apache-2.0）已經能用 OpenAI 相容的 `POST /v1/audio/speech` 跑 Qwen3-TTS。它有設計聲音、參考音、語氣、種子、串流、批次的欄位〔N31〕〔N32〕，也支援第二個候選 Fun-CosyVoice3〔N34〕。
- 限制：vLLM 只支援 Linux，Windows 要用 WSL〔N35〕；一個服務只跑一個模型，所以「設計聲音」和「照參考音念」要開兩個〔N32〕。Windows 原生的路，是自己用官方的 `qwen-tts` 套件包一層很薄的 API。
- 查到的伺服器**都不提供每個音的時間**，嘴型照舊用 uLipSync 分析聲音。
- 現在先做「**框架**」：API 的約定、批次工具、帳本、用假的伺服器從頭到尾測通、部署說明。大模型的試聽，等那台機器起來再做。
- 多了一種形式 **(g)**：遊戲在執行時向區域網路上的語音伺服器要聲音、存起來。只有你自己玩時行得通，但**不用訓練小模型，任何句子都是她的聲音**（§0A.5）。

**第一版偏在哪裡**：我把「玩家電腦上即時合成」判成「不建議」，等於替你把你要的架構否決掉了。這一版不替你選小引擎的形式，把幾種形式並排、數字攤開，等你聽過試聽台再選。

**先講一個事實**（§2）：以現在的台詞，**非得在遊戲裡即時念的句子幾乎沒有**。她的 1,938 行全部是固定的；只有 10 行會代入字，代入的東西都來自很短的清單（2 種道別、10 個去處、22 樣禮物），全部列舉成檔案只要 96 個。固定的句子全部先生成大約 120 分鐘的聲音、42–84 MB（估算）。
所以小引擎的價值**不在現在的台詞**，而在：之後加台詞、改台詞不用重跑生成就有聲音；你之後自己加的內容（DESIGN §3.1 那一層）直接有聲音；之後真的要做即興內容時已經有基礎；或者你就是想要這個架構——這也是正當的理由。
代價是：遊戲要多帶 40 MB 到 1 GB 以上的東西；玩家的 CPU 要多做事（VR 以 90 Hz 算，每一幀只有約 11 毫秒）；沒人聽過的句子會直接到玩家耳朵裡；而且**小引擎的聲音預設不是她的聲音**（§5）。

**小引擎的形式**（§3 有完整比較）

| 形式 | 玩家聽到的 | 遊戲多帶 | 執行時的負擔 | 一句話 |
|---|---|---|---|---|
| (a) 小的合成模型放進遊戲 | 任何句子都念得出來，品質看模型 | 約 40 MB～1 GB 以上（看候選，§4） | CPU 背景執行緒，要實測 | 真正的「萬用發音」；授權要看三層 |
| (b) 預先生成的短聲音，照情境挑 | 語氣、招呼、應答，不是整句 | 1–3 MB（估算） | 幾乎沒有 | 最省最穩，只能說做好的那些 |
| (c) 從生成的聲音切出「拍」來拼 | 斷斷續續、機器感重 | 幾 MB | 低 | 老實說：不建議 |
| (d) 小引擎只在製作時用 | 全部是聲音檔 | 全部 42–84 MB（估算） | 沒有 | 遊戲裡沒有引擎 |
| (e) 混用 | — | — | — | 例：關鍵句＝大模型；其他＝(a) 或 (d)；語氣＝(b) |
| (f) 小引擎只負責「不是她」的聲音 | 車內和月台廣播、背景乘客 | 同 (a) | 同 (a) | 聲音不一樣本來就合理 |
| **(g) 執行時向區域網路上的語音伺服器要聲音、存起來**（11:25 之後新增，§0A.5） | 任何句子，而且是她的聲音（大模型＋她的參考音） | 不帶模型；存下來的檔案 | 網路；第一次聽到一句要等約 0.1 秒（串流）到約 1 秒（不串流）（推算） | **只在你自己的環境行得通**；朋友和分享的版本改帶存下來的檔 |

**(a) 在 Unity 裡跑得了日文的候選**（§4，三層授權都查了）
- **piper-plus＋uPiper**：最小（模型 38 MB、記憶體約 208 MB、作者量的 RTF 0.078）；已經有 Unity 6 的外掛（Apache-2.0）。**但現成的日文聲音有來源問題**：底模的日文資料是遊戲角色的聲音（MOE-Speech）〔N4〕〔N5〕。
- **Kokoro-82M＋KokoroSharp**：權重 Apache-2.0，C# 有現成的程式庫；日文品質官方自評 C+～C-〔M2〕；模型約 80–320 MB。
- **VOICEVOX CORE**：日文最成熟，C# 有綁定；每個聲音模型檔 56–64 MB 加字典；角色的規約照樣管，而且好幾個角色禁止拿輸出去訓練模型。
- **Style-Bert-VITS2 系**（例如 HayaKoe）：日文品質最好（第三方評估：微調後的自然度和真人錄音沒有顯著差別〔N22〕），但最重（約 0.8 GB（推算）、記憶體約 1.4 GB），程式是 **AGPL-3.0**——分享建置版就要公開整個遊戲的原始碼。

**同一個人的聲音**（§5）：小引擎要說「她」的聲音，乾淨的路只有一條——用大模型（Qwen3-TTS，Apache-2.0，對輸出沒有限制）生成的她的聲音，去訓練一個小模型。參考數字：別人的微調各用了約 11 分鐘、10–15 分鐘的資料〔N2〕〔N22〕；我建議準備 1–2 小時（估算）。**這一步現在不做**，等你聽過試聽台。另一條路是讓小引擎只負責「不是她」的聲音（(f)）。

**不管小引擎選哪一種，現在就可以先定的**
1. 關鍵句用大模型先生成（Qwen3-TTS 為主，第二個大模型看試聽台）。
2. 語氣聲（(b)）先做——每一種組合都用得到。
3. 製作流程：翻譯、讀音、生成、聽寫比對、只重做改過的句子。
4. 遊戲裡的播放、嘴型、壓低音樂、設定。
5. 兩台機器的框架（§0A）：約定、批次工具、帳本、假的伺服器、部署說明。

**要你決定的**（聽過試聽台之後）
1. 她的聲音的方向（試聽台第一區；大模型的部分等 5090 那台起來）。
2. **小引擎要不要、選哪一種形式**（上面那張表）；要的話，小引擎說的是「她」還是「別人」。
3. 小引擎如果要說她的聲音：接不接受之後多一步「訓練一個小模型」——或者在你自己的環境改用 (g)。
4. 第二個大模型用哪一個（試聽台第二區）。
5. 語氣聲的清單（試聽台第三區）。
6. **5090 那台的作業系統**：Linux 或 Windows（§0A.3 兩種都寫）。
7. 要不要做 (g)。

---

## 0A. 兩台機器的架構（2026-12-10 11:25 的新條件）

> 你說（原話）：「關於語音的LLM相關也許我能挪到另一台處理 可以先把框架規劃好 我拿到另一台RTX5090+64GB記憶體的系統讓他跑起來 讓你打API過去就可以了」
> 意思：大模型不在開發這台跑；你在另一台（RTX 5090、64 GB 記憶體）把模型跑起來、開 API，開發電腦這邊的工具打 API 拿聲音。作業系統還沒定，這一章 Linux、Windows 兩種都寫，不替你決定。
> 伺服器軟體的完整調查（每一個模型的選項、通用伺服器、語音辨識、欄位的支援表、來源原文）在同一個資料夾的 `serving-options.md`；這一章是摘要，加上新的形式 (g)、安全、調整後的路線。

### 0A.1 一張圖

```
┌──────────── 語音伺服器（另一台：RTX 5090、64 GB）────────────┐
│  設計聲音的服務        照參考音念的服務        語音辨識的服務   │
│  （VoiceDesign）       （Base，主力）          （Whisper 系）    │
│         只開給開發電腦的 IP；每個請求都要帶金鑰                  │
└───────────────────────────┬─────────────────────────────────┘
                            │ 區域網路
                            │ 去：日文台詞＋聲音的名字＋語氣＋種子
                            │ 回：聲音檔（WAV）／聽寫出來的日文
┌───────────────────────────┴──── 開發電腦（RTX 5080）──────────┐
│  日文稿（翻譯＋讀音字典）→ 批次工具 → 帳本（每一句的狀態）       │
│  → 客觀檢查（長度、無聲、破音、念回來比對）                       │
│  → 試聽頁（你聽、挑 take）→ 轉成遊戲用的檔（音量統一、Ogg）       │
│  → 放進 Unity                                                   │
└───────────────────────────┬─────────────────────────────────┘
                            │ 只帶聲音檔
┌───────────────────────────┴──────────────── 遊戲 ────────────┐
│  播放、嘴型、她說話時壓低音樂、設定                               │
│  （之後才談）小引擎；或形式 (g)：只在你的環境向伺服器要聲音         │
└──────────────────────────────────────────────────────────────┘
```

**白話**
- **語音伺服器**只做兩件事：收到「日文台詞＋聲音的名字＋語氣＋種子」，回一個聲音檔；收到聲音檔，回聽寫出來的日文。它不知道遊戲、不知道檔案放在哪裡。
- **開發電腦**做其他所有事：
  - 日文稿：翻譯、讀音字典。
  - 批次把請求送出去。
  - **帳本**：每一句一列，記行的編號、中文原文的雜湊值、日文、用哪個聲音、語氣、種子、模型和版本、狀態（還沒做／生成了／檢查過／你選過／進遊戲了）。
  - 客觀檢查：長度合不合理、有沒有整段無聲、有沒有破音、念回來比對。
  - 試聽頁，以及轉成遊戲用的檔。
- **遊戲**只帶聲音檔。小引擎和形式 (g) 之後才談。

**哪幾段要人聽**
1. 設計聲音的時候，選她的聲音（一次）。
2. 關鍵句在試聽頁挑 take。
3. 客觀檢查標出來的句子。
4. 同意相關的句子（特別是拒絕），逐句聽。

其他句子只看客觀檢查的結果，抽聽就好。

### 0A.2 伺服器軟體（摘要）

| 大模型 | 怎麼開成服務 | 授權（伺服器軟體／模型） |
|---|---|---|
| **Qwen3-TTS**（主力） | **vLLM-Omni**：`vllm serve Qwen/Qwen3-TTS-12Hz-1.7B-Base --omni`，OpenAI 相容的 `/v1/audio/speech`＋延伸欄位〔N31〕〔N32〕；或 **SGLang-Omni**（同樣的端點）〔N40〕；或社群的 Qwen3-TTS OpenAI FastAPI（沒有設計聲音的端點）〔N42〕；或自己包官方的 `qwen-tts` 套件（官方只附 Gradio 的網頁示範〔N41〕） | vLLM-Omni、SGLang-Omni、社群 FastAPI 都是 Apache-2.0；模型 Apache-2.0〔M1〕 |
| Fun-CosyVoice 3（第二個候選） | vLLM-Omni、SGLang-Omni〔N31〕〔N40〕；官方的 Triton＋TensorRT-LLM（`docker compose`）〔N43〕 | 模型 Apache-2.0〔M3〕 |
| IndexTTS 2.5 | vLLM-Omni 的 recipe（情緒放在 `extra_params`；驗證過的設定是 8×H200）〔N39〕；社群 REST〔N46〕 | 模型是 bilibili 的授權，**輸出不能拿去改進其他模型**〔M8〕 |
| GPT-SoVITS | 官方 `api_v2.py`：`/tts`，參考音是伺服器上的路徑，一次只處理一個請求〔N44〕 | MIT〔M4〕 |
| Fish（S2-Pro） | 官方 `api_server`：`/v1/tts`、`/v1/references/*`、`/v1/health`、`--api-key`〔N45〕；SGLang-Omni〔N40〕 | S2-Pro 非商業〔M5〕 |
| 語音辨識 | vLLM＋Whisper 的 `/v1/audio/transcriptions`〔N38〕；Speaches（faster-whisper）〔N47〕；whisper.cpp 的 server〔N49〕；日文的 kotoba-whisper v2.0〔N48〕 | vLLM Apache-2.0、Speaches MIT、whisper.cpp MIT、kotoba-whisper Apache-2.0 |

**為什麼伺服器這一側的授權可以比較寬**：伺服器軟體只在你自己的機器上跑、不跟著遊戲散布。GPL 的條件在「散布」時才發生；AGPL 多了「透過網路提供服務」，但用這個服務的只有你（條件的原文見〔N28〕）。**模型權重的授權照樣要看**：它決定生成的聲音能不能用、能不能散布、能不能拿去訓練小引擎。另外 Fish 的 Community License 寫「no license is granted under this Agreement to offer a Hosted Service」〔M5〕，自己用的伺服器算不算要讀定義。

### 0A.3 建議的組合和要準備的清單

**5090 那台跑什麼**

| 服務 | 模型 | 什麼時候開 | 權重大小 |
|---|---|---|---|
| 照參考音念（主力） | Qwen3-TTS 1.7B **Base** | 批次生成時一直開 | 4.54 GB〔M1〕 |
| 設計聲音 | Qwen3-TTS 1.7B **VoiceDesign** | 設計、換聲音的時候 | 約 4.5 GB（推算） |
| 語音辨識 | kotoba-whisper v2.0（faster-whisper 版）或 Whisper large-v3 | 檢查的時候 | kotoba 約 1.5 GB（推算） |
| （建議放）第二個大模型 | Fun-CosyVoice3 0.5B | 對照、補演技 | 沒查 |

- **顯示記憶體**：5090 是 32 GB〔N50〕；上面三個服務同時放得下（推算），但 vLLM 系的伺服器會先保留顯示記憶體（例如 IndexTTS 的 recipe 每個階段保留 0.4〔N39〕），同時開幾個服務要逐一設上限（要實測）。
- **第二個大模型**：建議放 Fun-CosyVoice3——Apache-2.0、輸出可以拿去訓練小引擎、vLLM-Omni 和 SGLang-Omni 都支援。
- **磁碟**：權重約 15 GB（估算），加上 Docker 映像和快取，留 50–100 GB（估算）。

**要準備的清單**
- **共同**：
  1. 固定的區域網路 IP。
  2. 夠新的 NVIDIA 驅動：vLLM 的預編譯是 CUDA 13.0〔N35〕、vLLM-Omni 用 CUDA 13.2 的 wheel〔N33〕，確切的驅動版本號要查；Python 原生的路線至少 CUDA 12.8〔M20〕。
  3. 防火牆只開給開發電腦的 IP。
  4. 一把隨機的 API 金鑰，兩台都放在環境變數或系統的認證管理。
  5. 磁碟 50–100 GB。
- **Linux**：Docker＋NVIDIA Container Toolkit，跑 `vllm/vllm-omni` 的映像（Docker Hub 上有 nightly 的 CUDA 映像〔N34〕），或照說明從原始碼裝〔N33〕。一個服務一個連接埠，前面放一個「所有路徑都檢查金鑰」的閘道。
- **Windows**：
  - 路線一：WSL2 裡照 Linux 的方式跑——vLLM 官方的建議〔N35〕；WSL2 裡用 GPU 的條件這一輪沒查，要實測。
  - 路線二：不用 vLLM，直接用 Python 跑官方的 `qwen-tts` 套件，外面包一層自己寫的 API（試聽台的幫手在寫參考實作）。一次一句、沒有合批；FlashAttention 2 是官方「建議」不是必要〔M1〕。

### 0A.4 我們需要的 API 欄位（給約定用）

**最低需求**

| 需求 | 建議的寫法（OpenAI＋vLLM-Omni 的欄位） |
|---|---|
| 文字 → 聲音 | `POST /v1/audio/speech`，`input` |
| 日文 | `language`（vLLM-Omni 預設 `"Auto"`；要填什麼值要實測）〔N31〕 |
| 固定的聲音 | `voice: "<註冊過的名字>"`（Base；先 `POST /v1/audio/voices` 註冊），或每次帶 `ref_audio`＋`ref_text`〔N31〕 |
| 格式 | `response_format: "wav"`、`sample_rate: 24000`〔N31〕 |
| 認證 | `Authorization: Bearer <金鑰>`，所有路徑都要（閘道檢查） |
| 健康檢查 | `GET /health`（閘道自己回；vLLM-Omni 沒有專用的，可以用 `GET /v1/audio/voices` 代替〔N31〕） |
| 錯誤 | HTTP 狀態碼＋JSON；逾時可以重試 |

**進階需求**：
- 設計聲音：`task_type: "VoiceDesign"`＋`instructions`。
- 註冊、列出、刪除聲音：`/v1/audio/voices`。
- 語氣：`instructions`；Base 檢查點吃不吃這個欄位要實測。
- 種子：`seed`；合批時要 `seeded_isolation=true` 才能重現。
- 取樣：`temperature`。
- 批次：`/v1/audio/speech/batch`，1–32 句。
- 串流：`stream`＋`stream_format: "audio"`＋`response_format: "pcm"`。
- 回應的標頭帶模型名稱、版本、種子（閘道加，給帳本用）。

以上來源是〔N31〕〔N32〕。**時間戳：查到的伺服器都沒有**，嘴型改用 uLipSync 分析聲音。

**各個伺服器支援到哪裡**：完整的表在 `serving-options.md` §7.3。重點：

| | vLLM-Omni＋Qwen3-TTS | SGLang-Omni | 社群 Qwen3 FastAPI | Fish 本機 | GPT-SoVITS `api_v2` |
|---|---|---|---|---|---|
| 設計聲音 | ✓ | ✓ | ✗ | ✗ | ✗ |
| 註冊／列出聲音 | ✓ | ？ | 列出 ✓ | ✓ | ✗ |
| 語氣指示 | ✓ | ✓ | ？ | 文字裡的標記 | ✗ |
| 種子 | ✓ | ？ | ？ | ？ | ✓ |
| 串流 | ✓ | ✓ | ？ | ✓（只限 wav） | ✓ |
| 批次 | ✓（1–32） | ✓ | ？ | ？ | 請求內 `batch_size` |
| 健康檢查 | 沒有專用的 | ？ | ✓ | ✓ | ✗ |
| 金鑰 | `--api-key`，不保護所有路徑〔N36〕 | ？ | ？ | ✓（bearer） | ✗ |
| 作業系統 | Linux（Windows 用 WSL）〔N35〕 | 沒寫 | Linux | 沒查 | 沒查 |

### 0A.5 新的形式 (g)：遊戲在執行時向區域網路上的語音伺服器要聲音、存起來

- **做法**：遊戲（在你的電腦上跑）遇到一句沒有聲音檔的台詞時，向語音伺服器要；拿到就播，並存成檔案；下次同一句直接播檔。
- **只有你自己玩的時候行得通**：朋友的電腦和免費分享的版本連不到你的伺服器（也不應該連到）。分享的版本要關掉這個功能，改帶存下來的檔案。
- **第一次聽到一句要等多久**：下面是官方數字，硬體各不相同；5090＋區域網路的實際數字要實測。
  - **有串流**：第一段聲音最快約 0.1–0.15 秒。Qwen3-TTS 端到端最低 97 ms〔M1〕〔N41〕；CosyVoice 3 最低 150 ms〔M3〕；Fish S2-Pro 在 H200 上約 100 ms〔M5〕。再加上區域網路的來回，通常是毫秒等級（經驗值）。
  - **沒有串流**：要等整句生成完。以 Fish S2-Pro 在 H200 的 RTF 0.195〔M5〕推算，一句 3 秒的台詞約 0.6 秒；Qwen3-TTS 在 5090 上的 RTF 查不到，假設 0.3 的話約 0.9 秒（推算）。
  - vLLM-Omni 的串流要用 pcm 或 wav、串流時不能調速度〔N31〕〔N32〕。Unity 這邊要寫一個邊收邊播的播放器；不串流的話，直接拿完整的檔案比較簡單。
- **怎麼藏延遲**：
  - 一段對話一開始，就把這個節點裡她接下來會說的句子全部先要（行的編號加好之後，每個節點有哪些台詞是已知的）；有分支的話，每一支的第一句都要。
  - 字幕照常先出來，聲音好了才播。
  - 某一句還沒好，就先放語氣聲或安靜；下一次就有了。
- **存下來的檔案＝先生成的檔案**：快取的檔案和製作流程生成的是同一種東西。過一遍客觀檢查（和你抽聽）之後，可以直接放進分享的版本。所以 (g) 也是一種「邊玩邊生成」的製作方式。
- **它的意義**：你要的「什麼句子都念得出來，而且是她的聲音」，在你自己的環境裡**不用訓練小模型就做得到**——伺服器用的是大模型加她的參考音。
- **代價**（老實寫）：
  - 遊戲裡要多一段網路程式（非同步、逾時、錯誤處理、快取），只在你自己的建置裡打開。
  - 玩的時候伺服器要開著；關著就退回檔案或語氣聲。
  - 第一次聽到的句子沒人聽過，可能念錯字或語氣不對；快取之後再檢查。
  - 每次要到的 take 不一樣，除非固定種子和參考音。
  - 金鑰要在你的電腦上（環境變數），**不能進建置**。
  - 同意相關的句子（特別是拒絕）要在關鍵句裡先生成、有人聽過，不靠 (g)。
- **在 VR 裡**：玩家電腦的顯示卡不做任何合成（這是好處），只多網路和記憶體的負擔。

### 0A.6 安全

1. **只在區域網路**：服務綁在區域網路的位址，防火牆只開給開發電腦的 IP，路由器不做連接埠轉送。GPT-SoVITS 預設只綁 `127.0.0.1`〔N44〕——改綁之前一定要先有閘道和防火牆。
2. **每個請求都帶金鑰**：`Authorization: Bearer <金鑰>`。vLLM 的 `--api-key` 只保護 `/v1` 等開頭的路徑，官方寫「Do not rely on --api-key alone to secure vLLM.」〔N36〕，所以前面要放一個所有路徑都檢查金鑰的閘道。
3. **送出去的只有台詞和參數**：日文、聲音的名字、語氣、種子、格式。不送檔案路徑、使用者名字、專案名稱、Unity 的任何東西。參考音只在註冊時送一次，而且是合成出來的聲音、不是任何人的錄音。
4. **金鑰不寫進任何檔案**：放在兩台的環境變數或系統的認證管理；不進版本控制、不進 Unity 專案、不進遊戲的建置。形式 (g) 在遊戲裡讀環境變數，分享的建置裡沒有這個功能。
5. 伺服器的紀錄檔會留下台詞：在你自己的機器上沒關係，但不要把紀錄檔分享出去。

### 0A.7 分階段的路線（調整後；取代 §7 的前兩階段）

| 階段 | 做什麼 | 成果 | 驗收 | 風險 | 要你決定 |
|---|---|---|---|---|---|
| **1 框架**（現在；試聽台的幫手在做開發電腦這一側） | API 約定（`E:/Dev/hb/tools-voicelab/results/api-contract.md`）；批次工具；帳本；假的伺服器（照約定回假的聲音）；給 5090 的參考實作和部署說明（`DEPLOY-5090.md`）；**加上小引擎的試聽**（CPU，在開發電腦上） | 約定、工具、帳本、部署說明、小引擎的試聽頁 | 用假的伺服器從頭到尾跑通：台詞 → 請求 → 聲音檔 → 帳本 → 客觀檢查 → 試聽頁；沒有金鑰的請求被擋下；金鑰不在任何檔案裡 | 約定定得太早，之後和真的伺服器不合（所以約定只用 §0A.4 的薄子集） | 5090 的作業系統 |
| **2 語音伺服器上線**（5090 準備好之後） | 照部署說明架起 Base、VoiceDesign、語音辨識三個服務；健康檢查；設計 3–4 個聲音的方向；大模型的試聽頁 | 伺服器、她的聲音的候選 | 開發電腦打得到、沒金鑰打不到；三個服務同時開時顯示記憶體夠；量到每句的生成時間和串流的第一段延遲 | 驅動和 CUDA 13、WSL2 | 選定她的聲音，註冊成參考音 |
| **3 語氣聲＋播放的骨架** | (b) 語氣聲（用選定的聲音）；遊戲的播放、嘴型、壓低音樂、設定；「沒有檔案時交給小引擎或 (g)」的接口 | 她會出聲、嘴巴會動 | 同 §7 的階段 1 | | 語氣聲的清單 |
| **4 關鍵句** | **等還在改對話的幫手合併之後**加行編號；翻譯；約 400 句；挑 take | 關鍵句有日文語音 | 同 §7 的階段 2 | | 要不要請懂日文的人看 |
| **5 小引擎／(g) 的試作** | 選了才做；(g) 只在你的環境 | 實測報告 | (g)：第一次聽到一句的等待時間、存檔後直接播；小引擎：同 §7 的階段 3 | 網路、CPU | 選哪一種 |
| **6 其他句** | (d) 全部先生成，或 (a)／(g) | | 同 §7 的階段 4 | | |
| **7 VR** | 同 §7 的階段 6 | | | | |

---

## 1. 這一版改了什麼

| | 第一版 | 第二版 |
|---|---|---|
| 整體做法 | A 只先配好聲音檔；B 玩家電腦即時合成「不建議」 | 你的架構：大模型做關鍵句＋小引擎做其他；小引擎的形式並排，等你選 |
| 小引擎 | 只寫了缺點 | (a)–(f) 加上 11:25 之後的 (g)（向區域網路的語音伺服器要聲音），還有我想到的 (h)（聲音轉換）；每一種都有數字、三層授權、Unity 怎麼接、風險 |
| 大模型在哪裡跑 | 開發電腦 | 另一台（RTX 5090、64 GB）開 API；開發電腦的工具打 API（§0A） |
| (a) 的候選 | 只看了 Kokoro、sherpa-onnx | 逐一查：piper-plus＋uPiper、Kokoro＋KokoroSharp、VOICEVOX CORE、Style-Bert-VITS2 系、MeloTTS、Open JTalk、sherpa-onnx，加上 Unity 推論套件和 ONNX Runtime |
| 授權的基準 | 「會不會給別人玩」還沒定 | 照「免費公開分享」看；程式庫的 GPL／LGPL／AGPL 條件寫清楚 |
| 語言 | 日英中 | 只先做日文 |
| 雲端 | 一條路 | 降成附註（§9） |
| 成人內容層、即興對話 | 要你決定 | 你說先不做（記在 §11） |

---

## 2. 事實：現在的台詞需要多少「即時合成」

數字是協調者 2026-12-10 從主專案的對話檔量的；代入的清單是我讀 `venues.json`、`items.json`、`E9_Farewell.yarn` 確認的。

- 她一共 **1,938 行**台詞（不重複的 1,892 句），約 27,676 個中文字、平均每行 14.3 字；六個字以內的短句 226 行。
- **只有 10 行有執行時才代入的字**，而且全部可以列舉：

| 在哪裡 | 幾行 | 代入什麼 | 可能的值 | 全部列舉成檔案 |
|---|---|---|---|---|
| `E9_Farewell.yarn` | 5 | `{$say_see_you_close}`（道別） | 「明天見。」「星期一見。」 | 5 × 2 ＝ 10 |
| `Flow.yarn`（去處） | 2 | `{venue_name(...)}` | 10 個去處（`venues.json`） | 2 × 10 ＝ 20 |
| `Flow.yarn`（禮物） | 3 | `{gift_name()}` | 22 樣（`items.json`） | 3 × 22 ＝ 66 |
| 合計 | 10 | | | **96 個檔** |

- 程式裡直接寫的她的台詞只有十幾句固定的字串（例如拍照後說的話）。
- 固定的句子全部先生成：約 **120 分鐘**（以一秒 4.5 個中文字的內容、每個「……」0.4 秒、每句留 0.3 秒估算；日文長度會不一樣，這只是量級）；Ogg Vorbis 單聲道 48／64／96 kbps 約 **42／56／84 MB**。上面 96 個代入的檔另外約 1–2 MB（推算：每個約 2 秒）。

**所以**：以現在的台詞，(d)「全部先生成」就能涵蓋 100%。這不是結論——小引擎的價值在別的地方，下一節老實列出來。

---

## 3. 小引擎的形式並排

**VR 的預算**：以 90 Hz 算，每一幀約 11.1 毫秒（1000 ÷ 90）。小引擎一定要放在**背景執行緒、用 CPU**：顯示卡要留給 VR 的畫面；而且 uPiper 的文件寫著在桌機上用 GPUCompute 跑 VITS 類模型會產生錯誤的聲音〔N3〕。合成要**提早做**：目前這一句顯示的時候，先把下一句合成好。

### (a) 放一個小的合成模型進遊戲

- **玩家聽到的**：任何句子都念得出來。品質看模型和日文前處理（把漢字轉成讀音的那一段），**沒人聽過的句子會念錯字**。
- **遊戲多帶多大**：模型 38 MB～約 0.8 GB，再加日文字典（Open JTalk 用的 naist-jdic 安裝後約 105 MB〔N8〕；UniDic 全套約 770 MB〔N12〕）。各候選見 §4。
- **執行時的 CPU**（都是別人的機器上量的，你的 CPU 要實測）：
  - piper-plus：RTF 0.078（念 1 秒的聲音要算 0.078 秒；作者在 Xeon E5-2650 v4 上用固定 22 個音素的輸入量的）〔N1〕。一句 3 秒的台詞約 0.23 秒（推算）。
  - Style-Bert-VITS2 的 ONNX 版（HayaKoe）：在 Ryzen 9 3950X 上 2.3–4.3 倍即時〔N21〕，換算 RTF 約 0.23–0.44；一句 3 秒約 0.7–1.3 秒（推算）。
  - Kokoro：kokoro-onnx 說 "near real-time on macOS M1"〔N16〕，也就是一句 3 秒可能要 2–3 秒（推算），一定要提早合成。
- **三層授權**：
  - ① 生成的聲音：照那個聲音（模型）的條款（§4 的表）。
  - ② 權重要能跟著遊戲散布：Apache-2.0／MIT／CC BY 都可以（CC BY 要標示）；VOICEVOX 的模型規約明寫可以嵌入 App 再散布〔J14〕；つくよみちゃん的模型要求「把公式的標示範本和禁止事項放在使用者一定看得到的地方」，而且禁止讓別人能用她的聲音做出新東西〔N2〕（見 §4 的判斷）。
  - ③ 程式庫（分享建置版時）：MIT／Apache-2.0／BSD 只要附上授權聲明；**LGPL-3.0** 可以用，但要讓使用者能換掉那個程式庫（分開的 DLL、提供程式庫的原始碼或取得方式）〔N28〕；**GPL-3.0** 會要求整個遊戲以相同授權公開原始碼〔N28〕；**AGPL-3.0** 同 GPL，再加上「透過網路提供服務也要公開」〔N28〕。
- **接進 Unity 6000.6 要做的**（專案是 6000.6.12f1）：
  1. 加推論的程式庫：Unity 的 Inference Engine（`com.unity.ai.inference`，現在專案沒有裝）或 ONNX Runtime 的 Unity 外掛（作者寫在 Unity 6000.6.0f1 測過〔N26〕）。
  2. 加日文前處理（G2P）＋字典（放在 StreamingAssets）。
  3. 一個語音合成服務：背景執行緒合成 → 轉成 `AudioClip` → 交給她嘴邊的聲音源；快取；提早合成下一句；失敗時退回語氣聲。
  4. 讀音的使用者字典（去處、禮物、之後的站名、她的名字）。
  5. 設定：開關小引擎、音量。
  6. 測試：每句的合成時間上限、記憶體、讀音的回歸測試（固定幾十句，念出來的音素不能變）、主執行緒不掉幀。
- **風險**：聲音不是她（§5）；念錯字；CPU 尖峰造成 VR 掉幀；授權（③ 和聲音的來源）；外掛多半是個人維護的專案。

### (b) 一組預先生成的短聲音，照情境挑

- **玩家聽到的**：語氣（うん、えっと）、笑（ふふ）、嘆氣、驚訝、招呼、道別、答應和拒絕。字幕照常是中文。第一版 §3.3 有初稿。
- **大小**：150–300 個短檔，1–3 MB（估算）。
- **執行時**：幾乎沒有負擔。
- **授權**：只有第 ① 層。
- **Unity**：一張「情境 → 候選的檔」的表、隨機挑（不連續重複）、播放規則（第一版 §3.3：同意的場面不自動放）。
- **風險**：聽久了會膩；「うん」在同意的場面會被聽成答應，所以要有規則。

### (c) 從生成的聲音切出「拍」來拼

- **做法**：用大模型生成她念各種假名的聲音，切成一拍一拍，執行時照讀音拼起來。
- **玩家聽到的**（老實說）：接縫明顯、音調和長短不自然，聽起來像早期的機器聲。要好聽就得另外調音高和長度（聲碼器這一類的處理），工作量大、效果仍然有限。這是我的經驗判斷，**沒有找到這個做法在日文遊戲裡的評估**。
- **大小**：幾 MB。**執行時**：低。**授權**：只有第 ① 層（切出來的還是你生成的聲音）。
- **適合的用法**：如果想要「不是語言、只有聲音感覺」的風格化說話聲，可以考慮；要像人說話，不建議。

### (d) 小引擎只在製作時用

- **做法**：遊戲裡沒有引擎。沒有調過的句子也在製作時批次生成成檔案（可以用小引擎，也可以直接用大模型，只是不一句一句調）。
- **玩家聽到的**：全部是聲音檔；關鍵句是調過的，其他句是批次的（用聽寫比對抓念錯的，§6）。
- **大小**：全部 42–84 MB（§2）。**執行時**：沒有。**授權**：只有第 ① 層。
- **Unity**：和關鍵句一樣的播放方式。
- **風險**：台詞一改就要重跑那幾句（有雜湊值的話只重跑改過的）；你之後自己加的內容也要跑同一個流程。

### (e) 混用

| 組合 | 內容 | 遊戲多帶（估算） | 執行時 | 小引擎說誰的聲音 |
|---|---|---|---|---|
| E1 全部先生成 | 大模型關鍵句（約 400 句）＋(b) 語氣聲＋(d) 其他句 | 42–84 MB | 沒有 | 沒有小引擎 |
| E2 你描述的架構 | 大模型關鍵句＋(b) 語氣聲＋(a) 其他句即時合成 | 關鍵句 10–15 MB＋語氣 1–3 MB＋引擎 40 MB～1 GB | CPU 背景合成 | 預設是引擎的聲音；要她的聲音得訓練（§5） |
| E3 分工 | E1，再加 (f) 小引擎只做廣播和乘客 | E1＋引擎 | 只有廣播、乘客的時候 | 「別人」 |
| E4 先 E1、留接口 | 先照 E1 做；播放的程式留一個「沒有檔案時交給小引擎」的接口，之後再決定要不要接 | E1 | 沒有 | 之後再說 |

### (f) 小引擎只負責「不是她」的聲音（我想到的）

- 車內和月台的廣播（站名、時刻）、背景乘客的說話聲。這些聲音本來就和她不一樣，小引擎的聲音不像她反而合理；廣播聽起來有點機器感也自然。
- 現狀：遊戲裡還沒有廣播的台詞，站名也還沒定（DESIGN §2.3「站名之後再定」）。乘客的聲音也要是成年人（R3）。
- 授權、大小、CPU 同 (a)。

### (g) 遊戲在執行時向區域網路上的語音伺服器要聲音、存起來（11:25 之後新增）

詳細的分析在 §0A.5。重點：只有你自己玩時行得通；第一次聽到一句要等約 0.1 秒（串流）到約 1 秒（不串流）（推算）；存下來的檔案就等於先生成的檔，分享的版本直接帶這些檔；不用訓練小模型，任何句子都是她的聲音。

### (h) 執行時做聲音轉換（我想到的，不建議）

- 做法：小引擎念出來 → 再用一個「轉成她的聲音」的模型轉一次。
- 代價：多一個模型、多一份 CPU 或顯示卡的負擔、多一段延遲、轉換的雜音；那個轉換模型一樣要用她的聲音訓練。查到的 Beatrice 2 只有第三方頁面說延遲低於 50 毫秒、用 GPU，官方的條款和「能不能嵌進遊戲」查不到〔N30〕。VR 不適合。

---

## 4. (a) 的候選逐一查證

### 4.1 總表

| 候選 | 日文的聲音從哪裡來 | 日文品質的證據 | 檔案（模型＋字典） | CPU 速度 | ① 生成的聲音 | ② 權重 | ③ 放進遊戲的程式庫 | Unity 6000.6 怎麼接 | 判斷 |
|---|---|---|---|---|---|---|---|---|---|
| **piper-plus＋uPiper**〔N1〕〔N3〕 | 三種：(1) つくよみちゃん（つくよみちゃんコーパス 100 句、約 11 分鐘微調〔N2〕）；(2) zs-v1 多語言底模的日文聲音（MOE-Speech：遊戲角色的聲音〔N4〕〔N5〕）；(3) uPiper 附的 multilingual-test-medium（授權、資料都沒寫〔N3〕） | 沒找到第三方評估 | 模型 38 MB（fp16）〔N1〕〔N2〕＋naist-jdic 約 105 MB（安裝後）〔N8〕 | RTF 0.078、記憶體 208 MB（作者量）〔N1〕 | つくよみちゃん：可商用、要標「Piper Plus:つくよみちゃん」、要分區（ゾーニング）、**禁止讓別人能用她的聲音**〔N2〕；(2)(3)：**來源有問題／不明** | piper-plus 的權重：zs-v1 是 MIT、舊的底模是 CC BY 4.0〔N4〕 | piper-plus MIT〔N1〕、uPiper Apache-2.0〔N3〕、DotNetG2P Apache-2.0〔N7〕、naist-jdic BSD 類〔N8〕——**沒有 GPL** | uPiper：Unity 6000.0.58f2 以上＋Inference Engine 2.2.2〔N3〕（6000.6 要實測）；或 C# 的 PiperPlus.Core〔N1〕 | 程式和速度最適合；**現成的日文聲音不能直接用**（來源）；用你自己訓練的她的聲音最合適（§5） |
| **Kokoro-82M＋KokoroSharp**〔N13〕〔N14〕 | 官方內建的日文聲音（jf_alpha 等）；訓練資料「寬鬆授權或沒有著作權的音訊＋閉源商業 TTS 的合成音」〔M2〕 | 官方自評：jf_alpha C+、其他 C～C-〔M2〕 | 約 320 MB（全精度）〔N13〕、量化約 80 MB〔N16〕；日文字典：MisakiSharp 用 UniDic 3.1.0（總大小沒寫）〔N14〕 | "near real-time on macOS M1"〔N16〕 | Apache-2.0，沒有限制〔M2〕 | Apache-2.0〔M2〕 | KokoroSharp MIT〔N13〕、MisakiSharp Apache-2.0〔N14〕、ONNX Runtime MIT〔N27〕 | 第三方的 KokoroSharpUnity「Tested on Unity 6, Windows 11 on CPU」〔N15〕；或 ONNX Runtime 外掛〔N26〕 | 授權最乾淨；日文品質最低；要訓練她的聲音，Kokoro 的訓練程式這一輪沒查到 |
| **VOICEVOX CORE**〔J14〕〔N18〕 | 每個角色的聲優授權錄製 | 沒找到第三方評估（日文最普及） | 每個 `.vvm` 56–64 MB（一個檔含幾個角色）〔N19〕＋Open JTalk 字典（約 105 MB）＋VOICEVOX 的 ONNX Runtime（大小沒查到） | 要實測 | 照每個角色的規約（第一版 §4.2：成人向多半灰色）；要標「VOICEVOX:角色名」〔J1〕 | VVM 規約：「アプリケーションに組み込んで再配布することができます」〔J14〕；角色的規約另計 | CORE 是 MIT〔J14〕；VOICEVOX 的 ONNX Runtime 的條款**查不到** | C# 綁定 VoicevoxCoreSharp（有 Unity 範例；原生程式庫要自己放）〔N20〕 | 日文穩；角色條款灰色；**好幾個角色禁止拿輸出訓練模型**（§5），不能變成她的聲音 |
| **Style-Bert-VITS2 系**（HayaKoe〔N21〕、AivisSpeech Engine〔J17〕） | JVNV（CC BY-SA 4.0）或各自的模型；AivisHub 的模型要逐一看來源〔J21〕 | **第三方**：每個角色用 10–15 分鐘的專業聲優錄音微調，自然度 MOS 4.37，真人錄音 4.38，沒有顯著差別〔N22〕 | BERT（Q8）497 MB＋合成器約 6300 萬參數〔N21〕（FP32 約 250 MB，推算）；AivisSpeech：模型約 250 MB＋BERT 約 650 MB〔J17〕 | Ryzen 9 3950X 上 2.3–4.3 倍即時；記憶體約 1.4 GB〔N21〕 | 看模型（JVNV：CC BY-SA 4.0〔J22〕；あみたろ等禁止年齡限制的作品〔J22〕） | 看模型 | **HayaKoe、Style-Bert-VITS2：AGPL-3.0**〔N21〕〔J22〕；AivisSpeech Engine：LGPL-3.0（Python 程式，要當成另一個程式跑）〔J17〕 | 沒有現成的 Unity 外掛；要自己用 ONNX Runtime 重寫推論（重寫的程式是否算衍生自 AGPL 程式碼要小心） | 品質最好；最重；**AGPL 和免費公開分享衝突** |
| MeloTTS 日文〔M16〕〔N23〕 | 官方的日文聲音（學習資料這一輪沒查到） | 沒找到 | 要 BERT（`tohoku-nlp/bert-base-japanese-v3`）〔N23〕＋UniDic 全套約 770 MB〔N12〕〔N23〕 | 官方說英文 CPU 即時（日文沒寫） | MIT | MIT | MIT；UniDic BSD | 只有 Python；要自己移植 | 太重、沒有情緒控制，不推薦 |
| Open JTalk（傳統的 HTS 合成）〔N9〕 | `nitech_jp_atr503_m001`（男聲，名古屋工業大學的語料）〔N9〕；女聲 mei（CC BY 3.0，二手資料）〔N10〕 | 沒找到評估；聽起來明顯是機器（經驗判斷） | 字典約 105 MB〔N8〕＋聲音檔（大小沒查到，通常幾 MB） | 很輕（沒找到數字） | mei：CC BY 3.0（要標示） | 同左 | Modified BSD〔N9〕 | 原生程式庫；有社群的 Unity 版本（沒查證） | 「最小能小到哪裡」的對照組 |
| sherpa-onnx〔M19〕〔N17〕 | — | — | — | — | — | — | Apache-2.0 | 有 C# | **現成的 TTS 模型沒有日文**（Kokoro 在這裡只有中英）〔N17〕 |

### 4.2 執行用的程式庫

| 程式庫 | 授權 | 和這個專案的關係 |
|---|---|---|
| Unity Inference Engine（`com.unity.ai.inference`）2.2.2 | Unity 的套件（授權這一輪沒查） | 支援 ONNX（opset 7–15）、"all Unity runtime platforms"〔N24〕；uPiper 用它跑 VITS 類模型〔N3〕；Unity 官方有一個英文 Jets 的 TTS 範例（輸入是音素）〔N25〕 |
| ONNX Runtime | MIT〔N27〕 | 很多模型直接能跑 |
| onnxruntime-unity（asus4） | MIT〔N26〕 | ONNX Runtime 1.29.0；作者在 Unity 6000.6.0f1 測過；Windows 有 CPU 和 WebGPU；"DirectML is no longer published by Microsoft"〔N26〕 |
| sherpa-onnx | Apache-2.0〔M19〕 | 有 C#，但沒有日文的現成模型〔N17〕 |

### 4.3 日文前處理（漢字 → 讀音）和字典

| 東西 | 授權 | 大小 | 誰在用 |
|---|---|---|---|
| naist-jdic（Open JTalk 的字典） | BSD 類〔N8〕 | Debian 的套件 15.7 MB、安裝後 104.8 MB〔N8〕 | Open JTalk、VOICEVOX、piper-plus、DotNetG2P |
| UniDic（全套） | BSD〔N12〕 | 約 770 MB〔N12〕 | misaki（Kokoro 的 Python 版）〔N11〕、MeloTTS〔N23〕 |
| MisakiSharp 的日文 | Apache-2.0〔N14〕 | 連接成本矩陣從 481 MB 壓到 10 MB；總大小沒寫〔N14〕 | KokoroSharp |
| DotNetG2P（含 MeCab 的 C# 版） | Apache-2.0〔N7〕 | 字典要另外放 naist-jdic〔N7〕 | uPiper |

### 4.4 這一節的判斷（不是替你選，是把「哪一個卡在哪裡」說清楚）

- **想要最小、最快、Unity 現成**：piper-plus＋uPiper。卡在：現成的日文聲音不乾淨（MOE-Speech）或有條件（つくよみちゃん：禁止讓別人能用她的聲音做出新東西〔N2〕——遊戲裡的引擎能念任何句子，算不算「讓別人使用她的聲音」要問權利人；另外她的官方年齡這一輪查不到〔N6〕，要確認聽起來是成年人）。**最適合拿來跑「你自己訓練的她的聲音」**。
- **想要授權最乾淨、不想訓練**：Kokoro。卡在：日文品質最低，聲音不是她。
- **想要日文最穩、不想訓練**：VOICEVOX CORE。卡在：角色條款、不能變成她的聲音。
- **想要品質最好**：Style-Bert-VITS2 系。卡在：AGPL、重。

---

## 5. 怎麼讓小引擎和先生成的聲音是同一個人

### 5.1 用大模型生成的聲音，訓練一個小模型（唯一能「同一個人」又乾淨的路）

- **大模型的授權准不准把輸出當訓練資料**：
  - **可以**：Qwen3-TTS（Apache-2.0；授權不限制輸出〔M1〕〔M21〕）、Fun-CosyVoice 3（Apache-2.0〔M3〕）。
  - **不行**：IndexTTS（"You may not Use the bilibili indextts2 or any Derivative Work to improve any AI model"〔M8〕）；Fish S2-Pro 的 Research License（禁止拿輸出做基礎模型〔M5〕）；VOICEVOX 的好幾個角色（WhiteCUL 禁止「機械学習、転移学習やファインチューニング等で新たな音響モデルなどを生成すること」〔J5〕、Nemo 禁止「機械学習での利用」〔J12〕、後鬼禁止拿來做新的音響模型〔J11〕、もち子さん禁止 AI 學習〔J8〕）。
- **要多少資料**：
  - piper-plus 的つくよみちゃん模型：100 句、約 11 分鐘，從多語者的底模微調〔N2〕。
  - 第三方論文：Style-Bert-VITS2 每個角色 10–15 分鐘的錄音微調，自然度就和真人錄音沒有顯著差別〔N22〕。
  - 從零開始：要多很多。Piper 官方只說「從零大約 2000 epochs、微調再加 1000 epochs」，沒給資料量〔N29〕。
  - **我的建議量**（估算）：用大模型生成 1–2 小時、各種心情和句長都有的她的聲音（遊戲自己的台詞＋自己寫的句子，不需要外部語料），再挑掉念錯的。
- **底模的來源**：微調要從一個預訓練好的「底模」開始。piper-plus 的底模，日文資料是 MOE-Speech——遊戲角色的聲音，靠日本著作權法第 30 條之 4（AI 學習的例外）使用，資料本身禁止再散布〔N4〕〔N5〕。微調出來的聲音是她的、不是那些聲優的，但底模學過他們。要完全乾淨，就要從零開始訓練（資料、時間都多很多），或找學習資料清楚的日文底模（這一輪沒找到）。**這是要你決定的**。
- **在 RTX 5080 上要多久**：查不到。Piper 官方說 24 GB 顯示卡（RTX 3090／4090）用 batch 32〔N29〕；5080 是 16 GB，要調小。我的推估：微調幾小時到一天（要實測）。
- **工具**：piper-plus（MIT，支援訓練〔N1〕）是最順的一條：訓練出來的模型直接給 uPiper／PiperPlus.Core 用。Style-Bert-VITS2 的訓練文件最完整〔J22〕，但放進遊戲的推論會碰到 AGPL。
- **代價**：多一個製作步驟和一份要維護的模型；小模型的品質比大模型低一級（演技、笑聲、嘆氣）；**換了她的聲音（重新設計）就要重新訓練**。

### 5.2 執行時做聲音轉換

見 §3 (h)。多一個模型、多一份運算、多一段延遲、多一層雜音，而且轉換模型一樣要用她的聲音訓練。不建議。

### 5.3 接受「兩種聲音」，在設計上分開

- 小引擎只負責「不是她」的聲音（§3 (f)）：廣播、乘客。
- 或者小引擎只念「她不在你面前時」的東西（例如手機訊息的朗讀）——但同一個角色有兩種聲音，玩家會察覺，我不建議用在她身上。
- **代價**：你想要的「她其他比較隨機的話由小引擎念」就做不到，那些句子要回到 (b) 或 (d)。

### 5.4 在你自己的環境：形式 (g)

不訓練也能是她的聲音：遊戲向區域網路上的語音伺服器要（大模型＋她的參考音），存下來的檔案再放進分享的版本（§0A.5）。只在你自己的環境行得通。

---

## 6. 日文的台詞從哪裡來

1,938 行都是中文；要念日文就要先有日文的稿。流程和第一版 §6.1–6.4 一樣，這裡補上具體的事：

1. **行的編號**：每一行要有一個穩定的編號，聲音檔和翻譯才對得上。對話檔現在一個 `#line:` 都沒有；加編號會改寫每一個對話檔，**要等還在改對話的幫手合併之後才做**。在那之前，只做不需要編號的東西（語氣聲、試聽台）。
2. **翻譯**（製作時用 LLM，遊戲裡不跑）：一段一段翻、帶著前後文、關係階段、她當天的心情；小傳和術語表一起給。回譯成中文並排檢查。
3. **敬語跟著關係階段**：認得臉～聊得來用です・ます，朋友以後慢慢變タメ口。小傳 §6 的三欄示範（剛認識／朋友／戀人）當翻譯的範本；語氣聲也要兩套。
4. **讀音字典**（大模型和小引擎都要）：
   - 10 個去處的名字（`venues.json`）、22 樣禮物（`items.json`）、之後的站名、她的名字（還沒定）、橘貓「課長」等。
   - 大模型：在「讀音稿」直接寫假名。小引擎：加進 G2P 的使用者字典（naist-jdic 系的引擎都有這個機制；VOICEVOX 有 `/user_dict_word`〔J13〕）。
5. **代入的句子**：§2 的 96 個檔全部列舉生成；去處和禮物的日文念法要先進字典。
6. **聽寫比對**：用語音辨識把生成的聲音聽寫回日文，和該念的比（試聽台用 faster-whisper 這一類）；念錯、漏字的標出來。**你不懂日文也能把關的就是這一步和回譯**；日文自不自然，建議請懂日文的人看關鍵句（約 400 句）。
7. **只重做改過的句子**：每一句記一個雜湊值（中文原文＋日文＋讀音稿＋聲音卡的版本），變了才重做。

---

## 7. 分階段的路線（第二版）

> **11:25 之後的調整**：大模型改到 5090 那台之後，第一階段變成「框架」，大模型的試聽等那台機器起來。調整後的路線在 **§0A.7**，以那一張為準；下面這張保留原本的內容，§0A.7 的「同 §7 的階段 N」指的是這張表。

| 階段 | 做什麼 | 成果 | 驗收條件 | 風險 | 要你決定 |
|---|---|---|---|---|---|
| **0 試聽台**（已發包，另一位幫手在做） | 兩個大模型＋兩三個小引擎；二十句、短的聲音、三個 take、代入的句子 | `E:/Dev/hb/voicelab/listen/index.html`、`tools-voicelab/results/REPORT.md` | 你能說出聲音的方向、小引擎的取向 | 記憶體緊（背景的 Unity）、RTX 50 系列的安裝問題 | 聲音的方向、第二個大模型、小引擎的形式 |
| **1 語氣聲＋播放的骨架** | (b) 語氣聲（日文）；她嘴邊的聲音源；語音的音量和語言設定；說話時壓低音樂；嘴型（uLipSync，第一版 §7.6）；播放時留一個「沒有檔案時交給小引擎」的接口 | 她會出聲、嘴巴會動 | 沒有任何聲音檔時照常玩、不出錯；同意的場面不自動放語氣聲；音樂在她說完後回到原本的音量；桌面玩一天不出錯 | 語氣聲聽久會膩 | 語氣聲的清單 |
| **2 關鍵句（大模型）** | **等還在改對話的幫手合併之後**加行編號；翻譯流程；約 400 句；聽寫比對；只重做改過的 | 關鍵句有日文語音 | 每一句都有檔、長度合理、聽寫比對通過；你抽聽同意相關的句子（拒絕要清楚） | 台詞還在改；加編號時和別人的改動衝突 | 要不要請懂日文的人看 |
| **3 小引擎的試作**（選了 (a)／E2／(f) 才做） | 在獨立的測試場景接一個候選；量桌面和 VR 的 CPU 時間、記憶體；確認候選的三層授權 | 一份實測報告 | 一句 3 秒的台詞在背景執行緒的合成時間、主執行緒的幀時間不受影響（數字由你定，例如 90 Hz 時每幀不超過 11 毫秒）；建置版跑得起來 | 外掛和 Unity 6000.6 的相容性；CPU 尖峰 | 要不要訓練她的小模型；底模用哪一個（§5.1） |
| **4 其他句** | (d) 全部先生成，或 (a) 執行時合成 | 每一句都有聲音 | 同階段 2 | 同階段 2、3 | 選哪一種 |
| **5 （選）訓練她的小模型** | 用大模型生成 1–2 小時她的聲音（估算）→ 訓練 → 換進小引擎 | 小引擎說她的聲音 | 你聽了覺得是同一個人；念錯率不高於大模型批次 | 底模來源、時間、換聲音要重訓 | 做不做 |
| **6 VR** | 聲音從她的嘴出來；空間感 | | 在頭盔裡聽得出聲音從她嘴邊來；小引擎不掉幀 | | |

---

## 8. 風險

| 風險 | 影響 | 對策 |
|---|---|---|
| 小引擎現成的日文聲音來源不乾淨（MOE-Speech、未標明的模型） | 違反「不複製真人聲音」的前提；分享後被追問 | 只用來源寫清楚的聲音；最好是你自己訓練的她的聲音（§5.1） |
| つくよみちゃん的條款不允許「讓別人能用她的聲音」 | 小引擎能念任何句子，可能被認定違反 | 用之前問權利人，或不用 |
| AGPL／GPL 的程式庫進了遊戲 | 分享建置版就要公開整個遊戲的原始碼 | 只用 MIT／Apache／BSD 的程式庫；LGPL 只用分開的 DLL 並附原始碼的取得方式 |
| 小引擎的 CPU 尖峰 | VR 掉幀、暈 | 背景執行緒、提早合成、合成失敗就退回語氣聲；階段 3 先量 |
| 小引擎念錯字，沒人聽過 | 玩家聽到錯的讀音 | 使用者字典、讀音的回歸測試；關鍵句永遠用大模型的檔 |
| 大模型和小引擎的聲音不一樣 | 同一個她聽起來是兩個人 | 訓練她的小模型（§5.1），或小引擎只做「別人」（§3 (f)） |
| 外掛是個人維護的專案（uPiper、KokoroSharpUnity 等） | 之後 Unity 升級就壞 | 用介面隔開，換得掉 |
| 台詞還在改 | 一直重做 | 先做語氣聲；關鍵句等那一批定稿；只重做改過的 |

---

## 9. 附註：雲端

雲端的語音服務降成附註：你要的是開源模型，而且第一版查到的條款（微軟排除成人向應用〔C1〕、OpenAI 的 TTS 模型 2027-01-06 停用〔C9〕）也不適合當主線。唯一可能的用途：試聽台和大模型都不滿意時，在製作時拿來當對照（ElevenLabs 的條款見第一版 §4.4）。

---

## 10. 這一版新增的來源（查證日期都是 2026-12-10）

> 原文用「」或 "" 包起來；日文、英文照抄。標「二手」的是第三方的轉述，不是權利人自己的文字。

**N1 piper-plus**（https://github.com/ayutaz/piper-plus ）
- MIT；README 寫「唯一の MIT ライセンス Piper フォーク」；從 rhasspy/piper 分出來（原專案 2025 年 10 月封存，`OHF-Voice/piper1-gpl` 改成 GPL-3.0）；不依賴 espeak-ng，日文用 OpenJTalk。
- 版本 v2.0.2；有 C# 的 PiperPlus.Core（NuGet）、WebAssembly 版（可以輸出每個音素的時間：JSON／TSV／SRT）。
- 作者的基準測試（Intel Xeon E5-2650 v4、Linux、ONNX Runtime 1.24；延遲用固定 22 個音素的輸入）：piper-plus 38 MB、RTF 0.078、P50 27 ms、記憶體 208 MB、第一次啟動 1633 ms；Kokoro-82M 320 MB。
- 日文的模型：`tsukuyomi`（要標「Piper Plus:つくよみちゃん」）、`zs-v1`（6 種語言、571 人；README 沒寫授權）、`bilingual-ja-en-v4`（沒寫授權）。

**N2 piper-plus 的つくよみちゃん模型**（https://huggingface.co/ayousanz/piper-plus-tsukuyomi-chan ）
- 授權標籤 `tsukuyomi-chan-corpus`；資料：つくよみちゃんコーパス（CV. 夢前黎）100 句、約 11 分鐘，從 `ayousanz/piper-plus-base` 微調；`tsukuyomi-chan-6lang-fp16.onnx` 38 MB；22050 Hz。
- 原文：「個人・法人問わず、商用利用に制限はありません。」「鑑賞用の作品として配布・販売することは問題ありません。」
- 禁止事項原文：「出力した音声を次の目的で使用することを禁止します。」「人を批判・攻撃すること。」「特定の政治的立場・宗教・思想への賛同または反対を呼びかけること。」「刺激の強い表現をゾーニングなしで公開すること。」「他者に対して二次利用を許可する形で公開すること。（出力した音声を素材として配布・販売する、出力した音声を用いて新たな音声合成ソフト類を作り他者に使用させるなど、つくよみちゃん（CV.夢前黎）の声質を他者が利用できるようにする行為全般を含みます）」
- 含有模型的軟體：「公式のクレジット表記テンプレートと禁止事項を、ソフトウェアの利用者が必ず目にする場所に掲載する必要があります。」

**N3 uPiper**（https://github.com/ayutaz/uPiper ）
- Apache-2.0（字型 Noto Sans Japanese 是 SIL OFL 1.1）；需要 Unity 6000.0.58f2 和 `com.unity.ai.inference` 2.2.2；Windows x64 等。
- 日文用 DotNetG2P.Japanese 和 MeCab 字典：「辞書データをインポートしないとTTS機能は動作しません」。
- 附的模型 `multilingual-test-medium`（ja/en/zh/es/fr/pt），授權和資料沒寫。
- 已知問題：桌機上 GPUCompute 跑 VITS 模型聲音會錯，建議 GPUPixel 或 CPU。

**N4 piper-plus 的底模**（https://huggingface.co/ayousanz/piper-plus-base ）
- 授權欄是 `piper-plus-base-per-artifact-licenses`：zs-v1（2026-10-10）的權重和範例程式 MIT、CAM++ 編碼器 Apache-2.0；舊的 `model.ckpt` 維持 CC BY 4.0（「そのモデルのCC BY 4.0条件を維持します」）。
- 資料：ja 20 人、60,148 句，MOE-Speech；en LibriTTS-R；zh AISHELL-3（Apache-2.0）；es／fr／pt CML-TTS（CC-BY-4.0）；共 571 人、508,187 句。

**N5 MoeSpeech 的授權**（https://huggingface.co/spaces/litagin/moe-speech-license ，搜尋摘要）
- 只能在日本著作權法第 30 條之 4 允許的範圍使用；禁止再散布（"This dataset may not be redistributed, regardless of whether or not it has been modified."）；公開用它訓練的模型不算再散布；禁止公開能把聲音連到聲優、角色、出處的識別名稱；禁止 "attempting to arrange the audio files of this dataset in the order of the original game scenario"——資料來自遊戲。

**N6 つくよみちゃん的規約**（https://tyc.rei-yumesaki.net/about/terms/ ；更新日看起來是 2026.12.10）
- 原文：「連絡不要で商用利用も可能なフリー素材キャラクターですが、著作権は放棄しておりません。」「利用規約さえ守っていただければ、個人・法人、営利・非営利を問わず、どなたでも、何にでも、つくよみちゃんを使うことができます。」「万人向けでない表現が含まれる場合は、注意書きやゾーニングを行ってください。」
- 官方年齡：這一頁沒寫；個人資料頁（`/about/profile/`）查證時 404。**要確認她的聲音和設定是不是成年人**。

**N7 DotNetG2P**（https://www.nuget.org/packages/DotNetG2P.MeCab 、 https://www.nuget.org/packages/dotnetg2p ，搜尋摘要）
- Apache-2.0；DotNetG2P.MeCab 是不用原生程式庫的 C# 斷詞器；日文需要另外放 OpenJTalk 相容的 naist-jdic 字典。

**N8 naist-jdic（Open JTalk 用的字典）**（Debian 套件 https://packages.debian.org/sid/open-jtalk-mecab-naist-jdic ，搜尋摘要）
- 套件 15,687.3 kB、安裝後 104,809.0 kB；BSD 類授權（"NAIST released it under a BSD style license"）。`open_jtalk_dic_utf_8-1.11.tar.gz` 本身的大小沒查到。

**N9 Open JTalk**（https://open-jtalk.sourceforge.net/ ）
- "released under the Modified BSD license"；1.11（2018-12-25）；聲音 `nitech_jp_atr503_m001` 1.05（Nitech Japanese Speech Database）。

**N10 mei 聲音的授權**（二手：https://rust-digger.code-maven.com/src/jbonsai-0.1.1/models/README.md ）
- Mei、Takumi 等 HTS 聲音標示為 Creative Commons Attribution 3.0，Mei 的著作權屬名古屋工業大學（2009–2018）。原始的授權檔這一輪沒讀到。

**N11 misaki**（https://github.com/hexgrad/misaki ）
- Apache-2.0；日文的第二代 tokenizer 用 pyopenjtalk 和 full unidic。

**N12 unidic-py**（https://github.com/polm/unidic-py ）
- 全套 UniDic 安裝後約 770 MB；字典是 BSD License。

**N13 KokoroSharp**（https://github.com/Lyrcaxis/KokoroSharp ；NuGet https://packages.nuget.org/packages/KokoroSharp/ ）
- "licensed under the MIT License"；模型 "~320MB for full precision"；用 ONNX Runtime 和 MisakiSharp；NuGet 0.8.5 的語言清單有 Japanese（搜尋摘要）。

**N14 MisakiSharp**（https://github.com/Lyrcaxis/MisakiSharp ）
- Apache-2.0；`JapaneseG2P` 用 UniDic 的格子（lattice）、cutlet 轉 IPA；`JapaneseTagger` 是和 MeCab 相同的 Viterbi，用 UniDic 3.1.0；連接成本矩陣原本 481 MB、壓到 10 MB；和 Python 的 misaki 0.9.4 `JAG2P()` 在 1593 句上 100% 一致。

**N15 KokoroSharpUnity**（第三方：https://github.com/unipotent/KokoroSharpUnity ，搜尋摘要）
- "Tested on Unity 6, Windows 11 on CPU"；根據哪一版 KokoroSharp、有沒有日文，頁面沒寫。

**N16 kokoro-onnx**（https://github.com/thewh1teagle/kokoro-onnx ）
- MIT；"Lightweight: ~300MB (quantized: ~80MB)"；"near real-time on macOS M1"。

**N17 sherpa-onnx 的預訓練 TTS 模型**（https://k2-fsa.github.io/sherpa/onnx/tts/pretrained_models/index.html ）
- "kokoro-multi-lang-v1_1 (Chinese + English, 103 speakers)"、"kokoro-multi-lang-v1_0 (Chinese + English, 53 speakers)"；頁面上沒有日文的模型。

**N18 VOICEVOX CORE 的使用說明**（https://github.com/VOICEVOX/voicevox_core/blob/main/docs/guide/user/usage.md ）
- 執行時要：core 程式庫（C API）、VOICEVOX ONNX Runtime、Open JTalk 字典 `open_jtalk_dic_utf_8-1.11`、`.vvm`；有 CPU、DirectML、CUDA；聲音模型「利用規約が存在します」。

**N19 voicevox_vvm 的 release**（https://github.com/VOICEVOX/voicevox_vvm/releases ）
- 0.17.1（2026-10-31）；`0.vvm` 56.6 MB、`1.vvm` 57.8 MB、`14.vvm` 63.2 MB、`15.vvm` 64.1 MB 等（共 32 個檔案，只看到 10 個的大小）。

**N20 VoicevoxCoreSharp**（https://www.nuget.org/packages/VoicevoxCoreSharp.Core ，搜尋摘要）
- 0.16.0.1；voicevox_core 的 C# 薄包裝；.NET Standard 2.0；有 `examples/UnitySample`；原生程式庫要自己從 voicevox_core 的 release 拿。

**N21 HayaKoe**（https://lemondouble.github.io/hayakoe/en/deep-dive/onnx-optimization ；PyPI https://pypi.org/project/hayakoe/ ）
- Style-Bert-VITS2 只留日文、改成 CPU 推論；程式 AGPL-3.0（衍生自 Style-Bert-VITS2；搜尋摘要）、JVNV 模型 CC BY-SA 4.0、DeBERTa MIT。
- BERT：Q8 497 MB（FP32 1,157 MB、Q4 394 MB）；合成器 FP32 約 6300 萬參數。
- 速度（Ryzen 9 3950X）：HayaKoe 2.26x／3.15x／3.99x／4.26x（短 1.5 秒／中 8 秒／長 15 秒／很長 43 秒）；記憶體峰值 1,385 MB（原版 PyTorch 7,737 MB）。

**N22 第三方評估：日文角色的 VITS 和 Style-Bert-VITS2**（https://arxiv.org/html/2505.17320v1 ，2025-05-22，Columbia University）
- 三個角色、兩位專業日本聲優、每個角色約 10–15 分鐘；11 位母語者評分：Style-Bert-VITS2 JP Extra 的 MOS 4.37 ±0.74，真人 4.38 ±0.77（p≈0.91，沒有顯著差別）；WER：VITS 0.05、SBV2 0.04；沒有報 RTF。

**N23 MeloTTS 的日文**（https://raw.githubusercontent.com/myshell-ai/MeloTTS/main/melo/text/japanese_bert.py ；https://raw.githubusercontent.com/myshell-ai/MeloTTS/main/docs/install.md ）
- 日文用 `'tohoku-nlp/bert-base-japanese-v3'`；安裝步驟要 `python -m unidic download`；官方的英文範例寫 "CPU is sufficient for real-time inference."

**N24 Unity Inference Engine 2.2**（https://docs.unity3d.com/Packages/com.unity.ai.inference@2.2/manual/index.html ）
- "a neural network inference library for Unity"；ONNX "opset version between 7 and 15"；"all Unity runtime platforms"；"The package is officially released"。

**N25 Unity 的 Jets TTS 範例**（https://huggingface.co/unity/inference-engine-jets-text-to-speech ）
- 輸入音素、輸出聲音的英文模型；CC BY 4.0；範例程式還是舊的 Sentis API（搜尋摘要）。

**N26 onnxruntime-unity**（https://github.com/asus4/onnxruntime-unity ）
- MIT；ONNX Runtime 1.29.0；"Tested with Unity 6000.6.0f1"；Windows x64：CPU、WebGPU（Direct3D 12）；"DirectML is no longer published by Microsoft"；CUDA／TensorRT 實驗性、只在建置版。

**N27 ONNX Runtime 的授權**（https://github.com/microsoft/onnxruntime ；API 回傳 SPDX `MIT`）

**N28 GPL／LGPL／AGPL 的條件**（https://choosealicense.com/licenses/gpl-3.0/ 、 https://choosealicense.com/licenses/lgpl-3.0/ 、 https://choosealicense.com/licenses/agpl-3.0/ ）
- GPL-3.0："Permissions of this strong copyleft license are conditioned on making available complete source code of licensed works and modifications, which include larger works using a licensed work, under the same license."
- LGPL-3.0："However, a larger work using the licensed work through interfaces provided by the licensed work may be distributed under different terms and without source code for the larger work."
- AGPL-3.0："When a modified version is used to provide a service over a network, the complete source code of the modified version must be made available."
- （GNU 官方的 GPL FAQ 查證時回 429，沒讀到。）

**N29 Piper 的訓練說明**（https://github.com/rhasspy/piper/blob/master/TRAINING.md ）
- "We've found that 2000 epochs is usually good for models trained from scratch"、"an additional 1000 epochs when fine-tuning"；"For most cases, you should fine-tune from an existing model."；"--batch-size 32 and --max-phoneme-ids 400 will work for 24 GB of vRAM (RTX 3090/4090)."；沒有資料量和訓練時間的數字。

**N30 Beatrice 2（聲音轉換）**（第三方：https://huggingface.co/SatiricalGuru/beatrice-voice-models 、訓練工具 https://huggingface.co/fierce-cats/beatrice-trainer ，搜尋摘要）
- 訓練工具的中繼資料寫 MIT；第三方頁面說延遲低於 50 毫秒、用 Apple Silicon 或 NVIDIA；官方的利用規約、能不能嵌入遊戲，查不到。

**N31–N50：11:25 之後新增（兩台機器的架構；查證日期 2026-12-10）**——完整的重點和更多原文在 `serving-options.md` §10。

- **N31** vLLM-Omni 的 Speech API：https://docs.vllm.ai/projects/vllm-omni/en/latest/serving/speech_api/ ——欄位 `input`、`voice`、`response_format`（wav、mp3、flac、pcm、opus）、`sample_rate`、`task_type`（`CustomVoice`、`VoiceDesign`、`Base`）、`instructions`、`language`、`temperature`、`seed`（合批時要 `seeded_isolation=true` 才能重現）、`ref_audio`、`ref_text`、`stream`、`stream_format`；`GET`／`POST /v1/audio/voices`（`audio_sample`、`consent`、`name`）、`DELETE /v1/audio/voices/{name}`；`/v1/audio/speech/batch` 1–32 筆；沒有專用的健康檢查端點；Qwen3-TTS 24 kHz、Fish S2 Pro 和 Drama 3 44.1 kHz、CosyVoice3 24 kHz。
- **N32** vLLM-Omni 的 TTS 範例：https://docs.vllm.ai/projects/vllm-omni/en/latest/user_guide/examples/online_serving/text_to_speech/ ——`vllm serve Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice --omni --port 8091`；「For Qwen3-TTS, uploaded voices are Base voice-cloning inputs and require a Base checkpoint.」；串流時不支援 `speed`；每個變體各自一個檢查點、各自啟動。
- **N33** vLLM-Omni 的安裝：https://docs.vllm.ai/projects/vllm-omni/en/latest/getting_started/installation/ ——「CUDA uses the commit-scoped CUDA 13.2 wheel.」；Torch 2.14。
- **N34** vLLM-Omni 的 GitHub：https://github.com/vllm-project/vllm-omni ——Apache License 2.0；0.34.0（2026/11）；README 列的 TTS：Qwen3-TTS、Tencent AuK、Breeze-TTS-2、CosyVoice3、Chatterbox；Docker Hub `vllm/vllm-omni`（nightly）。
- **N35** vLLM 的 GPU 安裝：https://docs.vllm.ai/en/latest/getting_started/installation/gpu.html ——「OS: Linux」、「vLLM does not support Windows natively」；預編譯是 CUDA 13.0；Blackwell 至少 CUDA 12.8。
- **N36** vLLM 的 `--api-key`：https://docs.vllm.ai/en/latest/serving/online_serving/openai_compatible_server/ （搜尋摘要）——只驗證 `/v1`、`/v2`、`/inference`、`/cohere` 開頭的路徑；「Do not rely on --api-key alone to secure vLLM.」
- **N37** vLLM 的授權：https://github.com/vllm-project/vllm ——SPDX `Apache-2.0`。
- **N38** vLLM 的語音辨識：https://docs.vllm.ai/en/latest/serving/online_serving/speech_to_text/ （搜尋摘要）——`vllm serve openai/whisper-large-v3`、`POST /v1/audio/transcriptions`、上傳上限預設 25 MB。
- **N39** vLLM 的 IndexTTS-2.5 recipe：https://recipes.vllm.ai/IndexTeam/IndexTTS-2.5 ——「served through vLLM-Omni's OpenAI-compatible speech API」；情緒放在 `extra_params`；每個階段保留 0.4 的顯示記憶體；「Lower-memory profiles are not validated」；驗證的設定 8× H200；輸出 22.05 kHz。
- **N40** SGLang-Omni：https://sgl-project.github.io/sglang-omni/_sources/basic_usage/tts.md 、 https://github.com/sgl-project/sglang-omni ——Apache-2.0；v0.2.0（2026/10）；「Use the OpenAI-compatible `/v1/audio/speech` interface to synthesize text.」；支援 Qwen3-TTS、Fish S2-Pro、Drama 3、Fun-CosyVoice3、ZONOS2 等。
- **N41** Qwen3-TTS 的 README（服務的部分）：https://github.com/QwenLM/Qwen3-TTS ——`qwen-tts-demo`（Gradio）；vLLM-Omni「Online serving will be supported later」（和 N31、N32 不一致）；「can output the first audio packet immediately after a single character is input」。
- **N42** 社群的 Qwen3-TTS OpenAI FastAPI：https://github.com/groxaxo/Qwen3-TTS-Openai-Fastapi ——「This repository's API and deployment additions retain the Apache-2.0 license.」；`/v1/audio/speech`、`/v1/audio/voice-clone`、`/v1/voices`、`/health`；沒有設計聲音的專用端點；「Tested on an RTX 3060 12 GB」。
- **N43** CosyVoice 的部署：https://github.com/FunAudioLLM/CosyVoice （`runtime/`；搜尋摘要，內容來自鏡像）——`runtime/python` 的 FastAPI／gRPC（範例是 300M）；CosyVoice3 的 Triton＋TensorRT-LLM（`docker compose`）。
- **N44** GPT-SoVITS 的 `api_v2.py`：https://github.com/RVC-Boss/GPT-SoVITS/blob/main/api_v2.py ——`GET/POST /tts`；`ref_audio_path`；`seed`；`streaming_mode`；`media_type`（wav、raw、ogg、aac）；預設 `127.0.0.1:9880`；全域鎖、`workers=1`。
- **N45** Fish Speech 的本機伺服器：https://github.com/fishaudio/fish-speech/blob/main/tools/server/views.py 、 https://github.com/fishaudio/fish-speech/blob/main/tools/api_server.py ——`POST /v1/tts`、`/v1/health`、`/v1/references/add|list|delete|update`；`--api-key`（bearer）；每個 worker 各一份模型。
- **N46** IndexTTS 的社群伺服器：https://github.com/bigsk1/index-tts-api 、 https://github.com/azhao1981/index-tts-vllm （搜尋摘要）——後者自稱 OpenAI 相容，「may still have bugs」。
- **N47** Speaches：https://github.com/speaches-ai/speaches ——MIT；「an OpenAI API-compatible server supporting streaming transcription, translation, and speech generation」；faster-whisper。
- **N48** kotoba-whisper v2.0：https://huggingface.co/kotoba-tech/kotoba-whisper-v2.0 ——「License: apache-2.0」；「6.3x faster than large-v3」；CER：JSUT 8.4（large-v3 7.1）、CommonVoice 9.2（8.5）；有 faster-whisper 版。
- **N49** whisper.cpp 的 server：https://github.com/ggml-org/whisper.cpp/tree/master/examples/server ——`/inference`、`/load`、`--inference-path`；SPDX `MIT`。
- **N50** RTX 5090：https://www.nvidia.com/en-us/geforce/graphics-cards/50-series/rtx-5090/ （搜尋摘要）——32 GB GDDR7。

**補充第一版的兩條**（第一版 `sources.md` 沒有抄到的部分；網址同第一版）
- 〔J8〕もち子さん的規約，禁止事項裡有：「出力した合成音声を利用し作成を行ったボイスチェンジャーモデルの使用やAI学習。」
- 〔J11〕後鬼的規約第 5 條：禁止拿這個音源和輸出的聲音去做新的音響模型或變聲模型（一般的朗讀用途不在此限）。這是我讀到的摘要，日文原文這一輪沒抄到。

**專案內（讀檔確認，不是網路來源）**
- `Homebound/ProjectSettings/ProjectVersion.txt`：`m_EditorVersion: 6000.6.12f1`。
- `Packages/manifest.json`：沒有 `com.unity.ai.inference`。
- `Content/Story/Resources/Story/venues.json`：10 個去處；`items.json`：22 樣。
- `Dialogue/E9_Farewell.yarn`：`$say_see_you_close` 是「明天見。」或「星期一見。」。

---

## 11. 還沒有答案的事（取代 `open-questions.md` 的內容）

### 11.1 已經回答的（2026-12-10 11:00）

| # | 問題 | 你的回答 | 這一版怎麼用 |
|---|---|---|---|
| 1 | 會不會給別人玩 | 自己玩、給朋友看架構、不販售、也許免費分享 | 授權照「免費公開分享」看；GPL／AGPL 的程式庫不能進遊戲（除非公開整個遊戲的原始碼） |
| 2 | 聲音的來源 | 開源模型生成；關鍵句用調好的檔，其他用小引擎 | 整份第二版 |
| 3 | 語言 | 只先做日文 | 英文、中文延後 |
| 4 | 成人內容層的語音 | 先不用；需要時也用開源模型 | 生成流程是通用的工具；那一層是你的（DESIGN §3.1） |
| 5 | 即興對話 | 先不做 | 不規劃；小引擎留著當以後的基礎 |

### 11.2 要你決定的

| # | 決定 | 什麼時候 | 選項 |
|---|---|---|---|
| 1 | 她的聲音的方向 | 聽過試聽台 | 試聽台第一區的幾個方向 |
| 2 | **小引擎的形式** | 聽過試聽台 | (a)／(b)／(d)／(e) 的 E1–E4／(f)（§3） |
| 3 | 小引擎說誰的聲音 | 同上 | 她（要訓練，§5.1）／別人（(f)） |
| 4 | 要訓練她的小模型的話，底模用哪一個 | 階段 3 之後 | 學過 MOE-Speech 的 piper-plus 底模／從零開始（乾淨但更花時間）／再找 |
| 5 | 第二個大模型 | 聽過試聽台 | 試聽台第二區 |
| 6 | 語氣聲的清單 | 階段 1 | 第一版 §3.3 是初稿 |
| 7 | 要不要請懂日文的人看關鍵句 | 階段 2 | 要／不要 |
| 8 | 小引擎的 CPU 預算 | 階段 3 | 例如 VR 90 Hz 時，小引擎在背景執行緒、主執行緒每幀不超過 11 毫秒 |
| 9 | 要不要用つくよみちゃん的模型（如果選 piper-plus） | 選小引擎時 | 先問權利人「遊戲內的引擎」算不算禁止的「讓別人使用她的聲音」 |
| 10 | **5090 那台的作業系統** | 框架階段（§0A.7 階段 1） | Linux（vLLM-Omni 直接跑）／Windows：WSL2 裡跑 vLLM-Omni，或原生 Python 包 `qwen-tts`（§0A.3） |
| 11 | 伺服器軟體 | 5090 準備好時 | vLLM-Omni／SGLang-Omni／自己包的薄 API（§0A.2） |
| 12 | 要不要做形式 (g) | 階段 5 | 做（只在你的環境）／不做 |
| 13 | 第二個大模型要不要一開始就放上 5090 | 階段 2 | 建議放 Fun-CosyVoice3（§0A.3） |

### 11.3 查不到的

- **11:25 之後新增的**：
  - vLLM-Omni 能不能在 Windows 的 WSL2 裡用 GPU 跑（vLLM 官方只說用 WSL〔N35〕）。
  - 跑 CUDA 13 要多新的 NVIDIA 驅動（確切的版本號）。
  - vLLM-Omni 的 `--api-key` 是否和 vLLM 一樣只保護部分路徑〔N36〕。
  - Fish Community License 的「Hosted Service」怎麼定義〔M5〕。
  - Qwen3-TTS 的 Base 檢查點吃不吃 `instructions`（語氣指示）。
  - vLLM-Omni 的 `language` 欄位要填什麼值。
  - Fun-CosyVoice3 的權重大小。
  - Qwen3-TTS 在 5090 上的 RTF。
  - 查到的伺服器都沒有每個音的時間戳。
  - SGLang-Omni 的作業系統需求和金鑰支援。

- **VOICEVOX 的 ONNX Runtime 的條款**（VOICEVOX CORE 執行時要用）——找不到。
- **Unity Inference Engine 套件本身的授權**——這一輪沒查。
- **つくよみちゃん的官方年齡**——個人資料頁 404〔N6〕。
- **uPiper 附的 `multilingual-test-medium` 和 piper-plus 的 `zs-v1`、`bilingual-ja-en-v4` 的日文聲音來自哪個說話者、授權是什麼**〔N1〕〔N3〕。
- **Kokoro 的訓練程式有沒有公開**（要用 Kokoro 說她的聲音才需要）。
- **MeloTTS 日文的學習資料**。
- **在 RTX 5080 上訓練小模型要多久**——官方沒給數字〔N29〕。
- **Beatrice 2 的官方條款、能不能嵌入遊戲**〔N30〕。
- **學習資料清楚的日文底模**——這一輪沒找到。
- 第一版 `open-questions.md` 第一節裡和這一版仍然有關的：Qwen3-TTS 的訓練資料來源、取樣率、在 5080 上的速度（試聽台會量）；AivisSpeech 現在的預設模型是哪一個。

### 11.4 要實際試了才知道的（試聽台會回答一部分）

| # | 要試的 | 誰、在哪一個階段 |
|---|---|---|
| 1 | Qwen3-TTS 的日文自不自然；同一個設計的聲音念很多句會不會走樣；語氣的指示有沒有用 | 試聽台 |
| 2 | 小引擎候選的日文聽起來怎樣、念錯率（聽寫比對） | 試聽台 |
| 3 | 小引擎在你這台電腦的 CPU 上的 RTF（一個執行緒和多個執行緒） | 試聽台 |
| 4 | 短的聲音（うん、ふふ、嘆氣）合成得自不自然 | 試聽台 |
| 5 | uPiper 能不能在 Unity 6000.6.12f1 跑；Inference Engine 2.2.2 和專案其他套件衝不衝突 | 階段 3 |
| 6 | 小引擎在 VR 的幀時間裡會不會造成掉幀 | 階段 3、6 |
| 7 | 用大模型生成 1–2 小時資料微調的小模型，聽起來像不像她 | 階段 5 |
| 8 | 96 個代入的檔接在句子裡自不自然；用「整句列舉」還是「名稱單獨一個檔」比較好 | 階段 2 |
| 9 | 語氣聲＋中文字幕會不會突兀；語氣聲放的頻率 | 階段 1 |
| 10 | 拒絕的台詞聽起來夠不夠清楚 | 階段 1、2 |
| 11 | 5090 上三個服務（Base、VoiceDesign、語音辨識）同時開時顯示記憶體夠不夠；每個服務的上限怎麼設 | §0A.7 階段 2 |
| 12 | 區域網路上串流的第一段延遲、不串流時整句的等待時間 | §0A.7 階段 2、5 |
| 13 | 固定種子＋固定參考音時，同一句是不是每次都一樣（合批時的 `seeded_isolation`） | §0A.7 階段 2 |
| 14 | Unity 裡邊收邊播的串流播放器值不值得做（還是直接拿完整的檔） | §0A.7 階段 5 |
| 15 | 假的伺服器和真的伺服器在欄位、錯誤、逾時上的差異 | §0A.7 階段 1、2 |
