using System.Collections.Generic;
using System.Linq;
using Homebound.Core;
using Homebound.Tests.EditMode.StoryLayer;

namespace Homebound.Tests.EditMode.Early
{
    /// <summary>
    /// 【自動測試】一個人的回家路（第八批 early）接進機器人玩家的模擬（<see cref="RouteSim"/>）：RouteSim 只多了兩個可以不設的掛勾
    /// （<see cref="RouteSim.World.EarlyAlone"/>、<see cref="RouteSim.World.EarlyMeet"/>），由 <see cref="BalanceLab.World"/> 裝上（一局一個）。
    /// 照遊戲的做法（CommuteLoop.Early、Dialogue/Early/*.yarn）：
    /// <list type="bullet">
    /// <item><b>她不在你這一班的那一天</b>：照 Core 的 <see cref="EarlyLife.SegmentToday"/> 挑那一段（同一套種子、同一張表），記一筆事件的發生紀錄
    /// （E41_early_段落 id：兩個禮拜內不重複、量尺照這個數「一個人的日子有事做」），照機器人的做法選一個選項（<see cref="EarlyLife.Choose"/>：花錢、旗標）。
    /// 遊戲裡要「日常」那一層開著（自動事件）才有，所以這裡也只在 <see cref="RouteSim.World.Daily"/> 打開時才做。</item>
    /// <item><b>遇到她、聊天的開場</b>（月台巧遇、加班巧遇、車上聊天）：一天一次——手上有東西就問她要不要（offer_snack，她可以說不要；被拒絕就好好接受），
    /// 不然說起前幾天看到的事（熟悉度照日常每天的上限 +1）。和遊戲一樣，說起晚餐的時候設現有的旗標（you_cook_dinner、you_convenience_dinner）。</item>
    /// </list>
    /// 機器人怎麼選：會請她喝一罐的那種（<see cref="RouteSim.Bot.BuysDrinks"/>：用心的、加班賺錢的）是「用心的選法」——聊得來以後先替她準備小東西，
    /// 再是你自己的生活（要花錢的那一個；錢包留 <see cref="Reserve"/>），再是會留下話的那一個；其他的機器人每個選單選第一個（第一個一定不用錢）。
    /// </summary>
    public sealed class EarlyRouteSim
    {
        /// <summary>用心的選法花錢在自己身上時，錢包至少留多少（和買禮物時一樣，留給之後的約會）。</summary>
        public const int Reserve = 6000;

        public int Segments, SeedsTold, Offers, Accepted, Declined, ItemsBought, Spent;
        /// <summary>每一段：哪一天、哪一段、選了哪一個。</summary>
        public readonly List<(int day, string segment, string option)> Log = new List<(int, string, string)>();
        int _followupDay = -1;

        /// <summary>把掛勾接到這個世界（一個 RouteSim 用一個）。</summary>
        public RouteSim.World Install(RouteSim.World world)
        {
            world.EarlyAlone = Alone;
            world.EarlyMeet = Meet;
            return world;
        }

        /// <summary>這一局用的那一個（掛勾的對象）；沒有裝是 null。</summary>
        public static EarlyRouteSim Of(RouteSim sim) => sim?.W.EarlyAlone?.Target as EarlyRouteSim;

        void Alone(RouteSim sim, CommuteDayPlan plan, List<string> events)
        {
            if (!sim.W.Daily) return;
            GameState s = sim.State;
            if (!s.Route.CanShareTrain(CharacterIds.Heroine)) return;
            StoryState story = s.Story;
            EarlyLife.Expire(s.Relationships, plan.Day, story.Rules);
            var context = new EarlyDayContext
            {
                Seed = s.Seed,
                Day = plan.Day,
                Stage = s.Relationships.StageOf(CharacterIds.Heroine),
                Story = story,
                Relationships = s.Relationships,
                History = s.Events.History,
                Rainy = DailyLife.IsRainy(s.Seed, plan.Day, story.Rules),
                Period = plan.Period,
                SheRidesToday = plan.HeroineDeparture != null,
            };
            EarlySegment segment = EarlyLife.SegmentToday(context, story.Rules);
            if (segment == null) return;
            EventSession session = s.BeginEvent(EarlyLife.Definition(segment.EventId), plan.Day);
            string option = Pick(sim, segment, plan.Day);
            int before = story.Money;
            bool chosen = EarlyLife.Choose(story, s.Relationships, plan.Day, option);
            session.End();
            Segments++;
            Spent += before - story.Money;
            if (chosen && EarlyLife.Option(option)?.Item.Length > 0) ItemsBought++;
            Log.Add((plan.Day, segment.Id, option));
            events.Add("一個人：" + option);
        }

        /// <summary>機器人怎麼選（見類別的說明）。</summary>
        static string Pick(RouteSim sim, EarlySegment segment, int day)
        {
            GameState s = sim.State;
            List<EarlyOption> available = segment.Options.Where(o => EarlyLife.CanChoose(s.Story, s.Relationships, day, o.Id, out _)).ToList();
            if (available.Count == 0) return segment.Options[0].Id;
            if (!sim.Player.BuysDrinks) return available[0].Id;
            bool chatting = s.Relationships.StageOf(CharacterIds.Heroine) >= RelationshipStage.Chatting;
            EarlyOption forHer = available.FirstOrDefault(o => o.Item.Length > 0 && chatting);
            if (forHer != null) return forHer.Id;
            EarlyOption ownLife = available.Where(o => o.Cost > 0 && o.Item.Length == 0 && s.Story.Money - o.Cost >= Reserve)
                .OrderByDescending(o => o.Cost).FirstOrDefault();
            if (ownLife != null) return ownLife.Id;
            return (available.FirstOrDefault(o => o.Seed) ?? available[0]).Id;
        }

        void Meet(RouteSim sim, EventSession session)
        {
            if (!sim.W.Daily || _followupDay == session.Day) return;
            GameState s = sim.State;
            int day = session.Day;
            bool canAsk = session.CanAsk(EarlyLife.OfferRequestId) && !AskedToday(s, day);
            string kind = EarlyLife.FollowupKind(s.Relationships, day, session.Stage, false, canAsk, s.Story.Rules);
            if (kind.Length == 0) return;
            _followupDay = day;
            if (kind == EarlyLife.FollowupOffer)
            {
                Offers++;
                ConsentResolution answer = session.Ask(EarlyLife.OfferRequestId);
                if (answer.IsAccepted)
                {
                    Accepted++;
                    EarlyLife.Gave(s.Story, s.Relationships, day);
                }
                else
                {
                    Declined++;
                    EarlyLife.Kept(s.Relationships, day);
                    session.RespectLastRefusal();
                }
                return;
            }
            SeedsTold++;
            string option = EarlyLife.PendingSeed(s.Relationships, day, s.Story.Rules)?.optionId ?? string.Empty;
            // 和 EarlyFollowup.yarn 的 Early_Tell_dinner 一樣：說給她聽了，現有的旗標也跟著設
            if (option == "dinner.cook") s.Relationships.SetFlag(CharacterIds.Heroine, "you_cook_dinner");
            else if (option == "dinner.bento") s.Relationships.SetFlag(CharacterIds.Heroine, "you_convenience_dinner");
            EarlyLife.Told(s.Story, s.Relationships, day);
        }

        static bool AskedToday(GameState s, int day)
        {
            string marker = $"@d{day}#";
            foreach (ConsentResolution r in s.Consent.Log)
                if (r.RequestId == EarlyLife.OfferRequestId && r.InitiatorId == CharacterIds.Player && r.EventInstanceId.Contains(marker)) return true;
            return false;
        }
    }
}
