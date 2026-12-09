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
    /// </summary>
    public sealed class PhoneView : MonoBehaviour
    {
        public const Key ToggleKey = Key.Tab;
        const int MessagesShown = 8;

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
            if (kb != null && kb[ToggleKey].wasPressedThisFrame) Toggle();
        }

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

            GUI.Label(new Rect(x + 16f, cursor, inner, 30f), "手機　（Tab 關閉）", _titleStyle);
            cursor += 38f;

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
