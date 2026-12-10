using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>事件簿的一行：哪一條、哪一天（還沒發生是 -1）、只會有一次、顯示的那一句。</summary>
    public sealed class EventBookRow
    {
        public EventBookData Entry;
        public int Day = -1;
        public bool OnlyOnce;
        public string Line = string.Empty;
        public bool Happened => Day >= 0;
    }

    /// <summary>事件簿的一組（你們之間、日常、一起去的地方、夜晚、日子）。</summary>
    public sealed class EventBookGroup
    {
        public string Group;
        public string Name;
        public readonly List<EventBookRow> Rows = new List<EventBookRow>();
    }

    /// <summary>
    /// 事件簿（collect1，設計第 3.4 節）：把現有的發生紀錄整理出來，<b>只能看、不能重演</b>（這裡沒有任何會開始事件或對話的東西）。
    /// <list type="number">
    /// <item>每一條照 eventbook.json（資料決定有哪幾條）。</item>
    /// <item>哪一天：有 memory 就用那一筆回憶的日子；不然找事件的發生紀錄裡 eventIds 的第一筆。</item>
    /// <item>還沒發生的寫「？？？」加很淡的提示——<b>只有同一組裡已經發生過至少一條時才出現</b>（一次都沒有夜晚的事件時，夜晚那一組整組不出現）。</item>
    /// <item>「只會有一次」：資料的 once，或事件定義是 oncePerSave 的。</item>
    /// </list>
    /// </summary>
    public static class EventBook
    {
        public static List<EventBookGroup> Build(CollectionCatalog catalog, GameState state)
        {
            var groups = new List<EventBookGroup>();
            if (catalog == null || state == null) return groups;
            RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
            foreach ((string id, string name) in CollectionCatalog.Groups)
            {
                var group = new EventBookGroup { Group = id, Name = name };
                bool any = false;
                foreach (EventBookData entry in catalog.EventBook)
                {
                    if (entry.group != id) continue;
                    var row = new EventBookRow { Entry = entry, Day = DayOf(entry, state), OnlyOnce = entry.once || OncePerSave(entry, state) };
                    bool flagged = entry.flag.Length == 0 || (her.flags != null && her.flags.Contains(entry.flag));
                    row.Line = flagged || entry.lineWithoutFlag.Length == 0 ? entry.line : entry.lineWithoutFlag;
                    if (row.Happened) any = true;
                    group.Rows.Add(row);
                }
                if (any) groups.Add(group);
            }
            return groups;
        }

        /// <summary>事件簿上發生過幾條、一共幾條（「日子」那一組不算）。</summary>
        public static (int have, int total) Count(CollectionCatalog catalog, GameState state)
        {
            int have = 0, total = 0;
            if (catalog == null || state == null) return (0, 0);
            foreach (EventBookData entry in catalog.EventBook)
            {
                if (entry.group == CollectionCatalog.UncountedGroup) continue;
                total++;
                if (DayOf(entry, state) >= 0) have++;
            }
            return (have, total);
        }

        /// <summary>這一條是哪一天發生的（還沒發生是 -1）。</summary>
        public static int DayOf(EventBookData entry, GameState state)
        {
            if (entry == null || state == null) return -1;
            if (entry.memory.Length > 0)
            {
                foreach (MemoryRecord m in state.Story.Memories)
                    if (m != null && m.id == entry.memory) return m.day;
                return -1;
            }
            int first = -1;
            foreach (EventFireRecord r in state.Events.History)
                if (r != null && entry.eventIds.Contains(r.eventId) && (first < 0 || r.day < first)) first = r.day;
            return first;
        }

        static bool OncePerSave(EventBookData entry, GameState state)
        {
            foreach (EventDefinition d in state.Events.Events)
                if (d != null && d.oncePerSave && entry.eventIds.Contains(d.id)) return true;
            return false;
        }
    }
}
