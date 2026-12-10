using System;

namespace Homebound.Core
{
    /// <summary>
    /// 一個杯子裡裝了什麼（吧台第二輪：杯子從「一種」變成「好幾種成分」）。下一段（B）的 <c>Cup</c> 裝一個這個，
    /// 每倒進一樣東西就呼叫對應的 Add；要知道「現在是哪一種飲品、幾分」就交給 <see cref="DrinkBuild.Evaluate"/>。
    /// 純資料：不知道場景，也不會自己擋「滿出來」（體積超過容量的部分就是滿出來的，評分時算）。
    /// </summary>
    public sealed class CupContents
    {
        public CupContents(CupKind cup, float capacityG)
        {
            if (capacityG <= 0f) throw new ArgumentOutOfRangeException(nameof(capacityG), "杯子的容量必須大於 0");
            Cup = cup;
            CapacityG = capacityG;
        }

        public CupKind Cup { get; }
        /// <summary>杯子裝滿是幾公克（水）。</summary>
        public float CapacityG { get; }

        /// <summary>濃縮（公克）和它的結果、在哪一台做的。同一杯放了兩份濃縮時，結果記比較差的那一份。</summary>
        public float EspressoG { get; private set; }
        public DrinkResult Espresso { get; private set; }
        public string EspressoSource { get; private set; } = string.Empty;
        /// <summary>手沖的咖啡（公克）和它的結果。</summary>
        public float PourOverG { get; private set; }
        public DrinkResult PourOver { get; private set; }
        public float HotWaterG { get; private set; }
        public float ColdWaterG { get; private set; }
        public float IceG { get; private set; }
        /// <summary>可可粉（公克）和攪了幾圈。</summary>
        public float CocoaG { get; private set; }
        public float StirTurns { get; private set; }

        /// <summary>牛奶（公克，蒸的和冷的都算）、跟著倒進來的泡（空氣的毫升數）。</summary>
        public float MilkG { get; private set; }
        public float FoamMl { get; private set; }
        /// <summary>牛奶的溫度（照重量平均）、泡的細緻和融合的程度（照泡的量平均）。</summary>
        public float MilkTempC { get; private set; }
        public float MilkFine { get; private set; } = 1f;
        public float MilkMixed { get; private set; } = 1f;
        /// <summary>打這些牛奶的時候噴出去了多少（公克，取最多的那一缸）。</summary>
        public float MilkSteamSpilledG { get; private set; }
        /// <summary>倒進來的牛奶有沒有打過（有一份打過就算）。</summary>
        public bool MilkSteamed { get; private set; }

        public void AddEspresso(float grams)
        {
            if (grams > 0f) EspressoG += grams;
        }

        /// <summary>這一杯濃縮的結果（萃取結束時）。source 是哪一台（<see cref="DrinkMenu.Strada"/>、<see cref="DrinkMenu.Leva"/>）。</summary>
        public void SetEspresso(DrinkResult result, string source)
        {
            if (result == null) return;
            if (Espresso == null || result.Grade < Espresso.Grade)
            {
                Espresso = result;
                EspressoSource = source ?? string.Empty;
            }
        }

        public void AddPourOver(float grams)
        {
            if (grams > 0f) PourOverG += grams;
        }

        public void SetPourOver(DrinkResult result)
        {
            if (result == null) return;
            if (PourOver == null || result.Grade < PourOver.Grade) PourOver = result;
        }

        /// <summary>
        /// 這一杯又拿去接一份新的濃縮（吧台第二輪 B 段，<c>Cup.AddLiquid</c> 的舊規則：做好的那一杯又拿去接，結果作廢，等這一次做完重新算）。
        /// 克數留著，結果清掉；接著的 <see cref="SetEspresso"/> 就是新的那一份。
        /// </summary>
        public void ClearEspressoResult()
        {
            Espresso = null;
            EspressoSource = string.Empty;
        }

        /// <summary>同上，手沖。</summary>
        public void ClearPourOverResult()
        {
            PourOver = null;
        }

