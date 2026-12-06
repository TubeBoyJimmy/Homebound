namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E8 交換聯絡方式（里程碑，DESIGN.md §2.7）：聊得來之後，一方提出、另一方決定 → 朋友。台詞在 E8_ExchangeContacts.yarn。
    /// <list type="bullet">
    /// <item>她心情好時由她提出（<c>&lt;&lt;offer&gt;&gt;</c>）：你一定可以婉拒（R5、R6），婉拒不扣分。</item>
    /// <item>其他時候由你開口問（<c>&lt;&lt;ask&gt;&gt;</c>）：她壓力大時會說「下次吧」（R6），好好接受信任會增加（R10）。</item>
    /// </list>
    /// 交換之後的手機訊息還沒做（當天總結的一部分）。兩個檢查：沒有接觸；沒有旁觀者玩法。
    /// </summary>
    public sealed class E8ExchangeContacts : DialogueEvent
    {
        public const string EventId = "E8_exchange_contacts";
        public const string Node = "E8_Start";
        protected override string StartNode => Node;
    }
}
