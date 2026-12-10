using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 對話指令接到流程的地方（第八批第三波，flow；Yarn 的名字在 <see cref="FlowYarnActions"/>）：選去處（照表列出）、約星期六、把準備的東西拿給她。
    /// 同意的規則照舊：去哪裡、哪個星期六都是她答應之後才選（不是另外的請求，R7）；只在她答應的那個事件裡（R11）；選得到的都是 Public 地點（R17）。
    /// 禮物只動好感（Core 的 GiveGift 記在「禮物」底下），不改變她對任何請求的回答（R4、R9）。
    /// </summary>
    public sealed partial class CommuteLoop
    {
        /// <summary>最近一次把東西拿給她的結果（對話選她的反應用；沒有是 null）。</summary>
        public GiftResult LastGift { get; private set; }

        // ---- 選去處（E11_Going → Flow_Going）----

        /// <summary>
        /// 選去處（對話指令 <c>&lt;&lt;pick_venue&gt;&gt;</c>）：照去處表列出現在選得到的地方（咖啡廳——她答應的那個請求的主要目的地——一定在第一個；
        /// 其他照表的順序：開著、錢夠、在她答應的那個請求自己的清單裡）。錢不夠的不列（選單上面那一句說差多少，照原本的做法）。
        /// 選了主要目的地以外的就換過去（Core 的同行計畫，只在這個事件裡能換，R11）。選得到的只有一個時不問。
        /// 現有的五個去處的那一句和原本 E11_Going 的選項一字不差；有「她的事」的資料時後面加上兩個人要花多少。
        /// </summary>
        public async Task PickVenueAsync(DialogueBridge bridge)
        {
            if (bridge == null) return;
            RefreshDateTable();
            StoryState story = bridge.Session.Story;
            IReadOnlyList<string> allowed = bridge.Session.DestinationChoices;
            string primary = allowed.Count > 0 ? allowed[0] : string.Empty;
            var ids = new List<string>();
            var labels = new List<string>();
            void Add(DateSpot spot)
            {
                if (spot == null || ids.Contains(spot.LocationId)) return;
                if (spot.LocationId != primary && !bridge.CanGo(spot.LocationId)) return;
                ids.Add(spot.LocationId);
                int cost = story.VenueCost(spot.LocationId);
                labels.Add(cost > 0 ? $"{spot.InviteLine}（{FlowTexts.CostText(cost)}）" : spot.InviteLine);
            }
            Add(DateSpots.Find(primary));
            foreach (DateSpot spot in DateSpots.Table) Add(spot);
            if (ids.Count <= 1) return;
            int chosen = await bridge.Choices.ChooseAsync(labels, bridge.DialogueToken);
            if (chosen <= 0 || chosen >= ids.Count) return;
            bridge.GoTo(ids[chosen]);
        }

        // ---- 約星期六（Flow_SaturdayAccepted）----

        /// <summary>
        /// 她答應了這個星期六（同意請求 saturday_date 在這個事件裡被接受）之後選去處（對話指令 <c>&lt;&lt;plan_saturday&gt;&gt;</c>）：
        /// 照去處表列出星期六開的地方（遠的三個——海邊、山上、遊樂園——只有星期六去得了），寫可以做的事和兩個人要花多少；
        /// 錢不夠的變灰、寫差多少（選不了）。選了就 Core 的 PlanSaturday（只收這個事件裡被接受的同意結果）。
        /// </summary>
        public async Task PlanSaturdayAsync(DialogueBridge bridge)
        {
            if (bridge == null) return;
            EventSession session = bridge.Session;
            StoryState story = session.Story;
            ConsentResolution accepted = AcceptedIn(session.InstanceId, StoryState.SaturdayRequestId);
            if (accepted == null)
            {
                Debug.LogWarning("plan_saturday：這個事件裡她沒有答應這個星期六，不能約（R4）");
                return;
            }
            RefreshDateTable();
            int saturday = StoryState.ComingSaturday(session.Day);
            var ids = new List<string>();
            var labels = new List<string>();
            var enabled = new List<bool>();
            foreach (DateSpot spot in DateSpots.Table)
            {
                LocationDefinition definition = _root.Content != null ? _root.Content.FindLocation(spot.LocationId) : null;
                if (DateSpots.WhyNotSaturday(spot.LocationId, definition, story.Catalog) != null) continue;
                int cost = story.VenueCost(spot.LocationId);
                bool afford = story.CanAfford(cost);
                ids.Add(spot.LocationId);
                labels.Add(SaturdayVenueLabel(story.Catalog.Venue(spot.LocationId), cost, afford ? 0 : cost - story.Money));
                enabled.Add(afford);
            }
            if (!enabled.Contains(true))
            {
                // 每一個都付不起（或一個都沒有）：先不約地點（她答應了，但今天選不出來；台詞會說「再想想」）
                ids.Add(string.Empty);
                labels.Add("錢不太夠……地點再想想");
                enabled.Add(true);
            }
            int chosen = bridge.Choices is DialogueView view
                ? await view.ChooseAsync(labels, bridge.DialogueToken, enabled)
                : await bridge.Choices.ChooseAsync(labels, bridge.DialogueToken);
            if (chosen < 0 || chosen >= ids.Count || ids[chosen].Length == 0) return;
            if (!story.PlanSaturday(accepted, saturday, ids[chosen], session.Day))
                Debug.LogWarning($"plan_saturday：Core 不接受這個約（第 {saturday} 天、{ids[chosen]}）");
        }

        /// <summary>星期六的去處那一行：名稱（可以做的事；兩個人要花多少），錢不夠時寫差多少。</summary>
        static string SaturdayVenueLabel(VenueInfo venue, int cost, int shortBy)
        {
            if (venue == null) return string.Empty;
            var things = new List<string>();
            foreach (ActivityInfo a in venue.Activities) things.Add(a.Name);
            string label = $"{venue.Name}（{string.Join("、", things)}；{FlowTexts.CostText(cost)}）";
            return shortBy > 0 ? label + $"（錢不夠，還差 {Yen(shortBy)}）" : label;
        }

        /// <summary>這個事件裡最後一個被接受的、這個請求的同意結果（沒有是 null）。</summary>
        ConsentResolution AcceptedIn(string eventInstanceId, string requestId)
        {
            IReadOnlyList<ConsentResolution> log = _root.State.Consent.Log;
            for (int i = log.Count - 1; i >= 0; i--)
            {
                ConsentResolution r = log[i];
                if (r.EventInstanceId == eventInstanceId && r.RequestId == requestId) return r.IsAccepted ? r : null;
            }
            return null;
        }

        /// <summary>這個星期六（這個事件的日子之後的第一個星期六）有沒有約好了。</summary>
        public bool SaturdayPlannedFrom(int day) => _root.State.Story.HasSaturdayPlan(StoryState.ComingSaturday(day));

        /// <summary>今天（事件的日子）玩家有沒有問過她這個請求（不管她答應了沒）：問過了就不再出現（R7、R10：同一天再問是白目）。</summary>
        public bool AskedToday(string requestId, int day)
        {
            string marker = $"@d{day}#";
            foreach (ConsentResolution r in _root.State.Consent.Log)
                if (r.RequestId == requestId && r.InitiatorId == CharacterIds.Player && r.EventInstanceId != null && r.EventInstanceId.Contains(marker))
                    return true;
            return false;
        }

        // ---- 把準備的東西拿給她（Flow_GiftOffer）----

        /// <summary>
        /// 把手上的東西拿給她（對話指令 <c>&lt;&lt;give_gift&gt;&gt;</c>）：包包裡有好幾樣時先選哪一樣，再交給 Core 的 GiveGift
        /// （關係還不到：她客氣地婉拒、東西留在你手上；三天之內第二份：收下、不加好感）。結果記在 <see cref="LastGift"/>，對話照它選她的反應。
        /// </summary>
        public async Task GiveGiftAsync(DialogueBridge bridge)
        {
            LastGift = null;
            if (bridge == null) return;
            StoryState story = bridge.Session.Story;
            if (story.Inventory.Count == 0) return;
            var ids = new List<string>();
            foreach (string id in story.Inventory)
                if (!ids.Contains(id)) ids.Add(id);
            string itemId = ids[0];
            if (ids.Count > 1)
            {
                var labels = new List<string>();
                foreach (string id in ids) labels.Add(ItemName(id));
                int chosen = await bridge.Choices.ChooseAsync(labels, bridge.DialogueToken);
                if (chosen < 0 || chosen >= ids.Count) return;
                itemId = ids[chosen];
            }
            LastGift = story.GiveGift(itemId, bridge.Session.Day);
        }

        /// <summary>
        /// 她的反應的節點（對話的 gift_reaction()）：她說過想要、你也知道而送對的那一次（Flow_Gift_Wish）／三天之內第二份（Flow_Gift_Cooldown）／
        /// 很合她（Flow_Gift_Great）／不太合（Flow_Gift_Meh）／收下（Flow_Gift_Accepted）／關係還不到、客氣地婉拒（Flow_Gift_Declined）。沒有送是空字串。
        /// </summary>
        public string GiftReactionNode()
        {
            GiftResult g = LastGift;
            if (g == null || g.Outcome == GiftOutcome.NotGiven) return string.Empty;
            if (g.Outcome == GiftOutcome.Declined) return "Flow_Gift_Declined";
            if (g.Memory.Length > 0) return "Flow_Gift_Wish";
            if (g.CoolingDown) return "Flow_Gift_Cooldown";
            if (g.Fit >= 2) return "Flow_Gift_Great";
            if (g.Fit < 0) return "Flow_Gift_Meh";
            return "Flow_Gift_Accepted";
        }

        /// <summary>最近一次拿給她的東西的名稱（台詞的 gift_name()）；沒有是空字串。</summary>
        public string LastGiftName() => LastGift != null && LastGift.ItemId.Length > 0 ? ItemName(LastGift.ItemId) : string.Empty;

        /// <summary>
        /// 夾娃娃機夾到的獎品（對話指令 <c>&lt;&lt;obtain "item_id"&gt;&gt;</c>）：items.json 的 shop 是 arcade 的東西，不用付錢就放進包包
        /// （投幣的錢在對話裡另外 spend）。不是獎品的東西不給（買東西要在百貨買）。
        /// </summary>
        public bool ObtainPrize(string itemId)
        {
            StoryState story = _root.State.Story;
            ItemInfo item = story.Catalog.Item(itemId);
            if (item == null || item.Shop != "arcade") return false;
            if (!story.ReceiveItem(itemId)) return false;
            Say($"拿到了{item.Name}。放進包包裡了。");
            return true;
        }
    }
}
