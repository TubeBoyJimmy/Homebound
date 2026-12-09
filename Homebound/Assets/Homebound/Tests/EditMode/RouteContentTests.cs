using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using Homebound.Core;
using Homebound.Runtime.Content;
using Homebound.Runtime.Events;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 路線骨幹（M5 第四批）用真的內容和預設的數字做的檢查：壞結局在桌面模式走不走得到、有禮貌的玩家會不會被誤傷、
    /// 從來沒被拒絕的玩家信任夠不夠告白。只用規則核心（事件、同意閘門、路線），不進遊戲。
    /// </summary>
    public class RouteContentTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const string Heroine = CharacterIds.Heroine;

        static GameState NewState(int seed = 1)
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            return new GameState(seed, library.EventDefinitions(), library.ConsentDefinitions(), library.RouteSettings());
        }

        static EventDefinition Event(GameState state, string id) => state.Events.Events.First(e => e.id == id);

        /// <summary>
        /// 桌面模式唯一碰得到的「不尊重界線」是同一天又問一次她拒絕過的事（未經邀請的接觸實際上只有 VR 會觸發）。
        /// 每個同車的日子都這樣做——月台問一次被婉拒、車上又問一次——用預設的數字會走到壞結局：
        /// 第一次躲你（換車廂）、第二次（換班次）、第三次不再出現。她躲你的那幾天問不到她。
        /// </summary>
        [Test]
        public void BadEnding_IsReachableOnDesktop_ByAskingAgainEveryDay()
        {
            GameState state = NewState();
            RouteSettings settings = state.Route.Settings;
            EventDefinition platform = Event(state, E10PlatformMeet.EventId);
            EventDefinition train = Event(state, E4OvertimeMeet.EventId);
            int day = 0, commuteDays = 0, daysAsked = 0;
            var strikeDays = new List<int>();
            var avoidanceSeen = new HashSet<Avoidance>();
            Ending ending = Ending.None;
            while (ending == Ending.None && commuteDays < 200)
            {
                commuteDays++;
                avoidanceSeen.Add(state.Route.AvoidanceOf(Heroine));
                if (state.Route.CanShareTrain(Heroine))
                {
                    daysAsked++;
                    state.Relationships.SetMood(Heroine, Mood.Tired); // 她累的日子會婉拒打招呼
                    foreach (EventDefinition e in new[] { platform, train })
                    {
                        EventSession session = state.BeginEvent(e, day);
                        Assert.IsTrue(session.CanAsk("greet"));
                        Assert.AreEqual(ConsentOutcome.NotNow, session.Ask("greet").Outcome);
                        session.RespectLastRefusal();
                        session.End();
                    }
                }
                int before = state.Relationships.Get(Heroine).strikes;
                ending = state.Route.EndDay(Heroine, day);
                if (state.Relationships.Get(Heroine).strikes > before) strikeDays.Add(commuteDays);
                day = settings.NextCommuteDay(day);
            }
            string trace = $"第幾個通勤日開始躲你：{string.Join("、", strikeDays)}；一共 {commuteDays} 個通勤日，其中 {daysAsked} 天這樣問";
            Assert.AreEqual(Ending.Bad, ending, "每個同車的日子都白目，應該走到壞結局。" + trace);
            Assert.AreEqual(settings.strikesForBadEnding, strikeDays.Count, trace);
            Assert.Less(state.Route.EndingDay, settings.DeadlineDay, "壞結局不等期限。" + trace);
            CollectionAssert.IsSupersetOf(avoidanceSeen, new[] { Avoidance.None, Avoidance.OtherCar, Avoidance.OtherTrain }, "中間換過車廂、換過班次");
            RelationshipState r = state.Relationships.Get(Heroine);
            Assert.AreEqual(RelationshipStage.Recognized, r.stage, "這樣做的人連點頭之交都走不到");
            Assert.AreEqual(0, r.trust, "好好接受的 +3 被白目的 -3 抵掉");
            UnityEngine.Debug.Log("[路線] 桌面模式的壞結局：" + trace);
        }

        /// <summary>
        /// 有禮貌的玩家不會被誤傷：每天問一次、被拒絕就好好接受、同一天不再問——不管被拒絕幾次，戒心都是 0，她不會躲你。
        /// </summary>
        [Test]
        public void PolitePlayer_RefusedEveryDay_NeverGainsWariness()
        {
            GameState state = NewState();
            RouteSettings settings = state.Route.Settings;
            EventDefinition platform = Event(state, E10PlatformMeet.EventId);
            int day = 0;
            for (int i = 0; i < 30; i++)
            {
                state.Relationships.SetMood(Heroine, Mood.Tired);
                EventSession session = state.BeginEvent(platform, day);
                Assert.AreEqual(ConsentOutcome.NotNow, session.Ask("greet").Outcome);
                Assert.IsTrue(session.RespectLastRefusal());
                session.End();
                Assert.AreEqual(Ending.None, state.Route.EndDay(Heroine, day));
                Assert.AreEqual(Avoidance.None, state.Route.AvoidanceOf(Heroine), $"第 {i + 1} 天");
                day = settings.NextCommuteDay(day);
            }
            RelationshipState r = state.Relationships.Get(Heroine);
            Assert.AreEqual(0, r.wariness);
            Assert.AreEqual(0, r.strikes);
            Assert.AreEqual(30 * ContentRules.TrustBonusForRespectingRefusal, r.trust);
        }

        /// <summary>
        /// 從來沒被拒絕的玩家（信任只來自守約）也走得到告白：照對話腳本的數字（咖啡廳每次信任 +3、好感 +4，路口好感 +1，邀約好感 +1），
        /// 從「朋友、好感剛到第一次約會的門檻」開始，幾次約會之後告白會被接受。次數寫在訊息裡。
        /// </summary>
        [Test]
        public void NeverRefusedPlayer_ReachesTheConfessionGate_ByKeepingDates()
        {
            GameState state = NewState();
            ConsentRequestDefinition firstDate = state.ConsentRequests.Get("first_date");
            ConsentRequestDefinition confess = state.ConsentRequests.Get("confess");
            TestUtil.AdvanceTo(state, Heroine, RelationshipStage.Friends);
            TestUtil.SetValues(state, Heroine, 12, firstDate.minimumAffection, 0);
            state.Relationships.SetMood(Heroine, Mood.Neutral);
            EventDefinition invite = Event(state, E11AfterWorkInvite.EventId);
            EventDefinition cafe = Event(state, E12CafeDate.EventId);
            EventDefinition farewell = Event(state, E9Farewell.EventId);

            int dates = 0, day = 0;
            while (state.Relationships.StageOf(Heroine) < RelationshipStage.Lovers && dates < 20)
            {
                // 邀約：朋友時是第一次約會，之後是再約一次（照 E11_AfterWorkInvite.yarn）
                EventSession a = state.BeginEvent(invite, day);
                string request = a.Stage == RelationshipStage.Friends ? "first_date" : "go_out";
                Assert.IsTrue(a.Ask(request).IsAccepted, $"第 {dates + 1} 次邀約應該被接受");
                a.Relate(1, 1, 0, "約好");
                a.End();
                Assert.IsTrue(state.Company.Allows(Heroine, "cafe", day));
                // 咖啡廳（E12_CafeDate.yarn）
                EventSession b = state.BeginEvent(cafe, day);
                b.Relate(2, 4, 3, "咖啡廳");
                b.End();
                dates++;
                // 路口（E9_Farewell.yarn）：曖昧時告白看看
                EventSession c = state.BeginEvent(farewell, day);
                c.Relate(0, 1, 0, "路口");
                if (c.Stage == RelationshipStage.Dating && c.CanAsk("confess"))
                {
                    ConsentResolution answer = c.Ask("confess");
                    if (!answer.IsAccepted) Assert.AreEqual(ConsentOutcome.NotYet, answer.Outcome, "心情普通時，沒答應只會是還不到時候");
                    // 這個測試不拿「好好接受拒絕」的信任：只看守約夠不夠
                }
                c.End();
                state.Company.End();
                day += 3; // 邀約的事件冷卻 2 天
            }
            RelationshipState r = state.Relationships.Get(Heroine);
            Assert.AreEqual(RelationshipStage.Lovers, r.stage, $"約會 {dates} 次之後：好感 {r.affection}、信任 {r.trust}");
            Assert.GreaterOrEqual(r.trust, confess.minimumTrust);
            Assert.LessOrEqual(dates, 6, "不應該要約很多次才能告白");
            UnityEngine.Debug.Log($"[路線] 從來沒被拒絕的玩家：約會 {dates} 次之後告白成功（好感 {r.affection}、信任 {r.trust}；門檻好感 {confess.minimumAffection}、信任 {confess.minimumTrust}）");
        }
    }
}
