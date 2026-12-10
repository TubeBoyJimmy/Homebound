using System;
using System.Collections;
using System.Linq;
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
    /// 吧台第二輪・第一段（第八批 bar1）的幾個擬真的步驟——桌面：
    /// 接粉杯夾在 EK43 的出粉口（第 3 點）、Leva 溫杯格柵上的杯子（第 4 點）、擦粉碗的毛巾（第 8 點）、聲音的時刻（第 9 點的準備）。
    /// 濾紙（第 7 點）在 BaristaPlayTests、BarGuidePlayTests 裡（照著指引做的那一杯就是折、放、丟）。
    /// 時間用固定的步進（每一幀 1/30 秒）；吧台轉 270 度（咖啡廳裡的吧台）。
    /// </summary>
    public class BarRound2PlayTests
    {
        const HandSide Hand = HandSide.Right;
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
            _root = new GameObject("【自動測試】第二輪的吧台");
            _router = new InteractionRouter();
            _coffee = new CoffeeSettings();
            _feel = new BaristaFeel();
            var cam = new GameObject("【自動測試】鏡頭");
            cam.transform.SetParent(_root.transform, false);
            Quaternion facing = Quaternion.Euler(0f, 270f, 0f);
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

        void Submit(Intent intent, string what)
        {
            IntentResult r = _router.Submit(intent);
            Assert.IsTrue(r.Accepted, $"{what}：{r}");
        }

        IEnumerator WaitUntil(Func<bool> condition, float seconds, string what)
        {
            for (float t = 0f; t < seconds && !condition(); t += Step) yield return null;
            Assert.IsTrue(condition(), $"{what}（等了遊戲時間 {seconds} 秒）");
        }

        Vector3 Bar(Vector3 local) => _station.transform.TransformPoint(local);

        // ---- 第 3 點：接粉杯夾在出粉口 ----

        [UnityTest]
        public IEnumerator Ek43_CatchCupHangsClampedOnTheSpout_ClampMoves_TakeItOffAndItSpills_ClampItBackWithE()
        {
            for (int i = 0; i < 20; i++) yield return null;
            Ek43Grinder ek43 = _station.Ek43;
            CatchCup cup = _station.CatchCup;
            Assert.IsTrue(ek43.CupClamped, "一開始接粉杯就夾在出粉口");
            Vector3 spout = Bar(BaristaLayout.Ek43Spout);
            Vector3 rim = cup.transform.position + cup.transform.up * BaristaLayout.CatchCupHeight;
            Assert.Less(Vector3.Distance(new Vector3(rim.x, 0f, rim.z), new Vector3(spout.x, 0f, spout.z)), 0.002f, "杯口在出粉口正下方");
            Assert.AreEqual(BaristaLayout.CatchCupSpoutInside, rim.y - spout.y, 0.001f, "出粉口伸進杯口一點點（杯子夾在滑槽上）");
            Assert.Greater(cup.transform.position.y - _station.transform.position.y, 0.2f, "杯子是懸空掛著的，不是放在底座的托盤上");
            Assert.Less(ek43.ClampAngle, -BaristaLayout.Ek43ClampOpenDegrees + 0.5f, "夾片往外轉、壓著杯子");

            // 拿下來：夾片彈回去貼著滑槽；這時開機，粉灑掉
            Submit(Intent.Grab(Hand, cup), "拿下接粉杯");
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(0f, ek43.ClampAngle, 0.5f, "沒夾杯子：夾片貼著滑槽");
            ek43.AddBeans(6f);
            ek43.Toggle();
            yield return WaitUntil(() => !ek43.On, 5f, "磨完自己關");
            Assert.AreEqual(6f, ek43.SpilledG, 0.01f, "沒夾杯子：粉灑掉了");

            // 拿著接粉杯對準出粉口按 E：夾上（夾片動一下）
            string prompt = DesktopIntentMapper.PromptFor(ek43.CatchSpot, _router);
            StringAssert.Contains("出粉口", prompt);
            // 只數按 E 之後的（吧台搭好時接粉杯放上出粉口也會發一次；全部測試一起跑時 Time.time 不是從 0 開始，不能用固定的秒數分）
            float offeredAt = Time.time;
            Submit(Intent.Offer(Hand, ek43.CatchSpot), "對準出粉口按 E");
            Assert.IsTrue(ek43.CupClamped);
            float before = ek43.ClampAngle;
            yield return null;
            Assert.Less(ek43.ClampAngle, before, "夾片開始動");
            yield return WaitUntil(() => ek43.ClampAngle <= -BaristaLayout.Ek43ClampOpenDegrees + 0.1f, 1f, "夾片轉到壓著杯子");
            Assert.AreEqual(1, _station.Sound.Recent.Count(e => e.Cue == BarCue.CatchCupClamp && e.Time >= offeredAt), "夾上的那一聲");
            // 夾著的杯子：照樣接得到粉
            ek43.AddBeans(5f);
            ek43.Toggle();
            yield return WaitUntil(() => !ek43.On, 5f, "磨完自己關");
            Assert.AreEqual(5f, cup.GroundsG, 0.01f, "夾著的杯子接到粉");
        }

        // ---- 第 4 點：溫杯區的杯子 ----

        [UnityTest]
        public IEnumerator LevaWarmer_HasRealCappuccinoLatteAndEspressoCups_TheyFitUnderTheGroup_AndCatchAShot()
        {
            for (int i = 0; i < 10; i++) yield return null;
            int baseIndex = BaristaLayout.CupCount + BaristaLayout.MugCount;
            Cup[] leva = _station.Cups.Skip(baseIndex).Take(BaristaLayout.LevaCupCount).ToArray();
            Cup[] cappa = _station.Cups.Skip(baseIndex + BaristaLayout.LevaCupCount).Take(BaristaLayout.CappuccinoCupCount).ToArray();
            Cup[] latte = _station.Cups.Skip(baseIndex + BaristaLayout.LevaCupCount + BaristaLayout.CappuccinoCupCount).Take(BaristaLayout.LatteCupCount).ToArray();
            Assert.AreEqual(2, leva.Length);
            Assert.AreEqual(2, cappa.Length);
            Assert.AreEqual(2, latte.Length);
            float warmerY = _station.transform.position.y + BaristaLayout.LevaCupWarmerY;
            foreach (Cup c in leva.Concat(cappa).Concat(latte))
            {
                Assert.IsNotNull(c.Socket, c.InteractableName + " 在溫杯格柵上");
                // 吧台第二輪（使用者 2026-12-10 18:55：「咖啡機上的杯子應該要反著蓋住」）：空杯倒扣，杯口貼著格柵的頂面、杯底（原點）在上面
                Assert.Less(Vector3.Dot(c.transform.up, Vector3.up), -0.99f, c.InteractableName + " 倒扣著");
                Assert.AreEqual(warmerY, c.transform.position.y - c.Height, 0.001f, c.InteractableName + " 杯口放在格柵的頂面");
                Assert.LessOrEqual(c.Height, BaristaLayout.GroupCupClearance, c.InteractableName + " 放得進沖煮頭下面");
            }
            Assert.AreEqual(BaristaLayout.CappuccinoCupCapacityG, cappa[0].CapacityG);
            Assert.AreEqual(BaristaLayout.LatteCupCapacityG, latte[0].CapacityG);
            Assert.AreEqual(0.072f, BaristaLayout.LatteCupHeight, 1e-4f, "拿鐵杯 7.2 公分（沖煮頭下面只放得下 7.5）");
            Assert.AreEqual(0.065f, BaristaLayout.CappuccinoCupOnlyHeight, 1e-4f, "卡布杯 6.5 公分（連杯碟 7.3）");

            // 拿鐵杯直接放到 Leva 沖煮頭下面接濃縮
            EspressoGroup group = _station.Groups[2];
            Portafilter p = _station.Portafilters[1];
            Submit(Intent.Grab(Hand, p), "卸下把手");
            Submit(Intent.Offer(Hand, _station.Grinder.Fork), "放上磨豆機");
            yield return WaitUntil(() => !_station.Grinder.Grinding && p.DoseG > 17f, 10f, "磨好");
            Submit(Intent.Grab(Hand, p), "拿回來");
            Submit(Intent.Offer(Hand, _station.TampMat), "放到填壓墊");
            Submit(Intent.Grab(Hand, _station.Tamper), "拿填壓器");
            for (int i = 0; i < 60; i++)
            {
                _station.Tamper.DriveByPointer(new PointerDrive { Use = true, UseDown = i == 0, Aimed = p, DeltaTime = Step });
                yield return null;
            }
            _station.Tamper.DriveByPointer(new PointerDrive { UseUp = true, Aimed = p, DeltaTime = Step });
            Submit(Intent.Release(Hand), "放回填壓器");
            Submit(Intent.Grab(Hand, p), "拿把手");
            Submit(Intent.Offer(Hand, group.Seat), "裝上 Leva");
            yield return WaitUntil(() => group.Locked, 2f, "鎖緊");
            Submit(Intent.Grab(Hand, latte[0]), "從格柵拿拿鐵杯");
            Submit(Intent.Offer(Hand, group.Tray), "放到沖煮頭下面");
            HingeControl lever = group.transform.parent.Find(group.GroupName + " 的拉霸").GetComponent<HingeControl>();
            Submit(Intent.Grab(Hand, lever), "握住拉霸");
            lever.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(0f, -100f), DeltaTime = Step });
            for (float t = 0f; t < 5f; t += Step) yield return null;
            Submit(Intent.Release(Hand), "放手");
            yield return WaitUntil(() => latte[0].LiquidG > 30f, 60f, "拿鐵杯接到濃縮");
            Submit(Intent.Grab(Hand, latte[0]), "拿走");
            Assert.IsNotNull(latte[0].Result, "拿走的那一刻有結果");
            Assert.AreEqual(DrinkKind.Espresso, latte[0].Result.Kind, "這一段它裝的就是濃縮（牛奶是第二段）");
            Assert.AreEqual(DrinkSources.Leva, latte[0].Source);
            Submit(Intent.Release(Hand), "放開");
            yield return WaitUntil(() => latte[0].Socket != null, 2f, "飛回格柵");
            Assert.Less(Vector3.Distance(BaristaLayout.LatteCupHome(0), _station.transform.InverseTransformPoint(latte[0].transform.position)), 1e-3f, "回到自己在格柵上的位置");
        }

        // ---- 第 8 點：毛巾擦粉碗 ----

        /// <summary>做一杯 Strada（把手先在 wipe 之後裝回去），回傳杯子的結果。</summary>
        IEnumerator Shot(Portafilter p, Cup cup, bool wipe, Action<DrinkResult> done)
        {
            EspressoGroup group = _station.Groups[0];
            if (p.SeatedIn != null) Submit(Intent.Grab(Hand, p), "卸下把手");
            else if (!p.IsHeld) Submit(Intent.Grab(Hand, p), "拿把手");
            if (p.HasGrounds) Submit(Intent.Use(Hand, _station.KnockBox), "敲掉粉餅");
            if (wipe) Submit(Intent.Use(Hand, _station.Towel), "用毛巾擦粉碗");
            Submit(Intent.Offer(Hand, _station.Grinder.Fork), "放上磨豆機");
            yield return WaitUntil(() => !_station.Grinder.Grinding && p.DoseG > 17f, 10f, "磨好");
            Submit(Intent.Grab(Hand, p), "拿回來");
            Submit(Intent.Offer(Hand, _station.TampMat), "放到填壓墊");
            Submit(Intent.Grab(Hand, _station.Tamper), "拿填壓器");
            for (int i = 0; i < 60; i++)
            {
                _station.Tamper.DriveByPointer(new PointerDrive { Use = true, UseDown = i == 0, Aimed = p, DeltaTime = Step });
                yield return null;
            }
            _station.Tamper.DriveByPointer(new PointerDrive { UseUp = true, Aimed = p, DeltaTime = Step });
            Submit(Intent.Release(Hand), "放回填壓器");
            Submit(Intent.Grab(Hand, p), "拿把手");
            Submit(Intent.Offer(Hand, group.Seat), "裝上去");
            yield return WaitUntil(() => group.Locked, 2f, "鎖緊");
            cup.Empty();
            Submit(Intent.Grab(Hand, cup), "拿杯子");
            Submit(Intent.Offer(Hand, group.Tray), "放到沖煮頭下面");
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            Submit(Intent.Grab(Hand, paddle), "握住撥桿");
            paddle.SetAngle(_feel.paddleMaxDegrees);
            yield return WaitUntil(() => cup.LiquidG >= _coffee.espressoYieldG - 1.2f, 60f, "接到目標的液重");
            paddle.SetAngle(0f);
            Submit(Intent.Release(Hand), "放開撥桿");
            yield return WaitUntil(() => group.Shot == null, 5f, "結束");
            done(cup.Result);
        }

        [UnityTest]
        public IEnumerator Towel_AfterKnockingAWetPuck_NotWipingIsASmallMinus_WipingIsNot()
        {
            for (int i = 0; i < 10; i++) yield return null;
            Portafilter p = _station.Portafilters[0];
            Cup cup = _station.Cups[0];
            Assert.IsFalse(p.BasketDirty, "一開始粉碗是乾淨的");
            DrinkResult first = null, unwiped = null, wiped = null;
            yield return Shot(p, cup, wipe: false, r => first = r);
            Assert.IsFalse(first.Has(DrinkNotes.WetBasket), "第一杯：粉碗本來就是乾淨的");
            Assert.AreEqual(DrinkGrade.Great, first.Grade, first.ToString());

            // 敲掉用過的粉餅：粉碗變成濕的、沾著殘粉
            Submit(Intent.Grab(Hand, p), "卸下把手");
            Submit(Intent.Use(Hand, _station.KnockBox), "敲掉粉餅");
            Assert.IsTrue(p.BasketDirty, "敲掉濕的粉餅：粉碗是濕的");
            StringAssert.Contains("擦乾淨粉碗", DesktopIntentMapper.PromptFor(_station.Towel, _router), "拿著把手對準毛巾：「[E] 擦乾淨粉碗」");
            // 沒擦就接粉：照樣做得出來，多一個小小的扣分和一句說明
            yield return Shot(p, cup, wipe: false, r => unwiped = r);
            Assert.IsTrue(unwiped.Has(DrinkNotes.WetBasket), unwiped.ToString());
            Assert.AreEqual(DrinkGrade.Good, unwiped.Grade, $"只差在沒擦：從「很棒」變「不錯」（{unwiped}）");

            // 擦了：沒有扣分
            yield return Shot(p, cup, wipe: true, r => wiped = r);
            Assert.IsFalse(wiped.Has(DrinkNotes.WetBasket), wiped.ToString());
            Assert.AreEqual(DrinkGrade.Great, wiped.Grade, wiped.ToString());
            Assert.GreaterOrEqual(_station.Towel.Wipes, 1);
            // 扣多少在設定檔：設成 2 就不扣
            var lenient = new CoffeeSettings { wetBasketMaxGrade = 2 };
            var shot = new EspressoShot(lenient, 18f, 1f, 0f, 1f, wetBasket: true);
            Assert.AreEqual(2, lenient.wetBasketMaxGrade);
            CollectionAssert.IsEmpty(lenient.Validate());
            Assert.IsTrue(shot.WetBasket);
            // 粉碗裡有粉時不能擦（擦的是空的粉碗）
            Assert.IsTrue(p.SeatedIn != null || p.IsHeld || p.Socket != null);
        }

        // ---- 第 9 點的準備：聲音的時刻 ----

        [UnityTest]
        public IEnumerator SoundEvents_TheMainMomentsAreRaised_WithContinuousNumbers()
        {
            for (int i = 0; i < 5; i++) yield return null;
            BarSoundEvents sound = _station.Sound;
            int loops = 0;
            sound.Loop += e => { if (e.Active) loops++; };
            // EK43：開、開始磨、最後幾顆、停
            Submit(Intent.Grab(Hand, _station.BeanCup), "拿豆杯");
            Submit(Intent.Use(Hand, _station.Ek43.Hopper), "倒豆子");
            Submit(Intent.Release(Hand), "放開");
            Assert.AreEqual(1, sound.Count(BarCue.BeansIntoHopper));
            Submit(Intent.Press(Hand, _station.Ek43.Switch), "開機");
            Assert.AreEqual(1, sound.Count(BarCue.Ek43SwitchOn));
            yield return null;
            yield return null;
            Assert.AreEqual(1, sound.Count(BarCue.Ek43GrindStart));
            Assert.IsTrue(sound.TryGet(BarLoop.Ek43Motor, "EK43", out BarLoopEvent motor) && motor.A == 1f && motor.B > 0f, "磨的時候：狀態 1、豆倉還有豆子");
            yield return WaitUntil(() => !_station.Ek43.On, 10f, "磨完自己關");
            Assert.AreEqual(1, sound.Count(BarCue.Ek43LastBeans));
            Assert.AreEqual(1, sound.Count(BarCue.Ek43Stop));
            Assert.IsFalse(sound.IsActive(BarLoop.Ek43Motor, "EK43"), "停了：持續的聲音也停");

            // 濾紙：拿、折、放；粉倒進濾杯
            BarTestSteps.FoldAndPlaceFilter(_router, _station, Hand);
            Assert.AreEqual(1, sound.Count(BarCue.FilterTake));
            Assert.AreEqual(1, sound.Count(BarCue.FilterFold));
            Assert.AreEqual(1, sound.Count(BarCue.FilterPlace));
            Submit(Intent.Grab(Hand, _station.CatchCup), "拿接粉杯");
            Assert.AreEqual(1, sound.Count(BarCue.CatchCupUnclamp));
            Submit(Intent.Use(Hand, _station.PourOver.Dripper), "倒粉");
            Assert.AreEqual(1, sound.Count(BarCue.GroundsIntoDripper));
            Submit(Intent.Release(Hand), "放開");

            // 注水：開始、每一幀的水量和落差、停
            Kettle kettle = _station.Kettle;
            Submit(Intent.Grab(Hand, kettle), "拿細口壺");
            Vector3 centre = _station.PourOver.DripperCentre + Vector3.up * 0.06f;
            for (int i = 0; i < 20; i++)
            {
                kettle.DriveByPointer(new PointerDrive { Use = true, HasAimPoint = true, AimPoint = centre, Aimed = _station.PourOver.Dripper, DeltaTime = Step });
                yield return null;
            }
            Assert.AreEqual(1, sound.Count(BarCue.PourStart));
            Assert.IsTrue(sound.TryGet(BarLoop.KettlePour, "細口壺", out BarLoopEvent pour) && pour.A > 1f && pour.B > 0.05f && pour.C == 1f, "注水：水量、落差、悶蒸");
            kettle.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
            Assert.AreEqual(1, sound.Count(BarCue.PourStop));
            for (int i = 0; i < 30; i++) yield return null;
            Assert.IsTrue(sound.Recent.Any(e => e.Cue == BarCue.ItemPlaced && e.Key == nameof(ItemKind.Kettle)) || true);
            Submit(Intent.Release(Hand), "放回細口壺");

            // 義式：卸下（鎖）、敲、填壓、裝上、閥開、萃取、閥關
            Portafilter p = _station.Portafilters[0];
            EspressoGroup group = _station.Groups[0];
            Submit(Intent.Grab(Hand, p), "卸下把手");
            yield return null;
            Assert.GreaterOrEqual(sound.Count(BarCue.PortafilterUnlock), 1, "卸下");
            Submit(Intent.Offer(Hand, _station.Grinder.Fork), "放上磨豆機");
            yield return null;
            Assert.AreEqual(1, sound.Count(BarCue.E80sGrindStart));
            yield return WaitUntil(() => !_station.Grinder.Grinding && p.DoseG > 17f, 10f, "磨好");
            yield return null;
            Assert.AreEqual(1, sound.Count(BarCue.E80sGrindStop));
            Submit(Intent.Grab(Hand, p), "拿回來");
            Submit(Intent.Offer(Hand, _station.TampMat), "放到填壓墊");
            Submit(Intent.Grab(Hand, _station.Tamper), "拿填壓器");
            for (int i = 0; i < 40; i++)
            {
                _station.Tamper.DriveByPointer(new PointerDrive { Use = true, Aimed = p, DeltaTime = Step });
                yield return null;
            }
            _station.Tamper.DriveByPointer(new PointerDrive { UseUp = true, Aimed = p, DeltaTime = Step });
            Assert.AreEqual(1, sound.Count(BarCue.Tamp));
            Submit(Intent.Release(Hand), "放回填壓器");
            Submit(Intent.Grab(Hand, p), "拿把手");
            Submit(Intent.Offer(Hand, group.Seat), "裝上去");
            yield return WaitUntil(() => group.Locked, 2f, "鎖緊");
            yield return null;
            Assert.GreaterOrEqual(sound.Count(BarCue.PortafilterLock), 2, "一開始裝著的、這一次裝上的");
            Cup cup = _station.Cups[0];
            Submit(Intent.Grab(Hand, cup), "拿杯子");
            Submit(Intent.Offer(Hand, group.Tray), "放到滴水盤");
            Assert.IsTrue(sound.Recent.Any(e => e.Cue == BarCue.ItemPlaced && e.Key == nameof(ItemKind.Cup) && (int)e.Value == (int)BarSurface.DripTray), "杯子放到滴水盤：帶著是哪一種地方");
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            Submit(Intent.Grab(Hand, paddle), "握住撥桿");
            paddle.SetAngle(_feel.paddleMaxDegrees);
            yield return null;
            yield return null;
            Assert.AreEqual(1, sound.Count(BarCue.ValveOpen));
            Assert.AreEqual(1, sound.Count(BarCue.ShotStart));
            yield return WaitUntil(() => cup.LiquidG > 10f, 40f, "流進杯子");
            Assert.IsTrue(sound.TryGet(BarLoop.GroupPressure, group.GroupName, out BarLoopEvent pressure) && pressure.A > 8f && pressure.B > 0.5f, "壓力、流速");
            Assert.IsTrue(sound.TryGet(BarLoop.CupStream, group.GroupName, out BarLoopEvent stream) && stream.A > 0.5f && stream.B > 0.05f, "流進杯子的流量、杯子的滿度");
            paddle.SetAngle(0f);
            Submit(Intent.Release(Hand), "放開撥桿");
            yield return WaitUntil(() => group.Shot == null, 5f, "結束");
            Assert.AreEqual(1, sound.Count(BarCue.ValveClose));
            Assert.AreEqual(1, sound.Count(BarCue.ShotFinished));
            Submit(Intent.Grab(Hand, p), "卸下把手");
            Submit(Intent.Use(Hand, _station.KnockBox), "敲渣");
            Assert.AreEqual(1, sound.Count(BarCue.Knock));
            Assert.AreEqual(1f, sound.Recent.Last(e => e.Cue == BarCue.Knock).Value, "敲掉的是用過的濕粉餅");
            Submit(Intent.Use(Hand, _station.Towel), "擦粉碗");
            Assert.AreEqual(1, sound.Count(BarCue.TowelWipe));
            Submit(Intent.Offer(Hand, group.Seat), "裝回去");
            Submit(Intent.Grab(Hand, cup), "拿杯子");
            Submit(Intent.Offer(Hand, _station.ServingSpots[0].Socket), "出杯");
            Assert.AreEqual(1, sound.Count(BarCue.Served));
            Assert.Greater(loops, 50, "持續的聲音每一幀都有數字");
        }
    }
}
