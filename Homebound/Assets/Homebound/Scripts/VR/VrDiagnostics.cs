using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using InputDevice = UnityEngine.InputSystem.InputDevice;

namespace Homebound.VR
{
    /// <summary>
    /// 頭盔和手把的實際資訊（§6 U1、U4）：OpenXR 執行環境、更新率、每眼的解析度、手把被當成哪一種手把。
    /// 手腕面板顯示這些資訊；XR 啟動、手把連線時也寫進 Console（Editor.log／Player.log），戴頭盔測完可以回頭查。
    /// </summary>
    public static class VrDiagnostics
    {
        static readonly List<XRDisplaySubsystem> Displays = new List<XRDisplaySubsystem>();

        /// <summary>OpenXR 執行環境的名稱和版本，例如「SteamVR/OpenXR 2.x（OpenXR 1.x）」。</summary>
        public static string Runtime()
        {
            string name = OpenXRRuntime.name;
            if (string.IsNullOrEmpty(name)) return "（沒有 OpenXR 執行環境）";
            return $"{name} {OpenXRRuntime.version}（OpenXR {OpenXRRuntime.apiVersion}，Unity 外掛 {OpenXRRuntime.pluginVersion}）";
        }

        /// <summary>頭盔的更新率和每眼的渲染解析度。</summary>
        public static string Display()
        {
            SubsystemManager.GetSubsystems(Displays);
            foreach (XRDisplaySubsystem d in Displays)
            {
                if (!d.running) continue;
                string rate = d.TryGetDisplayRefreshRate(out float hz) ? $"{hz:0.#} Hz" : "更新率不明";
                return $"{rate}，每眼 {XRSettings.eyeTextureWidth}×{XRSettings.eyeTextureHeight}（渲染比例 {XRSettings.eyeTextureResolutionScale:0.##}）";
            }
            return "（頭盔沒有畫面）";
        }

        /// <summary>所有 XR 手把：哪隻手、Input System 的裝置類型（對應 OpenXR 的 interaction profile）、產品名稱。</summary>
        public static string Controllers()
        {
            var sb = new StringBuilder();
            foreach (InputDevice device in InputSystem.devices)
            {
                if (!(device is XRController)) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(Describe(device));
            }
            return sb.Length > 0 ? sb.ToString() : "（沒有手把）";
        }

        public static string Describe(InputDevice device)
        {
            string hand = device.usages.Contains(UnityEngine.InputSystem.CommonUsages.LeftHand) ? "左手" : device.usages.Contains(UnityEngine.InputSystem.CommonUsages.RightHand) ? "右手" : "手把";
            string product = string.IsNullOrEmpty(device.description.product) ? string.Empty : $"，{device.description.product}";
            return $"{hand}：{device.layout}{product}";
        }

        /// <summary>這隻手現在綁到哪些手把（追蹤狀態、裝置編號），診斷「手停在原地」用。</summary>
        public static string DescribeHand(Homebound.Interaction.HandSide side)
        {
            InternedString usage = side == Homebound.Interaction.HandSide.Left ? UnityEngine.InputSystem.CommonUsages.LeftHand : UnityEngine.InputSystem.CommonUsages.RightHand;
            var sb = new StringBuilder();
            foreach (InputDevice device in InputSystem.devices)
            {
                if (!(device is XRController controller) || !device.usages.Contains(usage)) continue;
                if (sb.Length > 0) sb.Append('；');
                int state = controller.trackingState != null ? controller.trackingState.ReadValue() : -1;
                // 距離上一筆資料幾秒：分辨「執行環境還在送資料」和「執行環境沒有再送」
                double since = UnityEngine.InputSystem.LowLevel.InputState.currentTime - device.lastUpdateTime;
                sb.Append($"#{device.deviceId} {device.layout} 追蹤狀態 {state}{(device.enabled ? "" : "（停用）")} 上一筆資料 {since:0.00} 秒前");
            }
            return sb.Length > 0 ? sb.ToString() : "沒有手把";
        }

        /// <summary>寫進 Console 一次（XR 畫面開始送到頭盔時）。</summary>
        public static void LogStarted(string session)
        {
            Debug.Log($"[VR] 頭盔開始顯示：{session}；執行環境 {Runtime()}；{Display()}\n手把：{Controllers().Replace('\n', '；')}");
        }
    }
}
