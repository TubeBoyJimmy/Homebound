# 《Homebound》背景乘客與 VR 玩家的手：製作方式調查、比較與 Agent 製作清單

> 調查日期：2026-12-06
> 調查範圍：只查網頁、只讀專案文件與本機套件檔。沒有改程式、沒有開 Unity、沒有下載或安裝任何東西。
> 讀者：使用者，以及之後照清單做事的 AI Agent（桌面版 Claude 或 Codex）。
> 授權條款和版本都會變動，動手前以當時的原文為準。

## 證據等級標記

每個結論後面都標了證據等級：

| 標記 | 意思 |
|---|---|
| 【原文】 | 讀到官方頁面、原始碼或授權檔本身的內容 |
| 【本機】 | 讀過這台電腦上的專案檔或套件檔 |
| 【摘要】 | 只有搜尋引擎摘要或第三方轉述。原頁對自動讀取回 HTTP 403，或沒有讀到 |
| 【未驗證】 | 我的推論或提案，§4 清單裡有對應的驗證步驟 |

---

## 0. 一頁摘要

### 乘客

- **結論先說**：沒有任何現成來源能同時滿足五個條件：動漫風一致、Agent 能用腳本做、授權寬鬆、Unity Humanoid、效能。
  - 卡住的是「動漫風一致性」，沒有一個候選確定過關。你上次否決 Quaternius Universal Base Characters，也是因為這一點。
- **推薦：先做一套和身體來源無關的「公版框架」，再用一次試作決定身體來源。**
  - 工具鏈：Blender 5.2 LTS，用 `blender --background --python` 在背景執行，不用 MCP 橋接。
  - 身體來源，試作時並排比較：
    - **A 案：MPFB2**（MakeHuman 的 Blender 外掛）。
      - 優點：腳本 API 完整；核心素材是 CC0；有給 Unity 用的骨架；年齡可以用數字鎖在 25 歲以上。
      - 缺點：比例和臉是寫實的，要靠卡通著色和臉部處理拉近風格。
    - **B 案：CC0 的動漫風素體**（女：SiroinoSotai；男：Girush 的 YW）。
      - 優點：風格比較接近。
      - 未知：外觀是不是成人、兩個不同作者的男女風格搭不搭，都還不知道。
      - **你先看販售頁的圖，判斷是成人外觀，才做這一案。**
    - **C 案（備案）：VRoid Studio。**
      - 優點：和女主角風格最一致。
      - 缺點：查不到任何自動化方式，要你自己用滑鼠做 1 男 1 女的素體。
  - 服裝、髮型、配件：由 Agent 用腳本做，或用 MPFB 的 CC0 服裝。授權最乾淨。
  - 進 Unity：
    - FBX、Humanoid。
    - 「身體＋服裝」離線合成一個蒙皮網格；頭髮、眼鏡、包包像現在一樣掛在骨頭上。
    - 材質用專案裡已有的 MToon10（URP 版）。
    - 換色不用 MaterialPropertyBlock。
- **停下來兩次**：
  - 量產前（試作）：你看「一男一女站在女主角旁邊」的截圖，選身體來源和臉的處理方式，同意後才量產。
  - 量產後（R2 簽核）：你逐項確認「成人外觀、沒有學生制服」，簽核過的部件才能進遊戲。

### VR 的手

- **推薦**：
  - 從 CC0 的人體裁出手和前臂，加上襯衫袖口和西裝袖子。
  - 手指的動法：用手把的扳機、握把數值和「手指有沒有碰到」的狀態，混合幾個事先做好的姿勢。
  - 兩個版本：
    - v0：用專案裡已經有的 Quaternius 人偶。它是 CC0，手指骨頭已經對應到 Humanoid，不用下載就能先做。網格的手指是不是分開的還沒確認；不是的話直接做 v1。
    - v1：改用最後選定的男性乘客身體，風格一致。
- **不建議當正式版**：
  - Unity XR Hands 範例的手：授權（Unity Package Distribution License）的條文沒有提到修改或衍生作品，不能確定可以加袖口。
  - XRI 的 Hands Interaction Demo：用的就是同一組手，而且是給手部追蹤用的。
- **只當 M1b 的小實驗**：讓 SteamVR 從手把的電容感測產生整隻手的骨架資料（XR_EXT_hand_tracking）。目前的證據只有 2021 年一篇針對 Index 手把的社群貼文。

### 你要做的事

詳見 §6。

1. 同意安裝 Blender 5.2 LTS 和兩個外掛，並下載 MakeHuman 的 CC0 素材包。也可以自己裝。
2. 想試 B 案的話：看兩個素體頁面的圖片，判斷是不是成人外觀；是的話下載。BOOTH 可能要登入。
3. 試作完看截圖，選身體來源和臉的處理方式。
4. 量產完看「成人外觀、沒有學生制服」對照表，逐項簽核。
5. M1b 戴頭盔，調手的位置和姿勢。

### 預估時間

都是估計，細節見 §6：
- Agent 約 20–33 小時，可以分給 2–3 個幫手。
- 你約 1.5–3.5 小時，分散在 5 個時間點（其中一個可選）。

---

## 1. 結論和推薦

### 1.1 乘客：有關卡的推薦

#### 為什麼不是單一來源

| 條件 | A 案 MPFB2 | B 案 CC0 動漫素體 | C 案 VRoid Studio |
|---|---|---|---|
| 動漫風一致 | 低：寫實比例和臉 | 中到高（看不到圖，未驗證） | 最高：女主角就是 VRoid 系的模型 |
| Agent 能用腳本做 | 高：建人體、加骨架、加衣服、輸出 FBX 都有官方範例腳本【原文】 | 中：只有素體，服裝要 Agent 自己做 | 低：查不到命令列、批次輸出或 API【摘要】 |
| 授權 | 核心素材 CC0【原文】 | SiroinoSotai：CC0【原文】<br>Girush YW：CC0【摘要】 | pixiv 提供的網格、貼圖、預設物件，沒有特別條款時可商用【摘要；官方頁 403】 |
| Unity Humanoid | GameEngine 骨架。MPFB 文件說和 Mecanim 100% 相容【原文的說法；6000.6 沒實測】 | SiroinoSotai 寫「Humanoid対応」【原文】<br>Girush 只知道有骨架【摘要】 | 女主角已經驗證過【本機】 |
| 成人外觀能不能控制 | 高：年齡是數字 | 只能靠素體本身和體形鍵 | 靠你手動調 |

結論：
- A 案在「可控」和「授權」上最穩，風格最差。
- B 案風格可能最好，但外觀年齡是最大的未知數，而 R2、R3 不能退讓。
- C 案風格一定對，但違反「Agent 方便製作」的出發點。

所以不硬選，先做和來源無關的部分，再用試作決定。

#### 推薦的組合

1. **工具鏈**：
   - Blender 5.2 LTS 的免安裝版。資料夾裡放一個 `portable` 資料夾，讓設定和外掛都留在 Blender 自己的資料夾裡【摘要：Blender 手冊的目錄配置頁】。
   - Agent 用 `blender --background --python <腳本> -- <參數>` 執行。
   - 外掛：
     - MPFB 2.0.18：A 案用。
     - VRM Add-on for Blender 4.10.5：B 案、C 案讀 VRM 時用，也用來在 Blender 裡預覽 MToon。
2. **身體來源**：試作 A 案，加上（你看圖同意的話）B 案。都不行就走 C 案。
3. **部件**：
   - 服裝、頭髮、配件、臉部貼圖由 Agent 用腳本做，或用 MPFB 的 CC0 服裝包。
   - 每個部件都附一份「來源紀錄」：用了哪些素材、各自的授權。
4. **Unity 端**：
   - 匯入與動畫：
     - FBX 匯入成 Humanoid，共用女主角的 `Character.controller`，和現在一樣。
     - 每個「身體體型×服裝」的組合離線合成一個蒙皮網格（Unity 手冊建議每個角色只用一個 SkinnedMeshRenderer【摘要】）。
     - 頭髮、眼鏡、包包是掛在骨頭上的一般網格。
   - 材質與換色：
     - 材質用 UniVRM 內附的 `VRM10/Universal Render Pipeline/MToon10`【本機】，先不開描邊。
     - 換色不用 MaterialPropertyBlock：它會讓 SRP Batcher 失效【原文】。
   - LOD：用 Unity 的 LOD Group，網格名稱加 `_LOD0`、`_LOD1`、`_LOD2`，匯入時會自動建好【原文】。
   - 程式：只換掉 `PassengerLook`，以及 `PassengerCrowd` 取模型的方式；座位、站位、種子、碰撞都不動。
5. **量產前的試作關卡**：一男一女、兩到三種臉的處理方式，站在女主角旁邊截圖，由你決定。U17 的抱怨是「近看像假人」，所以試作一定要比較臉的處理方式。量產後還有一次 R2 簽核（§4 第 5 步）。

#### 試作不過時

依序考慮：
1. 換另一個身體來源（A ↔ B）。
2. 走 C 案：你在 VRoid Studio 做 1 男 1 女的成人素體並輸出 VRM，Agent 再用 VRM Add-on 讀進 Blender，接上同一套框架。
3. 等你決定的期間，乘客維持現在的人偶。

### 1.2 VR 的手

| 項目 | 推薦 |
|---|---|
| 模型 | v0：從專案裡的 Quaternius 人偶（CC0）用腳本裁出手和前臂，加上西裝袖子和白襯衫袖口。人偶的手指是不是分開的幾何，還沒確認【未驗證】；不是的話直接做 v1<br>v1：改用試作選定的男性乘客身體 |
| 骨架 | 手腕 `hand_l/r`，加每指 3 節共 15 根。手部骨頭的命名，MPFB 的 GameEngine 骨架和 Quaternius 人偶相同：`hand_l`、`thumb_01_l`、`index_01_l`…【原文＋本機；其他骨頭沒核對】 |
| 手指怎麼動 | 讀扳機和握把的數值，以及扳機、搖桿、按鈕的「碰到」狀態，混合五到七個做好的姿勢：張開、放鬆、握拳、指、比讚、握吊環、握扶桿 |
| 為什麼不靠手部追蹤資料 | Steam Frame 手把走 OpenXR 時會不會給手指骨架，查不到官方說法。相關證據只有：<br>・SteamVR 支援 XR_EXT_hand_tracking：2021 年的社群貼文，對象是 Index 手把【原文：貼文】<br>・Frame 手把支援 OpenVR 的 Skeletal Input【原文】<br>數值加姿勢的做法在「Frame 被當成 Oculus Touch」時也能動【原文】，不會被 U1 卡住 |
| 何時做 | v0 可以在 M1b 之前在桌面上用模擬器做完；位置偏移、握持手感要你戴頭盔調 |

