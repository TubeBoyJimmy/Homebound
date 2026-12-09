using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Homebound.Runtime.Menu.UI
{
    /// <summary>畫面上可以點、可以指的地方。</summary>
    enum HitKind
    {
        Row,
        Decrease,
        Increase,
        Track,
        Tab,
        Back,
        DialogButton,
        ScrollUp,
        ScrollDown,
    }

    sealed class HitTarget
    {
        public RectTransform Rect;
        public HitKind Kind;
        public int Index;
        /// <summary>在捲動的清單裡（要同時落在清單的可見範圍裡才算）。</summary>
        public bool InList;
    }

    /// <summary>
    /// 把 <see cref="MenuController"/> 的狀態排成 uGUI 的畫面（桌面和 VR 共用；VR 是世界空間的面板）。
    /// 結構變了（換畫面、換分頁、對話框）才重新排；每一幀只更新文字、數值、焦點和動畫。
    /// 排版跟著畫布的大小（介面大小 100／125／150%、21:9、4:3 都不跑版、不切掉）。
    /// </summary>
    sealed class MenuRenderer
    {
        sealed class RowView
        {
            public MenuItem Item;
            public int Index;
            public RectTransform Root;
            public Image Glow;
            public Image Accent;
            public Text Label;
            public Text Detail;
            public Text Value;
            public Text Note;
            public Text Check;
            public Text LeftArrow;
            public Text RightArrow;
            public RectTransform Track;
            public Image TrackFill;
            public Image SwitchBack;
            public RectTransform Knob;
            public float Focus;
            public float Top;
            public float Height;
            public float LabelBaseX;
            public float LabelWidth;
            public bool Main;
        }

        sealed class TabView
        {
            public Text Label;
            public Image Underline;
            public RectTransform Root;
        }

        sealed class ButtonView
        {
            public Image Back;
            public Text Label;
        }

        readonly MenuController _controller;
        readonly RectTransform _frame;
        readonly bool _world;
        readonly MenuViewStyle _style;
        readonly Material _material;

        RectTransform _screenRoot;
        CanvasGroup _screenGroup;
        RectTransform _dialogRoot;
        CanvasGroup _dialogGroup;
        RectTransform _hintRoot;
        RectTransform _listViewport;
        RectTransform _listContent;
        float _contentHeight;
        float _scroll;
        float _scrollTarget;
        int _lastFocus = -2;

        readonly List<RowView> _rows = new List<RowView>();
        readonly List<TabView> _tabs = new List<TabView>();
        readonly List<ButtonView> _dialogButtons = new List<ButtonView>();
        readonly List<HitTarget> _hits = new List<HitTarget>();
        readonly List<HitTarget> _dialogHits = new List<HitTarget>();
        readonly Dictionary<MenuScreen, float> _scrollMemory = new Dictionary<MenuScreen, float>();

        Text _title;
        Text _subtitle;
        Text _help;
        Text _footer;
        Text _backLabel;
        RectTransform _preview;
        Text _previewTag;
        Text _previewTitle;
        Text _previewBody;
        Image _previewDot;
        Text _dialogTitle;
        Text _dialogMessage;
        Text _worldHint;
        string _hintSignature;

        int _builtVersion = -1;
        MenuScreen _builtScreen;
        int _builtTab = -1;
        Vector2 _builtSize;
        bool _dirty;
        float _screenAnim = 1f;
        float _dialogAnim = 1f;

        public MenuRenderer(MenuController controller, RectTransform frame, bool world, MenuViewStyle style)
        {
            _controller = controller;
            _frame = frame;
            _world = world;
            _style = style;
            _material = world ? MenuStyle.OnTopMaterial : null;
        }

        /// <summary>下一次更新時整個重排（語言、介面大小改了）。</summary>
        public void MarkDirty() => _dirty = true;

        // ================= 每一幀 =================

        public void Refresh(bool gamepad, float dt)
        {
            Vector2 size = _frame.rect.size;
            MenuScreen screen = _controller.Current;
            bool structure = _builtVersion != _controller.StructureVersion || _builtScreen != screen || (screen != null && _builtTab != screen.TabIndex);
            if (structure || _dirty || (size - _builtSize).sqrMagnitude > 1f) Rebuild(size);
            if (screen == null) return;

            _screenAnim = Mathf.MoveTowards(_screenAnim, 1f, dt / 0.2f);
            _dialogAnim = Mathf.MoveTowards(_dialogAnim, 1f, dt / 0.16f);
            float ease = 1f - (1f - _screenAnim) * (1f - _screenAnim);
            if (_screenGroup != null)
            {
                _screenGroup.alpha = ease;
                _screenRoot.anchoredPosition = new Vector2((1f - ease) * 18f, 0f);
            }
            if (_dialogGroup != null)
            {
                float d = 1f - (1f - _dialogAnim) * (1f - _dialogAnim);
                _dialogGroup.alpha = d;
                _dialogRoot.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, d);
            }

            MenuStyle.Set(_title, screen.Title != null ? screen.Title() : string.Empty);
            MenuStyle.Set(_subtitle, screen.Subtitle != null ? screen.Subtitle() : string.Empty);
            MenuStyle.Set(_backLabel, "‹  " + MenuStrings.Get(_controller.Depth > 1 ? "common.back" : _style == MenuViewStyle.Pause ? "pause.resume" : "common.close"));
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool selected = screen.Tabs != null && i == screen.TabIndex;
                MenuStyle.Set(_tabs[i].Label, screen.Tabs != null && i < screen.Tabs.Count ? screen.Tabs[i].Label() : string.Empty);
                MenuStyle.Set(_tabs[i].Label, selected ? MenuStyle.Ink : MenuStyle.InkFaint);
                MenuStyle.Set(_tabs[i].Underline, selected ? MenuStyle.Amber : Color.clear);
            }

            bool dialogOpen = _controller.Dialog != null;
            foreach (RowView row in _rows) RefreshRow(row, screen, dialogOpen, dt);

            MenuItem focused = screen.FocusedItem;
            MenuStyle.Set(_help, focused != null ? focused.HelpText : string.Empty);
            MenuStyle.Set(_footer, screen.Footer != null ? screen.Footer() : string.Empty);
            RefreshPreview(screen, focused);
            RefreshDialog();
            UpdateScroll(screen, dt);
            RefreshHints(screen, gamepad);
        }

        void RefreshRow(RowView row, MenuScreen screen, bool dialogOpen, float dt)
        {
            MenuItem item = row.Item;
            bool focused = !dialogOpen && screen.Focus == row.Index;
            row.Focus = Mathf.MoveTowards(row.Focus, focused ? 1f : 0f, dt / 0.12f);
            float f = row.Focus * row.Focus * (3f - 2f * row.Focus);
            bool enabled = item.IsEnabled;

            if (item.Kind == MenuItemKind.Header)
            {
                MenuStyle.Set(row.Label, item.LabelText);
                return;
            }

            string label = item.LabelText;
            MenuStyle.Set(row.Label, label);
            Color labelColor = !enabled ? MenuStyle.InkDisabled : Color.Lerp(item.Caution ? MenuStyle.Caution : MenuStyle.Ink, MenuStyle.AmberText, f);
            MenuStyle.Set(row.Label, labelColor);
            if (row.Glow != null) MenuStyle.Set(row.Glow, new Color(MenuStyle.AmberGlow.r, MenuStyle.AmberGlow.g, MenuStyle.AmberGlow.b, MenuStyle.AmberGlow.a * f));
            if (row.Accent != null)
            {
                MenuStyle.Set(row.Accent, new Color(MenuStyle.Amber.r, MenuStyle.Amber.g, MenuStyle.Amber.b, f));
                row.Accent.rectTransform.localScale = new Vector3(1f, Mathf.Lerp(0.3f, 1f, f), 1f);
            }

            string detail = item.Kind == MenuItemKind.Info && !item.TwoLine ? string.Empty : item.DetailText;
            // 主選單的行太矮（介面大小 150% 時）就不放小字，只留標籤
            if (row.Main && row.Height < 60f) detail = string.Empty;
            if (row.Detail != null)
            {
                MenuStyle.Set(row.Detail, detail);
                MenuStyle.Set(row.Detail, enabled ? MenuStyle.InkDim : MenuStyle.InkDisabled);
            }
            // 主選單：有小字時標籤在上面，沒有小字時置中；焦點時往右滑一點
            if (row.Main)
            {
                RectTransform lr = row.Label.rectTransform;
                bool hasDetail = detail.Length > 0;
                float h = row.Height;
                float x = row.LabelBaseX + f * 10f;
                MenuStyle.Place(lr, x, hasDetail ? h * 0.02f : 0f, row.LabelWidth, hasDetail ? h * 0.58f : h);
                if (row.Detail != null) MenuStyle.Place(row.Detail.rectTransform, x + 1f, h * 0.63f, row.LabelWidth, h * 0.35f);
            }

            switch (item.Kind)
            {
                case MenuItemKind.Slider:
                    MenuStyle.Set(row.Value, item.CurrentValueText);
                    MenuStyle.Set(row.Value, enabled ? Color.Lerp(MenuStyle.Ink, MenuStyle.AmberText, f) : MenuStyle.InkDisabled);
                    if (row.TrackFill != null)
                    {
                        RectTransform fill = row.TrackFill.rectTransform;
                        fill.anchorMax = new Vector2(item.Fraction, 1f);
                        MenuStyle.Set(row.TrackFill, enabled ? MenuStyle.Amber : MenuStyle.InkDisabled);
                    }
                    break;
                case MenuItemKind.Toggle:
                    bool on = item.GetBool != null && item.GetBool();
                    MenuStyle.Set(row.Value, item.CurrentValueText);
                    MenuStyle.Set(row.Value, enabled ? (on ? MenuStyle.AmberText : MenuStyle.InkDim) : MenuStyle.InkDisabled);
                    if (row.SwitchBack != null) MenuStyle.Set(row.SwitchBack, on ? MenuStyle.Amber : MenuStyle.Track);
                    if (row.Knob != null)
                    {
                        float target = on ? 1f : 0f;
                        float now = Mathf.InverseLerp(4f, 30f, row.Knob.anchoredPosition.x);
                        float x = Mathf.Lerp(4f, 30f, Mathf.MoveTowards(now, target, dt / 0.12f));
                        row.Knob.anchoredPosition = new Vector2(x, row.Knob.anchoredPosition.y);
                    }
                    break;
                case MenuItemKind.Choice:
                    MenuStyle.Set(row.Value, item.CurrentValueText);
                    MenuStyle.Set(row.Value, enabled ? Color.Lerp(MenuStyle.Ink, MenuStyle.AmberText, f) : MenuStyle.InkDisabled);
                    Color arrow = enabled ? Color.Lerp(MenuStyle.InkFaint, MenuStyle.Amber, f) : MenuStyle.InkDisabled;
                    MenuStyle.Set(row.LeftArrow, arrow);
                    MenuStyle.Set(row.RightArrow, arrow);
                    break;
                case MenuItemKind.Info:
                    if (!item.TwoLine) MenuStyle.Set(row.Value, item.DetailText);
                    break;
            }
            if (row.Note != null) MenuStyle.Set(row.Note, item.NoteText);
            if (row.Check != null) MenuStyle.Set(row.Check, item.Checked != null && item.Checked() ? "●" : string.Empty);
        }

        void RefreshPreview(MenuScreen screen, MenuItem focused)
        {
            if (_preview == null) return;
            MenuPreview preview = screen.Preview != null ? screen.Preview(focused) : null;
            _preview.gameObject.SetActive(preview != null);
            if (preview == null) return;
            MenuStyle.Set(_previewTitle, preview.Title);
            MenuStyle.Set(_previewTag, preview.Tag);
            MenuStyle.Set(_previewTag, preview.Private ? MenuStyle.InkDim : MenuStyle.Amber);
            MenuStyle.Set(_previewDot, preview.Private ? MenuStyle.InkFaint : MenuStyle.Amber);
            MenuStyle.Set(_previewBody, preview.Body);
        }

        void RefreshDialog()
        {
            MenuDialog dialog = _controller.Dialog;
            if (dialog == null || _dialogTitle == null) return;
            MenuStyle.Set(_dialogTitle, dialog.Title != null ? dialog.Title() : string.Empty);
            MenuStyle.Set(_dialogMessage, dialog.Message != null ? dialog.Message() : string.Empty);
            for (int i = 0; i < _dialogButtons.Count && i < dialog.Buttons.Count; i++)
            {
                bool focused = i == dialog.Focus;
                MenuItem button = dialog.Buttons[i];
                MenuStyle.Set(_dialogButtons[i].Label, button.LabelText);
                MenuStyle.Set(_dialogButtons[i].Back, focused ? MenuStyle.Amber : MenuStyle.ButtonIdle);
                MenuStyle.Set(_dialogButtons[i].Label, focused ? MenuStyle.ButtonText : button.Caution ? MenuStyle.Caution : MenuStyle.Ink);
            }
        }

        void UpdateScroll(MenuScreen screen, float dt)
        {
            if (_listViewport == null || _listContent == null) return;
            float view = _listViewport.rect.height;
            float max = Mathf.Max(0f, _contentHeight - view);
            if (screen.Focus != _lastFocus)
            {
                _lastFocus = screen.Focus;
                RowView row = _rows.Find(r => r.Index == screen.Focus);
                if (row != null && !row.Main)
                {
                    if (row.Top - 8f < _scrollTarget) _scrollTarget = row.Top - 8f;
                    if (row.Top + row.Height + 8f > _scrollTarget + view) _scrollTarget = row.Top + row.Height + 8f - view;
                }
            }
            // 捲到最上面時，前面的小標題也露出來
            _scrollTarget = Mathf.Clamp(_scrollTarget, 0f, max);
            _scroll = Mathf.Lerp(_scroll, _scrollTarget, 1f - Mathf.Exp(-dt * 16f));
            if (Mathf.Abs(_scroll - _scrollTarget) < 0.5f) _scroll = _scrollTarget;
            _listContent.anchoredPosition = new Vector2(0f, _scroll);
            if (_builtScreen != null) _scrollMemory[_builtScreen] = _scrollTarget;
        }

        /// <summary>捲動清單（滑鼠滾輪、VR 的捲動按鈕）：正的往下。</summary>
        public void ScrollBy(float rows)
        {
            if (_listViewport == null) return;
            _scrollTarget = Mathf.Clamp(_scrollTarget + rows * 90f, 0f, Mathf.Max(0f, _contentHeight - _listViewport.rect.height));
        }

        public bool CanScroll => _listViewport != null && _contentHeight > _listViewport.rect.height + 1f;

        // ================= 重排 =================

        void Rebuild(Vector2 size)
        {
            MenuScreen screen = _controller.Current;
            bool screenChanged = screen != _builtScreen || (screen != null && screen.TabIndex != _builtTab);
            bool dialogChanged = _controller.Dialog != null && (_dialogTitle == null || _builtVersion != _controller.StructureVersion);
            _builtVersion = _controller.StructureVersion;
            _builtScreen = screen;
            _builtTab = screen != null ? screen.TabIndex : -1;
            _builtSize = size;
            _dirty = false;

            for (int i = _frame.childCount - 1; i >= 0; i--)
            {
                GameObject child = _frame.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
            _rows.Clear();
            _tabs.Clear();
            _hits.Clear();
            _dialogHits.Clear();
            _dialogButtons.Clear();
            _title = _subtitle = _help = _footer = _backLabel = null;
            _preview = null;
            _listViewport = _listContent = null;
            _dialogTitle = _dialogMessage = null;
            _dialogRoot = null;
            _dialogGroup = null;
            _hintRoot = null;
            _worldHint = null;
            _hintSignature = null;
            _lastFocus = -2;
            if (screen == null) return;

            _screenRoot = MenuStyle.Stretch(MenuStyle.Rect(_frame, "畫面"));
            _screenGroup = _screenRoot.gameObject.AddComponent<CanvasGroup>();
            if (screenChanged) _screenAnim = 0f;

            if (screen.Layout == MenuLayout.Main && !_world) BuildMain(screen, size);
            else BuildPanel(screen, size);

            _scroll = _scrollTarget = _scrollMemory.TryGetValue(screen, out float remembered) && !screenChanged ? remembered : 0f;
            if (!_world) BuildHintBar(size);
            if (_controller.Dialog != null)
            {
                BuildDialog(_controller.Dialog, size);
                if (dialogChanged) _dialogAnim = 0f;
            }
        }

        Image Img(Transform parent, string name, Color color, Sprite sprite = null, bool sliced = false) =>
            MenuStyle.Image(parent, name, color, sprite, sliced, _material);

        Text Txt(Transform parent, string name, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, Font font = null, bool wrap = false) =>
            MenuStyle.Text(parent, name, size, color, anchor, font, _material, wrap);

        void AddHit(RectTransform rect, HitKind kind, int index, bool inList = false)
        {
            _hits.Add(new HitTarget { Rect = rect, Kind = kind, Index = index, InList = inList });
        }

        // ---- 主選單（標題、暫停）：左邊一欄大字 ----

        void BuildMain(MenuScreen screen, Vector2 size)
        {
            bool title = _style == MenuViewStyle.Title && screen.Id == "title";
            // 左邊的暗角：活的背景上字也清楚
            MenuStyle.Place(Img(_screenRoot, "暗角", MenuStyle.Vignette, MenuStyle.HorizontalGradient).rectTransform, 0f, 0f, Mathf.Max(820f, size.x * 0.62f), size.y);
            MenuStyle.Place(Img(_screenRoot, "下方暗角", new Color(0f, 0f, 0f, 0.55f), MenuStyle.VerticalGradient).rectTransform, 0f, size.y * 0.62f, size.x, size.y * 0.38f);

            float left = Mathf.Clamp(size.x * 0.075f, 64f, 200f);
            // 畫布矮的時候（介面大小 150%、小螢幕）標題區塊跟著縮小，項目才放得下
            float k = Mathf.Clamp(size.y / 1080f, 0.7f, 1f);
            float top = Mathf.Max(40f, size.y * 0.12f);
            float titleHeight = (title ? 132f : 86f) * k;
            _title = Txt(_screenRoot, "標題", Mathf.RoundToInt((title ? 108 : 66) * k), MenuStyle.Ink, TextAnchor.LowerLeft, title ? MenuStyle.Display : MenuStyle.Body);
            MenuStyle.Place(_title.rectTransform, left - (title ? 6f : 2f), top, size.x * 0.7f, titleHeight);
            MenuStyle.Place(Img(_screenRoot, "標題線", MenuStyle.Amber).rectTransform, left, top + titleHeight + 14f * k, 72f, 3f);
            _subtitle = Txt(_screenRoot, "副標", Mathf.RoundToInt(24 * Mathf.Max(0.85f, k)), MenuStyle.InkDim, TextAnchor.UpperLeft);
            MenuStyle.Place(_subtitle.rectTransform, left, top + titleHeight + 34f * k, size.x * 0.6f, 36f);

            int count = screen.Items.Count;
            float itemsTop = Mathf.Max(top + titleHeight + 96f * k, size.y * 0.40f);
            float bottom = size.y - 90f;
            float rowHeight = Mathf.Clamp((bottom - itemsTop) / Mathf.Max(1, count), 44f, 84f);
            _listContent = MenuStyle.Place(MenuStyle.Rect(_screenRoot, "項目"), left - 30f, itemsTop, 780f, rowHeight * count);
            _contentHeight = rowHeight * count;
            for (int i = 0; i < count; i++)
            {
                MenuItem item = screen.Items[i];
                float h = rowHeight - 6f;
                RectTransform rect = MenuStyle.Place(MenuStyle.Rect(_listContent, "項目 " + item.Id), 0f, i * rowHeight, 760f, h);
                var row = new RowView { Item = item, Index = i, Root = rect, Top = i * rowHeight, Height = h, Main = true, LabelBaseX = 30f, LabelWidth = 700f };
                row.Glow = Img(rect, "光", Color.clear, MenuStyle.Glow);
                MenuStyle.Place(row.Glow.rectTransform, 0f, 0f, 760f, h);
                row.Accent = Img(rect, "重點", Color.clear);
                MenuStyle.Place(row.Accent.rectTransform, 0f, h * 0.18f, 4f, h * 0.64f);
                row.Accent.rectTransform.pivot = new Vector2(0f, 0.5f);
                row.Accent.rectTransform.anchoredPosition = new Vector2(0f, -h * 0.5f);
                row.Label = Txt(rect, "文字", Mathf.RoundToInt(Mathf.Clamp(h * 0.44f, 26f, 34f)), MenuStyle.Ink);
                row.Detail = Txt(rect, "小字", 19, MenuStyle.InkDim, TextAnchor.UpperLeft);
                _rows.Add(row);
                AddHit(rect, HitKind.Row, i);
            }
        }

        // ---- 面板（設定、場景選擇、銘謝；VR 的暫停也用這個）----

        void BuildPanel(MenuScreen screen, Vector2 size)
        {
            float hintSpace = _world ? 0f : 64f;
            float pw = _world ? size.x : Mathf.Min(1180f, size.x - 96f);
            float ph = _world ? size.y : Mathf.Min(880f, size.y - hintSpace - 56f);
            float px = (size.x - pw) * 0.5f;
            float py = _world ? 0f : Mathf.Max(24f, (size.y - hintSpace - ph) * 0.5f);
            if (!_world && _style == MenuViewStyle.Title)
                MenuStyle.Stretch(Img(_screenRoot, "底", new Color(0.01f, 0.012f, 0.02f, 0.42f)).rectTransform);

            RectTransform panel = MenuStyle.Place(MenuStyle.Rect(_screenRoot, "面板"), px, py, pw, ph);
            MenuStyle.Stretch(Img(panel, "底色", MenuStyle.Panel, MenuStyle.Rounded, true).rectTransform);
            MenuStyle.Place(Img(panel, "上緣", MenuStyle.PanelEdge).rectTransform, 24f, 0f, pw - 48f, 1f);
            float pad = _world ? 34f : 48f;

            // 返回（滑鼠、VR 都按得到；鍵盤是 Esc、手把是 B）
            RectTransform back = MenuStyle.Place(MenuStyle.Rect(panel, "返回"), pad - 14f, 18f, 190f, 46f);
            _backLabel = Txt(back, "文字", 22, MenuStyle.InkDim);
            MenuStyle.Place(_backLabel.rectTransform, 14f, 0f, 176f, 46f);
            AddHit(back, HitKind.Back, 0);

            _title = Txt(panel, "標題", _world ? 36 : 40, MenuStyle.Ink, TextAnchor.LowerLeft);
            MenuStyle.Place(_title.rectTransform, pad, 64f, pw - pad * 2f, 56f);
            string subtitle = screen.Subtitle != null ? screen.Subtitle() : string.Empty;
            float y = 124f;
            if (subtitle.Length > 0)
            {
                _subtitle = Txt(panel, "副標", 21, MenuStyle.InkDim, TextAnchor.UpperLeft, null, true);
                MenuStyle.Place(_subtitle.rectTransform, pad, y + 4f, pw - pad * 2f, 30f);
                y += 42f;
            }
            if (screen.Tabs != null && screen.Tabs.Count > 0)
            {
                BuildTabs(panel, screen, pad, y + 6f, pw - pad * 2f);
                y += 66f;
            }
            MenuStyle.Place(Img(panel, "分隔線", MenuStyle.Divider).rectTransform, pad, y + 6f, pw - pad * 2f, 1f);

            float helpHeight = _world ? 104f : 96f;
            float listTop = y + 16f;
            float listBottom = ph - helpHeight - 8f;
            bool preview = screen.Preview != null;
            float listWidth = preview ? Mathf.Min(600f, (pw - pad * 2f) * 0.5f) : pw - pad * 2f;
            float scrollGutter = _world ? 56f : 0f;
            _listViewport = MenuStyle.Place(MenuStyle.Rect(panel, "清單"), pad, listTop, listWidth - scrollGutter, listBottom - listTop);
            _listViewport.gameObject.AddComponent<RectMask2D>();
            _listContent = MenuStyle.Rect(_listViewport, "內容");
            float width = listWidth - scrollGutter;
            float cursor = 0f;
            for (int i = 0; i < screen.Items.Count; i++)
            {
                MenuItem item = screen.Items[i];
                if (!item.IsVisible) continue;
                float h = RowHeight(item);
                BuildPanelRow(item, i, cursor, h, width);
                cursor += h;
            }
            _contentHeight = cursor;
            MenuStyle.Place(_listContent, 0f, 0f, width, Mathf.Max(cursor, 1f));

            if (_world)
            {
                // VR：沒有滾輪，清單右邊放「往上、往下」兩個按鈕
                RectTransform up = MenuStyle.Place(MenuStyle.Rect(panel, "往上"), pad + width + 8f, listTop, 48f, 64f);
                Txt(up, "文字", 30, MenuStyle.InkDim, TextAnchor.MiddleCenter).rectTransform.sizeDelta = new Vector2(48f, 64f);
                up.GetChild(0).GetComponent<Text>().text = "▲";
                AddHit(up, HitKind.ScrollUp, 0);
                RectTransform down = MenuStyle.Place(MenuStyle.Rect(panel, "往下"), pad + width + 8f, listBottom - 64f, 48f, 64f);
                Txt(down, "文字", 30, MenuStyle.InkDim, TextAnchor.MiddleCenter).rectTransform.sizeDelta = new Vector2(48f, 64f);
                down.GetChild(0).GetComponent<Text>().text = "▼";
                AddHit(down, HitKind.ScrollDown, 0);
            }

            if (preview) BuildPreview(panel, pad + listWidth + 36f, listTop, pw - pad * 2f - listWidth - 36f, listBottom - listTop);

            MenuStyle.Place(Img(panel, "分隔線", MenuStyle.Divider).rectTransform, pad, ph - helpHeight, pw - pad * 2f, 1f);
            _help = Txt(panel, "說明", 21, MenuStyle.InkDim, TextAnchor.UpperLeft, null, true);
            MenuStyle.Place(_help.rectTransform, pad, ph - helpHeight + 14f, pw - pad * 2f, 50f);
            _footer = Txt(panel, "頁尾", 18, MenuStyle.InkFaint, TextAnchor.UpperLeft, null, true);
            MenuStyle.Place(_footer.rectTransform, pad, ph - (_world ? 62f : 36f), pw - pad * 2f, 26f);
            if (_world)
            {
                _worldHint = Txt(panel, "操作提示", 18, MenuStyle.InkFaint, TextAnchor.UpperLeft);
                MenuStyle.Place(_worldHint.rectTransform, pad, ph - 34f, pw - pad * 2f, 26f);
            }
        }

        static float RowHeight(MenuItem item)
        {
            switch (item.Kind)
            {
                case MenuItemKind.Header: return 58f;
                case MenuItemKind.Info: return item.TwoLine ? 88f : 50f;
                case MenuItemKind.Action: return item.Detail != null ? 74f : 62f;
                default: return 64f;
            }
        }

        void BuildTabs(RectTransform panel, MenuScreen screen, float x, float y, float width)
        {
            int count = screen.Tabs.Count;
            float tabWidth = width / count;
            for (int i = 0; i < count; i++)
            {
                RectTransform tab = MenuStyle.Place(MenuStyle.Rect(panel, "分頁 " + screen.Tabs[i].Id), x + i * tabWidth, y, tabWidth, 54f);
                Text label = Txt(tab, "文字", 26, MenuStyle.InkFaint, TextAnchor.MiddleCenter);
                MenuStyle.Place(label.rectTransform, 0f, 0f, tabWidth, 46f);
                Image underline = Img(tab, "底線", Color.clear);
                MenuStyle.Place(underline.rectTransform, tabWidth * 0.22f, 49f, tabWidth * 0.56f, 3f);
                _tabs.Add(new TabView { Label = label, Underline = underline, Root = tab });
                AddHit(tab, HitKind.Tab, i);
            }
        }

        void BuildPanelRow(MenuItem item, int index, float y, float h, float w)
        {
            RectTransform rect = MenuStyle.Place(MenuStyle.Rect(_listContent, "行 " + item.Id), 0f, y, w, h);
            var row = new RowView { Item = item, Index = index, Root = rect, Top = y, Height = h };
            _rows.Add(row);

            if (item.Kind == MenuItemKind.Header)
            {
                row.Label = Txt(rect, "小標題", 20, MenuStyle.Amber, TextAnchor.LowerLeft);
                MenuStyle.Place(row.Label.rectTransform, 6f, 0f, w - 12f, h - 12f);
                MenuStyle.Place(Img(rect, "線", MenuStyle.Divider).rectTransform, 6f, h - 6f, w - 12f, 1f);
                return;
            }

            row.Glow = Img(rect, "光", Color.clear, MenuStyle.Glow);
            MenuStyle.Place(row.Glow.rectTransform, 0f, 3f, w, h - 6f);
            row.Accent = Img(rect, "重點", Color.clear);
            MenuStyle.Place(row.Accent.rectTransform, 0f, h * 0.5f, 4f, h - 24f);
            row.Accent.rectTransform.pivot = new Vector2(0f, 0.5f);
            row.Accent.rectTransform.anchoredPosition = new Vector2(0f, -h * 0.5f);

            bool hasValue = item.Kind == MenuItemKind.Slider || item.Kind == MenuItemKind.Toggle || item.Kind == MenuItemKind.Choice
                || (item.Kind == MenuItemKind.Info && !item.TwoLine);
            float valueWidth = hasValue ? Mathf.Min(430f, w * 0.46f) : 0f;
            float valueX = w - valueWidth - 10f;
            float noteWidth = item.Note != null ? Mathf.Min(250f, w * 0.22f) : 0f;
            float labelWidth = (hasValue ? valueX : w) - 26f - noteWidth - 16f;
            bool twoLine = item.TwoLine || (item.Kind == MenuItemKind.Action && item.Detail != null);

            row.Label = Txt(rect, "文字", item.TwoLine ? 25 : 27, MenuStyle.Ink, twoLine ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft, null, item.TwoLine);
            MenuStyle.Place(row.Label.rectTransform, 26f, twoLine ? 4f : 0f, labelWidth, twoLine ? h * 0.48f : h);
            if (twoLine)
            {
                row.Detail = Txt(rect, "小字", item.TwoLine ? 18 : 19, MenuStyle.InkDim, TextAnchor.UpperLeft, null, true);
                MenuStyle.Place(row.Detail.rectTransform, 27f, h * 0.53f + 4f, w - 40f, h * 0.45f);
            }
            if (item.Note != null)
            {
                row.Note = Txt(rect, "註記", 17, MenuStyle.InkFaint, TextAnchor.MiddleRight);
                MenuStyle.Place(row.Note.rectTransform, valueX - noteWidth - 12f, 0f, noteWidth, h);
            }
            if (item.Checked != null)
            {
                row.Check = Txt(rect, "勾", 22, MenuStyle.Amber, TextAnchor.MiddleRight);
                MenuStyle.Place(row.Check.rectTransform, w - 60f, 0f, 44f, h);
            }

            switch (item.Kind)
            {
                case MenuItemKind.Slider:
                {
                    float trackWidth = valueWidth - 96f;
                    row.Track = MenuStyle.Place(MenuStyle.Rect(rect, "數值條"), valueX, h * 0.5f - 3f, trackWidth, 6f);
                    MenuStyle.Stretch(Img(row.Track, "底", MenuStyle.Track, MenuStyle.RoundedSmall, true).rectTransform);
                    row.TrackFill = Img(row.Track, "填滿", MenuStyle.Amber, MenuStyle.RoundedSmall, true);
                    RectTransform fill = row.TrackFill.rectTransform;
                    fill.anchorMin = Vector2.zero;
                    fill.anchorMax = new Vector2(0.5f, 1f);
                    fill.offsetMin = Vector2.zero;
                    fill.offsetMax = Vector2.zero;
                    row.Value = Txt(rect, "值", 25, MenuStyle.Ink, TextAnchor.MiddleRight);
                    MenuStyle.Place(row.Value.rectTransform, valueX + trackWidth + 8f, 0f, 84f, h);
                    // 點、拖數值條的範圍（上下放寬，比較好點）
                    RectTransform trackHit = MenuStyle.Place(MenuStyle.Rect(rect, "數值條範圍"), valueX - 8f, 4f, trackWidth + 16f, h - 8f);
                    AddHit(trackHit, HitKind.Track, index, true);
                    // VR 沒有拖拉：指數值條的左半邊減、右半邊加
                    if (_world)
                    {
                        RectTransform minus = MenuStyle.Place(MenuStyle.Rect(rect, "減"), valueX - 8f, 0f, (trackWidth + 16f) * 0.5f, h);
                        RectTransform plus = MenuStyle.Place(MenuStyle.Rect(rect, "加"), valueX - 8f + (trackWidth + 16f) * 0.5f, 0f, (trackWidth + 16f) * 0.5f + 96f, h);
                        _hits.RemoveAt(_hits.Count - 1);
                        AddHit(minus, HitKind.Decrease, index, true);
                        AddHit(plus, HitKind.Increase, index, true);
                    }
                    break;
                }
                case MenuItemKind.Toggle:
                {
                    RectTransform sw = MenuStyle.Place(MenuStyle.Rect(rect, "開關"), valueX + valueWidth - 62f, h * 0.5f - 16f, 60f, 32f);
                    row.SwitchBack = Img(sw, "底", MenuStyle.Track, MenuStyle.Pill, true);
                    MenuStyle.Stretch(row.SwitchBack.rectTransform);
                    Image knob = Img(sw, "圓鈕", MenuStyle.Ink, MenuStyle.Pill, true);
                    row.Knob = knob.rectTransform;
                    row.Knob.anchorMin = row.Knob.anchorMax = new Vector2(0f, 0.5f);
                    row.Knob.pivot = new Vector2(0f, 0.5f);
                    row.Knob.sizeDelta = new Vector2(26f, 26f);
                    row.Knob.anchoredPosition = new Vector2(item.GetBool != null && item.GetBool() ? 30f : 4f, 0f);
                    row.Value = Txt(rect, "值", 23, MenuStyle.InkDim, TextAnchor.MiddleRight);
                    MenuStyle.Place(row.Value.rectTransform, valueX, 0f, valueWidth - 76f, h);
                    break;
                }
                case MenuItemKind.Choice:
                {
                    row.LeftArrow = Txt(rect, "左", 30, MenuStyle.InkFaint, TextAnchor.MiddleCenter);
                    MenuStyle.Place(row.LeftArrow.rectTransform, valueX, 0f, 40f, h);
                    row.LeftArrow.text = "‹";
                    row.RightArrow = Txt(rect, "右", 30, MenuStyle.InkFaint, TextAnchor.MiddleCenter);
                    MenuStyle.Place(row.RightArrow.rectTransform, valueX + valueWidth - 40f, 0f, 40f, h);
                    row.RightArrow.text = "›";
                    row.Value = Txt(rect, "值", 24, MenuStyle.Ink, TextAnchor.MiddleCenter);
                    MenuStyle.Place(row.Value.rectTransform, valueX + 40f, 0f, valueWidth - 80f, h);
                    RectTransform minus = MenuStyle.Place(MenuStyle.Rect(rect, "上一個"), valueX - 6f, 0f, valueWidth * 0.3f, h);
                    RectTransform plus = MenuStyle.Place(MenuStyle.Rect(rect, "下一個"), valueX + valueWidth * 0.7f, 0f, valueWidth * 0.3f + 6f, h);
                    AddHit(minus, HitKind.Decrease, index, true);
                    AddHit(plus, HitKind.Increase, index, true);
                    break;
                }
                case MenuItemKind.Info:
                    if (!item.TwoLine)
                    {
                        row.Value = Txt(rect, "值", 23, MenuStyle.InkDim, TextAnchor.MiddleRight);
                        MenuStyle.Place(row.Value.rectTransform, valueX, 0f, valueWidth, h);
                    }
                    break;
            }
            AddHit(rect, HitKind.Row, index, true);
        }

        void BuildPreview(RectTransform panel, float x, float y, float w, float h)
        {
            _preview = MenuStyle.Place(MenuStyle.Rect(panel, "預覽"), x, y, w, h);
            MenuStyle.Stretch(Img(_preview, "底", new Color(1f, 1f, 1f, 0.035f), MenuStyle.Rounded, true).rectTransform);
            // 上面一條細的琥珀色光，像月台的燈
            MenuStyle.Place(Img(_preview, "燈", new Color(1f, 0.76f, 0.42f, 0.55f), MenuStyle.HorizontalGradient).rectTransform, 30f, 30f, w * 0.6f, 2f);
            _previewDot = Img(_preview, "點", MenuStyle.Amber, MenuStyle.Pill, true);
            MenuStyle.Place(_previewDot.rectTransform, 30f, 52f, 12f, 12f);
            _previewTag = Txt(_preview, "標籤", 19, MenuStyle.Amber);
            MenuStyle.Place(_previewTag.rectTransform, 52f, 44f, w - 82f, 28f);
            _previewTitle = Txt(_preview, "名稱", 34, MenuStyle.Ink, TextAnchor.UpperLeft, null, true);
            MenuStyle.Place(_previewTitle.rectTransform, 30f, 84f, w - 60f, 52f);
            _previewBody = Txt(_preview, "說明", 21, MenuStyle.InkDim, TextAnchor.UpperLeft, null, true);
            MenuStyle.Place(_previewBody.rectTransform, 30f, 148f, w - 60f, h - 170f);
        }

        // ---- 對話框 ----

        void BuildDialog(MenuDialog dialog, Vector2 size)
        {
            _dialogRoot = MenuStyle.Stretch(MenuStyle.Rect(_frame, "對話框"));
            _dialogGroup = _dialogRoot.gameObject.AddComponent<CanvasGroup>();
            MenuStyle.Stretch(Img(_dialogRoot, "暗幕", MenuStyle.DialogScrim, _world ? MenuStyle.Rounded : null, _world).rectTransform);

            float w = Mathf.Min(_world ? size.x - 120f : 800f, size.x - 80f);
            const float pad = 44f;
            _dialogMessage = Txt(_dialogRoot, "訊息", 23, MenuStyle.InkDim, TextAnchor.UpperLeft, null, true);
            _dialogMessage.rectTransform.sizeDelta = new Vector2(w - pad * 2f, 10f);
            _dialogMessage.text = dialog.Message != null ? dialog.Message() : string.Empty;
            float messageHeight = Mathf.Max(34f, Mathf.Ceil(_dialogMessage.preferredHeight) + 30f);
            float total = pad + 52f + 18f + messageHeight + 30f + 58f + pad;
            float x = (size.x - w) * 0.5f;
            float y = (size.y - total) * 0.5f;
            RectTransform box = MenuStyle.Place(MenuStyle.Rect(_dialogRoot, "框"), x, y, w, total);
            MenuStyle.Stretch(Img(box, "底色", new Color(0.045f, 0.052f, 0.075f, 0.98f), MenuStyle.Rounded, true).rectTransform);
            MenuStyle.Place(Img(box, "重點", MenuStyle.Amber).rectTransform, pad, pad - 14f, 56f, 3f);
            _dialogTitle = Txt(box, "標題", 32, MenuStyle.Ink, TextAnchor.MiddleLeft);
            MenuStyle.Place(_dialogTitle.rectTransform, pad, pad, w - pad * 2f, 52f);
            _dialogMessage.rectTransform.SetParent(box, false);
            MenuStyle.Place(_dialogMessage.rectTransform, pad, pad + 52f + 18f, w - pad * 2f, messageHeight);

            int count = dialog.Buttons.Count;
            const float buttonWidth = 220f;
            const float gap = 16f;
            float bx = w - pad - count * buttonWidth - (count - 1) * gap;
            float by = total - pad - 58f;
            for (int i = 0; i < count; i++)
            {
                RectTransform b = MenuStyle.Place(MenuStyle.Rect(box, "按鈕 " + dialog.Buttons[i].Id), bx + i * (buttonWidth + gap), by, buttonWidth, 58f);
                Image back = Img(b, "底", MenuStyle.ButtonIdle, MenuStyle.RoundedSmall, true);
                MenuStyle.Stretch(back.rectTransform);
                Text label = Txt(b, "文字", 24, MenuStyle.Ink, TextAnchor.MiddleCenter);
                MenuStyle.Stretch(label.rectTransform);
                _dialogButtons.Add(new ButtonView { Back = back, Label = label });
                _dialogHits.Add(new HitTarget { Rect = b, Kind = HitKind.DialogButton, Index = i });
            }
        }

        // ---- 按鍵提示（桌面：畫面最下面；任何時候都看得出怎麼操作）----

        void BuildHintBar(Vector2 size)
        {
            float left = Mathf.Clamp(size.x * 0.075f, 64f, 200f);
            _hintRoot = MenuStyle.Place(MenuStyle.Rect(_frame, "按鍵提示"), left, size.y - 58f, size.x - left * 2f, 34f);
        }

        void RefreshHints(MenuScreen screen, bool gamepad)
        {
            if (_world)
            {
                MenuStyle.Set(_worldHint, MenuStrings.Get(_controller.Dialog != null ? "hint.vr.dialog" : "hint.vr"));
                return;
            }
            if (_hintRoot == null) return;
            var pairs = new List<(string key, string label)>();
            bool dialog = _controller.Dialog != null;
            MenuItem focused = screen.FocusedItem;
            string Key(string k) => MenuStrings.Get((gamepad ? "pad." : "key.") + k);
            if (dialog)
            {
                pairs.Add((Key("leftright"), MenuStrings.Get("hint.select")));
                pairs.Add((Key("confirm"), MenuStrings.Get("hint.confirm")));
                pairs.Add((Key("back"), MenuStrings.Get("hint.cancel")));
            }
            else
            {
                pairs.Add((Key("updown"), MenuStrings.Get("hint.select")));
                if (focused != null && focused.Adjustable) pairs.Add((Key("leftright"), MenuStrings.Get("hint.adjust")));
                pairs.Add((Key("confirm"), MenuStrings.Get("hint.confirm")));
                if (_controller.Depth > 1) pairs.Add((Key("back"), MenuStrings.Get("hint.back")));
                else if (_style == MenuViewStyle.Pause) pairs.Add((Key("back"), MenuStrings.Get("hint.resume")));
                if (screen.Tabs != null) pairs.Add((Key("tabs"), MenuStrings.Get("hint.tabs")));
                if (CanScroll && !gamepad) pairs.Add((MenuStrings.Get("key.wheel"), MenuStrings.Get("hint.scroll")));
            }
            var sb = new System.Text.StringBuilder();
            foreach (var p in pairs) sb.Append(p.key).Append('|').Append(p.label).Append(';');
            string signature = sb.ToString();
            if (signature == _hintSignature) return;
            _hintSignature = signature;
            for (int i = _hintRoot.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_hintRoot.GetChild(i).gameObject);
            float x = 0f;
            foreach (var (key, label) in pairs)
            {
                Text keyText = Txt(_hintRoot, "鍵", 17, MenuStyle.Ink, TextAnchor.MiddleCenter);
                float keyWidth = Mathf.Max(34f, MeasureWidth(keyText, key) + 20f);
                RectTransform cap = MenuStyle.Place(MenuStyle.Rect(_hintRoot, "鍵帽"), x, 2f, keyWidth, 30f);
                MenuStyle.Stretch(Img(cap, "底", MenuStyle.KeyCap, MenuStyle.RoundedSmall, true).rectTransform);
                keyText.rectTransform.SetParent(cap, false);
                MenuStyle.Stretch(keyText.rectTransform);
                keyText.text = key;
                x += keyWidth + 10f;
                Text labelText = Txt(_hintRoot, "說明", 18, MenuStyle.InkDim);
                float labelWidth = MeasureWidth(labelText, label) + 4f;
                MenuStyle.Place(labelText.rectTransform, x, 0f, labelWidth, 34f);
                labelText.text = label;
                x += labelWidth + 30f;
            }
        }

        static float MeasureWidth(Text text, string value)
        {
            text.text = value;
            return Mathf.Ceil(text.preferredWidth);
        }

        // ================= 點、指 =================

        /// <summary>某一點（由 contains 判斷）落在哪個可以按的地方；對話框開著時只看對話框的按鈕。</summary>
        public HitTarget HitAt(Func<RectTransform, bool> contains)
        {
            if (_controller.Dialog != null)
            {
                foreach (HitTarget hit in _dialogHits)
                    if (hit.Rect != null && contains(hit.Rect)) return hit;
                return null;
            }
            bool inList = _listViewport == null || contains(_listViewport);
            foreach (HitTarget hit in _hits)
            {
                if (hit.Rect == null || (hit.InList && !inList) || !hit.Rect.gameObject.activeInHierarchy) continue;
                if (contains(hit.Rect)) return hit;
            }
            return null;
        }

        /// <summary>數值條上的位置（0–1），由 local 轉換決定。</summary>
        public RectTransform TrackOf(int index)
        {
            RowView row = _rows.Find(r => r.Index == index);
            return row != null ? row.Track : null;
        }

        public RectTransform RowRect(string itemId)
        {
            RowView row = _rows.Find(r => r.Item.Id == itemId);
            return row != null ? row.Root : null;
        }

        public RectTransform HitRect(HitKind kind, int index)
        {
            foreach (HitTarget hit in _hits)
                if (hit.Kind == kind && hit.Index == index) return hit.Rect;
            foreach (HitTarget hit in _dialogHits)
                if (hit.Kind == kind && hit.Index == index) return hit.Rect;
            return null;
        }

        /// <summary>讓某一行捲進可見的範圍（VR 測試指著它之前）。</summary>
        public void ScrollIntoView(int index)
        {
            RowView row = _rows.Find(r => r.Index == index);
            if (row == null || _listViewport == null || row.Main) return;
            float view = _listViewport.rect.height;
            if (row.Top < _scrollTarget) _scrollTarget = row.Top;
            if (row.Top + row.Height > _scrollTarget + view) _scrollTarget = row.Top + row.Height - view;
            _scrollTarget = Mathf.Clamp(_scrollTarget, 0f, Mathf.Max(0f, _contentHeight - view));
            _scroll = _scrollTarget;
            _listContent.anchoredPosition = new Vector2(0f, _scroll);
        }

        // ================= 測試用 =================

        public List<string> VisibleTexts()
        {
            var list = new List<string>();
            foreach (Text text in _frame.GetComponentsInChildren<Text>(false))
                if (text.isActiveAndEnabled && !string.IsNullOrEmpty(text.text)) list.Add(text.text);
            return list;
        }

        public string FocusedText
        {
            get
            {
                MenuDialog dialog = _controller.Dialog;
                if (dialog != null) return dialog.Focus >= 0 && dialog.Focus < _dialogButtons.Count ? _dialogButtons[dialog.Focus].Label.text : null;
                MenuScreen screen = _controller.Current;
                if (screen == null) return null;
                RowView row = _rows.Find(r => r.Index == screen.Focus);
                return row != null && row.Label != null ? row.Label.text : null;
            }
        }
    }
}
