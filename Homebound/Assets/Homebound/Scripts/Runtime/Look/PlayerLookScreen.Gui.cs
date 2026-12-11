using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Homebound.Runtime.DevMode;

namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 你的造型畫面的繪製（IMGUI；字型、底色和開發者模式、她的造型共用 <see cref="DevModeStyles"/>）。
    /// 左：分組（每一組現在的樣子）；中：展示台（視角、平常的臉／微笑）；右：這一組的選項。
    /// 按鈕按下去時只記下要做的事，下一幀的 Update 才做（IMGUI 每一幀會跑好幾次，版面在同一幀裡不能變）。
    /// </summary>
    public sealed partial class PlayerLookScreen
    {
        Vector2 _leftScroll;
        Vector2 _rightScroll;
        bool _dragging;
        int _dragButton;
        static GUIStyle s_swatchName, s_swatchNameSelected, s_value, s_endLeft, s_endRight;
        static Texture2D s_solid;

        void OnGUI()
        {
            if (!IsOpen) return;
            DevModeStyles.Ensure();
            EnsureStyles();
            GUI.depth = -100;
            Vector2 screen = UiScale.Apply();
            HandleKeys();
            const float m = 16f;
            var area = new Rect(m, m, screen.x - m * 2f, screen.y - m * 2f);
            GUI.Box(area, GUIContent.none, DevModeStyles.Panel);
            var header = new Rect(area.x + 14f, area.y + 8f, area.width - 28f, 34f);
            DrawHeader(header);
            float top = header.yMax + 6f;
            float bottom = area.yMax - 34f;
            float height = bottom - top;
            float leftWidth = Mathf.Min(PlayerLookSpec.LeftColumnWidth, area.width * 0.24f);
            float rightWidth = Mathf.Min(PlayerLookSpec.RightColumnWidth, area.width * 0.38f);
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
            if (s_swatchName != null && s_solid != null) return;
            s_swatchName = new GUIStyle(DevModeStyles.Small) { alignment = TextAnchor.UpperCenter, wordWrap = true, clipping = TextClipping.Overflow };
            s_swatchNameSelected = new GUIStyle(s_swatchName);
            s_swatchNameSelected.normal.textColor = DevModeStyles.Amber;
            s_value = new GUIStyle(DevModeStyles.Header) { alignment = TextAnchor.MiddleRight };
            s_endLeft = new GUIStyle(DevModeStyles.SmallWrap) { alignment = TextAnchor.UpperLeft };
            s_endRight = new GUIStyle(DevModeStyles.SmallWrap) { alignment = TextAnchor.UpperRight };
            s_solid = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "你的造型：色塊", hideFlags = HideFlags.DontSave };
            s_solid.SetPixel(0, 0, Color.white);
            s_solid.Apply(false, true);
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
            GUILayout.Label(PlayerLookText.Title, DevModeStyles.Title, GUILayout.ExpandWidth(false));
            GUILayout.Space(14f);
            GUILayout.Label(PlayerLookText.Subtitle, DevModeStyles.Small, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(PlayerLookText.Randomize, DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(() => Randomize());
            if (GUILayout.Button(PlayerLookText.ResetAll, DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(ResetAll);
            if (GUILayout.Button(PlayerLookText.Cancel, DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(CancelDraft);
            if (GUILayout.Button(PlayerLookText.Apply, DevModeStyles.Selected, GUILayout.ExpandWidth(false), GUILayout.MinWidth(84f))) Later(ApplyDraft);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawFooter(Rect r)
        {
            GUILayout.BeginArea(r);
            GUILayout.BeginHorizontal();
            if (!string.IsNullOrEmpty(Notice)) GUILayout.Label(Notice, DevModeStyles.Caution, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            string file = string.IsNullOrEmpty(ModelPath) ? "" : Path.GetFileName(ModelPath);
            string bake = LastBakeMilliseconds > 0 ? $"；換一次顏色 {LastBakeMilliseconds:F0} 毫秒" : "";
            GUILayout.Label($"模型：{file}{bake}", DevModeStyles.Small, GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // ================================================================ 左：分組

        void DrawLeft(Rect r)
        {
            GUILayout.BeginArea(r);
            _leftScroll = GUILayout.BeginScrollView(_leftScroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            foreach (Group g in Groups)
            {
                bool selected = CurrentGroup == g;
                GUILayout.BeginVertical(selected ? DevModeStyles.CautionBox : DevModeStyles.Section);
                GUILayout.Label(PlayerLookText.GroupName(g), selected ? DevModeStyles.Header : DevModeStyles.Label);
                GUILayout.Label(GroupSummary(g), DevModeStyles.SmallWrap);
                GUILayout.EndVertical();
                Rect row = GUILayoutUtility.GetLastRect();
                if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
                {
                    Group pick = g;
                    Later(() => CurrentGroup = pick);
                    Event.current.Use();
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary>左欄每一組底下的那一行（這一組現在的樣子）。</summary>
        public string GroupSummary(Group g)
        {
            switch (g)
            {
                case Group.Face:
                case Group.Proportions:
                case Group.Body:
                {
                    PlayerShapeGroup sg = ShapeGroupOf(g);
                    List<PlayerShapeSlider> sliders = PlayerLookSpec.SlidersIn(Manifest, sg);
                    if (sliders.Count == 0 || !AnySupported(sliders)) return PlayerLookText.CannotAdjust;
                    int changed = ChangedIn(sg);
                    return changed == 0 ? $"{sliders.Count} 條，都是原本的樣子" : $"{sliders.Count} 條，" + PlayerLookText.Format(PlayerLookText.SliderChanged, changed);
                }
                case Group.Colors:
                {
                    var parts = new List<string>();
                    foreach (LookPart p in LookParts.PlayerChoosable)
                    {
                        LookChoice c = Draft.Colors.Get(p);
                        if (!c.IsOriginal) parts.Add(PlayerLookSpec.PartName(p) + "：" + c);
                    }
                    return parts.Count == 0 ? "都是原本的顏色" : string.Join("；", parts);
                }
                case Group.Height:
                    return PlayerLookText.Format(PlayerLookText.HeightNow, DisplayHeightCm > 0 ? DisplayHeightCm.ToString() : "…") + (Draft.HeightCm > 0 ? "" : PlayerLookText.HeightOriginalSuffix);
                default:
                    return PlayerLookText.Format(PlayerLookText.AgeNow, Draft.Age) + "（" + PlayerLookText.Compare(PlayerLookSpec.Compare(Draft.Age, HerAge)) + "）";
            }
        }

        static PlayerShapeGroup ShapeGroupOf(Group g) => g == Group.Face ? PlayerShapeGroup.Face : g == Group.Proportions ? PlayerShapeGroup.Proportions : PlayerShapeGroup.Body;

        bool AnySupported(List<PlayerShapeSlider> sliders)
        {
            PlayerShapeApplier shapes = ShowcaseShapes;
            if (shapes == null) return Manifest != null; // 展示台還沒載好：先照清單列
            foreach (PlayerShapeSlider s in sliders)
                if (shapes.Supports(s.id)) return true;
            return false;
        }

        // ================================================================ 中：展示台

        void DrawCenter(Rect r)
        {
            const float controls = 64f;
            var view = new Rect(r.x, r.y, r.width, Mathf.Max(120f, r.height - controls));
            ModelShowcase showcase = Showcase;
            Event e = Event.current;
            if (showcase != null && e.type == EventType.Repaint)
            {
                float scale = UiScale.Current;
                showcase.EnsureTarget(Mathf.RoundToInt(view.width * scale), Mathf.RoundToInt(view.height * scale));
                if (showcase.Target != null) GUI.DrawTexture(view, showcase.Target, ScaleMode.StretchToFill, false);
            }
            if (showcase != null) HandleViewMouse(view, e, showcase);
            string status = null;
            if (showcase == null || string.IsNullOrEmpty(ModelPath) || !File.Exists(ModelPath)) status = PlayerLookText.NoModel;
            else if (showcase.State == ShowcaseState.Loading) status = $"{PlayerLookText.Loading}　{showcase.LoadingSeconds:F1} 秒";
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
            GUILayout.Label(PlayerLookText.Views, DevModeStyles.Label, GUILayout.ExpandWidth(false));
            ViewButton(showcase, ShowcaseView.FullBody, PlayerLookText.ViewFull);
            ViewButton(showcase, ShowcaseView.Face, PlayerLookText.ViewFace);
            ViewButton(showcase, ShowcaseView.Front, PlayerLookText.ViewFront);
            ViewButton(showcase, ShowcaseView.Back, PlayerLookText.ViewBack);
            ViewButton(showcase, ShowcaseView.Side, PlayerLookText.ViewSide);
            GUILayout.Space(14f);
            GUILayout.Label(PlayerLookText.FaceLabel, DevModeStyles.Label, GUILayout.ExpandWidth(false));
            if (GUILayout.Button(PlayerLookText.FaceNeutral, !Smiling ? DevModeStyles.Selected : DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(() => SetSmiling(false));
            if (GUILayout.Button(PlayerLookText.FaceSmile, Smiling ? DevModeStyles.Selected : DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(() => SetSmiling(true));
            GUILayout.EndHorizontal();
            GUILayout.Label(PlayerLookText.MouseHelp, DevModeStyles.Small);
            GUILayout.EndArea();
        }

        void ViewButton(ModelShowcase showcase, ShowcaseView v, string label)
        {
            if (GUILayout.Button(label, showcase.View == v ? DevModeStyles.Selected : DevModeStyles.Button, GUILayout.ExpandWidth(false)))
                Later(() => showcase.ApplyView(v));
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

        // ================================================================ 右：這一組的選項

        void DrawRight(Rect r)
        {
            GUILayout.BeginArea(r);
            _rightScroll = GUILayout.BeginScrollView(_rightScroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            GUILayout.Label(PlayerLookText.GroupName(CurrentGroup), DevModeStyles.Title);
            switch (CurrentGroup)
            {
                case Group.Face:
                case Group.Proportions:
                case Group.Body:
                    DrawSliders(ShapeGroupOf(CurrentGroup), r.width);
                    break;
                case Group.Colors:
                    DrawColors(r.width);
                    break;
                case Group.Height:
                    DrawHeight();
                    break;
                default:
                    DrawAge();
                    break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawSliders(PlayerShapeGroup group, float width)
        {
            List<PlayerShapeSlider> sliders = PlayerLookSpec.SlidersIn(Manifest, group);
            if (sliders.Count == 0 || !AnySupported(sliders))
            {
                GUILayout.Label(PlayerLookText.CannotAdjustGroup, DevModeStyles.Caution);
                if (!string.IsNullOrEmpty(ManifestProblem)) GUILayout.Label(ManifestProblem, DevModeStyles.SmallWrap);
                return;
            }
            GUILayout.Label(PlayerLookText.Format(PlayerLookText.SliderHelp, PlayerLookSpec.StepsPerSide * 2 + 1), DevModeStyles.SmallWrap);
            GUILayout.Space(4f);
            PlayerShapeApplier shapes = ShowcaseShapes;
            foreach (PlayerShapeSlider s in sliders) DrawSlider(s, shapes == null || shapes.Supports(s.id), width);
        }

        void DrawSlider(PlayerShapeSlider s, bool supported, float width)
        {
            int step = PlayerLookSpec.StepOfValue(Draft.ShapeValue(s.id));
            GUILayout.BeginVertical(DevModeStyles.Section);
            GUILayout.BeginHorizontal();
            GUILayout.Label(s.label, DevModeStyles.Header);
            GUILayout.FlexibleSpace();
            GUILayout.Label(supported ? PlayerLookText.StepText(step) : PlayerLookText.CannotAdjust, supported ? s_value : DevModeStyles.Caution, GUILayout.ExpandWidth(false));
            GUILayout.EndHorizontal();
            bool was = GUI.enabled;
            GUI.enabled = supported;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◀", DevModeStyles.SmallButton, GUILayout.Width(34f))) Later(() => Nudge(s.id, -1));
            GUILayout.FlexibleSpace();
            for (int i = -PlayerLookSpec.StepsPerSide; i <= PlayerLookSpec.StepsPerSide; i++)
            {
                Rect dot = GUILayoutUtility.GetRect(PlayerLookSpec.DotWidth, 24f, GUILayout.Width(PlayerLookSpec.DotWidth));
                float size = i == 0 ? 12f : 10f;
                Color color = !supported ? new Color(1f, 1f, 1f, 0.12f) : i == step ? DevModeStyles.Amber : i == 0 ? DevModeStyles.InkDim : new Color(1f, 1f, 1f, 0.22f);
                DrawSolid(new Rect(dot.center.x - size / 2f, dot.center.y - size / 2f, size, size), color, size / 2f);
                if (supported && GUI.Button(dot, GUIContent.none, GUIStyle.none))
                {
                    int pick = i;
                    Later(() => SetStep(s.id, pick));
                }
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("▶", DevModeStyles.SmallButton, GUILayout.Width(34f))) Later(() => Nudge(s.id, 1));
            GUILayout.EndHorizontal();
            GUI.enabled = was;
            GUILayout.BeginHorizontal();
            float half = Mathf.Max(80f, (width - 60f) / 2f);
            GUILayout.Label(s.minus.description, s_endLeft, GUILayout.Width(half));
            GUILayout.FlexibleSpace();
            GUILayout.Label(s.plus.description, s_endRight, GUILayout.Width(half));
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        void DrawColors(float width)
        {
            LookApplier applier = ShowcaseColors;
            // 部位：四個一排
            const int perRow = 4;
            LookPart[] parts = LookParts.PlayerChoosable;
            for (int i = 0; i < parts.Length; i += perRow)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(parts.Length, i + perRow); j++)
                {
                    LookPart part = parts[j];
                    bool selected = SelectedPart == part;
                    if (GUILayout.Button(PlayerLookSpec.PartName(part), selected ? DevModeStyles.TabSelected : DevModeStyles.Tab, GUILayout.Width((width - 40f) / perRow)))
                    {
                        LookPart pick = part;
                        Later(() => SelectedPart = pick);
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(6f);
            LookPart current = SelectedPart;
            bool present = applier == null || applier.Info.Has(current);
            LookChoice choice = Draft.Colors.Get(current);
            GUILayout.Label(PlayerLookSpec.PartName(current) + "：" + (present ? choice.ToString() : PlayerLookText.NotOnModel), DevModeStyles.Header);
            if (current == LookPart.Skin) GUILayout.Label(PlayerLookText.SkinNote, DevModeStyles.SmallWrap);
            if (current == LookPart.Hair) GUILayout.Label(PlayerLookText.HairNote, DevModeStyles.SmallWrap);
            if (present)
            {
                DrawSwatches(current, choice, applier, width);
                GUILayout.Space(6f);
                GUILayout.BeginVertical(DevModeStyles.Section);
                GUILayout.Label(PlayerLookText.Fine + (choice.tone != 0 || choice.vivid != 0 ? "：" + LookText.FineText(choice.tone, choice.vivid) : "：沒有"), DevModeStyles.Header);
                FineRow(current, choice.tone, LookText.Darker, LookText.Lighter, true);
                FineRow(current, choice.vivid, LookText.Softer, LookText.Vivid, false);
                GUILayout.EndVertical();
            }
            GUILayout.Space(10f);
            GUILayout.Label(PlayerLookText.Presets, DevModeStyles.Header);
            foreach (LookPreset preset in PlayerLookSpec.Presets)
            {
                LookPreset p = preset;
                GUILayout.BeginHorizontal(DevModeStyles.Section);
                foreach (LookPart part in LookParts.Clothing)
                {
                    LookSwatch s = LookSpec.FindSwatch(part, p.Colors[part]);
                    Rect c = GUILayoutUtility.GetRect(12f, 26f, GUILayout.Width(12f));
                    if (s != null) DrawSolid(new Rect(c.x, c.y + 4f, c.width - 2f, 18f), Srgb(s.Srgb), 3f);
                }
                GUILayout.Space(6f);
                if (GUILayout.Button(new GUIContent(p.Name, p.Note), DevModeStyles.Button)) Later(() => ApplyPreset(p));
                GUILayout.EndHorizontal();
            }
        }

        void DrawSwatches(LookPart part, LookChoice choice, LookApplier applier, float width)
        {
            float size = part == LookPart.Skin ? 50f : LookSpec.SwatchSize;
            int perRow = Mathf.Max(3, Mathf.FloorToInt((width - 24f) / (size + 10f)));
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
                    if (selected) DrawSolid(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), DevModeStyles.Amber, 4f);
                    DrawSolid(box, color, 4f);
                    GUI.Label(new Rect(cell.x, box.yMax + 3f, cell.width, 34f), isOriginal ? "原本" : s.Name, selected ? s_swatchNameSelected : s_swatchName);
                    if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
                    {
                        string pick = id;
                        Later(() => Choose(part, pick));
                    }
                }
                GUILayout.EndHorizontal();
            }
        }

        void FineRow(LookPart part, int level, string minus, string plus, bool tone)
        {
            GUILayout.BeginHorizontal();
            bool was = GUI.enabled;
            GUI.enabled = level > -LookSpec.FineSteps;
            if (GUILayout.Button(minus, DevModeStyles.Button, GUILayout.Width(110f))) Later(() => Fine(part, tone ? -1 : 0, tone ? 0 : -1));
            GUI.enabled = was;
            GUILayout.FlexibleSpace();
            for (int i = -LookSpec.FineSteps; i <= LookSpec.FineSteps; i++)
            {
                Rect dot = GUILayoutUtility.GetRect(16f, 24f, GUILayout.Width(16f));
                DrawSolid(new Rect(dot.x + 3f, dot.y + 7f, 10f, 10f), i == level ? DevModeStyles.Amber : i == 0 ? DevModeStyles.InkDim : new Color(1f, 1f, 1f, 0.18f), 5f);
            }
            GUILayout.FlexibleSpace();
            GUI.enabled = level < LookSpec.FineSteps;
            if (GUILayout.Button(plus, DevModeStyles.Button, GUILayout.Width(110f))) Later(() => Fine(part, tone ? 1 : 0, tone ? 0 : 1));
            GUI.enabled = was;
            GUILayout.EndHorizontal();
        }

        void DrawHeight()
        {
            int shown = DisplayHeightCm;
            GUILayout.Label(PlayerLookText.Format(PlayerLookText.HeightNow, shown > 0 ? shown.ToString() : "…") + (Draft.HeightCm > 0 ? "" : PlayerLookText.HeightOriginalSuffix), DevModeStyles.Header);
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("−5", DevModeStyles.Button, GUILayout.Width(52f))) Later(() => NudgeHeight(-5));
            if (GUILayout.Button("−1", DevModeStyles.Button, GUILayout.Width(52f))) Later(() => NudgeHeight(-1));
            float value = Mathf.Clamp(shown > 0 ? shown : 175, PlayerLookSpec.MinHeightCm, PlayerLookSpec.MaxHeightCm);
            float picked = GUILayout.HorizontalSlider(value, PlayerLookSpec.MinHeightCm, PlayerLookSpec.MaxHeightCm, GUILayout.ExpandWidth(true), GUILayout.Height(24f));
            int snapped = PlayerLookSpec.SnapHeight(Mathf.RoundToInt(picked));
            if (snapped != Mathf.RoundToInt(value) && Event.current.type != EventType.Layout) Later(() => SetHeightCm(snapped));
            if (GUILayout.Button("+1", DevModeStyles.Button, GUILayout.Width(52f))) Later(() => NudgeHeight(1));
            if (GUILayout.Button("+5", DevModeStyles.Button, GUILayout.Width(52f))) Later(() => NudgeHeight(5));
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            bool was = GUI.enabled;
            GUI.enabled = Draft.HeightCm > 0;
            if (GUILayout.Button(PlayerLookText.HeightUseOriginal, DevModeStyles.Button, GUILayout.ExpandWidth(false))) Later(UseOriginalHeight);
            GUI.enabled = was;
            GUILayout.Space(8f);
            GUILayout.Label(PlayerLookText.HeightNote, DevModeStyles.SmallWrap);
            GUILayout.Label(PlayerLookText.Format(PlayerLookText.HeightHer, PlayerLookSpec.HerHeightCm), DevModeStyles.SmallWrap);
            GUILayout.Label(PlayerLookText.HeightEyeNote, DevModeStyles.SmallWrap);
            GUILayout.Label(PlayerLookText.Format(PlayerLookText.HeightRange, PlayerLookSpec.MinHeightCm, PlayerLookSpec.MaxHeightCm, PlayerLookSpec.HeightStepCm), DevModeStyles.SmallWrap);
        }

        void DrawAge()
        {
            GUILayout.Label(PlayerLookText.Format(PlayerLookText.AgeNow, Draft.Age) + "　" + PlayerLookText.Format(PlayerLookText.AgeHer, HerAge) + "（" + PlayerLookText.Compare(PlayerLookSpec.Compare(Draft.Age, HerAge)) + "）", DevModeStyles.Header);
            GUILayout.Space(4f);
            bool was = GUI.enabled;
            GUI.enabled = !AgeLocked;
            GUILayout.BeginHorizontal();
            GUI.enabled = !AgeLocked && Draft.Age > PlayerLookSpec.MinAge;
            if (GUILayout.Button("−5", DevModeStyles.Button, GUILayout.Width(52f))) Later(() => NudgeAge(-5));
            if (GUILayout.Button("−1", DevModeStyles.Button, GUILayout.Width(52f))) Later(() => NudgeAge(-1));
            GUI.enabled = was;
            GUILayout.FlexibleSpace();
            GUILayout.Label(PlayerLookText.Format(PlayerLookText.AgeNow, Draft.Age), DevModeStyles.Title, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            GUI.enabled = !AgeLocked && Draft.Age < PlayerLookSpec.MaxAge;
            if (GUILayout.Button("+1", DevModeStyles.Button, GUILayout.Width(52f))) Later(() => NudgeAge(1));
            if (GUILayout.Button("+5", DevModeStyles.Button, GUILayout.Width(52f))) Later(() => NudgeAge(5));
            GUI.enabled = was;
            GUILayout.EndHorizontal();
            GUILayout.Space(8f);
            if (AgeLocked) GUILayout.Label(PlayerLookText.AgeLocked, DevModeStyles.Caution);
            GUILayout.Label(PlayerLookText.AgeNote, DevModeStyles.SmallWrap);
            GUILayout.Label(PlayerLookText.Format(PlayerLookText.AgeRule, PlayerLookSpec.MinAge), DevModeStyles.SmallWrap);
        }

        // ================================================================ 小工具

        static Color Srgb(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, 1f);

        /// <summary>原本的顏色（展示台上的模型量到的主要顏色；還沒載入好時是灰色）。</summary>
        static Color OriginalColor(LookPart part, LookApplier applier)
        {
            if (applier == null) return new Color(0.5f, 0.5f, 0.5f, 1f);
            LookStats s = applier.Info.StatsOf(part);
            if (!s.Valid) return new Color(0.5f, 0.5f, 0.5f, 1f);
            return LookColor.LinearToSrgb(LookColor.ToLinearClamped(s.Dominant));
        }

        static void DrawSolid(Rect r, Color c, float radius)
        {
            GUI.DrawTexture(r, s_solid != null ? s_solid : Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, c, 0f, radius);
        }
    }
}
