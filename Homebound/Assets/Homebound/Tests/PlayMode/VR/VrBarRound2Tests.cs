using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 吧台第二輪・第一段（第八批 bar1）——VR（假的 XR，頭盔送修中）：
    /// 店長的筆記本（立牌在、內容對、不擋手）、濾紙（另一隻手捏接縫折、放開握把放進濾杯、丟進濾紙桶）、
    /// 接粉杯靠近出粉口就夾上（夾片先張開）、把濾杯在毛巾上抹一下就擦乾淨、從 Leva 的格柵拿拿鐵杯放到沖煮頭下面，
    /// 和「照著筆記本做一杯手沖」：VR 的手一步一步照筆記本上那一步做（每一步先確認筆記本寫的、小箭頭標的就是要做的）。
    /// 手的動作全部經過 VrHand 的握把、扳機、放開；吧台轉 270 度（咖啡廳裡的吧台），搭在離車廂很遠的空地上。
    /// </summary>
    public class VrBarRound2Tests
    {
        const float Step = 1f / 30f;
        const float Yaw = 270f;
        static readonly Vector3 BenchOrigin = new Vector3(0f, 0.9f, 60f);

        GameRoot _root;
        VrPlayerRig _rig;
        BarStation _station;
        CoffeeSettings _coffee;
        BaristaFeel _feel;

        VrHand Right => _rig.RightHand;
        VrHand Left => _rig.LeftHand;
        InteractionRouter Router => _root.Router;
        static Quaternion Facing => Quaternion.Euler(0f, Yaw, 0f);
        static Vector3 Bench(float x, float y, float z) => BenchOrigin + Facing * new Vector3(x, y, z);
        static Vector3 Offset(float x, float y, float z) => Facing * new Vector3(x, y, z);
        BarGuide Guide => _station.Guide;

        IEnumerator LoadScene()
        {
            VrTestUtil.UseDefaultComfort();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return VrTestUtil.LoadVrScene(new FakeXrSession());
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            VrTestUtil.TakeOverPoses(_rig);
            Time.captureDeltaTime = Step;
            _coffee = new CoffeeSettings();
            _feel = new BaristaFeel();
            _station = BarBench.Build(null, BenchOrigin, Facing, Router, _coffee, _feel);
            _station.Haptics = (side, strength, seconds) => _rig.Hand(side).Pulse(strength, seconds);
            StandAt(BaristaLayout.PourOverCenterX);
            Left.transform.SetPositionAndRotation(Bench(BaristaLayout.PourOverCenterX - 0.3f, 0.3f, -0.3f), Facing);
            Right.transform.SetPositionAndRotation(Bench(BaristaLayout.PourOverCenterX + 0.1f, 0.3f, -0.3f), Facing);
            yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (_root != null)
                foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
                    if (_root.Router.HeldIn(side) != null) _root.Router.Submit(Intent.Release(side));
            if (_station != null) UnityEngine.Object.Destroy(_station.gameObject);
            VrTestUtil.RestoreComfort();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        void StandAt(float x) => _rig.Camera.transform.SetPositionAndRotation(Bench(x, 0.7f, -0.45f), Facing);

        IEnumerator Move(VrHand hand, Vector3 position, Quaternion rotation, int frames = 8)
        {
            Vector3 from = hand.transform.position;
            Quaternion fromRotation = hand.transform.rotation;
            for (int i = 1; i <= frames; i++)
            {
                float t = i / (float)frames;
                hand.transform.SetPositionAndRotation(Vector3.Lerp(from, position, t), Quaternion.Slerp(fromRotation, rotation, t));
                yield return null;
            }
        }

        IEnumerator MoveHeld(VrHand hand, Vector3 local, Vector3 target, Quaternion rotation, int frames = 8)
        {
            Quaternion fromRotation = hand.transform.rotation;
            Vector3 from = hand.transform.position + fromRotation * local;
            for (int i = 1; i <= frames; i++)
            {
                float t = i / (float)frames;
                Quaternion r = Quaternion.Slerp(fromRotation, rotation, t);
                hand.transform.SetPositionAndRotation(Vector3.Lerp(from, target, t) - r * local, r);
                yield return null;
            }
        }

        static Vector3 InHand(VrHand hand, Vector3 world) => Quaternion.Inverse(hand.transform.rotation) * (world - hand.transform.position);

        IEnumerator WaitUntil(Func<bool> condition, float gameSeconds, string what)
        {
            for (float t = 0f; t < gameSeconds && !condition(); t += Step) yield return null;
            Assert.IsTrue(condition(), $"{what}（等了遊戲時間 {gameSeconds} 秒）");
        }

        void Grip(VrHand hand, IInteractable expected)
        {
            IntentResult? result = hand.GripDown();
            Assert.IsTrue(result.HasValue, $"{hand.Side}：握把沒有對到任何東西（手邊是 {hand.NearGrabbable?.InteractableName ?? "空的"}）");
            Assert.IsTrue(result.Value.Accepted, result.Value.ToString());
            Assert.AreSame(expected, Router.HeldIn(hand.Side), "握到的應該是 " + expected.InteractableName);
        }

        IEnumerator PutOn(VrHand hand, CarryItem item, ItemSocket socket, int frames = 12)
        {
            Vector3 origin = InHand(hand, item.transform.position);
            yield return MoveHeld(hand, origin, socket.transform.position + Vector3.up * 0.06f, Facing, frames);
            yield return MoveHeld(hand, origin, socket.transform.position + Vector3.up * 0.01f, Facing, 4);
            IntentResult? placed = hand.GripUp();
            Assert.IsTrue(placed.HasValue && placed.Value.Accepted, $"放到 {socket.InteractableName}：{placed}");
            Assert.AreEqual(IntentKind.Offer, placed.Value.Intent.Kind, "旁邊有放置點：放開握把就是放上去");
            Assert.AreSame(item, socket.Occupant);
            yield return null;
        }

        /// <summary>筆記本上這一步寫的（VR 讀的是「怎麼做」那一句）和小箭頭標的東西。</summary>
        void AssertGuideSays(string stepId, Component expectedTarget = null)
        {
            Assert.AreEqual(stepId, Guide.CurrentStep?.id, $"筆記本現在寫的是「{Guide.CurrentStep?.text}」");
            string page = Guide.Stand.RightText.Replace("\n", string.Empty);
            StringAssert.Contains(Guide.CurrentStep.text.Substring(0, 6), page, "筆記本的右頁寫著現在這一步");
            StringAssert.Contains(Guide.CurrentStep.vr.Substring(0, 4), page, "VR 讀的是 VR 的「怎麼做」");
            if (expectedTarget != null) Assert.AreSame(expectedTarget, Guide.CurrentTarget, "小箭頭標的就是要動手的那一樣");
        }

        // ---- 立牌：在、內容對、不擋手 ----

        [UnityTest]
        public IEnumerator Notebook_IsOnTheCounterNextToTheMachine_ShowsTheStep_AndDoesNotBlockHandsOrTools()
        {
            yield return LoadScene();
            Guide.Choose("pour_over");
            yield return null;
            yield return null;
            BarGuideStand stand = Guide.Stand;
            Assert.IsTrue(stand.IsOpen, "筆記本攤開著（字在）");
            Assert.AreEqual(BaristaLayout.GuideStandRight, stand.Slot, "手沖：寫在右邊那一本");
            StringAssert.Contains("一杯手沖", stand.LeftText.Replace("\n", string.Empty));
            StringAssert.Contains("另一隻手伸到濾紙的接縫", stand.RightText.Replace("\n", string.Empty), "VR 的「怎麼做」");
            // 字在筆記本的頁面上：面向站在吧台裡的人、往後仰
            Vector3 pageOrigin = _station.transform.TransformPoint(BarNotebookShape.PageOrigin(BaristaLayout.GuideStandRight));
            Assert.Less(Vector3.Distance(stand.TextRoot.position, pageOrigin), 1e-3f, "字對齊到頁面");
            Vector3 eye = Bench(BaristaLayout.PourOverCenterX, 0.7f, -0.45f);
            Assert.Greater(Vector3.Dot(-stand.TextRoot.forward, (eye - stand.TextRoot.position).normalized), 0.5f, "頁面朝著站在吧台裡的人");
            Assert.IsNull(stand.TextRoot.GetComponentInParent<BarStation>(), "字不在吧台（咖啡廳）底下：咖啡廳裡不放文字元件");

            // 不擋手：筆記本的碰撞體不碰到任何工具、放置點（多留 2 公分），也不在器材前面操作的那一條（離檯面邊緣 0.55 公尺以內）
            var bookColliders = stand.FlipButtons.Concat(stand.CloseButtons).Select(b => b.GetComponent<Collider>()).ToList();
            foreach (Collider book in bookColliders)
            {
                Bounds b = book.bounds;
                b.Expand(0.02f);
                foreach (CarryItem item in _station.GetComponentsInChildren<CarryItem>())
                    Assert.IsFalse(b.Intersects(item.GetComponent<Collider>().bounds), $"筆記本碰到 {item.InteractableName}");
                foreach (ItemSocket socket in _station.Sockets)
                    Assert.IsFalse(b.Intersects(socket.GetComponent<Collider>().bounds), $"筆記本碰到 {socket.InteractableName}");
                Vector3 local = _station.transform.InverseTransformPoint(book.bounds.center);
                Assert.Greater(local.z, 0.55f, $"{book.name}：在檯面的後面（客人那一側），不在操作的範圍");
            }

            // 換做法：Strada 寫在 Strada 那一本
            Guide.Choose("strada");
            yield return null;
            Assert.AreEqual(BaristaLayout.GuideStandStrada, stand.Slot);
            StringAssert.Contains("Strada", stand.LeftText);
            // VR：手伸到頁角扣扳機＝換一種做法（Strada → Leva）
            PressButton flip = stand.FlipButtons[0];
            StandAt(1.2f);
            yield return Move(Right, flip.transform.position + Offset(0f, 0.02f, -0.03f), Quaternion.LookRotation((flip.transform.position - (flip.transform.position + Offset(0f, 0.02f, -0.03f))).normalized, Vector3.up), 10);
            IntentResult? pressed = Right.TriggerDown();
            Assert.IsTrue(pressed.HasValue && pressed.Value.Accepted, $"扣扳機：{pressed}");
            Assert.AreEqual("leva", Guide.Recipe.id, "戳頁角：換到下一種");
            VrTestUtil.AssertXrNotStarted("VR 的筆記本");
        }

        // ---- 濾紙：折、放、丟（兩隻手） ----

        [UnityTest]
        public IEnumerator Filter_FoldWithTheOtherHand_PlaceByLettingGo_NoFilterNoGrounds_TossIntoTheBin()
        {
            yield return LoadScene();
            Guide.Choose("pour_over");
            yield return null;
            AssertGuideSays("fold_filter", _station.Filter);
            Assert.IsFalse(_station.PourOver.CanTakeGrounds(out string why));
            StringAssert.Contains("還沒有濾紙", why, "沒放濾紙不能倒粉");
            // 沒折的放不進去：左手拿著直接放到濾杯上方放開，只是放開（飛回那一疊）
            yield return Move(Left, _station.Filter.transform.position + Offset(0f, 0.03f, -0.05f), Facing, 10);
            Grip(Left, _station.Filter);
            yield return VrBarSteps.CarryTo(Left, _station.Filter.transform, _station.PourOver.FilterSpot.transform.position + Vector3.up * 0.02f, Facing, 14);
            Assert.IsNull(ItemSocket.FindFor(_station.Filter), "沒折：濾杯不收");
            IntentResult? letGo = Left.GripUp();
            Assert.AreEqual(IntentKind.Release, letGo.Value.Intent.Kind);
            yield return WaitUntil(() => _station.Filter.OnStack, 2f, "飛回那一疊");
            // 照筆記本：左手拿、右手捏接縫、左手放進濾杯
            yield return VrBarSteps.FoldAndPlaceFilter(_rig, Router, _station, Facing);
            yield return null;
            Assert.IsTrue(Guide.Run.Done[0] && Guide.Run.Done[1], "筆記本上「折」「放」都打勾了");
            // 粉放進去、假裝沖完（拿起下壺），濾紙連粉拿起來丟掉
            _station.PourOver.AddGrounds(_coffee.pourDoseG, _coffee.grindTarget);
            yield return VrBarSteps.DiscardFilter(_rig, Router, _station, Facing);
            Assert.AreEqual(0f, _station.PourOver.GroundsG);
            Assert.AreEqual(1, _station.FilterBin.Tossed);
            Assert.AreEqual(1, _station.Sound.Count(BarCue.FilterToss));
            VrTestUtil.AssertXrNotStarted("VR 的濾紙");
        }

        // ---- 接粉杯：靠近出粉口就夾上 ----

        [UnityTest]
        public IEnumerator CatchCup_BringItToTheSpout_TheClampOpens_LetGoAndItIsClamped()
        {
            yield return LoadScene();
            StandAt(BaristaLayout.Ek43CenterX);
            Ek43Grinder ek43 = _station.Ek43;
            CatchCup cup = _station.CatchCup;
            ItemSocket clamp = ek43.CatchSpot;
            Assert.IsTrue(ek43.CupClamped);
            yield return Move(Right, cup.transform.position + Offset(0f, 0.03f, -0.08f), Facing, 10);
            Grip(Right, cup);
            Vector3 origin = InHand(Right, cup.transform.position);
            yield return MoveHeld(Right, origin, clamp.transform.position + Offset(0f, -0.05f, -0.30f), Facing, 10);
            yield return null;
            Assert.AreEqual(0f, ek43.ClampAngle, 0.5f, "拿走了：夾片彈回去貼著滑槽");
            // 靠近：夾片先張開
            yield return MoveHeld(Right, origin, clamp.transform.position + Offset(0f, -0.02f, -0.06f), Facing, 10);
            for (int i = 0; i < 6; i++) yield return null;
            Assert.Less(ek43.ClampAngle, -BaristaLayout.Ek43ClampOpenDegrees, "拿著接粉杯靠近：夾片先張開");
            yield return MoveHeld(Right, origin, clamp.transform.position, Facing, 4);
            IntentResult? clamped = Right.GripUp();
            Assert.AreEqual(IntentKind.Offer, clamped.Value.Intent.Kind, "放開握把：夾上");
            Assert.IsTrue(ek43.CupClamped);
            yield return WaitUntil(() => Mathf.Abs(ek43.ClampAngle + BaristaLayout.Ek43ClampOpenDegrees) < 0.2f, 1f, "夾片壓著杯子");
            VrTestUtil.AssertXrNotStarted("VR 的接粉杯");
        }

        // ---- 毛巾：把濾杯在毛巾上抹一下 ----

        static Vector3 HandFor(VrHand hand, Vector3 basket, Quaternion rotation)
        {
            Vector3 local = hand.AttachPoint.localPosition + new Vector3(0f, 0.01f, BaristaLayout.BasketRadius + BaristaLayout.HandleLength * 0.55f);
            return basket - rotation * local;
        }

        [UnityTest]
        public IEnumerator Towel_RubTheEmptyBasketOnTheTowel_CleansIt()
        {
            yield return LoadScene();
            StandAt(1.0f);
            Portafilter p = _station.Portafilters[0];
            // 設定初始狀態：把手在填壓墊上，裡面是用過的粉餅（省掉萃取的步驟）
            Assert.IsTrue(Router.Submit(Intent.Grab(HandSide.Right, p)).Accepted);
            Assert.IsTrue(Router.Submit(Intent.Offer(HandSide.Right, _station.TampMat)).Accepted);
            p.AddGrounds(18f);
            p.ApplyTamp(1f, 0f);
            p.MarkSpent();
            yield return Move(Right, p.transform.position + Offset(0f, -0.012f, -0.11f), Facing, 10);
            Grip(Right, p);
            yield return null;
            // 扳機對著敲渣桶（拿著東西的手扣扳機＝用手上的工具對它做事）……這裡用真的敲：往橫桿敲下去
            Vector3 bar = _station.KnockBox.BarPoint;
            yield return Move(Right, HandFor(Right, bar + Vector3.up * 0.12f, Facing), Facing, 10);
            yield return Move(Right, HandFor(Right, bar + Vector3.up * 0.01f, Facing), Facing, 2);
            yield return null;
            Assert.IsFalse(p.HasGrounds, "敲掉了");
            Assert.IsTrue(p.BasketDirty, "粉碗是濕的");
            // 濾杯在毛巾上來回抹
            Vector3 towel = _station.Towel.WipePoint;
            yield return Move(Right, HandFor(Right, towel + Vector3.up * 0.06f, Facing), Facing, 10);
            for (int i = 0; i < 3 && p.BasketDirty; i++)
            {
                yield return Move(Right, HandFor(Right, towel + Offset(-0.04f, 0.02f, 0f), Facing), Facing, 3);
                yield return Move(Right, HandFor(Right, towel + Offset(0.04f, 0.02f, 0f), Facing), Facing, 3);
            }
            Assert.IsFalse(p.BasketDirty, "抹一下：擦乾淨了");
            Assert.GreaterOrEqual(_station.Towel.Wipes, 1);
            Assert.GreaterOrEqual(_station.Sound.Count(BarCue.TowelWipe), 1);
            VrTestUtil.AssertXrNotStarted("VR 的毛巾");
        }

        // ---- 溫杯格柵：拿鐵杯放到沖煮頭下面 ----

        [UnityTest]
        public IEnumerator WarmerCups_TakeALatteCupFromTheLeva_PutItUnderTheGroup()
        {
            yield return LoadScene();
            StandAt(BaristaLayout.LevaCenterX);
            Cup latte = _station.Cups[BaristaLayout.CupCount + BaristaLayout.MugCount + BaristaLayout.LevaCupCount + BaristaLayout.CappuccinoCupCount];
            StringAssert.StartsWith("拿鐵杯", latte.InteractableName);
            yield return Move(Right, latte.transform.position + Offset(0f, 0.05f, -0.09f), Facing, 12);
            Grip(Right, latte);
            yield return null;
            yield return PutOn(Right, latte, _station.Groups[2].Tray, 16);
            Assert.AreSame(latte, _station.Groups[2].CupOnTray, "拿鐵杯在 Leva 的沖煮頭下面");
            Cup cappa = _station.Cups[BaristaLayout.CupCount + BaristaLayout.MugCount + BaristaLayout.LevaCupCount];
            yield return Move(Left, cappa.transform.position + Offset(0f, 0.05f, -0.10f), Facing, 12);
            Grip(Left, cappa);
            yield return null;
            yield return PutOn(Left, cappa, _station.Groups[3].Tray, 16);
            Assert.AreSame(cappa, _station.Groups[3].CupOnTray, "卡布杯（連杯碟）也放得下");
            VrTestUtil.AssertXrNotStarted("VR 的溫杯格柵");
        }

        // ---- 照著筆記本做一杯手沖（VR） ----

        [UnityTest]
        public IEnumerator FollowTheNotebook_PourOver_WithTwoHands_IsGreat()
        {
            yield return LoadScene();
            Guide.Choose("pour_over");
            yield return null;
            Ek43Grinder ek43 = _station.Ek43;
            PourOverStation pourOver = _station.PourOver;

            // 1–2. 折、放
            AssertGuideSays("fold_filter", _station.Filter);
            yield return VrBarSteps.FoldAndPlaceFilter(_rig, Router, _station, Facing);
            yield return null;

            // 3. 豆子倒進豆倉
            AssertGuideSays("load_beans", _station.BeanCup);
            StandAt(BaristaLayout.Ek43CenterX);
            BeanCup beans = _station.BeanCup;
            yield return Move(Left, beans.transform.position + Offset(0f, 0.03f, -0.08f), Facing, 10);
            Grip(Left, beans);
            yield return null;
            Assert.AreSame(ek43.Hopper, Guide.CurrentTarget, "拿起豆杯：箭頭換到豆倉");
            Vector3 beanMouth = InHand(Left, beans.transform.position + beans.transform.up * BaristaLayout.BeanCupHeight);
            Vector3 hopper = _station.transform.TransformPoint(BaristaLayout.Ek43HopperMouth);
            yield return MoveHeld(Left, beanMouth, hopper + Vector3.up * 0.15f, Facing, 16);
            yield return MoveHeld(Left, beanMouth, hopper + Vector3.up * 0.06f, Facing * Quaternion.AngleAxis(-110f, Vector3.forward), 10);
            yield return WaitUntil(() => !beans.HasBeans, 3f, "豆子倒進豆倉");
            yield return MoveHeld(Left, beanMouth, hopper + Vector3.up * 0.15f, Facing, 8);
            Assert.AreEqual(IntentKind.Release, Left.GripUp().Value.Intent.Kind);
            yield return null;

            // 4. 接粉杯本來就夾著（自己打勾）；5. 轉刻度盤
            AssertGuideSays("set_grind", ek43.Dial);
            Assert.IsTrue(Guide.Run.Done[pourOver != null ? Guide.Recipe.IndexOf("clamp_catch_cup") : 0]);
            HingeControl dial = ek43.Dial;
            yield return Move(Right, dial.GripPoint + Offset(0f, 0f, -0.03f), Facing, 10);
            Grip(Right, dial);
            yield return null;
            float perGrind = BaristaLayout.Ek43DialDegrees / (_coffee.grindMax - _coffee.grindMin);
            float degrees = (_coffee.grindTarget - ek43.Grind) * perGrind;
            Vector3 arm = Right.transform.position - dial.transform.position;
            Quaternion startRotation = Right.transform.rotation;
            for (int i = 1; i <= 12; i++)
            {
                Quaternion turn = Quaternion.AngleAxis(degrees * i / 12f, Offset(0f, 0f, -1f));
                Right.transform.SetPositionAndRotation(dial.transform.position + turn * arm, turn * startRotation);
                yield return null;
            }
            yield return null;
            Assert.AreEqual(_coffee.grindTarget, ek43.Grind, 0.1f);
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0.1f, 0f, -0.2f), Facing, 6);

            // 6. 戳開關
            AssertGuideSays("grind", ek43.Switch);
            Vector3 sw = ek43.Switch.transform.position;
            Quaternion pointing = Facing * Quaternion.Euler(0f, -90f, 0f);
            Right.Refresh();
            Vector3 tip = InHand(Right, Right.PokePoint);
            yield return Move(Right, sw + Offset(0.15f, 0.08f, -0.12f) - pointing * tip, pointing, 10);
            yield return Move(Right, sw + Offset(0.06f, 0f, 0f) - pointing * tip, pointing, 6);
            yield return Move(Right, sw - pointing * tip, pointing, 4);
            yield return null;
            yield return Move(Right, sw + Offset(0.10f, 0f, -0.10f) - pointing * tip, pointing, 6);
            Assert.IsTrue(ek43.On || _station.CatchCup.HasGrounds, "戳到開關：開始磨");
            yield return WaitUntil(() => !ek43.On, 10f, "磨完自己關");

            // 7. 接粉杯倒進濾杯
            yield return null;
            AssertGuideSays("dose_dripper", _station.CatchCup);
            CatchCup catchCup = _station.CatchCup;
            yield return Move(Right, catchCup.transform.position + Offset(0f, 0.03f, -0.08f), Facing, 10);
            Grip(Right, catchCup);
            yield return null;
            StandAt(BaristaLayout.PourOverCenterX);
            Vector3 rim = pourOver.DripperCentre + Vector3.up * (BaristaLayout.DripperRimY - BaristaLayout.DripperBedY);
            Vector3 catchMouth = InHand(Right, catchCup.transform.position + catchCup.transform.up * BaristaLayout.CatchCupHeight);
            yield return MoveHeld(Right, catchMouth, rim + Vector3.up * 0.12f, Facing, 20);
            yield return MoveHeld(Right, catchMouth, rim + Vector3.up * 0.05f, Facing * Quaternion.AngleAxis(110f, Vector3.forward), 10);
            yield return WaitUntil(() => !catchCup.HasGrounds, 3f, "粉倒進濾杯");
            yield return MoveHeld(Right, catchMouth, rim + Vector3.up * 0.15f, Facing, 8);
            Right.GripUp();
            yield return WaitUntil(() => catchCup.Socket == ek43.CatchSpot, 2f, "接粉杯飛回出粉口（夾上）");

            // 8. 下壺本來就在秤上；9. 悶蒸
            yield return null;
            AssertGuideSays("bloom");
            Kettle kettle = _station.Kettle;
            ItemSocket kettleRest = kettle.Socket;
            yield return Move(Right, kettle.transform.position + Offset(0f, 0.09f, -0.13f), Facing, 10);
            Grip(Right, kettle);
            yield return null;
            Vector3 spoutInHand = InHand(Right, kettle.SpoutTip);
            Quaternion Pose(float pitch) => Facing * Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(pitch, 0f, 0f);
            Vector3 Circle(float t) => rim + Offset(Mathf.Cos(t * 3f), 0f, Mathf.Sin(t * 3f)) * ((0.53f + 0.36f * Mathf.Sin(t * 1.7f)) * BaristaLayout.DripperBedRadius) + Vector3.up * 0.08f;
            yield return MoveHeld(Right, spoutInHand, rim + Vector3.up * 0.08f, Pose(0f), 16);
            float time = 0f;
            yield return MoveHeld(Right, spoutInHand, Circle(0f), Pose(38f), 8);
            for (; time < 30f && (pourOver.Brew == null || pourOver.Brew.PouredG < 38f); time += Step)
            {
                Right.transform.SetPositionAndRotation(Circle(time) - Pose(38f) * spoutInHand, Pose(38f));
                yield return null;
            }
            yield return MoveHeld(Right, spoutInHand, kettle.SpoutTip, Pose(0f), 8);
            yield return WaitUntil(() => Guide.CurrentStep.id == "pour", 15f, "停下來等：筆記本的「悶蒸」打勾");

            // 10. 繞圈注到 240
            AssertGuideSays("pour");
            yield return MoveHeld(Right, spoutInHand, Circle(time), Pose(38f), 8);
            for (int i = 0; i < 5000 && Guide.CurrentStep.id == "pour"; i++, time += Step)
            {
                Right.transform.SetPositionAndRotation(Circle(time) - Pose(38f) * spoutInHand, Pose(38f));
                yield return null;
            }
            yield return MoveHeld(Right, spoutInHand, kettle.SpoutTip, Pose(0f), 8);
            yield return PutOn(Right, kettle, kettleRest);

            // 11. 等滴完
            AssertGuideSays("drain");
            yield return WaitUntil(() => Guide.CurrentStep.id != "drain", 140f, "滴完");

            // 12. 下壺倒進馬克杯
            AssertGuideSays("pour_to_cup", _station.Server);
            Server server = _station.Server;
            Cup mug = _station.Cups[BaristaLayout.CupCount];
            yield return Move(Right, server.transform.position + Offset(0f, 0.06f, -0.12f), Facing, 10);
            Grip(Right, server);
            yield return null;
            Vector3 serverBase = InHand(Right, server.transform.position);
            Vector3 lip = InHand(Right, server.transform.position + server.transform.up * BaristaLayout.ServerHeight);
            Vector3 mugMouth = mug.transform.position + Vector3.up * mug.Height;
            yield return MoveHeld(Right, serverBase, server.transform.position + Offset(0f, 0.02f, -0.16f), Facing, 8);
            yield return MoveHeld(Right, lip, mugMouth + Vector3.up * 0.10f, Facing, 12);
            yield return MoveHeld(Right, lip, mugMouth + Vector3.up * 0.04f, Facing * Quaternion.AngleAxis(70f, Vector3.forward), 10);
            yield return WaitUntil(() => !server.HasDrink, 10f, "下壺倒空");
            yield return MoveHeld(Right, lip, mugMouth + Vector3.up * 0.12f, Facing, 8);
            Right.GripUp();
            yield return WaitUntil(() => server.Socket == pourOver.ScaleSpot, 2f, "下壺飛回秤上");

            // 13. 出杯
            AssertGuideSays("serve", mug);
            Cup served = null;
            _station.Served += (_, c) => served = c;
            yield return Move(Left, mug.transform.position + Offset(0f, 0.04f, -0.09f), Facing, 10);
            Grip(Left, mug);
            yield return null;
            yield return PutOn(Left, mug, _station.ServingSpots[0].Socket, 16);
            Assert.AreSame(mug, served);

            // 14. 丟濾紙
            AssertGuideSays("discard_filter", _station.Filter);
            yield return VrBarSteps.DiscardFilter(_rig, Router, _station, Facing);
            yield return null;
            Assert.IsTrue(Guide.Run.Complete, "照著筆記本做完了");
            StringAssert.Contains("這一杯做好了", Guide.Stand.RightText);
            Assert.AreEqual(DrinkKind.PourOver, served.Result.Kind);
            Assert.AreEqual(DrinkGrade.Great, served.Result.Grade, served.Result.ToString());
            Debug.Log($"[VR 照著筆記本・手沖] {served.Result}");
            VrTestUtil.AssertXrNotStarted("VR 照著筆記本做手沖");
        }
    }
}
