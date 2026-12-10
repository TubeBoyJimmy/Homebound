using System.Collections.Generic;
using Homebound.Core;

namespace Homebound.Runtime.Collection
{
    /// <summary>
    /// 聊天的開場要不要演一段收藏的事（collect1，設計第 5.4 節＋說明書第 3 節的調整 3）：對話函式 <c>keepsake_moment()</c> 的本體。
    /// <list type="number">
    /// <item>同一次開場，「一個人的回家路」已經演了一段（說起那件事、問她要不要你帶的東西）→ 這一次不演（她送你的那一樣留到下一次聊天）。</item>
    /// <item>一天最多一段；同一個事件只問一次（一個開場不會連兩段）。</item>
    /// <item>她有一樣要送你、條件剛好到了 → 先演那一段（HerGift_…）。</item>
    /// <item>不然（她累的日子不提）從收藏的東西裡挑一樣讓她提起（KeepsakeTalk_…；規則在 Core 的 <see cref="KeepsakeRules"/>）。</item>
    /// </list>
    /// 和「一個人的回家路」一樣：自動事件關著的時候（測試只看流程）不演，測試要看時用 <see cref="Force"/>。<b>不加任何數值。</b>
    /// </summary>
    public static class CollectionMoments
    {
        /// <summary>測試用：自動事件關著也照規則演（null＝照自動事件的開關）。</summary>
        public static bool? Force;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlay() => Force = null;

        /// <summary>
        /// 這一次要演哪一段（節點名稱；沒有是空字串）。key 是這一次的事件（同一個事件第二次問回傳空字串）；eventId 用來固定亂數（同一天同一個地方結果一樣）。
        /// earlyPlayedHere：這一次的開場「一個人的回家路」已經演了一段。autoEvents：自動事件開著。nodeExists：對話專案裡有沒有這個節點。
        /// </summary>
        public static string Decide(GameState state, CollectionCatalog catalog, int day, string key, string eventId, Mood mood,
            bool earlyPlayedHere, bool autoEvents, System.Func<string, bool> nodeExists)
        {
            if (state == null || catalog == null || !catalog.HasContent) return string.Empty;
            if (!(Force ?? autoEvents)) return string.Empty;
            CollectionState collection = state.Collection;
            if (collection.MomentAskedIn(key) || collection.MomentUsedOn(day)) return string.Empty;
            if (earlyPlayedHere)
            {
                collection.MarkMoment(day, key, played: false);
                return string.Empty;
            }
            nodeExists ??= _ => true;
            string node = string.Empty;
            string about = string.Empty;
            string gift = KeepsakeRules.PendingHerGift(HerGiftContext.From(state, day));
            KeepsakeData giftData = catalog.Keepsake(gift);
            if (giftData != null && giftData.giftNode.Length > 0 && nodeExists(giftData.giftNode))
            {
                node = giftData.giftNode;
                about = giftData.id;
            }
            if (node.Length == 0 && mood != Mood.Tired)
            {
                List<TalkCandidate> candidates = TalkCandidates(state, catalog, day, nodeExists);
                var rng = DeterministicRandom.For(state.Seed, day, "keepsake_talk:" + (eventId ?? string.Empty));
                string pick = KeepsakeRules.PickTalk(candidates, collection.TalkCount, collection.LastTalkDay, day, rng);
                foreach (TalkCandidate c in candidates)
                    if (c.Id == pick)
                    {
                        node = c.Node;
                        about = c.Id;
                        collection.RecordTalk(c.Id, day);
                        break;
                    }
            }
            collection.MarkMoment(day, key, played: node.Length > 0, about);
            return node;
        }

