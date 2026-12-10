using UnityEngine;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 桌面的鍵盤、滑鼠 → 拍照模式的指令（<see cref="PhotoCommand"/>）。只讀按鍵、不碰鏡頭和她，所以 VR 之後只要再寫一個「手把 → 指令」。
    /// 滑鼠的靈敏度、上下反轉照遊戲設定的「操作」（和轉頭一樣）。
    /// </summary>
    public static class DesktopPhotoInput
    {
        /// <param name="keys">按鍵。</param>
        /// <param name="dt">這一幀的秒數。</param>
        /// <param name="mouseActive">游標鎖著（點過畫面）的時候滑鼠才算數。</param>
        /// <param name="poseCount">現在可以選幾個姿勢（站著 6、坐著 3）。</param>
        public static PhotoCommand Read(PhotoKeys keys, float dt, bool mouseActive, int poseCount)
        {
            PhotoCommand c = PhotoCommand.None;
            if (keys == null) return c;
            GameSettings settings = GameSettings.Current;
            float sensitivity = settings != null ? settings.MouseSensitivityScale : 1f;
            Vector2 mouse = mouseActive ? keys.Look.ReadValue<Vector2>() * sensitivity : Vector2.zero;
            if (settings != null && settings.invertY) mouse.y = -mouse.y;
            Vector2 move = keys.Move.ReadValue<Vector2>();
            float rise = keys.Rise.ReadValue<float>();
            float zoom = keys.Zoom.ReadValue<float>();
            float scroll = mouseActive ? keys.Scroll.ReadValue<float>() / 120f : 0f;
            Vector2 pan = keys.Pan.ReadValue<Vector2>();

            c.Orbit = mouse.x * PhotoSpec.MouseOrbitDegrees + move.x * PhotoSpec.KeyOrbitDegreesPerSecond * dt;
            c.Rise = mouse.y * PhotoSpec.MouseRiseMeters + rise * PhotoSpec.KeyRiseMetersPerSecond * dt;
            c.Dolly = -move.y * PhotoSpec.KeyDollyMetersPerSecond * dt;
            // 滾輪往前（往上）＝拉近（視角變小）
            c.Zoom = -scroll * PhotoSpec.ScrollZoomDegrees + zoom * PhotoSpec.KeyZoomDegreesPerSecond * dt;
            c.Pan = pan * (PhotoSpec.KeyPanMetersPerSecond * dt);
            c.Pose = keys.PressedPose(poseCount);
            if (keys.NextExpression.WasPressedThisFrame()) c.ExpressionStep = 1;
            if (keys.HisPose != null && keys.HisPose.WasPressedThisFrame()) c.HisPoseStep = 1;
            c.SwitchKind = keys.SwitchKind != null && keys.SwitchKind.WasPressedThisFrame();
            c.ToggleGaze = keys.ToggleGaze.WasPressedThisFrame();
            c.ToggleGrid = keys.ToggleGrid.WasPressedThisFrame();
            c.ResetFraming = keys.ResetFraming.WasPressedThisFrame();
            // 左鍵只在游標鎖著時算（點一下畫面鎖游標的那一下不算拍照）；空白鍵一直都算
            c.Shutter = (mouseActive && keys.Shutter.WasPressedThisFrame()) || UnityEngine.InputSystem.Keyboard.current != null
                && UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame;
            c.Exit = keys.Exit.WasPressedThisFrame();
            return c;
        }
    }
}
