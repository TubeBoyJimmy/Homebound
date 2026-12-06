namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E10 月台巧遇（M5，關係的前幾階）：她也在公司站的月台等同一班車。台詞在 E10_PlatformMeet.yarn。
    /// <list type="bullet">
    /// <item>認得臉：可以點頭打招呼（「點頭之交」的里程碑 greet）。被拒絕的話，同一個事件裡不能再問（R7），
    /// 另一天的新事件可以再問，所以 E1 打招呼被拒絕也不會卡住。</item>
    /// <item>點頭之交：可以聊開來（「聊得來」的里程碑 talk）。只搭準時班次的玩家也走得到下一階。</item>
    /// <item>聊得來、朋友：等車時聊幾句。</item>
    /// </list>
    /// 兩個檢查（DESIGN.md §1.6）：沒有接觸，數值只來自對話選擇；沒有旁觀者玩法。
    /// </summary>
    public sealed class E10PlatformMeet : DialogueEvent
    {
        public const string EventId = "E10_platform_meet";
        public const string Node = "E10_Meet";
        protected override string StartNode => Node;
    }
}
