using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using Homebound.Core;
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
    /// M1b 的接口：VR 組件在載入時登記建立 VR 玩家的方法；XR 啟動失敗時 GameRoot 退回桌面、遊戲照樣能玩；
    /// 啟動成功時建出 VR 玩家，放在出生點。這些測試都用假的 XR（不會啟動 SteamVR）。
    /// </summary>
    public class VrFactoryTests
    {
        [SetUp]
        public void EmptyCar()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
        }

        [TearDown]
        public void Restore()
        {
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        [Test]
        public void Factory_IsRegisteredWhenTheGameLoads()
        {
            Assert.IsNotNull(PlayerRigFactory.CreateVr, "VR 組件載入時應該登記 PlayerRigFactory.CreateVr");
            Assert.AreEqual(typeof(VrBootstrap), PlayerRigFactory.CreateVr.Method.DeclaringType, "登記的應該是 VR 組件的建立方法");
            Assert.AreEqual(nameof(VrBootstrap.CreateRig), PlayerRigFactory.CreateVr.Method.Name);
        }

        [Test]
        public void Factory_WithoutAGameRoot_ReturnsNull_AndDoesNotStartXr()
        {
            var session = new FakeXrSession();
            VrBootstrap.SessionOverride = () => session;
            Assert.IsNull(VrBootstrap.CreateRig(null));
            Assert.AreEqual(0, session.StartCalls, "沒有 GameRoot 時不應該嘗試啟動 XR");
        }

        [UnityTest]
        public IEnumerator VrScene_WhenXrFailsToStart_FallsBackToDesktop_AndTheGameStillWorks()
        {
            var session = new FakeXrSession { StartResult = false };
            LogAssert.Expect(LogType.Warning, new Regex("VR 沒有啟動：【自動測試】沒有頭盔"));
            LogAssert.Expect(LogType.Warning, new Regex("VR 模式.*改用桌面"));
            yield return VrTestUtil.LoadVrScene(session);

            GameRoot root = VrTestUtil.Root();
            Assert.AreEqual(PlayerMode.VR, root.PlayerMode, "VR 場景的 GameRoot 應該是 VR 模式");
            Assert.AreEqual(1, session.StartCalls, "應該嘗試啟動一次 XR");
            Assert.IsInstanceOf<FirstPersonController>(root.Rig, "XR 啟動失敗時應該退回桌面的玩家");
            Assert.IsNotNull(root.PlayerController);
            Assert.IsNotNull(root.Desktop, "桌面的按鍵輸入應該建好");
            Assert.IsNull(Object.FindAnyObjectByType<VrPlayerRig>(), "不應該留下 VR 玩家");
            VrTestUtil.AssertXrNotStarted("退回桌面之後");

            // 遊戲照樣能玩：站在出生點、可以走、可以抓吊環
            LocationSpawnPoint start = root.Location.FindSpawnOrDefault(LocationRoot.DefaultSpawnId);
            Assert.Less(VrTestUtil.Flat(root.PlayerController.transform.position, start.Position), 0.01f, "應該站在出生點");
            Vector3 moved = FirstPersonController.ResolveMove(start.Position, new Vector3(0f, 0f, 0.3f));
            Assert.Greater(VrTestUtil.Flat(moved, start.Position), 0.1f, "應該可以往前走");
            GrabHandle strap = Object.FindObjectsByType<GrabHandle>().First(h => h.name == "吊環");
            IntentResult grab = root.Router.Submit(Intent.Grab(HandSide.Right, strap));
            Assert.IsTrue(grab.Accepted, grab.Reason);
            Assert.IsTrue(strap.IsHeld);
            Assert.IsNotNull(root.Locations, "換地點的功能應該照常建好");
            Assert.IsNotNull(root.Locations.Current);
        }

        /// <summary>
        /// XR 啟動了，但頭盔一直沒有畫面、也沒有追蹤（例如 SteamVR 開著但頭盔沒連上）：過一段時間退回桌面，遊戲照樣能玩。
        /// VR 玩家刪掉、XR 關掉；換地點放的是新的桌面玩家；她會出現（VR 模式原本不放她）。測試把等待時間改短。
        /// </summary>
        [UnityTest]
        public IEnumerator VrScene_NoDisplayAndNoTracking_FallsBackToDesktop_AfterAWhile()
        {
            var session = new FakeXrSession { ExpectsDisplay = true };
            VrPlayerRig.DisplayFallbackSeconds = 0.5f;
            try
            {
                LogAssert.Expect(LogType.Warning, new Regex("VR 玩家不能用：.*改用桌面"));
                yield return VrTestUtil.LoadVrScene(session);
                GameRoot root = VrTestUtil.Root();
                Assert.IsInstanceOf<VrPlayerRig>(root.Rig, "一開始是 VR 玩家");
                Vector3 vrBody = root.Rig.Body.position;

                float deadline = Time.realtimeSinceStartup + 5f;
                while (!(root.Rig is FirstPersonController) && Time.realtimeSinceStartup < deadline) yield return null;
                yield return null;
                Assert.IsInstanceOf<FirstPersonController>(root.Rig, "一直沒有畫面、也沒有追蹤：改用桌面玩家");
                Assert.IsNotNull(root.PlayerController);
                Assert.IsNotNull(root.Desktop, "桌面的按鍵輸入建好了");
                Assert.IsNull(Object.FindAnyObjectByType<VrPlayerRig>(), "VR 玩家刪掉了");
                Assert.AreEqual(1, session.StopCalls, "VR 玩家刪掉時關掉了 XR");
                Assert.Less(VrTestUtil.Flat(root.PlayerController.transform.position, vrBody), 0.01f, "站在原本的位置");
                Assert.AreSame(root.Rig.Camera, Camera.main, "畫面用的是桌面玩家的鏡頭");

                // 換地點放的是新的桌面玩家
                Assert.IsTrue(root.Locations.TryEnter(root.Content.FindLocation("station_platform"), LocationRoot.DefaultSpawnId, out string why), why);
                deadline = Time.realtimeSinceStartup + 10f;
                yield return null;
                while (root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
                LocationSpawnPoint start = root.Location.FindSpawnOrDefault(LocationRoot.DefaultSpawnId);
                Assert.Less(VrTestUtil.Flat(root.PlayerController.transform.position, start.Position), 0.01f, "換地點時桌面玩家站到出生點");

                // VR 模式原本不放她；換成桌面之後她會出現
                deadline = Time.realtimeSinceStartup + 30f;
                while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsNotNull(CharacterActor.FindIncludingInactive(CharacterIds.Heroine), "換成桌面之後她會生成");
            }
            finally
            {
                VrPlayerRig.DisplayFallbackSeconds = VrPlayerRig.DefaultDisplayFallbackSeconds;
            }
        }

        [UnityTest]
        public IEnumerator VrScene_WithXrRunning_BuildsTheVrRig_AtTheStartSpawn_WithoutTheHeroine()
        {
            var session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(session);

            GameRoot root = VrTestUtil.Root();
            var rig = root.Rig as VrPlayerRig;
            Assert.IsNotNull(rig, "XR 啟動成功時 GameRoot 應該用 VR 玩家");
            Assert.AreSame(rig, session.Rig, "建好之後應該通知 XR 的啟動方式");
            Assert.IsNull(root.PlayerController, "VR 模式不應該有桌面的玩家");
            Assert.IsNull(Object.FindAnyObjectByType<FirstPersonController>());
            Assert.IsNull(Object.FindAnyObjectByType<DesktopInput>(), "VR 模式不應該有桌面的按鍵輸入");
            Assert.IsNull(Object.FindAnyObjectByType<CharacterPresence>(), "VR 場景暫時不放女主角（R13 的個人空間反應還沒做）");

            // 鏡頭：和桌面一樣的設定，位置由頭盔決定
            Camera cam = rig.Camera;
            Assert.AreSame(cam, root.Rig.Camera);
            Assert.AreEqual("MainCamera", cam.tag);
            Assert.IsNotNull(cam.GetComponent<AudioListener>());
            Assert.IsNotNull(cam.GetComponent<TrackedPoseDriver>(), "鏡頭應該跟著頭盔");
            Assert.AreEqual(0.05f, cam.nearClipPlane, 1e-4f);
            Assert.AreEqual(root.Location.CameraBackground, cam.backgroundColor, "鏡頭的背景色應該來自地點");
            Assert.AreEqual(Unity.XR.CoreUtils.XROrigin.TrackingOriginMode.Floor, rig.Origin.RequestedTrackingOriginMode, "高度要來自頭盔（Floor）");

            // 移動、轉向、暗角、對話框都建好
            Assert.AreEqual(VrPlayerRig.SnapTurnDegrees, rig.TurnProvider.turnAmount);
            Assert.AreEqual(30f, rig.TurnProvider.turnAmount, "快速轉向每次 30 度");
            Assert.IsNotNull(rig.MoveProvider);
            Assert.IsNotNull(rig.Vignette, "VR 場景的 VrSceneOptions 有指定暗角");
            Assert.IsTrue(rig.Vignette.locomotionVignetteProviders.Any(p => p.locomotionProvider == rig.MoveProvider), "移動時要有暗角");
            Assert.IsNotNull(rig.Dialogue);
            Assert.AreSame(root.Dialogue.View, rig.Dialogue.View);
            Assert.IsNotNull(rig.LeftHand);
            Assert.IsNotNull(rig.RightHand);

            // 放在出生點：頭盔的水平位置在出生點、看向出生點的方向
            LocationSpawnPoint start = root.Location.FindSpawnOrDefault(LocationRoot.DefaultSpawnId);
            Assert.Less(VrTestUtil.Flat(cam.transform.position, start.Position), 0.01f, "頭盔應該在出生點上方");
            Assert.AreEqual(0f, Mathf.DeltaAngle(VrPlacement.Yaw(cam.transform.rotation), VrPlacement.Yaw(start.Facing)), 0.1f, "應該看向出生點的方向");
            Assert.Less(VrTestUtil.Flat(rig.Body.position, start.Position), 0.01f, "Body 是頭盔正下方的地板");
            Assert.AreEqual(0f, rig.Body.position.y, 1e-4f);
            VrTestUtil.AssertXrNotStarted("假的 XR");

            // 玩家刪除時一定關掉 XR
            Object.Destroy(rig.gameObject);
            yield return null;
            Assert.AreEqual(1, session.StopCalls, "VR 玩家刪除時應該關掉它啟動的 XR");
        }

        [UnityTest]
        public IEnumerator VrScene_LocationSwitch_PlacesTheVrRigAtTheNewSpawn()
        {
            var session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(session);
            GameRoot root = VrTestUtil.Root();
            var rig = (VrPlayerRig)root.Rig;
            VrTestUtil.TakeOverPoses(rig);
            // 頭盔不在房間正中央、也沒有朝正前方（玩家在自己的房間裡站在別處）
            rig.Camera.transform.localPosition = new Vector3(0.4f, 1.55f, -0.3f);
            rig.Camera.transform.localRotation = Quaternion.Euler(10f, 65f, 0f);

            LocationDefinition next = root.Locations.Locations.First(d => d != null && d.id != root.Location.Id && d.prefab != null);
            Assert.IsTrue(root.Locations.TryEnter(next, LocationRoot.DefaultSpawnId, out string whyNot), whyNot);
            yield return null;
            Assert.IsTrue(root.Locations.IsTransitioning, "測試前提：正在換地點");
            Assert.IsFalse(rig.MoveProvider.enabled, "換地點中不能移動");
            Assert.IsFalse(rig.TurnProvider.enabled, "換地點中不能轉向");
            Assert.IsTrue(rig.IsFading, "頭盔裡也要淡出");
            float deadline = Time.realtimeSinceStartup + 5f;
            while (root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            Assert.IsFalse(root.Locations.IsTransitioning, "換地點應該完成");
            Assert.AreEqual(next.id, root.Location.Id);

            LocationSpawnPoint start = root.Location.FindSpawnOrDefault(LocationRoot.DefaultSpawnId);
            Transform head = rig.Camera.transform;
            Assert.Less(VrTestUtil.Flat(head.position, start.Position), 0.01f, "換地點後頭盔應該在新地點的出生點");
            Assert.AreEqual(0f, Mathf.DeltaAngle(VrPlacement.Yaw(head.rotation), VrPlacement.Yaw(start.Facing)), 0.1f, "應該看向新出生點的方向");
            Assert.AreEqual(1.55f, head.position.y, 1e-3f, "頭盔離地的高度不變");
            Assert.IsFalse(rig.IsFading, "淡入之後暗角要收掉");
        }
    }
}
