# 吧台音效包（BarPack）：來源紀錄

第八批 barsfx，2026-12-10。使用者親自試聽、確認過的一包吧台器材音效（交接資料夾 `handoff-5090/sfx/bar-sfx-game-handoff/`），
由 **MOSS-SoundEffect v2.0 在本機生成並後製**（實機錄影只用來對照時序和頻譜）。授權和發行地區的限制見 `Assets/ThirdParty/BarSfx/README.md`——
**這些聲音不能在歐盟、英國、南韓使用和散布**；要在那些地區發行時，把 `BarAudioSpec.UseGeneratedPack` 設成 false（全部換回合成的聲音）。

- `Original/`：交接包裡的 15 個 WAV，原樣（逐位元組相同；SHA-256 見下面和 `Original/manifest.json`）。比對音色、相對音量的基準；遊戲不直接播這裡的檔（E80S 的研磨循環原樣複製了一份到 `Cuts/`，換成遊戲的檔名）。
- `Cuts/`：遊戲用的衍生剪輯（新的檔名；和聲音產生器的 `Audio/Generated/` 分開，重新產生聲音不會刪掉或蓋掉這裡）。每一個檔的取段、淡接、增益、SHA-256 在下表和 `cuts.tsv`。
- 聲音表的條目由 `Scripts/Editor/Audio/BarPackSounds.cs` 登記（產生器更新聲音表時一起加進去，音量照下表）；遊戲裡什麼時候響在 `Scripts/Runtime/Barista/BarAudio.cs`。
- 剪輯的工具在專案外面（`E:/Dev/hb/tools-barsfx/packcut/`，dotnet 9，用專案裡同一份的 `WavFile`、`SoundMetrics`、`AudioAnalysis`），沒有進專案。

## 怎麼剪的

- **循環**：原檔的 [起, 迄) 當一圈，迄之後的「淡接」秒數疊回開頭（接縫在檔案的頭尾：最後一個取樣接回第一個，等於原檔裡連續的兩個取樣）。
  淡接的形狀照兩段的相關係數 ρ 保持能量不變（ρ = 0 是等功率、ρ = 1 是線性）。起、迄在 ±搜尋範圍裡找「接縫前後 50／100 毫秒的大小差＋0.25 秒的頻譜差」最小的地方。去掉直流。
- **單次**：原檔的 [起, 迄]，開頭、結尾各一段升餘弦的淡入淡出（第一個、最後一個取樣是 0）。
- **增益**：同一個家族（同步分軌、同一個原檔剪出來的）用同一個增益，保留原本的比例。例外：EK43 的純研磨中段照研磨分軌 1.65–4.10 秒的大小校準（−2.85 dB；交接 README 的做法，兩段的波形相關 1.00＝同一段）；
  兩個旋奶循環原檔太小（最大 −33.6／−29.6 dBFS），整段加 12／6 dB（聲音表的音量最大 0.9 也到不了聽得到的大小）。
- **接縫的檢查**（數字，沒有用耳朵）：取樣的接縫（`SoundMetrics.SeamOk`）、接縫前後 0.1 秒的大小差和全檔相鄰兩段的一般差（均方根）比、
  接縫前後 0.25 秒的三分之一八度頻譜差（只看主要的格子）和全檔相鄰兩段的中位數比、連播三輪時接縫兩邊 50 毫秒的大小差。

## 衍生的剪輯

