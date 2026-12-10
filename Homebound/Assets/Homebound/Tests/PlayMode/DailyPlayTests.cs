using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 第八批 W4-A（日常）：真的 Boot 場景、真的通勤流程，加上一套很小的假「她的事」（<see cref="Fixture"/>，可以觀察的事用真的 id）。
    /// 照種子發生的那些用 <see cref="CommuteLoop.DailyForce"/> 指定（自動事件照舊關著：月台巧遇、掉落的員工證不會亂入）。
    /// 觀察（看兩秒知道、一天一次、太近不算）；請她喝一罐（買對用上、買錯知道、婉拒、一天一次、錢不夠）；她睡著了（不能找她聊天、叫醒她、不叫也沒事）；
    /// 她今天很糟（安靜陪她、問怎麼了）；列車誤點（她在／不在）；回她的訊息、隔天她接一句；下雨共傘走到路口；找她聊天的提示；沒有資料時什麼都不出現。
    /// 她是膠囊：坐著的樣子、拿東西的手、閉上的眼睛要在主專案驗（verify-with-heroine.md）。
    /// </summary>
    public class DailyPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string Tag = "【自動測試】";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _savePath;

        /// <summary>【自動測試】可以觀察的事（真的 id）、她今天很糟時她會說的那件事、車上聊得起來的話題、隨便聊聊、共撐一把傘的回憶。</summary>
        public static StoryCatalog Fixture()
        {
            FactData Fact(string id, string category, int depth, int stage, params string[] learn) => new FactData
            {
                id = id, category = category, depth = depth, minStage = stage, note = Tag + id, learn = new List<string>(learn),
            };
            var data = new StoryContentData
            {
                facts = new FactsFile
                {
                    version = 1,
                    facts =
                    {
                        Fact("likes_hot_cocoa", "Like", 1, 1, "topic", "observe"),
                        Fact("likes_window_seat", "Like", 1, 1, "topic", "observe"),
                        Fact("counts_stations", "Daily", 1, 1, "topic", "observe"),
                        Fact(DailyLife.BookFact, "Daily", 1, 1, "observe"),
                        Fact("sensitive_to_cold", "Dislike", 1, 2, "topic", "observe"),
                        Fact("project_rejected", "Daily", 2, 3, "topic", "event"),
                    },
                },
                topics = new TopicsFile
                {
                    version = 1,
                    topics =
                    {
                        new TopicData { id = "ask_drink", prompt = Tag + "你平常都喝什麼？", fact = "likes_hot_cocoa", minStage = 1, where = { "platform", "train", "date" }, node = "Fixture_Topic_ask_drink" },
                    },
                },
                smallTalk = new SmallTalkFile { version = 1, lines = { new SmallTalkData { id = "weather", minStage = 1, where = { "platform", "train", "date" }, node = "Fixture_SmallTalk_weather" } } },
                memories = new MemoriesFile
                {
                    version = 1,
                    memories = { new MemoryData { id = "shared_umbrella", kind = "Event", venue = "", title = Tag + "共撐一把傘", text = Tag + "雨好大。", callbackNode = "" } },
                },
            };
            return new StoryCatalog(data);
        }

        /// <summary>今天照種子發生的那些全部關掉（測試再打開要的那一個）。</summary>
        static CommuteLoop.DailyForcing Quiet(Mood mood = Mood.Neutral) => new CommuteLoop.DailyForcing
        {
            Habit = string.Empty, Rain = false, Delay = false, Doze = false, BadDay = false, PlainNight = false, SheHasUmbrella = false, Mood = mood,
        };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】daily_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = Fixture();
            yield return LoadBoot();
        }

        static IEnumerator LoadBoot()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = StoryCatalog.Empty;
        }

        // ---- 沒有資料 ----

        [UnityTest]
        public IEnumerator NoStoryData_NothingDailyAppears_EvenWhenForced()
        {
            StoryContent.Override = StoryCatalog.Empty;
            yield return LoadBoot();
            Assert.IsFalse(State.Story.RequirementsActive);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            yield return StartDay(hers, new CommuteLoop.DailyForcing { Habit = "likes_hot_cocoa", Rain = true, Delay = true, BadDay = true, Mood = Mood.Stressed });
            Assert.IsNotNull(Loop.Daily);
            Assert.IsFalse(Loop.Daily.Active, "沒有她的事的資料：日常一律不做");
            Assert.IsNull(Loop.HabitView, "她沒有在做什麼小事");
            Assert.AreEqual(0, Loop.Posters.Count, "月台沒有海報");
            Assert.IsFalse(Loop.TryOfferDrink(out _), "販賣機和以前一樣沒有反應");
            Assert.IsNull(State.ActiveEvent);
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.IsTrue(Loop.TrainArrived, "沒有誤點：照原本的時間進站");
            Assert.AreEqual(hers.departureMinute, Loop.CommuteMinute);
        }

        // ---- 觀察 ----

        [UnityTest]
        public IEnumerator Observe_LookingAtHerForTwoSeconds_LearnsOnce_TooCloseDoesNotCount()
        {
            SetHer(RelationshipStage.Acquaintance, 4, 2);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            CommuteLoop.DailyForcing force = Quiet();
            force.Habit = "likes_hot_cocoa";
            yield return StartDay(hers, force);
            Assert.IsNotNull(Loop.HabitView, "她今天在月台捧著一罐熱可可");
            Assert.IsNotNull(Loop.HabitView.Prop, "手上有那一罐（小道具）");
            CharacterActor her = CharacterActor.Find(Heroine);
            Assert.AreEqual(Loop.HabitView.Prop.transform.parent, her.transform, "罐子在她身上");

            // 太近（R13）：湊到她面前 0.7 公尺盯著看，不算
            yield return LookAtHer(0.7f, 3f);
            Assert.IsFalse(State.Story.Knows("likes_hot_cocoa"), "太近不算（個人空間照舊）");
            Assert.IsFalse(Loop.Daily.Observed);

            // 退到 3 公尺看著她：兩秒多就注意到了
            yield return LookAtHer(3f, 2.4f);
            Assert.IsTrue(State.Story.Knows("likes_hot_cocoa"), "看著她兩秒：知道了那件事");
            Assert.AreEqual("observe", State.Story.KnownFacts.First(f => f.id == "likes_hot_cocoa").via);
            StringAssert.Contains(DailyTexts.HabitLine("likes_hot_cocoa"), Loop.LastMessage, "畫面下方那一句旁白");
            int familiarity = Her.familiarity;

            // 一天一次：再看也不會再知道、不加分；過一下子她注意到你在看（點頭），那件小事結束
            yield return LookAtHer(3f, DailySpec.HabitEndDelay + 1f);
            Assert.AreEqual(1, State.Story.LearnedOn(Loop.Today, LearnWays.Observe), "一天一次");
            Assert.AreEqual(familiarity, Her.familiarity, "看到了就結束：不能一直盯著看刷數值");
            Assert.IsNull(Loop.HabitView, "看到了就結束：她把罐子收起來了");
            Assert.IsTrue(Loop.Daily.Noticed, "她注意到你在看（看回來、點個頭）");
            StringAssert.Contains("點了點頭", DailyTexts.NoticedYou(RelationshipStage.Acquaintance, 0), "點頭之交：她點個頭，不說話");
        }

        [UnityTest]
        public IEnumerator Observe_TrainHabit_TheBook_UnlocksNothingWithoutData_AndCountsOnlyOnce()
        {
            SetHer(RelationshipStage.Acquaintance, 4, 2);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            CommuteLoop.DailyForcing force = Quiet();
            force.Habit = DailyLife.BookFact;
            yield return StartDay(hers, force);
            Assert.IsNull(Loop.HabitView, "書是車上的小事：月台上她沒有在看書");
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Assert.IsNotNull(Loop.HabitView, "車上她在看一本文庫本");
            Assert.IsNotNull(Loop.HabitView.Prop);
            yield return LookAtHer(2.5f, 2.4f);
            Assert.IsTrue(State.Story.Knows(DailyLife.BookFact));
            Assert.AreEqual(Loop.Daily.ObservedFact, DailyLife.BookFact);
        }

        // ---- 請她喝一罐 ----

        [UnityTest]
        public IEnumerator Drink_AskFirst_RememberingCocoaIsUse_PaysOnce_OncePerDay()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            State.Story.Learn("likes_hot_cocoa", 0, LearnWays.Topic);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            yield return StartDay(hers, Quiet());
            int money = State.Story.Money;
            int affection = Her.affection;
            Assert.IsTrue(Loop.TryOfferDrink(out string why), why);
            Assert.AreEqual(DailyEvents.DrinkId, State.ActiveEvent.EventId);
            var seen = new List<string>();
            yield return PlayDialogue(seen, "（走過去問她）要不要喝點什麼？我請你。", "熱可可，對吧？");
            Assert.AreEqual(money - State.Story.Rules.drinkPrice, State.Story.Money, "付了一罐的錢");
            Assert.AreEqual(1, State.Story.UsesOf("likes_hot_cocoa"), "買對了：用上那件事");
            Assert.Greater(Her.affection, affection, "用上：好感照規則加");
            Assert.AreEqual(DailyDrinks.Cocoa, Loop.DrinkToday);
            Assert.IsNotNull(Loop.DrinkProp, "她手上多了一罐");
            Assert.IsTrue(seen.Any(l => l.Contains("你記得")), "她注意到你記得：" + string.Join("／", seen));
            Assert.IsFalse(Loop.TryOfferDrink(out string again), "一天一次");
            Assert.AreEqual(DailyTexts.VendingDoneToday, again);
            Assert.IsTrue(State.Consent.Log.Any(r => r.RequestId == CommuteLoop.OfferDrinkRequestId && r.IsAccepted), "先問過她（同意請求）");
        }

        [UnityTest]
        public IEnumerator Drink_SheDeclinesWhenHappy_YouAcceptIt_WrongDrinkTeaches_NotEnoughMoney()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            yield return StartDay(hers, Quiet(Mood.Happy));
            int trust = Her.trust;
            int money = State.Story.Money;
            Assert.IsTrue(Loop.TryOfferDrink(out string why), why);
            var seen = new List<string>();
            yield return PlayDialogue(seen, "（走過去問她）要不要喝點什麼？我請你。", "好，那下次。");
            Assert.AreEqual(money, State.Story.Money, "她婉拒了：沒有買");
            Assert.AreEqual(trust + ContentRules.TrustBonusForRespectingRefusal, Her.trust, "好好接受拒絕（R10）");
            Assert.IsTrue(seen.Any(l => l.Contains("換我請你")), "心情好的時候她想請你：" + string.Join("／", seen));
            Assert.IsFalse(Loop.TryOfferDrink(out _), "今天問過了：不再問（R7、R10）");

            // 隔天：不知道她喜歡什麼，買了熱茶 → 她照樣道謝，然後你就知道了
            yield return NextDay(hers.period, Quiet(Mood.Tired));
            Assert.IsTrue(Loop.TryOfferDrink(out why), why);
            seen.Clear();
            yield return PlayDialogue(seen, "（走過去問她）要不要喝點什麼？我請你。", "（綠色的那一罐：熱茶）");
            Assert.IsTrue(State.Story.Knows("likes_hot_cocoa"), "買錯了：她說了她喜歡什麼");
            Assert.AreEqual(0, State.Story.UsesOf("likes_hot_cocoa"));
            Assert.AreEqual(DailyDrinks.Tea, Loop.DrinkToday);

            // 再隔天：錢不夠
            yield return NextDay(hers.period, Quiet());
            State.Story.TrySpend(Loop.Today, State.Story.Money - 100, Tag + "把錢花到剩 100 圓");
            Assert.IsFalse(Loop.TryOfferDrink(out string poor));
            StringAssert.Contains("買不起", poor);
            Assert.IsNull(State.ActiveEvent);
        }

        // ---- 她睡著了（R8）----

        [UnityTest]
        public IEnumerator Doze_NoTalkingWhileSheSleeps_GateClosed_WakeHerGentlyForTrust()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            DepartureData hers = NextDaySheRides(DeparturePeriod.Overtime);
            CommuteLoop.DailyForcing force = Quiet(Mood.Tired);
            force.Doze = true;
            yield return StartDay(hers, force);
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Assert.IsFalse(Loop.HeroineDozing, "還沒發車");
            Loop.AdvanceMinutes(1);
            Assert.IsTrue(Loop.HeroineDozing, "發車之後她睡著了（累、坐著的那一班）");
            StringAssert.Contains(DailyTexts.DozeStarts, Loop.LastMessage);
            Assert.IsFalse(Loop.TryStartTrainChat(out string why), "睡著的人不能被問任何事（R8）");
            StringAssert.Contains("她睡著了", why);
            // 保險：她睡著的時候開始的任何事件，同意閘門都是關的（R8）
            Assert.IsTrue(Root.Events.TryStartScripted(DailyDelayEvent.Definition, typeof(DailyDelayEvent), null, out string started), started);
            Assert.AreEqual(ParticipantCondition.Asleep, State.ActiveEvent.CharacterCondition, "睡著的時候開始的事件：她是睡著的");
            Assert.IsFalse(State.ActiveEvent.CanAsk("greet"), "同意閘門關閉：什麼都不能問");
            Object.Destroy(Root.Events.ActiveScript.gameObject);
            yield return null;
            yield return null;
            Assert.IsNull(State.ActiveEvent);
            int trust = Her.trust;
            Loop.AdvanceMinutes(24 * 60);
            yield return WaitForEvent(DailyEvents.DozeId);
            Assert.AreEqual(ParticipantCondition.Asleep, State.ActiveEvent.CharacterCondition, "到站時她還在睡：閘門關著");
            var seen = new List<string>();
            yield return PlayDialogue(seen, "（輕聲叫她）……到了喔。");
            Assert.IsFalse(Loop.HeroineDozing, "她醒了");
            Assert.AreEqual(trust + State.Story.Rules.wakeTrust, Her.trust, "輕聲叫醒她：信任 +1");
            Assert.IsFalse(State.Consent.Log.Any(r => r.EventInstanceId != null && r.EventInstanceId.StartsWith(DailyEvents.DozeId)), "這一段沒有任何詢問");
            CollectionAssert.Contains(Loop.Daily.Notes, "輕聲叫醒了她");
        }

        [UnityTest]
        public IEnumerator Doze_IfYouLetHerSleep_SheWakesHerself_NothingBadHappens()
        {
            SetHer(RelationshipStage.Acquaintance, 4, 2);
            DepartureData hers = NextDaySheRides(DeparturePeriod.Overtime);
            CommuteLoop.DailyForcing force = Quiet(Mood.Tired);
            force.Doze = true;
            yield return StartDay(hers, force);
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Loop.AdvanceMinutes(24 * 60);
            Assert.IsTrue(Loop.HeroineDozing);
            RelationshipState before = Her.Clone();
            yield return WaitForEvent(DailyEvents.DozeId);
            yield return PlayDialogue(new List<string>(), "（不打擾她，先走到門邊）");
            Assert.IsFalse(Loop.HeroineDozing, "她自己在關門前醒了");
            Assert.AreEqual(before.trust, Her.trust, "不叫她：沒有懲罰");
            Assert.AreEqual(before.familiarity, Her.familiarity);
            Assert.AreEqual(before.affection, Her.affection);
            yield return Press("下車");
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase, "照常下車");
        }

        // ---- 她今天很糟 ----

        [UnityTest]
        public IEnumerator BadDay_SheStandsFurtherAway_QuietCompanyIsARealChoice_NoPlatformMeetThatDay()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            CommuteLoop.DailyForcing force = Quiet(Mood.Stressed);
            force.BadDay = true;
            yield return StartDay(hers, force);
            yield return WaitForEvent(DailyEvents.BadDayId);
            Vector3 usual = Root.Location.transform.TransformPoint(StationPlatformSpec.HeroineWaitPosition);
            float away = Vector3.Distance(usual, CharacterActor.Find(Heroine).transform.position);
            Assert.That(away, Is.EqualTo(DailySpec.BadDayStepAway).Within(0.05f), "她站得比平常遠一點");
            int trust = Her.trust;
            var seen = new List<string>();
            yield return PlayDialogue(seen, "（走過去，安靜地站在她旁邊等車）");
            Assert.AreEqual(trust + State.Story.Rules.quietCompanyTrust, Her.trust, "安靜地陪她：信任 +1");
            CollectionAssert.Contains(Loop.Daily.Notes, "安靜地陪她等車");
            Loop.AdvanceMinutes(1);
            Assert.IsFalse(State.Events.History.Any(r => r.eventId == E10PlatformMeet.EventId), "這一天月台巧遇不再另外發生");
        }

        [UnityTest]
        public IEnumerator BadDay_AskingWhatsWrong_IsNotARefusal_FriendsHearALittle()
        {
            SetHer(RelationshipStage.Friends, 20, 12);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            CommuteLoop.DailyForcing force = Quiet(Mood.Stressed);
            force.BadDay = true;
            yield return StartDay(hers, force);
            yield return WaitForEvent(DailyEvents.BadDayId);
            RelationshipState before = Her.Clone();
            var seen = new List<string>();
            yield return PlayDialogue(seen, "今天……怎麼了嗎？");
            Assert.IsTrue(State.Story.Knows("project_rejected"), "朋友以上：她說了一點（案子被退）");
            Assert.AreEqual("event", State.Story.KnownFacts.First(f => f.id == "project_rejected").via);
            Assert.AreEqual(before.trust, Her.trust, "問她不是拒絕、也不加信任");
            Assert.IsFalse(State.Consent.Log.Any(r => r.EventInstanceId != null && r.EventInstanceId.StartsWith(DailyEvents.BadDayId)), "問怎麼了不是同意請求");
            Assert.AreEqual("asked", Loop.Daily.BadDayChoice);
        }

        // ---- 列車誤點 ----

        [UnityTest]
        public IEnumerator Delay_FiveMinutesLate_SheChatsIfSheIsThere_TheTrainComesLater()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            CommuteLoop.DailyForcing force = Quiet();
            force.Delay = true;
            yield return StartDay(hers, force);
            int familiarity = Her.familiarity;
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.IsTrue(Loop.Daily.DelayAnnounced, "月台的廣播");
            Assert.IsFalse(Loop.TrainArrived, "原本的時間到了，電車還沒來");
            yield return WaitForEvent(DailyEvents.DelayId);
            yield return PlayDialogue(new List<string>(), "五分鐘，剛好可以發呆。");
            Assert.AreEqual(familiarity + State.Story.Rules.delayChatFamiliarity, Her.familiarity, "誤點的閒聊：熟悉度 +1");
            Loop.AdvanceMinutes(10);
            Assert.IsTrue(Loop.TrainArrived);
            Assert.AreEqual(hers.departureMinute + State.Story.Rules.delayMinutes, Loop.CommuteMinute, "晚五分鐘進站");
        }

        [UnityTest]
        public IEnumerator Delay_WhenSheIsNotThere_YouWaitAlone_OneLine()
        {
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            DepartureData other = Loop.Timetable.Departures.First(d => d.id != hers.id);
            CommuteLoop.DailyForcing force = Quiet();
            force.Delay = true;
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.DailyForce = force;
            Loop.StartDay(other.id);
            yield return WaitForSwitch();
            Assert.IsFalse(Loop.HeroineOnTrain);
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.AreEqual(DailyTexts.DelayAlone, Loop.LastMessage, "她不在：你一個人等（一句旁白）");
            Assert.IsNull(State.ActiveEvent);
        }

        // ---- 她晚上的訊息 ----

        [UnityTest]
        public IEnumerator NightMessage_ReplyOnThePhone_NoNumbers_SheFollowsUpTheNextTimeYouMeet()
        {
            SetHer(RelationshipStage.Friends, 20, 12);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            CommuteLoop.DailyForcing force = Quiet();
            force.PlainNight = true;
            yield return StartDay(hers, force);
            yield return FinishToSummary();
            Assert.AreEqual(DailyTexts.NightKinds.Plain, State.Story.NightMessageKind, "平常的晚上她也會傳一則");
            Assert.IsTrue(State.Phone.Messages.Any(m => m.day == State.Story.NightMessageDay));
            Loop.ContinueToNextDay();
            yield return null;
            Assert.AreEqual(CommutePhase.ChooseDeparture, Loop.Phase);
            RelationshipState before = Her.Clone();
            Assert.IsNull(Root.Phone.WhyCannotReply(), "選班次的畫面可以回");
            // 有訊息可以回的時候，打開手機先看到「訊息」那一頁（不用先翻頁）
            Root.Phone.ShowPage(Homebound.Runtime.Phone.PhoneView.Page.Us);
            if (Root.Phone.IsOpen) Root.Phone.Toggle();
            Root.Phone.Toggle();
            Assert.AreEqual(Homebound.Runtime.Phone.PhoneView.Page.Messages, Root.Phone.CurrentPage, "有訊息可以回：打開手機先看到訊息頁");
            Root.Phone.Toggle();
            Assert.IsTrue(Root.Phone.ReplyByMessage(out string why), why);
            var seen = new List<string>();
            yield return PlayDialogue(seen, "今天也辛苦了。");
            Assert.AreEqual("warm", State.Story.ReplyId);
            Assert.AreEqual(before.familiarity, Her.familiarity, "回訊息不加任何數值");
            Assert.AreEqual(before.affection, Her.affection);
            Assert.AreEqual(before.trust, Her.trust);
            Assert.IsNotNull(Root.Phone.WhyCannotReply(), "一則只能回一次");

            // 隔天在月台遇到她：她接一句
            yield return null;
            DepartureData next = NextDaySheRidesAny();
            Assert.IsTrue(State.Story.FollowupPending(State.Clock.Day));
            yield return StartDay(next, Quiet());
            StartEvent(E10PlatformMeet.EventId);
            seen.Clear();
            yield return PlayDialogue(seen, "只是隨便聊聊。", "辛苦了，回家好好休息。");
            Assert.IsTrue(seen.Any(l => l.Contains("昨天的訊息")), "她接了一句你昨晚回的訊息：" + string.Join("／", seen));
            Assert.IsFalse(State.Story.FollowupPending(Loop.Today), "接過了就不再提");
        }

        // ---- 下雨、共傘 ----

        [UnityTest]
        public IEnumerator Rain_YouHaveTheUmbrella_SheSaysYes_WalkToTheJunction_Memory()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            CommuteLoop.DailyForcing force = Quiet();
            force.Rain = true;
            yield return StartDay(hers, force);
            Assert.IsNull(Loop.Rain, "出發的時候還沒下");
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            int trust = Her.trust;
            Loop.AdvanceMinutes(24 * 60);
            Assert.IsNotNull(Loop.Rain, "電車上：窗外下起了雨");
            Assert.AreEqual(DailyRain.Where.Train, Loop.Rain.Place);
            Assert.LessOrEqual(Loop.Rain.Systems.Max(s => s.main.maxParticles), DailySpec.RainMaxParticles, "粒子有上限");
            yield return WaitForEvent(DailyEvents.UmbrellaId);
            yield return PlayDialogue(new List<string>(), "要不要一起撐？我有帶傘。走到路口就好。");
            Assert.IsNotNull(State.Company.Current, "她答應了：同行（到路口為止）");
            Assert.AreEqual(CommuteLoop.ShareUmbrellaRequestId, State.Company.Current.RequestId);
            Assert.AreEqual(CommuteLoop.StreetId, State.Company.Current.DestinationId);

            yield return Press("下車");
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase);
            Assert.IsNotNull(CharacterActor.Find(Heroine), "她和你一起下車");
            Assert.AreEqual(DailyRain.Where.Platform, Loop.Rain.Place, "住家站的月台在下雨（雨在屋頂外面）");
            Assert.Greater(Loop.Rain.WetPatches, 0, "沒有屋頂的那一段地面是濕的");
            yield return Press("出站");
            Assert.AreEqual(CommutePhase.Street, Loop.Phase);
            yield return WaitForEvent(DailyEvents.UmbrellaWalkId);
            Vector3 her = CharacterActor.Find(Heroine).transform.position;
            Vector3 junction = Root.Location.FindSpawn(HomeStreetSpec.HeroineJunctionSpawnId).Position;
            Assert.Less(Vector3.Distance(her, junction), 0.05f, "兩個人走到了路口");
            yield return PlayDialogue(new List<string>(), "沒關係，我不怕冷。", "路上小心。");
            Assert.IsTrue(State.Story.HasMemory("shared_umbrella"), "留下回憶：共撐一把傘");
            Assert.AreEqual(trust + State.Story.Rules.umbrellaTrust, Her.trust, "共撐一把傘走到路口：信任 +1");
            yield return WaitUntil(() => CharacterActor.Find(Heroine) == null && !Root.Locations.IsTransitioning, "她回家了");
            Assert.IsTrue(Loop.Exits.Any(e => e != null && e.InteractableName == "回家"), "你從路口自己走回去");
            Assert.AreEqual(DailyRain.Where.Street, Loop.Rain.Place, "街上也在下雨");
            Assert.Greater(Loop.Rain.WetPatches, 0, "路面是濕的");
        }

        [UnityTest]
        public IEnumerator Rain_SheSaysShellRun_YouAcceptIt_NoWalk()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            CommuteLoop.DailyForcing force = Quiet(Mood.Stressed);
            force.Rain = true;
            yield return StartDay(hers, force);
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Loop.AdvanceMinutes(24 * 60);
            yield return WaitForEvent(DailyEvents.UmbrellaId);
            int trust = Her.trust;
            var seen = new List<string>();
            yield return PlayDialogue(seen, "要不要一起撐？我有帶傘。走到路口就好。", "好，那你小心。");
            Assert.IsNull(State.Company.Current, "她婉拒了：各自回家");
            Assert.AreEqual(trust + ContentRules.TrustBonusForRespectingRefusal, Her.trust, "好好接受拒絕（R10）");
            Assert.IsTrue(seen.Any(l => l.Contains("跑一下就到了")));
            Assert.IsFalse(State.Story.HasMemory("shared_umbrella"));
        }

        // ---- 找她聊天的提示 ----

        [UnityTest]
        public IEnumerator TrainChatHint_ShownOnBoarding_UntilYouHaveChattedOnce()
        {
            SetHer(RelationshipStage.Chatting, 8, 4);
            DepartureData hers = NextDaySheRides(DeparturePeriod.OnTime);
            yield return StartDay(hers, Quiet());
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Assert.AreEqual(DailyTexts.TrainChatHint, Loop.LastMessage, "上車後提示一次：可以找她聊天");
            Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
            yield return PlayDialogue(new List<string>(), Tag + "你平常都喝什麼？");
            yield return FinishToSummary();
            Loop.ContinueToNextDay();
            yield return null;
            DepartureData next = NextDaySheRides(DeparturePeriod.OnTime);
            yield return StartDay(next, Quiet());
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Assert.AreNotEqual(DailyTexts.TrainChatHint, Loop.LastMessage, "聊過一次之後就不再提");
        }

        // ---- 工具（照 StoryDayPlayTests 的做法）----

        IEnumerator StartDay(DepartureData departure, CommuteLoop.DailyForcing force)
        {
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.DailyForce = force;
            Loop.StartDay(departure.id);
            yield return WaitForSwitch();
            yield return null;
        }

        /// <summary>這一天玩完（總結）、下一個她搭這個時段的日子開始。</summary>
        IEnumerator NextDay(DeparturePeriod period, CommuteLoop.DailyForcing force)
        {
            yield return FinishToSummary();
            Loop.ContinueToNextDay();
            yield return null;
            DepartureData hers = NextDaySheRides(period);
            yield return StartDay(hers, force);
        }

        /// <summary>站到離她 distance 公尺、走得到的地方（她的右邊、背後、左邊、前面，第一個在可走範圍裡的），看著她的頭 seconds 秒。</summary>
        IEnumerator LookAtHer(float distance, float seconds)
        {
            CharacterActor her = CharacterActor.Find(Heroine);
            Assert.IsNotNull(her, "她在這裡");
            Vector3 head = CommuteLoop.HeadOf(her);
            Vector3 at = her.transform.position;
            IWalkableArea walkable = Root.Location != null ? Root.Location.Walkable : null;
            foreach (Vector3 dir in new[] { her.transform.right, -her.transform.forward, -her.transform.right, her.transform.forward })
            {
                Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
                Vector3 candidate = her.transform.position + flat * distance;
                if (walkable == null || walkable.Contains(candidate, 0.05f))
                {
                    at = candidate;
                    break;
                }
            }
            Vector3 look = head - at;
            look.y = 0f;
            float deadline = Time.time + seconds;
            while (Time.time < deadline)
            {
                Root.Rig.PlaceAt(at, Quaternion.LookRotation(look.normalized));
                if (Root.PlayerController != null) Root.PlayerController.FaceTowards(head);
                yield return null;
            }
        }

        void SetHer(RelationshipStage stage, int familiarity, int affection, int trust = 0)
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

        DepartureData NextDaySheRides(DeparturePeriod period)
        {
            for (int day = State.Clock.Day; day < State.Clock.Day + 42; day++)
            {
                if (StoryState.IsSaturday(day) || GameClock.WeekdayOf(day) == Weekday.Sunday) continue;
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null || hers.period != period) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail("六週內找不到她搭這個時段的日子");
            return null;
        }

        /// <summary>從今天起她第一個有搭車的平日（不管時段）。</summary>
        DepartureData NextDaySheRidesAny()
        {
            for (int day = State.Clock.Day; day < State.Clock.Day + 14; day++)
            {
                if (StoryState.IsSaturday(day) || GameClock.WeekdayOf(day) == Weekday.Sunday) continue;
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail("兩週內找不到她搭車的日子");
            return null;
        }

        void StartEvent(string eventId)
        {
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(eventId, out string why), why);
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

        IEnumerator WaitForEvent(string eventId)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((State.ActiveEvent == null || State.ActiveEvent.EventId != eventId) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(State.ActiveEvent, $"事件 {eventId} 應該要開始（{Loop.LastMessage}）");
            Assert.AreEqual(eventId, State.ActiveEvent.EventId);
        }

        IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        IEnumerator FinishToSummary()
        {
            for (int step = 0; step < 30 && Loop.Phase != CommutePhase.DaySummary; step++)
            {
                CommutePhase before = Loop.Phase;
                // 小事件（到站時的那一段）在進行中：先把它演完（每次都選第一個）
                if (State.ActiveEvent != null) yield return PlayDialogue(new List<string>());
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

        IEnumerator ContinueUntilChoiceOrEnd(List<string> seen)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (View.IsChoosing || State.ActiveEvent == null) yield break;
                if (!Root.Dialogue.IsRunning && !View.IsActive) yield break;
                if (View.IsShowingLine)
                {
                    string line = View.Text;
                    if (View.Continue()) seen.Add(line);
                }
            }
            Assert.Fail("對話卡住了：沒有出現選項，也沒有結束。看過的台詞：" + string.Join("／", seen));
        }

        IEnumerator Choose(string option)
        {
            Assert.IsTrue(View.IsChoosing, $"應該要出現選項「{option}」");
            yield return null; // 選項出現的那一幀不能選
            int index = View.Options.ToList().IndexOf(option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", View.Options)}");
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted);
        }

        /// <summary>照順序選這些選項；選完之後還有選單的話，每次選第一個（不要的選項沒寫出來也能走完）。</summary>
        IEnumerator PlayDialogue(List<string> seen, params string[] choices)
        {
            foreach (string option in choices)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                yield return Choose(option);
            }
            for (int guard = 0; guard < 8; guard++)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                // 事件結束了就停：畫面上別的選單（選班次）不是這段對話的
                if (!View.IsChoosing || State.ActiveEvent == null) break;
                yield return null;
                Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, 0)).Accepted);
            }
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
        }
    }
}
