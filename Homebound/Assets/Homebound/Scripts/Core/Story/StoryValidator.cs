using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Homebound.Core
{
    /// <summary>檢查出來的一個問題。錯誤：那一筆資料用不了或會出錯；警告：遊戲照樣跑，但內容可能不夠、或不合約定。</summary>
    public readonly struct StoryIssue
    {
        public readonly bool IsError;
        /// <summary>哪個檔（facts.json…）。</summary>
        public readonly string File;
        public readonly string Message;

        public StoryIssue(bool isError, string file, string message)
        {
            IsError = isError;
            File = file;
            Message = message;
        }

        public override string ToString() => $"{(IsError ? "錯誤" : "警告")}｜{File}：{Message}";
    }

    /// <summary>
    /// 「她的事」七個檔的檢查器（照 STORY-DATA.md）：id 的格式和不重複、互相引用都找得到、minStage 的先後、每個話題的事有 topic、
    /// 活動揭曉的事有 date 而且不是深的、分數的範圍、對話節點的命名、每個地方 × 階段的話題夠不夠（不夠是警告），
    /// 以及里程碑的條件用這套資料走不走得到（走不到是警告）。結果是一串白話的問題；沒有問題是空的。
    /// 檔案缺的不在這裡算問題（Runtime 會另外說一次「這些檔還沒有」）。
    /// </summary>
    public static class StoryValidator
    {
        static readonly Regex IdPattern = new Regex("^[a-z0-9_]+$");
        static readonly string[] Places = { StoryCatalog.Platform, StoryCatalog.Overtime, StoryCatalog.Train, StoryCatalog.Date };
        static readonly string[] LearnNames = { "topic", "observe", "event", "date" };
        /// <summary>每個地方 × 每個階段（1–5）至少幾個話題（不夠是警告）。</summary>
        public const int TopicsPerPlaceAndStage = 4;
        public const int MaxNoteLength = 30;
        public const int MaxMemoryTextLength = 50;
        public const int MinSmallTalk = 24;

        public static List<StoryIssue> Validate(StoryContentData data, StoryRules rules = null)
        {
            var issues = new List<StoryIssue>();
            if (data == null) return issues;
            rules = rules ?? new StoryRules();

            var facts = new Dictionary<string, FactData>();
            var venues = new Dictionary<string, VenueData>();
            var memories = new Dictionary<string, MemoryData>();

            // ---- facts.json ----
            const string factsFile = "facts.json";
            if (data.facts != null)
            {
                Version(issues, factsFile, data.facts.version);
                foreach (FactData f in data.facts.facts ?? new List<FactData>())
                {
                    if (!CheckId(issues, factsFile, "事", f?.id, facts.ContainsKey(f?.id ?? string.Empty))) continue;
                    facts.Add(f.id, f);
                    if (!StoryCatalog.TryParse(f.category, out FactCategory _))
                        Error(issues, factsFile, $"{f.id}：category「{f.category}」不認得（Like、Dislike、Daily、Past、Wish、AboutYou）");
                    if (f.depth < 1 || f.depth > 3) Error(issues, factsFile, $"{f.id}：depth 要是 1、2、3（現在是 {f.depth}）");
                    StageRange(issues, factsFile, f.id, f.minStage);
                    if (string.IsNullOrWhiteSpace(f.note)) Error(issues, factsFile, $"{f.id}：note 是空的（筆記本上要顯示的一句話）");
                    else if (f.note.Length > MaxNoteLength) Warn(issues, factsFile, $"{f.id}：note 有 {f.note.Length} 個字，超過 {MaxNoteLength} 個");
                    if (f.learn == null || f.learn.Count == 0) Error(issues, factsFile, $"{f.id}：learn 至少要有一種（topic、observe、event、date）");
                    else
                        foreach (string l in f.learn)
                            if (Array.IndexOf(LearnNames, l) < 0) Error(issues, factsFile, $"{f.id}：learn 裡的「{l}」不認得");
                    if (f.tags != null)
                        foreach (string tag in f.tags)
                            if (string.IsNullOrEmpty(tag) || !IdPattern.IsMatch(tag)) Warn(issues, factsFile, $"{f.id}：tag「{tag}」要用英文小寫");
                }
            }

            // ---- venues.json（先讀，話題的 date:<去處> 要用）----
            const string venuesFile = "venues.json";
            if (data.venues != null)
            {
                Version(issues, venuesFile, data.venues.version);
                foreach (VenueData v in data.venues.venues ?? new List<VenueData>())
                {
                    if (!CheckId(issues, venuesFile, "去處", v?.id, venues.ContainsKey(v?.id ?? string.Empty))) continue;
                    venues.Add(v.id, v);
                    if (!Contains(StoryCatalog.KnownVenueIds, v.id))
                        Warn(issues, venuesFile, $"{v.id}：不是約好的十個去處之一（{string.Join("、", StoryCatalog.KnownVenueIds)}）");
                    if (string.IsNullOrWhiteSpace(v.name)) Warn(issues, venuesFile, $"{v.id}：name 是空的");
                    if (v.cost < 0) Error(issues, venuesFile, $"{v.id}：cost 不能是負的");
                    Fits(issues, venuesFile, v.id, v.fit, facts);
                    foreach (MoodFitData m in v.moodFit ?? new List<MoodFitData>())
                    {
                        if (m == null || !StoryCatalog.TryParse(m.mood, out Mood _))
                            Error(issues, venuesFile, $"{v.id}：moodFit 的心情「{m?.mood}」不認得（Neutral、Happy、Tired、Stressed）");
                        else if (m.score < -2 || m.score > 2) Error(issues, venuesFile, $"{v.id}：moodFit {m.mood} 的分數 {m.score} 超出 −2 到 +2");
                    }
                    StoryCatalog.KnownActivityIds.TryGetValue(v.id, out string[] expected);
                    var activityIds = new HashSet<string>();
                    foreach (ActivityData a in v.activities ?? new List<ActivityData>())
                    {
                        string where = $"{v.id} 的活動";
                        if (!CheckId(issues, venuesFile, where, a?.id, activityIds.Contains(a?.id ?? string.Empty))) continue;
                        activityIds.Add(a.id);
                        if (expected != null && Array.IndexOf(expected, a.id) < 0)
                            Warn(issues, venuesFile, $"{v.id}：活動「{a.id}」不在 STORY-DATA.md 第 9 節的表裡（地點的活動點照那張表放）");
                        if (a.cost < 0) Error(issues, venuesFile, $"{v.id}.{a.id}：cost 不能是負的");
                        Fits(issues, venuesFile, $"{v.id}.{a.id}", a.fit, facts);
                        if (!string.IsNullOrEmpty(a.reveals))
                        {
                            if (!facts.TryGetValue(a.reveals, out FactData revealed)) Error(issues, venuesFile, $"{v.id}.{a.id}：reveals 的「{a.reveals}」不在 facts.json");
                            else
                            {
                                if (revealed.depth >= 3) Error(issues, venuesFile, $"{v.id}.{a.id}：reveals 的「{a.reveals}」是深的事（深的事只能聊出來）");
                                if (!HasLearn(revealed, "date")) Error(issues, venuesFile, $"{v.id}.{a.id}：reveals 的「{a.reveals}」的 learn 沒有 date");
                            }
                        }
                        string node = $"Act_{v.id}_{a.id}";
                        if (a.node != node) Error(issues, venuesFile, $"{v.id}.{a.id}：node 要是 {node}（現在是「{a.node}」）");
                    }
                    if (expected != null)
                        foreach (string id in expected)
                            if (!activityIds.Contains(id)) Warn(issues, venuesFile, $"{v.id}：少了活動「{id}」（STORY-DATA.md 第 9 節）");
                }
            }

            // ---- topics.json ----
            const string topicsFile = "topics.json";
            var topicIds = new HashSet<string>();
            if (data.topics != null)
            {
                Version(issues, topicsFile, data.topics.version);
                foreach (TopicData t in data.topics.topics ?? new List<TopicData>())
                {
                    if (!CheckId(issues, topicsFile, "話題", t?.id, topicIds.Contains(t?.id ?? string.Empty))) continue;
                    topicIds.Add(t.id);
                    if (string.IsNullOrWhiteSpace(t.prompt)) Error(issues, topicsFile, $"{t.id}：prompt 是空的（玩家選的那一句）");
                    StageRange(issues, topicsFile, t.id, t.minStage);
                    if (!facts.TryGetValue(t.fact ?? string.Empty, out FactData fact)) Error(issues, topicsFile, $"{t.id}：fact「{t.fact}」不在 facts.json");
                    else
                    {
                        if (!HasLearn(fact, "topic")) Error(issues, topicsFile, $"{t.id}：fact「{t.fact}」的 learn 沒有 topic");
                        if (t.minStage < fact.minStage) Error(issues, topicsFile, $"{t.id}：minStage {t.minStage} 比那件事的 minStage {fact.minStage} 小");
                    }
                    Where(issues, topicsFile, t.id, t.where, venues);
                    foreach (string r in t.requires ?? new List<string>())
                        if (!facts.ContainsKey(r ?? string.Empty)) Error(issues, topicsFile, $"{t.id}：requires 的「{r}」不在 facts.json");
                        else if (r == t.fact) Error(issues, topicsFile, $"{t.id}：requires 不能是自己要知道的那件事");
                    if (t.node != "Topic_" + t.id) Error(issues, topicsFile, $"{t.id}：node 要是 Topic_{t.id}（現在是「{t.node}」）");
                }
                CoverageWarnings(issues, topicsFile, data.topics.topics);
            }

            // ---- smalltalk.json ----
            const string smallTalkFile = "smalltalk.json";
            if (data.smallTalk != null)
            {
                Version(issues, smallTalkFile, data.smallTalk.version);
                var ids = new HashSet<string>();
                var stages = new HashSet<int>();
                foreach (SmallTalkData s in data.smallTalk.lines ?? new List<SmallTalkData>())
                {
                    if (!CheckId(issues, smallTalkFile, "隨便聊聊", s?.id, ids.Contains(s?.id ?? string.Empty))) continue;
                    ids.Add(s.id);
                    StageRange(issues, smallTalkFile, s.id, s.minStage);
                    stages.Add(s.minStage);
                    Where(issues, smallTalkFile, s.id, s.where, venues);
                    if (s.node != "SmallTalk_" + s.id) Error(issues, smallTalkFile, $"{s.id}：node 要是 SmallTalk_{s.id}（現在是「{s.node}」）");
                }
                if (ids.Count < MinSmallTalk) Warn(issues, smallTalkFile, $"隨便聊聊只有 {ids.Count} 段（約定至少 {MinSmallTalk} 段）");
                for (int stage = 1; stage <= 5; stage++)
                    if (!HasAtOrBelow(stages, stage)) Warn(issues, smallTalkFile, $"階段 {stage} 沒有可以用的隨便聊聊");
            }

            // ---- items.json ----
            const string itemsFile = "items.json";
            if (data.items != null)
            {
                Version(issues, itemsFile, data.items.version);
                var ids = new HashSet<string>();
                foreach (ItemData i in data.items.items ?? new List<ItemData>())
                {
                    if (!CheckId(issues, itemsFile, "禮物", i?.id, ids.Contains(i?.id ?? string.Empty))) continue;
                    ids.Add(i.id);
                    if (string.IsNullOrWhiteSpace(i.name)) Warn(issues, itemsFile, $"{i.id}：name 是空的");
                    if (i.price < 0) Error(issues, itemsFile, $"{i.id}：price 不能是負的");
                    if (!Contains(StoryCatalog.KnownVenueIds, i.shop ?? string.Empty)) Error(issues, itemsFile, $"{i.id}：shop「{i.shop}」不是去處的 id");
                    else if (venues.Count > 0 && !venues.ContainsKey(i.shop)) Warn(issues, itemsFile, $"{i.id}：shop「{i.shop}」不在 venues.json");
                    Fits(issues, itemsFile, i.id, i.fit, facts);
                    StageRange(issues, itemsFile, i.id, i.minStage);
                    if (!string.IsNullOrEmpty(i.wishFact))
                    {
                        if (!facts.TryGetValue(i.wishFact, out FactData wish)) Error(issues, itemsFile, $"{i.id}：wishFact「{i.wishFact}」不在 facts.json");
                        else if (wish.category != "Wish") Error(issues, itemsFile, $"{i.id}：wishFact「{i.wishFact}」不是 Wish 類的事");
                    }
                }
            }

            // ---- memories.json ----
            const string memoriesFile = "memories.json";
            if (data.memories != null)
            {
                Version(issues, memoriesFile, data.memories.version);
                foreach (MemoryData m in data.memories.memories ?? new List<MemoryData>())
                {
                    if (!CheckId(issues, memoriesFile, "回憶", m?.id, memories.ContainsKey(m?.id ?? string.Empty))) continue;
                    memories.Add(m.id, m);
                    if (!StoryCatalog.TryParse(m.kind, out MemoryKind kind) || kind == MemoryKind.Gift)
                        Error(issues, memoriesFile, $"{m.id}：kind「{m.kind}」不認得（FirstVisit、Unforgettable、Event、Day）");
                    else if (kind == MemoryKind.Photo) Warn(issues, memoriesFile, $"{m.id}：Photo 由程式產生，不用寫在檔案裡");
                    else if (kind == MemoryKind.FirstVisit || kind == MemoryKind.Unforgettable)
                    {
                        string prefix = kind == MemoryKind.FirstVisit ? "first_" : "unforgettable_";
                        if (m.id != prefix + m.venue) Error(issues, memoriesFile, $"{m.id}：{kind} 的 id 要是 {prefix}{m.venue}");
                        if (!venues.ContainsKey(m.venue ?? string.Empty)) Error(issues, memoriesFile, $"{m.id}：venue「{m.venue}」不在 venues.json");
                    }
                    else if (!string.IsNullOrEmpty(m.venue) && !venues.ContainsKey(m.venue)) Warn(issues, memoriesFile, $"{m.id}：venue「{m.venue}」不在 venues.json");
                    if (string.IsNullOrWhiteSpace(m.title)) Error(issues, memoriesFile, $"{m.id}：title 是空的");
                    if (string.IsNullOrWhiteSpace(m.text)) Warn(issues, memoriesFile, $"{m.id}：text 是空的");
                    else if (m.text.Length > MaxMemoryTextLength) Warn(issues, memoriesFile, $"{m.id}：text 有 {m.text.Length} 個字，超過 {MaxMemoryTextLength} 個");
                    if (!string.IsNullOrEmpty(m.callbackNode) && m.callbackNode != "Callback_" + m.id)
                        Error(issues, memoriesFile, $"{m.id}：callbackNode 要是 Callback_{m.id} 或空字串（現在是「{m.callbackNode}」）");
                }
            }

            // ---- calendar.json ----
            const string calendarFile = "calendar.json";
            if (data.calendar != null)
            {
                Version(issues, calendarFile, data.calendar.version);
                var ids = new HashSet<string>();
                foreach (CalendarDayData d in data.calendar.days ?? new List<CalendarDayData>())
                {
                    if (!CheckId(issues, calendarFile, "日子", d?.id, ids.Contains(d?.id ?? string.Empty))) continue;
                    ids.Add(d.id);
                    if (!StoryCatalog.TryParse(d.kind, out CalendarKind kind)) Error(issues, calendarFile, $"{d.id}：kind「{d.kind}」不認得（Birthday、Exhibit、Premiere）");
                    else if (kind == CalendarKind.Exhibit && !venues.ContainsKey(d.venue ?? string.Empty))
                        Error(issues, calendarFile, $"{d.id}：特展的 venue「{d.venue}」不在 venues.json");
                    if (d.week < 1 || d.week > 12) Error(issues, calendarFile, $"{d.id}：week 要在 1–12（現在是 {d.week}）");
                    if (d.weekday < 1 || d.weekday > 6) Error(issues, calendarFile, $"{d.id}：weekday 要在 1–6（現在是 {d.weekday}）");
                    else if (d.week == 12 && d.weekday == 6) Warn(issues, calendarFile, $"{d.id}：第 12 週的星期六已經過了期限（星期五）");
                    if (!string.IsNullOrEmpty(d.revealFact) && !facts.ContainsKey(d.revealFact)) Error(issues, calendarFile, $"{d.id}：revealFact「{d.revealFact}」不在 facts.json");
                    if (!string.IsNullOrEmpty(d.memory) && !memories.ContainsKey(d.memory)) Error(issues, calendarFile, $"{d.id}：memory「{d.memory}」不在 memories.json");
                    if (string.IsNullOrEmpty(d.node)) Warn(issues, calendarFile, $"{d.id}：node 是空的");
                }
            }

            MilestoneWarnings(issues, data, facts, memories, rules);
            return issues;
        }

        /// <summary>里程碑的條件用這套資料走不走得到（走不到是警告：遊戲會把條件縮小到資料有的數量，不會卡死）。</summary>
        static void MilestoneWarnings(List<StoryIssue> issues, StoryContentData data, Dictionary<string, FactData> facts,
            Dictionary<string, MemoryData> memories, StoryRules rules)
        {
            if (facts.Count == 0) return;
            const string file = "（整套資料）";
            var byTopic = new HashSet<string>();
            foreach (TopicData t in data.topics?.topics ?? new List<TopicData>())
                if (t != null && !string.IsNullOrEmpty(t.fact)) byTopic.Add(t.fact);
            MilestoneRequirement contacts = rules.Requirement("exchange_contacts");
            if (contacts != null)
            {
                int early = 0;
                foreach (FactData f in facts.Values)
                    if (f.minStage <= 2 && byTopic.Contains(f.id)) early++;
                if (early < contacts.facts)
                    Warn(issues, file, $"交換聯絡方式要先知道 {contacts.facts} 件事，但聊得來（階段 2）以前聊得到的只有 {early} 件");
            }
            MilestoneRequirement confess = rules.Requirement("confess");
            if (confess != null)
            {
                if (facts.Count < confess.facts) Warn(issues, file, $"告白要先知道 {confess.facts} 件事，但 facts.json 只有 {facts.Count} 件");
                int deep = 0;
                foreach (FactData f in facts.Values)
                    if (f.depth >= 3 && f.minStage <= 4 && byTopic.Contains(f.id)) deep++;
                if (deep < confess.deepFacts) Warn(issues, file, $"告白要知道 {confess.deepFacts} 件深的事，但曖昧以前聊得到的深的事只有 {deep} 件");
                int unforgettable = 0;
                foreach (MemoryData m in memories.Values)
                    if (m.kind == "Unforgettable") unforgettable++;
                if (memories.Count < confess.memories) Warn(issues, file, $"告白要 {confess.memories} 筆回憶，但 memories.json 只有 {memories.Count} 筆");
                if (unforgettable < confess.unforgettable) Warn(issues, file, $"告白要 {confess.unforgettable} 筆難忘的約會，但 memories.json 沒有 Unforgettable 的回憶");
            }
        }

        /// <summary>每個地方（platform、overtime、train、date）× 每個階段（1–5）新出現的話題夠不夠。</summary>
        static void CoverageWarnings(List<StoryIssue> issues, string file, List<TopicData> topics)
        {
            if (topics == null || topics.Count == 0) return;
            var thin = new List<string>();
            foreach (string place in Places)
                for (int stage = 1; stage <= 5; stage++)
                {
                    int count = 0;
                    foreach (TopicData t in topics)
                        if (t != null && t.minStage == stage && MatchesPlace(t.where, place)) count++;
                    if (count < TopicsPerPlaceAndStage) thin.Add($"{place} 階段 {stage}：{count} 個");
                }
            if (thin.Count > 0)
                Warn(issues, file, $"這些地方、階段的話題不到 {TopicsPerPlaceAndStage} 個（玩家可能沒得選）：{string.Join("；", thin)}");
        }

        static bool MatchesPlace(List<string> where, string place)
        {
            if (where == null) return false;
            foreach (string w in where)
                if (w == place || (place == StoryCatalog.Date && w != null && w.StartsWith(StoryCatalog.DatePrefix, StringComparison.Ordinal))) return true;
            return false;
        }

        static bool HasAtOrBelow(HashSet<int> stages, int stage)
        {
            foreach (int s in stages)
                if (s <= stage) return true;
            return false;
        }

        static void Where(List<StoryIssue> issues, string file, string id, List<string> where, Dictionary<string, VenueData> venues)
        {
            if (where == null || where.Count == 0)
            {
                Error(issues, file, $"{id}：where 至少要有一個地方");
                return;
            }
            foreach (string w in where)
            {
                if (Array.IndexOf(Places, w) >= 0) continue;
                if (w != null && w.StartsWith(StoryCatalog.DatePrefix, StringComparison.Ordinal))
                {
                    string venue = w.Substring(StoryCatalog.DatePrefix.Length);
                    if (!Contains(StoryCatalog.KnownVenueIds, venue)) Error(issues, file, $"{id}：where 的「{w}」不是去處的 id");
                    else if (venues.Count > 0 && !venues.ContainsKey(venue)) Warn(issues, file, $"{id}：where 的「{w}」不在 venues.json");
                    continue;
                }
                Error(issues, file, $"{id}：where 的「{w}」不認得（platform、overtime、train、date、date:<去處 id>）");
            }
        }

        static void Fits(List<StoryIssue> issues, string file, string owner, List<FitData> fits, Dictionary<string, FactData> facts)
        {
            if (fits == null) return;
            foreach (FitData fit in fits)
            {
                if (fit == null || !facts.ContainsKey(fit.fact ?? string.Empty))
                {
                    Error(issues, file, $"{owner}：fit 的「{fit?.fact}」不在 facts.json");
                    continue;
                }
                if (fit.score < -2 || fit.score > 3) Error(issues, file, $"{owner}：fit「{fit.fact}」的分數 {fit.score} 超出 −2 到 +3");
            }
        }

        static bool HasLearn(FactData fact, string way) => fact.learn != null && fact.learn.Contains(way);

        static bool CheckId(List<StoryIssue> issues, string file, string what, string id, bool duplicate)
        {
            if (string.IsNullOrEmpty(id))
            {
                Error(issues, file, $"有一筆{what}沒有 id");
                return false;
            }
            if (!IdPattern.IsMatch(id)) Error(issues, file, $"{what}的 id「{id}」只能用小寫英文、數字、底線");
            if (duplicate)
            {
                Error(issues, file, $"{what}的 id「{id}」重複了（只用第一個）");
                return false;
            }
            return true;
        }

        static void StageRange(List<StoryIssue> issues, string file, string id, int stage)
        {
            if (stage < 0 || stage > 5) Error(issues, file, $"{id}：minStage 要在 0–5（現在是 {stage}）");
        }

        static void Version(List<StoryIssue> issues, string file, int version)
        {
            if (version != 1) Warn(issues, file, $"version 是 {version}（這一版的程式讀第 1 版）");
        }

        static bool Contains(IReadOnlyList<string> list, string value)
        {
            foreach (string s in list)
                if (s == value) return true;
            return false;
        }

        static void Error(List<StoryIssue> issues, string file, string message) => issues.Add(new StoryIssue(true, file, message));
        static void Warn(List<StoryIssue> issues, string file, string message) => issues.Add(new StoryIssue(false, file, message));
    }
}
