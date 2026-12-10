using System;

namespace Homebound.Core
{
    /// <summary>
    /// 一次義式萃取的模擬（DESIGN.md §5 M5 第五批）：每一小段時間給它「現在的壓力」，它算出吸了多少水、滴出多少。
    /// 壓力從哪裡來不關它的事：Strada 是撥桿的角度，Leva 是彈簧（<see cref="LeverSpring"/>）。
    /// <list type="bullet">
    /// <item>粉餅先吸水，吸飽之前不會滴（9 bar 時約 6 秒看到第一滴）。</item>
    /// <item>吸飽之後，流速照壓力算；粉不夠、沒壓、壓歪都會流得比較快。</item>
    /// <item>壓力歸零之後還會滴一下子。</item>
    /// </list>
    /// 純規則：不知道場景、不知道杯子在不在。杯子接到多少由外面算，最後交給 <see cref="Finish"/>。
    /// </summary>
    public sealed class EspressoShot
    {
        /// <summary>壓力低於這個數字就當作沒有壓力（bar）。</summary>
        public const float NoPressure = 0.05f;
        /// <summary>壓力歸零之後，流速每過這麼多秒剩下約三分之一（滴完的尾巴）。</summary>
        const float TailSeconds = 0.35f;
        /// <summary>壓歪到「超過容許再多這麼多度」時，流速就到壓歪的上限。</summary>
        const float FullUnevenDegrees = 10f;

        readonly CoffeeSettings _settings;
        bool _reachedFull;

        public float DoseG { get; }
        /// <summary>填壓的力道（0–1）。</summary>
        public float Tamp { get; }
        /// <summary>填壓器歪了幾度。</summary>
        public float TiltDegrees { get; }

        /// <summary>加壓了幾秒（碼表）。壓力歸零時不走。</summary>
        public float Seconds { get; private set; }
        /// <summary>全壓之前低壓的秒數（預浸）。</summary>
        public float PreinfusionSeconds { get; private set; }
        /// <summary>粉餅吸了多少水。</summary>
        public float SoakedG { get; private set; }
        /// <summary>滴出來的總量（不管有沒有杯子接）。</summary>
        public float YieldG { get; private set; }
        /// <summary>現在的流速（g/s）。</summary>
        public float FlowGPerSecond { get; private set; }
        /// <summary>上一步進到粉餅裡的水（吸的＋流出去的；拉霸的活塞照這個量前進）。</summary>
        public float LastMovedG { get; private set; }
        /// <summary>第一滴出現時碼表幾秒；還沒滴是 -1。</summary>
        public float FirstDropSeconds { get; private set; } = -1f;
        public float PeakBar { get; private set; }
        public bool Started => Seconds > 0f;
        public bool Dripping => FlowGPerSecond > 0.02f;

        /// <summary>粉餅要吸多少水才會開始滴（照粉量等比例）。</summary>
        public float SoakNeededG => _settings.puckSoakG * DoseG / _settings.espressoDoseG;

        /// <summary>這台機器的流速是標準的幾倍（拉霸機的粉磨得粗一點，見 <see cref="CoffeeSettings.leverFlowScale"/>）。</summary>
        public float FlowScale { get; }

        /// <summary>這份粉是接在沒擦過的粉碗裡（敲掉粉餅之後沒用毛巾擦；第八批 bar1）。</summary>
        public bool WetBasket { get; }

        public EspressoShot(CoffeeSettings settings, float doseG, float tamp, float tiltDegrees, float flowScale = 1f, bool wetBasket = false)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (doseG <= 0f) throw new ArgumentOutOfRangeException(nameof(doseG), "沒有粉不能萃取");
            DoseG = doseG;
            Tamp = Clamp01(tamp);
            TiltDegrees = Math.Abs(tiltDegrees);
            FlowScale = flowScale > 0f ? flowScale : 1f;
            WetBasket = wetBasket;
        }