        /// <summary>杯子裡液體的總公克數（濃縮、手沖、熱水、冷水、牛奶；可可粉、冰塊不算）。</summary>
        public float LiquidG => EspressoG + PourOverG + HotWaterG + ColdWaterG + MilkG;

        public void AddHotWater(float grams)
        {
            if (grams > 0f) HotWaterG += grams;
        }

        public void AddColdWater(float grams)
        {
            if (grams > 0f) ColdWaterG += grams;
        }

        public void AddIce(float grams)
        {
            if (grams > 0f) IceG += grams;
        }

        public void AddCocoa(float grams)
        {
            if (grams > 0f) CocoaG += grams;
        }

        /// <summary>用攪拌匙攪了 turns 圈。</summary>
        public void Stir(float turns)
        {
            if (turns > 0f) StirTurns += turns;
        }

        /// <summary>倒進一份牛奶（從奶缸 <see cref="MilkSteam.Pour"/>，或冷牛奶 <see cref="MilkPour.Cold"/>）。</summary>
        public void AddMilk(MilkPour pour)
        {
            if (pour.MilkG <= 0f) return;
            float milk = MilkG + pour.MilkG;
            MilkTempC = (MilkTempC * MilkG + pour.TempC * pour.MilkG) / milk;
            float foam = FoamMl + pour.FoamMl;
            if (foam > 0f)
            {
                MilkFine = (MilkFine * FoamMl + pour.Fine * pour.FoamMl) / foam;
                MilkMixed = (MilkMixed * FoamMl + pour.Mixed * pour.FoamMl) / foam;
            }
            MilkG = milk;
            FoamMl = foam;
            MilkSteamSpilledG = Math.Max(MilkSteamSpilledG, pour.SteamSpilledG);
            MilkSteamed |= pour.Steamed;
        }

        /// <summary>倒空（杯子洗好、放回去）。</summary>
        public void Clear()
        {
            EspressoG = PourOverG = HotWaterG = ColdWaterG = IceG = CocoaG = StirTurns = 0f;
            Espresso = PourOver = null;
            EspressoSource = string.Empty;
            MilkG = FoamMl = MilkTempC = MilkSteamSpilledG = 0f;
            MilkFine = MilkMixed = 1f;
            MilkSteamed = false;
        }

        /// <summary>杯子裡東西的體積（毫升）：牛奶照密度換算、泡照空氣的體積、冰照冰的密度、可可粉照溶進去的體積；其他的 1 g＝1 ml。</summary>
        public float VolumeMl(MilkSettings s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            return EspressoG + PourOverG + HotWaterG + ColdWaterG
                + MilkG / s.milkGPerMl + FoamMl
                + IceG / s.iceGPerMl
                + CocoaG * s.cocoaMlPerG;
        }

        /// <summary>杯子裡牛奶的發泡量（泡 ÷ 牛奶的毫升數）。</summary>
        public float MilkFoamRatio(MilkSettings s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            float ml = MilkG / s.milkGPerMl;
            return ml > 0f ? FoamMl / ml : 0f;
        }

        /// <summary>全部加起來少於「當作沒有」的量（<see cref="MilkSettings.traceG"/>）就是空杯。</summary>
        public bool IsEmpty(MilkSettings s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            return EspressoG + PourOverG + HotWaterG + ColdWaterG + IceG + CocoaG + MilkG < s.traceG;
        }
    }

    /// <summary>
    /// 杯子裡的成分算出來的一杯：是哪一種（<see cref="DrinkMenu"/> 的 id）、幾分、哪裡特別。
    /// 咖啡那一半（濃縮、手沖）的旗標照舊放 <see cref="CoffeeNotes"/>；牛奶、可可、冰、杯子那一半放 <see cref="Notes"/>。
    /// </summary>
    public sealed class BuiltDrink
    {
        public BuiltDrink(string id, DrinkGrade grade, DrinkTaste taste, DrinkGrade coffeeGrade, DrinkGrade otherGrade,
            DrinkNotes coffeeNotes, MilkNotes notes, DrinkResult coffee, MilkResult milk, string source, float fillRatio)
        {
            Id = id ?? string.Empty;
            Grade = grade;
            Taste = taste;
            CoffeeGrade = coffeeGrade;
            OtherGrade = otherGrade;
            CoffeeNotes = coffeeNotes;
            Notes = notes;
            Coffee = coffee;
            Milk = milk;
            Source = source ?? string.Empty;
            FillRatio = fillRatio;
        }

