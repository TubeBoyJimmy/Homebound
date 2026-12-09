using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using Homebound.Core;
using Homebound.Runtime.Commute;

namespace Homebound.Runtime.Phone
{
    /// <summary>
    /// 手機（DESIGN.md §2.9：桌面按 Tab；M5 第四批）。這一批只能看，不能用手機開口問事情
    /// （對話的詢問要有事件才能跑；用訊息邀約之後再做）。
    /// <list type="bullet">
    /// <item>訊息：交換聯絡方式（朋友）之後，她會傳訊息，例如今天大概搭哪一班。今天的訊息在選班次時也會顯示在畫面上，不用開手機。</item>
    /// <item>通勤筆記：每個星期幾、每一班車，搭過幾次、其中幾次遇到她。從第一天就有，幫你摸出她的習慣。</item>
    /// </list>
    /// 用 IMGUI 畫（和對話框、除錯面板一樣是暫時的樣式）；VR 的版本之後再做。資料在 Core 的 <see cref="PhoneLog"/>，會存檔。
    /// <para>
    /// 第八批多兩頁（開著時按 ← → 換頁）：「筆記本」（她的事照六類列出來，不知道的顯示「？？？」和那一類還有幾件）、
    /// 「相簿」（回憶：標題、那一句話、哪一天；照片之後另一位會接）。錢包顯示在每一頁的標題旁邊（選班次的畫面也有）。資料在 Core 的 StoryState。
    /// </para>
    /// </summary>
    public sealed class PhoneView : MonoBehaviour
    {
        public const Key ToggleKey = Key.Tab;
        public const Key PreviousPageKey = Key.LeftArrow;
        public const Key NextPageKey = Key.RightArrow;
        const int MessagesShown = 8;

        /// <summary>手機的頁：訊息和通勤筆記、筆記本（她的事）、相簿。</summary>
        public enum Page { Messages, Notebook, Album }
        static readonly string[] PageNames = { "訊息", "筆記本", "相簿" };

        /// <summary>筆記本的六類（順序就是顯示的順序）和名稱。</summary>
        public static readonly (FactCategory category, string name)[] NotebookSections =
        {
            (FactCategory.Like, "喜歡的"), (FactCategory.Dislike, "不喜歡、不擅長的"), (FactCategory.Daily, "她的日常"),
            (FactCategory.Past, "她的過去"), (FactCategory.Wish, "她的願望"), (FactCategory.AboutYou, "和你有關的"),
        };

        /// <summary>現在顯示哪一頁。</summary>
        public Page CurrentPage { get; private set; }
        Vector2 _scroll;

        GameRoot _root;
        GUIStyle _panelStyle;
        GUIStyle _titleStyle;
        GUIStyle _textStyle;
        GUIStyle _cellStyle;
        GUIStyle _bannerStyle;

        public bool IsOpen { get; private set; }

        public void Init(GameRoot root)
        {
            _root = root;
        }

