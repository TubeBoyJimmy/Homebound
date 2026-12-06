using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 手跟著手把動：這裡的 Tracked Pose Driver 真的在跑（其他 VR 測試都先停用它，自己擺手的位置）。
    /// 2026-12-06 試玩：拿下頭盔按快捷鍵、再戴回去，兩隻手停在原地，按鍵照樣能用。用 XRI 的模擬手把、模擬頭盔重演：
    /// 照常跟著動；按 F8（換地點）、F9（通勤的下一步）之後還跟著動；手把被重設、停用再啟用之後還跟著動；
    /// Editor 的焦點變化取消所有動作之後（真正的原因），手和頭幾幀內恢復，不救的對照組會停住；位置凍結的診斷。
    /// 都用假的 XR，不會開 SteamVR。
    /// </summary>
    public class VrPoseTrackingTests
    {
        FakeXrSession _session;
        GameRoot _root;
        VrPlayerRig _rig;
        XRSimulatedController _left;
        XRSimulatedController _right;
        readonly List<string> _stuckWarnings = new List<string>();

        VrHand Left => _rig.LeftHand;
        VrHand Right => _rig.RightHand;

        [UnitySetUp]
        public IEnumerator LoadVrScene()
        {
            VrTestUtil.UseDefaultComfort();
            // 不碰使用者真的存檔（F9 會開始通勤、存檔）
            SaveSlot.PathOverride = System.IO.Path.Combine(Application.temporaryCachePath, "【自動測試】vr_pose_" + System.Guid.NewGuid().ToString("N") + ".json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _stuckWarnings.Clear();
            _session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(_session);
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            _left = VrTestUtil.AddController(HandSide.Left);
            _right = VrTestUtil.AddController(HandSide.Right);
            Application.logMessageReceived += OnLog;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            if (_left != null && _left.added) InputSystem.RemoveDevice(_left);
            if (_right != null && _right.added) InputSystem.RemoveDevice(_right);
            _left = null;
            _right = null;
            if (SaveSlot.PathOverride != null && System.IO.File.Exists(SaveSlot.PathOverride)) System.IO.File.Delete(SaveSlot.PathOverride);
            SaveSlot.PathOverride = null;
            VrTestUtil.RestoreComfort();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        void OnLog(string message, string stackTrace, LogType type)
        {
            if (message.Contains("沒有跟上")) _stuckWarnings.Add(message);
        }

        /// <summary>兩支手把各回報一個位置，等兩幀（Input System 處理、姿勢元件套用）。</summary>
        IEnumerator MoveTo(Vector3 left, Vector3 right)
        {
            VrTestUtil.SendPose(_left, left);
            VrTestUtil.SendPose(_right, right);
            yield return null;
            yield return null;
        }

        static void AssertAt(VrHand hand, Vector3 expected, string when)
        {
            Assert.That(Vector3.Distance(hand.transform.localPosition, expected), Is.LessThan(1e-3f),
                $"{when}：{(hand.Side == HandSide.Left ? "左手" : "右手")}應該在 {expected}，實際在 {hand.transform.localPosition}");
        }

        IEnumerator MoveAndCheck(Vector3 left, Vector3 right, string when)
        {
            yield return MoveTo(left, right);
            AssertAt(Left, left, when);
            AssertAt(Right, right, when);
        }

        /// <summary>等換地點（淡出、換場景、淡入）做完。</summary>
        IEnumerator WaitForLocation(string what)
        {
            yield return null;
            float until = Time.realtimeSinceStartup + 15f;
            while (_root.Locations.IsTransitioning && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(_root.Locations.IsTransitioning, $"{what}：換地點 15 秒內沒有做完");
            yield return null;
        }

        static Vector3 L(float x, float z) => new Vector3(-0.2f + x, 1.1f, 0.3f + z);
        static Vector3 R(float x, float z) => new Vector3(0.2f + x, 1.1f, 0.3f + z);

        /// <summary>照常使用：手跟著手把；F8 換地點、F9 開始通勤（選班次的對話框）、再 F9（選第一班、換到月台）之後都還跟著。</summary>
        [UnityTest]
        public IEnumerator HandsFollowTheControllers_ThroughF8AndF9()
        {
            yield return MoveAndCheck(L(0f, 0f), R(0f, 0f), "一開始");
            yield return MoveAndCheck(L(0.1f, 0.05f), R(-0.05f, 0.1f), "移動之後");

            // F8：換到下一個地點（和除錯面板一樣的呼叫）
            Assert.IsTrue(_root.Locations.TryEnter(_root.Locations.Next(), LocationRoot.DefaultSpawnId, out string whyNot), "F8 換地點：" + whyNot);
            yield return WaitForLocation("F8");
            yield return MoveAndCheck(L(0.2f, -0.05f), R(0.1f, 0.2f), "F8 換地點之後");

            // F9：開始通勤的一天（出現選班次的對話框）
            _root.Commute.SkipPhase();
            yield return null;
            yield return null;
            Assert.AreEqual(CommutePhase.ChooseDeparture, _root.Commute.Phase);
            yield return MoveAndCheck(L(-0.1f, 0.1f), R(0.15f, -0.1f), "F9 之後（選班次的對話框開著）");

            // 再 F9：選第一班車，換到出發的月台
            _root.Commute.SkipPhase();
            yield return WaitForLocation("F9 選班次");
            Assert.AreEqual(CommutePhase.OriginPlatform, _root.Commute.Phase);
            yield return MoveAndCheck(L(0.05f, 0.25f), R(-0.1f, 0.05f), "F9 換到月台之後");

            Assert.IsEmpty(_stuckWarnings, "照常使用時，不應該出現「手沒有跟上」");
            AssertNoDriverRestarts("F8、F9 之後");
            VrTestUtil.AssertXrNotStarted("F8、F9 之後");
        }

        /// <summary>
        /// 平常（姿勢元件沒有被取消）不應該重新啟動它：不然在頭盔上會每秒重新啟動一次、記一行。
        /// 例外：測試跑的時候有人點了 Game 視窗或切換視窗，Editor 的焦點變化會真的取消動作，這裡就會多出重新啟動——
        /// 那就是這個機制第一次在真的 Editor 裡被看到，請記下來。
        /// </summary>
        void AssertNoDriverRestarts(string when)
        {
            const string hint = "（如果測試跑的時候有人點了 Game 視窗或切換視窗，焦點變化會真的取消動作，也會這樣：請記下來）";
            Assert.AreEqual(0, Left.DriverRestarts, $"{when}：左手的姿勢元件不應該被重新啟動{hint}");
            Assert.AreEqual(0, Right.DriverRestarts, $"{when}：右手的姿勢元件不應該被重新啟動{hint}");
            Assert.AreEqual(0, _rig.HeadDriverRestarts, $"{when}：頭盔的姿勢元件不應該被重新啟動{hint}");
        }

        /// <summary>
        /// 手把真的被重設、停用再啟用（打包好的遊戲失去、取得焦點時，Input System 可能對手把這樣做；Editor 裡手把算可以在背景執行，不會），
        /// 以及 VR 玩家在取得焦點時重新啟動姿勢追蹤。之後手都要照樣跟著動，而且這些情況不需要守衛出手。
        /// </summary>
        [UnityTest]
        public IEnumerator HandsFollow_AfterTheControllersAreResetOrDisabled_AndAfterARestart()
        {
            yield return MoveAndCheck(L(0f, 0f), R(0f, 0f), "一開始");

            InputSystem.ResetDevice(_left);
            InputSystem.ResetDevice(_right);
            yield return null;
            yield return MoveAndCheck(L(0.1f, 0.1f), R(0.1f, 0.1f), "手把被重設之後");

            InputSystem.DisableDevice(_left);
            InputSystem.DisableDevice(_right);
            yield return null;
            InputSystem.EnableDevice(_left);
            InputSystem.EnableDevice(_right);
            yield return MoveAndCheck(L(-0.1f, 0.2f), R(0.2f, -0.1f), "手把停用再啟用之後");

            Left.RestartPoseDriver();
            Right.RestartPoseDriver();
            yield return MoveAndCheck(L(0.15f, -0.1f), R(-0.15f, 0.15f), "重新啟動姿勢追蹤之後");

            Assert.IsEmpty(_stuckWarnings, "這幾種情況都不應該出現「手沒有跟上」");
            AssertNoDriverRestarts("重設、停用再啟用之後");
        }

        /// <summary>
        /// 照 Input System 1.20.1 在 Editor 收到焦點事件時的做法（<c>InputManager.SkipEventDueToEditorBehaviour</c>）：
        /// 每個啟用中的裝置都對動作送一次 SoftReset，取消進行中的動作，但裝置的數值不變。用反射呼叫同一個內部方法。
        /// </summary>
        static void SimulateEditorFocusChange()
        {
            System.Type state = typeof(InputAction).Assembly.GetType("UnityEngine.InputSystem.InputActionState");
            System.Reflection.MethodInfo onDeviceChange = state?.GetMethod("OnDeviceChange",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            Assert.IsNotNull(onDeviceChange, "Input System 改版了，找不到 InputActionState.OnDeviceChange：要重新確認焦點事件怎麼處理動作");
            foreach (InputDevice device in InputSystem.devices)
                if (device.enabled) onDeviceChange.Invoke(null, new object[] { device, InputDeviceChange.SoftReset });
        }

        static void SendHead(XRSimulatedHMD hmd, Vector3 position)
        {
            var state = new XRSimulatedHMDState();
            state.Reset();
            state.centerEyePosition = position;
            state.centerEyeRotation = Quaternion.identity;
            state.devicePosition = position;
            state.deviceRotation = Quaternion.identity;
            state.isTracked = true;
            state.trackingState = (int)(UnityEngine.XR.InputTrackingState.Position | UnityEngine.XR.InputTrackingState.Rotation);
            InputSystem.QueueStateEvent(hmd, state);
        }

        /// <summary>
        /// 手停在原地很可能的原因（2026-12-06 讀原始碼推論，見 VrPoseDriverGuard；還沒在真的焦點變化、頭盔上看到）：
        /// Editor 的遊戲畫面取得、失去焦點時，所有動作被取消、數值不變（例如拿下頭盔、點 Game 視窗按快捷鍵）。
        /// 照那個做法取消一次，之後手把、頭盔的追蹤狀態不變、位置照常更新：
        /// <list type="bullet">
        /// <item>對照組（左手不馬上救）停住，和試玩時一樣：證明原因找對了。</item>
        /// <item>右手和頭盔幾幀內就恢復（姿勢元件被取消、裝置還說有追蹤 → 馬上重新啟動）。</item>
        /// <item>對照組最後被半秒的保險抓到：記一行警告、恢復。</item>
        /// </list>
        /// </summary>
        [UnityTest]
        public IEnumerator EditorFocusChange_CancelsThePoseDrivers_AndTheHandsAndHeadRecover()
        {
            var hmd = InputSystem.AddDevice<XRSimulatedHMD>();
            try
            {
                Transform head = _rig.Camera.transform;
                SendHead(hmd, new Vector3(0f, 1.6f, 0f));
                yield return MoveAndCheck(L(0f, 0f), R(0f, 0f), "一開始");
                Assert.That(Vector3.Distance(head.localPosition, new Vector3(0f, 1.6f, 0f)), Is.LessThan(1e-3f), "一開始：頭跟著頭盔");

                Left.RepairsCanceledDriver = false; // 對照組
                LogAssert.Expect(LogType.Warning, new Regex("左手.*沒有跟上"));
                SimulateEditorFocusChange();
                Vector3 headTarget = new Vector3(0.1f, 1.55f, 0.05f);
                Vector3 leftTarget = L(0.2f, 0.1f);
                Vector3 rightTarget = R(-0.1f, 0.15f);
                SendHead(hmd, headTarget);
                VrTestUtil.SendPose(_left, leftTarget);
                VrTestUtil.SendPose(_right, rightTarget);

                float start = Time.realtimeSinceStartup;
                int frames = 0;
                while (frames < 30 && (Vector3.Distance(Right.transform.localPosition, rightTarget) > 1e-3f || Vector3.Distance(head.localPosition, headTarget) > 1e-3f))
                {
                    frames++;
                    yield return null;
                }
                AssertAt(Right, rightTarget, $"焦點變化之後第 {frames} 幀");
                Assert.That(Vector3.Distance(head.localPosition, headTarget), Is.LessThan(1e-3f), $"焦點變化之後第 {frames} 幀：頭跟著頭盔");
                Assert.GreaterOrEqual(Right.DriverRestarts, 1, "右手的姿勢元件被重新啟動過");
                Assert.GreaterOrEqual(_rig.HeadDriverRestarts, 1, "頭盔的姿勢元件被重新啟動過");
                if (Time.realtimeSinceStartup - start < 0.4f)
                    Assert.Greater(Vector3.Distance(Left.transform.localPosition, leftTarget), 0.05f,
                        "對照組（不馬上救）：左手停住，和試玩時一樣");
                Assert.IsTrue(Left.IsTracked, "對照組：手把自己還是說有追蹤");
                Assert.AreEqual(0, Left.DriverRestarts, "對照組沒有被馬上救");

                float until = Time.realtimeSinceStartup + 3f;
                while (Vector3.Distance(Left.transform.localPosition, leftTarget) > 1e-3f && Time.realtimeSinceStartup < until) yield return null;
                AssertAt(Left, leftTarget, "對照組被半秒的保險救回來");
                Assert.AreEqual(1, _stuckWarnings.Count, "只有對照組記了「沒有跟上」");

                Left.RepairsCanceledDriver = true;
                yield return MoveAndCheck(L(-0.1f, 0.1f), R(0.2f, 0.1f), "之後照常跟著動");
                Assert.AreEqual(1, _stuckWarnings.Count, "之後不再重複記");
                // 一次取消只需要重新啟動一次（重新啟動之後元件就恢復，不會每秒再來一次）
                Assert.AreEqual(1, Right.DriverRestarts, "右手只重新啟動一次");
                Assert.AreEqual(1, _rig.HeadDriverRestarts, "頭盔只重新啟動一次");
                Assert.AreEqual(0, Left.DriverRestarts, "對照組（後來才打開守衛，那時已經恢復了）沒有被守衛重新啟動");
            }
            finally
            {
                InputSystem.RemoveDevice(hmd);
            }
        }

        /// <summary>
        /// 診斷（只有真的頭盔才記）：手把說有追蹤，回報的位置卻 2 秒完全沒變 → 記一行，每一段只記一次。
        /// 這種情況手的位置和回報的一樣，其他檢查都看不出來（可能是 SteamVR 停止送位置）。
        /// </summary>
        [UnityTest]
        public IEnumerator FrozenControllerPose_IsLoggedOnce_OnARealHeadset()
        {
            _session.ExpectsDisplay = true; // 假裝是真的頭盔（其實什麼都沒有啟動）
            yield return MoveAndCheck(L(0f, 0f), R(0f, 0f), "一開始");
            var frozen = new List<string>();
            void Collect(string message, string stackTrace, LogType type)
            {
                if (message.Contains("完全沒變")) frozen.Add(message);
            }
            Application.logMessageReceived += Collect;
            try
            {
                float until = Time.realtimeSinceStartup + 2.8f;
                while (Time.realtimeSinceStartup < until) yield return null;
            }
            finally
            {
                Application.logMessageReceived -= Collect;
            }
            Assert.AreEqual(2, frozen.Count, "左右手各記一次：" + string.Join(" / ", frozen));
            Assert.IsTrue(frozen.Exists(m => m.Contains("左手")) && frozen.Exists(m => m.Contains("右手")));
            AssertNoDriverRestarts("手把放著不動 2.8 秒");
        }
    }
}
