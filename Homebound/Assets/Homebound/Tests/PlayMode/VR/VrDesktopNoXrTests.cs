using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using Homebound.Runtime;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// XR 不會自動啟動：專案設定裡「開機自動啟動 XR」是關的；桌面的 Boot、Commute 場景開機時不會呼叫 VR 的建立方法，
    /// 也沒有任何 XR loader、顯示或輸入子系統在執行。
    /// </summary>
    public class VrDesktopNoXrTests
    {
        [TearDown]
        public void Restore()
        {
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        [Test]
        public void XrSettings_Standalone_DoesNotStartXrOnStartup_AndUsesOpenXrWithControllerProfiles()
        {
#if UNITY_EDITOR
            XRGeneralSettings standalone = UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(UnityEditor.BuildTargetGroup.Standalone);
            Assert.IsNotNull(standalone, "應該有 Standalone 的 XR Plug-in Management 設定");
            Assert.IsFalse(standalone.InitManagerOnStart, "「開機自動啟動 XR」必須是關的：只有 VR 玩家建立時才啟動");
            Assert.IsTrue(standalone.Manager.activeLoaders.Any(l => l is OpenXRLoader), "Standalone 應該用 OpenXR");
            OpenXRSettings openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(UnityEditor.BuildTargetGroup.Standalone);
            foreach (System.Type profile in new[] { typeof(KHRSimpleControllerProfile), typeof(ValveIndexControllerProfile), typeof(HTCViveControllerProfile), typeof(OculusTouchControllerProfile) })
                Assert.IsTrue(openxr.GetFeature(profile).enabled, profile.Name + " 應該啟用");
#else
            Assert.Ignore("只能在 Editor 裡檢查專案設定");
#endif
        }

        /// <summary>
        /// 真正啟動頭盔的前提（不會啟動 XR）：Play Mode 裡拿得到 XR Plug-in Management 的設定，Loader 是 OpenXR，而且還沒有初始化。
        /// 拿不到的話，VR 場景永遠會退回桌面。
        /// </summary>
        [Test]
        public void XrSettings_AreAvailableInPlayMode_SoTheVrRigCanStartOpenXr()
        {
            XRGeneralSettings general = XRGeneralSettings.Instance;
            Assert.IsNotNull(general, "Play Mode 裡應該拿得到 XRGeneralSettings.Instance");
            Assert.IsNotNull(general.Manager, "應該有 XR Manager");
            Assert.IsTrue(general.Manager.activeLoaders.Any(l => l is OpenXRLoader), "Loader 應該是 OpenXR");
            Assert.IsFalse(general.InitManagerOnStart, "不能開機自動啟動");
            Assert.IsNull(general.Manager.activeLoader, "還沒有建立 VR 玩家，XR 不應該啟動");
        }

        [UnityTest]
        public IEnumerator BootScene_Desktop_StartsNoXr()
        {
            yield return LoadAndCheck("Boot");
        }

        [UnityTest]
        public IEnumerator CommuteScene_Desktop_StartsNoXr()
        {
            yield return LoadAndCheck("Commute");
        }

        static IEnumerator LoadAndCheck(string scene)
        {
            var session = new FakeXrSession();
            VrBootstrap.SessionOverride = () => session; // 如果有人呼叫了 VR 的建立方法，這裡會記下來
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            for (int i = 0; i < 5; i++) yield return null;

            GameRoot root = VrTestUtil.Root();
            Assert.AreEqual(PlayerMode.Desktop, root.PlayerMode, scene + " 應該是桌面模式");
            Assert.IsInstanceOf<FirstPersonController>(root.Rig, scene + " 應該用桌面的玩家");
            Assert.AreEqual(0, session.StartCalls, scene + "：桌面模式不應該呼叫 VR 的建立方法");
            Assert.IsNull(Object.FindAnyObjectByType<VrPlayerRig>(), scene + "：不應該有 VR 玩家");
            VrTestUtil.AssertXrNotStarted(scene + "（桌面）");
        }
    }
}
