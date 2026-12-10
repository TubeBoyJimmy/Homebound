using System;
using Yarn.Unity;
using Homebound.Core;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 「一日店長」（E14）的台詞可以用的函式：吧台能不能借、她正在喝的那一杯（資料在 <see cref="DrinkTasting"/>）。
    /// 和 <see cref="HomeboundYarnActions"/> 一樣，Yarn 的程式產生器會掃描這些屬性；沒有進行中的試喝時回傳預設值。
    /// 這些只給台詞挑句子用：她的數值怎麼變，照樣只經過事件的對話指令（relate）。
    /// </summary>
    public static class BaristaYarnActions
    {
        /// <summary><c>bar_available()</c>：這個地點有咖啡吧台、現在沒有人在用（她才會提議「當一日店長」）。</summary>
        [YarnFunction("bar_available")]
        public static bool BarAvailable()
        {
            CafeBar bar = CafeBar.Current;
            return bar != null && !bar.IsOpen && bar.Station != null;
        }

        /// <summary><c>drink_kind()</c>：這一杯是什麼（Espresso、PourOver、Americano、Latte、Cappuccino、HotCocoa、IcedLatte、IcedAmericano、Other；沒有結果時是空字串）。</summary>
        [YarnFunction("drink_kind")]
        public static string DrinkKindName() => DrinkTasting.Result != null ? DrinkTasting.Result.Kind.ToString() : string.Empty;

        /// <summary><c>drink_grade()</c>：這一杯做得怎麼樣（Great 很棒、Good 不錯、Poor 做壞了；沒有結果時是空字串）。</summary>
        [YarnFunction("drink_grade")]
        public static string DrinkGradeName() => DrinkTasting.Result != null ? DrinkTasting.Result.Grade.ToString() : string.Empty;

        /// <summary><c>drink_taste()</c>：味道偏哪邊（Sour 偏酸、Balanced 剛好、Bitter 偏苦）。</summary>
        [YarnFunction("drink_taste")]
        public static string DrinkTasteName() => DrinkTasting.Result != null ? DrinkTasting.Result.Taste.ToString() : string.Empty;

        /// <summary>
        /// <c>drink_has("TooFast")</c>：這一杯有沒有這個狀況。名稱是 <see cref="DrinkNotes"/> 的成員：
        /// UnderDosed、LightTamp、UnevenTamp、TooFast、TooSlow、TooLittle、TooMuch、GoodPreinfusion、NoBloom、UnevenPour、TooFine、TooCoarse、Spilled、WetBasket，
        /// 吧台第二輪的牛奶那一半：TooHot、NotHot、CoarseFoam、ThinFoam、ThickFoam、Lumpy、Watery、SilkyFoam、Separated、TooSweet。
        /// </summary>
        [YarnFunction("drink_has")]
        public static bool DrinkHas(string note)
        {
            return DrinkTasting.Result != null && Enum.TryParse(note, true, out DrinkNotes parsed) && DrinkTasting.Result.Has(parsed);
        }

        /// <summary><c>drink_from()</c>：哪裡做的（strada 有撥桿的那台、leva 有拉桿的那台、pour_over 手沖）。</summary>
        [YarnFunction("drink_from")]
        public static string DrinkFrom() => DrinkTasting.Source;

        /// <summary><c>drink_wanted()</c>：這一杯她原本點的是什麼（espresso、pour_over、strada、leva）。</summary>
        [YarnFunction("drink_wanted")]
        public static string DrinkWanted() => DrinkTasting.Wanted;

        /// <summary><c>drink_matches()</c>：端上來的是不是她點的那一種。</summary>
        [YarnFunction("drink_matches")]
        public static bool DrinkMatches() => DrinkTasting.Matches;

        /// <summary><c>drink_next()</c>：下一杯她想喝什麼（同 drink_wanted 的名稱；沒有下一杯是空字串）。</summary>
        [YarnFunction("drink_next")]
        public static string DrinkNext() => DrinkTasting.Next;

        /// <summary><c>cups_served()</c>：這一次當店長，她喝了幾杯（包括正在喝的這一杯）。</summary>
        [YarnFunction("cups_served")]
        public static int CupsServed() => DrinkTasting.Served;

        /// <summary><c>great_cups()</c>：其中幾杯是「很棒」。</summary>
        [YarnFunction("great_cups")]
        public static int GreatCups() => DrinkTasting.GreatCups;

        // ---- 吧台第二輪 B 段（設計 §2.7、§2.8） ----

        /// <summary><c>bar_has_milk()</c>：這裡的吧台有牛奶可以用（冰箱裡還有牛奶）——她才會問「店長，有推薦的嗎？」。</summary>
        [YarnFunction("bar_has_milk")]
        public static bool BarHasMilk()
        {
            CafeBar bar = CafeBar.Current;
            return bar != null && bar.Station != null && bar.Station.Fridge != null && bar.Station.Fridge.HasMilk;
        }

        /// <summary>
        /// <c>drink_milk()</c>：這一杯牛奶那一半做得怎麼樣（Great、Good、Poor；不是奶類的飲品、沒有結果時是空字串）。
        /// 濃縮那一半很好、奶泡打壞了的那一杯，她可以先說牛奶。
        /// </summary>
        [YarnFunction("drink_milk")]
        public static string DrinkMilk()
        {
            BuiltDrink built = DrinkTasting.Built;
            return built != null && built.Milk != null ? built.Milk.Grade.ToString() : string.Empty;
        }

        /// <summary>
        /// <c>&lt;&lt;order_next "hot_cocoa"&gt;&gt;</c>：改下一杯她想喝的（飲料表上的 id：espresso、pour_over、strada、leva、americano、latte、cappuccino、hot_cocoa…）。
        /// 不認得的 id 不改、在 Console 提醒（不認得的點單什麼都算，打錯字會看不出來）。不碰任何數值。
        /// </summary>
        [YarnCommand("order_next")]
        public static void OrderNext(string drinkId)
        {
            if (!DrinkTasting.SetNext(drinkId)) UnityEngine.Debug.LogWarning($"order_next：飲料表上沒有「{drinkId}」（DrinkMenu）");
        }
    }
}
