using System;
using UnityEngine;
using Homebound.Runtime;
using Homebound.Runtime.Player;
using Object = UnityEngine.Object;

namespace Homebound.VR
{
    /// <summary>
    /// VR 組件的入口（M1b）：載入時把「建立 VR 玩家」登記到 <see cref="PlayerRigFactory.CreateVr"/>。
    /// GameRoot 只有在 VR 模式開機（VR 場景）或按 F12 切到 VR 時才會呼叫它；桌面場景（Boot、Commute）開機時完全不會碰到 XR。
    /// <para>
    /// XR 只在這裡啟動（專案的「開機自動啟動 XR」是關的）。沒有 OpenXR 執行環境、沒有頭盔、或啟動失敗時，
    /// 關乾淨並回傳 null，GameRoot 就會退回桌面。
    /// </para>
    /// </summary>
    public static class VrBootstrap
    {
        /// <summary>
        /// 換掉「啟動 XR」的方法（測試用：自動測試不能真的啟動 SteamVR）。null 時：場景的 <see cref="VrSceneOptions"/>
        /// 勾了模擬就用 XRI 的模擬器，否則用 XR Plug-in Management（OpenXR）。每次進 Play Mode 都會清掉。
        /// </summary>
        public static Func<IXrSession> SessionOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Register()
        {
            SessionOverride = null;
            PlayerRigFactory.CreateVr = CreateRig;
        }

        /// <summary>建立 VR 玩家（GameRoot 在 VR 模式時呼叫）。失敗時回傳 null，GameRoot 會退回桌面。</summary>
        public static IPlayerRig CreateRig(GameRoot root)
        {
            if (root == null) return null;
            VrSceneOptions options = Object.FindAnyObjectByType<VrSceneOptions>();
            IXrSession session = SessionOverride != null ? SessionOverride()
                : options != null && options.SimulateWithoutHeadset ? new SimulatedXrSession(options.InteractionSimulatorPrefab)
                : new XrLoaderSession();
            if (session == null)
            {
                Debug.LogWarning("VR 沒有啟動：沒有啟動 XR 的方式");
                return null;
            }
            if (!session.TryStart(out string why))
            {
                Debug.LogWarning("VR 沒有啟動：" + why);
                return null;
            }
            try
            {
                return VrPlayerRig.Create(root, session, options);
            }
            catch (Exception e)
            {
                // 建到一半失敗：XR 一定要關掉，不然會一直留到離開 Play Mode 之後
                session.Stop();
                Debug.LogException(e);
                return null;
            }
        }
    }
}