        /// <summary><see cref="DrinkMenu"/> 的 id；表上沒有的組合是 <see cref="DrinkMenu.Other"/>；空杯是空字串。</summary>
        public string Id { get; }
        /// <summary>之後的 <see cref="DrinkKind"/> 名稱（"Latte"…）。</summary>
        public string KindName => IsEmpty ? string.Empty : DrinkMenu.KindNameOf(Id);
        public string Name => DrinkMenu.Name(Id);
        public DrinkGrade Grade { get; }
        /// <summary>味道：有濃縮或手沖就照它的，沒有是剛好。</summary>
        public DrinkTaste Taste { get; }
        /// <summary>咖啡那一半的等級（濃縮或手沖；熱可可是可可那一半；沒有是很棒，不影響）。</summary>
        public DrinkGrade CoffeeGrade { get; }
        /// <summary>另一半的等級（牛奶＋倒的量、冰、杯子；沒有是很棒，不影響）。</summary>
        public DrinkGrade OtherGrade { get; }
        public DrinkNotes CoffeeNotes { get; }
        public MilkNotes Notes { get; }
        /// <summary>濃縮或手沖的結果（沒有是 null）。</summary>
        public DrinkResult Coffee { get; }
        /// <summary>蒸牛奶的評分（拿鐵、卡布奇諾、熱可可才有；其他是 null）。</summary>
        public MilkResult Milk { get; }
        /// <summary>濃縮是哪一台做的。</summary>
        public string Source { get; }
        /// <summary>杯子幾成滿（體積 ÷ 容量）。</summary>
        public float FillRatio { get; }
        public bool IsEmpty => Id.Length == 0;

        public bool Has(MilkNotes note) => (Notes & note) != 0;
        public bool Has(DrinkNotes note) => (CoffeeNotes & note) != 0;

        public override string ToString()
        {
            if (IsEmpty) return "空杯";
            return $"{Name}（{Id}）：{MilkNotesText.GradeName(Grade)}（咖啡 {MilkNotesText.GradeName(CoffeeGrade)}、其他 {MilkNotesText.GradeName(OtherGrade)}；{MilkNotesText.Describe(Notes)}；{CoffeeNotes}）{FillRatio * 100f:0} % 滿";
        }
    }

    /// <summary>
    /// 杯子裡的成分 → 是哪一種飲品、等級（設計 §2.7）。分類的順序（先對到的算）：
    /// <list type="number">
    /// <item>什麼都沒有：空杯。</item>
    /// <item>有手沖：只有手沖（加點熱水也算）是手沖；加了牛奶、濃縮、可可、冰是「其他」。</item>
    /// <item>有可可粉：加了牛奶是熱可可（有冰塊、有濃縮是「其他」）；沒有牛奶是「其他」（用水泡的可可）。</item>
    /// <item>有冰塊：有濃縮又有牛奶是冰拿鐵（牛奶是熱的也算，但冰化掉了：太水）；只有濃縮（加不加水）是冰美式；沒有濃縮是「其他」。</item>
    /// <item>有濃縮：加了牛奶，卡布杯是卡布奇諾、其他杯是拿鐵；加了熱水 ≥ 60 g 是美式；其他是義式濃縮。</item>
    /// <item>其他（只有牛奶、只有熱水…）：「其他」（客人照樣收下：「這杯是熱牛奶？」）。</item>
    /// </list>
    /// 等級：義式、手沖照它們自己的結果（不改現有的評分）；奶類飲品＝咖啡那一半和牛奶那一半照 <see cref="MilkSettings.drinkGrading"/> 合起來；
    /// 熱可可＝可可那一半（粉的量、攪開了沒）和牛奶那一半；冰飲＝濃縮和「冰化掉了沒」；美式＝濃縮；「其他」是可惜。
    /// 倒到滿出來（超過 <see cref="MilkSettings.overflowToleranceG"/>）的美式、奶類飲品、冰飲都是可惜（設計 §2.3 的表）。
    /// </summary>
    public static class DrinkBuild
    {
        /// <summary>杯子裡是哪一種（<see cref="DrinkMenu"/> 的 id、<see cref="DrinkMenu.Other"/>，空杯是空字串）。</summary>
        public static string Classify(CupContents c, MilkSettings s)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            if (s == null) throw new ArgumentNullException(nameof(s));
            if (c.IsEmpty(s)) return string.Empty;
            float trace = s.traceG;
            bool espresso = c.EspressoG >= trace;
            bool pourOver = c.PourOverG >= trace;
            bool milk = c.MilkG >= trace;
            bool cocoa = c.CocoaG >= trace;
            bool ice = c.IceG >= trace;