---

## 2. 比較表

### 2.1 乘客：身體來源與工具

#### A 案：MPFB2 2.0.18

- **版本**：GitHub tag `v2.0.18`（2026-10-04），官方消息 2026-10-10【原文】。
- **動漫風**：低。比例和臉都是寫實的；靠 MToon 著色、臉部貼圖、Agent 做的動漫風頭髮拉近【未驗證】。
- **Agent 能不能用腳本做**：高。
  - 官方範例腳本用到【原文】：
    - `HumanService.create_human()`
    - `add_builtin_rig(basemesh, "game_engine")`
    - `add_mhclo_asset(...)`
    - `ExportService.bake_modifiers_remove_helpers(...)`
    - `bpy.ops.export_scene.fbx(...)`
  - 2.0.17 起有 `RandomizationService`：用種子產生，結果可以重現【原文】。
  - 在背景模式能不能跑，沒有文件【未驗證】。
- **授權**：
  - 程式：GPL-3.0-or-later【原文】。
  - 核心素材：CC0【原文】。
  - 素材包有 CC0 也有 CC-BY，要逐包挑【原文】。
- **Unity Humanoid**：
  - GameEngine 骨架 53 根骨頭，每指 3 節，沒有掌骨【原文】。
  - 文件說「不含胸部骨頭的 GameEngine」和 Mecanim 100% 相容【原文】。
  - 手部骨頭（`hand_l`、`thumb_01_l`、`index_01_l`…）的命名和專案裡的 Quaternius 人偶一樣；其他骨頭沒核對【本機】。
- **效能**：
  - 有低面數拓樸，例如 `male1591`（1591 面）【原文】。
  - 衣服會跟著身體形狀變形【原文】。
- **成人外觀能不能控制**：高。
  - MakeHuman 的年齡滑桿：0.5 = 25 歲、1.0 = 90 歲【原文：`human.py`】。MPFB 是否同一換算【未驗證】。
  - **隨機功能的年齡錨點包含 baby、child【原文】，不能用預設值。**
- **取得**：Blender 擴充平台；系統素材包另外下載。

#### B1：SiroinoSotai v1.0（2026-07-31）

- **動漫風**：可能高。它是 VRChat 用的共通素體；我看不到圖【未驗證】。
- **Agent 能不能用腳本做**：中。
  - 素體是 FBX 和 .blend，有體形鍵 27 個、換裝輔助鍵 66 個【原文：數量】，都可以用 bpy 設定。
  - 服裝要 Agent 自己做。
- **授權**：
  - 本體：CC0 1.0，不用標示作者【原文】。
  - 不在 CC0 範圍：Logo、lilToon、VRChat SDK【原文】。
  - BOOTH 上給它用的第三方服裝各有條款，不能直接拿來用。
- **Unity Humanoid**：寫「Humanoid対応」【原文】；有沒有手指骨頭沒寫。
- **效能**：PC 版 16,704 三角形，Mobile 版 3,500 三角形【原文】。
- **成人外觀**：未知。頁面沒寫性別、身高、年齡感。**你先看圖。**
- **取得**：BOOTH，可能要 pixiv 帳號登入【未驗證】。

#### B2：Girush「Base Rigged Stylized Humanoid Character (YW)」

- **動漫風**：「anime-inspired proportions」【摘要】。
- **Agent 能不能用腳本做**：同 B1。
- **授權**：CC0【摘要；頁面 403】。
- **Unity Humanoid**：有骨架，命名和格式未知【摘要】。
- **效能**：未知。壓縮檔 4.6 MB【摘要】。
- **成人外觀**：未知。標籤是 Male Character【摘要】。
- **取得**：OpenGameArt。

#### C 案：VRoid Studio v2.14.0（2026-06-29）

- **動漫風**：最高。
- **Agent 能不能用腳本做**：低。
  - 查不到命令列、批次輸出或 API【摘要】。
  - `.vroid` 編輯資料的格式可能隨版本改變【摘要】。
  - v2.0.0 起有換裝功能和 XWear／XAvatar 格式【摘要：只看到公告標題和摘要，沒讀到公告內容】。相關工具：
    - 官方的 XWear Package：Unity 編輯器套件，用選單把 VRChat 用的模型和服裝轉成這兩種格式【摘要】。
    - 非官方的 Blender 外掛：可以輸出 XWear【摘要】。
  - 這些都是「把東西送進 VRoid Studio」的路，不能讓 VRoid Studio 自己捏人、輸出 VRM；也沒找到命令列或批次模式【摘要】。
- **授權**：
  - 指南的轉述：VRoid 提供的網格、貼圖、預設物件，在沒有特別條款時，個人或法人都可以販售或商用；軟體只能用於創作【摘要】。
  - 官方頁對自動讀取回 403（和 DESIGN U7 同一個問題）。
  - 性相關用途怎麼規定，仍然沒讀到。
- **Unity Humanoid**：UniVRM 讀入就是 Humanoid，女主角已經驗證過【本機】。
- **效能**：輸出時可以用滑桿調各部位的面數【摘要】。
- **成人外觀**：靠你手動調；預設服裝要逐件做 R2 確認。
- **取得**：Steam，免費。

#### 工具：Blender＋VRM Add-on for Blender 4.10.5

這是工具，不是身體來源。

- **版本**：4.10.5（2026-11-11，「support blender 5.3」）【原文】。
  - 外掛設定檔寫的 Blender 範圍：4.2.0–5.4.0【原文】。
  - README 寫支援 2.93 到 5.3【原文】。
- **用途**：讀寫 VRM，在 Blender 裡設定和預覽 MToon【原文】。
  - B 案、C 案讀 VRM 時用。
  - **乘客本身不需要輸出 VRM**：`PassengerCrowd.Init(GameObject model, …)` 吃的是 Humanoid prefab【本機】。
- **能不能用腳本**：
  - 官方文件有 `bpy.ops.import_scene.vrm(filepath=…)`、`bpy.ops.export_scene.vrm(filepath=…)`【原文】。
  - 背景執行：社群流程用 `blender -b -P` 批次輸出【摘要】，官方沒寫。
- **授權**：MIT 或 GPL-3.0-or-later，擇一【原文】。

#### 工具：Blender 本體

- 5.2 LTS：2026-07-14 推出，支援到 2028-07【摘要】。
- 5.3：2026-11-10 推出【摘要】。
- 推薦 5.2 LTS，因為：
  - 支援期長。
  - SiroinoSotai 也是用 5.2.0 LTS 做的【原文】。
- MPFB 只寫「最低 4.2」，沒寫上限【原文】，所以第 0 步要實測。

### 2.2 查過但不推薦的來源

| 來源 | 為什麼不推薦 | 證據 |
|---|---|---|
| VRoid 早期的 CC0 範例模型（OpenGameArt 有整理） | 是 VRoid Studio 0.14 alpha 時期的檔案；名稱和現在的 AvatarSample 撞名但不是同一個；檔案內的授權欄位不一致；外觀偏年輕，R2 有風險 | 【摘要】 |
| MB-Lab 的動漫預設角色 | 資料檔是 AGPL，會延伸到產出的模型 | 【摘要】 |
| CharMorph 的 Vitruvian | CC0，但寫實；沒找到腳本 API 文件，沒有比 MPFB 好 | 【摘要】 |
| Blender Studio 的 Human Base Meshes | 寫實與風格化的男女身體，四邊形拓樸，給雕刻用，沒有綁骨架 | 【原文：80.lv】<br>CC0 是下載頁的說法【摘要】 |
| OpenGameArt「Human Basemeshes」 | CC0、有綁骨、約 1150 三角形，但是一般寫實人體 | 【摘要】 |
| Open Source Avatars（ToxSam） | 有 CC0 的合集，但都是 NFT、萬聖節、Q 版（chibi）風格；Q 版和 R2 衝突 | 【原文】 |
| Aether.Code 的動漫素體包 | CC0，但沒綁骨架，仍在開發中 | 【原文】 |
| Quaternius Universal Base Characters 和它的奇幻服裝 | 你已經決定不用 | 【摘要】 |
| AI 生成 3D（Tripo 等） | 2026-12-06 已評估過，不照搬。另外查到：Tripo 自己的頁面對「免費版能不能商用」說法互相矛盾 | 【摘要】 |
| 「CC0、動漫風、男女成套、有成人上班族服裝」的現成組合 | 查不到。查過的關鍵字見 §7 | — |

### 2.3 VR 的手：模型來源

