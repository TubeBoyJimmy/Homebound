# 《Homebound》（暫名）專案現狀

> 更新：2026-12-05（M0、M3、M1a 已 commit；里程碑為桌面先行；DESIGN.md v1.0 尚未審閱）
> 設計文件：[DESIGN.md](DESIGN.md)

---

## 1. 現在在哪裡

| 項目 | 狀態 |
|---|---|
| 題材 | DESIGN.md v1.0 草稿，尚未審閱。使用者 2026-12-05 授權先開始實作 |
| 內容規則 | DESIGN.md §1（R1–R18），2026-12-05 全部確認 |
| 專案位置 | 已改名：`e:\Dev\TestGame2\Homebound`（舊的 `ChikanTrain` 資料夾已不存在） |
| 里程碑順序 | 桌面先行（2026-12-05 依使用者偏好調整）：M0 ✅ → M3 ✅ → M1a → M2 → M4 → M5 → M1b（VR）→ M6 → M7 |
| M0 整理與改名 | ✅ 已 commit（`214d655`，分支 `homebound/m0-m3`） |
| M3 規則核心 | ✅ 已 commit（`2535e04`，分支 `homebound/m0-m3`） |
| M1a 桌面互動骨架 | ✅ 已 commit（分支 `homebound/m0-m3`）：意圖層、桌面按鍵、R13 的桌面守則、`GameRoot` 接上 `GameState`、除錯面板 v1 |
| M2 角色工作鏈 | 等你確認女主角模型，以及 idle 動畫（見 [docs/VRM_GUIDE.md](docs/VRM_GUIDE.md)） |
| 女主角候選模型 | `模型/女/主要/2290888234298164700.vrm`（ユズキ，作者 Tovie）。已查：8 個檔案的授權都允許性相關用途、改造、再配布；主要模型的頭像看起來是成年上班族。未查：全身體型、7 個變體的外觀、VRoid Hub 頁面上的額外條款與第三方素材、作者對角色的描述 |
| M1b VR 導入 | 排在 M5 之後；需要你安裝 SteamVR、配對 Steam Frame |
| 下一步 | 你試玩桌面操作手感；決定 commit 方式；準備女主角模型 |

## 2. 驗證結果（2026-12-05）

| 項目 | 結果 | 怎麼驗證 |
|---|---|---|
| 編譯 | 成功；Console 0 個錯誤、0 個警告 | `script recompile` → `console status` |
| EditMode 測試 | 100 個全部通過（M3 70 個＋M1a 30 個） | `test run --mode editor` |
| PlayMode 測試 | 10 個全部通過（開機冒煙 1 個＋M1a 驗收 9 個） | `test run --mode playmode --async-tests true` → `test status` |
| 實際進入 Play Mode | 車廂、互動物件、女主角佔位、除錯面板（中文正常顯示）都出現；Console 0 個錯誤 | `editor.playmode start` → `capture game_view` |
| 實際按鍵手感 | 還沒試：需要你親自操作 | — |
| 舊名稱殘留 | `Assets`、`ProjectSettings`、`Packages` 內搜尋 `suspicion\|OnCaught\|WitnessPatrol\|AddSatisfaction\|Chikan`，沒有結果 | `grep` |

## 3. 專案結構

```
e:\Dev\TestGame2\
├─ DESIGN.md、STATUS.md
└─ Homebound\                           Unity 專案
   ├─ AgentScripts\                     CLI 查詢用腳本（被 gitignore）
   └─ Assets\
      ├─ Homebound\
      │  ├─ Scenes\Boot.unity           唯一的場景：只有一個掛著 GameRoot 的物件
      │  ├─ Scripts\Core\               Homebound.Core：純 C#，不依賴 UnityEngine
      │  │  ├─ ContentRules.cs          R1、R8、R10、R13、R17、R18 的數值與檢查（每個數值只有一行）
      │  │  ├─ GameState.cs             總入口：時間、訊號、關係、同意、事件、存讀檔
      │  │  ├─ Common\ Time\ Transit\ World\ Signals\
      │  │  ├─ Relationships\           RelationshipService：對外只給複本
      │  │  ├─ Consent\                 ConsentGate、ConsentDecision（R4–R11）
      │  │  ├─ Events\                  EventDirector：沒有接觸觸發（R12）
      │  │  └─ Save\                    SaveData、SaveMigrator、ISaveSerializer
      │  ├─ Scripts\Interaction\        Homebound.Interaction：意圖層（純 C#，不引用 Unity、Input System、XRI）
      │  │  ├─ IntentTypes.cs           動作、意圖、結果
      │  │  ├─ Interactables.cs         可抓、可按、座位、收件者、角色等介面
      │  │  └─ InteractionRouter.cs     規則：雙手狀態、坐著與否、R13 白名單
      │  ├─ Scripts\Runtime\            Homebound.Runtime：Unity 執行層
      │  │  ├─ GameRoot.cs              組合根：建立 GameState、意圖路由器，組出車廂、玩家、角色、除錯面板
      │  │  ├─ Player\                  桌面輸入、按鍵對應、準心、第一人稱控制、手、R13 範圍檢查
      │  │  ├─ Interactables\           吊環／扶桿、可撿起的物品、按鈕、座位
      │  │  ├─ Characters\              角色載入、CharacterPresence（準心目標＋範圍）
      │  │  ├─ Locations\               車廂灰盒
      │  │  ├─ DebugTools\              除錯面板（F1）
      │  │  └─ Save\JsonSaveSerializer.cs
      │  └─ Tests\EditMode\、Tests\PlayMode\
      ├─ StreamingAssets\Characters\    女主角模型放這裡，檔名 Heroine.vrm
      └─ Settings\                      URP 設定
```

