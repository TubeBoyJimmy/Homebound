using System;
using System.Collections;
using System.Globalization;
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
    /// 手沖用 VR 的手操作（DESIGN.md §5 M5 第五批）：假的 XR、測試自己移動兩隻手（位置和角度），從豆子做到出杯——
    /// 豆杯倒進 EK43 的豆倉、握住刻度盤轉到手沖的刻度、手指戳開關、接粉杯倒進濾杯、細口壺先注一點水悶蒸、再繞圈注到目標水量、
    /// 壺放回壺座、等滴完、拿下壺傾斜倒進馬克杯、馬克杯放到出杯的位置。另外把手沖這一半的機構各測一遍（水壺、刻度盤），
    /// 和幾種做壞的情況（沒悶蒸、只沖中間、倒到濾杯外面）。
    /// <para>
    /// 手的動作全部經過 VrHand 公開的按鍵方法（握把、放開）和意圖路由器；豆子、粉、水、刻度都是「移動手 → 握／放／傾斜」造成的結果。
    /// 只有做壞的那幾個短測試和水壺的測試，一開始直接把一份粉放進濾杯（設定初始狀態，省掉磨豆的步驟）。
    /// 吧台搭在離車廂很遠的空地上；時間用固定的步進（每一幀 1/30 秒）。
    /// </para>
    /// 同一組測試跑兩次：吧台不轉，和轉 270 度（咖啡廳裡的吧台，<c>CafeSpec.BarYaw</c>）。手的走位（位置的偏移、手的旋轉）
    /// 全部寫在吧台座標裡、再乘上吧台的朝向（<see cref="Facing"/>）——機構不能偷用世界座標的方向。
    /// </summary>
    [TestFixture(0f)]
    [TestFixture(270f)]
    public class VrPourOverTests
    {
        const float Step = 1f / 30f;
        static readonly Vector3 BenchOrigin = new Vector3(0f, 0.9f, 60f);
        /// <summary>注水時壺嘴往下傾幾度：水量約每秒 5.4 公克（桌面的預設是 5），整壺沖完碼表約兩分四十秒，在「很棒」的範圍中間。</summary>
        const float PourPitch = 38f;
        /// <summary>一口氣倒完（不悶蒸）時傾得少一點（約每秒 4.2 公克）：少了悶蒸的等待，碼表照樣落在「很棒」的範圍裡，唯一的問題就是沒悶蒸。</summary>
        const float SlowPourPitch = 32f;
        /// <summary>注水時壺嘴在濾杯杯口上方多高（公尺）。</summary>
        const float SpoutHeight = 0.08f;
        /// <summary>繞圈的角速度（弧度／秒，約兩秒一圈）。</summary>
        const float CircleRadPerSecond = 3f;
        /// <summary>悶蒸：先注這麼多水，再停這麼久（遊戲時間的秒；碼表是兩倍速，停 9 秒是碼表的 18 秒，比要求的 15 秒多一點）。</summary>
        const float BloomWaterG = 40f;
        const float BloomPauseSeconds = 9f;

        /// <summary>吧台轉幾度：同一組測試跑兩次，不轉和轉 270 度（咖啡廳裡的吧台，<c>CafeSpec.BarYaw</c>）。</summary>
        readonly float _yaw;

        public VrPourOverTests(float yaw)
        {
            _yaw = yaw;
        }

        GameRoot _root;
        VrPlayerRig _rig;
        BarStation _station;
        CoffeeSettings _coffee;
        BaristaFeel _feel;
        /// <summary>壺嘴在右手座標裡的位置（拿起水壺之後算一次：壺跟著手轉，這個位置不會變）。</summary>
        Vector3 _spoutInHand;
        /// <summary>繞圈注水時，水落在三圈（中心、中圈、外圈）各幾公克，和落在濾杯中心的哪幾個方向（吧台座標的四個象限）：測試自己記。</summary>
        readonly float[] _ringG = new float[3];
        int _quadrants;

        VrHand Right => _rig.RightHand;
        VrHand Left => _rig.LeftHand;
        InteractionRouter Router => _root.Router;
        Kettle Kettle => _station.Kettle;
        PourOverStation PourOver => _station.PourOver;

        /// <summary>吧台的朝向。手的旋轉寫成「吧台座標裡的旋轉」，乘上這個就是世界座標的旋轉（站在吧台裡、面向吧台）。</summary>
        Quaternion Facing => Quaternion.Euler(0f, _yaw, 0f);

        /// <summary>吧台座標 → 世界座標（吧台可能是轉過的）。</summary>
        Vector3 Bench(float x, float y, float z) => BenchOrigin + Facing * new Vector3(x, y, z);

        /// <summary>吧台座標裡的一段偏移（+X 操作者的右手邊、+Y 往上、+Z 往客人那邊）→ 世界座標的偏移。</summary>
        Vector3 Offset(float x, float y, float z) => Facing * new Vector3(x, y, z);

        /// <summary>EK43 刻度盤的軸：盤面朝著操作的人（吧台的 −Z）。繞這個軸轉正的角度，從操作的人看是順時鐘（變粗）。</summary>
        Vector3 DialAxis => Offset(0f, 0f, -1f);

        /// <summary>濾杯杯口的中心（粉床的中心往上到杯口的高度）。</summary>
        Vector3 DripperRim => PourOver.DripperCentre + Vector3.up * (BaristaLayout.DripperRimY - BaristaLayout.DripperBedY);

        /// <summary>濾杯上方的一點：離濾杯中心（吧台座標的 x、z 偏移，公尺）、在杯口上方 height 公尺。</summary>
        Vector3 OverDripper(float x, float z, float height = SpoutHeight) => DripperRim + Offset(x, 0f, z) + Vector3.up * height;

        /// <summary>右手拿水壺的姿勢：壺嘴朝左（吧台的 −X：濾杯在壺的左邊），往下傾 pitch 度。</summary>
        Quaternion KettlePose(float pitch) => Facing * Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(pitch, 0f, 0f);

        /// <summary>繞圈：離中心的距離（粉床半徑的比例）在 0.17 和 0.89 之間來回，中心、中圈、外圈都會澆到。</summary>
        static float Circles(float t) => 0.53f + 0.36f * Mathf.Sin(t * 1.7f);

        /// <summary>只沖中間：壺嘴在中心畫很小的圈（粉床半徑的 0.12 倍，約 5 公釐）。</summary>
        static float CentreOnly(float t) => 0.12f;

        // ---- 場景 ----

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
            Array.Clear(_ringG, 0, _ringG.Length);
            _quadrants = 0;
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
            // 測試中途失敗時手上可能還握著東西：先放開，再把吧台刪掉
            if (_root != null)
                foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
                    if (_root.Router.HeldIn(side) != null) _root.Router.Submit(Intent.Release(side));
            if (_station != null) UnityEngine.Object.Destroy(_station.gameObject);
            VrTestUtil.RestoreComfort();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        /// <summary>走到吧台的 x 這一段前面：頭在檯面上方 0.7 公尺、離檯面邊緣 0.45 公尺，面向吧台。手不動。</summary>
        void StandAt(float x)
        {
            _rig.Camera.transform.SetPositionAndRotation(Bench(x, 0.7f, -0.45f), Facing);
        }

        /// <summary>
        /// 設定初始狀態：先用兩隻手折一張濾紙放進濾杯（第八批 bar1 多的兩步，見 <see cref="VrBarSteps"/>），
        /// 再把一份磨好的粉（手沖的刻度）直接放進濾杯。做壞的那幾個短測試和水壺的測試用，省掉磨豆的步驟。
        /// </summary>
        IEnumerator StartWithGroundsInTheDripper()
        {
            yield return VrBarSteps.FoldAndPlaceFilter(_rig, Router, _station, Facing);
            PourOver.AddGrounds(_coffee.pourDoseG, _coffee.grindTarget);
            Assert.AreEqual(_coffee.pourDoseG, PourOver.GroundsG, 1e-3f);
            StandAt(BaristaLayout.PourOverCenterX);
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

        /// <summary>
        /// 手拿著東西移動：讓「手座標裡的 local 這一點」（例如壺嘴、杯口，見 <see cref="InHand"/>）沿直線走到 target，
        /// 手的旋轉同時轉到 rotation（frames 幀）。傾倒時用這個：轉手腕的時候，杯口、壺嘴停在要倒的地方。
        /// </summary>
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

        /// <summary>手繞著 axis（經過 pivot）轉 degrees 度：位置跟著繞、手腕也跟著轉（frames 幀）。</summary>
        IEnumerator TurnAbout(VrHand hand, Vector3 pivot, Vector3 axis, float degrees, int frames = 12)
        {
            Vector3 arm = hand.transform.position - pivot;
            Quaternion start = hand.transform.rotation;
            for (int i = 1; i <= frames; i++)
            {
                Quaternion turn = Quaternion.AngleAxis(degrees * i / frames, axis);
                hand.transform.SetPositionAndRotation(pivot + turn * arm, turn * start);
                yield return null;
            }
        }

        /// <summary>世界座標的一點在這隻手的座標裡是哪裡。手上拿的東西跟著手轉，所以它上面的一點在手的座標裡不會變。</summary>
        static Vector3 InHand(VrHand hand, Vector3 world) => Quaternion.Inverse(hand.transform.rotation) * (world - hand.transform.position);

        IEnumerator WaitUntil(Func<bool> condition, float gameSeconds, string what)
        {
            for (float t = 0f; t < gameSeconds && !condition(); t += Step) yield return null;
            Assert.IsTrue(condition(), $"{what}（等了遊戲時間 {gameSeconds} 秒）");
        }

        static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        void Grip(VrHand hand, IInteractable expected)
        {
            IntentResult? result = hand.GripDown();
            Assert.IsTrue(result.HasValue, $"{hand.Side}：握把沒有對到任何東西（手邊是 {hand.NearGrabbable?.InteractableName ?? "空的"}）");
            Assert.IsTrue(result.Value.Accepted, result.Value.ToString());
            Assert.AreSame(expected, Router.HeldIn(hand.Side), "握到的應該是 " + expected.InteractableName);
        }

        /// <summary>拿著工具，把它的原點（底部的中心）帶到放置點上方、放開握把：旁邊有放置點就是放上去。手轉回和吧台同一個朝向。</summary>
        IEnumerator PutOn(VrHand hand, CarryItem item, ItemSocket socket, int frames = 12)
        {
            Vector3 origin = InHand(hand, item.transform.position);
            yield return MoveHeld(hand, origin, socket.transform.position + Vector3.up * 0.06f, Facing, frames);
            yield return MoveHeld(hand, origin, socket.transform.position + Vector3.up * 0.01f, Facing, 4);
            IntentResult? placed = hand.GripUp();
            Assert.IsTrue(placed.HasValue && placed.Value.Accepted, $"放到 {socket.InteractableName}：{placed}");
            Assert.AreEqual(IntentKind.Offer, placed.Value.Intent.Kind, "旁邊有放置點：放開握把就是放上去");
            Assert.AreSame(item, socket.Occupant, $"{item.InteractableName} 放在 {socket.InteractableName} 上");
            yield return null;
        }

        /// <summary>手指從右邊伸過去，指尖戳到 point（手指朝左：吧台的 −X），再收回來。</summary>
        IEnumerator Poke(VrHand hand, Vector3 point)
        {
            Quaternion pointing = Facing * Quaternion.Euler(0f, -90f, 0f);
            hand.Refresh();
            Vector3 tip = InHand(hand, hand.PokePoint);
            yield return Move(hand, point + Offset(0.15f, 0.08f, -0.12f) - pointing * tip, pointing, 10);
            yield return Move(hand, point + Offset(0.06f, 0f, 0f) - pointing * tip, pointing, 6);
            yield return Move(hand, point - pointing * tip, pointing, 4);
            yield return null;
            yield return Move(hand, point + Offset(0.10f, 0f, -0.10f) - pointing * tip, pointing, 6);
        }

        // ---- 刻度盤 ----

        /// <summary>右手伸到刻度盤的握點前面（盤面前 3 公分）、握住。</summary>
        IEnumerator GripDial(HingeControl dial)
        {
            yield return Move(Right, dial.GripPoint + Offset(0f, 0f, -0.03f));
            Grip(Right, dial);
            // 握住之後的第一幀只記下手的角度（所以握住的那一刻刻度不會跳）
            yield return null;
        }

        // ---- 細口壺 ----

        /// <summary>右手握住壺座上的水壺（手伸到後面的握把），提到濾杯正上方：壺嘴朝左、壺是平的。</summary>
        IEnumerator TakeKettle()
        {
            Kettle kettle = Kettle;
            yield return Move(Right, kettle.transform.position + Offset(0f, 0.09f, -0.13f));
            Grip(Right, kettle);
            yield return null;
            _spoutInHand = InHand(Right, kettle.SpoutTip);
            yield return MoveHeld(Right, _spoutInHand, OverDripper(0f, 0f), KettlePose(0f), 16);
            Assert.AreEqual(0f, kettle.FlowGPerSecond, "壺是平的：不出水");
        }

        /// <summary>壺嘴移到 spout，手腕同時轉到壺嘴往下傾 pitch 度（frames 幀）。</summary>
        IEnumerator TiltKettle(Vector3 spout, float pitch, int frames = 8) => MoveHeld(Right, _spoutInHand, spout, KettlePose(pitch), frames);

        /// <summary>壺嘴停在原地，把壺放平（停水）。</summary>
        IEnumerator LevelKettle() => MoveHeld(Right, _spoutInHand, Kettle.SpoutTip, KettlePose(0f), 8);

        Vector3 CirclePoint(float t, Func<float, float> radius01)
        {
            float r = radius01(t) * BaristaLayout.DripperBedRadius;
            return OverDripper(Mathf.Cos(t * CircleRadPerSecond) * r, Mathf.Sin(t * CircleRadPerSecond) * r);
        }

        /// <summary>秤上顯示注了多少水（還沒開始是 0）。</summary>
        float Poured() => PourOver.Brew != null ? PourOver.Brew.PouredG : 0f;

        /// <summary>
        /// 繞圈注水：手腕維持壺嘴往下傾 pitch 度，手的位置每一幀照「壺嘴要在哪裡」算——壺嘴繞著濾杯中心轉圈（約兩秒一圈），
        /// 離中心的距離照 radius01（粉床半徑的比例，時間的函數）。注到秤上 untilG 公克為止。
        /// 一開始先把壺嘴移到圈上、同時傾斜；結束時壺還是傾斜的（接著呼叫 <see cref="LevelKettle"/>）。
        /// </summary>
        IEnumerator PourInCircles(float untilG, Func<float, float> radius01, float pitch = PourPitch, float maxSeconds = 90f)
        {
            yield return TiltKettle(CirclePoint(0f, radius01), pitch);
            Quaternion rotation = KettlePose(pitch);
            float t = 0f;
            for (; t < maxSeconds && Poured() < untilG; t += Step)
            {
                Right.transform.SetPositionAndRotation(CirclePoint(t, radius01) - rotation * _spoutInHand, rotation);
                yield return null;
                RecordLanding();
            }
            Assert.That(Poured(), Is.GreaterThanOrEqualTo(untilG), $"注到 {untilG} 公克（注了遊戲時間 {t:F1} 秒）");
        }

        /// <summary>這一幀的水落在哪一圈、哪個方向（照 PourOverStation、PourOverBrew 的分法：杯口裡面，粉床半徑的 0.34、0.72 倍分成中心、中圈、外圈）。</summary>
        void RecordLanding()
        {
            Kettle kettle = Kettle;
            if (!kettle.OnTarget || kettle.FlowGPerSecond <= 0f) return;
            Vector3 fromCentre = Quaternion.Inverse(Facing) * (kettle.SpoutTip - PourOver.DripperCentre);
            float sideways = new Vector2(fromCentre.x, fromCentre.z).magnitude;
            if (sideways > BaristaLayout.DripperRimRadius) return; // 杯口外面：灑了，不算哪一圈
            float r01 = Mathf.Min(1f, sideways / BaristaLayout.DripperBedRadius);
            _ringG[r01 < 0.34f ? 0 : r01 < 0.72f ? 1 : 2] += kettle.FlowGPerSecond * Step;
            _quadrants |= 1 << ((fromCentre.x >= 0f ? 1 : 0) + (fromCentre.z >= 0f ? 2 : 0));
        }

        /// <summary>把水壺放回壺座（壺底對到壺座、放開握把）。</summary>
        IEnumerator PutKettleBack(ItemSocket rest)
        {
            yield return PutOn(Right, Kettle, rest);
            Assert.AreEqual(0f, Kettle.FlowGPerSecond, "放回壺座：不出水");
            Assert.IsFalse(Kettle.OnTarget);
        }

        /// <summary>右手握住秤上的下壺（從操作的人這一側伸過去）。拿起來的這一刻，這一壺的結果就定了。</summary>
        IEnumerator TakeServer()
        {
            Server server = _station.Server;
            Assert.AreSame(server, PourOver.ServerOnScale, "下壺在秤上");
            yield return Move(Right, server.transform.position + Offset(0f, 0.06f, -0.12f));
            Grip(Right, server);
            yield return null;
        }

        // ---- 一杯手沖 ----

        [UnityTest]
        public IEnumerator OnePourOver_WithTwoHands_FromBeansToTheServingSpot_IsGreat()
        {
            yield return LoadScene();
            Ek43Grinder ek43 = _station.Ek43;
            BeanCup beans = _station.BeanCup;
            CatchCup catchCup = _station.CatchCup;
            Server server = _station.Server;
            Cup mug = _station.Cups[BaristaLayout.CupCount];
            ItemSocket beanRest = beans.Socket;
            ItemSocket catchHome = catchCup.Socket;
            ItemSocket kettleRest = Kettle.Socket;
            Assert.AreEqual(_coffee.pourDoseG, beans.BeansG, 1e-3f, "豆杯裡是一份豆子");
            Assert.AreEqual(_feel.ek43StartGrind, ek43.Grind, 0.05f, "一開始的刻度偏細");

            // 0. 第八批 bar1：先折一張濾紙放進濾杯（左手拿、右手捏接縫、左手放進濾杯）
            yield return VrBarSteps.FoldAndPlaceFilter(_rig, Router, _station, Facing);

            // 1. 左手拿豆杯，提到 EK43 的豆倉上方，手腕往右翻、把杯子倒過來
            StandAt(BaristaLayout.Ek43CenterX);
            yield return Move(Left, beans.transform.position + Offset(0f, 0.03f, -0.08f));
            Grip(Left, beans);
            yield return null;
            Vector3 beanMouth = InHand(Left, beans.transform.position + beans.transform.up * BaristaLayout.BeanCupHeight);
            Vector3 hopper = _station.transform.TransformPoint(BaristaLayout.Ek43HopperMouth);
            yield return MoveHeld(Left, beanMouth, hopper + Vector3.up * 0.15f, Facing, 16);
            Assert.AreEqual(_coffee.pourDoseG, beans.BeansG, 1e-3f, "還沒倒過來：豆子還在杯子裡");
            yield return MoveHeld(Left, beanMouth, hopper + Vector3.up * 0.06f, Facing * Quaternion.AngleAxis(-110f, Vector3.forward), 10);
            yield return WaitUntil(() => !beans.HasBeans, 3f, "豆子倒進豆倉");
            Assert.AreEqual(_coffee.pourDoseG, ek43.HopperBeansG, 0.01f, "豆子全部進了豆倉");
            yield return MoveHeld(Left, beanMouth, hopper + Vector3.up * 0.15f, Facing, 8);
            yield return PutOn(Left, beans, beanRest);

            // 2. 右手握住刻度盤，手繞著刻度盤的軸轉（從操作的人看順時鐘），轉到手沖的刻度
            HingeControl dial = ek43.Dial;
            yield return GripDial(dial);
            float perGrind = BaristaLayout.Ek43DialDegrees / (_coffee.grindMax - _coffee.grindMin);
            yield return TurnAbout(Right, dial.transform.position, DialAxis, (_coffee.grindTarget - ek43.Grind) * perGrind, 12);
            yield return null;
            Assert.AreEqual(_coffee.grindTarget, ek43.Grind, 0.05f, "轉到手沖的刻度");
            IntentResult? dialLetGo = Right.GripUp();
            Assert.AreEqual(IntentKind.Release, dialLetGo.Value.Intent.Kind);

            // 3. 右手食指戳機身右側的開關：開始磨，豆子磨完自己關
            yield return Poke(Right, ek43.Switch.transform.position);
            Assert.IsTrue(ek43.On, "戳到開關：開始磨");
            Assert.AreEqual(1, ek43.Switch.PressCount, "只戳了一下");
            yield return WaitUntil(() => !ek43.On, 10f, "磨完自己關");
            Assert.AreEqual(_coffee.pourDoseG, catchCup.GroundsG, 0.01f, "粉都掉進接粉杯");
            Assert.AreEqual(_coffee.grindTarget, catchCup.Grind, 0.05f);
            Assert.AreEqual(0f, ek43.SpilledG, "有接粉杯：沒有灑");

            // 4. 右手拿接粉杯，提到濾杯上方，手腕往左翻、把粉倒進去；放手，接粉杯飛回出粉口下面
            yield return Move(Right, catchCup.transform.position + Offset(0f, 0.03f, -0.08f));
            Grip(Right, catchCup);
            yield return null;
            Vector3 catchMouth = InHand(Right, catchCup.transform.position + catchCup.transform.up * BaristaLayout.CatchCupHeight);
            StandAt(BaristaLayout.PourOverCenterX);
            yield return MoveHeld(Right, catchMouth, OverDripper(0f, 0f, 0.12f), Facing, 20);
            Assert.AreEqual(0f, PourOver.GroundsG, "還沒倒過來：粉還在接粉杯裡");
            yield return MoveHeld(Right, catchMouth, OverDripper(0f, 0f, 0.05f), Facing * Quaternion.AngleAxis(110f, Vector3.forward), 10);
            yield return WaitUntil(() => !catchCup.HasGrounds, 3f, "粉倒進濾杯");
            Assert.AreEqual(_coffee.pourDoseG, PourOver.GroundsG, 0.06f, "粉都進濾杯了");
            Assert.AreEqual(_coffee.grindTarget, PourOver.Grind, 0.05f);
            Assert.IsNull(PourOver.Brew, "還沒注水");
            yield return MoveHeld(Right, catchMouth, OverDripper(0f, 0f, 0.15f), Facing, 8);
            IntentResult? catchDropped = Right.GripUp();
            Assert.AreEqual(IntentKind.Release, catchDropped.Value.Intent.Kind, "旁邊沒有接粉杯的放置點：只是放開");
            yield return WaitUntil(() => catchCup.Socket == catchHome, 2f, "接粉杯飛回出粉口下面");

            // 5. 右手拿水壺：先繞圈注一點水，停下來悶蒸（停夠久）
            yield return TakeKettle();
            yield return PourInCircles(BloomWaterG, Circles);
            yield return LevelKettle();
            PourOverBrew brew = PourOver.Brew;
            Assert.IsNotNull(brew, "第一滴水：開始沖");
            Assert.That(brew.PouredG, Is.InRange(_coffee.bloomWaterMinG, _coffee.bloomWaterMaxG), "悶蒸的水量");
            for (float t = 0f; t < BloomPauseSeconds; t += Step) yield return null;
            Assert.IsTrue(brew.Bloomed, $"悶蒸（注了 {brew.BloomWaterG:F1} g 之後停了夠久）");

            // 6. 繞圈注到目標水量：手真的在濾杯上方繞圈，中心、中圈、外圈都澆到
            yield return PourInCircles(_coffee.pourWaterG - 2f, Circles);
            yield return LevelKettle();
            float circled = _ringG[0] + _ringG[1] + _ringG[2];
            string rings = $"中心 {_ringG[0]:F1} g、中圈 {_ringG[1]:F1} g、外圈 {_ringG[2]:F1} g";
            for (int i = 0; i < 3; i++)
                Assert.Greater(_ringG[i], circled * 0.1f, $"三圈都要澆到（{rings}）");
            Assert.AreEqual(15, _quadrants, "壺嘴繞著濾杯中心轉了整圈（四個方向都澆到）");
            Assert.That(brew.Evenness, Is.GreaterThanOrEqualTo(_coffee.evenPourMin), $"注水均勻（{rings}）");
            Assert.AreEqual(0f, Kettle.WastedG, 0.01f, "都注在濾杯裡");
            Assert.That(brew.PouredG, Is.InRange(_coffee.pourWaterG - _coffee.pourWaterGreatG, _coffee.pourWaterG + _coffee.pourWaterGreatG));

            // 7. 壺放回壺座；8. 等滴完
            yield return PutKettleBack(kettleRest);
            yield return WaitUntil(() => brew.Drained, 120f, "濾杯滴完");

            // 9. 拿下壺：這一壺的結果定了
            yield return TakeServer();
            DrinkResult result = server.Result;
            Assert.IsNotNull(result, "拿起下壺：這一壺的結果定了");
            Assert.AreEqual(DrinkKind.PourOver, result.Kind);
            Assert.AreEqual(DrinkGrade.Great, result.Grade, result.ToString());
            Assert.AreEqual(DrinkTaste.Balanced, result.Taste, result.ToString());
            Assert.IsTrue(PourOver.Spent, "沖過的粉：要換濾紙才能再沖");

            // 10. 拉出濾杯底下、提到馬克杯上方，手腕往左傾，倒進馬克杯；下壺在半空中放開，飛回秤上
            Assert.That(mug.Height, Is.GreaterThan(BaristaLayout.GroupCupClearance), "這是馬克杯");
            float inServer = server.LiquidG;
            Vector3 serverBase = InHand(Right, server.transform.position);
            Vector3 lip = InHand(Right, server.transform.position + server.transform.up * BaristaLayout.ServerHeight);
            Vector3 mugMouth = mug.transform.position + Vector3.up * mug.Height;
            yield return MoveHeld(Right, serverBase, server.transform.position + Offset(0f, 0.02f, -0.16f), Facing, 8);
            yield return MoveHeld(Right, lip, mugMouth + Vector3.up * 0.10f, Facing, 12);
            Assert.AreEqual(inServer, server.LiquidG, 1e-3f, "還沒傾斜：沒有倒");
            yield return MoveHeld(Right, lip, mugMouth + Vector3.up * 0.04f, Facing * Quaternion.AngleAxis(70f, Vector3.forward), 10);
            yield return WaitUntil(() => !server.HasDrink, 10f, "下壺倒空");
            yield return MoveHeld(Right, lip, mugMouth + Vector3.up * 0.12f, Facing, 8);
            Assert.AreEqual(inServer, mug.LiquidG, 0.5f, "整壺倒進馬克杯");
            Assert.AreEqual(DrinkKind.PourOver, mug.Contents);
            Assert.IsNotNull(mug.Result);
            Assert.AreEqual(DrinkGrade.Great, mug.Result.Grade);
            IntentResult? serverDropped = Right.GripUp();
            Assert.AreEqual(IntentKind.Release, serverDropped.Value.Intent.Kind, "旁邊沒有下壺的放置點：只是放開");
            yield return WaitUntil(() => server.Socket == PourOver.ScaleSpot, 2f, "下壺飛回秤上");

            // 11. 左手把馬克杯放到出杯的位置
            Cup served = null;
            _station.Served += (_, c) => served = c;
            ItemSocket spot = _station.ServingSpots[0].Socket;
            yield return Move(Left, mug.transform.position + Offset(0f, 0.04f, -0.09f));
            Grip(Left, mug);
            yield return null;
            yield return PutOn(Left, mug, spot, 16);
            Assert.AreSame(mug, served, "出杯");
            Assert.AreEqual(DrinkKind.PourOver, served.Result.Kind);
            Assert.AreEqual(DrinkGrade.Great, served.Result.Grade, served.Result.ToString());
            Assert.AreEqual(DrinkSources.PourOver, served.Source, "記得是手沖做的");
            // 12. 第八批 bar1：收拾——右手抓起濾杯裡的濾紙（連粉），丟進濾紙桶
            yield return VrBarSteps.DiscardFilter(_rig, Router, _station, Facing);
            Assert.AreEqual(0f, PourOver.GroundsG, "濾杯清空了");
            Assert.IsFalse(PourOver.Spent);
            Debug.Log($"[VR 手沖・吧台 {_yaw:0} 度] {served.Result}；悶蒸 {brew.BloomWaterG:F1} g；均勻 {brew.Evenness:F2}（{rings}）；" +
                      $"灑了 {brew.SpilledG:F1} g；馬克杯 {mug.LiquidG:F1} g");
            VrTestUtil.AssertXrNotStarted("VR 的手做一杯手沖");
        }

        // ---- 水壺 ----

        [UnityTest]
        public IEnumerator Kettle_TiltSetsTheFlow_OffTheDripperIsWasted_LetGoFliesHomeAndStops()
        {
            yield return LoadScene();
            // 濾杯裡有粉：注進去的水才會開始一壺，看得到注進去多少
            yield return StartWithGroundsInTheDripper();
            Kettle kettle = Kettle;
            ItemSocket rest = kettle.Socket;
            yield return TakeKettle();
            Vector3 over = OverDripper(0f, 0f);

            // 1. 傾斜不到起始角度：不出水
            yield return TiltKettle(over, _feel.kettleStartTilt - 2f);
            yield return Frames(15);
            Assert.AreEqual(0f, kettle.FlowGPerSecond, $"壺嘴只往下傾 {_feel.kettleStartTilt - 2f} 度：不出水");
            Assert.IsNull(PourOver.Brew, "一滴水都沒有：還沒開始");
            Assert.AreEqual(0f, kettle.WastedG);

            // 2. 傾得越多水越多，到上限為止；水從壺嘴直直落下，落在濾杯裡
            float[] pitches = { 18f, 28f, PourPitch, 48f, _feel.kettleFullTilt, _feel.kettleFullTilt + 20f };
            float lastFlow = 0f, lastGrams = 0f;
            string seen = string.Empty;
            foreach (float pitch in pitches)
            {
                yield return TiltKettle(over, pitch, 4);
                yield return null; // 這個角度的水量先穩定一幀，再開始量
                float before = Poured();
                const int frames = 15;
                yield return Frames(frames);
                float grams = Poured() - before;
                float flow = kettle.FlowGPerSecond;
                seen += $"{pitch:0} 度 {flow:F2} g/s、{grams:F2} g；";
                Assert.IsTrue(kettle.OnTarget, $"傾 {pitch} 度：壺嘴在濾杯正上方，水落在濾杯裡");
                Assert.AreEqual(flow * frames * Step, grams, 0.02f, $"傾 {pitch} 度：注進濾杯的水 = 水量 × 時間");
                if (pitch < _feel.kettleFullTilt - 0.5f)
                {
                    Assert.Greater(flow, lastFlow + 0.5f, $"傾 {pitch} 度：比前一個角度的水多（{seen}）");
                    Assert.Greater(grams, lastGrams, $"傾 {pitch} 度：注進去的也比較多（{seen}）");
                    Assert.Less(flow, _feel.kettleMaxFlow, $"傾 {pitch} 度：還沒到上限");
                }
                else
                {
                    Assert.AreEqual(_feel.kettleMaxFlow, flow, 1e-3f, $"傾 {pitch} 度：到上限（{seen}）");
                }
                lastFlow = flow;
                lastGrams = grams;
            }
            Assert.AreEqual(0f, kettle.WastedG, 1e-3f, "都注在濾杯裡");

            // 3. 壺嘴不在濾杯上方（濾杯右後方的檯面上方）：水浪費掉，不進濾杯，也不算灑在濾杯上
            yield return LevelKettle();
            Vector3 away = OverDripper(0.10f, 0.20f);
            yield return MoveHeld(Right, _spoutInHand, away, KettlePose(0f), 8);
            yield return null;
            float pouredBefore = Poured();
            float spilledBefore = PourOver.Brew.SpilledG;
            float wastedBefore = kettle.WastedG;
            yield return TiltKettle(away, PourPitch);
            yield return Frames(30);
            float pourFlow = kettle.FlowGPerSecond;
            Assert.Greater(pourFlow, 0f, "有在出水");
            Assert.IsFalse(kettle.OnTarget, "壺嘴不在濾杯上方：水沒落在濾杯裡");
            Assert.Greater(kettle.WastedG - wastedBefore, pourFlow * 30 * Step, "浪費掉的水（WastedG）");
            yield return LevelKettle();
            yield return Frames(2);
            Assert.AreEqual(pouredBefore, Poured(), 1e-3f, "濾杯沒有多注水");
            Assert.AreEqual(spilledBefore, PourOver.Brew.SpilledG, 1e-3f, "也不算灑在濾杯上");

            // 4. 回到濾杯上方、傾斜著放手：水壺飛回壺座，不再出水
            yield return MoveHeld(Right, _spoutInHand, over, KettlePose(0f), 8);
            yield return TiltKettle(over, PourPitch);
            yield return Frames(10);
            Assert.Greater(kettle.FlowGPerSecond, 0f, "放手前在出水");
            IntentResult? letGo = Right.GripUp();
            Assert.IsTrue(letGo.HasValue && letGo.Value.Accepted);
            Assert.AreEqual(IntentKind.Release, letGo.Value.Intent.Kind, "旁邊沒有壺座：只是放開");
            Assert.AreEqual(0f, kettle.FlowGPerSecond, "放手：馬上停水");
            Assert.IsFalse(kettle.OnTarget);
            Assert.IsTrue(kettle.IsReturning, "飛回原位");
            yield return Frames(2);
            float pouredAtLetGo = Poured();
            float wastedAtLetGo = kettle.WastedG;
            yield return WaitUntil(() => kettle.Socket == rest, 2f, "水壺飛回壺座");
            yield return Frames(30);
            Assert.AreEqual(pouredAtLetGo, Poured(), 1e-3f, "放手之後沒有再注水");
            Assert.AreEqual(wastedAtLetGo, kettle.WastedG, 1e-3f, "也沒有再浪費水");
            Assert.AreEqual(0f, kettle.FlowGPerSecond);
            Assert.Greater(Vector3.Dot(kettle.transform.up, Vector3.up), 0.999f, "回到壺座是正的");
            Assert.IsNull(Router.HeldIn(HandSide.Right));
            Debug.Log($"[VR 水壺・吧台 {_yaw:0} 度] {seen}壺嘴不在濾杯上方：浪費 {wastedAtLetGo:F2} g");
            VrTestUtil.AssertXrNotStarted("VR 的手拿水壺");
        }

        // ---- 做壞的幾種 ----

        [UnityTest]
        public IEnumerator PourOver_AllInOneGo_WithoutABloom_HasNoBloom()
        {
            yield return LoadScene();
            yield return StartWithGroundsInTheDripper();
            ItemSocket rest = Kettle.Socket;
            yield return TakeKettle();
            // 一口氣繞圈注到目標，中間沒有停（傾得少一點、慢慢倒，碼表照樣在範圍裡）
            yield return PourInCircles(_coffee.pourWaterG - 2f, Circles, SlowPourPitch);
            yield return LevelKettle();
            PourOverBrew brew = PourOver.Brew;
            Assert.IsFalse(brew.Bloomed, "中間沒有停：沒有悶蒸");
            yield return PutKettleBack(rest);
            yield return WaitUntil(() => brew.Drained, 120f, "濾杯滴完");
            yield return TakeServer();
            DrinkResult result = _station.Server.Result;
            Assert.IsNotNull(result, "下壺裡有咖啡：拿起來就有結果");
            Assert.IsTrue(result.Has(DrinkNotes.NoBloom), result.ToString());
            Assert.IsFalse(result.Has(DrinkNotes.UnevenPour), $"有繞圈：不是注水不均勻（{result}）");
            Assert.IsFalse(result.Has(DrinkNotes.Spilled), result.ToString());
            Assert.AreEqual(DrinkNotes.NoBloom, result.Notes, $"其他都照目標做：唯一的問題是沒悶蒸（{result}）");
            Assert.AreEqual(DrinkGrade.Good, result.Grade, $"只差在沒悶蒸：從「很棒」掉到「不錯」（{result}）");
            Debug.Log($"[VR 手沖・沒悶蒸・吧台 {_yaw:0} 度] {result}");
            VrTestUtil.AssertXrNotStarted("VR 的手沖：沒悶蒸");
        }

        [UnityTest]
        public IEnumerator PourOver_OnlyTheCentre_IsAnUnevenPour()
        {
            yield return LoadScene();
            yield return StartWithGroundsInTheDripper();
            ItemSocket rest = Kettle.Socket;
            yield return TakeKettle();
            // 悶蒸照做，但從頭到尾只沖正中間
            yield return PourInCircles(BloomWaterG, CentreOnly);
            yield return LevelKettle();
            PourOverBrew brew = PourOver.Brew;
            for (float t = 0f; t < BloomPauseSeconds; t += Step) yield return null;
            Assert.IsTrue(brew.Bloomed, "悶蒸照做");
            yield return PourInCircles(_coffee.pourWaterG - 2f, CentreOnly);
            yield return LevelKettle();
            Assert.Greater(_ringG[0], 0f);
            Assert.AreEqual(0f, _ringG[1] + _ringG[2], 1e-3f, "只澆到中心那一圈");
            Assert.Less(brew.Evenness, _coffee.evenPourMin, "只沖中間：不均勻");
            yield return PutKettleBack(rest);
            yield return WaitUntil(() => brew.Drained, 120f, "濾杯滴完");
            yield return TakeServer();
            DrinkResult result = _station.Server.Result;
            Assert.IsNotNull(result, "下壺裡有咖啡：拿起來就有結果");
            Assert.IsTrue(result.Has(DrinkNotes.UnevenPour), result.ToString());
            Assert.IsFalse(result.Has(DrinkNotes.NoBloom), $"有悶蒸（{result}）");
            Assert.IsFalse(result.Has(DrinkNotes.Spilled), result.ToString());
            Assert.AreEqual(DrinkNotes.UnevenPour, result.Notes, $"其他都照目標做：唯一的問題是只沖中間（{result}）");
            Assert.AreEqual(DrinkGrade.Good, result.Grade, $"只差在注水不均勻：從「很棒」掉到「不錯」（{result}）");
            Debug.Log($"[VR 手沖・只沖中間・吧台 {_yaw:0} 度] {result}；均勻 {brew.Evenness:F2}");
            VrTestUtil.AssertXrNotStarted("VR 的手沖：只沖中間");
        }

        [UnityTest]
        public IEnumerator PourOver_PouringOutsideTheDripper_IsSpilled()
        {
            yield return LoadScene();
            yield return StartWithGroundsInTheDripper();
            ItemSocket rest = Kettle.Socket;
            yield return TakeKettle();
            // 先在濾杯裡繞圈注一些
            yield return PourInCircles(80f, Circles);
            PourOverBrew brew = PourOver.Brew;
            float wastedBefore = Kettle.WastedG;
            // 手往右偏：壺嘴移到杯口外面 2 公分，水落在濾杯的外壁、手沖架上
            Vector3 outside = OverDripper(BaristaLayout.DripperRimRadius + 0.02f, 0f);
            yield return TiltKettle(outside, PourPitch, 6);
            for (int i = 0; i < 240 && brew.SpilledG < _coffee.spillToleranceG + 10f; i++) yield return null;
            Assert.Greater(brew.SpilledG, _coffee.spillToleranceG, "倒到濾杯外面的水算灑了");
            Assert.AreEqual(wastedBefore, Kettle.WastedG, 1e-3f, "水落在濾杯旁邊：是灑了，不是沒對到濾杯");
            yield return LevelKettle();
            yield return PutKettleBack(rest);
            yield return WaitUntil(() => brew.Drained, 120f, "濾杯滴完");
            yield return TakeServer();
            DrinkResult result = _station.Server.Result;
            Assert.IsNotNull(result, "下壺裡有咖啡：拿起來就有結果");
            Assert.IsTrue(result.Has(DrinkNotes.Spilled), result.ToString());
            Assert.AreNotEqual(DrinkGrade.Great, result.Grade);
            Debug.Log($"[VR 手沖・倒到外面・吧台 {_yaw:0} 度] {result}；灑了 {brew.SpilledG:F1} g");
            VrTestUtil.AssertXrNotStarted("VR 的手沖：倒到外面");
        }

        // ---- 刻度盤 ----

        /// <summary>
        /// 拿著水壺時扣扳機，不會把濾杯「換濾紙」（2026-12-09：VR 倒水時不小心扣到扳機，正在沖的那一壺會被清掉）。
        /// 第八批 bar1：濾紙是真的一張，沖完用握把拿起來丟掉；扳機（不管哪隻手）都不再清濾杯。
        /// </summary>
        [UnityTest]
        public IEnumerator Trigger_WhileHoldingTheKettle_DoesNotChangeTheFilter_AnEmptyHandDoes()
        {
            yield return LoadScene();
            yield return StartWithGroundsInTheDripper();
            Dripper dripper = PourOver.Dripper;
            yield return TakeKettle();
            Intent? holding = VrIntentMapper.ForTrigger(HandSide.Right, dripper, null, Router);
            Assert.IsTrue(!holding.HasValue || holding.Value.Kind != IntentKind.Press, "拿著水壺的那隻手：扳機不會按濾杯");
            if (holding.HasValue) Router.Submit(holding.Value);
            yield return null;
            Assert.AreEqual(_coffee.pourDoseG, PourOver.GroundsG, 1e-3f, "粉還在濾杯裡");
            Assert.AreSame(Kettle, Router.HeldIn(HandSide.Right), "水壺還在手上");
            // 空著的那隻手：扳機也不會清濾杯（濾杯不是按鈕；濾紙要用握把拿起來丟掉）
            Intent? empty = VrIntentMapper.ForTrigger(HandSide.Left, dripper, null, Router);
            Assert.IsFalse(empty.HasValue && empty.Value.Kind == IntentKind.Press, "空著的手：扳機不是按下濾杯");
            yield return null;
            Assert.AreEqual(_coffee.pourDoseG, PourOver.GroundsG, 1e-3f, "粉還在濾杯裡");
            VrTestUtil.AssertXrNotStarted("拿著水壺扣扳機");
        }

        [UnityTest]
        public IEnumerator Ek43Dial_TurnsWithTheHand_LetsGoWhenTheHandIsTooFar_StaysWhereItWasLeft()
        {
            yield return LoadScene();
            StandAt(BaristaLayout.Ek43CenterX);
            Ek43Grinder ek43 = _station.Ek43;
            HingeControl dial = ek43.Dial;
            SegmentDisplay display = ek43.transform.Find("刻度").GetComponent<SegmentDisplay>();
            float perGrind = BaristaLayout.Ek43DialDegrees / (_coffee.grindMax - _coffee.grindMin);
            float start = ek43.Grind;
            Assert.AreEqual(_feel.ek43StartGrind, start, 0.05f, "一開始的刻度偏細");

            yield return GripDial(dial);
            Assert.AreSame(dial, Router.HeldIn(HandSide.Right));
            Assert.AreEqual(start, ek43.Grind, 1e-3f, "剛握住：刻度不會跳");
            // 手繞著刻度盤的軸轉兩格（從操作的人看順時鐘）：變粗兩格
            yield return TurnAbout(Right, dial.transform.position, DialAxis, 2f * perGrind, 10);
            Assert.AreEqual(start + 2f, ek43.Grind, 0.05f, "轉兩格：變粗兩格");
            Assert.AreEqual((start + 2f).ToString("0.0", CultureInfo.InvariantCulture), display.Text, "刻度的數字跟著變");
            // 往回轉一格：變細一格
            yield return TurnAbout(Right, dial.transform.position, DialAxis, -perGrind, 6);
            Assert.AreEqual(start + 1f, ek43.Grind, 0.05f, "往回轉一格");
            Assert.Less(Vector3.Distance(Right.transform.position, dial.GripPoint), 0.05f, "手跟著握點繞：一直在握點旁邊");
            Assert.AreSame(dial, Router.HeldIn(HandSide.Right), "手沒離開握點：一直握著");
            float kept = ek43.Grind;

            // 手（不轉）往自己這邊拉開，離握點超過自動放開的距離：自動放開，刻度不變
            yield return Move(Right, Right.transform.position + Offset(0f, 0f, -(_feel.mechanismReleaseDistance + 0.1f)), Right.transform.rotation, 6);
            yield return null;
            Assert.IsNull(Router.HeldIn(HandSide.Right), "手離太遠：自動放開");
            Assert.IsFalse(dial.IsHeld);
            Assert.AreEqual(kept, ek43.Grind, 1e-3f, "拉開的時候手沒有轉：刻度不變");

            // 放開之後刻度留在原位：手再怎麼轉都帶不到它
            yield return TurnAbout(Right, Right.transform.position, DialAxis, 60f, 8);
            yield return Frames(30);
            Assert.AreEqual(kept, ek43.Grind, 1e-3f, "放開之後刻度留在原位");
            Assert.AreEqual(kept.ToString("0.0", CultureInfo.InvariantCulture), display.Text);
            Debug.Log($"[VR 刻度盤・吧台 {_yaw:0} 度] {start:F2} → {kept:F2}（一格 {perGrind:F0} 度）");
            VrTestUtil.AssertXrNotStarted("VR 的手轉刻度盤");
        }
    }
}
