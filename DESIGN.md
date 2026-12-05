# 《癡漢電車》（暫名）設計文件

> 狀態：v0.2（2026-12-05）
> 目的：個人興趣開發（不販售）
> 開發模式：**先非 VR（桌面模式）開發，後續再加 VR 模式**
> 最終平台：PC → SteamVR → 串流至 Steam Frame 頭盔

---

## 0. v0.2 變更摘要（相對於 v0.1）

1. 開發順序改為「桌面模式先行、VR 後補」：前期不需要頭盔即可迭代，VR 相關設計延後。
2. 取消販售導向：移除 Steamworks 費用、商店頁面、分級審查等需求。
3. 新增「雙模式架構」章節：從第一天就把輸入與相機抽象化，讓 VR 是「加裝」而非「重寫」。

---

## 1. 技術棧

| 項目 | 選擇 | 備註 |
|---|---|---|
| 引擎 | **Unity 6 LTS ＋ C#** | 桌面與 VR 雙模式皆成熟；開發者有 C/C++（UEFI）背景，C# 上手成本低 |
| 授權 | Unity Personal（免費） | 不販售、無營收，個人版綽綽有餘 |
| 頭盔（VR 階段才需要） | **Steam Frame**（Valve，2026-09 發售） | 已查證：串流優先設計、Wi-Fi 6E 專用 dongle、內建 eye tracking |
| VR runtime（VR 階段） | **SteamVR** ＋ OpenXR | 桌面開發期間完全不需要 |
| 串流（VR 階段） | Steam Link 無線串流 | 遊戲本體跑在 PC 上；建議加裝 6E dongle 降延遲 |
| 美術 | 動漫風：**VRoid Studio**（免費）＋ Unity toon shader | 角色關卡才需要 |
| 上架 | **不需要**（興趣開發） | 可選：加入 Steam 非 Steam 遊戲庫，方便用 Steam Link 啟動 |

---

## 2. 雙模式架構（桌面先行、VR 後補的關鍵）

原則是「**一套遊戲邏輯，兩套外殼**」：

### 2.1 輸入抽象層
- 定義統一的「互動意圖」：`Reach(目標)`、`Grab`、`Trigger`、`Release`。
- 桌面實作：滑鼠游標＝手、左鍵點擊＝trigger、按鍵＝grip。
- VR 實作：手把 raycast/近場偵測＝手、trigger＝Trigger、grip＝Grab。
- 遊戲邏輯只讀抽象層，不直接讀裝置。這是 VR 能後補的核心條件。

### 2.2 相機抽象層
- 桌面：一般第一人稱相機（WASD＋滑鼠）。
- VR：XR Origin（頭顯＝相機）。
- 場景與角色只依賴「observers 位置/視線」介面，不假設來源。

### 2.3 互動設計對應
| 概念 | 桌面 | VR |
|---|---|---|
| 伸手觸碰 | 滑鼠游標＋點擊 | 手把靠近＋trigger |
| 扶拉環 | 按鍵切換姿勢 | 單手實際握住拉環 |
| 注視行為 | 游標停留 | 頭部/眼睛朝向（VR 階段可加眼動） |
| 反饋 | 音效＋畫面效果 | haptic 震動＋音效＋畫面效果 |

### 2.4 桌面開發期間的紀律
- 所有 VR 專屬功能（haptic、手部模型、眼動）標記為 `VR-only`，桌面模式降級為音效/提示，**不寫死在遊戲邏輯裡**。
- 場景比例、互動距離用真實尺度（車廂寬約 2.3m、拉環高度約 2m），VR 階段不必重調。

---

## 3. 遊戲設計

### 3.1 定位
第一人稱**互動**體驗遊戲（非影片）：玩家的「手部動作」就是玩法本體。桌面模式以滑鼠模擬手部，VR 模式以真實手勢。

### 3.2 場景與節奏
- 深夜通勤電車車廂，第一人稱視角。
- 列車持續行駛；**到站＝節奏點**：結算 → 事件 → 下一站。
- 可換車廂；不同車廂＝不同乘客組合／難度。桌面模式換車廂用按鍵/選單，VR 用 teleport。

### 3.3 核心循環
1. **選目標**：車廂內 NPC（女學生、OL、醉漢、目擊者…）各有狀態與敏感參數。
2. **接近與互動**：伸手觸碰；proximity 偵測＋Trigger。位置、力度、頻率影響「滿足度」。
3. **反應系統**：NPC 臉紅、心跳音、掙扎；部分會突然回頭（對視 mini-game：需移開視線假裝若無其事）。
4. **風險系統**：目擊者、列車長巡視、車窗倒影 →「可疑值」滿 → 尷尬事件或被請下車。
5. **到站結算**：分數 → 解鎖新車廂、新角色、新服裝 → 重複並加深。

### 3.4 VR 階段加裝內容（桌面版完成後）
- 真實手部模型＋手指彎曲偵測；觸碰瞬間 controller haptic 回饋。
- 姿勢限制：單手扶拉環、另一手「作業」。
- 注視行為被 NPC 察覺（VR 階段可實作 eye tracking：Steam Frame 內建，Unity 端 API 支援度**未查證**）。
- 空間化音效隨頭部朝向變化。

### 3.5 美術與音訊
- 角色：VRoid Studio 建模 → Unity toon shader。
- 車廂場景：Booth.pm／Unity Asset Store 現成電車車廂模型起步。
- 動畫：Mixamo 基礎人形動畫＋Asset Store 互動類資產；關鍵互動手 K 或程序化 IK。
- 音效：列車行進、鐵軌、喘息、心跳、NPC 語音（Phase 3 決定來源）。
- 不販售 → 無分級/商店素材需求；無修正內容沒有審查限制。

