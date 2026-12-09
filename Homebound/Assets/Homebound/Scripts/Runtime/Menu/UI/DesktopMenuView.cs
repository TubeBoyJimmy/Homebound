using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Menu.UI
{
    /// <summary>
    /// 桌面的選單畫面：螢幕空間的畫布（CanvasScaler 跟著螢幕大小縮放，Expand：21:9、4:3 都不會切掉東西；介面大小 100／125／150%）。
    /// <list type="bullet">
    /// <item>滑鼠：移上去會亮、點了有反應（數值條可以點、可以拖；滾輪捲動；右鍵返回）。</item>
    /// <item>鍵盤：上下左右、Enter 確認、Esc 返回、Q／E 換分頁。手把：方向鍵／搖桿、A 確認、B 返回、LB／RB 換分頁。</item>
    /// <item>打開、關上淡入淡出 0.2 秒（不受暫停影響的時間）。</item>
    /// </list>
    /// 不用 EventSystem：自己判斷滑鼠在哪一個區塊上，不會和 VR、其他畫面的輸入模組打架。
    /// </summary>
    public sealed class DesktopMenuView : MonoBehaviour, IMenuView
    {
        const float ReferenceWidth = 1920f;
        const float ReferenceHeight = 1080f;
        const float FadeSeconds = 0.2f;

        MenuController _controller;
        MenuViewStyle _style;
        Canvas _canvas;
        CanvasScaler _scaler;
        CanvasGroup _group;
        RectTransform _frame;
        MenuRenderer _renderer;
        readonly MenuInputReader _input = new MenuInputReader();
        readonly List<MenuCommand> _commands = new List<MenuCommand>();
        bool _shown;
        float _alpha;
        int _shownFrame = -1;
        HitTarget _pressed;
        int _dragging = -1;

        public MenuController Controller => _controller;
        public bool IsShown => _shown;
        public Canvas Canvas => _canvas;

        public static DesktopMenuView Create(MenuController controller, MenuViewStyle style)
        {
            var go = new GameObject(style == MenuViewStyle.Title ? "標題選單" : "暫停選單", typeof(RectTransform));
            var view = go.AddComponent<DesktopMenuView>();
            view.Build(controller, style);
            return view;
        }

        void Build(MenuController controller, MenuViewStyle style)
        {
            _controller = controller;
            _style = style;
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500;
            _scaler = gameObject.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            ApplyUiScale();
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            if (style == MenuViewStyle.Pause)
                MenuStyle.Stretch(MenuStyle.Image(transform, "暗幕", MenuStyle.Scrim).rectTransform);
            _frame = MenuStyle.Stretch(MenuStyle.Rect(transform, "排版"));
            _renderer = new MenuRenderer(controller, _frame, false, style);
            _canvas.enabled = false;
            GameSettings.Changed += OnSettingsChanged;
        }

        void OnDestroy()
        {
            GameSettings.Changed -= OnSettingsChanged;
        }

        void OnSettingsChanged(SettingsCategory category)
        {
            if (category == SettingsCategory.Display) ApplyUiScale();
            if (category == SettingsCategory.Language || category == SettingsCategory.Display) _renderer.MarkDirty();
        }

        /// <summary>介面大小：參考解析度除以倍率（150% 時畫布的單位變大，字和按鈕跟著變大，排版照畫布的大小重排）。</summary>
        void ApplyUiScale()
        {
            float scale = Mathf.Max(0.5f, GameSettings.Current.UiScale);
            _scaler.referenceResolution = new Vector2(ReferenceWidth / scale, ReferenceHeight / scale);
        }

        public void Show()
        {
            if (_shown) return;
            _shown = true;
            _shownFrame = Time.frameCount;
            _canvas.enabled = true;
            _pressed = null;
            _dragging = -1;
            _renderer.MarkDirty();
            // 從遊戲打開時，游標一定放開（DesktopInput 按 Esc 時已經放開了；這裡是保險）
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Hide()
        {
            _shown = false;
        }

        public void Close()
        {
            if (this != null) Destroy(gameObject);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _alpha = Mathf.MoveTowards(_alpha, _shown ? 1f : 0f, dt / FadeSeconds);
            _group.alpha = _alpha * _alpha * (3f - 2f * _alpha);
            if (!_shown && _alpha <= 0f)
            {
                _canvas.enabled = false;
                return;
            }
            if (_shown && Time.frameCount != _shownFrame && !GamePause.ChangedThisFrame) HandleInput();
            if (this == null || _controller == null) return;
            _controller.Tick();
            _renderer.Refresh(_input.UsingGamepad, dt);
        }

        void HandleInput()
        {
            _commands.Clear();
            _input.Poll(_commands, out MenuPointer pointer);
            foreach (MenuCommand command in _commands)
            {
                if (!_shown) break; // 這一幀已經關掉了（例如「回到遊戲」）：後面的按鍵不給選單
                _controller.Execute(command);
            }
            if (!_shown || !pointer.Available) return;

            Vector2 point = pointer.Position;
            HitTarget hit = _renderer.HitAt(rect => RectTransformUtility.RectangleContainsScreenPoint(rect, point, null));
            if (pointer.Moved && hit != null && _dragging < 0) Hover(hit);
            if (pointer.Down)
            {
                _pressed = hit;
                if (hit != null && hit.Kind == HitKind.Track)
                {
                    _dragging = hit.Index;
                    DragTo(point);
                }
            }
            else if (pointer.Held && _dragging >= 0) DragTo(point);
            if (pointer.Up)
            {
                if (_dragging < 0 && hit != null && _pressed != null && SameTarget(hit, _pressed)) Click(hit);
                _dragging = -1;
                _pressed = null;
            }
            if (pointer.Scroll != 0f) _renderer.ScrollBy(-pointer.Scroll);
        }

        static bool SameTarget(HitTarget a, HitTarget b) => a.Kind == b.Kind && a.Index == b.Index;

        void Hover(HitTarget hit)
        {
            switch (hit.Kind)
            {
                case HitKind.Row:
                case HitKind.Decrease:
                case HitKind.Increase:
                case HitKind.Track:
                    _controller.SetFocus(hit.Index);
                    break;
                case HitKind.DialogButton:
                    _controller.FocusDialogButton(hit.Index);
                    break;
            }
        }

        void Click(HitTarget hit)
        {
            switch (hit.Kind)
            {
                case HitKind.Row:
                {
                    MenuScreen screen = _controller.Current;
                    MenuItem item = screen != null && hit.Index < screen.Items.Count ? screen.Items[hit.Index] : null;
                    if (item == null) return;
                    if (item.Kind == MenuItemKind.Info) _controller.SetFocus(hit.Index);
                    else _controller.Activate(hit.Index);
                    break;
                }
                case HitKind.Decrease:
                    _controller.Adjust(hit.Index, -1);
                    break;
                case HitKind.Increase:
                    _controller.Adjust(hit.Index, 1);
                    break;
                case HitKind.Tab:
                    _controller.SelectTab(hit.Index);
                    break;
                case HitKind.Back:
                    _controller.GoBack();
                    break;
                case HitKind.DialogButton:
                    _controller.ActivateDialogButton(hit.Index);
                    break;
                case HitKind.ScrollUp:
                    _renderer.ScrollBy(-3f);
                    break;
                case HitKind.ScrollDown:
                    _renderer.ScrollBy(3f);
                    break;
            }
        }

        void DragTo(Vector2 point)
        {
            RectTransform track = _renderer.TrackOf(_dragging);
            if (track == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(track, point, null, out Vector2 local)) return;
            Rect r = track.rect;
            _controller.SetSliderFraction(_dragging, r.width > 0f ? (local.x - r.xMin) / r.width : 0f);
        }

        public List<string> VisibleTexts() => _canvas.enabled ? _renderer.VisibleTexts() : new List<string>();

        public string FocusedText => _renderer.FocusedText;
    }
}
