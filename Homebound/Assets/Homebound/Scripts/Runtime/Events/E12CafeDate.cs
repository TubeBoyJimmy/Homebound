namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E12 咖啡廳（M5 第四批）：她答應之後，兩個人在站前的咖啡廳坐著聊天。你在她對面坐下時由通勤流程開始。
    /// 台詞在 E12_CafeDate.yarn（前三次各有不同的話題，之後看她當天的心情）。守約（真的一起去了）信任增加。
    /// 兩個檢查：沒有接觸；其他客人只是背景，沒有任何「被看到」的判斷（R15）。咖啡廳不賣酒（R8）。
    /// <para>
    /// 第五批：前三次約會之後，她會提議借吧台讓你煮咖啡（「一日店長」，E14）。你答應時對話裡的
    /// <c>&lt;&lt;event bar_shift&gt;&gt;</c> 把 <see cref="BarShiftAccepted"/> 設起來；約會結束之後由 <see cref="E14BarShift.Drive"/> 接手。
    /// 她提的、你可以婉拒，婉拒沒有任何扣分。
    /// </para>
    /// </summary>
    public sealed class E12CafeDate : DialogueEvent
    {
        public const string EventId = "E12_cafe_date";
        public const string Node = "E12_Start";
        public const string BarShiftAction = "bar_shift";
        protected override string StartNode => Node;

        /// <summary>這一次約會裡，你答應了她「當一日店長」的提議。只在當下有效：下一次約會開始、新的一天都會清掉。</summary>
        public static bool BarShiftAccepted { get; private set; }

        public static void ClearBarShift()
        {
            BarShiftAccepted = false;
        }

        protected override void OnBegin()
        {
            BarShiftAccepted = false;
            base.OnBegin();
        }

        protected override bool OnDialogueAction(string name)
        {
            if (name != BarShiftAction) return false;
            BarShiftAccepted = true;
            return true;
        }
    }
}