| 檔（Cuts/） | 原檔 | 種類 | 取段（秒） | 淡接 | 增益 | 長度 | 遊戲裡（dBA）／聲音表的音量 | 接縫：大小差（一般）／頻譜差（一般）／連播三輪 | SHA-256 | 說明 |
|---|---|---|---|---|---|---|---|---|---|---|
| `barpack_ek43_idle.wav` | `EK43/ek43-idle.wav` | 循環 | 1.480–4.495 | 0.30 秒 | 0.00 dB | 3.015 秒 | -59.3／0.195 | ok：-0.62（0.55）／1.21（1.62）／1.33 dB | `4b4eeb47846bbebdebbfe80e67eacf67a22acabb9f717229725570eb4c3bef5a` | 空轉分軌最穩的一段（0.75–6.25 秒：±0.3 dB、100 Hz 一族的嗡）；3.00 秒＝100 Hz 的整數個週期 |
| `barpack_ek43_grind.wav` | `EK43/ek43-grind-middle.wav` | 循環 | 0.335–2.195 | 0.25 秒 | -2.85 dB | 1.860 秒 | -42.1／0.195 | ok：-0.22（0.25）／1.21（1.42）／0.08 dB | `88ddd5032faa4bdf0ef6e92dcc13353c6a8df51c38fcc1b2fb6452c56a14d8ad` | 純研磨中段（開頭 0.2 秒比較小，跳過）；增益照研磨分軌 1.65–4.10 秒的大小校準（README：保留生成時的原音量、用混音的這一段校準） |
| `barpack_e80s_start.wav` | `E80S/e80s-dose.wav` | 單次 | 0.000–0.500 | 淡入淡出 | 0.00 dB | 0.500 秒 | -43.4／0.188 | — | `b4c32448a6d2a47c08f0331c1884de70b99f1f0b6fe3f9a4e94af5c90e734549` | 起聲（約 0.15 秒）到穩定研磨的前 0.3 秒；最後 0.05 秒淡出，遊戲在 0.45 秒用 0.05 秒接上研磨的循環 |
| `barpack_e80s_grind.wav` | `E80S/e80s-grind-loop.wav` | 原檔（已經是循環） | — | — | 0.00 dB | 1.973 秒 | -43.0／0.188 | ok：0.20（0.28）／1.14（1.19）／0.58 dB | `3da3b0da91fc180f04a712ebf8efad0f35950fa79131a35a56daa1221f339bed` | 原檔（已經是循環），原樣 |
| `barpack_e80s_stop.wav` | `E80S/e80s-dose.wav` | 單次 | 3.350–3.900 | 淡入淡出 | 0.00 dB | 0.550 秒 | -43.5／0.188 | — | `69c8fde4c477bcb183c1343c381f9f7414deb8a5e403706cffe3389c9951085c` | 穩定研磨的最後 0.15 秒到收弱、停（3.53 秒起收弱）；開頭 0.03 秒淡入（循環同時很快淡出） |
| `barpack_strada_flow.wav` | `StradaX/strada-manual.wav` | 循環 | 3.930–6.330 | 0.30 秒 | 0.00 dB | 2.400 秒 | -48.0／0.196 | ok：-0.03（1.03）／0.31（0.29）／0.05 dB | `5f5eb522b7eb6408c6331e994d005b21d9046a5bc2d36e43932cc31d9aecb5d0` | Manual 出液中最穩的一段（3.8–6.8 秒：±0.3 dB、重心 315 Hz；幫浦、機械聲、落杯的細流都在裡面） |
| `barpack_strada_release.wav` | `StradaX/strada-manual.wav` | 單次 | 6.700–8.000 | 淡入淡出 | 0.00 dB | 1.300 秒 | -50.4／0.196 | — | `b9d39783650a136cf32bcf477a7c344448d3055612d8c30ca8e904513fd834d3` | 撥回：還在出液的 0.25 秒→6.95 秒嗡聲收掉→7.05 秒的短響→尾巴；開頭 0.05 秒淡入接在循環後面 |
| `barpack_leva_press.wav` | `LevaX/leva-linkage.wav` | 單次 | 0.200–0.950 | 淡入淡出 | 0.00 dB | 0.750 秒 | -60.5／0.813 | — | `de12f4b69b26f536141d06d92e068ddaaf692aa48d8582ad7f3631aa366d457c` | 下壓（0.30–0.90 秒）的接觸聲 |
| `barpack_leva_body.wav` | `LevaX/leva-body.wav` | 循環 | 1.500–4.970 | 0.30 秒 | 0.00 dB | 3.470 秒 | -50.0／0.813 | ok：-0.34（0.33）／1.32（1.07）／0.47 dB | `c868ddaf266e921cfee7f85b275bd818d2f5d09a91f6179b07de9148bdf8ba92` | 保持段（0.90–5.40 秒）裡最穩的一段（1.25–5.8 秒：±0.5 dB） |
| `barpack_leva_return.wav` | `LevaX/leva-linkage.wav` | 單次 | 5.300–6.000 | 淡入淡出 | 0.00 dB | 0.700 秒 | -50.6／0.813 | — | `0bbe553ecba91c6721978d9930ce8afdfdf316096487fa5aa1e2922e68065d3f` | 手帶回位（5.40–5.90 秒）的接觸聲（5.4、5.7 秒兩下） |
| `barpack_leva_tap.wav` | `LevaX/leva-linkage.wav` | 單次 | 6.020–6.550 | 淡入淡出 | 0.00 dB | 0.530 秒 | -52.2／0.813 | — | `cb5a85da51489cd49df25b33d4c05ad376e290538aa6f1fb488d6ed12b5eeb35` | 6.14 秒較亮的輕點（畫面上沒能確認是哪裡碰到的；遊戲裡掛在拉霸回到頂） |
| `barpack_steam_stretch.wav` | `SteamMilk/steam-guide.wav` | 循環 | 0.899–4.675 | 0.20 秒 | 0.00 dB | 3.776 秒 | -40.5／0.856 | ok：-0.14（5.67）／6.14（5.43）／2.63 dB | `a229276a882807c2019651ce3550fbae8ec938c458fd31a90735184af88f66ea` | 進氣（0–7.9 秒一陣一陣的嘶嘶）中間的一段；接縫找兩邊大小、重心最像的地方 |
| `barpack_steam_roll.wav` | `SteamMilk/steam-guide-roll-loop.wav` | 原檔（已經是循環） | — | — | 12.00 dB | 2.018 秒 | -50.0／0.636 | ok：0.51（1.74）／3.23（5.60）／1.45 dB | `e6fc0d71edb423565bad6330fd1faac1ecc5faeb6553fed6462b01341ec9c9a1` | 原本的旋奶循環（已經是循環），整段加 12 dB（原檔最大 −33.6 dBFS，太小：聲音表的音量最大 0.9 也只到 −59 dBA） |
| `barpack_steam_off.wav` | `SteamMilk/steam-guide.wav` | 單次 | 13.050–14.690 | 淡入淡出 | 0.00 dB | 1.640 秒 | -28.1／0.856 | — | `5e37c5ad9b85f71deb79375b85d6150a978de09ae88ea8cae9dd3d8ec582dba3` | 關汽（約 13.20 秒開始）到結尾；遊戲播的時候再 ×0.367（`BarAudioSpec.SteamOffTrim`，−8.7 dB → 約 −36.8 dBA：照原比例會比進氣大 12 dB，是整個遊戲最大的一聲） |
| `barpack_steam2_stretch.wav` | `SteamMilk/steam-micra.wav` | 循環 | 0.499–2.612 | 0.20 秒 | 0.00 dB | 2.113 秒 | -40.5／0.334 | ok：0.49（6.84）／3.06（9.47）／4.81 dB | `fde19c1b5baa8b6880e0e53283621ce77bae5752da550f9ba6869ec44cfca2b3` | 進氣（0.25–2.75 秒最密的一段） |
| `barpack_steam2_roll.wav` | `SteamMilk/steam-micra-roll-loop.wav` | 原檔（已經是循環） | — | — | 6.00 dB | 2.069 秒 | -50.0／0.605 | ok：1.13（1.45）／4.69（2.89）／2.26 dB | `55c98354df3b53d9508a643dedcd7e2d6d31809343bebbca0f28b62bb12a4546` | 原本的 Micra 旋奶循環（已經是循環），整段加 6 dB（原檔最大 −29.6 dBFS） |
| `barpack_steam2_off.wav` | `SteamMilk/steam-micra.wav` | 單次 | 12.400–13.200 | 淡入淡出 | 0.00 dB | 0.800 秒 | -45.1／0.334 | — | `2a5aa050bc9b3e717a7bd6086a2dfb077b98ab415151530ae9c39ef26f6ddb6b` | 關汽（約 12.52 秒開始）到結尾（原檔在 13.20 秒就結束了，最後 0.04 秒淡出） |

