# 附錄 A：畫面與 AI 建模的網路調查

- 調查日期：2026-12-11
- 這是調查結果的濃縮整理。每一項標了來源的名稱；引述是透過抓取工具讀到的，對外引用之前請再核對原文。
- 標「推論」的是調查者的判斷，不是來源說的。

## A.1 結論

差距主要不在 prompt 的措辭。網路上的展示作品多半是遠景、單一場景、以著色器為主的程序化自然景觀，有天空和大氣、霧、陰影、色調映射，再加上「截圖評審」的迴圈和數小時到數十小時的反覆修改。這個專案是近距離、可以走進去的人造室內，18 個地點，用基本形狀拼出來，色調映射關掉、多數沒有天空盒、多數燈沒有影子。兩者不是同一種比較。

## A.2 讀過的展示作品

| 作品 | 技術 | 重點 | 來源 |
|---|---|---|---|
| Abyssal Garden（海底花園） | WebGPU／WGSL，單一 HTML 約 97 KB | 作者公開了 prompt；用一個評審子代理從 6 個固定鏡位看截圖 | wccftech 的報導；GitHub 上 Noniv 的 abyssal-garden（prompt.txt） |
| Desert Explorer（沙漠） | Babylon.js WebGPU | 作者說最初的 prompt 大約只佔成果的 20%；共 14 小時、500 萬 token；角色模型是最弱的部分 | explainx.ai 的整理 |
| Claude of Duty | three.js，約 5.5 萬行 | 「建造者＋評審」的迴圈（Gauntlet Loop）；評審分數從 3.59 升到約 5／10，每一輪真的遊戲都贏 | decrypt.co 的報導（374560）；wotai.co 的說明 |
| The Golden Line | three.js | 評審拿 6–10 張真實照片對照 | shazoo.ru 的報導 |
| Prasen 的擬真 three.js 世界 | three.js | 付費牆，只讀到摘要 | levelup.gitconnected.com |
| Peter Gostev 的 63 個示範 | 多種 | 精選過，壞掉的拿掉；作者自己說後期變淺 | dev.to |
| Anthropic 展示的彙整 | — | — | explainx.ai |
| Simon Willison 的 Hidden Reef Egg | — | — | simonwillison.net（2026 年 11 月 9 日） |
| aethelia.space | — | — | dev.to（yusufktkoglu） |
| Brawl Stars 風格的示範 | — | — | aiidelist.com |
| Spider-Man 示範 | Blender＋圖像生成＋three.js | 不是純程式碼，混用了其他工具 | digg.com |
| BlenderMCP 的示範 | Blender | 用了素材庫 | creativebloq.com |
| Claude 3.7 時期的示範 | — | — | theneuron.ai |

近距離場景的反例：

| 作品 | 重點 | 來源 |
|---|---|---|
| Keikoku Camp（露營場景） | 模型評審判定為「業餘作品」 | three.js 論壇（discourse.threejs.org，主題 93878） |
| The Ramen Shop | 固定座位視角，ACES 色調映射加暗角 | kody-w.github.io |

## A.3 用程式碼產生 3D 幾何的限制

| 研究或測試 | 重點 | 來源 |
|---|---|---|
| VoxelCodeBench | 幾何構造是最難的一類 | arXiv 2604.02580 |
| 3DCodeBench | 同方向的評測 | arXiv 2606.01057 |
| BlenderGym | 同方向的評測 | arXiv 2504.01786 |
| MindStudio 的 Claude＋Blender MCP 實測 | 甜甜圈測試花了 2 小時、用掉 5x Max 方案一個 session 的 60%，結果不如初學者 | mindstudio.ai 部落格 |

## A.4 Prompt 和工作流程

