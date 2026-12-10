# 交接：日文語音合成伺服器（給這台機器上的 Agent）

> 你會讀到的只有這個資料夾。這份文件寫目標、限制和驗收；做法可以由你判斷——你能上網、能在這台機器上裝東西、能實際跑模型，這些都是我們做不到的。
> 寫這份的人在另一台電腦上**不能載入大模型**，所以所有和大模型有關的部分都**沒有實測**（每一處都有標）；請以官方文件和你實際跑出來的結果為準。
> 語言：這份用台灣繁體中文；指令、欄位名稱、授權條文照原文。

---

## 1. 這是什麼、為什麼

一個單機遊戲的角色語音。角色是一位 **24 歲的成年女性**（上班族）。台詞的日文已經寫好；要在**製作的時候**用開源的語音合成模型生成日文的聲音檔，聽過、挑過之後放進遊戲（遊戲本身不帶大模型）。

開發用的電腦記憶體不夠、要留給遊戲引擎，所以大模型放在這台（RTX 5090、64 GB 記憶體）。開發電腦上的批次工具會透過**區域網路**打這台的 HTTP API 要聲音，並自己記帳本、做檢查、做試聽頁。你要做的，就是把這台的語音伺服器架起來，讓它符合 `api-contract.md` 的約定。

## 2. 完成的定義

- [ ] 伺服器起來了，綁在這台的**區域網路位址**（不是 `0.0.0.0`、不對外網），**每個請求都要金鑰**。
- [ ] 符合 `api-contract.md`：至少第一級（`POST /v1/audio/speech`），以及第二級的「設計聲音」「註冊聲音」「種子」「健康檢查」。
- [ ] `selfcheck/selfcheck.py` 在**這台**跑一次、**沒有 FAIL**（WARN 要在回報裡解釋）；可以的話，從區域網路上的另一台電腦也跑一次。
- [ ] 重開機之後怎麼再起來，寫清楚（自動或手動都可以，寫出步驟）。
- [ ] 回報檔 `HANDOFF-RESULT.md` 照 §8 的格式寫好（**不要**把金鑰寫進去）。

## 3. 架構

```
開發電腦（區域網路）                         這台（RTX 5090）
┌─────────────────────────────┐   HTTP+金鑰   ┌──────────────────────────────────────────────────────────┐
│ 批次工具：台詞 → 請求          │ ───────────▶ │ voicelab-server（server/；檢查金鑰、補齊約定）              │
│ 帳本：誰、哪一句、種子、雜湊值  │ ◀─────────── │   路線 A：轉給 vLLM-Omni（只聽 127.0.0.1）                 │
│ 檢查：長度、無聲、念回來比對    │   聲音檔      │           ├ Qwen3-TTS VoiceDesign 服務                    │
│ 試聽頁 → 之後進遊戲            │              │           ├ Qwen3-TTS Base 服務                           │
└─────────────────────────────┘              │           └（選）Whisper／Fun-CosyVoice3                   │
                                              │   路線 B：直接載入官方 qwen-tts 套件（同一個行程）          │
                                              └──────────────────────────────────────────────────────────┘
```

**為什麼前面一定有 voicelab-server**：它把「設計聲音＋註冊」「健康檢查」「實際用的種子」「請求編號的暫存」這些約定補齊，並對**所有路徑**檢查金鑰（vLLM 的 `--api-key` 只保護 `/v1` 開頭的路徑，官方文件寫 "Do not rely on --api-key alone to secure vLLM."）。你可以換成別的做法，但**對外的 API 必須符合約定**；真的要不一樣，就在回報裡寫清楚差在哪裡，我們改用戶端的轉接。

## 4. 要跑什麼

### 4.1 模型（都要從官方的 Hugging Face 組織下載；不用登入）

| 用途 | 模型（repo id） | 我們看到的版本（commit） | 大小 | 授權（2026-12-10 查） | 必要嗎 |
|---|---|---|---|---|---|
| 設計聲音 | `Qwen/Qwen3-TTS-12Hz-1.7B-VoiceDesign` | `5ecdb67327fd37bb2e042aab12ff7391903235d3` | 4.52 GB | Apache-2.0 | 必要 |
| 照參考音念 | `Qwen/Qwen3-TTS-12Hz-1.7B-Base` | `fd4b254389122332181a7c3db7f27e918eec64e3` | 4.54 GB | Apache-2.0 | 必要 |
| 語音辨識（念回來比對） | `kotoba-tech/kotoba-whisper-v2.0-faster`（faster-whisper 用） | `f44edd35eaeb2274e85ac7b31fb2c6f59ff1c4bc` | 1.52 GB | MIT（HF 的 metadata；另一份調查寫 Apache-2.0，以模型頁為準） | 選配（開發電腦也能自己跑） |
| 第二個大模型 | `FunAudioLLM/Fun-CosyVoice3-0.5B-2512` | `29e01c4e8d000f4bcd70751be16fa94bf3d85a18` | 整個 repo 9.75 GB | Apache-2.0 | 選配（對照用） |

