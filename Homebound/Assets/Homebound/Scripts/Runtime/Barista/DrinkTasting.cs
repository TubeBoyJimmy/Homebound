using Homebound.Core;

namespace Homebound.Runtime.Barista
{
    /// <summary>一杯飲料是哪裡做的（<see cref="Cup.Source"/>）。字串和飲料表（<see cref="DrinkMenu"/>）一樣。</summary>
    public static class DrinkSources
    {
        /// <summary>有撥桿的那台義式機。</summary>
        public const string Strada = DrinkMenu.Strada;
        /// <summary>有拉桿的那台義式機。</summary>
        public const string Leva = DrinkMenu.Leva;
        /// <summary>手沖。</summary>
        public const string PourOver = DrinkMenu.PourOver;
    }

    /// <summary>
    /// 她正在喝的那一杯（「一日店長」E14）：事件把端上來的那一杯交給這裡，台詞用函式讀（<c>BaristaYarnActions</c>）。
    /// 這裡只有台詞要用的資料；數值的變化照樣只經過事件的對話指令。
    /// 吧台第二輪 B 段：她想喝的可以是飲料表（<see cref="DrinkMenu"/>）上的任何一種（拿鐵、熱可可…）；台詞用 <c>&lt;&lt;order_next "hot_cocoa"&gt;&gt;</c> 改下一杯（<see cref="SetNext"/>）。
    /// </summary>
    public static class DrinkTasting
    {
        /// <summary>她點的是「一杯義式」（哪一台都可以）。</summary>
        public const string WantEspresso = DrinkMenu.Espresso;
        /// <summary>她點的是「一杯手沖」。指定某一台義式機時用 <see cref="DrinkSources"/> 的名稱。</summary>
        public const string WantPourOver = DrinkMenu.PourOver;

        /// <summary>這一杯的結果；沒有結果（例如還沒煮完就端上來）時是 null。</summary>
        public static DrinkResult Result { get; private set; }
        /// <summary>這一杯算出來的成分（牛奶那一半的等級在這裡；沒有是 null）。</summary>
        public static BuiltDrink Built { get; private set; }
        /// <summary>這一杯是哪裡做的（<see cref="DrinkSources"/>）；不知道就是空字串。</summary>
        public static string Source { get; private set; } = string.Empty;
        /// <summary>這一杯她原本點的是什麼。</summary>
        public static string Wanted { get; private set; } = string.Empty;
        /// <summary>下一杯她想喝什麼（沒有下一杯就是空字串）。</summary>
        public static string Next { get; private set; } = string.Empty;
        /// <summary>這一次當店長，她喝了幾杯（包括正在喝的這一杯）。</summary>
        public static int Served { get; private set; }
        /// <summary>其中幾杯是「很棒」。</summary>
        public static int GreatCups { get; private set; }

        /// <summary>開始一次新的「一日店長」：清掉上一次的紀錄，記下第一杯她想喝什麼。</summary>
        public static void Begin(string firstWanted)
        {
            Clear();
            Next = firstWanted ?? string.Empty;
        }

        /// <summary>她喝這一杯：記下結果、哪裡做的、她原本點的、下一杯想喝的。</summary>
        public static void Taste(DrinkResult result, string source, string wanted, string next)
        {
            Taste(result, null, source, wanted, next);
        }

        /// <summary>同上，連同成分（牛奶那一半的等級給 <c>drink_milk()</c>）。</summary>
        public static void Taste(DrinkResult result, BuiltDrink built, string source, string wanted, string next)
        {
            Result = result;
            Built = built;
            Source = source ?? string.Empty;
            Wanted = wanted ?? string.Empty;
            Next = next ?? string.Empty;
            Served++;
            if (result != null && result.Grade == DrinkGrade.Great) GreatCups++;
        }

        /// <summary>
        /// 改下一杯她想喝的（台詞的 <c>&lt;&lt;order_next "hot_cocoa"&gt;&gt;</c>）。飲料表上沒有的 id 不改，回傳 false
        /// （不認得的 id 在 <see cref="DrinkMenu.Matches(string, string, string)"/> 裡「什麼都算」，打錯字會看不出來）。
        /// </summary>
        public static bool SetNext(string wanted)
        {
            if (!DrinkMenu.Exists(wanted)) return false;
            Next = wanted;
            return true;
        }

        /// <summary>端上來的是不是她點的那一種。</summary>
        public static bool Matches => IsWhatSheWanted(Result, Source, Wanted);

        /// <summary>端上來的是不是點的那一種（規則在 <see cref="DrinkMenu.Matches(DrinkResult, string, string)"/>；現有的四個 id 行為和以前一樣）。</summary>
        public static bool IsWhatSheWanted(DrinkResult result, string source, string wanted)
        {
            return DrinkMenu.Matches(result, source, wanted);
        }

        public static void Clear()
        {
            Result = null;
            Built = null;
            Source = string.Empty;
            Wanted = string.Empty;
            Next = string.Empty;
            Served = 0;
            GreatCups = 0;
        }
    }
}