| 候選 | 授權 | 能不能改（加袖口、換膚色） | 手指骨頭 | 風格 | 證據 |
|---|---|---|---|---|---|
| Unity XR Hands 1.10.0 的 HandVisualizer 範例 | Unity Package Distribution License v2.1。條文給的是使用、執行、編譯、連結，以及「和你的專案內容整合成二進位檔」後散布；**沒有提到修改或衍生作品** | 不確定能改，只能原樣當佔位 | OpenXR 手部關節 | 中性 | 【原文】 |
| XRI 3.7.0 Hands Interaction Demo | XRI 本身是 Unity Companion License，可以做衍生作品，限 Unity 專案 | 手的模型不在 XRI 套件裡：`LeftHandQuestVisual.prefab` 參照的 FBX 在套件外，文件說用的是 XR Hands 的 HandVisualizer 範例。所以限制和上一列一樣 | 同上 | 中性 | 【本機＋原文】 |
| PolyOne「Free Pack - VR Hands (Rigged)」 | CC-BY 4.0，要標示作者 | 可以改 | 手指全綁骨；一對約 3.3k 三角形；FBX | 未知 | 【原文】 |
| SteamVR Unity Plugin 的手套 | BSD-3（Valve） | 可以改，要保留版權聲明 | 有 | 手套，不是皮膚 | 【原文：授權檔】<br>手模型也在 BSD-3 範圍內，是 Unreal 版的論壇說法【摘要】 |
| **Quaternius UAL1 人偶裁切** | CC0（`License.txt`） | 可以改 | 每手 15 根，已對應 Humanoid；命名 `hand_l`、`thumb_01_l`…。網格的手指是不是分開的幾何，還沒確認【未驗證】 | 人偶 | 【本機】 |
| **選定的男性乘客身體裁切** | A 案 CC0【原文】；B2 案 CC0【摘要】 | 可以改 | GameEngine 骨架每手 15 根【原文】 | 和乘客一致 | — |
| 現成的「CC0、綁好骨的手」 | 用英文搜過，沒有找到明確是 CC0 的 | — | — | — | 【摘要】 |

### 2.4 VR 的手：手指怎麼動

#### 方式一（推薦）：數值加觸碰，混合做好的姿勢

**輸入來源：**
- 現在專案啟用的設定檔是 Khronos Simple、Valve Index、HTC Vive、Oculus Touch【本機：DESIGN】。
- SteamVR 找不到 Frame 專用的綁定時，會依序退回通用控制器、Oculus Touch 的綁定，再對應到 Frame 手把的配置【原文】。
- Unity 的 Oculus Touch 配置有這些控制【原文】：
  - `trigger`、`triggerTouched`
  - `grip`
  - `thumbstickTouched`
  - `primaryTouched`、`secondaryTouched`
  - 沒有「握把被碰到」。
- 加裝 Valve 的 `com.valvesoftware.openxr.utils` 1.1.0（BSD-3，依賴 OpenXR 1.16.0）之後，多了【原文】：
  - Steam Frame 專用的設定檔，Unity 裡的配置叫 `SteamFrameController`。
  - `gripTouched`、`triggerTouched`、`thumbstickTouched`。
  - 四個面板按鈕和 `shoulder` 各自的 `Touched`。
- Frame 的 OpenXR 設定檔是 `/interaction_profiles/valve/frame_controller_valve`，要求的擴充是 `XR_VALVE_frame_controller_interaction`。觸碰狀態包括【原文】：
  - `squeeze/touch`、`trigger/touch`
  - `thumbstick/touch`
  - `a`、`b`、`x`、`y`、`bumper` 的 touch

**優點：**
- 不依賴手部追蹤。
- 任何設定檔都能動。
- 結果可以預期，可以寫測試。

#### 方式二（實驗）：XR_EXT_hand_tracking

- **SteamVR 這邊**【原文：2021 年的貼文，最後編輯日期沒有年份】：
  - SteamVR 的 OpenXR 支援這個擴充，把驅動程式的骨架資料轉出來。
  - 沒有手指感測的手把，會用按鈕狀態模擬手指。
  - 已知支援 Index 手把。
- **Frame 手把**：支援 OpenVR 的 Skeletal Input【原文】。OpenXR 這條路沒有文件【未驗證】。
- **Unity 這邊**：要裝 XR Hands（現在延後，沒裝【本機】），用 `XRHandSkeletonDriver` 驅動我們自己的手。
- **定位**：當 M1b 戴頭盔時的 30 分鐘小實驗。成功的話當加分項目，不當主線。

---

## 3. 公版框架的設計

### 3.1 業界常見做法（查到的依據）

- **共用骨架的模組化角色**：Epic 的文件列出三種做法【原文】。
  - Leader Pose：設定最快，但算繪成本高。
  - Copy Pose：最貴。
  - Skeletal Mesh Merge：合成一個網格，算繪成本最低，設定最麻煩；要求所有部件用同一副骨架。
- **Unity 的建議**：
  - 每個角色只用一個 SkinnedMeshRenderer，材質兩三個就夠【摘要：Unity 手冊 2019.4–2020.2 版的頁面】。
  - Humanoid 動畫不需要手指或 IK 時，可以用 Avatar Mask 拿掉；角色看不見時不要更新動畫【原文：6.6 手冊】。
- **UMA（Unity 的開源角色系統）**：把身體和衣服的「槽」合成一個網格加一張貼圖圖集，每個角色一次 draw call【摘要】。
- **衣服下面的身體**：MakeHuman 的衣服會跟著身體變形；MPFB 匯出時可以把被遮住的部分烘掉（範例腳本的 `bake_masks=True`）【原文】。
- **換色**：
  - 用 MaterialPropertyBlock 會讓那個 renderer 不能用 SRP Batcher【原文】。
  - Unity 6.3 起有「Renderer Shader User Value」：每個 renderer 一個 32 位元的數值，shader 讀 `unity_RendererUserValue`，不會打斷合批；但要 shader 支援【原文】。
- **LOD**：
  - 蒙皮網格用 Unity 6.2 起的 Mesh LOD，不會減少變形的計算量，它還是變形最細的那一級【摘要】。
  - 所以用 LOD Group，各級是獨立的網格。名稱加 `_LODX`，匯入時自動建 LOD Group【原文】。
- **GPU Resident Drawer**：只處理 MeshRenderer，蒙皮網格用不到【摘要】。
- **GPU 蒙皮**：專案的 `gpuSkinning: 1`【本機】。Unity 文件說這個值設成 true 時，等於 GPU（Batched）模式【摘要】。

### 3.2 現有程式的接點

都是【本機】讀到的。

**流程：**
1. `ContentLibrary.passengerModel`（一個 GameObject）。
2. `GameRoot` 呼叫 `PassengerCrowd.Init(model, 女主角定義檔.animatorController)`。
3. `PassengerCrowd.CreatePassenger`：
   - 複製模型。
   - 用女主角的 Animator（`Character.controller`）。
   - 呼叫 `PassengerLook.Apply(go, animator, Variant.Pick(rng))`。
   - 加上 CapsuleCollider、`PassengerPresence`、`CharacterBody`。
   - `PublicModesty = false`，註解寫的理由是「乘客穿褲子」。

**現在的 `PassengerLook`：**
- 檢查 `animator.isHuman`。
- 用 MaterialPropertyBlock 分四區上色。
- 頭髮殼、襯衫領子掛在骨頭上。
- `ModelHeight = 1.83`，身高 1.60–1.80 m。
- 類別說明寫「之後要換成正式的乘客模型，只要換掉這個類別，乘客系統的其他部分不用改」。

**量到的基準：**
- 每人約 1.4 萬三角形；39 人約 54 萬、83 人約 110 萬蒙皮三角形。
- 3840×1825、MSAA 4x、開後製時：
  - 沒有乘客：2.42 ms
  - 有空位：2.89 ms
  - 擁擠：3.44 ms
- VR 還沒量（U15）。

**MToon：**
- 專案已經有 `VRM10/Universal Render Pipeline/MToon10`，材質參數在 `UnityPerMaterial` 裡。
- 描邊要靠 `MToonOutlineRenderFeature`，但 `PC_Renderer`、`Mobile_Renderer` 都沒有加它。所以專案現在畫不出 MToon 的描邊。「女主角現在沒有描邊」是我的推論，沒有看畫面確認。乘客先不開描邊，風格才一致。

**端莊模式（`CharacterBody.PublicModesty`）：**
- 預設是開的，乘客這邊關掉【本機】。
- 開著時，坐下、大腿抬到 `ModestyThighAngle`（預設 60 度）以上，會出現大腿上的通勤包和兩腿之間的深色布料【本機】。
- 這是照女主角的窄裙逐幀量出來的；程式註解寫「裙子比較長的服裝可以調高」【本機】。

**要改的範圍：**
- 換掉：`passengerModel`（改成衣櫃資料）、`PassengerLook`（改成組裝器）。
- 裙裝乘客：以裙裝內建的深色內層為主（§3.4）。要不要另外打開 `PublicModesty`，由實作的 Agent 讀 `CharacterBody` 的程式、跑逐幀檢查後決定。
- 不動：座位、站位、她周圍 1.2 m 留空、種子、碰撞、`CharacterBody` 的其他行為。

### 3.3 骨架與身體

| 項目 | 提案 |
|---|---|
| 骨架 | 每個性別一副。A 案用 GameEngine 命名（`pelvis`、`spine_01`…`hand_l`、`index_01_l`）；B 案沿用各素體自己的骨架，但要能通過 Humanoid 檢查 |
| 體型 | 每個性別三種：`Slim`、`Std`、`Heavy`。優先「同一副骨架、只改網格」；MPFB 改體重時會不會重新擬合骨架，第 0 步確認【未驗證】。做不到就讓每個體型有自己擬合的骨架，骨頭名稱和階層不變（離線合成時不影響） |
| 共用動畫 | 全部用 Humanoid 和女主角的 `Character.controller`，和現在一樣 |
| 靜止姿勢 | T-pose。現在的 `ModelHeight` 也是用 T-pose 量的 |
| 原點 | 兩腳中間的地面；1 單位 = 1 公尺；正面朝 Unity 的 +Z |

**為什麼「離線合成」而不是「執行時換衣」：**
- 執行時換衣，要每件衣服都綁在完全相同的綁定姿勢上，執行時還要重新對應骨頭（`SkinnedMeshRenderer.bones` 要和網格的 `bindposes` 一一對應【原文】）。
- 每人也會多好幾個 SkinnedMeshRenderer。
- 離線合成之後，執行時只要「挑一個 prefab、掛頭髮和配件、設顏色」，最接近現在的程式。

### 3.4 服裝與被遮住的身體

- 每個「體型×服裝」輸出一個 `BodyOutfit` 網格：身體露出的部分加衣服，衣服下面的身體三角形刪掉。
- **服裝清單（提案，都要過 R2 簽核）：**

