namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E4 加班巧遇（DESIGN.md §2.7）：兩人都加班到很晚、搭同一班車，車廂比平常空。台詞在 E4_OvertimeMeet.yarn。
    /// <list type="bullet">
    /// <item>認得臉：點頭；也可以打招呼（greet）。</item>
    /// <item>點頭之交：可以第一次真正聊開（「聊得來」的里程碑 talk，和月台巧遇是同一個請求）。</item>
    /// <item>聊得來、朋友：聊幾句工作和晚歸。階段 ≥ 4 的「一起在某站下車」還沒做（要等下車後的分支）。</item>
    /// </list>
    /// 兩個檢查：沒有接觸；沒有旁觀者玩法。
    /// </summary>
    public sealed class E4OvertimeMeet : DialogueEvent
    {
        public const string EventId = "E4_overtime_meet";
        public const string Node = "E4_Meet";
        protected override string StartNode => Node;
    }
}