- 用 `hf download <repo> --revision <commit> --local-dir <資料夾>` 固定版本；看到更新的版本可以用，但回報裡寫你用的 commit。
- 權重用 safetensors（上面的 Qwen3-TTS 都是）。
- **不要**改用需要另外申請、付費、或授權禁止的模型（例：非商業授權、禁止拿輸出訓練別的模型的）。想加別的模型，先在回報裡提，不要自己決定。

### 4.2 兩條路（作業系統還不確定，兩條都寫；照這台的作業系統選）

| | 路線 A：vLLM-Omni＋閘道 | 路線 B：官方 qwen-tts 套件＋薄包裝 |
|---|---|---|
| 作業系統 | Linux 原生或 WSL2（vLLM 官方：不支援 Windows 原生） | Windows 原生或 Linux |
| 誰載模型 | vLLM-Omni（一個服務一個模型 → VoiceDesign、Base 各一個） | `server/` 的 `qwen3_tts` 後端（兩個模型同一個行程） |
| 好處 | 合批、吞吐量高；官方維護的伺服器；也能放 Fun-CosyVoice3 | 少一層；Windows 原生能跑；最容易照著約定 |
| 壞處 | 兩個服務都會先保留顯示記憶體，要各自設上限；版本更新快 | 一次只生成一句（有一把鎖）；沒有合批 |
| 我們測過的 | 閘道對「假的 vLLM-Omni」（照官方欄位模擬）全過 | 薄包裝的 HTTP 層全過；`qwen3_tts` 後端**沒有測過** |

**路線 A 的要點**（官方文件：<https://docs.vllm.ai/projects/vllm-omni/>，2026-12 查）
- 安裝頁寫：Linux、Python 3.12、CUDA 13.0 的 wheel（`uv pip install vllm==0.32.0 --torch-backend=cu130`、`uv pip install vllm-omni==0.32.0`），映像 `vllm/vllm-omni:v0.32.0`；同一頁也寫原始碼版本對應 vLLM 0.34.0。**版本以你當下看到的官方頁為準**。需要能跑 CUDA 13 的驅動。
- Qwen3-TTS 的官方啟動範例：`vllm serve Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice --deploy-config vllm_omni/deploy/qwen3_tts.yaml --omni --port 8091 --trust-remote-code --stage-overrides '{"0":{"enforce_eager":true},"1":{"enforce_eager":true}}'`（VoiceDesign、Base 換模型名稱）。
- 兩個服務都綁 `127.0.0.1`，只讓閘道連；`server/examples/route-a-linux.sh` 是範本。
- 閘道：`python server/run_server.py --backend vllm_omni --backend-opt design_url=http://127.0.0.1:8091 --backend-opt base_url=http://127.0.0.1:8092 --host <區域網路位址> --port 8090`（金鑰在環境變數 `VOICELAB_API_KEY`）。
- 選配：Fun-CosyVoice3 也開一個 vLLM-Omni 服務（官方：`vllm serve FunAudioLLM/Fun-CosyVoice3-0.5B-2512 --omni --port <埠> --trust-remote-code`），在閘道加第二個後端（`--backend vllm_omni` 再給一次，用 `--backend-opt 1:model_id=cosyvoice3 --backend-opt 1:design_url= --backend-opt 1:base_url=http://127.0.0.1:<埠>`；它不吃 `task_type` 的話加 `--backend-opt 1:send_task_type=false`）。
- WSL2 裡用顯示卡的條件我們沒查證，請以 NVIDIA／Microsoft 的官方文件為準。

**路線 B 的要點**
- 一個獨立的虛擬環境（或容器）。先裝 PyTorch：**RTX 50 系列要 2.7 以上、CUDA 12.8 以上的版本**（例：`pip install torch torchaudio --index-url https://download.pytorch.org/whl/cu128`），再 `pip install -r server/requirements-qwen3tts.txt`（`qwen-tts==0.1.1`，Apache-2.0）。官方建議 Python 3.12；3.13 應該也可以（沒測）。
- FlashAttention 2 是官方「建議」不是必要；預設用 `sdpa`。
- 啟動：`server/examples/route-b-linux.sh` 或 `route-b-windows.ps1`。
- `qwen3_tts` 後端照 qwen-tts 0.1.1 的原始碼寫：`Qwen3TTSModel.from_pretrained(path, device_map="cuda:0", dtype=torch.bfloat16, attn_implementation="sdpa")`、`generate_voice_design(text, instruct, language)`、`create_voice_clone_prompt(ref_audio=(wav, sr), ref_text=...)`、`generate_voice_clone(text, language, voice_clone_prompt=...)`。種子用 `torch.manual_seed`。**跑不起來就照實際的錯誤改，改了什麼寫進回報。**