| 性別 | id | 內容 |
|---|---|---|
| 女 | `F_PantSuit01` | 西裝外套、襯衫、直筒褲 |
| 女 | `F_SkirtSuit01` | 西裝外套、襯衫、及膝窄裙、內層（見下）、深色褲襪 |
| 女 | `F_Blouse01` | 襯衫、寬褲（辦公室便服） |
| 女 | `F_Cardigan01` | 針織開襟衫、襯衫、過膝中長裙、內層 |
| 女 | `F_Coat01` | 過膝風衣或長大衣、裡面穿褲裝 |
| 男 | `M_Suit01` | 西裝、襯衫、領帶 |
| 男 | `M_Suit02` | 西裝、襯衫、不打領帶 |
| 男 | `M_Shirt01` | 只有襯衫和西裝褲（夏季） |
| 男 | `M_Cardigan01` | 開襟衫或背心、襯衫、西裝褲（偏年長） |
| 男 | `M_Coat01` | 長大衣或風衣，裡面穿西裝 |
| 男 | `M_Jacket01` | 休閒外套、卡其褲（偏年長的便服） |

- **裙裝的規則**（R16、U12）：
  - 裙長到膝蓋或更長。
  - 每件裙裝都內建一層不透明的深色內層（像女主角的端莊模式用的深色布料），從任何角度往裙子裡面看都只看得到深色布料。
  - 要用和 `AgentScripts/SideSeatModestyProbe.cs` 一樣的方法逐幀數像素。位置：對面座位、旁邊座位、最近的站位往下看，再加上 VR 蹲低的高度。
  - 第一版也可以「裙裝只排站位」，但 VR 蹲低往上看還是要檢查。
  - 女主角用的端莊模式（`PublicModesty`）是照她的窄裙調的，要不要也給裙裝乘客用，見 §3.2。
- **服裝來源**：
  1. MPFB 的 CC0 服裝包。官方列為 CC0 的有 Suits 01／02／05、Shirts 01、Pants 01、Skirts 01、Shoes 01、Dress 01 等【原文】。實際有哪幾件衣服沒查到，第 0 步列清單。
  2. Agent 自己做的「殼」衣服：從身體表面挑區域往外偏移、加厚，權重從身體轉過來【未驗證：品質要看試作】。

### 3.5 臉與年齡

**臉的處理方式（試作時並排給你選）：**

| 代號 | 做法 |
|---|---|
| F1 | 動漫風貼圖臉：眼睛、眉毛、嘴的線條畫在貼圖上，MToon 平塗 |
| F2 | 極簡臉：只有眼睛和眉毛的簡單線條。像動畫的路人，比現在的「沒有五官」多一點生氣 |
| F3 | A 案專用：保留 MPFB 的臉部立體形狀，只加卡通著色 |

**年齡分三段，全部在 25 歲以上**（R1 的門檻是 20 歲，再多留 5 歲的緩衝）：

| 代號 | 年齡 | 怎麼表現 |
|---|---|---|
| `A25` | 25–34 歲 | 髮色深；髮型俐落 |
| `A35` | 35–49 歲 | 少量白髮的機率；體型 `Std`、`Heavy` 機率提高 |
| `A50` | 50–65 歲 | 灰白髮、髮線後退的髮型；臉部貼圖加法令紋；開襟衫或背心、老花眼鏡的機率提高 |

**A 案的生成規則：**
- 用 MakeHuman 的換算從「歲數」算出滑桿值：25 歲以上一定 ≥ 0.5。
- 腳本裡 `assert`。
- **不可以用隨機功能預設的年齡錨點**，它有 baby、child【原文】。

### 3.6 頭髮與髮色

- 不透明的低面數「髮塊」網格（動漫風），用一般網格掛在頭的骨頭上。不用彈簧骨頭（U8）。
- **髮型（提案）：**
  - 男：短髮、旁分、平頭、往後梳、髮線後退（`A50`）、頂上稀疏留兩側（`A50`）。
  - 女：鮑伯頭、低馬尾、包頭、及肩直髮、短髮。
  - **排除**：雙馬尾、髮帶、大蝴蝶結。在動畫裡這些常代表年紀小。
- **做法**：
  1. Agent 從頭部網格往外做殼，再做出髮塊的形狀【未驗證：品質】。
  2. 或拿 MPFB 的 CC0 頭髮（Hair 01）體素重建網格、減面，變成不透明的一塊【未驗證】。
- **髮色**：黑、深棕、棕、淺棕（染髮）、灰、黑白混、白。依年齡段給不同機率。

### 3.7 配件

- 掛在骨頭上的一般網格，和現在的頭髮、領子一樣：
  - 頭：眼鏡 2–3 款、口罩、耳機。
  - 胸口或肩膀：肩背包、托特包、商務後背包。
  - 手腕：手錶。
- 手提公事包和坐姿、站著的手勢會互相穿插，第一版不做。

### 3.8 顏色（膚色、髮色、服裝）

- **不用 MaterialPropertyBlock。**
- **推薦做法**：
  - 衣服的 UV 依區域對到「色票格」：外套、褲子、襯衫、鞋子、領帶各一格。
  - 每人一張很小的色票貼圖，加上一份材質實例；用同一個 shader 變體，預期 SRP Batcher 照樣合批（第 5 步實際確認）。
  - 用「色票鍵」快取，同樣配色的人共用材質。
- **可選做法**：Renderer Shader User Value。只要一個材質，但要把 MToon10（MIT 授權）複製一份改 shader。
- **膚色**：每個膚色一組「亮部色＋陰影色」，對應 MToon 的 `_Color`、`_ShadeColor`。

### 3.9 身高與比例

- **身高**：照現有規則 1.60–1.80 m，現有測試也檢查這個範圍。
  - 提案：女 1.60–1.72、男 1.65–1.80。
  - 想讓女性更矮、更寫實的話，由你決定放寬下限；現有測試和 R2 的護欄要一起改。
- **做法**：
  - 體型本身的身高，加上整體等比縮放。
  - 縮放限制在 0.94–1.06，避免頭變得太大或太小【未驗證：我的提案】。
- **頭身比**（身高 ÷ 頭高，頭高是頭頂到下巴）：可以量測的成人護欄。
  - **門檻：不低於女主角的實測值。** 她是你確認過成人外觀的參考，動漫風的成人頭身本來就比寫實的低。
  - 粗估她可能在 6 上下，甚至更低。依據是 STATUS 記的身高約 1.57 m、站姿頭骨頭高 1.33 m，但頭骨頭在頭的哪個位置不確定【未驗證】。
  - 所以不先訂數字：第 0 步用數值量她的頭身比，門檻由你確認。
  - B 案的素體本身就要先通過這一關。

### 3.10 效能目標

不自訂沒有根據的數字，用量到的基準。

| 項目 | 目標 |
|---|---|
| 每人三角形（LOD0，含頭髮和配件） | 不超過現在人偶的約 1.4 萬；越低越好 |
| 每人 SkinnedMeshRenderer | 1 個（`BodyOutfit`）；頭髮和配件是一般網格 |
| 每人材質 | 不超過 3 個：皮膚／臉、衣服、頭髮；配件共用一個 |
| LOD | LOD0、LOD1（約一半）、LOD2（約五分之一）；切換距離量過再定 |
| 量法 | 用 `AgentScripts/PerfProbe.cs`，條件和 M5 一樣（3840×1825、MSAA 4x、開後製），量沒有乘客、有空位、擁擠三種，和 2.42／2.89／3.44 ms 比 |
| VR 的上限 | 等 M1b 在頭盔裡量（U15） |

### 3.11 內容規則的護欄

**R1、R3（全員成年）：**
- 每個部件和配方都帶年齡段，全部 ≥ 25 歲。
- 身高 1.60–1.80 m；頭身比不低於門檻（女主角的實測值，見 §3.9）。
- 都有自動檢查。

**R2（成人外觀、沒有學生制服）：**
- 服裝只收 CC0 包或 Agent 自製的。
- 排除清單（Agent 不准做；人工簽核再看一次）：
  - 水手領。
  - 立領黑色學生服（詰襟）。
  - 胸口有校徽的西裝外套。
  - 格子百褶裙或格子褲。
  - 領口的緞帶或蝴蝶結。
  - 及膝襪配樂福鞋的裙裝。
  - 膝上的裙子。
  - 書包型的包包。
  - 運動服（ジャージ）。
  - 雙馬尾、髮帶。
  - Q 版或大頭的比例。

**人工簽核：**
- 每個部件都要有你的簽核紀錄才能進衣櫃。
- 用 EditMode 測試擋下沒簽核的部件，做法和 R1 驗證器一樣。

**R16：** 裙裝的內層加上逐幀檢查，見 §3.4。

**R12–R15：** 乘客仍然不能互動、不會注意任何事，不改。

**沒穿衣服的素體不給 Agent 看：**
- 依你之前的規則（裸露素材 Claude 不查閱外觀）：
  - 預覽圖一律穿上衣服之後才算。
  - 素體不穿衣服的樣子不算圖、不截圖。
- 調素體的工作用數值做：頂點、包圍盒、頂點群組。
- B 案素體的外觀，由你在販售頁看。

---

## 4. 給 Agent 的製作清單

### 4.0 共通規則（每一步都適用）

1. **語言**：
   - 給使用者的文字一律用台灣繁體中文。用「程式碼、檔案、資料夾、記憶體、執行、設定、預設、網路、伺服器、專案、支援」，不用「代碼、內存、默認」這類用詞。
   - 識別字、指令、路徑照原樣。
2. **不跳視窗**：
   - Blender 只用 `--background`。
   - Unity 截圖用 `capture game_view --source camera`，盡量少進出 Play Mode。會跳視窗的步驟先告訴使用者。
3. **平行作業**：照專案的做法開 git worktree 加背景 Unity。複製 Library 時排除程序編號和鎖檔；每個幫手的工具分開。
4. **不准**：
   - 不准用 Blender MCP 橋接，或任何會開網路埠的工具。
   - 下載、安裝要先得到使用者同意。
