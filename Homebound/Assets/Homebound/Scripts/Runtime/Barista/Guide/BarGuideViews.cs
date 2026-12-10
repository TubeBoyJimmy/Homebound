using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Menu;

namespace Homebound.Runtime.Barista
{
    /// <summary>步驟在畫面上的樣子：做完了、沒做就過了、現在這一步、還沒到。</summary>
    public enum BarStepState { Done, Skipped, Current, Later }

    /// <summary>桌面的步驟卡、VR 的筆記本、逐字稿共用的內容（第八批 bar1）。</summary>
    public sealed class BarGuideView
    {
        public string Title = string.Empty;
        public string Reason = string.Empty;
        public readonly List<(BarStepState state, string text, bool optional)> Steps = new List<(BarStepState, string, bool)>();
        public int CurrentIndex = -1;
        public string CurrentText = string.Empty;
        public string How = string.Empty;
        public string Blocker = string.Empty;
        public bool Complete;
        /// <summary>吧台第二輪：每一步是不是「一輪到它就已經好了」（卡上標「（已經好了）」；和 <see cref="Steps"/> 一一對應）。</summary>
        public readonly List<bool> Already = new List<bool>();
        /// <summary>吧台第二輪：要等的步驟的進度（「碼表停了 9／15 秒」）和比例（0–1；沒有是 -1）。沒有進度是空字串。</summary>
        public string Progress = string.Empty;
        public float ProgressFraction = -1f;
        /// <summary>吧台給的一句提醒（幾秒內的；例如「蒸氣管上次打完沒擦」）。</summary>
        public string Hint = string.Empty;
        public const string AlreadyMark = "（已經好了）";

        public static BarGuideView Of(BarGuide guide, bool vr)
        {
            var view = new BarGuideView();
            BarGuideRun run = guide != null ? guide.Run : null;
            if (run == null) return view;
            view.Title = "店長的筆記：" + run.Recipe.name;
            view.Reason = guide.Reason;
            view.Complete = run.Complete;
            BarStep[] steps = run.Recipe.steps;
            for (int i = 0; i < steps.Length; i++)
            {
                BarStepState state = run.Done[i] ? BarStepState.Done : run.Skipped[i] ? BarStepState.Skipped
                    : i == run.Current && !run.Complete ? BarStepState.Current : BarStepState.Later;
                view.Steps.Add((state, steps[i].text, steps[i].optional));
                view.Already.Add(run.Already != null && i < run.Already.Length && run.Already[i] && run.Done[i]);
            }
            if (!run.Complete && run.CurrentStep != null)
            {
                view.CurrentIndex = run.Current;
                view.CurrentText = run.CurrentStep.text;
                view.How = BarGuide.HowFor(run.CurrentStep, vr);
                view.Blocker = guide.CurrentBlocker ?? string.Empty;
                if (BarGuideConditions.Progress(run.CurrentStep, run, out string progress, out float fraction))
                {
                    view.Progress = progress ?? string.Empty;
                    view.ProgressFraction = fraction;
                }
            }
            BarStation station = guide.Station;
            if (station != null && station.Hint.Length > 0 && Time.time - station.HintAt < 6f) view.Hint = station.Hint;
            return view;
        }

        /// <summary>這一步在卡上的樣子：可以跳過、沒做、已經好了。</summary>
        public string LabelOf(int index)
        {
            (BarStepState state, string text, bool optional) = Steps[index];
            if (optional) text += "（可以跳過）";
            if (state == BarStepState.Skipped) text += "（沒做）";
            if (index < Already.Count && Already[index]) text += AlreadyMark;
            return text;
        }

