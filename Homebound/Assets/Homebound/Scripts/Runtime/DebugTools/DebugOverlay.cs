using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using Homebound.Core;
using Homebound.Interaction;

namespace Homebound.Runtime.DebugTools
{
    /// <summary>
    /// 除錯面板 v1（只讀）：遊戲內時間、女主角的關係數值、最近的同意紀錄、手上拿的東西、最近一次動作。
    /// 按 F1 開關。
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        const int ConsentLinesShown = 3;

        readonly StringBuilder _text = new StringBuilder();
        GameState _state;
        InteractionRouter _router;
        GUIStyle _style;

        public bool Visible { get; set; } = true;

        public void Init(GameState state, InteractionRouter router)
        {
            _state = state;
            _router = router;
        }

        void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) Visible = !Visible;
        }

        /// <summary>面板上顯示的文字（測試也用這個檢查內容）。</summary>
        public string BuildText()
        {
            _text.Clear();
            if (_state == null) return "（GameState 尚未建立）";

            GameClock clock = _state.Clock;
            _text.AppendLine($"Day {clock.Day}（{WeekdayName(clock.Weekday)}）{GameClock.Format(clock.MinuteOfDay)}");

            RelationshipState r = _state.Relationships.Get(CharacterIds.Heroine);
            _text.AppendLine($"女主角：{StageName(r.stage)}　熟悉度 {r.familiarity}　好感 {r.affection}　信任 {r.trust}　心情 {MoodName(r.mood)}");

            IReadOnlyList<ConsentResolution> log = _state.Consent.Log;
            if (log.Count == 0) _text.AppendLine("同意紀錄：（無）");
            for (int i = System.Math.Max(0, log.Count - ConsentLinesShown); i < log.Count; i++)
                _text.AppendLine("同意紀錄：" + log[i]);

            if (_router != null)
            {
                IGrabbable held = _router.HeldIn(HandSide.Right);
                _text.AppendLine($"右手：{(held == null ? "（空）" : held.InteractableName)}　{(_router.IsSeated ? "坐著" : "站著")}");
                if (_router.LastResult.HasValue) _text.AppendLine("最近的動作：" + _router.LastResult.Value);
            }

            _text.Append("按鍵：點畫面鎖定游標／Esc 解除　WASD 移動　E 動作　F 放開　Q 揮手　F1 面板");
            return _text.ToString();
        }

        void OnGUI()
        {
            if (!Visible) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = 14,
                    wordWrap = true,
                    padding = new RectOffset(8, 8, 6, 6),
                };
            }
            GUI.Box(new Rect(10f, 10f, 620f, 150f), BuildText(), _style);
        }

        static string WeekdayName(Weekday weekday)
        {
            switch (weekday)
            {
                case Weekday.Monday: return "一";
                case Weekday.Tuesday: return "二";
                case Weekday.Wednesday: return "三";
                case Weekday.Thursday: return "四";
                case Weekday.Friday: return "五";
                case Weekday.Saturday: return "六";
                default: return "日";
            }
        }

        static string StageName(RelationshipStage stage)
        {
            switch (stage)
            {
                case RelationshipStage.Recognized: return "認得臉";
                case RelationshipStage.Acquaintance: return "點頭之交";
                case RelationshipStage.Chatting: return "聊得來";
                case RelationshipStage.Friends: return "朋友";
                case RelationshipStage.Dating: return "曖昧";
                default: return "戀人";
            }
        }

        static string MoodName(Mood mood)
        {
            switch (mood)
            {
                case Mood.Happy: return "開心";
                case Mood.Tired: return "疲累";
                case Mood.Stressed: return "壓力大";
                default: return "普通";
            }
        }
    }
}
