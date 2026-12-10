using System;

namespace Homebound.Core
{
    /// <summary>
    /// 一次手沖的模擬（DESIGN.md §5 M5 第五批）：每一小段時間告訴它「現在注水的速度、落在濾杯的哪裡」，
    /// 它算出粉吸了多少、濾杯裡還有多少水、流到下壺多少。
    /// <list type="bullet">
    /// <item>粉先吸水（每公克粉吸住約 2 公克），吸飽之後水才會往下流。</item>
    /// <item>濾杯裡的水越多流得越快；磨得越細流得越慢。</item>
    /// <item>碼表從第一滴水開始，到最後一次注水之後濾杯滴完為止。</item>
    /// <item>時間倍速（<see cref="CoffeeSettings.pourTimeScale"/>）：碼表和滴水的速度是實際的幾倍；注水的公克數是實際的。</item>
    /// </list>
    /// 純規則：不知道場景。水壺的傾斜、水柱落在哪裡由外面算。
    /// </summary>
    public sealed class PourOverBrew
    {
        /// <summary>濾杯裡的水少於這麼多（公克）就算滴完了。</summary>
        public const float DrainedG = 1f;
        /// <summary>注水位置的三圈：中心、中間、外圈（照粉床半徑的比例）；理想的水量分配。</summary>
        const float InnerRing = 0.34f;
        const float OuterRing = 0.72f;
        static readonly float[] IdealShare = { 0.25f, 0.5f, 0.25f };

        readonly CoffeeSettings _settings;
        readonly float[] _ring = new float[3];
        bool _pouring;
        float _pauseStartedAtG = -1f;
        float _pauseSeconds;

        public float DoseG { get; }
        /// <summary>磨豆機的刻度。</summary>
        public float Grind { get; }

        /// <summary>碼表（秒）：第一滴水之後才開始走，之後一直走。「滴完的那一刻」看 <see cref="BrewSeconds"/>。</summary>
        public float Seconds { get; private set; }
        /// <summary>注進濾杯的水（公克；灑到外面的不算）。</summary>
        public float PouredG { get; private set; }
        /// <summary>粉吸住的水。</summary>
        public float HeldG { get; private set; }
        /// <summary>濾杯裡還沒流下去的水。</summary>
        public float BedG { get; private set; }
        /// <summary>流到下壺的咖啡。</summary>
        public float ServerG { get; private set; }
        /// <summary>灑到濾杯外面或滿出來的水。</summary>
        public float SpilledG { get; private set; }
        /// <summary>
        /// 悶蒸時注了多少水：第一次「注了一點就停下來、停得夠久」的那一次，停下來時已經注的量；沒有悶蒸是 -1。
        /// （停下來時注的量要在設定的範圍內、停的時間要夠，見 <see cref="CoffeeSettings.bloomSeconds"/>。）
        /// </summary>
        public float BloomWaterG { get; private set; } = -1f;
        public bool Bloomed => BloomWaterG >= 0f;
        /// <summary>沖煮的秒數：最近一次注水之後，濾杯滴完那一刻的碼表；還沒滴完（或又注水了）是 -1。</summary>
        public float BrewSeconds { get; private set; } = -1f;
        public bool Started => PouredG > 0f;
        /// <summary>最近一次注水之後，濾杯已經滴完（悶蒸等待時也可能是 true；再注水就變回 false）。</summary>
        public bool Drained => BrewSeconds >= 0f;
        /// <summary>
        /// 悶蒸的等待（吧台第二輪 B 段，指引的倒數用）：還沒算悶蒸過、注了一點水停下來之後，已經停了幾秒（碼表的秒；沒有在等是 0）。
        /// 停下來時注了多少水在 <see cref="BloomPauseAtG"/>（沒有在等是 -1）。
        /// </summary>
        public float BloomPauseSeconds => !Bloomed && _pauseStartedAtG >= 0f ? _pauseSeconds : 0f;
        public float BloomPauseAtG => !Bloomed ? _pauseStartedAtG : -1f;

        /// <summary>濾杯裡的水每過這麼多秒（碼表的秒）剩下約三分之一。</summary>
        public float DrainSeconds => _settings.drainSecondsAtTarget * (float)Math.Pow(_settings.grindTarget / Grind, _settings.drainGrindExponent);

        public PourOverBrew(CoffeeSettings settings, float doseG, float grind)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (doseG <= 0f) throw new ArgumentOutOfRangeException(nameof(doseG), "沒有粉不能沖");
            DoseG = doseG;
            Grind = Math.Min(settings.grindMax, Math.Max(settings.grindMin, grind));
        }

