using UnityEngine;

namespace Homebound.Runtime.Player
{
    /// <summary>哪一隻手。桌面模式下滑鼠模擬右手，左手固定在視點左前方。</summary>
    public enum Hand { Left, Right }

    /// <summary>
    /// 輸入抽象層（沿用舊版）：遊戲邏輯只讀這個介面，不直接讀裝置。
    /// M1 會換成「意圖層」（抓取、遞出、按壓、手勢、選擇），VR 和桌面各一個實作（DESIGN.md §4.4）。
    /// </summary>
    public interface IInteractionDevice
    {
        /// <summary>移動與轉頭。桌面：WASD＋滑鼠位移。</summary>
        Vector2 MoveAxis { get; }
        Vector2 LookDelta { get; }

        /// <summary>手的位置，以及手指向的射線。</summary>
        Vector3 GetHandPosition(Hand hand);
        Ray GetHandRay(Hand hand);

        /// <summary>Down＝持續按住；Pressed＝這一幀剛按下。</summary>
        bool GetTriggerDown(Hand hand);
        bool GetTriggerPressed(Hand hand);
        bool GetGripDown(Hand hand);
        bool GetGripPressed(Hand hand);
    }
}