5. **素體不看裸體**：見 §3.11。算圖腳本在「沒有穿衣服」時直接報錯不算圖。
6. **每個部件都有一份來源紀錄** `<部件 id>.provenance.json`：
   - 用了哪些素材：包名、檔名、授權、網址。
   - 哪個腳本、哪個版本產生的。
   - 只接受 CC0、Agent 自製、MIT 或 BSD 程式產生的結果。
7. **能自動檢查的都寫成檢查**；不能自動的（風格、成人外觀、制服）列成人工確認點。
8. **檔案位置（提案）**：
   - Blender 腳本和規格：`E:/Dev/TestGame2/Tools/CharacterFactory/`，進 git。
   - 中間產物：`Tools/CharacterFactory/out/`，不進 git。
   - Unity 素材：`Homebound/Assets/Homebound/Characters/Passengers/`。
   - 第三方素材的授權檔：`Homebound/Assets/ThirdParty/<來源>/`，比照 Quaternius 的做法。

### 第 0 步：環境與冒煙測試（約 1–2 小時）

**使用者先做（或同意 Agent 做）：**
- 下載 Blender 5.2 LTS 的 zip 版，解壓到例如 `E:/Dev/Tools/blender-5.2/`，在 `blender.exe` 旁邊建 `portable` 資料夾。
- 安裝 MPFB 2.0.18、VRM Add-on 4.10.5。
  - Blender 4.2 起可以用 `blender --command extension install-file -r <repo> -e <zip>` 安裝【摘要】。
  - repo 的 id 先用 `blender --command extension --help` 查。
- 下載 MakeHuman 的 `makehuman_system_assets`（CC0）。

**Agent 驗證：**

| # | 做什麼 | 通過條件 | 失敗時 |
|---|---|---|---|
| 0.1 | `blender --background --python-expr "import bpy; print(bpy.app.version_string)"` | 印出 5.2.x | — |
| 0.2 | 背景模式印出 `bpy.context.preferences.addons.keys()` | 看得到 MPFB 和 VRM 兩個外掛（名稱像 `bl_ext.<repo>.<id>`） | 在腳本開頭用 `bpy.ops.preferences.addon_enable(...)` 啟用 |
| 0.3 | 改寫 MPFB 的範例 `10_complete_character_export_fbx.py`：不用介面，建人、加 `game_engine` 骨架、穿一套衣服、輸出 FBX | FBX 存在；骨架 53 根，名稱和 `rig.game_engine.json` 一致；每個頂點最多 4 個權重、總和為 1 | 退回 MPFB 註明支援的較舊 Blender LTS；或不用背景模式（會跳視窗，先告訴使用者） |
| 0.4 | 在 MPFB 原始碼找年齡的換算 | 和 MakeHuman `human.py` 相同（0.5 = 25 歲）；不同就照 MPFB 的換算改寫 §3.5 的規則 | — |
| 0.5 | 用 MPFB 的 API 列出已安裝的衣服、頭髮、拓樸（範例 `08_listing_installed_clothes.py` 的做法），加上每包的授權 | 產生 `cc0_inventory.json`；CC-BY 的包標出來，不用 | — |
| 0.6 | 在 worktree 的背景 Unity 匯入 0.3 的 FBX（設定見 §4.8） | `avatar.isValid && avatar.isHuman`；用 `Character.controller` 播站姿和坐姿；根節點旋轉 0、縮放 1；`CharacterBody.SitOn` 量得到臀部位置；穿衣服的截圖正常 | 改用 MPFB 的 `mixamo_unity` 骨架（有這個檔【原文】）；或在 AssetPostprocessor 自己指定 HumanDescription |
| 0.7 | MPFB 改體重、年齡之後骨架會不會重新擬合 | 記錄結果，決定 §3.3 用「同一副骨架」還是「同名不同擬合」 | — |
| 0.8 | 用數值量女主角的頭身比：讀 `StreamingAssets/Characters/Heroine.vrm`（只用主要模型，不碰 R18 變體），取頭頂和下巴的高度。不算圖 | 得到一個數字，交給使用者確認成頭身比的門檻（§3.9） | 量不準時，改用 Humanoid 的頭骨頭到頭頂的距離估計，並註明 |

**第 0 步的產出**：一份短紀錄，寫進 STATUS.md 的已查證事實：
- 版本。
- 0.1–0.7 的結果。
- 遇到的問題。

### 第 1 步：試作（約 3–5 小時，量產前的停止點）

1. **A 案**：
   - 一女：28 歲，1.63 m，`F_PantSuit01`。
   - 一男：45 歲，1.74 m，`M_Suit01`。
   - 用低面數拓樸（例如 `male1591` 和對應的女性拓樸）。
   - 臉做 F1、F2、F3 三種。
2. **B 案**：
   - 使用者看過頁面、判斷是成人外觀，而且已經下載才做。
   - 同樣兩套衣服（Agent 自製的殼衣服），臉做 F1、F2。
   - 素體先「穿上衣服」才可以算圖。
3. **統一條件**：
   - MToon10 URP，不開描邊。
   - 簡單色票；頭髮 1 款，用 Agent 自製的髮塊。
4. **截圖**（都是穿好衣服的）：
   - Blender：正面、側面、斜前方，距離 1 m。
   - Unity 車廂裡，站在女主角旁邊（桌面鏡頭高度 1.5 m）：
     - 站姿、坐姿。
     - 距離 1 m、3 m。
     - 擁擠時的整體畫面。
5. **頭身比、三角形數、材質數**，列成一張表給使用者。
6. **停下來給使用者看**，請他選：
   - 身體來源：A、B，還是改走 C。
   - 臉：F1、F2，或 F3。
   - 有沒有「看起來不像成人」的地方。

使用者回覆之前，不量產。

### 第 2 步：定規格（約 0.5–1 小時）

- 依使用者的選擇，把 §3 的提案寫成 `Tools/CharacterFactory/specs/*.json`：
  - 體型、服裝、髮型、配件、臉部貼圖、色票。
  - 年齡段、性別、標籤、三角形上限、裙裝旗標、要遮掉的身體區域。
- 排除清單（§3.11）寫成一個檔，產生器和 Unity 的測試都讀它。

### 第 3 步：量產部件（Blender，約 6–10 小時，可以分給 2–3 個幫手）

每個部件的腳本做完，都要跑 `validate_part.py`：

| 檢查 | 通過條件 |
|---|---|
| 骨架 | 骨頭名稱和階層等於該性別的骨架；沒有多出來的變形骨頭 |
| 權重 | 每個頂點最多 4 個影響、總和為 1、沒有零權重的頂點 |
| 三角形 | LOD0 加頭髮、配件，不超過 §3.10 的上限；LOD1、LOD2 比例對 |
| 尺寸 | T-pose 身高在範圍內；頭身比不低於門檻（第 0 步 0.8 量的女主角值，經使用者確認） |
| UV | 都在 0–1 之內；衣服的色票格對 |
| 材質 | 數量不超過上限；名稱照 §4.7 |
| 命名 | 符合 §4.7 的格式 |
| 來源 | `provenance.json` 存在，授權都在允許清單裡 |
| 內容 | 標籤不在排除清單；裙裝有內層，裙長到膝蓋或以下 |

**順序：**
1. 每個性別的骨架（`HB_Rig_F`、`HB_Rig_M`）。
2. 體型（`Slim`、`Std`、`Heavy`）。
3. 服裝。
4. 合成成 `BodyOutfit`：刪掉被遮住的身體，做 LOD1、LOD2（Decimate 保留頂點群組）。
5. 頭髮。
6. 配件。
7. 臉部貼圖（依年齡段，F1 或 F2）。
8. 對照表（穿好衣服才算）：
   - 每件服裝 × 每個體型至少一張。
   - 每個髮型 × 每個年齡段至少一張。

### 第 4 步：進 Unity 與組裝（約 4–6 小時）

1. **AssetPostprocessor**：管 `Characters/Passengers/**`，匯入設定見 §4.8。
2. **衣櫃資料** `PassengerWardrobe`（ScriptableObject，放在 Runtime）。每個項目有：
   - 性別、體型、服裝、年齡段、裙裝旗標。
   - 頭髮或配件要掛的骨頭和位置偏移。
   - 色票。
   - 簽核紀錄：簽核人、日期。
3. **配方** `PassengerRecipe.Pick(rng, wardrobe)`：
   - 用現在的 `DeterministicRandom`，同一個「存檔種子＋第幾天＋地點」得到同一個人。
   - 條件：裙裝只給女性；`A50` 才有髮線後退等。
4. **組裝器** `PassengerAssembler.Apply(...)`，取代 `PassengerLook.Apply`：
   - 複製 `BodyOutfit` prefab。
   - 掛頭髮和配件。
   - 設色票材質。
   - 等比縮放到目標身高。
5. **`PassengerCrowd` 只改取模型的方式**：從衣櫃挑 prefab，不再用單一的 `_model`。
   - 裙裝乘客要不要打開 `PublicModesty`：先讀 `CharacterBody` 的端莊模式程式（通勤包、深色布料、`ModestyThighAngle`），跑第 5 步的逐幀檢查再決定（§3.2）。
6. `ContentLibrary.passengerModel` 改成引用衣櫃。舊欄位保留到新系統驗收完。

### 第 5 步：驗證與簽核（約 2–3 小時，加上使用者約 1 小時）

**自動檢查：**

| 類型 | 檢查內容 |
|---|---|
| EditMode | 衣櫃裡每個項目都有簽核紀錄、來源紀錄、授權在允許清單、不在排除清單；年齡段 ≥ 25 |
| EditMode | 每個 `BodyOutfit` 的 Avatar `isValid && isHuman`；有 3 級 LOD；三角形在上限內 |
| PlayMode：擁擠 83 人 | 每個乘客的 `animator.isHuman`；站姿、坐姿播得出來；坐下時量得到臀部位置 |
| PlayMode：擁擠 83 人 | 身高都在 1.60–1.80 m；同一天外觀相同、換一天不同 |
| PlayMode：擁擠 83 人 | 沒有 renderer 掛著 MaterialPropertyBlock（`Renderer.HasPropertyBlock()` 是 false）；每人只有一個 SkinnedMeshRenderer |
| SRP Batcher | 我只看到 MToon10 URP 的材質參數放在 `UnityPerMaterial` 裡，沒有實際確認會合批。要實際確認：shader 的 Inspector 顯示「SRP Batcher: compatible」，Frame Debugger 裡乘客是 SRP Batch |
| PlayMode：現有測試 | 乘客的現有測試全部照樣通過：不能互動、會擋準心、她周圍留空、8 道門走得到 |
| R16 | 裙裝乘客坐著、站著，比照 `SideSeatModestyProbe.cs` 逐幀數像素：對面座位、旁邊座位、最近的站位往下看、VR 蹲低的高度；全部是 0 |
| 效能 | `PerfProbe.cs` 量三種人數，和 2.42／2.89／3.44 ms 比較，數字寫進 STATUS.md |

