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
