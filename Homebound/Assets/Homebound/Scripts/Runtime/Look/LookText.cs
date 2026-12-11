namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 造型畫面上看得到的字，全部集中在這裡（不放進共用的字串表：這一批別人在改它；之後要做英文版時交辦的人再搬過去）。
    /// 用完整的句子、台灣的用語。
    /// </summary>
    public static class LookText
    {
        public const string Title = "她的造型";
        public const string Subtitle = "換髮色、瞳色和衣服的配色。皮膚、臉、身高和體型不能改。";
        public const string TabColors = "顏色";
        public const string TabOutfits = "服裝";
        public const string Original = "原本的顏色";
        public const string Presets = "一鍵換一套配色（髮色、瞳色不變）";
        public const string Fine = "微調";
        public const string Darker = "深一點";
        public const string Lighter = "淺一點";
        public const string Softer = "柔和一點";
        public const string Vivid = "鮮豔一點";
        public const string ResetAll = "全部還原";
        public const string Cancel = "取消";
        public const string Apply = "套用";
        public const string SeeInScene = "在現在的場景看";
        public const string BackToScreen = "回到造型畫面";
        public const string PreviewBanner = "預覽中（還沒套用）：可以走過去看她。按 " + LookSpec.HotkeyText + " 回到造型畫面，再按「套用」或「取消」。";
        public const string Loading = "她的模型載入中…";
        public const string NoModel = "這台電腦沒有她的模型檔，看不到換色的樣子（選擇照樣會記住）。";
        public const string Applied = "套用了：之後她每次出現都是這個樣子。";
        public const string Cancelled = "取消了：還是原本的樣子。";
        public const string ResetDone = "全部還原成原本的顏色了（按「套用」才會記住）。";
        public const string BrowNote = "眉毛和睫毛會照髮色稍微跟著變。";
        public const string HairSkinNote = "淺色的頭髮會自動留一點和皮膚的對比，頭髮才不會和臉糊在一起。";
        public const string NotOnModel = "這套衣服沒有這個部位。";
        public const string Views = "視角";
        public const string ViewFull = "全身";
        public const string ViewFace = "臉的特寫";
        public const string ViewFront = "正面";
        public const string ViewBack = "背面";
        public const string ViewSide = "側面";
        public const string Pose = "姿勢";
        public const string PoseStand = "站著";
        public const string PoseSit = "坐著";
        public const string MouseHelp = "滑鼠：左鍵拖曳旋轉、滾輪拉近拉遠、右鍵拖曳上下移動。";
        public const string OutfitsHeader = "採用的服裝";
        public const string OutfitOriginal = "原本的服裝";
        public const string OutfitsEmpty = "還沒有採用任何服裝。在遊戲裡按 Ctrl+Shift+M 打開開發者模式，選一個 VRM 檔、勾好檢查表，按「採用這個模型」，它就會出現在這裡。";
        public const string OutfitMissing = "這一套的檔案不在這台電腦上。";
        public const string OutfitNote = "每一套服裝有自己的配色；髮色和瞳色會延續過去。";
        public const string Busy = "她正在換裝…";
        public const string CantOpenNow = "現在不能打開造型畫面：";

        // ---------------------------------------------------------------- 她的衣櫃（第八批 W4-G）

        public const string OriginalOutfitName = "原本的套裝";
        public const string WardrobeHeader = "她的衣櫃";
        public const string WardrobeNote = "每一套可以勾「平日穿」「假日穿」。同一個場合勾了好幾套時，她每天自己換一套；同一天從頭到尾是同一套。";
        public const string WearsWeekday = "平日穿";
        public const string WearsHoliday = "假日穿";
        public const string WearToday = "今天改穿這一套";
        public const string TodayMark = "★ 今天穿的是這一套";
        public const string WardrobeFooter = "勾選從下一個那種日子開始算。今天就要換，按「今天改穿這一套」再按「套用」（只改今天，勾選不變）。平日是星期一到五，假日是星期六。";
        public const string LastCheckCannotGo = "每個場合至少要有一套：先勾另一套，再取消這一套。";
        public const string TryOnActiveNote = "開發者模式的試穿中：她現在穿的是試穿的檔。在開發者模式按「換回原本的」，就回到衣櫃選的那一套。";
        public const string WardrobeBusy = "她的衣櫃正在準備下一套（一兩秒）";
        public const string ViewOnlyNote = "中間看的是這一套（可以改它的配色）。要她今天就穿，按「今天改穿這一套」。";

        // 穿不了的原因（接在「「名稱」」後面的半句話）
        public const string ReasonMissingFile = "的檔案不在這台電腦上";
        public const string ReasonNotListed = "已經不在採用的清單裡";
        public const string ReasonChanged = "的檔案和採用的時候不一樣（可能被換掉了）";
        public const string ReasonLoadFailed = "讀不起來";
        public static string ReasonCheck(string why) => $"沒有通過採用時的檢查（{why}）";
        public static string ReasonUnreadable(string why) => $"讀不起來（{why}）";

        /// <summary>穿不了時畫面上的一句話。fallbackToOriginal：改穿原本的套裝；否則是先跳過這一套（同一個場合還有別套）。</summary>
        public static string HintCantWear(string name, string reason, bool fallbackToOriginal) =>
            $"她的衣櫃：「{name}」{reason}，{(fallbackToOriginal ? "今天先穿原本的套裝" : "先跳過這一套")}。";

        public static string OccasionName(WardrobeOccasion occasion) => occasion == WardrobeOccasion.Holiday ? "假日" : "平日";

        /// <summary>星期幾（一、二…日）。</summary>
        public static string WeekdayName(Homebound.Core.Weekday weekday) => "一二三四五六日".Substring((int)weekday, 1);

        /// <summary>服裝頁上面的那一行：今天是哪一天、哪個場合、她今天穿哪一套。</summary>
        public static string TodayLine(int day, WardrobeOccasion occasion, string outfitName) =>
            $"今天：第 {day + 1} 天，星期{WeekdayName(Homebound.Core.GameClock.WeekdayOf(day))}（{OccasionName(occasion)}）。她今天穿「{outfitName}」。";

        public static string WearTodayPending(string name) => $"按「套用」之後，她今天穿「{name}」（只改今天，勾選不變）。";

        public static string OccasionChanged(string name, WardrobeOccasion occasion, bool on) =>
            $"「{name}」：{OccasionName(occasion)}{(on ? "會穿" : "不穿")}。按「套用」才會記住，從下一個{OccasionName(occasion)}開始算。";

        /// <summary>這一套在哪些場合穿（例如「平日、假日都穿」）。</summary>
        public static string OccasionsText(bool weekday, bool holiday) =>
            weekday && holiday ? "平日、假日都穿" : weekday ? "平日穿" : holiday ? "假日穿" : "不在輪替裡（兩個都沒勾）";

        /// <summary>部位在畫面上的名字。</summary>
        public static string PartName(LookPart part)
        {
            switch (part)
            {
                case LookPart.Hair: return "髮色";
                case LookPart.Eyes: return "瞳色";
                case LookPart.Tops: return "上衣";
                case LookPart.Bottoms: return "下身";
                case LookPart.Outer: return "外套";
                case LookPart.Shoes: return "鞋襪";
                case LookPart.Accessory: return "配件";
                case LookPart.Brows: return "眉毛";
                case LookPart.Lashes: return "睫毛、眼線";
                case LookPart.Locked: return "皮膚和臉（不能改）";
                case LookPart.Skin: return "膚色";
                default: return "其他（不換）";
            }
        }

        /// <summary>微調的級數說明（例如「深一點 ×2」）。</summary>
        public static string FineText(int tone, int vivid)
        {
            string t = tone == 0 ? "" : tone < 0 ? $"{Darker}{(tone < -1 ? " ×2" : "")}" : $"{Lighter}{(tone > 1 ? " ×2" : "")}";
            string v = vivid == 0 ? "" : vivid < 0 ? $"{Softer}{(vivid < -1 ? " ×2" : "")}" : $"{Vivid}{(vivid > 1 ? " ×2" : "")}";
            if (t.Length == 0) return v;
            if (v.Length == 0) return t;
            return t + "、" + v;
        }
    }
}
