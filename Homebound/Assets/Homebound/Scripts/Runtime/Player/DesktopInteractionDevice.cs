using UnityEngine;
using UnityEngine.InputSystem;

namespace Homebound.Runtime.Player
{
    /// <summary>
    /// 桌面輸入：滑鼠射線＝右手、左鍵＝Trigger、右鍵＝Grip；WASD 移動、滑鼠位移轉頭。
    /// 左手暫時固定在視點左前方。
    /// 游標鎖定：鎖定時游標隱藏；按 Esc 解除，解除後左鍵點一下重新鎖定。
    /// </summary>
    public class DesktopInteractionDevice : IInteractionDevice
    {
        const float HandReachDefault = 0.7f; // 射線沒打到東西時，手的預設距離（公尺）
        const float HandRayLength = 3f;      // 右手射線最遠距離（公尺）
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

        /// <summary>Esc 切換游標鎖定；未鎖定時左鍵點一下＝重新鎖定（不算 Trigger）。</summary>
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

        /// <summary>離開 Play Mode 或物件銷毀時釋放游標。</summary>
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
            if (hand == Hand.Right && Physics.Raycast(ray, out var hit, HandRayLength))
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
