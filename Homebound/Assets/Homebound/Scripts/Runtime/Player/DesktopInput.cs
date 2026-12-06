using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Homebound.Interaction;
using Homebound.Runtime.Dialogue;

namespace Homebound.Runtime.Player
{
    /// <summary>
    /// 桌面輸入：讀鍵盤和滑鼠，產生移動、轉頭和意圖。
    /// 「讀按鍵」在這裡；「依準心和按鍵決定意圖」在 DesktopIntentMapper，可以單獨測試。
    /// 游標不會在開機時自動鎖定：在遊戲畫面點一下才鎖，按 Esc 或切換視窗就解除。
    /// 對話進行中：不能走動（可以轉頭）；E、空白鍵或 Enter 繼續，數字鍵送出「選擇」意圖；其他動作暫停，
    /// 所以對話中按 E 不會抓東西或遞東西。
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

        /// <summary>對話框（由 GameRoot 指定）。對話進行中時，按鍵交給它。</summary>
        public DialogueView Dialogue { get; set; }

        /// <summary>對話進行中：不能走動，E 鍵用來繼續、數字鍵用來選擇，其他動作暫停。</summary>
        public bool InDialogue => Dialogue != null && Dialogue.IsActive;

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
                if (kb == null || InDialogue) return Vector2.zero;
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

            if (InDialogue)
            {
                HandleDialogueKeys();
                return;
            }

            DesktopKeys keys = ReadKeys();
            if (!keys.Any) return;
            _intents.Clear();
            DesktopIntentMapper.Map(keys, _aimed, _router, _intents);
            foreach (Intent intent in _intents) _router.Submit(intent);
        }

        void HandleDialogueKeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
                Dialogue.Continue();
            int choice = PressedDigit(kb);
            if (choice >= 0) _router.Submit(Intent.Choose(Dialogue, choice));
        }

        /// <summary>這一幀按下的數字鍵（1–9 → 0–8）；沒有時回傳 -1。</summary>
        static int PressedDigit(Keyboard kb)
        {
            KeyControl[] digits = { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key };
            KeyControl[] numpad = { kb.numpad1Key, kb.numpad2Key, kb.numpad3Key, kb.numpad4Key, kb.numpad5Key, kb.numpad6Key, kb.numpad7Key, kb.numpad8Key, kb.numpad9Key };
            for (int i = 0; i < digits.Length; i++)
                if (digits[i].wasPressedThisFrame || numpad[i].wasPressedThisFrame) return i;
            return -1;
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
                // 對話中，畫面下方是對話框，提示改放在畫面中間
                float y = InDialogue ? cy - 15f : screen.y - 60f;
                GUI.Label(new Rect(cx - 300f, y, 600f, 30f), "點一下遊戲畫面開始操作（Esc 解除）", _promptStyle);
                return;
            }

            if (InDialogue) return; // 對話框自己會顯示按鍵提示
            GUI.Label(new Rect(cx - 10f, cy - 12f, 20f, 24f), "+", _promptStyle);
            string prompt = _router == null ? string.Empty : DesktopIntentMapper.PromptFor(_aimed, _router);
            if (prompt.Length > 0) GUI.Label(new Rect(cx - 300f, cy + 20f, 600f, 30f), prompt, _promptStyle);
        }
    }
}
