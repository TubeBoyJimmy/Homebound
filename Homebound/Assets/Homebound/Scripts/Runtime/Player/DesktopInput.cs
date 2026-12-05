using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Homebound.Interaction;

namespace Homebound.Runtime.Player
{
    /// <summary>
    /// 桌面輸入：讀鍵盤和滑鼠，產生移動、轉頭和意圖。
    /// 「讀按鍵」在這裡；「依準心和按鍵決定意圖」在 DesktopIntentMapper，可以單獨測試。
    /// 游標不會在開機時自動鎖定：在遊戲畫面點一下才鎖，按 Esc 或切換視窗就解除。
    /// </summary>
    public class DesktopInput : MonoBehaviour, IPlayerMotionInput
    {
        const float LookSensitivity = 0.12f;

        readonly List<Intent> _intents = new List<Intent>();
        Camera _camera;
        InteractionRouter _router;
        IInteractable _aimed;
        bool _locked;
        GUIStyle _promptStyle;

        public IInteractable Aimed => _aimed;
        public bool IsCursorLocked => _locked;

        public void Init(Camera playerCamera, InteractionRouter router)
        {
            _camera = playerCamera;
            _router = router;
            SetLocked(false);
        }

        public Vector2 Move
        {
            get
            {
                Keyboard kb = Keyboard.current;
                if (kb == null) return Vector2.zero;
                float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                return new Vector2(x, y);
            }
        }

        public Vector2 Look
        {
            get
            {
                if (!_locked) return Vector2.zero;
                Mouse mouse = Mouse.current;
                return mouse == null ? Vector2.zero : mouse.delta.ReadValue() * LookSensitivity;
            }
        }

        void Update()
        {
            UpdateCursorLock();
            _aimed = DesktopAim.FindTarget(_camera);
            if (!_locked || _router == null) return;

            DesktopKeys keys = ReadKeys();
            if (!keys.Any) return;
            _intents.Clear();
            DesktopIntentMapper.Map(keys, _aimed, _router, _intents);
            foreach (Intent intent in _intents) _router.Submit(intent);
        }

        static DesktopKeys ReadKeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return default;
            return new DesktopKeys
            {
                Primary = kb.eKey.wasPressedThisFrame,
                Release = kb.fKey.wasPressedThisFrame,
                Wave = kb.qKey.wasPressedThisFrame,
            };
        }

        void UpdateCursorLock()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (_locked && kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                SetLocked(false);
                return;
            }
            if (!_locked && Application.isFocused && mouse != null && mouse.leftButton.wasPressedThisFrame)
                SetLocked(true);
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _locked) SetLocked(false);
        }

        void SetLocked(bool locked)
        {
            _locked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void OnDisable()
        {
            if (_locked) SetLocked(false);
        }

        void OnGUI()
        {
            if (_promptStyle == null)
            {
                _promptStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 18,
                };
                _promptStyle.normal.textColor = Color.white;
            }

            Vector2 screen = UiScale.Apply();
            float cx = screen.x / 2f;
            float cy = screen.y / 2f;
            if (!_locked)
            {
                GUI.Label(new Rect(cx - 300f, screen.y - 60f, 600f, 30f), "點一下遊戲畫面開始操作（Esc 解除）", _promptStyle);
                return;
            }

            GUI.Label(new Rect(cx - 10f, cy - 12f, 20f, 24f), "+", _promptStyle);
            string prompt = _router == null ? string.Empty : DesktopIntentMapper.PromptFor(_aimed, _router);
            if (prompt.Length > 0) GUI.Label(new Rect(cx - 300f, cy + 20f, 600f, 30f), prompt, _promptStyle);
        }
    }
}
