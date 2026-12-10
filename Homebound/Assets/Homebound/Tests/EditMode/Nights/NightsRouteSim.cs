using System.Collections.Generic;
using System.Linq;
using Homebound.Core;
using Homebound.Runtime.Commute;
using Homebound.Tests.EditMode.StoryLayer;

namespace Homebound.Tests.EditMode.Nights
{
    /// <summary>
    /// 【自動測試】兩個夜晚的事件（E5 末班車睡過頭、E6 電梯受困）接進機器人玩家的模擬（<see cref="RouteSim"/>）：
    /// RouteSim 只多了三個可以不設的掛勾（<see cref="RouteSim.World.NightsTrain"/>、<see cref="RouteSim.World.NightsRide"/>、
    /// <see cref="RouteSim.World.NightsBeforeVisit"/>），事件本身照遊戲的做法寫在這裡（對話改了，這裡也要跟著改）：
    /// <list type="bullet">
    /// <item>E5：曖昧以上、搭末班車、她在、她很累、今天還沒有別的同行、還沒在機廠醒來過 → 這一趟就是 E5（遊戲裡：你走過去，或電車離開第二站之後自己開始；
    /// 條件都符合的第一次就發生）。她提出、機器人答應（選單的第一個）→ 機廠的那一段（每個選單選第一個）→ 這一晚的道別（能告白就告白）。
    /// 這一趟不再有別的事件、不會在車上聊天、她不會自己睡著。</item>
    /// <item>E6：她答應來你家（E13 之前）、不是第一次來、還沒困過 → 一半的機會（和遊戲同一個固定亂數：存檔種子＋天數＋位置名稱＋事件 id）→
    /// 受困的那一段（每個選單選第一個：好好陪了她的路）。</item>
    /// </list>
    /// 數字（relate）和 .yarn 對照：<see cref="StuckRelate"/>（E6_Rescue）、<see cref="DepotRelate"/>（E5_Rescue），NightsLinesTests 會比對。
    /// </summary>
    public sealed class NightsRouteSim
    {
        public const string E5 = "E5_last_train";
        public const string E5Depot = "E5_depot_night";
        public const string E6 = "E6_stuck_elevator";
        public const string E9 = "E9_farewell";
        public const string DepotFlag = "nights_depot_night";
        public const string StuckFlag = "nights_stuck_elevator";
        public const string LeanRequest = "lean_on_shoulder";
        /// <summary>E6_Rescue 好好陪了她的那條路的 relate（熟悉度、好感、信任）。</summary>
        public static readonly (int f, int a, int t) StuckRelate = (2, 2, 3);
        /// <summary>E5_Rescue 的 relate。</summary>
        public static readonly (int f, int a, int t) DepotRelate = (2, 2, 3);
        /// <summary>和遊戲同一個位置名稱（NightsSpec.ElevatorSlotId）：一半的機會照這個擲。</summary>
        public const string ElevatorSlotId = "apartment_elevator";

        /// <summary>E5 發生在第幾天（沒有是 -1）、E6 發生在第幾天。</summary>
        public int E5Day = -1;
        public int E6Day = -1;
        /// <summary>符合 E5 條件、卻因為今天已經有別的同行而沒發生的天數（看調整用）。</summary>
        public int E5SkippedForCompany;
        /// <summary>她傳了「今天搭末班車」的那幾天（調整：曖昧之後她累、搭末班車的那一天手機會說）。</summary>
        public int MorningHints;
        /// <summary>E5 發生之前，「E5 的日子」（曖昧以上、她累、她搭末班車）有幾天——不管機器人那天搭哪一班。</summary>
        public int Opportunities;
        /// <summary>調整的開關：曖昧之後，她累、要搭末班車的那一天，早上傳一句（機器人照訊息搭）。遊戲裡是 CommuteLoop.Nights 的 ReceiveNightsHint。</summary>
        public bool LastTrainHint;
        /// <summary>調整的開關：曖昧之後，她累、本來是加班的日子，加班拖到末班車（遊戲裡是 NightsAdjustPlan、NightsSpec.TiredOvertimeRunsLate）。</summary>
        public bool StaysLate;

        static readonly EventDefinition DepotDefinition = new EventDefinition
        {
            id = E5Depot,
            characterId = CharacterIds.Heroine,
            locationIds = { "depot_car" },
            requiredPrivacy = PrivacyRequirement.PrivateOnly,
            requiresCharacterPresent = true,
            minimumStage = RelationshipStage.Dating,
            oncePerSave = true,
        };

