namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E9 送她到路口（M5 第四批；DESIGN.md §2.7 的 E9 告白在這裡問）：從咖啡廳出來，走到要分開的路口。台詞在 E9_Farewell.yarn。
    /// <list type="bullet">
    /// <item>曖昧：可以告白（里程碑 <c>confess</c>）。她可以答應，也可以說「還不到時候」：不扣分，好好接受信任增加，下次約會還可以再問。</item>
    /// <item>曖昧以上：可以問要不要來你家（<c>come_over</c>）；戀人而且她心情好時，她也可能自己提出（你可以婉拒）。
    /// 答應 → 同行的目的地換成你的住處，那是她進 Private 地點的唯一入口（R17）。</item>
    /// </list>
    /// 兩個檢查：告白是一句話，這個事件裡沒有接觸；路上沒有任何「有沒有人」的判斷。
    /// </summary>
    public sealed class E9Farewell : DialogueEvent
    {
        public const string EventId = "E9_farewell";
        public const string Node = "E9_Start";
        protected override string StartNode => Node;
    }
}
