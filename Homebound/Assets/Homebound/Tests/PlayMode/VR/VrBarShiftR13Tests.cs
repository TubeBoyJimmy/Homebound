using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 「一日店長」（E14）的 R13 檢查：她坐在吧台椅上，你用 VR 的手（假的 XR，照著手把動）把三杯放到出杯位置、再按收工的鈴——
    /// 這些動作都不算碰到她（個人空間的事件數、信任、戒心都不變），而且手離她的身體一直有一段距離。
    /// 最後故意把手伸進她的身體，確認這個場面裡偵測是開著的（不然「沒有事件」沒有意義）。
    /// 需要 StreamingAssets/Characters/Heroine.vrm。
    /// </summary>
    public class VrBarShiftR13Tests
    {
        const float Step = 1f / 30f;

        GameRoot _root;
        VrPlayerRig _rig;
        CharacterActor _heroine;

        VrHand Right => _rig.RightHand;
        VrHand Left => _rig.LeftHand;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            VrTestUtil.UseDefaultComfort();
            SaveSlot.PathOverride = System.IO.Path.Combine(Application.temporaryCachePath, "【自動測試】vr_barshift_" + System.Guid.NewGuid().ToString("N") + ".json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return VrTestUtil.LoadVrScene(new FakeXrSession());
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            _heroine = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsNotNull(_heroine, "VR 場景也有她");
            Assume.That(!_heroine.IsPlaceholder, "需要 StreamingAssets/Characters/Heroine.vrm（模型檔不進版本控制）");
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (_root != null)
                foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
                    if (_root.Router.HeldIn(side) != null) _root.Router.Submit(Intent.Release(side));
            if (SaveSlot.PathOverride != null && System.IO.File.Exists(SaveSlot.PathOverride)) System.IO.File.Delete(SaveSlot.PathOverride);
            SaveSlot.PathOverride = null;
            VrTestUtil.RestoreComfort();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        IEnumerator Move(VrHand hand, Vector3 position, int frames, System.Action eachFrame = null)
        {
            Vector3 from = hand.transform.position;
            for (int i = 1; i <= frames; i++)
            {
                hand.transform.SetPositionAndRotation(Vector3.Lerp(from, position, i / (float)frames), Quaternion.identity);
                yield return null;
                eachFrame?.Invoke();
            }
        }

        static IEnumerator Wait(float gameSeconds, System.Action eachFrame = null)
        {
            for (float t = 0f; t < gameSeconds; t += Step)
            {
                yield return null;
                eachFrame?.Invoke();
            }
        }

        (int trust, int wariness) TrustAndWariness()
        {
            RelationshipState her = _root.State.Relationships.Get(CharacterIds.Heroine);
            return (her.trust, her.wariness);
        }

        [UnityTest]
        public IEnumerator ServingThreeCups_AndRingingTheBell_WithVrHands_NeverCountsAsTouchingHer()
        {
            // 到咖啡廳、開店：你站進吧台，她坐到吧台椅上（和正式流程同一個開店的步驟）
            LocationDefinition cafe = _root.Content.FindLocation("cafe");
            Assert.IsNotNull(cafe, "內容清單裡沒有咖啡廳");
            Assert.IsTrue(_root.Locations.TryEnter(cafe, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 20f;
            yield return null;
            while (_root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual("cafe", _root.Location.Id);
            _heroine = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsNotNull(_heroine, "她在咖啡廳");
            CafeBar bar = CafeBar.Current;
            Assert.IsNotNull(bar);
            E14BarShift.OpenBar(_root);
            yield return null;
            Assert.AreSame(bar.HeroineSeat, _heroine.Body.Seat, "她坐在吧台椅上");
            Assert.IsTrue(CafeBar.InsideBar(_rig.Body.position), "你站在吧台裡面");

            VrTestUtil.TakeOverPoses(_rig);
            Time.captureDeltaTime = Step;
            ServingSpot spot = bar.Station.ServingSpots[0];
            Vector3 stand = _rig.Body.position;
            _rig.Camera.transform.position = new Vector3(stand.x, 1.6f, stand.z);
            Vector3 rest = new Vector3(stand.x, 1.1f, stand.z) + Vector3.left * 0.25f;
            Left.transform.SetPositionAndRotation(rest + Vector3.forward * 0.2f, Quaternion.identity);
            Right.transform.SetPositionAndRotation(rest + Vector3.back * 0.2f, Quaternion.identity);
            // 傳送之後有一小段不算的時間：等它過去，後面的動作才真的有在檢查
            yield return Wait(PersonalSpaceMonitor.GraceSeconds + 0.3f);

            int incidents = _root.PersonalSpace.IncidentCount;
            (int trust, int wariness) before = TrustAndWariness();
            var volume = new CharacterBodyVolume(_heroine.transform, _heroine.Body.Animator);
            float closest = float.MaxValue;
            void Measure()
            {
                volume.Refresh();
                closest = Mathf.Min(closest, volume.SurfaceDistance(Left.transform.position, out _), volume.SurfaceDistance(Right.transform.position, out _));
            }

            // 三杯：左手拿杯子、放到出杯位置（放之前在那裡停半秒）、手收回來
            Vector3 cupLocal = Left.AttachPoint.localPosition + new Vector3(0f, -0.03f, 0.07f);
            for (int i = 0; i < 3; i++)
            {
                Cup cup = bar.Station.Cups[0]; // 每次都用同一個杯子（兩個濃縮杯放得很近，手從旁邊伸過去會先對到第一個）
                cup.AddLiquid(36f, DrinkKind.Espresso);
                yield return Move(Left, cup.transform.position + new Vector3(0f, 0.03f, -0.08f), 10, Measure);
                IntentResult? grab = Left.GripDown();
                Assert.IsTrue(grab.HasValue && grab.Value.Accepted, $"第 {i + 1} 杯：拿得起來");
                yield return Move(Left, spot.Socket.transform.position + Vector3.up * 0.01f - cupLocal, 16, Measure);
                yield return Wait(0.5f, Measure);
                IntentResult? put = Left.GripUp();
                Assert.IsTrue(put.HasValue && put.Value.Intent.Kind == IntentKind.Offer && put.Value.Accepted, $"第 {i + 1} 杯：放到出杯位置");
                Assert.AreSame(cup, spot.Cup);
                yield return Move(Left, rest + Vector3.forward * 0.2f, 10, Measure);
                // 她喝完、空杯收回去（正式流程裡事件會做）
                cup.Empty();
                cup.ReturnHomeNow();
                yield return null;
            }

            // 右手按收工的鈴（手停在鈴上半秒）
            Transform bell = bar.Station.transform.Find(E14BarShift.BellName);
            Assert.IsNotNull(bell, "檯面上有收工的鈴");
            yield return Move(Right, bell.position + Vector3.up * 0.06f, 12, Measure);
            yield return Wait(0.5f, Measure);
            yield return Move(Right, rest + Vector3.back * 0.2f, 10, Measure);

            Assert.AreEqual(incidents, _root.PersonalSpace.IncidentCount, "端三杯、按鈴都不算碰到她（R13）");
            Assert.AreEqual(before, TrustAndWariness(), "信任和戒心都沒有變");
            Assert.Greater(closest, 0.20f, $"手離她的身體最近 {closest:F2} 公尺（碰到的門檻是 3 公分）");
            Debug.Log($"[R13・一日店長] 端三杯、按鈴：手離她的身體最近 {closest:F2} 公尺；個人空間的事件 {_root.PersonalSpace.IncidentCount - incidents} 次");

            // 對照：把手伸進她的身體，這個場面裡偵測是開著的
            Animator animator = _heroine.Body.Animator;
            Vector3 hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
            Transform chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
            Vector3 torso = (hips + chest.position) / 2f;
            yield return Move(Right, torso, 12);
            yield return Wait(0.6f);
            Assert.AreEqual(incidents + 1, _root.PersonalSpace.IncidentCount, "對照：手伸進她的身體會被算一次");
            VrTestUtil.AssertXrNotStarted("一日店長的 R13 檢查");
        }

        /// <summary>
        /// 吧台第二輪 B 段（設計 §2.10 的 R13）：VR 的手做三杯熱可可端給她——左手拿馬克杯放到出杯位置、右手拿奶缸在出杯位置上方傾斜把牛奶倒進去
        /// （奶缸比杯子大，倒的時候手比較靠近她：再量一次）。手離她的身體一直有一段距離，個人空間的事件、信任、戒心都不變。
        /// 杯子裡的可可糊是測試直接放的【自動測試】（舀、攪的手在 VrMilkTests）。需要 StreamingAssets/Characters/Heroine.vrm。
        /// </summary>
        [UnityTest]
        public IEnumerator ThreeHotCocoas_PouredAndServed_WithVrHands_NeverCountAsTouchingHer()
        {
            LocationDefinition cafe = _root.Content.FindLocation("cafe");
            Assert.IsNotNull(cafe, "內容清單裡沒有咖啡廳");
            Assert.IsTrue(_root.Locations.TryEnter(cafe, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 20f;
            yield return null;
            while (_root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            _heroine = CharacterActor.Find(CharacterIds.Heroine);
            CafeBar bar = CafeBar.Current;
            Assert.IsNotNull(bar);
            E14BarShift.OpenBar(_root);
            yield return null;
            Assert.AreSame(bar.HeroineSeat, _heroine.Body.Seat, "她坐在吧台椅上");

            VrTestUtil.TakeOverPoses(_rig);
            Time.captureDeltaTime = Step;
            ServingSpot spot = bar.Station.ServingSpots[0];
            Vector3 stand = _rig.Body.position;
            _rig.Camera.transform.position = new Vector3(stand.x, 1.6f, stand.z);
            Vector3 rest = new Vector3(stand.x, 1.1f, stand.z) + Vector3.left * 0.25f;
            Left.transform.SetPositionAndRotation(rest + Vector3.forward * 0.2f, Quaternion.identity);
            Right.transform.SetPositionAndRotation(rest + Vector3.back * 0.2f, Quaternion.identity);
            yield return Wait(PersonalSpaceMonitor.GraceSeconds + 0.3f);

            int incidents = _root.PersonalSpace.IncidentCount;
            (int trust, int wariness) before = TrustAndWariness();
            var volume = new CharacterBodyVolume(_heroine.transform, _heroine.Body.Animator);
            float closest = float.MaxValue;
            void Measure()
            {
                volume.Refresh();
                closest = Mathf.Min(closest, volume.SurfaceDistance(Left.transform.position, out _), volume.SurfaceDistance(Right.transform.position, out _));
            }

            MilkSettings milk = bar.Station.Milk;
            MilkPitcher pitcher = bar.Station.Pitcher;
            Cup mug = bar.Station.Cups[BaristaLayout.CupCount];
            Vector3 cupLocal = Left.AttachPoint.localPosition + new Vector3(0f, -0.04f, 0.075f);
            for (int i = 0; i < 3; i++)
            {
                // 奶缸裡一缸蒸好的牛奶【自動測試】
                if (!pitcher.HasMilk) pitcher.AddMilk(milk.hotCocoa.pitcherLineG, 62f);
                // 左手：拿起馬克杯（溫杯區上的空杯是倒扣的，拿起來才翻正、才放得進東西）
                yield return Move(Left, mug.transform.position + new Vector3(0f, 0.04f, -0.08f), 10, Measure);
                IntentResult? grab = Left.GripDown();
                Assert.IsTrue(grab.HasValue && grab.Value.Accepted, $"第 {i + 1} 杯：拿得起來");
                yield return null;
                Assert.IsFalse(mug.IsUpsideDown, $"第 {i + 1} 杯：拿在手上是正的");
                // 這一杯熱可可【自動測試】：可可糊和蒸好的牛奶直接放進杯子（舀、攪、打奶泡、倒的手在 VrMilkTests）。
                // 2026-12-10 第一次在有她的模型的主專案跑才發現原本的順序不合遊戲實際的行為：沒做完的杯子放到出杯的位置會被收走，
                // 不能「先放到出杯的位置、再在那裡倒牛奶」。所以改成做完才端出去；奶缸在出杯位置上方傾斜的那個動作照樣做、照樣量（見下面）。
                mug.AddCocoa(milk.CocoaRecipeG);
                mug.AddHotWater(milk.cocoaPasteWaterG);
                mug.Stir(milk.cocoaStirTurns + 1f);
                mug.AddMilk(new MilkPour(200f, 25f, 62f, 0.9f, 0.9f, 0f, true));
                Assert.IsNotNull(mug.Result, $"第 {i + 1} 杯：算得出結果（{mug.Built}）");
                Assert.AreEqual(DrinkKind.HotCocoa, mug.Result.Kind, $"第 {i + 1} 杯是熱可可：{mug.Built}");
                // 左手：做好的熱可可放到出杯位置（她面前）
                yield return Move(Left, spot.Socket.transform.position + Vector3.up * 0.01f - cupLocal, 16, Measure);
                IntentResult? put = Left.GripUp();
                Assert.IsTrue(put.HasValue && put.Value.Intent.Kind == IntentKind.Offer && put.Value.Accepted, $"第 {i + 1} 杯：放到出杯位置");
                yield return Move(Left, rest + Vector3.forward * 0.2f, 10, Measure);
                // 右手：拿奶缸到出杯位置上方、傾斜（像在她面前把牛奶倒進杯子的那個姿勢；奶缸比杯子大，手比較靠近她：這是要量的）
                yield return Move(Right, pitcher.transform.position + new Vector3(0f, 0.05f, 0f), 10, Measure);
                IntentResult? take = Right.GripDown();
                Assert.IsTrue(take.HasValue && take.Value.Accepted, $"第 {i + 1} 杯：拿起奶缸");
                yield return null;
                // 奶缸在手上的相對位置、方向照實際量（和 VrMilkTests 的 Carry 同一個做法）
                Vector3 heldLocal = Quaternion.Inverse(Right.transform.rotation) * (pitcher.transform.position - Right.transform.position);
                Quaternion heldRotation = Quaternion.Inverse(Right.transform.rotation) * pitcher.transform.rotation;
                Vector3 mouth = spot.Socket.transform.position + Vector3.up * mug.Height;
                Quaternion tilt = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(75f, 0f, 0f);
                Quaternion pourHand = tilt * Quaternion.Inverse(heldRotation);
                Vector3 spout = new Vector3(0f, BaristaLayout.PitcherHeight, BaristaLayout.PitcherRadius + 0.012f);
                Vector3 origin = mouth + Vector3.up * 0.04f - tilt * spout;
                for (int f = 0; f < 90; f++)
                {
                    Right.transform.SetPositionAndRotation(origin - pourHand * heldLocal, pourHand);
                    yield return null;
                    Measure();
                }
                Right.GripUp();
                yield return Move(Right, rest + Vector3.back * 0.2f, 12, Measure);
                yield return Wait(0.5f, Measure);
                // 她喝完、空杯收回去（正式流程裡事件會做）
                mug.Empty();
                mug.ReturnHomeNow();
                yield return null;
            }

            Assert.AreEqual(incidents, _root.PersonalSpace.IncidentCount, "端三杯熱可可、在出杯位置上方倒牛奶都不算碰到她（R13）");
            Assert.AreEqual(before, TrustAndWariness(), "信任和戒心都沒有變");
            Assert.Greater(closest, 0.15f, $"手離她的身體最近 {closest:F2} 公尺");
            Debug.Log($"[R13・一日店長・熱可可] 三杯、奶缸在出杯位置上方倒：手離她的身體最近 {closest:F2} 公尺；個人空間的事件 {_root.PersonalSpace.IncidentCount - incidents} 次");
            VrTestUtil.AssertXrNotStarted("一日店長的 R13 檢查（熱可可）");
        }
    }
}