        /// <summary>粉量、填壓對流速的影響（1 = 都剛好）。</summary>
        public float PuckFlowFactor
        {
            get
            {
                float dose = (float)Math.Pow(_settings.espressoDoseG / DoseG, _settings.lowDoseExponent);
                float tamp = Lerp(_settings.looseTampFlowFactor, 1f, Clamp01(Tamp / _settings.tampEnough));
                float over = Clamp01((TiltDegrees - _settings.tampLevelDegrees) / FullUnevenDegrees);
                float tilt = Lerp(1f, _settings.unevenTampFlowFactor, over);
                return dose * tamp * tilt * FlowScale;
            }
        }

        /// <summary>經過 dt 秒，這段時間的壓力是 pressureBar。</summary>
        public void Step(float dt, float pressureBar)
        {
            LastMovedG = 0f;
            if (dt <= 0f) return;
            if (pressureBar <= NoPressure)
            {
                // 沒有壓力：碼表不走，剩下的滴完
                if (FlowGPerSecond > 0f)
                {
                    YieldG += FlowGPerSecond * Math.Min(dt, TailSeconds);
                    FlowGPerSecond *= (float)Math.Exp(-dt / TailSeconds);
                    if (FlowGPerSecond < 0.02f) FlowGPerSecond = 0f;
                }
                return;
            }

            Seconds += dt;
            if (pressureBar > PeakBar) PeakBar = pressureBar;
            if (pressureBar >= _settings.fullPressureBar * 2f / 3f) _reachedFull = true;
            else if (!_reachedFull) PreinfusionSeconds += dt;

            float needed = SoakNeededG;
            if (SoakedG < needed)
            {
                float soak = Math.Min(needed - SoakedG, pressureBar * _settings.soakGPerBarSecond * dt);
                SoakedG += soak;
                LastMovedG = soak;
                FlowGPerSecond = 0f;
                if (SoakedG >= needed - 1e-4f) FirstDropSeconds = Seconds;
                return;
            }

            float late = 1f + _settings.lateFlowGain * Clamp01(YieldG / 60f);
            FlowGPerSecond = pressureBar * _settings.flowGPerBarSecond * PuckFlowFactor * late;
            float moved = FlowGPerSecond * dt;
            YieldG += moved;
            LastMovedG = moved;
        }

        /// <summary>評分用的秒數：預浸的時間打折（有做預浸的那一杯，碼表上久一點是正常的）。</summary>
        public float ScoredSeconds => Seconds - (1f - _settings.preinfusionDiscount) * PreinfusionSeconds;

