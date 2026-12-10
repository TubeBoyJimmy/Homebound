using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Collection
{
    /// <summary>
    /// 收藏和數值呈現在執行時要記的東西（collect1）：手機每一幀叫一次 <see cref="Tick"/>（手機一定在，不用改 GameRoot）。
    /// <list type="bullet">
    /// <item><b>今天開始時的三個數值</b>：「今天 +3」用。一天只在結束時存檔、讀檔一定是一天的開頭，所以記在記憶體就夠（設計第 3.1 節）。
    /// 「今天」和手機「我們」頁同一個算法：通勤中是出發那天（末班車過了午夜也一樣）、星期六是那一天，其他時候是時鐘的日期。</item>
    /// <item><b>提示</b>（和「筆記本多了一行」同一種，畫面中間偏上的那一行）：收藏多了一樣、數值的變動（照 <see cref="CollectionSpec.StatNotice"/>）。
    /// EventEnd：有人在說話（事件、對話）的時候先累積，結束了才出；Immediate：變的當下就出；Off：數值不出（收藏照樣出）。
    /// 提示那一格只有一行高：一次出一行，畫面上有別的提示（選班次、約會的結果）時排隊等它消失（最多等 12 秒），不蓋掉、不切掉別人的提示。</item>
    /// </list>
    /// </summary>
    public sealed class CollectionTracker
    {
        static CollectionTracker _current;

        GameState _state;
        int _dayKey = int.MinValue;
        RelationshipValues _dayStart;
        RelationshipValues _shown;
        static readonly List<string> PendingKeepsakes = new List<string>();

        /// <summary>最近一次出的提示（測試、讀本用）。</summary>
        public static string LastNotice { get; private set; } = string.Empty;
        /// <summary>出過幾次提示（測試用）。</summary>
        public static int NoticeCount { get; private set; }
        /// <summary>最近出過的幾行提示（讀本用；最多 8 行）。</summary>
        public static readonly List<string> Recent = new List<string>();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlay()
        {
            _current = null;
            PendingKeepsakes.Clear();
            LastNotice = string.Empty;
            NoticeCount = 0;
            Recent.Clear();
        }

        public CollectionTracker()
        {
            _current = this;
        }

        /// <summary>這一份狀態、這一天開始時的三個數值（手機和當天總結用；不是同一份狀態、同一天時是 null）。</summary>
        public static RelationshipValues? DayStart(GameState state, int day)
        {
            CollectionTracker t = _current;
            if (t == null || state == null || t._state != state || t._dayKey != day) return null;
            return t._dayStart;
        }

        /// <summary>收進了一樣（&lt;&lt;keepsake&gt;&gt;、買了給自己的）：下一次能出提示的時候說「收藏多了一樣：○○」。</summary>
        public static void Obtained(string keepsakeId)
        {
            if (!string.IsNullOrEmpty(keepsakeId)) PendingKeepsakes.Add(keepsakeId);
        }

        /// <summary>「今天」：通勤中是出發那天、星期六是那一天、其他時候是時鐘的日期（和手機「我們」頁一樣）。</summary>
        public static int TodayOf(GameRoot root)
        {
            if (root == null || root.State == null) return 0;
            return root.Commute != null && root.Commute.Today >= 0 ? root.Commute.Today : root.State.Clock.Day;
        }

        int _changeCount = -1;
        int _frame;
        RelationshipValues _now;

        public void Tick(GameRoot root)
        {
            if (root == null || root.State == null) return;
            GameState state = root.State;
            int today = TodayOf(root);
            // 數值只有在變動紀錄多了、換了一天、換了一份狀態時才重讀（每一幀複製一份關係太浪費：之後要在 VR 頭盔裡跑）；
            // 讀檔、除錯面板直接改的（不留紀錄）每 30 幀補看一次
            int changes = state.Relationships.Changes.Count;
            if (state != _state || today != _dayKey || changes != _changeCount || ++_frame % 30 == 0)
            {
                _now = RelationshipValues.Of(state);
                _changeCount = changes;
            }
            RelationshipValues now = _now;
            if (state != _state)
            {
                // 新遊戲、讀檔：從這一刻開始算（讀檔一定是一天的開頭）
                _state = state;
                _dayKey = today;
                _dayStart = now;
                _shown = now;
                PendingKeepsakes.Clear();
                _queue.Clear();
            }
            else if (today != _dayKey)
            {
                _dayKey = today;
                _dayStart = now;
                _shown = now;
            }

            if (!CollectionContent.ActiveFor(state))
            {
                _shown = now;
                PendingKeepsakes.Clear();
                return;
            }
            bool busy = state.ActiveEvent != null || (root.Dialogue != null && root.Dialogue.IsRunning);
            StatNoticeMode mode = CollectionSpec.StatNotice;
            var lines = new List<string>();
            if (!busy || mode == StatNoticeMode.Immediate)
            {
                foreach (string id in PendingKeepsakes)
                {
                    KeepsakeData k = CollectionContent.Catalog.Keepsake(id);
                    if (k != null) lines.Add(k.toast.Length > 0 ? k.toast : "收藏多了一樣：" + k.name);
                }
                PendingKeepsakes.Clear();
            }
            if (mode == StatNoticeMode.Off) _shown = now;
            else if (!now.Equals(_shown) && (!busy || mode == StatNoticeMode.Immediate))
            {
                string change = RelationshipSummary.ChangeNotice(_shown, now);
                if (change.Length > 0) lines.Add(change);
                _shown = now;
            }
            foreach (string line in lines)
                if (_queue.Count < MaxQueued) _queue.Add((line, Time.time));
            ShowNext(root);
        }

        /// <summary>還沒出的提示（一次一行：提示那一格只有一行高，兩行會被切掉）。</summary>
        readonly List<(string text, float since)> _queue = new List<(string text, float since)>();
        const int MaxQueued = 4;
        /// <summary>畫面上有別的提示時最多等幾秒（等不到就照樣出）。</summary>
        const float MaxWaitSeconds = 12f;

        /// <summary>提示那一格空著才出下一行（不蓋掉、不切掉別的提示，例如選班次、約會的結果）；等太久就照樣出。</summary>
        void ShowNext(GameRoot root)
        {
            if (_queue.Count == 0) return;
            var view = root.Dialogue != null ? root.Dialogue.View : null;
            if (view == null)
            {
                _queue.Clear();
                return;
            }
            if (view.Hint.Length > 0 && Time.time - _queue[0].since < MaxWaitSeconds) return;
            string text = _queue[0].text;
            _queue.RemoveAt(0);
            LastNotice = text;
            NoticeCount++;
            Recent.Add(text);
            if (Recent.Count > 8) Recent.RemoveAt(0);
            view.ShowHint(text, CollectionSpec.NoticeSeconds);
        }
    }
}
