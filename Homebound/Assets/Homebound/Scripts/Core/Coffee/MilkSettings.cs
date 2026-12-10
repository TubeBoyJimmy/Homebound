using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 一種奶類飲品的牛奶要打成什麼樣子（拿鐵、卡布奇諾、熱可可各一份，放在 <see cref="MilkSettings"/> 裡）。
    /// 發泡量＝打進去的空氣 ÷ 牛奶的毫升數（0.20 就是牛奶的體積多了 20 %）。
    /// 每一份都有自己的溫度範圍：想讓熱可可比拿鐵熱一點，只要改熱可可那一份。
    /// </summary>
    [Serializable]
    public sealed class MilkTarget
    {
        /// <summary>奶缸內側的刻線：這一種要倒多少牛奶（公克）。倒進杯子的會少一點（倒到杯子滿就停）。</summary>
        public float pitcherLineG = 200f;
        /// <summary>發泡量「很棒」的範圍（下限、上限）。</summary>
        public float foamGreatMin = 0.15f;
        public float foamGreatMax = 0.30f;
        /// <summary>發泡量「不錯」的範圍：比下限少是「泡太少」、比上限多是「泡太多」。</summary>
        public float foamOkMin = 0.08f;
        public float foamOkMax = 0.40f;
        /// <summary>溫度（°C）「很棒」的範圍。Breville 60–63 °C、另一份教學 60–65 °C；下限 55 是設計放寬的（照「寬鬆、好玩」）。請確認。</summary>
        public float tempGreatMinC = 55f;
        public float tempGreatMaxC = 65f;
        /// <summary>溫度（°C）「不錯」的範圍：低於下限是「不夠熱」、高於上限是「太燙、奶味變了」。Wikipedia：約 70 °C 結束；另一份教學勸大家不要超過約 68 °C。</summary>
        public float tempOkMinC = 50f;
        public float tempOkMaxC = 70f;

        public MilkTarget() { }

        public MilkTarget(float lineG, float greatMin, float greatMax, float okMin, float okMax)
        {
            pitcherLineG = lineG;
            foamGreatMin = greatMin;
            foamGreatMax = greatMax;
            foamOkMin = okMin;
            foamOkMax = okMax;
        }

        public MilkTarget Clone() => (MilkTarget)MemberwiseClone();

        /// <summary>把這一份的問題加進清單（name 是給人看的名稱，例如「拿鐵」）。</summary>
        internal void Validate(string name, List<string> problems)
        {
            if (pitcherLineG <= 0f) problems.Add($"{name}：奶缸的刻線必須大於 0 公克");
            if (foamOkMin < 0f) problems.Add($"{name}：發泡量不能是負的");
            if (!(foamOkMin <= foamGreatMin && foamGreatMin < foamGreatMax && foamGreatMax <= foamOkMax))
                problems.Add($"{name}：發泡量的範圍順序不對（不錯下限 ≤ 很棒下限 < 很棒上限 ≤ 不錯上限）");
            if (!(tempOkMinC <= tempGreatMinC && tempGreatMinC < tempGreatMaxC && tempGreatMaxC <= tempOkMaxC))
                problems.Add($"{name}：溫度的範圍順序不對（不錯下限 ≤ 很棒下限 < 很棒上限 ≤ 不錯上限）");
            if (tempOkMaxC > 100f) problems.Add($"{name}：溫度的上限不能超過 100 °C（牛奶會滾）");
        }
    }

    /// <summary>一杯奶類飲品的等級怎麼算（濃縮的那一半和牛奶的那一半）。</summary>
    public enum MilkDrinkGrading
    {
        /// <summary>取低的（預設）：濃縮很棒、牛奶可惜，這一杯就是可惜。</summary>
        Lowest = 0,
        /// <summary>平均、無條件進位（比較寬鬆）：很棒＋可惜＝不錯、很棒＋不錯＝很棒。</summary>
        AverageRoundUp = 1,
    }

    /// <summary>
    /// 打奶泡、熱可可、冰飲的數字（吧台第二輪 A 段；設計：tools-barplan/results/bar-round2-design.md §2.3、§2.7，steps.md 第 9 節）。
    /// 每個數字都是這裡的一個欄位，欄位上面寫了出處或「我們猜的」。使用者是咖啡的行家：這些數字照他的習慣改，不用動程式。
    /// 這一段先是獨立的類別；下一段（B）掛到 <see cref="CoffeeSettings"/> 上（<c>public MilkSettings milk = new MilkSettings();</c>），
    /// 那時 <c>CoffeeSettings.Clone()</c> 要改成連 <c>milk</c> 一起複製（用這裡的 <see cref="Clone"/>），<c>Validate()</c> 一起檢查。
    /// 評分故意寬鬆：照常見的做法做就是「很棒」或「不錯」，明顯做錯才是「可惜」。
    /// </summary>
    [Serializable]
    public sealed class MilkSettings
    {
        // ---- 牛奶 ----

        /// <summary>牛奶從冰箱拿出來的溫度（°C）。我們猜的：冰箱 3–5 °C；INEI 的卡布規格轉引也是 3–5 °C。</summary>
        public float fridgeTempC = 4f;
        /// <summary>牛奶的密度（g/ml），公克換成毫升用。全脂牛奶約 1.03（常見的物性數字）。</summary>
        public float milkGPerMl = 1.03f;
        /// <summary>店裡的室溫（°C）：放著的牛奶往這個溫度靠近。我們猜的。</summary>
        public float roomTempC = 25f;
        /// <summary>放著的時候，溫度和室溫的差每秒少這個比例（60 °C 的牛奶每分鐘大約掉 2.5 °C）。我們猜的。</summary>
        public float coolPerSecond = 0.0012f;

        // ---- 加熱 ----

        /// <summary>滿開、管口在牛奶裡時，<see cref="heatReferenceG"/> 公克的牛奶每秒升幾度。預設：200 g 從 4 °C 到 60 °C 約 28 秒。我們猜的，請照你的機器改。</summary>
        public float heatCPerSecond = 2f;
        /// <summary>上面那個速度是幾公克的牛奶。牛奶少比較快（照「這個量 ÷ 實際的量」等比例）。</summary>
        public float heatReferenceG = 200f;
        /// <summary>管口露出液面（噴濺）時，加熱只剩幾成（大部分的蒸氣跑到空氣裡）。我們猜的。</summary>
        public float sprayHeatFactor = 0.3f;

        // ---- 管口的深度：四個區間（公釐，液面下是正的） ----

        /// <summary>管口在液面上超過這麼多（公釐）就碰不到牛奶，等於在空氣裡放蒸氣。我們猜的。</summary>
        public float sprayReachMm = 15f;
        /// <summary>進氣的區間：液面下 0 到這個深度（公釐）。我們猜的（「管口剛好在液面下」，Clive Coffee）。</summary>
        public float stretchMaxMm = 8f;
        /// <summary>進氣最快的深度（公釐，下限、上限）。比下限淺是「太淺」：泡變粗；比上限深進氣慢慢變少。設計 §2.3（我們猜的）。</summary>
        public float stretchBestMinMm = 2f;
        public float stretchBestMaxMm = 4f;
        /// <summary>捲入的區間：<see cref="stretchMaxMm"/> 到這個深度（公釐）；再深就是「太深」，只加熱、幾乎不轉。Wikipedia：捲入時約 20–30 mm。</summary>
        public float rollMaxMm = 30f;

        // ---- 進氣（發泡） ----

        /// <summary>滿開、在最好的深度時，每秒打進去幾毫升空氣。我們猜的：讓 200 ml 的牛奶在 2–4 秒打到 +20–30 %（Clive Coffee 的秒數）。</summary>
        public float aerateMlPerSecond = 12f;
        /// <summary>在對的深度（<see cref="stretchBestMinMm"/> 以下）打進去的泡有多細（0 粗、1 綿密）。我們定的評分尺度。</summary>
        public float fineAirQuality = 0.85f;
        /// <summary>管口剛好貼著液面（0 mm）打進去的泡有多細；0 到 <see cref="stretchBestMinMm"/> 之間照比例。我們猜的。</summary>
        public float shallowAirQuality = 0.35f;
        /// <summary>牛奶超過這個溫度（°C）還在進氣，打進來的就變成粗泡。我們猜的（吧台常見的說法，沒有找到可以附的出處）。請確認。</summary>
        public float hotAirAboveC = 40f;
        /// <summary>從 <see cref="hotAirAboveC"/> 再熱這麼多度（°C），打進來的泡就完全是粗泡（中間照比例）。我們猜的。</summary>
        public float hotAirRampC = 5f;
        /// <summary>牛奶熱了才進氣時，打進來的泡有多細。我們猜的。</summary>
        public float hotAirQuality = 0.15f;

        // ---- 噴濺（管口露出液面） ----

        /// <summary>滿開時每秒打進去幾毫升的粗泡。我們猜的。</summary>
        public float sprayAirMlPerSecond = 15f;
        /// <summary>噴濺打進去的泡有多細。我們猜的。</summary>
        public float sprayAirQuality = 0.05f;
        /// <summary>滿開時每秒噴出去幾公克牛奶。我們猜的（一直噴 20 秒大約灑掉三成）。</summary>
        public float spraySpillGPerSecond = 3f;
        /// <summary>噴出去超過這麼多（公克）才算「灑了」（剛開蒸氣時碰一下不算）。我們猜的。</summary>
        public float spillToleranceG = 5f;

        // ---- 捲入（旋轉） ----

        /// <summary>管口離奶缸中心多遠（以半徑算，0–1）轉得最好：下限、上限。設計 §2.3（offCenter 0.3–0.6 最好）。</summary>
        public float spinBestMin = 0.3f;
        public float spinBestMax = 0.6f;
        /// <summary>管口在正中央、或貼著奶缸壁時，轉的效果只剩幾成。我們猜的。</summary>
        public float spinAtWorst = 0.35f;
        /// <summary>太深（超過 <see cref="rollMaxMm"/>）時，轉的效果只剩幾成。我們猜的。</summary>
        public float deepSpinFactor = 0.2f;
        /// <summary>捲入時泡變細的速度：滿開、轉得最好時，粗的部分每秒少這個比例（指數）。我們猜的：照常做（捲 20 秒以上）泡會綿密，熱了才進氣（只剩幾秒可以捲）就救不回來。</summary>
        public float rollFinePerSecond = 0.05f;
        /// <summary>捲入時泡和牛奶融在一起的速度（同上，指數）。我們猜的。</summary>
        public float rollMixPerSecond = 0.3f;

        // ---- 關掉蒸氣之後：放著、搖、敲 ----

        /// <summary>關掉蒸氣之後放多久（秒）泡開始浮上來、分層。steps.md 第 9 節（我們猜的）。</summary>
        public float separateAfterSeconds = 30f;
        /// <summary>開始分層之後，融合的程度每秒掉多少（0–1）。我們猜的：放 60 秒不搖就看得出分層。</summary>
        public float separatePerSecond = 0.015f;
        /// <summary>搖奶缸（手腕畫圈）時，融合的程度每秒回來多少（照搖的力道）。我們猜的：用力搖兩秒就回來。</summary>
        public float swirlMixPerSecond = 0.5f;
        /// <summary>在檯面上敲一下，泡的細緻加多少（把大泡泡敲破）；同一缸牛奶最多加到 <see cref="tapFineGainMax"/>。我們猜的。</summary>
        public float tapFineGain = 0.04f;
        public float tapFineGainMax = 0.08f;

        // ---- 泡的評分 ----

        /// <summary>泡的細緻（0–1）「很棒」、「不錯」的門檻；低於「很棒」的門檻就有「泡太粗」這一句。steps.md 第 9 節（我們定的評分尺度）。</summary>
        public float fineGreat = 0.7f;
        public float fineOk = 0.45f;
        /// <summary>泡的細緻到這個數字（而且沒有分層、量不離譜）就加一句稱讚「綿密」。我們定的。</summary>
        public float silkyFineMin = 0.85f;
        /// <summary>泡和牛奶融合的程度（0–1）「很棒」、「不錯」的門檻；低於「很棒」的門檻就有「分層了」這一句。我們定的。</summary>
        public float mixedGreat = 0.7f;
        public float mixedOk = 0.4f;
        /// <summary>發泡量少於這個比例時，不看泡的細緻和分層（幾乎沒有泡，沒有粗細可言）。我們定的。</summary>
        public float foamTextureMinRatio = 0.03f;

        // ---- 每一種飲品的牛奶 ----

        /// <summary>拿鐵：刻線 200 g；發泡量很棒 15–30 %、不錯 8–40 %。A Couple Cooks 30–35 %、Homes &amp; Gardens 20–30 %。請確認。</summary>
        public MilkTarget latte = new MilkTarget(200f, 0.15f, 0.30f, 0.08f, 0.40f);
        /// <summary>卡布奇諾：刻線 120 g；發泡量很棒 35–55 %、不錯 25–70 %。A Couple Cooks 30–50 %、Homes &amp; Gardens 50 %。請確認。</summary>
        public MilkTarget cappuccino = new MilkTarget(120f, 0.35f, 0.55f, 0.25f, 0.70f);
        /// <summary>熱可可：刻線 220 g；發泡量很棒 5–40 %、不錯 0–60 %（查到的熱可可教學有一份說「大約長三分之一」，放寬）。溫度要不要比拿鐵高，請確認。</summary>
        public MilkTarget hotCocoa = new MilkTarget(220f, 0.05f, 0.40f, 0f, 0.60f);

        // ---- 杯子、奶缸（公克＝裝滿的水量） ----

        /// <summary>卡布奇諾杯。INEI 的義式卡布奇諾 150–160 ml 的瓷杯（轉引自 home-barista、MasterClass）；Nescafé 180 ml。請確認。</summary>
        public float cappuccinoCupG = 170f;
        /// <summary>拿鐵杯（寬口的碗形杯）。Nescafé 約 220 ml；其他杯子指南 240–300 ml。請確認。</summary>
        public float latteCupG = 280f;
        /// <summary>冰飲的玻璃杯。12 oz ≈ 355 ml，常見的冰飲大小（我們猜的，請確認）。</summary>
        public float icedGlassG = 350f;
        /// <summary>奶缸（尖嘴、不鏽鋼）裝得下幾毫升。常見的 12 oz／20 oz 兩種（我們猜的，請確認）。</summary>
        public float pitcherMl = 350f;
        /// <summary>牛奶倒進杯子的量（連泡、連濃縮算杯子的幾成滿）：「很棒」、「不錯」的下限。設計 §2.3：九成到滿、七成以上。</summary>
        public float fillGreatMin = 0.9f;
        public float fillOkMin = 0.7f;
        /// <summary>倒到超過杯子這麼多（毫升）才算「滿出來」（泡在杯口鼓起來一點點不算）。我們猜的。</summary>
        public float overflowToleranceG = 5f;

        // ---- 配方 ----

        /// <summary>美式：熱水幾公克。我們猜的（份量；請照你的習慣改）。</summary>
        public float americanoWaterG = 140f;
        /// <summary>濃縮加了至少這麼多熱水（公克）才算美式，少於這個還是濃縮。設計 §2.7。</summary>
        public float americanoMinWaterG = 60f;
        /// <summary>可可粉一匙幾公克、一杯幾匙。我們猜的（一匙約 10 g、兩匙一杯）。</summary>
        public float cocoaScoopG = 10f;
        public int cocoaScoops = 2;
        /// <summary>把可可粉攪成糊的熱水（公克）。Ringtons 的店員訓練：先用一點熱水把粉化開。份量是我們猜的。</summary>
        public float cocoaPasteWaterG = 20f;
        /// <summary>要攪幾圈才算攪開（沒攪開是「可惜：底下有粉沒化開」）。我們猜的。</summary>
        public float cocoaStirTurns = 6f;
        /// <summary>可可粉比配方多或少幾成還算「很棒」、「不錯」（少了是「太淡」、多了是「太甜」）。我們猜的。</summary>
        public float cocoaGreatTolerance = 0.25f;
        public float cocoaOkTolerance = 0.5f;
        /// <summary>可可粉溶進去之後佔多少體積（ml／g），算杯子滿不滿用。我們猜的。</summary>
        public float cocoaMlPerG = 0.6f;
        /// <summary>冰勺一勺幾公克、冰飲放幾勺。我們猜的。</summary>
        public float iceScoopG = 120f;
        public int icedIceScoops = 1;
        /// <summary>冰的密度（g/ml），算杯子滿不滿用（冰塊之間的縫會被液體填滿，只算冰本身的體積）。冰約 0.92（常見的物性數字）。</summary>
        public float iceGPerMl = 0.92f;
        /// <summary>冰拿鐵的冷牛奶、冰美式的冷水（公克）。我們猜的（份量）。</summary>
        public float icedLatteMilkG = 150f;
        public float icedAmericanoWaterG = 120f;
        /// <summary>倒在冰塊上的牛奶超過這個溫度（°C），冰塊會化掉、變水（「太水」）。我們猜的。</summary>
        public float icedMilkMaxC = 15f;
        /// <summary>杯子裡少於這麼多（公克）的東西當作沒有（滴到的一點點）。我們定的。</summary>
        public float traceG = 2f;

        // ---- 等級 ----

        /// <summary>一杯奶類飲品的等級：濃縮（熱可可是可可）那一半和牛奶那一半取低的（預設），或平均、無條件進位（比較寬鬆）。設計 §2.3。</summary>
        public MilkDrinkGrading drinkGrading = MilkDrinkGrading.Lowest;

        // ---- 聲音 ----

        /// <summary>捲入的低鳴：溫度從 <see cref="fridgeTempC"/> 升到這個溫度（°C）時，音高升到最高（升幾個半音由聲音那邊決定）。設計 §2.5。</summary>
        public float soundPitchTopC = 65f;

        // ---- 手感（吧台第二輪 B 段：桌面和 VR 怎麼操作）。全部是我們猜的，照你在店裡的手感改 ----

        /// <summary>牛奶瓶倒進奶缸：桌面按住左鍵每秒幾公克（設計 §2.4：每秒 40 g）；VR 瓶口往下傾超過幾度開始倒、到幾度最快。</summary>
        public float bottlePourGPerSecond = 40f;
        public float bottlePourStartTilt = 55f;
        public float bottlePourFullTilt = 115f;
        /// <summary>一瓶牛奶幾公克（倒完就沒了；重新開店會換新的）。</summary>
        public float bottleMilkG = 1000f;
        /// <summary>奶缸倒進杯子：桌面按住左鍵的預設流量、滾輪能調的範圍（每秒公克）；VR 傾斜超過幾度開始倒、到幾度最快（流量到最大）。</summary>
        public float pitcherPourGPerSecond = 25f;
        public float pitcherPourMinGPerSecond = 8f;
        public float pitcherPourMaxGPerSecond = 45f;
        public float pitcherPourStartTilt = 40f;
        public float pitcherPourFullTilt = 100f;
        /// <summary>奶缸內側的半徑（公尺）：算液面多高、管口離中心幾成半徑用（350 ml 的尖嘴奶缸，我們猜的）。</summary>
        public float pitcherInnerRadiusM = 0.036f;
        /// <summary>蒸氣閥（Strada 頂上的翼形撥片、Leva 頂上的撥桿）：轉多少度是全開；一開始幾度是空的（還沒開）。設計 §2.3：兩台都是比例式的閥。</summary>
        public float steamValveMaxDegrees = 70f;
        public float steamValveDeadDegrees = 6f;
        /// <summary>桌面：拖蒸氣開關時滑鼠每移動 1 度，開關轉幾度。</summary>
        public float steamValvePointerGain = 2.5f;
        /// <summary>桌面：點一下蒸氣開關（沒有拖）＝放一下蒸氣，自動開幾秒再關（設計 §2.4：0.5 秒）。按住多久以內算「點一下」。</summary>
        public float purgeClickSeconds = 0.5f;
        public float purgeClickMaxHoldSeconds = 0.35f;
        /// <summary>管口下面沒有奶缸時，蒸氣至少放幾秒才算「清過管子」。</summary>
        public float purgeMinSeconds = 0.3f;
        /// <summary>桌面：把奶缸掛到蒸氣管下時，管口在液面下幾公釐（進氣最好的深度，設計 §2.3：2–4 mm）；掛上時管口離奶缸中心幾成半徑（設計：自動擺在最好的偏心）。</summary>
        public float dockStartDepthMm = 3f;
        public float dockOffCenter = 0.45f;
        /// <summary>桌面：掛著的時候滑鼠往上 1 度，奶缸往上幾公釐（管口變深）；奶缸能讓管口到的深度範圍（公釐，負的是露出液面）。</summary>
        public float desktopDepthMmPerDegree = 0.6f;
        public float desktopDepthMinMm = -12f;
        public float desktopDepthMaxMm = 45f;
        /// <summary>桌面：蒸氣的大小，滾輪一格加減多少（預設全開；店裡打奶泡多半是全開）。</summary>
        public float desktopSteamScrollStep = 0.1f;
        /// <summary>
        /// 桌面的「簡單」：滑鼠不動的時候，進氣 <see cref="easyStretchSeconds"/> 秒之後奶缸自己慢慢往上，讓管口沉到捲入的深度
        /// （給不想同時控制兩件事的人，設計 §2.4）。預設關（設計：在設定裡選）。桌面的深度是「管口離液面多深」：牛奶發起來時奶缸自己跟著液面走。
        /// </summary>
        public bool desktopEasySteam = false;
        public float easyStretchSeconds = 3f;
        public float easySinkMmPerSecond = 6f;
        public float easyRollDepthMm = 18f;
        /// <summary>VR：管口要在奶缸口的這個比例（半徑）以內才算伸進奶缸裡。</summary>
        public float wandInsideRadius01 = 0.95f;
        /// <summary>VR：拿奶缸的那隻手，蒸氣滿開時震動的強度、震動的間隔（秒）；超過幾度多一個「燙」的雙震（設計 §2.4：吧台手是用手掌感覺奶缸底的溫度）。</summary>
        public float hapticSteamMax = 0.3f;
        public float hapticSteamInterval = 0.12f;
        public float hapticHotPulse = 0.65f;
        public float hapticHotC = 60f;
        /// <summary>奶缸「冒熱氣」：超過幾度開始冒（桌面看溫度的提示之一，設計 §2.4）。</summary>
        public float steamPuffAboveC = 60f;
        /// <summary>奶缸上的溫度計：指針從最低到最高（°C）轉幾度；錶面上那一段標出來的範圍是拿鐵的「很棒」。</summary>
        public float thermometerMinC = 0f;
        public float thermometerMaxC = 100f;
        public float thermometerSweepDegrees = 270f;
        /// <summary>VR 的搖（手腕畫圈）：奶缸至少移動多快（公尺／秒）、移動的方向每秒至少轉幾度才算在搖；多快是最用力。</summary>
        public float swirlMinSpeed = 0.06f;
        public float swirlMinTurnDegreesPerSecond = 150f;
        public float swirlFullSpeed = 0.3f;
        /// <summary>桌面：拿著奶缸、沒對準杯子時按住左鍵移動滑鼠＝搖（滑鼠每秒移動幾度是最用力）；點一下（按住不到這麼久、沒怎麼動）＝在檯面上敲一下。</summary>
        public float desktopSwirlFullDegreesPerSecond = 120f;
        public float desktopTapClickSeconds = 0.3f;
        /// <summary>VR 的敲：奶缸底碰到檯面時往下的速度至少多快（公尺／秒），奶缸底離檯面多近（公尺）算碰到。</summary>
        public float tapSpeed = 0.25f;
        public float tapHeight = 0.015f;
        /// <summary>擦蒸氣管：VR 拿濕毛巾，離管口多近（公尺）、往下抹多快（公尺／秒）算擦了一下。</summary>
        public float wipeRadius = 0.06f;
        public float wipeSpeed = 0.08f;
        /// <summary>熱水出水管：全開時每秒幾公克（我們猜的）。桌面按住旋鈕就是全開；VR 轉多少開多少。旋鈕轉幾度是全開。</summary>
        public float hotWaterGPerSecond = 20f;
        public float hotWaterKnobDegrees = 90f;
        /// <summary>牛奶冰箱的門：開到幾度算開著；最多開到幾度；桌面按 E 開關時轉多快（度／秒）；開著超過幾秒會自己慢慢關上（設計 §2.4：20 秒）。</summary>
        public float fridgeOpenDegrees = 35f;
        public float fridgeDoorMaxDegrees = 105f;
        public float fridgeSwingDegreesPerSecond = 220f;
        public float fridgeAutoCloseSeconds = 20f;
        /// <summary>攪拌：桌面按住左鍵、滑鼠每移動幾度算攪一圈；VR 攪拌匙在杯子裡繞著中心轉一圈就是一圈。</summary>
        public float desktopStirDegreesPerTurn = 90f;
        /// <summary>VR 的量匙：伸進可可粉罐多深（公尺）算舀到一匙；匙面翻過來多少度算倒出去。</summary>
        public float scoopDipDepthM = 0.02f;
        public float scoopDumpTilt = 100f;

        /// <summary>這一種飲品的牛奶目標（拿鐵、卡布奇諾、熱可可）；不用蒸牛奶的飲品是 null。</summary>
        public MilkTarget TargetFor(string drinkId)
        {
            switch (drinkId)
            {
                case DrinkMenu.Latte: return latte;
                case DrinkMenu.Cappuccino: return cappuccino;
                case DrinkMenu.HotCocoa: return hotCocoa;
                default: return null;
            }
        }

        /// <summary>一杯熱可可的可可粉（公克）。</summary>
        public float CocoaRecipeG => cocoaScoops * cocoaScoopG;

        /// <summary>完整的複本（三份牛奶的目標也各自複製，改複本不影響原本的）。</summary>
        public MilkSettings Clone()
        {
            var copy = (MilkSettings)MemberwiseClone();
            copy.latte = latte?.Clone();
            copy.cappuccino = cappuccino?.Clone();
            copy.hotCocoa = hotCocoa?.Clone();
            return copy;
        }

        public List<string> Validate()
        {
            var problems = new List<string>();
            if (milkGPerMl <= 0f || iceGPerMl <= 0f) problems.Add("牛奶、冰的密度必須大於 0");
            if (coolPerSecond < 0f) problems.Add("冷卻的速度不能是負的");
            if (heatCPerSecond <= 0f || heatReferenceG <= 0f) problems.Add("加熱的速度和它的牛奶量必須大於 0");
            if (sprayHeatFactor < 0f || sprayHeatFactor > 1f) problems.Add("噴濺時的加熱要在 0–1 之間");
            if (sprayReachMm <= 0f) problems.Add("噴濺碰得到牛奶的距離必須大於 0");
            if (!(0f <= stretchBestMinMm && stretchBestMinMm <= stretchBestMaxMm && stretchBestMaxMm < stretchMaxMm && stretchMaxMm < rollMaxMm))
                problems.Add("管口的深度區間順序不對（0 ≤ 進氣最快的下限 ≤ 上限 < 進氣區的底 < 捲入區的底）");
            if (aerateMlPerSecond <= 0f) problems.Add("進氣的速度必須大於 0");
            if (sprayAirMlPerSecond < 0f || spraySpillGPerSecond < 0f || spillToleranceG < 0f) problems.Add("噴濺的數字不能是負的");
            if (!In01(fineAirQuality) || !In01(shallowAirQuality) || !In01(hotAirQuality) || !In01(sprayAirQuality))
                problems.Add("打進去的泡有多細（四個品質）要在 0–1 之間");
            if (hotAirRampC <= 0f) problems.Add("熱了才進氣的過渡溫度必須大於 0");
            if (!(0f <= spinBestMin && spinBestMin < spinBestMax && spinBestMax <= 1f)) problems.Add("轉得最好的偏心範圍要在 0–1 之間，而且下限小於上限");
            if (!In01(spinAtWorst) || !In01(deepSpinFactor)) problems.Add("轉的效果（偏心、太深）要在 0–1 之間");
            if (rollFinePerSecond <= 0f || rollMixPerSecond <= 0f) problems.Add("捲入的速度必須大於 0");
            if (separateAfterSeconds < 0f || separatePerSecond < 0f || swirlMixPerSecond < 0f) problems.Add("分層、搖的數字不能是負的");
            if (tapFineGain < 0f || tapFineGainMax < 0f) problems.Add("敲奶缸的效果不能是負的");
            if (!(0f <= fineOk && fineOk <= fineGreat && fineGreat <= 1f)) problems.Add("泡的細緻：要 0 ≤「不錯」≤「很棒」≤ 1");
            if (!(fineGreat <= silkyFineMin && silkyFineMin <= 1f)) problems.Add("「綿密」的門檻要在「很棒」和 1 之間");
            if (!(0f <= mixedOk && mixedOk <= mixedGreat && mixedGreat <= 1f)) problems.Add("泡和牛奶融合的程度：要 0 ≤「不錯」≤「很棒」≤ 1");
            if (foamTextureMinRatio < 0f) problems.Add("不看泡的門檻不能是負的");
            if (latte == null || cappuccino == null || hotCocoa == null) problems.Add("拿鐵、卡布奇諾、熱可可的牛奶目標不能是空的");
            latte?.Validate("拿鐵", problems);
            cappuccino?.Validate("卡布奇諾", problems);
            hotCocoa?.Validate("熱可可", problems);
            foreach (MilkTarget t in new[] { latte, cappuccino, hotCocoa })
                if (t != null && fridgeTempC >= t.tempOkMinC) problems.Add("冰箱拿出來的牛奶溫度要比「不錯」的下限低");
            if (cappuccinoCupG <= 0f || latteCupG <= 0f || icedGlassG <= 0f || pitcherMl <= 0f) problems.Add("杯子、奶缸的容量必須大於 0");
            if (!(0f < fillOkMin && fillOkMin <= fillGreatMin && fillGreatMin <= 1f)) problems.Add("倒進杯子的量：要 0 <「不錯」≤「很棒」≤ 1");
            if (overflowToleranceG < 0f) problems.Add("滿出來的容許量不能是負的");
            if (americanoMinWaterG <= 0f || americanoWaterG < americanoMinWaterG) problems.Add("美式的熱水要大於 0，而且配方的水量不能少於「算美式」的門檻");
            if (cocoaScoopG <= 0f || cocoaScoops < 1 || cocoaPasteWaterG < 0f || cocoaStirTurns < 0f || cocoaMlPerG < 0f) problems.Add("熱可可的配方不對（一匙的量、匙數要大於 0，其他不能是負的）");
            if (!(0f <= cocoaGreatTolerance && cocoaGreatTolerance <= cocoaOkTolerance)) problems.Add("可可粉的容許差：「不錯」的範圍不能比「很棒」小");
            if (iceScoopG <= 0f || icedIceScoops < 1 || icedLatteMilkG <= 0f || icedAmericanoWaterG < 0f) problems.Add("冰飲的配方不對（冰、牛奶要大於 0）");
            if (traceG < 0f) problems.Add("「當作沒有」的量不能是負的");
            if (soundPitchTopC <= fridgeTempC) problems.Add("聲音的最高音的溫度要比冰牛奶高");
            // 手感（吧台第二輪 B 段）
            if (bottlePourGPerSecond <= 0f || bottleMilkG <= 0f || bottlePourStartTilt >= bottlePourFullTilt) problems.Add("牛奶瓶倒的速度、一瓶的量要大於 0，開始倒的角度要比最快的角度小");
            if (!(0f < pitcherPourMinGPerSecond && pitcherPourMinGPerSecond <= pitcherPourGPerSecond && pitcherPourGPerSecond <= pitcherPourMaxGPerSecond))
                problems.Add("奶缸倒進杯子的流量：要 0 < 最小 ≤ 預設 ≤ 最大");
            if (pitcherPourStartTilt >= pitcherPourFullTilt) problems.Add("奶缸開始倒的角度要比最快的角度小");
            if (pitcherInnerRadiusM <= 0f) problems.Add("奶缸的半徑必須大於 0");
            if (!(0f <= steamValveDeadDegrees && steamValveDeadDegrees < steamValveMaxDegrees)) problems.Add("蒸氣閥的角度：要 0 ≤ 空的角度 < 全開的角度");
            if (steamValvePointerGain <= 0f || purgeClickSeconds <= 0f || purgeClickMaxHoldSeconds <= 0f || purgeMinSeconds < 0f) problems.Add("蒸氣開關的手感數字不對（要大於 0）");
            if (!(desktopDepthMinMm < dockStartDepthMm && dockStartDepthMm < desktopDepthMaxMm)) problems.Add("桌面的管口深度：要 最淺 < 掛上時的深度 < 最深");
            if (!In01(dockOffCenter) || !In01(wandInsideRadius01)) problems.Add("偏心、伸進奶缸的範圍要在 0–1 之間");
            if (desktopDepthMmPerDegree <= 0f || desktopSteamScrollStep <= 0f || easySinkMmPerSecond < 0f || easyStretchSeconds < 0f) problems.Add("桌面打奶泡的手感數字不對");
            if (hapticSteamMax < 0f || hapticSteamInterval <= 0f || hapticHotPulse < 0f) problems.Add("震動的數字不對");
            if (thermometerMaxC <= thermometerMinC || thermometerSweepDegrees <= 0f) problems.Add("溫度計的刻度不對");
            if (swirlMinSpeed < 0f || swirlFullSpeed <= swirlMinSpeed || swirlMinTurnDegreesPerSecond < 0f || desktopSwirlFullDegreesPerSecond <= 0f) problems.Add("搖奶缸的數字不對");
            if (desktopTapClickSeconds <= 0f || tapSpeed <= 0f || tapHeight <= 0f) problems.Add("敲奶缸的數字不對");
            if (wipeRadius <= 0f || wipeSpeed < 0f) problems.Add("擦蒸氣管的數字不對");
            if (hotWaterGPerSecond <= 0f || hotWaterKnobDegrees <= 0f) problems.Add("熱水出水管的數字必須大於 0");
            if (!(0f < fridgeOpenDegrees && fridgeOpenDegrees < fridgeDoorMaxDegrees) || fridgeSwingDegreesPerSecond <= 0f || fridgeAutoCloseSeconds <= 0f)
                problems.Add("冰箱門的數字不對（0 < 算開著的角度 < 最大的角度，速度、自動關的秒數大於 0）");
            if (desktopStirDegreesPerTurn <= 0f || scoopDipDepthM <= 0f || scoopDumpTilt <= 0f) problems.Add("攪拌、量匙的數字必須大於 0");
            return problems;
        }

        static bool In01(float v) => v >= 0f && v <= 1f;
    }
}
