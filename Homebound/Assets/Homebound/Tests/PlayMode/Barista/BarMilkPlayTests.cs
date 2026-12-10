using System;
using System.Collections;
using System.Collections.Generic;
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
    /// 吧台第二輪 B 段（barmilk）——桌面：兩台機器的蒸氣管真的打得了奶泡，做得出拿鐵、卡布奇諾、美式、熱可可；牛奶冰箱、熱水出水管、可可粉、攪拌；
    /// 溫杯區的杯子倒扣、杯碟不放在咖啡機上（使用者 2026-12-10 18:55）。
    /// 每一個動作都走和玩家一樣的路（意圖：抓、放、按、對它用；握著的東西每一幀收到滑鼠的狀態），不直接改成分。
    /// 時間用固定的步進（每一幀 1/30 秒）。吧台用方塊版的外觀（功能和精修版一樣）。
    /// </summary>
    public class BarMilkPlayTests
    {
        const HandSide Hand = HandSide.Right;
        const float Step = 1f / 30f;

        GameObject _root;
        InteractionRouter _router;
        BarStation _station;
        CoffeeSettings _coffee;
        BaristaFeel _feel;
        readonly List<BarLoopEvent> _loops = new List<BarLoopEvent>();

        MilkSettings Milk => _station.Milk;
        MilkPitcher Pitcher => _station.Pitcher;
        SteamWand StradaRightWand => _station.SteamWands[1];

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = Step;
            _root = new GameObject("【自動測試】牛奶的吧台");
            _router = new InteractionRouter();
            _coffee = new CoffeeSettings();
            _feel = new BaristaFeel();
            var cam = new GameObject("【自動測試】鏡頭");
            cam.transform.SetParent(_root.transform, false);
            cam.transform.localPosition = new Vector3(1.2f, 0.6f, -0.5f);
            cam.AddComponent<PlayerHands>().Init(_router);
            _station = BarBench.Build(_root.transform, Vector3.zero, Quaternion.identity, _router, _coffee, _feel);
            _loops.Clear();
            _station.Sound.Loop += e => { if (e.Active) _loops.Add(e); };
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }

        // ---- 小幫手 ----

        void Submit(Intent intent, string what)
        {
            IntentResult result = _router.Submit(intent);
            Assert.IsTrue(result.Accepted, $"{what}：{result}");
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) yield return null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds, string what)
        {
            for (float t = 0f; t < seconds && !condition(); t += Step) yield return null;
            Assert.IsTrue(condition(), what);
        }

        Cup CupOf(CupKind kind, int index = 0) => _station.Cups.Where(c => c.CupType == kind).ElementAt(index);

        /// <summary>桌面：做一杯濃縮到 cup（Strada 沖煮頭 1）：卸把手、磨、放到填壓墊、填壓、裝回去、杯子放到沖煮頭下面、撥桿撥到底、36 公克撥回來。</summary>
        IEnumerator Shot(Cup cup)
        {
            EspressoGroup group = _station.Groups[0];
            Portafilter p = _station.Portafilters[0];
            Submit(Intent.Grab(Hand, p), "卸下把手");
            Submit(Intent.Offer(Hand, _station.Grinder.Fork), "放上磨豆機");
            yield return WaitUntil(() => !_station.Grinder.Grinding && p.DoseG > 17.5f, 10f, "磨好");
            Submit(Intent.Grab(Hand, p), "拿回來");
            Submit(Intent.Offer(Hand, _station.TampMat), "放到填壓墊");
            Submit(Intent.Grab(Hand, _station.Tamper), "拿填壓器");
            for (int i = 0; i < 45; i++)
            {
                _station.Tamper.DriveByPointer(new PointerDrive { Use = true, UseDown = i == 0, Aimed = p, DeltaTime = Step });
                yield return null;
            }
            _station.Tamper.DriveByPointer(new PointerDrive { UseUp = true, Aimed = p, DeltaTime = Step });
            Submit(Intent.Release(Hand), "放回填壓器");
            Submit(Intent.Grab(Hand, p), "拿把手");
            Submit(Intent.Offer(Hand, group.Seat), "裝回沖煮頭");
            yield return WaitUntil(() => group.Locked, 2f, "鎖緊");
            Submit(Intent.Grab(Hand, cup), "拿杯子");
            Assert.Greater(Vector3.Dot(cup.transform.up, Vector3.up), 0.99f, "從溫杯區拿起來，在手上是正的");
            Submit(Intent.Offer(Hand, group.Tray), "放到沖煮頭下面");
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            Submit(Intent.Grab(Hand, paddle), "握住撥桿");
            paddle.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(-200f, 0f), DeltaTime = Step });
            yield return WaitUntil(() => cup.Ingredients.EspressoG >= _coffee.espressoYieldG - 0.8f, 60f, "接到 36 公克");
            paddle.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(200f, 0f), DeltaTime = Step });
            Submit(Intent.Release(Hand), "放開撥桿");
            yield return WaitUntil(() => cup.Result != null, 6f, "萃取結束");
        }

        /// <summary>桌面：按 E 開冰箱、拿牛奶、對準奶缸按住左鍵倒到 grams、放開（牛奶自己飛回門架）、按 E 關冰箱。</summary>
        IEnumerator FillPitcher(float grams)
        {
            MilkFridge fridge = _station.Fridge;
            Submit(Intent.Press(Hand, fridge.Panel), "按 E 開冰箱");
            yield return WaitUntil(() => fridge.IsOpen, 2f, "門開了");
            MilkBottle bottle = fridge.Bottles.First(b => b.HasMilk);
            Submit(Intent.Grab(Hand, bottle), "拿牛奶");
            for (int i = 0; i < 900 && Pitcher.MilkG < grams - 0.5f; i++)
            {
                bottle.DriveByPointer(new PointerDrive { Use = true, Aimed = Pitcher, DeltaTime = Step });
                yield return null;
            }
            bottle.DriveByPointer(new PointerDrive { DeltaTime = Step });
            Assert.AreEqual(grams, Pitcher.MilkG, 2f, "奶缸倒到刻線");
            Assert.Greater(Vector3.Dot(Pitcher.transform.up, Vector3.up), 0.99f, "倒了牛奶的奶缸是正的");
            Submit(Intent.Release(Hand), "放開牛奶（自己飛回門架）");
            yield return WaitUntil(() => bottle.Socket != null, 2f, "牛奶回到冰箱的門架");
            Submit(Intent.Press(Hand, fridge.Panel), "按 E 關冰箱");
            yield return WaitUntil(() => !fridge.IsOpen, 2f, "門關了");
        }

        /// <summary>
        /// 桌面：點一下蒸氣開關放蒸氣 → 拿起奶缸、對準蒸氣管按 E 掛上 → 按住左鍵進氣 stretchSeconds 秒（管口在液面下 3 公釐）→
        /// 滑鼠往上（管口沉到約 18 公釐）捲到 stopC → 放開左鍵 → 按 E 拿開。回來時奶缸在手上。
        /// </summary>
        IEnumerator SteamMilk(SteamWand wand, float stretchSeconds, float stopC)
        {
            // 放蒸氣：點一下開關（握住、馬上放開）
            Submit(Intent.Grab(Hand, wand.Valve), "握住蒸氣開關");
            yield return null;
            Submit(Intent.Release(Hand), "放開（點一下）");
            yield return Wait(0.7f);
            Assert.IsTrue(wand.Purged, "點一下蒸氣開關：放了一下蒸氣（清管子）");
            Assert.IsFalse(wand.IsOn, "放完自己關上");

            Submit(Intent.Grab(Hand, Pitcher), "拿起奶缸");
            Submit(Intent.Use(Hand, wand), "掛到蒸氣管下");
            Assert.AreSame(wand, Pitcher.Docked);
            Assert.IsTrue(Pitcher.LocksLook, "掛著的時候滑鼠拿去控制奶缸，鏡頭不轉");
            Pitcher.DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = Step });
            yield return null;
            for (float t = 0f; t < stretchSeconds; t += Step)
            {
                Pitcher.DriveByPointer(new PointerDrive { Use = true, DeltaTime = Step });
                yield return null;
            }
            Assert.Greater(Pitcher.Steam.StretchSeconds, stretchSeconds * 0.8f, "進氣（嘶嘶）");
            float up = (18f - Milk.dockStartDepthMm) / Milk.desktopDepthMmPerDegree;
            Pitcher.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(0f, up), DeltaTime = Step });
            yield return null;
            for (int i = 0; i < 3000 && Pitcher.TempC < stopC; i++)
            {
                Pitcher.DriveByPointer(new PointerDrive { Use = true, DeltaTime = Step });
                yield return null;
            }
            Pitcher.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
            yield return null;
            Assert.IsFalse(wand.IsOn, "放開左鍵：蒸氣關了");
            Submit(Intent.Use(Hand, wand), "把奶缸拿開");
            Assert.IsNull(Pitcher.Docked);
        }

        /// <summary>桌面：拿著奶缸、沒對準杯子：點一下＝敲一下；按住左鍵畫圈＝搖一秒。</summary>
        IEnumerator TapAndSwirl()
        {
            Pitcher.DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = Step });
            yield return null;
            Pitcher.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
            yield return null;
            Pitcher.DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = Step });
            for (float t = 0f; t < 1f; t += Step)
            {
                Pitcher.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(Mathf.Cos(t * 12f), Mathf.Sin(t * 12f)) * 5f, DeltaTime = Step });
                yield return null;
            }
            Pitcher.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
            yield return null;
        }

        /// <summary>桌面：拿著奶缸對準杯子按住左鍵，倒到 fill 成滿。</summary>
        IEnumerator PourInto(Cup cup, float fill)
        {
            for (int i = 0; i < 900 && cup.FillRatio < fill && Pitcher.HasMilk; i++)
            {
                Pitcher.DriveByPointer(new PointerDrive { Use = true, Aimed = cup, DeltaTime = Step });
                yield return null;
            }
            Pitcher.DriveByPointer(new PointerDrive { Aimed = cup, DeltaTime = Step });
            yield return null;
        }

        IEnumerator Serve(Cup cup)
        {
            if (_router.HeldIn(Hand) != null) Submit(Intent.Release(Hand), "放下手上的東西");
            yield return null;
            Submit(Intent.Grab(Hand, cup), "拿杯子");
            Submit(Intent.Offer(Hand, _station.ServingSpots[0].Socket), "放到出杯的位置");
            yield return null;
        }

        IEnumerator WipeWand(SteamWand wand)
        {
            if (_router.HeldIn(Hand) != null) Submit(Intent.Release(Hand), "放下手上的東西");
            yield return null;
            Assert.IsTrue(wand.Dirty, "打過牛奶的蒸氣管是髒的");
            Submit(Intent.Grab(Hand, _station.SteamTowel), "拿濕毛巾");
            Submit(Intent.Use(Hand, wand), "擦蒸氣管");
            Assert.IsFalse(wand.Dirty, "擦乾淨了");
            Submit(Intent.Release(Hand), "放開濕毛巾（自己飛回去）");
            yield return null;
        }

        // ---- 拿鐵、卡布、熱可可、美式 ----

        [UnityTest]
        public IEnumerator Latte_TheUsualWay_OnTheDesktop_IsGreatAndSilky_AndTheSoundsAreThere()
        {
            yield return null;
            Cup cup = CupOf(CupKind.LatteCup);
            yield return Shot(cup);
            Assert.AreEqual(DrinkKind.Espresso, cup.Result.Kind, "還沒加牛奶：是濃縮");
            yield return FillPitcher(Milk.latte.pitcherLineG);
            yield return SteamMilk(StradaRightWand, 3f, 60f);
            Assert.That(Pitcher.Steam.AirRatio, Is.InRange(Milk.latte.foamGreatMin, Milk.latte.foamGreatMax), "發泡量在拿鐵的範圍");
            yield return TapAndSwirl();
            Assert.Greater(Pitcher.Steam.Taps, 0, "敲了一下");
            Assert.Greater(Pitcher.Steam.SwirlSeconds, 0f, "搖了");
            yield return PourInto(cup, 0.93f);
            Assert.AreEqual(DrinkKind.Latte, cup.Result.Kind, cup.Built.ToString());
            yield return WipeWand(StradaRightWand);
            yield return Serve(cup);
            Assert.AreEqual(DrinkKind.Latte, cup.Result.Kind);
            Assert.AreEqual(DrinkGrade.Great, cup.Result.Grade, cup.Built.ToString());
            Assert.IsTrue(cup.Result.Has(DrinkNotes.SilkyFoam), "綿密：" + cup.Built);
            // 聲音的時刻（設計 §2.5）：放蒸氣、開關、進氣的嘶嘶（段 3）、捲入的轟（段 4，音高隨溫度往上）、倒進杯子、冰箱、敲
            BarSoundEvents sound = _station.Sound;
            Assert.Greater(sound.Count(BarCue.SteamOpen), 0);
            Assert.Greater(sound.Count(BarCue.SteamClose), 0);
            Assert.Greater(sound.Count(BarCue.FridgeOpen), 0);
            Assert.Greater(sound.Count(BarCue.FridgeClose), 0);
            Assert.Greater(sound.Count(BarCue.PitcherTap), 0);
            Assert.Greater(sound.Count(BarCue.MilkIntoCupStart), 0);
            Assert.IsTrue(_loops.Any(e => e.Loop == BarLoop.SteamPurge), "放蒸氣的聲音");
            Assert.IsTrue(_loops.Any(e => e.Loop == BarLoop.MilkSteam && Mathf.RoundToInt(e.B) == (int)SteamZone.Stretch && e.C > 0f), "進氣的嘶嘶聲（音量照打進去的空氣）");
            Assert.IsTrue(_loops.Any(e => e.Loop == BarLoop.MilkSteam && Mathf.RoundToInt(e.B) == (int)SteamZone.Roll && e.C > 0f), "捲入的轟（音量照旋轉）");
            List<float> pitch = _loops.Where(e => e.Loop == BarLoop.MilkHeat).Select(e => e.A).ToList();
            Assert.Greater(pitch.Last(), pitch.First() + 0.5f, "越熱音越高");
            Assert.IsTrue(_loops.Any(e => e.Loop == BarLoop.MilkIntoPitcher), "牛奶倒進奶缸的聲音");
            Assert.IsTrue(_loops.Any(e => e.Loop == BarLoop.MilkIntoCup), "牛奶倒進杯子的聲音");
            Debug.Log("[牛奶・桌面・拿鐵] " + cup.Built);
        }

        /// <summary>
        /// 桌面的「簡單」（設計 §2.4：給不想同時控制兩件事的人；設定是 <see cref="MilkSettings.desktopEasySteam"/>，選單不歸這一段管，所以先放在設定檔）：
        /// 掛上之後只按住左鍵、滑鼠不動——先進氣，夠久了管口自己慢慢沉到捲入的深度。
        /// </summary>
        [UnityTest]
        public IEnumerator EasyMode_HoldTheButtonWithoutMovingTheMouse_TheTipSinksToTheRollByItself_IsGood()
        {
            yield return null;
            Milk.desktopEasySteam = true;
            Cup cup = CupOf(CupKind.LatteCup);
            yield return Shot(cup);
            yield return FillPitcher(Milk.latte.pitcherLineG);
            Submit(Intent.Grab(Hand, Pitcher), "拿起奶缸");
            Submit(Intent.Use(Hand, StradaRightWand), "掛到蒸氣管下");
            Pitcher.DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = Step });
            yield return null;
            bool stretched = false, rolled = false;
            for (int i = 0; i < 3000 && Pitcher.TempC < 60f; i++)
            {
                Pitcher.DriveByPointer(new PointerDrive { Use = true, DeltaTime = Step });
                yield return null;
                if (Pitcher.Steam.Zone == SteamZone.Stretch) stretched = true;
                if (Pitcher.Steam.Zone == SteamZone.Roll) rolled = true;
            }
            Assert.IsTrue(stretched, "一開始在進氣的深度");
            Assert.IsTrue(rolled, "夠久了管口自己沉到捲入的深度");
            Assert.AreEqual(Milk.easyRollDepthMm, Pitcher.DepthMm, 0.5f, "停在「簡單」的捲入深度");
            Pitcher.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
            yield return null;
            Submit(Intent.Use(Hand, StradaRightWand), "把奶缸拿開");
            yield return PourInto(cup, 0.93f);
            yield return Serve(cup);
            Assert.AreEqual(DrinkKind.Latte, cup.Result.Kind, cup.Built.ToString());
            Assert.That((int)cup.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), cup.Built.ToString());
            Debug.Log("[牛奶・桌面・簡單] " + cup.Built);
        }

        [UnityTest]
        public IEnumerator Cappuccino_LongerStretch_OnTheDesktop_IsAtLeastGood_AndGetsASaucerWhenServed()
        {
            yield return null;
            Cup cup = CupOf(CupKind.CappuccinoCup);
            yield return Shot(cup);
            yield return FillPitcher(Milk.cappuccino.pitcherLineG);
            yield return SteamMilk(StradaRightWand, 4.6f, 60f);
            Assert.That(Pitcher.Steam.AirRatio, Is.InRange(Milk.cappuccino.foamOkMin, Milk.cappuccino.foamOkMax), "卡布的泡比拿鐵多");
            yield return PourInto(cup, 0.97f);
            Assert.IsTrue(Pitcher.HasMilk, "卡布杯小：刻線的量倒不完，剩下的留在奶缸");
            yield return Serve(cup);
            Assert.AreEqual(DrinkKind.Cappuccino, cup.Result.Kind, cup.Built.ToString());
            Assert.That((int)cup.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), cup.Built.ToString());
            Transform saucer = cup.transform.Find(BarBench.VisualName + "/杯碟");
            Assert.IsNotNull(saucer);
            Assert.IsTrue(saucer.gameObject.activeSelf, "放到出杯的位置：自動墊一個杯碟");
            Assert.AreEqual(_station.ServingSpots[0].Socket.transform.position.y + BaristaLayout.CappuccinoSaucerHeight, cup.transform.position.y, 0.001f, "杯子坐在杯碟上");
            Debug.Log("[牛奶・桌面・卡布] " + cup.Built);
        }

        [UnityTest]
        public IEnumerator HotCocoa_PasteThenSteamedMilk_OnTheDesktop_IsGreat()
        {
            yield return null;
            Cup mug = CupOf(CupKind.Mug);
            HotWaterTap tap = _station.HotWaterTaps[1];
            // 兩匙可可粉（拿著杯子對準可可粉罐按 E 兩次）
            Submit(Intent.Grab(Hand, mug), "拿馬克杯");
            Submit(Intent.Use(Hand, _station.Cocoa), "加一匙");
            Submit(Intent.Use(Hand, _station.Cocoa), "再加一匙");
            Assert.AreEqual(Milk.CocoaRecipeG, mug.Ingredients.CocoaG, 0.01f);
            // 放到 Leva 的熱水出水管下面，按住旋鈕加 20 公克熱水
            Submit(Intent.Offer(Hand, tap.Spot), "放到熱水出水管下面");
            Submit(Intent.Grab(Hand, tap.Knob), "按住旋鈕");
            yield return WaitUntil(() => mug.Ingredients.HotWaterG >= Milk.cocoaPasteWaterG - 0.3f, 5f, "熱水 20 公克");
            Submit(Intent.Release(Hand), "放開旋鈕");
            yield return Wait(0.2f);
            Assert.AreEqual(0f, tap.FlowGPerSecond, "放開就停");
            Assert.AreEqual(Milk.cocoaPasteWaterG, mug.Ingredients.HotWaterG, 1.2f);
            // 攪成糊：拿攪拌匙對準杯子按住左鍵畫圈
            Submit(Intent.Grab(Hand, _station.StirSpoon), "拿攪拌匙");
            for (int i = 0; i < 300 && mug.Ingredients.StirTurns < Milk.cocoaStirTurns + 1f; i++)
            {
                _station.StirSpoon.DriveByPointer(new PointerDrive { Use = true, Aimed = mug, Delta = new Vector2(Mathf.Cos(i * 0.4f), Mathf.Sin(i * 0.4f)) * 4f, DeltaTime = Step });
                yield return null;
            }
            Assert.GreaterOrEqual(mug.Ingredients.StirTurns, Milk.cocoaStirTurns, "攪開了");
            Submit(Intent.Release(Hand), "放回攪拌匙");
            // 牛奶：220 公克、進氣短一點、熱到 62 °C（Leva 左邊的蒸氣管）
            yield return FillPitcher(Milk.hotCocoa.pitcherLineG);
            yield return SteamMilk(_station.SteamWands[2], 1.5f, 62f);
            yield return PourInto(mug, 0.93f);
            yield return Serve(mug);
            Assert.AreEqual(DrinkKind.HotCocoa, mug.Result.Kind, mug.Built.ToString());
            Assert.AreEqual(DrinkGrade.Great, mug.Result.Grade, mug.Built.ToString());
            Assert.IsFalse(mug.Result.Has(DrinkNotes.Lumpy), "攪開了：沒有顆粒");
            Assert.Greater(_station.Sound.Count(BarCue.CocoaScoop), 1);
            Assert.Greater(_station.Sound.Count(BarCue.HotWaterOpen), 0);
            Debug.Log("[牛奶・桌面・熱可可] " + mug.Built);
        }

        [UnityTest]
        public IEnumerator Americano_HotWaterFirst_ThenTheShotPouredOnTop_IsAnAmericano()
        {
            yield return null;
            Cup mug = CupOf(CupKind.Mug);
            HotWaterTap tap = _station.HotWaterTaps[0];
            Submit(Intent.Grab(Hand, mug), "拿馬克杯");
            Submit(Intent.Offer(Hand, tap.Spot), "放到 Strada 的熱水出水管下面");
            Submit(Intent.Grab(Hand, tap.Knob), "按住旋鈕");
            yield return WaitUntil(() => mug.Ingredients.HotWaterG >= Milk.americanoWaterG - 0.4f, 12f, "熱水 140 公克");
            Submit(Intent.Release(Hand), "放開旋鈕");
            Cup shot = CupOf(CupKind.EspressoCup);
            yield return Shot(shot);
            Submit(Intent.Grab(Hand, shot), "拿起那一杯濃縮");
            Submit(Intent.Use(Hand, mug), "倒進馬克杯");
            Assert.IsFalse(shot.HasDrink, "濃縮杯倒空了");
            Submit(Intent.Release(Hand), "放開濃縮杯（空的：回溫杯區倒扣）");
            yield return WaitUntil(() => shot.Socket != null, 2f, "回到溫杯區");
            Assert.Less(Vector3.Dot(shot.transform.up, Vector3.up), -0.99f, "空杯回溫杯區倒扣");
            yield return Serve(mug);
            Assert.AreEqual(DrinkKind.Americano, mug.Result.Kind, mug.Built.ToString());
            Assert.That((int)mug.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), mug.Built.ToString());
            Debug.Log("[牛奶・桌面・美式] " + mug.Built);
        }

        // ---- 使用者 2026-12-10 18:55：溫杯區的杯子倒扣、杯碟不放在咖啡機上 ----

        [UnityTest]
        public IEnumerator WarmerCups_AreUpsideDown_UprightInHand_UpsideDownWhenPutBack_AndNoSaucersOnTheMachines()
        {
            yield return null;
            List<ItemSocket> warmer = _station.Sockets.Where(s => s.Surface == BarSurface.CupWarmer).ToList();
            Assert.AreEqual(BaristaLayout.CupCount + BaristaLayout.LevaCupCount + BaristaLayout.CappuccinoCupCount + BaristaLayout.LatteCupCount, warmer.Count);
            foreach (ItemSocket s in warmer)
            {
                var cup = s.Occupant as Cup;
                Assert.IsNotNull(cup, s.InteractableName + " 上有杯子");
                Assert.Less(Vector3.Dot(cup.transform.up, Vector3.up), -0.99f, cup.InteractableName + " 倒扣著（杯口朝下）");
                Assert.AreEqual(s.transform.position.y, cup.transform.position.y - cup.Height, 0.001f, cup.InteractableName + " 杯口貼著溫杯區");
                Transform saucer = cup.transform.Find(BarBench.VisualName + "/杯碟");
                Assert.IsTrue(saucer == null || !saucer.gameObject.activeSelf, cup.InteractableName + "：咖啡機上沒有杯碟");
            }
            // 拿起來是正的；放到出杯的位置是正的、卡布杯墊上杯碟；放回溫杯區倒扣、杯碟收起來
            Cup cappa = CupOf(CupKind.CappuccinoCup);
            ItemSocket home = cappa.HomeSocket;
            Submit(Intent.Grab(Hand, cappa), "拿卡布杯");
            yield return null;
            Assert.Greater(Vector3.Dot(cappa.transform.up, Vector3.up), 0.99f, "在手上是正的");
            Submit(Intent.Offer(Hand, _station.ServingSpots[0].Socket), "放到出杯的位置");
            Assert.Greater(Vector3.Dot(cappa.transform.up, Vector3.up), 0.99f, "出杯的位置上是正的");
            Assert.IsTrue(cappa.transform.Find(BarBench.VisualName + "/杯碟").gameObject.activeSelf, "卡布杯在出杯的位置：墊著杯碟");
            Submit(Intent.Grab(Hand, cappa), "拿回來");
            Submit(Intent.Offer(Hand, home), "放回溫杯區");
            Assert.Less(Vector3.Dot(cappa.transform.up, Vector3.up), -0.99f, "放回去倒扣");
            Assert.IsFalse(cappa.transform.Find(BarBench.VisualName + "/杯碟").gameObject.activeSelf, "杯碟不跟著回咖啡機上");
            // 在半空中放開（F）：飛回溫杯區，倒扣
            Cup espresso = CupOf(CupKind.EspressoCup);
            Submit(Intent.Grab(Hand, espresso), "拿濃縮杯");
            Submit(Intent.Release(Hand), "放開");
            yield return WaitUntil(() => espresso.Socket != null, 2f, "飛回溫杯區");
            yield return null;
            Assert.Less(Vector3.Dot(espresso.transform.up, Vector3.up), -0.99f, "飛回去也是倒扣");
            // 裝著東西的杯子回溫杯區是正的（不會倒掉）；倒空了又倒扣
            Cup latte = CupOf(CupKind.LatteCup);
            latte.AddHotWater(30f);
            Assert.Greater(Vector3.Dot(latte.transform.up, Vector3.up), 0.99f, "有東西：正放");
            latte.Empty();
            Assert.Less(Vector3.Dot(latte.transform.up, Vector3.up), -0.99f, "倒空了：倒扣回去");
            // 奶缸：空的倒扣在橡膠墊上
            Assert.Less(Vector3.Dot(Pitcher.transform.up, Vector3.up), -0.99f, "空的奶缸倒扣在橡膠墊上");
        }

        // ---- 冰箱、蒸氣管的細節 ----

        [UnityTest]
        public IEnumerator Fridge_PressToOpenAndClose_MilkOnlyWhenOpen_ClosesByItselfAfterAWhile()
        {
            yield return null;
            MilkFridge fridge = _station.Fridge;
            Assert.IsFalse(fridge.IsOpen);
            MilkBottle bottle = fridge.Bottles[0];
            IntentResult closed = _router.Submit(Intent.Grab(Hand, bottle));
            Assert.IsFalse(closed.Accepted, "門關著拿不到牛奶");
            StringAssert.Contains("門關著", closed.Reason);
            Submit(Intent.Press(Hand, fridge.Panel), "按 E 開");
            yield return WaitUntil(() => fridge.IsOpen, 2f, "開了");
            Submit(Intent.Grab(Hand, bottle), "拿牛奶");
            Submit(Intent.Release(Hand), "放開（飛回門架）");
            yield return WaitUntil(() => bottle.Socket != null, 2f, "回到門架");
            yield return Wait(Milk.fridgeAutoCloseSeconds + 2f);
            Assert.IsFalse(fridge.IsOpen, $"開著超過 {Milk.fridgeAutoCloseSeconds} 秒：自己慢慢關上");
            Assert.AreEqual(1, fridge.OpenCount);
        }

        [UnityTest]
        public IEnumerator SteamWand_WithoutMilk_IsAPurge_SprayingAboveTheSurface_IsCoarse_AndADirtyWandIsMentionedNextTime()
        {
            yield return null;
            SteamWand wand = StradaRightWand;
            // 桌面拖開關：開多少蒸氣多大
            Submit(Intent.Grab(Hand, wand.Valve), "握住蒸氣開關");
            wand.Valve.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(0f, -100f), DeltaTime = Step });
            yield return Wait(0.5f);
            Assert.AreEqual(1f, wand.Steam01, 0.01f, "往下拖到底：全開");
            Assert.IsTrue(wand.Purged, "管口下面沒有奶缸：放蒸氣");
            wand.Valve.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(0f, 100f), DeltaTime = Step });
            Submit(Intent.Release(Hand), "放開");
            yield return null;
            Assert.IsFalse(wand.IsOn, "推回去：關了");
            // 管口露出液面：噴濺、粗泡
            yield return FillPitcher(Milk.latte.pitcherLineG);
            Submit(Intent.Grab(Hand, Pitcher), "拿奶缸");
            Submit(Intent.Use(Hand, wand), "掛上");
            Pitcher.DriveByPointer(new PointerDrive { Use = true, UseDown = true, Delta = new Vector2(0f, -8f / Milk.desktopDepthMmPerDegree), DeltaTime = Step });
            yield return null;
            Assert.Less(Pitcher.DepthMm, 0f, "滑鼠往下：管口露出液面");
            for (float t = 0f; t < 3f; t += Step)
            {
                Pitcher.DriveByPointer(new PointerDrive { Use = true, DeltaTime = Step });
                yield return null;
            }
            Pitcher.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
            yield return null;
            Assert.Greater(Pitcher.Steam.SpilledG, 0f, "噴出去了");
            Assert.Less(Pitcher.Steam.Fine, Milk.fineGreat, "噴濺打進去的是粗泡");
            Submit(Intent.Use(Hand, wand), "拿開");
            // 沒擦就換一缸新的牛奶再打：提醒一句（不扣分）
            Pitcher.Empty();
            Submit(Intent.Release(Hand), "放下奶缸");
            yield return null;
            yield return FillPitcher(Milk.latte.pitcherLineG);
            Submit(Intent.Grab(Hand, Pitcher), "拿奶缸");
            Submit(Intent.Use(Hand, wand), "掛上");
            Pitcher.DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = Step });
            yield return Wait(0.3f);
            StringAssert.Contains("沒擦", _station.Hint, "上一缸打完沒擦蒸氣管：提醒一句");
            Pitcher.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
            yield return null;
        }

        [UnityTest]
        public IEnumerator Reopen_EmptiesThePitcher_RefillsTheMilk_CleansTheWands_AndClosesTheFridge()
        {
            yield return null;
            yield return FillPitcher(Milk.latte.pitcherLineG);
            Submit(Intent.Press(Hand, _station.Fridge.Panel), "開冰箱");
            yield return WaitUntil(() => _station.Fridge.IsOpen, 2f, "開了");
            float left = _station.Fridge.Bottles[0].MilkG;
            Assert.Less(left, Milk.bottleMilkG, "倒過的那一瓶少了");
            _station.Reopen();
            yield return null;
            Assert.IsFalse(_station.Fridge.IsOpen, "重新開店：冰箱關上");
            Assert.IsFalse(Pitcher.HasMilk, "奶缸倒空");
            Assert.Less(Vector3.Dot(Pitcher.transform.up, Vector3.up), -0.99f, "洗好倒扣在橡膠墊上");
            Assert.AreEqual(Milk.bottleMilkG, _station.Fridge.Bottles[0].MilkG, 0.01f, "換一瓶新的");
            foreach (SteamWand w in _station.SteamWands) Assert.IsFalse(w.Dirty);
        }
    }
}
