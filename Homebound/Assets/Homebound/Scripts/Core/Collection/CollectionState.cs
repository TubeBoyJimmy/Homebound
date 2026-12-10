using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 收藏的狀態（collect1）：拿到了哪幾樣、婉拒了哪幾樣、她提過哪一樣、收藏頁上次看到哪一天。會存檔（<see cref="SaveData.collection"/>）。
    /// <para><b>底線</b>（設計第 9 節）：這裡的任何一筆都不是回憶、不碰關係的數值（這個類別根本拿不到 <see cref="RelationshipService"/>）、
    /// 不多給「知道的事」。告白要的回憶筆數（<see cref="StoryState.MilestoneMemoryCount"/>）、十二週的節奏都不受影響。</para>
    /// 「今天演過收藏的那一段沒」只記在記憶體（一天最多一段；讀檔一定是一天的開頭，不用存）。
    /// </summary>
    public sealed class CollectionState
    {
        /// <summary>她提過的紀錄最多留幾筆（舊的先丟）。</summary>
        public const int MaxTalks = 200;

        readonly List<KeepsakeRecord> _records = new List<KeepsakeRecord>();
        readonly List<string> _declined = new List<string>();
        readonly List<TopicChatRecord> _talks = new List<TopicChatRecord>();
        readonly List<DuoRecord> _duo = new List<DuoRecord>();
        int _momentDay = -1;
        readonly HashSet<string> _momentKeys = new HashSet<string>();

        public IReadOnlyList<KeepsakeRecord> Records => _records;
        public IReadOnlyList<string> Declined => _declined;
        public IReadOnlyList<TopicChatRecord> Talks => _talks;
        public IReadOnlyList<DuoRecord> Duo => _duo;

        /// <summary>收藏頁上次看過是哪一天（沒看過是 -1）。這一天之後拿到的標「新」。</summary>
        public int SeenDay { get; private set; } = -1;

        /// <summary>這一次開遊戲以來、還沒在收藏頁看過的（同一天拿到、同一天看過的也要分得出來；不存檔）。</summary>
        readonly HashSet<string> _unseenSinceLoad = new HashSet<string>();

        public bool Has(string id) => Record(id) != null;

        public KeepsakeRecord Record(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (KeepsakeRecord r in _records)
                if (r.id == id) return r;
            return null;
        }

        /// <summary>收進收藏（重複呼叫不加；婉拒過的不加）。回傳有沒有新增。不碰任何數值、不寫回憶。</summary>
        public bool Add(string id, int day, string venue)
        {
            if (string.IsNullOrEmpty(id) || Has(id) || IsDeclined(id)) return false;
            _records.Add(new KeepsakeRecord { id = id, day = day, venue = venue ?? string.Empty });
            _unseenSinceLoad.Add(id);
            return true;
        }

        public bool IsDeclined(string id) => !string.IsNullOrEmpty(id) && _declined.Contains(id);

        /// <summary>她給、你婉拒了（不會再來）。已經拿到的不算婉拒。回傳有沒有新記下。</summary>
        public bool Decline(string id)
        {
            if (string.IsNullOrEmpty(id) || Has(id) || IsDeclined(id)) return false;
            _declined.Add(id);
            return true;
        }

        /// <summary>這一樣已經有結果了（拿到了，或婉拒了）：她不會再給一次。</summary>
        public bool IsSettled(string id) => Has(id) || IsDeclined(id);

        /// <summary>她提起了這一樣（冷卻用）。</summary>
        public void RecordTalk(string id, int day)
        {
            if (string.IsNullOrEmpty(id)) return;
            _talks.Add(new TopicChatRecord { id = id, day = day });
            if (_talks.Count > MaxTalks) _talks.RemoveRange(0, _talks.Count - MaxTalks);
        }

        public int TalkCount(string id)
        {
            int count = 0;
            foreach (TopicChatRecord t in _talks)
                if (t.id == id) count++;
            return count;
        }

        /// <summary>她最近一次提起這一樣是哪一天（沒提過是 -1）。</summary>
        public int LastTalkDay(string id)
        {
            int last = -1;
            foreach (TopicChatRecord t in _talks)
                if (t.id == id && t.day > last) last = t.day;
            return last;
        }

        /// <summary>這一樣在收藏頁上要不要標「新」：上次看過收藏頁之後拿到的。</summary>
        public bool IsNew(KeepsakeRecord record) => record != null && (record.day > SeenDay || _unseenSinceLoad.Contains(record.id));

        /// <summary>看過收藏頁了（離開那一頁的時候）：之前的都不再標「新」。</summary>
        public void MarkSeen(int day)
        {
            if (day > SeenDay) SeenDay = day;
            _unseenSinceLoad.Clear();
        }

        // ---- 一天最多一段（她送你、她提起）：只記在記憶體 ----

        /// <summary>今天已經演過（或決定要演）收藏的那一段了。</summary>
        public bool MomentUsedOn(int day) => _momentDay == day;

        /// <summary>這一次（key：事件的那一次）已經問過要不要演了（同一次只問一次：一個開場不會連兩段）。</summary>
        public bool MomentAskedIn(string key) => !string.IsNullOrEmpty(key) && _momentKeys.Contains(key);

        /// <summary>記下：這一次問過了；played 是 true 時，今天這一段就用掉了。keepsakeId：演的是哪一樣（她送的、她提的；沒有演是空字串）。</summary>
        public void MarkMoment(int day, string key, bool played, string keepsakeId = "")
        {
            if (!string.IsNullOrEmpty(key))
            {
                _momentKeys.Add(key);
                if (played && !string.IsNullOrEmpty(keepsakeId)) _momentKeepsake[key] = keepsakeId;
            }
            if (played) _momentDay = day;
        }

        readonly Dictionary<string, string> _momentKeepsake = new Dictionary<string, string>();

        /// <summary>這一次（key：事件的那一次）演的那一段是哪一樣（沒有演是空字串）。</summary>
        public string MomentKeepsakeIn(string key) =>
            !string.IsNullOrEmpty(key) && _momentKeepsake.TryGetValue(key, out string id) ? id : string.Empty;

        /// <summary>
        /// 拍了一張合照（第八批 collect2）：一次約會（group）、一種（kind：selfie／booth／helper）一筆，記張數。不是回憶、不碰任何數值。
        /// </summary>
        public void RecordDuo(string group, int day, string venue, string kind)
        {
            if (string.IsNullOrEmpty(group)) return;
            foreach (DuoRecord d in _duo)
                if (d.group == group && d.kind == kind)
                {
                    d.count++;
                    return;
                }
            _duo.Add(new DuoRecord { group = group, day = day, venue = venue ?? string.Empty, kind = kind ?? string.Empty, count = 1 });
        }

        // ---- 存檔 ----

        public CollectionSaveData Capture()
        {
            var data = new CollectionSaveData { seenDay = SeenDay };
            foreach (KeepsakeRecord r in _records) data.keepsakes.Add(new KeepsakeRecord { id = r.id, day = r.day, venue = r.venue });
            data.declined.AddRange(_declined);
            foreach (TopicChatRecord t in _talks) data.talks.Add(new TopicChatRecord { id = t.id, day = t.day });
            foreach (DuoRecord d in _duo) data.duo.Add(new DuoRecord { group = d.group, day = d.day, venue = d.venue, kind = d.kind, count = d.count });
            return data;
        }

        /// <summary>讀檔：以存檔內容取代目前的狀態。沒有這一段（舊存檔）時從空的開始。</summary>
        public void Restore(CollectionSaveData data)
        {
            _records.Clear();
            _declined.Clear();
            _talks.Clear();
            _duo.Clear();
            _unseenSinceLoad.Clear();
            _momentKeys.Clear();
            _momentKeepsake.Clear();
            _momentDay = -1;
            SeenDay = -1;
            if (data == null) return;
            SeenDay = data.seenDay;
            if (data.keepsakes != null)
                foreach (KeepsakeRecord r in data.keepsakes)
                    if (r != null && !string.IsNullOrEmpty(r.id) && !Has(r.id))
                        _records.Add(new KeepsakeRecord { id = r.id, day = r.day, venue = r.venue ?? string.Empty });
            if (data.declined != null)
                foreach (string id in data.declined)
                    if (!string.IsNullOrEmpty(id) && !_declined.Contains(id)) _declined.Add(id);
            if (data.talks != null)
                foreach (TopicChatRecord t in data.talks)
                    if (t != null && !string.IsNullOrEmpty(t.id)) _talks.Add(new TopicChatRecord { id = t.id, day = t.day });
            if (data.duo != null)
                foreach (DuoRecord d in data.duo)
                    if (d != null) _duo.Add(new DuoRecord { group = d.group ?? string.Empty, day = d.day, venue = d.venue ?? string.Empty, kind = d.kind ?? string.Empty, count = d.count });
        }
    }

    /// <summary>男主角（你）在存檔裡的部分：年齡（第三段的台詞用；這一段只負責存讀，舊存檔是預設的 30 歲）。</summary>
    public sealed class ProtagonistState
    {
        public int Age { get; private set; } = ProtagonistSaveData.DefaultAge;

        public ProtagonistSaveData Capture() => new ProtagonistSaveData { age = Age };

        public void Restore(ProtagonistSaveData data)
        {
            Age = data != null && data.age >= ProtagonistSaveData.MinimumAge ? data.age : ProtagonistSaveData.DefaultAge;
        }
    }
}
