# 附錄 D：動畫風世界的做法與可用素材（網路調查，2026-12-11 第二輪）

這份是第二輪的網路調查整理，對應報告第 3.5 節。調查由我派出的兩個搜尋工作完成，內容是透過抓取工具讀到的摘要。**對外引用之前請再核對原文。**每一項後面是來源名稱；標「推論」的是調查者或我的判斷，不是來源說的。

沒有花任何錢、沒有註冊任何服務、沒有下載任何素材。價格是調查當天頁面上看到的，會變。

---

## D.1 三款參考作品的世界是怎麼畫的

### 原神（Unity）

- 整體的調性是「以 PBR 為基礎的風格化渲染」；每種材質各自改過光照的算法。
  來源：miHoYo 技術總監在 Unity Japan 的演講投影片「『原神』におけるコンソールプラットフォーム開発」（docswell）
- 陰影：8 層的串接陰影，半影的地方用柔化。環境遮蔽：HBAO 加上 AO 體積、膠囊 AO。
  來源：同上
- 沒有光照貼圖。反射探針存一份小的 G-buffer，執行時重新打光；環境光是從這些探針算出來的球諧，室內和室外分開。
  來源：同上
- 螢幕空間反射在 PS4 Pro 上大約 1.5 毫秒；水面的反射是另一套做法，投影片沒有說明細節。
  來源：同上
- 色調曲線合併進最後的調色 LUT 裡。
  來源：同上
- 角色和場景分開算；樹的高光特別調過、樹有最低亮度；草一個模型只有一個顏色；雲是美術畫的剪影加漸層圖、主光圖、邊緣光圖。
  來源：Famitsu 對 GDC 2021 演講的報導（famitsu.com/news/202107/23228135.html）
- 非官方的畫面分析：岩石、建築、地形是一般的著色（法線加高光貼圖），角色才是卡通著色；天空球是程式算的、雲是幾層貼圖；天空的結果拿去給水面反射和霧用；螢幕空間反射看起來只用在水面；遠處的樹是貼圖片。
  來源：Habr「Unity Rendering Breakdown, Part 2: Genshin Impact」（非官方，用抓幀工具分析）

### 鳴潮（Unreal Engine 4.26）

- 延遲渲染、螢幕空間反射、GTAO；角色有獨立的打光流程。
- 不用物理的大氣，改用風格化的晝夜系統；不用體積雲，改用「2D 轉 3D」的天空盒。
- 自訂的 LUT 調色：濾鏡感強、對比銳利。假的體積霧。
- 樹：近處 3D、中距離貼圖片、遠處 imposter。
  來源：Epic 的開發者訪談「Exploring the post-apocalyptic charm of ASG open worlds in Wuthering Waves」

### 絕區零

- 沒有找到場景渲染的一手資料。

### 藍色協議（Blue Protocol，風格相近，資料最完整）

- 建築：模型做仔細、貼圖的細節減少、強調邊緣、手繪的顏色不均勻；共用的 Substance 材質；遠處套濾鏡；影子的顏色隨距離變；太陽的光束。
- 草：越遠細節越少；用捲動的高光表現風。
  來源：CEDEC 2020 的演講報導（CGWORLD、GAME Watch）

### 動畫美術的一般原則

- 「減法比加法好」；影子用飽和的藍；暖色和冷色大約 7:3 到 8:2。
  來源：80.lv 的動畫美術分析文章
- 吉卜力風的房子：可重複的材質、三平面投影。
  來源：80.lv 的案例文章

---

## D.2 Unity URP 能做什麼、不能做什麼

| 項目 | 6000.6（專案現在的版本） | 6000.7 | 來源 |
|---|---|---|---|
| 螢幕空間反射（SSR） | 沒有 | 有（Renderer Feature 加 Volume override）。畫面外的東西退回 cubemap；透明物件當成不透明；自己寫的著色器要有 DepthNormals pass 和 `_SCREEN_SPACE_REFLECTION` 關鍵字。XR、Forward+ 的支援文件沒寫 | Unity 文件的 URP 功能比較表（6000.6、6000.7） |
| 平面反射 | 沒有內建 | 沒有內建 | 同上。要自己寫（Boat Attack 的 `PlanarReflections.cs` 是參考，沒有 XR 的程式）。VR 裡等於每隻眼睛多畫一次場景 |
| 水的系統 | 沒有 | 沒有 | 同上 |
| 色調映射 | None、Neutral、ACES，另有 Color Lookup（LUT）override | 同左 | Unity 文件 |
| 即時的間接光 | 沒有（APV 要烘焙，執行時才建出來的幾何用不了：這句是推論） | Surface Cache GI：不用烘焙、幾何變了會跟著變。要 compute shader、要關掉 Static Batching。XR 的支援文件沒寫 | Unity 文件、Unity 論壇的 Surface Cache GI 預覽貼文 |

