namespace Homebound.Interaction
{
    /// <summary>可以被意圖指到的東西。</summary>
    public interface IInteractable
    {
        /// <summary>給畫面提示、紀錄和除錯面板看的名稱。</summary>
        string InteractableName { get; }
    }

    /// <summary>可以抓的東西：吊環、扶桿（固定不動），或物品（會被拿起來）。</summary>
    public interface IGrabbable : IInteractable
    {
        void OnGrabbed(HandSide hand);
        void OnReleased(HandSide hand);
    }

    /// <summary>
    /// 抓之前要先問的東西（選用）：現在能不能抓（例如正在萃取的沖煮把手、彈簧還在回彈的拉霸）。
    /// 沒有實作這個介面的 <see cref="IGrabbable"/> 一律可以抓。
    /// </summary>
    public interface IGrabGate : IGrabbable
    {
        bool CanGrab(HandSide hand, out string reason);
    }

    /// <summary>
    /// 可以「用手上的工具對它做事」的目標（M5 第五批，例如敲渣桶）：工具留在手上，不像遞東西那樣交出去。
    /// </summary>
    public interface IToolTarget : IInteractable
    {
        bool CanUse(IGrabbable tool, out string reason);
        void Use(IGrabbable tool, HandSide hand);
        /// <summary>提示文字用的動詞，例如「敲掉粉餅」。</summary>
        string UseVerb(IGrabbable tool);
    }

    /// <summary>可以按的東西：按鈕。</summary>
    public interface IPressable : IInteractable
    {
        void OnPressed();
    }

    /// <summary>可以坐的地方。能不能坐、能不能站起來，由座位自己判斷（例如會不會進入角色的範圍）。</summary>
    public interface ISeat : IInteractable
    {
        bool CanSit(out string reason);
        bool CanLeave(out string reason);
        void OnSeated();
        void OnLeft();
    }

    /// <summary>可以接收遞出物品的對象。</summary>
    public interface IOfferRecipient : IInteractable
    {
        bool CanReceive(IGrabbable item, out string reason);
        void Receive(IGrabbable item);
    }

    /// <summary>會回應手勢的對象。</summary>
    public interface IGestureReceiver : IInteractable
    {
        void OnGesture(GestureKind gesture);
    }

    /// <summary>可以選擇選項的對象（對話，M4）。</summary>
    public interface IChoiceTarget : IInteractable
    {
        bool TryChoose(int choiceIndex, out string reason);
    }

    /// <summary>
    /// 角色。不管它還實作了哪些介面，路由器只讓白名單裡的動作通過（R13）。
    /// </summary>
    public interface ICharacterTarget : IInteractable
    {
        string CharacterId { get; }
    }
}
