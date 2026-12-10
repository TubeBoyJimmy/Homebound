using System;
using System.Collections.Generic;
using System.Text;

namespace Homebound.Core
{
    /// <summary>三個數值在某一刻的樣子（今天開始時、上次提示時）。</summary>
    public readonly struct RelationshipValues : IEquatable<RelationshipValues>
    {
        public RelationshipValues(int familiarity, int affection, int trust)
        {
            Familiarity = familiarity;
            Affection = affection;
            Trust = trust;
        }

        public int Familiarity { get; }
        public int Affection { get; }
        public int Trust { get; }

        public static RelationshipValues Of(RelationshipState r) => r == null ? default : new RelationshipValues(r.familiarity, r.affection, r.trust);

        public static RelationshipValues Of(GameState state) => state == null ? default : Of(state.Relationships.Get(CharacterIds.Heroine));

        public bool Equals(RelationshipValues other) => Familiarity == other.Familiarity && Affection == other.Affection && Trust == other.Trust;
        public override bool Equals(object obj) => obj is RelationshipValues other && Equals(other);
        public override int GetHashCode() => (Familiarity * 397 ^ Affection) * 397 ^ Trust;
    }

    /// <summary>「說得出口的條件」的一項：她的事、心裡的事、回憶、難忘的日子、好感、信任。</summary>
    public readonly struct RequirementItem
    {
        public RequirementItem(string label, int have, int need, string unit)
        {
            Label = label;
            Have = have;
            Need = need;
            Unit = unit ?? string.Empty;
        }

        public string Label { get; }
        public int Have { get; }
        public int Need { get; }
        /// <summary>還差的時候說「件」「筆」（數值沒有單位）。</summary>
        public string Unit { get; }
        public bool Met => Have >= Need;
        public int Short => Math.Max(0, Need - Have);
    }

    /// <summary>下一步那個請求的「說得出口的條件」：哪一個請求、給人看的名字、每一項；沒有條件（認得臉、點頭之交）、戀人、躲你時另外說。</summary>
    public sealed class RequirementView
    {
        public string RequestId = string.Empty;
        /// <summary>告白、交換聯絡方式、第一次約會、打招呼、聊開。</summary>
        public string Name = string.Empty;
        public readonly List<RequirementItem> Items = new List<RequirementItem>();
        /// <summary>不是「還差多少」的時候那一句（沒有條件、戀人、躲你、離開了）；有條件時是空字串。</summary>
        public string Note = string.Empty;
        public bool HasItems => Items.Count > 0;
        public bool AllMet
        {
            get
            {
                foreach (RequirementItem i in Items)
                    if (!i.Met) return false;
                return true;
            }
        }
        /// <summary>好感、信任的門檻（畫量表上的那一條細線用；沒有是 0）。</summary>
        public int AffectionLine;
        public int TrustLine;
    }

    /// <summary>
    /// 關係的數值怎麼給人看（collect1，設計第 4.2、4.3 節）：手機「我們」頁最上面的那一塊、當天總結的那一行。都是純函式，只讀。
    /// <para><b>R4 的字</b>：條件一律叫「說得出口的條件」——到了只代表你開得了口，她怎麼回答照舊是她的決定。
    /// 這裡的字不出現「會答應」「解鎖」「攻略」這一類的詞（測試檢查）。</para>
    /// 「需要」的數字和 <see cref="StoryState.MissingFor"/> 同一個算法（資料只寫了一部分時條件跟著縮小）。
    /// </summary>
    public static class RelationshipSummary
    {
        /// <summary>「到了也只是說得出口，她怎麼回答是她的決定」：條件旁邊一定帶著這一句。</summary>
        public const string ConditionNote = "到了也只是說得出口，她怎麼回答是她的決定";

        static string RequestName(string requestId)
        {
            switch (requestId)
            {
                case "greet": return "打招呼";
                case "talk": return "聊開";
                case "exchange_contacts": return "交換聯絡方式";
                case "first_date": return "第一次約會";
                case "confess": return "告白";
                default: return requestId ?? string.Empty;
            }
        }

        /// <summary>今天的變化的寫法：+3、−2，沒變是「—」。</summary>
        public static string Delta(int d) => d > 0 ? "+" + d : d < 0 ? "−" + (-d) : "—";

