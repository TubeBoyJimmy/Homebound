using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Homebound.Interaction;
using Homebound.Runtime.Dialogue;

namespace Homebound.VR
{
    /// <summary>
    /// VR 的對話框（DESIGN.md §4.4 DialogueView 的 VR 版）：世界空間的面板，顯示桌面對話框（<see cref="DialogueView"/>）
    /// 目前的台詞、選項和提示。面板在視線前方稍低的位置，頭轉開一段角度才慢慢跟過去（不黏著視線，§2.10）。
    /// <list type="bullet">
    /// <item>台詞：任一隻手按扳機繼續（呼叫 <see cref="DialogueView.Continue"/>；台詞出現的那一幀不算，和桌面一樣）。</item>
    /// <item>選項：手把指向選項、按扳機，經過意圖路由器送出「選擇」意圖（和桌面的數字鍵相同）。</item>
    /// <item>沒有對話、只有提示（例如「她的員工證好像掉在地上了」）時，只顯示提示。</item>
    /// </list>
    /// 對話內容只來自 DialogueView，這裡不決定任何事。
    /// </summary>
    public sealed class VrDialoguePanel : MonoBehaviour
    {
        public const float Width = 720f;          // 公釐
        public const float Distance = 1.0f;       // 離頭的水平距離（公尺）
        public const float BelowEyes = 0.18f;     // 比眼睛低一點，看台詞時不用抬頭
        public const float RecenterAngle = 28f;   // 頭轉超過這個角度，面板才跟過去
        const float Padding = 24f;
        const float OptionPadding = 10f;
        const int MaxOptions = 9;

        static readonly Color BackgroundColor = new Color(0.04f, 0.05f, 0.08f, 0.88f);
        static readonly Color OptionColor = new Color(0.16f, 0.18f, 0.25f, 0.95f);
        static readonly Color OptionHoverColor = new Color(0.22f, 0.42f, 0.72f, 0.98f);

        DialogueView _view;
        Transform _head;
        InteractionRouter _router;
        Canvas _canvas;
        RectTransform _rect;
        Text _hint;
        Text _speaker;
        Text _line;
        Text _footer;
        readonly List<Image> _optionBacks = new List<Image>();
        readonly List<Text> _optionTexts = new List<Text>();
        readonly StringBuilder _signature = new StringBuilder();
        string _shown = string.Empty;
        bool _visible;
        bool _recentering;
        Vector3 _velocity;
        int _hovered = -1;
        int _hoverFrame = -10;

        public DialogueView View => _view;
        public bool IsVisible => _visible;
        /// <summary>這一幀手把指到的選項（-1 = 沒有）。</summary>
        public int HoveredOption => _hoverFrame >= Time.frameCount - 1 ? _hovered : -1;
        /// <summary>目前顯示的全部文字（測試、除錯用）。</summary>
        public string ShownText => _shown;

        public static VrDialoguePanel Create(Transform parent, Transform head, DialogueView view, InteractionRouter router)
        {
            Canvas canvas = VrText.CreateCanvas("VR 對話框", parent, new Vector2(Width, 200f));
            var panel = canvas.gameObject.AddComponent<VrDialoguePanel>();
            panel.Init(canvas, head, view, router);
            return panel;
        }

        void Init(Canvas canvas, Transform head, DialogueView view, InteractionRouter router)
        {
            _canvas = canvas;
            _rect = (RectTransform)canvas.transform;
            _head = head;
            _view = view;
            _router = router;

            Image background = VrText.CreateImage(_rect, "底色", BackgroundColor);
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            background.rectTransform.offsetMin = Vector2.zero;
            background.rectTransform.offsetMax = Vector2.zero;

            _hint = VrText.CreateText(_rect, "提示", 26, new Color(1f, 0.95f, 0.8f), TextAnchor.UpperCenter);
            _speaker = VrText.CreateText(_rect, "說話的人", 24, new Color(1f, 0.85f, 0.55f));
            _speaker.fontStyle = FontStyle.Bold;
            _line = VrText.CreateText(_rect, "台詞", 28, Color.white);
            for (int i = 0; i < MaxOptions; i++)
            {
                Image back = VrText.CreateImage(_rect, "選項 " + (i + 1), OptionColor);
                Text text = VrText.CreateText(back.rectTransform, "文字", 26, Color.white);
                VrText.Block(text.rectTransform, OptionPadding * 2f, OptionPadding, Width - Padding * 2f - OptionPadding * 4f, 30f);
                back.gameObject.SetActive(false);
                _optionBacks.Add(back);
                _optionTexts.Add(text);
            }
            _footer = VrText.CreateText(_rect, "按鍵提示", 18, new Color(0.75f, 0.78f, 0.85f), TextAnchor.MiddleRight);
            _canvas.enabled = false;
        }

        /// <summary>手把的指向射線指到哪個選項（每一幀由手呼叫，用來高亮）。回傳選項的索引，沒有指到時是 -1。</summary>
        public int Hover(Ray ray)
        {
            int index = OptionAt(ray);
            if (index >= 0)
            {
                _hovered = index;
                _hoverFrame = Time.frameCount;
            }
            return index;
        }

        /// <summary>
        /// 按下扳機（對話進行中由手呼叫）：有選項時，送出指到的選項（沒有指到選項就不做事）；顯示台詞時繼續到下一句。
        /// 回傳這次按鍵有沒有被用掉。
        /// </summary>
        public bool HandleTrigger(Ray ray)
        {
            if (_view == null) return false;
            if (_view.IsChoosing)
            {
                int index = OptionAt(ray);
                if (index < 0) return false;
                _router.Submit(Intent.Choose(_view, index));
                return true;
            }
            return _view.IsShowingLine && _view.Continue();
        }