**人工確認點（使用者）：**

| 代號 | 看什麼 | 怎麼看 |
|---|---|---|
| H1 | 試作的風格（第 1 步） | 截圖 |
| H2 | **每個部件都是成人外觀、沒有學生制服**（R2、R3） | 第 3 步的對照表，加上 Unity 裡用配方隨機抽 48 人的截圖。逐項打勾，不過的標「退件」並移出衣櫃 |
| H3 | 擁擠車廂的整體感、近看的感覺（U17） | 截圖，有空時試玩 |

### 第 6 步：VR 的手

#### v0（約 2–3 小時，可以在 M1b 之前做）

1. Blender 讀專案裡的 `UAL1_Standard.fbx`，只讀人偶的網格和骨架。
   - **先用數值確認手指是分開的幾何**：每根手指骨頭都有自己主要影響的頂點，相鄰手指的頂點沒有連在一起。meta 檔只證明骨頭有對應到 Humanoid，沒證明網格【未驗證】。
   - 如果是連指手套那種形狀，不做 v0，直接做 v1。
2. 保留主要受 `hand_*`、手指、`lowerarm_*` 影響的三角形。
3. 加上兩個袖子：
   - 襯衫袖口：白色，蓋住手腕上方約 1–2 cm。
   - 西裝袖子：深藍或炭灰，蓋到袖口上方。
   - 前臂其他部分藏在袖子裡。
4. 尺寸：手長（腕橫紋到中指尖）約 18.5–19.5 cm。成年男性的中位數約 18–19 cm【摘要】，玩家設定是高挑的 30 歲男性。
5. 輸出 `HB_PlayerHand_L.fbx`、`HB_PlayerHand_R.fbx`。
   - 每隻手含袖子約 2–4k 三角形。參考：PolyOne 的免費 VR 手一對約 3.3k【原文】。
   - 加上左手的手錶，當成人的提示（可選）。
6. 姿勢資料 `HB_HandPose_*`（ScriptableObject）：記錄 15 根手指骨頭各自的區域旋轉。
   - `Open`、`Relaxed`、`Fist`、`Point`、`ThumbUp`
   - `Grip_Strap`（吊環）、`Grip_Pole`（扶桿）
7. 驅動 `HandPoseDriver`，放在 `Homebound.VR`，每幀做一次：

| 手指 | 怎麼算 |
|---|---|
| 食指 | 沒碰到扳機是 `Open`；碰到變 `Relaxed`；扳機值 0→1 時從 `Relaxed` 混到 `Fist` |
| 中指、無名指、小指 | 握把值 0→1：`Relaxed` → `Fist`。有 `gripTouched`（Valve 的設定檔）時，碰到先變 `Relaxed` |
| 拇指 | 碰到搖桿、A／B／X／Y 或 `shoulder` 任一個就壓下；都沒碰到就伸直（`ThumbUp`） |
| 抓東西 | 意圖層正在「抓取」時，換成那個物件的握持姿勢（吊環、扶桿）；不改意圖層本身 |

   - 數值用平滑處理，例如每幀往目標靠 20–30%，避免抖動。
8. 規則：
   - 手的外觀不加任何會和角色互動的碰撞體。R13 和意圖層的行為不變。
   - 桌面模式不顯示。
9. 測試：
   - 照現有 VR 測試的做法，用假的 XR。
   - 給定輸入值，手指骨頭的旋轉落在預期姿勢的誤差內，而且隨輸入單調變化。
   - 拿著東西、坐下、F12 切換時不會出錯。
10. 截圖：在 Editor 用 XR Interaction Simulator，拍 7 個姿勢。

#### v1（約 2–3 小時）

- 試作選定之後，改從男性乘客身體裁出手。骨頭名稱相同，`HandPoseDriver` 和姿勢資料照用；骨頭方向不同時，重做姿勢資料。

#### M1b 戴頭盔（使用者）

- 調整手和 OpenXR 握把姿勢（grip pose）的位置、角度偏移。
- 確認握拳、指、放鬆的感覺。
- 可選的 30 分鐘實驗：裝 XR Hands，開 Hand Tracking Subsystem，看 SteamVR 在 Frame 手把上有沒有給手指骨架。

### 4.7 命名規則

| 種類 | 格式 | 例子 |
|---|---|---|
| 骨架 | `HB_Rig_{F\|M}` | `HB_Rig_F.fbx` |
| 身體＋服裝 | `HB_BO_{F\|M}_{Slim\|Std\|Heavy}_{服裝 id}`；檔案裡的網格加 `_LOD0`、`_LOD1`、`_LOD2` | `HB_BO_F_Std_SkirtSuit01.fbx`，網格 `HB_BO_F_Std_SkirtSuit01_LOD1` |
| 頭髮 | `HB_Hair_{F\|M\|U}_{樣式}{NN}`（U = 不分性別） | `HB_Hair_M_SidePart01` |
| 配件 | `HB_Acc_{種類}{NN}` | `HB_Acc_Glasses02`、`HB_Acc_ToteBag01` |
| 臉部貼圖 | `HB_Tex_Face_{F\|M}_{A25\|A35\|A50}_{F1\|F2}_{NN}` | `HB_Tex_Face_M_A50_F1_01.png` |
| 材質 | `HB_Mat_Passenger_{Skin\|Cloth\|Hair\|Acc}` | — |
| 玩家的手 | `HB_PlayerHand_{L\|R}`，姿勢 `HB_HandPose_{名稱}` | `HB_HandPose_Grip_Strap` |
| 骨頭 | A 案照 GameEngine：`pelvis`、`spine_01–03`、`neck_01`、`head`、`clavicle_l`、`upperarm_l`、`lowerarm_l`、`hand_l`、`thumb_01_l`…`pinky_03_l`、`thigh_l`、`calf_l`、`foot_l`、`ball_l` | — |
| 來源紀錄 | `<部件 id>.provenance.json` | — |

### 4.8 尺寸、骨架與匯出設定

**Blender 端：**
- 單位公尺，T-pose，原點在兩腳中間的地面，角色面向 -Y（Blender 前方）；匯出時轉成 Unity 的 +Z。
- FBX 匯出的參考值【未驗證：第 0 步匯入後確認根節點旋轉 0、縮放 1；參數名稱以 `help(bpy.ops.export_scene.fbx)` 為準】：

```python
bpy.ops.export_scene.fbx(
    filepath=out_path,
    use_selection=True,
    object_types={'ARMATURE', 'MESH'},
    apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z', axis_up='Y',
    bake_space_transform=True,
    use_mesh_modifiers=True,
    mesh_smooth_type='FACE',
    use_triangles=True,
    use_tspace=False,            # 沒有法線貼圖
    add_leaf_bones=False,        # MPFB 範例也這樣設
    primary_bone_axis='Y', secondary_bone_axis='X',
    use_armature_deform_only=True,
    bake_anim=False,             # MPFB 範例也這樣設
    path_mode='STRIP',           # 材質在 Unity 指定
)
```

**Unity 端（AssetPostprocessor）：**

```
globalScale = 1, useFileScale = true, bakeAxisConversion = true
animationType = Human
  HB_Rig_*：avatarSetup = CreateFromThisModel
  HB_BO_*：骨架和 Rig 完全相同時用 CopyFromOther（sourceAvatar = 同性別的 Rig）；否則 CreateFromThisModel
importAnimation = false, importCameras = false, importLights = false
materialImportMode = None（材質由衣櫃指定）
optimizeGameObjects = false（頭髮、配件、CharacterBody 要拿得到骨頭）
skinWeights = Standard（4 個）
isReadable = false（離線合成，執行時不讀網格）
```

**2026-12-06 試作實測補充**（`Tools/CharacterFactory/trial/`、`Scripts/Editor/PassengerImportSettings.cs`）：
- 只照上面的 FBX 參數輸出，角色在 Unity 會面向 −Z。測了四種輸出設定，只有「在 Blender 先轉 180°」能讓角色面向 +Z、左右手也正確。
- MPFB 的靜止姿勢是 A-pose；要改成 T-pose（§3.3 的規定）再輸出，否則 Unity 的站姿兩腳大開、膝蓋外翻。
- Unity 子網格的順序是材質在 FBX 裡第一次出現的順序；在 Blender 依材質排序面，Unity 端再用位置核對。
- 鞋底可能比地面低（女性試作低 2 cm）：整個角色往上抬到鞋底貼地。
- 匯入時每次都清掉 `.meta` 記住的人形對應、讓 Unity 重新自動對應：骨架節點改名時，舊的對應會讓 Avatar 建立失敗。
- 骨架用 `game_engine` 就通過 Humanoid（52 根人形骨頭，含手指），不需要 `mixamo_unity` 或自己指定 HumanDescription。
- 網格不可讀，Play Mode 裡讀不到頂點；量頭身比要在 Edit Mode 用 `AnimationMode` 取樣動畫再 `BakeMesh`。

---

## 5. 風險和還沒確定的事

