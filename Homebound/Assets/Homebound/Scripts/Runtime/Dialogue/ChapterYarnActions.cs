using Yarn.Unity;
using Homebound.Runtime.Commute;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 章的過場（第八批 thread，Dialogue/Story/Chapters.yarn）用的對話函式。和其他 *YarnActions 一樣只負責「讓 Yarn 認得」：
    /// 實際的狀態在通勤流程（CommuteLoop.Chapters.cs）。只拿來挑台詞，不改任何東西；沒有在播過場時回傳空字串。
    /// </summary>
    public static class ChapterYarnActions
    {
        /// <summary>
        /// <c>chapter_framing()</c>：這一段過場怎麼開頭——start（開新遊戲的序章）、night（那一天晚上的第一段）、
        /// more（同一晚的第二段以後）、replay（讀這個功能之前的存檔，補播現在這一章）；沒有在播是空字串。
        /// </summary>
        [YarnFunction("chapter_framing")]
        public static string Framing() => CommuteLoop.Current != null ? CommuteLoop.Current.ChapterFraming : string.Empty;

        /// <summary>
        /// <c>chapter_where()</c>：跨進這一章的時候在哪裡——platform（月台）、train（車上）、date（約會的去處）、junction（送她到的路口）、
        /// home（你的住處）；不知道（序章、補播）是空字串。
        /// </summary>
        [YarnFunction("chapter_where")]
        public static string Where() => CommuteLoop.Current != null ? CommuteLoop.Current.ChapterWhere : string.Empty;
    }
}