        /// <summary>
        /// 這一次（key：事件的那一次）演的收藏那一段，有沒有已經說到這一筆回憶（keepsakes.json 的 covers）。
        /// 有的話，她提起以前的事就不再說同一件事（例：剛拿出員工證那件事的便條紙，就不再接「你還記得嗎？我掉了員工證……」）。
        /// </summary>
        public static bool Covered(GameState state, CollectionCatalog catalog, string key, string memoryId)
        {
            if (state == null || catalog == null || string.IsNullOrEmpty(memoryId)) return false;
            KeepsakeData k = catalog.Keepsake(state.Collection.MomentKeepsakeIn(key));
            return k != null && k.covers == memoryId;
        }

        /// <summary>
        /// 她可以提起的：拿到了、有她提起它的節點、條件（階段、第幾週、要先知道的事）到了的收藏；你送她、她收下的那幾樣（items.json，從送禮的紀錄算）；
        /// 你拍她的照片（有照片的回憶）；事件簿上有節點的那幾條（有寫旗標的要有旗標）。
        /// </summary>
        public static List<TalkCandidate> TalkCandidates(GameState state, CollectionCatalog catalog, int day, System.Func<string, bool> nodeExists)
        {
            var list = new List<TalkCandidate>();
            RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
            StoryState story = state.Story;
            foreach (KeepsakeData k in catalog.Keepsakes)
            {
                if (k.talkNode.Length == 0 || !nodeExists(k.talkNode)) continue;
                if ((int)her.stage < k.talkStage || StoryState.WeekOf(day) < k.talkWeek) continue;
                if (k.talkFact.Length > 0 && !story.Knows(k.talkFact)) continue;
                int got = ObtainedDay(state, catalog, k);
                if (got < 0) continue;
                list.Add(new TalkCandidate(k.id, k.talkNode, got, k.talkSoon));
            }
            foreach (EventBookData e in catalog.EventBook)
            {
                if (e.talkNode.Length == 0 || !nodeExists(e.talkNode)) continue;
                if (e.flag.Length > 0 && (her.flags == null || !her.flags.Contains(e.flag))) continue;
                int happened = EventBook.DayOf(e, state);
                if (happened < 0) continue;
                list.Add(new TalkCandidate("eb_" + e.id, e.talkNode, happened, false));
            }
            return list;
        }

        /// <summary>
        /// 這一樣是哪一天拿到的（沒有是 -1）：收進收藏的那一天；你送她的那幾樣是她收下的那一天；你拍她的照片是第一張照片的那一天。
        /// </summary>
        public static int ObtainedDay(GameState state, CollectionCatalog catalog, KeepsakeData k)
        {
            if (k == null) return -1;
            KeepsakeRecord record = state.Collection.Record(k.id);
            if (record != null) return record.day;
            if (k.giftItems.Count > 0)
                foreach (GiftRecord g in state.Story.Gifts)
                    if (g != null && g.accepted && k.giftItems.Contains(g.item)) return g.day;
            if (k.Kind == KeepsakeKind.Photo)
                foreach (MemoryRecord m in state.Story.Memories)
                    if (m != null && m.kind == nameof(MemoryKind.Photo)) return m.day;
            return -1;
        }

        /// <summary>你送她、她收下的那一樣是哪一個 items.json 的 id（gift_grumpy_cat 是杯子還是玩偶）；沒有是空字串。</summary>
        public static string GiftItemOf(GameState state, KeepsakeData k)
        {
            if (state == null || k == null) return string.Empty;
            foreach (GiftRecord g in state.Story.Gifts)
                if (g != null && g.accepted && k.giftItems.Contains(g.item)) return g.item;
            return string.Empty;
        }

        /// <summary>收藏裡有沒有這一樣（收進收藏的、你送她而她收下的、你拍她的照片）。</summary>
        public static bool Has(GameState state, CollectionCatalog catalog, string id)
        {
            if (state == null || string.IsNullOrEmpty(id)) return false;
            if (state.Collection.Has(id)) return true;
            KeepsakeData k = catalog?.Keepsake(id);
            return k != null && ObtainedDay(state, catalog, k) >= 0;
        }
    }
}