| 重點 | 來源 |
|---|---|
| 要明講要超出基本（例如要求完整、有野心的實作） | Anthropic 的提示詞最佳實務（platform.claude.com 文件） |
| 「要有野心」「模型在看起來做完時就會停」；把截圖放在參考圖旁邊比 | Claude Code 最佳實務（code.claude.com 文件） |
| 沒有方向時會收斂到最常見的樣子（distributional convergence）；要求氣氛和層次，不要實心顏色 | claude.com 的文章〈improving frontend design through skills〉 |
| 現成的 skill：world-taste、cloudai-x 的 threejs-skills。沒有找到 Unity 專用的 | 各自的 GitHub |
| 看得到畫面的驗證迴圈，是所有成功案例最一致的共同點 | 以上各作品 |
| 反面意見：這類展示離真的遊戲還很遠 | Jon Radoff（meditations.metavert.io） |

## A.5 可以用在這個專案的技術（排序是推論，事實有來源）

1. **色彩管線、天空、霧**
   - 先開 Neutral 色調映射。（Unity URP 的色調映射文件）
   - 動畫風角色開色調映射後變淡的處理：角色著色器自己補償。（Anime Shading Plus 的文件；ZLZ 的 Anime Curve；原神的 LUT 做法）
   - 反射和環境光需要天空盒。（Unity 的反射探針文件）
   - CC0 的 HDRI：Poly Haven。
2. **會投影子的主光**
   - 聚光燈只要 1 張陰影貼圖，點光源要 6 張。
   - 光的 cookie、發光材質。
   - 體積霧：CristianQiu 的 Unity-URP-Volumetric-Light（MIT 授權、支援 Unity 6、VR 的 single-pass）。
3. **在 Unity 裡的截圖回饋迴圈**
   - CoplayDev 的 unity-mcp：`manage_camera` 可以回傳 PNG，`batch='surround'` 一次拍一圈。
   - Unity 官方的 MCP（測試版）。
4. **統一的風格化方向，不走寫實**
   - Unity 的遊戲美術風格指南（unity.com 部落格）；Hi-Fi Rush（80.lv）；Starlight Re:Volver。
   - Unity Toon Shader；UniVRM 的 `VRM10/Universal Render Pipeline/MToon10`。
5. **幾何**
   - CC0 的素材包：Kenney、Quaternius、KayKit、Poly Haven；材質：ambientCG。
   - 倒角。（Robert Yang 的部落格；80.lv 的低面數文章）
6. **表面細節**：三平面投影、URP 的貼花、細節貼圖。
7. **烘焙的間接光（APV）**
   - 上限最高，但場景是執行時產生的，需要改架構。（APV 文件；論壇：執行時不能建立探針）
   - 推論：改成在 Editor 裡跑產生器、匯出成靜態場景、再烘焙。

## A.6 AI 生成 3D 模型的現況

| 服務 | 重點 |
|---|---|
| Meshy（meshy-6／7.x） | API 要 Pro 方案（每月 20 美元起）；免費版的輸出是 CC BY 4.0 |
| Tripo（H3.x） | 有 tripo-mcp（alpha） |
| Hunyuan3D 2.1 | 開源；總共約 29 GB VRAM；授權排除歐盟、英國、韓國（二手報導） |
| Hy3D 3.6 | 雲端 |
| Hyper3D Rodin Gen-2 | 四邊面、4 千到 5 萬面、PBR；透過 Runware 約每個 0.40 美元 |
| TRELLIS.2-4B | MIT 授權；需要 24 GB 以上的顯示卡 |
| Stable Fast 3D | — |

實務經驗（Polycount 論壇）：適合靜態道具和背景；綁骨架或複雜的東西不行。

推論：用在靜態的主要道具，生成後套上統一的卡通材質。

## A.7 沒有驗證的

- X 和 Reddit 上的原始貼文沒有打開。
- 各作品用的模型名稱是作者自己說的。
- blendermcp.org 的作品集打不開。
- 沒有找到針對 MToon 的色調映射建議。
- AgX 在 URP 的支援狀態不清楚。
- APV 能不能用在執行時產生的幾何，需要實測。
