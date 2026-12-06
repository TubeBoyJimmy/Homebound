using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 測試用的 XR 啟動方式：自動測試絕對不能碰到真正的 OpenXR（這台電腦的預設 OpenXR runtime 是 SteamVR，一啟動就會開 SteamVR）。
    /// StartResult = false 模擬「沒有頭盔」；true 模擬「頭盔啟動了」，但其實什麼都沒有啟動。
    /// </summary>
    public sealed class FakeXrSession : IXrSession
    {
        public bool StartResult = true;
        public string FailReason = "【自動測試】沒有頭盔";
        public int StartCalls;
        public int StopCalls;
        public VrPlayerRig Rig;

        public string Name => "【自動測試】假的 XR";
        public bool IsDisplayRunning => false;
        /// <summary>true：假裝是真正的頭盔（應該要有畫面），用來測「一直沒有畫面時退回桌面」。</summary>
        public bool ExpectsDisplay { get; set; }
        public bool NeedsStandingHeightOffset => false;

        public bool TryStart(out string reason)
        {
            StartCalls++;
            reason = StartResult ? null : FailReason;
            return StartResult;
        }

        public void OnRigCreated(VrPlayerRig rig)
        {
            Rig = rig;
        }

        public void Stop()
        {
            StopCalls++;
        }
    }

    /// <summary>VR 測試的共用工具：開 VR 場景、確認沒有啟動 XR、建測試用的角色。</summary>
    public static class VrTestUtil
    {
        static bool? _savedSmoothTurn;
        static bool? _savedWristPanel;

        /// <summary>
        /// 舒適設定改回預設（每次轉 30 度、手腕面板關），測試才不受使用者自己的設定影響；
        /// 原本的設定記下來，<see cref="RestoreComfort"/> 時放回去（存在 PlayerPrefs，是使用者真的設定）。
        /// </summary>
        public static void UseDefaultComfort()
        {
            if (!_savedSmoothTurn.HasValue) _savedSmoothTurn = VrComfort.SmoothTurn;
            if (!_savedWristPanel.HasValue) _savedWristPanel = VrComfort.WristPanel;
            VrComfort.SmoothTurn = false;
            VrComfort.WristPanel = false;
        }

        public static void RestoreComfort()
        {
            if (_savedSmoothTurn.HasValue) VrComfort.SmoothTurn = _savedSmoothTurn.Value;
            if (_savedWristPanel.HasValue) VrComfort.WristPanel = _savedWristPanel.Value;
            _savedSmoothTurn = null;
            _savedWristPanel = null;
        }

        public const string VrScenePath = "Assets/Homebound/Scenes/VR.unity";

        /// <summary>
        /// 用假的 XR 開 VR 場景（VR.unity 不在 Build Settings 裡，只能用 Editor 的 API 載入）。
        /// 一定先換掉 XR 的啟動方式，再載入場景：GameRoot 的 Start 一開始就會建立 VR 玩家。
        /// </summary>
        public static IEnumerator LoadVrScene(FakeXrSession session)
        {
            VrBootstrap.SessionOverride = () => session;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(VrScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("VR 場景只能在 Editor 裡載入");
#endif
            yield return null;
            yield return null;
        }

        public static GameRoot Root()
        {
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root, "場景裡沒有 GameRoot");
            return root;
        }

        /// <summary>XR 完全沒有啟動：沒有啟動中的 loader、沒有在執行的顯示或輸入子系統、頭盔不是啟用狀態。</summary>
        public static void AssertXrNotStarted(string where)
        {
            XRGeneralSettings general = XRGeneralSettings.Instance;
            if (general != null)
            {
                Assert.IsFalse(general.InitManagerOnStart, $"{where}：XR Plug-in Management 不應該在開機時自動啟動 XR");
                if (general.Manager != null)
                {
                    Assert.IsNull(general.Manager.activeLoader, $"{where}：不應該有啟動中的 XR loader");
                    Assert.IsFalse(general.Manager.isInitializationComplete, $"{where}：XR loader 不應該初始化");
                }
            }
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            Assert.IsFalse(displays.Any(d => d.running), $"{where}：不應該有在執行的 XR 顯示子系統");
            var inputs = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(inputs);
            Assert.IsFalse(inputs.Any(i => i.running), $"{where}：不應該有在執行的 XR 輸入子系統");
            Assert.IsFalse(XRSettings.isDeviceActive, $"{where}：頭盔不應該是啟用狀態");
        }

        /// <summary>收東西的假對象：記錄收到什麼。</summary>
        public sealed class AcceptingReceiver : IItemReceiver
        {
            public readonly List<IGrabbable> Received = new List<IGrabbable>();

            public bool Accepts(IGrabbable item, out string reason)
            {
                reason = null;
                return true;
            }

            public void OnReceived(IGrabbable item)
            {
                Received.Add(item);
            }
        }

        /// <summary>
        /// 測試用的角色（VR 場景裡沒有女主角）：人形大小的膠囊碰撞體＋CharacterPresence（角色的白名單、走路範圍都和女主角一樣）。
        /// </summary>
        public static CharacterPresence CreateTestCharacter(Vector3 floorPosition, IItemReceiver receiver)
        {
            var go = new GameObject("【自動測試】角色");
            go.SetActive(false);
            go.transform.position = floorPosition;
            CharacterPresence presence = go.AddComponent<CharacterPresence>();
            presence.Configure("test_character", CharacterPresence.DefaultKeepOutRadius);
            presence.SetDisplayName("測試角色");
            presence.Receiver = receiver;
            go.SetActive(true);
            presence.EnsureAimCollider();
            Physics.SyncTransforms();
            return presence;
        }

        /// <summary>
        /// 測試自己決定頭和手的位置：停用鏡頭和手上的 Tracked Pose Driver。沒有頭盔、手把時它會一直寫回最初的位置，
        /// 測試手動設定的位置到下一幀就會被蓋掉。
        /// </summary>
        public static void TakeOverPoses(VrPlayerRig rig)
        {
            rig.Camera.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>().enabled = false;
            rig.LeftHand.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>().enabled = false;
            rig.RightHand.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>().enabled = false;
        }

        /// <summary>手放在 position、指向 target（先用 <see cref="TakeOverPoses"/> 停用 Tracked Pose Driver）。</summary>
        public static void PointHand(VrHand hand, Vector3 position, Vector3 target)
        {
            hand.transform.position = position;
            Vector3 direction = target - position;
            if (direction.sqrMagnitude > 1e-8f) hand.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            Physics.SyncTransforms();
            hand.Refresh();
        }

        /// <summary>水平距離。</summary>
        public static float Flat(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        /// <summary>加一支 XRI 的模擬手把（左手或右手）。測試結束時要用 InputSystem.RemoveDevice 拿掉。</summary>
        public static UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRSimulatedController AddController(HandSide side)
        {
            var device = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRSimulatedController>();
            UnityEngine.InputSystem.InputSystem.SetDeviceUsage(device,
                side == HandSide.Left ? UnityEngine.InputSystem.CommonUsages.LeftHand : UnityEngine.InputSystem.CommonUsages.RightHand);
            return device;
        }

        /// <summary>模擬手把回報一個位置（有追蹤：位置、旋轉都有效；手把朝前、沒有按任何鍵）。</summary>
        public static void SendPose(UnityEngine.InputSystem.InputDevice device, Vector3 position, bool tracked = true)
        {
            var state = new UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRSimulatedControllerState();
            state.Reset();
            state.devicePosition = position;
            state.deviceRotation = Quaternion.identity;
            state.isTracked = tracked;
            state.trackingState = tracked ? (int)(InputTrackingState.Position | InputTrackingState.Rotation) : 0;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(device, state);
        }

        /// <summary>
        /// 用這個鏡頭畫一張圖（不顯示、不存檔，只給程式數像素），回傳像素（從左下角開始一列一列）。
        /// 鏡頭的長寬比先設成和圖一樣，WorldToViewportPoint 算出來的位置才對得上；畫完再改回來。
        /// </summary>
        public static Color32[] RenderPixels(Camera camera, int width, int height)
        {
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            try
            {
                var request = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt };
                if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera, request))
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
                else
                {
                    camera.targetTexture = rt;
                    camera.Render();
                    camera.targetTexture = null;
                }
                RenderTexture.active = rt;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                Color32[] pixels = texture.GetPixels32();
                Object.DestroyImmediate(texture);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
