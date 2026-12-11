using UnityEngine;
using Homebound.Runtime.Audio;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 吧台的聲音接進遊戲的數字（第八批 barsfx，2026-12-10）：讓你挑的版本、每一幀怎麼帶動音量和音高、東西放下時用哪一個聲音。
    /// 依據 tools-barsound/results/hookup.md 第 3 節（barsound 合成聲音時就照這些數字錄的）；和它不一樣的地方在每一個欄位的說明裡寫了為什麼。
    /// 什麼時候響、接到哪一個事件在 <see cref="BarAudio"/>。
    /// <para><b>版本</b>：合成的兩個版本（a、b，barsound）和使用者試聽過的音效包（m；打奶泡另有 m2）都在聲音表裡；每一組用哪一個看下面的一個字，
    /// 改了重新編譯就換，不用重新產生聲音。音效包有發行地區的限制：<see cref="UseGeneratedPack"/> 一個開關整組換回合成的。</para>
    /// </summary>
    public static class BarAudioSpec
    {
        // =====================================================================================
        // 版本：改一個字（"a"／"b" 是合成的；"m"、"m2" 是使用者試聽過的音效包）
        // =====================================================================================

        /// <summary>
        /// 總開關：吧台音效包（使用者試聽過的，MOSS-SoundEffect v2.0 生成）用不用。<b>關掉（false）就全部用合成的</b>（下面選了 "m"／"m2" 的換成 "a"）。
        /// 這一包的授權（Tencent Hunyuan 社群授權 §1(l)、§5(c)）不能在歐盟、英國、南韓使用和散布：要在那些地區發行時關掉，
        /// 而且連檔案也不能帶進建置——刪掉 Assets/Homebound/Audio/BarPack/ 再跑「Homebound／聲音／重新產生吧台的聲音」，聲音表才不再引用它們
        /// （只關開關的話，聲音表還引用著，檔案照樣會被打包；Assets/ThirdParty/BarSfx/README.md）。
        /// 不是 const：測試要能切換（改了記得在測試結束時改回來）。
        /// </summary>
        public static bool UseGeneratedPack = true;

        /// <summary>EK43：a 合成（馬達為主）／b 合成（碎豆為主）／<b>m 音效包</b>（空轉分軌＋純研磨中段，研磨疊在空轉上；開機、關機、最後幾顆用合成的 a，音量對到音效包的空轉）。</summary>
        public static string Ek43Take = "m";
        /// <summary>E80S：a 合成（馬達為主）／b 合成（碎豆為主）／<b>m 音效包</b>（定量檔的起聲 → 研磨循環跟著「正在磨」→ 定量檔的停）。</summary>
        public static string E80sTake = "m";
        /// <summary>手沖注水（音效包沒有）：a 落在粉層上（悶、軟）／b 比較像落進水裡（氣泡的「叮」清楚、亮）。</summary>
        public static string PourTake = "a";
        /// <summary>
        /// Strada：a 合成（齒輪泵：音高跟著壓力）／b 合成（葉片泵：固定的嗡，4 bar 以上才起動）／
        /// <b>m 音效包</b>（Manual 段：出液中的循環已經混了幫浦、機械聲、落杯的細流——不再疊合成的幫浦和杯流；撥回用 Manual 的收尾）。
        /// </summary>
        public static string StradaTake = "m";
        /// <summary>Leva：a 合成（拉下來機械聲為主）／b 合成（水聲為主）／<b>m 音效包</b>（下壓的接觸聲、保持時的機身低鳴、手帶回位、回到頂的輕點）。</summary>
        public static string LevaTake = "m";
        /// <summary>打奶泡：a 合成／<b>m 音效包・近拍版</b>／m2 音效包・Linea Micra 版（進氣、旋奶、關汽；噴濺、太深、放蒸氣照樣用合成的）。</summary>
        public static string SteamTake = "m";
        /// <summary>
        /// 打奶泡捲入的音高：a 越熱越高（4 °C → 65 °C 升 4 個半音，設計 §2.5）／b 越熱越低（降 2 個半音）／m 不變（照錄音的音高）。
        /// 真實的方向論壇沒有共識。合成的、音效包的旋奶都套；音效包的旋奶是錄好的聲音，升 4 個半音聽起來不自然的話改成 m。
        /// </summary>
        public static string RollPitchTake = "a";

        static bool IsB(string take) => take == "b";
        /// <summary>這一組用不用音效包（選了 m／m2，而且總開關開著）。</summary>
        static bool Pack(string take) => UseGeneratedPack && (take == "m" || take == "m2");

        public static bool Ek43Pack => Pack(Ek43Take);
        public static bool E80sPack => Pack(E80sTake);
        public static bool StradaPack => Pack(StradaTake);
        public static bool LevaPack => Pack(LevaTake);
        public static bool SteamPack => Pack(SteamTake);
        /// <summary>打奶泡用 Linea Micra 版（m2）。</summary>
        public static bool SteamMicra => SteamPack && SteamTake == "m2";

        // ---- 現在每一個聲音用哪一個 id（照上面的版本；每一幀叫也不配置記憶體）----

        /// <summary>EK43 的開機、最後幾顆、關機：音效包沒有，一律用合成的（選 b 時用 b，其他用 a）。</summary>
        public static string Ek43Start => IsB(Ek43Take) ? Sounds.BarEk43StartB : Sounds.BarEk43StartA;
        public static string Ek43Last => IsB(Ek43Take) ? Sounds.BarEk43LastB : Sounds.BarEk43LastA;
        public static string Ek43Stop => IsB(Ek43Take) ? Sounds.BarEk43StopB : Sounds.BarEk43StopA;
        public static string Ek43Idle => Ek43Pack ? Sounds.BarPackEk43Idle : IsB(Ek43Take) ? Sounds.BarEk43IdleB : Sounds.BarEk43IdleA;
        public static string Ek43Grind => Ek43Pack ? Sounds.BarPackEk43Grind : IsB(Ek43Take) ? Sounds.BarEk43GrindB : Sounds.BarEk43GrindA;
        /// <summary>
        /// 用音效包時，合成的開機、最後幾顆、關機小多少：合成的空轉在遊戲裡 −48.2 dBA，音效包的空轉 −59.3 dBA（照分軌的比例，空轉比研磨小 17 dB），
        /// 開機的檔最後一段就是空轉，接起來要一樣大（−11.1 dB）。
        /// </summary>
        public static float Ek43SynthTrim => Ek43Pack ? 0.279f : 1f;
        public static string E80sDose => IsB(E80sTake) ? Sounds.BarE80sDoseB : Sounds.BarE80sDoseA;
        public static string E80sStart => E80sPack ? Sounds.BarPackE80sStart : IsB(E80sTake) ? Sounds.BarE80sStartB : Sounds.BarE80sStartA;
        public static string E80sGrind => E80sPack ? Sounds.BarPackE80sGrind : IsB(E80sTake) ? Sounds.BarE80sGrindB : Sounds.BarE80sGrindA;
        public static string E80sStop => E80sPack ? Sounds.BarPackE80sStop : IsB(E80sTake) ? Sounds.BarE80sStopB : Sounds.BarE80sStopA;
        public static string PourLow => IsB(PourTake) ? Sounds.BarPourLowB : Sounds.BarPourLowA;
        public static string PourMid => IsB(PourTake) ? Sounds.BarPourMidB : Sounds.BarPourMidA;
        public static string PourHigh => IsB(PourTake) ? Sounds.BarPourHighB : Sounds.BarPourHighA;
        /// <summary>Strada 合成的幫浦用葉片泵（版本 b）。</summary>
        public static bool VanePump => !StradaPack && IsB(StradaTake);
        public static string StradaRelease => StradaPack ? Sounds.BarPackStradaRelease : Sounds.BarStradaRelease;
        public static string LevaPull => LevaPack ? Sounds.BarPackLevaPress : IsB(LevaTake) ? Sounds.BarLevaPullB : Sounds.BarLevaPullA;
        public static string SteamStretch => !SteamPack ? Sounds.BarSteamStretch : SteamMicra ? Sounds.BarPackSteam2Stretch : Sounds.BarPackSteamStretch;
        public static string SteamRoll => !SteamPack ? Sounds.BarSteamRoll : SteamMicra ? Sounds.BarPackSteam2Roll : Sounds.BarPackSteamRoll;
        public static string SteamOff => !SteamPack ? Sounds.BarSteamOff : SteamMicra ? Sounds.BarPackSteam2Off : Sounds.BarPackSteamOff;
        /// <summary>
        /// 關汽的尾聲小多少：近拍版的關汽在這一包裡是一聲很大的「噗」（遊戲裡 −27 dBA，比進氣大 13 dB、比對話的提示音大 14 dB），先壓到約 −36（−8.7 dB）；
        /// Micra 版的本來就不大（−45）。要回到原比例改成 1。
        /// </summary>
        public static float SteamOffTrim => SteamPack && !SteamMicra ? 0.367f : 1f;
        /// <summary>捲入（和太深）的音高從冰牛奶到 <see cref="Homebound.Core.MilkSettings.soundPitchTopC"/> 升（負的：降）幾個半音。</summary>
        public static float RollSemitones => IsB(RollPitchTake) ? -2f : RollPitchTake == "m" ? 0f : 4f;

        /// <summary>現在設定下吧台可能播的全部 id（測試、除錯用；會配置記憶體）。</summary>
        public static System.Collections.Generic.List<string> CurrentIds()
        {
            var ids = new System.Collections.Generic.List<string>
            {
                Ek43Start, Ek43Last, Ek43Stop, Ek43Idle, Ek43Grind, E80sDose, E80sStart, E80sGrind, E80sStop, PourLow, PourMid, PourHigh,
                StradaRelease, LevaPull, SteamStretch, SteamRoll, SteamOff,
            };
            if (StradaPack) ids.Add(Sounds.BarPackStradaFlow);
            if (LevaPack)
            {
                ids.Add(Sounds.BarPackLevaBody);
                ids.Add(Sounds.BarPackLevaReturn);
                ids.Add(Sounds.BarPackLevaTap);
            }
            return ids;
        }

        // =====================================================================================
        // EK43（hookup §3.1）
        // =====================================================================================

        /// <summary>
        /// 按下開關之後幾秒接上空轉的循環：開機的檔 1.8 秒、最後 0.02 秒淡出，循環從 1.78 秒用 0.02 秒的淡入接過來（hookup 寫 1.75 秒——
        /// 那是沒算到聲音服務的循環最少淡入 0.3 秒；用一般的淡入，接起來會掉一下）。
        /// </summary>
        public const float Ek43IdleAt = 1.78f;
        public const float Ek43IdleFade = 0.02f;
        /// <summary>豆子進來：0.2 秒內磨豆的循環 0 → 1、空轉 1 → 0，空轉的音高 1 → 0.95（豆子把轉速拖慢；磨豆的檔本來就是慢 5% 的）。</summary>
        public const float Ek43LoadSeconds = 0.2f;
        public const float Ek43LoadedPitch = 0.95f;
        /// <summary>豆倉空了：0.25 秒內磨豆 → 0、空轉 → 1；空轉的音高 0.35 秒回到 1。</summary>
        public const float Ek43UnloadSeconds = 0.25f;
        public const float Ek43PitchUpSeconds = 0.35f;
        /// <summary>接粉杯夾上、拿下（沒有專門的檔）：用蒸氣撥片那一下短的金屬「喀」代替（夾片是彈簧鋼片）。拿下來小一點、低一點。</summary>
        public const string ClampSound = Sounds.BarSteamLever;
        public const float ClampVolume = 0.9f, UnclampVolume = 0.6f, UnclampPitch = 0.9f;

        // =====================================================================================
        // E80S（hookup §3.2）
        // =====================================================================================

        /// <summary>「磨一份」的檔裡磨了幾秒（BaristaRecipes：18 g ÷ 4.5 g/s）。這一次要磨的秒數和它差不到 <see cref="E80sDoseTolerance"/> 秒就用那一個檔（沒有接縫）。</summary>
        public const float E80sDoseSeconds = 4f;
        public const float E80sDoseTolerance = 0.15f;
        /// <summary>用「磨一份」的檔時，比預定早這麼多秒以上就停了（把手被拿走）：把那個檔切掉（0.08 秒淡出），換成「停」的檔。</summary>
        public const float E80sDoseCutSlack = 0.3f;
        /// <summary>不是一份 18 g 的時候：起動的檔（0.6 秒，最後 0.02 秒淡出）在 0.58 秒用 0.02 秒的淡入接上磨豆的循環。</summary>
        public const float E80sGrindAt = 0.58f;
        public const float E80sGrindFade = 0.02f;
        /// <summary>
        /// 音效包（m）：起聲的片段 0.5 秒（最後 0.05 秒淡出），在 0.45 秒用 0.05 秒接上研磨的循環；停的時候播定量檔的結尾。
        /// 定量檔（3.9 秒，磨 3.4 秒）和遊戲的一份（18 g ÷ 4.5 g/s ＝ 4 秒）對不上，不用整段。
        /// </summary>
        public const float E80sPackGrindAt = 0.45f, E80sPackGrindFade = 0.05f;
        public static float E80sLoopAt => E80sPack ? E80sPackGrindAt : E80sGrindAt;
        public static float E80sLoopFade => E80sPack ? E80sPackGrindFade : E80sGrindFade;

        // =====================================================================================
        // 手沖：注水、下壺（hookup §3.3）
        // =====================================================================================

        /// <summary>三個注水的循環錄的水量（g/s）、錄的時候壺嘴離粉層多高（公尺）——和 BaristaRecipes 一樣（EditMode 測試看住）。</summary>
        public const float PourLowFlow = 2f, PourMidFlow = 5f, PourHighFlow = 9f, PourRefHeight = 0.08f;
        /// <summary>落差的音量倍率的範圍（×√(h ÷ 0.08)）、悶的程度：低通 = 3000 + 60000 × h（Hz），限 3000–12000。</summary>
        public const float PourDropMin = 0.6f, PourDropMax = 1f, PourMuffleBase = 3000f, PourMufflePerMeter = 60000f, PourMuffleMax = 12000f;
        /// <summary>悶蒸：用悶蒸的循環代替三個注水的循環，音量 × clamp(水量 ÷ 4, 0.3, 1)；悶蒸結束時 0.3 秒交叉淡接回注水。</summary>
        public const float BloomRefFlow = 4f, BloomMinLevel = 0.3f, BloomCrossfadeSeconds = 0.3f;
        /// <summary>咖啡滴進下壺：下壺三個循環錄的滿的程度（0–1）；流量大於 1 g/s 是細流（音量 × clamp(流量 ÷ 3, 0.3, 1)），小於是一滴一滴。</summary>
        public static readonly float[] ServerFills = { 0.1f, 0.5f, 0.85f };
        public const float ServerStreamMinFlow = 1f, ServerStreamRefFlow = 3f, ServerStreamMinLevel = 0.3f;
        /// <summary>
        /// 一滴大約 0.05 公克（流量 q 時每 0.05 ÷ q 秒一滴）；最多每秒 6 滴（hookup 沒有上限：1 g/s 時每秒 20 滴，每一滴 0.25 秒，會一次用掉 5 個音源——
        /// 那個流量其實已經連成細流了）。
        /// </summary>
        public const float DropGrams = 0.05f, MaxDropsPerSecond = 6f;
        /// <summary>水滴照滿的程度挑哪一個（0：空的玻璃底、1：&lt; 20%、2：&lt; 40%、3：&lt; 60%、4：&lt; 80%、5：其他）。</summary>
        public static readonly float[] DropFillSteps = { 0.03f, 0.2f, 0.4f, 0.6f, 0.8f };
        /// <summary>下壺的細流、一滴一滴的流量是一幀一幀算的，偶爾一幀是 0：這麼多秒內又有就當作沒斷。</summary>
        public const float ServerHoldSeconds = 0.25f;
        /// <summary>注水開始那一下的大小：照開始的水量（5 g/s 是 1），限 0.5–1。</summary>
        public static float PourStartVolume(float flow) => Mathf.Clamp(flow / PourMidFlow, 0.5f, 1f);

        // =====================================================================================
        // Strada、Leva、咖啡流進杯子（hookup §3.4、§3.5）
        // =====================================================================================

        /// <summary>幫浦（版本 a）的檔錄的是全壓 9 bar（BaristaRecipes.FullBar）：音高 = 0.3 + 0.7 × bar ÷ 9、音量 = 音高^1.5（預浸 3 bar：0.53、小 4 dB）。</summary>
        public const float PumpFullBar = 9f, PumpMinPitch = 0.3f, PumpVolumeExponent = 1.5f;
        /// <summary>閥一開，幫浦的音高 0.25 秒從 0.2 滑到該有的音高（馬達起動）。</summary>
        public const float PumpGlideFrom = 0.2f, PumpGlideSeconds = 0.25f;
        /// <summary>壓力小於這個就當作沒有（和 EspressoShot.NoPressure 同一個量級）。</summary>
        public const float NoPressureBar = 0.05f;
        /// <summary>版本 b（葉片泵）：4 bar 以上起動；起動的檔 0.6 秒、最後 0.08 秒淡出，在 0.52 秒用 0.08 秒接上循環。</summary>
        public const float VaneOnBar = 4f, VanePumpAt = 0.52f, VanePumpFade = 0.08f;
        /// <summary>咖啡流進杯子：音量 = clamp(流量 ÷ 1.6, 0, 1)、音高 = 1 + 0.25 × 杯子的滿度（越滿越高）。偶爾一幀沒有流量：這麼多秒內又有就當作沒斷。</summary>
        public const float CupRefFlow = 1.6f, CupPitchPerFill = 0.25f, CupHoldSeconds = 0.3f;
        /// <summary>Leva 拉到底（預浸）時低壓的水流過的聲音（借 Strada 的 line）的音量。</summary>
        public const float LevaLineVolume = 0.7f;

        /// <summary>
        /// 音效包（m）的出液循環照壓力簡化地帶動（交接說明：壓力對音量、音高的帶動可以簡化）：音量 0.55 + 0.45 × bar ÷ 9（預浸 3 bar 約 0.7）、
        /// 音高 0.94 + 0.06 × bar ÷ 9（錄的是出液中的聲音：不像合成的齒輪泵那樣大幅改音高）。
        /// </summary>
        public const float PackFlowMinVolume = 0.55f, PackFlowMinPitch = 0.94f;
        public static float PackFlowVolume(float bar) => PackFlowMinVolume + (1f - PackFlowMinVolume) * Mathf.Clamp01(bar / PumpFullBar);
        public static float PackFlowPitch(float bar) => PackFlowMinPitch + (1f - PackFlowMinPitch) * Mathf.Clamp01(bar / PumpFullBar);

        /// <summary>幫浦（版本 a）在 bar 壓力時的音高。</summary>
        public static float PumpPitch(float bar) => PumpMinPitch + (1f - PumpMinPitch) * Mathf.Clamp(bar, 0f, PumpFullBar) / PumpFullBar;

        /// <summary>幫浦（版本 a）在這個音高時的音量。</summary>
        public static float PumpVolume(float pitch) => Mathf.Pow(Mathf.Clamp01(pitch), PumpVolumeExponent);

        // =====================================================================================
        // 打奶泡（hookup §3.6）
        // =====================================================================================

        /// <summary>管口換了一段（噴濺、進氣、捲入、太深）時，兩個循環交叉淡接幾秒（不要硬切）。</summary>
        public const float SteamZoneCrossfadeSeconds = 0.15f;
        /// <summary>進氣的嘶嘶：音量 ∝ 這一幀打進去的空氣 ÷ 最快的進氣（<see cref="Homebound.Core.MilkSettings.aerateMlPerSecond"/>）、音高 0.8 + 0.35 × 蒸氣（一陣一陣的頻率跟著蒸氣）。</summary>
        public const float StretchPitchBase = 0.8f, StretchPitchPerSteam = 0.35f;
        /// <summary>
        /// 進氣區的嘶嘶最少是蒸氣的這麼多（hookup 沒有：管口快到 8 mm 時打進去的空氣趨近 0，只照空氣算會整個安靜，但蒸氣其實還開著）。
        /// </summary>
        public const float StretchFloor = 0.3f;
        /// <summary>捲入的轟：音量 ∝ 蒸氣 × (0.6 + 0.4 × 旋轉)。</summary>
        public const float RollSpinBase = 0.6f, RollSpinGain = 0.4f;
        /// <summary>
        /// 放蒸氣（管口下面沒有牛奶）的檔是單次的（1.1 秒：開、咻——、關）。放超過這麼多秒（VR 可以一直開著）就接上噴濺的循環代替一直在放的蒸氣
        /// （沒有「蒸氣在空氣裡」的循環：用最像的那一個，音量 × 0.6）。
        /// </summary>
        public const float PurgeSustainAt = 0.75f, PurgeSustainLevel = 0.6f;
        /// <summary>
        /// 放蒸氣要持續這麼多秒才播放蒸氣的檔：VR 奶缸已經掛著、撥開蒸氣的那一幀，蒸氣管還沒算到管口在牛奶裡（一幀的「放蒸氣」），
        /// 不然每次開始打奶泡都會多一聲「咻」（拿鐵的 VR 紀錄裡看到的）。0.05 秒聽不出延遲。
        /// </summary>
        public const float PurgeConfirmSeconds = 0.05f;
        /// <summary>關蒸氣時，這麼多秒內還在打牛奶才放「關蒸氣」的那一聲（只是放蒸氣的話，放蒸氣的檔自己有關閥的聲音）。</summary>
        public const float SteamOffWindow = 0.3f;
        /// <summary>撥片關回去的那一下小一點。</summary>
        public const float LeverCloseVolume = 0.8f;

        /// <summary>捲入、太深的音高：heat01 是牛奶的溫度從冰的到 soundPitchTopC（<see cref="Homebound.Core.MilkSteam.HeatPitch01"/>）。</summary>
        public static float RollPitch(float heat01) => Mathf.Pow(2f, RollSemitones / 12f * Mathf.Clamp01(heat01));

        // =====================================================================================
        // 其他持續的聲音、小動作
        // =====================================================================================

        /// <summary>熱水、牛奶倒進杯子、瓶子倒進奶缸：音高 = 1 + 這個 × 滿度（越滿越高）。</summary>
        public const float HotWaterPitchPerFill = 0.25f, MilkPitchPerFill = 0.3f;
        /// <summary>攪拌：音量 = 畫圈的速度 ÷ 2.5 圈／秒（錄的速度）、音高也是，限 0.7–1.3。</summary>
        public const float StirRefTurns = 2.5f, StirPitchMin = 0.7f, StirPitchMax = 1.3f;
        /// <summary>倒、搖、攪是一幀一幀交出來的（滑鼠有時候一幀沒動）：這麼多秒內又有就當作沒斷。</summary>
        public const float FlowHoldSeconds = 0.15f, MotionHoldSeconds = 0.2f;
        /// <summary>一個持續的聲音這麼多秒都沒有新的數字：當作停了（例如器材被刪掉，沒來得及發「停」）。</summary>
        public const float StaleSeconds = 0.5f;
        /// <summary>交叉淡接的循環（注水三個、下壺三個、打奶泡四個）音量變成 0 之後，再過這麼多秒才真的停掉（來回變的時候不一直開開關關）。</summary>
        public const float LazyStopSeconds = 0.5f;
        /// <summary>說話的時候吧台的聲音一起壓低幾 dB（和 OutingAmbience 一樣；0.4 秒滑過去）。</summary>
        public const float DialogueDuckDb = -4f, DuckSlideSeconds = 0.4f;

        /// <summary>填壓的力道（0–1）→ 音量：0.6 + 0.4 × 力道。</summary>
        public static float TampVolume(float force) => 0.6f + 0.4f * Mathf.Clamp01(force);
        /// <summary>敲掉沒用過的粉（乾的）小一點。</summary>
        public const float DryKnockVolume = 0.75f;
        /// <summary>從一疊濾紙拿起一張：沒有專門的檔，用放濾紙那一聲（紙的輕的窸窣）小一點；丟掉乾淨的濾紙也用它。</summary>
        public const float FilterTakeVolume = 0.6f, CleanFilterTossVolume = 0.8f;
        /// <summary>可可粉舀一匙（沒有專門的檔，barsound 沒做「量匙舀粉」）：用接粉杯的粉倒進濾杯那一聲（粉滑下去的軟的「沙——」）代替。</summary>
        public const string CocoaScoopSound = Sounds.BarGroundsPour;
        public const float CocoaScoopVolume = 0.6f;
        /// <summary>濃縮從濃縮杯倒進另一個杯子（美式）：沒有專門的檔，用注水收水那一聲（水柱變細、斷掉、滴兩三滴）代替。</summary>
        public const string EspressoIntoCupSound = Sounds.BarPourStop;
        public const float EspressoIntoCupVolume = 0.7f;

        /// <summary>
        /// 東西放下時的聲音（只在你自己放的時候響；整理吧台時一次放回原位的不響）。杯子照放在哪一種地方（hookup §3.4 的表）；
        /// 其他東西沒有專門的檔，用最接近的那一個、小一點（不鏽鋼的東西用奶缸敲檯面那一聲、玻璃和小杯子用杯子放到檯面那一聲）。回傳 false：不出聲。
        /// </summary>
        public static bool PlacedSound(ItemKind kind, BarSurface surface, bool cappuccinoCup, out string id, out float volume)
        {
            id = null;
            volume = 1f;
            switch (kind)
            {
                case ItemKind.Cup:
                    switch (surface)
                    {
                        case BarSurface.DripTray:
                        case BarSurface.HotWaterTray:
                            id = Sounds.BarCupTray;
                            return true;
                        case BarSurface.CupWarmer:
                            id = Sounds.BarCupWarmer;
                            return true;
                        case BarSurface.Serving:
                            // 卡布杯放到出杯的位置時墊一個杯碟（吧台第二輪）
                            id = cappuccinoCup ? Sounds.BarCappaSaucer : Sounds.BarCupCounter;
                            return true;
                        default:
                            id = Sounds.BarCupCounter;
                            return true;
                    }
                case ItemKind.Portafilter:
                    switch (surface)
                    {
                        case BarSurface.GroupHead:
                            // 鎖上的聲音（滑進卡槽、轉、0.52 秒鎖緊的「喀」）從放進沖煮頭的那一刻開始：桌面自動轉到鎖緊要 0.3 秒，
                            // 等到「鎖緊」的事件才播，「喀」會晚半秒
                            id = Sounds.BarPfLock;
                            return true;
                        case BarSurface.GrinderFork:
                            id = Sounds.BarEk43Knock;
                            volume = 0.6f;
                            return true;
                        case BarSurface.TampMat:
                        case BarSurface.RubberMat:
                            // 放在橡膠墊上：悶的「咚」，不是金屬的「叮」——用敲渣（把手打在橡膠的敲渣桿上）那一聲、輕很多
                            id = Sounds.BarKnock;
                            volume = 0.2f;
                            return true;
                        default:
                            id = Sounds.BarPitcherTap;
                            volume = 0.4f;
                            return true;
                    }
                case ItemKind.Pitcher:
                    id = Sounds.BarPitcherTap;
                    volume = surface == BarSurface.RubberMat ? 0.45f : 0.6f;
                    return true;
                case ItemKind.Kettle:
                    id = Sounds.BarPitcherTap;
                    volume = 0.45f;
                    return true;
                case ItemKind.Tamper:
                    id = Sounds.BarPitcherTap;
                    volume = 0.35f;
                    return true;
                case ItemKind.Server:
                    id = Sounds.BarCupCounter;
                    volume = 0.6f;
                    return true;
                case ItemKind.MilkBottle:
                    id = Sounds.BarCupCounter;
                    volume = 0.45f;
                    return true;
                case ItemKind.BeanCup:
                    id = Sounds.BarCupCounter;
                    volume = 0.4f;
                    return true;
                default:
                    // 濾紙（放、丟有自己的聲音）、接粉杯（夾上出粉口有自己的聲音）、毛巾、量匙、攪拌匙：不出聲
                    return false;
            }
        }

        // =====================================================================================
        // 純函式（測試直接檢查）
        // =====================================================================================

        /// <summary>
        /// 注水三個循環的音量（等功率交叉淡接）：f 在 2–5 g/s 之間 low = cos(π/2·u)、mid = sin(π/2·u)，u = (f − 2) ÷ 3；5–9 同理（mid、high）；
        /// f &lt; 2：low × √(f ÷ 2)；f &gt; 9：high。
        /// </summary>
        public static void PourWeights(float flow, out float low, out float mid, out float high)
        {
            low = mid = high = 0f;
            if (flow <= 0f) return;
            if (flow < PourLowFlow)
            {
                low = Mathf.Sqrt(flow / PourLowFlow);
                return;
            }
            if (flow < PourMidFlow)
            {
                float u = (flow - PourLowFlow) / (PourMidFlow - PourLowFlow);
                low = Mathf.Cos(Mathf.PI / 2f * u);
                mid = Mathf.Sin(Mathf.PI / 2f * u);
                return;
            }
            if (flow < PourHighFlow)
            {
                float u = (flow - PourMidFlow) / (PourHighFlow - PourMidFlow);
                mid = Mathf.Cos(Mathf.PI / 2f * u);
                high = Mathf.Sin(Mathf.PI / 2f * u);
                return;
            }
            high = 1f;
        }

        /// <summary>落差 h（壺嘴到粉層，公尺）的音量倍率：clamp(√(h ÷ 0.08), 0.6, 1)。</summary>
        public static float PourDropGain(float h) => Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, h) / PourRefHeight), PourDropMin, PourDropMax);

        /// <summary>落差 h 的低通（Hz）：低的悶、高的亮。</summary>
        public static float PourMuffleHz(float h) => Mathf.Clamp(PourMuffleBase + PourMufflePerMeter * Mathf.Max(0f, h), PourMuffleBase, PourMuffleMax);

        /// <summary>悶蒸的循環的音量（水量 f）。</summary>
        public static float BloomLevel(float flow) => Mathf.Clamp(flow / BloomRefFlow, BloomMinLevel, 1f);

        /// <summary>下壺三個細流的循環的音量（照滿的程度在 10／50／85% 之間等功率交叉淡接）。</summary>
        public static void ServerWeights(float fill, out float w1, out float w2, out float w3)
        {
            w1 = w2 = w3 = 0f;
            fill = Mathf.Clamp01(fill);
            if (fill <= ServerFills[0])
            {
                w1 = 1f;
                return;
            }
            if (fill < ServerFills[1])
            {
                float u = (fill - ServerFills[0]) / (ServerFills[1] - ServerFills[0]);
                w1 = Mathf.Cos(Mathf.PI / 2f * u);
                w2 = Mathf.Sin(Mathf.PI / 2f * u);
                return;
            }
            if (fill < ServerFills[2])
            {
                float u = (fill - ServerFills[1]) / (ServerFills[2] - ServerFills[1]);
                w2 = Mathf.Cos(Mathf.PI / 2f * u);
                w3 = Mathf.Sin(Mathf.PI / 2f * u);
                return;
            }
            w3 = 1f;
        }

        /// <summary>水滴用哪一個變化（0–5）：照下壺滿的程度。</summary>
        public static int DropIndex(float fill)
        {
            int k = 0;
            while (k < DropFillSteps.Length && fill >= DropFillSteps[k]) k++;
            return k;
        }
    }
}
