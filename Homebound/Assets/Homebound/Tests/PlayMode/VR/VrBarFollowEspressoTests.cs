using System;
using System.Collections;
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
    /// 吧台第二輪・第一段（第八批 bar1）——VR（假的 XR）照著店長的筆記本做兩條義式：Strada、Leva 各一杯。
    /// 每一步先確認筆記本寫的、小箭頭標的就是要做的那一樣，再用兩隻手照做（握把、放開、轉、撥、拉）。
    /// 第一杯的把手本來就是空的、乾淨的：「敲掉粉餅」「擦粉碗」兩步會自己打勾（VR 的敲和擦在 <see cref="VrBarRound2Tests"/> 做過）。
    /// 另外一個短的：接粉杯拿下來（沒夾）時戳開關，粉灑掉（和桌面的 BarRound2PlayTests 同一件事，VR 的手做）。
    /// 吧台轉 270 度（咖啡廳裡的吧台），搭在離車廂很遠的空地上；把手的動作和 <see cref="VrBaristaTests"/> 一樣。
    /// </summary>
    public class VrBarFollowEspressoTests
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

        IEnumerator LoadScene(float standX)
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
            StandAt(standX);
            Left.transform.SetPositionAndRotation(Bench(standX - 0.2f, 0.3f, -0.3f), Facing);
            Right.transform.SetPositionAndRotation(Bench(standX + 0.2f, 0.3f, -0.3f), Facing);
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

        Vector3 ToWorld(Vector3 barLocal) => _station.transform.TransformPoint(barLocal);

        float BarX(Vector3 world) => _station.transform.InverseTransformPoint(world).x;

        // ---- 手的動作 ----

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

        IEnumerator Move(VrHand hand, Vector3 position, int frames = 8) => Move(hand, position, Facing, frames);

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

        // ---- 把手（和 VrBaristaTests 一樣的手法） ----

        /// <summary>拿著把手（手的旋轉是 rotation）時，要讓濾杯在 basket，手要在哪裡。</summary>
        static Vector3 HandFor(VrHand hand, Vector3 basket, Quaternion rotation)
        {
            Vector3 local = hand.AttachPoint.localPosition + new Vector3(0f, 0.01f, BaristaLayout.BasketRadius + BaristaLayout.HandleLength * 0.55f);
            return basket - rotation * local;
        }

        /// <summary>握住插在沖煮頭上的把手、轉到左邊、拉開。回來時把手在右手上。</summary>
        IEnumerator TakeOffGroup(EspressoGroup group, Portafilter portafilter)
        {
            Vector3 seat = group.SeatPoint;
            yield return Move(Right, seat + Offset(0f, -0.012f, -0.11f), 10);
            Grip(Right, portafilter);
            yield return null;
            yield return null;
            Quaternion left = Facing * Quaternion.AngleAxis(_feel.groupLockDegrees, Vector3.up);
            yield return Move(Right, seat + left * new Vector3(0f, -0.012f, -0.13f), left);
            yield return Move(Right, seat + left * new Vector3(0f, -0.10f, -0.45f), left);
            Assert.IsNull(portafilter.HoveringAt, "轉開、拉下來了");
            Assert.IsNull(group.Loaded);
            yield return Move(Right, Right.transform.position, Facing, 4);
        }

        /// <summary>右手拿著把手，放到放置點上（靠近、放開握把）。</summary>
        IEnumerator PutPortafilterOn(ItemSocket socket)
        {
            yield return Move(Right, HandFor(Right, socket.transform.position + Vector3.up * 0.06f, Facing), 10);
            yield return Move(Right, HandFor(Right, socket.transform.position, Facing), 4);
            IntentResult? placed = Right.GripUp();
            Assert.IsTrue(placed.HasValue && placed.Value.Accepted, $"放到 {socket.InteractableName}：{placed}");
            Assert.AreEqual(IntentKind.Offer, placed.Value.Intent.Kind, "旁邊有放置點：放開握把就是放上去");
            yield return null;
        }

        IEnumerator PickUpPortafilter(Portafilter portafilter)
        {
            yield return Move(Right, portafilter.transform.position + Offset(0f, -0.012f, -0.11f), 10);
            Grip(Right, portafilter);
            yield return null;
        }

        /// <summary>右手拿著把手，從左邊靠近沖煮頭（吸住）、轉到正前方（鎖緊）、放開握把。</summary>
        IEnumerator LockInto(EspressoGroup group, Portafilter portafilter)
        {
            Vector3 seat = group.SeatPoint;
            Quaternion left = Facing * Quaternion.AngleAxis(_feel.groupLockDegrees, Vector3.up);
            yield return Move(Right, HandFor(Right, seat + Vector3.down * 0.15f, left), left, 10);
            yield return Move(Right, HandFor(Right, seat, left), left);
            Assert.AreSame(group, portafilter.HoveringAt, "靠近沖煮頭：吸住了");
            yield return Move(Right, HandFor(Right, seat, Facing), Facing, 10);
            yield return null;
            IntentResult? placed = Right.GripUp();
            Assert.IsTrue(placed.HasValue && placed.Value.Accepted);
            yield return null;
            Assert.AreSame(portafilter, group.Loaded);
            Assert.IsTrue(group.Locked, "轉到底：鎖好了");
            yield return Move(Right, Right.transform.position + Offset(0.1f, 0f, -0.2f), Facing, 6);
        }

        // ---- 兩台一樣的前半段 ----

        /// <summary>
        /// 第 1–7 步：卸下把手、（乾淨的：敲渣、擦粉碗自己打勾）、放上磨豆機磨、填壓、裝回去、拿溫杯區的杯子放到沖煮頭下面。
        /// 每一步先看筆記本寫的、箭頭標的。
        /// </summary>
        IEnumerator UpToTheCupUnderTheGroup(Action<Portafilter, EspressoGroup, Cup> done)
        {
            // 1. 卸下把手（筆記本標的那一支）
            Portafilter portafilter = Guide.CurrentTarget != null ? Guide.CurrentTarget.GetComponent<Portafilter>() : null;
            Assert.IsNotNull(portafilter, $"第一步：箭頭標的是一支把手（標的是 {Guide.CurrentTarget}）");
            AssertGuideSays("unlock_portafilter", portafilter);
            EspressoGroup group = portafilter.SeatedIn;
            Assert.IsNotNull(group, "一開始把手裝在沖煮頭上");
            Assert.AreEqual(Guide.Recipe.machine, group.SourceName, "標的是這一台的把手");
            StandAt(BarX(group.SeatPoint));
            yield return TakeOffGroup(group, portafilter);

            // 2–3. 把手本來就是空的、乾淨的：「敲掉粉餅」「擦粉碗」自己打勾。4. 放上磨豆機的把手架，等它磨到 18 公克
            yield return null;
            Assert.IsTrue(Guide.Run.Done[Guide.Recipe.IndexOf("knock_puck")], "乾淨的把手：敲渣自己打勾");
            AssertGuideSays("grind_dose", _station.Grinder.Fork);
            StandAt(BaristaLayout.GrinderCenterX);
            yield return PutPortafilterOn(_station.Grinder.Fork);
            yield return WaitUntil(() => !_station.Grinder.Grinding && portafilter.DoseG > 1f, 12f, "磨到設定的克數");
            Assert.AreEqual(_coffee.espressoDoseG, portafilter.DoseG, 0.05f, "磨豆機的數字停在 18.0");

            // 5. 放到填壓墊（吧台第二輪：「填壓」拆成兩步）：拿回來 → 放到填壓墊
            yield return null;
            AssertGuideSays("put_on_mat", portafilter);
            yield return PickUpPortafilter(portafilter);
            Assert.AreSame(_station.TampMat, Guide.CurrentTarget, "拿著把手：箭頭換到填壓墊");
            yield return PutPortafilterOn(_station.TampMat);
            // 6. 填壓：左手拿填壓器 → 垂直往下壓到底再提起來 → 放回去
            yield return null;
            Tamper tamper = _station.Tamper;
            AssertGuideSays("tamp", tamper);
            yield return Move(Right, Right.transform.position + Offset(0.15f, 0f, -0.1f), Facing, 6);
            yield return Move(Left, tamper.transform.position + Offset(0f, 0.07f, -0.02f), 10);
            Grip(Left, tamper);
            yield return null;
            Vector3 face = Facing * (Left.AttachPoint.localPosition + new Vector3(0f, -0.075f, 0.04f));
            Vector3 rim = portafilter.transform.position;
            yield return Move(Left, rim + Vector3.up * 0.04f - face, 10);
            yield return Move(Left, rim + Vector3.down * (_feel.tampDepthMeters + 0.004f) - face, 12);
            yield return Move(Left, rim + Vector3.up * 0.06f - face);
            Assert.IsTrue(portafilter.Tamped, "壓好了");
            yield return Move(Left, ToWorld(BaristaLayout.TamperHome) - face, 10);
            IntentResult? back = Left.GripUp();
            Assert.AreEqual(IntentKind.Offer, back.Value.Intent.Kind, "填壓器放回原位");
            yield return Move(Left, Left.transform.position + Offset(-0.15f, 0f, -0.15f), Facing, 6);

            // 6. 裝回沖煮頭、轉緊
            yield return null;
            AssertGuideSays("lock_portafilter", portafilter);
            yield return PickUpPortafilter(portafilter);
            StandAt(BarX(group.SeatPoint));
            yield return LockInto(group, portafilter);

            // 7. 溫杯區（機器頂上）拿一個杯子，放到沖煮頭正下方
            yield return null;
            Cup cup = Guide.CurrentTarget != null ? Guide.CurrentTarget.GetComponent<Cup>() : null;
            Assert.IsNotNull(cup, $"箭頭標的是溫杯區的一個杯子（標的是 {Guide.CurrentTarget}）");
            AssertGuideSays("cup_under_group", cup);
            Assert.Greater(cup.transform.position.y, BenchOrigin.y + BaristaLayout.TrayY + 0.2f, "杯子在機器頂上");
            // 手伸到杯子上（Leva 的濃縮杯在後排、前排是卡布杯和拿鐵杯：手停在前面的話，最近的是前排的杯子）
            yield return Move(Left, cup.transform.position + Offset(0f, 0.03f, 0f), 12);
            Grip(Left, cup);
            yield return null;
            Assert.AreSame(group.Tray, Guide.CurrentTarget, "拿起杯子：箭頭換到沖煮頭下面");
            yield return MoveHeld(Left, InHand(Left, cup.transform.position), cup.transform.position + Offset(0f, 0.05f, -0.35f), Facing, 10);
            yield return PutOn(Left, cup, group.Tray, 14);
            Assert.AreSame(cup, group.CupOnTray);
            yield return Move(Left, Left.transform.position + Offset(-0.2f, 0f, -0.2f), Facing, 6);
            done(portafilter, group, cup);
        }

        IEnumerator Serve(Cup cup)
        {
            yield return null;
            AssertGuideSays("serve", cup);
            yield return Move(Left, cup.transform.position + Offset(0f, 0.02f, -0.05f), 10);
            Grip(Left, cup);
            yield return null;
            ItemSocket spot = _station.ServingSpots[0].Socket;
            Assert.AreSame(spot, Guide.CurrentTarget, "拿起杯子：箭頭換到杯墊");
            yield return MoveHeld(Left, InHand(Left, cup.transform.position), cup.transform.position + Offset(0f, 0.08f, -0.2f), Facing, 8);
            yield return PutOn(Left, cup, spot, 16);
        }

        // ---- 測試 ----

        [UnityTest]
        public IEnumerator CatchCup_TakenOffTheSpout_PokeTheSwitch_TheGroundsSpill()
        {
            yield return LoadScene(BaristaLayout.Ek43CenterX);
            Ek43Grinder ek43 = _station.Ek43;
            CatchCup cup = _station.CatchCup;
            Assert.IsTrue(ek43.CupClamped, "一開始接粉杯夾在出粉口");
            // 右手把接粉杯拿下來、拿在旁邊（在半空中放開的話會飛回出粉口夾上，所以一直拿著）
            yield return Move(Right, cup.transform.position + Offset(0f, 0.03f, -0.08f), Facing, 10);
            Grip(Right, cup);
            yield return MoveHeld(Right, InHand(Right, cup.transform.position), cup.transform.position + Offset(0.12f, 0.08f, -0.30f), Facing, 10);
            Assert.IsFalse(ek43.CupClamped, "拿下來了");
            ek43.AddBeans(6f);
            // 左手的食指戳機身右側的開關
            Vector3 sw = ek43.Switch.transform.position;
            Quaternion pointing = Facing * Quaternion.Euler(0f, -90f, 0f);
            Left.Refresh();
            Vector3 tip = InHand(Left, Left.PokePoint);
            yield return Move(Left, sw + Offset(0.15f, 0.08f, -0.12f) - pointing * tip, pointing, 10);
            yield return Move(Left, sw + Offset(0.06f, 0f, 0f) - pointing * tip, pointing, 6);
            yield return Move(Left, sw - pointing * tip, pointing, 4);
            yield return null;
            yield return Move(Left, sw + Offset(0.10f, 0f, -0.10f) - pointing * tip, pointing, 6);
            Assert.IsTrue(ek43.On || ek43.SpilledG > 0f, "戳到開關：開始磨");
            yield return WaitUntil(() => !ek43.On, 6f, "磨完自己關");
            Assert.AreEqual(6f, ek43.SpilledG, 0.01f, "沒夾杯子：粉灑掉了");
            Assert.AreEqual(0f, cup.GroundsG, 1e-3f, "拿在手上的接粉杯沒接到");
            VrTestUtil.AssertXrNotStarted("VR：沒夾接粉杯就開機");
        }

        [UnityTest]
        public IEnumerator FollowTheNotebook_Strada_WithTwoHands_IsGood()
        {
            yield return LoadScene(BaristaLayout.StradaCenterX);
            Guide.Choose("strada");
            yield return null;
            Cup served = null;
            _station.Served += (_, c) => served = c;

            Portafilter portafilter = null;
            EspressoGroup group = null;
            Cup cup = null;
            yield return UpToTheCupUnderTheGroup((p, g, c) => { portafilter = p; group = g; cup = c; });

            // 8. 握住撥桿往左撥（直接撥到底）
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            AssertGuideSays("brew", paddle);
            Vector3 pivot = paddle.transform.position;
            Vector3 arm = paddle.GripPoint - pivot;
            yield return Move(Right, paddle.GripPoint, 10);
            Grip(Right, paddle);
            yield return null;
            yield return Move(Right, pivot + Quaternion.AngleAxis(_feel.paddleMaxDegrees + 5f, Vector3.up) * arm, 12);
            yield return null;

            // 9. 看小螢幕上的克數，36 公克左右撥回去
            AssertGuideSays("stop_shot", paddle);
            yield return WaitUntil(() => cup.LiquidG >= _coffee.espressoYieldG - 1.2f, 60f, "接到 36 公克左右");
            yield return Move(Right, pivot + arm, 6);
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0.15f, 0f, -0.2f), Facing, 6);
            yield return WaitUntil(() => Guide.CurrentStep?.id == "serve", 6f, "萃取結束：筆記本換到「出杯」");

            // 10. 出杯
            yield return Serve(cup);
            yield return null;
            Assert.IsNotNull(served, "放到杯墊上了");
            Assert.IsTrue(Guide.Run.Complete, "照著筆記本做完了（收拾那一步可以不做）");
            StringAssert.Contains("這一杯做好了", Guide.Stand.RightText);
            Assert.AreEqual(DrinkKind.Espresso, served.Result.Kind);
            Assert.GreaterOrEqual((int)served.Result.Grade, (int)DrinkGrade.Good, served.Result.ToString());
            Debug.Log($"[VR 照著筆記本・Strada] {served.Result}");
            VrTestUtil.AssertXrNotStarted("VR 照著筆記本做 Strada");
        }

        [UnityTest]
        public IEnumerator FollowTheNotebook_Leva_WithTwoHands_IsGood()
        {
            yield return LoadScene(BaristaLayout.LevaCenterX);
            Guide.Choose("leva");
            yield return null;
            Cup served = null;
            _station.Served += (_, c) => served = c;

            Portafilter portafilter = null;
            EspressoGroup group = null;
            Cup cup = null;
            yield return UpToTheCupUnderTheGroup((p, g, c) => { portafilter = p; group = g; cup = c; });

            // 8. 握住拉霸往下拉到底，停幾秒（預浸）
            LevaLever lever = group.transform.parent.Find(group.GroupName + " 的拉霸").GetComponent<LevaLever>();
            HingeControl hinge = lever.Hinge;
            AssertGuideSays("pull_lever");
            Assert.AreSame(hinge.gameObject, Guide.CurrentTarget.gameObject, "箭頭標的是拉霸");
            Vector3 pivot = hinge.transform.position;
            Vector3 arm = hinge.GripPoint - pivot;
            Vector3 axis = hinge.transform.parent.TransformDirection(Vector3.left);
            yield return Move(Right, hinge.GripPoint, 10);
            Grip(Right, hinge);
            yield return null;
            yield return Move(Right, pivot + Quaternion.AngleAxis(_feel.leverDownDegrees, axis) * arm, 12);
            yield return null;
            Assert.IsTrue(lever.HeldDown, "拉到底了");
            AssertGuideSays("release_lever");
            Assert.AreSame(hinge.gameObject, Guide.CurrentTarget.gameObject, "箭頭還是標著拉霸");
            for (float t = 0f; t < 4f; t += Step) yield return null;

            // 9. 放開握把：彈簧把拉霸帶回去、把咖啡推出來
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0.2f, 0f, -0.2f), Facing, 6);

            // 10. 看小螢幕上的克數，36 公克左右把杯子拿走
            yield return null;
            AssertGuideSays("take_cup");
            yield return WaitUntil(() => cup.LiquidG >= _coffee.espressoYieldG - 1.2f, 60f, "接到 36 公克左右");
            Assert.AreSame(cup, Guide.CurrentTarget, "箭頭標著沖煮頭下面那一杯");
            yield return Move(Left, cup.transform.position + Offset(0f, 0.02f, -0.05f), 6);
            Grip(Left, cup);
            yield return MoveHeld(Left, InHand(Left, cup.transform.position), cup.transform.position + Offset(0f, 0.08f, -0.2f), Facing, 8);
            yield return WaitUntil(() => Guide.CurrentStep?.id == "serve", 3f, "拿走了：筆記本換到「出杯」");

            // 11. 出杯（杯子已經在左手上）
            ItemSocket spot = _station.ServingSpots[0].Socket;
            AssertGuideSays("serve", spot);
            yield return PutOn(Left, cup, spot, 16);
            yield return null;
            Assert.IsNotNull(served, "放到杯墊上了");
            Assert.IsTrue(Guide.Run.Complete, "照著筆記本做完了（收拾那一步可以不做）");
            StringAssert.Contains("這一杯做好了", Guide.Stand.RightText);
            Assert.AreEqual(DrinkKind.Espresso, served.Result.Kind);
            Assert.GreaterOrEqual((int)served.Result.Grade, (int)DrinkGrade.Good, served.Result.ToString());
            Debug.Log($"[VR 照著筆記本・Leva] {served.Result}");
            VrTestUtil.AssertXrNotStarted("VR 照著筆記本做 Leva");
        }
    }
}
