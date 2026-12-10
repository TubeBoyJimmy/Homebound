using System;

namespace Homebound.Core
{
    /// <summary>
    /// 飲料的種類。現有的數值不變，只往後加（吧台第二輪 B 段：名稱和 <see cref="DrinkMenu"/> 每一列的 KindName 一字不差，
    /// <c>drink_kind()</c> 回傳的就是這個名稱）。
    /// </summary>
    public enum DrinkKind { Espresso, PourOver, Americano, Latte, Cappuccino, HotCocoa, IcedLatte, IcedAmericano, Other }

    /// <summary>一杯的等級：有點可惜、不錯、很棒。</summary>
    public enum DrinkGrade { Poor = 0, Good = 1, Great = 2 }

    /// <summary>一句味道：偏酸（萃取不足）、剛好、偏苦（萃取過度）。</summary>
    public enum DrinkTaste { Sour = -1, Balanced = 0, Bitter = 1 }

    /// <summary>這一杯哪裡特別（給她的感想、畫面上的提示用）。可以同時有好幾個。</summary>
    [Flags]
    public enum DrinkNotes
    {
        None = 0,
        /// <summary>粉不夠（太早把把手從磨豆機拿走、豆子沒倒完）。</summary>
        UnderDosed = 1 << 0,
        /// <summary>沒壓或壓得太輕。</summary>
        LightTamp = 1 << 1,
        /// <summary>壓歪了。</summary>
        UnevenTamp = 1 << 2,
        /// <summary>流得太快（時間太短）。</summary>
        TooFast = 1 << 3,
        /// <summary>流得太慢（時間太長）。</summary>
        TooSlow = 1 << 4,
        /// <summary>量太少。</summary>
        TooLittle = 1 << 5,
        /// <summary>量太多。</summary>
        TooMuch = 1 << 6,
        /// <summary>有做預浸（稱讚）。</summary>
        GoodPreinfusion = 1 << 7,
        /// <summary>沒有悶蒸。</summary>
        NoBloom = 1 << 8,
        /// <summary>注水不均勻（只沖中間，或一直沖到濾紙邊）。</summary>
        UnevenPour = 1 << 9,
        /// <summary>磨太細。</summary>
        TooFine = 1 << 10,
        /// <summary>磨太粗。</summary>
        TooCoarse = 1 << 11,
        /// <summary>灑到外面或滿出來。</summary>
        Spilled = 1 << 12,
        /// <summary>
        /// 敲掉粉餅之後沒用毛巾擦粉碗就接了下一份粉（第八批 bar1：粉碗是濕的、沾著殘粉，粉會結塊、水流不均）。
        /// 一個小瑕疵：照 <see cref="CoffeeSettings.wetBasketMaxGrade"/> 限制這一杯最多是哪一級。之後新加的旗標排在它後面。
        /// </summary>
        WetBasket = 1 << 13,

        // ---- 吧台第二輪 B 段：牛奶、可可、杯子那一半（從 MilkNotes 來，對照見 DrinkBuild.ToDrinkNotes） ----

        /// <summary>太燙、奶味變了。</summary>
        TooHot = 1 << 14,
        /// <summary>不夠熱。</summary>
        NotHot = 1 << 15,
        /// <summary>泡太粗。</summary>
        CoarseFoam = 1 << 16,
        /// <summary>泡太少（像牛奶咖啡）。</summary>
        ThinFoam = 1 << 17,
        /// <summary>泡太多（像乾卡布）。</summary>
        ThickFoam = 1 << 18,
        /// <summary>可可沒攪開。</summary>
        Lumpy = 1 << 19,
        /// <summary>太水：冰飲的冰化掉了，或熱可可太淡。</summary>
        Watery = 1 << 20,
        /// <summary>稱讚：奶泡綿密（不影響等級）。</summary>
        SilkyFoam = 1 << 21,
        /// <summary>泡和牛奶分層了（打完放太久沒搖）。</summary>
        Separated = 1 << 22,
        /// <summary>熱可可的粉太多（太甜）。</summary>
        TooSweet = 1 << 23,
    }

    /// <summary>做好的一杯：等級、味道、特別的地方，和幾個數字。</summary>
    public sealed class DrinkResult
    {
        public DrinkKind Kind { get; }
        public DrinkGrade Grade { get; }
        public DrinkTaste Taste { get; }
        public DrinkNotes Notes { get; }
        /// <summary>粉量（公克）。</summary>
        public float DoseG { get; }
        /// <summary>義式：杯子裡的液重；手沖：通過咖啡粉的總水量（公克）。</summary>
        public float WaterG { get; }
        /// <summary>碼表上的秒數。</summary>
        public float Seconds { get; }
        /// <summary>萃取的指數：1 是剛好，小於 0.85 偏酸，大於 1.15 偏苦。</summary>
        public float Extraction { get; }

        public DrinkResult(DrinkKind kind, DrinkGrade grade, DrinkTaste taste, DrinkNotes notes, float doseG, float waterG, float seconds, float extraction)
        {
            Kind = kind;
            Grade = grade;
            Taste = taste;
            Notes = notes;
            DoseG = doseG;
            WaterG = waterG;
            Seconds = seconds;
            Extraction = extraction;
        }

        public bool Has(DrinkNotes note) => (Notes & note) != 0;

        public const float SourBelow = 0.85f;
        public const float BitterAbove = 1.15f;

        public static DrinkTaste TasteOf(float extraction)
        {
            if (extraction < SourBelow) return DrinkTaste.Sour;
            return extraction > BitterAbove ? DrinkTaste.Bitter : DrinkTaste.Balanced;
        }

        public override string ToString()
        {
            return $"{Kind}：{Grade}、{Taste}（{Notes}）粉 {DoseG:0.0} g、{WaterG:0.0} g、{Seconds:0} 秒";
        }
    }
}
