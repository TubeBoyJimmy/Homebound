namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E11 下班後的邀約（M5 第四批）：在車上約她下車後一起去站前的咖啡廳。台詞在 E11_AfterWorkInvite.yarn。
    /// <list type="bullet">
    /// <item>朋友：第一次約會（里程碑 <c>first_date</c>，她答應 → 曖昧）。</item>
    /// <item>曖昧以上：再約一次（<c>go_out</c>，不是里程碑，可以一直約）。里程碑走過之後就不能再問，
    /// 所以要有這個可以重複的請求；不然告白被說「還不到時候」的人就再也約不到她。</item>
    /// <item>她心情好時由她提出（你可以婉拒，不扣分）；其他時候由你問（她累或壓力大時會說下次，R6）。</item>
    /// <item>她答應（或你答應她）→ Core 建立「同行：咖啡廳」（<see cref="Homebound.Core.Company"/>），下車後她會和你一起去。
    /// 同行只代表她在場；到了咖啡廳、路口要做的事另外問（R4、R11）。</item>
    /// </list>
    /// 兩個檢查（DESIGN.md §1.6）：沒有接觸，數值只來自對話和她答應的邀約；沒有旁觀者玩法。
    /// </summary>
    public sealed class E11AfterWorkInvite : DialogueEvent
    {
        public const string EventId = "E11_after_work_invite";
        public const string Node = "E11_Start";
        protected override string StartNode => Node;
    }
}