            if (pourOver)
                return milk || espresso || cocoa || ice ? DrinkMenu.Other : DrinkMenu.PourOver;
            if (cocoa)
                return milk && !ice && !espresso ? DrinkMenu.HotCocoa : DrinkMenu.Other;
            if (ice)
            {
                if (!espresso) return DrinkMenu.Other;
                return milk ? DrinkMenu.IcedLatte : DrinkMenu.IcedAmericano;
            }
            if (espresso)
            {
                if (milk) return c.Cup == CupKind.CappuccinoCup ? DrinkMenu.Cappuccino : DrinkMenu.Latte;
                if (c.HotWaterG >= s.americanoMinWaterG) return DrinkMenu.Americano;
                return DrinkMenu.Espresso;
            }
            return DrinkMenu.Other;
        }

        /// <summary>算出這一杯：哪一種、等級、旗標。</summary>
        public static BuiltDrink Evaluate(CupContents c, MilkSettings s)
        {
            string id = Classify(c, s);
            float volume = c.VolumeMl(s);
            float fill = volume / c.CapacityG;
            if (id.Length == 0)
                return new BuiltDrink(string.Empty, DrinkGrade.Poor, DrinkTaste.Balanced, DrinkGrade.Poor, DrinkGrade.Poor, DrinkNotes.None, MilkNotes.None, null, null, string.Empty, fill);

            bool overflow = volume > c.CapacityG + s.overflowToleranceG;
            MilkNotes notes = MilkNotes.None;
            DrinkResult coffee = null;
            MilkResult milkResult = null;
            DrinkGrade coffeeGrade = DrinkGrade.Great;
            DrinkGrade other = DrinkGrade.Great;
            DrinkGrade grade;

            switch (id)
            {
                case DrinkMenu.Espresso:
                    coffee = c.Espresso;
                    grade = coffeeGrade = coffee?.Grade ?? DrinkGrade.Poor;
                    break;
                case DrinkMenu.PourOver:
                    coffee = c.PourOver;
                    grade = coffeeGrade = coffee?.Grade ?? DrinkGrade.Poor;
                    break;
                case DrinkMenu.Americano:
                    coffee = c.Espresso;
                    coffeeGrade = coffee?.Grade ?? DrinkGrade.Poor;
                    other = OverflowGrade(overflow, ref notes);
                    grade = Combine(coffeeGrade, other, MilkDrinkGrading.Lowest);
                    break;
                case DrinkMenu.Latte:
                case DrinkMenu.Cappuccino:
                    coffee = c.Espresso;
                    coffeeGrade = coffee?.Grade ?? DrinkGrade.Poor;
                    milkResult = GradeMilk(c, s, id);
                    notes |= milkResult.Notes;
                    other = Min(milkResult.Grade, FillGrade(fill, overflow, s, ref notes));
                    grade = Combine(coffeeGrade, other, s.drinkGrading);
                    break;
                case DrinkMenu.HotCocoa:
                    coffeeGrade = CocoaGrade(c, s, ref notes);
                    milkResult = GradeMilk(c, s, id);
                    notes |= milkResult.Notes;
                    other = Min(milkResult.Grade, FillGrade(fill, overflow, s, ref notes));
                    grade = Combine(coffeeGrade, other, s.drinkGrading);
                    break;
                case DrinkMenu.IcedLatte:
                case DrinkMenu.IcedAmericano:
                    coffee = c.Espresso;
                    coffeeGrade = coffee?.Grade ?? DrinkGrade.Poor;
                    bool melted = (c.MilkG >= s.traceG && c.MilkTempC > s.icedMilkMaxC) || c.HotWaterG >= s.traceG;
                    if (melted)
                    {
                        notes |= MilkNotes.Watery;
                        other = DrinkGrade.Good;
                    }
                    other = Min(other, OverflowGrade(overflow, ref notes));
                    grade = Combine(coffeeGrade, other, s.drinkGrading);
                    break;
                default: // Other
                    coffee = c.Espresso ?? c.PourOver;
                    coffeeGrade = DrinkGrade.Poor;
                    other = DrinkGrade.Poor;
                    if (overflow) notes |= MilkNotes.CupOverflow;
                    grade = DrinkGrade.Poor;
                    break;
            }

            DrinkTaste taste = coffee?.Taste ?? DrinkTaste.Balanced;
            DrinkNotes coffeeNotes = coffee?.Notes ?? DrinkNotes.None;
            string source = coffee != null && coffee == c.Espresso ? c.EspressoSource : string.Empty;
            return new BuiltDrink(id, grade, taste, coffeeGrade, other, coffeeNotes, notes, coffee, milkResult, source, fill);
        }