        /// <summary>把掛勾接到這個世界（一個 RouteSim 用一個）。</summary>
        public RouteSim.World Install(RouteSim.World world)
        {
            world.NightsTrain = ChooseTrain;
            world.NightsSchedule = Schedule;
            world.NightsRide = Ride;
            world.NightsBeforeVisit = BeforeVisit;
            return world;
        }

        // ---- 選班次（調整用：她累、搭末班車的那一天傳訊息；累的日子加班拖到末班車）----

        Timetable _timetable;
        CommuteSchedule _schedule;

        /// <summary>和遊戲的 CommuteLoop.NightsLastTrainToday 一樣：曖昧以上、她累、還沒在機廠醒來過、她會搭末班車（班表本來就是，或加班拖到末班車）。</summary>
        bool LastTrainDay(RouteSim sim, int day, out DepartureData last, out bool stayedLate)
        {
            last = null;
            stayedLate = false;
            GameState s = sim.State;
            if (E5Day >= 0 || Done(s)) return false;
            if (s.Relationships.StageOf(CharacterIds.Heroine) < RelationshipStage.Dating || !s.Route.CanShareTrain(CharacterIds.Heroine)) return false;
            if (DailyMood.Roll(s.Seed, day, CharacterIds.Heroine) != Mood.Tired) return false;
            _timetable = _timetable ?? new Timetable(sim.W.Timetable);
            _schedule = _schedule ?? new CommuteSchedule(sim.W.HeroineSchedule, _timetable);
            DepartureData hers = _schedule.DepartureOn(s.Seed, day);
            if (hers == null) return false;
            if (hers.period == DeparturePeriod.LastTrain)
            {
                last = hers;
                return true;
            }
            if (!StaysLate || hers.period != DeparturePeriod.Overtime) return false;
            last = NightsSpec.LastTrainOf(_timetable);
            stayedLate = last != null;
            return stayedLate;
        }

        string ChooseTrain(RouteSim sim, int day, string chosen)
        {
            if (!LastTrainDay(sim, day, out DepartureData last, out _)) return chosen;
            Opportunities++;
            if (!LastTrainHint) return chosen;
            MorningHints++;
            return last.id;
        }

        CommuteSchedule Schedule(RouteSim sim, int day) =>
            LastTrainDay(sim, day, out DepartureData last, out bool stayedLate) && stayedLate ? NightsSpec.ScheduleFor(day, last, _timetable) : null;

        static bool Done(GameState s) => s.Relationships.HasFlag(CharacterIds.Heroine, DepotFlag) || s.Story.HasMemory("depot_night");

        // ---- E5 末班車睡過頭 ----

        bool Ride(RouteSim sim, CommuteDayPlan plan, List<string> events)
        {
            GameState s = sim.State;
            if (E5Day >= 0 || plan.Period != DeparturePeriod.LastTrain || Done(s)) return false;
            RelationshipState her = s.Relationships.Get(CharacterIds.Heroine);
            if (her.stage < RelationshipStage.Dating || her.mood != Mood.Tired) return false;
            if (s.Company.Current != null && s.Company.Current.Day == plan.Day)
            {
                E5SkippedForCompany++;
                return false;
            }
            EventDefinition definition = s.Events.Events.FirstOrDefault(e => e.id == E5);
            if (definition == null) return false;
            var context = new EventContext
            {
                Seed = s.Seed, Day = plan.Day, SlotId = "nights", LocationId = "train_car", Privacy = LocationPrivacy.Public,
                Period = plan.Period, CharacterPresent = true,
            };
            if (s.Events.WhyNotEligible(definition, context) != null) return false;

            // 她提出，機器人答應（選單的第一個）
            EventSession offer = s.BeginEvent(definition, plan.Day);
            ConsentOffer o = offer.Offer(LeanRequest);
            bool accepted = o != null && offer.Answer(o, true).IsAccepted;
            offer.End();
            if (!accepted) return false;
            events.Add("E5");
            E5Day = plan.Day;
            int day = plan.Day;
            StoryState story = sim.Story;

            // 機廠（每個選單選第一個）：窗外亮著燈的窗、星期五的布丁、話題一輪（車上的）、知道為什麼數站的話「記得」、回憶
            EventSession depot = s.BeginEvent(DepotDefinition, day);
            depot.SetFlag(DepotFlag);
            Remember(story, "likes_lit_windows", day);
            if (GameClock.WeekdayOf(day) == Weekday.Friday) Remember(story, "friday_pudding", day);
            TopicRound(sim, StoryCatalog.Train, day);
            if (story.Knows("counts_stations") && story.Knows("why_she_counts")) story.Use("why_she_counts", day);
            story.AddMemory("depot_night", day);
            depot.Relate(DepotRelate.f, DepotRelate.a, DepotRelate.t, "末班車睡過頭，在機廠一起等了一個小時（機器人）");
            depot.End();

            // 這一晚的道別（E9_DepotNight）：知道第一個冬天的熱可可就「記得」；能告白就告白（第一個選項）；不問要不要來你家
            EventSession farewell = s.BeginEvent(s.Events.Events.First(e => e.id == E9), day);
            if (story.Knows("cocoa_first_winter")) story.Use("cocoa_first_winter", day);
            if (farewell.CanAsk("confess"))
            {
                ConsentResolution r = farewell.Ask("confess");
                if (r.IsAccepted)
                {
                    farewell.Relate(RouteSim.ConfessRelate.f, RouteSim.ConfessRelate.a, RouteSim.ConfessRelate.t, "告白，她答應了（機廠的那一晚）");
                    farewell.SetFlag("confessed");
                }
                else farewell.RespectLastRefusal();
            }
            farewell.End();
            s.Company.End();
            return true;
        }

