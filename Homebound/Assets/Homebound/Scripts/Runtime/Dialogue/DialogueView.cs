#nullable enable annotations
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Yarn.Unity;
using Homebound.Interaction;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 桌面的對話框（DESIGN.md §4.4 DialogueView）：畫面下方顯示說話的人、台詞和選項；畫面中間偏上可以顯示短暫的提示。
    /// <list type="bullet">
    /// <item>台詞：按 E（或空白鍵、Enter）繼續，由 DesktopInput 呼叫 <see cref="Continue"/>。</item>
    /// <item>選項：按數字鍵，經過意圖路由器送出「選擇」意圖（<see cref="IChoiceTarget"/>），
    /// 和遞東西、手勢一樣是玩家明確的動作（R5）。只顯示目前可以選的選項。</item>
    /// <item>內容出現的那一幀不接受繼續或選擇：用 E 遞出東西、開始對話的那一下，不會順便跳過第一句。</item>
    /// </list>
    /// 用 IMGUI 畫，和除錯面板一樣直接用系統字型顯示中文（暫時的樣式；VR 的世界空間對話框在 M1b 另做）。
    /// </summary>
    public sealed class DialogueView : DialoguePresenterBase, IChoiceTarget, IDialogueChoices
    {
        /// <summary>一頁最多幾個選項（桌面的數字鍵 1–9、VR 的面板九格）。</summary>
        public const int MaxOptions = 9;

        readonly List<string> _options = new List<string>();
        /// <summary>每個選項現在能不能選（第八批第三波：買不起的東西變灰、寫差多少，選了也沒有反應）。</summary>
        readonly List<bool> _enabled = new List<bool>();
        string _speaker = string.Empty;
        string _text = string.Empty;
        bool _lineWaiting;
        bool _continueRequested;
        bool _choosing;
        int _chosenIndex = -1;
        int _presentedFrame = -1;
        int _runningDialogues;
        string _hint = string.Empty;
        float _hintUntil;
        GUIStyle? _boxStyle;
        GUIStyle? _speakerStyle;
        GUIStyle? _textStyle;
        GUIStyle? _disabledStyle;
        GUIStyle? _footerStyle;
        GUIStyle? _hintStyle;

        public string InteractableName => "對話";

        /// <summary>有台詞或選項正在畫面上（玩家不能走動，E 鍵用來繼續）。</summary>
        public bool IsActive => _runningDialogues > 0 || _choosing;
        public bool IsShowingLine => _lineWaiting;
        public bool IsChoosing => _choosing;
        public string Speaker => _speaker;
        public string Text => _text;
        public IReadOnlyList<string> Options => _options;
        /// <summary>這個選項現在能不能選（沒有特別設定的都可以）。</summary>
        public bool IsOptionEnabled(int index) => index >= 0 && index < _enabled.Count && _enabled[index];
        public string Hint => Time.time < _hintUntil ? _hint : string.Empty;

        /// <summary>畫面中間偏上顯示一段提示（不會擋住操作），幾秒後消失。</summary>
        public void ShowHint(string text, float seconds)
        {
            _hint = text ?? string.Empty;
            _hintUntil = Time.time + seconds;
        }

        /// <summary>繼續到下一句。沒有台詞、或台詞在這一幀才出現時回傳 false。</summary>
        public bool Continue()
        {
            if (!_lineWaiting || Time.frameCount == _presentedFrame) return false;
            _continueRequested = true;
            return true;
        }

        public bool TryChoose(int choiceIndex, out string reason)
        {
            if (!_choosing)
            {
                reason = "現在沒有選項";
                return false;
            }
            if (Time.frameCount == _presentedFrame)
            {
                reason = "選項剛出現";
                return false;
            }
            if (choiceIndex < 0 || choiceIndex >= _options.Count)
            {
                reason = "沒有這個選項";
                return false;
            }
            if (!IsOptionEnabled(choiceIndex))
            {
                reason = "這個選項現在不能選";
                return false;
            }
            _chosenIndex = choiceIndex;
            reason = string.Empty;
            return true;
        }

        // ---- Yarn ----

        public override YarnTask OnDialogueStartedAsync(CancellationToken token)
        {
            _runningDialogues++;
            _hintUntil = 0f; // 對話開始，事件開頭的提示就不需要了
            return YarnTask.CompletedTask;
        }

        public override YarnTask OnDialogueCompleteAsync(CancellationToken token)
        {
            _runningDialogues = Mathf.Max(0, _runningDialogues - 1);
            ClearLine();
            return YarnTask.CompletedTask;
        }

        public override async YarnTask RunLineAsync(LocalizedLine line, LineCancellationToken token)
        {
            _speaker = line.CharacterName ?? string.Empty;
            _text = line.TextWithoutCharacterName.Text;
            _continueRequested = false;
            _lineWaiting = true;
            _presentedFrame = Time.frameCount;
            while (!_continueRequested && !token.IsNextContentRequested && this != null) await YarnTask.Yield();
            _lineWaiting = false;
        }

        public override async YarnTask<DialogueOption?> RunOptionsAsync(DialogueOption[] dialogueOptions, LineCancellationToken cancellationToken)
        {
            List<DialogueOption> available = dialogueOptions.Where(o => o.IsAvailable).Take(MaxOptions).ToList();
            // 所有選項都不能選時（例如條件都不成立），不要擺出空的選單讓玩家卡住：直接略過這組選項
            if (available.Count == 0) return null;
            BeginChoosing(available.Select(o => o.Line.TextWithoutCharacterName.Text));
            while (_chosenIndex < 0 && !cancellationToken.IsNextContentRequested && this != null) await YarnTask.Yield();
            int chosen = _chosenIndex;
            EndChoosing();
            return chosen >= 0 && chosen < available.Count ? available[chosen] : null;
        }

        // ---- 程式要求的選擇（例如回答她的邀請）----

        public Task<int> ChooseAsync(IReadOnlyList<string> labels, CancellationToken token) => ChooseAsync(labels, token, null);

        /// <summary>
        /// 和上面一樣，但有些選項可以不能選（第八批第三波：買不起的東西、錢不夠的去處）：畫成灰色，選了沒有反應。
        /// enabled 是 null 或比選項少時，沒寫到的都可以選。
        /// </summary>
        public async Task<int> ChooseAsync(IReadOnlyList<string> labels, CancellationToken token, IReadOnlyList<bool> enabled)
        {
            // 還在等的時候又被叫了一次（例如選班次的選單重新擺出來）：舊的那一次直接結束、不收尾，
            // 不然它收尾時會把新選單的選項清掉，畫面上就沒有選項可選（2026-12-09）
            int request = ++_programChoiceRequest;
            // 選項比一頁放得下的多：分頁，每頁最後一格是「看其他的」（選了換下一頁，最後一頁之後回到第一頁）。
            // 以前多出來的直接不顯示，第十個選項永遠選不到（2026-12-10 實機試玩：百貨的禮品區有九樣東西，「不買了」被擠掉；
            // 去處超過九個時最後一個也約不到）。回傳的是原本那一串裡的第幾個。
            bool paged = labels.Count > MaxOptions;
            int pages = paged ? (labels.Count + OptionsPerPage - 1) / OptionsPerPage : 1;
            int page = 0;
            while (true)
            {
                int first = paged ? page * OptionsPerPage : 0;
                int count = paged ? Mathf.Min(OptionsPerPage, labels.Count - first) : labels.Count;
                var pageLabels = new List<string>(count + 1);
                var pageEnabled = new List<bool>(count + 1);
                for (int i = 0; i < count; i++)
                {
                    pageLabels.Add(labels[first + i]);
                    pageEnabled.Add(enabled == null || first + i >= enabled.Count || enabled[first + i]);
                }
                if (paged)
                {
                    pageLabels.Add(MorePageLabel(page + 1, pages));
                    pageEnabled.Add(true);
                }
                BeginChoosing(pageLabels, pageEnabled);
                while (_chosenIndex < 0 && !token.IsCancellationRequested && this != null && request == _programChoiceRequest)
                    await YarnTask.Yield();
                if (request != _programChoiceRequest) return -1;
                int chosen = _chosenIndex;
                EndChoosing();
                if (paged && chosen == count)
                {
                    page = (page + 1) % pages;
                    continue;
                }
                return chosen < 0 ? chosen : first + chosen;
            }
        }

        /// <summary>分頁時一頁放幾個選項（最後一格留給翻頁）。</summary>
        public const int OptionsPerPage = MaxOptions - 1;

        /// <summary>分頁時最後一格的文字（page 從 1 算）。</summary>
        public static string MorePageLabel(int page, int pages) => $"看其他的（第 {page}／{pages} 頁）";

        int _programChoiceRequest;

        /// <summary>對話結束（包括中途出錯）後呼叫：清掉畫面上的台詞和選項，讓玩家可以繼續走動。</summary>
        public void ResetAfterDialogue()
        {
            _runningDialogues = 0;
            ClearLine();
            EndChoosing();
        }

        void BeginChoosing(IEnumerable<string> labels, IReadOnlyList<bool> enabled = null)
        {
            _options.Clear();
            _options.AddRange(labels);
            _enabled.Clear();
            for (int i = 0; i < _options.Count; i++) _enabled.Add(enabled == null || i >= enabled.Count || enabled[i]);
            _chosenIndex = -1;
            _choosing = true;
            _presentedFrame = Time.frameCount;
        }

        void EndChoosing()
        {
            _choosing = false;
            _options.Clear();
            _enabled.Clear();
            _chosenIndex = -1;
        }

        void ClearLine()
        {
            _speaker = string.Empty;
            _text = string.Empty;
            _lineWaiting = false;
        }

        // ---- 畫面 ----

        void OnGUI()
        {
            EnsureStyles();
            Vector2 screen = UiScale.Apply();

            // 提示放在準心下方（畫面上方是除錯面板）
            string hint = Hint;
            if (hint.Length > 0) GUI.Label(new Rect(screen.x / 2f - 400f, screen.y / 2f + 60f, 800f, 40f), hint, _hintStyle);

            if (!_lineWaiting && !_choosing) return;

            float width = Mathf.Min(1100f, screen.x - 60f);
            float x = (screen.x - width) / 2f;
            float inner = width - 40f;
            // 說話的人只在台詞時顯示；選項是玩家自己要說的話
            bool showSpeaker = _lineWaiting && _speaker.Length > 0;
            float height = 24f;
            if (showSpeaker) height += 30f;
            if (_lineWaiting) height += _textStyle!.CalcHeight(new GUIContent(_text), inner) + 8f;
            if (_choosing)
                foreach (string option in _options) height += _textStyle!.CalcHeight(new GUIContent(option), inner - 30f) + 6f;
            height += 30f;
            float y = screen.y - height - 30f;

            GUI.Box(new Rect(x, y, width, height), GUIContent.none, _boxStyle);
            float cursor = y + 14f;
            if (showSpeaker)
            {
                GUI.Label(new Rect(x + 20f, cursor, inner, 28f), _speaker, _speakerStyle);
                cursor += 30f;
            }
            if (_lineWaiting)
            {
                float h = _textStyle!.CalcHeight(new GUIContent(_text), inner);
                GUI.Label(new Rect(x + 20f, cursor, inner, h), _text, _textStyle);
                cursor += h + 8f;
            }
            if (_choosing)
            {
                for (int i = 0; i < _options.Count; i++)
                {
                    string label = $"{i + 1}.  {_options[i]}";
                    float h = _textStyle!.CalcHeight(new GUIContent(label), inner - 30f);
                    GUI.Label(new Rect(x + 40f, cursor, inner - 30f, h), label, IsOptionEnabled(i) ? _textStyle : _disabledStyle);
                    cursor += h + 6f;
                }
            }
            string footer = _choosing ? "按數字鍵選擇" : "[E] 繼續";
            GUI.Label(new Rect(x + 20f, y + height - 32f, inner, 26f), footer, _footerStyle);
        }

        void EnsureStyles()
        {
            if (_boxStyle != null) return;
            var background = new Texture2D(1, 1);
            background.SetPixel(0, 0, new Color(0.04f, 0.05f, 0.08f, 0.82f));
            background.Apply();
            _boxStyle = new GUIStyle(GUI.skin.box);
            _boxStyle.normal.background = background;
            _speakerStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            _speakerStyle.normal.textColor = new Color(1f, 0.85f, 0.55f);
            _textStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true };
            _textStyle.normal.textColor = Color.white;
            _disabledStyle = new GUIStyle(_textStyle);
            _disabledStyle.normal.textColor = new Color(0.55f, 0.56f, 0.6f);
            _footerStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleRight };
            _footerStyle.normal.textColor = new Color(0.75f, 0.78f, 0.85f);
            _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            _hintStyle.normal.textColor = new Color(1f, 0.95f, 0.8f);
        }
    }
}