| # | 項目 | 影響 | 怎麼處理、什麼時候 |
|---|---|---|---|
| C1 | **風格不搭**：A 案寫實；B 案未知；C 案不能自動化 | 最大的風險 | 第 1 步的試作關卡；都不行就走 C 案，或維持人偶 |
| C2 | **B 案素體的外觀年齡、性別**：頁面沒寫；Girush 的頁面我讀不到（403）；用日文搜男性的 CC0 素體也沒找到別的 | R2、R3 | 使用者先看圖；量產前還有頭身比護欄和 H2 簽核 |
| C3 | MPFB 能不能在背景模式跑、支援到哪一版 Blender | 第 0 步 | 0.2、0.3；失敗時退回較舊的 LTS，或不用背景模式 |
| C4 | GameEngine 骨架「和 Mecanim 100% 相容」是 MPFB 文件的說法，沒在 6000.6 試過 | 第 0 步 | 0.6；備案是 `mixamo_unity` 骨架，或自己指定 HumanDescription |
| C5 | MPFB 的年齡換算是否和 MakeHuman 相同；隨機功能的年齡錨點有 baby、child | R1、R3 | 0.4；腳本裡 `assert`；禁止用預設隨機值 |
| C6 | MakeHuman CC0 包裡實際有哪些衣服、面數多少 | 服裝來源 | 0.5 列清單；不夠就由 Agent 自製 |
| C7 | VRoid Studio 的條款原文讀不到（403），性相關用途的規定未知（U7）；XWear／XAvatar 的公告內容也沒讀到 | C 案的授權與自動化 | 走 C 案前，使用者用瀏覽器確認 |
| C8 | 裙裝坐姿、VR 蹲低時看得到裙子裡面 | R16 | 內層加逐幀檢查（§3.4）；第一版可以只排站位 |
| C9 | 專案沒有 MToon 描邊的 Renderer Feature | 風格一致 | 乘客先不開描邊；之後女主角要開描邊時，乘客一起評估效能 |
| C10 | 改掉 MaterialPropertyBlock 之後的效能沒量過；VR 沒量過 | 效能 | 第 5 步量桌面；VR 在 M1b（U15） |
| C11 | 女性乘客的身高下限 1.60 m 可能比不少成年女性高（我沒有查身高統計） | 寫實度 | 由你決定要不要放寬；放寬時，測試和護欄一起改 |
| C12 | Steam Frame 的手把在 OpenXR 有沒有手指骨架；觸碰狀態在 Oculus Touch 模擬下是否都傳得過來 | VR 的手 | 主線不依賴手指骨架；M1b 實測（U1、U2） |
| C13 | Valve 的 `com.valvesoftware.openxr.utils` 1.1.0 和專案的 OpenXR 1.19.0 是否相容（它依賴 1.16.0） | 想要 `gripTouched` 時 | 要裝之前先問使用者；在 worktree 試 |
| C14 | XR Hands 範例的手不能確定能改 | VR 的手 | 不當正式版 |
| C15 | Steam Frame 規格：單眼 2160×2160、72–144 Hz（144 實驗性）只來自轉述；Valve 開發者 wiki 回 403 | VR 效能目標 | M1b 從 SteamVR 讀實際值（U4） |
| C16 | 時間估計可能不準：角色的不確定性比 M5 的地點高 | 進度 | 試作後重新估計 |
| C17 | BOOTH 上給 SiroinoSotai 用的服裝不是 CC0 | 授權 | 不使用；只用 CC0 包和 Agent 自製 |
| C18 | 頭身比的門檻：女主角是你確認過的成人參考，但她的頭身比可能在 6 上下或更低（粗估，未驗證）。固定訂一個數字（例如 6.5）會把同風格的東西都擋掉 | R2 護欄和動漫風一致 | 第 0 步 0.8 量她的實測值，門檻由你確認 |
| C19 | 縮放範圍（0.94–1.06）、年齡段的切法、服裝和髮型清單是我的提案 | 規則與內容 | 你確認或改 |
| C20 | Quaternius 人偶的手指是不是分開的幾何沒確認 | VR 的手 v0 | 第 6 步第 1 項先用數值確認；不是就直接做 v1 |
| C21 | MToon10 URP 實際能不能被 SRP Batcher 合批，只看了 shader 的一行 | 效能 | 第 5 步用 Inspector 和 Frame Debugger 確認 |

---

## 6. 使用者要做的事與預估時間

### 使用者要做的事

| 時間點 | 要做的事 | 估計時間 |
|---|---|---|
| 開始前 | 同意下載和安裝：Blender 5.2 LTS zip、MPFB 2.0.18、VRM Add-on 4.10.5、`makehuman_system_assets`。也可以自己裝 | 約 15–30 分鐘 |
| 開始前（可選） | 看 SiroinoSotai（BOOTH）、Girush YW（OpenGameArt）的圖片，判斷是不是成人外觀；是的話下載，放到 Agent 指定的資料夾 | 約 15–30 分鐘 |
| 第 1 步之後（量產前的停止點） | 看試作截圖，選 A／B／C 和臉的處理方式（H1）；確認頭身比的門檻（第 0 步 0.8 量的女主角值） | 約 15–30 分鐘 |
| 第 5 步（量產後的 R2 簽核） | 對照表逐項簽核：成人外觀、沒有學生制服（H2）；看整體截圖（H3） | 約 30–60 分鐘 |
| M1b | 戴頭盔調手的位置和姿勢；可選的手部追蹤實驗 | 約 30–60 分鐘 |

### Agent 的時間

都是估計。參考 M5 第一批：每個幫手搭一個地點 75–85 分鐘，3 個幫手加上評估影片共約 230 萬 tokens。角色的不確定性比地點高，所以範圍放寬。

| 階段 | 估計 |
|---|---|
| 第 0 步 環境與冒煙測試 | 1–2 小時 |
| 第 1 步 試作（A、B 兩案可以平行） | 3–5 小時 |
| 第 2 步 定規格 | 0.5–1 小時 |
| 第 3 步 量產（可以分給 2–3 個幫手） | 6–10 小時 |
| 第 4 步 進 Unity 與組裝 | 4–6 小時 |
| 第 5 步 驗證 | 2–3 小時 |
| 第 6 步 VR 的手 v0、v1 | 4–6 小時 |
| **合計** | **約 20–33 小時**（不含等你回覆的時間） |

你的部分：上表加起來約 1.5–3.5 小時，分散在 5 個時間點，其中「看 B 案素體的圖」可選。

---

## 7. 來源

### 專案與本機檔案【本機】

- `E:/Dev/TestGame2/DESIGN.md`：§1、§2.2、§4.1、§4.4、§5 M5（乘客）、M1b、§6（U7、U8、U12、U15、U17）。
- `E:/Dev/TestGame2/STATUS.md`：§1、§2、§8、§9。
- `E:/Dev/TestGame2/docs/VRM_GUIDE.md`。
- `Homebound/Assets/Homebound/Scripts/Runtime/Passengers/PassengerCrowd.cs`、`PassengerLook.cs`、`PassengerPresence.cs`。
- `Homebound/Assets/Homebound/Scripts/Runtime/Content/ContentLibrary.cs`（第 25 行）、`GameRoot.cs`（第 168–169 行）。
- `Homebound/Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/License.txt`、`UAL1_Standard.fbx.meta`。
- `Homebound/Library/PackageCache/com.vrmc.vrm@9b011104821b/`：
  - `package.json`（0.131.4）
  - `MToon10/Shaders/vrmc_materials_mtoon_urp.shader`
  - `MToon10/Runtime/MToonOutlineRenderFeature.cs.meta`：它的 GUID 沒有出現在 `Assets/`、`ProjectSettings/`。
- `Homebound/Library/PackageCache/com.unity.xr.interaction.toolkit@719c272cec30/`：
  - `package.json`（3.7.0）、`LICENSE.md`、`Third Party Notices.md`
  - `Samples~/Hands Interaction Demo/Prefabs/LeftHandQuestVisual.prefab`
  - `Documentation~/samples-hands-interaction-demo.md`
- `Homebound/ProjectSettings/ProjectSettings.asset`（`gpuSkinning: 1`）。

### Blender 與外掛

- VRM Add-on 的 releases【原文】：https://github.com/saturday06/VRM-Addon-for-Blender/releases
- VRM Add-on 的 README【原文】：https://github.com/saturday06/VRM-Addon-for-Blender
- VRM Add-on 的外掛設定檔【原文】：https://raw.githubusercontent.com/saturday06/VRM-Addon-for-Blender/main/src/io_scene_vrm/blender_manifest.toml
- VRM Add-on 的腳本 API【原文】：https://vrm-addon-for-blender.info/en-us/scripting-api/
- 社群用 `blender -b -P` 批次輸出 VRM【摘要】：https://m3-org.github.io/characterstudio-docs/docs/Modders/process-avatars
- VRM Add-on 擴充頁（403）：https://extensions.blender.org/add-ons/vrm/
- Blender 5.2 LTS【摘要】：https://www.blender.org/releases/5-2/
- Blender 5.3 推出【摘要】：https://phoronix.com/news/Blender-5.3-Released
- 擴充的命令列【摘要；403】：https://docs.blender.org/manual/en/dev/advanced/extensions/command_line_arguments.html
- 免安裝版的 `portable` 資料夾【摘要】：https://docs.blender.org/manual/id/latest/advanced/blender_directory_layout.html

### MPFB／MakeHuman

- README（最低 Blender 4.2）【原文】：https://github.com/makehumancommunity/mpfb2
- 外掛設定檔（2.0.18、GPL）【原文】：https://raw.githubusercontent.com/makehumancommunity/mpfb2/master/src/mpfb/blender_manifest.toml
- 版本 tag【原文】：https://github.com/makehumancommunity/mpfb2/tags
- 2.0.17、2.0.18 的官方消息【原文】：https://static.makehumancommunity.org
- 授權說明（程式 GPL／AGPL、核心素材 CC0）【原文】：https://static.makehumancommunity.org/about/license.html
- 素材的 CC0 授權檔【原文】：https://github.com/makehumancommunity/mpfb2/blob/master/LICENSE.ASSETS.md
- 素材包與各包授權【原文】：https://static.makehumancommunity.org/assets/assetpacks/index.html
- 骨架種類與 Unity 相容的說法【原文】：https://static.makehumancommunity.org/mpfb/docs/characters/rig.html
- GameEngine 骨架定義【原文】：https://raw.githubusercontent.com/makehumancommunity/mpfb2/master/src/mpfb/data/rigs/standard/rig.game_engine.json
- 骨架檔清單（含 `mixamo_unity`）【原文】：https://github.com/makehumancommunity/mpfb2/tree/master/src/mpfb/data/rigs/standard
- 範例腳本：
  - 完整角色輸出 FBX【原文】：https://raw.githubusercontent.com/makehumancommunity/mpfb2/master/script_samples/10_complete_character_export_fbx.py
  - 範例說明【原文】：https://raw.githubusercontent.com/makehumancommunity/mpfb2/master/script_samples/index.md
