using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Homebound.Runtime.Menu
{
    /// <summary>這一幀滑鼠的狀態（螢幕座標，左下角是原點）。</summary>
    public struct MenuPointer
    {
        public bool Available;
        public Vector2 Position;
        /// <summary>這一幀滑鼠有動（滑鼠移過去才改焦點，不會跟鍵盤搶）。</summary>
        public bool Moved;
        public bool Down;
        public bool Up;
        public bool Held;
        /// <summary>滾輪：往上是正、往下是負（一格 ±1）。</summary>
        public float Scroll;
    }

    /// <summary>
    /// 選單的輸入：鍵盤、手把用 Input System 現成的 UI 動作（專案的 InputSystem_Actions 的 UI：Navigate、Submit、Cancel、
    /// Point、Click、RightClick、ScrollWheel），加上幾個沒有現成動作的鍵（換分頁：Q／E、PageUp／PageDown、Tab、手把 LB／RB；
    /// 空白鍵也算確認、Backspace 也算返回）。方向鍵按住會連續移動（不受暫停影響的時間）。
    /// <para>測試可以用 <see cref="Inject"/> 塞操作，下一次 <see cref="Poll"/> 會照順序吐出來（和真的按鍵走同一條路）。</para>
    /// </summary>
    public sealed class MenuInputReader
    {
        public const float RepeatDelay = 0.38f;
        public const float RepeatInterval = 0.075f;

        static readonly Queue<MenuCommand> s_injected = new Queue<MenuCommand>();

        /// <summary>【自動測試】塞一個操作（下一次讀輸入時吐出來）。</summary>
        public static void Inject(MenuCommand command) => s_injected.Enqueue(command);

        public static void ClearInjected() => s_injected.Clear();

        InputAction _navigate;
        InputAction _submit;
        InputAction _cancel;
        InputAction _point;
        InputAction _click;
        InputAction _rightClick;
        InputAction _scroll;
        bool _bound;
        MenuCommand? _held;
        float _nextRepeat;
        Vector2 _lastPoint;
        bool _hasLastPoint;

        /// <summary>最近用的是手把（畫面的按鍵提示跟著換）。</summary>
        public bool UsingGamepad { get; private set; }

        void Bind()
        {
            _bound = true;
            InputActionAsset asset = InputSystem.actions;
            InputActionMap ui = asset != null ? asset.FindActionMap("UI") : null;
            if (ui == null) return;
            _navigate = ui.FindAction("Navigate");
            _submit = ui.FindAction("Submit");
            _cancel = ui.FindAction("Cancel");
            _point = ui.FindAction("Point");
            _click = ui.FindAction("Click");
            _rightClick = ui.FindAction("RightClick");
            _scroll = ui.FindAction("ScrollWheel");
            if (!ui.enabled) ui.Enable();
        }

        /// <summary>讀這一幀的操作（照順序放進 commands）和滑鼠的狀態。</summary>
        public void Poll(List<MenuCommand> commands, out MenuPointer pointer)
        {
            if (!_bound) Bind();
            pointer = default;
            while (s_injected.Count > 0) commands.Add(s_injected.Dequeue());

            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            Mouse mouse = Mouse.current;

            // ---- 方向（按住連續移動）----
            Vector2 nav = _navigate != null ? _navigate.ReadValue<Vector2>() : FallbackNavigate(kb, pad);
            MenuCommand? direction = null;
            if (nav.sqrMagnitude > 0.25f)
            {
                if (Mathf.Abs(nav.y) >= Mathf.Abs(nav.x)) direction = nav.y > 0f ? MenuCommand.Up : MenuCommand.Down;
                else direction = nav.x > 0f ? MenuCommand.Right : MenuCommand.Left;
            }
            float now = Time.unscaledTime;
            if (direction != _held)
            {
                _held = direction;
                if (direction.HasValue)
                {
                    commands.Add(direction.Value);
                    _nextRepeat = now + RepeatDelay;
                }
            }
            else if (direction.HasValue && now >= _nextRepeat)
            {
                commands.Add(direction.Value);
                _nextRepeat = now + RepeatInterval;
            }

            // ---- 確認、返回 ----
            bool submit = _submit != null ? _submit.WasPressedThisFrame() : kb != null && kb.enterKey.wasPressedThisFrame || pad != null && pad.buttonSouth.wasPressedThisFrame;
            if (!submit && kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) submit = true;
            if (submit) commands.Add(MenuCommand.Confirm);
            bool cancel = _cancel != null ? _cancel.WasPressedThisFrame() : kb != null && kb.escapeKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame;
            if (!cancel && kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) cancel = true;
            if (!cancel && (_rightClick != null ? _rightClick.WasPressedThisFrame() : mouse != null && mouse.rightButton.wasPressedThisFrame)) cancel = true;
            if (cancel) commands.Add(MenuCommand.Back);

            // ---- 換分頁 ----
            if (kb != null)
            {
                bool shift = kb.shiftKey.isPressed;
                if (kb.qKey.wasPressedThisFrame || kb.pageUpKey.wasPressedThisFrame || (kb.tabKey.wasPressedThisFrame && shift)) commands.Add(MenuCommand.PrevTab);
                if (kb.eKey.wasPressedThisFrame || kb.pageDownKey.wasPressedThisFrame || (kb.tabKey.wasPressedThisFrame && !shift)) commands.Add(MenuCommand.NextTab);
            }
            if (pad != null)
            {
                if (pad.leftShoulder.wasPressedThisFrame) commands.Add(MenuCommand.PrevTab);
                if (pad.rightShoulder.wasPressedThisFrame) commands.Add(MenuCommand.NextTab);
            }

            // ---- 滑鼠 ----
            if (_point != null || mouse != null)
            {
                Vector2 position = _point != null ? _point.ReadValue<Vector2>() : mouse.position.ReadValue();
                pointer.Available = mouse != null;
                pointer.Position = position;
                pointer.Moved = _hasLastPoint && (position - _lastPoint).sqrMagnitude > 0.25f;
                _lastPoint = position;
                _hasLastPoint = true;
                pointer.Down = _click != null ? _click.WasPressedThisFrame() : mouse != null && mouse.leftButton.wasPressedThisFrame;
                pointer.Up = _click != null ? _click.WasReleasedThisFrame() : mouse != null && mouse.leftButton.wasReleasedThisFrame;
                pointer.Held = _click != null ? _click.IsPressed() : mouse != null && mouse.leftButton.isPressed;
                float scroll = _scroll != null ? _scroll.ReadValue<Vector2>().y : mouse != null ? mouse.scroll.ReadValue().y : 0f;
                pointer.Scroll = scroll > 0.01f ? 1f : scroll < -0.01f ? -1f : 0f;
            }

            // ---- 最近用的是手把還是鍵盤滑鼠（按鍵提示）----
            if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.dpad.ReadValue().sqrMagnitude > 0.25f
                || pad.leftStick.ReadValue().sqrMagnitude > 0.25f || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame))
                UsingGamepad = true;
            else if ((kb != null && kb.anyKey.wasPressedThisFrame) || pointer.Moved || pointer.Down)
                UsingGamepad = false;
        }

        static Vector2 FallbackNavigate(Keyboard kb, Gamepad pad)
        {
            Vector2 v = Vector2.zero;
            if (kb != null)
            {
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) v.y += 1f;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) v.y -= 1f;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) v.x += 1f;
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) v.x -= 1f;
            }
            if (pad != null)
            {
                Vector2 dpad = pad.dpad.ReadValue();
                Vector2 stick = pad.leftStick.ReadValue();
                v += dpad.sqrMagnitude > stick.sqrMagnitude ? dpad : stick;
            }
            return v;
        }
    }
}
