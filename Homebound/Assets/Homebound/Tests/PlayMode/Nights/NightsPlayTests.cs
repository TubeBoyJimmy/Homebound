using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Photo;
using Homebound.Runtime.Save;
using Object = UnityEngine.Object;

namespace Homebound.Tests.PlayMode.Nights
{
    /// <summary>
    /// 第八批 W4-B（nights）：兩個夜晚的事件在真的 Boot 場景、真的通勤流程裡走一遍，加上一套很小的假「她的事」（<see cref="Fixture"/>，用到的事用真的 id）。
    /// <list type="bullet">
    /// <item>E6 電梯受困：她答應來你家 → 電梯 → 受困 → 知道／不知道／一路敷衍三條路走到底 → 回憶（只有好好陪了她的路）→ 回到正常的電梯 → 你的住處、E13 照常；
    /// 第一次來不發生、自動事件關著不發生、發生過不再發生；訊號的順序和內容。</item>
    /// <item>E5 末班車睡過頭：條件符合 → 她提出 → 婉拒（什麼都沒發生、沒有扣分、照常到站）→ 另一晚答應 → 睡著（閘門關著、同意紀錄沒有多任何一筆）→
    /// 機廠 → 知道／不知道兩條路 → 回憶 → 走回家、這一晚的道別 → 回家、隔天照常；你走過去（按 E）、電車離開第二站之後自己開始；訊號。</item>
    /// <item>這兩個地點按拍照鍵不會進拍照模式；事件中途不存檔、一天結束的存檔讀回來照常；沒有她的事的資料時照樣發生。</item>
    /// </list>
    /// 每一段實際出現的台詞、選項記到 Homebound/Logs/nights-*.md（讀本照這些排）。她是膠囊：坐著的樣子、表情要在主專案驗（verify-with-heroine.md）。
    /// 自動事件關著（月台巧遇、邀約不會亂入），由測試自己開始；電梯受困的一半機會用除錯面板的 Ctrl+F6（只跳過機率）。
    /// </summary>
    public class NightsPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string Tag = "【自動測試】";
        const string AskGoOut = "今天下車之後，要不要再一起去哪裡坐坐？";
        const string WhereCafe = "站前那家咖啡廳。";
        const string AskComeOver = "我家就在前面。要不要上來喝杯茶再回去？";
        const string LeanYes = "……嗯。靠吧。";
        const string LeanNo = "我怕我也會睡著。我們都撐著，好嗎？";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        bool HeroinePresent => CharacterActor.Find(Heroine) != null;
        readonly List<LocationVisit> _visits = new List<LocationVisit>();
        readonly List<ConsentResolution> _consents = new List<ConsentResolution>();
        string _savePath;

        /// <summary>【自動測試】兩個事件用到的事（真的 id）、回憶（真的 id）、一個約會／車上都聊得起來的話題、隨便聊聊。</summary>
        public static StoryCatalog Fixture()
        {
            FactData Fact(string id, string category, int depth, int stage, params string[] learn) => new FactData
            {
                id = id, category = category, depth = depth, minStage = stage, note = Tag + id, learn = new List<string>(learn),
            };
            MemoryData Memory(string id) => new MemoryData { id = id, kind = "Event", venue = "", title = Tag + id, text = Tag + id, callbackNode = "" };
            var data = new StoryContentData
            {
                facts = new FactsFile
                {
                    version = 1,
                    facts =
                    {
                        Fact("afraid_of_small_spaces", "Dislike", 1, 3, "topic", "event"),
                        Fact("sensitive_to_cold", "Dislike", 1, 2, "topic", "event"),
                        Fact("waits_for_your_train", "AboutYou", 2, 4, "topic", "event"),
                        Fact("never_a_bother", "Past", 3, 4, "topic"),
                        Fact("likes_lit_windows", "Like", 1, 2, "topic", "event"),
                        Fact("friday_pudding", "Daily", 1, 2, "topic", "event"),
                        Fact("counts_stations", "Daily", 1, 1, "topic"),
                        Fact("why_she_counts", "Past", 3, 4, "topic"),
                        Fact("cocoa_first_winter", "Past", 2, 3, "topic"),
                        Fact("likes_hot_cocoa", "Like", 1, 1, "topic"),
                        Fact("fixture_works_planning", "Daily", 1, 1, "topic"),
                    },
                },
                topics = new TopicsFile
                {
                    version = 1,
                    topics =
                    {
                        new TopicData { id = "ask_work", prompt = Tag + "你在做什麼工作？", fact = "fixture_works_planning", minStage = 1, where = { "train", "date" }, node = "Fixture_Topic_ask_work" },
                    },
                },
                smallTalk = new SmallTalkFile { version = 1, lines = { new SmallTalkData { id = "weather", minStage = 1, where = { "train", "date" }, node = "Fixture_SmallTalk_weather" } } },
                memories = new MemoriesFile { version = 1, memories = { Memory("stuck_elevator"), Memory("depot_night"), Memory("she_visited"), Memory("confession") } },
            };
            return new StoryCatalog(data);
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】nights_" + Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = Fixture();
            yield return LoadBoot();
        }

        IEnumerator LoadBoot()
        {
            _visits.Clear();
            _consents.Clear();
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            State.Signals.LocationEntered += _visits.Add;
            State.Signals.ConsentResolved += _consents.Add;
        }

        [TearDown]
        public void TearDown()
        {
            if (Root != null && State != null)
            {
                State.Signals.LocationEntered -= _visits.Add;
                State.Signals.ConsentResolved -= _consents.Add;
            }
            if (File.Exists(_savePath)) File.Delete(_savePath);
            HeroineTryOn.Forget(); // 截圖用的替身（沒有換過時什麼都不做）
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = StoryCatalog.Empty;
        }

        // =====================================================================
        // E6 電梯受困
        // =====================================================================

