using Homebound.Interaction;

namespace Homebound.Tests.EditMode
{
    /// <summary>測試用的假互動對象。</summary>
    class FakeGrabbable : IGrabbable
    {
        public string InteractableName { get; set; } = "假物品";
        public int Grabbed;
        public int Released;
        public void OnGrabbed(HandSide hand) => Grabbed++;
        public void OnReleased(HandSide hand) => Released++;
    }

    class FakePressable : IPressable
    {
        public string InteractableName => "假按鈕";
        public int Pressed;
        public void OnPressed() => Pressed++;
    }

    class FakeSeat : ISeat
    {
        public bool AllowSit = true;
        public bool AllowLeave = true;
        public int Seated;
        public int Left;
        public string InteractableName => "假座位";

        public bool CanSit(out string reason)
        {
            reason = AllowSit ? null : "不能坐";
            return AllowSit;
        }

        public bool CanLeave(out string reason)
        {
            reason = AllowLeave ? null : "不能站";
            return AllowLeave;
        }

        public void OnSeated() => Seated++;
        public void OnLeft() => Left++;
    }

    class FakeRecipient : IOfferRecipient
    {
        public bool Allow = true;
        public IGrabbable Received;
        public string InteractableName => "假收件者";

        public bool CanReceive(IGrabbable item, out string reason)
        {
            reason = Allow ? null : "不收";
            return Allow;
        }

        public void Receive(IGrabbable item) => Received = item;
    }

    class FakeChoice : IChoiceTarget
    {
        public int Chosen = -1;
        public string InteractableName => "假選項";

        public bool TryChoose(int choiceIndex, out string reason)
        {
            Chosen = choiceIndex;
            reason = null;
            return true;
        }
    }

    /// <summary>
    /// 什麼介面都實作的假角色：用來證明路由器不看角色實作了什麼，只看白名單（R13）。
    /// </summary>
    class FakeCharacter : ICharacterTarget, IGrabbable, IPressable, ISeat, IOfferRecipient, IGestureReceiver, IChoiceTarget
    {
        public string CharacterId => "heroine";
        public string InteractableName => "heroine";
        public int Grabbed, Released, Pressed, Seated, Left, Received, Gestures, Choices;

        public void OnGrabbed(HandSide hand) => Grabbed++;
        public void OnReleased(HandSide hand) => Released++;
        public void OnPressed() => Pressed++;

        public bool CanSit(out string reason)
        {
            reason = null;
            return true;
        }

        public bool CanLeave(out string reason)
        {
            reason = null;
            return true;
        }

        public void OnSeated() => Seated++;
        public void OnLeft() => Left++;

        public bool CanReceive(IGrabbable item, out string reason)
        {
            reason = null;
            return true;
        }

        public void Receive(IGrabbable item) => Received++;
        public void OnGesture(GestureKind gesture) => Gestures++;

        public bool TryChoose(int choiceIndex, out string reason)
        {
            Choices++;
            reason = null;
            return true;
        }
    }
}