        /// <summary>
        /// 經過 realDt 秒（實際的時間）。pourGPerSecond 是這段時間注水的速度（實際的每秒公克數，0 = 沒有在注）；
        /// radius01 是水柱落在粉床的哪裡：0 正中央、1 粉床的邊緣，大於 1 是落在濾杯外面（灑了）。
        /// </summary>
        public void Step(float realDt, float pourGPerSecond, float radius01)
        {
            if (realDt <= 0f) return;
            float simDt = realDt * _settings.pourTimeScale;
            float poured = Math.Max(0f, pourGPerSecond) * realDt;
            if (poured > 0f)
            {
                if (radius01 > 1f)
                {
                    SpilledG += poured;
                }
                else
                {
                    PouredG += poured;
                    _ring[radius01 < InnerRing ? 0 : radius01 < OuterRing ? 1 : 2] += poured;
                    float capacity = _settings.groundsHoldGPerG * DoseG;
                    float absorbed = Math.Min(poured, Math.Max(0f, capacity - HeldG));
                    HeldG += absorbed;
                    BedG += poured - absorbed;
                    // 滴完之後又注水（例如悶蒸之後的第二次注水）：沖煮還沒結束
                    BrewSeconds = -1f;
                }
            }
            if (!Started) return;

            // 碼表開始之後一直走（悶蒸等待時濾杯也會滴完，那不是結束）；要不要停在「滴完的那一刻」由 BrewSeconds 記
            Seconds += simDt;
            TrackBloom(poured > 0f && radius01 <= 1f, simDt);

            if (BedG > 0f)
            {
                float outG = BedG * (1f - (float)Math.Exp(-simDt / DrainSeconds));
                BedG -= outG;
                ServerG += outG;
            }
            if (BedG > _settings.dripperCapacityG)
            {
                SpilledG += BedG - _settings.dripperCapacityG;
                BedG = _settings.dripperCapacityG;
            }
            if (poured <= 0f && BrewSeconds < 0f && BedG <= DrainedG) BrewSeconds = Seconds;
        }

        /// <summary>停下來的時候記下已經注的量；停得夠久、而且那個量在悶蒸的範圍內，就算有悶蒸（只認第一次）。</summary>
        void TrackBloom(bool pouringNow, float simDt)
        {
            if (Bloomed) return;
            if (pouringNow)
            {
                _pouring = true;
                _pauseStartedAtG = -1f;
                _pauseSeconds = 0f;
                return;
            }
            if (_pouring)
            {
                _pouring = false;
                _pauseStartedAtG = PouredG;
                _pauseSeconds = 0f;
            }
            if (_pauseStartedAtG < 0f) return;
            _pauseSeconds += simDt;
            if (_pauseSeconds >= _settings.bloomSeconds && _pauseStartedAtG >= _settings.bloomWaterMinG && _pauseStartedAtG <= _settings.bloomWaterMaxG)
                BloomWaterG = _pauseStartedAtG;
        }

        /// <summary>注水的均勻程度（0–1）：三圈的水量分配和理想（中心 1：中間 2：外圈 1）差多少。還沒注水是 0。</summary>
        public float Evenness
        {
            get
            {
                float total = _ring[0] + _ring[1] + _ring[2];
                if (total <= 0f) return 0f;
                float distance = 0f;
                for (int i = 0; i < 3; i++) distance += Math.Abs(_ring[i] / total - IdealShare[i]);
                return Math.Max(0f, 1f - distance / 1.5f);
            }
        }

        /// <summary>這一杯的結果。還沒滴完就倒出來也可以（照現在的碼表算）。</summary>
        public DrinkResult Finish()
        {
            CoffeeSettings s = _settings;
            float seconds = Drained ? BrewSeconds : Seconds;
            float water = PouredG;
            DrinkNotes notes = DrinkNotes.None;
            if (DoseG < s.pourDoseG - 1f) notes |= DrinkNotes.UnderDosed;
            bool bloomed = Bloomed;
            if (!bloomed) notes |= DrinkNotes.NoBloom;
            bool even = Evenness >= s.evenPourMin;
            if (!even) notes |= DrinkNotes.UnevenPour;
            if (Grind < s.grindTarget - s.grindOk) notes |= DrinkNotes.TooFine;
            if (Grind > s.grindTarget + s.grindOk) notes |= DrinkNotes.TooCoarse;
            if (seconds < s.pourSecondsGreatMin) notes |= DrinkNotes.TooFast;
            if (seconds > s.pourSecondsGreatMax) notes |= DrinkNotes.TooSlow;
            if (water < s.pourWaterG - s.pourWaterGreatG) notes |= DrinkNotes.TooLittle;
            if (water > s.pourWaterG + s.pourWaterGreatG) notes |= DrinkNotes.TooMuch;
            bool spilled = SpilledG > s.spillToleranceG;
            if (spilled) notes |= DrinkNotes.Spilled;

            float ratio = water / DoseG;
            float extraction = 0.5f * (seconds / s.PourSecondsTarget) + 0.2f * (ratio / s.PourRatio) + 0.3f * (s.grindTarget / Grind);
            float waterOff = Math.Abs(water - s.pourWaterG);
            float grindOff = Math.Abs(Grind - s.grindTarget);
            DrinkGrade grade;
            if (waterOff <= s.pourWaterGreatG && seconds >= s.pourSecondsGreatMin && seconds <= s.pourSecondsGreatMax
                && grindOff <= s.grindGreat && bloomed && even && !spilled && (notes & DrinkNotes.UnderDosed) == 0)
                grade = DrinkGrade.Great;
            else if (waterOff <= s.pourWaterOkG && seconds >= s.pourSecondsOkMin && seconds <= s.pourSecondsOkMax && grindOff <= s.grindOk)
                grade = DrinkGrade.Good;
            else
                grade = DrinkGrade.Poor;
            return new DrinkResult(DrinkKind.PourOver, grade, DrinkResult.TasteOf(extraction), notes, DoseG, water, seconds, extraction);
        }
    }
}
