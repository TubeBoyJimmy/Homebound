using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 切換桌面／VR（F12；2026-12-06 你決定用按鍵切換，不用「幾秒沒有畫面就退回」的門檻）。
    /// 都用假的 XR（不會開 SteamVR），結束時確認沒有真的啟動 XR。
    /// </summary>
    public class VrToggleTests
    {
        [TearDown]
        public void TearDown()
        {
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        static IEnumerator LoadBoot(FakeXrSession session)
        {
            VrBootstrap.SessionOverride = () => session;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        static IEnumerator WaitForSwitch(GameRoot root)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
        }

        /// <summary>VR 場景（一開始就是 VR）：她在場（2026-12-06 起 VR 也有她）；按 F12 換成桌面，VR 玩家刪掉、XR 關掉，她照樣在。</summary>
        [UnityTest]
        public IEnumerator VrScene_ToggleToDesktop_StopsXr_AndSheStays()
        {
            var session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(session);
            GameRoot root = VrTestUtil.Root();
            Assert.IsTrue(root.IsVr, "VR 場景一開始是 VR");
            float wait = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < wait) yield return null;
            Assert.IsNotNull(CharacterActor.Find(CharacterIds.Heroine), "VR 場景也有她");

            Assert.IsTrue(root.TryTogglePlayerMode(out string why), why);
            yield return null;
            Assert.IsFalse(root.IsVr);
            Assert.IsInstanceOf<FirstPersonController>(root.Rig);
            Assert.IsNotNull(root.Desktop, "桌面的按鍵輸入建好了");
            Assert.IsNull(Object.FindAnyObjectByType<VrPlayerRig>(), "VR 玩家刪掉了");
            Assert.AreEqual(1, session.StopCalls, "XR 關掉了");
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(CharacterActor.Find(CharacterIds.Heroine), "換成桌面之後她照樣在");
            VrTestUtil.AssertXrNotStarted("切回桌面之後");
        }

        /// <summary>
        /// 桌面（Boot）按 F12 切到 VR：桌面玩家刪掉、站在原本的位置、有暗角（預設素材）；VR 時她照樣在場，換地點之後也在（月台上）。
        /// 再按一次回到桌面：XR 關掉，她還在。
        /// </summary>
        [UnityTest]
        public IEnumerator Boot_ToggleToVrAndBack_SheStaysPresent()
        {
            var session = new FakeXrSession();
            yield return LoadBoot(session);
            GameRoot root = VrTestUtil.Root();
            Assert.IsFalse(root.IsVr);
            VrTestUtil.AssertXrNotStarted("Boot 開機");
            Assert.IsNotNull(CharacterActor.Find(CharacterIds.Heroine));
            Vector3 before = root.Rig.Body.position;

            Assert.IsTrue(root.TryTogglePlayerMode(out string why), why);
            yield return null;
            Assert.IsTrue(root.IsVr);
            var rig = root.Rig as VrPlayerRig;
            Assert.IsNotNull(rig, "換成 VR 玩家");
            Assert.AreEqual(1, session.StartCalls, "啟動一次 XR");
            Assert.IsNull(root.PlayerController);
            Assert.IsNull(Object.FindAnyObjectByType<FirstPersonController>(), "桌面玩家刪掉了");
            Assert.IsNull(root.Desktop);
            Assert.Less(VrTestUtil.Flat(rig.Body.position, before), 0.05f, "站在原本的位置");
            Assert.IsNotNull(rig.Vignette, "不是 VR 場景也有暗角（預設素材 VrDefaults）");
            Assert.IsNotNull(CharacterActor.Find(CharacterIds.Heroine), "VR 模式她照樣在場（2026-12-06：R13、R16 的 VR 處理做好了）");
            Assert.AreSame(rig.Camera.transform, CharacterActor.Find(CharacterIds.Heroine).Gaze.Viewer, "她的視線看頭盔的鏡頭");

            Assert.IsTrue(root.Locations.TryEnter(root.Content.FindLocation("station_platform"), LocationRoot.DefaultSpawnId, out why), why);
            yield return WaitForSwitch(root);
            Assert.IsNotNull(CharacterActor.Find(CharacterIds.Heroine), "換地點之後她也在（月台上）");

            Assert.IsTrue(root.TryTogglePlayerMode(out why), why);
            yield return null;
            Assert.IsFalse(root.IsVr);
            Assert.AreEqual(1, session.StopCalls, "回到桌面：XR 關掉了");
            Assert.IsNotNull(CharacterActor.Find(CharacterIds.Heroine), "回到桌面她還在（月台上）");
            VrTestUtil.AssertXrNotStarted("回到桌面之後");
        }

        /// <summary>
        /// VR → 桌面時你坐著、手上拿著東西：東西先放下（不會跟著 VR 的手被刪掉，路由器也不會以為你還拿著），
        /// 坐著就照樣坐著、站得起來；之後換得了地點（不會卡在「手上拿著東西」）。
        /// </summary>
        [UnityTest]
        public IEnumerator VrScene_ToggleToDesktop_WhileSeatedAndHolding_KeepsTheGameWorking()
        {
            var session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(session);
            GameRoot root = VrTestUtil.Root();
            Assert.IsTrue(root.IsVr);

            PickupItem item = Object.FindObjectsByType<PickupItem>().First();
            Assert.IsTrue(root.Router.Submit(Intent.Grab(HandSide.Right, item)).Accepted, "VR 的手拿起東西");
            SeatSpot seat = Object.FindObjectsByType<SeatSpot>().First(s => s.CanSit(out _));
            Assert.IsTrue(root.Router.Submit(Intent.Sit(seat)).Accepted, "VR 玩家坐下");
            yield return null;

            Assert.IsTrue(root.TryTogglePlayerMode(out string why), "坐著、拿著東西也切得回桌面：" + why);
            yield return null;
            yield return null;
            Assert.IsFalse(root.IsVr);
            Assert.IsTrue(item != null, "東西沒有跟著 VR 的手被刪掉");
            Assert.IsNull(root.Router.HeldIn(HandSide.Right), "東西放下了，路由器也知道");
            Assert.IsTrue(root.Router.IsSeated, "照樣坐著");
            Assert.IsTrue(root.PlayerController.IsSeated, "桌面玩家知道自己坐著");
            Assert.Less(VrTestUtil.Flat(root.PlayerController.transform.position, seat.SitPosition), 0.01f, "坐在同一個位子上");

            Assert.IsTrue(root.Router.Submit(Intent.Stand()).Accepted, "站得起來");
            Assert.IsFalse(root.PlayerController.IsSeated);
            Assert.IsTrue(root.Locations.TryEnter(root.Content.FindLocation("station_platform"), LocationRoot.DefaultSpawnId, out why),
                "換得了地點：" + why);
            yield return WaitForSwitch(root);
            VrTestUtil.AssertXrNotStarted("切回桌面之後");
        }

        /// <summary>
        /// 通勤、加班的電車上（她坐著）：切到 VR 她不在場，切回桌面她回到同一個位子、兩邊照樣空著、沒有乘客坐她的位子；
        /// 她的視線看的是新的鏡頭。
        /// </summary>
        [UnityTest]
        public IEnumerator Commute_OvertimeTrain_ToggleRoundTrip_SheKeepsHerSeat()
        {
            var session = new FakeXrSession();
            yield return LoadBoot(session);
            GameRoot root = VrTestUtil.Root();
            CommuteLoop loop = root.Commute;
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            if (heroine == null || heroine.Body == null) Assert.Inconclusive("需要女主角模型（膠囊佔位不能坐）");

            DepartureData hers = null;
            for (int day = root.State.Clock.Day; day < root.State.Clock.Day + 28 && hers == null; day++)
            {
                DepartureData d = loop.HeroineSchedule.DepartureOn(root.State.Seed, day);
                if (d == null || d.period != DeparturePeriod.Overtime) continue;
                root.State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                hers = d;
            }
            Assert.IsNotNull(hers, "四週內找不到她搭加班車的日子");
            loop.Begin();
            loop.AutoEventsEnabled = false;
            loop.StartDay(hers.id);
            yield return WaitForSwitch(root);
            loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            LocationExit board = loop.Exits.First(e => e != null && e.InteractableName == "上車");
            Assert.IsTrue(root.Router.Submit(Intent.Press(HandSide.Right, board)).Accepted);
            yield return WaitForSwitch(root);
            Assert.AreEqual(CommutePhase.Riding, loop.Phase);
            Assert.IsTrue(heroine.Body.IsSeated, "加班的電車上她坐著");
            SeatSpot herSeat = heroine.Body.Seat;

            Assert.IsTrue(root.TryTogglePlayerMode(out string why), why);
            yield return null;
            Assert.IsTrue(root.IsVr);
            Assert.IsNotNull(CharacterActor.Find(CharacterIds.Heroine), "VR 時她照樣在場");
            Assert.AreSame(herSeat, heroine.Body.Seat, "VR 時她照樣坐在同一個位子");

            Assert.IsTrue(root.TryTogglePlayerMode(out why), why);
            yield return null;
            Assert.IsFalse(root.IsVr);
            Assert.IsNotNull(CharacterActor.Find(CharacterIds.Heroine), "切回桌面她還在");
            Assert.AreSame(herSeat, heroine.Body.Seat, "坐回同一個位子，沒有換位子");
            foreach (SeatSpot other in Object.FindObjectsByType<SeatSpot>())
            {
                if (other == herSeat) continue;
                Vector3 d = other.SeatCenter - herSeat.SeatCenter;
                d.y = 0f;
                if (d.magnitude < 0.65f && Vector3.Dot(other.FacingDirection, herSeat.FacingDirection) > 0.9f)
                    Assert.IsFalse(other.IsOccupied, "她旁邊的座位照樣空著（乘客重新排過）");
            }
            CharacterGaze gaze = heroine.GetComponentInChildren<CharacterGaze>(true);
            if (gaze != null) Assert.AreSame(root.Rig.Camera.transform, gaze.Viewer, "她的視線看的是新的鏡頭");
            Assert.AreEqual(1, session.StopCalls, "XR 關掉了");
            VrTestUtil.AssertXrNotStarted("來回切換之後");
        }

        /// <summary>桌面 → VR 不能切換的時候：坐著、手上拿著東西、事件進行中；XR 啟動不了時留在桌面。都會說明原因。</summary>
        [UnityTest]
        public IEnumerator Boot_ToggleToVr_IsRefused_WhenSeated_Holding_InAnEvent_OrWhenXrFails()
        {
            var session = new FakeXrSession();
            yield return LoadBoot(session);
            GameRoot root = VrTestUtil.Root();

            SeatSpot seat = Object.FindObjectsByType<SeatSpot>().First(s => s.CanSit(out _));
            Assert.IsTrue(root.Router.Submit(Intent.Sit(seat)).Accepted);
            Assert.IsFalse(root.TryTogglePlayerMode(out string why));
            StringAssert.Contains("坐著", why);
            Assert.IsTrue(root.Router.Submit(Intent.Stand()).Accepted);
            yield return null;

            PickupItem item = Object.FindObjectsByType<PickupItem>().First();
            Assert.IsTrue(root.Router.Submit(Intent.Grab(HandSide.Right, item)).Accepted);
            Assert.IsFalse(root.TryTogglePlayerMode(out why));
            StringAssert.Contains("拿著", why);
            Assert.IsTrue(root.Router.Submit(Intent.Release(HandSide.Right)).Accepted);
            yield return null;

            Assert.IsTrue(root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out why), why);
            Assert.IsFalse(root.TryTogglePlayerMode(out why));
            StringAssert.Contains("事件", why);
            Object.Destroy(root.Events.ActiveScript.gameObject);
            yield return null;

            session.StartResult = false;
            LogAssert.Expect(LogType.Warning, new Regex("VR 沒有啟動：【自動測試】沒有頭盔"));
            Assert.IsFalse(root.TryTogglePlayerMode(out why));
            StringAssert.Contains("VR 沒有啟動", why);
            Assert.IsFalse(root.IsVr, "XR 啟動不了：留在桌面");
            Assert.IsNotNull(root.PlayerController);
            Assert.AreEqual(0, session.StopCalls);
            VrTestUtil.AssertXrNotStarted("都沒有切換");
        }
    }
}
