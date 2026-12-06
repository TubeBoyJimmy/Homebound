# 《Homebound》（暫名）專案現狀

> 更新：2026-12-06 下午（M0、M3、M1a、M2、畫質修正、M2.5 車廂外觀 v1 與試玩回饋的修改已 commit；M4 對話與互動已 commit；M5 第一批（地點與乘客）、第二批（通勤的一天）已 commit（都經你同意）。M5 第三批「關係的階梯」（含 E1 改成機率）、VR 基底已 commit（2026-12-06 你同意，分兩次）；真的頭盔還沒試。你 2026-12-06 下午決定的修改（拿掉一趟車一個事件的限制、同一天又問算白目、可以坐她旁邊；VR 改用 F12 切換）也已 commit（你同意，分兩次）。里程碑為桌面先行；DESIGN.md v1.0 尚未審閱）
> 設計文件：[DESIGN.md](DESIGN.md)

---

## 1. 現在在哪裡

| 項目 | 狀態 |
|---|---|
| 題材 | DESIGN.md v1.0 草稿，尚未審閱。使用者 2026-12-05 授權先開始實作 |
| 內容規則 | DESIGN.md §1（R1–R18），2026-12-05 全部確認 |
| 專案位置 | 已改名：`e:\Dev\TestGame2\Homebound`（舊的 `ChikanTrain` 資料夾已不存在） |
| 里程碑順序 | 桌面先行（2026-12-05 依使用者偏好調整）：M0 ✅ → M3 ✅ → M1a ✅ → M2 ✅ → M2.5（已 commit，寫實度待你確認）→ M4 ✅ → M5（第一批 ✅，其餘進行中）→ M1b（VR）→ M6 → M7。M2.5 車廂外觀是 2026-12-06 你決定插在 M4 前面的 |
| M0 整理與改名 | ✅ 已 commit（`214d655`，分支 `homebound/m0-m3`） |
| M3 規則核心 | ✅ 已 commit（`2535e04`，分支 `homebound/m0-m3`） |
| M1a 桌面互動骨架 | ✅ 已 commit（`11cde5b`，分支 `homebound/m0-m3`）：意圖層、桌面按鍵、R13 的桌面守則、`GameRoot` 接上 `GameState`、除錯面板 v1 |
| M2 角色工作鏈 | ✅ 已 commit（`31cc992`）：角色定義檔與 R1 驗證器、授權檢查、Quaternius 人形動畫（站、坐、坐下、站起）、坐姿併腿（R16）、視線、眨眼、表情、車廂燈光。載入快取移到 M5（DESIGN.md §5 M2） |
| 畫質修正 | ✅ 已 commit（`8c4f410`、`99ddf7a`）：PC 開 MSAA 4x、OnGUI 文字依 DPI 放大 |
| M2.5 車廂外觀 v1 | ✅ v1 已 commit（`ca3b3b6`）：照日本通勤電車尺寸重做車廂（長椅、擋板、扶桿、吊環、行李架、窗戶與夜景、4 門、門上螢幕、天花板）、程式產生的材質、燈光與後製、依配置計算的可走範圍；修正「她坐下後像空氣牆」；她坐著時靠背靠；公共場合的端莊模式（通勤包、兩腿之間的深色布料，R16）；反射探針。依你的試玩回饋再改（已 commit）：3D 窗外街景、眼睛高度 1.5 m、女性小型托特包；端莊模式改看「大腿抬多高」（修正坐下途中有一幀看得到下襬裡面、包包浮在胸前）；臉部穿模修正（你確認穿模時她是坐著的，和重現的情況相同）（DESIGN.md §5 M2.5） |
| M4 對話與互動 | ✅ 已 commit：裝好並驗證 Yarn Spinner 3.3.2；對話與規則核心的橋接（`EventSession`、`DialogueBridge`）；每個同意請求一定可能得到「不要」（U11）；桌面對話框（E 繼續、數字鍵選擇）；遞東西給她、拿著東西不會插進她的模型（U10）；E1 掉落的員工證從頭到尾可以玩（F4）；讓座的後半段（F6）；內容定義檔與檢查測試（DESIGN.md §5 M4） |
| 女主角模型 | 使用者 2026-12-05 選定 `模型/女/主要/2290888234298164700.vrm`（ユズキ，作者 Tovie），複製為 `StreamingAssets/Characters/Heroine.vrm`（被 git 忽略）。定義檔 `Assets/Homebound/Characters/Heroine.asset`（24 歲），由 Boot 場景的 `GameRoot` 直接引用 |
| 女主角的檢查 | ✅ 完成。授權：模型檔和 VRoid Hub 頁面都允許性相關用途、改造、再配布，不需標示作者；遊戲執行時讀到的 meta 也是「允許、所有人可用」。外觀（R2）：主要模型是套裝、白襯衫、窄裙、包鞋的上班族，身高約 1.57 公尺，成人比例；作者介紹「普通のスーツ姿」，標籤「秘書」。7 個變體由使用者確認沒有學生制服（部分為裸露，Claude 不查閱） |
| 人形動畫 | ✅ Quaternius Universal Animation Library Standard（CC0 1.0），使用者 2026-12-05 同意。放在 `Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/`（FBX 約 23.8 MB＋License.txt），會進版本控制 |
| M1b VR 導入 | 排在 M5 之後；需要你安裝 SteamVR、配對 Steam Frame |
| M5 第一批：地點與乘客 | ✅ 已 commit。內容：<br>・地點的共用規格與共通檢查<br>・新地點 6 個：月台、住家附近的街道、公寓電梯（一般、受困）、他的住處、機廠車廂<br>・背景乘客（F7 換人數）<br>・換地點（F8）<br>3 個地點由幫手在專案副本裡同時搭（DESIGN.md §5 M5） |
| M5 第二批：通勤的一天 | ✅ 已 commit（`43db90e`）：從選下班時間、月台、搭乘（每站停車）、住家站下車、出站、街道、公寓電梯、他的住處，到當天總結、存檔、隔天；她只在她那一班；末班車跨午夜；讀檔繼續。玩法：打開 `Assets/Homebound/Scenes/Commute.unity` 按 Play（DESIGN.md §5 M5 第二批） |
| M5 第三批：關係的階梯 | ✅ 已 commit（`b0dadbf`）。E1 改成看機率（你 2026-12-06 決定）之後，補上前三階的事件：<br>・月台巧遇（E10，新增）：她也搭這班時，到月台約一半機會遇到她<br>・E4 加班巧遇：只在加班的班次<br>・E8 交換聯絡方式：聊得來之後；她心情好時由她提出，其他時候由你問<br>・新的同意請求：聊開來（`talk`）、交換聯絡方式（`exchange_contacts`）<br>・一趟車最多自動發生一個事件；F11 開始這裡能發生的關係事件<br>台詞都是草稿（DESIGN.md §5 M5 第三批） |
| VR 基底（M1b 的第一步） | ✅ 已 commit（`657418a`）。**真的頭盔還沒試過**。內容：<br>・接口 `IPlayerRig`：桌面和 VR 玩家共用；`GameRoot` 有「桌面／VR」選項，預設桌面<br>・OpenXR 1.19.0、XRI 3.7.0；VR 的程式是獨立組件，開機時只有 `Scenes/VR.unity` 會啟動 XR，Boot、Commute 開機不會；任何場景按 F12 切到 VR 也會啟動 XR（這台電腦會開 SteamVR）<br>・VR 玩家：搖桿移動、轉向、抓、按、坐、站、遞東西、頭盔裡的對話框、手腕面板<br>・XR 啟動不了時用桌面；**F12 切換桌面／VR**（2026-12-06 你決定，取代原本「20 秒沒有畫面就退回」）<br>VR 玩家由幫手在專案副本裡做，我合併時另外修了 3 個地方（DESIGN.md §5 M1b「基底」） |
| 下一步 | 看 §9「待你決定」：要不要 commit（E1 機率、關係的階梯、VR 基底）；你回來試玩關係的階梯；有空時戴頭盔試 VR 場景；下載 Quaternius Universal Base Characters（乘客外觀 B）；之後做 M5 其餘部分（下車後的分支、E3、E5–E7、E9、當天總結的手機訊息） |

