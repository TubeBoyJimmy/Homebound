using UnityEngine;

namespace Homebound.Runtime.Player
{
    /// <summary>連續的移動與轉頭輸入。桌面版來自 WASD 和滑鼠；測試可以換成固定的輸入。</summary>
    public interface IPlayerMotionInput
    {
        Vector2 Move { get; }
        Vector2 Look { get; }
    }
}