        void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb[ToggleKey].wasPressedThisFrame) Toggle();
            if (!IsOpen) return;
            if (kb[NextPageKey].wasPressedThisFrame) ShowPage((Page)(((int)CurrentPage + 1) % PageNames.Length));
            if (kb[PreviousPageKey].wasPressedThisFrame) ShowPage((Page)(((int)CurrentPage + PageNames.Length - 1) % PageNames.Length));
        }

        /// <summary>換到這一頁（測試也用這個）。</summary>
        public void ShowPage(Page page)
        {
            CurrentPage = page;
            _scroll = Vector2.zero;
        }

        /// <summary>
        /// 筆記本那一頁的文字：六類，每一類列出知道的事（你記下來的那一句），不知道的寫「？？？（還有幾件）」。測試也用這個檢查。
        /// 沒有她的事的資料時說一句還沒有內容。
        /// </summary>
        public string BuildNotebookText()
        {
            if (_root == null || _root.State == null) return string.Empty;
            StoryState story = _root.State.Story;
            if (!story.Catalog.HasStoryLayer) return "（還沒有她的事的資料）";
            var sb = new StringBuilder();
            sb.AppendLine($"知道 {story.KnownCount} 件（深的 {story.KnownDeepCount} 件）");
            foreach ((FactCategory category, string name) in NotebookSections)
            {
                int total = story.Catalog.CountIn(category);
                if (total == 0) continue;
                int known = 0;
                sb.AppendLine($"【{name}】");
                foreach (KnownFactRecord record in story.KnownFacts)
                {
                    FactInfo fact = story.Catalog.Fact(record.id);
                    if (fact == null || fact.Category != category) continue;
                    known++;
                    sb.AppendLine("・" + (fact.Note.Length > 0 ? fact.Note : fact.Id) + (record.uses > 0 ? "（用上過）" : string.Empty));
                }
                if (total > known) sb.AppendLine($"・？？？（還有 {total - known} 件）");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>相簿那一頁的文字：每一筆回憶的哪一天、標題、那一句話（舊的在上面）。測試也用這個檢查。</summary>
        public string BuildAlbumText()
        {
            if (_root == null || _root.State == null) return string.Empty;
            IReadOnlyList<MemoryRecord> memories = _root.State.Story.Memories;
            if (memories.Count == 0) return "（還沒有回憶。一起去個地方吧）";
            var sb = new StringBuilder();
            foreach (MemoryRecord m in memories)
            {
                sb.AppendLine($"第 {m.day + 1} 天　{(m.title.Length > 0 ? m.title : m.id)}");
                if (m.text.Length > 0) sb.AppendLine("　" + m.text);
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>每一頁標題旁邊的那一行：錢包。</summary>
        public string WalletLine() => _root != null && _root.State != null ? "錢包 " + CommuteLoop.Yen(_root.State.Story.Money) : string.Empty;

        public void Toggle()
        {
            IsOpen = !IsOpen;
        }

        /// <summary>她今天傳來的最後一則訊息；沒有就是空字串。「今天」是時鐘的日期（選班次時就是今天）。</summary>
        public string TodaysMessage()
        {
            if (_root == null || _root.State == null) return string.Empty;
            GameState state = _root.State;
            string text = string.Empty;
            foreach (PhoneMessage m in state.Phone.Messages)
                if (m.day == state.Clock.Day && m.from == CharacterIds.Heroine) text = m.text;
            return text;
        }

        /// <summary>選班次時畫面上顯示的那一行（今天有她的訊息才有）。</summary>
        public string Banner()
        {
            if (_root == null || _root.Commute == null || _root.Commute.Phase != CommutePhase.ChooseDeparture) return string.Empty;
            string text = TodaysMessage();
            return text.Length == 0 ? string.Empty : $"她的訊息：「{text}」";
        }

        /// <summary>最近的訊息（舊的在上面）。測試也用這個檢查內容。</summary>
        public string BuildMessagesText()
        {
            if (_root == null || _root.State == null) return string.Empty;
            IReadOnlyList<PhoneMessage> messages = _root.State.Phone.Messages;
            if (messages.Count == 0)
                return _root.State.Relationships.StageOf(CharacterIds.Heroine) >= RelationshipStage.Friends
                    ? "（還沒有訊息）"
                    : "（交換聯絡方式之後，她的訊息會出現在這裡）";
            var sb = new StringBuilder();
            for (int i = Mathf.Max(0, messages.Count - MessagesShown); i < messages.Count; i++)
            {
                PhoneMessage m = messages[i];
                sb.AppendLine($"第 {m.day + 1} 天　她：{m.text}");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>通勤筆記的一格：這個星期幾、這一班，「遇到幾次／搭過幾次」；沒搭過是「—」。</summary>
        public string NotebookCell(Weekday weekday, string departureId)
        {
            if (_root == null || _root.State == null) return "—";
            _root.State.Phone.Tally(weekday, departureId, out int rides, out int met);
            return rides == 0 ? "—" : $"{met}／{rides}";
        }

        void OnGUI()
        {
            if (_root == null || _root.State == null) return;
            EnsureStyles();
            Vector2 screen = UiScale.Apply();

            string banner = Banner();
            if (banner.Length > 0)
            {
                float bw = Mathf.Min(900f, screen.x - 40f);
                float bh = _bannerStyle.CalcHeight(new GUIContent(banner), bw);
                GUI.Box(new Rect((screen.x - bw) / 2f, screen.y / 2f - 130f - bh, bw, bh), banner, _bannerStyle);
            }

            if (!IsOpen) return;
            float width = Mathf.Min(520f, screen.x - 40f);
            float height = Mathf.Min(640f, screen.y - 40f);
            float x = screen.x - width - 20f;
            float y = 20f;
            GUI.Box(new Rect(x, y, width, height), GUIContent.none, _panelStyle);
            float inner = width - 32f;
            float cursor = y + 14f;

            GUI.Label(new Rect(x + 16f, cursor, inner, 30f), $"手機・{PageNames[(int)CurrentPage]}　{WalletLine()}　（← → 換頁　Tab 關閉）", _titleStyle);
            cursor += 38f;
            if (CurrentPage != Page.Messages)
            {
                string text = CurrentPage == Page.Notebook ? BuildNotebookText() : BuildAlbumText();
                float th = _textStyle.CalcHeight(new GUIContent(text), inner - 16f);
                Rect view = new Rect(x + 16f, cursor, inner, y + height - cursor - 14f);
                _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0f, 0f, inner - 16f, th));
                GUI.Label(new Rect(0f, 0f, inner - 16f, th), text, _textStyle);
                GUI.EndScrollView();
                return;
            }

            GUI.Label(new Rect(x + 16f, cursor, inner, 26f), "訊息", _titleStyle);
            cursor += 30f;
            string messages = BuildMessagesText();
            float mh = _textStyle.CalcHeight(new GUIContent(messages), inner);
            GUI.Label(new Rect(x + 16f, cursor, inner, mh), messages, _textStyle);
            cursor += mh + 18f;

            Timetable timetable = _root.Commute != null ? _root.Commute.Timetable : null;
            if (timetable == null) return;
            GUI.Label(new Rect(x + 16f, cursor, inner, 26f), "通勤筆記（遇到她／搭過，依星期幾）", _titleStyle);
            cursor += 32f;
            const float firstColumn = 92f;
            float column = (inner - firstColumn) / Mathf.Max(1, timetable.Departures.Count);
            for (int i = 0; i < timetable.Departures.Count; i++)
                GUI.Label(new Rect(x + 16f + firstColumn + column * i, cursor, column, 24f),
                    GameClock.Format(timetable.Departures[i].departureMinute), _cellStyle);
            cursor += 26f;
            Weekday today = _root.State.Clock.Weekday;
            foreach (Weekday weekday in new[] { Weekday.Monday, Weekday.Tuesday, Weekday.Wednesday, Weekday.Thursday, Weekday.Friday })
            {
                string name = "星期" + "一二三四五"[(int)weekday] + (weekday == today ? " ◀" : "");
                GUI.Label(new Rect(x + 16f, cursor, firstColumn, 24f), name, _textStyle);
                for (int i = 0; i < timetable.Departures.Count; i++)
                    GUI.Label(new Rect(x + 16f + firstColumn + column * i, cursor, column, 24f),
                        NotebookCell(weekday, timetable.Departures[i].id), _cellStyle);
                cursor += 26f;
            }
        }

        void EnsureStyles()
        {
            if (_panelStyle != null) return;
            var background = new Texture2D(1, 1);
            background.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.09f, 0.9f));
            background.Apply();
            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = background;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold };
            _titleStyle.normal.textColor = new Color(1f, 0.85f, 0.55f);
            _textStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            _textStyle.normal.textColor = Color.white;
            _cellStyle = new GUIStyle(_textStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false, fontSize = 16 };
            _bannerStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 20,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(16, 16, 10, 10),
            };
            _bannerStyle.normal.background = background;
            _bannerStyle.normal.textColor = new Color(1f, 0.95f, 0.8f);
        }
    }
}