## 2. 驗證結果（2026-12-06）

| 項目 | 結果 | 怎麼驗證 |
|---|---|---|
| 編譯 | 成功；0 個錯誤、0 個警告 | `script recompile` → `console status` |
| EditMode 測試 | 147 個全部通過（M3 70 個＋M1a 30 個＋M2 20 個＋M2.5 車廂配置 8 個＋M4 19 個：同意請求檢查、事件流程、內容與對話腳本檢查） | `test run --mode editor` |
| PlayMode 測試 | 45 個全部通過（開機冒煙 1 個＋M1a 9 個＋M2 10 個＋範圍 4 個＋車廂 7 個＋M4 14 個：E1 四個、E2 四個、她的邀請三個、手會收回一個、對話不會卡住兩個），約 75 秒，載入真的女主角模型。故意改壞確認抓得到：端莊模式的判斷改回 `Update`、`can_ask` 永遠回答「可以」，相關測試都會失敗 | `test run --mode playmode --async-tests true` → `test status` |
| 沒有模型檔時的 PlayMode 測試 | 2026-12-06 實測（M4 之後）：45 個裡 31 個通過、14 個未執行（Inconclusive：需要模型的 M2 測試 8 個、範圍測試 3 個、E2 讓座 3 個）、0 個失敗；E1 用膠囊佔位也能從頭玩到尾。測完已把模型檔原樣放回（GUID 不變），再跑一次需要模型的測試確認能載入 | 暫時把 `Heroine.vrm` 和 `.meta` 移到 `AgentScripts/aside/` 再跑 |
| 進 Play Mode 前的 R1 攔截 | 實測：放一個沒填年齡的暫時定義檔，`editor.playmode start` 後 Play Mode 維持停止，Console 出現「沒有填年齡（R1）」；暫時檔已刪除 | `editor.playmode start` → `editor status` |
| 重建角色 Animator | 第二次執行建立器：GUID 不變、6 個狀態、10 條轉換、女主角定義檔仍然引用同一個 Animator，檔案裡沒有殘留的舊物件 | `CharacterAnimatorBuilder.Build()` |
| 實際進入 Play Mode | 站姿、坐姿（膝蓋併攏）、看回來、開心／驚訝／難過三種表情都截圖確認；臉部亮度正常；除錯面板顯示模型與授權資訊 | `editor.playmode start` → `capture game_view --source camera` |
| M2.5 車廂截圖（目前的版本） | 整體、座位與吊環、車門區、她站在門邊；她坐著時從最近的站位往下看（正面、斜 45 度）、從對面座位平視。截圖在暫存資料夾，可能被系統清掉；檔名都在 `C:\Users\jimmy\AppData\Local\Temp\claude\s\041149383180\scratchpad\shots\` 底下：`m25_overview.png`、`m25_seats.png`、`m25_door.png`、`m25_heroine.png`、`m25_closest_front.png`、`m25_closest_45.png`、`m25_opposite.png`。同一個資料夾裡 `final_` 開頭的是回饋修改前的舊截圖 | `capture game_view --source camera` |
| M2.5 效能 | 2203×1046、MSAA 4x、開後製：每幀約 2.7 ms（約 368 FPS）；加上 3D 街景後約 2.5 ms（約 396 FPS） | `Time.smoothDeltaTime` |
| M2.5 回饋修改的截圖 | 窗外街景：站在走道看側窗、坐著看對面、車門窗、整體；新的托特包：正面、側面、從對面座位。檔名都在 `C:\Users\jimmy\AppData\Local\Temp\claude\s\041149383180\scratchpad\shots\` 底下：`view4_side.png`、`view4_seated_across.png`、`view4_near_window.png`、`view4_overview.png`、`bag3_front.png`、`bag3_side.png`、`bag3_opposite.png`。臉部穿模修正前後（同一個角度）：`face_cull_before_a.png`、`face_cull_after_a.png`、`face_cull_before_b.png`、`face_cull_after_b.png` | `capture game_view --source camera` |
| 端莊模式的逐幀檢查 | 坐下、站起的途中從 4 個位置拍，深色布料暫時改成亮綠色，才看得出它在哪裡：`rule\sheet_opp.png`（對面座位）、`rule\sheet_side.png`（走道側面）、`rule\sheet_close.png`（最近的站位往下看）、`rule\sheet_real_vs_green.png`（綠色和實際顏色對照），都在上面那個 `shots\` 資料夾裡。照最後規則拍的 88 張，大腿附近的紅色像素全部是 0 | `script run` 凍結動畫 → `capture game_view` → 程式數像素 |
| Yarn Spinner 相容性（U5） | `dev.yarnspinner.unity` 3.3.2，從 GitHub tag `v3.3.2` 安裝（MIT；內附的 DLL 都是寬鬆授權，和專案既有的 DLL 沒有重複）。安裝、編譯、匯入、執行都正常，沒有跳出對話框；Console 0 錯誤 0 警告 | `package add` → `script recompile` → `console status` |
| M4 截圖（對話框、E1 兩條路） | 實際 Game 視窗是 3840×1825（175% 縮放），截圖要用這個大小，對話框才會在畫面裡（預設 1280×720 只會截到左上角的 UI）。檔名都在 `C:\Users\jimmy\AppData\Local\Temp\claude\s\041149383180\scratchpad\shots\m4\` 底下：`a1_badge_dropped.png`（員工證掉在腳邊、提示）、`a3_first_line_v2.png`（第一句；事件開頭的提示已經收掉）、`a4_options.png`（三個選項）、`a5_greet_accepted.png`（她答應打招呼）、`r1_not_now.png`（壓力大時說「現在不要」）、`r2_after_refusal_options.png`、`r3_options_without_greet.png`（被拒絕後打招呼不見了）；讓座：`e2_fix_1_waiting.png`（她答應後等你讓開）、`e2_fix_3_seated.png`（你讓開後她坐下） | `script run AgentScripts/E1Shots.cs` → `capture game_view --source camera --width 3840 --height 1825` |
| 女主角模型的授權 | VRM 0.x「ユズキ」（Tovie）：性相關用途允許、所有人可用，沒有警告 | 除錯面板、`ModelLicenseReader` |
| 實際按鍵手感 | 2026-12-06 你試過 E1 和讓座，流程大致 OK。你的鍵盤沒有數字鍵盤；選項用上排的數字鍵 1–9 也可以（程式兩種都收），上排有沒有選到還待你確認 | 你親自操作 |
| 舊名稱殘留 | `Assets`、`ProjectSettings`、`Packages` 內搜尋 `suspicion\|OnCaught\|WitnessPatrol\|AddSatisfaction\|Chikan`，沒有結果 | `grep` |
| M5 第一批的測試（2026-12-06，整合用副本 `E:\Dev\hb\m5`，沒有女主角模型） | 編譯 0 錯誤 0 警告。EditMode 198 個全部通過（比 M4 的 147 個多 51 個：地點規格 8、內容檢查 3、月台 12、街道 12、公寓 16）。PlayMode 96 個：82 通過、14 未執行（需要模型）、0 失敗，約 41 秒（比 M4 的 45 個多 51 個：地點規格 5、乘客 7、換地點 4、機廠車廂 2、月台 11、街道 8、公寓 14）。合併進主專案後，有女主角模型再跑一次：**EditMode 198/198、PlayMode 97/97 全部通過**（需要模型的 14 個也都通過：端莊模式、個人空間、讓座）；Console 0 錯誤 0 警告 | `test run`（背景 Unity；主專案） |
| M5 第二批的測試（2026-12-06，主專案，有女主角模型） | 編譯 0 錯誤 0 警告。EditMode 203 個全部通過（新增：通勤計畫 5）。PlayMode 106 個全部通過（新增：通勤的一天 9：一天走完、她只在她那一班、末班車跨午夜、到站時事件沒結束要等、出入口擁擠時對得到準心、連續 5 天＋讀檔、擁擠車廂裡的 E1 走得完且電車繼續開、從通勤場景開機用「選擇」意圖選班次並照真實時間開到住家站、「繼續上次的進度」只問一次）；Console 0 錯誤 0 警告 | `test run`（主專案） |
| M5 第三批的測試（2026-12-06，主專案，有女主角模型） | 編譯 0 錯誤 0 警告。EditMode 204 個全部通過（新增：每個里程碑都有「不限時段、可以重複發生」的自動事件走得到 1）。PlayMode 117 個全部通過（新增：關係的階梯 11），約 228 秒。Console 只有測試故意觸發的訊息（R1 假角色、Private 測試房間、授權、讓座同意），已清掉 | `test run`（主專案） |
| VR 基底合併後的測試（2026-12-06，主專案，有女主角模型） | 編譯 0 錯誤。EditMode 204 個全部通過。PlayMode 159 個全部通過（桌面 117＋VR 42），約 236 秒。<br>・VR 的 42 個：幫手的 41 個，加上我合併時加的「一直沒有畫面時退回桌面」1 個。<br>・合併後第一次跑，VR 有 2 個按鍵測試失敗（幫手的副本裡會過），原因見 §8 第 41 項，修好後全過。<br>・Console：除了測試故意觸發的訊息，多了一則「女主角模型載入中斷」的警告。是測試換場景時她還在載入，不影響結果。已清掉 | `test run`（主專案） |
| 自動事件的機率（E1 改成機率之後） | 2000 個存檔種子、階段 0、每天都搭她那一班：<br>・月台巧遇：約 50%<br>・E1 還沒發生時，同車一趟發生 E1：準時 29.5%、末班 29.8%、加班 26.9%（加班時 E4 先擲；拿掉一趟一個的限制之前加班是 19.1%）<br>預設存檔：<br>・第 0 天 18:40 到月台就遇到她<br>・第一次 E1：第 1 天 18:55，從第 3 站開出之後<br>・第一次 E4：第 10 天 21:15 | `AgentScripts/LadderOdds.cs` |
| 2026-12-06 下午的修改（你的決定）之後的測試（主專案，有女主角模型） | 編譯 0 錯誤。**EditMode 208 個、PlayMode 168 個（桌面 122＋VR 46）全部通過**，約 265 秒。<br>新增：EditMode 4（同一天又問）；PlayMode 桌面 5（一趟車接連四個事件也收得掉〔取代「一趟最多一個」〕、同一天又問、坐她旁邊 3、末班車她也坐著）、VR 5（F12 切換 3、VR 切回桌面時坐著或拿著東西、通勤加班車上來回切換她坐回同一個位子；拿掉「20 秒退回桌面」1 個）。<br>R16：從她旁邊的座位逐幀檢查，開不開端莊模式都是 0；對照組（對面座位、端莊模式關）84，證明數得到。<br>Console 只有測試故意觸發的訊息，已清掉 | `test run`（主專案）、`AgentScripts/SideSeatModestyProbe.cs` |
| M5 第二批截圖 | 都在 `C:\Users\jimmy\AppData\Local\Temp\claude\s\041149383180\scratchpad\shots\m5b\` 底下：`c1_choose_departure.png`（選班次，背景是公司站月台）、`c2_platform_waiting.png`（她在月台等同一班車） | `capture game_view --source camera --width 3840 --height 1825` |
| M5 效能（主專案，有女主角模型） | Game 視窗 3840×1825、MSAA 4x、開後製，`Time.smoothDeltaTime`：沒有乘客 2.42 ms（413 FPS）、有空位 39 人 2.89 ms（346 FPS）、擁擠 83 人 3.44 ms（291 FPS）。截圖：`C:\Users\jimmy\AppData\Local\Temp\claude\s\041149383180\scratchpad\shots\m5\main_heroine_with_passengers.png`（真的女主角和乘客同框） | `AgentScripts/PerfProbe.cs` |
| M5 截圖 | 都在 `C:\Users\jimmy\AppData\Local\Temp\claude\s\041149383180\scratchpad\shots\m5\` 底下：<br>・乘客：`crowd_some_1_along.png`、`crowd_crowded_1_along.png`、`crowd_some_5_face.png`<br>・機廠車廂：`depot_1_left_window.png`、`depot_3_right_window.png`<br>・換地點走一趟：`tour_platform_crowded.png`（擁擠的月台）、`tour_street_crowded.png`<br>・幫手們的截圖：`platform\final_*.png`、`street\final_*.png`、`apartment\room_*.png`、`apartment\elev_*.png` | `capture game_view --source camera` |

M2 量到的數字（女主角，模型本身的骨架）：

| 姿勢 | 髖關節高度 | 頭的高度 | 其他 |
|---|---|---|---|
| 站著（Idle_Loop） | 0.88 公尺 | 1.33 公尺 | 手在肩膀下方約 0.39 公尺 |
| 坐著（Sitting_Idle_Loop） | 0.57 公尺（座面 0.47） | 1.02 公尺 | 膝蓋間距 0.24 → 併腿後 0.12 公尺；兩腳 0.32 → 0.12 公尺 |

## 3. 專案結構

```
e:\Dev\TestGame2\
├─ DESIGN.md、STATUS.md
└─ Homebound\                           Unity 專案
   ├─ AgentScripts\                     CLI 查詢用腳本（被 gitignore）
   └─ Assets\
      ├─ Homebound\
      │  ├─ Scenes\Boot.unity           沙盒場景：一個掛著 GameRoot 的物件（引用女主角定義檔）；M5：Commute.unity（通勤的一天）；M1b：VR.unity（一開機就是 VR；其他場景開機是桌面，按 F12 切換）
      │  ├─ Characters\Heroine.asset    女主角定義檔（M2）
      │  ├─ Content\                    M4：ContentLibrary（內容清單）、ConsentRequests\（greet、take_seat；M5：talk、exchange_contacts）、Events\（E1、E2；M5：E10、E4、E8）
      │  ├─ Dialogue\                   M4：Homebound.yarnproject（對話專案）、E1_DroppedBadge.yarn、E2_GiveUpSeat.yarn；M5：E10_PlatformMeet.yarn、E4_OvertimeMeet.yarn、E8_ExchangeContacts.yarn
      │  ├─ Animation\Character.controller  角色共用的 Animator（M2，由 Editor 的建立器產生）
      │  ├─ Scripts\Core\               Homebound.Core：純 C#，不依賴 UnityEngine
      │  │  ├─ ContentRules.cs          R1、R8、R10、R13、R17、R18 的數值與檢查（每個數值只有一行）
      │  │  ├─ GameState.cs             總入口：時間、訊號、關係、同意、事件、存讀檔
      │  │  ├─ World\ModelLicense.cs    模型授權資料與檢查（M2）
      │  │  ├─ Common\ Time\ Transit\ Signals\
      │  │  ├─ Relationships\           RelationshipService：對外只給複本
      │  │  ├─ Consent\                 ConsentGate、ConsentDecision（R4–R11）、ConsentCatalog（M4：同意請求清單）
      │  │  ├─ Events\                  EventDirector：沒有接觸觸發（R12）；EventSession（M4：進行中的事件）
      │  │  └─ Save\                    SaveData、SaveMigrator、ISaveSerializer
      │  ├─ Scripts\Interaction\        Homebound.Interaction：意圖層（純 C#，不引用 Unity、Input System、XRI）
      │  ├─ Scripts\Runtime\            Homebound.Runtime：Unity 執行層
      │  │  ├─ GameRoot.cs              組合根：GameState、意圖路由器、車廂、玩家、女主角、除錯面板
      │  │  ├─ Player\                  桌面輸入、按鍵對應、準心、第一人稱控制、手、R13 範圍檢查；M1b：IPlayerRig（桌面和 VR 玩家共用的接口）
      │  │  ├─ Interactables\           吊環／扶桿、可撿起的物品、按鈕、座位
      │  │  ├─ Characters\              M2：定義檔、載入器、CharacterActor（總入口）、Body（站／坐）、
      │  │  │                           Face（表情）、Blink（眨眼）、Gaze（視線）、授權讀取、CharacterPresence
      │  │  ├─ Locations\               車廂（M2.5）：TrainCarSpec 尺寸與配置、TrainCarBuilder 零件、CarMaterials 材質與貼圖、CarLighting 燈光與後製
      │  │  ├─ Dialogue\                M4：DialogueHost（Yarn）、DialogueBridge（腳本能做的事）、DialogueView（對話框）、HomeboundYarnActions
      │  │  ├─ Events\                  M4：EventRunner、EventScript、E1DroppedBadge、E2GiveUpSeat；M5：DialogueEvent（只有對話的事件）、E10PlatformMeet、E4OvertimeMeet、E8ExchangeContacts
      │  │  ├─ Content\                 M4：ContentLibrary、ConsentRequestAsset、EventAsset
      │  │  ├─ DebugTools\              除錯面板（F1；F2 表情、F3 坐下／站起、F4 E1、F5 心情、F6 讓座；M5：F7 乘客、F8 換地點、F9 通勤、F11 關係事件）
      │  │  └─ Save\JsonSaveSerializer.cs
      │  ├─ Scripts\Editor\             Homebound.Editor（M2）：R1 驗證器（進 Play Mode 前、打包前）、
      │  │                              Quaternius 匯入設定、角色 Animator 建立器（選單 Homebound → 重建角色 Animator）
      │  ├─ Scripts\VR\                 M1b：VR 組件 Homebound.VR（VR 玩家、手把、移動、頭盔裡的對話框、手腕面板、XR 的開關）
      │  └─ Tests\EditMode\、Tests\PlayMode\（M1b：PlayMode\VR\ 是 VR 的測試，用假的 XR，不會開 SteamVR）
      ├─ ThirdParty\Quaternius\UniversalAnimationLibrary\  UAL1_Standard.fbx、License.txt（CC0）
      ├─ StreamingAssets\Characters\    女主角模型放這裡，檔名 Heroine.vrm（不進版本控制）
      ├─ XR\、XRI\                      M1b：XR Plug-in Management、OpenXR、XRI 的設定檔（套件產生）
      ├─ Samples\                       M1b：XRI 3.7.0 的範例（Starter Assets、XR Interaction Simulator，約 44 MB）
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
| Editor | 開著：一般編輯模式、Boot 場景，auto-tick 開啟。Editor 自己的 log 在 `Homebound/Logs/Editor.log` |
| 螢幕 | 3840×2160、240 Hz，Windows 縮放 175%（`Screen.dpi` = 168） |
| 畫質（2026-12-06） | PC 畫質等級（`PC_RPAsset`）：MSAA 從關閉改成 4x，算繪倍率 1.0；M2.5 打開「即時反射探針」（`QualitySettings`，只有 PC 等級）。Game 視窗的「Low Resolution Aspect Ratios」已關閉：原本只畫 1259×598 再放大 1.75 倍，現在直接畫 2203×1046。OnGUI 的文字依 DPI 放大（`UiScale`），大小和以前一樣 |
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