        /// <summary>兩半的等級合起來：取低的，或平均、無條件進位（比較寬鬆）。</summary>
        public static DrinkGrade Combine(DrinkGrade a, DrinkGrade b, MilkDrinkGrading rule)
        {
            if (rule == MilkDrinkGrading.AverageRoundUp)
                return (DrinkGrade)(((int)a + (int)b + 1) / 2);
            return Min(a, b);
        }

        /// <summary>杯子裡的牛奶照這一種飲品的目標評（溫度、發泡量、泡的細緻、分層、噴出去了沒）。</summary>
        static MilkResult GradeMilk(CupContents c, MilkSettings s, string id)
        {
            MilkTarget t = s.TargetFor(id) ?? s.latte;
            return MilkSteam.Grade(s, t, id, c.MilkG, c.MilkTempC, c.MilkFoamRatio(s), c.MilkFine, c.MilkMixed, c.MilkSteamSpilledG);
        }

        /// <summary>倒進杯子的量：九成以上很棒、七成以上不錯、更少是可惜（倒得太少）；滿出來是可惜。</summary>
        static DrinkGrade FillGrade(float fill, bool overflow, MilkSettings s, ref MilkNotes notes)
        {
            if (overflow)
            {
                notes |= MilkNotes.CupOverflow;
                return DrinkGrade.Poor;
            }
            if (fill >= s.fillGreatMin) return DrinkGrade.Great;
            notes |= MilkNotes.CupShort;
            return fill >= s.fillOkMin ? DrinkGrade.Good : DrinkGrade.Poor;
        }

        static DrinkGrade OverflowGrade(bool overflow, ref MilkNotes notes)
        {
            if (!overflow) return DrinkGrade.Great;
            notes |= MilkNotes.CupOverflow;
            return DrinkGrade.Poor;
        }

        /// <summary>熱可可的可可那一半：沒攪開是可惜；粉比配方少太多是太淡（「太水」）、多太多是太甜。</summary>
        static DrinkGrade CocoaGrade(CupContents c, MilkSettings s, ref MilkNotes notes)
        {
            DrinkGrade grade = DrinkGrade.Great;
            float recipe = s.CocoaRecipeG;
            float off = recipe > 0f ? (c.CocoaG - recipe) / recipe : 0f;
            if (off < -s.cocoaGreatTolerance) notes |= MilkNotes.Watery;
            if (off > s.cocoaGreatTolerance) notes |= MilkNotes.TooSweet;
            float abs = Math.Abs(off);
            if (abs > s.cocoaOkTolerance) grade = DrinkGrade.Poor;
            else if (abs > s.cocoaGreatTolerance) grade = DrinkGrade.Good;
            if (c.StirTurns < s.cocoaStirTurns)
            {
                notes |= MilkNotes.Lumpy;
                grade = DrinkGrade.Poor;
            }
            return grade;
        }

