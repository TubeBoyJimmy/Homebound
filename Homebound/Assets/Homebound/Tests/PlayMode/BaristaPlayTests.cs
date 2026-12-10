using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 咖啡吧台（DESIGN.md §5 M5 第五批）：單獨搭一個吧台（<see cref="BarBench"/>），用意圖和「模擬的滑鼠」做一杯義式。
    /// 這裡測的是器材的功能和桌面的操作；VR 的手在 Tests/PlayMode/VR/VrBaristaTests。
    /// 時間用固定的步進（每一幀 1/30 秒的遊戲時間），所以一杯三十秒的萃取實際上不用等三十秒。
    /// 同一組測試跑兩次：吧台不轉，和轉 270 度（咖啡廳裡的吧台就是轉 270 度的，<c>CafeSpec.BarYaw</c>）——
    /// 機構不能偷用世界座標的方向。
    /// </summary>
    [TestFixture(0f)]
    [TestFixture(270f)]
    public class BaristaPlayTests
    {
        const HandSide Hand = HandSide.Right;
        readonly float _yaw;

        public BaristaPlayTests(float yaw)
        {
            _yaw = yaw;
        }
        const float Step = 1f / 30f;

        GameObject _root;
        InteractionRouter _router;
        BarStation _station;
        CoffeeSettings _coffee;
        BaristaFeel _feel;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = Step;
            _root = new GameObject("【自動測試】吧台");
            _router = new InteractionRouter();
            _coffee = new CoffeeSettings();
            _feel = new BaristaFeel();
            // 桌面的手（和 GameRoot 一樣掛在鏡頭上）：抓起來的工具會跟著它
            var cam = new GameObject("【自動測試】鏡頭");
            cam.transform.SetParent(_root.transform, false);
            Quaternion facing = Quaternion.Euler(0f, _yaw, 0f);
            cam.transform.localPosition = facing * new Vector3(1.4f, 0.6f, -0.5f);
            cam.transform.localRotation = facing;
            cam.AddComponent<PlayerHands>().Init(_router);
            _station = BarBench.Build(_root.transform, Vector3.zero, facing, _router, _coffee, _feel);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }

        // ---- 共用的步驟 ----

        IEnumerator WaitUntil(Func<bool> condition, float gameSeconds, string what)
        {
            for (float t = 0f; t < gameSeconds && !condition(); t += Step) yield return null;
            Assert.IsTrue(condition(), $"{what}（等了遊戲時間 {gameSeconds} 秒）");
        }

        IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        void Grab(IInteractable target)
        {
            IntentResult result = _router.Submit(Intent.Grab(Hand, target));
            Assert.IsTrue(result.Accepted, result.ToString());
        }

        void PutOn(ItemSocket socket)
        {
            IntentResult result = _router.Submit(Intent.Offer(Hand, socket));
            Assert.IsTrue(result.Accepted, result.ToString());
        }

        void Release()
        {
            IntentResult result = _router.Submit(Intent.Release(Hand));
            Assert.IsTrue(result.Accepted, result.ToString());
        }

        /// <summary>把手放上磨豆機、等磨完（或只等 seconds 秒就拿走）。回來時把手在手上。</summary>
        IEnumerator Grind(Portafilter portafilter, float seconds = -1f)
        {
            Grab(portafilter);
            PutOn(_station.Grinder.Fork);
            if (seconds < 0f) yield return WaitUntil(() => !_station.Grinder.Grinding && portafilter.DoseG > 1f, 10f, "磨到設定的克數");
            else for (float t = 0f; t < seconds; t += Step) yield return null;
            Grab(portafilter);
        }

        /// <summary>手上的把手放到填壓墊，拿填壓器壓到 pressure（按住時滑鼠每一幀動 wobble 度），放回填壓器。回來時手是空的、把手在填壓墊上。</summary>
        IEnumerator Tamp(Portafilter portafilter, float pressure = 1f, float wobble = 0f)
        {
            PutOn(_station.TampMat);
            Tamper tamper = _station.Tamper;
            Grab(tamper);
            for (int i = 0; i < 300 && tamper.Pressure < pressure - 1e-3f; i++)
            {
                tamper.DriveByPointer(new PointerDrive { Use = true, UseDown = i == 0, Aimed = portafilter, Delta = new Vector2(wobble, 0f), DeltaTime = Step });
                yield return null;
            }
            tamper.DriveByPointer(new PointerDrive { UseUp = true, Aimed = portafilter, DeltaTime = Step });
            Release();
            yield return WaitUntil(() => tamper.Socket != null, 2f, "填壓器飛回原位");
        }

        /// <summary>把填壓墊上的把手裝到沖煮頭、放一個杯子到它下面。回來時手是空的。</summary>
        IEnumerator LoadGroup(EspressoGroup group, Portafilter portafilter, Cup cup)
        {
            Grab(portafilter);
            PutOn(group.Seat);
            yield return WaitUntil(() => group.Locked, 2f, "把手自動轉到鎖緊");
            if (cup != null)
            {
                Grab(cup);
                PutOn(group.Tray);
            }
        }

        static void Push(HingeControl hinge, Vector2 delta)
        {
            hinge.DriveByPointer(new PointerDrive { Use = true, Delta = delta, DeltaTime = Step });
        }

        // ---- 一開始的樣子 ----

        [UnityTest]
        public IEnumerator Bench_StartsTidy_EverythingHasItsPlace()
        {
            yield return Frames(20);
            Assert.AreEqual(4, _station.Groups.Count, "Strada、Leva 各兩個沖煮頭");
            Assert.AreEqual(2, _station.Portafilters.Count);
            // 第八批 bar1：Leva 的溫杯格柵上多了 Leva 用的濃縮杯、卡布奇諾杯、拿鐵杯（加在最後面，前面的索引照舊）
            Assert.AreEqual(BaristaLayout.CupCount + BaristaLayout.MugCount + BaristaLayout.LevaCupCount + BaristaLayout.CappuccinoCupCount + BaristaLayout.LatteCupCount,
                _station.Cups.Count, "濃縮杯＋馬克杯＋Leva 格柵上的杯子");
            Assert.IsNotNull(_station.Grinder);
            Assert.IsNotNull(_station.KnockBox);
            Assert.IsNotNull(_station.TampMat);
            Assert.AreEqual(1, _station.ServingSpots.Count);
            foreach (Portafilter p in _station.Portafilters)
            {
                Assert.IsNotNull(p.SeatedIn, "沖煮把手平常插在沖煮頭上");
                Assert.IsTrue(p.SeatedIn.Locked, "而且鎖著");
                Assert.IsFalse(p.HasGrounds);
            }
            Assert.IsNotNull(_station.Tamper.Socket);
            foreach (Cup cup in _station.Cups) Assert.IsNotNull(cup.Socket, "杯子都在自己的位置");
            // 手沖的器材
            Assert.IsNotNull(_station.Ek43);
            Assert.IsNotNull(_station.PourOver);
            Assert.AreSame(_station.Server, _station.PourOver.ServerOnScale, "下壺在電子秤上");
            Assert.AreSame(_station.CatchCup, _station.Ek43.CatchSpot.Occupant, "接粉杯夾在出粉口");
            Assert.IsNotNull(_station.BeanCup.Socket);
            Assert.IsNotNull(_station.Kettle.Socket);
            Assert.AreEqual(_coffee.pourDoseG, _station.BeanCup.BeansG, 1e-3f, "豆杯裡是一份豆子");
            Assert.AreEqual(_feel.ek43StartGrind, _station.Ek43.Grind, 0.05f, "一開始的刻度偏細");
            // 工具平常放的位置不能和器材的機身重疊（例如杯子不能擺進咖啡機裡面）；工具和工具之間也不能重疊
            CarryItem[] items = _station.GetComponentsInChildren<CarryItem>();
            foreach (CarryItem item in items)
            {
                Bounds own = item.GetComponent<Collider>().bounds;
                own.Expand(-0.006f);
                foreach (Collider solid in _station.GetComponentsInChildren<Collider>())
                {
                    if (!solid.name.EndsWith("（實心）")) continue;
                    Assert.IsFalse(own.Intersects(solid.bounds), $"{item.InteractableName} 和 {solid.transform.parent.name} 的{solid.name}重疊");
                }
                foreach (CarryItem other in items)
                {
                    if (other == item) continue;
                    Bounds theirs = other.GetComponent<Collider>().bounds;
                    theirs.Expand(-0.006f);
                    Assert.IsFalse(own.Intersects(theirs), $"{item.InteractableName} 和 {other.InteractableName} 重疊");
                }
            }
            // 外觀只畫在「外觀」底下，而且裡面沒有碰撞體、沒有腳本
            foreach (Transform t in _station.GetComponentsInChildren<Transform>())
            {
                if (t.name != BarBench.VisualName) continue;
                Assert.IsEmpty(t.GetComponentsInChildren<Collider>(true), $"{t.parent.name} 的外觀不能有碰撞體");
                Assert.IsEmpty(t.GetComponentsInChildren<MonoBehaviour>(true), $"{t.parent.name} 的外觀不能有腳本");
            }
            foreach (Renderer r in _station.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<SegmentDisplay>() != null) continue;
                Transform t = r.transform;
                while (t != null && t.name != BarBench.VisualName) t = t.parent;
                Assert.IsNotNull(t, $"{r.name}：看得到的東西都要在「外觀」底下");
            }
            foreach (EspressoGroup group in _station.Groups)
            {
                Assert.AreEqual(0f, group.PressureBar, "一開始沒有壓力");
                Assert.IsFalse(group.Brewing);
            }
            Assert.IsEmpty(_feel.Validate());
            // 所有零件都在檯面的範圍內（吧台座標）
            // 吧台第二輪 B 段：後櫃的牛奶冰箱、可可粉（在你背後的另一個檯面）照後櫃的範圍檢查，一樣嚴格（把手可以伸出櫃子正面一點）
            Homebound.Runtime.Locations.CafeSpec.Footprint back = Homebound.Runtime.Locations.CafeSpec.BackCounter;
            Vector3 backA = BaristaLayout.FromCafe(new Vector3(back.XMin, 0f, back.ZMin)), backB = BaristaLayout.FromCafe(new Vector3(back.XMax, 0f, back.ZMax));
            foreach (Collider c in _station.GetComponentsInChildren<Collider>())
            {
                // 換成吧台座標（吧台可能是轉過的）：用碰撞體外框的八個角
                Bounds world = c.bounds;
                var b = new Bounds(_station.transform.InverseTransformPoint(world.center), Vector3.zero);
                for (int corner = 0; corner < 8; corner++)
                    b.Encapsulate(_station.transform.InverseTransformPoint(world.center + Vector3.Scale(world.extents,
                        new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f))));
                if (OnTheBackCounter(c.transform))
                {
                    Assert.That(b.min.x, Is.GreaterThan(Mathf.Min(backA.x, backB.x) - 0.01f), c.name + "（後櫃）");
                    Assert.That(b.max.x, Is.LessThan(Mathf.Max(backA.x, backB.x) + 0.01f), c.name + "（後櫃）");
                    Assert.That(b.min.z, Is.GreaterThan(Mathf.Min(backA.z, backB.z) - 0.01f), c.name + "（後櫃）");
                    Assert.That(b.max.z, Is.LessThan(Mathf.Max(backA.z, backB.z) + 0.12f), c.name + "（後櫃）：把手可以伸出櫃子正面一點");
                    Assert.That(b.min.y, Is.GreaterThan(-Homebound.Runtime.Locations.CafeSpec.CounterHeight - 0.01f), c.name + "（後櫃）：在地板上面");
                    continue;
                }
                Assert.That(b.min.x, Is.GreaterThan(-0.05f), c.name);
                Assert.That(b.max.x, Is.LessThan(BaristaLayout.Length), c.name);
                Assert.That(b.min.z, Is.GreaterThan(-0.12f), c.name + "：握柄可以伸出檯面邊緣一點");
                Assert.That(b.max.z, Is.LessThan(BaristaLayout.CounterDepth + 0.01f), c.name);
                Assert.That(b.min.y, Is.GreaterThan(-0.01f), c.name);
            }
        }

        /// <summary>吧台第二輪 B 段：後櫃上的東西（牛奶冰箱、可可粉那一區，連同放在那裡的牛奶瓶、量匙、攪拌匙）。</summary>
        static bool OnTheBackCounter(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name == "牛奶冰箱" || t.name == "可可粉") return true;
            return false;
        }

        // ---- 一杯義式（Strada，桌面的操作）----

        [UnityTest]
        public IEnumerator Strada_GrindTampLockPull_IsAGreatEspresso_ThenKnockAndServe()
        {
            EspressoGroup group = _station.Groups[0];
            Portafilter portafilter = _station.Portafilters[0];
            Cup cup = _station.Cups[0];
            yield return WaitUntil(() => group.Locked, 2f, "一開始把手鎖著");

            yield return Grind(portafilter);
            Assert.AreEqual(_coffee.espressoDoseG, portafilter.DoseG, 0.01f, "定量：剛好磨到設定的克數");
            yield return Tamp(portafilter);
            Assert.IsTrue(portafilter.Tamped);
            Assert.That(portafilter.Tamp, Is.GreaterThanOrEqualTo(_coffee.tampEnough));
            Assert.AreEqual(0f, portafilter.TiltDegrees, 1e-4f, "按住時滑鼠沒動：沒有壓歪");
            yield return LoadGroup(group, portafilter, cup);

            // 握住撥桿、往左拖到底
            HingeControl paddle = group.GetComponentInParent<Transform>().parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            Grab(paddle);
            Push(paddle, new Vector2(-200f, 0f));
            Assert.AreEqual(_feel.paddleMaxDegrees, paddle.Angle, 1e-3f);
            Assert.AreEqual(_coffee.fullPressureBar, group.PressureBar, 1e-3f, "撥到底是全壓");
            yield return null;
            Assert.IsNotNull(group.Shot, "開始萃取");
            Assert.IsTrue(group.Brewing);
            IntentResult take = _router.Submit(Intent.Release(Hand));
            Assert.IsTrue(take.Accepted);
            Assert.IsFalse(_router.Submit(Intent.Grab(Hand, portafilter)).Accepted, "萃取中把手拿不下來");

            yield return WaitUntil(() => cup.LiquidG >= _coffee.espressoYieldG - 1.2f, 60f, "杯子裡接到目標的液重");
            Assert.That(group.Shot.FirstDropSeconds, Is.InRange(4f, 9f), "幾秒之後才滴第一滴");
            // 撥回去
            Grab(paddle);
            Push(paddle, new Vector2(200f, 0f));
            Release();
            Assert.AreEqual(0f, group.PressureBar);
            yield return WaitUntil(() => group.Shot == null, 5f, "滴完、這一次萃取結束");

            Assert.IsNotNull(cup.Result, "杯子有結果了");
            Assert.AreEqual(DrinkKind.Espresso, cup.Result.Kind);
            Assert.AreEqual(DrinkGrade.Great, cup.Result.Grade, cup.Result.ToString());
            Assert.AreEqual(DrinkTaste.Balanced, cup.Result.Taste);
            Assert.AreEqual(cup.LiquidG, cup.Result.WaterG, 0.01f);
            Assert.IsTrue(portafilter.Spent, "粉餅用過了");
            Assert.AreSame(cup.Result, group.LastResult);

            // 敲渣：拿著把手對敲渣桶「使用」，把手留在手上
            Grab(portafilter);
            IntentResult knock = _router.Submit(Intent.Use(Hand, _station.KnockBox));
            Assert.IsTrue(knock.Accepted, knock.ToString());
            Assert.IsFalse(portafilter.HasGrounds);
            Assert.IsFalse(portafilter.Spent);
            Assert.AreSame(portafilter, _router.HeldIn(Hand));
            Assert.IsFalse(_router.Submit(Intent.Use(Hand, _station.KnockBox)).Accepted, "空的把手不用敲");
            PutOn(group.Seat);

            // 出杯
            Cup served = null;
            _station.Served += (_, c) => served = c;
            Grab(cup);
            PutOn(_station.ServingSpots[0].Socket);
            Assert.AreSame(cup, served, "放到出杯的位置：通知吧台");
            Assert.AreSame(cup, _station.ServingSpots[0].Cup);
            Assert.AreEqual(DrinkGrade.Great, served.Result.Grade);
        }

        [UnityTest]
        public IEnumerator Strada_Paddle_FirstPartIsPreinfusion_AndTheShotStillComesOutGreat()
        {
            EspressoGroup group = _station.Groups[0];
            Portafilter portafilter = _station.Portafilters[0];
            Cup cup = _station.Cups[0];
            yield return Grind(portafilter);
            yield return Tamp(portafilter);
            yield return LoadGroup(group, portafilter, cup);
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            Grab(paddle);
            // 先撥一點點：低壓（預浸）
            paddle.SetAngle((_feel.paddleDeadDegrees + _feel.paddlePreinfusionDegrees) / 2f);
            Assert.AreEqual(_feel.paddlePreinfusionBar, group.PressureBar, 1e-3f);
            for (float t = 0f; t < 6f; t += Step) yield return null;
            Assert.IsNotNull(group.Shot);
            Assert.AreEqual(0f, cup.LiquidG, "預浸的時候還沒滴");
            paddle.SetAngle(_feel.paddleMaxDegrees);
            yield return WaitUntil(() => cup.LiquidG >= _coffee.espressoYieldG - 1.2f, 60f, "接到目標的液重");
            paddle.SetAngle(0f);
            Release();
            yield return WaitUntil(() => group.Shot == null, 5f, "結束");
            Assert.AreEqual(DrinkGrade.Great, cup.Result.Grade, cup.Result.ToString());
            Assert.IsTrue(cup.Result.Has(DrinkNotes.GoodPreinfusion));
        }

        [UnityTest]
        public IEnumerator PaddlePressure_DeadZone_Preinfusion_Full()
        {
            yield return null;
            float full = _coffee.fullPressureBar;
            Assert.AreEqual(0f, StradaPaddle.PressureAt(0f, _feel, full));
            Assert.AreEqual(0f, StradaPaddle.PressureAt(_feel.paddleDeadDegrees, _feel, full), "一開始的幾度是關");
            Assert.AreEqual(_feel.paddlePreinfusionBar, StradaPaddle.PressureAt(_feel.paddleDeadDegrees + 1f, _feel, full));
            Assert.AreEqual(_feel.paddlePreinfusionBar, StradaPaddle.PressureAt(_feel.paddlePreinfusionDegrees, _feel, full));
            float mid = StradaPaddle.PressureAt((_feel.paddlePreinfusionDegrees + _feel.paddleMaxDegrees) / 2f, _feel, full);
            Assert.That(mid, Is.GreaterThan(_feel.paddlePreinfusionBar).And.LessThan(full));
            Assert.AreEqual(full, StradaPaddle.PressureAt(_feel.paddleMaxDegrees, _feel, full), 1e-4f);
        }

        // ---- 拉霸（Leva）----

        [UnityTest]
        public IEnumerator Leva_PullHoldLetGo_SpringReturns_TakeTheCupAtTheRightWeight()
        {
            EspressoGroup group = _station.Groups[2];
            Portafilter portafilter = _station.Portafilters[1];
            Cup cup = _station.Cups[1];
            Assert.AreSame(group, portafilter.SeatedIn, "第二支把手平常在 Leva 的第一個沖煮頭");
            LevaLever lever = group.transform.parent.Find(group.GroupName + " 的拉霸").GetComponent<LevaLever>();
            HingeControl hinge = lever.Hinge;
            yield return Grind(portafilter);
            yield return Tamp(portafilter);
            yield return LoadGroup(group, portafilter, cup);

            // 沒拉到底就放手：彈回去，什麼都沒發生
            Grab(hinge);
            Push(hinge, new Vector2(0f, -10f));
            Assert.That(hinge.Value01, Is.GreaterThan(0.1f).And.LessThan(_feel.leverCockedFraction));
            Release();
            yield return WaitUntil(() => Mathf.Approximately(hinge.Angle, hinge.MinAngle), 3f, "彈回頂端");
            Assert.IsNull(group.Shot);
            Assert.IsFalse(lever.Returning);

            // 拉到底、停六秒（預浸）
            Grab(hinge);
            Push(hinge, new Vector2(0f, -100f));
            yield return null;
            Assert.IsTrue(lever.HeldDown, "拉到底了");
            Assert.AreEqual(_coffee.leverLineBar, group.PressureBar, 1e-3f, "拉著的時候是水壓（預浸）");
            for (float t = 0f; t < 6f; t += Step) yield return null;
            Assert.IsNotNull(group.Shot);
            Assert.AreEqual(0f, cup.LiquidG, "預浸的時候還沒滴");

            // 放手：彈簧接手，拉霸鎖住、慢慢回去
            Release();
            Assert.IsTrue(lever.Returning);
            Assert.IsTrue(hinge.Locked);
            Assert.IsFalse(_router.Submit(Intent.Grab(Hand, hinge)).Accepted, "回彈的時候抓不住");
            Assert.That(group.PressureBar, Is.EqualTo(_coffee.leverPeakBar).Within(0.5f));
            float angleAtRelease = hinge.Angle;
            yield return WaitUntil(() => cup.LiquidG >= _coffee.espressoYieldG - 1.2f, 60f, "接到目標的液重");
            Assert.Less(hinge.Angle, angleAtRelease - 20f, "拉霸已經回去一大段了");
            Assert.Less(group.PressureBar, _coffee.leverPeakBar - 1f, "壓力一路往下降");

            // 把杯子拿走：這一杯算到這裡
            Grab(cup);
            Assert.IsNotNull(cup.Result, "拿走的那一刻就有結果");
            Assert.AreEqual(DrinkGrade.Great, cup.Result.Grade, cup.Result.ToString());
            Assert.IsTrue(cup.Result.Has(DrinkNotes.GoodPreinfusion));
            float taken = cup.LiquidG;
            PutOn(_station.ServingSpots[0].Socket);

            // 彈簧走完：回到頂、解鎖；杯子裡沒有再增加
            yield return WaitUntil(() => !lever.Returning && group.Shot == null && !hinge.Locked, 40f, "彈簧走完");
            Assert.AreEqual(hinge.MinAngle, hinge.Angle, 0.5f);
            Assert.AreEqual(taken, cup.LiquidG, 1e-4f);
            Assert.IsTrue(portafilter.Spent);
        }

        [UnityTest]
        public IEnumerator Leva_WithoutAPortafilter_JustRinses_AndStillReturns()
        {
            EspressoGroup group = _station.Groups[3];
            Assert.IsNull(group.Loaded, "Leva 的第二個沖煮頭平常是空的");
            LevaLever lever = group.transform.parent.Find(group.GroupName + " 的拉霸").GetComponent<LevaLever>();
            Grab(lever.Hinge);
            Push(lever.Hinge, new Vector2(0f, -100f));
            yield return null;
            Assert.IsTrue(lever.HeldDown);
            Release();
            yield return null;
            Assert.IsTrue(group.Rinsing, "沒有把手：只是出水");
            Assert.IsNull(group.Shot);
            yield return WaitUntil(() => !lever.Returning && !lever.Hinge.Locked, 15f, "照樣走完");
            Assert.IsNull(group.LastResult);
        }

        // ---- 做得不好的那幾種 ----

        [UnityTest]
        public IEnumerator TakenOffTheGrinderEarly_IsUnderDosed_AndRunsFast()
        {
            EspressoGroup group = _station.Groups[0];
            Portafilter portafilter = _station.Portafilters[0];
            Cup cup = _station.Cups[0];
            yield return Grind(portafilter, seconds: 2.5f);
            Assert.That(portafilter.DoseG, Is.InRange(8f, _coffee.espressoDoseG - _coffee.espressoDoseToleranceG), "還沒磨完就拿走");
            yield return Tamp(portafilter);
            yield return LoadGroup(group, portafilter, cup);
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            Grab(paddle);
            paddle.SetAngle(_feel.paddleMaxDegrees);
            yield return WaitUntil(() => cup.LiquidG >= _coffee.espressoYieldG - 1.5f, 60f, "接到目標的液重");
            paddle.SetAngle(0f);
            Release();
            yield return WaitUntil(() => group.Shot == null, 5f, "結束");
            Assert.IsTrue(cup.Result.Has(DrinkNotes.UnderDosed), cup.Result.ToString());
            Assert.IsTrue(cup.Result.Has(DrinkNotes.TooFast));
            Assert.AreEqual(DrinkTaste.Sour, cup.Result.Taste);
            Assert.AreNotEqual(DrinkGrade.Great, cup.Result.Grade);
        }

        [UnityTest]
        public IEnumerator Tamping_LightOrCrooked_IsRecordedOnThePortafilter()
        {
            Portafilter portafilter = _station.Portafilters[0];
            yield return Grind(portafilter);
            // 只壓一點點、而且按住時滑鼠一直動
            yield return Tamp(portafilter, pressure: 0.3f, wobble: 1.5f);
            Assert.IsTrue(portafilter.Tamped);
            Assert.That(portafilter.Tamp, Is.InRange(0.25f, 0.45f));
            Assert.That(portafilter.TiltDegrees, Is.GreaterThan(_coffee.tampLevelDegrees), "按住時滑鼠動：壓歪了");
            // 再壓一次、壓到底、手不動：力道補上了，歪的角度換成這一次的
            Tamper tamper = _station.Tamper;
            Grab(tamper);
            for (int i = 0; i < 300 && tamper.Pressure < 0.999f; i++)
            {
                tamper.DriveByPointer(new PointerDrive { Use = true, Aimed = portafilter, DeltaTime = Step });
                yield return null;
            }
            Assert.AreSame(portafilter, tamper.Pressing);
            tamper.DriveByPointer(new PointerDrive { UseUp = true, Aimed = portafilter, DeltaTime = Step });
            Assert.IsNull(tamper.Pressing);
            Assert.AreEqual(1f, portafilter.Tamp, 1e-3f);
            Assert.AreEqual(0f, portafilter.TiltDegrees, 1e-4f);
            // 把手裝在沖煮頭上、拿在手上、沒有粉：都不能壓
            Assert.IsTrue(Tamper.CanTamp(portafilter));
            Release();
            Grab(portafilter);
            Assert.IsFalse(Tamper.CanTamp(portafilter), "拿在手上不能壓");
            PutOn(_station.Groups[0].Seat);
            Assert.IsFalse(Tamper.CanTamp(portafilter), "裝在沖煮頭上不能壓");
            Assert.IsFalse(Tamper.CanTamp(_station.Portafilters[1]), "沒有粉不能壓");
        }

        [UnityTest]
        public IEnumerator NoCup_TheShotIsLost_ButThePuckIsStillSpent()
        {
            EspressoGroup group = _station.Groups[0];
            Portafilter portafilter = _station.Portafilters[0];
            yield return Grind(portafilter);
            yield return Tamp(portafilter);
            yield return LoadGroup(group, portafilter, cup: null);
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            Grab(paddle);
            paddle.SetAngle(_feel.paddleMaxDegrees);
            yield return WaitUntil(() => group.Shot != null && group.Shot.YieldG > 20f, 40f, "流了一些");
            paddle.SetAngle(0f);
            Release();
            yield return WaitUntil(() => group.Shot == null, 5f, "結束");
            Assert.IsTrue(portafilter.Spent);
            Assert.AreEqual(DrinkGrade.Poor, group.LastResult.Grade, "沒放杯子");
            Assert.AreEqual(0f, group.LastResult.WaterG);
            // 用過的粉餅：再加壓只是出水，不算一杯；磨豆機也不收
            Grab(paddle);
            paddle.SetAngle(_feel.paddleMaxDegrees);
            yield return null;
            yield return null;
            Assert.IsNull(group.Shot);
            Assert.IsTrue(group.Rinsing);
            paddle.SetAngle(0f);
            Release();
            yield return null;
            Grab(portafilter);
            IntentResult regrind = _router.Submit(Intent.Offer(Hand, _station.Grinder.Fork));
            Assert.IsFalse(regrind.Accepted);
            StringAssert.Contains("先敲掉", regrind.Reason);
        }

        // ---- 放置點、工具 ----

        [UnityTest]
        public IEnumerator Sockets_OnlyTakeTheRightThing_OneAtATime()
        {
            yield return Frames(15);
            Cup cup = _station.Cups[0];
            Grab(cup);
            IntentResult wrong = _router.Submit(Intent.Offer(Hand, _station.Grinder.Fork));
            Assert.IsFalse(wrong.Accepted, "杯子不能放在磨豆機的把手架");
            StringAssert.Contains("不能放在這裡", wrong.Reason);
            Assert.IsFalse(_router.Submit(Intent.Offer(Hand, _station.Groups[1].Seat)).Accepted, "杯子不能裝進沖煮頭");
            ItemSocket tray = _station.Groups[1].Tray;
            PutOn(tray);
            Assert.AreSame(cup, tray.Occupant);
            Assert.AreSame(tray, cup.Socket);
            Assert.Less(Vector3.Distance(cup.transform.position, tray.transform.position), 1e-4f, "杯子的原點對到放置點");
            // 這個位置已經有杯子了
            Grab(_station.Cups[1]);
            IntentResult full = _router.Submit(Intent.Offer(Hand, tray));
            Assert.IsFalse(full.Accepted);
            StringAssert.Contains("已經有東西", full.Reason);
            Release();
            // 拿起來：放置點空了
            Grab(cup);
            Assert.IsNull(tray.Occupant);
            Assert.IsNull(cup.Socket);
            // R13 的白名單沒有變：「使用」不在對角色允許的動作裡
            Assert.IsFalse(InteractionRouter.IsAllowedOnCharacter(IntentKind.Use));
        }

        [UnityTest]
        public IEnumerator ReleasedInMidAir_ToolsFlyBackHome_AndFollowTheHandWhileHeld()
        {
            yield return Frames(15);
            Cup cup = _station.Cups[2];
            ItemSocket home = cup.Socket;
            Vector3 homePosition = cup.transform.position;
            Grab(cup);
            yield return null;
            PlayerHands hands = _root.GetComponentInChildren<PlayerHands>();
            Assert.AreSame(hands.AnchorOf(Hand), cup.transform.parent, "拿在手上：跟著手");
            Assert.Greater(Vector3.Distance(cup.transform.position, homePosition), 0.3f);
            Assert.IsFalse(cup.GetComponent<Collider>().enabled, "拿著時不擋準心");
            Release();
            Assert.IsTrue(cup.IsReturning);
            yield return WaitUntil(() => cup.Socket == home, 2f, "飛回原本的放置點");
            Assert.Less(Vector3.Distance(cup.transform.position, homePosition), 1e-3f);
            Assert.IsTrue(cup.GetComponent<Collider>().enabled);
            // 整理吧台：放在別處的工具回到原位
            Grab(cup);
            PutOn(_station.ServingSpots[0].Socket);
            _station.TidyUp();
            Assert.AreSame(home, cup.Socket);
        }

        // ---- 鉸鏈 ----

        [UnityTest]
        public IEnumerator Hinge_FollowsTheHandAroundItsAxis_WithoutJumpingOnGrab()
        {
            yield return null;
            LevaLever lever = _station.Groups[3].transform.parent.Find(_station.Groups[3].GroupName + " 的拉霸").GetComponent<LevaLever>();
            HingeControl hinge = lever.Hinge;
            Vector3 pivot = hinge.transform.position;
            Grab(hinge);
            // 手不在握點上（偏了幾公分）也不會跳：抓住的那一刻記下差多少
            Vector3 start = hinge.GripPoint + new Vector3(0f, -0.03f, -0.02f);
            hinge.DriveByHand(Hand, start, Quaternion.identity, Step);
            Assert.AreEqual(0f, hinge.Angle, 1e-3f, "剛抓住：角度不變");
            // 手繞著軸心往自己這邊（−Z）、往下轉 60 度
            Vector3 arm = start - pivot;
            Vector3 turned = Quaternion.AngleAxis(60f, hinge.transform.parent.TransformDirection(Vector3.left)) * arm;
            hinge.DriveByHand(Hand, pivot + turned, Quaternion.identity, Step);
            Assert.AreEqual(60f, hinge.Angle, 0.5f, "手轉 60 度，拉霸跟著轉 60 度");
            Assert.Less(Vector3.Dot(turned - arm, _station.transform.forward), 0f, "是往操作的人這邊拉（吧台的 −Z）");
            // 握點跟著動
            Assert.Less(Vector3.Distance(hinge.GripPoint, pivot + Quaternion.AngleAxis(60f, hinge.transform.parent.TransformDirection(Vector3.left)) * (hinge.GripPoint - pivot)), 0.5f);
            // 超過範圍會停在邊界
            Vector3 far = Quaternion.AngleAxis(170f, hinge.transform.parent.TransformDirection(Vector3.left)) * arm;
            hinge.DriveByHand(Hand, pivot + far, Quaternion.identity, Step);
            Assert.AreEqual(_feel.leverDownDegrees, hinge.Angle, 1e-3f);
            Release();
        }

        [UnityTest]
        public IEnumerator Hinge_TwistMode_FollowsTheHandRotation()
        {
            yield return null;
            var go = new GameObject("【自動測試】刻度盤");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<SphereCollider>().radius = 0.05f;
            var dial = go.AddComponent<HingeControl>();
            dial.Configure("刻度盤", Vector3.back, new Vector3(0f, 0.06f, 0f), 0f, 300f, HingeDrive.Twist, new Vector2(1f, 0f), 0.3f);
            float seen = -1f;
            dial.Changed += angle => seen = angle;
            Grab(dial);
            Quaternion hand = Quaternion.Euler(10f, 20f, 30f);
            dial.DriveByHand(Hand, Vector3.zero, hand, Step);
            Assert.AreEqual(0f, dial.Angle);
            Vector3 axis = dial.transform.parent.TransformDirection(Vector3.back);
            // 手繞著刻度盤的軸轉 40 度、再 40 度：刻度盤跟著累加（可以轉超過半圈）
            for (int i = 1; i <= 6; i++)
            {
                dial.DriveByHand(Hand, Vector3.zero, Quaternion.AngleAxis(40f * i, axis) * hand, Step);
                Assert.AreEqual(40f * i, dial.Angle, 0.2f);
            }
            Assert.AreEqual(240f, seen, 0.2f);
            // 手往別的方向歪不算
            dial.DriveByHand(Hand, Vector3.zero, Quaternion.AngleAxis(25f, Vector3.Cross(axis, Vector3.up).normalized) * Quaternion.AngleAxis(240f, axis) * hand, Step);
            Assert.AreEqual(240f, dial.Angle, 1.5f);
            Release();
            Assert.AreEqual(90f, HingeControl.TwistDegrees(Quaternion.AngleAxis(90f, Vector3.up), Vector3.up), 1e-3f);
            Assert.AreEqual(-90f, HingeControl.TwistDegrees(Quaternion.AngleAxis(-90f, Vector3.up), Vector3.up), 1e-3f);
        }

        // ---- 桌面的對應 ----

        [UnityTest]
        public IEnumerator DesktopMapping_HoldLeftButtonOnMechanisms_EForToolsAndSockets()
        {
            yield return Frames(15);
            HingeControl paddle = _station.Groups[0].transform.parent.Find(_station.Groups[0].GroupName + " 的撥桿").GetComponent<HingeControl>();
            // 手是空的、對準撥桿：左鍵握住；E 也可以（切換式）
            Intent? down = DesktopIntentMapper.ResolveUseDown(paddle, _router);
            Assert.IsTrue(down.HasValue);
            Assert.AreEqual(IntentKind.Grab, down.Value.Kind);
            StringAssert.Contains("[按住左鍵]", DesktopIntentMapper.PromptFor(paddle, _router));
            // 對準杯子：左鍵不做事（杯子是用 E 拿的工具）
            Assert.IsFalse(DesktopIntentMapper.ResolveUseDown(_station.Cups[0], _router).HasValue);
            Assert.IsFalse(DesktopIntentMapper.ResolveUseDown(null, _router).HasValue);

            Assert.IsTrue(_router.Submit(down.Value).Accepted);
            StringAssert.Contains("往左拖", DesktopIntentMapper.PromptFor(null, _router), "握著的時候提示怎麼拖");
            Assert.IsFalse(DesktopIntentMapper.ResolveUseUp(_router, grabbedByHolding: false).HasValue, "用 E 握住的：放開左鍵不放手");
            Intent? up = DesktopIntentMapper.ResolveUseUp(_router, grabbedByHolding: true);
            Assert.AreEqual(IntentKind.Release, up.Value.Kind);
            Assert.IsTrue(_router.Submit(up.Value).Accepted);

            // 拿著把手：對準放置點是「放到」，對準敲渣桶是「敲掉粉餅」（要有粉）
            Portafilter portafilter = _station.Portafilters[0];
            Grab(portafilter);
            Intent? onFork = DesktopIntentMapper.ResolvePrimary(_station.Grinder.Fork, _router);
            Assert.AreEqual(IntentKind.Offer, onFork.Value.Kind);
            StringAssert.Contains("放到 磨豆機的把手架", DesktopIntentMapper.PromptFor(_station.Grinder.Fork, _router));
            Intent? knock = DesktopIntentMapper.ResolvePrimary(_station.KnockBox, _router);
            Assert.AreEqual(IntentKind.Use, knock.Value.Kind);
            StringAssert.Contains("把手是空的", DesktopIntentMapper.PromptFor(_station.KnockBox, _router));
            portafilter.AddGrounds(18f);
            StringAssert.Contains("敲掉粉餅", DesktopIntentMapper.PromptFor(_station.KnockBox, _router));
            // 拿著工具時左鍵不會去握別的機構
            Assert.IsFalse(DesktopIntentMapper.ResolveUseDown(paddle, _router).HasValue);
            // 拿著杯子對準把手架：直接說不行的原因
            Release();
            Grab(_station.Cups[0]);
            StringAssert.Contains("不能放在這裡", DesktopIntentMapper.PromptFor(_station.Grinder.Fork, _router));
        }

        // ---- 手沖 ----

        /// <summary>拿著水壺，往濾杯注水（桌面：按住左鍵，準心在濾杯上畫圈），注到秤上顯示 untilG 公克為止。</summary>
        IEnumerator PourUntil(float untilG, Func<float, float> radius01 = null)
        {
            Kettle kettle = _station.Kettle;
            PourOverStation pourOver = _station.PourOver;
            Vector3 centre = pourOver.DripperCentre + Vector3.up * (BaristaLayout.DripperRimY - BaristaLayout.DripperBedY);
            float t = 0f;
            for (int i = 0; i < 6000 && (pourOver.Brew == null || pourOver.Brew.PouredG < untilG); i++)
            {
                float r = (radius01 != null ? radius01(t) : 0.5f + 0.42f * Mathf.Sin(t * 1.7f)) * BaristaLayout.DripperBedRadius;
                Vector3 aim = centre + new Vector3(Mathf.Cos(t * 3.1f), 0f, Mathf.Sin(t * 3.1f)) * r;
                kettle.DriveByPointer(new PointerDrive { Use = true, HasAimPoint = true, AimPoint = aim, Aimed = pourOver.Dripper, DeltaTime = Step });
                t += Step;
                yield return null;
            }
            kettle.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
        }

        /// <summary>折濾紙、放進濾杯（第八批 bar1 多的兩步）、倒豆、設刻度、磨、把粉倒進濾杯。回來時手是空的。</summary>
        IEnumerator GrindForPourOver(float grind)
        {
            BarTestSteps.FoldAndPlaceFilter(_router, _station, Hand);
            Ek43Grinder ek43 = _station.Ek43;
            Grab(_station.BeanCup);
            IntentResult beans = _router.Submit(Intent.Use(Hand, ek43.Hopper));
            Assert.IsTrue(beans.Accepted, beans.ToString());
            Release();
            Grab(ek43.Dial);
            // 刻度盤：滑鼠往右拖，一刻度 = 270 ÷ 15 度
            float perGrind = BaristaLayout.Ek43DialDegrees / (_coffee.grindMax - _coffee.grindMin);
            Push(ek43.Dial, new Vector2((grind - ek43.Grind) * perGrind / _feel.dialPointerGain, 0f));
            Release();
            Assert.AreEqual(grind, ek43.Grind, 0.02f);
            Assert.IsTrue(_router.Submit(Intent.Press(Hand, ek43.Switch)).Accepted);
            Assert.IsTrue(ek43.On);
            yield return WaitUntil(() => !ek43.On, 10f, "磨完自己關");
            Grab(_station.CatchCup);
            IntentResult grounds = _router.Submit(Intent.Use(Hand, _station.PourOver.Dripper));
            Assert.IsTrue(grounds.Accepted, grounds.ToString());
            Release();
            yield return WaitUntil(() => _station.CatchCup.Socket != null, 2f, "接粉杯飛回原位");
        }

        [UnityTest]
        public IEnumerator PourOver_GrindBloomPourInCircles_IsAGreatCup_ThenIntoAMugAndServed()
        {
            yield return Frames(10);
            Ek43Grinder ek43 = _station.Ek43;
            PourOverStation pourOver = _station.PourOver;
            Assert.IsFalse(_router.Submit(Intent.Use(Hand, ek43.Hopper)).Accepted, "空手不能倒豆子");
            yield return GrindForPourOver(_coffee.grindTarget);
            Assert.AreEqual(0f, _station.BeanCup.BeansG, "豆子倒完了");
            Assert.AreEqual(0f, ek43.HopperBeansG, 1e-3f);
            Assert.AreEqual(0f, ek43.SpilledG, "有接粉杯：沒有灑");
            Assert.AreEqual(_coffee.pourDoseG, pourOver.GroundsG, 0.05f, "粉都進濾杯了");
            Assert.AreEqual(_coffee.grindTarget, pourOver.Grind, 0.05f);
            Assert.IsNull(pourOver.Brew, "還沒注水");

            // 悶蒸：先注 40 公克，停下來等
            Grab(_station.Kettle);
            yield return PourUntil(40f);
            Assert.IsNotNull(pourOver.Brew);
            for (float t = 0f; t < 9f; t += Step)
            {
                _station.Kettle.DriveByPointer(new PointerDrive { DeltaTime = Step });
                yield return null;
            }
            Assert.IsTrue(pourOver.Brew.Bloomed, $"悶蒸（注了 {pourOver.Brew.BloomWaterG:F0} g 之後停了夠久）");
            // 再繞圈注到目標
            yield return PourUntil(_coffee.pourWaterG - 2f);
            Assert.AreEqual(0f, _station.Kettle.WastedG, 0.5f, "都注在濾杯裡");
            Release();
            yield return WaitUntil(() => pourOver.Brew.Drained, 120f, "濾杯滴完");

            SegmentDisplay grams = pourOver.transform.Find("秤的克數").GetComponent<SegmentDisplay>();
            SegmentDisplay time = pourOver.transform.Find("秤的碼表").GetComponent<SegmentDisplay>();
            Assert.That(int.Parse(grams.Text), Is.InRange((int)_coffee.pourWaterG - 3, (int)_coffee.pourWaterG + 6));
            StringAssert.IsMatch("^[23]:[0-5][0-9]$", time.Text, "碼表是 分:秒");

            // 把下壺拿起來：這一壺的結果就定了
            Server server = _station.Server;
            Assert.That(server.LiquidG, Is.GreaterThan(_coffee.pourWaterG - _coffee.groundsHoldGPerG * _coffee.pourDoseG - 12f), "粉吸住一些，其他的都滴到下壺");
            Assert.IsNull(server.Result);
            Grab(server);
            Assert.IsNotNull(server.Result);
            Assert.AreEqual(DrinkKind.PourOver, server.Result.Kind);
            Assert.AreEqual(DrinkGrade.Great, server.Result.Grade, server.Result.ToString());
            Assert.AreEqual(DrinkTaste.Balanced, server.Result.Taste);
            Assert.IsTrue(pourOver.Spent);
            string timeAtEnd = time.Text;

            // 倒進馬克杯、出杯
            Cup mug = _station.Cups[BaristaLayout.CupCount];
            Assert.That(mug.Height, Is.GreaterThan(BaristaLayout.GroupCupClearance));
            float inServer = server.LiquidG;
            IntentResult pour = _router.Submit(Intent.Use(Hand, mug));
            Assert.IsTrue(pour.Accepted, pour.ToString());
            Assert.AreEqual(inServer, mug.LiquidG, 0.01f);
            Assert.AreEqual(0f, server.LiquidG);
            Assert.AreEqual(DrinkGrade.Great, mug.Result.Grade);
            Assert.AreEqual(DrinkKind.PourOver, mug.Contents);
            Assert.IsFalse(_router.Submit(Intent.Use(Hand, mug)).Accepted, "下壺空了");
            Release();
            Cup served = null;
            _station.Served += (_, c) => served = c;
            Grab(mug);
            PutOn(_station.ServingSpots[0].Socket);
            Assert.AreSame(mug, served);

            // 沖過的粉要先換濾紙才能再沖（第八批 bar1：把濾紙連粉一起拿起來、丟進濾紙桶；以前是空手按濾杯）
            Assert.IsFalse(pourOver.CanTakeGrounds(out string why));
            StringAssert.Contains("換濾紙", why);
            Assert.IsFalse(_router.Submit(Intent.Press(Hand, pourOver.Dripper)).Accepted, "空手按濾杯不再換濾紙");
            BarTestSteps.DiscardFilter(_router, _station, Hand);
            Assert.IsFalse(pourOver.Spent);
            Assert.AreEqual(0f, pourOver.GroundsG);
            Assert.IsFalse(pourOver.CanTakeGrounds(out string noFilter), "濾杯是空的：要先放一張新的濾紙");
            StringAssert.Contains("還沒有濾紙", noFilter);
            BarTestSteps.FoldAndPlaceFilter(_router, _station, Hand);
            Assert.IsTrue(pourOver.CanTakeGrounds(out _));
            yield return null;
            Assert.AreEqual("0:00", time.Text, $"換濾紙之後碼表歸零（剛才是 {timeAtEnd}）");
        }

        [UnityTest]
        public IEnumerator PourOver_TooFine_NoBloom_CentreOnly_ComesOutPoor()
        {
            yield return Frames(10);
            PourOverStation pourOver = _station.PourOver;
            yield return GrindForPourOver(4f);
            Grab(_station.Kettle);
            // 一路注到底、只沖正中間
            yield return PourUntil(_coffee.pourWaterG - 2f, _ => 0.05f);
            Release();
            yield return WaitUntil(() => pourOver.Brew.Drained, 400f, "濾杯滴完（磨太細，滴很久）");
            Grab(_station.Server);
            DrinkResult result = _station.Server.Result;
            Assert.IsTrue(result.Has(DrinkNotes.TooFine), result.ToString());
            Assert.IsTrue(result.Has(DrinkNotes.NoBloom));
            Assert.IsTrue(result.Has(DrinkNotes.UnevenPour));
            Assert.IsTrue(result.Has(DrinkNotes.TooSlow));
            Assert.AreEqual(DrinkTaste.Bitter, result.Taste);
            Assert.AreEqual(DrinkGrade.Poor, result.Grade);
        }

        [UnityTest]
        public IEnumerator Ek43_NoCatchCup_SpillsTheGrounds_AndPouringOffTarget_WastesWater()
        {
            yield return Frames(10);
            Ek43Grinder ek43 = _station.Ek43;
            // 接粉杯拿走之後才開
            Grab(_station.CatchCup);
            ek43.AddBeans(10f);
            ek43.Toggle();
            yield return WaitUntil(() => !ek43.On, 10f, "磨完自己關");
            Assert.AreEqual(10f, ek43.SpilledG, 0.01f, "粉灑掉了");
            Assert.IsFalse(_station.CatchCup.HasGrounds);
            // 沒有豆子時開：空轉一下就自己關
            ek43.Toggle();
            yield return WaitUntil(() => !ek43.On, 3f, "空轉一下自己關");
            Release();
            yield return WaitUntil(() => _station.CatchCup.Socket != null, 2f, "接粉杯回原位");

            // 水壺：準心沒有對到濾杯（對到檯面）→ 水浪費掉
            Kettle kettle = _station.Kettle;
            Grab(kettle);
            for (int i = 0; i < 30; i++)
            {
                kettle.DriveByPointer(new PointerDrive { Use = true, HasAimPoint = true, AimPoint = _station.transform.TransformPoint(new Vector3(2.5f, 0f, 0.3f)), DeltaTime = Step });
                yield return null;
            }
            Assert.IsFalse(kettle.OnTarget);
            Assert.That(kettle.WastedG, Is.GreaterThan(4f));
            Assert.IsNull(_station.PourOver.Brew, "沒有粉、也沒注進濾杯：沒有開始");
            // 滾輪調水量
            float before = kettle.FlowGPerSecond;
            kettle.DriveByPointer(new PointerDrive { Use = true, Scroll = 2f, HasAimPoint = true, AimPoint = Vector3.zero, DeltaTime = Step });
            Assert.AreEqual(before + 2f, kettle.FlowGPerSecond, 1e-3f);
            kettle.DriveByPointer(new PointerDrive { Use = true, Scroll = 50f, HasAimPoint = true, AimPoint = Vector3.zero, DeltaTime = Step });
            Assert.AreEqual(_feel.kettleMaxFlow, kettle.FlowGPerSecond, 1e-3f, "有上限");
            Release();
        }

        [UnityTest]
        public IEnumerator Mug_IsTooTallForTheGroup_EspressoCupFits()
        {
            yield return Frames(10);
            Cup mug = _station.Cups[BaristaLayout.CupCount];
            Grab(mug);
            IntentResult result = _router.Submit(Intent.Offer(Hand, _station.Groups[0].Tray));
            Assert.IsFalse(result.Accepted);
            StringAssert.Contains("太高", result.Reason);
            Release();
            yield return null;
            Grab(_station.Cups[0]);
            PutOn(_station.Groups[0].Tray);
            // 重新開店：東西都回原位、倒空
            _station.Cups[0].AddLiquid(20f, DrinkKind.Espresso);
            _station.Portafilters[0].AddGrounds(18f);
            _station.BeanCup.Take(100f);
            _station.Reopen();
            Assert.AreEqual(0f, _station.Cups[0].LiquidG);
            Assert.IsFalse(_station.Portafilters[0].HasGrounds);
            Assert.AreEqual(_coffee.pourDoseG, _station.BeanCup.BeansG, 1e-3f);
            Assert.AreNotSame(_station.Groups[0].Tray, _station.Cups[0].Socket, "杯子回溫杯區了");
        }

        // ---- 顯示器 ----

        [UnityTest]
        public IEnumerator Displays_ShowGramsAndSeconds()
        {
            Portafilter portafilter = _station.Portafilters[0];
            yield return Grind(portafilter);
            SegmentDisplay grinderDisplay = _station.Grinder.GetComponentInChildren<SegmentDisplay>();
            Assert.AreEqual("18.0", grinderDisplay.Text);
            Mesh mesh = grinderDisplay.GetComponent<MeshFilter>().sharedMesh;
            // 1（2 段）＋ 8（7 段）＋ 小數點 ＋ 0（6 段）＝ 16 個長方形
            Assert.AreEqual(16 * 4, mesh.vertexCount);
            grinderDisplay.Show("-1:2 ");
            Assert.AreEqual((1 + 2 + 2 + 5 + 0) * 4, grinderDisplay.GetComponent<MeshFilter>().sharedMesh.vertexCount);
        }
    }
}
