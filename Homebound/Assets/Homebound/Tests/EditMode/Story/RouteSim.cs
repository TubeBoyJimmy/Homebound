using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Homebound.Core;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】路線的模擬（第八批的機器人玩家）：只用規則核心，一天一天把路線從第 1 天玩到結局。
    /// <para>
    /// 照現在的遊戲走（CommuteLoop、事件腳本、對話）：她的行程（真的班表和通勤習慣）、事件照機率在月台和每兩站之間擲（真的事件定義檔）、
    /// 同意由真的同意閘門回答；對話的效果照 .yarn 的寫法（relate 的數字、哪裡會問什麼、哪裡會叫出話題的選單），寫在這個類別的
    /// 每一個事件的方法裡——對話改了，這裡也要跟著改（DateRelate 等常數，有 EditMode 測試和 .yarn 對照）。
    /// </para>
    /// <para>星期六的流程、新的去處、禮品樓層、拍照是第三波：這裡只走平日（下班後的約會是現有的五個去處）。</para>
    /// <para>
    /// 第八批第三波（flow）：<see cref="World.Flow"/> 打開時，照第三波接好的流程走——車上聊天聊完會主動約（今天下車後、這個星期六）、
    /// 星期六是可以玩的一天（約好了就和她出門，沒有就去咖啡廳打工）、新的去處（約會由活動點組成）、舊去處的第二件事、整次約會合計最多兩個話題。
    /// 沒有打開時和以前一模一樣（現有的測試照舊）。
    /// </para>
    /// <para>
    /// 第八批 W4-H（balance）：<see cref="World.Dialogue"/> 打開時，另外照 .yarn 的寫法補上對話裡的回憶、知道、「記得」的選項、日曆上的日子、
    /// 拍照，並記下「想做的事錢不夠」（寫在 RouteSim.Dialogue.cs）。沒有打開時和以前一模一樣。
    /// </para>
    /// </summary>
    public sealed partial class RouteSim
    {
        // ---- 對話裡的數字（和 .yarn 對照；改了 .yarn 要一起改）----

        /// <summary>約會的事件（E12、E15–E18）每一條路的 relate：熟悉度、好感、信任（第八批：好感改由評分給，這裡是 0）。</summary>
        public static readonly (int f, int a, int t) DateRelate = (2, 0, 3);
        /// <summary>E9 送她到路口：一開始的 relate。</summary>
        public static readonly (int f, int a, int t) FarewellRelate = (0, 1, 0);
        /// <summary>E9 告白，她答應。</summary>
        public static readonly (int f, int a, int t) ConfessRelate = (2, 5, 3);
        /// <summary>E13 來你家。</summary>
        public static readonly (int f, int a, int t) VisitRelate = (2, 3, 2);
        /// <summary>E14 一日店長（煮了至少一杯）。</summary>
        public static readonly (int f, int a, int t) BarShiftRelate = (1, 2, 1);
        /// <summary>E11 約好了（E11_Going 最後）。</summary>
        public static readonly (int f, int a, int t) InviteRelate = (1, 1, 0);

        public const string PlatformId = "station_platform";
        public const string CarId = "train_car";
        public const string E1 = "E1_dropped_badge";
        public const string E4 = "E4_overtime_meet";
        public const string E8 = "E8_exchange_contacts";
        public const string E10 = "E10_platform_meet";
        public const string E11 = "E11_after_work_invite";
        public const string E9 = "E9_farewell";
        public const string E13 = "E13_visit";
        public const string TrainChat = "E19_train_chat";
        static readonly HashSet<string> AutoEvents = new HashSet<string> { E1, E10, E4, E8, E11 };
        /// <summary>現有的五個約會的去處（DateSpots 的順序：咖啡廳在第一個）、各自在什麼時段之後開著、坐下時做的那件事。</summary>
        public static readonly (string venue, DeparturePeriod[] open, string activity)[] DateSpots =
        {
            ("cafe", new[] { DeparturePeriod.OnTime, DeparturePeriod.Overtime, DeparturePeriod.LastTrain }, "order_for_her"),
            ("park", new[] { DeparturePeriod.OnTime, DeparturePeriod.Overtime, DeparturePeriod.LastTrain }, "bench"),
            ("aquarium", new[] { DeparturePeriod.OnTime }, "big_tank"),
            ("restaurant", new[] { DeparturePeriod.OnTime, DeparturePeriod.Overtime }, "choose_dishes"),
            ("cinema", new[] { DeparturePeriod.OnTime, DeparturePeriod.Overtime, DeparturePeriod.LastTrain }, "pick_film"),
        };

        public sealed class World
        {
            public TimetableData Timetable;
            public CommuteScheduleData HeroineSchedule;
            public List<EventDefinition> Events;
            public List<ConsentRequestDefinition> ConsentRequests;
            public RouteSettings Route;
            public StoryCatalog Story;
            public StoryRules Rules;
            /// <summary>第八批第三波的流程（車上主動約、星期六、新的去處、第二件事）。沒有打開時和以前一樣。</summary>
            public bool Flow;
            /// <summary>
            /// 第八批 W4-A（日常）：她每天在做的小事（觀察）、請她喝一罐、她睡著了、她今天很糟、列車誤點、下雨共傘，照遊戲的做法（CommuteLoop.Daily）。
            /// 沒有打開時和以前一模一樣（現有的測試照舊）。
            /// </summary>
            public bool Daily;
            /// <summary>
            /// 第八批 W4-H（balance）：照 .yarn 的寫法補上對話裡的東西——事件留下的回憶（第一次聊開、員工證、交換聯絡方式、第一次約會、來你家、一日店長、告白）、
            /// 事件和約會的對話裡知道、用上的事、日曆上的日子（特展、生日、上映）、拍照（<see cref="Bot.Photos"/>），以及「想做的事錢不夠」的紀錄。
            /// 沒有打開時和以前一模一樣（現有的測試照舊）。
            /// </summary>
            public bool Dialogue;

            // ---- 第八批 W4-B（nights）：兩個夜晚的事件（E5、E6）的掛勾；由 Tests/EditMode/Nights/NightsRouteSim.cs 設定。沒有設定時和以前一模一樣 ----
            /// <summary>選完班次之後（可以換成別的班次）：模擬、哪一天、選好的班次 id → 要搭的班次 id。</summary>
            public Func<RouteSim, int, string, string> NightsTrain;
            /// <summary>這一天她的行程要不要換（E5 的那一天她加班拖到末班車）：模擬、哪一天 → 這一天用的行程；null 照原本的班表。</summary>
            public Func<RouteSim, int, CommuteSchedule> NightsSchedule;
            /// <summary>上車之後、車上的事件之前：回傳 true 表示這一趟是 E5（車上不再有別的事件、她不會睡著、下車後沒有撐傘）。</summary>
            public Func<RouteSim, CommuteDayPlan, List<string>, bool> NightsRide;
            /// <summary>她來你家（E13）之前：一起搭的那一趟電梯（E6）。</summary>
            public Action<RouteSim, int, List<string>> NightsBeforeVisit;

            // ---- 第八批（early）：她不在你這一班的那一天、一個人的回家路的掛勾；由 Tests/EditMode/Early/EarlyRouteSim.cs 設定（BalanceLab.World 裝上）。沒有設定時和以前一模一樣 ----
            /// <summary>她今天不在你這一班（沒遇到她）的那一天，車上之後：一個人的回家路上的那一段（模擬、這一天的計畫、今天的事件清單）。</summary>
            public Action<RouteSim, CommuteDayPlan, List<string>> EarlyAlone;
            /// <summary>遇到她、聊天的開場（月台巧遇、加班巧遇、車上聊天的 Daily_Followup 那一行）：說起前幾天看到的事、問她要不要你帶的小東西。</summary>
            public Action<RouteSim, EventSession> EarlyMeet;
        }

        /// <summary>機器人玩家的做法。</summary>
        public abstract class Bot
        {
            public abstract string Name { get; }
            /// <summary>選單上選第幾個（0 是「只是隨便聊聊」，1 以後是擺出來的話題）。</summary>
            public abstract int ChooseTopic(RouteSim sim, IReadOnlyList<TopicInfo> offer);
            /// <summary>她答應之後去哪裡（options 是現在開著、付得起的去處，咖啡廳在第一個）。</summary>
            public abstract string ChooseVenue(RouteSim sim, IReadOnlyList<string> options);
            /// <summary>車上會不會走到她旁邊找她聊。</summary>
            public virtual bool TalksOnTrain => false;
            /// <summary>一日店長會不會真的煮。</summary>
            public virtual bool MakesCoffee => false;
            /// <summary>曖昧的時候，告白還不能開口時，會不會問要不要來你家（有禮貌的機器人：第一個能選的選項）。</summary>
            public virtual bool AsksComeOverBeforeConfessing => true;
            /// <summary>約會前要不要買一樣禮物帶去（回傳 item 的 id，或 null）。</summary>
            public virtual string GiftFor(RouteSim sim, string venue) => null;

            // ---- 第八批第三波（World.Flow）----

            /// <summary>車上聊完話題之後，要不要約她今天下車後一起去（朋友 first_date、曖昧以上 go_out）。</summary>
            public virtual bool AsksTodayOnTrain(RouteSim sim) => false;
            /// <summary>車上聊完話題之後，要不要約這個星期六。</summary>
            public virtual bool AsksSaturdayOnTrain(RouteSim sim) => false;
            /// <summary>她答應這個星期六之後去哪裡（options 是星期六開的、錢夠的，照表的順序：咖啡廳在第一個）。</summary>
            public virtual string ChooseSaturdayVenue(RouteSim sim, IReadOnlyList<string> options) => options[0];
            /// <summary>約會時（活動點）還要做哪幾件（slots 是還能做幾件；回傳活動 id，照想做的順序）。有禮貌的機器人不做（坐下、聊完就走）。</summary>
            public virtual List<string> ChooseActivities(RouteSim sim, VenueInfo venue, IReadOnlyList<ActivityInfo> available, int slots) => new List<string>();
            /// <summary>星期六沒有約時去咖啡廳打工：出了幾杯、很好的幾杯（0 杯 = 不會煮的機器人，當作在家休息、不算打工）。</summary>
            public virtual (int cups, int great) Shift(RouteSim sim) => MakesCoffee ? (5, 2) : (0, 0);

            // ---- 第八批 W4-A（World.Daily）----

            /// <summary>會不會看著她一會兒（觀察到她在做的小事）。</summary>
            public virtual bool Observes => false;
            /// <summary>她在月台時會不會請她喝一罐（一天一次）。</summary>
            public virtual bool BuysDrinks => false;

            // ---- 第八批 W4-H（World.Dialogue）----

            /// <summary>約會時拍不拍照：每一次都問她、只有她提議時答應（每個選單選第一個的玩家）、從不拍。</summary>
            public virtual PhotoHabit Photos => PhotoHabit.WhenSheOffers;
            /// <summary>今天搭哪一班（回傳班次 id；null＝照她的訊息選，和以前一樣）。加班賺錢的機器人用這個一直搭最晚的那一班。</summary>
            public virtual string ChooseDeparture(RouteSim sim, Timetable timetable, int day) => null;
            /// <summary>知道她的生日時，那天早上要不要先買一樣禮物（回傳 item 的 id，或 null＝不準備）。</summary>
            public virtual string BirthdayGift(RouteSim sim) => null;
            /// <summary>對話裡會不會選「多問一句」的那條路（一日店長最後「下次換你煮給我喝？」→ 知道她想學手沖）。每個選單選第一個的玩家不會。</summary>
            public virtual bool AsksFollowUps => false;
        }

        /// <summary>第八批 W4-H：約會時拍不拍照。</summary>
        public enum PhotoHabit
        {
            /// <summary>從不拍（她提議也婉拒）。</summary>
            Never,
            /// <summary>只有她提議時答應（她心情好、曖昧以上、這個去處還沒拍過，在約會的事件之後提）。</summary>
            WhenSheOffers,
            /// <summary>每一次約會都問她「可以拍一張嗎？」（她可以說不要；被拒絕就好好接受）。</summary>
            EveryDate,
        }

        public readonly World W;
        public readonly Bot Player;
        public readonly GameState State;
        readonly Timetable _timetable;
        readonly CommuteSchedule _schedule;
        readonly EventDefinition _trainChat;
        readonly StringBuilder _log = new StringBuilder();
        public readonly List<string> DayLines = new List<string>();

        /// <summary>每個階段第一次走到是第幾天（遊戲的第幾天，從 0 算；沒走到是 -1）。</summary>
        public readonly int[] StageDay = { 0, -1, -1, -1, -1, -1 };
        public int CommuteDaysPlayed;
        public int Day { get; private set; }
        public Ending Ending { get; private set; }
        /// <summary>話題第一次「沒有可以聊的了」是哪一天（月台、車上、約會都擺不出新的話題）；還沒有是 -1。</summary>
        public int TopicsExhaustedDay = -1;
        public int DatesHad;
        public readonly Dictionary<string, int> DatesAt = new Dictionary<string, int>();
        public readonly Dictionary<DateTier, int> Tiers = new Dictionary<DateTier, int> { { DateTier.Ordinary, 0 }, { DateTier.Happy, 0 }, { DateTier.Unforgettable, 0 } };
        public int GiftsGiven;
        public int MoneySpent;
        public int MoneyEarned;
        /// <summary>第八批第三波：車上主動約她今天（答應的次數）、約星期六（答應的次數）、玩過的星期六、星期六出門、打工、第二件事做了幾次。</summary>
        public int TrainInvitesAccepted;
        public int SaturdaysPlanned;
        public int SaturdaysPlayed;
        public int SaturdayOutings;
        public int SaturdayShifts;
        public int ShiftEarned;
        public int ExtraActivities;
        public int TopicsChosen;
        public int SmallTalks;
        /// <summary>告白的每一個條件第一次到的那一天（事、深的事、回憶、難忘、好感、信任；沒到是 -1）。</summary>
        public readonly int[] ConfessGateDay = { -1, -1, -1, -1, -1, -1 };
        public static readonly string[] ConfessGateNames = { "知道的事", "深的事", "回憶", "難忘", "好感", "信任" };

        public RouteSim(World world, Bot bot, int seed)
        {
            W = world;
            Player = bot;
            State = new GameState(seed, world.Events, world.ConsentRequests, world.Route, world.Story, world.Rules);
            _timetable = new Timetable(world.Timetable);
            _schedule = new CommuteSchedule(world.HeroineSchedule, _timetable);
            _trainChat = new EventDefinition { id = TrainChat, locationIds = { CarId }, minimumStage = RelationshipStage.Chatting };
            // 第八批第三波：新登記、下班後開的去處，「再約一次」也選得到（遊戲裡是 DateSpots.ExtendInvites）
            if (world.Flow && State.ConsentRequests.TryGet("go_out", out ConsentRequestDefinition goOut))
                foreach (VenueInfo v in world.Story.Venues)
                    if (v.AfterWork && Legacy(v.Id) == null && v.Activities.Count > 0 && !goOut.alternativeDestinations.Contains(v.Id))
                        goOut.alternativeDestinations.Add(v.Id);
        }

        static (string venue, DeparturePeriod[] open, string activity)? Legacy(string venue)
        {
            foreach (var spot in DateSpots)
                if (spot.venue == venue) return spot;
            return null;
        }

        RelationshipState Her => State.Relationships.Get(CharacterIds.Heroine);
        public StoryState Story => State.Story;

        /// <summary>從第 0 天一直玩到結局（或 maxDays 天）。</summary>
        public RouteSim Run(int maxDays = 120)
        {
            _log.AppendLine($"種子 {State.Seed}｜{Player.Name}｜期限第 {W.Route.deadlineWeek} 週星期五（第 {W.Route.DeadlineDay + 1} 天）");
            int day = 0;
            while (Ending == Ending.None && day <= maxDays)
            {
                // 第八批第三波：有「她的事」的資料時，星期六是可以玩的一天（星期日照舊跳過）
                if (W.Flow && StoryState.IsSaturday(day) && W.Story.HasStoryLayer)
                {
                    PlaySaturday(day);
                    day++;
                    continue;
                }
                if (!W.Route.IsCommuteDay(day))
                {
                    day++;
                    continue;
                }
                PlayDay(day);
                // 流程打開時一天一天往前走（星期六在上面接住、星期日照舊跳過）；沒有打開時和以前一樣直接跳到下一個通勤日
                day = W.Flow ? day + 1 : W.Route.NextCommuteDay(day);
            }
            return this;
        }

        public string Report => _log.ToString();

        void PlayDay(int day)
        {
            Day = day;
            CommuteDaysPlayed++;
            var events = new List<string>();
            int moneyBefore = Story.Money;
            string departure = ChooseTrain(day);
            if (W.NightsTrain != null) departure = W.NightsTrain(this, day, departure);
            var plan = new CommuteDayPlan(_timetable, _schedule, State.Seed, day, departure);
            if (W.NightsSchedule?.Invoke(this, day) is CommuteSchedule late) plan = new CommuteDayPlan(_timetable, late, State.Seed, day, departure);
            State.Relationships.SetMood(CharacterIds.Heroine, DailyMood.Roll(State.Seed, day, CharacterIds.Heroine));
            bool present = plan.HeroineRides && State.Route.CanShareTrain(CharacterIds.Heroine);
            State.Company.End();
            string dateNote = string.Empty;
            DialogueBirthday(day, present, events);

            // 第八批 W4-A（World.Daily）：她今天在做的小事、睡著、今天很糟、誤點、下雨（照遊戲的做法；沒有打開時什麼都不做）
            HabitInfo habit = W.Daily && present && Her.stage >= RelationshipStage.Acquaintance ? DailyLife.HabitToday(State.Seed, day, Story, Her.stage) : null;
            bool badDay = W.Daily && present && Her.mood == Mood.Stressed && Her.stage >= RelationshipStage.Acquaintance && DailyLife.BadDayShows(State.Seed, day, Story.Rules);
            if (habit != null && habit.Place == DailyPlace.Platform && !badDay && Player.Observes) Observe(habit, day, events);
            if (badDay) DailyBadDay(plan, events);
            else if (present) TryEvent(plan.PlatformSlotId, PlatformId, plan, events);
            if (W.Daily && present) DailyDelayAndDrink(plan, habit, events);
            // 第八批 W4-B（nights）：這一趟是 E5（末班車睡過頭）的話，車上不再有別的事件、她不會自己睡著
            bool night = W.NightsRide != null && present && W.NightsRide(this, plan, events);
            bool dozing = !night && W.Daily && present && Her.mood == Mood.Tired && plan.Period != DeparturePeriod.OnTime && Her.stage >= RelationshipStage.Acquaintance
                && DailyLife.Dozes(State.Seed, day, Story.Rules);
            if (dozing) events.Add("睡著了");
            if (habit != null && habit.Place == DailyPlace.Train && !dozing && Player.Observes) Observe(habit, day, events);
            for (int s = 0; s < plan.StationCount - 1; s++)
            {
                // 她睡著的這一趟：不會有任何事件、不能找她聊天（R8）
                if (dozing || night) break;
                if (present) TryEvent(plan.SegmentSlotId(s), CarId, plan, events);
                if (s == 0 && present && Player.TalksOnTrain) TryTrainChat(plan, events);
            }
            if (dozing) Story.DailyBonus(day, 0, Story.Rules.wakeTrust, "叫醒她（機器人）");
            // 第八批（early）：她不在你這一班：一個人的回家路上的那一段（Tests/EditMode/Early/EarlyRouteSim）
            if (!present) W.EarlyAlone?.Invoke(this, plan, events);

            CompanionPlan company = State.Company.Current;
            if (company != null && company.Day == day)
            {
                if (company.DestinationId == "his_room") Visit(plan, events);
                else
                {
                    dateNote = Date(company.DestinationId, plan, events);
                    Farewell(plan, events);
                    CompanionPlan after = State.Company.Current;
                    if (after != null && after.DestinationId == "his_room") Visit(plan, events);
                }
            }
            else if (!night && W.Daily && present && !dozing && Her.stage >= RelationshipStage.Chatting && DailyLife.IsRainy(State.Seed, day, Story.Rules)) Umbrella(plan, events);

            // 一天結束：收入、同行結束、戒心和結局
            State.Company.End();
            if (W.Flow && Story.SaturdayPlanDay >= 0 && Story.SaturdayPlanDay < day) Story.ClearSaturdayPlan();
            MoneyEarned += Story.EarnWorkday(day, plan.Period);
            Ending ending = State.Route.EndDay(CharacterIds.Heroine, day);
            if (ending != Ending.None) Ending = ending;
            RelationshipState r = Her;
            for (int st = 1; st <= (int)r.stage; st++)
                if (StageDay[st] < 0) StageDay[st] = day;
            MilestoneRequirement confess = Story.Rules.Requirement("confess");
            if (confess != null)
            {
                bool[] met =
                {
                    Story.KnownCount >= confess.facts, Story.KnownDeepCount >= confess.deepFacts, Story.MilestoneMemoryCount >= confess.memories,
                    Story.CountMemories(MemoryKind.Unforgettable) >= confess.unforgettable, r.affection >= confess.affection, r.trust >= confess.trust,
                };
                for (int i = 0; i < met.Length; i++)
                    if (met[i] && ConfessGateDay[i] < 0) ConfessGateDay[i] = day;
            }
            MoneySpent += Story.SpentOn(day);
            string line = $"第 {day + 1} 天（第 {day / 7 + 1} 週星期{"一二三四五六日"[(int)GameClock.WeekdayOf(day)]}）{departure} {(present ? "同車" : "沒遇到")}" +
                $"｜{(events.Count == 0 ? "-" : string.Join(" ", events))}" +
                $"｜{StageName(r.stage)} 熟 {r.familiarity} 好 {r.affection}（禮物 {r.giftAffection}） 信 {r.trust} 戒 {r.wariness}" +
                $"｜事 {Story.KnownCount}（深 {Story.KnownDeepCount}） 回憶 {Story.MemoryCount}（難忘 {Story.CountMemories(MemoryKind.Unforgettable)}） 錢 {Story.Money}" +
                (dateNote.Length > 0 ? "｜" + dateNote : "") +
                (ending != Ending.None ? $"｜結局：{ending}" : "");
            DayLines.Add(line);
            _log.AppendLine(line);
            DialogueEndOfDay(day);
            if (TopicsExhaustedDay < 0 && day > 7 && NoTopicsLeftAnywhere()) TopicsExhaustedDay = day;
        }

        bool NoTopicsLeftAnywhere()
        {
            RelationshipState r = Her;
            foreach (TopicInfo t in Story.Catalog.Topics)
            {
                if (Story.Chatted(t.Id) || Story.Knows(t.FactId)) continue;
                if (r.stage >= t.MinStage) return false;
            }
            return r.stage >= RelationshipStage.Dating;
        }

        /// <summary>照她的訊息選班次（交換聯絡方式之後才有）；沒有訊息就搭準時的慣用班次（和 PlayMode 的路線機器人一樣）。</summary>
        string ChooseTrain(int day)
        {
            // 第八批 W4-H：機器人自己決定搭哪一班（加班賺錢的：一直搭最晚的那一班）
            string own = W.Dialogue ? Player.ChooseDeparture(this, _timetable, day) : null;
            if (!string.IsNullOrEmpty(own) && _timetable.FindDeparture(own) != null) return own;
            string fallback = _timetable.DeparturesIn(DeparturePeriod.OnTime)[0].id;
            DepartureData hers = _schedule.DepartureOn(State.Seed, day);
            if (!State.Route.CanShareTrain(CharacterIds.Heroine)) return fallback;
            HintKind kind = PhoneLog.HintFor(State.Seed, day, State.Relationships.StageOf(CharacterIds.Heroine), hers != null, W.Route);
            if (hers == null) return fallback;
            if (kind == HintKind.Train) return hers.id;
            if (kind == HintKind.Period) return _timetable.DeparturesIn(hers.period)[0].id;
            return fallback;
        }

        void TryEvent(string slot, string location, CommuteDayPlan plan, List<string> events)
        {
            var context = new EventContext
            {
                Seed = State.Seed,
                Day = plan.Day,
                SlotId = slot,
                LocationId = location,
                Privacy = LocationPrivacy.Public,
                Period = plan.Period,
                CharacterPresent = true,
            };
            EventDefinition chosen = State.Events.Select(context, e => AutoEvents.Contains(e.id) && (e.id != E8 || State.Story.MissingFor("exchange_contacts").Length == 0));
            if (chosen == null) return;
            events.Add(chosen.id.Split('_')[0]);
            EventSession session = State.BeginEvent(chosen, plan.Day);
            switch (chosen.id)
            {
                case E10: Meet(session, StoryCatalog.Platform); break;
                case E4: Meet(session, StoryCatalog.Overtime); break;
                case E1: DroppedBadge(session); break;
                case E8: ExchangeContacts(session); break;
                case E11: Invite(session, plan); break;
            }
            session.End();
        }

        // ---- 事件（照 .yarn 的寫法）----

        /// <summary>E10 月台巧遇、E4 加班巧遇：認得臉 → 打招呼；點頭之交 → 聊開來；之後 → 選話題（第八批）＋聊幾句。</summary>
        void Meet(EventSession s, string place)
        {
            if (s.Stage == RelationshipStage.Recognized)
            {
                if (!s.CanAsk("greet")) return;
                if (s.Ask("greet").IsAccepted) s.Relate(2, 1, 0, "打了招呼");
                else s.RespectLastRefusal();
                return;
            }
            if (s.Stage == RelationshipStage.Acquaintance)
            {
                if (!s.CanAsk("talk")) return;
                if (s.Ask("talk").IsAccepted)
                {
                    s.Relate(3, 2, 0, "第一次聊開");
                    DialogueFirstTalk(s.Day);
                }
                else s.RespectLastRefusal();
                return;
            }
            // 第八批（early）：聊天的開場（Daily_Followup 的那一行）：說起前幾天看到的事、問她要不要你帶的東西
            W.EarlyMeet?.Invoke(this, s);
            TopicMenu(s, place, string.Empty);
            s.Relate(2, 1, 0, "聊了幾句");
        }

        /// <summary>E1 掉落的員工證：撿起來還她（+3 2 0），認得臉時可以順便打招呼。</summary>
        void DroppedBadge(EventSession s)
        {
            s.Relate(3, 2, 0, "撿到員工證還給她");
            DialogueBadge(s.Day);
            if (s.CanAsk("greet"))
            {
                ConsentResolution r = s.Ask("greet");
                if (!r.IsAccepted) s.RespectLastRefusal();
            }
            s.SetFlag("e1_badge_returned");
        }

        /// <summary>E8 交換聯絡方式：她心情好時由她提出（答應），其他時候由你問；被拒絕就好好接受。</summary>
        void ExchangeContacts(EventSession s)
        {
            if (s.Mood == Mood.Happy)
            {
                ConsentOffer offer = s.Offer("exchange_contacts");
                if (offer != null)
                {
                    if (s.Answer(offer, true).IsAccepted) Exchanged(s);
                    return;
                }
            }
            if (s.CanAsk("exchange_contacts"))
            {
                if (s.Ask("exchange_contacts").IsAccepted) Exchanged(s);
                else s.RespectLastRefusal();
            }
            else s.Relate(1, 1, 0, "在車上聊了幾句");
        }

        void Exchanged(EventSession s)
        {
            s.Relate(2, 2, 0, "交換了聯絡方式");
            s.SetFlag("contacts_exchanged");
            DialogueContacts(s.Day);
        }

        /// <summary>E11 下班後的邀約：朋友 → 第一次約會（只有咖啡廳）；曖昧以上 → 再約一次（可以選去處）。她心情好時由她提出。</summary>
        void Invite(EventSession s, CommuteDayPlan plan)
        {
            string request = s.Stage == RelationshipStage.Friends ? "first_date" : "go_out";
            bool accepted;
            if (s.Mood == Mood.Happy && s.Offer(request) is ConsentOffer offer) accepted = s.Answer(offer, true).IsAccepted;
            else if (s.CanAsk(request))
            {
                accepted = s.Ask(request).IsAccepted;
                if (!accepted) s.RespectLastRefusal();
            }
            else
            {
                s.Relate(1, 1, 0, "在車上聊了幾句");
                return;
            }
            if (!accepted) return;
            var options = new List<string>();
            var wanted = new List<string>();
            foreach (var spot in DateSpots)
                if (s.CanChooseDestination(spot.venue) && Array.IndexOf(spot.open, plan.Period) >= 0)
                {
                    wanted.Add(spot.venue);
                    if (spot.venue == "cafe" || Story.CanAfford(Story.VenueCost(spot.venue))) options.Add(spot.venue);
                }
            NoteVenueShortfall(wanted, options, plan.Day);
            if (options.Count > 1)
            {
                string venue = Player.ChooseVenue(this, options);
                if (venue != "cafe") s.ChooseDestination(venue);
            }
            s.Relate(InviteRelate.f, InviteRelate.a, InviteRelate.t, "約好下車後一起去");
        }

        // ---- 第八批 W4-A（World.Daily）：照 CommuteLoop.Daily 和 Dialogue/Daily/Daily.yarn 的寫法 ----

        static readonly EventDefinition DailyDrinkEvent = new EventDefinition { id = "E24_daily_drink", minimumStage = RelationshipStage.Acquaintance };
        static readonly EventDefinition DailyBadDayEvent = new EventDefinition { id = "E26_daily_bad_day", minimumStage = RelationshipStage.Acquaintance };
        static readonly EventDefinition DailyUmbrellaEvent = new EventDefinition { id = "E29_daily_umbrella", minimumStage = RelationshipStage.Chatting };

        /// <summary>第八批 W4-A：觀察了幾次、知道了幾件（日常）、請她喝了幾罐、她睡著幾次、今天很糟幾次、誤點時聊了幾次、共撐一把傘幾次。</summary>
        public int DailyObserved;
        public int DailyLearnedByObserving;
        public int DailyDrinks;
        public int DailyBadDays;
        public int DailyDelayChats;
        public int DailyUmbrellas;

        /// <summary>看著她一會兒（一天一次）：還不知道的那件事就知道了（Observe）；已經知道的只是今天又看到。</summary>
        void Observe(HabitInfo habit, int day, List<string> events)
        {
            DailyObserved++;
            if (Story.Learn(habit.FactId, day, LearnWays.Observe).IsNew)
            {
                DailyLearnedByObserving++;
                events.Add("觀察");
            }
        }

        /// <summary>她今天很糟（月台；這一天沒有月台巧遇）：機器人選第一個——安靜地陪她（信任 +1）；朋友以上她自己說一點（project_rejected）。</summary>
        void DailyBadDay(CommuteDayPlan plan, List<string> events)
        {
            DailyBadDays++;
            events.Add("今天很糟");
            EventSession s = State.BeginEvent(DailyBadDayEvent, plan.Day);
            Story.DailyBonus(plan.Day, 0, Story.Rules.quietCompanyTrust, "安靜地陪她（機器人）");
            if (s.Stage >= RelationshipStage.Friends && !Story.Knows("project_rejected")) Story.Learn("project_rejected", plan.Day, LearnWays.Event);
            s.End();
        }

        /// <summary>誤點（第一個選項：一起聊幾句，熟悉度 +1）；會請她喝的機器人，她在月台時買一罐（先問她；知道熱可可就買熱可可＝用上，不知道就買別的、然後知道）。</summary>
        void DailyDelayAndDrink(CommuteDayPlan plan, HabitInfo habit, List<string> events)
        {
            if (DailyLife.DelayMinutes(State.Seed, plan.Day, Story.Rules) > 0)
            {
                DailyDelayChats++;
                events.Add("誤點");
                Story.DailyBonus(plan.Day, Story.Rules.delayChatFamiliarity, 0, "誤點的閒聊（機器人）");
            }
            if (!Player.BuysDrinks || Her.stage < RelationshipStage.Acquaintance || !Story.CanAfford(Story.Rules.drinkPrice)) return;
            if (habit != null && habit.Pose == HabitPose.HoldCan) return;
            EventSession s = State.BeginEvent(DailyDrinkEvent, plan.Day);
            if (!s.CanAsk("offer_drink"))
            {
                s.End();
                return;
            }
            if (s.Ask("offer_drink").IsAccepted && Story.TrySpend(plan.Day, Story.Rules.drinkPrice, "請她喝了一罐（機器人）"))
            {
                DailyDrinks++;
                events.Add("請她喝");
                if (Story.Knows("likes_hot_cocoa")) Story.Use("likes_hot_cocoa", plan.Day);
                else Story.Learn("likes_hot_cocoa", plan.Day, LearnWays.Event);
            }
            else s.RespectLastRefusal();
            s.End();
        }

        /// <summary>下雨（住家站，她沒有和你同行時）：她有傘就由她提、機器人答應；不然機器人問。她答應就一起走到路口（回憶 shared_umbrella、信任 +1）。</summary>
        void Umbrella(CommuteDayPlan plan, List<string> events)
        {
            EventSession s = State.BeginEvent(DailyUmbrellaEvent, plan.Day);
            bool accepted;
            if (DailyLife.SheHasUmbrella(State.Seed, plan.Day))
            {
                ConsentOffer offer = Her.mood == Mood.Stressed ? null : s.Offer("share_umbrella");
                accepted = offer != null && s.Answer(offer, true).IsAccepted;
            }
            else if (s.CanAsk("share_umbrella"))
            {
                accepted = s.Ask("share_umbrella").IsAccepted;
                if (!accepted) s.RespectLastRefusal();
            }
            else accepted = false;
            s.End();
            if (accepted)
            {
                DailyUmbrellas++;
                events.Add("共撐一把傘");
                Story.AddMemory("shared_umbrella", plan.Day);
                Story.DailyBonus(plan.Day, 0, Story.Rules.umbrellaTrust, "共撐一把傘（機器人）");
            }
            State.Company.End();
        }

        /// <summary>車上聊天（第八批）：聊得來以上、今天還沒在車上聊過，走到她旁邊聊一個話題。</summary>
        void TryTrainChat(CommuteDayPlan plan, List<string> events)
        {
            if (State.ActiveEvent != null || State.Relationships.StageOf(CharacterIds.Heroine) < RelationshipStage.Chatting) return;
            if (!Story.Catalog.HasStoryLayer) return;
            foreach (EventFireRecord r in State.Events.History)
                if (r.eventId == TrainChat && r.day == plan.Day) return;
            events.Add("車上聊天");
            EventSession s = State.BeginEvent(_trainChat, plan.Day);
            W.EarlyMeet?.Invoke(this, s); // 第八批（early）：車上聊天的開場
            TopicMenu(s, StoryCatalog.Train, string.Empty);
            if (W.Flow) AskAfterTrainChat(s, plan, events);
            s.End();
        }

        /// <summary>
        /// 第八批第三波：車上聊完話題之後（Flow_TrainChatAsk），朋友以上多出「下車之後一起去坐坐」和「這個星期六有空嗎」。
        /// 今天已經問過的不再出現；被拒絕就好好接受（R10）。
        /// </summary>
        void AskAfterTrainChat(EventSession s, CommuteDayPlan plan, List<string> events)
        {
            if (s.Stage < RelationshipStage.Friends) return;
            string request = s.CanAsk("first_date") ? "first_date" : "go_out";
            if (State.Company.Current == null && !AskedToday(request, plan.Day) && s.CanAsk(request) && Player.AsksTodayOnTrain(this))
            {
                events.Add("約今天");
                if (s.Ask(request).IsAccepted)
                {
                    TrainInvitesAccepted++;
                    ChooseTodayVenue(s, plan);
                    s.Relate(InviteRelate.f, InviteRelate.a, InviteRelate.t, "約好下車後一起去");
                }
                else s.RespectLastRefusal();
            }
            int saturday = StoryState.ComingSaturday(plan.Day);
            if (!Story.HasSaturdayPlan(saturday) && !AskedToday(StoryState.SaturdayRequestId, plan.Day) && s.CanAsk(StoryState.SaturdayRequestId)
                && Player.AsksSaturdayOnTrain(this))
            {
                events.Add("約星期六");
                ConsentResolution r = s.Ask(StoryState.SaturdayRequestId);
                if (!r.IsAccepted)
                {
                    s.RespectLastRefusal();
                    return;
                }
                var options = new List<string>();
                var wanted = new List<string>();
                foreach (VenueInfo v in W.Story.Venues)
                    if (v.Saturday && (Legacy(v.Id) != null || v.Activities.Count > 0))
                    {
                        wanted.Add(v.Id);
                        if (Story.CanAfford(Story.VenueCost(v.Id))) options.Add(v.Id);
                    }
                NoteSaturdayShortfall(wanted, options, plan.Day);
                if (options.Count == 0) return;
                if (Story.PlanSaturday(r, saturday, Player.ChooseSaturdayVenue(this, options), plan.Day)) SaturdaysPlanned++;
            }
        }

        bool AskedToday(string requestId, int day)
        {
            string marker = $"@d{day}#";
            foreach (ConsentResolution r in State.Consent.Log)
                if (r.RequestId == requestId && r.InitiatorId == CharacterIds.Player && r.EventInstanceId.Contains(marker)) return true;
            return false;
        }

        /// <summary>她答應今天下車後一起去：照去處表（舊的五個在這個時段開著的、新的下班後開的；錢夠的）選。</summary>
        void ChooseTodayVenue(EventSession s, CommuteDayPlan plan)
        {
            var options = new List<string>();
            var wanted = new List<string>();
            foreach (VenueInfo v in W.Story.Venues)
            {
                var legacy = Legacy(v.Id);
                bool open = legacy != null ? Array.IndexOf(legacy.Value.open, plan.Period) >= 0 : v.AfterWork && v.Activities.Count > 0;
                if (!open || !s.CanChooseDestination(v.Id)) continue;
                wanted.Add(v.Id);
                if (v.Id != "cafe" && !Story.CanAfford(Story.VenueCost(v.Id))) continue;
                options.Add(v.Id);
            }
            options.Remove("cafe");
            options.Insert(0, "cafe");
            wanted.Remove("cafe");
            wanted.Insert(0, "cafe");
            NoteVenueShortfall(wanted, options, plan.Day);
            if (options.Count > 1)
            {
                string venue = Player.ChooseVenue(this, options);
                if (venue != "cafe") s.ChooseDestination(venue);
            }
        }

        /// <summary>話題的選單（TopicMenu.yarn）：她提起以前的事（有的話）→ 選一個話題（或只是隨便聊聊）→ 約會時可以再一輪。</summary>
        void TopicMenu(EventSession s, string place, string venue)
        {
            TopicEncounter e = Story.OpenEncounter(place, venue, s.Day);
            Story.Callback(e);
            Round(s, e);
            if (Story.HasAnotherRound(e)) Round(s, e);
        }

        void Round(EventSession s, TopicEncounter e) => Round(s.Day, e);

        void Round(int day, TopicEncounter e)
        {
            IReadOnlyList<TopicInfo> offer = Story.RoundOffer(e);
            int choice = offer.Count == 0 ? 0 : Player.ChooseTopic(this, offer);
            Story.Pick(e, choice);
            if (e.PickedTopic.Length > 0)
            {
                TopicsChosen++;
                Story.Learn(Story.Catalog.Topic(e.PickedTopic).FactId, day, LearnWays.Topic); // 話題的節點最後的 <<learn>>
            }
            else SmallTalks++;
        }

        /// <summary>
        /// 約會（現有的五個去處）：到了 → 開始一次約會（付錢、選這個地方算用上）→ 你坐下，事件開始：做那個去處的那件事、選話題、
        /// relate（約會的事件，第八批好感是 0）→ 咖啡廳的第四次以後她會提議當一日店長 → 離開時評分。
        /// </summary>
        string Date(string venue, CommuteDayPlan plan, List<string> events)
        {
            if (W.Flow) return FlowDate(venue, plan.Day, events);
            string gift = Player.GiftFor(this, venue);
            if (gift != null && Story.Buy(gift, plan.Day)) { }
            else gift = null;
            Story.BeginDate(venue, plan.Day);
            var definition = State.Events.Events.First(e => e.locationIds.Contains(venue));
            events.Add(definition.id.Split('_')[0]);
            EventSession s = State.BeginEvent(definition, plan.Day);
            string activity = DateSpots.First(d => d.venue == venue).activity;
            Story.DoActivity(activity);
            if (gift != null)
            {
                GiftResult given = Story.GiveGift(gift, plan.Day);
                if (given.Outcome == GiftOutcome.Accepted) GiftsGiven++;
            }
            TopicMenu(s, StoryCatalog.Date, venue);
            bool barOffer = false;
            if (venue == "cafe")
            {
                if (!s.HasFlag("date_1")) s.SetFlag("date_1");
                else if (!s.HasFlag("date_2")) s.SetFlag("date_2");
                else if (!s.HasFlag("date_3")) s.SetFlag("date_3");
                else barOffer = true;
            }
            s.Relate(DateRelate.f, DateRelate.a, DateRelate.t, "約會");
            s.End();
            if (barOffer)
            {
                events.Add("E14");
                EventSession bar = State.BeginEvent(State.Events.Events.First(e => e.id == "E14_bar_shift"), plan.Day);
                if (Player.MakesCoffee)
                {
                    Story.DoActivity("barista_for_her");
                    bar.Relate(BarShiftRelate.f, BarShiftRelate.a, BarShiftRelate.t, "當了一日店長");
                    bar.SetFlag("bar_unlocked");
                }
                bar.End();
            }
            DateScore score = Story.FinishDate();
            DatesHad++;
            DatesAt[venue] = DatesAt.TryGetValue(venue, out int n) ? n + 1 : 1;
            Tiers[score.Tier]++;
            return "約會 " + score.Describe() + (score.NewMemories.Count > 0 ? $" +回憶 {score.NewMemories.Count}" : "") + (score.Revealed.Count > 0 ? $" 揭曉 {string.Join("、", score.Revealed)}" : "");
        }

        /// <summary>
        /// 第八批第三波的約會（World.Flow）：舊的去處照舊坐下開始那個去處的約會事件（話題的選單、relate、一日店長），新的去處沒有坐下的事件；
        /// 之後照機器人的選擇在活動點做事（一次約會最多兩件，StoryRules.maxActivitiesPerDate），整次約會合計最多兩個話題（同一個「相遇」）。
        /// 禮物在第一件事之後拿給她（遊戲裡是活動之後、或道別時）。離開時評分。
        /// </summary>
        string FlowDate(string venue, int day, List<string> events)
        {
            string gift = Player.GiftFor(this, venue);
            if (gift != null && Story.Buy(gift, day)) { }
            else gift = null;
            DateSession began = Story.BeginDate(venue, day);
            if (began.SheTreated) NoteShortfall(day, "她請客：" + venue);
            TopicEncounter encounter = Story.OpenEncounter(StoryCatalog.Date, venue, day);
            Story.Callback(encounter);
            VenueInfo info = W.Story.Venue(venue);
            var legacy = Legacy(venue);
            bool barOffer = false;
            if (legacy != null)
            {
                var definition = State.Events.Events.First(e => e.locationIds.Contains(venue));
                events.Add(definition.id.Split('_')[0]);
                EventSession s = State.BeginEvent(definition, day);
                Story.DoActivity(legacy.Value.activity);
                DialogueActivity(venue, legacy.Value.activity, day);
                GiveDuringDate(ref gift, day);
                Round(s.Day, encounter);
                if (Story.HasAnotherRound(encounter)) Round(s.Day, encounter);
                DialogueLegacyDate(venue, day);
                if (venue == "cafe")
                {
                    if (!s.HasFlag("date_1")) s.SetFlag("date_1");
                    else if (!s.HasFlag("date_2")) s.SetFlag("date_2");
                    else if (!s.HasFlag("date_3")) s.SetFlag("date_3");
                    else barOffer = true;
                }
                s.Relate(DateRelate.f, DateRelate.a, DateRelate.t, "約會");
                s.End();
                if (barOffer)
                {
                    events.Add("E14");
                    EventSession bar = State.BeginEvent(State.Events.Events.First(e => e.id == "E14_bar_shift"), day);
                    if (Player.MakesCoffee)
                    {
                        Story.DoActivity("barista_for_her");
                        DialogueActivity(venue, "barista_for_her", day);
                        bar.Relate(BarShiftRelate.f, BarShiftRelate.a, BarShiftRelate.t, "當了一日店長");
                        bar.SetFlag("bar_unlocked");
                        DialogueBarShift(day);
                    }
                    bar.End();
                }
            }
            if (info != null)
            {
                int slots = Story.Rules.maxActivitiesPerDate - Story.CurrentDate.Activities.Count;
                var available = new List<ActivityInfo>();
                foreach (ActivityInfo a in info.Activities)
                    if (!Story.CurrentDate.Did(a.Id) && a.Id != "barista_for_her" && (legacy == null || a.Id != legacy.Value.activity)) available.Add(a);
                if (slots > 0 && available.Count > 0)
                    foreach (string id in Player.ChooseActivities(this, info, available, slots))
                    {
                        if (Story.CurrentDate.Activities.Count >= Story.Rules.maxActivitiesPerDate) break;
                        if (!Story.DoActivity(id))
                        {
                            NoteShortfall(day, "活動：" + id);
                            continue;
                        }
                        ExtraActivities++;
                        events.Add("活動 " + id);
                        DialogueActivity(venue, id, day);
                        GiveDuringDate(ref gift, day);
                        if (encounter.RoundsDone < encounter.Limit) Round(day, encounter);
                    }
            }
            GiveDuringDate(ref gift, day);
            DialogueCalendarAtDate(venue, day, events);
            DialoguePhoto(venue, day, legacy != null, events);
            DateScore score = Story.FinishDate();
            DatesHad++;
            DatesAt[venue] = DatesAt.TryGetValue(venue, out int n) ? n + 1 : 1;
            Tiers[score.Tier]++;
            return "約會 " + score.Describe() + (score.NewMemories.Count > 0 ? $" +回憶 {score.NewMemories.Count}" : "") + (score.Revealed.Count > 0 ? $" 揭曉 {string.Join("、", score.Revealed)}" : "");
        }

        void GiveDuringDate(ref string gift, int day)
        {
            if (gift == null) return;
            GiftResult given = Story.GiveGift(gift, day);
            if (given.Outcome == GiftOutcome.Accepted) GiftsGiven++;
            gift = null;
        }

        /// <summary>
        /// 第八批第三波：星期六（World.Flow、有「她的事」的資料）。約好了、她也能來 → 和她出門（Core 的 BeginSaturdayOuting）→ 約會 → 送她到路口；
        /// 沒有約 → 去咖啡廳打工（選單的第一個；不會煮的機器人按鈴收工）。星期六沒有上班的收入、不更新戒心和結局（和遊戲一樣）。
        /// </summary>
        void PlaySaturday(int day)
        {
            Day = day;
            SaturdaysPlayed++;
            var events = new List<string>();
            State.Relationships.SetMood(CharacterIds.Heroine, DailyMood.Roll(State.Seed, day, CharacterIds.Heroine));
            State.Company.End();
            string note;
            if (Story.HasSaturdayPlan(day) && State.Route.CanShareTrain(CharacterIds.Heroine) && Story.BeginSaturdayOuting(State.Company, day) is CompanionPlan plan)
            {
                SaturdayOutings++;
                events.Add("出門 " + plan.DestinationId);
                note = FlowDate(plan.DestinationId, day, events);
                FarewellOn(day, events);
                CompanionPlan after = State.Company.Current;
                if (after != null && after.DestinationId == "his_room") VisitOn(day, events);
            }
            else
            {
                if (Story.HasSaturdayPlan(day)) Story.ClearSaturdayPlan(); // 她在躲你、結局之後：約取消（不扣分）
                (int cups, int great) = Player.Shift(this);
                if (cups <= 0)
                {
                    note = "在家休息"; // 不會煮的機器人：去了也只能按鈴收工，等於在家休息（不算打工）
                }
                else
                {
                    int pay = Story.EarnShift(day, cups, great);
                    MoneyEarned += pay;
                    ShiftEarned += pay;
                    SaturdayShifts++;
                    note = $"打工 {cups} 杯（很好 {great}）+{pay}";
                }
            }
            State.Company.End();
            MoneySpent += Story.SpentOn(day);
            RelationshipState r = Her;
            for (int st = 1; st <= (int)r.stage; st++)
                if (StageDay[st] < 0) StageDay[st] = day;
            string line = $"第 {day + 1} 天（第 {day / 7 + 1} 週星期六）｜{(events.Count == 0 ? "-" : string.Join(" ", events))}" +
                $"｜{StageName(r.stage)} 熟 {r.familiarity} 好 {r.affection}（禮物 {r.giftAffection}） 信 {r.trust}" +
                $"｜事 {Story.KnownCount}（深 {Story.KnownDeepCount}） 回憶 {Story.MemoryCount}（難忘 {Story.CountMemories(MemoryKind.Unforgettable)}） 錢 {Story.Money}｜{note}";
            DayLines.Add(line);
            _log.AppendLine(line);
            DialogueEndOfDay(day);
        }

        void FarewellOn(int day, List<string> events) => FarewellCore(day, events);

        void VisitOn(int day, List<string> events)
        {
            W.NightsBeforeVisit?.Invoke(this, day, events);
            EventDefinition definition = State.Events.Events.First(e => e.id == E13);
            events.Add("E13");
            EventSession s = State.BeginEvent(definition, day);
            DialogueVisit(day);
            s.Relate(VisitRelate.f, VisitRelate.a, VisitRelate.t, "她來家裡坐了一下");
            s.SetFlag("visited");
            s.End();
            State.Company.End();
        }

        /// <summary>E9 送她到路口：曖昧 → 能開口就告白（不能的話照機器人的做法問要不要來你家或道別）；戀人 → 她心情好時邀你，否則你問來你家。</summary>
        void Farewell(CommuteDayPlan plan, List<string> events) => FarewellCore(plan.Day, events);

        void FarewellCore(int day, List<string> events)
        {
            EventDefinition definition = State.Events.Events.First(e => e.id == E9);
            events.Add("E9");
            EventSession s = State.BeginEvent(definition, day);
            s.Relate(FarewellRelate.f, FarewellRelate.a, FarewellRelate.t, "送她到路口");
            if (s.Stage == RelationshipStage.Dating)
            {
                if (s.CanAsk("confess"))
                {
                    ConsentResolution r = s.Ask("confess");
                    if (r.IsAccepted)
                    {
                        s.Relate(ConfessRelate.f, ConfessRelate.a, ConfessRelate.t, "告白，她答應了");
                        s.SetFlag("confessed");
                        DialogueConfessed(day);
                    }
                    else s.RespectLastRefusal();
                }
                else if (Player.AsksComeOverBeforeConfessing && s.CanAsk("come_over"))
                {
                    if (!s.Ask("come_over").IsAccepted) s.RespectLastRefusal();
                }
            }
            else if (s.Stage == RelationshipStage.Lovers)
            {
                if (s.Mood == Mood.Happy && s.Offer("come_over") is ConsentOffer offer) s.Answer(offer, true);
                else if (s.CanAsk("come_over") && !s.Ask("come_over").IsAccepted) s.RespectLastRefusal();
            }
            s.End();
        }

        void Visit(CommuteDayPlan plan, List<string> events)
        {
            W.NightsBeforeVisit?.Invoke(this, plan.Day, events);
            EventDefinition definition = State.Events.Events.First(e => e.id == E13);
            events.Add("E13");
            EventSession s = State.BeginEvent(definition, plan.Day);
            DialogueVisit(plan.Day);
            s.Relate(VisitRelate.f, VisitRelate.a, VisitRelate.t, "她來家裡坐了一下");
            s.SetFlag("visited");
            s.End();
            State.Company.End();
        }

        public static string StageName(RelationshipStage stage)
        {
            switch (stage)
            {
                case RelationshipStage.Recognized: return "認得臉";
                case RelationshipStage.Acquaintance: return "點頭之交";
                case RelationshipStage.Chatting: return "聊得來";
                case RelationshipStage.Friends: return "朋友";
                case RelationshipStage.Dating: return "曖昧";
                default: return "戀人";
            }
        }

        // ---- 結果 ----

        /// <summary>成為戀人是第幾週（從 1 算；沒有是 0）。</summary>
        public int LoversWeek => StageDay[5] < 0 ? 0 : StageDay[5] / 7 + 1;

        public string Summary()
        {
            RelationshipState r = Her;
            var sb = new StringBuilder();
            string[] names = { "", "點頭之交", "聊得來", "朋友", "曖昧", "戀人" };
            for (int st = 1; st <= 5; st++)
                sb.AppendLine($"{names[st]}：{(StageDay[st] < 0 ? "沒走到" : $"第 {StageDay[st] + 1} 天（第 {StageDay[st] / 7 + 1} 週）")}");
            sb.AppendLine($"結局：{Ending}（玩了 {CommuteDaysPlayed} 個通勤日）");
            var gates = new List<string>();
            for (int i = 0; i < ConfessGateDay.Length; i++)
                gates.Add($"{ConfessGateNames[i]} {(ConfessGateDay[i] < 0 ? "沒到" : $"第 {ConfessGateDay[i] / 7 + 1} 週")}");
            sb.AppendLine("告白的條件第一次到：" + string.Join("、", gates));
            sb.AppendLine($"最後：{StageName(r.stage)} 熟 {r.familiarity} 好 {r.affection}（禮物 {r.giftAffection}） 信 {r.trust} 戒 {r.wariness}");
            sb.AppendLine($"知道的事 {Story.KnownCount}（深 {Story.KnownDeepCount}）、選了話題 {TopicsChosen} 次、隨便聊聊 {SmallTalks} 次、話題聊完：{(TopicsExhaustedDay < 0 ? "沒有" : $"第 {TopicsExhaustedDay + 1} 天")}");
            sb.AppendLine($"約會 {DatesHad} 次、去過 {Story.VenuesVisited} 個去處（{string.Join("、", DatesAt.Select(kv => kv.Key + " " + kv.Value))}）、" +
                $"普通 {Tiers[DateTier.Ordinary]}／開心 {Tiers[DateTier.Happy]}／難忘 {Tiers[DateTier.Unforgettable]}");
            sb.AppendLine($"回憶 {Story.MemoryCount} 筆（難忘 {Story.CountMemories(MemoryKind.Unforgettable)}）：{string.Join("、", Story.Memories.Select(m => m.id))}");
            sb.AppendLine($"禮物 {GiftsGiven} 份；收入 {MoneyEarned}、錢包 {Story.Money}");
            if (W.Flow)
                sb.AppendLine($"第八批第三波：車上主動約今天（答應）{TrainInvitesAccepted} 次、約好星期六 {SaturdaysPlanned} 次；星期六 {SaturdaysPlayed} 個：出門 {SaturdayOutings}、" +
                    $"打工 {SaturdayShifts}（賺 {ShiftEarned}）、在家 {SaturdaysPlayed - SaturdayOutings - SaturdayShifts}；第二件以後的事 {ExtraActivities} 件");
            if (W.Dialogue) sb.AppendLine(DialogueSummary());
            string missing = Story.MissingFor("confess");
            if (r.stage < RelationshipStage.Lovers)
                sb.AppendLine($"還缺：交換聯絡方式 {Describe(Story.MissingFor("exchange_contacts"))}；告白 {Describe(missing)}");
            return sb.ToString();
        }

        string Describe(string missing)
        {
            switch (missing)
            {
                case StoryState.MissingFacts: return $"知道的事不夠（{Story.KnownCount} 件，深的 {Story.KnownDeepCount} 件）";
                case StoryState.MissingMemories: return $"回憶不夠（{Story.MemoryCount} 筆，難忘 {Story.CountMemories(MemoryKind.Unforgettable)} 筆）";
                case StoryState.MissingAffection: return $"好感不夠（{Her.affection}）";
                case StoryState.MissingTrust: return $"信任不夠（{Her.trust}）";
                default: return "不缺";
            }
        }
    }

    /// <summary>
    /// 【自動測試】只會避開陷阱、乾等的機器人（現在那個有禮貌的，和 PlayMode 的 M5RouteBotTests 一樣）：每個選單都選第一個——
    /// 話題的選單第一個是系統擺的話題（所以它會聊）；邀約都答應、去處永遠是第一個（咖啡廳）、不會走到她旁邊找她聊、不買禮物、
    /// 一日店長不煮（按鈴收工）。不會「為她安排」。
    /// smallTalkOnly：連話題都不選（永遠「只是隨便聊聊」），看完全不了解她的玩家會停在哪裡。
    /// </summary>
    public sealed class PoliteBot : RouteSim.Bot
    {
        readonly bool _smallTalkOnly;

        public PoliteBot(bool smallTalkOnly = false)
        {
            _smallTalkOnly = smallTalkOnly;
        }

        public override string Name => _smallTalkOnly ? "有禮貌的機器人（只會隨便聊聊）" : "有禮貌、只會乾等的機器人";
        public override int ChooseTopic(RouteSim sim, IReadOnlyList<TopicInfo> offer) => _smallTalkOnly || offer.Count == 0 ? 0 : 1;
        public override string ChooseVenue(RouteSim sim, IReadOnlyList<string> options) => options[0];
    }

    /// <summary>
    /// 【自動測試】用心的機器人：會選話題（先挑深的、再挑還沒知道的類別）、車上會找她聊、照她的喜好挑去處（知道她喜歡的、沒去過的優先，不連著去同一個地方）、
    /// 會用上知道的事（選對地方、送對禮物）、存錢（貴的地方只在付得起時去）、一日店長會真的煮。
    /// </summary>
    public sealed class AttentiveBot : RouteSim.Bot
    {
        public override string Name => "用心的機器人";
        public override bool TalksOnTrain => true;
        public override bool MakesCoffee => true;
        public override bool AsksComeOverBeforeConfessing => false;

        public override int ChooseTopic(RouteSim sim, IReadOnlyList<TopicInfo> offer)
        {
            int best = 1, bestScore = int.MinValue;
            for (int i = 0; i < offer.Count; i++)
            {
                FactInfo fact = sim.Story.Catalog.Fact(offer[i].FactId);
                int score = (fact?.Depth ?? 1) * 10 - sim.Story.KnownIn(fact?.Category ?? FactCategory.Daily);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i + 1;
                }
            }
            return best;
        }

        public override string ChooseVenue(RouteSim sim, IReadOnlyList<string> options)
        {
            string best = options[0];
            int bestScore = int.MinValue;
            foreach (string venue in options)
            {
                int score = Expected(sim, venue);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = venue;
                }
            }
            return best;
        }

        /// <summary>玩家心裡估的分數：只用知道的事（不知道的當 0）、有沒有去過、最近是不是剛去過。</summary>
        static int Expected(RouteSim sim, string venue)
        {
            int score = sim.Story.Visited(venue) ? 0 : 3;
            VenueInfo info = sim.Story.Catalog.Venue(venue);
            if (info != null)
                foreach (FitEntry fit in info.Fit)
                    if (sim.Story.Knows(fit.FactId)) score += fit.Score;
            foreach (DateRecord d in sim.Story.Dates)
                if (d.venue == venue && sim.Day - d.day < 7) score -= 3;
            return score;
        }

        // ---- 第八批第三波（World.Flow）----

        /// <summary>車上聊完會約她今天：距離上一次約會至少隔一天（用心，但不是每天拉著她走）。</summary>
        public override bool AsksTodayOnTrain(RouteSim sim)
        {
            foreach (DateRecord d in sim.Story.Dates)
                if (sim.Day - d.day < 2) return false;
            return true;
        }

        /// <summary>曖昧以上才約星期六（朋友的時候她會說還太早：用心的人不會一直問）。</summary>
        public override bool AsksSaturdayOnTrain(RouteSim sim) => sim.State.Relationships.StageOf(CharacterIds.Heroine) >= RelationshipStage.Dating;

        /// <summary>星期六：沒去過的、遠的（只有星期六去得了的）優先，再看她喜歡的（只用知道的事）。</summary>
        public override string ChooseSaturdayVenue(RouteSim sim, IReadOnlyList<string> options)
        {
            string best = options[0];
            int bestScore = int.MinValue;
            foreach (string venue in options)
            {
                VenueInfo info = sim.Story.Catalog.Venue(venue);
                int score = Expected(sim, venue) + (info != null && !info.AfterWork ? 2 : 0);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = venue;
                }
            }
            return best;
        }

        /// <summary>活動點：只用知道的事估她喜不喜歡，喜歡的先做；不知道的也做（做了才知道）。</summary>
        public override List<string> ChooseActivities(RouteSim sim, VenueInfo venue, IReadOnlyList<ActivityInfo> available, int slots)
        {
            return available.OrderByDescending(a => a.Fit.Where(f => sim.Story.Knows(f.FactId)).Sum(f => f.Score))
                .ThenBy(a => a.Cost).Take(slots).Select(a => a.Id).ToList();
        }

        public override string GiftFor(RouteSim sim, string venue)
        {
            StoryState story = sim.Story;
            foreach (GiftRecord g in story.Gifts)
                if (g.accepted && sim.Day - g.day < story.Rules.giftCooldownDays) return null;
            RelationshipStage stage = sim.State.Relationships.StageOf(CharacterIds.Heroine);
            ItemInfo best = null;
            int bestValue = 0;
            foreach (ItemInfo item in story.Catalog.Items)
            {
                if (item.MinStage > stage || item.Shop != "department_store" || item.Price > story.Money - 6000) continue;
                bool given = story.Gifts.Any(g => g.item == item.Id && g.accepted);
                if (given) continue;
                int known = 0;
                foreach (FitEntry fit in item.Fit)
                    if (story.Knows(fit.FactId)) known += fit.Score;
                if (!string.IsNullOrEmpty(item.WishFact) && story.Knows(item.WishFact)) known += 3;
                if (known > bestValue)
                {
                    bestValue = known;
                    best = item;
                }
            }
            return bestValue >= 2 ? best?.Id : null;
        }
    }

    /// <summary>
    /// 【自動測試】只花錢的機器人：每個去處都帶她去（輪流，最少去的先）、每次約會都買一樣她收得下的最貴的禮物，但從來不選話題。
    /// topicsUntilFriends：交換聯絡方式以前也照樣選話題（看「就算約得到會，光花錢也走不到戀人」時用）。
    /// </summary>
    public sealed class SpenderBot : RouteSim.Bot
    {
        readonly bool _topicsUntilFriends;

        public SpenderBot(bool topicsUntilFriends = false)
        {
            _topicsUntilFriends = topicsUntilFriends;
        }

        public override string Name => _topicsUntilFriends ? "只花錢的機器人（交換聯絡方式以前會選話題）" : "只花錢的機器人";
        public override bool MakesCoffee => true;
        public override bool AsksComeOverBeforeConfessing => false;

        public override int ChooseTopic(RouteSim sim, IReadOnlyList<TopicInfo> offer)
        {
            if (_topicsUntilFriends && sim.State.Relationships.StageOf(CharacterIds.Heroine) < RelationshipStage.Friends) return 1;
            return 0;
        }

        public override string ChooseVenue(RouteSim sim, IReadOnlyList<string> options)
        {
            return options.OrderBy(v => sim.DatesAt.TryGetValue(v, out int n) ? n : 0).ThenBy(v => sim.Story.VenueCost(v) * -1).First();
        }

        public override bool AsksTodayOnTrain(RouteSim sim) => true;
        public override bool AsksSaturdayOnTrain(RouteSim sim) => sim.State.Relationships.StageOf(CharacterIds.Heroine) >= RelationshipStage.Dating;
        public override string ChooseSaturdayVenue(RouteSim sim, IReadOnlyList<string> options) => ChooseVenue(sim, options);
        public override List<string> ChooseActivities(RouteSim sim, VenueInfo venue, IReadOnlyList<ActivityInfo> available, int slots) =>
            available.OrderByDescending(a => a.Cost).Take(slots).Select(a => a.Id).ToList();

        public override string GiftFor(RouteSim sim, string venue)
        {
            RelationshipStage stage = sim.State.Relationships.StageOf(CharacterIds.Heroine);
            ItemInfo best = null;
            foreach (ItemInfo item in sim.Story.Catalog.Items)
            {
                if (item.MinStage > stage || item.Shop != "department_store" || item.Price > sim.Story.Money - sim.Story.VenueCost(venue)) continue;
                if (best == null || item.Price > best.Price) best = item;
            }
            return best?.Id;
        }
    }
}
