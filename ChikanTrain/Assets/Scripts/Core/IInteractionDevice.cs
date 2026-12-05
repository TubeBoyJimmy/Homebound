using UnityEngine;

namespace ChikanTrain.Core
{
    /// 哪隻手。桌面模式下滑鼠模擬右手、左手固定於視點左側（DESIGN.md §2.3）。
    public enum Hand { Left, Right }

    /// 統一互動意圖（DESIGN.md §2.1）。
    /// 遊戲邏輯只讀此介面，不直接讀裝置；桌面與 VR 各提供一個實作。
    public interface IInteractionDevice
    {
        // 移動與注視。桌面：WASD＋滑鼠位移；VR（Phase 4）：搖桿＋頭部。
        Vector2 MoveAxis { get; }
        Vector2 LookDelta { get; }

        // 手的空間位置與投射線（Reach 用）。
        Vector3 GetHandPosition(Hand hand);
        Ray GetHandRay(Hand hand);

        // 意圖事件。Down＝持續 held；Pressed＝該幀邊沿。
        bool GetTriggerDown(Hand hand);
        bool GetTriggerPressed(Hand hand);
        bool GetGripDown(Hand hand);
        bool GetGripPressed(Hand hand);
    }
}