        /// <summary>一段純文字（逐字稿、測試用）：和畫面上的順序、字句一樣。</summary>
        public string ToText(bool vr)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Title + (Reason.Length > 0 ? "（" + Reason + "）" : string.Empty));
            for (int i = 0; i < Steps.Count; i++)
            {
                (BarStepState state, string text, bool optional) = Steps[i];
                string mark = state == BarStepState.Done ? "[v]" : state == BarStepState.Skipped ? "[-]" : state == BarStepState.Current ? "[>]" : "[ ]";
                bool already = i < Already.Count && Already[i];
                sb.AppendLine($"{mark} {i + 1}. {text}{(optional ? "（可以跳過）" : string.Empty)}{(already ? AlreadyMark : string.Empty)}");
            }
            if (Complete) sb.AppendLine("這一杯做好了。再拿起工具，就從頭開始下一杯。");
            else
            {
                sb.AppendLine((vr ? "怎麼做：" : "怎麼按：") + How);
                if (Progress.Length > 0) sb.AppendLine("進度：" + Progress);
                if (Blocker.Length > 0) sb.AppendLine("現在不行：" + Blocker);
            }
            if (Hint.Length > 0) sb.AppendLine("提醒：" + Hint);
            return sb.ToString();
        }
    }

    /// <summary>
    /// 桌面的步驟卡（第八批 bar1）：畫面右邊一張卡，這一杯的名字、全部的步驟（做完的打勾、現在這一步標亮、後面的變淡），
    /// 現在這一步多一行「怎麼按」；左上角畫一個小筆記本（店長的筆記）。N：收起、打開；Shift+N：換一種做法。預設開著。
    /// </summary>
    public sealed class BarGuideCard : MonoBehaviour
    {
        /// <summary>收起、打開的按鍵（2026-12-10 查過：遊戲裡沒有用到 N；拍照模式、手機、選單都沒有）。按住 Shift 是換一種做法。</summary>
        public const Key ToggleKey = Key.N;
        /// <summary>按鍵的名字（畫面上、測試用）。</summary>
        public const string ToggleKeyName = "N";

        BarGuide _guide;
        GUIStyle _title, _small, _step, _current, _how, _block, _tab;

        public void Setup(BarGuide guide)
        {
            _guide = guide;
        }

        bool Showing => _guide != null && (_guide.ShowCard == null || _guide.ShowCard());

        void Update()
        {
            if (!Showing || GamePause.BlocksGameplayInput) return;
            Keyboard kb = Keyboard.current;
            if (kb == null || !kb[ToggleKey].wasPressedThisFrame || kb.ctrlKey.isPressed || kb.altKey.isPressed) return;
            if (kb.shiftKey.isPressed) _guide.CycleRecipe();
            else _guide.Toggle();
        }

        void Styles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, wordWrap = true };
            _title.normal.textColor = new Color(1f, 0.95f, 0.85f);
            _small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
            _small.normal.textColor = new Color(0.78f, 0.76f, 0.72f);
            _step = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            _current = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = true };
            _current.normal.textColor = Color.white;
            _how = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            _how.normal.textColor = new Color(1f, 0.88f, 0.55f);
            _block = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            _block.normal.textColor = new Color(1f, 0.62f, 0.45f);
            _tab = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            _tab.normal.textColor = new Color(1f, 0.95f, 0.85f);
        }

        void OnGUI()
        {
            if (!Showing || GamePause.BlocksGameplayInput || BarGuide.IsVr || _guide.Run == null) return;
            Styles();
            Vector2 screen = UiScale.Apply();
            const float width = 360f, pad = 12f;
            float x = screen.x - width - 18f, y = 70f;
            if (!_guide.Visible)
            {
                var tab = new Rect(screen.x - 150f, y, 132f, 28f);
                Fill(tab, new Color(0.12f, 0.10f, 0.08f, 0.72f));
                Notebook(new Rect(tab.x + 6f, tab.y + 5f, 14f, 18f));
                GUI.Label(new Rect(tab.x + 18f, tab.y, tab.width - 18f, tab.height), "[N] 店長的筆記", _tab);
                return;
            }

            BarGuideView view = BarGuideView.Of(_guide, vr: false);
            float inner = width - 2f * pad;
            // 先量高度
            float h = pad + Height(_title, view.Title, inner - 28f) + Height(_small, view.Reason, inner) + 6f;
            for (int i = 0; i < view.Steps.Count; i++)
                h += Height(view.Steps[i].state == BarStepState.Current ? _current : _step, view.LabelOf(i), inner - 20f) + 2f;
            h += 8f + (view.Complete ? Height(_how, "這一杯做好了！再拿起工具，就從頭開始下一杯。", inner) : Height(_how, "怎麼按：" + view.How, inner));
            if (view.Progress.Length > 0) h += Height(_how, view.Progress, inner) + (view.ProgressFraction >= 0f ? 10f : 0f);
            if (view.Blocker.Length > 0) h += Height(_block, "現在不行：" + view.Blocker, inner);
            if (view.Hint.Length > 0) h += Height(_block, "提醒：" + view.Hint, inner);
            h += 6f + Height(_small, Footer(), inner) + pad;

            var card = new Rect(x, y, width, Mathf.Min(h, screen.y - y - 20f));
            Fill(card, new Color(0.10f, 0.09f, 0.08f, 0.80f));
            float cy = y + pad;
            Notebook(new Rect(x + pad, cy + 1f, 18f, 23f));
            cy = Line(_title, view.Title, x + pad + 26f, cy, inner - 28f);
            cy = Line(_small, view.Reason, x + pad, cy, inner) + 6f;
            for (int i = 0; i < view.Steps.Count; i++)
            {
                (BarStepState state, string text, bool optional) = view.Steps[i];
                GUIStyle style = state == BarStepState.Current ? _current : _step;
                Color color = state == BarStepState.Done ? new Color(0.62f, 0.80f, 0.62f) : state == BarStepState.Skipped ? new Color(0.6f, 0.6f, 0.6f)
                    : state == BarStepState.Current ? Color.white : new Color(0.68f, 0.66f, 0.62f, optional ? 0.6f : 0.85f);
                style.normal.textColor = color;
                string label = view.LabelOf(i);
                float lineHeight = Height(style, label, inner - 20f);
                Mark(new Rect(x + pad, cy + 5f, 10f, 10f), state);
                if (state == BarStepState.Current) Fill(new Rect(x + 4f, cy - 1f, 4f, lineHeight + 2f), new Color(1f, 0.75f, 0.3f));
                GUI.Label(new Rect(x + pad + 18f, cy, inner - 20f, lineHeight), label, style);
                cy += lineHeight + 2f;
            }
            cy += 8f;
            cy = Line(_how, view.Complete ? "這一杯做好了！再拿起工具，就從頭開始下一杯。" : "怎麼按：" + view.How, x + pad, cy, inner);
            if (view.Progress.Length > 0)
            {
                // 要等的步驟：一行進度和一條小進度條（看得出還要等多久、到了沒）
                cy = Line(_how, view.Progress, x + pad, cy, inner);
                if (view.ProgressFraction >= 0f)
                {
                    Fill(new Rect(x + pad, cy + 2f, inner, 5f), new Color(0.35f, 0.32f, 0.28f));
                    Fill(new Rect(x + pad, cy + 2f, inner * Mathf.Clamp01(view.ProgressFraction), 5f), new Color(1f, 0.75f, 0.3f));
                    cy += 10f;
                }
            }
            if (view.Blocker.Length > 0) cy = Line(_block, "現在不行：" + view.Blocker, x + pad, cy, inner);
            if (view.Hint.Length > 0) cy = Line(_block, "提醒：" + view.Hint, x + pad, cy, inner);
            Line(_small, Footer(), x + pad, cy + 6f, inner);
        }

        string Footer() => "[N] 收起筆記　[Shift+N] 換一種做法";

        static float Height(GUIStyle style, string text, float width) => string.IsNullOrEmpty(text) ? 0f : style.CalcHeight(new GUIContent(text), width);

        static float Line(GUIStyle style, string text, float x, float y, float width)
        {
            if (string.IsNullOrEmpty(text)) return y;
            float h = Height(style, text, width);
            GUI.Label(new Rect(x, y, width, h), text, style);
            return y + h;
        }

        static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>小筆記本：深色的封面、米色的頁、三條線。</summary>
        static void Notebook(Rect r)
        {
            Fill(r, new Color(0.36f, 0.22f, 0.14f));
            var page = new Rect(r.x + 2f, r.y + 2f, r.width - 3f, r.height - 4f);
            Fill(page, new Color(0.96f, 0.92f, 0.82f));
            for (int i = 0; i < 3; i++) Fill(new Rect(page.x + 2f, page.y + 4f + i * (page.height - 6f) / 3f, page.width - 4f, 1f), new Color(0.55f, 0.5f, 0.45f));
        }

        static void Mark(Rect r, BarStepState state)
        {
            switch (state)
            {
                case BarStepState.Done:
                    Fill(r, new Color(0.45f, 0.75f, 0.45f));
                    break;
                case BarStepState.Skipped:
                    Fill(new Rect(r.x, r.y + r.height / 2f - 1f, r.width, 2f), new Color(0.6f, 0.6f, 0.6f));
                    break;
                case BarStepState.Current:
                    Fill(r, new Color(1f, 0.75f, 0.3f));
                    break;
                default:
                    Fill(new Rect(r.x, r.y, r.width, 1f), new Color(0.6f, 0.58f, 0.55f));
                    Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(0.6f, 0.58f, 0.55f));
                    Fill(new Rect(r.x, r.y, 1f, r.height), new Color(0.6f, 0.58f, 0.55f));
                    Fill(new Rect(r.xMax - 1f, r.y, 1f, r.height), new Color(0.6f, 0.58f, 0.55f));
                    break;
            }
        }
    }

    /// <summary>
    /// 這一步要動手的東西上方的小箭頭（第八批 bar1）：暖黃色、往下指、輕輕上下晃；沒有光影，不投影子。
    /// 那一樣東西拿在手上、指引收起來、這一杯做完了的時候不顯示。桌面和 VR 一樣。
    /// </summary>
    public sealed class BarGuideMarker : MonoBehaviour
    {
        BarGuide _guide;
        Transform _visual;

        /// <summary>箭頭現在有沒有顯示、指著哪一樣東西（測試用）。</summary>
        public bool Showing => _visual != null && _visual.gameObject.activeSelf;
        public Component Target { get; private set; }

        public static BarGuideMarker Create(BarGuide guide, Transform parent)
        {
            var go = new GameObject("指引的箭頭");
            go.transform.SetParent(parent, false);
            var marker = go.AddComponent<BarGuideMarker>();
            marker._guide = guide;
            var visual = new GameObject(BarBench.VisualName);
            visual.transform.SetParent(go.transform, false);
            marker._visual = visual.transform;
            visual.AddComponent<MeshFilter>().sharedMesh = guide.Station.OwnAsset(ArrowMesh());
            var renderer = visual.AddComponent<MeshRenderer>();
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var material = guide.Station.Own(new Material(unlit != null ? unlit : Shader.Find("Unlit/Color")) { name = "BarGuideArrow" });
            material.SetColor("_BaseColor", new Color(1f, 0.78f, 0.25f));
            material.color = new Color(1f, 0.78f, 0.25f);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            visual.SetActive(false);
            return marker;
        }

        /// <summary>往下指的四角錐（尖在原點，底在上面 3 公分，底寬 2.4 公分）。</summary>
        static Mesh ArrowMesh()
        {
            const float h = 0.03f, w = 0.012f;
            var v = new[]
            {
                Vector3.zero, new Vector3(-w, h, -w), new Vector3(w, h, -w), new Vector3(w, h, w), new Vector3(-w, h, w),
            };
            int[] t = { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1, 1, 4, 3, 1, 3, 2 };
            var mesh = new Mesh { name = "BarGuideArrow", vertices = v, triangles = t };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void LateUpdate()
        {
            if (_guide == null || _visual == null) return;
            // 吧台開著、你站在吧台裡面（咖啡廳設定的 ShowCard）才標；沒有設定（單獨的吧台、測試）一直標
            bool active = _guide.Visible && (_guide.ShowCard == null || _guide.ShowCard());
            Component target = active ? _guide.CurrentTarget : null;
            if (target is CarryItem item && item.IsHeld) target = null;
            if (target is HingeControl hinge && hinge.IsHeld) target = null;
            Target = target;
            bool show = target != null;
            if (_visual.gameObject.activeSelf != show) _visual.gameObject.SetActive(show);
            if (!show) return;
            BaristaFeel feel = _guide.Station.Feel;
            Vector3 top = TopOf(target);
            float bob = Mathf.Sin(Time.time * feel.guideMarkerBobPerSecond * Mathf.PI * 2f) * feel.guideMarkerBob;
            transform.SetPositionAndRotation(top + Vector3.up * (feel.guideMarkerHeight + bob), Quaternion.Euler(0f, Time.time * 40f, 0f));
        }

        /// <summary>那一樣東西的頂（碰撞體的外框；機構看握點）。</summary>
        public static Vector3 TopOf(Component target)
        {
            if (target is HingeControl hinge) return hinge.GripPoint;
            if (target is ItemSocket socket && socket.Occupant == null) return socket.transform.position;
            Collider c = target.GetComponent<Collider>();
            if (c != null && c.enabled)
            {
                Bounds b = c.bounds;
                return new Vector3(b.center.x, b.max.y, b.center.z);
            }
            return target.transform.position;
        }
    }

    /// <summary>
    /// VR 的步驟卡（第八批 bar1）：吧台上的「店長的筆記」——一本攤開的筆記本立在小架子上、往後仰，面向站在吧台裡的人。
    /// 兩本：Strada 那一邊、Leva 和手沖那一邊（<see cref="BaristaLayout.GuideStandStrada"/>、<see cref="BaristaLayout.GuideStandRight"/>），
    /// 字寫在這一杯是哪一台的那一本上。左頁是這一杯的名字和做完的步驟，右頁是現在這一步（大字）、怎麼做、下一步。內容和桌面的步驟卡一樣（<see cref="BarGuideView"/>）。
    /// <list type="bullet">
    /// <item>筆記本本身（架子、封面、頁）不會動，外觀併在旁邊器材的網格裡（<see cref="BarNotebookShape"/>）。</item>
    /// <item>頁上的字是指引的介面，不是咖啡廳的擺設：放在地點外面的一個物件上（和 VR 的對話框、手腕面板一樣），每一幀對齊到那一本的頁面。
    /// 咖啡廳裡不放任何文字元件（現有的檢查），所以字不能掛在吧台底下。字用作業系統的字型（微軟正黑體），會被前面的東西擋住。</item>
    /// <item>戳右頁的頁角（桌面：對準它按 E）換一種做法；戳書背收起、打開（收起時頁上沒有字）。</item>
    /// </list>
    /// </summary>
    public sealed class BarGuideStand : MonoBehaviour
    {
        const int FontSize = 48;
        /// <summary>
        /// 字的大小（吧台第二輪：bar1 的 6.5 公釐在手臂的距離看不清楚）：「1.0」的字高幾公尺。現在這一步的字是它的 1.25 倍（約 1.06 公分：60 公分外約 1 度），
        /// 「怎麼做」1.05 倍。換行的寬度照頁寬和字高算（<see cref="UnitsFor"/>）。
        /// </summary>
        public const float CharHeight = 0.0085f;
        static readonly string[] FontNames = { "Microsoft JhengHei UI", "Microsoft JhengHei", "PMingLiU", "Noto Sans CJK TC", "Arial Unicode MS", "Arial" };
        static Font s_Font;

        BarGuide _guide;
        Transform _textRoot;
        TextMesh _left, _right;
        Material _textMaterial;
        readonly List<PressButton> _flips = new List<PressButton>();
        readonly List<PressButton> _closes = new List<PressButton>();

        /// <summary>兩本筆記本的「換一種做法」「收起、打開」（0：Strada 那一本，1：手沖那一本）。</summary>
        public IReadOnlyList<PressButton> FlipButtons => _flips;
        public IReadOnlyList<PressButton> CloseButtons => _closes;
        /// <summary>字現在寫在哪一本（筆記本架子的原點，吧台座標）。</summary>
        public Vector3 Slot { get; private set; }
        /// <summary>寫字的物件（在地點外面；測試用）。</summary>
        public Transform TextRoot => _textRoot;
        public string LeftText => _left != null ? _left.text : string.Empty;
        public string RightText => _right != null ? _right.text : string.Empty;
        public bool IsOpen => _textRoot != null && _textRoot.gameObject.activeSelf;

        public static BarGuideStand Create(BarGuide guide, Transform parent)
        {
            var go = new GameObject("店長的筆記本");
            go.transform.SetParent(parent, false);
            var stand = go.AddComponent<BarGuideStand>();
            stand.Build(guide);
            return stand;
        }

        static Font Font
        {
            get
            {
                if (s_Font == null) s_Font = Font.CreateDynamicFontFromOSFont(FontNames, FontSize);
                return s_Font;
            }
        }

        void Build(BarGuide guide)
        {
            _guide = guide;
            BarStation station = guide.Station;
            float w = BaristaLayout.GuideStandWidth, h = BaristaLayout.GuideStandHeight;
            Quaternion tilt = BarNotebookShape.Tilt;
            // 功能（碰撞體＋按鈕，在吧台底下）：兩本各一個頁角、一個書背
            foreach (Vector3 slot in new[] { BaristaLayout.GuideStandStrada, BaristaLayout.GuideStandRight })
            {
                Vector3 o = BarNotebookShape.PageOrigin(slot);
                PressButton flip = Button("筆記本的頁角（換一種做法）", o + tilt * new Vector3(w / 2f - 0.018f, 0.018f, -0.004f), tilt, new Vector3(0.036f, 0.036f, 0.012f));
                flip.Pressed += () => _guide.CycleRecipe();
                _flips.Add(flip);
                PressButton close = Button("筆記本（收起／打開指引）", o + tilt * new Vector3(0f, h * 0.5f, -0.004f), tilt, new Vector3(0.016f, h * 0.8f, 0.012f));
                close.Pressed += () => _guide.Toggle();
                _closes.Add(close);
            }

            // 字（地點外面）
            _textRoot = new GameObject("吧台的指引（筆記本上的字）").transform;
            _textMaterial = station.Own(new Material(Shader.Find("UI/Default")) { name = "BarNotebookText" });
            _textMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            _textMaterial.SetVector("_TextureSampleAdd", new Vector4(1f, 1f, 1f, 0f));
            Font.textureRebuilt += OnFontRebuilt;
            _left = Text("左頁的字", new Vector3(-w / 2f + 0.006f, h - 0.006f, -0.0025f));
            _right = Text("右頁的字", new Vector3(0.005f, h - 0.006f, -0.0025f));

            guide.Changed += Refresh;
            Place();
            Refresh();
        }

        void OnDestroy()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            if (_guide != null) _guide.Changed -= Refresh;
            if (_textRoot != null) Destroy(_textRoot.gameObject);
        }

        void OnDisable()
        {
            if (_textRoot != null) _textRoot.gameObject.SetActive(false);
        }

        void OnFontRebuilt(Font font)
        {
            if (font == s_Font && _textMaterial != null) _textMaterial.mainTexture = font.material.mainTexture;
        }

        TextMesh Text(string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_textRoot, false);
            go.transform.localPosition = at;
            var text = go.AddComponent<TextMesh>();
            text.font = Font;
            text.fontSize = FontSize;
            text.anchor = TextAnchor.UpperLeft;
            text.alignment = TextAlignment.Left;
            text.richText = true;
            text.color = new Color(0.16f, 0.12f, 0.09f);
            text.characterSize = CharHeight / (FontSize * 0.1f);
            var renderer = go.GetComponent<MeshRenderer>();
            _textMaterial.mainTexture = Font.material.mainTexture;
            renderer.sharedMaterial = _textMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return text;
        }

        PressButton Button(string name, Vector3 at, Quaternion rotation, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            go.transform.localRotation = rotation;
            go.AddComponent<BoxCollider>().size = size;
            var button = go.AddComponent<PressButton>();
            button.SetDisplayName(name);
            return button;
        }

        void LateUpdate()
        {
            if (_guide == null || _textRoot == null) return;
            Place();
            bool show = _guide.Visible && _guide.Run != null && isActiveAndEnabled && (_guide.ShowCard == null || _guide.ShowCard());
            if (_textRoot.gameObject.activeSelf != show) _textRoot.gameObject.SetActive(show);
            if (_textMaterial != null && _textMaterial.mainTexture != Font.material.mainTexture) _textMaterial.mainTexture = Font.material.mainTexture;
        }

        /// <summary>字寫在這一杯是哪一台的那一本：Strada 寫在 Strada 那一本，Leva 和手沖寫在右邊那一本。</summary>
        void Place()
        {
            string machine = _guide.Recipe != null ? _guide.Recipe.machine : string.Empty;
            Slot = machine == DrinkSources.Strada ? BaristaLayout.GuideStandStrada : BaristaLayout.GuideStandRight;
            Transform bench = _guide.Station.transform;
            _textRoot.SetPositionAndRotation(bench.TransformPoint(BarNotebookShape.PageOrigin(Slot)), bench.rotation * BarNotebookShape.Tilt);
        }

        /// <summary>筆記本上的字（左頁：名字、做完的；右頁：現在這一步、怎麼做、下一步）。</summary>
        public void Refresh()
        {
            if (_guide == null || _left == null) return;
            BarGuideView view = BarGuideView.Of(_guide, vr: true);
            var left = new StringBuilder();
            left.AppendLine(Size(Wrap(view.Title.Replace("店長的筆記：", string.Empty), UnitsFor(1.15f)), 1.15f));
            if (view.Reason.Length > 0) left.AppendLine(Size(Wrap("（" + view.Reason + "）", UnitsFor(0.85f)), 0.85f));
            // 做完的（或沒做就過了的）最後三步；「一輪到它就已經好了」的標出來
            var finished = new List<int>();
            for (int i = 0; i < view.Steps.Count; i++)
                if (view.Steps[i].state == BarStepState.Done || view.Steps[i].state == BarStepState.Skipped) finished.Add(i);
            for (int k = Mathf.Max(0, finished.Count - 3); k < finished.Count; k++)
            {
                int i = finished[k];
                (BarStepState state, string text, bool _) = view.Steps[i];
                bool already = i < view.Already.Count && view.Already[i];
                left.AppendLine(Size((state == BarStepState.Done ? "√ " : "－ ") + Wrap(text + (already ? BarGuideView.AlreadyMark : string.Empty), UnitsFor(0.9f) - 2), 0.9f));
            }
            _left.text = left.ToString();

            var right = new StringBuilder();
            if (view.Complete)
            {
                right.AppendLine(Size("這一杯做好了！", 1.25f));
                right.AppendLine(Size(Wrap("再拿起工具，就從頭開始下一杯。", UnitsFor(1.0f)), 1.0f));
            }
            else
            {
                right.AppendLine(Size($"→ 第 {view.CurrentIndex + 1} 步／共 {view.Steps.Count} 步", 0.85f));
                right.AppendLine(Size(Wrap(view.CurrentText, UnitsFor(1.25f)), 1.25f));
                right.AppendLine(Size(Wrap("怎麼做：" + view.How, UnitsFor(1.05f)), 1.05f));
                if (view.Progress.Length > 0) right.AppendLine(Size("<color=#8a5a10>" + Wrap("進度：" + view.Progress, UnitsFor(1.0f)) + "</color>", 1.0f));
                if (view.Blocker.Length > 0) right.AppendLine(Size("<color=#a0401a>" + Wrap("現在不行：" + view.Blocker, UnitsFor(1.0f)) + "</color>", 1.0f));
            }
            if (view.Hint.Length > 0) right.AppendLine(Size("<color=#a0401a>" + Wrap("提醒：" + view.Hint, UnitsFor(0.9f)) + "</color>", 0.9f));
            right.AppendLine(Size("<color=#7a6e60>（戳頁角：換一種做法）</color>", 0.8f));
            _right.text = right.ToString();
        }

        /// <summary>一頁一行放得下幾個「單位」（中文字算 2）：頁寬（減掉邊界）÷ 字高。字大小是 <see cref="CharHeight"/> 的幾倍。</summary>
        public static int UnitsFor(float scale)
        {
            float pageText = BaristaLayout.GuideStandWidth / 2f - 0.012f;
            return Mathf.Max(8, 2 * Mathf.FloorToInt(pageText / (CharHeight * scale) * 0.92f));
        }

        static string Size(string text, float scale) => $"<size={Mathf.RoundToInt(FontSize * scale)}>{text}</size>";

        /// <summary>
        /// 量字的高度（公尺）：用筆記本同一套字型、大小寫一個「店」字，量它的外框（吧台第二輪：用假的 XR 量字的高度和視角）。
        /// 量不到（字型沒有產生網格）時回傳 0。
        /// </summary>
        public float MeasureCharHeight(float scale)
        {
            if (_textRoot == null) return 0f;
            var go = new GameObject("量字的高度");
            go.transform.SetParent(_textRoot, false);
            go.transform.rotation = Quaternion.identity;
            var text = go.AddComponent<TextMesh>();
            text.font = Font;
            text.fontSize = FontSize;
            text.characterSize = CharHeight / (FontSize * 0.1f);
            text.anchor = TextAnchor.UpperLeft;
            text.richText = true;
            text.text = Size("店", scale);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _textMaterial;
            float height = r.bounds.size.y;
            Destroy(go);
            return height;
        }

        /// <summary>兩頁的字的外框（世界座標；測試用）。</summary>
        public Bounds TextBounds()
        {
            Bounds b = _left.GetComponent<Renderer>().bounds;
            b.Encapsulate(_right.GetComponent<Renderer>().bounds);
            return b;
        }

        /// <summary>照寬度換行：中文字算 2、其他算 1，超過 units 就換行。</summary>
        public static string Wrap(string text, int units)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var sb = new StringBuilder();
            int count = 0;
            foreach (char c in text)
            {
                int w = c > 0x2E80 ? 2 : 1;
                if (count + w > units && count > 0)
                {
                    sb.Append('\n');
                    count = 0;
                }
                sb.Append(c);
                count += w;
            }
            return sb.ToString();
        }
    }
}