**6000.7 的狀態**：我 12/11 搜尋到的是 6000.7 的 beta 版本頁面（b1 到 b7），沒有找到正式版的頁面。來源：unity.com 的 releases 頁面（搜尋結果）。

其他：

- Unity 的部落格說，方盒投影的反射探針是最便宜的反射做法。
- Khronos 的 PBR Neutral 色調映射會保留底色，GLSL 大約 13 行。來源：Khronos 的規格頁面
- ZLZ Anime Shader 的文件說它自己做了一條「Anime Curve」；Neutral「比較柔、稍微洗白」；ACES 會把高光推向白色。來源：該著色器的文件
- UniVRM 的文件沒有提到色調映射。
- Shader Graph 的 Custom Lighting 範例裡有一個 Toon 樣板（Forward、Forward+）。Unity Toon Shader 0.15.1-preview 是給角色用的。來源：Unity 文件

---

## D.3 植被、水、建築的做法

### 植被

- 樹冠的法線從一個「泡泡」轉移過來，讓整團葉子受光像一個柔的球。來源：Simon Trümpler 的 Airborn 樹的文章
- 用透明卡片做蓬鬆的樹冠：法線轉移加筆刷形狀的透明度。來源：Trung Duy Nguyen 的 Blender 教學
- URP Shader Graph 的葉子：形狀法線、透光、風。來源：NedMakesGames（MIT 授權的 gist）
- 開源：ColinLeung-NiloCat 的 instanced 草（MIT，Unity 2019.4）；ProblematicToucan/stylized-vegetation（MIT，Unity 2020.3）。兩個都舊，要自己移到 Unity 6。

### 水

- 風格化水面的配方：用深度決定顏色（「最重要的一步」）、交界的泡沫、折射、兩層捲動的法線、Gerstner 波、自訂的高光、平面反射是選配。來源：Alexander Ameye「Stylized Water Shader」
- VR：用探針或天空的 cubemap 做反射，兩隻眼睛是對的，而且不用多畫一次；平面反射每隻眼睛要多畫一次；螢幕空間的平面反射在 VR 裡不好看。來源：同上和調查者的整理（後半是推論）

### 建築

- 見 D.1 的藍色協議和原神：建築是風格化的 PBR，不是卡通著色。

---

## D.4 素材和授權

標 [P] 的是調查者在頁面上讀到授權文字的；沒標的是從商店頁或說明推斷的，用之前要再讀一次授權。

### 總評（推論）

沒有任何一包 CC0 素材拿來就是原神的樣子。Kenney、KayKit 放在 MToon 的女主角旁邊會像玩具。比較接近的做法是：挑造型乾淨的網格，把它自己的材質全部換掉，套專案自己的世界著色器。

### 建築

| 素材 | 授權 | 價格 | 評語 |
|---|---|---|---|
| Kenney City Kit Suburban、Train Kit | CC0 [P] | 免費 | 玩具感，適合當草稿或遠景 |
| KayKit City Builder Bits | CC0 [P] | 免費 | 玩具感 |
| Quaternius Downtown City MegaKit | CC0 [P] | 免費（315 件） | 波士頓、紐約的樣子，不是日本郊區 |
| Poly Haven、ambientCG | CC0 [P] | 免費 | 寫實的模型和 PBR 材質；只用底色 |
| Project PLATEAU（日本國土交通省的 3D 都市模型） | 相容 CC BY 4.0，要標「出典：国土交通省 PLATEAUウェブサイト」[P] | 免費 | LOD1 是方盒，部分地區有 LOD2、3。適合從電車或山上看的遠景，重新上色；街道的高度看會不合（後半是推論）。PLATEAU SDK for Unity 是 MIT，v4.3.0 在 Unity 6000.3.10f1 測過 |
| ZENRIN Japanese Otaku City | Asset Store EULA | 免費 | 2018 年的，舊 |
| Booth「日本の駅ホーム（無人）」Studio:Reyu | 可商用、不能再散布原始檔 [P] | ¥0 | 5.1 萬面 |
| Booth「日本の住宅街3D作成キット」 | 不用標示、做成遊戲不算再散布 [P] | ¥6,800 | 82 個 FBX、只有底色貼圖。**和專案的題材（日本郊區住宅街）最合** |
| Halberstram Art「Idyllic Anime Japan」「Anime Tokyo – Japanese City」 | Asset Store EULA | $50、$120 | 標籤是 anime、ghibli；2023 年更新；看不到 URP 支援的說明 |
| Japanese City Modular Pack | Asset Store EULA | $39.99 | 寫實風 |