### 4.3 我們預期、但沒驗證的
- Qwen3-TTS 的 Base（照參考音念）**不接受**語氣指示（官方模型表的 Instruction Control 欄是空的）；伺服器會照常生成，並在標頭 `x-voicelab-ignored` 列出 `instructions`。
- 輸出取樣率 24 kHz（vLLM-Omni 文件寫的）。
- 兩個 1.7B 模型加語音辨識放得進 32 GB 顯示記憶體。
- 同樣的種子在顯示卡上不一定能完全重現；selfcheck 會比對，請照實回報。

## 5. 限制（一定要遵守）

1. **只用開源、授權允許這樣用的模型**。基準：生成的聲音檔之後可能跟著一個**免費分享**的遊戲散布。每個裝上去的模型記下名稱、版本、來源網址、授權。
2. **不複製任何真人的聲音**。參考音只能是模型的「聲音設計」功能合成出來的，或模型官方內建、授權允許的聲音。不從網路上找任何人的錄音。（伺服器預設只接受 `consent` 以 `synthetic:` 開頭的註冊。）
3. 角色是 **24 歲的成年女性**：聲音要是成年人的聲音；不用任何聽起來像小孩的聲音、預設角色或描述。設計聲音的描述要寫明年齡（`samples/samples.json` 有範例）。
4. 只從官方來源下載（模型作者的 Hugging Face／GitHub 組織、官方文件指的套件名稱；套件名稱逐字核對）。不用需要申請或付費的服務。**不把這台機器上任何帳號的權杖用在這件事上**；需要登入才能下載的，先回報，不要自己決定。
5. 伺服器**只開給區域網路**、**要帶金鑰**。金鑰由你產生（例：`python -c "import secrets; print(secrets.token_urlsafe(32))"`），放在環境變數或只有服務帳號讀得到的地方，**不寫進任何會被提交的檔案**。不對外網開放、不設任何對外的通道（連接埠轉發、隧道、公開分享連結都不要）。防火牆最好只開給開發電腦的位址。
6. 記錄只寫中繼資料（伺服器預設如此）；收到的台詞**不送到任何外部服務**。
7. 這台機器上其他的東西不要動；裝在一個獨立的資料夾（或容器）裡，並寫清楚怎麼整個移除。需要管理員權限的步驟（安裝驅動、系統服務、防火牆規則）先問使用者。

## 6. 建議的順序

1. 看環境：作業系統、顯示卡和驅動、可用的 CUDA 版本、磁碟（模型＋環境約 20–40 GB；容器映像另計）、Python。
2. 先用測試後端確認接線（不用模型、幾分鐘）：`pip install -r server/requirements-base.txt` → `python server/run_server.py --backend tone --port 8090` → `python selfcheck/selfcheck.py --url http://127.0.0.1:8090`。
3. 選路線 A 或 B，下載模型、裝好、起來（先只聽 `127.0.0.1`）。
4. 在本機跑 selfcheck，修到沒有 FAIL。
5. 產生金鑰，改成聽區域網路位址，開防火牆（只給區域網路），再跑一次 selfcheck（帶金鑰）。
6. 寫重開機後怎麼起來、怎麼移除。
7. 寫 `HANDOFF-RESULT.md`。

## 7. 驗收：selfcheck

```bash
export VOICELAB_API_KEY=<金鑰>        # Windows PowerShell：$env:VOICELAB_API_KEY = "<金鑰>"
python selfcheck/selfcheck.py --url http://<區域網路位址>:8090 --local-gpu --out selfcheck-report.txt --save-audio selfcheck-audio
# 直接對 vLLM-Omni（沒有閘道）時：
python selfcheck/selfcheck.py --vllm-omni --design-url http://127.0.0.1:8091 --url http://127.0.0.1:8092
```

它會做：健康檢查、金鑰（沒帶／錯的要被拒絕）、列出模型和聲音、設計一個聲音（描述＝`samples/samples.json` 的第一個）、用它念三句日文（短、中、長）、同樣的種子念兩次比對、語氣指示、四種錯誤的請求、請求編號的暫存、語音辨識（有的話）、速度（念一秒的聲音要算幾秒）和顯示記憶體。只用 Python 標準函式庫。