### 5.2 M0–M1a 查證（2026-12-05）

- `Vrm10Importer` 在執行中載入時，會建立人形 Avatar 並加上 `Animator`（套件原始碼 `Runtime/IO/Vrm10Importer.cs` 第 172–175 行）→ 可以套用人形動畫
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

### 5.3 M2 查證（2026-12-06）

UniVRM（讀過套件原始碼，並在 Play Mode 實測）：
- **控制骨架與鏡像問題**：預設的 `ControlRigGenerationOption.Generate` 會把根節點 Animator 的 Avatar 換成「控制骨架」的 Avatar（`Vrm10RuntimeControlRig.cs` 第 41–47 行），每幀再把旋轉和髖關節位置搬到模型的骨頭（`Process()` 第 57–61 行）。控制骨架在 `Vrm10Instance.Start()` 才建立（`Vrm10Instance.cs` 第 193、204 行），並記下當時每根骨頭的世界旋轉（`Vrm10ControlBone.cs` 第 64–65 行）。M1a 的載入器在那之前就把模型轉了 180 度，結果動畫整個鏡像（背對玩家、手舉過頭、腳交叉）。修法：載入後先存取 `instance.Runtime`，再移動和旋轉。
- `Animator.GetBoneTransform` 在換成控制骨架之後，回傳的是控制骨架的骨頭；要讀模型本身的骨頭，用 `UniHumanoid.Humanoid.GetBoneTransform`（assembly 名稱是 `UniHumanoid`，不是 `UniGLTF`）。
- **VRM 0.x 授權**：`MigrationVrmMeta` 對 `licenseName` 沒有處理（原始碼寫著 TODO），轉換後的「修改」一律是「禁止」、「再配布」一律是「不可」。所以 0.x 模型要讀轉換前的 meta：`vrmMetaInformationCallback(Texture2D thumbnail, Meta vrm10Meta, Vrm0Meta vrm0Meta)`，0.x 檔只給 `vrm0Meta`，1.0 檔只給 `vrm10Meta`。縮圖由載入器的 TextureFactory 管理，會跟著模型一起釋放。
- 表情：`Vrm10RuntimeExpression.SetWeight` 對模型沒有的表情直接忽略，`GetWeight` 回傳 0。女主角模型有 happy、angry、sad、relaxed、surprised、blink、neutral 等 18 個表情。
- 眼睛看目標：`Vrm10Instance.LookAtTargetType = SpecifiedTransform`（值 0；`ToString()` 會顯示舊名稱 `CalcYawPitchToGaze`）＋`LookAtTarget`。
- 執行時期的 awaiter 用一個 `DontDestroyOnLoad` 的隱藏物件（`UniGLTF UnityThreadScheduler`）推進下一幀。