## 4. 環境

| 項目 | 狀態 |
|---|---|
| 作業系統 | Windows 11 Pro |
| PC | Intel Core Ultra 9 290K Plus、NVIDIA GeForce RTX 5080、約 48 GB RAM |
| Unity | 6000.6.12f1（Hub MSIX 版安裝；Editor 路徑 `C:\Program Files\Unity\Hub\Editor\6000.6.12f1`） |
| Unity CLI | 1.3.0（`%LOCALAPPDATA%\Unity\bin\unity.exe`）；MSIX 重定向問題已用 Junction 修復：`%LOCALAPPDATA%\Unity` → Hub LocalCache |
| unity-pipeline skill | 已安裝於 `~/.claude/skills/unity-pipeline` |
| Editor | 開著：一般編輯模式、Boot 場景，auto-tick 開啟 |
| Unity Hub | 已重新加入 `e:\Dev\TestGame2\Homebound`（2026-12-05） |
| Steam | 已安裝；SteamVR 尚未驗證（M1b） |
| 頭盔 | Steam Frame（M1b 開始使用） |

## 5. 已查證的技術事實

### 5.1 上一個 session 驗證過的（沿用）

- VRM 載入：`UniVRM10.Vrm10.LoadPathAsync(path)` → `Vrm10Instance`（本身就是模型根節點的 MonoBehaviour）；0.x 模型會自動轉換
- `UniGLTF.Utils` asmdef 的 `autoReferenced=false` → 專案腳本必須透過自己的 asmdef 引用（CS0012 的根本原因）
- VRM10 套件的 assembly 名稱是 `VRM10`，namespace 是 `UniVRM10`
- 內建 legacy font 名稱是 `LegacyRuntime.ttf`（UGUI Text 可用）
- Play mode 中，`editor.playmode start` 對已在執行的 session 沒有作用；要重測必須先 stop 再 start
- 游標鎖定：`Cursor.lockState=Locked`＋`visible=false`；Esc 切換、點擊重新鎖定

### 5.2 本 session 查證

- `Vrm10Importer` 在執行中載入時，會建立人形 Avatar 並加上 `Animator`（套件原始碼 `Runtime/IO/Vrm10Importer.cs` 第 172–175 行）→ 可以套用人形動畫
- `Vrm10.LoadPathAsync` 有 `vrmMetaInformationCallback` 參數，可以在載入前讀取授權資訊
- `VRM10ObjectMeta` 有 `SexualUsage`、`ViolentUsage`、`PoliticalOrReligiousUsage`、`AntisocialOrHateUsage`、`Redistribution` 等欄位
- 已移除的 `AliciaSolid.vrm`：meta 寫著 `sexualUssageName: Disallow`、`violentUssageName: Disallow`
- Unity registry：XRI 3.7.0、OpenXR 1.19.0、XR Hands 1.10.0；`7.0.0-pre.1` 系列需要 Unity 7000，不使用
- XRI 3.7.0 附的範例：Starter Assets、XR Interaction Simulator、World Space UI、Hands Interaction Demo 等
- Test Framework 1.8.0 是 builtin 套件，本來是間接依賴；已加進 manifest 成為直接依賴
- GitHub：UniVRM 最新版 v0.131.4（與已安裝相同）；Yarn Spinner for Unity v3.3.2（MIT）；Ink Unity Integration 2.0.0（授權顯示 NOASSERTION）
- Unity 6.6 把 `Object.FindFirstObjectByType<T>()` 標成過時（CS0618），改用 `FindAnyObjectByType<T>()`；帶 `FindObjectsSortMode` 的 `FindObjectsByType` 也過時，改用不帶參數的 `FindObjectsByType<T>()`
- 專案的 Run In Background 是開著的（`runInBackground: 1`）：Editor 失去焦點時 Play Mode 仍會繼續跑，PlayMode 測試不會卡住
- `Settings/SampleSceneProfile.asset` 被 `PC_RPAsset`、`Mobile_RPAsset` 引用，不能刪
- 改名後第一次開 Editor 時卡在「Scene Backup Detected」：上一個 session 的 Editor 沒有正常關閉，在 `Temp/__Backupscenes` 留下備份。備份內容只有場景設定、沒有物件，刪除後就正常

