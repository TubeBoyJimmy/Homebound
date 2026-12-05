using UnityEngine;
using UnityEngine.InputSystem;
using ChikanTrain.Core;

namespace ChikanTrain.Desktop
{
    /// Phase 1/2 桌面實作（DESIGN.md §2.3）：
    /// 滑鼠射線＝右手、左鍵＝Trigger、右鍵＝Grip；
    /// WASD 移動、滑鼠位移轉注視。左手暫放視點左前方固定偏移。
    /// 游標鎖定：鎖定中游標被遊戲畫面吃掉（Esc 釋放、點擊重新鎖定）。
    public class DesktopInteractionDevice : IInteractionDevice
    {
        const float HandReachDefault = 0.7f;   // 射線沒命中東西時手的預設距離
        const float LookSensitivity = 0.12f;

        readonly Camera _camera;
        bool _locked = true;

        public DesktopInteractionDevice(Camera camera)
        {
            _camera = camera;
            Apply();
        }

        void Apply()
        {
            Cursor.lockState = _locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !_locked;
        }

        /// Esc 切換游標鎖定；未鎖定時左鍵點擊＝重新鎖定（不發 Trigger）。
        public void PollLockToggle()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                _locked = !_locked;
                Apply();
                return;
            }
            if (!_locked)
            {
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    _locked = true;
                    Apply();
                }
            }
        }

        /// 退出 play mode 或物件銷毀時釋放游標。
        public void Unlock()
        {
            _locked = false;
            Apply();
        }

        public Vector2 MoveAxis
        {
            get
            {
                var kb = Keyboard.current;
                if (kb == null) return Vector2.zero;
                float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                return new Vector2(x, y);
            }
        }

        public Vector2 LookDelta
        {
            get
            {
                if (!_locked) return Vector2.zero;
                var mouse = Mouse.current;
                if (mouse == null) return Vector2.zero;
                return mouse.delta.ReadValue() * LookSensitivity;
            }
        }

        public Ray GetHandRay(Hand hand)
        {
            var mouse = Mouse.current;
            if (hand == Hand.Right && mouse != null)
            {
                return _camera.ScreenPointToRay(mouse.position.ReadValue());
            }
            // 左手：視點左前方固定偏移的假想射線
            Vector3 origin = _camera.transform.position
                + _camera.transform.right * -0.25f
                + _camera.transform.forward * 0.3f
                + _camera.transform.up * -0.2f;
            return new Ray(origin, _camera.transform.forward);
        }

        public Vector3 GetHandPosition(Hand hand)
        {
            Ray ray = GetHandRay(hand);
            if (hand == Hand.Right && Physics.Raycast(ray, out var hit, 3f))
            {
                return hit.point;
            }
            return ray.GetPoint(HandReachDefault);
        }

        public bool GetTriggerDown(Hand hand)
        {
            var mouse = Mouse.current;
            return _locked && mouse != null && mouse.leftButton.isPressed;
        }

        public bool GetTriggerPressed(Hand hand)
        {
            var mouse = Mouse.current;
            return _locked && mouse != null && mouse.leftButton.wasPressedThisFrame;
        }

        public bool GetGripDown(Hand hand)
        {
            var mouse = Mouse.current;
            return _locked && mouse != null && mouse.rightButton.isPressed;
        }

        public bool GetGripPressed(Hand hand)
        {
            var mouse = Mouse.current;
            return _locked && mouse != null && mouse.rightButton.wasPressedThisFrame;
        }
    }
}