Unity：
- **場景載入會清掉沒人引用的資源**：用 `Resources.Load` 拿到的定義檔只存在背景工作的區域變數裡時，PlayMode 測試用 `LoadSceneMode.Single` 載入 Boot 後，Unity 清理未使用的資源，把它銷毀了（`MissingReferenceException`）。手動進 Play Mode 不會重新載入場景，所以沒遇到。修法：由 Boot 場景的 `GameRoot` 用序列化欄位直接引用定義檔；`CharacterActor` 也用序列化欄位保存。
- 不等待的 async 工作（`_ = SpawnAsync(...)`）裡面的例外不會出現在 Console；`CharacterLoader` 現在會自己記錄例外並改放膠囊佔位。
- Quaternius 的 FBX：片段名稱是 `Armature|Idle_Loop` 這種格式；匯入設定把它清成 `Idle_Loop`。人形 Avatar 有效。片段設定要在 `OnPreprocessAnimation` 做（`defaultClipAnimations` 那時才有值）。根節點位移烘進姿勢（Based Upon: Original）時，坐姿的髖關節會比根節點低、往後 0.24 公尺。
- 坐姿的腿用 `OnAnimatorIK` 的腳部目標加膝蓋提示點收攏；同一個物件上多個元件都可以實作 `OnAnimatorIK`（視線和坐姿各一個）。
- `Animator.Play` 後呼叫 `Animator.Update(0)` 可以立刻取樣一個姿勢（用來量坐姿的髖關節位置）。