        /// <summary>射線和面板的交點落在哪個選項上（-1 = 沒有）。</summary>
        public int OptionAt(Ray ray)
        {
            if (!_visible || _view == null || !_view.IsChoosing) return -1;
            var plane = new Plane(_rect.forward, _rect.position);
            if (!plane.Raycast(ray, out float distance) || distance > 5f) return -1;
            Vector3 hit = ray.GetPoint(distance);
            for (int i = 0; i < _optionBacks.Count; i++)
            {
                RectTransform option = _optionBacks[i].rectTransform;
                if (!option.gameObject.activeSelf) continue;
                Vector3 local = option.InverseTransformPoint(hit);
                if (option.rect.Contains(new Vector2(local.x, local.y))) return i;
            }
            return -1;
        }

        /// <summary>選項中心的世界座標（測試用：讓手把指向某個選項）。</summary>
        public Vector3 OptionCenter(int index)
        {
            RectTransform option = _optionBacks[index].rectTransform;
            return option.TransformPoint(option.rect.center);
        }

        void LateUpdate()
        {
            if (_view == null || _head == null) return;
            string hint = _view.Hint;
            bool visible = _view.IsShowingLine || _view.IsChoosing || hint.Length > 0;
            if (visible != _visible)
            {
                _visible = visible;
                _canvas.enabled = visible;
                if (visible)
                {
                    Refresh(hint);
                    SnapToHead();
                }
            }
            if (!visible) return;
            Refresh(hint);
            Follow();
            int hovered = HoveredOption;
            for (int i = 0; i < _optionBacks.Count; i++)
                _optionBacks[i].color = i == hovered ? OptionHoverColor : OptionColor;
        }

        /// <summary>內容有變時重新排版（只排一次，不每幀排）。</summary>
        public void Refresh(string hint)
        {
            bool line = _view.IsShowingLine;
            bool choosing = _view.IsChoosing;
            _signature.Clear();
            _signature.Append(hint).Append('\u0001').Append(line ? _view.Speaker : string.Empty).Append('\u0001')
                .Append(line ? _view.Text : string.Empty).Append('\u0001').Append(choosing ? 1 : 0);
            if (choosing)
                foreach (string option in _view.Options) _signature.Append('\u0001').Append(option);
            string signature = _signature.ToString();
            if (signature == _shown) return;
            _shown = signature;
            Layout(hint, line, choosing);
        }

        void Layout(string hint, bool line, bool choosing)
        {
            float inner = Width - Padding * 2f;
            float y = Padding;

            y = Place(_hint, hint, y, inner);
            y = Place(_speaker, line ? _view.Speaker : string.Empty, y, inner);
            y = Place(_line, line ? _view.Text : string.Empty, y, inner);

            int count = choosing ? Mathf.Min(_view.Options.Count, MaxOptions) : 0;
            for (int i = 0; i < _optionBacks.Count; i++)
            {
                bool shown = i < count;
                _optionBacks[i].gameObject.SetActive(shown);
                if (!shown) continue;
                Text text = _optionTexts[i];
                text.text = $"{i + 1}.  {_view.Options[i]}";
                float textWidth = inner - OptionPadding * 4f;
                float h = VrText.HeightFor(text, textWidth);
                VrText.Block(text.rectTransform, OptionPadding * 2f, OptionPadding, textWidth, h);
                VrText.Block(_optionBacks[i].rectTransform, Padding, y, inner, h + OptionPadding * 2f);
                y += h + OptionPadding * 2f + 8f;
            }

            string footer = choosing ? "手把指向選項，按扳機選擇" : line ? "按扳機繼續" : string.Empty;
            _footer.gameObject.SetActive(footer.Length > 0);
            if (footer.Length > 0)
            {
                _footer.text = footer;
                VrText.Block(_footer.rectTransform, Padding, y, inner, 28f);
                y += 32f;
            }
            _rect.sizeDelta = new Vector2(Width, y + Padding - 8f);
        }

        float Place(Text text, string content, float y, float width)
        {
            bool shown = !string.IsNullOrEmpty(content);
            text.gameObject.SetActive(shown);
            if (!shown) return y;
            text.text = content;
            float h = VrText.HeightFor(text, width);
            VrText.Block(text.rectTransform, Padding, y, width, h);
            return y + h + 10f;
        }

        Vector3 TargetPosition()
        {
            Vector3 forward = Quaternion.Euler(0f, VrPlacement.Yaw(_head.rotation), 0f) * Vector3.forward;
            return _head.position + forward * Distance + Vector3.down * BelowEyes;
        }

        /// <summary>直接放到視線前方（面板出現時）。</summary>
        public void SnapToHead()
        {
            transform.position = TargetPosition();
            _velocity = Vector3.zero;
            _recentering = false;
            VrText.FaceAwayFrom(transform, _head.position);
        }

        void Follow()
        {
            Vector3 target = TargetPosition();
            Vector3 toPanel = transform.position - _head.position;
            toPanel.y = 0f;
            Vector3 toTarget = target - _head.position;
            toTarget.y = 0f;
            if (Vector3.Angle(toPanel, toTarget) > RecenterAngle || Mathf.Abs(toPanel.magnitude - Distance) > 0.35f) _recentering = true;
            if (_recentering)
            {
                transform.position = Vector3.SmoothDamp(transform.position, target, ref _velocity, 0.25f, Mathf.Infinity, Time.unscaledDeltaTime);
                if ((transform.position - target).sqrMagnitude < 0.0004f) _recentering = false;
            }
            else
            {
                // 玩家實際坐下或站起來時，高度慢慢跟上
                Vector3 p = transform.position;
                p.y = Mathf.Lerp(p.y, target.y, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
                transform.position = p;
            }
            VrText.FaceAwayFrom(transform, _head.position);
        }
    }
}