Asset Store EULA 允許把素材包在遊戲裡發行；工具類的素材照人數授權。來源：Unity Asset Store EULA

### 植被

| 素材 | 授權 | 價格 | 評語 |
|---|---|---|---|
| Quaternius Stylized Nature MegaKit | CC0 [P] | 免費版是一部分（共 116 個模型）；付費的 Source 版有 Unity URP 的設定和草、葉子的風 | 免費裡最接近的 |
| Quibli（Dustyroom） | Asset Store EULA | $59.90 | URP；商店頁列 Unity 6000.0 到 6000.6；v2.6.5（2026 年 9 月） |
| Stylized Grass Shader for Unity 6（Staggart） | Asset Store EULA | $40 | |

### 水

| 素材 | 授權 | 價格 | 評語 |
|---|---|---|---|
| Uber-Stylized-Water（MatrixRex） | MIT [P] | 免費 | 要 Unity 6000.0.30 以上；URP Forward、Forward+、Deferred；本地的平面反射探針和反射探針混合；Gerstner、泡沫、焦散、折射。**沒有提 VR** |
| Stylized Water 3（Staggart） | Asset Store EULA | $50 | v3.3.3（2026 年 10 月）；要 Render Graph。支援 VR，但 **VR 不支援平面反射**；反射探針和它自己的 SSR 可以用 |
| Boat Attack | Unity Companion License | 免費 | 目標是 2019.3；Unity 6 只有非官方的分支 |
| Oceana-URP | Apache-2.0 | 免費 | 寫實風 |

### 天空

- Staggart「Stylized Skyboxes (Free)」（Asset Store，Unity 6000.0.65）、Mkzart「Cartoon/Anime Stylized HDRI Skybox Pack」（免費）。
- UnityVolumetricCloudsURP（jiaozi158，MIT）：Unity 6 能不能用沒有確認。原神的雲是貼圖的卡片，不是體積雲。

### AI 生成 3D

| 服務 | 免費方案 | 付費方案 | 備註 |
|---|---|---|---|
| Meshy | 每月 100 點；產出是 CC BY 4.0（要標示） | Pro $20／月：私有、歸你 | 風格只能靠 prompt |
| Tripo | 200 點；要標示；條款寫 IP 屬於 Tripo | Starter $5／月：私有的產出歸你 | 有 Cartoon、Clay 的預設 |
| Hunyuan3D 2.x | 開放權重；授權排除歐盟、英國、南韓 | 3.6 版只有線上服務 | |
| Rodin | 免費版不能商用 | Creator $30／月 | |
| TRELLIS.2-4B | MIT，在自己的電腦跑 | 免費 | 要 24 GB 以上的 NVIDIA 顯示卡；只在 Linux 測過；網格可能有小洞 |

- 沒有任何一家有動畫風、卡通著色的模式。
- 實務上的評價：靜態的道具可以；清 30 個道具「看顧了半天」；多個零件或要動的東西做不好。來源：Polycount 的討論串（2026 年 6 到 7 月）
- AI 沒有尺寸的概念；建築出來是一整塊網格；很少直接用。來源：Tripo 的部落格（2026 年 11 月）
- 判斷（推論）：AI 用在道具（販賣機、長椅、遊戲機台、食物），不用在建築；產出的貼圖帶著打好的光，要丟掉、重新上色。

### 把不同來源的素材統一起來

- Unity 的 Open Project「Chop Chop」：整個遊戲用一個 Shader Graph 的卡通著色器。角色 2 段硬的明暗，環境 3 段比較柔的明暗加烘焙的間接光。來源：Unity Open Project 的文件和討論
- UTS3、MToon10、lilToon 都是給角色用的；delt06/urp-toon-shader（MIT）停在 2021.3，沒有維護。
- 判斷（推論）：自己寫一個小的「世界」著色器（底色、2 到 3 段柔的明暗、帶顏色的影子、不描邊），把所有引進來的材質都換成它。

---

## D.5 沒辦法確認的

- 絕區零的場景做法。
- 原神水面反射的實際做法。
- URP 的 SSR、Surface Cache GI 在 XR、Forward+、MSAA 底下能不能用。
- GitHub 上幾個開源專案最後更新的日期（調查時 GitHub API 被擋）。
- 幾個素材的完整授權文字；免費水面著色器在 VR 裡的表現；PLATEAU 近看的品質。
- Asset Store 的部分說明頁沒有載入完整。
