using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using Homebound.Runtime;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// VR 的 PlaceAt（§2.10）：只轉水平方向、只平移水平方向，頭盔的水平位置落在目標、看向目標的方向；
    /// 頭盔離地的高度、低頭和歪頭的角度都不變。
    /// </summary>
    public class VrPlacementTests
    {
        GameObject _origin;
        Transform _head;

        [SetUp]
        public void CreateRig()
        {
            _origin = new GameObject("【自動測試】XR Origin");
            _head = new GameObject("頭盔").transform;
            _head.SetParent(_origin.transform, false);
        }

        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(_origin);
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        static readonly object[] Cases =
        {
            // XR Origin 的位置、水平角度；頭盔在 XR Origin 裡的位置、旋轉（低頭、轉頭、歪頭）；目標位置、面向
            new object[] { new Vector3(0f, 0f, 0f), 0f, new Vector3(0f, 1.6f, 0f), new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 2f), 0f },
            new object[] { new Vector3(2f, 0f, -1f), 50f, new Vector3(0.4f, 1.7f, -0.3f), new Vector3(20f, -35f, 10f), new Vector3(-3f, 0f, 4f), 90f },
            new object[] { new Vector3(-5f, 0f, 3f), -120f, new Vector3(-0.6f, 1.45f, 0.8f), new Vector3(-30f, 170f, -8f), new Vector3(0.5f, 0f, -7f), -135f },
            new object[] { new Vector3(1f, 0f, 1f), 180f, new Vector3(0.2f, 1.2f, 0.2f), new Vector3(5f, 90f, 25f), new Vector3(10f, 0f, 10f), 180f },
        };

        [TestCaseSource(nameof(Cases))]
        public void PlaceAt_HeadLandsOnTheTarget_FacingIt_WithoutChangingHeightOrTilt(Vector3 originPosition, float originYaw,
            Vector3 headLocal, Vector3 headEuler, Vector3 target, float facingYaw)
        {
            _origin.transform.SetPositionAndRotation(originPosition, Quaternion.Euler(0f, originYaw, 0f));
            _head.localPosition = headLocal;
            _head.localRotation = Quaternion.Euler(headEuler);
            float heightBefore = _head.position.y - originPosition.y;
            Quaternion tiltBefore = Quaternion.Inverse(Quaternion.Euler(0f, VrPlacement.Yaw(_head.rotation), 0f)) * _head.rotation;

            Quaternion facing = Quaternion.Euler(0f, facingYaw, 0f);
            Pose pose = VrPlacement.OriginFor(new Pose(_origin.transform.position, _origin.transform.rotation), new Pose(_head.position, _head.rotation), target, facing);
            _origin.transform.SetPositionAndRotation(pose.position, pose.rotation);

            Assert.AreEqual(target.x, _head.position.x, 1e-4f, "頭盔的水平位置應該在目標（x）");
            Assert.AreEqual(target.z, _head.position.z, 1e-4f, "頭盔的水平位置應該在目標（z）");
            Assert.AreEqual(0f, Mathf.DeltaAngle(VrPlacement.Yaw(_head.rotation), facingYaw), 1e-3f, "頭盔應該看向目標的方向");
            Assert.AreEqual(heightBefore, _head.position.y - target.y, 1e-4f, "頭盔離地的高度不變");
            Assert.AreEqual(1f, Vector3.Dot(_origin.transform.up, Vector3.up), 1e-5f, "XR Origin 不能傾斜");
            Quaternion tiltAfter = Quaternion.Inverse(Quaternion.Euler(0f, VrPlacement.Yaw(_head.rotation), 0f)) * _head.rotation;
            Assert.Less(Quaternion.Angle(tiltBefore, tiltAfter), 0.01f, "低頭、歪頭的角度不變");
        }

        [Test]
        public void PlaceAt_OnlyMovesHorizontally_EvenIfTheTargetIsGiven()
        {
            _origin.transform.position = new Vector3(0f, 0f, 0f);
            _head.localPosition = new Vector3(0.3f, 1.65f, 0.1f);
            Pose pose = VrPlacement.OriginFor(new Pose(Vector3.zero, Quaternion.identity), new Pose(_head.position, _head.rotation), new Vector3(2f, 0f, 2f), Quaternion.identity);
            Assert.AreEqual(0f, pose.position.y, 1e-6f, "地板高度不變");
            Assert.AreEqual(Quaternion.identity, pose.rotation, "看向原本的方向時不轉");
        }

        [Test]
        public void Yaw_LookingStraightDownOrUp_StillKnowsWhichWayYouFace()
        {
            Assert.AreEqual(30f, VrPlacement.Yaw(Quaternion.Euler(90f, 30f, 0f)), 1e-3f, "低頭看地上時，用頭頂的方向");
            Assert.AreEqual(30f, VrPlacement.Yaw(Quaternion.Euler(-90f, 30f, 0f)), 1e-3f, "抬頭看天花板時，用頭頂的反方向");
            Assert.AreEqual(-45f, VrPlacement.Yaw(Quaternion.Euler(10f, -45f, 15f)), 1e-3f);
        }

        [Test]
        public void StandUp_MovesTheHeadWithoutTurning()
        {
            _origin.transform.SetPositionAndRotation(new Vector3(1f, 0f, 1f), Quaternion.Euler(0f, 37f, 0f));
            _head.localPosition = new Vector3(0.2f, 1.2f, -0.1f);
            _head.localRotation = Quaternion.Euler(0f, 20f, 0f);
            float yawBefore = VrPlacement.Yaw(_head.rotation);
            Vector3 target = new Vector3(-0.5f, 0f, 2.5f);
            Pose pose = VrPlacement.OriginForPositionOnly(new Pose(_origin.transform.position, _origin.transform.rotation), new Pose(_head.position, _head.rotation), target);
            _origin.transform.SetPositionAndRotation(pose.position, pose.rotation);
            Assert.Less(VrTestUtil.Flat(_head.position, target), 1e-4f);
            Assert.AreEqual(yawBefore, VrPlacement.Yaw(_head.rotation), 1e-3f, "站起來不改面向");
            Assert.AreEqual(1.2f, _head.position.y, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Rig_PlaceAt_UsesTheRealHeadPose()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return VrTestUtil.LoadVrScene(new FakeXrSession());
            var rig = (VrPlayerRig)VrTestUtil.Root().Rig;
            VrTestUtil.TakeOverPoses(rig);
            rig.Camera.transform.localPosition = new Vector3(0.35f, 1.62f, -0.25f);
            rig.Camera.transform.localRotation = Quaternion.Euler(15f, 70f, -5f);

            Vector3 target = new Vector3(0.3f, 0f, 2.0f);
            rig.PlaceAt(target, Quaternion.Euler(0f, 180f, 0f));
            Assert.Less(VrTestUtil.Flat(rig.Camera.transform.position, target), 1e-3f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(VrPlacement.Yaw(rig.Camera.transform.rotation), 180f), 0.01f);
            Assert.AreEqual(1.62f, rig.Camera.transform.position.y, 1e-3f, "高度來自頭盔，不是固定的眼睛高度");
            yield return null;
            Assert.Less(VrTestUtil.Flat(rig.Body.position, target), 1e-3f, "Body 跟著頭盔");
            Assert.AreEqual(180f, Mathf.Abs(Mathf.DeltaAngle(0f, rig.Body.eulerAngles.y)), 0.01f);
        }

        /// <summary>
        /// 開機時頭盔可能還沒有追蹤（GameRoot 在 Start 就呼叫 PlaceAt）：第一次追蹤到時要再放一次，
        /// 不然玩家站在房間別處時，會從出生點偏開、面向也不對。用 XRI 的模擬頭盔（XRSimulatedHMD）測。
        /// </summary>
        [UnityTest]
        public IEnumerator Rig_WhenTheHeadsetStartsTrackingLater_PlacesItOnTheSpawnAgain()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return VrTestUtil.LoadVrScene(new FakeXrSession());
            GameRoot root = VrTestUtil.Root();
            var rig = (VrPlayerRig)root.Rig;
            Assert.IsFalse(rig.HeadTracked, "還沒有頭盔");
            LocationSpawnPoint start = root.Location.FindSpawnOrDefault(LocationRoot.DefaultSpawnId);

            var hmd = InputSystem.AddDevice<XRSimulatedHMD>();
            try
            {
                Quaternion headRotation = Quaternion.Euler(5f, 40f, 0f);
                var state = new XRSimulatedHMDState
                {
                    centerEyePosition = new Vector3(0.3f, 1.6f, -0.2f),
                    centerEyeRotation = headRotation,
                    devicePosition = new Vector3(0.3f, 1.6f, -0.2f),
                    deviceRotation = headRotation,
                    isTracked = true,
                    trackingState = (int)(UnityEngine.XR.InputTrackingState.Position | UnityEngine.XR.InputTrackingState.Rotation),
                };
                InputSystem.QueueStateEvent(hmd, state); // 下一次輸入更新時處理（和真的頭盔一樣）
                float deadline = Time.realtimeSinceStartup + 3f;
                while ((!rig.HeadTracked || rig.Camera.transform.localPosition.y < 1f) && Time.realtimeSinceStartup < deadline) yield return null;
                yield return null;
                Assert.IsTrue(rig.HeadTracked, "模擬頭盔應該被當成有追蹤");
                Assert.AreEqual(1.6f, rig.Camera.transform.localPosition.y, 1e-3f, "鏡頭應該跟著模擬頭盔");
                Transform head = rig.Camera.transform;
                Assert.Less(VrTestUtil.Flat(head.position, start.Position), 0.01f, "第一次追蹤到時，頭盔應該被放回出生點");
                Assert.AreEqual(0f, Mathf.DeltaAngle(VrPlacement.Yaw(head.rotation), VrPlacement.Yaw(start.Facing)), 0.1f, "也要看向出生點的方向");
            }
            finally
            {
                InputSystem.RemoveDevice(hmd);
            }
        }
    }
}
