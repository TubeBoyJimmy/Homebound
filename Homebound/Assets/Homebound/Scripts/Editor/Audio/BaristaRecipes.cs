using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 咖啡吧台的聲音（第八批 barsound，2026-12-10）：手沖（EK43 磨豆機、細口壺、下壺）、義式（E80S GbW 定量磨豆機、Strada X 撥桿、Leva X 拉霸）、
    /// 手上的小動作、奶泡和其他。全部用程式合成（<see cref="Synth"/>、<see cref="FoleySynth"/>、<see cref="AmbienceKit"/>，固定種子：重跑逐位元組相同）。
    /// <list type="bullet">
    /// <item>同一台機器的幾段（起動、空轉、磨豆、關掉…）用同一個增益（<see cref="FamilyGain"/>）：段和段之間的大小是照物理算的，接起來不會跳。
    /// 所以聲音表裡同一個「家族」的 id 要用同一個音量（tools-barsound/results/hookup.md 的表）。</item>
    /// <item>會持續的聲音是無縫循環：有音高的部分是整數個週期、雜訊用 <see cref="AmbienceKit.LoopSignal"/>、事件畫在環上；開頭和收尾另外做。</item>
    /// <item>id 結尾的 _a／_b 是讓使用者挑的版本：挑好之後留一個（可以把字尾拿掉）。</item>
    /// <item>單聲道、44.1 kHz、16 位元（和 Audio/Generated 的 3D 音效一樣）；單次的小動作最大值 −6 dBFS（<see cref="SoundRecipes.PeakDb"/>）。</item>
    /// </list>
    /// 器材的數字和出處：tools-barsound/results/sounds.md；遊戲裡怎麼帶動（水量、壓力、溫度…）：tools-barsound/results/hookup.md。
    /// <para>第八批 barsfx（2026-12-10）接進聲音表：<see cref="SoundRecipes"/> 的清單加了這裡的全部配方，id 在 <c>Sounds.Bar</c>；
    /// 聲音表的音量在 <c>SoundBuilder.Defaults</c>（同一個家族同一個音量）；遊戲裡什麼時候響、怎麼帶動在 <c>Homebound.Runtime.Barista.BarAudio</c>，
    /// a／b 兩個版本用哪一個在 <c>BarAudioSpec</c>。只重新產生吧台的聲音：選單 Homebound／聲音／重新產生吧台的聲音。</para>
    /// </summary>
    public static class BaristaRecipes
    {
        static int Frames(double seconds) => Synth.Frames(seconds);
        const double SR = Synth.SampleRate;

        // ---- 器材的數字（出處：tools-barsound/results/sounds.md 第 1 節）----

        /// <summary>電源頻率（Hz）：專案現有的機器聲（電扶梯、冷藏櫃）都是 50 Hz 一族，照舊。</summary>
        public const double MainsHz = 50.0;
        /// <summary>EK43 的空轉轉速（rpm，50 Hz；Mahlkönig 的規格）：98 mm 平刀、1300 W。</summary>
        public const double Ek43Rpm = 1450.0;
        /// <summary>E80S GbW 的空轉轉速（rpm，50 Hz；La Marzocco 的產品表）：80 mm 平刀、520–600 W。</summary>
        public const double E80Rpm = 1400.0;
        /// <summary>一般營業用義式機的旋轉葉片泵的馬達（rpm，四極感應馬達、50 Hz；版本 b 用）。</summary>
        public const double VanePumpRpm = 1450.0;
        /// <summary>齒輪泵全速（9 bar）時的轉速（Hz，＝2400 rpm）和齒數（推估：官方只說每個沖煮頭一個可變壓力的馬達泵）。</summary>
        public const double GearPumpHz = 40.0;
        public const int GearTeeth = 10;
        /// <summary>遊戲裡的數字（BaristaFeel 的預設，抄過來對照）：細口壺的水量、兩台磨豆機每秒幾公克、一份粉。</summary>
        public const double KettleMinFlow = 2.0, KettleMaxFlow = 9.0, Ek43GramsPerSecond = 6.0, E80GramsPerSecond = 4.5, DoseG = 18.0;
        /// <summary>注水的三個循環錄的水量（每秒公克）、錄的時候壺嘴離粉層多高（公尺）。</summary>
        public const double PourLowFlow = 2.0, PourMidFlow = 5.0, PourHighFlow = 9.0, PourHeight = 0.08;
        /// <summary>Strada 撥到底的全壓（bar）。</summary>
        public const double FullBar = 9.0;
        /// <summary>下壺錄的三個滿的程度（0–1）、六個水滴的變化各自的滿的程度。</summary>
        public static readonly double[] ServerFills = { 0.1, 0.5, 0.85 };
        public static readonly double[] DropFills = { 0.0, 0.12, 0.3, 0.5, 0.7, 0.9 };

        /// <summary>下壺的共鳴（濾杯蓋在上面，像一個 Helmholtz 共鳴器）：空氣越少越高。0.75 公升的瓶子、裝滿 0.6 公升。</summary>
        public static double ServerResonanceHz(double fill) => 520.0 * Math.Sqrt(0.75 / (0.75 - 0.6 * Synth.Clamp01(fill)));

        /// <summary>義式杯（約 80 ml、內徑 7 公分、深 5.5 公分）的四分之一波長共鳴：越滿越高。</summary>
        public static double CupResonanceHz(double fill) => 343.0 / (4.0 * (0.055 * (1.0 - 0.8 * Synth.Clamp01(fill)) + 0.6 * 0.035));

        // ===================================================================================
        // 聲音表的條目
        // ===================================================================================

        public static IEnumerable<SoundRecipe> Recipes()
        {
            // ---- A1. EK43（手沖用的大磨豆機）：開、空轉、磨豆、最後幾顆豆子、關 ----
            foreach (string v in new[] { "a", "b" })
            {
                string fam = "ek43_" + v;
                string tone = v == "a" ? "版本 a：馬達為主（低沉的嗡、轉子的嗚）" : "版本 b：碎豆為主（沙沙、比較亮）";
                yield return new SoundRecipe { Id = "bar_ek43_start_" + v, Render = _ => Fam(fam, "start", false),
                    Method = "EK43 打開（1.8 秒，之後接空轉的循環）：起動的大電流讓 100 Hz 的嗡大一下、轉速 1.1 秒從 0 升到 1450 rpm（轉子槽的諧波「嗚——」從低滑上來）、風扇的風聲跟著轉速變大。" + tone };
                yield return new SoundRecipe { Id = "bar_ek43_idle_" + v, Loop = true, Render = _ => Fam(fam, "idle", true),
                    Method = "EK43 空轉（4 秒無縫循環）：100 Hz 一族的電磁嗡、轉子槽的諧波（28 × 24.2 Hz ≈ 677 Hz ± 100 Hz）、風扇的葉片聲、空氣的寬頻。" + tone };
                yield return new SoundRecipe { Id = "bar_ek43_grind_" + v, Loop = true, Render = _ => Fam(fam, "grind", true),
                    Method = "EK43 磨豆（4 秒無縫循環）：同一個馬達，轉速被豆子拖慢 4.5%（轉子的音高往下掉，電源的 100 Hz 不變）＋豆子被刀盤咬碎（2.6 kHz、5.2 kHz、750 Hz 三個頻帶的碎裂聲，每秒幾千下）＋粗的沙沙（跟著刀盤一圈一圈起伏）。" + tone };
                yield return new SoundRecipe { Id = "bar_ek43_last_" + v, Render = _ => Fam(fam, "last", false),
                    Method = "EK43 最後幾顆豆子（1 秒，疊在空轉上）：豆倉空了時剩下的豆子在刀盤上跳、一顆一顆被咬碎的「喀、喀」，越來越稀。" + tone };
                yield return new SoundRecipe { Id = "bar_ek43_stop_" + v, Render = _ => Fam(fam, "stop", false, 0.03, 0.1),
                    Method = "EK43 關掉（3.6 秒）：電一斷，100 Hz 的嗡和轉子槽的嗚馬上沒了；刀盤靠慣性慢慢停（約 3 秒），風聲、轉動聲往下滑。" + tone };
            }
            // ---- A2. E80S GbW（義式的定量磨豆機）----
            foreach (string v in new[] { "a", "b" })
            {
                string fam = "e80s_" + v;
                string tone = v == "a" ? "版本 a：馬達為主" : "版本 b：碎豆為主（細的粉，沙沙更密、更亮）";
                yield return new SoundRecipe { Id = "bar_e80s_dose_" + v, Render = _ => Fam(fam, "dose", false, 0.002, 0.1),
                    Method = "E80S 磨一份（5.2 秒，最簡單的接法：按下去播這一個）：起動 0.35 秒（豆倉是滿的，一開始就在磨）、磨 4 秒（遊戲裡 18 g ÷ 4.5 g/s）、到重量自己停（有豆子卡著，停得比空轉快）。" + tone };
                yield return new SoundRecipe { Id = "bar_e80s_start_" + v, Render = _ => Fam(fam, "start", false),
                    Method = "E80S 起動（0.6 秒，接磨豆的循環；份量不是 18 g 時用這三段）：轉速 0.35 秒升到被豆子拖住的轉速。" + tone };
                yield return new SoundRecipe { Id = "bar_e80s_grind_" + v, Loop = true, Render = _ => Fam(fam, "grind", true),
                    Method = "E80S 磨豆（4 秒無縫循環）：1400 rpm 的馬達被拖慢 5.4%、轉子槽 22 × 23.3 Hz、細的粉（3.4 kHz、6.5 kHz 的碎裂聲比 EK43 高、密）。" + tone };
                yield return new SoundRecipe { Id = "bar_e80s_stop_" + v, Render = _ => Fam(fam, "stop", false, 0.03, 0.08),
                    Method = "E80S 到重量停（1.0 秒）：電一斷嗡就沒了，刀盤被豆子卡著很快停下來。" + tone };
            }
            // ---- A3. 手沖注水（細口壺的水柱落在粉層上）----
            foreach (string v in new[] { "a", "b" })
            {
                string tone = v == "a" ? "版本 a：落在粉層上（泡沫和粉把氣泡的「叮」吃掉，悶、軟）" : "版本 b：比較像落進水裡（氣泡的「叮」清楚、亮）";
                foreach ((string part, double flow) in new[] { ("low", PourLowFlow), ("mid", PourMidFlow), ("high", PourHighFlow) })
                {
                    string p = part + "_" + v;
                    yield return new SoundRecipe { Id = "bar_pour_" + p, Loop = true, Render = _ => Fam("pour", p, true),
                        Method = $"注水 {flow:0} g/s（6 秒無縫循環；遊戲裡照水量在三個之間交叉淡接）：水柱把空氣捲進去的小氣泡（Minnaert：半徑 r 毫米約 3.26/r kHz，水量越大氣泡越多、越大）、水花的寬頻、水量大時的大氣泡「咕嚕」；壺嘴離粉層 8 公分。" + tone };
                }
            }
            yield return new SoundRecipe { Id = "bar_pour_bloom", Loop = true, Render = _ => Fam("pour", "bloom", true),
                Method = "悶蒸（6 秒無縫循環）：少量的水落在還是乾的粉上：沒有水可以捲氣泡，是粉吸水的細碎「沙沙」、低的「噗」、粉裡冒出來的二氧化碳的細嘶。" };
            yield return new SoundRecipe { Id = "bar_pour_start", Render = _ => Fam("pour", "start", false, 0.002, 0.12),
                Method = "水柱剛落下的那一下（0.4 秒，和注水的循環一起開始）：第一下的水花和一陣氣泡。" };
            yield return new SoundRecipe { Id = "bar_pour_stop", Render = _ => Fam("pour", "stop", false, 0.002, 0.05),
                Method = "收水（0.9 秒）：水柱變細、斷掉，壺嘴再滴兩三滴在粉層上。" };
            // ---- A4. 下壺：咖啡滴進下壺 ----
            for (int k = 0; k < ServerFills.Length; k++)
            {
                string p = "stream_" + k;
                double fill = ServerFills[k];
                yield return new SoundRecipe { Id = "bar_server_stream_" + (k + 1), Loop = true, Render = _ => Fam("server", p, true),
                    Method = $"咖啡從濾杯流進下壺的細流（6 秒無縫循環，下壺 {fill * 100:0}% 滿）：約 3 g/s 的細流落進液面的小氣泡＋下壺的共鳴（濾杯蓋著的瓶子像 Helmholtz 共鳴器：{ServerResonanceHz(fill):0} Hz，越滿越高）；越滿落差越短、越小聲。" };
            }
            yield return new SoundRecipe { Id = "bar_server_drop", Variants = DropFills.Length, Render = v => Fam("server", "drop_" + v, false, 0.002, 0.03),
                Method = "最後的水滴（6 個變化，照下壺滿的程度挑：1 是空的玻璃底「滴」、2–6 是 12%–90% 滿）：撞擊＋捲進去的一顆氣泡（往上滑的「叮」）＋下壺的共鳴（越滿越高）。" };
            // ---- A5. Strada X（撥桿）----
            yield return new SoundRecipe { Id = "bar_strada_valve", Render = _ => Fam("strada", "valve", false, 0.002, 0.1),
                Method = "撥桿撥過去（0.9 秒）：電磁閥「喀」＋熱水衝進沖煮頭的「咻——」，之後小下來（接幫浦的循環）。" };
            yield return new SoundRecipe { Id = "bar_strada_pump_a", Loop = true, Render = _ => Fam("strada", "pump_a", true),
                Method = "幫浦（4 秒無縫循環）版本 a：每個沖煮頭自己的可變速馬達泵（推估是齒輪泵）全速的聲音：齒輪咬合 400 Hz 一族的「嗚——」、馬達 160 Hz、水的寬頻。遊戲裡壓力越低音高越低、越小（pitch 0.53 ＝ 預浸 3 bar、1.0 ＝ 9 bar）。" };
            yield return new SoundRecipe { Id = "bar_strada_pump_b", Loop = true, Render = _ => Fam("strada", "pump_b", true),
                Method = "幫浦（4 秒無縫循環）版本 b：一般營業機的旋轉葉片泵（感應馬達 1450 rpm、5 片葉片 121 Hz、電源的 100 Hz）的低沉「嗯——」，轉速固定；預浸時不開（用自來水的壓力，只有水聲）。" };
            yield return new SoundRecipe { Id = "bar_strada_pumpstart_b", Render = _ => Fam("strada", "pumpstart_b", false, 0.002, 0.08),
                Method = "版本 b 的幫浦起動（0.6 秒，接循環）：起動電流的嗡、0.2 秒升到全速。" };
            yield return new SoundRecipe { Id = "bar_strada_pumpstop_b", Render = _ => Fam("strada", "pumpstop_b", false, 0.03, 0.08),
                Method = "版本 b 的幫浦停（0.6 秒）：電一斷嗡就沒了，葉片泵很快停。" };
            yield return new SoundRecipe { Id = "bar_strada_line", Loop = true, Render = _ => Fam("strada", "line", true),
                Method = "低壓的水流過沖煮頭和粉餅（4 秒無縫循環）：很小的「嘶」、偶爾一個小氣泡。版本 b 預浸時只有這個；版本 a 可以不用。" };
            yield return new SoundRecipe { Id = "bar_strada_release", Render = _ => Fam("strada", "release", false, 0.002, 0.05),
                Method = "撥回（1.3 秒）：三通電磁閥「喀」、沖煮頭的壓力洩到滴水盤的「噗咻——」、滴水盤的水聲、兩三滴。" };
            yield return new SoundRecipe { Id = "bar_espresso_stream", Loop = true, Render = _ => Fam("cup", "stream", true),
                Method = "咖啡流進杯子（4 秒無縫循環）：約 1.6 g/s 的細流從 7 公分落進義式杯：被 crema 吃掉的小氣泡、杯子的共鳴（約 1.4 kHz，越滿越高）。很小聲（真的也是）。" };
            yield return new SoundRecipe { Id = "bar_espresso_drips", Render = _ => Fam("cup", "drips", false, 0.002, 0.05),
                Method = "萃取結束後的滴（2.5 秒）：滴的間隔越來越長，落進半滿的杯子。" };
            // ---- A6. Leva X（拉霸）----
            foreach (string v in new[] { "a", "b" })
            {
                string p = "pull_" + v;
                yield return new SoundRecipe { Id = "bar_leva_" + p, Render = _ => Fam("leva", p, false, 0.002, 0.05),
                    Method = "拉霸拉下來（1.8 秒）：樞軸的「喀」、彈簧被壓的低的嘎吱、活塞往上讓鍋爐的熱水衝進汽缸（「咻——」和咕嚕）、拉到底卡住的「喀噠」。" +
                             (v == "a" ? "版本 a：機械聲為主" : "版本 b：水聲為主") };
            }
            yield return new SoundRecipe { Id = "bar_leva_rise", Loop = true, Render = _ => Fam("leva", "rise", true),
                Method = "放手之後拉桿慢慢回去（6 秒無縫循環，很小聲）：沒有幫浦，只有彈簧推著活塞：很細的水的嘶、樞軸偶爾一點嘎吱和「滴答」。" };
            yield return new SoundRecipe { Id = "bar_leva_top", Render = _ => Fam("leva", "top", false, 0.002, 0.05),
                Method = "拉桿回到頂（0.4 秒）：碰到橡膠擋的悶「咚」＋金屬的一點點晃。" };

            // ---- B. 手上的小動作（單次，最大值 −6 dBFS）----
            yield return new SoundRecipe { Id = "bar_pf_lock", Render = _ => PortafilterLock(),
                Method = "把手卡進沖煮頭鎖緊（0.8 秒）：耳朵滑進卡槽的金屬摩擦、轉的時候橡膠墊圈的摩擦、鎖緊的「喀」（重的黃銅）。" };
            yield return new SoundRecipe { Id = "bar_pf_unlock", Render = _ => PortafilterUnlock(),
                Method = "把手卸下來（0.8 秒）：鬆開的「喀」、剩下的一點壓力「噗」、滑出來的摩擦。" };
            yield return new SoundRecipe { Id = "bar_tamp_press", Render = _ => TampPress(),
                Method = "填壓（0.4 秒）：填壓器的底壓進粉裡的悶「噗」＋粉被擠緊的細碎聲。" };
            yield return new SoundRecipe { Id = "bar_tamp_tap", Render = _ => TampTap(),
                Method = "輕敲一下（0.2 秒）：填壓器的握把輕敲把手的金屬「叮」（短）。" };
            yield return new SoundRecipe { Id = "bar_knock", Variants = 3, Render = v => Knock(v),
                Method = "把手在敲渣桶上敲（0.6 秒，3 個變化）：把手撞到包著橡膠的橫桿的悶「咚」（110–520 Hz）、把手的金屬晃一下、0.09 秒後粉餅掉進桶裡的悶「噗」和碎掉的沙沙。" };
            yield return new SoundRecipe { Id = "bar_cup_tray", Variants = 2, Render = v => CupOn(v, 0),
                Method = "杯子放到滴水盤（0.5 秒，2 個變化）：瓷杯的「叩」＋不鏽鋼格柵被震的金屬聲和一點點晃（第二下輕碰）。" };
            yield return new SoundRecipe { Id = "bar_cup_counter", Variants = 2, Render = v => CupOn(v, 1),
                Method = "杯子放到檯面（0.4 秒，2 個變化）：瓷杯的「叩」＋木頭檯面的悶響。" };
            yield return new SoundRecipe { Id = "bar_cup_warmer", Variants = 2, Render = v => CupOn(v, 2),
                Method = "杯子放到機器上面的溫杯區（0.5 秒，2 個變化）：瓷杯的「叩」＋薄的不鏽鋼板的「噹」（比滴水盤亮、長一點）。" };
            yield return new SoundRecipe { Id = "bar_beans_hopper", Render = _ => BeansHopper(),
                Method = "豆子倒進豆倉（0.9 秒）：很多顆硬的豆子落下、互相撞、撞到豆倉的「嘩啦」（每秒幾千下的小顆粒，2.4、4.3 kHz）＋豆倉的悶響。" };
            yield return new SoundRecipe { Id = "bar_grounds_pour", Render = _ => GroundsPour(),
                Method = "接粉杯的粉倒進濾杯（1.1 秒）：粉滑下去的很軟的「沙——」＋杯子在濾杯邊敲兩下（把最後的粉敲下來）。" };
            yield return new SoundRecipe { Id = "bar_filter_fold", Render = _ => FilterFold(),
                Method = "折濾紙（0.9 秒）：紙的窸窣、兩次壓出折線的「唰」。" };
            yield return new SoundRecipe { Id = "bar_filter_place", Render = _ => FilterPlace(),
                Method = "濾紙放進濾杯（0.5 秒）：紙的輕的窸窣、碰到濾杯的一下。" };
            yield return new SoundRecipe { Id = "bar_filter_toss", Render = _ => FilterToss(),
                Method = "把濕的濾紙拿起來丟掉（1.0 秒）：拿起來時濕紙離開濾杯的黏黏的「啵」、丟進桶裡的濕的「啪」。" };
            yield return new SoundRecipe { Id = "bar_towel_wipe", Render = _ => TowelWipe(),
                Method = "毛巾擦粉碗（0.9 秒）：布擦過金屬的兩下「唰、唰」。" };
            yield return new SoundRecipe { Id = "bar_ek43_switch", Render = _ => Ek43Switch(),
                Method = "EK43 的開關（0.15 秒）：搖頭開關的塑膠「喀」。" };
            yield return new SoundRecipe { Id = "bar_ek43_knock", Variants = 2, Render = v => Ek43Knock(v),
                Method = "拍粉桿（0.3 秒，2 個變化）：拍一下出粉口，鑄鋁的悶「叩」，把卡在出粉口的粉拍下來。" };
            yield return new SoundRecipe { Id = "bar_ready_bell", Render = _ => ReadyBell(),
                Method = "出杯的鈴（1.6 秒）：櫃台的小服務鈴「叮——」（2.1 kHz，鈴的不諧和泛音 2.76、5.4 倍；自己做的，不是任何品牌的提示音）。" };

            // ---- C. 奶泡和其他（試聽版）----
            yield return new SoundRecipe { Id = "bar_steam_purge", Render = _ => Fam("steam", "purge", false, 0.002, 0.05),
                Method = "先放一下蒸氣（1.1 秒）：閥打開的很亮的「咻——」（1–11 kHz，4.5 kHz 最大）、吐出來的水珠「啪啦」、關掉。" };
            yield return new SoundRecipe { Id = "bar_steam_stretch", Loop = true, Render = _ => Fam("steam", "stretch", true),
                Method = "發泡（4 秒無縫循環）：蒸氣頭貼著奶面，一下一下把空氣捲進去的「嘶、嘶」（像撕紙：一陣一陣的 2–10 kHz＋細碎聲）、底下的轟聲。" };
            yield return new SoundRecipe { Id = "bar_steam_roll", Loop = true, Render = _ => Fam("steam", "roll", true),
                Method = "捲入（4 秒無縫循環，管口在液面下 8–30 mm）：蒸氣在奶裡凝結的低沉轟聲（120–1400 Hz）、漩渦的 520 Hz 一族、一點點嘶。遊戲裡音高跟著牛奶的溫度往上（4 °C → 65 °C 升 4 個半音，見 hookup.md）。" };
            yield return new SoundRecipe { Id = "bar_steam_spit", Loop = true, Render = _ => Fam("steam", "spit", true),
                Method = "噴濺（4 秒無縫循環，管口露出液面）：蒸氣直接打在奶面上：尖、不穩的「啪啦啪啦」（奶滴被噴起來：很密的 2–6 kHz 碎裂聲、忽大忽小）＋露出來的蒸氣嘶聲。" };
            yield return new SoundRecipe { Id = "bar_steam_deep", Loop = true, Render = _ => Fam("steam", "deep", true),
                Method = "太深（4 秒無縫循環，管口在液面下超過 30 mm）：只剩被牛奶包住的悶悶的低鳴（捲入的聲音過 450 Hz 低通、漩渦的音沒有了）。" };
            yield return new SoundRecipe { Id = "bar_steam_off", Render = _ => Fam("steam", "off", false, 0.03, 0.05),
                Method = "關蒸氣（0.7 秒）：轟聲很快收掉、閥的「喀」、奶裡剩下的一點咕嚕。" };
            yield return new SoundRecipe { Id = "bar_steam_lever", Render = _ => SteamLever(),
                Method = "蒸氣撥片／撥桿撥動（0.12 秒）：短的金屬「喀」（不鏽鋼的撥片碰到定位）。" };
            yield return new SoundRecipe { Id = "bar_towel_wand", Render = _ => TowelWand(),
                Method = "濕毛巾擦蒸氣管（0.8 秒）：濕布握住管子往下抹：布的摩擦（比乾布悶）、一點點濕的吱聲。" };
            yield return new SoundRecipe { Id = "bar_pitcher_swirl", Loop = true, Render = _ => PitcherSwirl(),
                Method = "搖奶缸（2 秒無縫循環，一秒畫兩圈）：牛奶在不鏽鋼奶缸裡轉的晃動聲（低的水聲一圈一圈起伏）、偶爾一個小泡破掉。" };
            yield return new SoundRecipe { Id = "bar_hot_water", Loop = true, Render = _ => HotWater(),
                Method = "熱水出水管出水（4 秒無縫循環，約 15 g/s 落進杯子）：比細口壺粗的水柱（氣泡多、比較低的咕嚕）＋快滾的水帶出來的一點蒸氣嘶聲＋杯子的共鳴。" };
            yield return new SoundRecipe { Id = "bar_milk_bottle", Loop = true, Render = _ => MilkBottle(),
                Method = "牛奶從瓶子倒進奶缸（4 秒無縫循環，約 40 g/s）：瓶口一下一下吸進空氣的「咕嚕、咕嚕」（約 5 次／秒、瓶身的低共鳴）＋牛奶落進不鏽鋼奶缸（金屬的共鳴，越滿越高）。" };
            yield return new SoundRecipe { Id = "bar_spoon_stir", Loop = true, Render = _ => SpoonStir(),
                Method = "攪拌匙在瓷杯裡攪（4 秒無縫循環，一秒 2.5 圈）：匙碰到杯壁的輕「叮」（每圈一到兩下、瓷杯的 2–6 kHz）＋杯裡液體的漩渦聲。" };
            yield return new SoundRecipe { Id = "bar_order_bell", Render = _ => OrderBell(),
                Method = "新點單的輕鈴（0.5 秒）：很短、很輕的一聲（1.76 kHz 的小鐘，0.15 秒就散，不像收銀機也不像出杯的鈴；自己做的音色）。" };
            yield return new SoundRecipe { Id = "bar_case_open", Render = _ => CaseDoor(true),
                Method = "甜點櫃的拉門拉開（0.7 秒）：玻璃門在不鏽鋼軌道上滑的滾輪聲、玻璃輕輕晃、拉到底碰到擋塊。" };
            yield return new SoundRecipe { Id = "bar_case_close", Render = _ => CaseDoor(false),
                Method = "甜點櫃的拉門關上（0.7 秒）：滑回去的滾輪聲、關到底碰到門框的「叩」和玻璃的晃。" };
            yield return new SoundRecipe { Id = "bar_cappa_saucer", Variants = 2, Render = v => CappaSaucer(v),
                Method = "卡布杯連杯碟放下（0.5 秒，2 個變化）：杯碟碰到檯面（比杯子低、寬的瓷）＋杯子在杯碟上輕輕「喀啦」兩下（瓷器碰瓷器）。" };
            yield return new SoundRecipe { Id = "bar_milk_pour", Loop = true, Render = _ => MilkPour(),
                Method = "牛奶倒進杯子（4 秒無縫循環）：比水黏、有泡沫：氣泡很快就停、低的咕嚕多，拿鐵杯的共鳴（約 700 Hz）。" };
            yield return new SoundRecipe { Id = "bar_pitcher_tap", Variants = 2, Render = v => PitcherTap(v),
                Method = "奶缸在檯面上輕敲（0.4 秒，2 個變化）：不鏽鋼奶缸的「噹」被裡面的牛奶壓住（很快散掉）＋檯面的悶響。" };
            yield return new SoundRecipe { Id = "bar_ice_glass", Render = _ => IceGlass(),
                Method = "冰塊倒進玻璃杯（1.0 秒）：四顆冰塊撞到杯底和杯壁的玻璃「叮」（1.35、3.3、5.9 kHz，越後面越悶：冰塊壓著杯子）＋冰塊互撞的「喀」。" };
            yield return new SoundRecipe { Id = "bar_fridge_open", Render = _ => FridgeOpen(),
                Method = "小冰箱的門打開（0.8 秒）：門封條被拉開的「啵」（低的壓力變化＋橡膠撕開的細碎聲）、門轉開的一點點風。" };
            yield return new SoundRecipe { Id = "bar_fridge_close", Render = _ => FridgeClose(),
                Method = "小冰箱的門關上（0.7 秒）：門的悶「碰」、裡面的瓶罐輕輕晃一下、封條吸住的「噗」。" };
            yield return new SoundRecipe { Id = "bar_plate_counter", Variants = 2, Render = v => PlateOn(v),
                Method = "蛋糕盤放到檯面（0.5 秒，2 個變化）：瓷盤比杯子薄、寬：比較亮、比較長的「鏗」＋檯面的悶響、邊緣再輕碰一下。" };
        }

        // ===================================================================================
        // 家族：同一台機器的幾段用同一個增益
        // ===================================================================================

        static readonly Dictionary<string, string[]> FamilyParts = new Dictionary<string, string[]>
        {
            { "ek43_a", new[] { "start", "idle", "grind", "last", "stop" } },
            { "ek43_b", new[] { "start", "idle", "grind", "last", "stop" } },
            { "e80s_a", new[] { "start", "grind", "stop", "dose" } },
            { "e80s_b", new[] { "start", "grind", "stop", "dose" } },
            { "pour", new[] { "low_a", "mid_a", "high_a", "low_b", "mid_b", "high_b", "bloom", "start", "stop" } },
            { "server", new[] { "stream_0", "stream_1", "stream_2", "drop_0", "drop_1", "drop_2", "drop_3", "drop_4", "drop_5" } },
            { "strada", new[] { "valve", "pump_a", "pump_b", "pumpstart_b", "pumpstop_b", "line", "release" } },
            { "cup", new[] { "stream", "drips" } },
            { "leva", new[] { "pull_a", "pull_b", "rise", "top" } },
            { "steam", new[] { "purge", "stretch", "roll", "spit", "deep", "off" } },
        };

        static readonly Dictionary<string, double> _familyGain = new Dictionary<string, double>();

        /// <summary>這個家族的增益：全部的段算一次，最大的那一個取樣調到 −6 dBFS（段和段之間的大小照算出來的物理，不各自拉大）。</summary>
        internal static double FamilyGain(string family)
        {
            if (_familyGain.TryGetValue(family, out double g)) return g;
            double peak = 1e-9;
            foreach (string part in FamilyParts[family]) peak = Math.Max(peak, Synth.Peak(Raw(family, part)));
            g = Synth.DbToGain(SoundRecipes.PeakDb) / peak;
            _familyGain[family] = g;
            return g;
        }

        static SynthClip Fam(string family, string part, bool loop, double fadeIn = 0.002, double fadeOut = 0.02)
        {
            double g = FamilyGain(family);
            double[] x = Raw(family, part);
            if (loop) Synth.RemoveMean(x, 1);
            else
            {
                Synth.HighPassDc(x, 1);
                Synth.FadeIn(x, 1, Frames(fadeIn));
                Synth.FadeOut(x, 1, Frames(fadeOut));
            }
            for (int i = 0; i < x.Length; i++) x[i] *= g;
            return new SynthClip { Samples = x, Channels = 1, Loop = loop };
        }

        /// <summary>還沒乘家族增益的一段（試聽的示範也用這個）。</summary>
        internal static double[] Raw(string family, string part)
        {
            switch (family)
            {
                case "ek43_a": return Ek43(Ek43A, "a", part);
                case "ek43_b": return Ek43(Ek43B, "b", part);
                case "e80s_a": return E80(E80A, "a", part);
                case "e80s_b": return E80(E80B, "b", part);
                case "pour": return PourPart(part);
                case "server": return ServerPart(part);
                case "strada": return StradaPart(part);
                case "cup": return CupPart(part);
                case "leva": return LevaPart(part);
                case "steam": return SteamPart(part);
            }
            throw new ArgumentException(family + "/" + part);
        }

        // ===================================================================================
        // 共用的小工具
        // ===================================================================================

        static void Put(double[] into, double[] x, double at, double gain) => Synth.Add(into, x, Frames(at), gain);

        static SynthClip OneShot(double[] x, double fadeOut = 0.02) => AmbienceKit.FinishOneShot(x, fadeOut, SoundRecipes.PeakDb);

        /// <summary>一條連續的層：循環時用 <see cref="AmbienceKit.LoopSignal"/>（接縫等功率淡接），單次時直接算。sample(i)：第 i 個取樣（環上的位置）。</summary>
        static double[] Layer(int n, bool loop, Func<int, double> sample)
        {
            if (loop) return AmbienceKit.LoopSignal(n, Math.Min(Frames(0.4), n / 4), Frames(0.3), sample);
            var x = new double[n];
            for (int i = 0; i < n; i++) x[i] = sample(i);
            return x;
        }

        static readonly Dictionary<string, double> _refRms = new Dictionary<string, double>();

        /// <summary>粉紅雜訊一條帶（lo–hi）的 RMS（1 秒的樣本量一次、記起來）：層的大小用絕對的數字定，段和段之間才對得上。</summary>
        static double BandRms(double lo, double hi, bool steep)
        {
            string key = "b" + lo + "|" + hi + "|" + steep;
            if (_refRms.TryGetValue(key, out double r)) return r;
            var b = new AmbienceKit.Band(new SynthRandom(12345UL), lo, hi, steep);
            for (int i = 0; i < Frames(0.2); i++) b.Next();
            double s = 0.0;
            int n = Frames(1.0);
            for (int i = 0; i < n; i++)
            {
                double v = b.Next();
                s += v * v;
            }
            r = Math.Sqrt(s / n);
            _refRms[key] = r;
            return r;
        }

        /// <summary>RMS 是 1 的粉紅雜訊帶。</summary>
        sealed class NBand
        {
            readonly AmbienceKit.Band _b;
            readonly double _g;

            public NBand(SynthRandom rng, double lo, double hi, bool steep = false)
            {
                _b = new AmbienceKit.Band(rng, lo, hi, steep);
                _g = 1.0 / BandRms(lo, hi, steep);
            }

            public double Next() => _b.Next() * _g;
        }

        /// <summary>碎裂聲（<see cref="AmbienceKit.Crackle"/>）：level 是「每秒 rateRef 下時的 RMS」，換算一次記起來。</summary>
        static void Crack(double[] into, SynthRandom rng, double start, double seconds, Func<double, double> rate, Func<double, double> level,
            double center, double q, bool loop, double rateRef)
        {
            string key = "c" + center + "|" + q + "|" + rateRef;
            if (!_refRms.TryGetValue(key, out double r))
            {
                var buf = new double[Frames(1.0)];
                AmbienceKit.Crackle(buf, new SynthRandom(777UL), 0.0, 1.0, t => rateRef, t => 1.0, center, q, true);
                r = Math.Max(1e-9, Synth.Rms(buf));
                _refRms[key] = r;
            }
            double g = 1.0 / r;
            AmbienceKit.Crackle(into, rng, start, seconds, rate, t => level(t) * g, center, q, loop);
        }

        /// <summary>通電：onAt 秒到 offAt 秒是 1，兩端 10 毫秒的餘弦。</summary>
        internal static double[] Gate(int n, double onAt, double offAt)
        {
            var g = new double[n];
            for (int i = 0; i < n; i++) g[i] = Synth.Swell(i / SR - onAt, 0.01, offAt - onAt, 0.01);
            return g;
        }

        /// <summary>循環用的轉速（對 baseHz 的比例）：平均 s0 調到「一個循環剛好整數圈」，加上整數個週期的小晃動（環上連續）。</summary>
        static double[] LoopRate(double baseHz, double s0, double seconds, double wobble, string id)
        {
            int n = Frames(seconds);
            double s = AmbienceKit.LoopHz(baseHz * s0, seconds) / baseHz;
            var rng = SynthRandom.For(id, 0, "wobble");
            double f1 = AmbienceKit.LoopHz(1.1, seconds), f2 = AmbienceKit.LoopHz(2.6, seconds);
            double q1 = rng.NextDouble() * Synth.TwoPi, q2 = rng.NextDouble() * Synth.TwoPi;
            var r = new double[n];
            for (int i = 0; i < n; i++)
            {
                double t = i / SR;
                r[i] = s * (1.0 + wobble * (0.6 * Math.Sin(Synth.TwoPi * f1 * t + q1) + 0.4 * Math.Sin(Synth.TwoPi * f2 * t + q2)));
            }
            return r;
        }

        static double[] Ones(int n, double v = 1.0)
        {
            var x = new double[n];
            for (int i = 0; i < n; i++) x[i] = v;
            return x;
        }

        /// <summary>整段加上一個（或兩個）共鳴（帶通，Q 5、6）：下壺、杯子。</summary>
        internal static double[] Resonate(double[] x, double hz, double amount, bool loop)
        {
            var y = (double[])x.Clone();
            var z = (double[])x.Clone();
            Biquad b1 = Biquad.BandPass(hz, 5.0), b2 = Biquad.BandPass(hz * 2.4, 6.0);
            if (loop)
            {
                AmbienceKit.FilterLoop(y, v => b1.Process(v));
                AmbienceKit.FilterLoop(z, v => b2.Process(v));
            }
            else
            {
                for (int i = 0; i < x.Length; i++)
                {
                    y[i] = b1.Process(y[i]);
                    z[i] = b2.Process(z[i]);
                }
            }
            var r = new double[x.Length];
            for (int i = 0; i < x.Length; i++) r[i] = x[i] + amount * (1.4 * y[i] + 0.6 * z[i]);
            return r;
        }

        // ===================================================================================
        // 磨豆機：感應馬達＋刀盤＋豆子
        // ===================================================================================

        internal sealed class Motor
        {
            public double Rpm;
            /// <summary>轉速的 1、2、3… 倍（轉動本身的不平衡）的大小。</summary>
            public double[] Harm;
            /// <summary>轉子的槽數、轉子槽諧波（槽數 × 轉速，跟著轉速走：感應馬達的「嗚——」）的大小。</summary>
            public int Bars;
            public double Rsh;
            /// <summary>風扇的葉片數、葉片通過的聲音。</summary>
            public int Blades;
            public double Fan;
            /// <summary>電源兩倍頻（100 Hz）一族的電磁嗡：只有通電時有、不跟著轉速。</summary>
            public double Hum;
            public double AirLo, AirHi, Air;
            /// <summary>豆子：三個頻帶的碎裂聲（主、細、粗）、粗的沙沙。</summary>
            public double CrunchHz, Crunch, GritHz, Grit, Chunk, Rasp;
            /// <summary>磨豆時轉速掉多少（比例）、起動到全速的秒數、關掉後滑到停的秒數。</summary>
            public double Drop, SpinUp, Coast;
        }

        internal static readonly Motor Ek43A = new Motor
        {
            Rpm = Ek43Rpm, Harm = new[] { 0.010, 0.014, 0.008, 0.006, 0.004 }, Bars = 28, Rsh = 0.014, Blades = 11, Fan = 0.010, Hum = 0.012,
            AirLo = 150.0, AirHi = 3500.0, Air = 0.040, CrunchHz = 2600.0, Crunch = 0.050, GritHz = 5200.0, Grit = 0.022, Chunk = 0.035, Rasp = 0.030,
            Drop = 0.05, SpinUp = 1.1, Coast = 3.2,
        };

        internal static readonly Motor Ek43B = new Motor
        {
            Rpm = Ek43Rpm, Harm = new[] { 0.008, 0.011, 0.006, 0.004, 0.003 }, Bars = 28, Rsh = 0.009, Blades = 11, Fan = 0.007, Hum = 0.010,
            AirLo = 150.0, AirHi = 4000.0, Air = 0.030, CrunchHz = 2600.0, Crunch = 0.085, GritHz = 5200.0, Grit = 0.045, Chunk = 0.040, Rasp = 0.050,
            Drop = 0.05, SpinUp = 1.1, Coast = 3.2,
        };

        internal static readonly Motor E80A = new Motor
        {
            Rpm = E80Rpm, Harm = new[] { 0.007, 0.010, 0.006, 0.004 }, Bars = 22, Rsh = 0.012, Blades = 7, Fan = 0.008, Hum = 0.011,
            AirLo = 200.0, AirHi = 5000.0, Air = 0.035, CrunchHz = 3400.0, Crunch = 0.060, GritHz = 6500.0, Grit = 0.040, Chunk = 0.018, Rasp = 0.040,
            Drop = 0.06, SpinUp = 0.35, Coast = 1.2,
        };

        internal static readonly Motor E80B = new Motor
        {
            Rpm = E80Rpm, Harm = new[] { 0.006, 0.008, 0.005, 0.003 }, Bars = 22, Rsh = 0.008, Blades = 7, Fan = 0.006, Hum = 0.009,
            AirLo = 200.0, AirHi = 5500.0, Air = 0.030, CrunchHz = 3400.0, Crunch = 0.085, GritHz = 6500.0, Grit = 0.055, Chunk = 0.020, Rasp = 0.055,
            Drop = 0.06, SpinUp = 0.35, Coast = 1.2,
        };

        /// <summary>
        /// 照「通電、豆子」算轉速（對空轉的比例）：起動時加速度有上限（約 SpinUp 秒到全速）；豆子進來轉速往下掉（0.12 秒的落差）；
        /// 關掉後照摩擦慢慢停（約 Coast 秒；有豆子卡著時快很多）。
        /// </summary>
        internal static double[] SimSpeed(Motor m, double[] power, double[] load, double s0)
        {
            int n = power.Length;
            var s = new double[n];
            double v = s0, dt = 1.0 / SR;
            for (int i = 0; i < n; i++)
            {
                double l = load[i];
                if (power[i] > 0.5)
                {
                    double target = 1.0 - m.Drop * l;
                    if (v < target) v = Math.Min(target, v + dt * (target - v + 0.25) / (0.6 * m.SpinUp));
                    else v += dt * (target - v) / 0.12;
                }
                else v = Math.Max(0.0, v - dt * (0.24 + 2.4 * v) * (1.0 + 2.0 * l) / m.Coast);
                s[i] = v;
            }
            return s;
        }

        /// <summary>
        /// 磨豆機的聲音（單聲道）。speed：轉速（對空轉的比例）；power：通電（0–1）；load：豆子（0–1）。loop：整段是一個環（轉速要是 <see cref="LoopRate"/> 的）。
        /// 轉動的聲音（轉速的倍數、轉子槽、風扇）用同一個轉子的相位算，所以豆子把轉速拖慢時它們一起往下滑；電源的 100 Hz 一族不跟著轉速。
        /// </summary>
        internal static double[] Grinder(Motor m, string id, double[] speed, double[] power, double[] load, bool loop)
        {
            int n = speed.Length;
            double seconds = (double)n / SR;
            var rng = SynthRandom.For(id, 0, "motor");
            var x = new double[n];
            var rotPhase = new double[n];
            double fr = m.Rpm / 60.0, rot = 0.0, hum = 2.0 * MainsHz;
            var hp = new double[m.Harm.Length];
            for (int k = 0; k < hp.Length; k++) hp[k] = rng.NextDouble() * Synth.TwoPi;
            double p1 = rng.NextDouble() * Synth.TwoPi, p2 = rng.NextDouble() * Synth.TwoPi, p3 = rng.NextDouble() * Synth.TwoPi;
            for (int i = 0; i < n; i++)
            {
                double t = i / SR, s = speed[i], p = power[i], l = load[i];
                rot += fr * s / SR;
                double a = Synth.TwoPi * (rot - Math.Floor(rot));
                rotPhase[i] = a;
                double ss = s * s;
                double v = 0.0;
                for (int k = 0; k < m.Harm.Length; k++) v += m.Harm[k] * Math.Sin((k + 1) * a + hp[k]);
                v *= ss;
                // 轉子槽的諧波（槽數 × 轉速）和 ±100 Hz 的旁帶：要有電流才有（關掉時馬上沒了）
                double side = Synth.TwoPi * hum * t;
                double rsh = m.Bars * a;
                v += m.Rsh * s * p * (Math.Sin(rsh + p1) + 0.45 * Math.Sin(rsh - side + p2) + 0.3 * Math.Sin(rsh + side + p3));
                // 風扇的葉片
                v += m.Fan * ss * (Math.Sin(m.Blades * a + p2) + 0.35 * Math.Sin(2 * m.Blades * a + p3));
                // 電磁的嗡：豆子多、起動的大電流時大
                double h = Math.Sin(side + p1) + 0.4 * Math.Sin(2.0 * side + p2) + 0.18 * Math.Sin(3.0 * side + p3);
                v += m.Hum * p * (0.7 + 0.5 * l + 1.5 * Math.Max(0.0, 0.9 - s)) * h;
                x[i] = v;
            }
            // 空氣（風扇、刀盤攪動的空氣）：大小 ∝ 轉速^2.5
            var air = new NBand(SynthRandom.For(id, 0, "air"), m.AirLo, m.AirHi);
            double[] airL = Layer(n, loop, i => air.Next() * Math.Pow(speed[i], 2.5) * m.Air);
            // 豆子：粗的沙沙（跟著刀盤一圈一圈地起伏）＋三個頻帶的碎裂聲
            var rasp = new NBand(SynthRandom.For(id, 0, "rasp"), 600.0, 7000.0);
            double[] raspL = Layer(n, loop, i => rasp.Next() * load[i] * Math.Min(1.0, speed[i] / 0.6) * m.Rasp * (0.8 + 0.2 * Math.Sin(rotPhase[i])));
            var crunch = new double[n];
            Func<double, double> lr = t =>
            {
                int i = Math.Min(n - 1, Math.Max(0, (int)(t * SR)));
                return load[i] * Math.Min(1.0, speed[i] / 0.6);
            };
            Crack(crunch, SynthRandom.For(id, 0, "crunch"), 0.0, seconds, t => 2600.0 * lr(t), t => m.Crunch * lr(t), m.CrunchHz, 1.4, loop, 2600.0);
            Crack(crunch, SynthRandom.For(id, 0, "grit"), 0.0, seconds, t => 1800.0 * lr(t), t => m.Grit * lr(t), m.GritHz, 2.0, loop, 1800.0);
            Crack(crunch, SynthRandom.For(id, 0, "chunk"), 0.0, seconds, t => 220.0 * lr(t), t => m.Chunk * lr(t), 750.0, 1.2, loop, 220.0);
            for (int i = 0; i < n; i++) x[i] += airL[i] + raspL[i] + crunch[i];
            return x;
        }

        static double[] GrinderLoop(Motor m, string id, double seconds, double load)
        {
            int n = Frames(seconds);
            double[] s = LoopRate(m.Rpm / 60.0, 1.0 - m.Drop * load, seconds, load > 0 ? 0.004 : 0.0008, id);
            var l = new double[n];
            if (load > 0)
            {
                var rng = SynthRandom.For(id, 0, "load");
                double f1 = AmbienceKit.LoopHz(0.8, seconds), f2 = AmbienceKit.LoopHz(2.3, seconds);
                double q1 = rng.NextDouble() * Synth.TwoPi, q2 = rng.NextDouble() * Synth.TwoPi;
                for (int i = 0; i < n; i++)
                {
                    double t = i / SR;
                    l[i] = Synth.Clamp01(load + 0.06 * Math.Sin(Synth.TwoPi * f1 * t + q1) + 0.04 * Math.Sin(Synth.TwoPi * f2 * t + q2));
                }
            }
            return Grinder(m, id, s, Ones(n), l, true);
        }

        /// <summary>最後幾顆豆子：一顆一顆被咬碎的「喀」，越來越稀（不含馬達，疊在空轉上）。</summary>
        internal static double[] LastBeans(Motor m, string id, double seconds)
        {
            int n = Frames(seconds);
            var x = new double[n];
            var rng = SynthRandom.For(id, 0, "last");
            double t = 0.02;
            while (t < seconds - 0.1)
            {
                double u = t / seconds;
                double[] c = FoleySynth.Unit(FoleySynth.Modes(rng, 8, 900.0, 7000.0, 0.003, 0.0002, 0.03, 0.2, 0.6));
                Put(x, c, t, m.Crunch * 5.0 * rng.Range(0.4, 1.0) * (1.0 - 0.7 * u));
                t += rng.Range(0.03, 0.09) * (1.0 + 2.5 * u);
            }
            return x;
        }

        static double[] Ek43(Motor m, string ver, string part)
        {
            string id = "bar_ek43_" + part + "_" + ver;
            switch (part)
            {
                case "start":
                {
                    int n = Frames(1.8);
                    double[] p = Gate(n, 0.03, 99.0), l = new double[n];
                    return Grinder(m, id, SimSpeed(m, p, l, 0.0), p, l, false);
                }
                case "idle": return GrinderLoop(m, id, 4.0, 0.0);
                case "grind": return GrinderLoop(m, id, 4.0, 0.9);
                case "last": return LastBeans(m, id, 1.0);
                case "stop":
                {
                    int n = Frames(3.6);
                    double[] p = new double[n], l = new double[n];
                    return Grinder(m, id, SimSpeed(m, p, l, 1.0), p, l, false);
                }
            }
            throw new ArgumentException(part);
        }

        static double[] E80(Motor m, string ver, string part)
        {
            string id = "bar_e80s_" + part + "_" + ver;
            switch (part)
            {
                case "start":
                {
                    int n = Frames(0.6);
                    double[] p = Gate(n, 0.02, 99.0), l = new double[n];
                    for (int i = 0; i < n; i++) l[i] = 0.9 * Synth.Smoothstep(0.05, 0.15, i / SR);
                    return Grinder(m, id, SimSpeed(m, p, l, 0.0), p, l, false);
                }
                case "grind": return GrinderLoop(m, id, 4.0, 0.9);
                case "stop":
                {
                    int n = Frames(1.0);
                    double[] p = new double[n], l = Ones(n, 0.9);
                    return Grinder(m, id, SimSpeed(m, p, l, 1.0 - m.Drop * 0.9), p, l, false);
                }
                case "dose":
                {
                    double grind = DoseG / E80GramsPerSecond;
                    int n = Frames(0.15 + grind + 1.0);
                    double[] p = Gate(n, 0.02, 0.15 + grind), l = new double[n];
                    for (int i = 0; i < n; i++) l[i] = 0.9 * Synth.Smoothstep(0.05, 0.15, i / SR);
                    return Grinder(m, id, SimSpeed(m, p, l, 0.0), p, l, false);
                }
            }
            throw new ArgumentException(part);
        }

        // ===================================================================================
        // 水：注水、下壺、杯子
        // ===================================================================================

        /// <summary>
        /// 水柱落進水裡（或濕的粉層）：Minnaert 的氣泡（水柱把空氣捲進去，半徑 r 毫米約 3.26/r kHz）＋水花的寬頻＋水量大時的大氣泡「咕嚕」。
        /// flow：每秒幾公克；height：落差（公尺，衝擊的能量 ∝ 落差）；foam：泡沫或粉層的阻尼（0 清水 … 1 很厚的泡沫：氣泡很快就停、高頻少）。
        /// </summary>
        internal static double[] Water(string id, double seconds, Func<double, double> flow, double height, double foam, bool loop, double flowMax)
        {
            int n = Frames(seconds);
            var x = new double[n];
            double e = height / PourHeight;
            var rng = SynthRandom.For(id, 0, "water");
            double rMax = 0.8 + 0.22 * flowMax;
            AmbienceKit.Bubbles(x, rng, 0.0, seconds, t => 150.0 * flow(t) * Math.Pow(e, 0.7), t => 0.35 * Math.Sqrt(e), 0.3, rMax,
                0.06 * (1.0 + 2.2 * foam), 0.14 * (1.0 + 2.2 * foam), 0.12, loop);
            if (flowMax > 3.0)
                AmbienceKit.Bubbles(x, SynthRandom.For(id, 0, "gloop"), 0.0, seconds, t => 4.0 * Math.Max(0.0, flow(t) - 3.0), t => 0.5 * (1.0 - 0.5 * foam),
                    2.5, 6.0, 0.1 * (1.0 + foam), 0.2 * (1.0 + foam), 0.08, loop);
            // 水花：寬頻，跟著水柱斷開的節奏粗糙地起伏（整數個週期：環上連續）
            var splash = new NBand(SynthRandom.For(id, 0, "splash"), 250.0, 6500.0 * (1.0 - 0.45 * foam));
            double f1 = AmbienceKit.LoopHz(11.0, seconds), f2 = AmbienceKit.LoopHz(17.0, seconds), f3 = AmbienceKit.LoopHz(29.0, seconds);
            double q1 = rng.NextDouble() * Synth.TwoPi, q2 = rng.NextDouble() * Synth.TwoPi, q3 = rng.NextDouble() * Synth.TwoPi;
            double[] sp = Layer(n, loop, i =>
            {
                double t = i / SR;
                double rough = 0.5 * Math.Sin(Synth.TwoPi * f1 * t + q1) + 0.3 * Math.Sin(Synth.TwoPi * f2 * t + q2) + 0.2 * Math.Sin(Synth.TwoPi * f3 * t + q3);
                return splash.Next() * 0.05 * Math.Sqrt(Math.Max(0.0, flow(t)) / 5.0) * Math.Sqrt(e) * (1.0 + 0.4 * rough);
            });
            for (int i = 0; i < n; i++) x[i] += sp[i];
            // 粉層的泡沫（二氧化碳）：很細的嘶
            if (foam > 0.3) Crack(x, SynthRandom.For(id, 0, "fizz"), 0.0, seconds, t => 400.0 * foam, t => 0.006 * foam, 7000.0, 2.0, loop, 400.0);
            return x;
        }

        /// <summary>
        /// 一滴：撞擊＋捲進去的一顆氣泡（往上滑的「叮」，Pumphrey 和 Crum 的那種）＋容器的共鳴（resHz，0 = 沒有）。fill &lt; 0.03：乾的玻璃底，只有很短的「滴」。
        /// </summary>
        internal static void AddDrip(double[] x, SynthRandom rng, int at, double fill, double size, double resHz)
        {
            if (fill < 0.03)
            {
                double[] tick = FoleySynth.Unit(FoleySynth.Modes(rng, 10, 2200.0, 9000.0, 0.004, 0.0002, 0.05));
                Synth.Add(x, tick, at, 0.35 * size);
            }
            else
            {
                double[] imp = FoleySynth.Burst(rng, 0.01, 0.0003, 0.0015, 900.0, 9000.0);
                Synth.Add(x, FoleySynth.Unit(imp), at, 0.2 * size);
                AmbienceKit.AddBubble(x, at + Frames(0.003), rng.Range(0.8, 1.5), 0.6 * size, rng.Range(0.025, 0.045), rng.Range(0.3, 0.6), false);
            }
            if (resHz > 0.0)
            {
                double ph = rng.NextDouble() * Synth.TwoPi;
                int m = Frames(0.15);
                for (int i = 0; i < m && at + i < x.Length; i++)
                {
                    double t = i / SR;
                    x[at + i] += (fill < 0.03 ? 0.02 : 0.05) * size * Synth.Strike(t, 0.001, 0.02) * Math.Sin(Synth.TwoPi * resHz * t + ph);
                }
            }
        }

        static double[] PourPart(string part)
        {
            string id = "bar_pour_" + part;
            switch (part)
            {
                case "low_a": return Water(id, 6.0, t => PourLowFlow, PourHeight, 0.7, true, PourLowFlow);
                case "mid_a": return Water(id, 6.0, t => PourMidFlow, PourHeight, 0.7, true, PourMidFlow);
                case "high_a": return Water(id, 6.0, t => PourHighFlow, PourHeight, 0.7, true, PourHighFlow);
                case "low_b": return Water(id, 6.0, t => PourLowFlow, PourHeight, 0.15, true, PourLowFlow);
                case "mid_b": return Water(id, 6.0, t => PourMidFlow, PourHeight, 0.15, true, PourMidFlow);
                case "high_b": return Water(id, 6.0, t => PourHighFlow, PourHeight, 0.15, true, PourHighFlow);
                case "bloom": return Bloom(id, 6.0);
                case "start":
                {
                    int n = Frames(0.4);
                    double[] w = Water(id, 0.4, t => PourMidFlow * (1.0 + 1.5 * Math.Exp(-t / 0.06)), PourHeight, 0.45, false, PourMidFlow);
                    double[] hit = FoleySynth.Burst(SynthRandom.For(id, 0, "hit"), 0.12, 0.002, 0.035, 300.0, 5000.0);
                    Put(w, FoleySynth.Unit(hit), 0.0, 0.06);
                    for (int i = 0; i < n; i++) w[i] *= 1.0 - Synth.Smoothstep(0.25, 0.4, i / SR) * 0.6;
                    return w;
                }
                case "stop":
                {
                    double[] w = Water(id, 0.9, t => PourMidFlow * Math.Max(0.0, 1.0 - t / 0.3), PourHeight, 0.45, false, PourMidFlow);
                    var rng = SynthRandom.For(id, 0, "drops");
                    foreach (double at in new[] { 0.36, 0.52, 0.74 }) AddDrip(w, rng, Frames(at), 0.5, 0.18, 0.0);
                    return w;
                }
            }
            throw new ArgumentException(part);
        }

        /// <summary>悶蒸：少量的水落在乾的粉上——粉吸水的細碎「沙沙」、低的「噗」、二氧化碳的細嘶、很少的氣泡。</summary>
        static double[] Bloom(string id, double seconds)
        {
            int n = Frames(seconds);
            var x = new double[n];
            Crack(x, SynthRandom.For(id, 0, "patter"), 0.0, seconds, t => 1400.0, t => 0.025, 2500.0, 0.9, true, 1400.0);
            Crack(x, SynthRandom.For(id, 0, "fizz"), 0.0, seconds, t => 900.0, t => 0.010, 6500.0, 1.5, true, 900.0);
            var thud = new NBand(SynthRandom.For(id, 0, "thud"), 150.0, 1200.0);
            double f1 = AmbienceKit.LoopHz(7.0, seconds), q1 = 0.3;
            double[] th = Layer(n, true, i => thud.Next() * 0.012 * (1.0 + 0.4 * Math.Sin(Synth.TwoPi * f1 * i / SR + q1)));
            for (int i = 0; i < n; i++) x[i] += th[i];
            AmbienceKit.Bubbles(x, SynthRandom.For(id, 0, "bub"), 0.0, seconds, t => 90.0, t => 0.2, 0.4, 1.4, 0.2, 0.4, 0.1, true);
            return x;
        }

        static double[] ServerPart(string part)
        {
            string id = "bar_server_" + part;
            int k = part[part.Length - 1] - '0';
            if (part.StartsWith("stream", StringComparison.Ordinal))
            {
                double fill = ServerFills[k];
                double h = 0.11 - 0.08 * fill;   // 濾杯的出口在瓶口；液面越高落差越短
                double[] w = Water(id, 6.0, t => 3.0, h, 0.35, true, 3.0);
                return Resonate(w, ServerResonanceHz(fill), 1.1, true);
            }
            double f = DropFills[k];
            var x = new double[Frames(0.25)];
            AddDrip(x, SynthRandom.For(id, 0, "drop"), Frames(0.005), f, 1.0, ServerResonanceHz(f));
            return x;
        }

        static double[] CupPart(string part)
        {
            string id = "bar_espresso_" + part;
            if (part == "stream")
            {
                double[] w = Water(id, 4.0, t => 1.6, 0.07, 0.75, true, 1.6);
                return Resonate(w, CupResonanceHz(0.3), 0.8, true);
            }
            var x = new double[Frames(2.5)];
            var rng = SynthRandom.For(id, 0, "drips");
            double at = 0.02, gap = 0.12;
            while (at < 2.3)
            {
                AddDrip(x, rng, Frames(at), 0.6, rng.Range(0.3, 0.45), CupResonanceHz(0.6));
                at += gap * rng.Range(0.8, 1.2);
                gap *= 1.35;
            }
            return x;
        }

        // ===================================================================================
        // 義式機：Strada X（撥桿、幫浦）、Leva X（拉霸）
        // ===================================================================================

        static double[] Solenoid(SynthRandom rng) => FoleySynth.Unit(FoleySynth.Hit(rng, 0.08, 0.0005,
            new[] { (1850.0, 1.0, 0.006), (3700.0, 0.6, 0.004), (5200.0, 0.3, 0.003), (160.0, 0.8, 0.012) }));

        /// <summary>齒輪泵（可變速的馬達帶一組齒輪）：齒輪咬合（齒數 × 轉速）、馬達的電氣頻率（4 對極）、水的寬頻；音高跟著轉速走。speed 對全速的比例。</summary>
        internal static double[] GearPump(string id, double[] speed, bool loop)
        {
            int n = speed.Length;
            var rng = SynthRandom.For(id, 0, "gear");
            var x = new double[n];
            double rot = 0.0;
            double p1 = rng.NextDouble() * Synth.TwoPi, p2 = rng.NextDouble() * Synth.TwoPi, p3 = rng.NextDouble() * Synth.TwoPi;
            double p4 = rng.NextDouble() * Synth.TwoPi, p5 = rng.NextDouble() * Synth.TwoPi, p6 = rng.NextDouble() * Synth.TwoPi;
            for (int i = 0; i < n; i++)
            {
                double s = speed[i];
                rot += GearPumpHz * s / SR;
                double a = Synth.TwoPi * (rot - Math.Floor(rot));
                double mesh = Math.Sin(GearTeeth * a + p1) + 0.45 * Math.Sin(2 * GearTeeth * a + p2) + 0.2 * Math.Sin(3 * GearTeeth * a + p3);
                double elec = Math.Sin(4 * a + p4) + 0.5 * Math.Sin(8 * a + p5);
                x[i] = 0.014 * Math.Pow(s, 1.5) * mesh + 0.007 * s * elec + 0.004 * s * s * Math.Sin(a + p6);
            }
            var hyd = new NBand(SynthRandom.For(id, 0, "hyd"), 150.0, 2500.0);
            var hiss = new NBand(SynthRandom.For(id, 0, "hiss"), 1500.0, 7000.0);
            double[] hl = Layer(n, loop, i => hyd.Next() * 0.018 * speed[i] * speed[i] + hiss.Next() * 0.005 * Math.Min(1.0, speed[i] * 1.5));
            for (int i = 0; i < n; i++) x[i] += hl[i];
            return x;
        }

        /// <summary>旋轉葉片泵（感應馬達 1450 rpm、5 片葉片）：葉片通過 121 Hz 一族、電源的 100 Hz、轉子槽的一點嗚、水的寬頻。</summary>
        internal static double[] VanePump(string id, double[] speed, double[] power, bool loop)
        {
            int n = speed.Length;
            var rng = SynthRandom.For(id, 0, "vane");
            var x = new double[n];
            double fr = VanePumpRpm / 60.0, rot = 0.0, hum = 2.0 * MainsHz;
            double p1 = rng.NextDouble() * Synth.TwoPi, p2 = rng.NextDouble() * Synth.TwoPi, p3 = rng.NextDouble() * Synth.TwoPi;
            double p4 = rng.NextDouble() * Synth.TwoPi, p5 = rng.NextDouble() * Synth.TwoPi;
            for (int i = 0; i < n; i++)
            {
                double t = i / SR, s = speed[i], p = power[i];
                rot += fr * s / SR;
                double a = Synth.TwoPi * (rot - Math.Floor(rot));
                double side = Synth.TwoPi * hum * t;
                double ss = s * s;
                x[i] = 0.012 * ss * (Math.Sin(5 * a + p1) + 0.5 * Math.Sin(10 * a + p2) + 0.25 * Math.Sin(15 * a + p3)) + 0.004 * ss * Math.Sin(a + p4)
                     + 0.014 * p * (1.0 + 1.2 * Math.Max(0.0, 0.9 - s)) * (Math.Sin(side + p5) + 0.4 * Math.Sin(2.0 * side + p1) + 0.18 * Math.Sin(3.0 * side + p2))
                     + 0.004 * s * p * Math.Sin(28 * a + p3);
            }
            var hyd = new NBand(SynthRandom.For(id, 0, "hyd"), 100.0, 1500.0);
            var hiss = new NBand(SynthRandom.For(id, 0, "hiss"), 1500.0, 7000.0);
            double[] hl = Layer(n, loop, i => hyd.Next() * 0.016 * speed[i] * speed[i] + hiss.Next() * 0.005 * speed[i]);
            for (int i = 0; i < n; i++) x[i] += hl[i];
            return x;
        }

        static double[] StradaPart(string part)
        {
            string id = "bar_strada_" + part;
            var rng = SynthRandom.For(id, 0, "fx");
            switch (part)
            {
                case "valve":
                {
                    int n = Frames(0.9);
                    var x = new double[n];
                    Put(x, Solenoid(rng), 0.01, 0.05);
                    var rush = new NBand(SynthRandom.For(id, 0, "rush"), 500.0, 6000.0);
                    for (int i = 0; i < n; i++)
                    {
                        double t = i / SR;
                        x[i] += rush.Next() * 0.03 * (Synth.Strike(t - 0.02, 0.03, 0.18) + 0.25 * Synth.Smoothstep(0.02, 0.2, t));
                    }
                    return x;
                }
                case "pump_a": return GearPump(id, LoopRate(GearPumpHz, 1.0, 4.0, 0.002, id), true);
                case "pump_b":
                {
                    int n = Frames(4.0);
                    return VanePump(id, LoopRate(VanePumpRpm / 60.0, 0.97, 4.0, 0.0015, id), Ones(n), true);
                }
                case "pumpstart_b":
                {
                    int n = Frames(0.6);
                    var s = new double[n];
                    for (int i = 0; i < n; i++) s[i] = 0.97 * (1.0 - Math.Pow(1.0 - Synth.Clamp01((i / SR - 0.01) / 0.2), 2.0));
                    return VanePump(id, s, Gate(n, 0.01, 99.0), false);
                }
                case "pumpstop_b":
                {
                    int n = Frames(0.6);
                    var s = new double[n];
                    for (int i = 0; i < n; i++) s[i] = 0.97 * Math.Pow(1.0 - Synth.Clamp01(i / SR / 0.35), 1.5);
                    return VanePump(id, s, new double[n], false);
                }
                case "line":
                {
                    int n = Frames(4.0);
                    var hiss = new NBand(SynthRandom.For(id, 0, "hiss"), 800.0, 6000.0);
                    double[] x = Layer(n, true, i => hiss.Next() * 0.008);
                    AmbienceKit.Bubbles(x, SynthRandom.For(id, 0, "bub"), 0.0, 4.0, t => 25.0, t => 0.05, 1.5, 3.0, 0.06, 0.12, 0.1, true);
                    return x;
                }
                case "release":
                {
                    int n = Frames(1.3);
                    var x = new double[n];
                    Put(x, Solenoid(rng), 0.01, 0.05);
                    var ps = new NBand(SynthRandom.For(id, 0, "pssh"), 700.0, 7500.0);
                    for (int i = 0; i < n; i++)
                    {
                        double t = i / SR;
                        x[i] += ps.Next() * 0.025 * Synth.Strike(t - 0.02, 0.006, 0.12);
                    }
                    Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.002, new[] { (90.0, 1.0, 0.025), (190.0, 0.5, 0.015) })), 0.02, 0.025);
                    AmbienceKit.Bubbles(x, SynthRandom.For(id, 0, "tray"), 0.03, 0.9, t => 1200.0 * Math.Exp(-t / 0.18), t => 0.25, 0.5, 2.8, 0.05, 0.12, 0.1, false);
                    foreach (double at in new[] { 0.55, 0.78, 1.02 }) AddDrip(x, rng, Frames(at), 0.5, 0.3, 0.0);
                    return x;
                }
            }
            throw new ArgumentException(part);
        }

        static double[] LevaPart(string part)
        {
            string id = "bar_leva_" + part;
            var rng = SynthRandom.For(id, 0, "fx");
            switch (part)
            {
                case "pull_a":
                case "pull_b":
                {
                    bool a = part == "pull_a";
                    double mech = a ? 1.0 : 0.55, water = a ? 0.55 : 1.0;
                    int n = Frames(1.8);
                    var x = new double[n];
                    // 拉桿開始動：樞軸的「喀」、彈簧被壓的低的嘎吱
                    Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.12, 0.001, new[] { (420.0, 1.0, 0.03), (1150.0, 0.6, 0.02), (2600.0, 0.3, 0.01) })), 0.02, 0.045 * mech);
                    Put(x, FoleySynth.Unit(FoleySynth.Creak(rng, 0.9, 85.0, 0.25)), 0.08, 0.025 * mech);
                    // 活塞往上、鍋爐的熱水衝進汽缸：「咻——」和咕嚕
                    var rush = new NBand(SynthRandom.For(id, 0, "rush"), 400.0, 5000.0);
                    for (int i = 0; i < n; i++)
                    {
                        double t = i / SR;
                        x[i] += rush.Next() * 0.03 * water * Synth.Swell(t - 0.25, 0.25, 0.9, 0.4);
                    }
                    AmbienceKit.Bubbles(x, SynthRandom.For(id, 0, "gurgle"), 0.3, 0.9, t => 160.0, t => 0.2 * water, 1.2, 4.0, 0.06, 0.15, 0.1, false);
                    // 拉到底：卡住的「喀噠」、彈簧的低沉一下
                    Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.25, 0.0008, new[] { (1100.0, 1.0, 0.012), (2750.0, 0.7, 0.008), (5100.0, 0.4, 0.005), (180.0, 0.9, 0.05) })), 1.05, 0.06 * mech);
                    return x;
                }
                case "rise":
                {
                    const double seconds = 6.0;
                    int n = Frames(seconds);
                    var hiss = new NBand(SynthRandom.For(id, 0, "hiss"), 1200.0, 6000.0);
                    double[] x = Layer(n, true, i => hiss.Next() * 0.004);
                    foreach (double at in new[] { 0.4, 1.9, 3.1, 4.6 })
                    {
                        double[] c = FoleySynth.Unit(FoleySynth.Creak(rng, rng.Range(0.25, 0.5), rng.Range(70.0, 110.0), 0.1));
                        AmbienceKit.AddLoop(x, c, Frames(at), 0.012);
                        double[] tick = FoleySynth.Unit(FoleySynth.Hit(rng, 0.05, 0.0005, new[] { (rng.Range(1500.0, 2400.0), 1.0, 0.004) }));
                        AmbienceKit.AddLoop(x, tick, Frames(at + rng.Range(0.3, 0.6)), 0.008);
                    }
                    return x;
                }
                case "top":
                {
                    var x = new double[Frames(0.4)];
                    Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.3, 0.002, new[] { (180.0, 1.0, 0.03), (420.0, 0.7, 0.02), (900.0, 0.5, 0.012) })), 0.005, 0.12);
                    Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 8, 1500.0, 5000.0, 0.01, 0.0005, 0.15)), 0.008, 0.015);
                    return x;
                }
            }
            throw new ArgumentException(part);
        }

        // ===================================================================================
        // 蒸氣管
        // ===================================================================================

        static double[] SteamPart(string part)
        {
            string id = "bar_steam_" + part;
            var rng = SynthRandom.For(id, 0, "fx");
            switch (part)
            {
                case "purge":
                {
                    int n = Frames(1.1);
                    var x = new double[n];
                    var jet = new NBand(SynthRandom.For(id, 0, "jet"), 900.0, 11000.0);
                    Eq tilt = Eq.Peak(4500.0, 5.0, 0.8);
                    for (int i = 0; i < n; i++)
                    {
                        double t = i / SR;
                        x[i] = tilt.Process(jet.Next()) * 0.0144 * Synth.Swell(t - 0.03, 0.04, 0.75, 0.08);
                    }
                    Crack(x, SynthRandom.For(id, 0, "spit"), 0.03, 0.35, t => 500.0 * Math.Exp(-t / 0.12), t => 0.02, 3200.0, 1.0, false, 500.0);
                    Put(x, Solenoid(rng), 0.005, 0.02);
                    Put(x, Solenoid(rng), 0.8, 0.015);
                    return x;
                }
                case "stretch":
                {
                    const double seconds = 4.0;
                    int n = Frames(seconds);
                    // 一陣一陣的「嘶」：每 50–120 毫秒一下（5 毫秒起來、25–60 毫秒散），畫在環上
                    var env = new double[n];
                    double t0 = 0.0;
                    while (t0 < seconds)
                    {
                        double dur = rng.Range(0.012, 0.03), amp = rng.Range(0.5, 1.0);
                        var burst = new double[Frames(dur * 4.0)];
                        for (int i = 0; i < burst.Length; i++) burst[i] = amp * Synth.Strike(i / SR, 0.005, dur);
                        AmbienceKit.AddLoop(env, burst, Frames(t0), 1.0);
                        t0 += rng.Range(0.06, 0.15);
                    }
                    var hiss = new NBand(SynthRandom.For(id, 0, "hiss"), 1800.0, 10000.0);
                    var roar = new NBand(SynthRandom.For(id, 0, "roar"), 150.0, 900.0);
                    double[] x = Layer(n, true, i => hiss.Next() * 0.04 * (0.05 + Math.Min(1.3, env[i])) + roar.Next() * 0.008);
                    Crack(x, SynthRandom.For(id, 0, "tear"), 0.0, seconds, t => 1500.0, t => 0.02 * (0.2 + Math.Min(1.3, env[Math.Min(n - 1, (int)(t * SR))])), 5000.0, 1.5, true, 1500.0);
                    return x;
                }
                case "roll":
                {
                    const double seconds = 4.0;
                    int n = Frames(seconds);
                    var roar = new NBand(SynthRandom.For(id, 0, "roar"), 120.0, 1400.0, true);
                    var hiss = new NBand(SynthRandom.For(id, 0, "hiss"), 3000.0, 9000.0);
                    var whirlSrc = new AmbienceKit.Band(SynthRandom.For(id, 0, "whirl"), 200.0, 3000.0);
                    Biquad whirl = Biquad.BandPass(520.0, 3.0);
                    double f1 = AmbienceKit.LoopHz(9.0, seconds), f2 = AmbienceKit.LoopHz(14.0, seconds);
                    double[] x = Layer(n, true, i =>
                    {
                        double t = i / SR;
                        double rough = 0.6 * Math.Sin(Synth.TwoPi * f1 * t) + 0.4 * Math.Sin(Synth.TwoPi * f2 * t + 1.3);
                        return roar.Next() * 0.05 * (1.0 + 0.25 * rough) + whirl.Process(whirlSrc.Next()) * 0.5 + hiss.Next() * 0.008;
                    });
                    Crack(x, SynthRandom.For(id, 0, "pop"), 0.0, seconds, t => 60.0, t => 0.03, 300.0, 1.0, true, 60.0);
                    for (int i = 0; i < n; i++) x[i] *= 0.335;   // 和進氣的嘶嘶差不多大（遊戲裡都約 −45 dBA；真的也是同一個量級）
                    return x;
                }
                case "spit":
                {
                    const double seconds = 4.0;
                    int n = Frames(seconds);
                    // 忽大忽小（整數個週期）：管口一下碰到奶面一下離開
                    double f1 = AmbienceKit.LoopHz(3.0, seconds), f2 = AmbienceKit.LoopHz(7.0, seconds), f3 = AmbienceKit.LoopHz(11.0, seconds);
                    Func<double, double> unsteady = t => Math.Max(0.15, 0.55 + 0.3 * Math.Sin(Synth.TwoPi * f1 * t) + 0.25 * Math.Sin(Synth.TwoPi * f2 * t + 1.1) + 0.2 * Math.Sin(Synth.TwoPi * f3 * t + 2.3));
                    var jet = new NBand(SynthRandom.For(id, 0, "jet"), 1200.0, 10000.0);
                    double[] x = Layer(n, true, i => jet.Next() * 0.012 * (0.6 + 0.4 * unsteady(i / SR)));
                    Crack(x, SynthRandom.For(id, 0, "drops"), 0.0, seconds, t => 2500.0 * unsteady(t), t => 0.05 * unsteady(t), 3500.0, 0.9, true, 2500.0);
                    Crack(x, SynthRandom.For(id, 0, "slap"), 0.0, seconds, t => 90.0 * unsteady(t), t => 0.03, 700.0, 1.0, true, 90.0);
                    for (int i = 0; i < n; i++) x[i] *= 0.52;
                    return x;
                }
                case "deep":
                {
                    const double seconds = 4.0;
                    int n = Frames(seconds);
                    var roar = new NBand(SynthRandom.For(id, 0, "roar"), 80.0, 900.0, true);
                    Biquad lp1 = Biquad.LowPass(450.0, 0.707), lp2 = Biquad.LowPass(450.0, 0.707);
                    double f1 = AmbienceKit.LoopHz(6.0, seconds);
                    double[] x = Layer(n, true, i => lp2.Process(lp1.Process(roar.Next() * 0.037 * (1.0 + 0.15 * Math.Sin(Synth.TwoPi * f1 * i / SR)))));
                    return x;
                }
                case "off":
                {
                    int n = Frames(0.7);
                    var roar = new NBand(SynthRandom.For(id, 0, "roar"), 120.0, 1400.0, true);
                    var hiss = new NBand(SynthRandom.For(id, 0, "hiss"), 2000.0, 9000.0);
                    var x = new double[n];
                    for (int i = 0; i < n; i++)
                    {
                        double t = i / SR;
                        double e = Math.Exp(-t / 0.06);
                        x[i] = roar.Next() * 0.05 * e + hiss.Next() * 0.02 * e;
                    }
                    Put(x, Solenoid(rng), 0.05, 0.015);
                    AmbienceKit.Bubbles(x, SynthRandom.For(id, 0, "bub"), 0.08, 0.5, t => 60.0 * Math.Exp(-t / 0.2), t => 0.15, 2.0, 5.0, 0.1, 0.2, 0.08, false);
                    return x;
                }
            }
            throw new ArgumentException(part);
        }

        static SynthClip MilkPour()
        {
            double[] w = Water("bar_milk_pour", 4.0, t => 10.0, 0.05, 0.9, true, 10.0);
            return AmbienceKit.FinishMono(Resonate(w, 700.0, 0.5, true), -24.0, SoundRecipes.PeakDb);
        }

        // ===================================================================================
        // 手上的小動作（單次）
        // ===================================================================================

        static double[] Buf(double seconds) => new double[Frames(seconds)];

        static SynthClip PortafilterLock()
        {
            var rng = SynthRandom.For("bar_pf_lock", 0, "a");
            double[] x = Buf(0.8);
            // 耳朵滑進卡槽：金屬摩擦的細碎聲
            Put(x, FoleySynth.Unit(FoleySynth.Grains(rng, 0.25, t => 2500.0, t => Synth.Swell(t, 0.03, 0.25, 0.08), 0.0012,
                new[] { (2500.0, 2.0, 1.0), (5200.0, 3.0, 0.6) })), 0.0, 0.35);
            // 轉：橡膠墊圈的摩擦（低的嘎吱）＋布一樣的摩擦
            Put(x, FoleySynth.Unit(FoleySynth.Creak(rng, 0.3, 300.0, 0.1)), 0.22, 0.25);
            Put(x, FoleySynth.Unit(FoleySynth.Fabric(rng, 0.32, 0.05, 300.0, 3000.0)), 0.2, 0.2);
            // 鎖緊：重的黃銅的「喀」
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.3, 0.0008, new[] { (260.0, 0.8, 0.05), (740.0, 1.0, 0.03), (1650.0, 0.7, 0.02), (3100.0, 0.4, 0.01) }, 0.04)), 0.52, 1.0);
            return OneShot(x);
        }

        static SynthClip PortafilterUnlock()
        {
            var rng = SynthRandom.For("bar_pf_unlock", 0, "a");
            double[] x = Buf(0.8);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.25, 0.0008, new[] { (300.0, 0.8, 0.04), (850.0, 1.0, 0.025), (2000.0, 0.6, 0.015) })), 0.01, 1.0);
            Put(x, FoleySynth.Unit(FoleySynth.Burst(rng, 0.15, 0.003, 0.05, 1000.0, 4000.0)), 0.03, 0.25);
            Put(x, FoleySynth.Unit(FoleySynth.Creak(rng, 0.2, 320.0, 0.15)), 0.08, 0.18);
            Put(x, FoleySynth.Unit(FoleySynth.Grains(rng, 0.3, t => 2200.0, t => Synth.Swell(t, 0.05, 0.3, 0.12), 0.0012,
                new[] { (2400.0, 2.0, 1.0), (5000.0, 3.0, 0.5) })), 0.35, 0.3);
            return OneShot(x);
        }

        static SynthClip TampPress()
        {
            var rng = SynthRandom.For("bar_tamp_press", 0, "a");
            double[] x = Buf(0.4);
            Put(x, FoleySynth.Unit(FoleySynth.Grains(rng, 0.25, t => 900.0, t => Synth.Swell(t, 0.02, 0.25, 0.15), 0.002,
                new[] { (600.0, 1.0, 1.0), (1500.0, 1.5, 0.6) }, 5000.0)), 0.0, 0.5);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.004, new[] { (120.0, 1.0, 0.03), (260.0, 0.6, 0.02) })), 0.01, 1.0);
            return OneShot(x);
        }

        static SynthClip TampTap()
        {
            var rng = SynthRandom.For("bar_tamp_tap", 0, "a");
            double[] x = Buf(0.2);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.0004, new[] { (2400.0, 1.0, 0.012), (4800.0, 0.6, 0.008), (7000.0, 0.3, 0.005), (900.0, 0.7, 0.015) })), 0.0, 1.0);
            return OneShot(x);
        }

        static SynthClip Knock(int v)
        {
            var rng = SynthRandom.For("bar_knock", v, "a");
            double[] x = Buf(0.6);
            double f = rng.Range(0.92, 1.08);
            // 把手撞到包著橡膠的橫桿：悶的「咚」＋把手的金屬晃一下
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.3, 0.002, new[] { (110.0 * f, 1.0, 0.06), (240.0 * f, 0.7, 0.04), (520.0 * f, 0.4, 0.02) }, 0.08)), 0.0, 1.0);
            Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 10, 700.0, 2500.0, 0.03, 0.001, 0.3)), 0.002, 0.18);
            // 粉餅掉進桶裡：悶的「噗」和碎掉的沙沙
            double drop = 0.09 * rng.Range(0.9, 1.2);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.003, new[] { (85.0, 1.0, 0.04), (170.0, 0.6, 0.03) })), drop, 0.55);
            Put(x, FoleySynth.Unit(FoleySynth.Grains(rng, 0.15, t => 1500.0, t => Math.Exp(-t / 0.05), 0.0015,
                new[] { (800.0, 1.0, 1.0), (2500.0, 1.5, 0.5) }, 5000.0)), drop, 0.25);
            return OneShot(x, 0.05);
        }

        /// <summary>杯子放下：surface 0 滴水盤（不鏽鋼格柵）、1 檯面（木頭）、2 溫杯區（薄的不鏽鋼板）。</summary>
        static SynthClip CupOn(int v, int surface)
        {
            string id = surface == 0 ? "bar_cup_tray" : surface == 1 ? "bar_cup_counter" : "bar_cup_warmer";
            var rng = SynthRandom.For(id, v, "a");
            double[] x = Buf(0.5);
            // 瓷杯的「叩」：很多個不諧和的衰減正弦（2–8 kHz）
            double[] cup = FoleySynth.Unit(FoleySynth.Modes(rng, 14, 1800.0, 8000.0, 0.03, 0.0003, 0.25, 0.3, 0.6));
            Put(x, cup, 0.0, 0.8);
            switch (surface)
            {
                case 0:
                    Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 12, 500.0, 3000.0, 0.06, 0.0005, 0.4)), 0.001, 0.55);
                    Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 8, 800.0, 4000.0, 0.03, 0.0005, 0.2)), 0.025, 0.2);
                    break;
                case 1:
                    Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.001, new[] { (180.0, 1.0, 0.015), (420.0, 0.7, 0.01), (950.0, 0.3, 0.006) })), 0.0, 0.7);
                    break;
                default:
                    Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 10, 700.0, 4000.0, 0.08, 0.0005, 0.45, 0.2, 0.4)), 0.001, 0.45);
                    break;
            }
            return OneShot(x, 0.04);
        }

        static SynthClip BeansHopper()
        {
            var rng = SynthRandom.For("bar_beans_hopper", 0, "a");
            double[] x = Buf(0.9);
            Put(x, FoleySynth.Unit(FoleySynth.Grains(rng, 0.85, t => 3000.0 * Synth.Swell(t, 0.1, 0.75, 0.35) + 50.0, t => Synth.Swell(t, 0.04, 0.85, 0.3), 0.002,
                new[] { (2400.0, 3.0, 1.0), (4300.0, 4.0, 0.7), (900.0, 1.5, 0.4) })), 0.0, 1.0);
            for (int k = 0; k < 20; k++)
            {
                double at = rng.Range(0.0, 0.7);
                Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 6, 2000.0, 6000.0, 0.004, 0.0002, 0.03)), at, rng.Range(0.1, 0.35));
            }
            return OneShot(x, 0.1);
        }

        static SynthClip GroundsPour()
        {
            var rng = SynthRandom.For("bar_grounds_pour", 0, "a");
            double[] x = Buf(1.1);
            Put(x, FoleySynth.Unit(FoleySynth.Grains(rng, 0.7, t => 6000.0, t => Synth.Swell(t, 0.08, 0.7, 0.3), 0.0005,
                new[] { (1200.0, 0.8, 1.0), (3000.0, 1.0, 0.6) }, 5000.0)), 0.0, 0.6);
            foreach (double at in new[] { 0.75, 0.93 })
                Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.12, 0.0005, new[] { (1600.0, 1.0, 0.012), (3400.0, 0.6, 0.008), (700.0, 0.8, 0.015) })), at, at < 0.8 ? 1.0 : 0.75);
            return OneShot(x, 0.05);
        }

        static SynthClip FilterFold()
        {
            var rng = SynthRandom.For("bar_filter_fold", 0, "a");
            double[] x = Buf(0.9);
            foreach ((double at, double len) in new[] { (0.0, 0.35), (0.45, 0.35) })
            {
                Put(x, FoleySynth.Unit(FoleySynth.Grains(rng, len, t => 450.0, t => Synth.Swell(t, 0.05, len, 0.12), 0.003,
                    new[] { (1800.0, 1.2, 0.8), (3500.0, 1.5, 1.0), (6500.0, 2.0, 0.6) })), at, 0.6);
                Put(x, FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.001, 0.004, 2000.0, 9000.0)), at + len - 0.06, 0.8);
            }
            return OneShot(x, 0.05);
        }

        static SynthClip FilterPlace()
        {
            var rng = SynthRandom.For("bar_filter_place", 0, "a");
            double[] x = Buf(0.5);
            Put(x, FoleySynth.Unit(FoleySynth.Grains(rng, 0.3, t => 250.0, t => Synth.Swell(t, 0.05, 0.3, 0.15), 0.003,
                new[] { (2000.0, 1.2, 1.0), (4500.0, 1.5, 0.6) })), 0.0, 0.7);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.1, 0.002, new[] { (300.0, 1.0, 0.015), (900.0, 0.4, 0.008) })), 0.28, 0.6);
            return OneShot(x, 0.05);
        }

        static SynthClip FilterToss()
        {
            var rng = SynthRandom.For("bar_filter_toss", 0, "a");
            double[] x = Buf(1.0);
            // 濕的濾紙離開濾杯：黏黏的「啵」（低中頻的雜訊＋幾個氣泡破掉）
            Put(x, FoleySynth.Unit(FoleySynth.Burst(rng, 0.25, 0.02, 0.08, 200.0, 1200.0)), 0.0, 0.5);
            var bub = new double[Frames(0.3)];
            AmbienceKit.Bubbles(bub, rng, 0.0, 0.25, t => 40.0, t => 0.5, 1.5, 4.0, 0.08, 0.15, 0.2, false);
            Put(x, bub, 0.02, 0.6);
            // 丟進桶裡：濕的「啪」
            Put(x, FoleySynth.Unit(FoleySynth.Burst(rng, 0.1, 0.001, 0.02, 0.0, 900.0)), 0.6, 0.8);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.002, new[] { (120.0, 1.0, 0.03), (300.0, 0.5, 0.015) })), 0.6, 0.6);
            return OneShot(x, 0.05);
        }

        static SynthClip TowelWipe()
        {
            var rng = SynthRandom.For("bar_towel_wipe", 0, "a");
            double[] x = Buf(0.9);
            foreach (double at in new[] { 0.0, 0.45 })
                Put(x, FoleySynth.Unit(FoleySynth.Fabric(rng, 0.38, 0.08, 400.0, 6000.0)), at, 1.0);
            Put(x, FoleySynth.Unit(FoleySynth.Creak(rng, 0.12, 600.0, 0.2)), 0.2, 0.08);
            return OneShot(x, 0.05);
        }

        static SynthClip Ek43Switch()
        {
            var rng = SynthRandom.For("bar_ek43_switch", 0, "a");
            double[] x = Buf(0.15);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.08, 0.0003, new[] { (2200.0, 1.0, 0.006), (4100.0, 0.7, 0.004), (6300.0, 0.4, 0.003), (650.0, 0.8, 0.01) })), 0.0, 1.0);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.05, 0.0003, new[] { (3000.0, 1.0, 0.003) })), 0.008, 0.35);
            return OneShot(x, 0.02);
        }

        static SynthClip Ek43Knock(int v)
        {
            var rng = SynthRandom.For("bar_ek43_knock", v, "a");
            double[] x = Buf(0.3);
            double f = rng.Range(0.95, 1.05);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.25, 0.0006, new[] { (520.0 * f, 1.0, 0.03), (1240.0 * f, 0.7, 0.02), (2380.0 * f, 0.4, 0.012) })), 0.0, 1.0);
            Put(x, FoleySynth.Unit(FoleySynth.Burst(rng, 0.05, 0.0005, 0.006, 800.0, 6000.0)), 0.0, 0.3);
            return OneShot(x, 0.03);
        }

        static SynthClip ReadyBell()
        {
            var rng = SynthRandom.For("bar_ready_bell", 0, "a");
            double[] x = Buf(1.6);
            Put(x, Synth.FmTone(2100.0, 2.76, 2.5, 0.2, 0.08, 1.55, 0.001, 0.45), 0.004, 1.0);
            Put(x, Synth.Tone(2100.0 * 5.4, 0.6, 0.001, new[] { (1.0, 1.0, 0.08) }), 0.004, 0.12);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.03, 0.0002, new[] { (4200.0, 1.0, 0.002) })), 0.0, 0.2);
            return OneShot(x, 0.2);
        }

        static SynthClip PitcherTap(int v)
        {
            var rng = SynthRandom.For("bar_pitcher_tap", v, "a");
            double[] x = Buf(0.4);
            double f = rng.Range(0.96, 1.04);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.3, 0.0005, new[] { (680.0 * f, 1.0, 0.035), (1520.0 * f, 0.8, 0.025), (2750.0 * f, 0.5, 0.018), (4100.0 * f, 0.3, 0.012) })), 0.0, 0.8);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.002, new[] { (140.0, 1.0, 0.03), (260.0, 0.5, 0.02) })), 0.0, 0.6);
            return OneShot(x, 0.04);
        }

        static SynthClip IceGlass()
        {
            var rng = SynthRandom.For("bar_ice_glass", 0, "a");
            double[] x = Buf(1.0);
            double damp = 1.0;
            foreach (double at in new[] { 0.0, 0.09, 0.17, 0.3 })
            {
                Put(x, FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.0003, 0.003, 2500.0, 0.0)), at, 0.5);
                Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.5, 0.0004, new[] { (1350.0, 0.6, 0.12 * damp), (3300.0, 1.0, 0.08 * damp), (5900.0, 0.6, 0.05 * damp) })), at, 0.7 * damp);
                Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 6, 2500.0, 9000.0, 0.004, 0.0002, 0.04)), at + rng.Range(0.01, 0.03), 0.3);
                damp *= 0.7;
            }
            return OneShot(x, 0.1);
        }

        static SynthClip FridgeOpen()
        {
            var rng = SynthRandom.For("bar_fridge_open", 0, "a");
            double[] x = Buf(0.8);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.004, new[] { (80.0, 1.0, 0.05), (150.0, 0.6, 0.03) }, 0.2)), 0.02, 0.8);
            Put(x, FoleySynth.Unit(FoleySynth.Grains(rng, 0.12, t => 1500.0, t => Synth.Swell(t, 0.01, 0.12, 0.06), 0.001,
                new[] { (1500.0, 1.0, 1.0), (3500.0, 1.5, 0.6) })), 0.0, 0.5);
            Put(x, FoleySynth.Unit(FoleySynth.Fabric(rng, 0.5, 0.2, 200.0, 1500.0)), 0.15, 0.25);
            return OneShot(x, 0.08);
        }

        static SynthClip FridgeClose()
        {
            var rng = SynthRandom.For("bar_fridge_close", 0, "a");
            double[] x = Buf(0.7);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.3, 0.003, new[] { (90.0, 1.0, 0.06), (210.0, 0.7, 0.04), (480.0, 0.4, 0.02) }, 0.06)), 0.0, 1.0);
            Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 10, 1500.0, 4000.0, 0.03, 0.0005, 0.25)), 0.04, 0.2);
            Put(x, FoleySynth.Unit(FoleySynth.Burst(rng, 0.1, 0.005, 0.03, 0.0, 600.0)), 0.01, 0.3);
            return OneShot(x, 0.06);
        }

        static SynthClip PlateOn(int v)
        {
            var rng = SynthRandom.For("bar_plate_counter", v, "a");
            double[] x = Buf(0.5);
            Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 14, 1200.0, 7000.0, 0.05, 0.0003, 0.4, 0.2, 0.5)), 0.0, 0.8);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.001, new[] { (240.0, 1.0, 0.02), (560.0, 0.6, 0.012) })), 0.0, 0.6);
            Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 8, 1500.0, 6000.0, 0.025, 0.0003, 0.2)), 0.018 * rng.Range(0.8, 1.3), 0.3);
            return OneShot(x, 0.05);
        }

        // ===================================================================================
        // 第二、三段追加（tools-barplan/results/bar-round2-design.md 第 5 節）
        // ===================================================================================

        static SynthClip SteamLever()
        {
            var rng = SynthRandom.For("bar_steam_lever", 0, "a");
            double[] x = Buf(0.12);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.1, 0.0003, new[] { (2900.0, 1.0, 0.005), (5300.0, 0.6, 0.003), (1300.0, 0.7, 0.008) })), 0.0, 1.0);
            return OneShot(x, 0.02);
        }

        static SynthClip TowelWand()
        {
            var rng = SynthRandom.For("bar_towel_wand", 0, "a");
            double[] x = Buf(0.8);
            Put(x, FoleySynth.Unit(FoleySynth.Fabric(rng, 0.6, 0.1, 250.0, 3500.0)), 0.05, 1.0);
            Put(x, FoleySynth.Unit(FoleySynth.Creak(rng, 0.25, 420.0, 0.3)), 0.3, 0.12);
            return OneShot(x, 0.06);
        }

        static SynthClip PitcherSwirl()
        {
            const string id = "bar_pitcher_swirl";
            const double seconds = 2.0;
            int n = Frames(seconds);
            double circle = AmbienceKit.LoopHz(2.0, seconds);
            var slosh = new NBand(SynthRandom.For(id, 0, "slosh"), 150.0, 1500.0);
            double[] x = Layer(n, true, i => slosh.Next() * 0.03 * (0.55 + 0.45 * Math.Sin(Synth.TwoPi * circle * i / SR)));
            AmbienceKit.Bubbles(x, SynthRandom.For(id, 0, "bub"), 0.0, seconds, t => 14.0, t => 0.12, 2.0, 5.0, 0.08, 0.15, 0.1, true);
            return AmbienceKit.FinishMono(Resonate(x, 820.0, 0.4, true), -26.0, SoundRecipes.PeakDb);
        }

        static SynthClip HotWater()
        {
            const string id = "bar_hot_water";
            double[] w = Water(id, 4.0, t => 15.0, 0.1, 0.1, true, 15.0);
            int n = w.Length;
            var steam = new NBand(SynthRandom.For(id, 0, "steam"), 3000.0, 9000.0);
            double[] s = Layer(n, true, i => steam.Next() * 0.006);
            for (int i = 0; i < n; i++) w[i] += s[i];
            return AmbienceKit.FinishMono(Resonate(w, 900.0, 0.4, true), -22.0, SoundRecipes.PeakDb);
        }

        static SynthClip MilkBottle()
        {
            const string id = "bar_milk_bottle";
            const double seconds = 4.0;
            // 落進奶缸的牛奶（粗的一道、有泡）
            double[] w = Water(id, seconds, t => 40.0, 0.12, 0.6, true, 40.0);
            // 瓶口吸進空氣的「咕嚕」：約 5 次／秒（環上整數個）、往上滑的低音
            double glug = AmbienceKit.LoopHz(5.0, seconds);
            int count = (int)Math.Round(glug * seconds);
            var rng = SynthRandom.For(id, 0, "glug");
            for (int k = 0; k < count; k++)
            {
                double at = Math.Max(0.0, (k + rng.Range(-0.15, 0.15)) / glug);
                double f = rng.Range(260.0, 340.0);
                var g = new double[Frames(0.09)];
                for (int i = 0; i < g.Length; i++)
                {
                    double t = i / SR;
                    g[i] = Math.Sin(Synth.TwoPi * f * (1.0 + 0.6 * t / 0.09) * t) * Synth.Strike(t, 0.004, 0.025);
                }
                AmbienceKit.AddLoop(w, g, Frames(at), 0.08 * rng.Range(0.7, 1.0));
            }
            return AmbienceKit.FinishMono(Resonate(w, 800.0, 0.5, true), -22.0, SoundRecipes.PeakDb);
        }

        static SynthClip SpoonStir()
        {
            const string id = "bar_spoon_stir";
            const double seconds = 4.0;
            int n = Frames(seconds);
            var x = new double[n];
            var rng = SynthRandom.For(id, 0, "a");
            double circle = AmbienceKit.LoopHz(2.5, seconds);
            int turns = (int)Math.Round(circle * seconds);
            for (int k = 0; k < turns; k++)
            {
                double at = k / circle + rng.Range(0.0, 0.05);
                double[] ting = FoleySynth.Unit(FoleySynth.Modes(rng, 8, 2200.0, 7000.0, 0.025, 0.0003, 0.2, 0.2, 0.5));
                AmbienceKit.AddLoop(x, ting, Frames(at), rng.Range(0.12, 0.2));
                if (rng.NextDouble() < 0.5)
                {
                    double[] t2 = FoleySynth.Unit(FoleySynth.Modes(rng, 6, 2500.0, 7000.0, 0.02, 0.0003, 0.15, 0.2, 0.5));
                    AmbienceKit.AddLoop(x, t2, Frames(at + 0.5 / circle + rng.Range(-0.03, 0.03)), rng.Range(0.05, 0.1));
                }
            }
            var swirl = new NBand(SynthRandom.For(id, 0, "swirl"), 200.0, 2500.0);
            double[] s = Layer(n, true, i => swirl.Next() * 0.008 * (0.7 + 0.3 * Math.Sin(Synth.TwoPi * circle * i / SR)));
            for (int i = 0; i < n; i++) x[i] += s[i];
            // 第八批 barsfx：接縫剛好落在一下「叮」上（接縫前後 50 毫秒差 15 dB，AudioSoundTests 的上限是 4 dB）：整段在環上轉到兩下之間（循環起來聽到的一樣）
            return AmbienceKit.FinishMono(RotateToEvenSeam(x), -26.0, SoundRecipes.PeakDb);
        }

        /// <summary>
        /// 循環整段在環上轉一個位移（接縫照樣連續），讓接縫落在前後 50 毫秒一樣大的地方（第八批 barsfx）。只給「事件畫在環上」的循環用：
        /// 轉了之後循環起來聽到的完全一樣，只是檔案從另一個地方開始。
        /// </summary>
        static double[] RotateToEvenSeam(double[] x)
        {
            int n = x.Length, w = (int)(SR / 20.0), step = Frames(0.005);
            int best = 0;
            double bestDiff = double.MaxValue;
            for (int off = 0; off < n; off += step)
            {
                double after = 0.0, before = 0.0;
                for (int i = 0; i < w; i++)
                {
                    double a = x[(off + i) % n], b = x[(off - 1 - i + n) % n];
                    after += a * a;
                    before += b * b;
                }
                double d = Math.Abs(10.0 * Math.Log10((after + 1e-30) / (before + 1e-30)));
                if (d < bestDiff)
                {
                    bestDiff = d;
                    best = off;
                }
            }
            var y = new double[n];
            for (int i = 0; i < n; i++) y[i] = x[(best + i) % n];
            return y;
        }

        static SynthClip OrderBell()
        {
            double[] x = Buf(0.5);
            Put(x, Synth.FmTone(1760.0, 3.0, 1.2, 0.1, 0.03, 0.45, 0.002, 0.15), 0.0, 1.0);
            Put(x, Synth.Tone(1760.0 * 2.0, 0.3, 0.002, new[] { (1.0, 1.0, 0.06) }), 0.0, 0.15);
            return OneShot(x, 0.1);
        }

        static SynthClip CaseDoor(bool open)
        {
            string id = open ? "bar_case_open" : "bar_case_close";
            var rng = SynthRandom.For(id, 0, "a");
            double[] x = Buf(0.7);
            const double slide = 0.42;
            // 滾輪在軌道上：低中頻的滾動聲＋軌道的細碎
            Put(x, FoleySynth.Unit(FoleySynth.Grains(rng, slide, t => 1800.0, t => Synth.Swell(t, 0.08, slide, 0.1), 0.0015,
                new[] { (450.0, 1.2, 1.0), (1300.0, 2.0, 0.5), (3200.0, 3.0, 0.25) }, 6000.0)), 0.0, 0.45);
            // 玻璃輕輕晃
            Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 10, 900.0, 5000.0, 0.03, 0.002, 0.3)), 0.05, 0.08);
            if (open)
                Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.001, new[] { (380.0, 1.0, 0.025), (1100.0, 0.5, 0.015) })), slide, 0.55);
            else
            {
                Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.25, 0.001, new[] { (260.0, 1.0, 0.03), (700.0, 0.7, 0.02), (1900.0, 0.4, 0.01) })), slide, 1.0);
                Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 10, 1200.0, 6000.0, 0.04, 0.0005, 0.25)), slide + 0.003, 0.25);
            }
            return OneShot(x, 0.05);
        }

        static SynthClip CappaSaucer(int v)
        {
            var rng = SynthRandom.For("bar_cappa_saucer", v, "a");
            double[] x = Buf(0.5);
            // 杯碟碰檯面：比杯子低、寬的瓷＋檯面的悶響
            Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 14, 1100.0, 6000.0, 0.035, 0.0003, 0.3, 0.3, 0.6)), 0.0, 0.7);
            Put(x, FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.001, new[] { (200.0, 1.0, 0.015), (480.0, 0.6, 0.01) })), 0.0, 0.6);
            // 杯子在杯碟上「喀啦」兩下（瓷器碰瓷器）
            double a1 = 0.012 * rng.Range(0.8, 1.3), a2 = a1 + 0.03 * rng.Range(0.8, 1.4);
            Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 10, 2500.0, 8500.0, 0.015, 0.0002, 0.15, 0.2, 0.6)), a1, 0.6);
            Put(x, FoleySynth.Unit(FoleySynth.Modes(rng, 8, 2500.0, 8500.0, 0.012, 0.0002, 0.12, 0.2, 0.6)), a2, 0.3);
            return OneShot(x, 0.05);
        }
    }
}
