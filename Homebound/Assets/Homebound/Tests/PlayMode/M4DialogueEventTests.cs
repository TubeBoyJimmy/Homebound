using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Yarn.Unity;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// M4 驗收（DESIGN.md §5 M4）：E1 掉落的員工證在桌面從頭玩到尾；
    /// 同一個同意請求「好」和「不要」兩條路都走得到；被拒絕後，同一個事件裡不能再問。
    /// 全部走真的流程：真的 .yarn 腳本 → 對話框 → 「選擇」意圖 → 意圖路由器 → 同意閘門。
    /// 不需要模型檔：沒有 Heroine.vrm 時女主角是膠囊佔位，表情指令會略過，其餘照樣測。
    /// </summary>
    public class M4DialogueEventTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string GreetOption = "你好，我也常搭這班車。";
        const string ThanksOption = "不客氣。";
        const string NodOption = "（點點頭）";

        GameRoot _root;
        CharacterActor _heroine;

        GameState State => _root.State;
        InteractionRouter Router => _root.Router;
        DialogueView View => _root.Dialogue.View;
        Homebound.Runtime.Player.FirstPersonController Player => _root.PlayerController;

        [UnitySetUp]
        public IEnumerator LoadBoot()
        {
            // M4 以前的測試假設車廂是空的（瞄準每個座位、走道通行）；有乘客的情況見 M5PassengerPlayTests
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
            _heroine = CharacterActor.Find(Heroine);
            Assert.IsNotNull(_root, "Boot 場景裡沒有 GameRoot");
            Assert.IsNotNull(_heroine, "女主角沒有出現");
            Assert.IsNotNull(_root.Content, "GameRoot 沒有指定內容清單");
            yield return null;
        }

        E1DroppedBadge StartE1()
        {
            Assert.IsTrue(_root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out string whyNot), whyNot);
            var e1 = _root.Events.ActiveScript as E1DroppedBadge;
            Assert.IsNotNull(e1, "E1 的事件腳本沒有建立");
            return e1;
        }

        /// <summary>撿起員工證、遞給她（都經過意圖路由器）。</summary>
        void HandOver(E1DroppedBadge e1)
        {
            IntentResult grab = Router.Submit(Intent.Grab(HandSide.Right, e1.Badge));
            Assert.IsTrue(grab.Accepted, grab.ToString());
            IntentResult offer = Router.Submit(Intent.Offer(HandSide.Right, _heroine.GetComponent<CharacterPresence>()));
            Assert.IsTrue(offer.Accepted, offer.ToString());
            Assert.IsTrue(e1.Returned, "她應該收下員工證");
        }

        /// <summary>一直按「繼續」，直到出現選項、對話結束或事件結束；看過的台詞加進 seen。</summary>
        IEnumerator ContinueUntilChoiceOrEnd(List<string> seen)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (View.IsChoosing || State.ActiveEvent == null) yield break;
                // 對話已經結束，但事件還在等別的事（例如讓座時等你讓開）
                if (!_root.Dialogue.IsRunning && !View.IsActive) yield break;
                if (View.IsShowingLine)
                {
                    string line = View.Text;
                    if (View.Continue()) seen.Add(line);
                }
            }
            Assert.Fail("對話卡住了：沒有出現選項，也沒有結束。看過的台詞：" + string.Join("／", seen));
        }

        /// <summary>用「選擇」意圖選一個選項（和按數字鍵一樣經過路由器）。</summary>
        IEnumerator Choose(string option)
        {
            yield return null; // 選項出現的那一幀不能選
            int index = View.Options.ToList().IndexOf(option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", View.Options)}");
            IntentResult result = Router.Submit(Intent.Choose(View, index));
            Assert.IsTrue(result.Accepted, result.ToString());
        }

        [UnityTest]
        public IEnumerator E1_ReturnTheBadge_GreetingAccepted_BecomesAcquaintance()
        {
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            E1DroppedBadge e1 = StartE1();
            string instance = State.ActiveEvent.InstanceId;
            var badge = e1.Badge;
            yield return new WaitForSeconds(1.5f);

            Vector3 onFloor = badge.transform.position;
            Assert.Less(onFloor.y, 0.1f, "員工證應該掉到地上");
            Vector3 toHer = onFloor - _heroine.transform.position;
            toHer.y = 0f;
            Assert.Less(toHer.magnitude, 1.2f, "員工證應該掉在她附近");
            StringAssert.Contains("員工證", View.Hint, "畫面上要提示她掉了東西");

            // 從一個走得到、在她範圍外的位置看向員工證，準心要對得到它（玩家實際上是這樣撿的）
            Vector3 away = onFloor - _heroine.transform.position;
            away.y = 0f;
            Vector3 standAt = TrainCarSpec.ClampToWalkable(onFloor + away.normalized * 0.8f);
            Assert.IsTrue(Homebound.Runtime.Player.PlayerSpace.IsFree(standAt), $"{standAt} 應該在她的範圍外");
            Player.transform.position = new Vector3(standAt.x, 0f, standAt.z);
            Player.FaceTowards(onFloor);
            Assert.AreSame(badge, Homebound.Runtime.Player.DesktopAim.FindTarget(Player.Camera), "準心應該對得到地上的員工證");

            HandOver(e1);
            Assert.IsTrue(_root.Desktop.InDialogue, "她收下後對話開始，玩家不能走動");
            Assert.IsFalse(View.Continue(), "開始對話的那一幀，不能順便跳過第一句");

            var seen = new List<string>();
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.AreEqual("啊……這是我的員工證？", seen.FirstOrDefault(), "第一句不能被跳過");
            CollectionAssert.AreEquivalent(new[] { GreetOption, ThanksOption, NodOption }, View.Options);

            yield return Choose(GreetOption);
            Assert.AreEqual(IntentKind.Choose, Router.LastResult.Value.Intent.Kind);
            yield return ContinueUntilChoiceOrEnd(seen);

            Assert.IsNull(State.ActiveEvent, "對話結束後事件也要結束");
            Assert.IsFalse(_root.Desktop.InDialogue);
            Assert.IsTrue(seen.Any(l => l.Contains("我也常看到你")), "她答應打招呼：" + string.Join("／", seen));
            Assert.AreEqual(RelationshipStage.Acquaintance, State.Relationships.StageOf(Heroine), "第一次互相打招呼 → 點頭之交");
            ConsentResolution greet = State.Consent.Log.Last(r => r.RequestId == "greet");
            Assert.AreEqual(ConsentOutcome.Accepted, greet.Outcome);
            Assert.AreEqual(CharacterIds.Player, greet.InitiatorId);
            Assert.IsFalse(State.Consent.HasConsent(instance, "greet"), "事件結束後同意就失效（R11）");
            RelationshipState r = State.Relationships.Get(Heroine);
            Assert.AreEqual(3, r.familiarity);
            Assert.AreEqual(2, r.affection);
            Assert.AreEqual(0, r.trust);
            Assert.IsTrue(r.flags.Contains("e1_badge_returned"));
            Assert.IsFalse(badge.gameObject.activeSelf, "她把員工證收起來了");
        }

        [UnityTest]
        public IEnumerator E1_GreetingRefused_CannotAskAgainInTheSameEvent_RespectingAddsTrust()
        {
            State.Relationships.SetMood(Heroine, Mood.Stressed);
            E1DroppedBadge e1 = StartE1();
            yield return null;
            HandOver(e1);

            var seen = new List<string>();
            yield return ContinueUntilChoiceOrEnd(seen);
            yield return Choose(GreetOption);
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsTrue(seen.Any(l => l.Contains("工作有點煩")), "壓力大時她說「現在不要」：" + string.Join("／", seen));
            Assert.AreEqual(ConsentOutcome.NotNow, State.Consent.Log.Last().Outcome);

            CollectionAssert.AreEquivalent(new[] { "沒關係，好好休息。", "（點點頭，不再多說）" }, View.Options);
            yield return Choose("沒關係，好好休息。");
            yield return ContinueUntilChoiceOrEnd(seen);

            // 回到同一組選項：打招呼不見了（R7），只能道別
            CollectionAssert.AreEquivalent(new[] { ThanksOption, NodOption }, View.Options, "被拒絕後，同一個事件裡不能再問");
            yield return Choose(ThanksOption);
            yield return ContinueUntilChoiceOrEnd(seen);

            Assert.IsNull(State.ActiveEvent);
            Assert.AreEqual(RelationshipStage.Recognized, State.Relationships.StageOf(Heroine), "被拒絕不會前進");
            Assert.AreEqual(1, State.Consent.Log.Count(x => x.RequestId == "greet"), "只問過一次");
            RelationshipState r = State.Relationships.Get(Heroine);
            Assert.AreEqual(ContentRules.TrustBonusForRespectingRefusal, r.trust, "好好接受拒絕，信任增加（R10）");
            Assert.AreEqual(3, r.familiarity, "拒絕本身不扣分（R10）");
        }

        [UnityTest]
        public IEnumerator E1_AlreadyAcquaintances_GreetingIsNotOffered_AndNothingBreaks()
        {
            State.Relationships.Restore(new[]
            {
                new RelationshipState { characterId = Heroine, stage = RelationshipStage.Acquaintance },
            });
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            E1DroppedBadge e1 = StartE1();
            yield return null;
            HandOver(e1);

            var seen = new List<string>();
            yield return ContinueUntilChoiceOrEnd(seen);
            CollectionAssert.AreEquivalent(new[] { ThanksOption, NodOption }, View.Options, "已經打過招呼，這個里程碑不會再出現");
            yield return Choose(NodOption);
            yield return ContinueUntilChoiceOrEnd(seen);

            Assert.IsNull(State.ActiveEvent);
            Assert.AreEqual(RelationshipStage.Acquaintance, State.Relationships.StageOf(Heroine));
        }

        [UnityTest]
        public IEnumerator E1_CanOnlyHappenOncePerSave()
        {
            E1DroppedBadge e1 = StartE1();
            yield return null;
            HandOver(e1);
            var seen = new List<string>();
            yield return ContinueUntilChoiceOrEnd(seen);
            yield return Choose(NodOption);
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsNull(State.ActiveEvent);

            Assert.IsFalse(_root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out string whyNot));
            StringAssert.Contains("只能發生一次", whyNot);
        }

        // ---- E2 讓座（後半段：她的決定、座位交接；觸發方式還沒定，測試直接開始事件）----

        void RequireModel()
        {
            Assume.That(!_heroine.IsPlaceholder, "需要 StreamingAssets/Characters/Heroine.vrm（她要有模型才能坐下）");
        }

        /// <summary>讓玩家坐到一個離她夠遠的座位（經過路由器，和按 E 坐下一樣）。</summary>
        Homebound.Runtime.Interactables.SeatSpot SitPlayerAwayFromHer()
        {
            Vector3 her = _heroine.transform.position;
            Homebound.Runtime.Interactables.SeatSpot seat = Object.FindObjectsByType<Homebound.Runtime.Interactables.SeatSpot>()
                .Where(s => s.CanSit(out _) && Vector3.Distance(s.StandPosition, her) > 1.2f)
                .OrderBy(s => Vector3.Distance(s.StandPosition, her))
                .First();
            IntentResult sat = Router.Submit(Intent.Sit(seat));
            Assert.IsTrue(sat.Accepted, sat.ToString());
            return seat;
        }

        [UnityTest]
        public IEnumerator E2_SheIsTired_AcceptsTheSeat_YouStandUpAndSheSits()
        {
            RequireModel();
            State.Relationships.SetMood(Heroine, Mood.Tired);
            var seat = SitPlayerAwayFromHer();
            yield return null;
            Assert.IsTrue(_root.Events.TryStartIgnoringChance(E2GiveUpSeat.EventId, out string whyNot), whyNot);

            var e2 = (E2GiveUpSeat)_root.Events.ActiveScript;
            var seen = new List<string>();
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.AreEqual("這裡給你坐吧。", seen.FirstOrDefault(), "第一句是你開口讓座");
            Assert.IsTrue(seen.Any(l => l.Contains("有點累")), string.Join("／", seen));

            // 你站起來的地方就是她開始坐下的地方：她會等你讓開，不會和你疊在一起（R13）
            Assert.IsFalse(Router.IsSeated, "你站起來了");
            Assert.IsTrue(e2.WaitingToSit, "她在等你讓開");
            Assert.IsFalse(_heroine.Body.IsSeated, "你還沒讓開，她不會坐下");
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(_heroine.Body.IsSeated);
            StringAssert.Contains("讓一點", View.Hint);

            // 往走道另一頭走開
            Vector3 sitStart = _heroine.Body.SitStartPosition(seat);
            Player.transform.position += new Vector3(0f, 0f, 1.2f);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!_heroine.Body.IsSeated && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreSame(seat, _heroine.Body.Seat, "你讓開之後，她坐到你剛才的位子");
            Vector3 gap = Player.transform.position - sitStart;
            gap.y = 0f;
            Assert.GreaterOrEqual(gap.magnitude, CharacterPresence.DefaultKeepOutRadius, "她開始坐下時，你在她的範圍外面");
            yield return null;
            Assert.IsNull(State.ActiveEvent, "她坐下後事件結束");

            Assert.AreEqual(ConsentOutcome.Accepted, State.Consent.Log.Last(r => r.RequestId == "take_seat").Outcome);
            RelationshipState r = State.Relationships.Get(Heroine);
            Assert.AreEqual(2, r.familiarity);
            Assert.AreEqual(3, r.affection);
        }

        [UnityTest]
        public IEnumerator E2_TheSeatSwapNeedsHerConsent_EvenIfAScriptCallsItEarly()
        {
            RequireModel();
            State.Relationships.SetMood(Heroine, Mood.Tired);
            var seat = SitPlayerAwayFromHer();
            yield return null;
            Assert.IsTrue(_root.Events.TryStartIgnoringChance(E2GiveUpSeat.EventId, out string whyNot), whyNot);
            var e2 = (E2GiveUpSeat)_root.Events.ActiveScript;
            yield return null;

            // 還沒問她（第一句還在畫面上）就要換座位：程式會擋下（R4），不能只靠腳本的 if
            Assert.IsFalse(e2.TakeSeatIfSheAgreed());
            Assert.IsTrue(Router.IsSeated, "她還沒答應，你不會被叫起來");
            Assert.AreSame(seat, Router.CurrentSeat);
            Assert.IsFalse(_heroine.Body.IsSeated, "她還沒答應，不會坐下");
            Assert.IsFalse(e2.WaitingToSit);
        }

        [UnityTest]
        public IEnumerator Hands_PullBack_WhenSomethingIsInFront()
        {
            // DESIGN.md §6 U10：拿著的東西不會插進前面的東西（例如她的身體）
            var hands = Object.FindAnyObjectByType<Homebound.Runtime.Player.PlayerHands>();
            Transform right = hands.AnchorOf(HandSide.Right);
            yield return null;
            Assert.AreEqual(Homebound.Runtime.Player.PlayerHands.RightRest, right.localPosition, "前面沒東西時在預設位置");

            Transform cam = hands.transform;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "【自動測試】擋在手前面";
            wall.transform.localScale = new Vector3(0.4f, 0.4f, 0.05f);
            wall.transform.rotation = cam.rotation;
            wall.transform.position = cam.position + cam.TransformDirection(Homebound.Runtime.Player.PlayerHands.RightRest.normalized) * 0.35f;
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.Less(right.localPosition.magnitude, Homebound.Runtime.Player.PlayerHands.RightRest.magnitude * 0.8f, "前面有東西時，手要收回來");
            Object.Destroy(wall);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.AreEqual(Homebound.Runtime.Player.PlayerHands.RightRest, right.localPosition, "擋住的東西拿走後，手回到預設位置");
        }

        [UnityTest]
        public IEnumerator E2_SheIsFine_DeclinesPolitely_YouStaySeated()
        {
            RequireModel();
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            var seat = SitPlayerAwayFromHer();
            yield return null;
            Assert.IsTrue(_root.Events.TryStartIgnoringChance(E2GiveUpSeat.EventId, out string whyNot), whyNot);

            var seen = new List<string>();
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsTrue(seen.Any(l => l.Contains("下一站就到了")), string.Join("／", seen));
            yield return Choose("好，那你站穩喔。");
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsNull(State.ActiveEvent);

            Assert.IsTrue(Router.IsSeated, "她婉拒了，你還坐著");
            Assert.AreSame(seat, Router.CurrentSeat);
            Assert.IsFalse(_heroine.Body.IsSeated, "她還站著");
            Assert.AreEqual(ConsentOutcome.NotNow, State.Consent.Log.Last(r => r.RequestId == "take_seat").Outcome);
            Assert.AreEqual(ContentRules.TrustBonusForRespectingRefusal, State.Relationships.Get(Heroine).trust, "好好接受婉拒（R10）");
        }

        [UnityTest]
        public IEnumerator E2_NeedsYouToBeSeated()
        {
            yield return null;
            Assert.IsFalse(_root.Events.TryStartIgnoringChance(E2GiveUpSeat.EventId, out string whyNot));
            StringAssert.Contains("你要先坐著", whyNot);
            Assert.IsNull(State.ActiveEvent, "條件不合時不會開始事件（也不會記成發生過）");
        }

        [UnityTest]
        public IEnumerator HerOffer_PlayerCanAlwaysDecline_AndTheAnswerGoesThroughTheGate()
        {
            OfferTestResult result = StartOfferTest(Mood.Neutral, chooseIndex: 1);
            yield return result.Routine;
            CollectionAssert.AreEqual(new[] { "好啊，一起走吧。", "今天先不要。" }, result.Options, "答應和婉拒都要出現（R6）");
            Assert.AreEqual(ConsentOutcome.Declined, result.State.Consent.Log.Last().Outcome);
            Assert.AreEqual("好，那下次吧。", result.LastLine);
        }

        [UnityTest]
        public IEnumerator HerOffer_Accepted()
        {
            OfferTestResult result = StartOfferTest(Mood.Neutral, chooseIndex: 0);
            yield return result.Routine;
            Assert.AreEqual(ConsentOutcome.Accepted, result.State.Consent.Log.Last().Outcome);
            Assert.AreEqual("那我們走吧。", result.LastLine);
        }

        [UnityTest]
        public IEnumerator HerOffer_WhenSheWouldNotOffer_NoChoiceAppears()
        {
            OfferTestResult result = StartOfferTest(Mood.Stressed, chooseIndex: -1);
            yield return result.Routine;
            Assert.AreEqual(0, result.State.Consent.Log.Count, "她沒有提出，就沒有同意事件");
            Assert.AreEqual("（她這次沒有提出）", result.LastLine);
        }

        /// <summary>用測試專用的對話專案跑一個節點（另外建遊戲狀態和對話框，不影響 Boot 場景）。</summary>
        IEnumerator RunTestNode(string node, System.Action<DialogueHost, Task> check)
        {
            var project = Resources.Load<YarnProject>("M4OfferTest/M4OfferTest");
            Assert.IsNotNull(project);
            var walk = new ConsentRequestDefinition { id = "test_walk_together", declineMoods = { Mood.Stressed } };
            var state = new GameState(5, new[] { new EventDefinition { id = "test_dialogue" } }, new[] { walk });
            EventSession session = state.BeginEvent(state.Events.Events[0]);
            var host = new GameObject("【自動測試】對話").AddComponent<DialogueHost>();
            host.Init(project);
            Task run = host.RunAsync(session, null, node);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!run.IsCompleted && !host.View.IsShowingLine && Time.realtimeSinceStartup < deadline) yield return null;
            check(host, run);
            if (host.View.IsShowingLine)
            {
                yield return null;
                host.View.Continue();
            }
            while (!run.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(run.IsCompleted, "對話應該結束，不能卡住");
            Assert.IsFalse(host.View.IsActive, "對話結束後對話框要清掉，玩家才能走動");
            Assert.IsNull(DialogueBridge.Current);
            session.End();
            Object.Destroy(host.gameObject);
        }

        [UnityTest]
        public IEnumerator Dialogue_NoSelectableOptions_IsSkipped_NotStuck()
        {
            yield return RunTestNode("Test_NoSelectableOptions", (host, run) =>
            {
                Assert.IsTrue(host.View.IsShowingLine, "選項都不能選時應該直接略過，接著出現台詞");
                Assert.AreEqual("選項都不能選，所以直接略過。", host.View.Text);
            });
        }

        [UnityTest]
        public IEnumerator Dialogue_CommandError_ClearsTheDialogueBox()
        {
            LogAssert.ignoreFailingMessages = true; // 這個測試故意讓指令出錯
            yield return RunTestNode("Test_CommandError", (host, run) =>
            {
                Assert.IsFalse(host.View.IsShowingLine, "出錯之後的台詞不應該出現");
            });
        }

        sealed class OfferTestResult
        {
            public GameState State;
            public IReadOnlyList<string> Options = new string[0];
            public string LastLine = string.Empty;
            public IEnumerator Routine;
        }

        /// <summary>
        /// 用測試專用的對話（Resources/M4OfferTest）跑「她主動提出邀請」：
        /// 另外建一個遊戲狀態和對話框，不影響 Boot 場景裡的遊戲。
        /// </summary>
        OfferTestResult StartOfferTest(Mood mood, int chooseIndex)
        {
            var result = new OfferTestResult();
            result.Routine = OfferRoutine(mood, chooseIndex, result);
            return result;
        }

        IEnumerator OfferRoutine(Mood mood, int chooseIndex, OfferTestResult result)
        {
            var project = Resources.Load<YarnProject>("M4OfferTest/M4OfferTest");
            Assert.IsNotNull(project, "找不到測試用的對話專案 Resources/M4OfferTest/M4OfferTest.yarnproject");
            var walk = new ConsentRequestDefinition { id = "test_walk_together", declineMoods = { Mood.Stressed } };
            var state = new GameState(5, new[] { new EventDefinition { id = "test_offer" } }, new[] { walk });
            state.Relationships.SetMood(Heroine, mood);
            result.State = state;
            EventSession session = state.BeginEvent(state.Events.Events[0]);

            var host = new GameObject("【自動測試】對話").AddComponent<DialogueHost>();
            host.Init(project);
            var router = new InteractionRouter();
            Task run = host.RunAsync(session, null, "Test_Offer");

            float deadline = Time.realtimeSinceStartup + 10f;
            if (chooseIndex >= 0)
            {
                while (!host.View.IsChoosing && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(host.View.IsChoosing, "她提出邀請後應該出現選項");
                result.Options = host.View.Options.ToList();
                yield return null;
                IntentResult chosen = router.Submit(Intent.Choose(host.View, chooseIndex));
                Assert.IsTrue(chosen.Accepted, chosen.ToString());
            }
            while (!host.View.IsShowingLine && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(host.View.IsShowingLine, "應該接著出現她的台詞");
            result.LastLine = host.View.Text;
            yield return null;
            host.View.Continue();
            while (!run.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(run.IsCompleted, "對話應該結束");
            Assert.IsNull(run.Exception, run.Exception?.ToString());
            session.End();
            Object.Destroy(host.gameObject);
        }
    }
}
