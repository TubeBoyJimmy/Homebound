using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 事件導演（DESIGN.md §4.3）：依條件挑出這一格要發生的事件。
    /// 順序固定（優先度高的先、同優先度依 id），隨機由存檔種子決定，所以結果可以重現。
    /// </summary>
    public sealed class EventDirector
    {
        readonly List<EventDefinition> _events;
        readonly RelationshipService _relationships;
        readonly List<EventFireRecord> _history = new List<EventFireRecord>();

        public EventDirector(IEnumerable<EventDefinition> events, RelationshipService relationships)
        {
            _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
            _events = new List<EventDefinition>(events ?? Array.Empty<EventDefinition>());

            var problems = Validate(_events);
            if (problems.Count > 0) throw new ArgumentException("事件資料有誤：" + string.Join("；", problems));

            _events.Sort((a, b) =>
            {
                int byPriority = b.priority.CompareTo(a.priority);
                return byPriority != 0 ? byPriority : string.CompareOrdinal(a.id, b.id);
            });
        }

        public IReadOnlyList<EventDefinition> Events => _events;
        public IReadOnlyList<EventFireRecord> History => _history;

        /// <summary>挑出這一格要發生的事件；沒有就回傳 null。</summary>
        public EventDefinition Select(EventContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            foreach (var e in _events)
            {
                if (WhyNotEligible(e, context) != null) continue;
                var rng = DeterministicRandom.For(context.Seed, context.Day, "event:" + context.SlotId + ":" + e.id);
                if (rng.Chance(e.chance)) return e;
            }
            return null;
        }

        /// <summary>
        /// 和 <see cref="Select(EventContext)"/> 一樣，但只考慮 filter 接受的事件（例如通勤時只讓 E1 自動發生）。
        /// 每個事件擲機率的方式不變（同一格、同一個事件的結果相同），所以加上篩選不會改變其他事件的結果。
        /// </summary>
        public EventDefinition Select(EventContext context, Func<EventDefinition, bool> filter)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (filter == null) return Select(context);
            foreach (var e in _events)
            {
                if (!filter(e) || WhyNotEligible(e, context) != null) continue;
                var rng = DeterministicRandom.For(context.Seed, context.Day, "event:" + context.SlotId + ":" + e.id);
                if (rng.Chance(e.chance)) return e;
            }
            return null;
        }

        /// <summary>除錯面板用：跳過隨機，但其他條件照樣要符合；不符合時 whyNot 說明原因。</summary>
        public EventDefinition SelectIgnoringChance(EventContext context, string eventId, out string whyNot)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            foreach (var e in _events)
            {
                if (e.id != eventId) continue;
                whyNot = WhyNotEligible(e, context);
                return whyNot == null ? e : null;
            }
            whyNot = $"找不到事件 {eventId}";
            return null;
        }

        /// <summary>回傳事件不能發生的第一個原因；可以發生時回傳 null（除錯面板用）。</summary>
        public string WhyNotEligible(EventDefinition e, EventContext context)
        {
            if (e.locationIds.Count > 0 && !e.locationIds.Contains(context.LocationId)) return "地點不符";
            if (e.periods.Count > 0 && !e.periods.Contains(context.Period)) return "時段不符";
            if (e.requiredPrivacy == PrivacyRequirement.PublicOnly && context.Privacy != LocationPrivacy.Public)
                return "只能在公共地點發生";
            if (e.requiredPrivacy == PrivacyRequirement.PrivateOnly && context.Privacy != LocationPrivacy.Private)
                return "只能在私人地點發生";
            if (e.requiresCharacterPresent && !context.CharacterPresent) return "角色不在場";

            var r = _relationships.Live(e.characterId);
            if (r.stage < e.minimumStage) return "關係階段太低";
            if (r.stage > e.maximumStage) return "關係階段太高";
            if (r.familiarity < e.minimumFamiliarity) return "熟悉度不足";
            if (r.affection < e.minimumAffection) return "好感不足";
            if (r.trust < e.minimumTrust) return "信任不足";
            foreach (var flag in e.requiredFlags)
                if (!r.flags.Contains(flag)) return $"缺少旗標 {flag}";
            foreach (var flag in e.forbiddenFlags)
                if (r.flags.Contains(flag)) return $"有排除的旗標 {flag}";

            int lastDay = LastFiredDay(e.id);
            if (e.oncePerSave && lastDay >= 0) return "只能發生一次，已經發生過";
            if (e.cooldownDays > 0 && lastDay >= 0 && context.Day - lastDay < e.cooldownDays) return "冷卻中";
            return null;
        }

        public void MarkFired(EventDefinition e, int day)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            _history.Add(new EventFireRecord { eventId = e.id, day = day });
        }

        public List<EventFireRecord> CaptureHistory()
        {
            var list = new List<EventFireRecord>();
            foreach (var r in _history) list.Add(new EventFireRecord { eventId = r.eventId, day = r.day });
            return list;
        }

        public void RestoreHistory(IEnumerable<EventFireRecord> records)
        {
            _history.Clear();
            if (records == null) return;
            foreach (var r in records)
                if (r != null && !string.IsNullOrEmpty(r.eventId))
                    _history.Add(new EventFireRecord { eventId = r.eventId, day = r.day });
        }

        public static List<string> Validate(IEnumerable<EventDefinition> events)
        {
            var problems = new List<string>();
            var ids = new HashSet<string>();
            foreach (var e in events)
            {
                if (e == null)
                {
                    problems.Add("有空的事件定義");
                    continue;
                }
                if (string.IsNullOrEmpty(e.id) || !ids.Add(e.id)) problems.Add($"事件 id 空白或重複：{e.id}");
                if (string.IsNullOrEmpty(e.characterId) || e.characterId == CharacterIds.Player)
                    problems.Add($"{e.id}：必須指定玩家以外的角色");
                if (e.chance < 0 || e.chance > 1) problems.Add($"{e.id}：機率必須在 0–1 之間");
                if (e.minimumStage > e.maximumStage) problems.Add($"{e.id}：最低階段高於最高階段");
                if (e.cooldownDays < 0) problems.Add($"{e.id}：冷卻天數不能是負的");
                if (e.locationIds == null || e.periods == null || e.requiredFlags == null || e.forbiddenFlags == null)
                    problems.Add($"{e.id}：清單欄位不能是 null");
            }
            return problems;
        }

        int LastFiredDay(string eventId)
        {
            int last = -1;
            foreach (var r in _history)
                if (r.eventId == eventId && r.day > last) last = r.day;
            return last;
        }
    }
}
