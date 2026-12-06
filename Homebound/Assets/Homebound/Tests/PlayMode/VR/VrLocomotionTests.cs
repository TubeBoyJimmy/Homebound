using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// VR 的移動（§2.10）：左搖桿短距離平移、右搖桿每次轉 30 度；移動和桌面一樣限制在目前地點的可走範圍裡，
    /// 也走不進別人的走路範圍（R13）。限制的是「頭」的位置。
    /// </summary>
    public class VrLocomotionTests
    {
        GameRoot _root;
        VrPlayerRig _rig;

        Transform Head => _rig.Camera.transform;

        [UnitySetUp]
        public IEnumerator LoadVrScene()
        {
            VrTestUtil.UseDefaultComfort();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return VrTestUtil.LoadVrScene(new FakeXrSession());
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            VrTestUtil.TakeOverPoses(_rig);
            Head.localPosition = new Vector3(0f, 1.6f, 0f);
            Head.localRotation = Quaternion.identity;
            _rig.PlaceAt(_root.Location.FindSpawnOrDefault(LocationRoot.DefaultSpawnId).Position, Quaternion.Euler(0f, 0f, 0f));
            yield return null;
        }

        [TearDown]
        public void Restore()
        {
            VrTestUtil.RestoreComfort();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        static Vector3 Floor(Vector3 p) => new Vector3(p.x, 0f, p.z);

        [Test]
        public void ResolveHeadMove_IsTheSameRuleAsTheDesktop_AndStopsAtTheCarWall()
        {
            Vector3 head = Head.position;
            Vector3 delta = new Vector3(3f, 0f, 0f);
            Vector3 move = VrLocomotion.ResolveHeadMove(head, delta);
            Vector3 after = Floor(head) + move;
            Assert.IsTrue(LocationRoot.CurrentWalkable.Contains(after, 1e-3f), "移動後的頭應該在可走範圍內");
            Assert.Less(move.x, 3f - 0.5f, "應該被車廂的牆擋下");
            Assert.Greater(move.x, 0.1f, "到牆之前可以走");
            Assert.AreEqual(0f, move.y, "不改高度");
            Vector3 desktop = FirstPersonController.ResolveMove(Floor(head), delta);
            Assert.Less(Vector3.Distance(after, desktop), 1e-4f, "和桌面用同一套規則");
        }

        [UnityTest]
        public IEnumerator ResolveHeadMove_DoesNotWalkIntoSomeonesRange()
        {
            Vector3 head = Floor(Head.position);
            CharacterPresence someone = VrTestUtil.CreateTestCharacter(head + new Vector3(0f, 0f, 1.0f), null);
            yield return null;
            Vector3 move = VrLocomotion.ResolveHeadMove(Head.position, new Vector3(0f, 0f, 1.0f));
            Assert.GreaterOrEqual(someone.HorizontalDistanceTo(head + move), someone.KeepOutRadius - 1e-3f, "走不進別人的走路範圍（R13）");
            Object.Destroy(someone.gameObject);
        }

        [Test]
        public void ResolveHeadMove_WhenThePlayerHasWalkedOutsideInTheirRoom_DoesNotYankThemBack()
        {
            Vector3 outside = new Vector3(TrainCarSpec.HalfWidth + 0.5f, 1.6f, Head.position.z);
            Assert.IsFalse(LocationRoot.CurrentWalkable.Contains(Floor(outside)), "測試前提：頭在可走範圍外");
            Vector3 move = VrLocomotion.ResolveHeadMove(outside, new Vector3(0f, 0f, 0.1f));
            Assert.LessOrEqual(move.magnitude, 0.1f + 1e-4f, "只限制這一步，不會一下子把人拉回範圍內（畫面不能突然跳）");
        }

        [UnityTest]
        public IEnumerator LeftStick_MovesTheRig_NeverPastTheWall_WithTheVignetteWhileMoving()
        {
            Vector3 start = Floor(Head.position);
            // 朝世界的 +X（車廂側牆）推搖桿：搖桿方向是相對於頭的朝向
            float yaw = VrPlacement.Yaw(Head.rotation) * Mathf.Deg2Rad;
            XRInputValueReader<Vector2> stick = _rig.MoveProvider.leftHandMoveInput;
            stick.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            stick.manualValue = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw));

            float vignetteWhileMoving = 1f;
            float t0 = Time.time;
            while (Time.time - t0 < 2.5f)
            {
                yield return null;
                Assert.IsTrue(LocationRoot.CurrentWalkable.Contains(Floor(Head.position), 2e-3f), "頭永遠在可走範圍內");
                if (Time.time - t0 > 0.6f && _rig.Vignette != null) vignetteWhileMoving = Mathf.Min(vignetteWhileMoving, _rig.Vignette.currentParameters.apertureSize);
            }
            float moved = VrTestUtil.Flat(Head.position, start);
            Assert.Greater(moved, 0.3f, "推搖桿應該會移動");
            Assert.Less(Head.position.x, TrainCarSpec.HalfWidth, "不能穿過車廂的牆");
            Assert.IsNotNull(_rig.Vignette);
            Assert.Less(vignetteWhileMoving, 0.95f, "移動時畫面邊緣要變暗");
            Assert.AreEqual(1.6f, Head.position.y, 1e-3f, "移動不改高度");

            stick.manualValue = Vector2.zero;
            t0 = Time.time;
            while (Time.time - t0 < 0.8f) yield return null;
            Assert.Greater(_rig.Vignette.currentParameters.apertureSize, 0.99f, "停下來之後暗角收掉");
        }

        [UnityTest]
        public IEnumerator LeftStick_WhileSeated_DoesNotMove()
        {
            SeatSpot seat = Object.FindObjectsByType<SeatSpot>()[0];
            foreach (SeatSpot s in Object.FindObjectsByType<SeatSpot>())
                if (s.CanSit(out _)) { seat = s; break; }
            Assert.IsTrue(_root.Router.Submit(Intent.Sit(seat)).Accepted);
            yield return null;
            Vector3 seated = Head.position;
            XRInputValueReader<Vector2> stick = _rig.MoveProvider.leftHandMoveInput;
            stick.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            stick.manualValue = new Vector2(0f, 1f);
            float t0 = Time.time;
            while (Time.time - t0 < 0.5f) yield return null;
            Assert.Less(VrTestUtil.Flat(Head.position, seated), 1e-4f, "坐著不能用搖桿走，要先站起來");
            stick.manualValue = Vector2.zero;
        }

        [UnityTest]
        public IEnumerator RightStick_SnapTurnsThirtyDegrees_AroundTheHead()
        {
            Vector3 before = Head.position;
            float yawBefore = VrPlacement.Yaw(Head.rotation);
            XRInputValueReader<Vector2> stick = _rig.TurnProvider.rightHandTurnInput;
            stick.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
            stick.manualValue = new Vector2(1f, 0f);
            float t0 = Time.time;
            while (Mathf.Abs(Mathf.DeltaAngle(yawBefore, VrPlacement.Yaw(Head.rotation))) < 1f && Time.time - t0 < 1f) yield return null;
            stick.manualValue = Vector2.zero;
            yield return null;
            Assert.AreEqual(30f, Mathf.DeltaAngle(yawBefore, VrPlacement.Yaw(Head.rotation)), 0.5f, "右搖桿往右推一次轉 30 度");
            Assert.Less(VrTestUtil.Flat(Head.position, before), 1e-3f, "以頭為中心轉，位置不變");
            Assert.AreEqual(before.y, Head.position.y, 1e-4f);
        }
    }
}
