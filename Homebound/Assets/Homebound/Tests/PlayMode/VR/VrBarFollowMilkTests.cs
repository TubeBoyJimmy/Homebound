using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 吧台第二輪 B 段（barmilk）——VR（假的 XR）照著店長的筆記本做拿鐵、卡布奇諾、熱可可（說明書驗收 1 的 VR 那一組）。
    /// 每一步先確認筆記本寫的是哪一步（字和 VR 的「怎麼做」）、小箭頭標著東西，再用兩隻手照那一步做（握把、放開、手的位置和旋轉）；
    /// 濃縮也是兩隻手從頭做（手法和 <see cref="VrBarFollowEspressoTests"/> 一樣），沒有後門。可以跳過的步驟（關冰箱、放蒸氣、擦蒸氣管、敲和搖）照樣做。
    /// 吧台轉 270 度（咖啡廳裡的吧台），搭在離車廂很遠的空地上。
    /// </summary>
    public class VrBarFollowMilkTests
    {
        const float Step = 1f / 30f;
        const float Yaw = 270f;
        static readonly Vector3 BenchOrigin = new Vector3(0f, 0.9f, 60f);

        GameRoot _root;
        VrPlayerRig _rig;
        BarStation _station;
        CoffeeSettings _coffee;
        BaristaFeel _feel;
        Cup _cup;
        Portafilter _portafilter;
        EspressoGroup _group;
        HingeControl _paddle;
        Vector3 _paddleArm;
        SteamWand _wand;

        VrHand Right => _rig.RightHand;
        VrHand Left => _rig.LeftHand;
        InteractionRouter Router => _root.Router;
        BarGuide Guide => _station.Guide;
        MilkSettings Milk => _station.Milk;
        MilkPitcher Pitcher => _station.Pitcher;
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

        Vector3 ToWorld(Vector3 barLocal) => _station.transform.TransformPoint(barLocal);

        float BarX(Vector3 world) => _station.transform.InverseTransformPoint(world).x;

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

        static IEnumerator Move(VrHand hand, Vector3 position, int frames = 8) => Move(hand, position, Facing, frames);

        static IEnumerator MoveHeld(VrHand hand, Vector3 local, Vector3 target, Quaternion rotation, int frames = 8)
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

        /// <summary>手拿著東西，讓東西的原點走到 target、東西的方向轉到 itemRotation。</summary>
        static IEnumerator Carry(VrHand hand, Transform item, Vector3 target, Quaternion itemRotation, int frames = 8)
        {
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

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) yield return null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float gameSeconds, string what)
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

        IEnumerator GrabItem(VrHand hand, CarryItem item)
        {
            yield return Move(hand, item.transform.position + Vector3.up * 0.04f, hand.transform.rotation, 10);
            Grip(hand, item);
            yield return null;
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

        /// <summary>握住鉸鏈（撥片、撥桿、門的把手），手繞著軸轉到 angle 度（照它自己的軸和握點）。已經握著就直接轉。</summary>
        IEnumerator SwingHinge(VrHand hand, HingeControl hinge, Vector3 axisLocal, float angle, int frames = 12)
        {
            if (!hinge.IsHeld)
            {
                yield return Move(hand, hinge.GripPoint, hand.transform.rotation, 10);
                Grip(hand, hinge);
                yield return null;
            }
            Vector3 pivot = hinge.transform.position;
            Vector3 axis = hinge.transform.parent.TransformDirection(axisLocal);
            Vector3 arm = Quaternion.AngleAxis(-hinge.Angle, axis) * (hinge.GripPoint - pivot);
            float start = hinge.Angle;
            for (int i = 1; i <= frames; i++)
            {
                float a = Mathf.Lerp(start, angle, i / (float)frames);
                hand.transform.position = pivot + Quaternion.AngleAxis(a, axis) * arm;
                yield return null;
            }
        }

        /// <summary>蒸氣閥的軸（和 BarBench 建的一樣）：Strada 左邊的撥片繞 −Y、右邊繞 +Y；Leva 的撥桿繞 −X。</summary>
        Vector3 AxisOf(SteamWand wand)
        {
            int i = _station.SteamWands.IndexOf(wand);
            if (i < 2) return i % 2 == 0 ? Vector3.down : Vector3.up;
            return Vector3.left;
        }

        SteamWand WandOf(HingeControl valve)
        {
            foreach (SteamWand w in _station.SteamWands)
                if (w != null && w.Valve == valve) return w;
            return null;
        }

        /// <summary>左手拿著奶缸：管口在液面下 depthMm、離中心 0.45 半徑（往操作的人那一側）。</summary>
        IEnumerator HoldUnder(SteamWand wand, float depthMm, int frames = 1)
        {
            MilkPitcher p = Pitcher;
            Vector3 tip = wand.TipPoint;
            Vector3 toward = Vector3.ProjectOnPlane(-_station.transform.forward, Vector3.up).normalized;
            Vector3 axis = tip + toward * (0.45f * Milk.pitcherInnerRadiusM);
            Vector3 bottom = new Vector3(axis.x, tip.y + depthMm * 0.001f - p.SurfaceHeight, axis.z);
            yield return Carry(Left, p.transform, bottom, _station.transform.rotation, frames);
        }

        // ---- 濃縮（和 VrBarFollowEspressoTests 一樣的手法） ----

        static Vector3 HandFor(VrHand hand, Vector3 basket, Quaternion rotation)
        {
            Vector3 local = hand.AttachPoint.localPosition + new Vector3(0f, 0.01f, BaristaLayout.BasketRadius + BaristaLayout.HandleLength * 0.55f);
            return basket - rotation * local;
        }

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
            yield return Move(Right, Right.transform.position, Facing, 4);
        }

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

        // ---- 照著筆記本：一步一步 ----

        /// <summary>筆記本上這一步寫的（VR 讀的是「怎麼做」那一句）和小箭頭。</summary>
        void AssertNotebookShows(BarStep step)
        {
            string page = Guide.Stand.RightText.Replace("\n", string.Empty);
            StringAssert.Contains(step.text.Substring(0, Math.Min(6, step.text.Length)), page, $"筆記本的右頁寫著現在這一步（{step.id}）");
            if (!string.IsNullOrEmpty(step.vr)) StringAssert.Contains(step.vr.Substring(0, Math.Min(4, step.vr.Length)), page, "VR 讀的是 VR 的「怎麼做」");
            if (!string.IsNullOrEmpty(step.target) && step.target != "none")
                Assert.IsNotNull(Guide.CurrentTarget, $"「{step.text}」：小箭頭標著要動手的東西");
        }

        /// <summary>只照筆記本現在這一步做，做到它往下一步；全部做完（出杯）為止。fill 是牛奶倒到幾成滿。</summary>
        IEnumerator Follow(string recipeId, float fill)
        {
            Guide.Choose(recipeId);
            yield return null;
            yield return null;
            for (int guard = 0; guard < 40 && !Guide.Run.Complete; guard++)
            {
                BarStep step = Guide.CurrentStep;
                Assert.IsNotNull(step, "筆記本上有現在這一步");
                AssertNotebookShows(step);
                string id = step.id;
                yield return Do(step, fill);
                yield return WaitUntil(() => Guide.Run.Complete || Guide.CurrentStep?.id != id, 8f, $"照著做了「{step.text}」：筆記本往下一步");
            }
            Assert.IsTrue(Guide.Run.Complete, "照著筆記本做完了");
        }

        IEnumerator Do(BarStep step, float fill)
        {
            Component target = Guide.CurrentTarget;
            switch (step.id)
            {
                case "latte_cup_under_group":
                case "cappuccino_cup_under_group":
                    yield return CupUnderGroup(target as Cup);
                    break;
                case "unlock_portafilter":
                    _portafilter = target != null ? target.GetComponent<Portafilter>() : null;
                    Assert.IsNotNull(_portafilter, $"箭頭標的是一支把手（標的是 {target}）");
                    _group = _portafilter.SeatedIn;
                    Assert.IsNotNull(_group, "一開始把手裝在沖煮頭上");
                    StandAt(BarX(_group.SeatPoint));
                    yield return TakeOffGroup(_group, _portafilter);
                    break;
                case "grind_dose":
                    Assert.AreSame(_station.Grinder.Fork, target, "拿著把手：箭頭標著磨豆機的把手架");
                    StandAt(BaristaLayout.GrinderCenterX);
                    yield return PutPortafilterOn(_station.Grinder.Fork);
                    yield return WaitUntil(() => !_station.Grinder.Grinding && _portafilter.DoseG > 1f, 12f, "磨到設定的克數");
                    break;
                case "put_on_mat":
                    Assert.AreSame(_portafilter, target, "箭頭標著磨豆機上的把手");
                    yield return PickUpPortafilter(_portafilter);
                    Assert.AreSame(_station.TampMat, Guide.CurrentTarget, "拿著把手：箭頭換到填壓墊");
                    yield return PutPortafilterOn(_station.TampMat);
                    break;
                case "tamp":
                    yield return Tamp(target);
                    break;
                case "lock_portafilter":
                    Assert.AreSame(_portafilter, target, "箭頭標著填壓好的把手");
                    yield return PickUpPortafilter(_portafilter);
                    StandAt(BarX(_group.SeatPoint));
                    yield return LockInto(_group, _portafilter);
                    break;
                case "brew":
                    yield return Brew(target as HingeControl);
                    break;
                case "stop_shot":
                    yield return StopShot();
                    break;
                case "open_fridge":
                    yield return OpenFridge(target);
                    break;
                case "fill_pitcher":
                    yield return FillPitcher(target as MilkBottle);
                    break;
                case "close_fridge":
                    yield return CloseFridge(target);
                    break;
                case "purge_wand":
                    yield return Purge(target as HingeControl);
                    break;
                case "stretch_milk":
                    yield return Stretch(target as SteamWand);
                    break;
                case "texture_milk":
                    Assert.AreSame(Pitcher, target, "箭頭標著奶缸");
                    for (int i = 0; i < 3000 && Guide.CurrentStep?.id == "texture_milk"; i++) yield return HoldUnder(_wand, 18f);
                    break;
                case "close_steam":
                    yield return CloseSteam(target);
                    break;
                case "wipe_wand":
                    yield return WipeWand(target);
                    break;
                case "tap_swirl":
                    Assert.AreSame(Pitcher, target, "箭頭標著奶缸");
                    yield return TapAndSwirl();
                    break;
                case "pour_milk":
                    yield return PourMilk(target as Cup, fill);
                    break;
                case "serve":
                    yield return Serve(target as Cup);
                    break;
                case "add_cocoa":
                    yield return AddCocoa(target as Cup);
                    break;
                case "cup_to_hot_water":
                    yield return CupToHotWater(target as ItemSocket);
                    break;
                case "hot_water":
                    yield return HotWater(target as HingeControl);
                    break;
                case "stir_paste":
                    yield return StirPaste(target);
                    break;
                default:
                    Assert.Fail($"這個測試的玩家不會做「{step.id}」（{step.text}）");
                    break;
            }
        }

        IEnumerator CupUnderGroup(Cup cup)
        {
            Assert.IsNotNull(cup, "箭頭標著格柵上的一個杯子");
            Assert.IsTrue(cup.IsUpsideDown, "格柵上的空杯倒扣著");
            _cup = cup;
            StandAt(BarX(cup.transform.position));
            yield return Move(Left, cup.transform.position + Offset(0f, 0.03f, 0f), 12);
            Grip(Left, cup);
            yield return null;
            Assert.Greater(Vector3.Dot(cup.transform.up, Vector3.up), 0.99f, "拿起來是正的");
            var tray = Guide.CurrentTarget as ItemSocket;
            Assert.IsNotNull(tray, $"拿起杯子：箭頭換到沖煮頭下面（標的是 {Guide.CurrentTarget}）");
            yield return MoveHeld(Left, InHand(Left, cup.transform.position), cup.transform.position + Offset(0f, 0.05f, -0.35f), Facing, 10);
            StandAt(BarX(tray.transform.position));
            yield return PutOn(Left, cup, tray, 16);
            Assert.Greater(Vector3.Dot(cup.transform.up, Vector3.up), 0.99f, "放在滴水盤上是正的");
            yield return Move(Left, Left.transform.position + Offset(-0.2f, 0f, -0.2f), Facing, 6);
        }

        IEnumerator Tamp(Component target)
        {
            Tamper tamper = _station.Tamper;
            Assert.AreSame(tamper, target, "箭頭標著填壓器");
            yield return Move(Right, Right.transform.position + Offset(0.15f, 0f, -0.1f), Facing, 6);
            yield return Move(Left, tamper.transform.position + Offset(0f, 0.07f, -0.02f), 10);
            Grip(Left, tamper);
            yield return null;
            Vector3 face = Facing * (Left.AttachPoint.localPosition + new Vector3(0f, -0.075f, 0.04f));
            Vector3 rim = _portafilter.transform.position;
            yield return Move(Left, rim + Vector3.up * 0.04f - face, 10);
            yield return Move(Left, rim + Vector3.down * (_feel.tampDepthMeters + 0.004f) - face, 12);
            yield return Move(Left, rim + Vector3.up * 0.06f - face);
            Assert.IsTrue(_portafilter.Tamped, "壓好了");
            yield return Move(Left, ToWorld(BaristaLayout.TamperHome) - face, 10);
            IntentResult? back = Left.GripUp();
            Assert.AreEqual(IntentKind.Offer, back.Value.Intent.Kind, "填壓器放回原位");
            yield return Move(Left, Left.transform.position + Offset(-0.15f, 0f, -0.15f), Facing, 6);
        }

        IEnumerator Brew(HingeControl paddle)
        {
            Assert.IsNotNull(paddle, "箭頭標著撥桿");
            _paddle = paddle;
            Vector3 pivot = paddle.transform.position;
            _paddleArm = paddle.GripPoint - pivot;
            yield return Move(Right, paddle.GripPoint, 10);
            Grip(Right, paddle);
            yield return null;
            yield return Move(Right, pivot + Quaternion.AngleAxis(_feel.paddleMaxDegrees + 5f, Vector3.up) * _paddleArm, 12);
            yield return null;
        }

        IEnumerator StopShot()
        {
            Assert.AreSame(_paddle, Guide.CurrentTarget, "箭頭還是標著撥桿");
            yield return WaitUntil(() => _cup.LiquidG >= _coffee.espressoYieldG - 1.2f, 60f, "接到 36 公克左右");
            yield return Move(Right, _paddle.transform.position + _paddleArm, 6);
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0.15f, 0f, -0.2f), Facing, 6);
        }

        IEnumerator OpenFridge(Component target)
        {
            MilkFridge fridge = _station.Fridge;
            Assert.AreSame(fridge.Panel, target, "箭頭標著冰箱的門");
            StandAt(BaristaLayout.FridgeHinge.x - 0.2f);
            yield return SwingHinge(Right, fridge.Door, Vector3.up, Milk.fridgeDoorMaxDegrees - 5f, 16);
            Assert.IsTrue(fridge.IsOpen, "握住把手往外拉：門開了");
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0f, 0.1f, 0.15f), Facing, 6);
        }

        IEnumerator FillPitcher(MilkBottle bottle)
        {
            Assert.IsNotNull(bottle, "箭頭標著門架上的牛奶");
            float line = BarGuideConditions.TargetFor(Guide.Run).pitcherLineG;
            yield return GrabItem(Right, bottle);
            MilkPitcher p = Pitcher;
            Assert.AreSame(p, Guide.CurrentTarget, "拿著牛奶：箭頭換到奶缸");
            // 左手拿奶缸（空的倒扣在橡膠墊上：拿起來是正的），拿到冰箱前面
            StandAt(BaristaLayout.PitcherHome.x);
            yield return GrabItem(Left, p);
            Assert.Greater(Vector3.Dot(p.transform.up, Vector3.up), 0.99f, "拿在手上是正的");
            StandAt(BaristaLayout.FridgeHinge.x - 0.2f);
            yield return Carry(Left, p.transform, Bench(BaristaLayout.FridgeHinge.x - 0.15f, 0.15f, -0.45f), Facing, 12);
            Vector3 mouth = p.transform.position + Vector3.up * (BaristaLayout.PitcherHeight + 0.06f);
            yield return Carry(Right, bottle.transform, mouth + Offset(0.04f, -BaristaLayout.MilkBottleHeight + 0.02f, 0f), Facing, 12);
            // 瓶身往奶缸那邊倒（繞著前後的軸轉 120 度），瓶口在奶缸口的上方，到刻線就放平
            Quaternion tilted = Facing * Quaternion.Euler(0f, 0f, 120f);
            for (int i = 0; i < 900 && p.MilkG < line - 1f; i++)
            {
                Vector3 lipAt = p.transform.position + Vector3.up * (BaristaLayout.PitcherHeight + 0.03f);
                yield return Carry(Right, bottle.transform, lipAt - tilted * new Vector3(0f, BaristaLayout.MilkBottleHeight, 0f), tilted, 1);
            }
            Assert.AreEqual(line, p.MilkG, 3f, "倒到刻線");
            yield return Carry(Right, bottle.transform, bottle.transform.position + Vector3.up * 0.1f, Facing, 6);
            // 牛奶放開握把：自己飛回門架
            Right.GripUp();
            yield return Wait(0.6f);
            Assert.IsNotNull(bottle.Socket, "牛奶飛回門架");
        }

        IEnumerator CloseFridge(Component target)
        {
            MilkFridge fridge = _station.Fridge;
            Assert.AreSame(fridge.Panel, target, "箭頭標著冰箱的門");
            yield return SwingHinge(Right, fridge.Door, Vector3.up, 0f, 14);
            Right.GripUp();
            Assert.IsFalse(fridge.IsOpen, "門推回去了");
            yield return Move(Right, Right.transform.position + Offset(0f, 0.1f, 0.15f), Facing, 6);
        }

        IEnumerator Purge(HingeControl valve)
        {
            Assert.IsNotNull(valve, "箭頭標著蒸氣的開關");
            SteamWand wand = WandOf(valve);
            Assert.IsNotNull(wand);
            StandAt(BarX(wand.TipPoint));
            yield return SwingHinge(Right, valve, AxisOf(wand), Milk.steamValveMaxDegrees * 0.8f, 6);
            yield return Wait(0.5f);
            yield return SwingHinge(Right, valve, AxisOf(wand), 0f, 6);
            Right.GripUp();
            Assert.IsTrue(wand.Purged, "放了一下蒸氣");
            yield return Move(Right, Right.transform.position + Offset(0.1f, 0f, -0.15f), Facing, 4);
        }

        IEnumerator Stretch(SteamWand wand)
        {
            Assert.IsNotNull(wand, "拿著奶缸：箭頭標著蒸氣管");
            _wand = wand;
            MilkPitcher p = Pitcher;
            StandAt(BarX(wand.TipPoint) + 0.2f);
            // 左手：管口放進牛奶表面下 3 公釐；右手：打開蒸氣的開關（嘶嘶）；牛奶發起來時左手跟著往下
            yield return HoldUnder(wand, 3f, 14);
            Assert.AreSame(wand, p.Under, "管口伸進奶缸裡了");
            yield return SwingHinge(Right, wand.Valve, AxisOf(wand), Milk.steamValveMaxDegrees, 10);
            Assert.Greater(wand.Steam01, 0.95f, "開到底：全開");
            for (int i = 0; i < 900 && Guide.CurrentStep?.id == "stretch_milk"; i++) yield return HoldUnder(wand, 3f);
        }

        IEnumerator CloseSteam(Component target)
        {
            Assert.AreSame(_wand, target, "箭頭標著蒸氣管");
            yield return SwingHinge(Right, _wand.Valve, AxisOf(_wand), 0f, 8);
            Right.GripUp();
            Assert.IsFalse(_wand.IsOn, "撥回去：關了");
            yield return Carry(Left, Pitcher.transform, Pitcher.transform.position + Offset(0f, -0.05f, -0.25f), Facing, 8);
            yield return Move(Right, Right.transform.position + Offset(0.1f, 0f, -0.15f), Facing, 4);
        }

        IEnumerator WipeWand(Component target)
        {
            SteamTowel towel = _station.SteamTowel;
            Assert.AreSame(towel, target, "箭頭標著濕毛巾");
            yield return GrabItem(Right, towel);
            Assert.AreSame(_wand, Guide.CurrentTarget, "拿著濕毛巾：箭頭換到蒸氣管");
            Vector3 tip = _wand.TipPoint;
            yield return Carry(Right, towel.transform, tip + Vector3.up * 0.08f, Facing, 10);
            yield return Carry(Right, towel.transform, tip + Vector3.up * 0.005f, Facing, 4);
            Assert.IsFalse(_wand.Dirty, "濕毛巾往下抹：擦乾淨了");
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0.15f, 0.1f, -0.2f), Facing, 6);
        }

        IEnumerator TapAndSwirl()
        {
            MilkPitcher p = Pitcher;
            Vector3 at = p.transform.position;
            Vector3 low = new Vector3(at.x, BenchOrigin.y + 0.06f, at.z);
            yield return Carry(Left, p.transform, low, Facing, 6);
            yield return Carry(Left, p.transform, low + new Vector3(0f, -0.055f, 0f), Facing, 1);
            Assert.Greater(p.Steam.Taps, 0, "往檯面一碰：敲了一下");
            Vector3 centre = p.transform.position + Vector3.up * 0.08f;
            for (int i = 0; i < 45; i++)
            {
                float a = i * 0.5f;
                yield return Carry(Left, p.transform, centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.025f, Facing, 1);
            }
            Assert.Greater(p.Steam.SwirlSeconds, 0f, "手腕畫圈：搖了");
        }

        IEnumerator PourMilk(Cup cup, float fill)
        {
            Assert.IsNotNull(cup, "拿著奶缸：箭頭標著這一杯");
            Assert.AreSame(_cup, cup, "倒進這一杯的杯子");
            MilkPitcher p = Pitcher;
            StandAt(BarX(cup.transform.position));
            Vector3 cupMouth = cup.transform.position + Vector3.up * cup.Height;
            Quaternion pourTilt = Facing * Quaternion.Euler(75f, 0f, 0f);
            Vector3 spoutLocal = new Vector3(0f, BaristaLayout.PitcherHeight, BaristaLayout.PitcherRadius + 0.012f);
            yield return Carry(Left, p.transform, cupMouth + Vector3.up * 0.12f + Offset(0f, 0f, -0.1f), Facing, 10);
            for (int i = 0; i < 900 && cup.FillRatio < fill && p.HasMilk; i++)
                yield return Carry(Left, p.transform, cupMouth + Vector3.up * 0.04f - pourTilt * spoutLocal, pourTilt, 1);
            yield return Carry(Left, p.transform, p.transform.position + Vector3.up * 0.1f, Facing, 6);
        }

        IEnumerator Serve(Cup cup)
        {
            Assert.AreSame(_cup, cup, "箭頭標著這一杯");
            // 奶缸先放下（放開握把：自己回到橡膠墊）
            if (Router.HeldIn(HandSide.Left) is MilkPitcher)
            {
                Left.GripUp();
                yield return Wait(0.5f);
            }
            StandAt(BarX(cup.transform.position));
            yield return Move(Left, cup.transform.position + Offset(0f, 0.02f, -0.05f), 10);
            Grip(Left, cup);
            yield return null;
            ItemSocket spot = _station.ServingSpots[0].Socket;
            Assert.AreSame(spot, Guide.CurrentTarget, "拿起杯子：箭頭換到杯墊");
            yield return MoveHeld(Left, InHand(Left, cup.transform.position), cup.transform.position + Offset(0f, 0.08f, -0.2f), Facing, 8);
            StandAt(BarX(spot.transform.position));
            yield return PutOn(Left, cup, spot, 16);
        }

        IEnumerator AddCocoa(Cup mug)
        {
            Assert.IsNotNull(mug, "箭頭標著一個馬克杯");
            _cup = mug;
            CocoaCanister canister = _station.Cocoa;
            StandAt(BarX(mug.transform.position));
            yield return GrabItem(Left, mug);
            Assert.AreSame(canister, Guide.CurrentTarget, "拿著杯子：箭頭換到可可粉罐");
            StandAt(BaristaLayout.CocoaCanister.x - 0.1f);
            yield return Carry(Left, mug.transform, canister.MouthPoint + Offset(-0.18f, 0.02f, 0.05f), Facing, 12);
            CocoaScoop scoop = _station.CocoaScoop;
            yield return GrabItem(Right, scoop);
            for (int n = 0; n < Milk.cocoaScoops; n++)
            {
                // 量匙伸進罐子（匙的碗在罐口下面 3 公分）：舀到一匙；移到杯子上方、翻過來
                yield return Carry(Right, scoop.transform, canister.MouthPoint + Vector3.up * 0.05f, Facing, 8);
                yield return Carry(Right, scoop.transform, canister.MouthPoint - Vector3.up * 0.03f, Facing, 6);
                Assert.IsTrue(scoop.Loaded, $"第 {n + 1} 匙：舀到了");
                Vector3 cupMouth = mug.transform.position + mug.transform.up * mug.Height;
                yield return Carry(Right, scoop.transform, cupMouth + Vector3.up * 0.05f, Facing, 8);
                yield return Carry(Right, scoop.transform, cupMouth + Vector3.up * 0.03f, Facing * Quaternion.Euler(0f, 0f, 150f), 6);
                Assert.IsFalse(scoop.Loaded, "翻過來：倒進杯子了");
            }
            yield return Carry(Right, scoop.transform, scoop.transform.position + Vector3.up * 0.08f, Facing, 6);
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0.1f, 0.1f, -0.1f), Facing, 4);
        }

        IEnumerator CupToHotWater(ItemSocket spot)
        {
            Assert.IsNotNull(spot, "拿著杯子：箭頭標著熱水出水管下面");
            StandAt(BarX(spot.transform.position));
            yield return Carry(Left, _cup.transform, spot.transform.position + Vector3.up * 0.06f, Facing, 14);
            yield return Carry(Left, _cup.transform, spot.transform.position + Vector3.up * 0.01f, Facing, 4);
            IntentResult? placed = Left.GripUp();
            Assert.IsTrue(placed.HasValue && placed.Value.Intent.Kind == IntentKind.Offer, $"放到出水管下面：{placed}");
            Assert.AreSame(_cup, spot.Occupant);
            yield return Move(Left, Left.transform.position + Offset(-0.15f, 0.1f, -0.15f), Facing, 4);
        }

        IEnumerator HotWater(HingeControl knob)
        {
            Assert.IsNotNull(knob, "箭頭標著熱水的旋鈕");
            yield return Move(Right, knob.transform.position, Facing, 10);
            Grip(Right, knob);
            yield return null;
            // 手腕轉 60 度（旋鈕跟著手轉），到 20 公克轉回去
            for (int i = 1; i <= 10; i++)
            {
                Right.transform.rotation = Facing * Quaternion.AngleAxis(6f * i, Vector3.back);
                yield return null;
            }
            for (int i = 0; i < 600 && _cup.Ingredients.HotWaterG < Milk.cocoaPasteWaterG - 2f; i++) yield return null;
            for (int i = 1; i <= 10; i++)
            {
                Right.transform.rotation = Facing * Quaternion.AngleAxis(60f - 6f * i, Vector3.back);
                yield return null;
            }
            for (int i = 0; i < 10 && knob.Value01 > 0.001f; i++) yield return null;
            Assert.AreEqual(0f, knob.Value01, 0.001f, $"轉回去：關了（現在 {knob.Angle:0.0} 度）");
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0.1f, 0.05f, -0.15f), Facing, 4);
        }

        IEnumerator StirPaste(Component target)
        {
            StirSpoon spoon = _station.StirSpoon;
            Assert.AreSame(spoon, target, "箭頭標著攪拌匙");
            StandAt(BaristaLayout.StirSpoonHome.x);
            // 握攪拌匙的柄（小盤上旁邊就是量匙：手伸到柄的中間）
            Vector3 handle = spoon.GetComponentInChildren<Collider>().bounds.center;
            yield return Move(Right, handle + Vector3.up * 0.02f, Right.transform.rotation, 10);
            Grip(Right, spoon);
            yield return null;
            Assert.AreSame(_cup, Guide.CurrentTarget, "拿著攪拌匙：箭頭換到杯子");
            StandAt(BarX(_cup.transform.position));
            Vector3 c = _cup.transform.position + Vector3.up * 0.03f;
            yield return Carry(Right, spoon.transform, c + Vector3.up * 0.08f, Facing, 14);
            for (int i = 0; i < 300 && Guide.CurrentStep?.id == "stir_paste"; i++)
            {
                float a = i * 0.45f;
                yield return Carry(Right, spoon.transform, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.02f, Facing, 1);
            }
            yield return Carry(Right, spoon.transform, c + Vector3.up * 0.12f, Facing, 6);
            Right.GripUp();
            yield return Move(Right, Right.transform.position + Offset(0.1f, 0.05f, -0.15f), Facing, 4);
        }

        // ---- 測試 ----

        IEnumerator FollowAndCheck(string recipeId, float standX, float fill, DrinkKind kind)
        {
            yield return LoadScene(standX);
            Cup served = null;
            _station.Served += (_, c) => served = c;
            yield return Follow(recipeId, fill);
            Assert.IsNotNull(served, "放到杯墊上了");
            StringAssert.Contains("這一杯做好了", Guide.Stand.RightText);
            Assert.IsNotNull(served.Result, served.Built?.ToString());
            Assert.AreEqual(kind, served.Result.Kind, served.Built?.ToString());
            Assert.That((int)served.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), served.Built?.ToString());
            Debug.Log($"[VR 照著筆記本・{recipeId}] {served.Built}；拿奶缸的左手震了 {Left.PulseCount} 次");
            VrTestUtil.AssertXrNotStarted("VR 照著筆記本做 " + recipeId);
        }

        [UnityTest]
        public IEnumerator FollowTheNotebook_Latte_WithTwoHands_IsGood()
        {
            yield return FollowAndCheck("latte", BaristaLayout.LevaCenterX, 0.93f, DrinkKind.Latte);
        }

        /// <summary>
        /// 第八批 barsfx：VR（假的 XR）照著筆記本做一杯拿鐵，吧台的聲音和桌面走同一條路（同一組事件）——一樣叫聲音服務播（遊戲的聲音服務，測試裡靜音）。
        /// 這一杯播了什麼記成 tools-barsfx/results/latte-vr.tsv。
        /// </summary>
        [UnityTest]
        public IEnumerator FollowTheNotebook_Latte_TheSameBarSoundsAsOnTheDesktop_AndLogged()
        {
            yield return LoadScene(BaristaLayout.LevaCenterX);
            AudioService audio = _root.Audio;
            Assert.IsNotNull(audio, "遊戲的聲音服務");
            BarAudio bar = BarAudio.Attach(_station, audio);
            bar.Transcript = new List<string>();
            Cup served = null;
            _station.Served += (_, c) => served = c;
            yield return Follow("latte", 0.93f);
            yield return null;
            Assert.IsNotNull(served, "放到杯墊上了");
            string all = string.Join("\n", bar.Transcript);
            foreach ((string id, string what) in new[]
            {
                (BarAudioSpec.E80sStart, "E80S 磨豆"), (Sounds.BarPfLock, "把手鎖上"), (Sounds.BarTampPress, "填壓"), (Sounds.BarStradaValve, "Strada 的閥"),
                (BarAudioSpec.StradaPack ? Sounds.BarPackStradaFlow : Sounds.BarStradaPumpA, "Strada 出液"), (BarAudioSpec.StradaRelease, "撥回"),
                (Sounds.BarFridgeOpen, "冰箱的門"), (Sounds.BarMilkBottle, "牛奶倒進奶缸"), (BarAudioSpec.SteamStretch, "進氣"), (BarAudioSpec.SteamRoll, "捲入"),
                (BarAudioSpec.SteamOff, "關汽"), (Sounds.BarMilkPour, "牛奶倒進杯子"), (Sounds.BarReadyBell, "出杯的鈴"),
            })
                Assert.Greater(audio.RequestCount(id), 0, $"VR：{what}：叫聲音服務播了 {id}（這一杯播的：{all}）");
            string text = "time\tstep\twhat\tid\tvolume\tpitch\n" + all + "\n";
            Debug.Log($"[吧台的聲音・VR 拿鐵] {bar.Transcript.Count} 筆");
            const string dir = "E:/Dev/hb/tools-barsfx/results";
            try
            {
                if (Directory.Exists(dir)) File.WriteAllText(Path.Combine(dir, "latte-vr.tsv"), text, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Debug.Log("聲音的紀錄沒有存到：" + e.Message);
            }
            VrTestUtil.AssertXrNotStarted("VR 拿鐵的聲音");
        }

        [UnityTest]
        public IEnumerator FollowTheNotebook_Cappuccino_WithTwoHands_IsGood()
        {
            yield return FollowAndCheck("cappuccino", BaristaLayout.LevaCenterX, 0.95f, DrinkKind.Cappuccino);
        }

        [UnityTest]
        public IEnumerator FollowTheNotebook_HotCocoa_WithTwoHands_IsGood()
        {
            yield return FollowAndCheck("hot_cocoa", BaristaLayout.LevaCenterX, 0.93f, DrinkKind.HotCocoa);
        }
    }
}
