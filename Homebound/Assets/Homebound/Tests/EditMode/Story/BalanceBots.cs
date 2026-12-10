using System.Collections.Generic;
using System.Linq;
using Homebound.Core;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】第八批 W4-H（balance）的用心的機器人：照 <see cref="AttentiveBot"/> 選話題、挑去處和活動、約今天（隔一天以上）、曖昧以上約星期六，
    /// 另外：每天看著她一會兒、請她喝一罐（日常）、會多問一句（對話裡「下次換你煮給我喝？」）、記得日曆上的日子（特展那一週帶她去水族館、
    /// 上映那個星期六約電影院、知道生日就準備禮物）、拍照照設定（每次約會都問／從不拍）、買禮物照設定（她喜歡、而且付得起的才買：留 6,000 給約會）。
    /// 想買的禮物錢不夠時記一筆「想做的事錢不夠」。
    /// </summary>
    public sealed class BalanceAttentiveBot : RouteSim.Bot
    {
        /// <summary>買禮物時，錢包至少要留多少給接下來的約會（和 AttentiveBot 一樣）。</summary>
        public const int GiftReserve = 6000;

        readonly AttentiveBot _inner = new AttentiveBot();
        readonly bool _gifts;
        readonly RouteSim.PhotoHabit _photos;

        public BalanceAttentiveBot(bool gifts = true, RouteSim.PhotoHabit photos = RouteSim.PhotoHabit.EveryDate)
        {
            _gifts = gifts;
            _photos = photos;
        }

        public override string Name => "用心的機器人" + (_gifts ? "" : "（不買禮物）") + (_photos == RouteSim.PhotoHabit.Never ? "（從不拍照）" : _photos == RouteSim.PhotoHabit.EveryDate ? "（每次約會都拍照）" : "");
        public override bool TalksOnTrain => true;
        public override bool MakesCoffee => true;
        public override bool AsksComeOverBeforeConfessing => false;
        public override bool Observes => true;
        public override bool BuysDrinks => true;
        public override bool AsksFollowUps => true;
        public override RouteSim.PhotoHabit Photos => _photos;

        public override int ChooseTopic(RouteSim sim, IReadOnlyList<TopicInfo> offer) => _inner.ChooseTopic(sim, offer);

        public override string ChooseVenue(RouteSim sim, IReadOnlyList<string> options) => CalendarVenue(sim, sim.Day, options) ?? _inner.ChooseVenue(sim, options);

        public override bool AsksTodayOnTrain(RouteSim sim) => _inner.AsksTodayOnTrain(sim);
        public override bool AsksSaturdayOnTrain(RouteSim sim) => _inner.AsksSaturdayOnTrain(sim);

        public override string ChooseSaturdayVenue(RouteSim sim, IReadOnlyList<string> options) =>
            CalendarVenue(sim, StoryState.ComingSaturday(sim.Day), options) ?? _inner.ChooseSaturdayVenue(sim, options);

        public override List<string> ChooseActivities(RouteSim sim, VenueInfo venue, IReadOnlyList<ActivityInfo> available, int slots) =>
            _inner.ChooseActivities(sim, venue, available, slots);

        public override string GiftFor(RouteSim sim, string venue) => _gifts ? PickGift(sim, GiftReserve, noteShortfall: true) : null;

        /// <summary>生日：知道的話準備一樣她會喜歡的（這一天不留給約會的錢）。</summary>
        public override string BirthdayGift(RouteSim sim) => _gifts ? PickGift(sim, 0, noteShortfall: true, ignoreCooldown: true) : null;

        /// <summary>
        /// 日曆上的日子（特展、上映）在選單的去處裡、而且知道有這回事、還沒去過那一段 → 就去那裡。
        /// </summary>
        internal static string CalendarVenue(RouteSim sim, int day, IReadOnlyList<string> options)
        {
            foreach (CalendarDayInfo d in sim.Story.CalendarOn(day))
            {
                if (d.Kind == CalendarKind.Birthday || string.IsNullOrEmpty(d.Venue) || !options.Contains(d.Venue)) continue;
                if (!sim.Story.KnowsAbout(d) || sim.State.Relationships.HasFlag(CharacterIds.Heroine, "flow_day_" + d.Node)) continue;
                return d.Venue;
            }
            return null;
        }

        /// <summary>
        /// 挑一樣禮物（和 AttentiveBot.GiftFor 一樣：她收得下、在百貨買得到、沒送過、照知道的事估合不合，她說過想要的再加 3；估 2 以上才買）。
        /// 付得起是「錢包扣掉 reserve 之後還買得起」。最想送的那一樣錢不夠時記一筆「想做的事錢不夠」。
        /// </summary>
        internal static string PickGift(RouteSim sim, int reserve, bool noteShortfall, bool ignoreCooldown = false)
        {
            StoryState story = sim.Story;
            if (!ignoreCooldown)
                foreach (GiftRecord g in story.Gifts)
                    if (g.accepted && sim.Day - g.day < story.Rules.giftCooldownDays) return null;
            RelationshipStage stage = sim.State.Relationships.StageOf(CharacterIds.Heroine);
            ItemInfo best = null, wanted = null;
            int bestValue = 0, wantedValue = 0;
            foreach (ItemInfo item in story.Catalog.Items)
            {
                if (item.MinStage > stage || item.Shop != "department_store") continue;
                if (story.Gifts.Any(g => g.item == item.Id && g.accepted) || story.Inventory.Contains(item.Id)) continue;
                int known = item.Fit.Where(f => story.Knows(f.FactId)).Sum(f => f.Score);
                if (!string.IsNullOrEmpty(item.WishFact) && story.Knows(item.WishFact)) known += 3;
                if (known > wantedValue)
                {
                    wantedValue = known;
                    wanted = item;
                }
                if (item.Price > story.Money - reserve) continue;
                if (known > bestValue)
                {
                    bestValue = known;
                    best = item;
                }
            }
            if (noteShortfall && wanted != null && wantedValue >= 2 && wantedValue > bestValue) sim.NoteShortfall(sim.Day, "禮物：" + wanted.Id);
            return bestValue >= 2 ? best?.Id : null;
        }
    }

    /// <summary>
    /// 【自動測試】普通的機器人（第八批 W4-H）：會選話題（擺出來的第一個）、車上會找她聊、選項挑不踩雷的（知道她不喜歡的地方和活動不去、
    /// 沒去過的先去）、一週約一次（曖昧以上的雙數週約星期六，其他週約平日下車後）、不特別去買禮物、星期六一半在家（單數週在家；
    /// 雙數週沒約就去打工，煮得普普通通）。不會多問一句、不請她喝、不記日曆上的日子。拍照照設定。
    /// </summary>
    public sealed class NormalBot : RouteSim.Bot
    {
        readonly RouteSim.PhotoHabit _photos;

        public NormalBot(RouteSim.PhotoHabit photos = RouteSim.PhotoHabit.EveryDate)
        {
            _photos = photos;
        }

        public override string Name => "普通的機器人" + (_photos == RouteSim.PhotoHabit.Never ? "（從不拍照）" : _photos == RouteSim.PhotoHabit.EveryDate ? "（每次約會都拍照）" : "（她提議才拍）");
        public override bool TalksOnTrain => true;
        public override bool MakesCoffee => true;
        public override bool AsksComeOverBeforeConfessing => true;
        public override bool Observes => true;
        public override RouteSim.PhotoHabit Photos => _photos;

        public override int ChooseTopic(RouteSim sim, IReadOnlyList<TopicInfo> offer) => offer.Count == 0 ? 0 : 1;

        static int Week(int day) => day / 7 + 1;

        static RelationshipStage Stage(RouteSim sim) => sim.State.Relationships.StageOf(CharacterIds.Heroine);

        /// <summary>這個星期（星期一起）已經約會過、或這個星期六約好了。</summary>
        static bool DatedThisWeek(RouteSim sim)
        {
            int weekStart = sim.Day / 7 * 7;
            return sim.Story.Dates.Any(d => d.day >= weekStart) || sim.Story.SaturdayPlanDay >= weekStart;
        }

        public override bool AsksTodayOnTrain(RouteSim sim)
        {
            if (DatedThisWeek(sim)) return false;
            return !(Stage(sim) >= RelationshipStage.Dating && Week(sim.Day) % 2 == 0); // 雙數週的約會留給星期六
        }

        public override bool AsksSaturdayOnTrain(RouteSim sim) =>
            Stage(sim) >= RelationshipStage.Dating && Week(sim.Day) % 2 == 0 && !DatedThisWeek(sim);

        /// <summary>知道的事裡，這個去處合不合她（不知道的當 0）。</summary>
        static int KnownFit(RouteSim sim, string venue)
        {
            VenueInfo info = sim.Story.Catalog.Venue(venue);
            return info == null ? 0 : info.Fit.Where(f => sim.Story.Knows(f.FactId)).Sum(f => f.Score);
        }

        static int LastVisit(RouteSim sim, string venue)
        {
            int last = -1;
            foreach (DateRecord d in sim.Story.Dates)
                if (d.venue == venue) last = System.Math.Max(last, d.day);
            return last;
        }

        public override string ChooseVenue(RouteSim sim, IReadOnlyList<string> options)
        {
            var ok = options.Where(v => KnownFit(sim, v) >= 0).ToList();
            if (ok.Count == 0) ok = options.ToList();
            string fresh = ok.FirstOrDefault(v => !sim.Story.Visited(v));
            return fresh ?? ok.OrderBy(v => LastVisit(sim, v)).First();
        }

        public override string ChooseSaturdayVenue(RouteSim sim, IReadOnlyList<string> options) => ChooseVenue(sim, options);

        public override List<string> ChooseActivities(RouteSim sim, VenueInfo venue, IReadOnlyList<ActivityInfo> available, int slots) =>
            available.Where(a => a.Fit.Where(f => sim.Story.Knows(f.FactId)).Sum(f => f.Score) >= 0).Take(slots).Select(a => a.Id).ToList();

        public override (int cups, int great) Shift(RouteSim sim) => Week(sim.Day) % 2 == 0 ? (4, 1) : (0, 0);
    }

    /// <summary>
    /// 【自動測試】加班賺錢的機器人（第八批 W4-H）：做法和用心的機器人一樣（選話題、找她聊、約她、買禮物），但每天都待到最晚的那一班
    /// （收入最多），所以常常遇不到她（她的行程只有少數的日子搭末班車）。星期六沒約就去打工。
    /// </summary>
    public sealed class OvertimeBot : RouteSim.Bot
    {
        readonly BalanceAttentiveBot _inner = new BalanceAttentiveBot();

        public override string Name => "加班賺錢的機器人（每天搭最晚的一班）";
        public override string ChooseDeparture(RouteSim sim, Timetable timetable, int day) => timetable.DeparturesIn(DeparturePeriod.LastTrain).Last().id;
        public override bool TalksOnTrain => _inner.TalksOnTrain;
        public override bool MakesCoffee => _inner.MakesCoffee;
        public override bool AsksComeOverBeforeConfessing => _inner.AsksComeOverBeforeConfessing;
        public override bool Observes => _inner.Observes;
        public override bool BuysDrinks => _inner.BuysDrinks;
        public override bool AsksFollowUps => _inner.AsksFollowUps;
        public override RouteSim.PhotoHabit Photos => _inner.Photos;
        public override int ChooseTopic(RouteSim sim, IReadOnlyList<TopicInfo> offer) => _inner.ChooseTopic(sim, offer);
        public override string ChooseVenue(RouteSim sim, IReadOnlyList<string> options) => _inner.ChooseVenue(sim, options);
        public override bool AsksTodayOnTrain(RouteSim sim) => _inner.AsksTodayOnTrain(sim);
        public override bool AsksSaturdayOnTrain(RouteSim sim) => _inner.AsksSaturdayOnTrain(sim);
        public override string ChooseSaturdayVenue(RouteSim sim, IReadOnlyList<string> options) => _inner.ChooseSaturdayVenue(sim, options);
        public override List<string> ChooseActivities(RouteSim sim, VenueInfo venue, IReadOnlyList<ActivityInfo> available, int slots) =>
            _inner.ChooseActivities(sim, venue, available, slots);
        public override string GiftFor(RouteSim sim, string venue) => _inner.GiftFor(sim, venue);
        public override string BirthdayGift(RouteSim sim) => _inner.BirthdayGift(sim);
        public override (int cups, int great) Shift(RouteSim sim) => _inner.Shift(sim);
    }

    /// <summary>
    /// 【自動測試】只會乾等的機器人（第八批 W4-H 的版本）：就是 <see cref="PoliteBot"/>（每個選單選第一個、從不主動；她提議拍照時答應），
    /// watching：另外每天看著她一會兒（觀察；更嚴的檢查：連這樣也到不了）。
    /// </summary>
    public sealed class IdleBot : RouteSim.Bot
    {
        readonly PoliteBot _inner = new PoliteBot();
        readonly bool _watching;

        public IdleBot(bool watching = false)
        {
            _watching = watching;
        }

        public override string Name => _watching ? "只會乾等的機器人（每天看著她）" : "只會乾等的機器人";
        public override int ChooseTopic(RouteSim sim, IReadOnlyList<TopicInfo> offer) => _inner.ChooseTopic(sim, offer);
        public override string ChooseVenue(RouteSim sim, IReadOnlyList<string> options) => _inner.ChooseVenue(sim, options);
        public override bool Observes => _watching;
    }
}
