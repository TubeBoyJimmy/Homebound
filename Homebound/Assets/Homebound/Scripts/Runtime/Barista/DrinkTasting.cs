using Homebound.Core;

namespace Homebound.Runtime.Barista
{
    /// <summary>一杯飲料是哪裡做的（<see cref="Cup.Source"/>）。</summary>
    public static class DrinkSources
    {
        /// <summary>有撥桿的那台義式機。</summary>
        public const string Strada = "strada";
        /// <summary>有拉桿的那台義式機。</summary>
        public const string Leva = "leva";
        /// <summary>手沖。</summary>
        public const string PourOver = "pour_over";
    }

    /// <summary>
    /// 她正在喝的那一杯（「一日店長」E14）：事件把端上來的那一杯交給這裡，台詞用函式讀（<c>BaristaYarnActions</c>）。
    /// 這裡只有台詞要用的資料；數值的變化照樣只經過事件的對話指令。
    /// </summary>
    public static class DrinkTasting
    {
        /// <summary>她點的是「一杯義式」（哪一台都可以）。</summary>
        public const string WantEspresso = "espresso";
        /// <summary>她點的是「一杯手沖」。指定某一台義式機時用 <see cref="DrinkSources"/> 的名稱。</summary>
        public const string WantPourOver = DrinkSources.PourOver;

        /// <summary>這一杯的結果；沒有結果（例如還沒煮完就端上來）時是 null。</summary>
        public static DrinkResult Result { get; private set; }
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
            Result = result;
            Source = source ?? string.Empty;
            Wanted = wanted ?? string.Empty;
            Next = next ?? string.Empty;
            Served++;
            if (result != null && result.Grade == DrinkGrade.Great) GreatCups++;
        }

        /// <summary>端上來的是不是她點的那一種。</summary>
        public static bool Matches => IsWhatSheWanted(Result, Source, Wanted);

        public static bool IsWhatSheWanted(DrinkResult result, string source, string wanted)
        {
            if (result == null) return false;
            switch (wanted)
            {
                case WantEspresso: return result.Kind == DrinkKind.Espresso;
                case WantPourOver: return result.Kind == DrinkKind.PourOver;
                case DrinkSources.Strada:
                case DrinkSources.Leva: return result.Kind == DrinkKind.Espresso && source == wanted;
                default: return true;
            }
        }

        public static void Clear()
        {
            Result = null;
            Source = string.Empty;
            Wanted = string.Empty;
            Next = string.Empty;
            Served = 0;
            GreatCups = 0;
        }
    }
}
