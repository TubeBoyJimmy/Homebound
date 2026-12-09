using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Menu
{
    /// <summary>選單的操作（鍵盤、手把、滑鼠、VR 的手把指＋扳機最後都變成這幾種）。</summary>
    public enum MenuCommand
    {
        Up,
        Down,
        Left,
        Right,
        Confirm,
        Back,
        PrevTab,
        NextTab,
    }

    public enum MenuItemKind
    {
        /// <summary>按下去做一件事（開始遊戲、恢復預設值…）。</summary>
        Action,
        /// <summary>開／關。</summary>
        Toggle,
        /// <summary>數值（音量 0–100…）。</summary>
        Slider,
        /// <summary>幾個選項輪流（視窗模式、語言…）。</summary>
        Choice,
        /// <summary>只顯示（按鍵一覽、銘謝的一筆）。</summary>
        Info,
        /// <summary>一區的小標題（不能選）。</summary>
        Header,
    }

    /// <summary>畫面的排法：標題和暫停的主選單是左邊一欄大字；其他（設定、場景選擇、銘謝）是中間的面板。</summary>
    public enum MenuLayout
    {
        Main,
        Panel,
    }

    /// <summary>
    /// 選單的一行（資料和邏輯，不管畫面長怎樣）。桌面和 VR 的畫面讀同一份。
    /// 文字都是函式：語言、存檔、設定改了，下一次重畫就是新的。
    /// </summary>
    public sealed class MenuItem
    {
        public string Id;
        public MenuItemKind Kind;
        public Func<string> Label;
        /// <summary>Action：標籤下面的小字（例如存檔的摘要）；Info：右邊的值。</summary>
        public Func<string> Detail;
        /// <summary>選到這一行時，面板下方的說明。</summary>
        public Func<string> Help;
        /// <summary>值旁邊的註記（灰色小字，例如「在編輯器裡不會套用」）。</summary>
        public Func<string> Note;
        public Func<bool> Enabled;
        /// <summary>這一行要不要出現（例如沒有登記實驗功能時，那一區整個不出現）。</summary>
        public Func<bool> Visible;

        public Action Run;
        public Func<bool> GetBool;
        public Action<bool> SetBool;
        public Func<int> GetInt;
        public Action<int> SetInt;
        public int Min;
        public int Max = 100;
        public int Step = 1;
        /// <summary>Slider、Choice 顯示的值（null：Slider 顯示數字，Choice 顯示選項）。</summary>
        public Func<string> ValueText;
        public Func<IReadOnlyList<string>> Options;
        public Func<int> GetIndex;
        public Action<int> SetIndex;
        /// <summary>Info 也可以選（只為了捲動和看清楚是哪一筆；按下去沒有動作）。</summary>
        public bool InfoSelectable;
        /// <summary>會丟掉東西的動作（畫面用比較警示的顏色）。</summary>
        public bool Caution;
        /// <summary>Info 用兩行排：標籤一行、<see cref="Detail"/> 在下面（銘謝的一筆）。</summary>
        public bool TwoLine;
        /// <summary>這一行現在是「選中」的狀態（例如語言頁現在用的語言），畫面加一個勾。</summary>
        public Func<bool> Checked;

        public bool IsEnabled => Enabled == null || Enabled();
        public bool IsVisible => Visible == null || Visible();
        /// <summary>焦點能不能停在這一行：看得到、能用（灰的那一行跳過，例如沒有存檔時的「繼續遊戲」）、而且是能操作的種類。</summary>
        public bool Selectable => IsVisible && IsEnabled && (Kind == MenuItemKind.Action || Kind == MenuItemKind.Toggle || Kind == MenuItemKind.Slider
            || Kind == MenuItemKind.Choice || (Kind == MenuItemKind.Info && InfoSelectable));
        public bool Adjustable => Kind == MenuItemKind.Toggle || Kind == MenuItemKind.Slider || Kind == MenuItemKind.Choice;

        public string LabelText => Label != null ? Label() : Id;
        public string DetailText => Detail != null ? Detail() : string.Empty;
        public string HelpText => Help != null ? Help() : string.Empty;
        public string NoteText => Note != null ? Note() : string.Empty;

        /// <summary>現在的值寫成文字（Toggle：開／關；Slider：數字；Choice：選項）。</summary>
        public string CurrentValueText
        {
            get
            {
                if (ValueText != null) return ValueText();
                switch (Kind)
                {
                    case MenuItemKind.Toggle: return MenuStrings.Get(GetBool != null && GetBool() ? "common.on" : "common.off");
                    case MenuItemKind.Slider: return GetInt != null ? GetInt().ToString() : string.Empty;
                    case MenuItemKind.Choice:
                        IReadOnlyList<string> options = Options != null ? Options() : null;
                        int index = GetIndex != null ? GetIndex() : -1;
                        return options != null && index >= 0 && index < options.Count ? options[index] : "—";
                    case MenuItemKind.Info: return DetailText;
                    default: return string.Empty;
                }
            }
        }

        /// <summary>Slider 現在在範圍裡的位置（0–1）。</summary>
        public float Fraction => Kind == MenuItemKind.Slider && GetInt != null && Max > Min ? Mathf.Clamp01((GetInt() - Min) / (float)(Max - Min)) : 0f;

        // ---- 建立的捷徑 ----

        public static MenuItem Button(string id, Func<string> label, Action run, Func<bool> enabled = null, Func<string> detail = null, Func<string> help = null) =>
            new MenuItem { Id = id, Kind = MenuItemKind.Action, Label = label, Run = run, Enabled = enabled, Detail = detail, Help = help };

        public static MenuItem Toggle(string id, Func<string> label, Func<bool> get, Action<bool> set, Func<string> help = null) =>
            new MenuItem { Id = id, Kind = MenuItemKind.Toggle, Label = label, GetBool = get, SetBool = set, Help = help };

        public static MenuItem Slider(string id, Func<string> label, Func<int> get, Action<int> set, int min, int max, int step, Func<string> help = null) =>
            new MenuItem { Id = id, Kind = MenuItemKind.Slider, Label = label, GetInt = get, SetInt = set, Min = min, Max = max, Step = step, Help = help };

        public static MenuItem Choice(string id, Func<string> label, Func<IReadOnlyList<string>> options, Func<int> get, Action<int> set, Func<string> help = null) =>
            new MenuItem { Id = id, Kind = MenuItemKind.Choice, Label = label, Options = options, GetIndex = get, SetIndex = set, Help = help };

        public static MenuItem Info(string id, Func<string> label, Func<string> value = null, bool selectable = false) =>
            new MenuItem { Id = id, Kind = MenuItemKind.Info, Label = label, Detail = value, InfoSelectable = selectable };

        public static MenuItem Header(string id, Func<string> label) =>
            new MenuItem { Id = id, Kind = MenuItemKind.Header, Label = label };
    }

    /// <summary>設定頁的一個分頁。</summary>
    public sealed class MenuTab
    {
        public string Id;
        public Func<string> Label;
        public Func<List<MenuItem>> Build;
    }

    /// <summary>右邊的預覽（場景選擇：選到的地點的說明）。</summary>
    public sealed class MenuPreview
    {
        public string Title;
        public string Body;
        public string Tag;
        /// <summary>這個地點是私人的（她不在場、沒有乘客）。</summary>
        public bool Private;
    }

    /// <summary>選單的一個畫面（標題主選單、暫停、設定、場景選擇、銘謝）。</summary>
    public sealed class MenuScreen
    {
        public string Id;
        public MenuLayout Layout = MenuLayout.Panel;
        public Func<string> Title;
        public Func<string> Subtitle;
        public List<MenuTab> Tabs;
        public int TabIndex;
        /// <summary>沒有分頁時的項目。</summary>
        public Func<List<MenuItem>> Build;
        public List<MenuItem> Items = new List<MenuItem>();
        public int Focus = -1;
        /// <summary>按返回時；null ＝ 回上一層（在最底層時交給 <see cref="MenuController.OnBackAtRoot"/>）。</summary>
        public Action OnBack;
        /// <summary>離開這個畫面時（回上一層、回到最底層）。設定頁在這裡存檔。</summary>
        public Action OnLeave;
        /// <summary>面板最下面的一行提示（例如「目前只有選單翻譯」）。</summary>
        public Func<string> Footer;
        /// <summary>選到某一行時右邊的預覽（場景選擇用）；null ＝ 沒有預覽欄。</summary>
        public Func<MenuItem, MenuPreview> Preview;

        public MenuTab CurrentTab => Tabs != null && TabIndex >= 0 && TabIndex < Tabs.Count ? Tabs[TabIndex] : null;
        public MenuItem FocusedItem => Focus >= 0 && Focus < Items.Count ? Items[Focus] : null;

        public int IndexOf(string itemId) => Items.FindIndex(i => i.Id == itemId);
        public MenuItem Find(string itemId) => Items.Find(i => i.Id == itemId);
    }

    /// <summary>確認的對話框（覆蓋進度、退出、回主選單、解析度要不要保留）。</summary>
    public sealed class MenuDialog
    {
        public string Id;
        public Func<string> Title;
        public Func<string> Message;
        public List<MenuItem> Buttons = new List<MenuItem>();
        public int Focus;
        /// <summary>按返回（Esc、手把 B）時；null ＝ 關掉對話框。</summary>
        public Action OnCancel;
        /// <summary>大於 0：幾秒內沒有選就執行 <see cref="OnTimeout"/>（解析度「15 秒內確認，否則還原」）。</summary>
        public float TimeoutSeconds;
        public Action OnTimeout;
        public float OpenedAt;

        /// <summary>還剩幾秒（沒有時限時是 0）。用不受暫停影響的時間。</summary>
        public float SecondsLeft => TimeoutSeconds > 0f ? Mathf.Max(0f, TimeoutSeconds - (Time.unscaledTime - OpenedAt)) : 0f;
    }

    /// <summary>
    /// 選單發出的事件（之後聲音那邊會接上去播短音）：移動（包括調整數值、換分頁）、確認、返回。
    /// 這一輪不做聲音。計數給測試看。
    /// </summary>
    public static class MenuEvents
    {
        public static event Action Moved;
        public static event Action Confirmed;
        public static event Action Backed;

        public static int MovedCount { get; private set; }
        public static int ConfirmedCount { get; private set; }
        public static int BackedCount { get; private set; }

        internal static void RaiseMoved()
        {
            MovedCount++;
            Moved?.Invoke();
        }

        internal static void RaiseConfirmed()
        {
            ConfirmedCount++;
            Confirmed?.Invoke();
        }

        internal static void RaiseBacked()
        {
            BackedCount++;
            Backed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Moved = null;
            Confirmed = null;
            Backed = null;
            MovedCount = ConfirmedCount = BackedCount = 0;
        }
    }

    /// <summary>
    /// 選單的狀態和操作邏輯：一疊畫面＋一個對話框。上下移動、左右調整、確認、返回、換分頁。
    /// 畫面（桌面的 uGUI、VR 的世界空間面板）只讀它、把輸入轉成 <see cref="MenuCommand"/> 交給它。
    /// </summary>
    public sealed class MenuController
    {
        readonly List<MenuScreen> _stack = new List<MenuScreen>();

        /// <summary>在最底層按返回時（暫停選單：回到遊戲；標題：沒有動作）。</summary>
        public Action OnBackAtRoot;

        /// <summary>畫面的結構改了（換畫面、換分頁、對話框、項目重建）：畫面要重新排。</summary>
        public int StructureVersion { get; private set; }

        public MenuScreen Current => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;
        public MenuScreen Root => _stack.Count > 0 ? _stack[0] : null;
        public int Depth => _stack.Count;
        public MenuDialog Dialog { get; private set; }
        public IReadOnlyList<MenuScreen> Stack => _stack;

        void Bump() => StructureVersion++;

        /// <summary>換掉整疊，從這個畫面開始（每一層的 OnLeave 都會呼叫）。</summary>
        public void SetRoot(MenuScreen screen)
        {
            while (_stack.Count > 0)
            {
                MenuScreen top = _stack[_stack.Count - 1];
                _stack.RemoveAt(_stack.Count - 1);
                top.OnLeave?.Invoke();
            }
            Dialog = null;
            Push(screen);
        }

        /// <summary>整疊清掉（每一層的 OnLeave 都會呼叫，例如設定存檔）。暫停選單關上、回主選單時用。</summary>
        public void Clear()
        {
            while (_stack.Count > 0)
            {
                MenuScreen top = _stack[_stack.Count - 1];
                _stack.RemoveAt(_stack.Count - 1);
                top.OnLeave?.Invoke();
            }
            Dialog = null;
            Bump();
        }

        public void Push(MenuScreen screen)
        {
            if (screen == null) return;
            Rebuild(screen, keepFocus: false);
            _stack.Add(screen);
            Bump();
        }

        /// <summary>回上一層（在最底層時不動）。</summary>
        public void Pop()
        {
            if (_stack.Count <= 1) return;
            MenuScreen top = _stack[_stack.Count - 1];
            _stack.RemoveAt(_stack.Count - 1);
            top.OnLeave?.Invoke();
            if (Current != null) Rebuild(Current, keepFocus: true);
            Bump();
        }

        /// <summary>重新建目前畫面的項目（語言換了、清單變了）。焦點盡量留在同一個項目上。</summary>
        public void Refresh()
        {
            if (Current != null) Rebuild(Current, keepFocus: true);
            Bump();
        }

        static void Rebuild(MenuScreen screen, bool keepFocus)
        {
            string focusedId = keepFocus && screen.FocusedItem != null ? screen.FocusedItem.Id : null;
            MenuTab tab = screen.CurrentTab;
            List<MenuItem> items = tab != null && tab.Build != null ? tab.Build() : screen.Build != null ? screen.Build() : screen.Items;
            screen.Items = items ?? new List<MenuItem>();
            int index = focusedId != null ? screen.IndexOf(focusedId) : -1;
            screen.Focus = index >= 0 && screen.Items[index].Selectable ? index : FirstSelectable(screen.Items);
        }

        static int FirstSelectable(List<MenuItem> items)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i].Selectable) return i;
            return -1;
        }

        public void ShowDialog(MenuDialog dialog)
        {
            if (dialog == null) return;
            dialog.OpenedAt = Time.unscaledTime;
            if (dialog.Focus < 0 || dialog.Focus >= dialog.Buttons.Count) dialog.Focus = 0;
            Dialog = dialog;
            Bump();
        }

        public void CloseDialog()
        {
            if (Dialog == null) return;
            Dialog = null;
            Bump();
        }

        /// <summary>每一幀呼叫（對話框的時限）。</summary>
        public void Tick()
        {
            MenuDialog dialog = Dialog;
            if (dialog == null || dialog.TimeoutSeconds <= 0f || dialog.SecondsLeft > 0f) return;
            CloseDialog();
            dialog.OnTimeout?.Invoke();
        }

        /// <summary>執行一個操作。有發生事情回傳 true。</summary>
        public bool Execute(MenuCommand command)
        {
            if (Dialog != null) return HandleDialog(command);
            MenuScreen screen = Current;
            if (screen == null) return false;
            switch (command)
            {
                case MenuCommand.Up: return MoveFocus(-1);
                case MenuCommand.Down: return MoveFocus(1);
                case MenuCommand.Left: return screen.FocusedItem != null && screen.FocusedItem.Adjustable && Adjust(screen.Focus, -1);
                case MenuCommand.Right: return screen.FocusedItem != null && screen.FocusedItem.Adjustable && Adjust(screen.Focus, 1);
                case MenuCommand.Confirm: return Activate(screen.Focus);
                case MenuCommand.Back:
                    GoBack();
                    return true;
                case MenuCommand.PrevTab: return screen.Tabs != null && SelectTab(screen.TabIndex - 1);
                case MenuCommand.NextTab: return screen.Tabs != null && SelectTab(screen.TabIndex + 1);
                default: return false;
            }
        }

        bool HandleDialog(MenuCommand command)
        {
            MenuDialog dialog = Dialog;
            int count = dialog.Buttons.Count;
            switch (command)
            {
                case MenuCommand.Left:
                case MenuCommand.Up:
                    if (count == 0) return false;
                    dialog.Focus = (dialog.Focus - 1 + count) % count;
                    MenuEvents.RaiseMoved();
                    return true;
                case MenuCommand.Right:
                case MenuCommand.Down:
                    if (count == 0) return false;
                    dialog.Focus = (dialog.Focus + 1) % count;
                    MenuEvents.RaiseMoved();
                    return true;
                case MenuCommand.Confirm:
                    return ActivateDialogButton(dialog.Focus);
                case MenuCommand.Back:
                    MenuEvents.RaiseBacked();
                    CloseDialog();
                    dialog.OnCancel?.Invoke();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>按下對話框的某個按鈕（滑鼠、VR 用）。</summary>
        public bool ActivateDialogButton(int index)
        {
            MenuDialog dialog = Dialog;
            if (dialog == null || index < 0 || index >= dialog.Buttons.Count) return false;
            MenuItem button = dialog.Buttons[index];
            if (!button.IsEnabled) return false;
            dialog.Focus = index;
            MenuEvents.RaiseConfirmed();
            CloseDialog();
            button.Run?.Invoke();
            return true;
        }

        public void FocusDialogButton(int index)
        {
            MenuDialog dialog = Dialog;
            if (dialog == null || index < 0 || index >= dialog.Buttons.Count || dialog.Focus == index) return;
            dialog.Focus = index;
            MenuEvents.RaiseMoved();
        }

        /// <summary>焦點往上（-1）或往下（1）移到下一個能選的項目（頭尾相接）。</summary>
        public bool MoveFocus(int direction)
        {
            MenuScreen screen = Current;
            if (screen == null || screen.Items.Count == 0) return false;
            int count = screen.Items.Count;
            int start = screen.Focus < 0 ? (direction > 0 ? -1 : count) : screen.Focus;
            for (int step = 1; step <= count; step++)
            {
                int i = ((start + direction * step) % count + count) % count;
                if (!screen.Items[i].Selectable) continue;
                if (i == screen.Focus) return false;
                screen.Focus = i;
                MenuEvents.RaiseMoved();
                return true;
            }
            return false;
        }

        /// <summary>直接選到某一行（滑鼠移過去、VR 指著）。</summary>
        public bool SetFocus(int index)
        {
            MenuScreen screen = Current;
            if (screen == null || index < 0 || index >= screen.Items.Count || !screen.Items[index].Selectable || screen.Focus == index) return false;
            screen.Focus = index;
            MenuEvents.RaiseMoved();
            return true;
        }

        public bool SetFocus(string itemId)
        {
            MenuScreen screen = Current;
            return screen != null && SetFocus(screen.IndexOf(itemId));
        }

        /// <summary>確認某一行：動作就執行、開關就切換、選項換下一個。不能按的不做事。</summary>
        public bool Activate(int index)
        {
            MenuScreen screen = Current;
            if (screen == null || index < 0 || index >= screen.Items.Count) return false;
            MenuItem item = screen.Items[index];
            if (!item.Selectable || !item.IsEnabled) return false;
            screen.Focus = index;
            switch (item.Kind)
            {
                case MenuItemKind.Action:
                    MenuEvents.RaiseConfirmed();
                    item.Run?.Invoke();
                    return true;
                case MenuItemKind.Toggle:
                    if (item.GetBool == null || item.SetBool == null) return false;
                    MenuEvents.RaiseConfirmed();
                    item.SetBool(!item.GetBool());
                    return true;
                case MenuItemKind.Choice:
                    MenuEvents.RaiseConfirmed();
                    return StepChoice(item, 1);
                default:
                    return false;
            }
        }

        public bool Activate(string itemId)
        {
            MenuScreen screen = Current;
            return screen != null && Activate(screen.IndexOf(itemId));
        }

        /// <summary>左右調整某一行：數值加減一格、選項換前一個／下一個、開關設成關／開。</summary>
        public bool Adjust(int index, int direction)
        {
            MenuScreen screen = Current;
            if (screen == null || index < 0 || index >= screen.Items.Count) return false;
            MenuItem item = screen.Items[index];
            if (!item.Adjustable || !item.IsEnabled) return false;
            screen.Focus = index;
            switch (item.Kind)
            {
                case MenuItemKind.Slider:
                    if (item.GetInt == null || item.SetInt == null) return false;
                    int now = item.GetInt();
                    int next = Mathf.Clamp(now + direction * Math.Max(1, item.Step), item.Min, item.Max);
                    if (next == now) return false;
                    item.SetInt(next);
                    MenuEvents.RaiseMoved();
                    return true;
                case MenuItemKind.Choice:
                    if (!StepChoice(item, direction)) return false;
                    MenuEvents.RaiseMoved();
                    return true;
                case MenuItemKind.Toggle:
                    if (item.GetBool == null || item.SetBool == null) return false;
                    bool wanted = direction > 0;
                    if (item.GetBool() == wanted) return false;
                    item.SetBool(wanted);
                    MenuEvents.RaiseMoved();
                    return true;
                default:
                    return false;
            }
        }

        public bool Adjust(string itemId, int direction)
        {
            MenuScreen screen = Current;
            return screen != null && Adjust(screen.IndexOf(itemId), direction);
        }

        /// <summary>數值設到範圍裡的某個位置（滑鼠點、拖拉數值條；0–1）。</summary>
        public bool SetSliderFraction(int index, float fraction)
        {
            MenuScreen screen = Current;
            if (screen == null || index < 0 || index >= screen.Items.Count) return false;
            MenuItem item = screen.Items[index];
            if (item.Kind != MenuItemKind.Slider || !item.IsEnabled || item.GetInt == null || item.SetInt == null) return false;
            screen.Focus = index;
            int step = Math.Max(1, item.Step);
            int raw = item.Min + Mathf.RoundToInt(Mathf.Clamp01(fraction) * (item.Max - item.Min) / step) * step;
            int value = Mathf.Clamp(raw, item.Min, item.Max);
            if (value == item.GetInt()) return false;
            item.SetInt(value);
            MenuEvents.RaiseMoved();
            return true;
        }

        static bool StepChoice(MenuItem item, int direction)
        {
            IReadOnlyList<string> options = item.Options != null ? item.Options() : null;
            if (options == null || options.Count == 0 || item.GetIndex == null || item.SetIndex == null) return false;
            int now = item.GetIndex();
            int next = now < 0 ? 0 : ((now + direction) % options.Count + options.Count) % options.Count;
            if (next == now) return false;
            item.SetIndex(next);
            return true;
        }

        /// <summary>換分頁（頭尾相接）。</summary>
        public bool SelectTab(int index)
        {
            MenuScreen screen = Current;
            if (screen == null || screen.Tabs == null || screen.Tabs.Count == 0) return false;
            int count = screen.Tabs.Count;
            index = (index % count + count) % count;
            if (index == screen.TabIndex) return false;
            screen.TabIndex = index;
            Rebuild(screen, keepFocus: false);
            Bump();
            MenuEvents.RaiseMoved();
            return true;
        }

        public bool SelectTab(string tabId)
        {
            MenuScreen screen = Current;
            if (screen == null || screen.Tabs == null) return false;
            return SelectTab(screen.Tabs.FindIndex(t => t.Id == tabId));
        }

        /// <summary>返回：對話框 → 關掉；畫面有自己的返回 → 用它；不是最底層 → 回上一層；最底層 → <see cref="OnBackAtRoot"/>。</summary>
        public void GoBack()
        {
            if (Dialog != null)
            {
                HandleDialog(MenuCommand.Back);
                return;
            }
            MenuScreen screen = Current;
            if (screen == null) return;
            MenuEvents.RaiseBacked();
            if (screen.OnBack != null) screen.OnBack();
            else if (_stack.Count > 1) Pop();
            else OnBackAtRoot?.Invoke();
        }
    }
}
