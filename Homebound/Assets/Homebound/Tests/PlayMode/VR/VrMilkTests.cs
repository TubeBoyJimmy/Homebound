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
using Homebound.Runtime.Passengers;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 吧台第二輪 B 段（barmilk）——VR（假的 XR）：兩隻手打奶泡、做熱可可、美式。走的是和玩家一樣的輸入（握把、放開、手的位置和旋轉），不是後門。
    /// <list type="bullet">
    /// <item>拿鐵：右手拉開牛奶冰箱的門、左手拿奶缸、右手拿牛奶在奶缸上方傾斜倒；左手把管口放進牛奶表面下一點點、右手撥開 Strada 的翼形撥片（嘶嘶），
    /// 左手把奶缸往上抬讓管口沉下去（轟），手震動、過 60 °C 多一個雙震；撥回撥片、往檯面一碰（敲）、畫圈（搖）、在杯子上方傾斜倒進去；右手拿濕毛巾往下抹蒸氣管。</item>
    /// <item>熱可可：左手拿馬克杯、右手拿量匙伸進可可粉罐舀、在杯子上方翻過來（兩匙）；杯子放到 Leva 的熱水出水管下面、右手轉旋鈕加熱水；攪拌匙在杯子裡畫圈。</item>
    /// <item>美式：濃縮杯在馬克杯上方傾斜，把濃縮倒在熱水上。</item>
    /// <item>店長的筆記本：字在手臂的距離（60 公分）看得清楚（量字的高度和視角）。</item>
    /// </list>
    /// 濃縮那一半在 VrBarFollowEspressoTests 用兩隻手做過，這裡直接放一杯做好的濃縮（測試的設定，【自動測試】）。吧台轉 270 度（咖啡廳裡的吧台），搭在離車廂很遠的空地上。
    /// </summary>
    public class VrMilkTests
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
        MilkSettings Milk => _station.Milk;
        static Quaternion Facing => Quaternion.Euler(0f, Yaw, 0f);
        static Vector3 Bench(float x, float y, float z) => BenchOrigin + Facing * new Vector3(x, y, z);
        static Vector3 Offset(float x, float y, float z) => Facing * new Vector3(x, y, z);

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

        // ---- 手的動作 ----

        static IEnumerator Move(VrHand hand, Vector3 position, Quaternion rotation, int frames = 8)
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

        /// <summary>手拿著東西，讓東西的原點走到 target、東西的方向轉到 itemRotation。</summary>
        static IEnumerator Carry(VrHand hand, Transform item, Vector3 target, Quaternion itemRotation, int frames = 8)
        {
            // 東西在手上的相對位置、方向（抓起來之後不變）
            Vector3 local = Quaternion.Inverse(hand.transform.rotation) * (item.position - hand.transform.position);
            Quaternion localRotation = Quaternion.Inverse(hand.transform.rotation) * item.rotation;
            Quaternion handTarget = itemRotation * Quaternion.Inverse(localRotation);
            Vector3 from = item.position;
            Quaternion fromRotation = hand.transform.rotation;
            for (int i = 1; i <= frames; i++)
            {
                float t = i / (float)frames;
                Quaternion r = Quaternion.Slerp(fromRotation, handTarget, t);
                hand.transform.SetPositionAndRotation(Vector3.Lerp(from, target, t) - r * local, r);
                yield return null;
            }
        }

        static IEnumerator Wait(float seconds, Action eachFrame = null)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                yield return null;
                eachFrame?.Invoke();
            }
        }

        void Grip(VrHand hand, IInteractable expected)
        {
            IntentResult? result = hand.GripDown();
            Assert.IsTrue(result.HasValue, $"{hand.Side}：握把沒有對到任何東西（手邊是 {hand.NearGrabbable?.InteractableName ?? "空的"}）");
            Assert.IsTrue(result.Value.Accepted, result.Value.ToString());
            Assert.AreSame(expected, Router.HeldIn(hand.Side), "握到的應該是 " + expected.InteractableName);
        }

        IEnumerator GrabItem(VrHand hand, CarryItem item)
        {
            yield return Move(hand, item.transform.position + Vector3.up * 0.04f, hand.transform.rotation, 10);
            Grip(hand, item);
            yield return null;
        }

        /// <summary>握住鉸鏈（撥片、撥桿、門的把手），手繞著軸轉到 angle 度（照它自己的軸和握點）。</summary>
        IEnumerator SwingHinge(VrHand hand, HingeControl hinge, Vector3 axisLocal, float angle, int frames = 12)
        {
            Vector3 pivot = hinge.transform.position;
            Vector3 axis = hinge.transform.parent.TransformDirection(axisLocal);
            Vector3 arm = hinge.GripPoint - pivot;
            if (!hinge.IsHeld)
            {
                yield return Move(hand, hinge.GripPoint, hand.transform.rotation, 10);
                Grip(hand, hinge);
                yield return null;
            }
            float start = hinge.Angle;
            for (int i = 1; i <= frames; i++)
            {
                float a = Mathf.Lerp(start, angle, i / (float)frames) - start;
                hand.transform.position = pivot + Quaternion.AngleAxis(a, axis) * arm;
                yield return null;
            }
        }

        /// <summary>做好的一杯濃縮放在 cup 裡（【自動測試】：VR 做濃縮的手在 VrBarFollowEspressoTests），杯子放到 Strada 沖煮頭 1 下面。</summary>
        Cup ShotInto(Cup cup)
        {
            EspressoGroup group = _station.Groups[0];
            cup.AddLiquid(36f, DrinkKind.Espresso);
            cup.SetResult(new DrinkResult(DrinkKind.Espresso, DrinkGrade.Great, DrinkTaste.Balanced, DrinkNotes.None, 18f, 36f, 27f, 1f), DrinkSources.Strada);
            group.Tray.Place(cup);
            return cup;
        }

        /// <summary>
        /// 右手拉開冰箱的門（握住把手往外拉）、左手拿起奶缸、右手拿牛奶在奶缸上方傾斜倒到 grams、牛奶放回去（放開握把，自己飛回門架）。
        /// 回來時奶缸在左手上，右手是空的。
        /// </summary>
        IEnumerator FillPitcherWithHands(float grams)
        {
            MilkFridge fridge = _station.Fridge;
            StandAt(BaristaLayout.FridgeHinge.x - 0.2f);
            yield return SwingHinge(Right, fridge.Door, Vector3.up, Milk.fridgeDoorMaxDegrees - 5f, 16);
            Assert.IsTrue(fridge.IsOpen, "握住把手往外拉：門開了");
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0f, 0.1f, 0.15f), Facing, 6);
            // 左手拿奶缸（倒扣在橡膠墊上）：拿起來是正的
            MilkPitcher pitcher = _station.Pitcher;
            yield return GrabItem(Left, pitcher);
            yield return Carry(Left, pitcher.transform, Bench(BaristaLayout.FridgeHinge.x - 0.15f, 0.15f, -0.45f), Facing, 12);
            Assert.Greater(Vector3.Dot(pitcher.transform.up, Vector3.up), 0.99f, "拿在手上是正的");
            // 右手拿牛奶（門架上），移到奶缸上方、傾斜倒
            MilkBottle bottle = fridge.Bottles[0];
            yield return GrabItem(Right, bottle);
            Vector3 mouth = pitcher.transform.position + Vector3.up * (BaristaLayout.PitcherHeight + 0.06f);
            yield return Carry(Right, bottle.transform, mouth + Offset(0.04f, -BaristaLayout.MilkBottleHeight + 0.02f, 0f), Facing, 12);
            // 瓶身往奶缸那邊倒（繞著前後的軸轉 120 度），瓶口在奶缸口的上方
            Quaternion tilted = Facing * Quaternion.Euler(0f, 0f, 120f);
            for (int i = 0; i < 900 && pitcher.MilkG < grams - 1f; i++)
            {
                Vector3 lipAt = pitcher.transform.position + Vector3.up * (BaristaLayout.PitcherHeight + 0.03f);
                Vector3 bottleOrigin = lipAt - tilted * new Vector3(0f, BaristaLayout.MilkBottleHeight, 0f);
                yield return Carry(Right, bottle.transform, bottleOrigin, tilted, 1);
            }
            Assert.AreEqual(grams, pitcher.MilkG, 3f, "倒到刻線");
            yield return Carry(Right, bottle.transform, bottle.transform.position + Vector3.up * 0.1f, Facing, 6);
            Right.GripUp();
            yield return Wait(0.6f);
            Assert.AreSame(fridge.Shelves[0], bottle.Socket, "牛奶自己飛回門架");
        }

        /// <summary>左手拿著奶缸：管口在液面下 depthMm、離中心 0.45 半徑（往操作的人那一側）。</summary>
        IEnumerator HoldUnder(SteamWand wand, float depthMm, int frames = 1)
        {
            MilkPitcher p = _station.Pitcher;
            Vector3 tip = wand.TipPoint;
            Vector3 toward = Vector3.ProjectOnPlane(-_station.transform.forward, Vector3.up).normalized;
            float surface = p.SurfaceHeight;
            Vector3 axis = tip + toward * (0.45f * Milk.pitcherInnerRadiusM);
            Vector3 bottom = new Vector3(axis.x, tip.y + depthMm * 0.001f - surface, axis.z);
            yield return Carry(Left, p.transform, bottom, _station.transform.rotation, frames);
        }

        [UnityTest]
        public IEnumerator Latte_TwoHands_FridgeBottlePitcherWand_StretchThenRoll_TapSwirlPour_IsGood()
        {
            yield return LoadScene(BaristaLayout.StradaCenterX);
            Cup cup = ShotInto(_station.Cups.First(c => c.CupType == CupKind.LatteCup));
            yield return FillPitcherWithHands(Milk.latte.pitcherLineG);
            MilkPitcher p = _station.Pitcher;
            SteamWand wand = _station.SteamWands[1];
            StandAt(BaristaLayout.StradaCenterX + 0.2f);

            // 左手：管口放進牛奶表面下 3 公釐；右手：撥開 Strada 右上角的翼形撥片（嘶嘶）
            yield return HoldUnder(wand, 3f, 14);
            Assert.AreSame(wand, p.Under, "管口伸進奶缸裡了");
            Assert.AreEqual(3f, p.DepthMm, 0.6f, "管口在液面下 3 公釐（照奶缸和管口的位置算）");
            int pulsesBefore = Left.PulseCount;
            yield return SwingHinge(Right, wand.Valve, Vector3.up, Milk.steamValveMaxDegrees, 10);
            Assert.Greater(wand.Steam01, 0.95f, "撥到底：全開");
            // 進氣 3 秒：牛奶發起來液面往上，左手跟著往下（管口一直在表面下 3 公釐）
            for (float t = 0f; t < 3f; t += Step) yield return HoldUnder(wand, 3f);
            Assert.AreEqual(SteamZone.Stretch, p.Steam.Zone);
            Assert.That(p.Steam.AirRatio, Is.InRange(Milk.latte.foamGreatMin, Milk.latte.foamGreatMax), "進氣 3 秒：拿鐵的發泡量");
            Assert.Greater(Left.PulseCount, pulsesBefore + 5, "拿奶缸的手跟著蒸氣震動");
            // 左手往上抬（管口沉到 18 公釐）：捲入（轟），到 60 °C
            int hotPulse = -1;
            for (int i = 0; i < 2400 && p.TempC < 61f; i++)
            {
                yield return HoldUnder(wand, 18f);
                if (hotPulse < 0 && p.TempC >= Milk.hapticHotC) hotPulse = Left.PulseCount;
            }
            Assert.AreEqual(SteamZone.Roll, p.Steam.Zone, "管口在 8–30 公釐：捲入");
            Assert.Greater(Left.LastPulse, 0f);
            Assert.GreaterOrEqual(p.TempC, 60f);
            // 右手把撥片撥回去：關蒸氣
            yield return SwingHinge(Right, wand.Valve, Vector3.up, 0f, 8);
            Right.GripUp();
            yield return null;
            Assert.IsFalse(wand.IsOn, "撥回去：關了");
            Assert.IsTrue(wand.Dirty, "打過牛奶的蒸氣管是髒的");

            // 左手把奶缸拿開；右手拿濕毛巾，握住蒸氣管往下抹
            yield return Carry(Left, p.transform, p.transform.position + Offset(0f, 0f, -0.25f), Facing, 8);
            Assert.IsNull(p.Under);
            yield return GrabItem(Right, _station.SteamTowel);
            Vector3 tip = wand.TipPoint;
            yield return Carry(Right, _station.SteamTowel.transform, tip + Vector3.up * 0.08f, Facing, 10);
            yield return Carry(Right, _station.SteamTowel.transform, tip + Vector3.up * 0.005f, Facing, 4);
            Assert.IsFalse(wand.Dirty, "濕毛巾往下抹：擦乾淨了");
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0.15f, 0.1f, -0.2f), Facing, 6);

            // 敲：奶缸底往檯面一碰；搖：手腕畫圈
            Vector3 low = Bench(BaristaLayout.StradaCenterX + 0.35f, 0.06f, -0.0f);
            low.z = p.transform.position.z;
            yield return Carry(Left, p.transform, low, Facing, 6);
            yield return Carry(Left, p.transform, low - Vector3.up * (0.06f - 0.004f) * 0f + new Vector3(0f, -0.055f, 0f), Facing, 1);
            Assert.Greater(p.Steam.Taps, 0, "往檯面一碰：敲了一下");
            Vector3 centre = p.transform.position + Vector3.up * 0.08f;
            for (int i = 0; i < 45; i++)
            {
                float a = i * 0.5f;
                yield return Carry(Left, p.transform, centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.025f, Facing, 1);
            }
            Assert.Greater(p.Steam.SwirlSeconds, 0f, "手腕畫圈：搖了");

            // 倒：奶缸在杯子上方傾斜（壺嘴朝杯子），到九分滿放平
            Vector3 cupMouth = cup.transform.position + Vector3.up * cup.Height;
            Quaternion pourTilt = Facing * Quaternion.Euler(75f, 0f, 0f);
            for (int i = 0; i < 900 && cup.FillRatio < 0.93f && p.HasMilk; i++)
            {
                Vector3 spoutLocal = new Vector3(0f, BaristaLayout.PitcherHeight, BaristaLayout.PitcherRadius + 0.012f);
                Vector3 origin = cupMouth + Vector3.up * 0.04f - pourTilt * spoutLocal;
                yield return Carry(Left, p.transform, origin, pourTilt, 1);
            }
            yield return Carry(Left, p.transform, p.transform.position + Vector3.up * 0.1f, Facing, 6);
            Assert.AreEqual(DrinkKind.Latte, cup.Result.Kind, cup.Built?.ToString());
            Assert.That((int)cup.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), cup.Built?.ToString());
            Debug.Log($"[VR・拿鐵] {cup.Built}；左手震了 {Left.PulseCount} 次");
            Left.GripUp();
            VrTestUtil.AssertXrNotStarted("VR 打奶泡");
        }

        [UnityTest]
        public IEnumerator HotCocoa_TwoHands_ScoopFromTheCanister_TwistTheHotWaterKnob_StirAPaste()
        {
            yield return LoadScene(BaristaLayout.LevaCenterX);
            Cup mug = _station.Cups.First(c => c.CupType == CupKind.Mug);
            CocoaCanister canister = _station.Cocoa;
            StandAt(BaristaLayout.CocoaCanister.x - 0.1f);
            // 左手拿馬克杯，右手拿量匙
            yield return GrabItem(Left, mug);
            yield return Carry(Left, mug.transform, canister.MouthPoint + Offset(-0.18f, 0.02f, 0.05f), Facing, 12);
            CocoaScoop scoop = _station.CocoaScoop;
            yield return GrabItem(Right, scoop);
            for (int n = 0; n < Milk.cocoaScoops; n++)
            {
                // 量匙伸進罐子（匙的碗在罐口下面 3 公分）：舀到一匙
                yield return Carry(Right, scoop.transform, canister.MouthPoint + Vector3.up * 0.05f, Facing, 8);
                yield return Carry(Right, scoop.transform, canister.MouthPoint - Vector3.up * 0.03f, Facing, 6);
                Assert.IsTrue(scoop.Loaded, $"第 {n + 1} 匙：舀到了");
                // 移到杯子上方、翻過來
                Vector3 cupMouth = mug.transform.position + mug.transform.up * mug.Height;
                yield return Carry(Right, scoop.transform, cupMouth + Vector3.up * 0.05f, Facing, 8);
                yield return Carry(Right, scoop.transform, cupMouth + Vector3.up * 0.03f, Facing * Quaternion.Euler(0f, 0f, 150f), 6);
                Assert.IsFalse(scoop.Loaded, "翻過來：倒進杯子了");
            }
            Assert.AreEqual(Milk.CocoaRecipeG, mug.Ingredients.CocoaG, 0.01f, "兩匙");
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0.1f, 0.1f, -0.1f), Facing, 4);

            // 杯子放到 Leva 的熱水出水管下面（放開握把），右手轉旋鈕
            HotWaterTap tap = _station.HotWaterTaps[1];
            StandAt(BaristaLayout.LevaHotWaterOutlet.x);
            yield return Carry(Left, mug.transform, tap.Spot.transform.position + Vector3.up * 0.05f, Facing, 14);
            yield return Carry(Left, mug.transform, tap.Spot.transform.position + Vector3.up * 0.01f, Facing, 4);
            IntentResult? placed = Left.GripUp();
            Assert.IsTrue(placed.HasValue && placed.Value.Intent.Kind == IntentKind.Offer, $"放到出水管下面：{placed}");
            Assert.AreSame(mug, tap.CupUnder);
            yield return Move(Left, Left.transform.position + Offset(-0.15f, 0.1f, -0.15f), Facing, 4);
            yield return Move(Right, tap.Knob.transform.position, Facing, 10);
            Grip(Right, tap.Knob);
            yield return null;
            // 手腕轉 60 度（旋鈕跟著手轉；繞著旋鈕的軸，朝操作的人那一面看是逆時針）
            for (int i = 1; i <= 10; i++)
            {
                Right.transform.rotation = Facing * Quaternion.AngleAxis(6f * i, Vector3.back);
                yield return null;
            }
            Assert.Greater(tap.FlowGPerSecond, 1f, "轉開了：出熱水");
            for (int i = 0; i < 300 && mug.Ingredients.HotWaterG < Milk.cocoaPasteWaterG; i++) yield return null;
            float opened = tap.Knob.Angle;
            for (int i = 1; i <= 10; i++)
            {
                Right.transform.rotation = Facing * Quaternion.AngleAxis(60f - 6f * i, Vector3.back);
                yield return null;
            }
            for (int i = 0; i < 10 && tap.FlowGPerSecond > 0.01f; i++) yield return null;
            Assert.AreEqual(0f, tap.FlowGPerSecond, 0.01f, $"轉回去：關了（轉開時 {opened:0.0} 度、現在 {tap.Knob.Angle:0.0} 度）");
            Assert.AreEqual(Milk.cocoaPasteWaterG, mug.Ingredients.HotWaterG, 3f);
            Right.GripUp();

            // 攪拌匙伸進杯子畫圈
            StirSpoon spoon = _station.StirSpoon;
            StandAt(BaristaLayout.StirSpoonHome.x);
            yield return GrabItem(Right, spoon);
            StandAt(BaristaLayout.LevaHotWaterOutlet.x);
            Vector3 c = mug.transform.position + Vector3.up * 0.03f;
            yield return Carry(Right, spoon.transform, c + Vector3.up * 0.08f, Facing, 14);
            for (int i = 0; i < 120 && mug.Ingredients.StirTurns < Milk.cocoaStirTurns + 0.5f; i++)
            {
                float a = i * 0.45f;
                yield return Carry(Right, spoon.transform, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.02f, Facing, 1);
            }
            Assert.GreaterOrEqual(mug.Ingredients.StirTurns, Milk.cocoaStirTurns, "攪開了");
            Right.GripUp();
            // 蒸好的牛奶（打奶泡在拿鐵那一題）：這裡直接倒進一份【自動測試】
            mug.AddMilk(new MilkPour(200f, 25f, 62f, 0.9f, 0.9f, 0f, true));
            Assert.AreEqual(DrinkKind.HotCocoa, mug.Result.Kind, mug.Built?.ToString());
            Assert.That((int)mug.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), mug.Built?.ToString());
            Debug.Log($"[VR・熱可可] {mug.Built}");
            VrTestUtil.AssertXrNotStarted("VR 熱可可");
        }

        [UnityTest]
        public IEnumerator Americano_TiltTheEspressoCupOverTheMug_PoursTheShotOnTheHotWater()
        {
            yield return LoadScene(BaristaLayout.StradaCenterX);
            Cup mug = _station.Cups.First(c => c.CupType == CupKind.Mug);
            HotWaterTap tap = _station.HotWaterTaps[0];
            tap.Spot.Place(mug);
            mug.AddHotWater(Milk.americanoWaterG);
            Cup shot = ShotInto(_station.Cups.First(c => c.CupType == CupKind.EspressoCup));
            yield return GrabItem(Right, shot);
            Vector3 mouth = mug.transform.position + Vector3.up * mug.Height;
            yield return Carry(Right, shot.transform, mouth + Vector3.up * 0.06f + Offset(0.03f, 0f, 0f), Facing, 12);
            Quaternion tilted = Facing * Quaternion.Euler(0f, 0f, 110f);
            for (int i = 0; i < 90 && shot.HasDrink; i++)
                yield return Carry(Right, shot.transform, mouth + Vector3.up * 0.03f - tilted * new Vector3(0f, shot.Height, 0f), tilted, 1);
            Assert.IsFalse(shot.HasDrink, "倒完了");
            Assert.AreEqual(DrinkKind.Americano, mug.Result.Kind, mug.Built?.ToString());
            VrTestUtil.AssertXrNotStarted("VR 美式");
        }

        // ---- 指引的小修：VR 筆記本上的字在手臂的距離看得清楚 ----

        [UnityTest]
        public IEnumerator Notebook_TextIsReadableAtArmsLength_MeasuredHeightAndVisualAngle()
        {
            yield return LoadScene(BaristaLayout.GuideStandRight.x);
            _station.Guide.Choose("latte");
            yield return null;
            yield return null;
            BarGuideStand stand = _station.Guide.Stand;
            Assert.IsTrue(stand.IsOpen);
            // 量字的高度：用筆記本同一套字型、大小，量一個「店」字的外框（現在這一步的字是 1.25 倍）
            float step = stand.MeasureCharHeight(1.25f);
            float how = stand.MeasureCharHeight(1.05f);
            Assert.Greater(step, 0f, "量得到字");
            // 頭在筆記本前面手臂的距離（60 公分，站著往下看）
            Vector3 page = stand.TextRoot.position + stand.TextRoot.up * (BaristaLayout.GuideStandHeight * 0.6f);
            const float arm = 0.60f;
            float stepAngle = 2f * Mathf.Atan(step / 2f / arm) * Mathf.Rad2Deg;
            float howAngle = 2f * Mathf.Atan(how / 2f / arm) * Mathf.Rad2Deg;
            Debug.Log($"[VR 筆記本] 現在這一步的字高 {step * 1000f:0.0} mm（60 公分外 {stepAngle:0.00} 度）；怎麼做 {how * 1000f:0.0} mm（{howAngle:0.00} 度）");
            Assert.GreaterOrEqual(stepAngle, 0.85f, "現在這一步的字：60 公分外至少 0.85 度（bar1 的時候約 0.6 度）");
            Assert.GreaterOrEqual(howAngle, 0.7f, "怎麼做：至少 0.7 度");
            // 字都在頁面裡（沒有超出筆記本）
            Bounds b = stand.TextBounds();
            Vector3 local = stand.TextRoot.InverseTransformPoint(b.center);
            Assert.Less(Mathf.Abs(local.x), BaristaLayout.GuideStandWidth / 2f + 0.01f, "字沒有超出筆記本的左右");
            Assert.That(page.y, Is.GreaterThan(BenchOrigin.y));
            VrTestUtil.AssertXrNotStarted("VR 筆記本的字");
        }
    }
}