---

## 4. 開發工具清單

### 現在就需要（桌面階段）
1. **Unity Hub ＋ Unity 6 LTS**（免費）
2. **Blender**（免費，模型檢視／修改）
3. 版本控制：建議 `git init`（目前資料夾尚無 git）

### VR 階段才需要
4. **Steam ＋ SteamVR**（免費）
5. Steam Frame 串流驗證（Wi-Fi 6E dongle 或高頻寬 Wi-Fi）

### 角色／內容階段
6. **VRoid Studio**（免費）
7. Audacity（音訊剪輯，免費）
8. Krita（UI 平面，免費）

### 素材來源
- Booth.pm（日本創作者市場，此類型素材豐富）
- Unity Asset Store
- Mixamo（免費動畫庫）

---

## 5. 里程碑（修訂版）

### Phase 0：環境搭建（目標：Unity 內跑得起來的空場景）✅ 2026-12-05 完成
- [x] 安裝 Unity Hub ＋ Unity 6 LTS（6000.6.12f1；另有 Unity CLI 1.0.1 可從終端機驅動 Editor）
- [x] 建立專案（URP 模板 `com.unity.template.urp-blank`，專案名 ChikanTrain），git init
- [x] （此階段不需要頭盔）

### Phase 1：桌面灰盒原型（目標：車廂內用滑鼠能「伸手互動」）✅ 2026-12-05 程式碼完成
- [x] 車廂灰盒（真實尺度：車廂 2.3×20×2.1m、拉環桿與吊環、長椅；運行時由 `TrainCarBuilder` 生成）
- [x] 第一人稱移動（WASD＋滑鼠，`FirstPersonController`）
- [x] **輸入抽象層**：`IInteractionDevice` 介面＋`DesktopInteractionDevice` 滑鼠實作
- [x] 一個 capsule NPC：proximity 偵測＋觸發反應（`NpcCapsule`，程序化 beep 佔位音效）
- [x] 驗證鏈：CLI recompile 零錯誤、play mode 截圖確認車廂生成、Console 零錯誤
- [ ] 互動實測（玩家實際靠近 NPC 聽反應音效）——待玩家於 Editor 內確認

### Phase 2：桌面核心循環（目標：完整玩一輪「上車→互動→被目擊→到站結算」）✅ 2026-12-05 程式碼完成
- [x] 目標選擇與滿足度系統（以右手射線 raycast 觸碰取代獨立選目標UI；`GameSession.AddSatisfaction`）
- [x] NPC 反應系統（`NpcController`：Reacted 臉紅 → Confronted 回頭對視、移開視線 2s 化解 → Cooldown）
- [x] 可疑值與目擊者 AI（`WitnessPatrol` 巡視＋注視錐判定；手在動＋被注視 → 可疑值上升）
- [x] 到站結算＋事件（60s 循環；結算面板顯示本輪滿足度／可疑值；被抓住事件）
- [x] 基礎 UI（`Hud`：滿足度、可疑值、車廂倒數、結算面板；運行時生成）
- [x] 驗證：recompile completed、Console 零錯誤、play mode 截圖確認 HUD 與巡視（git 9840f5b）
- [ ] 玩家實測反饋（手感、數值平衡）——待玩家確認

### Phase 3：內容生產
- [ ] VRoid 角色進場景（取代 capsule）
- [ ] 多角色、多車廂、服裝解鎖
- [ ] 音訊全量製作

### Phase 4：VR 模式加裝（目標：Steam Frame 裡玩同一套遊戲）
- [ ] 安裝 Steam＋SteamVR，驗證 Steam Frame 串流鏈路
- [ ] Unity XR Plug-in Management ＋ OpenXR／XR Interaction Toolkit 整合
- [ ] 輸入抽象層接上 VR 實作（手部模型、haptic）
- [ ] 相機抽象層切換（桌面 ↔ XR Origin）
- [ ] 效能驗證（單眼 2160×2160、72–144 Hz，目標 90 fps+，取決於 PC GPU——**未查證**你的 GPU 規格）
- [ ] （stretch）eye tracking 視線玩法

### Phase 5（可選）：收尾
- [ ] 加入 Steam 非 Steam 遊戲庫，方便 Steam Link 啟動
- [ ] 個人使用最佳化（存檔、設定選項）

---

## 6. 給 C/C++（UEFI）背景開發者的筆記

語法不是問題，需要換腦的是以下概念：
- **元件式架構**：沒有 `main()` 迴圈；遊戲迴圈由引擎接管，你實作各 component 的回呼（Update 等）。
- **協程（Coroutine）**：非執行緒的異步流程控制，用於演出序列；不要直覺地開 thread 碰 Unity API（大部分 API 只能在主執行緒呼叫）。
- **Physics Raycast**：VR 互動的基礎（偵測手部碰到的東西），桌面階段先用滑鼠 raycast 練習同一套概念。
- 桌面先行的好處：前期學習曲線集中在「Unity 遊戲開發」本身，XR 框架（XR Interaction Toolkit）留到 Phase 4，一次只學一個新變數組。
- 建議學習順序：Unity 官方入門教學（1–2 個）→ 直接開做 Phase 1。

---

## 7. 未查證事項（動工前需確認）
- 你的 PC GPU 規格與 VR 階段 90 fps 達成度（Phase 4 實測）。
- Steam Frame eye tracking 在 Unity 端的 API 支援（Phase 4 stretch goal）。
- Unity 6 LTS 與 SteamVR 的 OpenXR 確切設定流程（Phase 4 實測）。
- Booth.pm／Asset Store 車廂素材的授權範圍（個人使用基本無虞，仍建議下載時確認）。