### 5.4 工具小提醒

- Git Bash 會把 `/GameRoot` 這類以 `/` 開頭的參數轉成 Windows 路徑；呼叫 unity CLI 前先 `export MSYS_NO_PATHCONV=1`
- `git rm` 對已經 stage 成「搬移」的檔案會拒絕刪除，要加 `-f`
- 等編譯或等測試：不要在前景 sleep，改在背景執行輪詢 `script recompile_status` 或 `test status` 的腳本
- Python 用 `-I`（隔離模式）時會忽略 `PYTHONIOENCODING`；要在 cp950 主控台印出非 ASCII 字元，改加 `-X utf8`
- WMI 回報的顯示卡記憶體（`AdapterRAM`）是 32 位元欄位，會溢位，不要拿來判斷 VRAM
- **截圖用 `capture game_view --source camera`**：在背景用攝影機算圖，不會把 Editor 視窗拉到最前面。預設的 `--source screen` 會讓視窗跳出來（使用者 2026-12-06 反映 Editor 一直跳出來，原因就是這個）。進出 Play Mode、跑 PlayMode 測試也可能讓視窗跳一下
- `test run --mode editor --format json` 的輸出是每行一筆 JSON（不是一整個 JSON）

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
unity command capture game_view --source camera --project-path $p --output-path <png>
unity command script run --file AgentScripts/X.cs --entry 類別.方法 --args '[...]' --project-path $p
unity command script eval "Homebound.Editor.CharacterAnimatorBuilder.Build(); return 1;" --project-path $p   # 重建角色 Animator
```

## 7. git 狀態

- 目前分支：`homebound/m0-m3`。沒有 remote。
- M5 第一批是在 4 份「專案副本」（git worktree）裡做的。副本都在 `E:\Dev\hb\`，各自是一個分支，沒有任何 commit：
  - `m5`：整合用，分支 `homebound/m5`。
  - `platform`、`street`、`apartment`：三個幫手用，分支 `homebound/m5-*`。
- 2026-12-06 中午已合併進主專案（工作目錄，尚未 commit）；三個幫手的副本和分支已刪除。commit 之後，整合用的 `E:\Dev\hb\m5` 和分支 `homebound/m5` 也已刪除。
- **還沒 commit 的**：沒有。你放在 `docs/` 的字幕檔一直沒有一起 commit。
- **VR 基底**：幫手在副本 `E:\Dev\hb\vr`（分支 `homebound/vr`）裡做，合併、commit 之後，副本和分支都已刪除。

| Commit | 分支 | 內容 |
|---|---|---|
| （F12 這一次） | `homebound/m0-m3` | VR 改用 F12 切換桌面／VR（拿掉 20 秒自動退回）、VR 時她不在場、預設暗角、測試；這一輪的文件。2026-12-06 你同意後 commit |
| `8dca846` | `homebound/m0-m3` | 你的決定：不限一趟車的事件數、同一天又問算白目（R10 改寫）、可以坐她旁邊（U16）、測試。2026-12-06 你同意後 commit（文件在下一個 commit） |
| `657418a` | `homebound/m0-m3` | M1b 第一步：VR 基底（OpenXR、XRI、VR 玩家、退回桌面），以及第三批與 VR 的文件。2026-12-06 你同意後 commit |
| `b0dadbf` | `homebound/m0-m3` | M5 第三批：關係的階梯（月台巧遇、E4、E8；E1 改成看機率）、測試。2026-12-06 你同意後 commit（文件在下一個 commit） |
| `43db90e` | `homebound/m0-m3` | M5 第二批：通勤的一天（選班次、月台、搭乘、下車、回家、存檔、隔天）、測試、文件。2026-12-06 你同意後 commit |
| `d748adc` | `homebound/m0-m3` | M5 第一批：地點規格、6 個新地點、背景乘客、換地點、測試、文件。2026-12-06 你同意後 commit |
| `f247d36` | `homebound/m0-m3` | M4 對話與互動：Yarn Spinner、對話橋接、U11、對話框、E1、E2 後半段、內容定義檔、測試、文件 |
| `ca1cc6d` | `homebound/m0-m3` | M2.5 試玩回饋：3D 窗外街景、眼睛高度 1.5 m、女性小型托特包、端莊模式改看大腿角度、臉部穿模修正、測試、文件 |
| `ca3b3b6` | `homebound/m0-m3` | M2.5 車廂外觀 v1：車廂配置與建造器、材質與燈光、可走範圍、範圍形狀修正、通勤包、測試、文件 |
| `99ddf7a`、`8c4f410` | `homebound/m0-m3` | 畫質：MSAA 4x、OnGUI 依 DPI 放大 |
| `31cc992` | `homebound/m0-m3` | M2 角色工作鏈：程式、測試、Quaternius 動畫（約 23.8 MB）、Animator、女主角定義檔、Boot 場景引用、文件 |
| `11cde5b` | `homebound/m0-m3` | M1a 桌面互動骨架與測試；模型檔加入 `.gitignore` |
| `db450e5` | `homebound/m0-m3` | 文件：里程碑改為桌面先行、VRM 取得指南 |
| `2535e04` | `homebound/m0-m3` | M3 規則核心與測試；寫入確認過的規則數值 |
| `214d655` | `homebound/m0-m3` | M0 改名、移除舊機制與樣例模型、新的組件結構、Boot 場景 |
| `73debd6` | `master` | 舊題材 Phase 3（`master` 目前停在這裡） |

- 要把這些 commit 併回 `master`：`git switch master`，再 `git merge --ff-only homebound/m0-m3`。
- 模型檔不進版本控制（`.gitignore`）：repo 根目錄的 `模型/`（約 150 MB，含 R18 變體），以及 `StreamingAssets/Characters/` 裡的 `.vrm` 和它們的 `.meta`。從 git 重新取出專案時，要自己把女主角模型放回去，否則會顯示膠囊佔位，需要模型的 14 個 PlayMode 測試會標成「未執行」（Inconclusive，2026-12-06 實測）。
- Quaternius 的動畫是 CC0，會進版本控制，所以重新取出專案不用再下載。

## 8. 已知事項

1. 女主角目前只有站著和坐著兩種狀態；走路、轉身、下車還沒做（M5）。F3 讓她坐下、E2 讓座時，她會瞬間移到座位前方再播坐下動畫（沒有走過去）。E1 結束後她還站在原地（還沒有到站、下車）。
2. 遊戲內時鐘固定在第 0 天 18:40，M5 才開始走。
3. 車廂邊界還假設車廂在原點，M5 改成地點場景時處理。
4. 玩家沒有碰撞體：可以穿過扶桿和長椅，只有牆邊和角色範圍會擋住。
5. 遞東西給她：只有進行中的事件在等那樣東西時她才會收（M4 只有 E1 的員工證）；其他時候準心下方會說「女主角現在不需要這個」。提示上她叫「女主角」（定義檔的顯示名稱），對話裡叫「她」，名字還沒定。
6. 桌面拿著東西時，手前面有東西就會往鏡頭收回（M4，§6 U10，有測試）。站在她範圍邊界面對她時，手在畫面右下方本來就碰不到她（量過）；VR 的手在 M1b 另外處理。
7. R1 的三道關卡都呼叫同一個檢查（`CharacterDefinition.Validate`），檢查本身和「生成前擋下」都有自動測試。「進 Play Mode 前取消」2026-12-06 手動實測過，但沒有自動測試（它會擋住測試自己進 Play Mode）；「打包前讓打包失敗」還沒驗證（專案還沒有打包流程，M7）。
8. VRM 載入快取延到 M5（DESIGN.md §5）。
9. Quaternius 的其他片段（例如聊天動作）還沒逐一做 R16 的截圖檢查；用到之前要先檢查（DESIGN.md §6 U12）。
10. Console 的歷史紀錄裡會看到測試故意觸發的 R1 錯誤和授權警告；測試有攔截並驗證它們，不是實際問題。
11. `AliciaSolid.vrm` 已從工作目錄移除，但還留在舊 commit 的歷史裡。
12. 車廂（M2.5）還是程式用方塊、圓柱拼出來的：沒有曲面車壁、廣告、車門開關、行車晃動和聲音；窗外街景會一直以約 65 km/h 移動，還不會到站停車（M5 的列車模擬）；沒有乘客（M5）。光照是即時燈，沒有烘焙（M5 改成地點場景時可以烘焙）。車窗不反射車內（真實的夜車會像半面鏡子，但會讓窗外看不清楚）。
13. 關掉 Game 視窗的低解析度後，滑鼠轉視角的速度可能和以前不同；手感測試時如果太快或太慢，調 `DesktopInput` 的 `LookSensitivity`（目前 0.12）。
14. 她只有坐著時才拿著通勤包（大腿抬到 60 度以上才出現在大腿上）；坐下、站起的途中，包包會直接出現、消失；站著時拿包的動作之後再做。端莊模式的深色布料是簡化做法：坐下、站起的途中（各約 0.2 秒），從側面或正上方看會從裙子邊緣露出一小角，但顏色和裙子幾乎一樣深，截圖上看不出來。換成裙長不同的模型時，要重新逐幀截圖檢查，可以調 `CharacterBody.ModestyThighAngle`（DESIGN.md §5 M2.5）。
15. 車廂材質在執行時用程式建立，打包前要處理 shader 變體（DESIGN.md §6 U14）。
16. （2026-12-06 改）她旁邊的座位可以坐（你決定開放，DESIGN.md §6 U16）。她只在加班、末班車上坐著（比較空）；準時下班的尖峰她站著，這時就沒有「她旁邊的座位」。從她旁邊往下看的 R16 檢查做過了（看不到裙子裡面）。
17. 如果你站在她正前方，按 F3 讓她站起來，她會站到離你很近的位置（她站起來時不會檢查你在哪裡）。你往後退就能離開，不會卡住；正式的「她起身、要你讓路」之後跟走路動作一起做（M5）。
18. 對話框是用 IMGUI 畫的暫時樣式（直接用系統字型顯示中文）。截圖要用 Game 視窗的實際大小（現在是 3840×1825），預設的 1280×720 只截得到左上角的 UI。
19. 對話腳本用的函式（例如 `can_ask`）要先有宣告檔才能匯入：`ProjectSettings/Packages/dev.yarnspinner/Homebound.Runtime.generated.ysls.json`，由程式編譯時自動產生，會進版本控制。如果新增或改名函式後匯入 .yarn 出現「no declaration found」，在 Unity 裡對 `Homebound.yarnproject` 按右鍵 → Reimport。
20. 對話中按 Esc 會解除游標鎖定，畫面中間會提示「點一下遊戲畫面開始操作」；點一下就能繼續用 E 和數字鍵。
21. 同一時間只有一個事件：按 F4 開始 E1 之後要先把員工證還她（或重新進 Play Mode），F6 才開得了；E2 同一天只會發生一次，想再試一次要重新進 Play Mode。
22. E1 的員工證她一收下就收進包包（不掛在手上，避免插進裙子）。
23. （M5）乘客外觀是暫時的：Quaternius 人偶分區上色，加上頭髮和襯衫領子，臉沒有五官，近看像假人。你選了 B（Quaternius Universal Base Characters），等你下載後換掉（§9）。
24. （M5）乘客只會坐和站，還沒有上下車、滑手機、打瞌睡、握吊環的手勢；站著的乘客手垂在身側。
25. （M5）「有空位」時，街道只有 3 個路人位置、月台 14 個，按比例算出來，街道上可能一個人都沒有；擁擠時才會出現。正式的人數會依地點和時段調（DESIGN.md §6 U18）。
26. （M5）F8 換地點和各地點的預覽場景：到 Private 地點（他的住處、受困電梯、機廠車廂）時她一律不在場，也不會發出「Private、兩人在場」的訊號。和她一起進 Private 地點，必須是事件在她明確同意之後的結果（R4、R17），之後做通勤循環時再接上（PlayMode 測試確認過）。
27. （M5）月台、街道、公寓的材質都在執行時建立，打包前要處理 shader 變體（DESIGN.md §6 U19）。
28. （M5）沒有模型時的佔位膠囊改成寬 0.4、高 1.6 公尺，根物件在腳底（原本 1 公尺寬、2 公尺高，在電梯裡會插進牆）。
29. （M5）背景 Unity 的副作用（2026-12-06）：
    - 第一個背景 Unity 是複製你專案的快取資料夾開的。那時它照快取裡記的程序編號，關掉了你 Unity 的「編譯輔助程式」（IL Post Processing runner）。你的 Unity 下次編譯時會自己重開一個，Unity 本身沒有受影響。之後複製快取時已排除這類檔案。
    - 兩個幫手共用了一個截圖腳本，有一個幫手因此對另一個幫手的 Unity 下過幾次「移動玩家」的指令。最後的截圖都是在那之後拍的，不受影響；腳本已經各自分開。
30. （M5 第二批）通勤的一天怎麼玩：打開 `Assets/Homebound/Scenes/Commute.unity` 按 Play。
    - 數字鍵選班次；第一次如果有存檔，第一個選項是「繼續上次的進度」。
    - 出入口（上車、下車、出站、回家、睡覺）是看不見的方塊，準心對到時會提示「[E] 按 上車」。電梯裡按 5 樓按鈕。
    - F9 跳到下一步。Boot 場景維持原本的沙盒模式（測試和預覽用），在 Boot 裡按 F9 也能開始通勤。
31. （M5 第二批）月台沒有電車進站的畫面（列車外觀還沒做），時間到了就出現「上車」；車門不會開關；她不會走路，下車後直接不在場（各自回家）；乘客不會上下車。
32. （M5）E1 改成看機率（你 2026-12-06 決定）：每兩站之間擲一次，每次 0.058。她和你搭同一班時，一趟大約 30%；加班的班次約 27%，因為 E4 先擲。整份存檔只發生一次。
33. （M5 第二批）存檔在 `%USERPROFILE%\AppData\LocalLow\<公司名>\Homebound\save_slot1.json`（Unity 的 persistentDataPath），一天結束時存；按 Play 不會自動讀檔。
34. （M5）新遊戲的第 0 天（星期一），她搭選項 1（18:40）。選這班的話，到月台約一秒後就會開始月台巧遇（可以打招呼）。第一次 E1 在第 1 天（星期二）選 18:55，從第 3 站開出之後（上車後約 40 秒）；擁擠的車廂裡一樣撿得到、還得了（有測試）。
35. （M5 第三批已修正）通勤中（月台、車上），F4、F6、F11 用的是出發那天和班次的時段，末班車過了午夜也一樣。F7（乘客人數）還是用時鐘的日期，只影響乘客怎麼排。
36. （M5 第三批）怎麼試關係的階梯：
    - 打開通勤場景，選她搭的那班車。除錯面板上會顯示「她搭同一班」或「她不在這班」；新遊戲第 0 天是 18:40。
    - 月台上約一半機會自動遇到她。想直接試，按 F11（開始這裡能發生的關係事件）。Boot 場景（沙盒）也可以：先用 F8 換到月台，再按 F11。
    - F5 換她的心情：累或壓力大時她會婉拒（「現在不要」），好好接受信任會增加。
    - 往上走：打招呼 → 點頭之交；另一天聊開 → 聊得來；熟悉度 10、好感 6 以上時，在車上按 F11 是交換聯絡方式（E8）→ 朋友。
    - 同一個事件一天只發生一次，E8 被婉拒要隔兩天。想重來，重新進 Play Mode。
37. （M5 第三批，2026-12-06 改）一趟車可以接連發生好幾個事件（你決定先不限制），每個事件照自己的冷卻：E1 整份存檔一次、月台巧遇和 E4 一天一次、E8 隔兩天。所以一天最多四段自動對話（月台巧遇、E8、E4、E1），實際上很少同時出現。
38. （M5 第三批）三個新事件只有對話：她不會走過來，也不會轉身面向你。你離她很遠時，對話照樣開始。走路和轉身要等新的動作片段先過 R16 的逐幀檢查（DESIGN.md §6 U12）。
39. （M5 第三批）還沒做：E4 階段 ≥ 4 的「一起在某站下車」、交換聯絡方式之後的手機訊息。
40. （VR 基底）怎麼戴頭盔試：見 DESIGN.md §5 M1b「基底」。簡單說：
    - 啟動 SteamVR，用 Steam Link 連上 Steam Frame。
    - 開 `Assets/Homebound/Scenes/VR.unity` 按 Play。
    - 左搖桿移動、右搖桿轉向、握把抓、扳機按或選、A／X 站起來、左手 B／Y 開關手腕面板。
    - 手腕面板會顯示手把被當成哪一種（U1）、更新率和解析度（U4）。
    - 第一次開專案時，如果 Console 說 OpenXR 要重新啟動 Unity，就重開一次。
    - 也可以在通勤場景按 F12 直接切到 VR（§8 第 45 項）；VR 時她不在場。
41. （VR 基底）合併時修的按鍵問題：VR 手把原本用「這一幀剛按下」判斷按鍵。在有視窗的 Unity 裡按鍵會全部漏掉，因為 XR 手把在畫面繪製前也會更新，按下如果剛好在那時處理，下一幀就看不到。幫手的背景 Unity 沒有視窗、不繪製，所以它那邊測試會過。改成每一幀比對「現在有沒有按著」。戴頭盔時如果還覺得按鍵偶爾沒反應，告訴我。
42. （VR 基底）VR 場景還沒有她：E1、E2 在 VR 還不能測。要先做 R13 的個人空間反應（手伸進她的範圍時退開、信任下降）和蹲低視角的 R16 檢查。
43. （VR 基底）專案多了 XRI 的兩個範例，共約 44 MB（`Assets/Samples/`）：移動時的暗角和沒有頭盔時的模擬器。VR 場景直接引用它們，所以要進版本控制。其中 32 MB 是模擬器的手部追蹤錄影，我們沒用到，但刪掉可能弄斷模擬器的引用，所以先保留。
44. （VR 基底）「沒有頭盔時用鍵盤滑鼠模擬」只確認建得起來：幫手的背景 Unity 裡，模擬的頭盔一直沒有追蹤，操作沒驗證。
45. （2026-12-06 改）**F12 切換桌面／VR**，任何場景都可以按；`VR.unity` 一開機就是 VR。
    - 桌面 → VR：事件中、坐著、拿著東西、換地點中不行，畫面上會說原因；XR 啟動不了就留在桌面。
    - VR → 桌面：只有換地點中不行。頭盔 10 秒還沒有畫面時會提醒你按 F12，不會自己切。
    - VR 時她不在場（R13、R16 的 VR 處理還沒做），換回桌面她就回來。
    - F12 的兩個注意：Visual Studio 這類原生除錯器掛在 Unity 上時，Windows 會把 F12 當成「中斷」；從 Steam 啟動打包好的遊戲時，F12 是 Steam 的截圖鍵。要換按鍵只改 `GameRoot.PlayerModeToggleKey`。
    - 同一次 Play 裡來回切換（關掉 XR 再重新啟動）只在假的 XR 上測過，真的頭盔還沒試。

## 9. 待你決定（2026-12-06 下午整理）

**這一輪（E1 機率、M5 第三批、VR 基底）**

13. ~~要不要 commit~~：✅ 2026-12-06 你同意，分兩次 commit（`b0dadbf`、`657418a`）。原本的問題：E1 改成機率、關係的階梯、VR 基底（含約 44 MB 的 XRI 範例，§8 第 43 項）。可以一起 commit，也可以分兩次（關係的階梯一次、VR 一次）。你放在 `docs/` 的字幕檔不會一起 commit。
14. ✅ 你說先照我的規劃。**關係階梯的數字都是我先訂的，之後可以改**：
    - 月台巧遇：她搭同一班時每天擲一次，50%。
    - E4 加班巧遇：加班的班次，每兩站之間 15%。
    - E8 交換聯絡方式：聊得來、熟悉度 ≥ 10、好感 ≥ 6，每兩站之間 12%；被婉拒隔兩天才會再出現。
    - 聊開來（`talk`）：她累或壓力大時說「現在不要」。交換聯絡方式：好感 ≥ 6，她壓力大時說「現在不要」。
    - 都在 `Content/Events/`、`Content/ConsentRequests/` 的資料檔。
15. ✅ 你說可以，不用改回「只有加班巧遇才能聊開」。**「聊得來」也可以在月台發生**：DESIGN.md §2.7 原本寫 E4「階段 0–1：點頭」。我改成月台巧遇和 E4 都可以第一次聊開，這樣只搭準時班次也走得到下一階。要不要改回「只有加班巧遇才能聊開」？那樣比較有「摸清她的行程」的感覺，但沒搭過加班車的玩家會停在點頭之交。
16. ✅ 你說先不用限制，除非事件的流程邏輯難以掌控或收束：拿掉「一趟車最多一個自動事件」，改成「每個事件照自己的冷卻」，用測試確認一趟車接連發生好幾個事件時流程照樣收得掉（做的過程見 §8）。
17. ⏳ 你說之後再說。**三個新事件的台詞**：都是草稿，可以全部改寫：`Assets/Homebound/Dialogue/` 的 `E10_PlatformMeet.yarn`、`E4_OvertimeMeet.yarn`、`E8_ExchangeContacts.yarn`。
18. ✅ 你決定：第一次被拒絕、好好接受可以加信任；同一天又問一次、又被拒絕，算「白目」，反而扣分（R10 改寫，DESIGN.md §1.2）。原本的問題：**拒絕之後好好接受，信任會增加（R10）**：現在「打招呼」「聊開來」可以在不同天重複問，所以她累或壓力大的日子，每問一次被拒絕、你好好接受，信任就 +3；加班那天最多兩次（月台巧遇、E4）。要不要限制，例如同一天只加一次？
19. ✅ 你說大部分沒有意見，但 VR 模式應該用快捷鍵切換，不要設「幾秒沒有畫面就退回」的門檻：改成按鍵切換桌面／VR。**VR 的操作方式**（幫手先決定，你戴頭盔試過之後可以改）：
    - 只有「東西」可以指著抓；吊環、扶桿要真的伸手。指尖戳只對按鈕有效，出入口要用扳機。
    - 移動每秒 1.2 公尺（桌面 1.6）；坐著、對話中、換地點中不能移動。坐下時頭盔移到座位上方，但高度不變，你要自己坐下。
    - 對話框在前方 1 公尺、比眼睛低一點，頭轉超過 28 度才跟過來。
    - ~~啟動 20 秒都沒有畫面、也沒有追蹤就退回桌面~~ → 改成 F12 切換（§8 第 45 項）。

20. ✅ 你 2026-12-06 提出：車上要可以選擇坐在她旁邊（U16 改成開放）。那個情境有什麼互動，之後再規劃。

**上一輪（M5 第一批、第二批）**

1. ~~要不要 commit M5 第一批~~：✅ 2026-12-06 你同意，已 commit（§7）。你放在 `docs/` 的字幕檔沒有一起 commit。
2. **乘客外觀走 B**（你 2026-12-06 決定）：請把 Quaternius **Universal Base Characters** 免費版的壓縮檔放到 `E:\Dev\downloads\quaternius-ubc\`（官方頁面：https://quaternius.com/packs/universalbasecharacters.html）。我會：
   - 先讀授權檔，確認是 CC0。
   - 排除 Teen 體型（R3）。
   - 照現在的方法上衣服的顏色，截圖給你看。
3. **乘客人數**：開機先固定「有空位」，F7 可以換。正式的「尖峰擁擠、加班有空位、末班車人很少」等時鐘開始走再接上（DESIGN.md §6 U18）。
4. **新地點的寫實度**：請看截圖。各地點的截圖都在 `C:\Users\jimmy\AppData\Local\Temp\claude\s\041149383180\scratchpad\shots\m5\` 底下：
   - 月台 `platform\final_*.png`（12 張）
   - 街道 `street\final_*.png`（9 張）
   - 公寓 `apartment\room_*.png`、`elev_*.png`、`elev_stuck_*.png`
   - 車廂乘客 `crowd_*.png`、機廠車廂 `depot_*.png`
5. **幫手們先自己決定、你可以改的地方**：
   - **月台**：可走 80 公尺（4 節車廂的長度，改 `OpenCarCount` 就能加長）。可走範圍離邊緣 0.6 公尺，所以可以踩上警示磚走到車門前。完全沒有站名文字。
   - **街道**：可走約 77 公尺（走完約 48 秒）。便利商店只有外觀、不能進去。遠處的房子是剪影。
   - **公寓電梯**：1.40 × 1.35 公尺，其實是 11 人級。真正的 9 人級約 1.40 × 1.10，改一個數字就好。沒有鏡子、沒有監視器（R18）。
   - **他的住處**：5 樓的 1K；書桌的椅子朝向房間，這樣站起來不會撞到桌子。
   - **機廠車廂**：偏暗，是夜間機廠的氣氛，可以再調亮。
6. **「同步搭場景」的成本**，給你以後判斷要不要再這樣做：
   - 3 個幫手各做了 75～85 分鐘，加上評估影片的幫手，一共用了約 230 萬 tokens。
   - 做的期間，4 個背景 Unity 一起用掉大約 14 GB 記憶體、約一半的 CPU（你截圖時 4 個加起來約 48%）。它們都設成「低於正常」的優先權，你自己的 Unity 會先拿到 CPU。現在只剩我整合用的那一個，跑完主專案的測試後就關掉。

7a. ~~要不要 commit M5 第二批~~：✅ 2026-12-06 你同意，已 commit。
7b. **通勤的數字都是我先訂的，可以改**（2026-12-06 你說先這樣）：
   - 班次：準時下班 18:40／18:55／19:10、加班 21:15／22:00、末班 23:48。全程 15 分鐘，7 站，站名還沒定。
   - 她的習慣：星期三幾乎都準時下班，星期五比較常搭末班車，週末不搭。
   - 節奏：遊戲 1 分鐘＝現實 4 秒，每站停 6 秒。
   - 人數：準時下班擁擠、加班有空位、末班車人很少。
   - 隔天從 17:30 開始；她每天的心情：普通 4、開心 2、累 3、壓力大 2（權重）。
   - 都在 `Content/Transit/` 的兩個資料檔和 `CommuteLoop` 的常數。
7c. ~~E1 的機率是 1~~：✅ 你 2026-12-06 決定「看機率」，已改成每兩站之間 0.058（同車一趟約 30%，§8 第 32 項）。

**M4 留下、還沒決定的**

7. **U11 的做法（R6）**：每個同意請求至少要有一個她會說「現在不要」的心情，而且不能每種心情都拒絕。想放寬成「門檻或心情擇一」，只要改 `ConsentRequestDefinition.Validate` 一處。
8. **E1、E2 的台詞**：都是草稿（`Assets/Homebound/Dialogue/` 的 `.yarn`），可以全部改寫。
9. **讓座**：
   - 怎麼開口：暫時用 F6。
   - 「只在她累時觸發」會讓「不要」那條路走不到（R6），要不要讓她有時也婉拒？
   - 熟悉度和好感要不要改成「她真的坐下才加」？
10. **她的名字**：還沒定。
11. **M2.5 的寫實度**：還沒確認。覺得可以就告訴我，我把 M2.5 標成完成。
12. **上排數字鍵**：選對話選項時，上排的 1、2 有沒有選到？
