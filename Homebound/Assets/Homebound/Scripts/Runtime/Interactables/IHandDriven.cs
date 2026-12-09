using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Interactables
{
    /// <summary>桌面這一幀的滑鼠狀態，交給正握著的 <see cref="IHandDriven"/>。</summary>
    public struct PointerDrive
    {
        /// <summary>滑鼠這一幀的移動量（和轉頭同一個比例，單位是度；x 往右、y 往上）。</summary>
        public Vector2 Delta;
        /// <summary>滾輪（往上是正的，一格是 1）。</summary>
        public float Scroll;
        /// <summary>左鍵現在按著、這一幀剛按下、這一幀剛放開。</summary>
        public bool Use;
        public bool UseDown;
        public bool UseUp;
        /// <summary>準心對到的東西（沒有就是 null）。</summary>
        public IInteractable Aimed;
        /// <summary>準心的視線，和它打到的位置（沒有打到東西時 HasAimPoint 是 false）。</summary>
        public Ray AimRay;
        public bool HasAimPoint;
        public Vector3 AimPoint;
        public float DeltaTime;
    }

    /// <summary>
    /// 握著操作的東西（M5 第五批）：抓和放照樣是意圖（Grab／Release），握著的時候「手怎麼動」是連續的輸入，直接交給它。
    /// VR 每一幀給握著它的那隻手的位置和旋轉；桌面每一幀給滑鼠的移動量。誰握著它由意圖路由器決定，
    /// 只有 <c>router.HeldIn(hand)</c> 是它的那隻手會呼叫這兩個方法。
    /// </summary>
    public interface IHandDriven : IGrabbable
    {
        void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime);
        void DriveByPointer(in PointerDrive pointer);
        /// <summary>握著時鏡頭要不要停住（固定的機構：要，滑鼠拿去拖它；拿在手上的工具：不要，還要用準心瞄）。</summary>
        bool LocksLook { get; }
        /// <summary>VR：手離握點超過這個距離就自動放開（公尺）；0 是不自動放開。</summary>
        float AutoReleaseDistance { get; }
        /// <summary>握點（世界座標）。</summary>
        Vector3 GripPoint { get; }
        /// <summary>桌面的提示文字，例如「按住左鍵拖：撥桿」；沒有就回傳空字串。</summary>
        string PointerHint { get; }
    }
}