        /// <summary>現在的下一步那個請求的條件（她在躲你、已經離開這條線、戀人、還沒有條件的階段另外說）。</summary>
        public static RequirementView Requirements(GameState state)
        {
            var view = new RequirementView();
            if (state == null) return view;
            ChapterStep step = StoryChapters.NextStep(state);
            switch (step.Need)
            {
                case ChapterNeed.Gone:
                case ChapterNeed.Distance:
                    view.Note = StoryChapters.LinesFor(step, 0, 0, 0, false)[0];
                    return view;
                case ChapterNeed.Together:
                    return view; // 戀人：沒有下一個請求，這一行不出現
                case ChapterNeed.Greet:
                case ChapterNeed.Talk:
                    view.RequestId = step.RequestId;
                    view.Name = RequestName(step.RequestId);
                    view.Note = $"{view.Name}：沒有條件。看她今天的心情，她可以說下次。";
                    return view;
            }
            StoryState story = state.Story;
            RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
            ChapterInfo chapter = StoryChapters.For(her.stage);
            string request = chapter.NextRequest;
            view.RequestId = request;
            view.Name = RequestName(request);
            MilestoneRequirement req = story.Rules.Requirement(request);
            if (!story.RequirementsActive || req == null) return view; // 沒有她的事的資料：沒有多出來的條件，這一行不出現
            int deepInCatalog = 0;
            foreach (FactInfo f in story.Catalog.Facts)
                if (f.IsDeep) deepInCatalog++;
            int facts = Math.Min(req.facts, story.Catalog.Facts.Count);
            int deep = Math.Min(req.deepFacts, deepInCatalog);
            int memories = Math.Min(req.memories, story.Catalog.Memories.Count);
            int unforgettable = Math.Min(req.unforgettable, story.Catalog.CountMemories(MemoryKind.Unforgettable));
            if (facts > 0) view.Items.Add(new RequirementItem("她的事", story.KnownCount, facts, "件"));
            if (deep > 0) view.Items.Add(new RequirementItem("心裡的事", story.KnownDeepCount, deep, "件"));
            if (memories > 0) view.Items.Add(new RequirementItem("回憶", story.MilestoneMemoryCount, memories, "筆"));
            if (unforgettable > 0) view.Items.Add(new RequirementItem("難忘的日子", story.CountMemories(MemoryKind.Unforgettable), unforgettable, "天"));
            if (req.affection > 0) view.Items.Add(new RequirementItem("好感", her.affection, req.affection, string.Empty));
            if (req.trust > 0) view.Items.Add(new RequirementItem("信任", her.trust, req.trust, string.Empty));
            view.AffectionLine = req.affection;
            view.TrustLine = req.trust;
            return view;
        }

        /// <summary>
        /// 「我們」頁那一塊裡的條件那一行：「告白還差（到了也只是說得出口，她怎麼回答是她的決定）：她的事 34／36（心裡的事 3／3）、…」。
        /// 到了的那一項寫「✓」不寫分數；全部到了是「告白：說得出口了。她怎麼回答，是她的決定。」；沒有條件、戀人時照 <see cref="RequirementView.Note"/>。
        /// </summary>
        public static string RequirementLine(RequirementView view)
        {
            if (view == null) return string.Empty;
            if (!view.HasItems) return view.Note;
            if (view.AllMet) return $"{view.Name}：說得出口了。她怎麼回答，是她的決定。";
            return $"{view.Name}還差（{ConditionNote}）：{RequirementParts(view)}";
        }

        /// <summary>每一項的「有／要」（到了的寫「✓」）：「她的事 34／36（心裡的事 3／3）、回憶 12／14（難忘的日子 1／2）、好感 51／60、信任 32／40」。</summary>
        public static string RequirementParts(RequirementView view)
        {
            var parts = new List<string>();
            if (view == null) return string.Empty;
            for (int i = 0; i < view.Items.Count; i++)
            {
                RequirementItem item = view.Items[i];
                string text = item.Met ? $"{item.Label} ✓" : $"{item.Label} {item.Have}／{item.Need}";
                // 心裡的事、難忘的日子是前一項的一部分：寫在括號裡
                if ((item.Label == "心裡的事" || item.Label == "難忘的日子") && parts.Count > 0)
                    parts[parts.Count - 1] += $"（{text}）";
                else
                    parts.Add(text);
            }
            return string.Join("、", parts);
        }

