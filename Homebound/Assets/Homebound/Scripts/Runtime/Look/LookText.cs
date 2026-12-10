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
        public const string OutfitTemporary = "換服裝這一輪和開發者模式的試穿一樣：換場景、重開遊戲會回到原本的服裝（配色照樣記住）。";
        public const string Busy = "她正在換裝…";
        public const string CantOpenNow = "現在不能打開造型畫面：";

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