**通過**：沒有 FAIL。WARN 要在回報裡說明（例：同樣的種子兩次不完全一樣）。`--save-audio` 存下來的聲音不用給我們（我們會自己生成），但你可以聽一下確定不是雜音。

## 8. 回報：`HANDOFF-RESULT.md`（使用者會帶回來）

```markdown
# 語音伺服器交接結果
- 日期：
- API 的網址：http://<區域網路位址>:<連接埠>   （金鑰怎麼交給使用者：<例：當面、使用者自己設>；金鑰本身不要寫在這裡）
- 作業系統／驅動／CUDA／Python：
- 走哪一條路（A／B／其他）和原因：
- 裝了什麼：每一個模型和套件的名稱、版本（commit）、來源網址、授權
- selfcheck：結果（附 selfcheck-report.txt）、WARN 的說明
- 實測：RTF（念一秒要算幾秒）、顯示記憶體（閒置／生成時）、第一次載入要多久
- 和 api-contract.md 不一樣的地方：
- 已知的問題：
- 重開機後怎麼起來：
- 怎麼整個移除：
```

## 9. 我們的約定 vs vLLM-Omni 實際的欄位（轉接要對的地方）

| 項目 | 約定（`api-contract.md`） | vLLM-Omni 文件（2026-11／12） | 閘道（`vllm_omni` 後端）怎麼處理 |
|---|---|---|---|
| 念 | `POST /v1/audio/speech`：`input`、`voice`、`response_format`、`language`、`task_type`、`seed`、`instructions`、`ref_audio`、`ref_text`、`max_new_tokens`、`extra_params` | 同名；另有 `stream`、`stream_format`、`non_streaming_mode`、`initial_codec_chunk_frames`、`cache_salt`、`sample_rate`（Qwen3-TTS 8000／24000）；新版文件把 `temperature` 放在最上層 | 原樣轉送；`extra_params` 裡的 `temperature` 等攤平到最上層 |
| 語言 | `Japanese`（也收 `ja`） | `Japanese`、預設 `Auto` | 轉成 `Japanese` |
| 設計聲音 | `POST /v1/audio/voices/design`（一步：設計＋註冊） | 沒有；要對 VoiceDesign 服務 `POST /v1/audio/speech`（`task_type: VoiceDesign`、`instructions`），再對 Base 服務 `POST /v1/audio/voices` | 閘道自己存參考音，第一次用到時才註冊到 Base 服務 |
| 註冊聲音 | `POST /v1/audio/voices`（multipart：`audio_sample`、`name`、`consent`、`ref_text`、`speaker_description`） | 同名；存在 `SPEAKER_SAMPLES_DIR`（預設 `~/.cache/vllm-omni/speakers`），重開會讀回來 | 註冊失敗（400）就改成每次送 `ref_audio` |
| 列出／刪除聲音 | `GET /v1/audio/voices`、`DELETE /v1/audio/voices/{name}` | 同 | — |
| 取回參考音 | `GET /v1/audio/voices/{name}/sample` | 沒有 | 閘道自己有 |
| 健康檢查 | `GET /health` 回 JSON（能力、模型、顯示記憶體） | 文件沒寫專用的；vLLM 系一般是 `/health` 回 200、沒有本體 | 閘道自己回 JSON，啟動時等上游 `/health` 變 200 |
| 實際的種子、耗時 | 標頭 `x-voicelab-seed`、`x-voicelab-generation-seconds` | 沒有（有 `x-audio-sample-rate`、`x-audio-duration-seconds` 等） | 閘道補上 |
| 請求編號的暫存 | `X-Request-Id` 重送回同一份 | 沒有 | 閘道做 |
| 金鑰 | 每個路徑都檢查 | `--api-key` 只保護 `/v1` 等開頭的路徑；文件建議另外加保護 | 閘道對每個路徑檢查；vLLM 服務只聽 127.0.0.1 |
| 語音辨識 | `POST /v1/audio/transcriptions`（OpenAI 格式） | vLLM 另開 Whisper 服務；或 Speaches（MIT） | `--asr openai_asr --asr-opt url=http://127.0.0.1:<埠>` |
| 每個音的時間 | 保留（v0.1 不要求） | 沒有 | — |

## 10. 這個資料夾裡有什麼

```
README.md            從哪裡開始讀
HANDOFF.md           這一份
api-contract.md      API 的約定（不能換；要換先回報）
server/              參考實作（voicelab-server）：HTTP 層、後端（tone／qwen3_tts／vllm_omni／faster_whisper）、啟動範本
selfcheck/           自我檢查（只用標準函式庫）
samples/             測試用的日文句子和設計聲音的描述
```