        /// <summary>知道她怕小小的地方：燈一暗，「記得」的選項（先開口、手機的燈）→ 對講機 → 陪她數 → 外套 → 話題（今天的額度約會用掉了）→ 她問你 → 十分鐘的事 → 回憶 → 救援 → 正常的電梯 → 你的住處、E13。</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator E6_Known_LightsOut_YouSpeakFirst_Memory_ThenBackToTheElevator_AndHisRoom()
        {
            SetHer(RelationshipStage.Lovers, 40, 40, 30);
            State.Relationships.SetFlag(Heroine, "visited");
            State.Story.Learn("afraid_of_small_spaces", 0, LearnWays.Topic);
            State.Story.Learn("sensitive_to_cold", 0, LearnWays.Topic);
            State.Story.Learn("never_a_bother", 0, LearnWays.Topic);
            var t = new Transcript("E6：知道她怕小小的地方");
            yield return ComeOverToTheElevator(t);
            int day = Loop.Today;
            int minuteBefore = AbsoluteMinute();
            int affection = Her.affection;
            Loop.DebugArmStuckElevator();
            int visitsBefore = _visits.Count;
            Loop.SkipPhase(); // 按 5 樓
            yield return WaitUntil(() => Loop.Nights != null && Loop.Nights.Stuck == CommuteLoop.StuckStep.StuckEvent, "電梯走到一半停住，受困的那一段開始了");
            Assert.AreEqual(CommuteLoop.StuckElevatorId, Root.Location.Id, "換到受困的電梯");
            Assert.AreEqual(E6StuckElevator.EventId, State.ActiveEvent.EventId);
            Assert.IsTrue(HeroinePresent, "她在電梯裡");
            LocationVisit stuck = _visits[visitsBefore];
            Assert.AreEqual(CommuteLoop.StuckElevatorId, stuck.LocationId);
            Assert.AreEqual(LocationPrivacy.Private, stuck.Privacy, "受困的電梯是 Private");
            CollectionAssert.AreEquivalent(new[] { CharacterIds.Player, Heroine }, stuck.Participants, "兩個人在場");
            Assert.Less(FlatDistance(Root.Rig.Body.position, Root.Location.transform.TransformPoint(ApartmentElevatorSpec.StartSpot)), 0.05f, "你的位置照搬");
            Assert.Greater(FlatDistance(Root.Rig.Body.position, CharacterActor.Find(Heroine).transform.position), 0.9f, "兩個人不貼在一起（R13）");
            int consentsBefore = State.Consent.Log.Count;

            yield return PlayUntil(() => Loop.Phase == CommutePhase.Room && State.ActiveEvent != null && State.ActiveEvent.EventId == E13Visit.EventId, t,
                "（先開口）沒事，只是停住了。我在這裡。", "那我陪你數。……十三。", "（把外套脫下來，遞給她）披著吧。這裡很涼。", "地板很冰。");
            Assert.AreEqual(consentsBefore, State.Consent.Log.Count, "受困的那一段沒有任何同意請求");
            Assert.IsTrue(t.Saw("我還什麼都沒說耶"), "她不用解釋，你就知道了：\n" + t);
            Assert.IsTrue(t.Saw("維修人員大約四十分鐘後到"), "對講機交代一句");
            Assert.AreEqual(1, State.Story.UsesOf("afraid_of_small_spaces"), "「記得」：用上她怕小小的地方");
            Assert.IsTrue(State.Story.Knows("waits_for_your_train"), "她為了分心說的那件事（十分鐘）");
            Assert.IsTrue(State.Story.HasMemory(E6StuckElevator.MemoryId), "好好陪了她：留下回憶");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, E6StuckElevator.DoneFlag));
            Assert.Greater(Her.affection, affection);
            Assert.GreaterOrEqual(AbsoluteMinute() - minuteBefore, NightsSpec.StuckMinutes, "救援是場景切換：時間往後跳四十分鐘");
            Assert.AreEqual(day, State.ActiveEvent.Day, "E13 照常（同一天）");
            // 訊號的順序：受困的電梯（Private）→ 正常的電梯（Public）→ 你的住處（Private），三次都是兩個人
            List<LocationVisit> after = _visits.Skip(visitsBefore).ToList();
            CollectionAssert.AreEqual(new[] { CommuteLoop.StuckElevatorId, CommuteLoop.ElevatorId, CommuteLoop.RoomId }, after.Select(v => v.LocationId), "進入地點的順序");
            CollectionAssert.AreEqual(new[] { LocationPrivacy.Private, LocationPrivacy.Public, LocationPrivacy.Private }, after.Select(v => v.Privacy));
            Assert.IsTrue(after.All(v => v.Participants.Contains(Heroine) && v.Participants.Contains(CharacterIds.Player)), "三次都是兩個人在場");
            yield return PlayUntil(() => !HeroinePresent && State.ActiveEvent == null && !Root.Locations.IsTransitioning, t);
            t.Write("nights-e6-known.md");
        }

        /// <summary>不知道：她說「還好啦」→ 你注意到她在數 → 她自己說出來（learn）→ 手機的燈 → 一起數 → 回憶。</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator E6_Unknown_SheSaysItsFine_YouNoticeHerCounting_SheTellsYou_Memory()
        {
            SetHer(RelationshipStage.Dating, 40, 40, 30);
            State.Relationships.SetFlag(Heroine, "visited");
            var t = new Transcript("E6：不知道她怕小小的地方");
            yield return ComeOverToTheElevator(t);
            Loop.DebugArmStuckElevator();
            Loop.SkipPhase();
            yield return WaitUntil(() => Loop.Nights != null && Loop.Nights.Stuck == CommuteLoop.StuckStep.StuckEvent, "電梯停住了");
            Assert.IsFalse(State.Story.Knows("afraid_of_small_spaces"));
            Assert.IsFalse(File.Exists(_savePath), "受困的時候不存檔（存檔照舊只在一天結束、沒有事件時）");
            yield return PlayUntil(() => Loop.Phase == CommutePhase.Room && State.ActiveEvent != null, t,
                "停電了嗎？", "（把手機的手電筒打開，放在地上）", "那我陪你數。數到他們來。", "靠著牆等吧。一直站著好累。", "小時候怕黑。現在……還是有一點。", "原來，一直是你在等。");
            Assert.IsTrue(t.Saw("還好啦"), "她先說「還好啦」：\n" + t);
            Assert.IsTrue(State.Story.Knows("afraid_of_small_spaces"), "她自己說出來了");
            Assert.AreEqual("event", State.Story.KnownFacts.First(f => f.id == "afraid_of_small_spaces").via);
            Assert.AreEqual(CommuteLoop.RoomId, Root.Location.Id, "救援之後照常到你的住處");
            Assert.IsTrue(State.Story.HasMemory(E6StuckElevator.MemoryId), "好好陪了她：留下回憶");
            yield return PlayUntil(() => !HeroinePresent && State.ActiveEvent == null && !Root.Locations.IsTransitioning, t);
            t.Write("nights-e6-unknown.md");
        }

        /// <summary>一路敷衍（每個有冷淡選項的選單都選最冷淡的）：不留回憶、不扣分——她只是自己撐過去了；救援之後照常到你家。</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator E6_Cold_AllTheColdestOptions_NoMemory_NoPenalty_SheGetsThroughAlone()
        {
            SetHer(RelationshipStage.Dating, 40, 40, 30);
            State.Relationships.SetFlag(Heroine, "visited");
            var t = new Transcript("E6：一路敷衍");
            yield return ComeOverToTheElevator(t);
            Loop.DebugArmStuckElevator();
            Loop.SkipPhase();
            yield return WaitUntil(() => Loop.Nights != null && Loop.Nights.Stuck == CommuteLoop.StuckStep.StuckEvent, "電梯停住了");
            RelationshipState before = Her.Clone();
            yield return PlayUntil(() => Loop.Nights.Stuck == CommuteLoop.StuckStep.Done, t,
                "（按下對講機的按鈕）", "（低頭看手機）", "（自己先往後靠到牆上）", "（聳聳肩）", "沒關係。");
            Assert.IsFalse(State.Story.HasMemory(E6StuckElevator.MemoryId), "一路敷衍：不留回憶");
            Assert.IsTrue(t.Saw("三百二十一"), "她自己數完了：\n" + t);
            Assert.AreEqual(before.trust, Her.trust, "不扣分");
            Assert.AreEqual(before.affection, Her.affection);
            Assert.AreEqual(before.wariness, Her.wariness);
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, E6StuckElevator.DoneFlag), "困過了（整份存檔一次）");
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Room && State.ActiveEvent != null, "照常到你家，E13 開始");
            t.Write("nights-e6-cold.md");
        }

        /// <summary>
        /// 第一次來你家：電梯照常（不卡）；那一晚之後（visited）：自動事件關著不卡（除錯的 Ctrl+F6 才卡）；已經困過就不再卡。
        /// 一半的機會的那一部分在 EditMode（NightsContentTests）。
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator E6_NotOnTheFirstVisit_NotWhenAutoEventsAreOff_NotTwice()
        {
            SetHer(RelationshipStage.Lovers, 40, 40, 30);
            var t = new Transcript("E6：第一次來");
            yield return ComeOverToTheElevator(t);
            Loop.DebugArmStuckElevator();
            StringAssert.Contains("第一次來", Loop.DebugArmStuckElevator(), "第一次來你家：除錯面板也說現在還不行");
            Loop.SkipPhase();
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Room, "第一次來：電梯照常到五樓");
            Assert.AreEqual(CommuteLoop.StuckStep.None, Loop.Nights.Stuck, "沒有卡住");
            Assert.IsFalse(_visits.Any(v => v.LocationId == CommuteLoop.StuckElevatorId), "沒有進受困的電梯");
            yield return PlayUntil(() => !HeroinePresent && State.ActiveEvent == null && !Root.Locations.IsTransitioning, t);
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "visited"), "E13 記下她來過了");
            yield return FinishToSummary();
            Loop.ContinueToNextDay();
            yield return null;

            // 第二次來：自動事件關著、沒有除錯 → 不卡
            yield return ComeOverToTheElevator(t);
            Loop.SkipPhase();
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Room, "自動事件關著：電梯照常到五樓");
            Assert.AreEqual(CommuteLoop.StuckStep.None, Loop.Nights.Stuck);
            yield return PlayUntil(() => !HeroinePresent && State.ActiveEvent == null && !Root.Locations.IsTransitioning, t);
            yield return FinishToSummary();
            Loop.ContinueToNextDay();
            yield return null;

            // 已經困過：除錯面板也不行
            State.Relationships.SetFlag(Heroine, E6StuckElevator.DoneFlag);
            yield return ComeOverToTheElevator(t);
            StringAssert.Contains("已經困過了", Loop.DebugArmStuckElevator(), "困過了：整份存檔只發生一次");
            Loop.SkipPhase();
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Room, "困過了：電梯照常");
            Assert.IsFalse(_visits.Any(v => v.LocationId == CommuteLoop.StuckElevatorId));
        }

        // =====================================================================
        // E5 末班車睡過頭
        // =====================================================================

        /// <summary>
        /// 婉拒：什麼都沒發生、沒有扣分、照常到站；另一晚（星期五）答應 → 睡著（同意紀錄不多任何一筆）→ 機廠（Private、兩個人）→ 知道的那幾件事都「記得」→
        /// 回憶 → 走回家、這一晚的道別 → 回家睡覺 → 隔天照常。
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator E5_Declined_NothingHappens_ThenAnotherNightAccepted_Known_Depot_FarewellTonight_NextDay()
        {
            SetHer(RelationshipStage.Dating, 20, 5, 10);
            foreach (string fact in new[] { "likes_lit_windows", "friday_pudding", "counts_stations", "why_she_counts", "cocoa_first_winter", "likes_hot_cocoa" })
                State.Story.Learn(fact, 0, LearnWays.Topic);

            // 第一晚（不是星期五）：婉拒
            var declined = new Transcript("E5：你婉拒");
            DepartureData first = NextLastTrain(friday: false, fromDay: State.Clock.Day);
            yield return StartHerDay(first, Mood.Tired);
            yield return Board();
            RelationshipState before = Her.Clone();
            StringAssert.Contains("她問能不能靠一下", Loop.DebugStartLastTrainNight());
            Assert.AreEqual(E5LastTrain.EventId, State.ActiveEvent.EventId);
            yield return PlayUntil(() => State.ActiveEvent == null && !Root.Dialogue.IsRunning, declined, LeanNo);
            yield return WaitUntil(() => Loop.Nights.Night != CommuteLoop.LastTrainStep.Offered, "流程看完你的回答（下一幀）");
            Assert.AreEqual(CommuteLoop.LastTrainStep.Declined, Loop.Nights.Night);
            ConsentResolution no = _consents.Last();
            Assert.AreEqual(E5LastTrain.RequestId, no.RequestId);
            Assert.AreEqual(ConsentOutcome.Declined, no.Outcome);
            Assert.AreEqual(Heroine, no.InitiatorId, "提出的是她");
            Assert.IsNull(State.Company.Current, "婉拒：沒有同行");
            Assert.AreEqual(before.trust, Her.trust, "婉拒不扣分");
            Assert.AreEqual(before.affection, Her.affection);
            Assert.AreEqual(before.wariness, Her.wariness);
            StringAssert.Contains("今天她已經問過了", Loop.DebugStartLastTrainNight(), "這一晚不再問");
            yield return RideHomeAndAlight();
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase, "照常到站、下車");
            Assert.IsFalse(_visits.Any(v => v.LocationId == CommuteLoop.DepotCarId));
            declined.Write("nights-e5-declined.md");
            yield return FinishToSummary();
            Loop.ContinueToNextDay();
            yield return null;

            // 另一晚（星期五）：答應
            var t = new Transcript("E5：知道那幾件事（星期五）");
            DepartureData friday = NextLastTrain(friday: true, fromDay: State.Clock.Day);
            yield return StartHerDay(friday, Mood.Tired);
            int day = Loop.Today;
            yield return Board();
            StringAssert.Contains("她問能不能靠一下", Loop.DebugStartLastTrainNight());
            int visitsBefore = _visits.Count;
            yield return PlayUntil(() => State.ActiveEvent == null && !Root.Dialogue.IsRunning, t, LeanYes);
            ConsentResolution yes = _consents.Last();
            Assert.AreEqual(ConsentOutcome.Accepted, yes.Outcome, "你答應了");
            Assert.AreEqual(Heroine, yes.InitiatorId);
            Assert.AreEqual(CharacterIds.Player, yes.ResponderId);
            Assert.AreEqual(CommuteLoop.DepotCarId, State.Company.Current.DestinationId, "她靠著你睡著、一起坐到機廠：同行");

            // 睡著 → 機廠：醒來之前同意閘門關著，紀錄不多任何一筆
            yield return WaitUntil(() => State.ActiveEvent != null && State.ActiveEvent.EventId == E5DepotNight.EventId, "機廠的那一段開始了");
            Assert.AreEqual(CommuteLoop.DepotCarId, Root.Location.Id);
            Assert.AreEqual(ParticipantCondition.Asleep, State.ActiveEvent.CharacterCondition, "她還在睡（R8）");
            Assert.AreEqual(ParticipantCondition.Asleep, State.ActiveEvent.PlayerCondition, "你也還在睡");
            Assert.IsFalse(State.ActiveEvent.CanAsk("greet"), "睡著的時候，同意閘門是關的");
            Assert.AreEqual(Loop.Nights.ConsentsAtSleep, State.Consent.Log.Count, "睡著的那一段沒有任何同意請求");
            LocationVisit depot = _visits[visitsBefore];
            Assert.AreEqual(CommuteLoop.DepotCarId, depot.LocationId);
            Assert.AreEqual(LocationPrivacy.Private, depot.Privacy);
            CollectionAssert.AreEquivalent(new[] { CharacterIds.Player, Heroine }, depot.Participants, "兩個人在場");
            Assert.IsTrue(Root.Router.IsSeated, "醒來的時候你坐著");
            Assert.Greater(FlatDistance(Root.Rig.Body.position, CharacterActor.Find(Heroine).transform.position), 0.75f, "她往旁邊挪了一個位子（R13：不貼在一起）");

            yield return PlayUntil(() => Loop.Phase == CommutePhase.Street && !HeroinePresent && State.ActiveEvent == null && !Root.Locations.IsTransitioning, t,
                "（指著遠處那幾扇亮著的窗）那一家，你猜在吃什麼？", "這是……星期五的那個？", "以前在末班車上，你是一站一站數著撐過去的。",
                "……那台販賣機，今天也亮著。", "快回去睡吧。路上小心。");
            Assert.AreEqual(Loop.Nights.ConsentsAtSleep, Loop.Nights.ConsentsAtWake, "睡著到醒來之間，同意紀錄一筆都沒有多");
            Assert.IsTrue(t.Saw("對不起"), "她醒來第一句是道歉：\n" + t);
            Assert.IsTrue(t.Saw("大約一個小時"), "打電話：大約一個小時後有人來開門");
            Assert.IsTrue(t.Saw("已經是昨天了"), "這一晚的道別：\n" + t);
            foreach (string fact in new[] { "likes_lit_windows", "friday_pudding", "why_she_counts", "cocoa_first_winter" })
                Assert.AreEqual(1, State.Story.UsesOf(fact), $"「記得」：用上 {fact}");
            Assert.IsTrue(State.Story.HasMemory(E5DepotNight.MemoryId), "留下回憶 depot_night");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, E5DepotNight.DoneFlag));
            Assert.AreEqual(day + 1, State.Clock.Day, "已經過了午夜");
            Assert.That(State.Clock.MinuteOfDay, Is.InRange(60, 4 * 60), "救援之後走回家：深夜一兩點");
            LocationVisit junction = _visits.Last(v => v.LocationId == CommuteLoop.StreetId);
            Assert.AreEqual(LocationPrivacy.Public, junction.Privacy);
            Assert.IsTrue(_visits.IndexOf(junction) > _visits.IndexOf(depot), "機廠之後才是走回家的路口");
            CollectionAssert.Contains(junction.Participants, Heroine, "走回來的路口她在");
            t.Write("nights-e5-known.md");

            // 回家睡覺 → 隔天照常（星期五的隔天是星期六）
            yield return FinishToSummary();
            Assert.IsTrue(Loop.LastSaveSucceeded, "一天結束照常存檔");
            Loop.ContinueToNextDay();
            yield return null;
            Assert.That(Loop.Phase, Is.EqualTo(CommutePhase.Saturday).Or.EqualTo(CommutePhase.ChooseDeparture), "隔天照常");
            Assert.IsNull(State.ActiveEvent);
            Assert.IsNull(State.Company.Current, "同行只在那一天（R11）");
        }

        /// <summary>不知道：你走過去找她說話（按 E）就是 E5；她自己說窗的事、布丁的事（learn）。</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator E5_Unknown_YouWalkOverAndTalk_SheTellsYouAboutTheWindowsAndThePudding()
        {
            SetHer(RelationshipStage.Dating, 20, 5, 10);
            var t = new Transcript("E5：不知道那幾件事（星期五）");
            DepartureData friday = NextLastTrain(friday: true, fromDay: State.Clock.Day);
            yield return StartHerDay(friday, Mood.Tired);
            yield return Board();
            Loop.AutoEventsEnabled = true;
            Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
            Assert.AreEqual(E5LastTrain.EventId, State.ActiveEvent.EventId, "今天是 E5 的日子：走過去找她，是 E5");
            Assert.IsTrue(Loop.Nights.Approached);
            yield return PlayUntil(() => Loop.Phase == CommutePhase.Street && !HeroinePresent && State.ActiveEvent == null && !Root.Locations.IsTransitioning, t, LeanYes);
            Assert.IsTrue(State.Story.Knows("likes_lit_windows"), "她自己說了窗的事");
            Assert.IsTrue(State.Story.Knows("friday_pudding"), "她自己說了布丁的事");
            Assert.AreEqual("event", State.Story.KnownFacts.First(f => f.id == "likes_lit_windows").via);
            Assert.AreEqual(0, State.Story.UsesOf("likes_lit_windows"), "不知道：沒有「記得」");
            Assert.IsTrue(State.Story.HasMemory(E5DepotNight.MemoryId));
            Assert.IsTrue(t.Saw("完蛋了"), "醒來看到機廠：\n" + t);
            t.Write("nights-e5-unknown.md");
        }

        /// <summary>
        /// 坐到她旁邊的座位就開始 E5（開場的旁白是「你在她旁邊的位子坐下」）。要她坐著：她是膠囊的副本換上女性乘客模型當替身（沒有那個檔時略過）。
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator E5_YouSitDownBesideHer_SheAsks()
        {
            SetHer(RelationshipStage.Dating, 20, 5, 10);
            DepartureData hers = NextLastTrain(friday: false, fromDay: State.Clock.Day);
            yield return StartHerDay(hers, Mood.Tired);
            yield return UseStandInIfCapsule();
            yield return Board();
            Loop.AutoEventsEnabled = true;
            yield return null;
            CharacterActor her = CharacterActor.Find(Heroine);
            Assert.IsNotNull(her, "她在車上");
            yield return WaitUntil(() => her.Body != null && her.Body.IsSeated, "末班車人很少：她坐著");
            Assert.IsTrue(Loop.Nights.LastTrainDay, "今天是 E5 的日子");
            SeatSpot beside = Root.Location.GetComponentsInChildren<SeatSpot>()
                .Where(s => s != her.Body.Seat && !s.IsOccupied && Vector3.Dot(s.FacingDirection, her.Body.Seat.FacingDirection) > 0.9f)
                .OrderBy(s => FlatDistance(s.SeatCenter, her.Body.Seat.SeatCenter)).FirstOrDefault();
            Assert.IsNotNull(beside, "她旁邊有空位");
            Root.Rig.PlaceAt(beside.StandPosition, Quaternion.LookRotation(beside.FacingDirection, Vector3.up));
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(beside)).Accepted, "坐下");
            yield return WaitUntil(() => State.ActiveEvent != null, "坐下就開始");
            Assert.AreEqual(E5LastTrain.EventId, State.ActiveEvent.EventId);
            Assert.IsTrue(Loop.Nights.Approached);
            var t = new Transcript("E5：坐到她旁邊（你婉拒）");
            yield return PlayUntil(() => State.ActiveEvent == null && !Root.Dialogue.IsRunning, t, LeanNo);
            Assert.IsTrue(t.Saw("你在她旁邊的位子坐下"), "坐下的開場：\n" + t);
            t.Write("nights-e5-sit-beside.md");
        }

        /// <summary>
        /// 自動事件開著：電車離開第二站之後自己開始（條件都符合的第一次就發生）。自動事件關著：一路坐到家都不會。她不累：不會。
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator E5_StartsByItselfAfterTheSecondStation_NotWhenAutoEventsOff_NotWhenSheIsNotTired()
        {
            SetHer(RelationshipStage.Dating, 20, 5, 10);
            // 自動事件關著：坐到家
            DepartureData a = NextLastTrain(friday: false, fromDay: State.Clock.Day);
            yield return StartHerDay(a, Mood.Tired);
            yield return Board();
            yield return RideHomeAndAlight();
            Assert.IsNull(State.Events.History.FirstOrDefault(r => r.eventId == E5LastTrain.EventId), "自動事件關著：不會發生");
            yield return FinishToSummary();
            Loop.ContinueToNextDay();
            yield return null;

            // 她不累：自動事件開著也不會
            DepartureData b = NextLastTrain(friday: false, fromDay: State.Clock.Day);
            yield return StartHerDay(b, Mood.Neutral);
            yield return Board();
            Loop.AutoEventsEnabled = true;
            yield return RideHomeAndAlight();
            Assert.IsNull(State.Events.History.FirstOrDefault(r => r.eventId == E5LastTrain.EventId), "她不累：不會發生");
            yield return FinishToSummary();
            Loop.ContinueToNextDay();
            yield return null;

            // 自動事件開著、她累：離開第二站之後自己開始
            DepartureData c = NextLastTrain(friday: false, fromDay: State.Clock.Day);
            yield return StartHerDay(c, Mood.Tired);
            yield return Board();
            Loop.AutoEventsEnabled = true;
            Loop.AdvanceMinutes(24 * 60);
            Assert.IsNotNull(State.ActiveEvent, "E5 自己開始了：" + Loop.LastMessage);
            Assert.AreEqual(E5LastTrain.EventId, State.ActiveEvent.EventId);
            Assert.GreaterOrEqual(Loop.Station, Loop.Plan.OriginStation + NightsSpec.LastTrainAutoAfterStations, "離開第二站之後");
            Assert.IsFalse(Loop.Nights.Approached, "你沒有走過去：旁白帶你過去");
            var t = new Transcript("E5：自己開始（你婉拒）");
            yield return PlayUntil(() => State.ActiveEvent == null && !Root.Dialogue.IsRunning, t, LeanNo);
            Assert.IsTrue(t.Saw("你走過去"), "沒有走過去的開場：\n" + t);
            yield return RideHomeAndAlight();
        }

        /// <summary>
        /// E5 的安排（調整）：曖昧以上、她累、本來是加班的日子 → 早上傳「加班大概會拖到末班車」，她那一天搭末班車（班表本身不動）；
        /// 自動事件關著時照原本的班表、不傳。那一晚走到她旁邊就是 E5。
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator E5_TiredOvertimeDay_SheTellsYouInTheMorning_AndTakesTheLastTrain()
        {
            SetHer(RelationshipStage.Dating, 20, 5, 10);
            int day = -1;
            DepartureData scheduled = null;
            for (int d = State.Clock.Day + 1; d < State.Clock.Day + 140 && day < 0; d++)
            {
                // 星期二、四（前一天也是平日；星期五的隔天是星期六，測試不走那麼遠）
                Weekday weekday = GameClock.WeekdayOf(d);
                if (weekday != Weekday.Tuesday && weekday != Weekday.Thursday) continue;
                scheduled = Loop.HeroineSchedule.DepartureOn(State.Seed, d);
                if (scheduled != null && scheduled.period == DeparturePeriod.Overtime && DailyMood.Roll(State.Seed, d, Heroine) == Mood.Tired) day = d;
            }
            Assert.GreaterOrEqual(day, 0, "二十週內找不到她累、加班的平日");

            // 前一天（自動事件關著）玩完，隔天早上（自動事件開著）收到訊息
            State.Clock.Set(day - 1, CommuteLoop.NextDayStartMinute);
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(Loop.Timetable.Departures[0].id);
            yield return WaitForSwitch();
            yield return FinishToSummary();
            Loop.AutoEventsEnabled = true;
            Loop.ContinueToNextDay();
            yield return null;
            Assert.AreEqual(day, State.Clock.Day);
            Assert.IsTrue(Loop.IsLastTrainNightDay(day, out bool stayedLate) && stayedLate, "她累、本來加班：加班拖到末班車");
            string message = State.Phone.Messages.LastOrDefault(m => m.day == day && m.from == Heroine)?.text;
            Assert.AreEqual(NightsTexts.MorningHint(day, stayedLate: true), message, "早上傳的那一句（取代平常的訊息）");

            DepartureData last = NightsSpec.LastTrainOf(Loop.Timetable);
            Loop.StartDay(last.id);
            yield return WaitForSwitch();
            Assert.IsTrue(Loop.HeroineOnTrain, "她搭末班車");
            Assert.AreEqual(last.id, Loop.Plan.HeroineDeparture.id);
            Assert.AreEqual(DeparturePeriod.Overtime, Loop.HeroineSchedule.DepartureOn(State.Seed, day).period, "班表本身不動");
            Assert.AreEqual(Mood.Tired, State.Relationships.Get(Heroine).mood, "她今天很累");

            // 自動事件關著：同一天的判斷就不成立（她照原本的班表、不傳）
            Loop.AutoEventsEnabled = false;
            Assert.IsFalse(Loop.IsLastTrainNightDay(day, out _));
            // 加班的那一班：自動事件關著時她搭原本的那一班
            Loop.StartDay(scheduled.id);
            yield return WaitForSwitch();
            Assert.AreEqual(scheduled.id, Loop.Plan.HeroineDeparture.id, "自動事件關著：照原本的班表");
        }

        // =====================================================================
        // 拍照、存檔、沒有資料
        // =====================================================================

        /// <summary>受困的電梯、機廠的車廂是 Private：按拍照鍵不會進拍照模式（拍照只在公共地點的約會）。</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator PhotoMode_IsRefused_InTheStuckElevator_AndTheDepotCar()
        {
            foreach (string id in new[] { CommuteLoop.StuckElevatorId, CommuteLoop.DepotCarId })
            {
                LocationDefinition definition = Root.Content.FindLocation(id);
                Assert.IsNotNull(definition, id);
                Assert.IsTrue(Root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
                yield return WaitForSwitch();
                yield return WaitUntil(() => PhotoMode.Current != null && PhotoMode.Current.WhyNot(out _) != "還沒準備好", "拍照模式準備好了");
                Assert.IsFalse(PhotoMode.Current.TryStart(out string refused), id + "：不能拍");
                Assert.AreEqual(PhotoTexts.PrivatePlace, refused, id + "：Private 地點不能拍照");
                Assert.AreEqual(PhotoMode.ModeState.Idle, PhotoMode.Current.State);
            }
        }

        /// <summary>
        /// 事件中途不存檔（存檔照舊只在一天結束、沒有事件時）；那一天結束的存檔讀回來：隔天照常，那一晚記得（旗標、回憶），不會再發生一次。
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator SaveLoad_NoSaveDuringTheNight_TheDayEndSaveLoadsBack_AndItDoesNotHappenAgain()
        {
            SetHer(RelationshipStage.Dating, 20, 5, 10);
            DepartureData hers = NextLastTrain(friday: false, fromDay: State.Clock.Day);
            yield return StartHerDay(hers, Mood.Tired);
            yield return Board();
            Loop.DebugStartLastTrainNight();
            var t = new Transcript("E5：存檔");
            yield return PlayUntil(() => State.ActiveEvent != null && State.ActiveEvent.EventId == E5DepotNight.EventId, t, LeanYes);
            Assert.IsFalse(File.Exists(_savePath), "事件進行中不存檔");
            yield return PlayUntil(() => Loop.Phase == CommutePhase.Street && !HeroinePresent && State.ActiveEvent == null && !Root.Locations.IsTransitioning, t);
            Assert.IsFalse(File.Exists(_savePath), "一天還沒結束：不存檔");
            yield return FinishToSummary();
            Assert.IsTrue(File.Exists(_savePath), "一天結束：存檔");
            int nextDay = State.Clock.Day;

            SaveData saved = SaveSlot.Read(out _);
            Assert.IsNotNull(saved);
            GameRoot.PendingLoad = saved;
            yield return LoadBoot();
            Loop.Begin();
            yield return null;
            Assert.AreEqual(nextDay, State.Clock.Day, "讀回來：隔天");
            Assert.IsNull(State.ActiveEvent, "沒有卡在任何事件裡");
            Assert.IsNull(State.Company.Current, "同行不存檔（R11）");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, E5DepotNight.DoneFlag), "記得在機廠醒來過");
            Assert.IsTrue(State.Story.HasMemory(E5DepotNight.MemoryId));

            DepartureData again = NextLastTrain(friday: false, fromDay: State.Clock.Day);
            yield return StartHerDay(again, Mood.Tired);
            yield return Board();
            StringAssert.Contains("已經在機廠醒來過了", Loop.DebugStartLastTrainNight(), "整份存檔只發生一次");
        }

        /// <summary>沒有「她的事」的資料：E5 照樣發生（話題的選單、learn、use、memory 安靜），這一晚的道別照樣是這一晚的寫法；旗標記得它發生過。</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator NoStoryData_TheLastTrainNightStillHappens_Quietly()
        {
            StoryContent.Override = StoryCatalog.Empty;
            yield return LoadBoot();
            Assert.IsFalse(State.Story.RequirementsActive);
            SetHer(RelationshipStage.Dating, 20, 5, 10);
            DepartureData hers = NextLastTrain(friday: false, fromDay: State.Clock.Day);
            yield return StartHerDay(hers, Mood.Tired);
            yield return Board();
            StringAssert.Contains("她問能不能靠一下", Loop.DebugStartLastTrainNight());
            var t = new Transcript("E5：沒有資料");
            yield return PlayUntil(() => Loop.Phase == CommutePhase.Street && !HeroinePresent && State.ActiveEvent == null && !Root.Locations.IsTransitioning, t, LeanYes);
            Assert.IsTrue(t.Saw("完蛋了"), "機廠的那一段照樣演完：\n" + t);
            Assert.IsTrue(t.Saw("已經是昨天了"), "這一晚的道別照樣是這一晚的寫法：\n" + t);
            Assert.AreEqual(0, State.Story.MemoryCount, "沒有資料：回憶安靜");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, E5DepotNight.DoneFlag), "旗標記得它發生過（整份存檔一次）");
        }

        /// <summary>沒有「她的事」的資料：E6 照樣發生（knows 都是假的、learn／use／memory 安靜），救援之後照常到你家、E13 開始；旗標記得它發生過。</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator NoStoryData_TheStuckElevatorStillHappens_Quietly()
        {
            StoryContent.Override = StoryCatalog.Empty;
            yield return LoadBoot();
            Assert.IsFalse(State.Story.RequirementsActive);
            SetHer(RelationshipStage.Lovers, 40, 40, 30);
            State.Relationships.SetFlag(Heroine, "visited");
            var t = new Transcript("E6：沒有資料");
            yield return ComeOverToTheElevator(t);
            StringAssert.DoesNotContain("現在還不行", Loop.DebugArmStuckElevator());
            Loop.SkipPhase();
            yield return WaitUntil(() => Loop.Nights != null && Loop.Nights.Stuck == CommuteLoop.StuckStep.StuckEvent, "電梯停住了");
            yield return PlayUntil(() => Loop.Phase == CommutePhase.Room && State.ActiveEvent != null && State.ActiveEvent.EventId == E13Visit.EventId, t);
            Assert.IsTrue(t.Saw("維修人員大約四十分鐘後到"), "受困的那一段照樣演完：\n" + t);
            Assert.IsTrue(t.Saw("還好啦"), "沒有資料：她怕小小的地方這件事是「不知道」的那條路：\n" + t);
            Assert.AreEqual(0, State.Story.MemoryCount, "沒有資料：回憶安靜");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, E6StuckElevator.DoneFlag), "旗標記得它發生過（整份存檔一次）");
        }

        // =====================================================================
        // 截圖（Explicit：全部的測試不會跑，要用完整的測試名稱指定）
        // =====================================================================

        /// <summary>
        /// 【截圖用】電梯受困：燈一暗（只有停電燈）站著的眼睛高度；手機的燈打開之後，站著、坐著（1.2 公尺）的眼睛高度。
        /// 她是膠囊的副本換上女性乘客模型當替身；有她的模型的主專案照她本人拍。圖存到 Homebound/Logs/nights-shots/。
        /// </summary>
        [UnityTest, Explicit("截圖用"), Timeout(300000)]
        public IEnumerator Shots_E6_StuckElevator()
        {
            SetHer(RelationshipStage.Lovers, 40, 40, 30);
            State.Relationships.SetFlag(Heroine, "visited");
            foreach (string fact in new[] { "afraid_of_small_spaces", "sensitive_to_cold", "never_a_bother" })
                State.Story.Learn(fact, 0, LearnWays.Topic);
            var t = new Transcript("截圖：E6");
            yield return ComeOverToTheElevator(t, standIn: true);
            Loop.DebugArmStuckElevator();
            Loop.SkipPhase();
            yield return WaitUntil(() => Loop.Nights != null && Loop.Nights.Stuck == CommuteLoop.StuckStep.StuckEvent, "電梯停住了");
            yield return WaitUntil(() => View.IsShowingLine, "第一句");
            var shots = new Shots();
            yield return shots.WarmUp(Root);
            Vector3 eye = Root.Rig.Camera.transform.position;
            Vector3 face = HerFace();
            shots.Take("e6_1_dark_standing", WithHeight(eye, FirstPersonEye.Standing), face);
            yield return PlayUntil(() => View.IsShowingLine && View.Text.Contains("我還什麼都沒說耶"), t, "（先開口）沒事，只是停住了。我在這裡。");
            Assert.IsNotNull(Root.Location.transform.Find(E6StuckElevator.PhoneLightName), "手機的燈");
            shots.Take("e6_2_phone_light_standing", WithHeight(eye, FirstPersonEye.Standing), face);
            shots.Take("e6_3_phone_light_seated", WithHeight(eye, FirstPersonEye.Seated), face);
            shots.Write("nights-shots-e6.md", $"你和她的距離（水平）{FlatDistance(Root.Rig.Body.position, CharacterActor.Find(Heroine).transform.position):F2} 公尺");
        }

        /// <summary>
        /// 【截圖用】機廠的車廂：醒來之後（她往旁邊挪了一個位子）——你坐著的眼睛高度（1.2 公尺）、站起來的眼睛高度、走道上看兩個人的距離。
        /// </summary>
        [UnityTest, Explicit("截圖用"), Timeout(300000)]
        public IEnumerator Shots_E5_DepotCar()
        {
            SetHer(RelationshipStage.Dating, 20, 5, 10);
            DepartureData friday = NextLastTrain(friday: true, fromDay: State.Clock.Day);
            yield return StartHerDay(friday, Mood.Tired);
            yield return UseStandInIfCapsule();
            yield return Board();
            StringAssert.Contains("她問能不能靠一下", Loop.DebugStartLastTrainNight());
            var t = new Transcript("截圖：E5");
            yield return PlayUntil(() => State.ActiveEvent != null && State.ActiveEvent.EventId == E5DepotNight.EventId, t, LeanYes);
            yield return PlayUntil(() => View.IsShowingLine && View.Text.Contains("我睡著了"), t);
            var shots = new Shots();
            yield return shots.WarmUp(Root);
            CharacterActor her = CharacterActor.Find(Heroine);
            Assert.IsTrue(her.Blink == null || !her.Blink.HoldClosed, "醒來之後她的眼睛不是一直閉著");
            Vector3 face = HerFace();
            Vector3 eye = Root.Rig.Camera.transform.position;
            // 1. 你坐著（眼睛 1.15 公尺；截圖用 1.2）看旁邊隔一個位子的她
            shots.Take("e5_1_seated", WithHeight(eye, FirstPersonEye.Seated), face);
            // 2. 你站起來（站在自己的座位前面）看她
            SeatSpot mine = Root.Router.CurrentSeat as SeatSpot;
            Vector3 standing = mine != null ? mine.StandPosition : Root.Rig.Body.position;
            shots.Take("e5_2_standing", WithHeight(standing, FirstPersonEye.Standing), face);
            // 3. 走道對面（對面長椅前面）站著看她的臉：機廠的光下臉看不看得清楚
            SeatSpot hers = her.Body != null ? her.Body.Seat : null;
            Vector3 across = hers != null ? hers.SeatCenter + hers.FacingDirection.normalized * 1.9f : her.transform.position + her.transform.forward * 1.9f;
            shots.Take("e5_3_across_the_aisle", WithHeight(across, FirstPersonEye.Standing), face);
            shots.Write("nights-shots-e5.md", $"你和她的距離（水平）{FlatDistance(Root.Rig.Body.position, her.transform.position):F2} 公尺；你坐著：{Root.Router.IsSeated}；她坐著：{her.Body != null && her.Body.IsSeated}；" +
                $"她的眼睛一直閉著（HoldClosed）：{her.Blink != null && her.Blink.HoldClosed}（醒來那一句之後應該是 False；畫面上眼睛看起來閉著的話，是視線往下時眼皮跟著垂下，或剛好在眨眼）");
        }

        /// <summary>她是膠囊時換上女性乘客模型當替身（開發者模式「試穿」的那一條路）；沒有那個檔時略過。主專案有她的模型時不換。</summary>
        IEnumerator UseStandInIfCapsule()
        {
            CharacterActor her = CharacterActor.FindIncludingInactive(Heroine);
            if (her != null && !her.IsPlaceholder) yield break;
            string path = Path.Combine(Application.streamingAssetsPath, "Characters/Passengers", StandInModel);
            if (!File.Exists(path)) Assert.Ignore("沒有乘客模型 " + StandInModel + "（不進版本控制）");
            var tryOn = new HeroineTryOn();
            yield return tryOn.Swap(Root, path);
            Assert.IsNotNull(tryOn.LastActor, tryOn.LastMessage);
            Assert.IsFalse(CharacterActor.FindIncludingInactive(Heroine).IsPlaceholder, tryOn.LastMessage);
        }

        const string StandInModel = "HB_F_01_Aoi.vrm";

        static class FirstPersonEye
        {
            /// <summary>站著的眼睛高度（FirstPersonController.StandingEyeHeight）。</summary>
            public const float Standing = 1.5f;
            /// <summary>坐著：遊戲裡是 1.15 公尺；截圖的鏡頭至少 1.2 公尺。</summary>
            public const float Seated = 1.2f;
        }

        static Vector3 WithHeight(Vector3 p, float height) => new Vector3(p.x, height, p.z);

        /// <summary>她的臉（人形模型的頭；膠囊時是 1.45 公尺）。</summary>
        static Vector3 HerFace()
        {
            CharacterActor her = CharacterActor.Find(Heroine);
            Assert.IsNotNull(her, "她在這裡");
            Animator animator = her.Body != null ? her.Body.Animator : null;
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            return head != null ? head.position + Vector3.up * 0.06f : her.transform.position + Vector3.up * 1.45f;
        }

        /// <summary>【截圖用】自己的鏡頭（和遊戲同樣的視角、後製），算到 RenderTexture 存成 PNG；順便量她的臉那一小塊有多亮。</summary>
        sealed class Shots
        {
            const int Width = 1600, Height = 900;
            readonly StringBuilder _notes = new StringBuilder();
            Camera _camera;

            public IEnumerator WarmUp(GameRoot root)
            {
                var go = new GameObject("【自動測試】截圖鏡頭");
                _camera = go.AddComponent<Camera>();
                _camera.enabled = false;
                Camera game = root.Rig.Camera;
                _camera.fieldOfView = game != null ? game.fieldOfView : 60f;
                _camera.nearClipPlane = 0.05f;
                _camera.farClipPlane = 500f;
                Type type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
                if (type != null)
                {
                    Component data = go.GetComponent(type) ?? go.AddComponent(type);
                    type.GetProperty("renderPostProcessing")?.SetValue(data, true);
                }
                for (int i = 0; i < 300; i++)
                {
                    Render(game != null ? game.transform.position : Vector3.up * 1.5f, (game != null ? game.transform.position + game.transform.forward : Vector3.forward), 64, 36);
                    yield return null;
#if UNITY_EDITOR
                    if (i >= 5 && !UnityEditor.ShaderUtil.anythingCompiling) yield break;
#else
                    if (i >= 5) yield break;
#endif
                }
            }

            Texture2D Render(Vector3 eye, Vector3 target, int width, int height)
            {
                _camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
                _camera.aspect = (float)width / height;
                RenderTexture rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                RenderTexture previous = RenderTexture.active;
                try
                {
                    var request = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt };
                    if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(_camera, request)) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(_camera, request);
                    else
                    {
                        _camera.targetTexture = rt;
                        _camera.Render();
                        _camera.targetTexture = null;
                    }
                    RenderTexture.active = rt;
                    var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                    texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    texture.Apply();
                    return texture;
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }

            public void Take(string name, Vector3 eye, Vector3 face)
            {
                Assert.GreaterOrEqual(eye.y, 1.2f - 1e-4f, "鏡頭至少 1.2 公尺");
                // 不往上仰拍人：她的臉比鏡頭高時，鏡頭水平（她的臉在畫面上半）
                Vector3 aim = face.y > eye.y ? new Vector3(face.x, eye.y, face.z) : face;
                Texture2D texture = Render(eye, aim, Width, Height);
                try
                {
                    Vector3 v = _camera.WorldToViewportPoint(face);
                    float faceLuma = -1f, frameLuma = Luma(texture, 0, 0, Width, Height);
                    if (v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f)
                    {
                        int half = Mathf.Max(4, Mathf.RoundToInt(Height * 0.12f / Mathf.Max(0.3f, v.z)) / 2);
                        int cx = Mathf.RoundToInt(v.x * Width), cy = Mathf.RoundToInt((v.y - 0.06f / Mathf.Max(0.3f, v.z)) * Height);
                        faceLuma = Luma(texture, cx - half, cy - half, cx + half, cy + half);
                    }
                    string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "nights-shots");
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG());
                    _notes.AppendLine($"- {name}.png：鏡頭 ({eye.x:F2}, {eye.y:F2}, {eye.z:F2})，{(aim == face ? "看她的臉" : "水平（她的臉比鏡頭高，不往上仰）")}，" +
                        $"離她的臉 {Vector3.Distance(eye, face):F2} 公尺；整張平均亮度 {frameLuma:F1}，臉那一小塊 {faceLuma:F1}（0–255）");
                }
                finally
                {
                    Object.Destroy(texture);
                }
            }

            static float Luma(Texture2D texture, int x0, int y0, int x1, int y1)
            {
                x0 = Mathf.Clamp(x0, 0, texture.width - 1);
                x1 = Mathf.Clamp(x1, x0 + 1, texture.width);
                y0 = Mathf.Clamp(y0, 0, texture.height - 1);
                y1 = Mathf.Clamp(y1, y0 + 1, texture.height);
                Color[] pixels = texture.GetPixels(x0, y0, x1 - x0, y1 - y0);
                double sum = 0;
                foreach (Color c in pixels) sum += 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
                return (float)(sum / pixels.Length * 255.0);
            }

            public void Write(string fileName, string extra)
            {
                if (_camera != null) Object.Destroy(_camera.gameObject);
                string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "nights-shots", fileName);
                File.WriteAllText(path, extra + "\n\n" + _notes, Encoding.UTF8);
            }
        }

        // =====================================================================
        // 工具
        // =====================================================================

        /// <summary>
        /// 她答應來你家之前的整段路（自動事件關著）：搭她那一班 → 車上約她（go_out）→ 咖啡廳 → 坐下、約會 → 離開 → 路口問她要不要來你家（她答應）→
        /// 公寓門口 → 電梯（還沒按樓層）。台詞記到 t（讀本的前情）。
        /// </summary>
        IEnumerator ComeOverToTheElevator(Transcript t, bool standIn = false)
        {
            Assert.IsNotNull(Root.Content.FindLocation(CommuteLoop.CafeId), "內容清單裡要有咖啡廳");
            // 車上約她（E11）有兩天的冷卻：上一次約她之後隔三天以上
            int from = State.Clock.Day;
            foreach (EventFireRecord r in State.Events.History)
                if (r.eventId == E11AfterWorkInvite.EventId) from = Math.Max(from, r.day + 3);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime, from);
            yield return StartHerDay(hers, Mood.Neutral);
            if (standIn) yield return UseStandInIfCapsule();
            yield return Board();
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E11AfterWorkInvite.EventId, out string why), why);
            t.Quiet = true;
            yield return PlayUntil(() => State.ActiveEvent == null && !Root.Dialogue.IsRunning, t, AskGoOut, WhereCafe);
            Assert.AreEqual(CommuteLoop.CafeId, State.Company.Current?.DestinationId, "她答應了：今天一起去咖啡廳");
            yield return RideHomeAndAlight();
            yield return Press("出站");
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase);
            SeatSpot mine = Root.Location.GetComponentsInChildren<SeatSpot>().First(s => s.name == CommuteLoop.CafePlayerSeatName);
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(mine)).Accepted);
            yield return WaitUntil(() => State.ActiveEvent != null, "坐下了：約會的事件開始");
            yield return PlayUntil(() => State.ActiveEvent == null && !Root.Dialogue.IsRunning, t, "今天先不要，下次吧。");
            yield return Press("離開");
            yield return PlayUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning && State.ActiveEvent == null, t, AskComeOver);
            Assert.AreEqual(CommuteLoop.RoomId, State.Company.Current?.DestinationId, "她答應了來你家");
            yield return Press("回家");
            Assert.AreEqual(CommutePhase.Elevator, Loop.Phase);
            Assert.IsTrue(HeroinePresent, "她一起搭電梯");
            t.Quiet = false;
        }

        void SetHer(RelationshipStage stage, int familiarity, int affection, int trust)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = familiarity;
            her.affection = affection;
            her.trust = trust;
            State.Relationships.Restore(states);
        }

        /// <summary>她搭這個時段的平日（不挑星期五：隔天是星期六，有她的事的資料時星期六是可以玩的一天，測試接著走下一天會比較麻煩）。</summary>
        DepartureData NextDaySheRides(DeparturePeriod period, int fromDay)
        {
            for (int day = fromDay; day < fromDay + 42; day++)
            {
                Weekday weekday = GameClock.WeekdayOf(day);
                if (weekday == Weekday.Saturday || weekday == Weekday.Sunday || weekday == Weekday.Friday) continue;
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null || hers.period != period) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail($"六週內找不到她搭{period}的日子");
            return null;
        }

        /// <summary>從 fromDay 起她搭末班車的日子（friday：要不要是星期五），把時鐘設到那天的傍晚。</summary>
        DepartureData NextLastTrain(bool friday, int fromDay)
        {
            for (int day = fromDay; day < fromDay + 140; day++)
            {
                Weekday weekday = GameClock.WeekdayOf(day);
                if (weekday == Weekday.Saturday || weekday == Weekday.Sunday || (weekday == Weekday.Friday) != friday) continue;
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null || hers.period != DeparturePeriod.LastTrain) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail($"二十週內找不到她搭末班車的{(friday ? "星期五" : "平日")}");
            return null;
        }

        /// <summary>搭她那一班（自動事件關著，由測試自己開始事件），設定她今天的心情。</summary>
        IEnumerator StartHerDay(DepartureData hers, Mood mood)
        {
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            State.Relationships.SetMood(Heroine, mood);
        }

        IEnumerator Board()
        {
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.IsTrue(Loop.TrainArrived, "電車進站了");
            yield return Press("上車");
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase);
        }

        IEnumerator RideHomeAndAlight()
        {
            Loop.AdvanceMinutes(24 * 60);
            Assert.IsNull(State.ActiveEvent, "到站之前沒有事件：" + State.ActiveEvent?.InstanceId);
            Assert.IsTrue(Loop.AtStation && Loop.Station == Loop.Plan.HomeStation, "到住家站");
            yield return Press("下車");
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase);
        }

        IEnumerator FinishToSummary()
        {
            for (int step = 0; step < 30 && Loop.Phase != CommutePhase.DaySummary; step++)
            {
                if (State.ActiveEvent != null) yield return PlayUntil(() => State.ActiveEvent == null && !Root.Dialogue.IsRunning, new Transcript("（收尾）"));
                CommutePhase before = Loop.Phase;
                Loop.SkipPhase();
                yield return WaitForSwitch();
                if (before == CommutePhase.Elevator)
                {
                    float deadline = Time.realtimeSinceStartup + 10f;
                    while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
                    yield return WaitForSwitch();
                }
            }
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase, "一天走得完");
        }

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        IEnumerator Press(string label)
        {
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」（{Loop.Phase}）");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exit)).Accepted);
            yield return WaitForSwitch();
        }

        IEnumerator WaitUntil(Func<bool> condition, string what, float seconds = 15f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what + $"（{Loop.Phase}，{Loop.LastMessage}，事件 {State.ActiveEvent?.InstanceId}）");
        }

        /// <summary>
        /// 一直把對話演下去（跨好幾個事件也一樣），直到 done 成立：台詞記到 t；選單照 prefer 的順序找第一個有的，沒有就選第一個（有禮貌的那條路）。
        /// </summary>
        IEnumerator PlayUntil(Func<bool> done, Transcript t, params string[] prefer)
        {
            float deadline = Time.realtimeSinceStartup + 60f;
            string lastEvent = null;
            while (!done())
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"走不下去了（{Loop.Phase}，{Loop.LastMessage}，事件 {State.ActiveEvent?.InstanceId}）：\n{t}");
                EventSession active = State.ActiveEvent;
                if (active != null && active.InstanceId != lastEvent)
                {
                    lastEvent = active.InstanceId;
                    t.Event(active.EventId);
                }
                if (View.IsChoosing)
                {
                    yield return null; // 選項出現的那一幀不能選
                    if (!View.IsChoosing) continue;
                    List<string> options = View.Options.ToList();
                    int pick = 0;
                    foreach (string p in prefer)
                    {
                        int k = options.IndexOf(p);
                        if (k >= 0)
                        {
                            pick = k;
                            break;
                        }
                    }
                    t.Choice(options, pick);
                    Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, pick)).Accepted);
                    yield return null;
                    continue;
                }
                if (View.IsShowingLine)
                {
                    string speaker = View.Speaker, text = View.Text;
                    if (View.Continue()) t.Line(speaker, text);
                    yield return null;
                    continue;
                }
                yield return null;
            }
        }

        int AbsoluteMinute() => State.Clock.Day * 24 * 60 + State.Clock.MinuteOfDay;

        static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>【自動測試】玩家看到的順序：台詞、旁白、選單（選了哪一個）。寫到 Homebound/Logs/ 給讀本用。</summary>
        sealed class Transcript
        {
            readonly StringBuilder _text = new StringBuilder();
            readonly List<string> _lines = new List<string>();
            /// <summary>前情（約她、約會）只記事件的名字，不記台詞。</summary>
            public bool Quiet;

            public Transcript(string title)
            {
                _text.AppendLine("# " + title);
                _text.AppendLine();
            }

            public void Event(string id)
            {
                _text.AppendLine();
                _text.AppendLine($"<!-- 事件 {id} -->");
            }

            public void Line(string speaker, string text)
            {
                _lines.Add(text);
                if (Quiet) return;
                _text.AppendLine(string.IsNullOrEmpty(speaker) ? $"*{text}*  " : $"**{speaker}**：{text}  ");
            }

            public void Choice(IReadOnlyList<string> options, int pick)
            {
                _lines.Add(options[pick]);
                if (Quiet) return;
                _text.AppendLine();
                _text.AppendLine("> 選項：" + string.Join("　", options.Select((o, i) => i == pick ? $"**〔{o}〕**" : $"〔{o}〕")));
                _text.AppendLine();
            }

            public bool Saw(string part) => _lines.Any(l => l.Contains(part));

            public void Write(string fileName)
            {
                string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", fileName);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, _text.ToString(), Encoding.UTF8);
            }

            public override string ToString() => string.Join("／", _lines.Skip(Math.Max(0, _lines.Count - 40)));
        }
    }
}
