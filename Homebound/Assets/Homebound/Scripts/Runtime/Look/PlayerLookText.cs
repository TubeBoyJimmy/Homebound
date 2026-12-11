namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 你的造型畫面上看得到的字（和 <see cref="LookText"/> 一樣集中在這裡；之後要做英文版時交辦的人再搬進字串表）。稱呼玩家一律寫「你」。
    /// </summary>
    public static class PlayerLookText
    {
        public const string Title = "你的造型";
        public const string Subtitle = "五官、頭身比、身形、顏色、身高和年齡。改了立刻在中間看得到，按「套用」才記住。";

        public const string GroupFace = "臉";
        public const string GroupProportions = "頭和比例";
        public const string GroupBody = "身形";
        public const string GroupColors = "顏色";
        public const string GroupHeight = "身高";
        public const string GroupAge = "年齡";

        public const string Randomize = "隨機一套";
        public const string ResetAll = "全部還原";
        public const string Cancel = "取消";
        public const string Apply = "套用";

        public const string Applied = "套用了：下一次一起拍照時就是這個樣子。";
        public const string Cancelled = "取消了：還是原本的樣子。";
        public const string ResetDone = "外觀全部還原成原本的樣子了（年齡不變；按「套用」才會記住）。";
        public const string Randomized = "隨機換了一套（年齡不變）。不喜歡就再按一次，或按「全部還原」。";

        public const string Loading = "你的模型載入中…";
        public const string NoModel = "這台電腦沒有男主角的模型檔，看不到樣子（選擇照樣會記住）。";
        public const string CantOpenNow = "現在不能打開你的造型：";
        public const string HerScreenOpen = "她的造型畫面開著";

        public const string CannotAdjust = "這個模型不能調";
        public const string CannotAdjustGroup = "這個模型不能調這一組（它沒有這些形狀鍵，或旁邊沒有滑桿的清單檔）。顏色、身高、年齡照樣可以改。";
        public const string SliderHelp = "每一條有 {0} 級：中間是原本的樣子，點一下圓點、或按兩邊的箭頭換一級。";
        public const string SliderChanged = "改了 {0} 條";

        public const string Views = "視角";
        public const string ViewFull = "全身";
        public const string ViewFace = "臉的特寫";
        public const string ViewFront = "正面";
        public const string ViewBack = "背面";
        public const string ViewSide = "側面";
        public const string FaceLabel = "表情";
        public const string FaceNeutral = "平常的臉";
        public const string FaceSmile = "微笑";
        public const string MouseHelp = "滑鼠：左鍵拖曳旋轉、滾輪拉近拉遠、右鍵拖曳上下移動。";

        public const string Presets = "一鍵換一套西裝的配色（髮色、瞳色、膚色不變）";
        public const string NotOnModel = "這個模型沒有這個部位。";
        public const string SkinNote = "臉和身體的皮膚一起換，手也跟著。";
        public const string HairNote = "眉毛和睫毛會照髮色稍微跟著變；頭髮會自動和皮膚留一點對比，才不會糊在一起。";
        public const string Fine = "微調";

        public const string HeightNow = "站著的身高：{0} 公分";
        public const string HeightOriginalSuffix = "（模型原本的身高）";
        public const string HeightUseOriginal = "用模型原本的身高";
        public const string HeightNote = "身高是站著、穿鞋子、含頭髮量的。整個人等比例放大縮小；頭身比用「頭和比例」調。";
        public const string HeightHer = "她站著大約 {0} 公分。";
        public const string HeightEyeNote = "你走路時看出去的眼睛高度不會跟著變（只影響一起拍的照片）。";
        public const string HeightRange = "刻度：{0}–{1} 公分，每 {2} 公分一級。";

        public const string AgeNow = "{0} 歲";
        public const string AgeHer = "她 {0} 歲。";
        public const string AgeNote = "年齡會影響她說的幾句話（例如交換聯絡方式的時候她會問你幾歲）。和長相分開：臉的成熟度在「臉」那一組。";
        public const string AgeRule = "{0} 歲起（所有角色都是成年人）。";
        public const string AgeLocked = "她已經知道你幾歲了，現在不能改。";
        public const string AgeYounger = "比她小";
        public const string AgeSame = "和她差不多";
        public const string AgeOlder = "比她大";

        public static string Format(string text, params object[] args) => string.Format(text, args);

        /// <summary>你和她的年紀（畫面上那一行）。</summary>
        public static string Compare(string you_vs_her)
        {
            switch (you_vs_her)
            {
                case "younger": return AgeYounger;
                case "older": return AgeOlder;
                default: return AgeSame;
            }
        }

        public static string GroupName(PlayerLookScreen.Group group)
        {
            switch (group)
            {
                case PlayerLookScreen.Group.Face: return GroupFace;
                case PlayerLookScreen.Group.Proportions: return GroupProportions;
                case PlayerLookScreen.Group.Body: return GroupBody;
                case PlayerLookScreen.Group.Colors: return GroupColors;
                case PlayerLookScreen.Group.Height: return GroupHeight;
                default: return GroupAge;
            }
        }

        /// <summary>滑桿的級數（+2、−1、0）。</summary>
        public static string StepText(int step) => step > 0 ? "+" + step : step < 0 ? "−" + (-step) : "0";
    }
}
