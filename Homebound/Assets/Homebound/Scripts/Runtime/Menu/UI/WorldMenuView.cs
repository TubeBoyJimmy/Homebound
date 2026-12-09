using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Homebound.Runtime.Menu.UI
{
    /// <summary>
    /// VR 的選單面板（世界空間的畫布，和桌面同一套排版、同一份資料）：沿用 VR 選單「手把指＋扳機」的做法。
    /// 指到的那一行會亮；扳機：按鈕執行、開關切換、選項和數值指著左半邊減、右半邊加；面板右邊有往上、往下捲的按鈕。
    /// 面板永遠畫在最上層（不會被場景擋住），排在 VR 選單（100）之後、手（200）之前。
    /// </summary>
    public sealed class WorldMenuView : MonoBehaviour, IWorldMenuView
    {
        /// <summary>面板的大小（畫布單位）和每個單位幾公尺：1100 × 800 → 0.66 × 0.48 公尺。</summary>
        public const float Width = 1100f;
        public const float Height = 800f;
        public const float MetersPerUnit = 0.0006f;
        public const int SortingOrder = 110;
        const float MaxDistance = 4f;

        MenuController _controller;
        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _rect;
        RectTransform _frame;
        MenuRenderer _renderer;
        bool _shown;
        float _alpha;

        public MenuController Controller => _controller;
        public bool IsShown => _shown;

        public static WorldMenuView Create(MenuController controller, Transform parent)
        {
            var go = new GameObject("VR 選單面板（設定・暫停）", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<WorldMenuView>();
            view.Build(controller);
            return view;
        }

        void Build(MenuController controller)
        {
            _controller = controller;
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 4f; // 文字用比較高的解析度產生，頭盔裡比較清楚
            _rect = (RectTransform)transform;
            _rect.sizeDelta = new Vector2(Width, Height);
            _rect.localScale = Vector3.one * MetersPerUnit;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _frame = MenuStyle.Stretch(MenuStyle.Rect(transform, "排版"));
            _renderer = new MenuRenderer(controller, _frame, true, MenuViewStyle.Pause);
            _canvas.enabled = false;
        }

        public void Show()
        {
            _shown = true;
            _canvas.enabled = true;
            _renderer.MarkDirty();
            Refresh(0f);
        }

        public void Hide()
        {
            _shown = false;
        }

        public void Close()
        {
            if (this != null) Destroy(gameObject);
        }

        public void PlaceInFront(Transform head, float distance, float below)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            forward.Normalize();
            transform.position = head.position + forward * distance + Vector3.down * below;
            Vector3 away = transform.position - head.position;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        void Update()
        {
            Refresh(Time.unscaledDeltaTime);
        }

        void Refresh(float dt)
        {
            _alpha = Mathf.MoveTowards(_alpha, _shown ? 1f : 0f, dt / 0.15f);
            _group.alpha = _alpha;
            if (!_shown && _alpha <= 0f)
            {
                _canvas.enabled = false;
                return;
            }
            _controller.Tick();
            _renderer.Refresh(false, dt);
        }

        bool PlanePoint(Ray ray, out Vector3 point, out float distance)
        {
            point = default;
            distance = 0f;
            var plane = new Plane(_rect.forward, _rect.position);
            if (!_shown || !plane.Raycast(ray, out distance) || distance > MaxDistance) return false;
            point = ray.GetPoint(distance);
            return true;
        }

        static bool Contains(RectTransform rect, Vector3 world)
        {
            Vector3 local = rect.InverseTransformPoint(world);
            return rect.rect.Contains(new Vector2(local.x, local.y));
        }

        HitTarget HitAt(Ray ray)
        {
            if (!PlanePoint(ray, out Vector3 point, out _)) return null;
            return _renderer.HitAt(rect => Contains(rect, point));
        }

        public int Hover(Ray ray)
        {
            HitTarget hit = HitAt(ray);
            if (hit == null) return -1;
            switch (hit.Kind)
            {
                case HitKind.Row:
                case HitKind.Decrease:
                case HitKind.Increase:
                    _controller.SetFocus(hit.Index);
                    return hit.Index;
                case HitKind.DialogButton:
                    _controller.FocusDialogButton(hit.Index);
                    return hit.Index;
                default:
                    return -1;
            }
        }

        public bool Trigger(Ray ray)
        {
            if (!PlanePoint(ray, out Vector3 point, out _)) return false;
            HitTarget hit = _renderer.HitAt(rect => Contains(rect, point));
            if (hit == null) return Contains(_rect, point); // 按在面板的空白處：用掉這次扳機，不做事
            switch (hit.Kind)
            {
                case HitKind.Row:
                {
                    MenuScreen screen = _controller.Current;
                    MenuItem item = screen != null && hit.Index < screen.Items.Count ? screen.Items[hit.Index] : null;
                    if (item == null) break;
                    if (item.Kind == MenuItemKind.Info || item.Kind == MenuItemKind.Slider) _controller.SetFocus(hit.Index);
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
            return true;
        }

        /// <summary>射線打到面板平面的距離（和 VR 選單一樣：打到平面就算，指向的線才一直畫得出來）。</summary>
        public float? DistanceAlong(Ray ray)
        {
            return PlanePoint(ray, out _, out float distance) ? distance : (float?)null;
        }

        static Vector3? Center(RectTransform rect) => rect != null ? rect.TransformPoint(rect.rect.center) : (Vector3?)null;

        public Vector3? ItemCenter(string itemId)
        {
            MenuScreen screen = _controller.Current;
            if (screen == null) return null;
            _renderer.Refresh(false, 0f);
            _renderer.ScrollIntoView(screen.IndexOf(itemId));
            return Center(_renderer.RowRect(itemId));
        }

        public Vector3? AdjustCenter(string itemId, int direction)
        {
            MenuScreen screen = _controller.Current;
            if (screen == null) return null;
            int index = screen.IndexOf(itemId);
            _renderer.Refresh(false, 0f);
            _renderer.ScrollIntoView(index);
            return Center(_renderer.HitRect(direction < 0 ? HitKind.Decrease : HitKind.Increase, index));
        }

        public Vector3? TabCenter(string tabId)
        {
            MenuScreen screen = _controller.Current;
            if (screen == null || screen.Tabs == null) return null;
            _renderer.Refresh(false, 0f);
            return Center(_renderer.HitRect(HitKind.Tab, screen.Tabs.FindIndex(t => t.Id == tabId)));
        }

        public Vector3? BackCenter()
        {
            _renderer.Refresh(false, 0f);
            return Center(_renderer.HitRect(HitKind.Back, 0));
        }

        public List<string> VisibleTexts() => _canvas.enabled ? _renderer.VisibleTexts() : new List<string>();

        public string FocusedText => _renderer.FocusedText;
    }

    /// <summary>參觀模式畫面角落的小字：「參觀模式」＋「Esc：選單」（字串表，跟著語言換）。</summary>
    sealed class TourBadge : MonoBehaviour
    {
        Text _title;
        Text _hint;
        RectTransform _pill;
        float _next;

        public static GameObject Create()
        {
            var go = new GameObject("參觀模式的小字", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            var badge = go.AddComponent<TourBadge>();
            badge._pill = MenuStyle.Place(MenuStyle.Rect(go.transform, "底"), 40f, 30f, 300f, 46f);
            MenuStyle.Stretch(MenuStyle.Image(badge._pill, "底色", new Color(0.02f, 0.025f, 0.04f, 0.62f), MenuStyle.RoundedSmall, true).rectTransform);
            MenuStyle.Place(MenuStyle.Image(badge._pill, "點", MenuStyle.Amber, MenuStyle.Pill, true).rectTransform, 16f, 18f, 10f, 10f);
            badge._title = MenuStyle.Text(badge._pill, "參觀模式", 21, MenuStyle.AmberText);
            MenuStyle.Place(badge._title.rectTransform, 36f, 0f, 150f, 46f);
            badge._hint = MenuStyle.Text(badge._pill, "提示", 17, MenuStyle.InkDim);
            MenuStyle.Place(badge._hint.rectTransform, 140f, 0f, 160f, 46f);
            badge.Refresh();
            return go;
        }

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            Refresh();
        }

        void Refresh()
        {
            MenuStyle.Set(_title, MenuStrings.Get("tour.badge"));
            MenuStyle.Set(_hint, MenuStrings.Get("tour.badge.hint"));
            float titleWidth = Mathf.Ceil(_title.preferredWidth);
            float hintWidth = Mathf.Ceil(_hint.preferredWidth);
            MenuStyle.Place(_title.rectTransform, 36f, 0f, titleWidth + 4f, 46f);
            MenuStyle.Place(_hint.rectTransform, 36f + titleWidth + 18f, 0f, hintWidth + 4f, 46f);
            _pill.sizeDelta = new Vector2(36f + titleWidth + 18f + hintWidth + 22f, 46f);
        }
    }

    /// <summary>UI 組件載入時把畫面的工廠登記到 <see cref="MenuViews"/>（Runtime 不引用 uGUI；和 VR 組件登記 VR 玩家同一個做法）。</summary>
    public static class MenuUiBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Register()
        {
            MenuViews.CreateDesktop = (controller, style) => DesktopMenuView.Create(controller, style);
            MenuViews.CreateWorld = (controller, parent) => WorldMenuView.Create(controller, parent);
            MenuViews.CreateTourBadge = TourBadge.Create;
        }
    }
}
