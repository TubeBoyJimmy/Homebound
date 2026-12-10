using System;
using UnityEngine;
using Yarn.Unity;
using Homebound.Core;
using Homebound.Runtime.Collection;
using Homebound.Runtime.Commute;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 收藏（collect1，設計第 3.3 節）的對話指令和函式。和其他 *YarnActions 一樣只負責「讓 Yarn 認得」：規則在 Core 的
    /// <see cref="CollectionState"/>、<see cref="KeepsakeRules"/>，演哪一段在 <see cref="CollectionMoments"/>。
    /// <para><b>這裡沒有任何一個會改她的數值、寫回憶、多給「知道的事」</b>（設計第 9 節）。沒有進行中的對話、沒有她的事的資料時，
    /// 函式回傳預設值、指令什麼都不做。</para>
    /// <list type="bullet">
    /// <item><c>&lt;&lt;keepsake "id"&gt;&gt;</c>：收進收藏（資料裡要有；重複呼叫沒關係；資料裡沒有就在 Console 提醒、不出錯）。</item>
    /// <item><c>has_keepsake("id")</c>、<c>keepsake_count("kind")</c>（<c>""</c> 是全部）、<c>keepsake_item("id")</c>（你送她的那一樣是哪一個 items.json 的 id）。</item>
    /// <item><c>keepsake_moment()</c>：這次聊天的開場要演哪一段（她送你、她提起）；<c>&lt;&lt;keepsake_decline "id"&gt;&gt;</c>：她給、你婉拒（不會再來）。</item>
    /// </list>
    /// 合照用的 <c>duo_today</c>、<c>photo_refused_today</c>、<c>booth_skip</c>（和 <c>duo_…</c> 那幾個）在 <see cref="Homebound.Runtime.Photo.DuoYarnActions"/>（collect2）。
    /// 後面幾段要用的名稱先保留，不要被別的東西佔走：<c>you_age</c>、<c>you_vs_her</c>、<c>you_height_vs_her</c>（你的造型）。
    /// </summary>
    public static class CollectionYarnActions
    {
        static DialogueBridge Bridge => DialogueBridge.Current;
        static GameState State => Bridge != null ? Bridge.Session.State : null;
        static bool Active => CollectionContent.ActiveFor(State);

        /// <summary><c>&lt;&lt;keepsake "id"&gt;&gt;</c>：收進收藏。不碰任何數值、不寫回憶。</summary>
        [YarnCommand("keepsake")]
        public static void Keepsake(string id)
        {
            if (!Active) return;
            KeepsakeData data = CollectionContent.Catalog.Keepsake(id);
            if (data == null)
            {
                Debug.LogWarning($"事件 {Bridge.Session.EventId} 的 keepsake：收藏的資料裡沒有「{id}」");
                return;
            }
            string venue = Bridge.Session.Story.CurrentDate != null ? Bridge.Session.Story.CurrentDate.VenueId : data.venue;
            if (State.Collection.Add(id, Bridge.Session.Day, venue)) CollectionTracker.Obtained(id);
        }

        /// <summary><c>&lt;&lt;keepsake_decline "id"&gt;&gt;</c>：她給、你婉拒了（她把東西收回去；不加也不扣任何數值；這一樣不會再來）。</summary>
        [YarnCommand("keepsake_decline")]
        public static void Decline(string id)
        {
            if (!Active) return;
            if (CollectionContent.Catalog.Keepsake(id) == null)
            {
                Debug.LogWarning($"事件 {Bridge.Session.EventId} 的 keepsake_decline：收藏的資料裡沒有「{id}」");
                return;
            }
            State.Collection.Decline(id);
        }

        /// <summary><c>has_keepsake("id")</c>：收藏裡有沒有這一樣（你送她、她收下的那幾樣，和你拍她的照片也算）。</summary>
        [YarnFunction("has_keepsake")]
        public static bool Has(string id) => Active && CollectionMoments.Has(State, CollectionContent.Catalog, id);

        /// <summary>
        /// <c>keepsake_settled("her_leaf")</c>：這一樣已經有結果了（拿到了，或婉拒過）——她在去處裡送你的那幾段，用它擋住第二次。
        /// 收藏沒有作用時（沒有她的事的資料）一律是 true：那幾段不出現。
        /// </summary>
        [YarnFunction("keepsake_settled")]
        public static bool Settled(string id) => !Active || State.Collection.IsSettled(id);

        /// <summary>
        /// <c>keepsake_covered("badge_returned")</c>：這一次聊天的開場，收藏的那一段（她送你、她提起）已經說到這一筆回憶了。
        /// Callbacks.yarn 的那幾個節點最前面用它：是的話直接 <c>&lt;&lt;return&gt;&gt;</c>，她不會連著講兩次同一件事。
        /// </summary>
        [YarnFunction("keepsake_covered")]
        public static bool Covered(string memoryId) => Active && CollectionMoments.Covered(State, CollectionContent.Catalog, Bridge.Session.InstanceId, memoryId);

        /// <summary><c>keepsake_count("FromHer")</c>：收藏裡這一種有幾樣（<c>""</c> 是全部）。只給台詞用，不是她做任何事的條件。</summary>
        [YarnFunction("keepsake_count")]
        public static int Count(string kind)
        {
            if (!Active) return 0;
            int count = 0;
            foreach (KeepsakeData k in CollectionContent.Catalog.Keepsakes)
            {
                if (!string.IsNullOrEmpty(kind) && !string.Equals(k.kind, kind, StringComparison.Ordinal)) continue;
                if (CollectionMoments.Has(State, CollectionContent.Catalog, k.id)) count++;
            }
            return count;
        }

        /// <summary><c>keepsake_item("gift_grumpy_cat")</c>：你送她、她收下的那一樣是哪一個 items.json 的 id（杯子或玩偶）；沒有是空字串。</summary>
        [YarnFunction("keepsake_item")]
        public static string Item(string id) => Active ? CollectionMoments.GiftItemOf(State, CollectionContent.Catalog.Keepsake(id)) : string.Empty;

        /// <summary>
        /// <c>keepsake_moment()</c>：這次聊天的開場要演哪一段（節點名稱；沒有是空字串）。同一個事件只問一次（第二次回傳空字串），
        /// 所以對話裡先存進變數再用：<c>&lt;&lt;set $keepsake_node to keepsake_moment()&gt;&gt;</c>。
        /// </summary>
        [YarnFunction("keepsake_moment")]
        public static string Moment()
        {
            if (!Active) return string.Empty;
            CommuteLoop loop = CommuteLoop.Current;
            EventSession session = Bridge.Session;
            bool early = loop != null && loop.EarlyFollowupPlayedIn(session.InstanceId);
            bool auto = loop == null || loop.AutoEventsEnabled;
            // 對話專案裡有沒有這個節點：開機時 GameRoot 設好的（和她提起以前的事同一個）
            return CollectionMoments.Decide(State, CollectionContent.Catalog, session.Day, session.InstanceId, session.EventId, session.Mood,
                early, auto, State.Story.NodeExists);
        }
    }
}
