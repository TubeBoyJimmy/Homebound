using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Homebound.Interaction;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Player
{
    /// <summary>
    /// 桌面輸入：讀鍵盤和滑鼠，產生移動、轉頭和意圖。
    /// 「讀按鍵」在這裡；「依準心和按鍵決定意圖」在 DesktopIntentMapper，可以單獨測試。
    /// 游標不會在開機時自動鎖定：在遊戲畫面點一下才鎖，按 Esc 或切換視窗就解除。
    /// Esc 同時打開暫停選單（2026-12-09）；暫停選單開著時這裡什麼都不讀（<see cref="GamePause.BlocksGameplayInput"/>），關上時游標照原本的樣子鎖回去。
    /// 轉頭的靈敏度、反轉 Y 軸照遊戲設定（<see cref="GameSettings"/>；預設和原本一樣）。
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
        bool _lockedThisFrame;
        bool _grabbedByHolding;
        bool _relockAfterPause;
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
                if (kb == null || InDialogue || GamePause.BlocksGameplayInput) return Vector2.zero;
                float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                return new Vector2(x, y);
            }
        }

        public Vector2 Look
        {
            get
            {
                if (!_locked || DrivingFixedMechanism || GamePause.BlocksGameplayInput) return Vector2.zero;
                // 設定的靈敏度、反轉 Y 軸只作用在轉頭（拖吧台的機構照原本的比例）
                GameSettings settings = GameSettings.Current;
                Vector2 look = PointerDelta * settings.MouseSensitivityScale;
                if (settings.invertY) look.y = -look.y;
                return look;
            }
        }

        /// <summary>滑鼠這一幀的移動量（和轉頭同一個比例，單位是度）。游標沒鎖定時是 0。</summary>
        Vector2 PointerDelta
        {
            get
            {
                if (!_locked) return Vector2.zero;
                Mouse mouse = Mouse.current;
                return mouse == null ? Vector2.zero : mouse.delta.ReadValue() * LookSensitivity;
            }
        }

        /// <summary>正握著固定的機構（撥桿、拉霸、刻度盤）：滑鼠拿去拖它，鏡頭不轉（M5 第五批）。</summary>
        public bool DrivingFixedMechanism =>
            _router != null && _router.HeldIn(DesktopIntentMapper.Hand) is IHandDriven driven && driven.LocksLook;

        void Update()
        {
            if (GamePause.BlocksGameplayInput)
            {
                _aimed = null;
                return;
            }
            if (_relockAfterPause)
            {
                _relockAfterPause = false;
                if (Application.isFocused) SetLocked(true);
            }
            UpdateCursorLock();
            _aimed = DesktopAim.FindTarget(_camera);
            if (!_locked || _router == null) return;

            if (InDialogue)
            {
                HandleDialogueKeys();
                return;
            }

            DesktopKeys keys = ReadKeys();
            if (keys.Any)
            {
                _intents.Clear();
                DesktopIntentMapper.Map(keys, _aimed, _router, _intents);
                foreach (Intent intent in _intents) _router.Submit(intent);
            }
            HandleUse();
        }

        /// <summary>
        /// 滑鼠左鍵（M5 第五批）：對準固定的機構按住＝握住、放開＝放手；握著的東西（機構或工具）每一幀收到滑鼠的移動量。
        /// 「點一下鎖定游標」的那一下不算。
        /// </summary>
        void HandleUse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            bool down = !_lockedThisFrame && mouse.leftButton.wasPressedThisFrame;
            bool up = mouse.leftButton.wasReleasedThisFrame;
            bool held = !_lockedThisFrame && mouse.leftButton.isPressed;
            if (down)
            {
                Intent? grab = DesktopIntentMapper.ResolveUseDown(_aimed, _router);
                if (grab.HasValue && _router.Submit(grab.Value).Accepted) _grabbedByHolding = true;
            }
            if (_router.HeldIn(DesktopIntentMapper.Hand) is IHandDriven driven && !(driven is Object destroyed && destroyed == null))
            {
                Ray ray = _camera != null ? new Ray(_camera.transform.position, _camera.transform.forward) : default;
                bool hit = Physics.Raycast(ray, out RaycastHit info, DesktopAim.Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                driven.DriveByPointer(new PointerDrive
                {
                    Delta = PointerDelta,
                    Scroll = mouse.scroll.ReadValue().y / 120f,
                    Use = held,
                    UseDown = down,
                    UseUp = up,
                    Aimed = _aimed,
                    AimRay = ray,
                    HasAimPoint = hit,
                    AimPoint = hit ? info.point : Vector3.zero,
                    DeltaTime = Time.deltaTime,
                });
            }
            if (up)
            {
                Intent? release = DesktopIntentMapper.ResolveUseUp(_router, _grabbedByHolding);
                _grabbedByHolding = false;
                if (release.HasValue) _router.Submit(release.Value);
            }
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
            _lockedThisFrame = false;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                // Esc：解除游標鎖定並打開暫停選單（打不開時，例如換地點中，就只解除鎖定，和以前一樣）
                bool wasLocked = _locked;
                if (_locked) SetLocked(false);
                if (GamePause.Request()) _relockAfterPause = wasLocked;
                return;
            }
            if (!_locked && Application.isFocused && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                SetLocked(true);
                _lockedThisFrame = true;
            }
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
            if (GamePause.BlocksGameplayInput) return; // 暫停選單開著：準心和提示不畫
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
                GUI.Label(new Rect(cx - 300f, y, 600f, 30f), "點一下遊戲畫面開始操作（Esc 選單）", _promptStyle);
                return;
            }

            if (InDialogue) return; // 對話框自己會顯示按鍵提示
            GUI.Label(new Rect(cx - 10f, cy - 12f, 20f, 24f), "+", _promptStyle);
            string prompt = _router == null ? string.Empty : DesktopIntentMapper.PromptFor(_aimed, _router);
            if (prompt.Length > 0) GUI.Label(new Rect(cx - 300f, cy + 20f, 600f, 30f), prompt, _promptStyle);
        }
    }
}