- 隨機產生服務【原文】：https://raw.githubusercontent.com/makehumancommunity/mpfb2/master/docs/services/randomizationservice.md
- 低面數拓樸【原文】：https://static.makehumancommunity.org/mpfb/docs/assets/concept_proxymeshes.html
- `proxy741` 適合面數吃緊時【摘要】：https://static.makehumancommunity.org/oldsite/faq/what_is_a_proxy.html
- 衣服跟著身體變形【原文】：https://static.makehumancommunity.org/mpfb/docs/assets/clothes_hair_bodyparts.html
- 年齡換算（`human.py`）【原文】：https://raw.githubusercontent.com/makehumancommunity/makehuman/master/makehuman/apps/human.py
- MPFB 擴充頁（403）：https://extensions.blender.org/add-ons/mpfb/

### VRoid

- 指南（403；內容來自搜尋摘要）：https://vroid.com/en/studio/guidelines
- Steam 頁面：https://store.steampowered.com/app/1486350/VRoid_Studio/
- v2.14.0【摘要】：https://www.moguravr.com/vroid-studio-v2-14-0-ipad-ads-vroid-plus-en/
- `.vroid` 資料存在本機、格式可能變動【摘要】：https://zenn.dev/nkjzm/articles/2021_02_vroid_data_share
- 輸出時用滑桿調面數【摘要】：https://knbyo.neocities.org/posts/vroid-vrchat-optimisation-guide
- 範例模型的使用條件：
  - 官方說明（403）：https://vroid.pixiv.help/hc/en-us/articles/4402614652569
  - 鏡像【原文】：https://gitee.com/melovemingming/vrm-samples
- 早期 CC0 範例：
  - OpenGameArt（403）【摘要】：https://opengameart.org/content/vroid-studio-cc0-models
  - BOOTH【摘要】：https://booth.pm/en/items/3094418
- 換裝功能與 XWear 格式（v2.0.0）的公告【摘要：只看到標題和摘要】：https://vroid.com/en/studio/notice/3rgHw1j8oCVkdWM0LKHBH6
- XWear 相關公告【摘要】：https://vroid.com/en/studio/notice/2MMaxaAQ85iYdAiHiGvjqS
- 非官方的 XWear 輸出 Blender 外掛【摘要】：https://booth.pm/en/items/8588469

### CC0 素體與其他來源

- SiroinoSotai【原文】：https://booth.pm/ja/items/8268676 、https://booth.pm/en/items/8268676
- Girush YW（403）【摘要】：https://opengameart.org/content/base-rigged-stylized-humanoid-character-yw
- Aether.Code 素體包【原文】：https://aethercode.itch.io/pack-3d-base-character-mesh
- Open Source Avatars【原文】：https://github.com/toxsam/open-source-avatars
- OpenGameArt Human Basemeshes【摘要】：https://opengameart.org/content/human-basemeshes
- MB-Lab 的授權【摘要】：https://mb-lab-docs.readthedocs.io/en/latest/license.html
- CharMorph【摘要】：https://www.cgchannel.com/2025/03/check-out-new-open-source-3d-character-generator-charmorph/
- Blender Human Base Meshes【原文】：https://80.lv/articles/human-base-meshes-a-new-free-asset-pack-by-blender
- Quaternius 奇幻服裝【摘要】：https://quaternius.itch.io/modular-character-outfits-fantasy
- Tripo 免費版能否商用【摘要】：https://www.tripo3d.ai/help/privacy-policy/can-i-use-models-commercially

搜尋時用過的關鍵字（CC0 動漫素體、VRoid 自動化這兩項）：
- 英文：`CC0 anime base mesh low poly rigged male female blender`、`sketchfab CC0 anime base mesh rigged character public domain license`、`github CC0 anime character base model glb vrm low poly repository public domain`
- 日文：`素体 ローポリ CC0 アニメ 3Dモデル 商用可 改変可 FBX 無料`、`男性 素体 CC0 3Dモデル 無料 FBX Humanoid 商用可`
- VRoid 自動化：`VRoid Studio automation command line batch export API script .vroid file format`、`VRoid XWear XAvatar format SDK Unity package command line tool export automation`

### UniVRM／MToon

- UniVRM 授權（MIT）【原文】：https://github.com/vrm-c/UniVRM/blob/master/LICENSE.txt
- URP 版 MToon10【摘要】：https://vrm.dev/en/univrm1/material 、https://vrm.dev/en/release/100/v0.111.0/

### Unity 效能與做法

- MaterialPropertyBlock 讓 SRP Batcher 失效（6.6 手冊）【原文】：https://docs.unity.com/en-us/engine/current/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/srpbatcher/srpbatcher-incompatible
- Renderer Shader User Value（6.3 起）【原文】：https://discussions.unity.com/t/renderer-shader-user-value-customize-your-visual-per-renderer/1682526
- GPU Resident Drawer 只處理 MeshRenderer【摘要】：https://docs.unity3d.com/Manual/urp/gpu-resident-drawer.html
- `gpuSkinning` 等於 GPU（Batched）【摘要】：https://docs.unity3d.com/ScriptReference/PlayerSettings-gpuSkinning.html
- 蒙皮網格用 Mesh LOD 不會減少變形計算【摘要】：https://docs.unity3d.com/6000.2/Documentation/Manual/lod/mesh-lod-introduction.html
- 匯入時用 `_LODX` 建 LOD Group【原文】：https://docs.unity.com/en-us/engine/current/manual/analysis/graphics-performance-profiling/lod/lod-group/lod-group-configure
- 動畫效能（6.6 手冊）【原文】：https://docs.unity.com/en-us/engine/current/manual/animation-section/animation-mecanim/mecanim-peformanceand-optimization
- 每個角色一個 SkinnedMeshRenderer、兩三個材質【摘要】：https://docs.unity3d.com/2020.2/Documentation/Manual/ModelingOptimizedCharacters.html
- `Mesh.bindposes`【原文】：https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/mesh/bindposes
- `SkinnedMeshRenderer.bones`【原文】：https://docs.unity.com/en-us/engine/current/script-reference/unityengine/skinnedmeshrenderer/bones
- Unreal 的模組化角色【原文】：https://dev.epicgames.com/documentation/en-us/unreal-engine/working-with-modular-characters-in-unreal-engine
- UMA【摘要】：https://assetstore.unity.com/packages/3d/characters/uma-2-35611

### VR 的手

- XR Hands 1.10.0 手冊【原文】：https://docs.unity3d.com/Packages/com.unity.xr.hands@1.10/manual/index.html
- XR Hands 1.10.0 授權（UPDL）【原文】：https://docs.unity3d.com/Packages/com.unity.xr.hands@1.10/license/LICENSE.html
- Unity Package Distribution License v2.1【原文】：https://unity.com/legal/licenses/unity-package-distribution-license
- Unity Companion License v1.4【原文】：https://unity.com/legal/licenses/unity-companion-license
- XRI 的 Hands Interaction Demo（3.3 文件）【原文】：https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.3/manual/samples-hands-interaction-demo.html
- XRI 授權【原文】：https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/license/LICENSE.html
- Hand Tracking Data Source【原文】：https://docs.unity3d.com/Packages/com.unity.xr.hands@1.9/manual/openxr-features/handtrackingdatasource.html
- Index 手把加 XR Hands 的論壇回覆【摘要】：https://discussions.unity.com/t/seeking-assistance-on-integrating-valve-index-controllers-with-unity-openxr-for-finger-tracking/949483
- SteamVR 的 OpenXR 擴充清單（2021 年的貼文）【原文】：https://steamcommunity.com/app/250820/discussions/8/3121550424355682585/
- Steam Frame 的輸入（OpenXR 路徑、Skeletal Input）【原文】：https://partner.steamgames.com/doc/steamhardware/steamframe/input
- Steam Frame 的 Unity 整合【原文】：https://partner.steamgames.com/doc/steamhardware/steamframe/engines/unity
- Valve OpenXR Utilities：
  - 說明【原文】：https://github.com/ValveSoftware/Unity/tree/main/com.valvesoftware.openxr.utils
  - 授權【原文】：https://github.com/ValveSoftware/Unity/blob/main/com.valvesoftware.openxr.utils/LICENSE.md
  - 版本【原文】：https://github.com/ValveSoftware/Unity/blob/main/com.valvesoftware.openxr.utils/package.json
- Unity 的 Oculus Touch 設定檔【原文】：https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.16/manual/features/oculustouchcontrollerprofile.html
- PolyOne 免費 VR 手（CC-BY 4.0）【原文】：https://sketchfab.com/3d-models/free-pack-vr-hands-rigged-b3b8309e59c748e3956531c8f57dd233
- SteamVR Unity Plugin 授權（BSD-3）【原文】：https://github.com/ValveSoftware/steamvr_unity_plugin/blob/master/LICENSE
- Unreal 版手模型的授權（論壇）【摘要】：https://steamcommunity.com/app/250820/discussions/7/1638661595050750522/
- Steam Frame 規格：
  - Valve 開發者 wiki（403）【摘要】：https://developer.valvesoftware.com/wiki/Steam_Frame
  - 轉述【摘要】：https://vr.org/steam-frame-specs
- 手長的人體測量：
  - 【摘要】https://pmc.ncbi.nlm.nih.gov/articles/PMC9225906/table/tab3
  - 【摘要】https://personal.cityu.edu.hk/meachan/online%20anthropometry/Chapter2/Ch2-28.htm
