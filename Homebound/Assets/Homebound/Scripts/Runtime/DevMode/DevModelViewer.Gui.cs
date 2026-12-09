using System;
using System.IO;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 開發者模式視窗的畫面（IMGUI，和除錯面板同一種）。左：選檔／已採用的清單；中：展示台（拖曳旋轉、滾輪拉近、右鍵拖曳上下）；
    /// 右：檔案、授權、模型的檢查（和現在的她並排）、檢查表和採用、在遊戲裡試穿。
    /// 按鈕按下去時只記下要做的事，下一幀的 Update 才做（IMGUI 每一幀會跑好幾次，版面在同一幀裡不能變）。
    /// </summary>
    public sealed partial class DevModelViewer
    {
        enum LeftTab
        {
            Files,
            Adopted,
        }

        const string PathControl = "devmode_path";
        const string FilterControl = "devmode_filter";
        const string NameControl = "devmode_name";

        LeftTab _tab = LeftTab.Files;
        string _pathField = string.Empty;
        string _selectedPath;
        bool _showRecent;
        Vector2 _listScroll;
        Vector2 _adoptedScroll;
        Vector2 _infoScroll;
        bool _dragging;
        int _dragButton;
        string _confirmUnadopt;

        // 檢查表和名稱（跟著展示台上的檔）
        string _formForPath;
        string _formForSha;
        string _formName = string.Empty;
        OutfitChecklist _form = new OutfitChecklist();
        string _formEditingId;

        // 現在的她的數字（她換了才重新量）
        CharacterActor _heroineStatsFor;
        ModelStats _heroineStats;
        bool _heroineStatsSeated;

        void OnGUI()
        {
            if (!IsOpen) return;
            DevModeStyles.Ensure();
            GUI.depth = -100;
            Vector2 screen = UiScale.Apply();
            HandleKeys();
            if (Collapsed)
            {
                DrawCollapsed(screen);
                return;
            }
            float m = DevModeSpec.WindowMargin;
            var area = new Rect(m, m, screen.x - m * 2f, screen.y - m * 2f);
            GUI.Box(area, GUIContent.none, DevModeStyles.Panel);
            var header = new Rect(area.x + 12f, area.y + 8f, area.width - 24f, 30f);
            DrawHeader(header);
            float top = header.yMax + 6f;
            float height = area.yMax - 10f - top;
            // 一般的畫面左右欄有最小寬度；很窄的畫面（例如筆電放大 150%）照比例分，中間的展示台至少留三分之一
            float leftWidth = Mathf.Min(Mathf.Max(340f, area.width * DevModeSpec.LeftColumnShare), area.width * 0.3f);
            float rightWidth = Mathf.Min(Mathf.Max(400f, area.width * DevModeSpec.RightColumnShare), area.width * 0.36f);
            var left = new Rect(area.x + 12f, top, leftWidth, height);
            var right = new Rect(area.xMax - 12f - rightWidth, top, rightWidth, height);
            var center = new Rect(left.xMax + 12f, top, right.xMin - 12f - (left.xMax + 12f), height);
            DrawLeft(left);
            DrawCenter(center);
            DrawRight(right);
            if (_confirmUnadopt != null) DrawConfirm(area);
        }

        void HandleKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.Escape)
            {
                if (_confirmUnadopt != null) _confirmUnadopt = null;
                else if (!string.IsNullOrEmpty(GUI.GetNameOfFocusedControl())) GUI.FocusControl(null);
                else Later(Close);
                e.Use();
                return;
            }
            if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == PathControl)
            {
                string typed = _pathField;
                Later(() => OpenTyped(typed));
                e.Use();
            }
        }

        void OpenTyped(string typed)
        {
            string file = _browser.Open(typed);
            _pathField = _browser.AtComputer ? string.Empty : _browser.CurrentFolder;
            if (file != null) LoadFile(file);
        }

        // ================================================================ 上面一條

        void DrawHeader(Rect r)
        {
            GUILayout.BeginArea(r);
            GUILayout.BeginHorizontal();
            GUILayout.Label("開發者模式：選模型", DevModeStyles.Title, GUILayout.ExpandWidth(false));
            GUILayout.Space(14f);
            GUILayout.Label("遊戲暫停中。這裡只看、只複製你選的檔，不上傳、不連網路。", DevModeStyles.Small, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            DrawTryOnStatus(false);
            if (GUILayout.Button("收起來看遊戲畫面", DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(() => SetCollapsed(true));
            if (GUILayout.Button($"關閉（{DevModeSpec.HotkeyText}）", DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(Close);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawCollapsed(Vector2 screen)
        {
            var r = new Rect(DevModeSpec.WindowMargin, DevModeSpec.WindowMargin, screen.x - DevModeSpec.WindowMargin * 2f, 42f);
            GUI.Box(r, GUIContent.none, DevModeStyles.Panel);
            GUILayout.BeginArea(new Rect(r.x + 10f, r.y + 6f, r.width - 20f, r.height - 8f));
            GUILayout.BeginHorizontal();
            GUILayout.Label("開發者模式（遊戲暫停中）", DevModeStyles.Header, GUILayout.ExpandWidth(false));
            GUILayout.Space(10f);
            DrawTryOnStatus(true);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("展開", DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(() => SetCollapsed(false));
            if (GUILayout.Button($"關閉（{DevModeSpec.HotkeyText}）", DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(Close);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawTryOnStatus(bool withRevert)
        {
            string active = HeroineTryOn.ActivePath;
            if (_tryOn.Busy) GUILayout.Label("她正在換裝…", DevModeStyles.Caution, GUILayout.ExpandWidth(false));
            else if (active != null)
            {
                GUILayout.Label("試穿中：" + Path.GetFileName(active), DevModeStyles.Caution, GUILayout.ExpandWidth(false));
                if (withRevert && GUILayout.Button("換回原本的", DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(RevertTryOn);
            }
            GUILayout.Space(8f);
        }

        // ================================================================ 左：選檔／已採用

        void DrawLeft(Rect r)
        {
            GUILayout.BeginArea(r);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("選檔", _tab == LeftTab.Files ? DevModeStyles.TabSelected : DevModeStyles.Tab)) _tab = LeftTab.Files;
            int count = _catalog != null ? _catalog.Entries.Count : 0;
            if (GUILayout.Button($"已採用（{count}）", _tab == LeftTab.Adopted ? DevModeStyles.TabSelected : DevModeStyles.Tab)) _tab = LeftTab.Adopted;
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            if (_tab == LeftTab.Files) DrawFiles();
            else DrawAdopted();
            GUILayout.EndArea();
        }

        void DrawFiles()
        {
            GUILayout.Label("貼上資料夾或 .vrm 檔的完整路徑，按 Enter 或「前往」：", DevModeStyles.Small);
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName(PathControl);
            _pathField = GUILayout.TextField(_pathField ?? string.Empty, DevModeStyles.Field, GUILayout.MinWidth(120f));
            if (GUILayout.Button("前往", DevModeStyles.Button, GUILayout.ExpandWidth(false)))
            {
                string typed = _pathField;
                Later(() => OpenTyped(typed));
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("上一層", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false)))
                Later(() =>
                {
                    _browser.GoUp();
                    _pathField = _browser.CurrentFolder;
                });
            if (GUILayout.Button("StreamingAssets/Characters", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false)))
                Later(() =>
                {
                    _browser.Navigate(DefaultFolder);
                    _pathField = _browser.CurrentFolder;
                });
            if (GUILayout.Button(_showRecent ? "最近用過 ▲" : "最近用過 ▼", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) _showRecent = !_showRecent;
            GUILayout.EndHorizontal();
            if (_showRecent)
            {
                if (DevModePrefs.RecentFolders.Count == 0) GUILayout.Label("（還沒有）", DevModeStyles.Small);
                foreach (string folder in DevModePrefs.RecentFolders)
                {
                    string f = folder;
                    if (GUILayout.Button(f, DevModeStyles.Row))
                        Later(() =>
                        {
                            _browser.Navigate(f);
                            _pathField = _browser.CurrentFolder;
                            _showRecent = false;
                        });
                }
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("篩選", DevModeStyles.Label, GUILayout.ExpandWidth(false));
            GUI.SetNextControlName(FilterControl);
            string filter = GUILayout.TextField(_browser.Filter, DevModeStyles.Field, GUILayout.MinWidth(80f));
            if (filter != _browser.Filter)
            {
                string f = filter;
                Later(() => _browser.Filter = f);
            }
            bool byName = _browser.Sort == VrmFileBrowser.SortMode.Name;
            string arrow = _browser.Descending ? "↓" : "↑";
            if (GUILayout.Button(byName ? "名稱 " + arrow : "名稱", byName ? DevModeStyles.Selected : DevModeStyles.SmallButton, GUILayout.ExpandWidth(false)))
                Later(() =>
                {
                    if (_browser.Sort == VrmFileBrowser.SortMode.Name) _browser.Descending = !_browser.Descending;
                    else _browser.Sort = VrmFileBrowser.SortMode.Name;
                });
            if (GUILayout.Button(!byName ? "日期 " + arrow : "日期", !byName ? DevModeStyles.Selected : DevModeStyles.SmallButton, GUILayout.ExpandWidth(false)))
                Later(() =>
                {
                    if (_browser.Sort == VrmFileBrowser.SortMode.Date) _browser.Descending = !_browser.Descending;
                    else _browser.Sort = VrmFileBrowser.SortMode.Date;
                });
            GUILayout.EndHorizontal();

            GUILayout.Label(_browser.AtComputer ? "電腦（所有磁碟機）" : $"{_browser.CurrentFolder}　（.vrm 檔 {_browser.VrmCount} 個）", DevModeStyles.SmallWrap);
            if (!string.IsNullOrEmpty(_browser.Message)) GUILayout.Label(_browser.Message, DevModeStyles.Caution);

            _listScroll = GUILayout.BeginScrollView(_listScroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            if (_browser.Entries.Count == 0) GUILayout.Label(_browser.Filter.Length > 0 ? "（沒有符合篩選的項目）" : "（這個資料夾裡沒有子資料夾或 .vrm 檔）", DevModeStyles.Small);
            foreach (VrmFileBrowser.Entry entry in _browser.Entries)
            {
                VrmFileBrowser.Entry e = entry;
                GUILayout.BeginHorizontal();
                if (e.IsFolder)
                {
                    if (GUILayout.Button((e.IsDrive ? "〔磁碟機〕" : "〔資料夾〕") + e.Name, DevModeStyles.Row, GUILayout.ExpandWidth(true)))
                        Later(() =>
                        {
                            _browser.Navigate(e.FullPath);
                            _pathField = _browser.CurrentFolder;
                        });
                }
                else
                {
                    bool selected = string.Equals(e.FullPath, _selectedPath, StringComparison.OrdinalIgnoreCase);
                    if (GUILayout.Button(e.Name, selected ? DevModeStyles.RowSelected : DevModeStyles.Row, GUILayout.ExpandWidth(true)))
                        Later(() => LoadFile(e.FullPath));
                    GUILayout.Label($"{VrmFileBrowser.FormatSize(e.Size)}　{e.Modified:yyyy-MM-dd HH:mm}", DevModeStyles.RowRight, GUILayout.ExpandWidth(false));
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            if (!string.IsNullOrEmpty(DevModePrefs.LastProblem)) GUILayout.Label(DevModePrefs.LastProblem, DevModeStyles.SmallWrap);
        }

        void DrawAdopted()
        {
            GUILayout.Label("採用的檔放在：", DevModeStyles.Small);
            GUILayout.Label(_catalog != null ? _catalog.Folder : OutfitsFolder, DevModeStyles.SmallWrap);
            if (_catalog != null && !string.IsNullOrEmpty(_catalog.Problem)) GUILayout.Label(_catalog.Problem, DevModeStyles.Conflict);
            if (GUILayout.Button("重新讀清單", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) Later(ReloadCatalog);
            _adoptedScroll = GUILayout.BeginScrollView(_adoptedScroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            if (_catalog == null || _catalog.Entries.Count == 0) GUILayout.Label("（還沒有採用任何模型）", DevModeStyles.Small);
            else
                foreach (OutfitEntry entry in _catalog.Entries)
                {
                    OutfitEntry e = entry;
                    string path = _catalog.FullPathOf(e);
                    bool exists = File.Exists(path);
                    GUILayout.BeginVertical(DevModeStyles.Section);
                    GUILayout.Label($"{e.displayName}　（{e.id}）", DevModeStyles.Header);
                    GUILayout.Label($"原本的檔名：{e.originalFileName}　{VrmFileBrowser.FormatSize(e.sizeBytes)}", DevModeStyles.SmallWrap);
                    GUILayout.Label($"採用：{LocalTime(e.adoptedAtUtc)}　用途：{UsesText(e.checklist)}", DevModeStyles.SmallWrap);
                    if (!exists) GUILayout.Label("檔案不見了：" + e.file, DevModeStyles.Conflict);
                    GUILayout.BeginHorizontal();
                    GUI.enabled = exists;
                    if (GUILayout.Button("在展示台看", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) Later(() => LoadFile(path));
                    GUI.enabled = _catalog != null && !_catalog.ReadOnly;
                    if (GUILayout.Button("取消採用", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) _confirmUnadopt = e.id;
                    GUI.enabled = true;
                    GUILayout.EndHorizontal();
                    GUILayout.EndVertical();
                }
            GUILayout.EndScrollView();
        }

        /// <summary>approved.json 裡的時間是 UTC：畫面上換成這台電腦的時間。</summary>
        static string LocalTime(string utc)
        {
            return DateTime.TryParse(utc, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out DateTime t)
                ? t.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
                : utc;
        }

        static string UsesText(OutfitChecklist c)
        {
            if (c == null || c.uses == null || c.uses.Count == 0) return "（沒選）";
            var names = new System.Collections.Generic.List<string>();
            foreach (string u in c.uses) names.Add(OutfitChecklist.UseName(u));
            string text = string.Join("、", names);
            if (c.Has(OutfitChecklist.UseOther) && !string.IsNullOrEmpty(c.otherNote)) text += $"（{c.otherNote}）";
            return text;
        }

        void DrawConfirm(Rect area)
        {
            OutfitEntry entry = _catalog != null ? _catalog.FindById(_confirmUnadopt) : null;
            if (entry == null)
            {
                _confirmUnadopt = null;
                return;
            }
            var r = new Rect(area.center.x - 260f, area.center.y - 80f, 520f, 160f);
            GUI.Box(r, GUIContent.none, DevModeStyles.Panel);
            GUI.Box(r, GUIContent.none, DevModeStyles.Panel);
            GUILayout.BeginArea(new Rect(r.x + 16f, r.y + 14f, r.width - 32f, r.height - 24f));
            GUILayout.Label($"取消採用「{entry.displayName}」（{entry.id}）？", DevModeStyles.Title);
            GUILayout.Label($"會從清單拿掉，並刪掉複製過來的 {entry.file}。你原本的檔（{entry.originalFileName}）不會動。", DevModeStyles.Wrap);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            string id = entry.id;
            if (GUILayout.Button("確定取消採用", DevModeStyles.Button, GUILayout.ExpandWidth(false)))
            {
                _confirmUnadopt = null;
                Later(() => Unadopt(id));
            }
            if (GUILayout.Button("不要", DevModeStyles.Button, GUILayout.ExpandWidth(false))) _confirmUnadopt = null;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // ================================================================ 中：展示台

        void DrawCenter(Rect r)
        {
            const float controls = 112f;
            var view = new Rect(r.x, r.y, r.width, Mathf.Max(120f, r.height - controls));
            ModelShowcase showcase = _showcase;
            if (showcase == null) return;
            Event e = Event.current;
            if (e.type == EventType.Repaint)
            {
                float scale = UiScale.Current;
                showcase.EnsureTarget(Mathf.RoundToInt(view.width * scale), Mathf.RoundToInt(view.height * scale));
                if (showcase.Target != null) GUI.DrawTexture(view, showcase.Target, ScaleMode.StretchToFill, false);
            }
            HandleViewMouse(view, e, showcase);

            // 狀態（載入中、失敗）
            string status = null;
            GUIStyle statusStyle = DevModeStyles.Center;
            switch (showcase.State)
            {
                case ShowcaseState.Empty:
                    status = "從左邊選一個 .vrm 檔";
                    break;
                case ShowcaseState.Loading:
                    status = $"載入中…　{Path.GetFileName(showcase.LoadingPath)}　{showcase.LoadingSeconds:F1} 秒";
                    break;
                case ShowcaseState.Failed:
                    status = showcase.Message;
                    statusStyle = DevModeStyles.Conflict;
                    break;
            }
            if (status != null)
            {
                var box = new Rect(view.x + 20f, view.y + view.height * 0.4f, view.width - 40f, 70f);
                GUI.Box(box, GUIContent.none, DevModeStyles.Panel);
                GUI.Label(new Rect(box.x + 10f, box.y + 6f, box.width - 20f, box.height - 12f), status, statusStyle);
            }
            else if (showcase.Model != null)
            {
                GUI.Label(new Rect(view.x + 8f, view.y + 6f, view.width - 16f, 22f),
                    $"{showcase.Model.FileName}　載入 {showcase.Model.LoadSeconds:F1} 秒　身高 {showcase.Model.Stats.HeightMeters:F2} 公尺（刻度尺每格 10 公分，橘線 1.6 公尺）", DevModeStyles.Small);
            }

            GUILayout.BeginArea(new Rect(r.x, view.yMax + 6f, r.width, controls - 6f));
            GUILayout.BeginHorizontal();
            GUILayout.Label("視角", DevModeStyles.Label, GUILayout.Width(40f));
            ViewButton(showcase, ShowcaseView.Front, "正面");
            ViewButton(showcase, ShowcaseView.Back, "背面");
            ViewButton(showcase, ShowcaseView.Side, "側面");
            ViewButton(showcase, ShowcaseView.Face, "臉的特寫");
            ViewButton(showcase, ShowcaseView.FullBody, "全身");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("姿勢", DevModeStyles.Label, GUILayout.Width(40f));
            PoseButton(showcase, ShowcasePose.Stand, "站著");
            PoseButton(showcase, ShowcasePose.Sit, "坐著（電車座位）");
            GUI.enabled = showcase.HasWalk;
            PoseButton(showcase, ShowcasePose.Walk, showcase.HasWalk ? "走路" : "走路（沒有動畫）");
            GUI.enabled = true;
            GUILayout.Space(12f);
            GUILayout.Label("表情", DevModeStyles.Label, GUILayout.ExpandWidth(false));
            GUI.enabled = showcase.Model != null;
            if (GUILayout.Button(ExpressionName(showcase.Expression) + " ▶", DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(() => showcase.NextExpression());
            bool auto = GUILayout.Toggle(showcase.AutoExpressions, "自動輪流", DevModeStyles.Toggle, GUILayout.ExpandWidth(false));
            if (auto != showcase.AutoExpressions) showcase.AutoExpressions = auto;
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("鏡頭", DevModeStyles.Label, GUILayout.Width(40f));
            if (GUILayout.RepeatButton("拉近", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) showcase.Zoom(0.03f);
            if (GUILayout.RepeatButton("拉遠", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) showcase.Zoom(-0.03f);
            if (GUILayout.RepeatButton("視點上", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) showcase.MoveTarget(0.01f);
            if (GUILayout.RepeatButton("視點下", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) showcase.MoveTarget(-0.01f);
            if (GUILayout.RepeatButton("◀", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) showcase.Orbit(-1.5f, 0f);
            if (GUILayout.RepeatButton("▶", DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) showcase.Orbit(1.5f, 0f);
            GUILayout.Label("（滑鼠：左鍵拖曳旋轉、滾輪拉近、右鍵拖曳上下）", DevModeStyles.Small);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void ViewButton(ModelShowcase showcase, ShowcaseView view, string label)
        {
            if (GUILayout.Button(label, showcase.View == view ? DevModeStyles.Selected : DevModeStyles.Button, GUILayout.ExpandWidth(false)))
                Later(() => showcase.ApplyView(view));
        }

        void PoseButton(ModelShowcase showcase, ShowcasePose pose, string label)
        {
            if (GUILayout.Button(label, showcase.Pose == pose ? DevModeStyles.Selected : DevModeStyles.Button, GUILayout.ExpandWidth(false)))
                Later(() => showcase.SetPose(pose));
        }

        void HandleViewMouse(Rect view, Event e, ModelShowcase showcase)
        {
            switch (e.type)
            {
                case EventType.MouseDown:
                    if (!view.Contains(e.mousePosition)) return;
                    _dragging = true;
                    _dragButton = e.button;
                    GUI.FocusControl(null);
                    e.Use();
                    break;
                case EventType.MouseDrag:
                    if (!_dragging) return;
                    if (_dragButton == 0) showcase.Orbit(e.delta.x * 0.4f, e.delta.y * 0.3f);
                    else showcase.MoveTarget(e.delta.y * 0.0025f * Mathf.Max(0.5f, showcase.Distance));
                    e.Use();
                    break;
                case EventType.MouseUp:
                    if (_dragging)
                    {
                        _dragging = false;
                        e.Use();
                    }
                    break;
                case EventType.ScrollWheel:
                    if (!view.Contains(e.mousePosition)) return;
                    showcase.Zoom(-e.delta.y * 0.06f);
                    e.Use();
                    break;
            }
        }

        static string ExpressionName(FaceExpression expression)
        {
            switch (expression)
            {
                case FaceExpression.Happy: return "開心";
                case FaceExpression.Surprised: return "驚訝";
                case FaceExpression.Sad: return "難過";
                case FaceExpression.Angry: return "生氣";
                case FaceExpression.Relaxed: return "放鬆";
                default: return "平常";
            }
        }

        // ================================================================ 右：資訊、檢查、採用、試穿

        void DrawRight(Rect r)
        {
            GUILayout.BeginArea(r);
            _infoScroll = GUILayout.BeginScrollView(_infoScroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            ShowcaseModel model = _showcase != null ? _showcase.Model : null;
            if (!string.IsNullOrEmpty(Notice))
            {
                GUILayout.BeginVertical(DevModeStyles.CautionBox);
                GUILayout.Label(Notice, DevModeStyles.Wrap);
                GUILayout.EndVertical();
            }
            if (model == null)
            {
                GUILayout.BeginVertical(DevModeStyles.Section);
                GUILayout.Label("怎麼用", DevModeStyles.Header);
                GUILayout.Label("1. 左邊選一個 .vrm 檔（或貼上完整路徑），中間的展示台會載入它。", DevModeStyles.Wrap);
                GUILayout.Label("2. 看授權和模型的檢查，換姿勢、視角、表情看看。", DevModeStyles.Wrap);
                GUILayout.Label("3. 覺得可以就填名稱、勾檢查表，按「採用這個模型」：檔案會複製到採用的資料夾，之後只處理那裡的檔。", DevModeStyles.Wrap);
                GUILayout.Label("4. 想看她穿在遊戲裡的樣子：按「在現在的場景換上這個模型」，再關掉視窗走過去看。", DevModeStyles.Wrap);
                GUILayout.EndVertical();
                DrawTryOn(null);
            }
            else
            {
                DrawFileInfo(model);
                DrawLicense(model.License);
                DrawChecks(model);
                DrawAdoptForm(model);
                DrawTryOn(model);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawFileInfo(ShowcaseModel model)
        {
            GUILayout.BeginVertical(DevModeStyles.Section);
            GUILayout.Label("檔案", DevModeStyles.Header);
            GUILayout.Label($"{model.FileName}　{VrmFileBrowser.FormatSize(model.SizeBytes)}　載入 {model.LoadSeconds:F1} 秒", DevModeStyles.Wrap);
            string sha = model.Sha256 != null ? model.Sha256.Substring(0, 16) + "…" : "（計算中）";
            OutfitEntry adopted = model.Sha256 != null && _catalog != null ? _catalog.FindBySha256(model.Sha256) : null;
            GUILayout.Label($"SHA-256：{sha}", DevModeStyles.Small);
            if (adopted != null) GUILayout.Label($"已經採用過：{adopted.id}「{adopted.displayName}」", DevModeStyles.Ok);
            foreach (string note in model.Notes) GUILayout.Label(note, DevModeStyles.Caution);
            GUILayout.EndVertical();
        }

        void DrawLicense(ModelLicenseDetails license)
        {
            GUILayout.BeginVertical(DevModeStyles.Section);
            GUILayout.Label("授權（只顯示，能不能用由你判斷）", DevModeStyles.Header);
            if (license == null)
            {
                GUILayout.Label("讀不到", DevModeStyles.Conflict);
                GUILayout.EndVertical();
                return;
            }
            GUILayout.Label($"{license.Format}　名稱：{Or(license.Title)}　版本：{Or(license.Version)}", DevModeStyles.Wrap);
            GUILayout.Label($"作者：{Or(license.Authors)}", DevModeStyles.Wrap);
            if (license.Copyright.Length > 0) GUILayout.Label("著作權：" + license.Copyright, DevModeStyles.SmallWrap);
            if (license.Contact.Length > 0) GUILayout.Label("聯絡方式：" + license.Contact, DevModeStyles.SmallWrap);
            if (license.LicenseUrl.Length > 0) GUILayout.Label("授權網址：" + license.LicenseUrl, DevModeStyles.SmallWrap);
            int conflicts = license.CountOf(LicenseLevel.Conflict), cautions = license.CountOf(LicenseLevel.Caution);
            GUILayout.Label(conflicts > 0 ? $"和這個遊戲的用途有衝突：{conflicts} 項；要注意：{cautions} 項" : $"沒有衝突；要注意：{cautions} 項",
                conflicts > 0 ? DevModeStyles.Conflict : cautions > 0 ? DevModeStyles.Caution : DevModeStyles.Ok);
            foreach (LicenseLine line in license.Lines)
            {
                GUIStyle box = line.Level == LicenseLevel.Conflict ? DevModeStyles.ConflictBox : line.Level == LicenseLevel.Caution ? DevModeStyles.CautionBox : GUIStyle.none;
                GUILayout.BeginVertical(box);
                GUILayout.Label($"{line.Item}：{line.Value}", DevModeStyles.ForLevel(line.Level));
                GUILayout.Label(line.Note, DevModeStyles.SmallWrap);
                GUILayout.EndVertical();
            }
            foreach (string w in license.GameWarnings) GUILayout.Label("遊戲的授權檢查：" + w, DevModeStyles.SmallWrap);
            GUILayout.EndVertical();
        }

        static string Or(string s) => string.IsNullOrEmpty(s) ? "（沒寫）" : s;

        void DrawChecks(ShowcaseModel model)
        {
            ModelStats mine = model.Stats;
            ModelStats hers = HeroineStats(out string herLabel);
            GUILayout.BeginVertical(DevModeStyles.Section);
            GUILayout.Label("模型的基本檢查", DevModeStyles.Header);
            Row3("", "這個模型", herLabel, DevModeStyles.Small);
            Row3("人形", mine.Humanoid ? "是" : "不是", hers != null ? (hers.Humanoid ? "是" : "不是") : "—", mine.Humanoid ? DevModeStyles.Wrap : DevModeStyles.Conflict);
            Row3("必要的骨頭", mine.MissingRequiredBones.Count == 0 ? "齊全（15 根）" : "缺：" + string.Join("、", mine.MissingRequiredBones),
                hers != null ? (hers.MissingRequiredBones.Count == 0 ? "齊全" : "缺 " + hers.MissingRequiredBones.Count) : "—",
                mine.MissingRequiredBones.Count == 0 ? DevModeStyles.Wrap : DevModeStyles.Conflict);
            Row3("建議的骨頭", mine.MissingRecommendedBones.Count == 0 ? "齊全" : "缺：" + string.Join("、", mine.MissingRecommendedBones),
                hers != null ? (hers.MissingRecommendedBones.Count == 0 ? "齊全" : "缺 " + hers.MissingRecommendedBones.Count) : "—",
                mine.MissingRecommendedBones.Count == 0 ? DevModeStyles.Wrap : DevModeStyles.Caution);
            Row3("身高（站姿）", mine.HeightMeasured ? $"{mine.HeightMeters:F2} 公尺" : "量不到",
                hers != null ? (hers.HeightMeasured ? $"{hers.HeightMeters:F2} 公尺" : _heroineStatsSeated ? "她坐著，量不到" : "量不到") : "—", DevModeStyles.Wrap);
            Row3("網格", $"{mine.MeshCount} 個（{mine.RendererCount} 個繪製）", hers != null ? $"{hers.MeshCount} 個" : "—", DevModeStyles.Wrap);
            Row3("材質", $"{mine.MaterialCount} 個：不透明 {mine.Opaque}、剪下 {mine.Cutout}、半透明 {mine.Transparent}",
                hers != null ? $"{hers.MaterialCount} 個：{hers.Opaque}／{hers.Cutout}／{hers.Transparent}" : "—", DevModeStyles.Wrap);
            if (mine.OtherShader > 0)
                Row3("不是 MToon10", $"{mine.OtherShader} 個（{string.Join("、", mine.OtherShaderNames)}）：VR 靠太近時只能完全看不到", hers != null ? hers.OtherShader.ToString() : "—", DevModeStyles.Caution);
            Row3("三角形", mine.Triangles.ToString("N0"), hers != null ? hers.Triangles.ToString("N0") : "—", DevModeStyles.Wrap);
            Row3("貼圖", $"{mine.TextureCount} 張，約 {mine.TextureMegabytes:F0} MB（最大 {mine.LargestTexture} 像素）",
                hers != null ? $"{hers.TextureCount} 張，約 {hers.TextureMegabytes:F0} MB" : "—", mine.TextureMegabytes > 256f ? DevModeStyles.Caution : DevModeStyles.Wrap);
            Row3("遊戲用的表情", mine.MissingGameExpressions.Count == 0 ? "都有（" + string.Join("、", mine.GameExpressions) + "）" : "缺：" + string.Join("、", mine.MissingGameExpressions),
                hers != null ? (hers.MissingGameExpressions.Count == 0 ? "都有" : "缺 " + hers.MissingGameExpressions.Count) : "—",
                mine.MissingGameExpressions.Count == 0 ? DevModeStyles.Wrap : DevModeStyles.Caution);
            Row3("其他表情", $"預設 {mine.PresetNames.Count} 種、自訂 {mine.CustomExpressions} 種", hers != null ? $"{hers.PresetNames.Count}／{hers.CustomExpressions}" : "—", DevModeStyles.Wrap);
            Row3("彈簧骨", mine.SpringChains > 0 ? $"{mine.SpringChains} 串、{mine.SpringJoints} 節、碰撞 {mine.SpringColliders} 個" : "沒有（頭髮、裙子不會擺動）",
                hers != null ? $"{hers.SpringChains} 串" : "—", mine.SpringChains > 0 ? DevModeStyles.Wrap : DevModeStyles.Caution);
            Row3("下身（R16 的裙襬封口）",
                mine.SkirtMaterial != null
                    ? "材質「" + mine.SkirtMaterial + "」名稱含 Bottoms 或 Skirt：遊戲會掛上裙襬封口（VRoid 的褲子也叫 Bottoms）。是裙子的話，用在公共場合前要重跑低角度檢查"
                    : "沒有名稱含 Bottoms 或 Skirt 的材質：如果這套是裙子，遊戲的裙襬封口不會掛上（R16），要先處理",
                hers != null ? (hers.SkirtMaterial != null ? "有" : "沒有") : "—", mine.SkirtMaterial != null ? DevModeStyles.Wrap : DevModeStyles.Caution);
            GUILayout.EndVertical();
        }

        static void Row3(string item, string mine, string hers, GUIStyle style)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(item, DevModeStyles.SmallWrap, GUILayout.Width(96f));
            GUILayout.Label(mine, style, GUILayout.ExpandWidth(true));
            GUILayout.Label(hers, DevModeStyles.SmallWrap, GUILayout.Width(110f));
            GUILayout.EndHorizontal();
        }

        /// <summary>現在場景裡的她的數字（她換了才重新量；坐著時不量身高）。</summary>
        ModelStats HeroineStats(out string label)
        {
            CharacterActor actor = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            if (actor == null)
            {
                label = "現在的她：（還沒出現）";
                return null;
            }
            if (actor.IsPlaceholder)
            {
                label = "現在的她：膠囊（沒有模型檔）";
                return null;
            }
            label = HeroineTryOn.IsActive ? "現在的她（試穿中）" : "現在的她";
            if (_heroineStatsFor != actor || _heroineStats == null)
            {
                bool seated = actor.Body != null && actor.Body.IsSeated;
                _heroineStats = ModelInspector.Inspect(actor.Vrm, measureHeight: !seated);
                _heroineStatsSeated = seated;
                _heroineStatsFor = actor;
            }
            return _heroineStats;
        }

        void DrawAdoptForm(ShowcaseModel model)
        {
            // 換了檔、或雜湊算好了：重新準備表單（已經採用過的檔，帶出原本的名稱和勾選）
            if (_formForPath != model.Path || (_formForSha == null && model.Sha256 != null))
            {
                _formForPath = model.Path;
                _formForSha = model.Sha256;
                _formEditingId = null;
                OutfitEntry adopted = model.Sha256 != null && _catalog != null ? _catalog.FindBySha256(model.Sha256) : null;
                if (adopted != null)
                {
                    _formEditingId = adopted.id;
                    _formName = adopted.displayName;
                    _form = adopted.checklist != null ? adopted.checklist.Clone() : new OutfitChecklist();
                }
                else if (model.Sha256 == null || _formName == null)
                {
                    _formName = string.Empty;
                    _form = new OutfitChecklist();
                }
            }
            GUILayout.BeginVertical(DevModeStyles.Section);
            GUILayout.Label("檢查表（你自己勾，不是程式判斷）", DevModeStyles.Header);
            _form.looksAdult = GUILayout.Toggle(_form.looksAdult, "外觀是成年人", DevModeStyles.Toggle);
            _form.notSchoolUniform = GUILayout.Toggle(_form.notSchoolUniform, "不是學生制服", DevModeStyles.Toggle);
            _form.noNudity = GUILayout.Toggle(_form.noNudity, "沒有裸露", DevModeStyles.Toggle);
            GUILayout.Label("這一款想用在：", DevModeStyles.Label);
            GUILayout.BeginHorizontal();
            foreach (string use in OutfitChecklist.AllUses)
            {
                bool on = GUILayout.Toggle(_form.Has(use), OutfitChecklist.UseName(use), DevModeStyles.Toggle, GUILayout.ExpandWidth(false));
                if (on != _form.Has(use)) _form.Set(use, on);
            }
            GUILayout.EndHorizontal();
            if (_form.Has(OutfitChecklist.UseOther))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("其他：", DevModeStyles.Label, GUILayout.ExpandWidth(false));
                _form.otherNote = GUILayout.TextField(_form.otherNote ?? string.Empty, DevModeStyles.Field);
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label($"名稱（{DevModeSpec.MaxOutfitNameLength} 字以內，例如「米色風衣」）：", DevModeStyles.Label, GUILayout.ExpandWidth(false));
            GUI.SetNextControlName(NameControl);
            _formName = GUILayout.TextField(_formName ?? string.Empty, DevModeStyles.Field);
            GUILayout.EndHorizontal();

            string why = OutfitCatalog.CleanName(_formName, out string nameWhy) == null ? nameWhy : _form.WhyIncomplete();
            if (_catalog != null && _catalog.ReadOnly) why = _catalog.Problem;
            if (model.Sha256 == null) why = "還在算檔案的 SHA-256…";
            if (why != null) GUILayout.Label(why, DevModeStyles.SmallWrap);
            GUI.enabled = why == null;
            string name = _formName;
            OutfitChecklist checklist = _form.Clone();
            if (_formEditingId != null)
            {
                string id = _formEditingId;
                if (GUILayout.Button($"更新名稱和勾選（{id}）", DevModeStyles.Button)) Later(() => UpdateAdopted(id, name, checklist));
            }
            else if (GUILayout.Button("採用這個模型（複製到採用的資料夾）", DevModeStyles.Button))
                Later(() =>
                {
                    OutfitCatalog.AdoptResult result = AdoptShown(name, checklist);
                    if (result.Status == OutfitCatalog.AdoptStatus.AlreadyAdopted || result.Status == OutfitCatalog.AdoptStatus.Adopted)
                        _formEditingId = result.Entry != null ? result.Entry.id : null;
                });
            GUI.enabled = true;
            GUILayout.EndVertical();
        }

        void DrawTryOn(ShowcaseModel model)
        {
            GUILayout.BeginVertical(DevModeStyles.Section);
            GUILayout.Label("在遊戲裡試穿（暫時的：不存檔；換場景、重開遊戲就回到原本的模型）", DevModeStyles.Header);
            string why = HeroineTryOn.WhyNot(_root);
            if (_tryOn.Busy) why = "她正在換裝…";
            GUI.enabled = why == null && model != null;
            if (GUILayout.Button("在現在的場景換上這個模型", DevModeStyles.Button)) Later(TryOnShown);
            GUI.enabled = why == null && HeroineTryOn.IsActive;
            if (GUILayout.Button("換回原本的", DevModeStyles.Button)) Later(RevertTryOn);
            GUI.enabled = true;
            if (why != null) GUILayout.Label("現在不能換：" + why, DevModeStyles.SmallWrap);
            if (HeroineTryOn.IsActive) GUILayout.Label("試穿中：" + Path.GetFileName(HeroineTryOn.ActivePath) + "（換地點也會留著，直到按「換回原本的」）", DevModeStyles.Caution);
            if (!string.IsNullOrEmpty(_tryOn.LastMessage)) GUILayout.Label(_tryOn.LastMessage, DevModeStyles.SmallWrap);
            GUILayout.EndVertical();
        }
    }
}