        static DrinkGrade Min(DrinkGrade a, DrinkGrade b) => a < b ? a : b;

        // ---- 吧台第二輪 B 段：併進 DrinkResult（台詞、點單、指引照舊讀 DrinkResult） ----

        /// <summary><see cref="DrinkMenu"/> 的 id → <see cref="DrinkKind"/>（不認得的是 Other）。</summary>
        public static DrinkKind KindOf(string id)
        {
            return Enum.TryParse(DrinkMenu.KindNameOf(id), out DrinkKind kind) ? kind : DrinkKind.Other;
        }

        /// <summary>牛奶那一半的一句話 → <see cref="DrinkNotes"/>（merge.md 第 2.1 節的對照：噴出去、滿出來 → Spilled；倒太少 → TooLittle）。</summary>
        public static DrinkNotes ToDrinkNotes(MilkNotes notes)
        {
            DrinkNotes d = DrinkNotes.None;
            if ((notes & MilkNotes.TooHot) != 0) d |= DrinkNotes.TooHot;
            if ((notes & MilkNotes.NotHot) != 0) d |= DrinkNotes.NotHot;
            if ((notes & MilkNotes.CoarseFoam) != 0) d |= DrinkNotes.CoarseFoam;
            if ((notes & MilkNotes.ThinFoam) != 0) d |= DrinkNotes.ThinFoam;
            if ((notes & MilkNotes.ThickFoam) != 0) d |= DrinkNotes.ThickFoam;
            if ((notes & MilkNotes.Lumpy) != 0) d |= DrinkNotes.Lumpy;
            if ((notes & MilkNotes.Watery) != 0) d |= DrinkNotes.Watery;
            if ((notes & MilkNotes.SilkyFoam) != 0) d |= DrinkNotes.SilkyFoam;
            if ((notes & MilkNotes.Separated) != 0) d |= DrinkNotes.Separated;
            if ((notes & MilkNotes.TooSweet) != 0) d |= DrinkNotes.TooSweet;
            if ((notes & (MilkNotes.MilkSpilled | MilkNotes.CupOverflow)) != 0) d |= DrinkNotes.Spilled;
            if ((notes & MilkNotes.CupShort) != 0) d |= DrinkNotes.TooLittle;
            return d;
        }

        /// <summary>
        /// 算出來的一杯 → 給台詞、點單、指引讀的 <see cref="DrinkResult"/>：
        /// <list type="bullet">
        /// <item>只有濃縮、只有手沖：就是那一份原本的結果（同一個物件，現有的「這一杯是新的結果」照舊）。</item>
        /// <item>要用濃縮的飲品，濃縮還在接（克數有了、結果還沒有）：null（「還沒煮好」）。</item>
        /// <item>其他：種類、等級、味道照算出來的；旗標是咖啡那一半加上牛奶那一半（<see cref="ToDrinkNotes"/>）；粉量、秒數照濃縮。</item>
        /// </list>
        /// </summary>
        public static DrinkResult AsResult(BuiltDrink d, CupContents c, MilkSettings s)
        {
            if (d == null || d.IsEmpty || c == null || s == null) return null;
            if (d.Id == DrinkMenu.Espresso) return c.Espresso;
            if (d.Id == DrinkMenu.PourOver) return c.PourOver;
            if (c.EspressoG >= s.traceG && c.Espresso == null) return null;
            DrinkResult coffee = d.Coffee;
            DrinkNotes notes = d.CoffeeNotes | ToDrinkNotes(d.Notes);
            return new DrinkResult(KindOf(d.Id), d.Grade, d.Taste, notes,
                coffee?.DoseG ?? 0f, coffee?.WaterG ?? c.LiquidG, coffee?.Seconds ?? 0f, coffee?.Extraction ?? 1f);
        }
    }
}