### 5.3 工具小提醒

- Git Bash 會把 `/GameRoot` 這類以 `/` 開頭的參數轉成 Windows 路徑；呼叫 unity CLI 前先 `export MSYS_NO_PATHCONV=1`
- `git rm` 對已經 stage 成「搬移」的檔案會拒絕刪除，要加 `-f`
- 等編譯或等測試：不要在前景 sleep，改在背景執行輪詢 `script recompile_status` 或 `test status` 的腳本
- Python 用 `-I`（隔離模式）時會忽略 `PYTHONIOENCODING`；要在 cp950 主控台印出非 ASCII 字元，改加 `-X utf8`
- WMI 回報的顯示卡記憶體（`AdapterRAM`）是 32 位元欄位，會溢位，不要拿來判斷 VRAM

## 6. 常用驗證指令

```powershell
$env:PATH = "$env:LOCALAPPDATA\Unity\bin;$env:PATH"
$p = "e:\Dev\TestGame2\Homebound"
unity open $p --until-ready
unity command script recompile --project-path $p
unity command script recompile_status --project-path $p
unity command console status --project-path $p
unity command console get --level error --project-path $p
unity command test run --mode editor --project-path $p
unity command test run --mode playmode --async-tests true --project-path $p
unity command test status --project-path $p
unity command editor.playmode start --project-path $p
unity command editor.playmode stop --project-path $p
unity command capture game_view --project-path $p --output-path <png>
```

## 7. git 狀態

- 目前分支：`homebound/m0-m3`。沒有 remote。

| Commit | 分支 | 內容 |
|---|---|---|
| M1a（見 `git log`） | `homebound/m0-m3` | M1a 桌面互動骨架與測試；模型檔加入 `.gitignore` |
| `db450e5` | `homebound/m0-m3` | 文件：里程碑改為桌面先行、VRM 取得指南 |
| `2535e04` | `homebound/m0-m3` | M3 規則核心與測試；寫入確認過的規則數值 |
| `214d655` | `homebound/m0-m3` | M0 改名、移除舊機制與樣例模型、新的組件結構、Boot 場景 |
| `73debd6` | `master` | 舊題材 Phase 3（`master` 目前停在這裡） |

- 要把這些 commit 併回 `master`：`git switch master`，再 `git merge --ff-only homebound/m0-m3`。
- 模型檔不進版本控制（`.gitignore`）：repo 根目錄的 `模型/`（約 150 MB，含 R18 變體），以及 `StreamingAssets/Characters/` 裡的 `.vrm` 和它們的 `.meta`。從 git 重新取出專案時，要自己把女主角模型放回去，否則會顯示膠囊佔位。

## 8. 已知事項

1. 角色目前是膠囊佔位，M2 換成你的模型。
2. 遊戲內時鐘固定在第 0 天 18:40，M5 才開始走。
3. 車廂邊界還假設車廂在原點，M5 改成地點場景時處理。
4. 玩家沒有碰撞體：可以穿過扶桿和長椅，只有牆邊和角色範圍會擋住。
5. 對角色的「遞東西」路徑已經寫好，但角色還不接收物品，要到 M4 的事件才會用到。
6. 桌面的手部錨點在鏡頭前約 0.5 公尺。拿著東西停在她範圍邊界（0.6 公尺）時，物品會伸進她的模型，M4 做遞東西時一併調整（§6 U10）。
7. VRM 模型的載入路徑（非同步載入、補上的碰撞體、角色較晚出現）只用膠囊驗證過。M2 第一步要把 PlayMode 測試等待角色的方式改成以時間計算，因為 20 MB 的模型可能超過目前的 300 幀上限。
8. `AliciaSolid.vrm` 已從工作目錄移除，但還留在舊 commit 的歷史裡。
