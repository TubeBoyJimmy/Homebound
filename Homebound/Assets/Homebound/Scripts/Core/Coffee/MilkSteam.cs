using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>蒸氣管的管口現在在哪一段（聲音、提示、步驟卡用；深度的數字在 <see cref="MilkSettings"/>）。</summary>
    public enum SteamZone
    {
        /// <summary>蒸氣關著（牛奶放著）。</summary>
        Off = 0,
        /// <summary>蒸氣開著，但管口離液面太遠（在液面上超過 <see cref="MilkSettings.sprayReachMm"/>）：碰不到牛奶，等於在空氣裡放蒸氣。</summary>
        Air = 1,
        /// <summary>管口露出液面一點點：噴濺。牛奶噴出去、打進很多粗泡。聲音：尖銳、不穩的噴濺聲。</summary>
        Spray = 2,
        /// <summary>液面下 0–8 mm：進氣（發泡）。聲音：一陣一陣的「嘶嘶」（像撕紙），音量照這一步打進去的空氣。</summary>
        Stretch = 3,
        /// <summary>液面下 8–30 mm：捲入。不再進氣，牛奶旋轉、泡變細、和牛奶融在一起。聲音：低沉、平穩的「轟」，越熱音越高。</summary>
        Roll = 4,
        /// <summary>超過 30 mm：太深。只加熱、幾乎不轉。聲音：悶悶的低鳴（捲入聲的低通版）。</summary>
        Deep = 5,
    }

    /// <summary>
    /// 牛奶（和奶類飲品裡牛奶、可可、冰、杯子那一半）的一句話。可以同時有好幾個。
    /// 前八個的順序照設計 §2.3 要加到 <see cref="DrinkNotes"/> 的順序；下一段（B）併進 <see cref="DrinkNotes"/> 時的對照寫在 <c>results/merge.md</c>。
    /// 「很棒」範圍外就有那一句（和 <see cref="DrinkNotes"/> 的 TooFast、TooSlow 一樣）：「不錯」的那一杯也可能有「太燙」。
    /// </summary>
    [Flags]
    public enum MilkNotes
    {
        None = 0,
        /// <summary>太燙、奶味變了（高於「很棒」的上限）。</summary>
        TooHot = 1 << 0,
        /// <summary>不夠熱（低於「很棒」的下限）。</summary>
        NotHot = 1 << 1,
        /// <summary>泡太粗（噴濺、太淺、熱了才進氣、沒有捲）。</summary>
        CoarseFoam = 1 << 2,
        /// <summary>泡太少（像牛奶咖啡）。</summary>
        ThinFoam = 1 << 3,
        /// <summary>泡太多（像乾卡布）。</summary>
        ThickFoam = 1 << 4,
        /// <summary>可可沒攪開（底下有粉沒化開）。</summary>
        Lumpy = 1 << 5,
        /// <summary>太水：冰飲的冰化掉了（倒了熱牛奶、熱水），或熱可可的粉太少（太淡）。</summary>
        Watery = 1 << 6,
        /// <summary>稱讚：奶泡綿密（像 <see cref="DrinkNotes.GoodPreinfusion"/>，不影響等級）。</summary>
        SilkyFoam = 1 << 7,
        /// <summary>泡和牛奶分層了（打完放太久沒搖）。設計之外新加的，見 merge.md。</summary>
        Separated = 1 << 8,
        /// <summary>熱可可的粉太多（太甜）。設計之外新加的，見 merge.md。</summary>
        TooSweet = 1 << 9,
        /// <summary>打奶泡時牛奶噴出去、灑了。</summary>
        MilkSpilled = 1 << 10,
        /// <summary>倒得太少（杯子不到九成滿）。</summary>
        CupShort = 1 << 11,
        /// <summary>倒到滿出來。</summary>
        CupOverflow = 1 << 12,
    }

    /// <summary>每一句給人看的說法（提示、測試的訊息、milk-sim.md 用）。</summary>
    public static class MilkNotesText
    {
        public static string Of(MilkNotes note)
        {
            switch (note)
            {
                case MilkNotes.TooHot: return "太燙、奶味變了";
                case MilkNotes.NotHot: return "不夠熱";
                case MilkNotes.CoarseFoam: return "泡太粗";
                case MilkNotes.ThinFoam: return "泡太少";
                case MilkNotes.ThickFoam: return "泡太多";
                case MilkNotes.Lumpy: return "可可沒攪開";
                case MilkNotes.Watery: return "太水";
                case MilkNotes.SilkyFoam: return "綿密";
                case MilkNotes.Separated: return "泡和牛奶分層了";
                case MilkNotes.TooSweet: return "太甜";
                case MilkNotes.MilkSpilled: return "牛奶噴出去了";
                case MilkNotes.CupShort: return "倒得太少";
                case MilkNotes.CupOverflow: return "滿出來了";
                default: return string.Empty;
            }
        }

        /// <summary>全部的句子用頓號接起來；沒有是「沒有問題」。</summary>
        public static string Describe(MilkNotes notes)
        {
            var parts = new List<string>();
            for (int bit = 0; bit < 31; bit++)
            {
                var flag = (MilkNotes)(1 << bit);
                if ((notes & flag) != 0) parts.Add(Of(flag));
            }
            return parts.Count == 0 ? "沒有問題" : string.Join("、", parts);
        }

        public static string GradeName(DrinkGrade grade)
        {
            switch (grade)
            {
                case DrinkGrade.Great: return "很棒";
                case DrinkGrade.Good: return "不錯";
                default: return "可惜";
            }
        }

        public static string ZoneName(SteamZone zone)
        {
            switch (zone)
            {
                case SteamZone.Off: return "關著";
                case SteamZone.Air: return "放蒸氣（碰不到牛奶）";
                case SteamZone.Spray: return "噴濺";
                case SteamZone.Stretch: return "進氣（嘶嘶）";
                case SteamZone.Roll: return "捲入（轟）";
                case SteamZone.Deep: return "太深（悶）";
                default: return zone.ToString();
            }
        }
    }

    /// <summary>從奶缸倒出去的一份牛奶（杯子記住它，見 <see cref="CupContents.AddMilk"/>）。</summary>
    public readonly struct MilkPour
    {
        /// <summary>牛奶（公克）。</summary>
        public readonly float MilkG;
        /// <summary>跟著倒出去的泡（空氣的毫升數）。</summary>
        public readonly float FoamMl;
        public readonly float TempC;
        /// <summary>泡有多細（0–1）。</summary>
        public readonly float Fine;
        /// <summary>泡和牛奶融在一起的程度（0–1）。</summary>
        public readonly float Mixed;
        /// <summary>這一缸打奶泡時噴出去了多少（公克）。</summary>
        public readonly float SteamSpilledG;
        /// <summary>有沒有打過（冰箱直接倒的冷牛奶是 false）。</summary>
        public readonly bool Steamed;

        public MilkPour(float milkG, float foamMl, float tempC, float fine, float mixed, float steamSpilledG, bool steamed)
        {
            MilkG = milkG;
            FoamMl = foamMl;
            TempC = tempC;
            Fine = fine;
            Mixed = mixed;
            SteamSpilledG = steamSpilledG;
            Steamed = steamed;
        }

        /// <summary>從冰箱直接倒的冷牛奶（冰拿鐵用）。</summary>
        public static MilkPour Cold(float milkG, float tempC) => new MilkPour(milkG, 0f, tempC, 1f, 1f, 0f, false);
    }

    /// <summary>牛奶的評分：等級、一句話，和幾個數字。</summary>
    public sealed class MilkResult
    {
        /// <summary>照哪一種飲品的目標評的（<see cref="DrinkMenu"/> 的 id）；用 <see cref="MilkTarget"/> 直接評的是空字串。</summary>
        public string DrinkId { get; }
        public DrinkGrade Grade { get; }
        public MilkNotes Notes { get; }
        public float MilkG { get; }
        public float TempC { get; }
        /// <summary>發泡量（空氣 ÷ 牛奶的毫升數）。</summary>
        public float FoamRatio { get; }
        public float Fine { get; }
        public float Mixed { get; }
        public float SpilledG { get; }

        public MilkResult(string drinkId, DrinkGrade grade, MilkNotes notes, float milkG, float tempC, float foamRatio, float fine, float mixed, float spilledG)
        {
            DrinkId = drinkId ?? string.Empty;
            Grade = grade;
            Notes = notes;
            MilkG = milkG;
            TempC = tempC;
            FoamRatio = foamRatio;
            Fine = fine;
            Mixed = mixed;
            SpilledG = spilledG;
        }

        public bool Has(MilkNotes note) => (Notes & note) != 0;

        public override string ToString()
        {
            return $"牛奶（{DrinkId}）：{MilkNotesText.GradeName(Grade)}（{MilkNotesText.Describe(Notes)}）{TempC:0.0} °C、發泡 {FoamRatio * 100f:0} %、細緻 {Fine:0.00}、融合 {Mixed:0.00}、{MilkG:0} g、灑了 {SpilledG:0.0} g";
        }
    }

    /// <summary>
    /// 打奶泡的模擬（吧台第二輪 A 段；設計 §2.3）。和 <see cref="EspressoShot"/>、<see cref="PourOverBrew"/> 一樣是純規則：不碰 Unity，
    /// 每一小段時間 <see cref="Step"/>（蒸氣開多大、管口在液面下多深、離奶缸中心多遠），最後 <see cref="Finish(string)"/> 給一個結果。
    /// <list type="bullet">
    /// <item>露出液面：噴濺——牛奶噴出去、打進粗泡、幾乎不熱。</item>
    /// <item>液面下 0–8 mm：進氣——打進空氣；太淺泡比較粗；牛奶超過 40 °C 還在進氣，打進來的都是粗泡。</item>
    /// <item>8–30 mm：捲入——不再進氣；牛奶旋轉（偏心 0.3–0.6 最好），泡變細、和牛奶融在一起。</item>
    /// <item>超過 30 mm：太深——只加熱，幾乎不轉。</item>
    /// <item>關掉蒸氣放著：慢慢變涼；放超過 30 秒泡浮上來（分層）；搖一搖就回來；敲一下把大泡泡敲破（細緻小加）。</item>
    /// </list>
    /// 泡的細緻：每一份打進去的空氣有自己的細緻（看深度和溫度），整缸的細緻是加權平均；捲入讓它慢慢往 1 走。
    /// 所以照常做（冷的時候進氣幾秒、再捲二十幾秒）會綿密；熱了才進氣，剩下沒幾秒可以捲（再捲就太燙），泡就粗。
    /// 所有的數字都在 <see cref="MilkSettings"/>。
    /// </summary>
    public sealed class MilkSteam
    {
        /// <summary>蒸氣小於這個數字就當作關著。</summary>
        public const float NoSteam = 0.02f;
        /// <summary>牛奶的溫度不會超過沸點。</summary>
        const float BoilC = 100f;

        readonly MilkSettings _s;
        float _tapGain;

        /// <summary>一缸剛從冰箱倒出來的牛奶（溫度是 <see cref="MilkSettings.fridgeTempC"/>）。</summary>
        public MilkSteam(MilkSettings settings, float milkG)
            : this(settings, milkG, settings != null ? settings.fridgeTempC : 0f)
        {
        }

        public MilkSteam(MilkSettings settings, float milkG, float startTempC)
        {
            _s = settings ?? throw new ArgumentNullException(nameof(settings));
            if (milkG < 0f) throw new ArgumentOutOfRangeException(nameof(milkG), "牛奶的量不能是負的");
            MilkG = milkG;
            TempC = startTempC;
        }

        public MilkSettings Settings => _s;

        /// <summary>奶缸裡的牛奶（公克；噴出去的、倒出去的不算）。</summary>
        public float MilkG { get; private set; }
        /// <summary>溫度（°C）。</summary>
        public float TempC { get; private set; }
        /// <summary>打進去的空氣（毫升）。</summary>
        public float AirMl { get; private set; }
        /// <summary>泡有多細（0 粗泡、1 綿密）。還沒有泡是 1。</summary>
        public float Fine { get; private set; } = 1f;
        /// <summary>泡和牛奶融在一起的程度（0–1）。剛打進去的泡是 0，捲、搖會往 1 走，放太久會往下掉。還沒有泡是 1。</summary>
        public float Mixed { get; private set; } = 1f;
        /// <summary>關掉蒸氣之後放了多久（秒）；搖一搖、再開蒸氣都會歸零。</summary>
        public float RestSeconds { get; private set; }
        /// <summary>噴出去的牛奶（公克）。</summary>
        public float SpilledG { get; private set; }
        /// <summary>開著蒸氣、管口碰得到牛奶的總秒數。</summary>
        public float SteamSeconds { get; private set; }
        /// <summary>其中在進氣區的秒數（步驟卡、提示用）。</summary>
        public float StretchSeconds { get; private set; }
        /// <summary>搖了幾秒（照力道算）、敲了幾下（步驟卡「敲一敲搖一搖」用）。</summary>
        public float SwirlSeconds { get; private set; }
        public int Taps { get; private set; }

        /// <summary>上一步管口在哪一段（聲音用）。</summary>
        public SteamZone Zone { get; private set; }
        /// <summary>上一步打進去的空氣（毫升；進氣的「嘶嘶」聲的音量照這個）。</summary>
        public float LastAirMl { get; private set; }
        /// <summary>上一步的蒸氣（0–1）。</summary>
        public float LastSteam { get; private set; }
        /// <summary>上一步牛奶轉得多好（蒸氣 × 偏心 × 深度，0–1；捲入的「轟」聲的音量照這個）。</summary>
        public float Spin { get; private set; }

        /// <summary>牛奶的毫升數。</summary>
        public float MilkMl => MilkG / _s.milkGPerMl;
        /// <summary>發泡量：空氣 ÷ 牛奶的毫升數（0.2 = 多了 20 %）。</summary>
        public float AirRatio => MilkMl > 0f ? AirMl / MilkMl : 0f;
        /// <summary>奶缸裡的總體積（牛奶＋泡，毫升）。</summary>
        public float VolumeMl => MilkMl + AirMl;
        /// <summary>有沒有開過蒸氣打這一缸。</summary>
        public bool Steamed => SteamSeconds > 0f;
        /// <summary>捲入聲的音高（0–1）：溫度從冰牛奶到 <see cref="MilkSettings.soundPitchTopC"/>。</summary>
        public float HeatPitch01 => Clamp01((TempC - _s.fridgeTempC) / Math.Max(1f, _s.soundPitchTopC - _s.fridgeTempC));

        /// <summary>管口在液面下 depthMm 公釐（負的＝露出液面）、蒸氣開 steam（0–1）時是哪一段。</summary>
        public static SteamZone ZoneAt(MilkSettings s, float steam, float depthMm)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (steam <= NoSteam) return SteamZone.Off;
            if (depthMm < -s.sprayReachMm) return SteamZone.Air;
            if (depthMm < 0f) return SteamZone.Spray;
            if (depthMm < s.stretchMaxMm) return SteamZone.Stretch;
            if (depthMm <= s.rollMaxMm) return SteamZone.Roll;
            return SteamZone.Deep;
        }

        /// <summary>
        /// 經過 dt 秒。steam 是蒸氣開多大（0–1，撥片／撥桿的角度）；depthMm 是管口在液面下多深（負的＝露出液面）；
        /// offCenter 是管口離奶缸中心多遠（以半徑算，0–1）。蒸氣關著（或奶缸不在管口下：傳 steam = 0）就是「放著」。
        /// </summary>
        public void Step(float dt, float steam, float depthMm, float offCenter)
        {
            LastAirMl = 0f;
            Spin = 0f;
            LastSteam = 0f;
            if (dt <= 0f) return;
            steam = Clamp01(steam);
            Zone = ZoneAt(_s, steam, depthMm);
            // 奶缸是空的：蒸氣開著也碰不到牛奶
            if (MilkG <= 0f && Zone != SteamZone.Off) Zone = SteamZone.Air;
            if (Zone == SteamZone.Off || Zone == SteamZone.Air)
            {
                Standing(dt);
                return;
            }

            LastSteam = steam;
            RestSeconds = 0f;
            SteamSeconds += dt;
            switch (Zone)
            {
                case SteamZone.Spray:
                    float spill = Math.Min(MilkG, _s.spraySpillGPerSecond * steam * dt);
                    MilkG -= spill;
                    SpilledG += spill;
                    AddAir(_s.sprayAirMlPerSecond * steam * dt, _s.sprayAirQuality);
                    Heat(dt, steam * _s.sprayHeatFactor);
                    break;
                case SteamZone.Stretch:
                    StretchSeconds += dt;
                    AddAir(_s.aerateMlPerSecond * steam * IntakeAt(depthMm) * dt, AirQualityAt(depthMm, TempC));
                    Heat(dt, steam);
                    break;
                case SteamZone.Roll:
                    Roll(dt, steam * SpinAt(offCenter));
                    Heat(dt, steam);
                    break;
                default: // Deep
                    Roll(dt, steam * SpinAt(offCenter) * _s.deepSpinFactor);
                    Heat(dt, steam);
                    break;
            }
        }

        /// <summary>放著 dt 秒（蒸氣關著）：慢慢變涼；放超過 <see cref="MilkSettings.separateAfterSeconds"/> 秒泡開始浮上來。</summary>
        public void Rest(float dt)
        {
            if (dt <= 0f) return;
            Zone = SteamZone.Off;
            LastAirMl = 0f;
            LastSteam = 0f;
            Spin = 0f;
            Standing(dt);
        }

        /// <summary>沒有蒸氣碰到牛奶的 dt 秒（關著，或管口離液面太遠）：變涼、放久了分層。不改 <see cref="Zone"/>。</summary>
        void Standing(float dt)
        {
            TempC = _s.roomTempC + (TempC - _s.roomTempC) * (float)Math.Exp(-_s.coolPerSecond * dt);
            float before = Math.Max(0f, RestSeconds - _s.separateAfterSeconds);
            RestSeconds += dt;
            float after = Math.Max(0f, RestSeconds - _s.separateAfterSeconds);
            if (AirMl > 0f) Mixed = Math.Max(0f, Mixed - _s.separatePerSecond * (after - before));
        }

        /// <summary>
        /// 搖奶缸（手腕畫圈）dt 秒，力道 strength01（0–1）：泡和牛奶融回去，放著的秒數歸零。
        /// 只管「搖」：時間照樣要用 <see cref="Step"/>（蒸氣 0）或 <see cref="Rest"/> 走。
        /// </summary>
        public void Swirl(float dt, float strength01)
        {
            float k = Clamp01(strength01);
            if (dt <= 0f || k <= 0f) return;
            SwirlSeconds += dt * k;
            RestSeconds = 0f;
            if (AirMl > 0f) Mixed = Math.Min(1f, Mixed + _s.swirlMixPerSecond * k * dt);
        }

        /// <summary>在檯面上敲一下：把大泡泡敲破（細緻小加；同一缸最多加到 <see cref="MilkSettings.tapFineGainMax"/>）。</summary>
        public void Tap()
        {
            Taps++;
            if (AirMl <= 0f) return;
            float gain = Math.Min(_s.tapFineGain, _s.tapFineGainMax - _tapGain);
            if (gain <= 0f) return;
            _tapGain += gain;
            Fine = Math.Min(1f, Fine + gain);
        }

        /// <summary>再倒一些牛奶進奶缸（溫度照重量平均；泡的量不變，所以發泡量會變小）。</summary>
        public void AddMilk(float grams, float tempC)
        {
            if (grams <= 0f) return;
            float total = MilkG + grams;
            TempC = total > 0f ? (TempC * MilkG + tempC * grams) / total : tempC;
            MilkG = total;
        }

        /// <summary>
        /// 倒出 grams 公克的牛奶（倒進杯子）：泡照比例跟著出去（泡和牛奶融在一起的程度留給杯子記，評分時看）。
        /// 奶缸裡沒有那麼多就倒出剩下的。回傳倒出去的那一份。
        /// </summary>
        public MilkPour Pour(float grams)
        {
            if (grams <= 0f || MilkG <= 0f) return new MilkPour(0f, 0f, TempC, Fine, Mixed, SpilledG, Steamed);
            float g = Math.Min(grams, MilkG);
            float share = g / MilkG;
            float foam = AirMl * share;
            var pour = new MilkPour(g, foam, TempC, Fine, Mixed, SpilledG, Steamed);
            MilkG -= g;
            AirMl -= foam;
            if (MilkG <= 1e-4f)
            {
                MilkG = 0f;
                AirMl = 0f;
            }
            return pour;
        }

        /// <summary>照這一種飲品（<see cref="DrinkMenu"/> 的 id）的目標評這一缸；不是奶類飲品的 id 照拿鐵評。不會改變模擬，隨時可以呼叫。</summary>
        public MilkResult Finish(string drinkId)
        {
            MilkTarget target = _s.TargetFor(drinkId) ?? _s.latte;
            return Grade(_s, target, drinkId, MilkG, TempC, AirRatio, Fine, Mixed, SpilledG);
        }

        /// <summary>照指定的目標評這一缸。</summary>
        public MilkResult Finish(MilkTarget target)
        {
            return Grade(_s, target ?? _s.latte, string.Empty, MilkG, TempC, AirRatio, Fine, Mixed, SpilledG);
        }

        /// <summary>
        /// 評一份牛奶（奶缸裡的、或倒進杯子裡的）。溫度、發泡量、泡的細緻、分層各自看「很棒」「不錯」的範圍；
        /// 全部很棒（而且沒有噴出去）才是很棒，全部至少不錯才是不錯，其他是可惜。泡少於 <see cref="MilkSettings.foamTextureMinRatio"/> 時不看細緻和分層。
        /// </summary>
        public static MilkResult Grade(MilkSettings s, MilkTarget t, string drinkId, float milkG, float tempC, float foamRatio, float fine, float mixed, float spilledG)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (t == null) throw new ArgumentNullException(nameof(t));
            MilkNotes notes = MilkNotes.None;

            if (tempC > t.tempGreatMaxC) notes |= MilkNotes.TooHot;
            if (tempC < t.tempGreatMinC) notes |= MilkNotes.NotHot;
            bool tempGreat = tempC >= t.tempGreatMinC && tempC <= t.tempGreatMaxC;
            bool tempOk = tempC >= t.tempOkMinC && tempC <= t.tempOkMaxC;

            if (foamRatio < t.foamGreatMin) notes |= MilkNotes.ThinFoam;
            if (foamRatio > t.foamGreatMax) notes |= MilkNotes.ThickFoam;
            bool foamGreat = foamRatio >= t.foamGreatMin && foamRatio <= t.foamGreatMax;
            bool foamOk = foamRatio >= t.foamOkMin && foamRatio <= t.foamOkMax;

            bool texture = foamRatio >= s.foamTextureMinRatio;
            bool fineGreat = !texture || fine >= s.fineGreat;
            bool fineOk = !texture || fine >= s.fineOk;
            if (!fineGreat) notes |= MilkNotes.CoarseFoam;
            bool mixedGreat = !texture || mixed >= s.mixedGreat;
            bool mixedOk = !texture || mixed >= s.mixedOk;
            if (!mixedGreat) notes |= MilkNotes.Separated;

            bool spilled = spilledG > s.spillToleranceG;
            if (spilled) notes |= MilkNotes.MilkSpilled;

            if (texture && fine >= s.silkyFineMin && mixedGreat && foamOk) notes |= MilkNotes.SilkyFoam;

            DrinkGrade grade;
            if (tempGreat && foamGreat && fineGreat && mixedGreat && !spilled) grade = DrinkGrade.Great;
            else if (tempOk && foamOk && fineOk && mixedOk) grade = DrinkGrade.Good;
            else grade = DrinkGrade.Poor;
            return new MilkResult(drinkId, grade, notes, milkG, tempC, foamRatio, fine, mixed, spilledG);
        }

        // ---- 內部 ----

        /// <summary>進氣的快慢（0–1）：最快的深度以上都是 1，往下到進氣區的底照比例減到 0。</summary>
        float IntakeAt(float depthMm)
        {
            if (depthMm <= _s.stretchBestMaxMm) return 1f;
            float span = _s.stretchMaxMm - _s.stretchBestMaxMm;
            return span <= 0f ? 0f : Clamp01((_s.stretchMaxMm - depthMm) / span);
        }

        /// <summary>這一刻打進去的泡有多細：太淺比較粗；牛奶熱了（超過 <see cref="MilkSettings.hotAirAboveC"/>）都是粗泡。</summary>
        float AirQualityAt(float depthMm, float tempC)
        {
            float q = _s.fineAirQuality;
            if (depthMm < _s.stretchBestMinMm && _s.stretchBestMinMm > 0f)
                q = Lerp(_s.shallowAirQuality, _s.fineAirQuality, Clamp01(depthMm / _s.stretchBestMinMm));
            float hot = Clamp01((tempC - _s.hotAirAboveC) / Math.Max(0.01f, _s.hotAirRampC));
            return Lerp(q, Math.Min(q, _s.hotAirQuality), hot);
        }

        /// <summary>偏心對旋轉的影響（0–1）：在最好的範圍裡是 1，往正中央或奶缸壁減到 <see cref="MilkSettings.spinAtWorst"/>。</summary>
        float SpinAt(float offCenter)
        {
            float o = Clamp01(offCenter);
            if (o < _s.spinBestMin) return Lerp(_s.spinAtWorst, 1f, _s.spinBestMin <= 0f ? 1f : o / _s.spinBestMin);
            if (o > _s.spinBestMax) return Lerp(1f, _s.spinAtWorst, _s.spinBestMax >= 1f ? 0f : (o - _s.spinBestMax) / (1f - _s.spinBestMax));
            return 1f;
        }

        void AddAir(float ml, float quality)
        {
            if (ml <= 0f) return;
            float total = AirMl + ml;
            // 整缸的細緻是每一份空氣的加權平均；新打進去的泡還沒和牛奶融在一起
            Fine = (Fine * AirMl + quality * ml) / total;
            Mixed = Mixed * AirMl / total;
            AirMl = total;
            LastAirMl = ml;
        }

        void Roll(float dt, float spin)
        {
            Spin = spin;
            if (spin <= 0f) return;
            Fine += (1f - Fine) * (1f - (float)Math.Exp(-_s.rollFinePerSecond * spin * dt));
            Mixed += (1f - Mixed) * (1f - (float)Math.Exp(-_s.rollMixPerSecond * spin * dt));
        }

        void Heat(float dt, float power)
        {
            if (power <= 0f) return;
            float rate = _s.heatCPerSecond * power * (_s.heatReferenceG / Math.Max(1f, MilkG));
            TempC = Math.Min(BoilC, TempC + rate * dt);
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
