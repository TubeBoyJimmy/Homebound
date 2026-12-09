using Homebound.Core;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 結局畫面的文字（DESIGN.md §2.8，M5 第四批）。都是草稿，你可以全部改寫。
    /// 哪一種結局、什麼時候發生，規則在 Core 的 <see cref="RouteDirector"/>。
    /// </summary>
    public static class EndingTexts
    {
        public static string Title(Ending ending)
        {
            switch (ending)
            {
                case Ending.Good: return "好結局　同一班車";
                case Ending.Normal: return "普通結局　調職";
                case Ending.Bad: return "壞結局　她不再搭這班車";
                default: return string.Empty;
            }
        }

        /// <summary>結局的內文。stage 是結局那天的關係階段（普通結局在「曖昧」和「朋友以下」有不同的文字）。</summary>
        public static string Body(Ending ending, RelationshipStage stage)
        {
            switch (ending)
            {
                case Ending.Good:
                    return "你們還是搭同一班車回家，只是現在會在月台上等對方。\n" +
                           "她說，公司問過她要不要調到別的分公司。\n" +
                           "「我回絕了。因為這條線上，有我想一起回家的人。」";
                case Ending.Normal:
                    return stage >= RelationshipStage.Dating
                        ? "她調到別的分公司了。\n" +
                          "「我們……保持聯絡吧。」她這樣說，你也這樣答應了。\n" +
                          "手機裡的訊息還在，只是回覆的間隔，一天比一天長。"
                        : "她調到別的分公司了。\n" +
                          "最後一天，她在月台上對你點了點頭：「一直以來，謝謝你。」\n" +
                          "從那之後，這班車上少了一張認得的臉。";
                case Ending.Bad:
                    return "她不再搭這班車了。\n" +
                           "你後來才想起來：她說過不要，而且不只一次。";
                default:
                    return string.Empty;
            }
        }

        /// <summary>結局之後還能不能繼續玩的說明。</summary>
        public static string Afterword(Ending ending)
        {
            switch (ending)
            {
                case Ending.Good: return "（之後可以繼續玩：她照常通勤，不再有期限。）";
                case Ending.Normal:
                case Ending.Bad:
                    return "（之後可以繼續通勤，但她不會再出現。想重新開始：重新啟動遊戲，選班次時不要選「繼續上次的進度」。）";
                default: return string.Empty;
            }
        }
    }
}
