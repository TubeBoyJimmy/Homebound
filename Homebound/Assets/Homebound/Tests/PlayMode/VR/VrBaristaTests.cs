using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Passengers;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 咖啡吧台用 VR 的手操作（DESIGN.md §5 M5 第五批）：假的 XR、測試自己移動兩隻手，走過一杯義式的每一個動作——
    /// 把手從沖煮頭轉下來、放上磨豆機、填壓、插回沖煮頭轉緊、放杯子、撥撥桿、敲渣、出杯。
    /// 手的動作全部經過 VrHand 公開的按鍵方法和意圖路由器；吧台搭在離車廂很遠的空地上，不會抓到吊環。
    /// 時間用固定的步進（每一幀 1/30 秒）。
    /// 同一組測試跑兩次：吧台不轉，和轉 270 度（咖啡廳裡的吧台，<c>CafeSpec.BarYaw</c>）。手的走位（位置的偏移、手的旋轉）
    /// 全部寫在吧台座標裡、再乘上吧台的朝向（<see cref="Facing"/>）——機構不能偷用世界座標的方向。
    /// </summary>
    [TestFixture(0f)]
    [TestFixture(270f)]
    public class VrBaristaTests
    {
        const float Step = 1f / 30f;
        static readonly Vector3 BenchOrigin = new Vector3(0f, 0.9f, 60f);
        /// <summary>吧台轉幾度：同一組測試跑兩次，不轉和轉 270 度（咖啡廳裡的吧台，<c>CafeSpec.BarYaw</c>）。</summary>
        readonly float _yaw;

        public VrBaristaTests(float yaw)
        {
            _yaw = yaw;
        }

        /// <summary>吧台的朝向。手的旋轉寫成「吧台座標裡的旋轉」，乘上這個就是世界座標的旋轉（站在吧台裡、面向吧台）。</summary>
        Quaternion Facing => Quaternion.Euler(0f, _yaw, 0f);

        /// <summary>吧台座標 → 世界座標（吧台可能是轉過的）。</summary>
        Vector3 Bench(float x, float y, float z) => BenchOrigin + Facing * new Vector3(x, y, z);

        /// <summary>吧台座標裡的一段偏移（+X 操作者的右手邊、+Y 往上、+Z 往客人那邊）→ 世界座標的偏移。</summary>
        Vector3 Offset(float x, float y, float z) => Facing * new Vector3(x, y, z);

        GameRoot _root;
        VrPlayerRig _rig;
        BarStation _station;
        CoffeeSettings _coffee;
        BaristaFeel _feel;

        VrHand Right => _rig.RightHand;
        VrHand Left => _rig.LeftHand;
        InteractionRouter Router => _root.Router;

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
            _station = BarBench.Build(null, BenchOrigin, Quaternion.Euler(0f, _yaw, 0f), Router, _coffee, _feel);
            _station.Haptics = (side, strength, seconds) => _rig.Hand(side).Pulse(strength, seconds);
            _rig.Camera.transform.SetPositionAndRotation(Bench(1.0f, 0.7f, -0.45f), Facing);
            Left.transform.SetPositionAndRotation(Bench(0.8f, 0.3f, -0.3f), Facing);
            Right.transform.SetPositionAndRotation(Bench(1.2f, 0.3f, -0.3f), Facing);
            yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            // 測試中途失敗時手上可能還握著東西：先放開，再把吧台刪掉
            if (_root != null)
                foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
                    if (_root.Router.HeldIn(side) != null) _root.Router.Submit(Intent.Release(side));
            if (_station != null) UnityEngine.Object.Destroy(_station.gameObject);
            VrTestUtil.RestoreComfort();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        // ---- 手的動作 ----

        /// <summary>把手用 frames 幀移到 position（和 rotation）。</summary>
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

        /// <summary>把手移到 position，手的旋轉和吧台同一個朝向（手背朝上、指向吧台裡面）。</summary>
        IEnumerator Move(VrHand hand, Vector3 position, int frames = 8) => Move(hand, position, Facing, frames);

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

        /// <summary>拿著把手（手的旋轉是 rotation）時，要讓濾杯在 basket，手要在哪裡。</summary>
        static Vector3 HandFor(Portafilter portafilter, VrHand hand, Vector3 basket, Quaternion rotation)
        {
            // 濾杯相對於手的位置：拿東西的位置（手前面 5 公分）＋握的偏移
            Vector3 local = hand.AttachPoint.localPosition + new Vector3(0f, 0.01f, BaristaLayout.BasketRadius + BaristaLayout.HandleLength * 0.55f);
            return basket - rotation * local;
        }

        /// <summary>握住插在沖煮頭上的把手、轉到左邊、拉開。回來時把手在右手上、沒有被吸住。</summary>
        IEnumerator TakeOffGroup(EspressoGroup group, Portafilter portafilter)
        {
            Vector3 seat = group.SeatPoint;
            yield return Move(Right, seat + Offset(0f, -0.012f, -0.11f));
            Grip(Right, portafilter);
            // 把手的位置在 LateUpdate 才被沖煮頭帶住：等兩幀再看
            yield return null;
            yield return null;
            Assert.AreSame(group, portafilter.HoveringAt, "握住了，但還裝在沖煮頭上");
            Assert.Less(Vector3.Distance(portafilter.transform.position, seat), 1e-3f);
            Assert.AreEqual(_feel.groupLockDegrees, portafilter.HoverTwist, 0.5f, "現在是鎖緊的角度");
            // 直接往外拉：鎖著，拉不下來
            yield return Move(Right, seat + Offset(0f, -0.012f, -0.45f));
            Assert.AreSame(group, portafilter.HoveringAt, "沒轉開之前拉不下來");
            // 握柄轉到左邊（手繞著沖煮頭轉 40 度；吧台座標裡往左轉，再乘上吧台的朝向）
            Quaternion left = Facing * Quaternion.AngleAxis(_feel.groupLockDegrees, Vector3.up);
            yield return Move(Right, seat + left * new Vector3(0f, -0.012f, -0.13f), left);
            Assert.AreEqual(0f, portafilter.HoverTwist, 1f, "轉開了");
            Assert.AreSame(group, portafilter.HoveringAt, "轉開了但還沒拉開");
            // 拉開
            yield return Move(Right, seat + left * new Vector3(0f, -0.10f, -0.45f), left);
            Assert.IsNull(portafilter.HoveringAt, "拉開了");
            Assert.IsNull(group.Loaded);
            yield return null;
            Assert.AreSame(Right.AttachPoint, portafilter.transform.parent, "跟著手走");
        }

        /// <summary>右手拿著把手，放到一般的放置點上（靠近、放開握把）。</summary>
        IEnumerator PutPortafilterOn(ItemSocket socket, Portafilter portafilter)
        {
            yield return Move(Right, HandFor(portafilter, Right, socket.transform.position + Vector3.up * 0.06f, Facing));
            yield return Move(Right, HandFor(portafilter, Right, socket.transform.position, Facing), 4);
            IntentResult? placed = Right.GripUp();
            Assert.IsTrue(placed.HasValue && placed.Value.Accepted);
            Assert.AreEqual(IntentKind.Offer, placed.Value.Intent.Kind, "旁邊有放置點：放開握把就是放上去");
            Assert.AreSame(portafilter, socket.Occupant);
            yield return null;
        }

        /// <summary>右手從放置點上握起把手。</summary>
        IEnumerator PickUpPortafilter(Portafilter portafilter)
        {
            yield return Move(Right, portafilter.transform.position + Offset(0f, -0.012f, -0.11f));
            Grip(Right, portafilter);
            yield return null;
        }

        /// <summary>右手拿著把手，從左邊靠近沖煮頭（吸住）、轉到正前方（鎖緊）、放開握把。</summary>
        IEnumerator LockInto(EspressoGroup group, Portafilter portafilter)
        {
            Vector3 seat = group.SeatPoint;
            Quaternion left = Facing * Quaternion.AngleAxis(_feel.groupLockDegrees, Vector3.up);
            int pulsesBefore = Right.PulseCount;
            yield return Move(Right, HandFor(portafilter, Right, seat + Vector3.down * 0.15f, left), left);
            Assert.IsNull(portafilter.HoveringAt, "還沒靠近");
            yield return Move(Right, HandFor(portafilter, Right, seat, left), left);
            Assert.AreSame(group, portafilter.HoveringAt, "靠近沖煮頭：吸住了（還在手上）");
            Assert.AreSame(portafilter, Router.HeldIn(HandSide.Right));
            Assert.AreEqual(0f, portafilter.HoverTwist, 1.5f, "握柄在左邊：還沒鎖");
            Assert.Greater(Right.PulseCount, pulsesBefore, "吸住時震一下");
            // 手往右繞到正前方
            int pulsesSeated = Right.PulseCount;
            yield return Move(Right, HandFor(portafilter, Right, seat, Facing), Facing, 10);
            yield return null;
            Assert.AreEqual(_feel.groupLockDegrees, portafilter.HoverTwist, 0.5f, "轉到底：鎖緊");
            Assert.Greater(Right.PulseCount, pulsesSeated, "鎖緊時震一下");
            Assert.Less(Vector3.Distance(portafilter.transform.position, seat), 1e-3f, "位置被沖煮頭帶住");
            IntentResult? placed = Right.GripUp();
            Assert.IsTrue(placed.HasValue && placed.Value.Accepted);
            Assert.AreEqual(IntentKind.Offer, placed.Value.Intent.Kind);
            yield return null;
            Assert.AreSame(portafilter, group.Loaded);
            Assert.IsTrue(group.Locked, "自己轉到底的：放開就已經鎖好了");
        }

        // ---- 測試 ----

        [UnityTest]
        public IEnumerator OneEspresso_WithTwoHands_FromTheGroupToTheServingSpot()
        {
            yield return LoadScene();
            EspressoGroup group = _station.Groups[0];
            Portafilter portafilter = _station.Portafilters[0];
            Cup cup = _station.Cups[0];
            Tamper tamper = _station.Tamper;
            yield return WaitUntil(() => group.Locked, 2f, "一開始把手鎖著");

            // 1. 把手從沖煮頭轉下來，放上磨豆機
            yield return TakeOffGroup(group, portafilter);
            yield return PutPortafilterOn(_station.Grinder.Fork, portafilter);
            yield return WaitUntil(() => !_station.Grinder.Grinding && portafilter.DoseG > 1f, 10f, "磨到設定的克數");
            Assert.AreEqual(_coffee.espressoDoseG, portafilter.DoseG, 0.01f);

            // 2. 放到填壓墊，左手拿填壓器往下壓
            yield return PickUpPortafilter(portafilter);
            yield return PutPortafilterOn(_station.TampMat, portafilter);
            yield return Move(Right, Bench(1.3f, 0.3f, -0.3f));
            yield return Move(Left, tamper.transform.position + Offset(0f, 0.07f, -0.02f));
            Grip(Left, tamper);
            yield return null;
            // 填壓器壓粉的那一面相對於手的位置（世界座標的偏移；手的旋轉是吧台的朝向）
            Vector3 face = Facing * (Left.AttachPoint.localPosition + new Vector3(0f, -0.075f, 0.04f));
            Vector3 rim = portafilter.transform.position;
            yield return Move(Left, rim + Vector3.up * 0.04f - face);
            Assert.IsNull(tamper.Pressing, "還在濾杯上面");
            yield return Move(Left, rim + Vector3.down * (_feel.tampDepthMeters + 0.004f) - face, 12);
            Assert.AreSame(portafilter, tamper.Pressing, "壓進去了");
            Assert.AreEqual(1f, tamper.Pressure, 1e-3f, "壓到底");
            yield return Move(Left, rim + Vector3.up * 0.06f - face);
            Assert.IsNull(tamper.Pressing, "提起來：壓完");
            Assert.IsTrue(portafilter.Tamped);
            Assert.That(portafilter.Tamp, Is.GreaterThanOrEqualTo(_coffee.tampEnough));
            Assert.That(portafilter.TiltDegrees, Is.LessThan(_coffee.tampLevelDegrees), "手是平的：沒有壓歪");
            // 放回填壓器（在它的位置旁邊放開）
            yield return Move(Left, BaristaToWorld(BaristaLayout.TamperHome) - face);
            IntentResult? back = Left.GripUp();
            Assert.AreEqual(IntentKind.Offer, back.Value.Intent.Kind);
            Assert.IsNotNull(tamper.Socket);

            // 3. 把手插回沖煮頭、轉緊
            yield return PickUpPortafilter(portafilter);
            yield return LockInto(group, portafilter);
            yield return Move(Right, Bench(1.3f, 0.3f, -0.3f));

            // 4. 左手把杯子放到沖煮頭下面（杯子相對於手的位置：世界座標的偏移，手的旋轉是吧台的朝向）
            Vector3 cupLocal = Facing * (Left.AttachPoint.localPosition + new Vector3(0f, -0.03f, 0.07f));
            yield return Move(Left, cup.transform.position + Offset(0f, 0.03f, -0.08f));
            Grip(Left, cup);
            yield return Move(Left, group.Tray.transform.position + Vector3.up * 0.01f - cupLocal);
            IntentResult? onTray = Left.GripUp();
            Assert.AreEqual(IntentKind.Offer, onTray.Value.Intent.Kind);
            Assert.AreSame(cup, group.CupOnTray);
            yield return Move(Left, Bench(0.6f, 0.3f, -0.3f));

            // 5. 右手握住撥桿，繞著軸心撥過去
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            Vector3 pivot = paddle.transform.position;
            Vector3 arm = paddle.GripPoint - pivot;
            yield return Move(Right, paddle.GripPoint);
            Grip(Right, paddle);
            yield return null;
            yield return Move(Right, pivot + Quaternion.AngleAxis(_feel.paddleMaxDegrees + 5f, Vector3.up) * arm, 12);
            Assert.AreEqual(_feel.paddleMaxDegrees, paddle.Angle, 0.5f, "撥到底");
            Assert.AreEqual(_coffee.fullPressureBar, group.PressureBar, 0.05f);
            yield return WaitUntil(() => cup.LiquidG >= _coffee.espressoYieldG - 1.2f, 60f, "接到目標的液重");
            Assert.AreSame(paddle, Router.HeldIn(HandSide.Right), "手沒離開握點：一直握著");
            yield return Move(Right, pivot + arm, 6);
            Assert.AreEqual(0f, paddle.Angle, 0.5f, "撥回去");
            Right.GripUp();
            yield return WaitUntil(() => group.Shot == null, 5f, "滴完");
            Assert.IsNotNull(cup.Result);
            Assert.AreEqual(DrinkGrade.Great, cup.Result.Grade, cup.Result.ToString());

            // 6. 敲渣：把手轉下來，濾杯往敲渣桶的橫桿敲下去
            yield return TakeOffGroup(group, portafilter);
            Assert.IsTrue(portafilter.Spent);
            Vector3 bar = _station.KnockBox.BarPoint;
            yield return Move(Right, HandFor(portafilter, Right, bar + Vector3.up * 0.20f, Facing), Facing);
            // 慢慢放下去不算
            yield return Move(Right, HandFor(portafilter, Right, bar + Vector3.up * 0.03f, Facing), Facing, 40);
            Assert.IsTrue(portafilter.HasGrounds, "慢慢放下去不算敲");
            yield return Move(Right, HandFor(portafilter, Right, bar + Vector3.up * 0.20f, Facing), Facing);
            yield return Move(Right, HandFor(portafilter, Right, bar + Vector3.up * 0.02f, Facing), Facing, 3);
            yield return null;
            Assert.IsFalse(portafilter.HasGrounds, "敲下去：粉餅掉了");
            Assert.AreEqual(1, _station.KnockBox.KnockCount);
            Assert.AreSame(portafilter, Router.HeldIn(HandSide.Right), "把手還在手上");
            yield return LockInto(group, portafilter);
            yield return Move(Right, Bench(1.3f, 0.3f, -0.3f));

            // 7. 出杯
            Cup served = null;
            _station.Served += (_, c) => served = c;
            yield return Move(Left, cup.transform.position + Offset(0f, 0.03f, -0.08f));
            Grip(Left, cup);
            ItemSocket spot = _station.ServingSpots[0].Socket;
            yield return Move(Left, spot.transform.position + Vector3.up * 0.01f - cupLocal, 16);
            IntentResult? onSpot = Left.GripUp();
            Assert.AreEqual(IntentKind.Offer, onSpot.Value.Intent.Kind);
            Assert.AreSame(cup, served);
            Assert.AreEqual(DrinkGrade.Great, served.Result.Grade);
            VrTestUtil.AssertXrNotStarted("VR 的手做一杯義式");
        }

        Vector3 BaristaToWorld(Vector3 local) => _station.transform.TransformPoint(local);

        [UnityTest]
        public IEnumerator Lever_PulledDownByHand_LetGo_GoesBackByItself()
        {
            yield return LoadScene();
            EspressoGroup group = _station.Groups[3];
            LevaLever lever = group.transform.parent.Find(group.GroupName + " 的拉霸").GetComponent<LevaLever>();
            HingeControl hinge = lever.Hinge;
            Vector3 pivot = hinge.transform.position;
            Vector3 arm = hinge.GripPoint - pivot;
            Vector3 axis = hinge.transform.parent.TransformDirection(Vector3.left);
            yield return Move(Right, hinge.GripPoint);
            Grip(Right, hinge);
            yield return null;
            // 拉到一半
            yield return Move(Right, pivot + Quaternion.AngleAxis(45f, axis) * arm, 8);
            Assert.AreEqual(45f, hinge.Angle, 1.5f);
            Assert.IsFalse(lever.HeldDown);
            // 拉到底：震一下
            int pulses = Right.PulseCount;
            yield return Move(Right, pivot + Quaternion.AngleAxis(_feel.leverDownDegrees, axis) * arm, 8);
            yield return null;
            Assert.IsTrue(lever.HeldDown, "拉到底了");
            Assert.Greater(Right.PulseCount, pulses);
            Assert.Less(hinge.GripPoint.y, pivot.y + 0.05f, "握把被拉到下面來了");
            // 吧台座標的 z（吧台轉過時不能看世界座標的 z）：握把比軸心往操作的人這邊（−Z）超過 20 公分
            Assert.Less(Vector3.Dot(hinge.GripPoint - pivot, Offset(0f, 0f, 1f)), -0.2f, "而且是往操作的人這邊");
            // 放手：彈簧接手，拉霸自己回去
            Right.GripUp();
            Assert.IsTrue(lever.Returning);
            Assert.IsFalse(Right.GripDown().GetValueOrDefault().Accepted, "回彈的時候抓不住");
            yield return WaitUntil(() => !lever.Returning && !hinge.Locked, 15f, "自己回到頂");
            Assert.AreEqual(0f, hinge.Angle, 0.5f);
            VrTestUtil.AssertXrNotStarted("VR 的手拉拉霸");
        }

        [UnityTest]
        public IEnumerator Mechanism_LetsGoWhenTheHandMovesAway_AndToolsReleasedInTheAirFlyHome()
        {
            yield return LoadScene();
            EspressoGroup group = _station.Groups[1];
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            yield return Move(Right, paddle.GripPoint);
            Grip(Right, paddle);
            yield return null;
            // 手離開握點超過 30 公分：自動放開（撥桿留在原地）
            yield return Move(Right, paddle.GripPoint + Offset(0f, 0.1f, -0.5f), 4);
            yield return null;
            Assert.IsNull(Router.HeldIn(HandSide.Right), "手離太遠：自動放開");
            Assert.IsFalse(paddle.IsHeld);

            // 杯子在半空中放開：飛回溫杯區
            Cup cup = _station.Cups[3];
            ItemSocket home = cup.Socket;
            yield return Move(Left, cup.transform.position + Offset(0f, 0.03f, -0.08f));
            Grip(Left, cup);
            yield return Move(Left, Bench(0.5f, 0.5f, -0.4f));
            IntentResult? released = Left.GripUp();
            Assert.AreEqual(IntentKind.Release, released.Value.Intent.Kind, "旁邊沒有放置點：只是放開");
            yield return WaitUntil(() => cup.Socket == home, 2f, "飛回原位");

            // 把東西指向放置點不會被吸過去（那個手勢只對角色有效）
            yield return Move(Left, cup.transform.position + Offset(0f, 0.03f, -0.08f));
            Grip(Left, cup);
            _rig.Camera.transform.position = group.Tray.transform.position + Offset(0f, 0.3f, -0.8f);
            yield return Move(Left, group.Tray.transform.position + Offset(0f, 0.2f, -0.4f));
            Assert.IsNull(Left.OfferCandidate(), "吧台的工具沒有「伸向對方就遞出去」的手勢");
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreSame(cup, Router.HeldIn(HandSide.Left), "停了一秒：還在手上");
            Left.GripUp();
            VrTestUtil.AssertXrNotStarted("VR 的手：機構自動放開、工具飛回原位");
        }
    }
}
