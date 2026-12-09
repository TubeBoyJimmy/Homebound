using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 讀「她的事」的資料（第八批；格式見 tools-common/STORY-DATA.md）：開機時從 Resources 讀七個 JSON
    /// （Content/Story/Resources/Story/ 底下的 facts、topics、smalltalk、venues、items、memories、calendar），跑檢查器，
    /// 有問題就在 Console 留<b>一則</b>警告把全部列出來，然後照樣開遊戲：缺的、空的、讀不懂的檔當成沒有內容，遊戲不能壞。
    /// 話題、隨便聊聊、活動、她提起以前的事的對話節點不在對話專案裡的，也列在同一則警告裡（那些內容不會被挑出來）。
    /// </summary>
    public static class StoryContent
    {
        /// <summary>Resources 底下的資料夾。</summary>
        public const string ResourceFolder = "Story/";

        /// <summary>
        /// 測試用：設定之後開機直接用這一套資料，不讀 Resources（PlayMode 的全域設定預設給一套空的：
        /// 現有的測試照第七批的規則跑；要測這一層的測試自己給假資料，跑完還原）。
        /// </summary>
        public static StoryCatalog Override;

        /// <summary>測試用：讀檔的方式（檔名（不含 .json）→ 文字；沒有那個檔回傳 null）。沒有設定時讀 Resources。</summary>
        public static Func<string, string> TextSourceForTests;

        /// <summary>
        /// 每次進 Play Mode 清掉測試用的設定（和 SaveSlot.PathOverride 一樣）：測試中途被停掉時，下一次自己按 Play 不會用到測試的假資料。
        /// PlayMode 測試的全域設定在進了 Play Mode 之後才設定，不受影響。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOverrides()
        {
            Override = null;
            TextSourceForTests = null;
            LastMessage = string.Empty;
        }

        /// <summary>最近一次開機時讀資料的說明（沒有問題是空字串）。</summary>
        public static string LastMessage { get; private set; } = string.Empty;

        /// <summary>
        /// 開機用：有 <see cref="Override"/> 就用它；不然讀資料、檢查、在 Console 留一則說明（有問題時），回傳整理過的資料。
        /// nodeExists：對話專案裡有沒有這個節點（沒有給就不檢查節點）。
        /// </summary>
        public static StoryCatalog LoadForGame(Func<string, bool> nodeExists, StoryRules rules = null)
        {
            if (Override != null)
            {
                LastMessage = string.Empty;
                return Override;
            }
            StoryCatalog catalog = Load(TextSourceForTests ?? ReadResource, nodeExists, rules, out string message);
            LastMessage = message;
            if (message.Length > 0) Debug.LogWarning(message);
            return catalog;
        }

        /// <summary>
        /// 讀資料、檢查（不寫 Console）。message：要給人看的說明（全部的問題在同一段；沒有問題是空字串）。
        /// 讀不懂的檔（JSON 壞掉、最外層不是物件）當成沒有；一個檔都沒有時說一句「還沒有資料」。
        /// </summary>
        public static StoryCatalog Load(Func<string, string> readText, Func<string, bool> nodeExists, StoryRules rules, out string message)
        {
            var data = new StoryContentData();
            var missing = new List<string>();
            var broken = new List<string>();
            foreach (string name in StoryContentData.FileNames)
            {
                string text = null;
                try
                {
                    text = readText?.Invoke(name);
                }
                catch (Exception e)
                {
                    broken.Add($"{name}.json 讀不到：{e.Message}");
                }
                if (string.IsNullOrWhiteSpace(text))
                {
                    missing.Add(name + ".json");
                    continue;
                }
                try
                {
                    switch (name)
                    {
                        case "facts": data.facts = Parse<FactsFile>(text); break;
                        case "topics": data.topics = Parse<TopicsFile>(text); break;
                        case "smalltalk": data.smallTalk = Parse<SmallTalkFile>(text); break;
                        case "venues": data.venues = Parse<VenuesFile>(text); break;
                        case "items": data.items = Parse<ItemsFile>(text); break;
                        case "memories": data.memories = Parse<MemoriesFile>(text); break;
                        case "calendar": data.calendar = Parse<CalendarFile>(text); break;
                    }
                }
                catch (Exception e)
                {
                    broken.Add($"{name}.json 讀不懂（當成沒有）：{e.Message}");
                }
            }
            Normalize(data);
            var issues = StoryValidator.Validate(data, rules);
            var catalog = new StoryCatalog(data);
            List<string> nodes = nodeExists != null ? MissingNodes(catalog, nodeExists) : new List<string>();
            message = Describe(missing, broken, issues, nodes);
            return catalog;
        }

        static T Parse<T>(string text) where T : class
        {
            T value = JsonUtility.FromJson<T>(text);
            if (value == null) throw new ArgumentException("最外層要是一個物件");
            return value;
        }

        /// <summary>JsonUtility 讀到的 null 清單換成空的（欄位省略時不會出錯）。</summary>
        static void Normalize(StoryContentData d)
        {
            if (d.facts != null)
            {
                d.facts.facts ??= new List<FactData>();
                foreach (FactData f in d.facts.facts)
                    if (f != null)
                    {
                        f.tags ??= new List<string>();
                        f.learn ??= new List<string>();
                    }
            }
            if (d.topics != null)
            {
                d.topics.topics ??= new List<TopicData>();
                foreach (TopicData t in d.topics.topics)
                    if (t != null)
                    {
                        t.where ??= new List<string>();
                        t.requires ??= new List<string>();
                    }
            }
            if (d.smallTalk != null)
            {
                d.smallTalk.lines ??= new List<SmallTalkData>();
                foreach (SmallTalkData s in d.smallTalk.lines)
                    if (s != null) s.where ??= new List<string>();
            }
            if (d.venues != null)
            {
                d.venues.venues ??= new List<VenueData>();
                foreach (VenueData v in d.venues.venues)
                {
                    if (v == null) continue;
                    v.fit ??= new List<FitData>();
                    v.moodFit ??= new List<MoodFitData>();
                    v.activities ??= new List<ActivityData>();
                    foreach (ActivityData a in v.activities)
                        if (a != null) a.fit ??= new List<FitData>();
                }
            }
            if (d.items != null)
            {
                d.items.items ??= new List<ItemData>();
                foreach (ItemData i in d.items.items)
                    if (i != null)
                    {
                        i.tags ??= new List<string>();
                        i.fit ??= new List<FitData>();
                    }
            }
            if (d.memories != null) d.memories.memories ??= new List<MemoryData>();
            if (d.calendar != null) d.calendar.days ??= new List<CalendarDayData>();
        }

        static List<string> MissingNodes(StoryCatalog catalog, Func<string, bool> nodeExists)
        {
            var missing = new List<string>();
            void Check(string node)
            {
                if (!string.IsNullOrEmpty(node) && !nodeExists(node) && !missing.Contains(node)) missing.Add(node);
            }
            foreach (TopicInfo t in catalog.Topics) Check(t.Node);
            foreach (SmallTalkInfo s in catalog.SmallTalk) Check(s.Node);
            foreach (VenueInfo v in catalog.Venues)
                foreach (ActivityInfo a in v.Activities) Check(a.Node);
            foreach (MemoryInfo m in catalog.Memories) Check(m.CallbackNode);
            foreach (CalendarDayInfo d in catalog.Days) Check(d.Node);
            return missing;
        }

        static string Describe(List<string> missing, List<string> broken, List<StoryIssue> issues, List<string> nodes)
        {
            bool none = missing.Count == StoryContentData.FileNames.Length && broken.Count == 0;
            if (none)
                return "她的事的資料還沒有（Resources/Story/ 底下沒有 facts、topics、smalltalk、venues、items、memories、calendar 的 .json）：" +
                    "遊戲照樣開，只是沒有話題、去處的評分資料、禮物、回憶的內容，里程碑多出來的條件也不算。";
            if (missing.Count == 0 && broken.Count == 0 && issues.Count == 0 && nodes.Count == 0) return string.Empty;
            var sb = new StringBuilder("她的事的資料有問題（遊戲照樣開：讀不懂的檔當成沒有內容、有問題的那幾筆不會被用到）：");
            foreach (string b in broken) sb.Append("\n・").Append(b);
            if (missing.Count > 0) sb.Append("\n・這些檔還沒有：").Append(string.Join("、", missing));
            int errors = 0;
            foreach (StoryIssue issue in issues) if (issue.IsError) errors++;
            if (issues.Count > 0) sb.Append($"\n・檢查器找到 {issues.Count} 個問題（錯誤 {errors}、警告 {issues.Count - errors}）：");
            foreach (StoryIssue issue in issues) sb.Append("\n　").Append(issue);
            if (nodes.Count > 0) sb.Append("\n・這些對話節點不在對話專案裡（那些內容不會出現）：").Append(string.Join("、", nodes));
            return sb.ToString();
        }

        static string ReadResource(string name)
        {
            var asset = Resources.Load<TextAsset>(ResourceFolder + name);
            return asset != null ? asset.text : null;
        }
    }
}
