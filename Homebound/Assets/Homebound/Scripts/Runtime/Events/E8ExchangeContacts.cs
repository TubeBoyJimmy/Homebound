namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E8 交換聯絡方式（里程碑，DESIGN.md §2.7）：聊得來之後，一方提出、另一方決定 → 朋友。台詞在 E8_ExchangeContacts.yarn。
    /// <list type="bullet">
    /// <item>她心情好時由她提出（<c>&lt;&lt;offer&gt;&gt;</c>）：你一定可以婉拒（R5、R6），婉拒不扣分。</item>
    /// <item>其他時候由你開口問（<c>&lt;&lt;ask&gt;&gt;</c>）：她壓力大時會說「下次吧」（R6），好好接受信任會增加（R10）。</item>
    /// </list>
    /// 第八批：知道她的事不到 5 件時這個事件不會出現（<see cref="WhyNotNow"/>）。兩個檢查：沒有接觸；沒有旁觀者玩法。
    /// </summary>
    public sealed class E8ExchangeContacts : DialogueEvent
    {
        public const string EventId = "E8_exchange_contacts";
        public const string Node = "E8_Start";
        protected override string StartNode => Node;

        /// <summary>
        /// 開始前的場景條件：她要在場；第八批多一條「交換聯絡方式」多出來的條件（知道她 5 件事，<see cref="Homebound.Core.StoryState.MissingFor"/>）——
        /// 還不到時這個事件不會出現（不是讓你問了之後被拒絕：R4，數值只決定事件會不會出現、你能不能開口）。
        /// </summary>
        public static string WhyNotNow(EventRunner runner)
        {
            string why = HeroineMustBePresent(runner);
            if (why != null || runner == null || runner.State == null) return why;
            return runner.State.Story.MissingFor("exchange_contacts").Length > 0 ? "她的事還知道得不夠多（交換聯絡方式的條件）" : null;
        }
    }
}