        /// <summary>
        /// 「我們」頁最上面那一塊的文字版（測試照這個檢查；手機上畫成三條量表）：
        /// <code>
        /// 【她和你】
        /// 熟悉度 76（今天 +3）
        /// 好感 51（今天 +5；其中禮物 6）
        /// 信任 32（今天 —）
        /// 告白還差（到了也只是說得出口，她怎麼回答是她的決定）：她的事 34／36（心裡的事 3／3）、…
        /// </code>
        /// dayStart：今天開始時的三個數值（沒有就不寫今天的變化）。
        /// </summary>
        public static string StatusText(GameState state, RelationshipValues? dayStart)
        {
            if (state == null) return string.Empty;
            RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
            var sb = new StringBuilder();
            sb.AppendLine("【她和你】");
            sb.AppendLine($"熟悉度 {her.familiarity}{TodayNote(her.familiarity, dayStart?.Familiarity, string.Empty)}");
            string gift = her.giftAffection > 0 ? $"；其中禮物 {her.giftAffection}" : string.Empty;
            sb.AppendLine($"好感 {her.affection}{TodayNote(her.affection, dayStart?.Affection, gift)}");
            sb.AppendLine($"信任 {her.trust}{TodayNote(her.trust, dayStart?.Trust, string.Empty)}");
            string need = RequirementLine(Requirements(state));
            if (need.Length > 0) sb.AppendLine(need);
            return sb.ToString().TrimEnd();
        }

        static string TodayNote(int now, int? start, string extra)
        {
            if (start == null) return extra.Length > 0 ? $"（{extra.TrimStart('；')}）" : string.Empty;
            return $"（今天 {Delta(now - start.Value)}{extra}）";
        }

        /// <summary>
        /// 當天總結的那一行（平日、星期六同一個函式；設計第 4.3 節）：
        /// 「她：曖昧　熟悉度 76（+3）　好感 51（+5）　信任 32」——今天沒變的不寫括號；下一個請求有條件、還有沒到的時候，第二行寫還差多少：
        /// 「　　告白還差：她的事 2 件、回憶 2 筆（難忘的日子 1 天）、信任 8——到了也只是說得出口」；都到了寫「　　告白：說得出口了。她怎麼回答，是她的決定。」；
        /// 戀人、認得臉、點頭之交、她在躲你時只有第一行。
        /// </summary>
        public static string Line(GameState state, RelationshipValues? dayStart)
        {
            if (state == null) return string.Empty;
            RelationshipState r = state.Relationships.Get(CharacterIds.Heroine);
            string first = $"她：{StoryChapters.For(r.stage).StageName}　熟悉度 {r.familiarity}{Change(r.familiarity, dayStart?.Familiarity)}" +
                $"　好感 {r.affection}{Change(r.affection, dayStart?.Affection)}　信任 {r.trust}{Change(r.trust, dayStart?.Trust)}";
            RequirementView view = Requirements(state);
            if (!view.HasItems) return first;
            if (view.AllMet) return first + $"\n　　{view.Name}：說得出口了。她怎麼回答，是她的決定。";
            var parts = new List<string>();
            bool parentShown = false;
            foreach (RequirementItem item in view.Items)
            {
                bool sub = item.Label == "心裡的事" || item.Label == "難忘的日子";
                if (item.Met)
                {
                    if (!sub) parentShown = false;
                    continue;
                }
                string text = $"{item.Label} {item.Short}{(item.Unit.Length > 0 ? " " + item.Unit : string.Empty)}";
                // 心裡的事、難忘的日子是前一項（她的事、回憶）的一部分：前一項也還差的時候寫在它的括號裡，前一項到了就自己一項
                if (sub && parentShown) parts[parts.Count - 1] += $"（{text}）";
                else parts.Add(text);
                if (!sub) parentShown = true;
            }
            return first + $"\n　　{view.Name}還差：{string.Join("、", parts)}——到了也只是說得出口";
        }

        static string Change(int now, int? start)
        {
            if (start == null || now == start.Value) return string.Empty;
            return $"（{Delta(now - start.Value)}）";
        }

        /// <summary>一次的變化那一行（數值變動的提示）：「這一次：熟悉度 +2　好感 +3」；都沒變是空字串。</summary>
        public static string ChangeNotice(RelationshipValues before, RelationshipValues after)
        {
            var parts = new List<string>();
            if (after.Familiarity != before.Familiarity) parts.Add("熟悉度 " + Delta(after.Familiarity - before.Familiarity));
            if (after.Affection != before.Affection) parts.Add("好感 " + Delta(after.Affection - before.Affection));
            if (after.Trust != before.Trust) parts.Add("信任 " + Delta(after.Trust - before.Trust));
            return parts.Count == 0 ? string.Empty : "這一次：" + string.Join("　", parts);
        }
    }
}
