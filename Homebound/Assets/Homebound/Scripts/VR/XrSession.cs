using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Management;

namespace Homebound.VR
{
    /// <summary>VR 執行環境（頭盔）的開關。真正的頭盔走 XR Plug-in Management；測試和模擬器用別的實作。</summary>
    public interface IXrSession
    {
        /// <summary>給除錯面板和紀錄看的名稱，例如「OpenXR Loader」「XRI 模擬器」。</summary>
        string Name { get; }

        /// <summary>畫面有沒有送到頭盔（XR 的顯示子系統在執行）。模擬器和測試一律是 false。</summary>
        bool IsDisplayRunning { get; }
        /// <summary>
        /// 這個啟動方式應該要有頭盔的畫面（真正的頭盔是 true，模擬器是 false）。是 true 時，VR 玩家會盯著畫面：
        /// 太久沒有畫面先提醒，再久還是沒有畫面、也沒有追蹤，就判定不能用、退回桌面。
        /// </summary>
        bool ExpectsDisplay { get; }

        /// <summary>
        /// 沒有真正的頭盔追蹤時，鏡頭的基準要不要先抬到站立的眼睛高度（模擬器的頭盔預設在地板上）。
        /// 真正的頭盔是 false：高度一律來自頭盔（Floor 追蹤原點）。
        /// </summary>
        bool NeedsStandingHeightOffset { get; }

        /// <summary>啟動。失敗時回傳 false 和原因，而且啟動到一半的東西已經關乾淨。</summary>
        bool TryStart(out string reason);

        /// <summary>VR 玩家建好之後呼叫（模擬器要在鏡頭和手把都在之後才放進場景）。</summary>
        void OnRigCreated(VrPlayerRig rig);

        /// <summary>關掉（可以重複呼叫）。</summary>
        void Stop();
    }

    /// <summary>
    /// 真正的頭盔：用 XR Plug-in Management 啟動 OpenXR（Steam Frame 走 SteamVR 的 OpenXR runtime，經 Steam Link 串流）。
    /// 「開機自動啟動 XR」是關的，所以只有 VR 玩家建立時才會啟動；這裡啟動的，玩家刪除、離開 Play Mode、程式結束時一定關掉。
    /// </summary>
    public sealed class XrLoaderSession : IXrSession
    {
        static readonly List<XRDisplaySubsystem> Displays = new List<XRDisplaySubsystem>();

        XRManagerSettings _manager;
        bool _owned;

        public string Name => _manager != null && _manager.activeLoader != null ? _manager.activeLoader.name : "XR（沒有啟動）";
        public bool IsDisplayRunning => IsAnyDisplayRunning();
        public bool ExpectsDisplay => true;
        public bool NeedsStandingHeightOffset => false;

        public bool TryStart(out string reason)
        {
            XRGeneralSettings general = XRGeneralSettings.Instance;
            if (general == null || general.Manager == null)
            {
                reason = "找不到 XR Plug-in Management 的設定（Assets/XR/XRGeneralSettingsPerBuildTarget.asset）";
                return false;
            }
            _manager = general.Manager;
            if (_manager.activeLoader != null)
            {
                // 已經有別人啟動了（例如有人打開了「開機自動啟動 XR」）：沿用，但不由這裡關掉
                _owned = false;
                reason = null;
                return true;
            }

            _manager.InitializeLoaderSync();
            if (_manager.activeLoader == null)
            {
                // 失敗時 OpenXR 自己會反初始化，這裡沒有東西要關
                reason = "沒有可以用的 OpenXR 執行環境（SteamVR 沒有安裝、不是預設的 OpenXR runtime，或頭盔沒有連線）";
                return false;
            }
            _manager.StartSubsystems();
            _owned = true;
            Application.quitting += Stop;
            reason = null;
            return true;
        }

        public void OnRigCreated(VrPlayerRig rig)
        {
        }

        public void Stop()
        {
            if (!_owned) return;
            _owned = false;
            Application.quitting -= Stop;
            // 會先停掉子系統再反初始化
            if (_manager != null && _manager.isInitializationComplete) _manager.DeinitializeLoader();
        }

        /// <summary>現在有沒有任何 XR 顯示子系統在執行（畫面送到頭盔）。</summary>
        public static bool IsAnyDisplayRunning()
        {
            SubsystemManager.GetSubsystems(Displays);
            foreach (XRDisplaySubsystem d in Displays)
                if (d.running) return true;
            return false;
        }
    }

    /// <summary>
    /// 沒有頭盔時的模擬（VR 場景的 <see cref="VrSceneOptions"/> 勾選時）：不啟動 XR 執行環境，
    /// 放一個 XRI 的模擬器（XR Interaction Simulator 範例，鍵盤滑鼠扮演頭盔和兩支手把）。只在 Editor 裡測試 VR 玩家用。
    /// </summary>
    public sealed class SimulatedXrSession : IXrSession
    {
        readonly GameObject _prefab;
        GameObject _instance;

        public SimulatedXrSession(GameObject simulatorPrefab)
        {
            _prefab = simulatorPrefab;
        }

        public string Name => "XRI 模擬器（鍵盤滑鼠）";
        public bool IsDisplayRunning => false;
        public bool ExpectsDisplay => false;
        public bool NeedsStandingHeightOffset => true;

        public bool TryStart(out string reason)
        {
            reason = _prefab == null ? "VrSceneOptions 沒有指定 XR Interaction Simulator 的 prefab" : null;
            return _prefab != null;
        }

        public void OnRigCreated(VrPlayerRig rig)
        {
            if (_prefab == null || _instance != null) return;
            // 先放在停用的物件底下複製，設定好手把再啟用：模擬器啟用時就會找鏡頭和手把
            var holder = new GameObject("(建立模擬器中)");
            holder.SetActive(false);
            _instance = Object.Instantiate(_prefab, holder.transform);
            _instance.name = "XR Interaction Simulator（VR 模擬）";
            var simulator = _instance.GetComponent<XRInteractionSimulator>();
            if (simulator != null && rig != null)
            {
                simulator.cameraTransform = rig.Camera.transform;
                simulator.leftControllerTransform = rig.LeftHand.transform;
                simulator.rightControllerTransform = rig.RightHand.transform;
            }
            _instance.transform.SetParent(null, false);
            Object.Destroy(holder);
        }

        public void Stop()
        {
            if (_instance != null) Object.Destroy(_instance);
            _instance = null;
        }
    }
}