        /// <summary>知道就用上（「記得」的選項是第一個），不知道就在這裡知道（她自己說）。</summary>
        static void Remember(StoryState story, string fact, int day)
        {
            if (story.Knows(fact)) story.Use(fact, day);
            else story.Learn(fact, day, LearnWays.Event);
        }

        /// <summary>話題的一輪（TopicRound：還有額度、有可以聊的話題時才擺；機器人照自己的選法）。</summary>
        static void TopicRound(RouteSim sim, string place, int day)
        {
            StoryState story = sim.Story;
            TopicEncounter encounter = story.OpenEncounter(place, string.Empty, day);
            IReadOnlyList<TopicInfo> offer = story.RoundOffer(encounter);
            if (offer.Count == 0) return;
            int choice = sim.Player.ChooseTopic(sim, offer);
            story.Pick(encounter, choice);
            if (encounter.PickedTopic.Length > 0)
            {
                sim.TopicsChosen++;
                story.Learn(story.Catalog.Topic(encounter.PickedTopic).FactId, day, LearnWays.Topic);
            }
            else sim.SmallTalks++;
        }

        // ---- E6 電梯受困 ----

        void BeforeVisit(RouteSim sim, int day, List<string> events)
        {
            GameState s = sim.State;
            StoryState story = sim.Story;
            if (E6Day >= 0 || E5Day == day) return;
            if (!s.Relationships.HasFlag(CharacterIds.Heroine, "visited") && !story.HasMemory("she_visited")) return;
            if (s.Relationships.HasFlag(CharacterIds.Heroine, StuckFlag) || story.HasMemory("stuck_elevator")) return;
            var context = new EventContext
            {
                Seed = s.Seed, Day = day, SlotId = ElevatorSlotId, LocationId = "apartment_elevator_stuck", Privacy = LocationPrivacy.Private,
                Period = DeparturePeriod.OnTime, CharacterPresent = true,
            };
            EventDefinition definition = s.Events.Select(context, e => e.id == E6);
            if (definition == null) return;
            events.Add("E6");
            E6Day = day;
            EventSession e = s.BeginEvent(definition, day);
            e.SetFlag(StuckFlag);
            // 每個選單選第一個：知道她怕小空間就「記得」（燈一暗就開口），不知道就聽她說
            Remember(story, "afraid_of_small_spaces", day);
            TopicRound(sim, StoryCatalog.Date, day);
            // 她為了分心說的那件事（曖昧以上；好好陪了她的路才說）
            if (!story.Knows("waits_for_your_train")) story.Learn("waits_for_your_train", day, LearnWays.Event);
            if (story.Knows("never_a_bother")) story.Use("never_a_bother", day);
            story.AddMemory("stuck_elevator", day);
            e.Relate(StuckRelate.f, StuckRelate.a, StuckRelate.t, "困在電梯裡的四十分鐘，你一直陪她說話（機器人）");
            e.End();
        }
    }
}