        /// <summary>
        /// 這一杯的結果。inCupG 是杯子裡實際接到的量（沒放杯子、太早拿走都會比 <see cref="YieldG"/> 少）。
        /// 要在「杯子不再接了」的那一刻呼叫（撥桿撥回滴完、或把杯子拿走）：秒數用的是呼叫當下的碼表。
        /// 拉霸機把杯子拿走之後彈簧還會繼續走，那一段不算在這一杯裡。
        /// </summary>
        public DrinkResult Finish(float inCupG)
        {
            CoffeeSettings s = _settings;
            float cup = Math.Max(0f, inCupG);
            float scored = ScoredSeconds;
            DrinkNotes notes = DrinkNotes.None;
            if (DoseG < s.espressoDoseG - s.espressoDoseToleranceG) notes |= DrinkNotes.UnderDosed;
            if (Tamp < s.tampEnough) notes |= DrinkNotes.LightTamp;
            if (TiltDegrees > s.tampLevelDegrees) notes |= DrinkNotes.UnevenTamp;
            if (scored < s.espressoSecondsGreatMin) notes |= DrinkNotes.TooFast;
            if (scored > s.espressoSecondsGreatMax) notes |= DrinkNotes.TooSlow;
            if (cup < s.espressoYieldG - s.espressoYieldGreatG) notes |= DrinkNotes.TooLittle;
            if (cup > s.espressoYieldG + s.espressoYieldGreatG) notes |= DrinkNotes.TooMuch;
            if (PreinfusionSeconds >= s.preinfusionSecondsMin && PreinfusionSeconds <= s.preinfusionSecondsMax) notes |= DrinkNotes.GoodPreinfusion;

            // 萃取的指數：主要看時間（流得快＝萃取不足），其次看量。量和「目標的液重」比，不和粉量比：
            // 粉不夠的那一杯流得快、喝起來淡而酸，不能因為「粉少、比例高」就算成萃取得多。
            float extraction = 0.75f * (scored / s.EspressoSecondsTarget) + 0.25f * (cup / s.espressoYieldG);
            const DrinkNotes flaws = DrinkNotes.UnderDosed | DrinkNotes.LightTamp | DrinkNotes.UnevenTamp;
            float off = Math.Abs(cup - s.espressoYieldG);
            DrinkGrade grade;
            if (off <= s.espressoYieldGreatG && scored >= s.espressoSecondsGreatMin && scored <= s.espressoSecondsGreatMax && (notes & flaws) == 0)
                grade = DrinkGrade.Great;
            else if (off <= s.espressoYieldOkG && scored >= s.espressoSecondsOkMin && scored <= s.espressoSecondsOkMax)
                grade = DrinkGrade.Good;
            else
                grade = DrinkGrade.Poor;
            // 沒擦粉碗：一個小小的扣分（寬鬆：預設只是「很棒」變「不錯」，其他都照算；設定 2 就完全不扣）
            if (WetBasket)
            {
                notes |= DrinkNotes.WetBasket;
                int cap = Math.Max(0, Math.Min(2, s.wetBasketMaxGrade));
                if ((int)grade > cap) grade = (DrinkGrade)cap;
            }
            return new DrinkResult(DrinkKind.Espresso, grade, DrinkResult.TasteOf(extraction), notes, DoseG, cup, Seconds, extraction);
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }

    /// <summary>
    /// 拉霸機（Leva）的彈簧：拉到底時水進來（預浸，水壓），放手之後彈簧把活塞推回去，壓力從高慢慢降；
    /// 活塞推出去的水量到了一次的行程，就回到頂、沒有壓力了。
    /// 用法：拉到底時 <see cref="Cock"/>，放手時 <see cref="Release"/>，每一步把 <see cref="EspressoShot.LastMovedG"/> 交給 <see cref="Advance"/>。
    /// </summary>
    public sealed class LeverSpring
    {
        readonly CoffeeSettings _settings;

        /// <summary>拉到底了、還沒放手（預浸中）。</summary>
        public bool HeldDown { get; private set; }
        /// <summary>放手了、彈簧正在把拉霸帶回去。</summary>
        public bool Returning { get; private set; }
        /// <summary>放手之後活塞推出去的水（公克）。</summary>
        public float PushedG { get; private set; }
        /// <summary>拉霸回彈的進度：0 在底、1 回到頂。</summary>
        public float Travel => Returning ? Math.Min(1f, PushedG / _settings.leverStrokeG) : HeldDown ? 0f : 1f;

        public LeverSpring(CoffeeSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>拉到底：水進到沖煮頭（預浸）。回彈到一半又拉到底，就重新開始一次行程。</summary>
        public void Cock()
        {
            HeldDown = true;
            Returning = false;
            PushedG = 0f;
        }

        /// <summary>放手：彈簧開始推。還沒拉到底就放手，什麼都不會發生。</summary>
        public void Release()
        {
            if (!HeldDown) return;
            HeldDown = false;
            Returning = true;
            PushedG = 0f;
        }

        /// <summary>現在的壓力（bar）。</summary>
        public float PressureBar
        {
            get
            {
                if (HeldDown) return _settings.leverLineBar;
                if (!Returning) return 0f;
                float t = Travel;
                return t >= 1f ? 0f : _settings.leverPeakBar + (_settings.leverEndBar - _settings.leverPeakBar) * t;
            }
        }

        /// <summary>這一步有 movedG 公克的水被推進粉餅：活塞照這個量前進；走完行程就停。</summary>
        public void Advance(float movedG)
        {
            if (!Returning || movedG <= 0f) return;
            PushedG += movedG;
            if (PushedG >= _settings.leverStrokeG) Returning = false;
        }
    }
}