## 原檔（Original/）

| 檔 | 器材 | 用途（manifest 的 role） | 循環 | 秒數 | SHA-256 |
|---|---|---|---|---|---|
| `EK43/ek43-grind-middle.wav` | EK43 | unlooped_source_excerpt | 否 | 2.450 | `6d2d37d8a0222e16d351ee3c89e52ef514ef259dbbc7eb947150c968ef090fe7` |
| `EK43/ek43-grind.wav` | EK43 | time_aligned_grinding_stem | 否 | 8.000 | `cedf48093abd819c67e8c9bd4072095614214c4795fc969e7367855f348effb3` |
| `EK43/ek43-idle.wav` | EK43 | time_aligned_motor_stem | 否 | 8.000 | `b4e80ea5c5cc9df2fcb1f6866a40aadeb514c4260c35e9591561657128e76cbc` |
| `EK43/ek43-sequence.wav` | EK43 | timed_mix | 否 | 8.000 | `95f96c50e4c71ce2668dd2a962ab5d6bf565e7d3ba4f42c6ca9521415b09573f` |
| `E80S/e80s-dose.wav` | E80S | timed_dose | 否 | 3.900 | `1dd9c13898924e85dc89bd70cfbe5836862c4d7d866821065e88bff885601513` |
| `E80S/e80s-grind-loop.wav` | E80S | continuous_grinding_loop | 是 | 1.973 | `3da3b0da91fc180f04a712ebf8efad0f35950fa79131a35a56daa1221f339bed` |
| `StradaX/strada-av.wav` | StradaX | extraction_in_progress_excerpt | 否 | 9.000 | `a540fedafe7b5f45c1efe1d1cd8d6318cccfbb8d64134ad238a2fd9e3806e4f6` |
| `StradaX/strada-manual.wav` | StradaX | extraction_ending_excerpt | 否 | 8.000 | `f92dd5a2c0287eab7824cc5a9ccba5a7b24f6effc9c672a6a6c8b0e44fb692c5` |
| `LevaX/leva-action.wav` | LevaX | timed_mix | 否 | 6.550 | `68e8aea3abfb21a5fbdde16e0400a71e2ceab8e502e66258c4fbc3d69c23f772` |
| `LevaX/leva-body.wav` | LevaX | time_aligned_body_stem | 否 | 6.550 | `71043a60d663c5ac1b378f6218944904cb1c060012aa2578fcb2ade735f47b43` |
| `LevaX/leva-linkage.wav` | LevaX | time_aligned_linkage_stem | 否 | 6.550 | `88122ef2a22d3f9d994eb0327241b99fa14ecc80c3546406ab0cb7b50b067f3d` |
| `SteamMilk/steam-guide-roll-loop.wav` | SteamMilk | steady_milk_roll_loop | 是 | 2.018 | `e1936839a0d76d438491e2393cdf7b30f4d9b63b42836bfc519b66fcf46201be` |
| `SteamMilk/steam-guide.wav` | SteamMilk | timed_steaming_sequence | 否 | 14.690 | `1629a8da1ca6d2e7e669233d438e854e454a599b9130729c9b1b7af4825fc349` |
| `SteamMilk/steam-micra-roll-loop.wav` | SteamMilk | steady_milk_roll_loop | 是 | 2.069 | `52f8c65a9e128bd31a9791018a4b32a06e0724dc3b5fd5dc340d8fdc6b169908` |
| `SteamMilk/steam-micra.wav` | SteamMilk | timed_steaming_sequence | 否 | 13.200 | `a923c57801bc89ceb1182b39a562e85a49cd8c3869b7f75363d7b2b4951fcd58` |
