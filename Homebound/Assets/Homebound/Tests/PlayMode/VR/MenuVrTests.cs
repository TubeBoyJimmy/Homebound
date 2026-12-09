using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Runtime;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// VR（假的 XR）：VR 選單的「遊戲選單」打開和桌面同一套的暫停選單（世界空間的面板），手把指＋扳機進到設定、改一個值、關掉。
    /// 改的值兩邊顯示同一個（VR 選單的轉向那一行照設定的角度），轉向真的照新的角度。
    /// </summary>
    public class MenuVrTests
    {
        FakeXrSession _session;
        GameRoot _root;
        VrPlayerRig _rig;

        VrHand Right => _rig.RightHand;
        Transform Head => _rig.Camera.transform;

        [UnitySetUp]
        public IEnumerator LoadVrScene()
        {
            VrTestUtil.UseDefaultComfort();
            SaveSlot.PathOverride = System.IO.Path.Combine(Application.temporaryCachePath, "【自動測試】menu_vr_" + System.Guid.NewGuid().ToString("N") + ".json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(_session);
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            VrTestUtil.TakeOverPoses(_rig);
            Head.localPosition = new Vector3(0f, 1.6f, 0f);
            Head.localRotation = Quaternion.identity;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            GamePause.ResetForSceneChange();
            if (Time.timeScale == 0f) Time.timeScale = 1f;
            GameSettings.ResetToDefaults(SettingsCategory.Controls);
            if (SaveSlot.PathOverride != null && System.IO.File.Exists(SaveSlot.PathOverride)) System.IO.File.Delete(SaveSlot.PathOverride);
            SaveSlot.PathOverride = null;
            VrTestUtil.RestoreComfort();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        /// <summary>右手指著某一點、按扳機（走手的扳機處理，和真的按扳機同一條路）。</summary>
        IEnumerator PointAndPull(Vector3? target, string what)
        {
            Assert.IsTrue(target.HasValue, $"找不到「{what}」");
            Vector3 from = target.Value + (Head.position - target.Value).normalized * 0.4f;
            VrTestUtil.PointHand(Right, from, target.Value);
            yield return null;
            Right.TriggerDown();
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator VrMenu_OpensTheSameSettings_ChangesASnapAngle_AndCloses()
        {
            VrTestUtil.AssertXrNotStarted("VR 場景開機之後");
            Assert.AreEqual(30f, _rig.TurnProvider.turnAmount, "預設每次轉 30 度（和以前一樣）");
            _rig.ToggleMenu();
            yield return null;
            Assert.IsTrue(_rig.Menu.IsOpen);
            yield return PointAndPull(_rig.Menu.ItemCenter(VrMenu.GameMenu), "遊戲選單");
            Assert.IsTrue(_rig.Menu.GameMenuOpen, "VR 選單多一行：打開同一套的暫停選單");
            Assert.IsTrue(GamePause.IsPaused, "打開時遊戲的時間停住");
            Assert.AreEqual(0f, Time.timeScale);
            IWorldMenuView panel = _rig.Menu.GameMenuPanel;
            MenuController menu = PauseMenu.Current.Controller;
            Assert.AreEqual("pause", menu.Current.Id);
            Assert.IsTrue(_rig.Menu.DistanceAlong(new Ray(Right.transform.position, Right.transform.forward)).HasValue, "手把的射線打得到面板（畫指向的線用）");

            yield return PointAndPull(panel.ItemCenter("settings"), "遊戲設定");
            Assert.AreEqual("settings", menu.Current.Id, "扳機：進到遊戲設定");
            yield return PointAndPull(panel.TabCenter("controls"), "操作");
            Assert.AreEqual("controls", menu.Current.CurrentTab.Id, "扳機：換到「操作」那一頁");
            yield return PointAndPull(panel.AdjustCenter("vr_snap", 1), "每次轉的角度（右半邊）");
            Assert.AreEqual(45, GameSettings.Current.vrSnapTurnDegrees, "指著右半邊按扳機：加一格");
            Assert.AreEqual(45f, _rig.TurnProvider.turnAmount, "轉向真的照新的角度");
            StringAssert.Contains("45", _rig.Menu.LabelOf(VrMenu.TurnMode), "VR 選單的轉向那一行顯示同一個值");
            CollectionAssert.Contains(panel.VisibleTexts(), "45 度", "面板上看得到新的值");

            // 左手 B／Y：整個選單關上，回到遊戲
            _rig.ToggleMenu();
            yield return null;
            Assert.IsFalse(_rig.Menu.IsOpen);
            Assert.IsFalse(_rig.Menu.GameMenuOpen);
            Assert.IsFalse(GamePause.IsPaused, "回到遊戲");
            Assert.AreEqual(1f, Time.timeScale, "時間還原");
            VrTestUtil.AssertXrNotStarted("關掉選單之後");
        }

        [UnityTest]
        public IEnumerator TourMode_EventAndCommuteRowsAreLocked()
        {
            GameLaunch.Request(new LaunchRequest { Mode = LaunchMode.Tour, LocationId = "station_platform" });
            // VR 場景開機時才讀；這裡直接重新載入 VR 場景
            _session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(_session);
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            try
            {
                Assert.IsTrue(GameLaunch.IsTour);
                _rig.ToggleMenu();
                yield return null;
                Assert.IsTrue(_rig.Menu.IsOpen);
                // 參觀模式：通勤、開始事件那幾行不能按（不能變成繞過規則的後門）
                Assert.IsFalse(_rig.Menu.EnabledOf(VrMenu.CommuteNext), "通勤：下一步（會開始通勤、之後會寫存檔）");
                Assert.IsFalse(_rig.Menu.EnabledOf(VrMenu.Events), "開始事件 E1");
                Assert.IsFalse(_rig.Menu.EnabledOf(VrMenu.EventSeat), "開始事件 E2");
                Assert.IsFalse(_rig.Menu.EnabledOf(VrMenu.EventRelationship), "開始關係事件");
                Assert.IsTrue(_rig.Menu.EnabledOf(VrMenu.GameMenu), "遊戲選單照樣可以開");
                // 按下去也不會有事
                var phase = _root.Commute.Phase;
                _rig.Menu.HandleTrigger(new Ray(_rig.Menu.ItemCenter(VrMenu.CommuteNext) - _rig.Menu.transform.forward * 0.3f, _rig.Menu.transform.forward));
                _rig.Menu.HandleTrigger(new Ray(_rig.Menu.ItemCenter(VrMenu.Events) - _rig.Menu.transform.forward * 0.3f, _rig.Menu.transform.forward));
                yield return null;
                Assert.AreEqual(phase, _root.Commute.Phase, "通勤沒有開始");
                Assert.IsNull(_root.Events.ActiveScript, "沒有事件開始");
            }
            finally
            {
                GameLaunch.ClearActive();
            }
        }
    }
}
