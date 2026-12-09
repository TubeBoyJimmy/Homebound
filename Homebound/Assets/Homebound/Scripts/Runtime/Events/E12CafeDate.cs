namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E12 咖啡廳（M5 第四批）：她答應之後，兩個人在站前的咖啡廳坐著聊天。你在她對面坐下時由通勤流程開始。
    /// 台詞在 E12_CafeDate.yarn（前三次各有不同的話題，之後看她當天的心情）。守約（真的一起去了）信任增加。
    /// 兩個檢查：沒有接觸；其他客人只是背景，沒有任何「被看到」的判斷（R15）。咖啡廳不賣酒（R8）。
    /// </summary>
    public sealed class E12CafeDate : DialogueEvent
    {
        public const string EventId = "E12_cafe_date";
        public const string Node = "E12_Start";
        protected override string StartNode => Node;
    }
}
