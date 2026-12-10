using System.IO;
using UnityEngine;
using Homebound.Runtime.DevMode;

namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 造型畫面的繪製（IMGUI；字型、底色和開發者模式共用 <see cref="DevModeStyles"/>）。
    /// 左：部位的清單（每個部位現在的顏色）、一鍵配色／服裝的清單；中：展示台；右：這個部位的顏色和微調。
    /// 按鈕按下去時只記下要做的事，下一幀的 Update 才做（IMGUI 每一幀會跑好幾次，版面在同一幀裡不能變）。
    /// </summary>
    public sealed partial class LookScreen
    {
        Vector2 _leftScroll;
        Vector2 _rightScroll;
        bool _dragging;
        int _dragButton;
        static GUIStyle s_swatchName, s_swatchNameSelected, s_chipLabel;
        static Texture2D s_ring;

        void OnGUI()
        {
            if (!IsOpen && !Previewing) return;
            DevModeStyles.Ensure();
            EnsureStyles();
            GUI.depth = -100;
            Vector2 screen = UiScale.Apply();
            if (!IsOpen)
            {
                DrawPreviewBanner(screen);
                return;
            }
            HandleKeys();
            const float m = 16f;
            var area = new Rect(m, m, screen.x - m * 2f, screen.y - m * 2f);
            GUI.Box(area, GUIContent.none, DevModeStyles.Panel);
            var header = new Rect(area.x + 14f, area.y + 8f, area.width - 28f, 34f);
            DrawHeader(header);
            float top = header.yMax + 6f;
            float bottom = area.yMax - 34f;
            float height = bottom - top;
            float leftWidth = CurrentTab == Tab.Outfits
                ? Mathf.Min(LookSpec.OutfitColumnWidth, area.width * 0.33f)
                : Mathf.Min(LookSpec.LeftColumnWidth, area.width * 0.26f);
            float rightWidth = Mathf.Min(LookSpec.RightColumnWidth, area.width * 0.34f);
            var left = new Rect(area.x + 14f, top, leftWidth, height);
            var right = new Rect(area.xMax - 14f - rightWidth, top, rightWidth, height);
            var center = new Rect(left.xMax + 12f, top, right.xMin - 12f - (left.xMax + 12f), height);
            DrawLeft(left);
            DrawCenter(center);
            DrawRight(right);
            DrawFooter(new Rect(area.x + 14f, bottom + 4f, area.width - 28f, 26f));
        }

        static void EnsureStyles()
        {
            if (s_swatchName != null && s_ring != null) return;
            s_swatchName = new GUIStyle(DevModeStyles.Small) { alignment = TextAnchor.UpperCenter, wordWrap = true, clipping = TextClipping.Overflow };
            s_swatchNameSelected = new GUIStyle(s_swatchName);
            s_swatchNameSelected.normal.textColor = DevModeStyles.Amber;
            s_chipLabel = new GUIStyle(DevModeStyles.Label) { alignment = TextAnchor.MiddleLeft };
            s_ring = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "造型：選取的框", hideFlags = HideFlags.DontSave };
            s_ring.SetPixel(0, 0, Color.white);
            s_ring.Apply(false, true);
        }

        void HandleKeys()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.Escape)
            {
                Later(CancelDraft);
                e.Use();
            }
        }

        // ================================================================ 上面一條、下面一條

        void DrawHeader(Rect r)
        {
            GUILayout.BeginArea(r);
            GUILayout.BeginHorizontal();
            GUILayout.Label(LookText.Title, DevModeStyles.Title, GUILayout.ExpandWidth(false));
            GUILayout.Space(14f);
            GUILayout.Label(LookText.Subtitle, DevModeStyles.Small, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            GUI.enabled = !Busy;
            if (GUILayout.Button(LookText.SeeInScene, DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(SeeInScene);
            if (GUILayout.Button(LookText.ResetAll, DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(ResetAll);
            GUI.enabled = true;
            if (GUILayout.Button(LookText.Cancel, DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(CancelDraft);
            GUI.enabled = !Busy;
            if (GUILayout.Button(LookText.Apply, DevModeStyles.Selected, GUILayout.ExpandWidth(false), GUILayout.MinWidth(84f))) Later(ApplyDraft);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawFooter(Rect r)
        {
            GUILayout.BeginArea(r);
            GUILayout.BeginHorizontal();
            if (!string.IsNullOrEmpty(Notice)) GUILayout.Label(Notice, DevModeStyles.Caution, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            LookApplier applier = ShowcaseApplier;
            if (applier != null && LastBakeMilliseconds > 0)
                GUILayout.Label($"換一次顏色 {LastBakeMilliseconds:F0} 毫秒；換色的貼圖 {applier.BakedCount} 張、多用 {applier.BakedBytes / (1024f * 1024f):F1} MB 顯示記憶體", DevModeStyles.Small, GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawPreviewBanner(Vector2 screen)
        {
            var r = new Rect(16f, 16f, screen.x - 32f, 40f);
            GUI.Box(r, GUIContent.none, DevModeStyles.Panel);
            GUI.Label(new Rect(r.x + 12f, r.y + 8f, r.width - 24f, r.height - 12f), Busy ? LookText.Busy : LookText.PreviewBanner, DevModeStyles.Header);
        }

        // ================================================================ 左：部位、一鍵配色／服裝

        void DrawLeft(Rect r)
        {
            GUILayout.BeginArea(r);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(LookText.TabColors, CurrentTab == Tab.Colors ? DevModeStyles.TabSelected : DevModeStyles.Tab)) CurrentTab = Tab.Colors;
            int count = _catalog != null ? _catalog.Entries.Count : 0;
            if (GUILayout.Button($"{LookText.TabOutfits}（{count}）", CurrentTab == Tab.Outfits ? DevModeStyles.TabSelected : DevModeStyles.Tab)) CurrentTab = Tab.Outfits;
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            _leftScroll = GUILayout.BeginScrollView(_leftScroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            if (CurrentTab == Tab.Colors) DrawParts();
            else DrawOutfits();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawParts()
        {
            LookApplier applier = ShowcaseApplier;
            foreach (LookPart part in LookParts.Choosable)
            {
                bool present = applier == null || applier.Info.Has(part);
                LookChoice choice = _draft.Get(part);
                bool selected = SelectedPart == part;
                GUILayout.BeginHorizontal(selected ? DevModeStyles.CautionBox : DevModeStyles.Section);
                Rect chip = GUILayoutUtility.GetRect(26f, 26f, GUILayout.Width(26f));
                DrawChip(chip, ChipColor(part, choice, applier), selected);
                GUILayout.BeginVertical();
                GUILayout.Label(LookText.PartName(part), selected ? DevModeStyles.Header : DevModeStyles.Label);
                GUILayout.Label(present ? choice.ToString() : LookText.NotOnModel, DevModeStyles.SmallWrap);
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
                Rect row = GUILayoutUtility.GetLastRect();
                if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
                {
                    SelectedPart = part;
                    Event.current.Use();
                }
            }
            GUILayout.Space(10f);
            GUILayout.Label(LookText.Presets, DevModeStyles.Header);
            foreach (LookPreset preset in LookSpec.Presets)
            {
                LookPreset p = preset;
                GUILayout.BeginHorizontal(DevModeStyles.Section);
                foreach (LookPart part in LookParts.Clothing)
                {
                    LookSwatch s = LookSpec.FindSwatch(part, p.Colors[part]);
                    Rect c = GUILayoutUtility.GetRect(12f, 26f, GUILayout.Width(12f));
                    if (s != null) DrawSolid(new Rect(c.x, c.y + 4f, c.width - 2f, 18f), Srgb(s.Srgb));
                }
                GUILayout.Space(6f);
                if (GUILayout.Button(new GUIContent(p.Name, p.Note), DevModeStyles.Button)) Later(() => ApplyPreset(p));
                GUILayout.EndHorizontal();
            }
        }

        /// <summary>
        /// 服裝頁＝她的衣櫃（第八批 W4-G）：上面一行是今天（第幾天、平日或假日、她今天穿哪一套）；每一套一格：名稱（點了在展示台上看）、
        /// 「★ 今天穿的是這一套」、用途、「平日穿」「假日穿」兩個勾選框、「今天改穿這一套」；穿不了的寫原因。
        /// </summary>
        void DrawOutfits()
        {
            GUILayout.Label(LookText.WardrobeHeader, DevModeStyles.Header);
            GUILayout.Label(LookText.WardrobeNote, DevModeStyles.SmallWrap);
            if (_todayAtOpen != null)
            {
                GUILayout.Space(2f);
                GUILayout.Label(LookText.TodayLine(_todayAtOpen.Day, _todayAtOpen.Occasion, LookWardrobe.NameOf(_todayDraft, _catalog)), DevModeStyles.Wrap);
            }
            if (HeroineTryOn.IsActive && !Previewing) GUILayout.Label(LookText.TryOnActiveNote, DevModeStyles.Caution);
            if (_catalog != null && !string.IsNullOrEmpty(_catalog.Problem)) GUILayout.Label(_catalog.Problem, DevModeStyles.Conflict);
            GUILayout.Space(4f);
            DrawOutfitRow(WardrobeData.Original, LookText.OriginalOutfitName, null);
            if (_catalog == null || _catalog.Entries.Count == 0)
            {
                GUILayout.Space(6f);
                GUILayout.BeginVertical(DevModeStyles.Section);
                GUILayout.Label(LookText.OutfitsEmpty, DevModeStyles.Wrap);
                GUILayout.EndVertical();
            }
            else
                foreach (OutfitEntry entry in _catalog.Entries)
                    if (entry != null && !string.IsNullOrEmpty(entry.id)) DrawOutfitRow(entry.id, string.IsNullOrEmpty(entry.displayName) ? entry.id : entry.displayName, entry);
            GUILayout.Space(8f);
            GUILayout.Label(LookText.OutfitNote, DevModeStyles.SmallWrap);
            GUILayout.Label(LookText.WardrobeFooter, DevModeStyles.SmallWrap);
        }

        static GUIStyle s_todayMark;

        void DrawOutfitRow(string id, string name, OutfitEntry entry)
        {
            if (s_todayMark == null)
            {
                s_todayMark = new GUIStyle(DevModeStyles.Small) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
                s_todayMark.normal.textColor = DevModeStyles.Amber;
            }
            bool viewed = _draftOutfit == id;
            bool today = _todayDraft == id;
            string problem = OutfitProblem(id);
            GUILayout.BeginVertical(viewed ? DevModeStyles.CautionBox : DevModeStyles.Section);
            GUILayout.BeginHorizontal();
            GUI.enabled = problem == null && !Busy;
            if (GUILayout.Button(name, viewed ? DevModeStyles.RowSelected : DevModeStyles.Row)) Later(() => ViewOutfit(id));
            GUI.enabled = true;
            if (today) GUILayout.Label(LookText.TodayMark, s_todayMark, GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();
            if (entry != null) GUILayout.Label("用途：" + UsesText(entry.checklist), DevModeStyles.SmallWrap);
            GUILayout.BeginHorizontal();
            bool weekday = _draftWardrobe.Wears(id, WardrobeOccasion.Weekday);
            bool holiday = _draftWardrobe.Wears(id, WardrobeOccasion.Holiday);
            GUI.enabled = !Busy;
            bool newWeekday = GUILayout.Toggle(weekday, LookText.WearsWeekday, DevModeStyles.Toggle, GUILayout.ExpandWidth(false));
            GUILayout.Space(12f);
            bool newHoliday = GUILayout.Toggle(holiday, LookText.WearsHoliday, DevModeStyles.Toggle, GUILayout.ExpandWidth(false));
            if (newWeekday != weekday) Later(() => SetOccasion(id, WardrobeOccasion.Weekday, newWeekday));
            if (newHoliday != holiday) Later(() => SetOccasion(id, WardrobeOccasion.Holiday, newHoliday));
            GUILayout.FlexibleSpace();
            if (!today)
            {
                GUI.enabled = problem == null && !Busy;
                if (GUILayout.Button(LookText.WearToday, DevModeStyles.SmallButton, GUILayout.ExpandWidth(false))) Later(() => WearToday(id));
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (problem != null) GUILayout.Label(problem, DevModeStyles.Caution);
            GUILayout.EndVertical();
        }

        static string UsesText(OutfitChecklist c)
        {
            if (c == null || c.uses == null || c.uses.Count == 0) return "（沒選）";
            var names = new System.Collections.Generic.List<string>();
            foreach (string u in c.uses) names.Add(OutfitChecklist.UseName(u));
            return string.Join("、", names);
        }

        // ================================================================ 中：展示台

        void DrawCenter(Rect r)
        {
            const float controls = 64f;
            var view = new Rect(r.x, r.y, r.width, Mathf.Max(120f, r.height - controls));
            ModelShowcase showcase = _showcase;
            Event e = Event.current;
            if (showcase != null && e.type == EventType.Repaint)
            {
                float scale = UiScale.Current;
                showcase.EnsureTarget(Mathf.RoundToInt(view.width * scale), Mathf.RoundToInt(view.height * scale));
                if (showcase.Target != null) GUI.DrawTexture(view, showcase.Target, ScaleMode.StretchToFill, false);
            }
            if (showcase != null) HandleViewMouse(view, e, showcase);
            string status = null;
            if (showcase == null || string.IsNullOrEmpty(_modelPath) || !File.Exists(_modelPath)) status = LookText.NoModel;
            else if (showcase.State == ShowcaseState.Loading) status = $"{LookText.Loading}　{showcase.LoadingSeconds:F1} 秒";
            else if (showcase.State == ShowcaseState.Failed) status = showcase.Message;
            if (status != null)
            {
                var box = new Rect(view.x + 20f, view.y + view.height * 0.42f, view.width - 40f, 64f);
                GUI.Box(box, GUIContent.none, DevModeStyles.Panel);
                GUI.Label(new Rect(box.x + 10f, box.y + 6f, box.width - 20f, box.height - 12f), status, DevModeStyles.Center);
            }
            if (showcase == null) return;
            GUILayout.BeginArea(new Rect(r.x, view.yMax + 6f, r.width, controls - 6f));
            GUILayout.BeginHorizontal();
            GUILayout.Label(LookText.Views, DevModeStyles.Label, GUILayout.ExpandWidth(false));
            ViewButton(showcase, ShowcaseView.FullBody, LookText.ViewFull);
            ViewButton(showcase, ShowcaseView.Face, LookText.ViewFace);
            ViewButton(showcase, ShowcaseView.Front, LookText.ViewFront);
            ViewButton(showcase, ShowcaseView.Back, LookText.ViewBack);
            ViewButton(showcase, ShowcaseView.Side, LookText.ViewSide);
            GUILayout.Space(14f);
            GUILayout.Label(LookText.Pose, DevModeStyles.Label, GUILayout.ExpandWidth(false));
            PoseButton(showcase, ShowcasePose.Stand, LookText.PoseStand);
            PoseButton(showcase, ShowcasePose.Sit, LookText.PoseSit);
            GUILayout.EndHorizontal();
            GUILayout.Label(LookText.MouseHelp, DevModeStyles.Small);
            GUILayout.EndArea();
        }

        void ViewButton(ModelShowcase showcase, ShowcaseView v, string label)
        {
            if (GUILayout.Button(label, showcase.View == v ? DevModeStyles.Selected : DevModeStyles.Button, GUILayout.ExpandWidth(false)))
                Later(() => showcase.ApplyView(v));
        }

        void PoseButton(ModelShowcase showcase, ShowcasePose p, string label)
        {
            if (GUILayout.Button(label, showcase.Pose == p ? DevModeStyles.Selected : DevModeStyles.Button, GUILayout.ExpandWidth(false)))
                Later(() =>
                {
                    showcase.SetPose(p);
                    HideStageProps(showcase);
                });
        }

        void HandleViewMouse(Rect view, Event e, ModelShowcase showcase)
        {
            switch (e.type)
            {
                case EventType.MouseDown:
                    if (!view.Contains(e.mousePosition)) return;
                    _dragging = true;
                    _dragButton = e.button;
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

        // ================================================================ 右：顏色、微調

        void DrawRight(Rect r)
        {
            GUILayout.BeginArea(r);
            _rightScroll = GUILayout.BeginScrollView(_rightScroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            LookPart part = SelectedPart;
            LookApplier applier = ShowcaseApplier;
            bool present = applier == null || applier.Info.Has(part);
            LookChoice choice = _draft.Get(part);
            GUILayout.Label(LookText.PartName(part), DevModeStyles.Title);
            if (part == LookPart.Hair)
            {
                GUILayout.Label(LookText.BrowNote, DevModeStyles.SmallWrap);
                GUILayout.Label(LookText.HairSkinNote, DevModeStyles.SmallWrap);
            }
            if (!present)
            {
                GUILayout.Label(LookText.NotOnModel, DevModeStyles.Caution);
                GUILayout.EndScrollView();
                GUILayout.EndArea();
                return;
            }
            GUILayout.Space(4f);
            float size = LookSpec.SwatchSize;
            int perRow = Mathf.Max(3, Mathf.FloorToInt((r.width - 24f) / (size + 10f)));
            LookSwatch[] swatches = LookSpec.SwatchesFor(part);
            int total = swatches.Length + 1;
            for (int i = 0; i < total; i += perRow)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(total, i + perRow); j++)
                {
                    bool isOriginal = j == 0;
                    LookSwatch s = isOriginal ? null : swatches[j - 1];
                    string id = isOriginal ? string.Empty : s.Id;
                    bool selected = (choice.color ?? string.Empty) == id;
                    Color color = isOriginal ? OriginalColor(part, applier) : Srgb(s.Srgb);
                    Rect cell = GUILayoutUtility.GetRect(size + 10f, size + 40f, GUILayout.Width(size + 10f), GUILayout.Height(size + 40f));
                    var box = new Rect(cell.x + 5f, cell.y + 2f, size, size);
                    if (selected) DrawSolid(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), DevModeStyles.Amber);
                    DrawSolid(box, color);
                    if (isOriginal) GUI.Label(new Rect(box.x, box.y + size * 0.5f - 10f, box.width, 20f), "原本", CenterOn(color));
                    GUI.Label(new Rect(cell.x, box.yMax + 3f, cell.width, 34f), isOriginal ? LookText.Original : s.Name, selected ? s_swatchNameSelected : s_swatchName);
                    if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
                    {
                        string pick = id;
                        Later(() => Choose(part, pick));
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8f);
            GUILayout.BeginVertical(DevModeStyles.Section);
            GUILayout.Label(LookText.Fine + (choice.tone != 0 || choice.vivid != 0 ? "：" + LookText.FineText(choice.tone, choice.vivid) : "：沒有"), DevModeStyles.Header);
            FineRow(part, choice.tone, LookText.Darker, LookText.Lighter, true);
            FineRow(part, choice.vivid, LookText.Softer, LookText.Vivid, false);
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void FineRow(LookPart part, int level, string minus, string plus, bool tone)
        {
            GUILayout.BeginHorizontal();
            GUI.enabled = level > -LookSpec.FineSteps;
            if (GUILayout.Button(minus, DevModeStyles.Button, GUILayout.Width(110f))) Later(() => Fine(part, tone ? -1 : 0, tone ? 0 : -1));
            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            for (int i = -LookSpec.FineSteps; i <= LookSpec.FineSteps; i++)
            {
                Rect dot = GUILayoutUtility.GetRect(16f, 24f, GUILayout.Width(16f));
                DrawSolid(new Rect(dot.x + 3f, dot.y + 7f, 10f, 10f), i == level ? DevModeStyles.Amber : i == 0 ? DevModeStyles.InkDim : new Color(1f, 1f, 1f, 0.18f));
            }
            GUILayout.FlexibleSpace();
            GUI.enabled = level < LookSpec.FineSteps;
            if (GUILayout.Button(plus, DevModeStyles.Button, GUILayout.Width(110f))) Later(() => Fine(part, tone ? 1 : 0, tone ? 0 : 1));
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        // ================================================================ 小工具

        static Color Srgb(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, 1f);

        /// <summary>原本的顏色（展示台上的模型量到的主要顏色；還沒載入好時是灰色）。</summary>
        static Color OriginalColor(LookPart part, LookApplier applier)
        {
            if (applier == null) return new Color(0.5f, 0.5f, 0.5f, 1f);
            LookStats s = applier.Info.StatsOf(part);
            if (!s.Valid) return new Color(0.5f, 0.5f, 0.5f, 1f);
            Color lin = LookColor.ToLinearClamped(s.Dominant);
            return LookColor.LinearToSrgb(lin);
        }

        /// <summary>部位清單上的小色塊：選了顏色就是那個顏色（含微調），否則是原本的顏色。</summary>
        static Color ChipColor(LookPart part, LookChoice choice, LookApplier applier)
        {
            Color original = OriginalColor(part, applier);
            if (choice.IsOriginal) return original;
            Lab source = LookColor.ToLab(LookColor.SrgbToLinear(original));
            Lab skin = applier != null ? applier.Info.Skin : LookColor.FromSrgb255ToLab(LookSpec.DefaultSkinSrgb.r, LookSpec.DefaultSkinSrgb.g, LookSpec.DefaultSkinSrgb.b);
            Lab? t = LookSelection.TargetOf(choice, source, skin);
            return t.HasValue ? LookColor.LinearToSrgb(LookColor.ToLinearClamped(t.Value)) : original;
        }

        static void DrawSolid(Rect r, Color c)
        {
            GUI.DrawTexture(r, s_ring != null ? s_ring : Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, c, 0f, 4f);
        }

        static void DrawChip(Rect r, Color c, bool selected)
        {
            var box = new Rect(r.x + 1f, r.y + 2f, 22f, 22f);
            if (selected) DrawSolid(new Rect(box.x - 2f, box.y - 2f, box.width + 4f, box.height + 4f), DevModeStyles.Amber);
            DrawSolid(box, c);
        }

        static GUIStyle s_onLight, s_onDark;

        /// <summary>色塊上的字：深的色塊用淺色字、淺的用深色字。</summary>
        static GUIStyle CenterOn(Color background)
        {
            if (s_onLight == null)
            {
                s_onLight = new GUIStyle(s_swatchName) { alignment = TextAnchor.MiddleCenter };
                s_onLight.normal.textColor = new Color(0.1f, 0.1f, 0.12f);
                s_onDark = new GUIStyle(s_swatchName) { alignment = TextAnchor.MiddleCenter };
                s_onDark.normal.textColor = new Color(0.95f, 0.95f, 0.95f);
            }
            float y = 0.2126f * background.r + 0.7152f * background.g + 0.0722f * background.b;
            return y > 0.55f ? s_onLight : s_onDark;
        }
    }
}
