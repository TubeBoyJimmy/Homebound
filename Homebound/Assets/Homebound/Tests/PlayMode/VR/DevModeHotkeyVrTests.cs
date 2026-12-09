using System.Collections;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 開發者模式的按鍵 Ctrl+Shift+M（2026-12-10 更正：不用 F10）：自動測試中（測試模式）、VR 中、對話中、暫停選單開著時沒有反應；
    /// 測試允許時（AllowDuringAutomatedTests）桌面按一下打開、再按一下關掉。
    /// 放在 VR 的測試組件：這裡有 Input System 的參照和假的 XR（不會開 SteamVR）。
    /// <para>
    /// 兩個測試：條件用 <see cref="DevModelViewer.OnHotkey"/>（按鍵每一次都走這個入口）一定會跑；
    /// 用假鍵盤真的按的那一個，要這個環境的鍵盤輸入送得到遊戲——Editor 裡 Input System 預設只把鍵盤送給有焦點的 Game view，
    /// 沒有 Game view（例如沒有視窗的 Unity）時按鍵會被丟掉，這時標成「未執行」。<b>不要為了這個去改 InputSystem.settings</b>：
    /// 2026-12-10 試過換一份暫時的設定，Input System 會把原本的那一份刪掉，之後 Editor 的專案設定視窗（XR 的專案檢查）每次重畫都丟例外，
    /// 後面的 VR 測試全部失敗。
    /// </para>
    /// </summary>
    public class DevModeHotkeyVrTests
    {
        Keyboard _keyboard;

        [TearDown]
        public void TearDown()
        {
            DevModelViewer.AllowDuringAutomatedTests = false;
            DevModelViewer.Instance?.Close();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
            if (_keyboard != null) InputSystem.RemoveDevice(_keyboard);
            _keyboard = null;
            if (GamePause.IsPaused) GamePause.Resume();
        }

        static IEnumerator LoadBoot(FakeXrSession session)
        {
            VrBootstrap.SessionOverride = () => session;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hotkey_DoesNothing_InTestMode_InVr_InDialogue_OrPaused()
        {
            var session = new FakeXrSession();
            yield return LoadBoot(session);
            GameRoot root = VrTestUtil.Root();
            DevModelViewer viewer = DevModelViewer.EnsureInstance();

            // 自動測試中：沒有反應
            viewer.OnHotkey();
            Assert.IsFalse(viewer.IsOpen, "測試模式：按了沒有反應");
            StringAssert.Contains("自動測試", viewer.LastBlockedReason ?? "");

            // 測試允許時：桌面按一下打開、再按一下關掉
            DevModelViewer.AllowDuringAutomatedTests = true;
            viewer.OnHotkey();
            Assert.IsTrue(viewer.IsOpen, "桌面：打開");
            Assert.IsTrue(GamePause.IsPaused, "開著時遊戲暫停");
            yield return null;
            viewer.OnHotkey();
            Assert.IsFalse(viewer.IsOpen, "再按一次關掉");
            Assert.IsFalse(GamePause.IsPaused);
            yield return null;

            // 對話中
            root.Dialogue.View.OnDialogueStartedAsync(CancellationToken.None);
            Assert.IsTrue(root.Desktop.InDialogue);
            viewer.OnHotkey();
            Assert.IsFalse(viewer.IsOpen, "對話中：沒有反應");
            StringAssert.Contains("對話", viewer.LastBlockedReason ?? "");
            root.Dialogue.View.ResetAfterDialogue();

            // 暫停選單開著
            GamePause.Pause();
            viewer.OnHotkey();
            Assert.IsFalse(viewer.IsOpen, "暫停中：沒有反應");
            GamePause.Resume();
            yield return null;

            // VR 中
            Assert.IsTrue(root.TryTogglePlayerMode(out string why), why);
            yield return null;
            Assert.IsTrue(root.IsVr);
            viewer.OnHotkey();
            Assert.IsFalse(viewer.IsOpen, "VR 中：沒有反應");
            StringAssert.Contains("VR", viewer.LastBlockedReason ?? "");
            Assert.IsTrue(root.TryTogglePlayerMode(out why), why);
            yield return null;
            Assert.IsFalse(root.IsVr);
            VrTestUtil.AssertXrNotStarted("開發者模式的按鍵測試");

            // 回到桌面：又可以打開
            viewer.OnHotkey();
            Assert.IsTrue(viewer.IsOpen, "回到桌面：可以打開");
            viewer.Close();
        }

        IEnumerator Press()
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.LeftCtrl, Key.LeftShift, Key.M));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hotkey_RealKeyboard_CtrlShiftM_OpensAndCloses_AndIsIgnoredInTestMode()
        {
            var session = new FakeXrSession();
            yield return LoadBoot(session);
            DevModelViewer viewer = DevModelViewer.EnsureInstance();
            _keyboard = InputSystem.AddDevice<Keyboard>("【自動測試】鍵盤");
            _keyboard.MakeCurrent();
            yield return null;

            DevModelViewer.AllowDuringAutomatedTests = true;
            int detected = viewer.HotkeyCount;
            yield return Press();
            if (viewer.HotkeyCount == detected)
                Assert.Inconclusive("這個環境的鍵盤輸入送不到遊戲（Editor 裡沒有有焦點的 Game view），用假鍵盤按的這個測試沒有執行；條件的部分見上一個測試");
            Assert.IsTrue(viewer.IsOpen, "Ctrl+Shift+M 打開：" + viewer.LastBlockedReason);
            yield return Press();
            Assert.IsFalse(viewer.IsOpen, "再按一次關掉");

            DevModelViewer.AllowDuringAutomatedTests = false;
            yield return Press();
            Assert.IsFalse(viewer.IsOpen, "測試模式：按了沒有反應");
            StringAssert.Contains("自動測試", viewer.LastBlockedReason ?? "");
        }
    }
}
