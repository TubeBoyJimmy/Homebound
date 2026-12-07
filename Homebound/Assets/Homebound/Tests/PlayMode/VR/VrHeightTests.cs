using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// VR 的視線高度校正（2026-12-06 你戴頭盔試玩：「玩家高度又變成過低，有點像抬頭看女主」）：
    /// 坐著玩時校正成站著的眼睛高度（1.5 m），遊戲裡坐下時降到坐著的高度（1.15 m）；站著玩校正、改回實際高度；
    /// 手跟著頭一起移；假的頭盔（測試）不會自動校正。都用假的 XR，不會開 SteamVR。
    /// </summary>
    public class VrHeightTests
    {
        FakeXrSession _session;
        GameRoot _root;
        VrPlayerRig _rig;

        Transform Head => _rig.Camera.transform;
        /// <summary>鏡頭離玩家地板的高度（公尺）。</summary>
        float EyeHeight => Head.position.y - _rig.transform.position.y;

        [UnitySetUp]
        public IEnumerator LoadVrScene()
        {
            VrTestUtil.UseDefaultComfort();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(_session);
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            VrTestUtil.TakeOverPoses(_rig);
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            VrTestUtil.RestoreComfort();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        [Test]
        public void AutoCalibrationRule_OnlyWhenTheHeadIsLow()
        {
            Assert.IsTrue(VrPlayerRig.ShouldAutoCalibrate(1.1f), "頭 1.1 m：坐著玩");
            Assert.IsTrue(VrPlayerRig.ShouldAutoCalibrate(1.29f));
            Assert.IsFalse(VrPlayerRig.ShouldAutoCalibrate(VrPlayerRig.AutoCalibrateBelow), "1.3 m 以上：照實際高度");
            Assert.IsFalse(VrPlayerRig.ShouldAutoCalibrate(1.65f), "站著：照實際高度");
            Assert.AreEqual(FirstPersonController.StandingEyeHeight - FirstPersonController.SeatedEyeHeight, VrPlayerRig.SeatedDrop, 1e-6f);
        }

        /// <summary>坐著玩（頭 1.1 m）：校正後視線 1.5 m；遊戲裡坐下 1.15 m、站起來 1.5 m；手跟著頭一起移。</summary>
        [UnityTest]
        public IEnumerator SeatedPlay_StandingEyeHeight_DropsWhenSittingInGame_AndHandsFollow()
        {
            Head.localPosition = new Vector3(0f, 1.1f, 0f);
            yield return null;
            Assert.IsFalse(_rig.HeightCalibrated, "假的頭盔不會自動校正");
            Assert.AreEqual(1.1f, EyeHeight, 0.01f, "還沒校正：頭盔的實際高度");
            float handBefore = _rig.RightHand.transform.position.y;

            _rig.CalibrateEyeHeight();
            yield return null;
            Assert.IsTrue(_rig.HeightCalibrated);
            Assert.IsTrue(_rig.SeatedPlay, "頭比較低：當作坐著玩");
            Assert.AreEqual(FirstPersonController.StandingEyeHeight, EyeHeight, 0.01f, "視線在站著的眼睛高度");
            Assert.AreEqual(handBefore + 0.4f, _rig.RightHand.transform.position.y, 0.01f, "手跟著頭一起抬高");

            SeatSpot seat = Object.FindObjectsByType<SeatSpot>().First(s => s.CanSit(out _));
            Assert.IsTrue(_root.Router.Submit(Intent.Sit(seat)).Accepted, "坐下");
            yield return null;
            Assert.AreEqual(FirstPersonController.SeatedEyeHeight, EyeHeight, 0.01f, "坐著玩：遊戲裡坐下時視線降到坐著的高度");

            Assert.IsTrue(_root.Router.Submit(Intent.Stand()).Accepted, "站起來");
            yield return null;
            Assert.AreEqual(FirstPersonController.StandingEyeHeight, EyeHeight, 0.01f, "站起來恢復");
            VrTestUtil.AssertXrNotStarted("視線高度");
        }

        /// <summary>站著玩（頭 1.72 m）：校正成 1.5 m，遊戲裡坐下不自動降（自己會坐下）；改回實際高度。</summary>
        [UnityTest]
        public IEnumerator StandingPlay_Calibrates_NoAutoDrop_ThenBackToRealHeight()
        {
            Head.localPosition = new Vector3(0f, 1.72f, 0f);
            yield return null;
            _rig.CalibrateEyeHeight();
            yield return null;
            Assert.IsFalse(_rig.SeatedPlay, "頭在站著的高度：站著玩");
            Assert.AreEqual(FirstPersonController.StandingEyeHeight, EyeHeight, 0.01f);

            SeatSpot seat = Object.FindObjectsByType<SeatSpot>().First(s => s.CanSit(out _));
            Assert.IsTrue(_root.Router.Submit(Intent.Sit(seat)).Accepted);
            yield return null;
            Assert.AreEqual(FirstPersonController.StandingEyeHeight, EyeHeight, 0.01f, "站著玩：遊戲裡坐下時不自動降（玩家自己坐下）");
            Assert.IsTrue(_root.Router.Submit(Intent.Stand()).Accepted);
            yield return null;

            _rig.UseRealHeight();
            yield return null;
            Assert.IsFalse(_rig.HeightCalibrated);
            Assert.AreEqual(0f, _rig.AppliedHeightOffset, 1e-5f);
            Assert.AreEqual(1.72f, EyeHeight, 0.01f, "改回頭盔的實際高度");
        }

        /// <summary>假的頭盔（測試、模擬器）：頭再低、等再久都不會自動校正（自動校正只給真的頭盔）。</summary>
        [UnityTest]
        public IEnumerator FakeSession_NeverAutoCalibrates()
        {
            Head.localPosition = new Vector3(0f, 1.0f, 0f);
            float end = Time.realtimeSinceStartup + VrPlayerRig.AutoCalibrateAfterSeconds + 0.5f;
            while (Time.realtimeSinceStartup < end) yield return null;
            Assert.IsFalse(_rig.HeightCalibrated);
            Assert.AreEqual(0f, _rig.AppliedHeightOffset, 1e-5f);
        }

        /// <summary>VR 選單：「視線高度」那一行校正；「改回頭盔的實際高度」那一行只有校正過才能按，按了恢復。</summary>
        [UnityTest]
        public IEnumerator MenuRows_CalibrateAndBackToReal()
        {
            Head.localPosition = new Vector3(0f, 1.1f, 0f);
            yield return null;
            _rig.ToggleMenu();
            yield return null;
            yield return PressRow(VrMenu.EyeHeight);
            Assert.IsTrue(_rig.HeightCalibrated, "按了視線高度：校正好了。" + _rig.Menu.LastMessage);
            Assert.AreEqual(FirstPersonController.StandingEyeHeight, EyeHeight, 0.01f);

            yield return PressRow(VrMenu.EyeHeightReal);
            Assert.IsFalse(_rig.HeightCalibrated, "按了改回實際高度：" + _rig.Menu.LastMessage);
            Assert.AreEqual(1.1f, EyeHeight, 0.01f);
            VrTestUtil.AssertXrNotStarted("視線高度的選單");
        }

        IEnumerator PressRow(string id)
        {
            Vector3 row = _rig.Menu.ItemCenter(id);
            VrTestUtil.PointHand(_rig.RightHand, row + (Head.position - row).normalized * 0.4f, row);
            yield return null;
            _rig.RightHand.TriggerDown();
            yield return null;
        }
    }
}
