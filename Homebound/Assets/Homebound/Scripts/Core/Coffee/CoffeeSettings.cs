using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 咖啡吧台的數字（DESIGN.md §5 M5 第五批）：一杯義式、一杯手沖的目標、容許範圍，和模擬用的係數。
    /// 每個數字都是這裡的一個欄位，內容清單（ContentLibrary.coffee）可以改。
    /// 目標是常見的做法（義式 18 g 粉、36 g 液重、25–30 秒；手沖 15 g 粉、240 g 水、兩分半到三分鐘），沒有特別查證；
    /// 評分故意寬鬆：這是好玩用的，不是考試。
    /// </summary>
    [Serializable]
    public sealed class CoffeeSettings
    {
        // ---- 義式：目標 ----

        /// <summary>粉量（公克）。磨豆機照這個數字定量出粉。</summary>
        public float espressoDoseG = 18f;
        /// <summary>粉量少於目標這麼多，就算粉不夠（太早把把手從磨豆機拿走）。</summary>
        public float espressoDoseToleranceG = 1.0f;
        /// <summary>杯子裡的液重（公克）。</summary>
        public float espressoYieldG = 36f;
        /// <summary>液重差在這個範圍內是「很棒」、在下一個範圍內是「不錯」。</summary>
        public float espressoYieldGreatG = 3f;
        public float espressoYieldOkG = 8f;
        /// <summary>萃取的秒數（從開始加壓算；預浸的時間打折，見 <see cref="preinfusionDiscount"/>）：很棒、不錯的範圍。</summary>
        public float espressoSecondsGreatMin = 24f;
        public float espressoSecondsGreatMax = 31f;
        public float espressoSecondsOkMin = 19f;
        public float espressoSecondsOkMax = 38f;
        /// <summary>填壓的力道（0–1）到這個數字就算夠；填壓器歪超過這個角度（度）就算壓歪。</summary>
        public float tampEnough = 0.6f;
        public float tampLevelDegrees = 4f;
        /// <summary>預浸：全壓之前低壓的秒數在這個範圍內，算有做預浸（只是一句稱讚，不影響等級）。</summary>
        public float preinfusionSecondsMin = 3f;
        public float preinfusionSecondsMax = 12f;
        /// <summary>評分時，預浸的秒數只算這個比例（有做預浸的那一杯，碼表上久一點是正常的）。</summary>
        public float preinfusionDiscount = 0.4f;
        /// <summary>
        /// 敲掉粉餅之後沒用毛巾擦粉碗就接粉（第八批 bar1，使用者 2026-12-10 的第 8 點）：這一杯最多是哪一級
        /// （0 可惜、1 不錯、2 很棒＝不扣分）。預設 1：只是「很棒」變「不錯」、多一句說明，不會變成懲罰。
        /// </summary>
        public int wetBasketMaxGrade = 1;

        // ---- 義式：模擬 ----

        /// <summary>全壓（bar）。壓力到全壓的三分之二以上才算「全壓」，之前都算預浸。</summary>
        public float fullPressureBar = 9f;
        /// <summary>粉餅吸飽水之前不會滴出來：目標粉量要吸多少水（公克），照粉量等比例。</summary>
        public float puckSoakG = 28f;
        /// <summary>吸水的速度：每 bar 每秒幾公克（9 bar 時約 4.7 g/s，約 6 秒滴出第一滴）。</summary>
        public float soakGPerBarSecond = 0.52f;
        /// <summary>滴出來的速度：每 bar 每秒幾公克（9 bar、粉量和填壓都剛好時約 1.7 g/s）。</summary>
        public float flowGPerBarSecond = 0.185f;
        /// <summary>完全沒壓、壓得很歪時，流速變成幾倍；粉量不夠時流速照「目標 ÷ 實際」的這個次方變快。</summary>
        public float looseTampFlowFactor = 1.8f;
        public float unevenTampFlowFactor = 1.35f;
        public float lowDoseExponent = 2f;
        /// <summary>萃取到後面粉餅的阻力變小，流速最多變快這個比例。</summary>
        public float lateFlowGain = 0.25f;
        /// <summary>拉霸機（Leva）：拉到底時的水壓（預浸）、放手瞬間的壓力、回到頂之前的壓力（bar），和活塞一次推出去的水量（公克）。</summary>
        public float leverLineBar = 2.5f;
        public float leverPeakBar = 9f;
        public float leverEndBar = 4f;
        public float leverStrokeG = 62f;
        /// <summary>拉霸機的粉磨得粗一點：流速是標準的幾倍（彈簧的壓力一路往下降，不這樣整杯會拖太久）。</summary>
        public float leverFlowScale = 1.5f;

        // ---- 手沖：目標 ----

        public float pourDoseG = 15f;
        /// <summary>注進濾杯的總水量（公克）。</summary>
        public float pourWaterG = 240f;
        public float pourWaterGreatG = 12f;
        public float pourWaterOkG = 30f;
        /// <summary>
        /// 悶蒸：一開始注一點水（這個範圍內）就停下來，停至少 <see cref="bloomSeconds"/> 秒（碼表的秒）再繼續注，就算有悶蒸。
        /// 一路慢慢注到底、沒有停，不算。
        /// </summary>
        public float bloomWaterMinG = 20f;
        public float bloomWaterMaxG = 60f;
        public float bloomSeconds = 15f;
        /// <summary>整個沖煮的秒數（第一滴水到濾杯滴完）：很棒、不錯的範圍。</summary>
        public float pourSecondsGreatMin = 145f;
        public float pourSecondsGreatMax = 185f;
        public float pourSecondsOkMin = 115f;
        public float pourSecondsOkMax = 220f;
        /// <summary>磨豆機的刻度：範圍、手沖的目標、很棒和不錯的容許差。</summary>
        public float grindMin = 1f;
        public float grindMax = 16f;
        public float grindTarget = 9f;
        public float grindGreat = 1f;
        public float grindOk = 2.5f;
        /// <summary>注水的均勻程度（0–1）到這個數字就算均勻（有繞圈，沒有只沖中間或一直沖到濾紙邊）。</summary>
        public float evenPourMin = 0.6f;
        /// <summary>灑到濾杯外面、或滿出來超過這麼多（公克），就算灑了。</summary>
        public float spillToleranceG = 15f;

        // ---- 手沖：模擬 ----

        /// <summary>濾杯裡的水流下去的快慢：刻度在目標時，水量每過這麼多秒剩下約三分之一。越細越慢，照（目標 ÷ 刻度）的次方算。</summary>
        public float drainSecondsAtTarget = 15f;
        public float drainGrindExponent = 1.5f;
        /// <summary>每公克粉會吸住幾公克水（不會流到下壺）。</summary>
        public float groundsHoldGPerG = 2f;
        /// <summary>濾杯最多裝多少水（公克），超過就滿出來。</summary>
        public float dripperCapacityG = 320f;
        /// <summary>
        /// 手沖的時間倍速：碼表和濾杯滴水的速度是實際的幾倍（預設 2：碼表上的三分鐘，實際等一分半）。
        /// 注水的公克數是實際的，所以倍速越高，手要注得越快。想照真實的節奏就設 1。
        /// </summary>
        public float pourTimeScale = 2f;

        // ---- 吧台第二輪：打奶泡、熱可可、冰飲、新杯子，和這些操作的手感 ----

        /// <summary>打奶泡、熱可可、冰飲、新杯子的數字（吧台第二輪；全部在 <see cref="MilkSettings"/> 裡，使用者照自己的習慣改）。</summary>
        public MilkSettings milk = new MilkSettings();

        /// <summary>義式的沖煮比（液重 ÷ 粉重）和秒數的目標中間值。</summary>
        public float EspressoRatio => espressoYieldG / espressoDoseG;
        public float EspressoSecondsTarget => (espressoSecondsGreatMin + espressoSecondsGreatMax) / 2f;
        public float PourRatio => pourWaterG / pourDoseG;
        public float PourSecondsTarget => (pourSecondsGreatMin + pourSecondsGreatMax) / 2f;

        public CoffeeSettings Clone()
        {
            var copy = (CoffeeSettings)MemberwiseClone();
            // MemberwiseClone 是淺的：不複製的話複本和原本共用同一份 milk
            copy.milk = milk?.Clone();
            return copy;
        }

        public List<string> Validate()
        {
            var problems = new List<string>();
            if (espressoDoseG <= 0f || pourDoseG <= 0f) problems.Add("粉量必須大於 0");
            if (espressoYieldG <= 0f || pourWaterG <= 0f) problems.Add("液重、水量必須大於 0");
            if (espressoYieldGreatG < 0f || espressoYieldOkG < espressoYieldGreatG) problems.Add("義式液重：「不錯」的範圍不能比「很棒」小");
            if (pourWaterGreatG < 0f || pourWaterOkG < pourWaterGreatG) problems.Add("手沖水量：「不錯」的範圍不能比「很棒」小");
            if (!(espressoSecondsOkMin <= espressoSecondsGreatMin && espressoSecondsGreatMin < espressoSecondsGreatMax && espressoSecondsGreatMax <= espressoSecondsOkMax))
                problems.Add("義式秒數的範圍順序不對（不錯下限 ≤ 很棒下限 < 很棒上限 ≤ 不錯上限）");
            if (!(pourSecondsOkMin <= pourSecondsGreatMin && pourSecondsGreatMin < pourSecondsGreatMax && pourSecondsGreatMax <= pourSecondsOkMax))
                problems.Add("手沖秒數的範圍順序不對（不錯下限 ≤ 很棒下限 < 很棒上限 ≤ 不錯上限）");
            if (fullPressureBar <= 0f || soakGPerBarSecond <= 0f || flowGPerBarSecond <= 0f || puckSoakG <= 0f) problems.Add("義式模擬的係數必須大於 0");
            if (leverStrokeG <= 0f || leverPeakBar <= 0f || leverEndBar < 0f || leverLineBar < 0f) problems.Add("拉霸的係數不對");
            if (!(grindMin < grindMax) || grindTarget < grindMin || grindTarget > grindMax) problems.Add("磨豆機的刻度範圍或目標不對");
            if (grindGreat < 0f || grindOk < grindGreat) problems.Add("刻度：「不錯」的範圍不能比「很棒」小");
            if (drainSecondsAtTarget <= 0f || dripperCapacityG <= 0f || groundsHoldGPerG < 0f) problems.Add("手沖模擬的係數不對");
            if (pourTimeScale < 0.25f || pourTimeScale > 8f) problems.Add("手沖的時間倍速要在 0.25–8 之間");
            if (bloomWaterMinG < 0f || bloomWaterMaxG < bloomWaterMinG || bloomSeconds <= 0f) problems.Add("悶蒸的範圍不對");
            if (tampEnough <= 0f || tampEnough > 1f) problems.Add("填壓夠不夠的門檻要在 0–1 之間");
            if (preinfusionDiscount < 0f || preinfusionDiscount > 1f) problems.Add("預浸的折扣要在 0–1 之間");
            if (wetBasketMaxGrade < 0 || wetBasketMaxGrade > 2) problems.Add("沒擦粉碗的上限等級要在 0–2 之間（0 可惜、1 不錯、2 不扣分）");
            if (milk == null) problems.Add("打奶泡的設定不能是空的");
            else problems.AddRange(milk.Validate());
            return problems;
        }
    }
}
