using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using Yarn.Unity;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// VR 手把 → 意圖（§2.9 的 VR 欄）：抓、放、按、坐、站、遞、選擇都經過意圖路由器；對角色只可能是遞東西（R13）。
    /// 在 VR 場景裡用假的 XR 跑：手的位置由測試直接擺（停用 Tracked Pose Driver），按鍵直接呼叫手的方法；
    /// 最後一個測試改用 XRI 的模擬手把（XRSimulatedController），確認按鍵的綁定真的接得上。
    /// </summary>
    public class VrIntentTests
    {
        GameRoot _root;
        VrPlayerRig _rig;
        readonly List<IntentResult> _results = new List<IntentResult>();

        InteractionRouter Router => _root.Router;
        VrHand Right => _rig.RightHand;
        VrHand Left => _rig.LeftHand;
        Transform Head => _rig.Camera.transform;

        [UnitySetUp]
        public IEnumerator LoadVrScene()
        {
            VrTestUtil.UseDefaultComfort();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return VrTestUtil.LoadVrScene(new FakeXrSession());
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            VrTestUtil.TakeOverPoses(_rig);
            Head.localPosition = new Vector3(0f, 1.6f, 0f);
            Head.localRotation = Quaternion.identity;
            // 手先放在身體兩側、手指朝下，不對到任何東西
            Left.transform.position = Head.position + new Vector3(-0.3f, -0.7f, 0f);
            Right.transform.position = Head.position + new Vector3(0.3f, -0.7f, 0f);
            Left.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            Right.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            _results.Clear();
            Router.IntentHandled += Record;
            yield return null;
        }

        [TearDown]
        public void Restore()
        {
            VrTestUtil.RestoreComfort();
            if (_root != null) Router.IntentHandled -= Record;
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        void Record(IntentResult result)
        {
            _results.Add(result);
        }

        static void AssertAccepted(IntentResult? result, IntentKind kind, string what)
        {
            Assert.IsTrue(result.HasValue, what + "：應該送出意圖");
            Assert.AreEqual(kind, result.Value.Intent.Kind, what);
            Assert.IsTrue(result.Value.Accepted, what + "：" + result.Value.Reason);
        }

        GrabHandle NearestStrap()
        {
            return Object.FindObjectsByType<GrabHandle>().Where(h => h.name == "吊環")
                .OrderBy(h => VrTestUtil.Flat(h.transform.position, Head.position)).First();
        }

        [UnityTest]
        public IEnumerator Grip_NearAStrap_Grabs_ReleasingTheGrip_Releases()
        {
            GrabHandle strap = NearestStrap();
            Vector3 c = strap.GetComponent<Collider>().bounds.center;
            VrTestUtil.PointHand(Right, c + new Vector3(0f, -0.03f, 0f), c + Vector3.forward);
            Assert.AreSame(strap, Right.NearGrabbable, "手邊應該找到吊環");
            StringAssert.Contains("握把：抓住", VrIntentMapper.PromptFor(HandSide.Right, Right.NearGrabbable, Right.Aimed, Router));

            AssertAccepted(Right.GripDown(), IntentKind.Grab, "握把抓吊環");
            Assert.IsTrue(strap.IsHeld);
            Assert.AreSame(strap, Router.HeldIn(HandSide.Right));
            Assert.IsNull(Left.GripUp(), "另一隻手沒拿東西，放開握把不做事");

            AssertAccepted(Right.GripUp(), IntentKind.Release, "放開握把");
            Assert.IsFalse(strap.IsHeld);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Grip_AwayFromTheStrap_DoesNothing_AndMovingAwayWhileHolding_LetsGo()
        {
            GrabHandle strap = NearestStrap();
            Vector3 c = strap.GetComponent<Collider>().bounds.center;
            VrTestUtil.PointHand(Right, c + new Vector3(0f, -0.4f, -0.3f), c);
            Assert.IsNull(Right.GripDown(), "吊環要真的伸手抓，指著不算");
            Assert.IsNull(Router.HeldIn(HandSide.Right));

            VrTestUtil.PointHand(Right, c, c + Vector3.forward);
            AssertAccepted(Right.GripDown(), IntentKind.Grab, "抓吊環");
            Right.transform.position = c + new Vector3(0f, -0.5f, 0f);
            yield return null;
            yield return null;
            Assert.IsFalse(strap.IsHeld, "手離開吊環太遠，應該自動放開");
            Assert.AreEqual(IntentKind.Release, _results.Last().Intent.Kind, "放開也要經過路由器");
        }

        [UnityTest]
        public IEnumerator Grip_PointingAtTheBadgeOnTheFloor_PicksItUp_ItFollowsTheHand_AndDropsOnRelease()
        {
            PickupItem card = Object.FindAnyObjectByType<PickupItem>();
            Vector3 c = card.transform.position;
            VrTestUtil.PointHand(Right, c + new Vector3(0f, 0.7f, -0.2f), c);
            Assert.AreSame(card, Right.Aimed, "手指方向應該對到地上的員工證");

            AssertAccepted(Right.GripDown(), IntentKind.Grab, "撿起員工證");
            Assert.IsTrue(card.IsHeld);
            Assert.AreSame(Right.AttachPoint, card.transform.parent, "拿起來後掛在右手");
            yield return null;

            AssertAccepted(Right.GripUp(), IntentKind.Release, "放開");
            Assert.IsNull(card.transform.parent, "放開後不再掛在手上");
        }

        [UnityTest]
        public IEnumerator Trigger_OnTheDoorButton_Presses_AndPokingItPressesToo()
        {
            PressButton button = Object.FindObjectsByType<PressButton>().First(b => b.InteractableName == "開門鈕");
            Vector3 b = button.GetComponent<Collider>().bounds.center;
            Vector3 aisle = new Vector3(0f, b.y, b.z);
            Vector3 handPos = b + (aisle - b).normalized * 0.5f;
            VrTestUtil.PointHand(Right, handPos, b);
            Assert.AreSame(button, Right.Aimed, "手指方向應該對到開門鈕");
            yield return null;
            Assert.AreEqual(0, button.PressCount, "還沒按");

            AssertAccepted(Right.TriggerDown(), IntentKind.Press, "扳機按下");
            Assert.AreEqual(1, button.PressCount);

            // 指尖直接戳
            Vector3 direction = (b - handPos).normalized;
            Right.transform.position = b - direction * 0.08f;
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.AreEqual(2, button.PressCount, "指尖戳到按鈕也算按下");
            Assert.AreEqual(IntentKind.Press, _results.Last().Intent.Kind);
        }

        [UnityTest]
        public IEnumerator Exit_CanOnlyBeUsedWithTheTrigger_PokingThroughTheDoorwayDoesNothing()
        {
            Vector3 front = Head.position + _rig.Body.forward * 0.8f;
            LocationExit exit = LocationExit.Create(_root.Location.transform, "測試出口", new Vector3(front.x, 0.95f, front.z), new Vector3(0.6f, 1.9f, 0.6f));
            Physics.SyncTransforms();
            Right.transform.position = new Vector3(front.x, 1.1f, front.z);
            Right.transform.rotation = Quaternion.LookRotation(_rig.Body.forward, Vector3.up);
            yield return null;
            yield return null;
            Assert.AreEqual(0, exit.PressCount, "手伸進出入口（看不見的大方塊）不能就這樣下車");

            Right.Refresh();
            Assert.AreSame(exit, Right.NearTriggerTarget, "手邊應該有出入口");
            AssertAccepted(Right.TriggerDown(), IntentKind.Press, "扳機按出入口");
            Assert.AreEqual(1, exit.PressCount);
        }

        [UnityTest]
        public IEnumerator Trigger_OnASeat_Sits_LikeTheDesktop_AndThePrimaryButtonStandsUp()
        {
            SeatSpot seat = Object.FindObjectsByType<SeatSpot>().Where(s => s.CanSit(out _))
                .OrderBy(s => VrTestUtil.Flat(s.StandPosition, Head.position)).First();
            Vector3 handPos = seat.StandPosition + seat.FacingDirection * 0.15f + Vector3.up * 1.0f;
            VrTestUtil.PointHand(Right, handPos, seat.SeatCenter);
            Assert.AreSame(seat, Right.Aimed, "手指方向應該對到座位");
            float height = Head.position.y;

            AssertAccepted(Right.TriggerDown(), IntentKind.Sit, "扳機坐下");
            Assert.IsTrue(Router.IsSeated);
            Assert.AreSame(seat, _rig.Seat);
            Assert.Less(VrTestUtil.Flat(Head.position, seat.SitPosition), 0.01f, "頭盔應該在座墊正上方（和桌面的 SitOn 一樣）");
            Assert.AreEqual(0f, Mathf.DeltaAngle(VrPlacement.Yaw(Head.rotation), VrPlacement.Yaw(Quaternion.LookRotation(seat.FacingDirection))), 0.1f, "面向走道");
            Assert.AreEqual(height, Head.position.y, 1e-4f, "VR 不改頭盔的高度（玩家自己坐下）");
            yield return null;
            Assert.IsFalse(_rig.MoveProvider.enabled, "坐著不能用搖桿走");
            Assert.IsNull(Right.TriggerDown(), "坐著時再對座位按扳機不做事");

            float yaw = VrPlacement.Yaw(Head.rotation);
            AssertAccepted(Left.PrimaryDown(), IntentKind.Stand, "A／X 站起來");
            Assert.IsFalse(Router.IsSeated);
            Assert.Less(VrTestUtil.Flat(Head.position, seat.StandPosition), 0.01f, "站到座位前面（和桌面的 StandUp 一樣）");
            Assert.AreEqual(yaw, VrPlacement.Yaw(Head.rotation), 0.01f, "站起來不改面向");
            Assert.IsNull(Right.PrimaryDown(), "站著時 A／X 不做事");
            yield return null;
            Assert.IsTrue(_rig.MoveProvider.enabled, "站起來就可以走");
        }

        [UnityTest]
        public IEnumerator SitAndStand_FromAnySource_MoveTheRig()
        {
            // LocationSwitcher 換地點前會自己送「站起來」：VR 玩家要跟著路由器的結果移動，不只看自己的按鍵
            SeatSpot seat = Object.FindObjectsByType<SeatSpot>().First(s => s.CanSit(out _));
            Assert.IsTrue(Router.Submit(Intent.Sit(seat)).Accepted);
            Assert.Less(VrTestUtil.Flat(Head.position, seat.SitPosition), 0.01f);
            Assert.IsTrue(Router.Submit(Intent.Stand()).Accepted);
            Assert.Less(VrTestUtil.Flat(Head.position, seat.StandPosition), 0.01f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator R13_GripAndTriggerOnACharacter_NeverSendAnything()
        {
            Vector3 front = new Vector3(Head.position.x, 0f, Head.position.z) + _rig.Body.forward * 0.9f;
            CharacterPresence her = VrTestUtil.CreateTestCharacter(front, new VrTestUtil.AcceptingReceiver());
            Vector3 chest = front + Vector3.up * 1.2f;
            VrTestUtil.PointHand(Right, chest - _rig.Body.forward * 0.3f, chest);
            Assert.AreSame(her, Right.Aimed, "手指方向對到她");
            Assert.IsNull(Right.NearGrabbable, "角色永遠不是手邊可以抓的東西");
            Assert.IsNull(Right.GripDown(), "握把對她不做任何事");
            Assert.IsNull(Right.TriggerDown(), "扳機對她不做任何事");

            // 手伸進她的身體範圍也一樣
            VrTestUtil.PointHand(Right, chest, chest + _rig.Body.forward);
            Assert.IsNull(Right.NearGrabbable);
            Assert.IsNull(Right.NearTriggerTarget);
            Assert.IsNull(Right.GripDown());
            Assert.IsNull(Right.TriggerDown());
            Assert.AreEqual(0, _results.Count, "對角色不應該送出任何意圖（遞東西要拿著東西伸手）");
            Object.Destroy(her.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Offer_HoldingTheBadgeOutTowardHer_ForHalfASecond_HandsItOver_Once()
        {
            var receiver = new VrTestUtil.AcceptingReceiver();
            Vector3 forward = _rig.Body.forward;
            Vector3 floor = new Vector3(Head.position.x, 0f, Head.position.z);
            CharacterPresence her = VrTestUtil.CreateTestCharacter(floor + forward * 1.3f, receiver);
            PickupItem card = Object.FindAnyObjectByType<PickupItem>();
            Assert.IsTrue(Router.Submit(Intent.Grab(HandSide.Right, card)).Accepted);
            Right.enabled = false; // 由測試自己推進時間

            // 手收在身體前面：不算遞出
            Right.transform.position = Head.position + forward * 0.15f + Vector3.down * 0.35f;
            Physics.SyncTransforms();
            Assert.IsNull(Right.OfferCandidate(), "手沒有伸出去");
            Assert.IsNull(Right.UpdateOffer(2f));

            // 把手伸向她
            Right.transform.position = Head.position + forward * 0.45f + Vector3.down * 0.15f;
            Physics.SyncTransforms();
            Assert.AreSame(her, Right.OfferCandidate(), "拿著東西把手伸向她");
            Assert.IsNull(Right.UpdateOffer(0.3f), "停 0.3 秒還不夠");
            Assert.AreEqual(0, receiver.Received.Count);
            IntentResult? offer = Right.UpdateOffer(0.25f);
            AssertAccepted(offer, IntentKind.Offer, "停滿 0.5 秒遞出");
            Assert.AreSame(her, offer.Value.Intent.Target);
            Assert.AreEqual(1, receiver.Received.Count);
            Assert.AreSame(card, receiver.Received[0]);
            Assert.IsNull(Router.HeldIn(HandSide.Right), "遞出之後手上沒有東西");
            Assert.IsNull(Right.UpdateOffer(1f), "只遞一次");
            Object.Destroy(her.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Offer_WhenSheDoesNotNeedIt_IsSentOnce_ThenOnlyAgainAfterTheHandComesBack()
        {
            CharacterPresence her = VrTestUtil.CreateTestCharacter(
                new Vector3(Head.position.x, 0f, Head.position.z) + _rig.Body.forward * 1.3f, null);
            PickupItem card = Object.FindAnyObjectByType<PickupItem>();
            Assert.IsTrue(Router.Submit(Intent.Grab(HandSide.Right, card)).Accepted);
            Right.enabled = false;
            Vector3 extended = Head.position + _rig.Body.forward * 0.45f + Vector3.down * 0.15f;
            Right.transform.position = extended;
            Physics.SyncTransforms();
            _results.Clear();

            IntentResult? first = Right.UpdateOffer(0.6f);
            Assert.IsTrue(first.HasValue && !first.Value.Accepted, "她現在不需要：送出一次，被拒絕");
            for (int i = 0; i < 10; i++) Assert.IsNull(Right.UpdateOffer(0.2f), "被拒絕後不會每一幀重送");
            Assert.AreEqual(1, _results.Count);

            Right.transform.position = Head.position + Vector3.down * 0.4f; // 收手
            Physics.SyncTransforms();
            Assert.IsNull(Right.UpdateOffer(0.1f));
            Right.transform.position = extended; // 再伸出去
            Physics.SyncTransforms();
            Assert.IsNull(Right.UpdateOffer(0.2f));
            Assert.IsTrue(Right.UpdateOffer(0.35f).HasValue, "收手再伸出去，停滿 0.5 秒會再遞一次");
            Assert.AreSame(card, Router.HeldIn(HandSide.Right), "沒有被收下，東西還在手上");
            Object.Destroy(her.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Offer_InRealTime_TheHandUpdateHandsItOverAfterHalfASecond()
        {
            var receiver = new VrTestUtil.AcceptingReceiver();
            CharacterPresence her = VrTestUtil.CreateTestCharacter(
                new Vector3(Head.position.x, 0f, Head.position.z) + _rig.Body.forward * 1.3f, receiver);
            PickupItem card = Object.FindAnyObjectByType<PickupItem>();
            Assert.IsTrue(Router.Submit(Intent.Grab(HandSide.Right, card)).Accepted);
            Right.transform.position = Head.position + _rig.Body.forward * 0.45f + Vector3.down * 0.15f;
            Physics.SyncTransforms();
            float start = Time.time;
            while (receiver.Received.Count == 0 && Time.time - start < 2f) yield return null;
            Assert.AreEqual(1, receiver.Received.Count, "伸手停一下應該遞出");
            Assert.GreaterOrEqual(Time.time - start, OfferGesture.HoldSeconds - 0.05f, "不能不到 0.5 秒就遞出");
            Object.Destroy(her.gameObject);
        }

        [UnityTest]
        public IEnumerator Dialogue_PointAtAnOption_AndPullTheTrigger_SendsChooseThroughTheRouter()
        {
            DialogueView view = _root.Dialogue.View;
            var cancel = new CancellationTokenSource();
            Task<int> choice = view.ChooseAsync(new[] { "第一個選項", "第二個選項", "第三個選項" }, cancel.Token);
            yield return null;
            yield return null;
            Assert.IsTrue(_rig.Dialogue.IsVisible, "VR 的對話框應該出現");
            StringAssert.Contains("第二個選項", _rig.Dialogue.ShownText);
            Assert.IsTrue(_rig.DialogueActive);
            Assert.IsFalse(_rig.MoveProvider.enabled, "對話中不能用搖桿走");
            Assert.Less(Vector3.Distance(_rig.Dialogue.transform.position, Head.position), 1.3f, "對話框在眼前");

            Vector3 target = _rig.Dialogue.OptionCenter(1);
            VrTestUtil.PointHand(Right, Head.position + new Vector3(0.15f, -0.25f, 0.1f), target);
            Assert.AreEqual(1, _rig.Dialogue.OptionAt(Right.AimRay), "手把應該指到第二個選項");
            Assert.IsNull(Right.GripDown(), "對話中握把不抓東西");
            Right.TriggerDown();

            IntentResult last = _results.Last();
            Assert.AreEqual(IntentKind.Choose, last.Intent.Kind, "選擇要經過意圖路由器");
            Assert.IsTrue(last.Accepted, last.Reason);
            Assert.AreEqual(1, last.Intent.ChoiceIndex);
            Assert.AreSame(view, last.Intent.Target);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!choice.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(choice.IsCompleted);
            Assert.AreEqual(1, choice.Result);
            yield return null;
            Assert.IsFalse(_rig.Dialogue.IsVisible, "選完之後對話框收掉");
            cancel.Dispose();
        }

        [UnityTest]
        public IEnumerator Dialogue_TriggerOffTheOptions_DoesNotChoose()
        {
            DialogueView view = _root.Dialogue.View;
            var cancel = new CancellationTokenSource();
            Task<int> choice = view.ChooseAsync(new[] { "好", "不要" }, cancel.Token);
            yield return null;
            yield return null;
            VrTestUtil.PointHand(Right, Head.position + Vector3.down * 0.3f, Head.position + Vector3.down * 2f);
            Right.TriggerDown();
            Assert.AreEqual(0, _results.Count, "沒有指到選項時不送出選擇");
            Assert.IsFalse(choice.IsCompleted);
            cancel.Cancel();
            yield return null;
            yield return null;
            cancel.Dispose();
        }

        [UnityTest]
        public IEnumerator Hint_IsShownInTheHeadset_WithoutBlockingMovement()
        {
            _root.Dialogue.View.ShowHint("【自動測試】提示文字", 5f);
            yield return null;
            yield return null;
            Assert.IsTrue(_rig.Dialogue.IsVisible, "只有提示時也要顯示");
            StringAssert.Contains("【自動測試】提示文字", _rig.Dialogue.ShownText);
            Assert.IsFalse(_rig.DialogueActive, "提示不是對話");
            Assert.IsTrue(_rig.MoveProvider.enabled, "只有提示時可以走");
            _root.Dialogue.View.ShowHint(string.Empty, 0f);
        }

        /// <summary>台詞：扳機繼續（用測試專用的對話專案，另外建對話框；和 M4 的測試同一個節點）。</summary>
        [UnityTest]
        public IEnumerator Dialogue_LineInTheHeadset_TriggerContinues()
        {
            var project = Resources.Load<YarnProject>("M4OfferTest/M4OfferTest");
            Assert.IsNotNull(project, "找不到測試用的對話專案");
            var state = new GameState(7, new[] { new EventDefinition { id = "test_vr_line" } });
            EventSession session = state.BeginEvent(state.Events.Events[0]);
            var host = new GameObject("【自動測試】VR 對話").AddComponent<DialogueHost>();
            host.Init(project);
            var head = new GameObject("【自動測試】頭").transform;
            head.position = new Vector3(0f, 1.6f, 0f);
            VrDialoguePanel panel = VrDialoguePanel.Create(null, head, host.View, new InteractionRouter());
            try
            {
                Task run = host.RunAsync(session, null, "Test_NoSelectableOptions");
                float deadline = Time.realtimeSinceStartup + 5f;
                while (!host.View.IsShowingLine && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(host.View.IsShowingLine, "應該出現台詞");
                yield return null; // 台詞出現的那一幀不接受繼續（DialogueView 的規則）
                Assert.IsTrue(panel.IsVisible);
                StringAssert.Contains("選項都不能選", panel.ShownText);
                Assert.Less(Vector3.Distance(panel.transform.position, head.position + Vector3.forward * VrDialoguePanel.Distance), 0.3f);
                Assert.IsTrue(panel.HandleTrigger(new Ray(head.position, Vector3.forward)), "扳機繼續");
                while (!run.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(run.IsCompleted, "對話應該結束");
                yield return null;
                Assert.IsFalse(panel.IsVisible, "對話結束後收掉");
            }
            finally
            {
                session.End();
                Object.Destroy(panel.gameObject);
                Object.Destroy(host.gameObject);
                Object.Destroy(head.gameObject);
            }
        }

        /// <summary>
        /// 搖桿和其他按鍵的綁定也接得上：左手模擬手把的搖桿 → 移動，右手的搖桿 → 轉 30 度，坐著時 A／X → 站起來，
        /// 左手的 B／Y → 打開 VR 選單（2026-12-06 起，原本是手腕面板）。
        /// </summary>
        [UnityTest]
        public IEnumerator SimulatedControllers_SticksMoveAndTurn_PrimaryStands_SecondaryOpensTheMenu()
        {
            var left = InputSystem.AddDevice<XRSimulatedController>();
            InputSystem.SetDeviceUsage(left, UnityEngine.InputSystem.CommonUsages.LeftHand);
            var right = InputSystem.AddDevice<XRSimulatedController>();
            InputSystem.SetDeviceUsage(right, UnityEngine.InputSystem.CommonUsages.RightHand);
            try
            {
                yield return null;
                var idle = new XRSimulatedControllerState();
                idle.Reset();

                // 左搖桿往前推：移動（經過 XRI 的移動元件）
                Vector3 start = Head.position;
                var forward = idle;
                forward.primary2DAxis = new Vector2(0f, 1f);
                InputSystem.QueueStateEvent(left, forward);
                float t0 = Time.time;
                while (VrTestUtil.Flat(Head.position, start) < 0.2f && Time.time - t0 < 2f) yield return null;
                InputSystem.QueueStateEvent(left, idle);
                yield return null;
                yield return null;
                Assert.Greater(VrTestUtil.Flat(Head.position, start), 0.2f, "左手搖桿往前推應該會移動");
                Assert.IsTrue(LocationRoot.CurrentWalkable.Contains(new Vector3(Head.position.x, 0f, Head.position.z), 2e-3f));

                // 右搖桿往右推一下：轉 30 度
                float yaw = VrPlacement.Yaw(Head.rotation);
                var turn = idle;
                turn.primary2DAxis = new Vector2(1f, 0f);
                InputSystem.QueueStateEvent(right, turn);
                t0 = Time.time;
                while (Mathf.Abs(Mathf.DeltaAngle(yaw, VrPlacement.Yaw(Head.rotation))) < 1f && Time.time - t0 < 1f) yield return null;
                InputSystem.QueueStateEvent(right, idle);
                yield return null;
                Assert.AreEqual(30f, Mathf.DeltaAngle(yaw, VrPlacement.Yaw(Head.rotation)), 0.5f, "右手搖桿往右推一次轉 30 度");

                // 坐著時按 A／X：站起來
                SeatSpot seat = Object.FindObjectsByType<SeatSpot>().First(x => x.CanSit(out _));
                Assert.IsTrue(Router.Submit(Intent.Sit(seat)).Accepted);
                InputSystem.QueueStateEvent(right, idle.WithButton(ControllerButton.PrimaryButton, true));
                yield return null;
                yield return null;
                Assert.IsFalse(Router.IsSeated, "A／X 應該站起來");
                InputSystem.QueueStateEvent(right, idle);
                yield return null;

                // 左手 B／Y：打開 VR 選單
                Assert.IsFalse(_rig.Menu.IsOpen);
                InputSystem.QueueStateEvent(left, idle.WithButton(ControllerButton.SecondaryButton, true));
                yield return null;
                yield return null;
                Assert.IsTrue(_rig.Menu.IsOpen, "左手 B／Y 應該打開 VR 選單");
                InputSystem.QueueStateEvent(left, idle);
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(left);
                InputSystem.RemoveDevice(right);
            }
        }

        /// <summary>按鍵綁定真的接得上：用 XRI 的模擬手把（XRSimulatedController）按握把、扳機。</summary>
        [UnityTest]
        public IEnumerator SimulatedController_GripAndTriggerButtons_ReachTheRouter()
        {
            var controller = InputSystem.AddDevice<XRSimulatedController>();
            InputSystem.SetDeviceUsage(controller, UnityEngine.InputSystem.CommonUsages.RightHand);
            try
            {
                yield return null;
                Assert.Greater(Right.Controls.Grip.controls.Count, 0, "右手的握把應該綁到模擬手把");
                GrabHandle strap = NearestStrap();
                Vector3 c = strap.GetComponent<Collider>().bounds.center;
                VrTestUtil.PointHand(Right, c, c + Vector3.forward);

                var state = new XRSimulatedControllerState();
                state.Reset();
                InputSystem.QueueStateEvent(controller, state.WithButton(ControllerButton.GripButton, true));
                yield return null;
                yield return null;
                Assert.IsTrue(strap.IsHeld, "模擬手把按下握把 → 抓住吊環");

                InputSystem.QueueStateEvent(controller, state.WithButton(ControllerButton.GripButton, false));
                yield return null;
                yield return null;
                Assert.IsFalse(strap.IsHeld, "放開握把 → 放開");

                PressButton button = Object.FindObjectsByType<PressButton>().First(b => b.InteractableName == "開門鈕");
                Vector3 b = button.GetComponent<Collider>().bounds.center;
                Vector3 aisle = new Vector3(0f, b.y, b.z);
                VrTestUtil.PointHand(Right, b + (aisle - b).normalized * 0.5f, b);
                InputSystem.QueueStateEvent(controller, state.WithButton(ControllerButton.TriggerButton, true));
                yield return null;
                yield return null;
                Assert.AreEqual(1, button.PressCount, "模擬手把按下扳機 → 按下開門鈕");
                InputSystem.QueueStateEvent(controller, state);
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(controller);
            }
        }
    }
}
