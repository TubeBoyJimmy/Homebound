# 吧台器材音效（BarSfx）：第三方授權和標示

**吧台器材音效由 MOSS-SoundEffect v2.0 於本機生成並後製。**（公開使用時的標示文字，照交接包 README 的建議。）

- 範圍：`Assets/Homebound/Audio/BarPack/` 裡的全部 WAV（`Original/` 的 15 個原檔和 `Cuts/` 的衍生剪輯）。遊戲裡用在 EK43、E80S、Strada、Leva、打奶泡這五種器材
  （`Scripts/Runtime/Barista/BarAudioSpec.cs` 的版本 `m`、`m2`）。其他吧台的聲音是專案自己用程式合成的（`Scripts/Editor/Audio/BaristaRecipes.cs`），沒有這個限制。
- 生成時用到的模型和授權（`Licenses/`，原樣複製自交接包，SHA-256 和交接包的 manifest 一樣）：
  - `Licenses/Apache-2.0.txt`（`e83b87b4c86fc39a3e3278705e02f3599d63b0a9fd006a6ec7aa721d38d4086d`）
  - `Licenses/Qwen3-LICENSE.txt`（`832dd9e00a68dd83b3c3fb9f5588dad7dcf337a0db50f7d9483f310cd292e92e`）
  - `Licenses/Tencent-Hunyuan-LICENSE.txt`（`7334afd50a0fbca64182b5dadd33db5a09dc6c1756034aefba08a23c703c2a5c`）
  - `Licenses/NOTICE.txt`（`0fd970d2cd6217db73de3a48bbbf152811a998968399b5cb1b1d1544a01a961a`）

## 發行地區的限制（很重要）

解碼器適用的 **Tencent Hunyuan 社群授權 §1(l)、§5(c)**：生成的內容（Output）的使用、重製、修改、散布和展示，**限於歐盟、英國、南韓以外的地區**。
所以遊戲要在歐盟、英國或南韓發行（或讓那些地區的人下載）時，這一包的聲音不能放進去：

1. 把 `BarAudioSpec.UseGeneratedPack` 改成 `false`（總開關）：五種器材全部換回合成的版本（a 或 b），遊戲不會再播這一包的任何一個檔（EditMode、PlayMode 都有測試看住）。
2. 建置那些地區的版本時，連檔案也不要帶進去：刪掉（或排除）`Assets/Homebound/Audio/BarPack/`，再跑一次「Homebound／聲音／重新產生吧台的聲音」，聲音表就不再引用它們。

合成的版本一定要留著、而且一個設定就能整組換掉，就是為了這個。
