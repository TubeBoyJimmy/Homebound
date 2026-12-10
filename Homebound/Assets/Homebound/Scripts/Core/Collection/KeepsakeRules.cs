using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 她什麼時候送你東西時看得到的全部東西（collect1，R9）：階段、旗標、回憶、知道的事、今天、這一樣有沒有結果了。
    /// <b>刻意拿不到錢、包包、送過她的禮物、收藏的數量</b>——她送不送只看你們相處過的事，不看你花了多少錢；
    /// 這一點用型別擋住，不是靠記得（<see cref="KeepsakeRules.PendingHerGift"/> 的參數只有這一個）。
    /// </summary>
    public readonly struct HerGiftContext
    {
        public HerGiftContext(int day, RelationshipStage stage, Func<string, bool> hasFlag, Func<string, int> memoryDay,
            Func<string, int> factDay, Func<string, bool> settled)
        {
            Day = day;
            Stage = stage;
            HasFlag = hasFlag ?? (_ => false);
            MemoryDay = memoryDay ?? (_ => -1);
            FactDay = factDay ?? (_ => -1);
            Settled = settled ?? (_ => false);
        }

        public int Day { get; }
        public RelationshipStage Stage { get; }
        public Func<string, bool> HasFlag { get; }
        /// <summary>那一筆回憶是哪一天留下的（沒有是 -1）。</summary>
        public Func<string, int> MemoryDay { get; }
        /// <summary>那一件事是哪一天知道的（不知道是 -1）。</summary>
        public Func<string, int> FactDay { get; }
        /// <summary>這一樣已經有結果了（拿到或婉拒過：不會再來）。只問「這一樣」，問不到數量。</summary>
        public Func<string, bool> Settled { get; }

        /// <summary>從遊戲狀態組出來（Runtime 和測試共用）。這裡讀的只有上面那幾樣。</summary>
        public static HerGiftContext From(GameState state, int day)
        {
            StoryState story = state.Story;
            RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
            var flags = new HashSet<string>(her.flags ?? new List<string>());
            CollectionState collection = state.Collection;
            return new HerGiftContext(day, her.stage, flags.Contains,
                id =>
                {
                    foreach (MemoryRecord m in story.Memories)
                        if (m != null && m.id == id) return m.day;
                    return -1;
                },
                id =>
                {
                    foreach (KnownFactRecord f in story.KnownFacts)
                        if (f != null && f.id == id) return f.day;
                    return -1;
                },
                collection.IsSettled);
        }
    }

    /// <summary>她提起的候選：一樣收藏（或事件簿的一條）、它的節點、哪一天拿到的、要不要拿到之後第一次見面就提。</summary>
    public readonly struct TalkCandidate
    {
        public TalkCandidate(string id, string node, int day, bool soon)
        {
            Id = id ?? string.Empty;
            Node = node ?? string.Empty;
            Day = day;
            Soon = soon;
        }

        public string Id { get; }
        public string Node { get; }
        public int Day { get; }
        public bool Soon { get; }
    }

    /// <summary>
    /// 收藏的規則（collect1，設計第 2.4、5.4、9 節）：她什麼時候送你東西、什麼時候提起收藏的東西。
    /// <list type="bullet">
    /// <item><b>她送你</b>（<see cref="PendingHerGift"/>）：只看發生過的事、階段、日子（R9）。收下或婉拒都是正常的路，有了結果就不會再來。</item>
    /// <item><b>她提起</b>（<see cref="PickTalk"/>）：拿到兩天以上、最近七天沒提過、整份存檔提過不到兩次的，35% 的機會挑一樣（固定的亂數）；
    /// 「拿到之後第一次見面就提」的（例如你自己買的那本布面筆記本）優先、一定提。</item>
    /// <item>一天最多一段（她送或她提）；她累的日子只演她送、不演她提（她今天話少）。</item>
    /// <item><b>不加任何數值</b>：這裡只回傳要演哪一段。</item>
    /// </list>
    /// </summary>
    public static class KeepsakeRules
    {
        public const double TalkChance = 0.35;
        /// <summary>拿到幾天以後才會提（拿到的那一天、隔天不提）。</summary>
        public const int TalkMinAgeDays = 2;
        /// <summary>同一樣最近幾天提過就不再提。</summary>
        public const int TalkRepeatDays = 7;
        /// <summary>同一樣整份存檔最多提幾次。</summary>
        public const int TalkMaxTimes = 2;
        /// <summary>知道「回家路上」的手帳過了之後幾天，第一本樣品才出來。</summary>
        public const int NotebookSampleDays = 5;

        public const string ThanksNote = "her_note_thanks";
        public const string Tea = "her_tea";
        public const string JacketCocoa = "her_jacket_cocoa";
        public const string NotebookSample = "her_notebook_sample";

        /// <summary>她在聊天的開場送你的那幾樣，照這個順序看（一天最多一段）。</summary>
        public static readonly string[] OpeningGifts = { ThanksNote, JacketCocoa, Tea, NotebookSample };

        /// <summary>
        /// 今天聊天的開場，她有沒有一樣要送你（照 <see cref="OpeningGifts"/> 的順序，第一個條件到了、還沒有結果的）；沒有是空字串。
        /// <list type="bullet">
        /// <item>便條紙：撿過她的員工證（回憶 badge_returned）之後的日子、聊得來以上。她被幫了會一直記著。</item>
        /// <item>外套口袋裡的可可粉：電梯那一晚你借了外套（旗標 ks_e6_jacket），之後的日子。</item>
        /// <item>老家的茶：她第一次來你家（回憶 she_visited）之後的日子、曖昧以上。</item>
        /// <item>手帳的第一本樣品：知道「回家路上」的手帳過了（homebound_notebook）<see cref="NotebookSampleDays"/> 天以上、戀人。</item>
        /// </list>
        /// </summary>
        public static string PendingHerGift(HerGiftContext c)
        {
            foreach (string id in OpeningGifts)
            {
                if (c.Settled(id)) continue;
                if (Ready(id, c)) return id;
            }
            return string.Empty;
        }

        static bool Ready(string id, HerGiftContext c)
        {
            switch (id)
            {
                case ThanksNote:
                {
                    int badge = c.MemoryDay("badge_returned");
                    return badge >= 0 && badge < c.Day && c.Stage >= RelationshipStage.Chatting;
                }
                case JacketCocoa:
                {
                    if (!c.HasFlag("ks_e6_jacket")) return false;
                    int night = c.MemoryDay("stuck_elevator");
                    return night < c.Day; // 沒有那一筆回憶（資料不全）時只看旗標；有的話要是之後的日子（外套要洗過才還）
                }
                case Tea:
                {
                    int visited = c.MemoryDay("she_visited");
                    return visited >= 0 && visited < c.Day && c.Stage >= RelationshipStage.Dating;
                }
                case NotebookSample:
                {
                    int known = c.FactDay("homebound_notebook");
                    return known >= 0 && c.Day - known >= NotebookSampleDays && c.Stage >= RelationshipStage.Lovers;
                }
                default:
                    return false;
            }
        }

        /// <summary>
        /// 這一次要不要提起一樣收藏的東西：先看「拿到之後第一次見面就提」的（拿到的那一天以後、還沒提過），一定提；
        /// 不然從「拿到 <see cref="TalkMinAgeDays"/> 天以上、最近 <see cref="TalkRepeatDays"/> 天沒提過、提過不到 <see cref="TalkMaxTimes"/> 次」的裡面，
        /// <see cref="TalkChance"/> 的機會挑一樣。回傳那一個候選的 id（沒有是空字串）。候選本身的條件（階段、第幾週、要先知道的事）由呼叫的人先篩好。
        /// </summary>
        public static string PickTalk(IReadOnlyList<TalkCandidate> candidates, Func<string, int> talkCount, Func<string, int> lastTalkDay, int day,
            DeterministicRandom rng)
        {
            if (candidates == null || candidates.Count == 0) return string.Empty;
            foreach (TalkCandidate c in candidates)
                if (c.Soon && c.Day < day && talkCount(c.Id) == 0) return c.Id;
            var pool = new List<TalkCandidate>();
            foreach (TalkCandidate c in candidates)
            {
                if (day - c.Day < TalkMinAgeDays) continue;
                if (talkCount(c.Id) >= TalkMaxTimes) continue;
                int last = lastTalkDay(c.Id);
                if (last >= 0 && day - last < TalkRepeatDays) continue;
                pool.Add(c);
            }
            if (pool.Count == 0 || rng == null || !rng.Chance(TalkChance)) return string.Empty;
            return pool[rng.NextInt(0, pool.Count)].Id;
        }
    }
}
