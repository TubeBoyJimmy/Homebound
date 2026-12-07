using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 通勤流程走到街上時的引導（2026-12-06 使用者試玩：出車站後不知道往哪走）：
    /// 一出站就提示「路的盡頭右手邊亮著燈的公寓大樓、電梯在一樓玄關」；站著不動一陣子會再提示；往車站那一端走回去會提示方向；
    /// 走到大樓的玄關前就不再提示，「回家」對得到準心。時間用 timeScale 加快，不等真實的 40 秒。
    /// </summary>
    public class M5StreetGuidancePlayTests
    {
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】street_guide_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
        }

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        IEnumerator Press(string label)
        {
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」（{Loop.Phase}）");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exit)).Accepted);
            yield return WaitForSwitch();
        }

        /// <summary>遊戲時間（timeScale 加快）過了 seconds 秒，或 until 成立。</summary>
        static IEnumerator Wait(float seconds, System.Func<bool> until = null)
        {
            float end = Time.time + seconds;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.time < end && Time.realtimeSinceStartup < deadline && (until == null || !until())) yield return null;
        }

        void PlacePlayer(Vector3 position, float yaw) => Root.Rig.PlaceAt(position, Quaternion.Euler(0f, yaw, 0f));

        [UnityTest]
        public IEnumerator Street_PointsAtTheLitTower_RepeatsWhenLost_AndStopsAtTheEntrance()
        {
            Loop.Begin();
            Loop.AutoEventsEnabled = false; // 這個測試只看街上的提示
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(Root.State.Seed, Root.State.Clock.Day);
            Loop.StartDay(Loop.Timetable.Departures.First(d => hers == null || d.id != hers.id).id);
            yield return WaitForSwitch();
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Loop.AdvanceMinutes(240);
            yield return Press("下車");
            yield return Press("出站");
            Assert.AreEqual(CommutePhase.Street, Loop.Phase);
            Assert.AreEqual(CommuteLoop.StreetHint, Loop.LastMessage, "一出站就說往哪走");
            StringAssert.Contains("大樓", Loop.LastMessage);
            StringAssert.Contains("玄關", Loop.LastMessage);
            Assert.AreEqual(Root.Location.FindSpawn(LocationRoot.DefaultSpawnId).Position.z, Root.Rig.Body.position.z, 0.05f, "從 start 開始");

            // 站著不動：一陣子之後再提示
            Time.timeScale = 20f;
            yield return Wait(CommuteLoop.StreetGuide.RepeatSeconds + 3f, () => Loop.LastMessage != CommuteLoop.StreetHint);
            Assert.AreEqual(CommuteLoop.StreetHintStillFar, Loop.LastMessage, "站著不動一陣子：再提示一次");

            // 走到便利商店前面，再往車站那一端走回去：提示方向
            PlacePlayer(new Vector3(0f, 0f, 2f), 0f);
            yield return Wait(1f);
            PlacePlayer(new Vector3(0f, 0f, 2f - CommuteLoop.StreetGuide.AwayMeters - 2f), 180f);
            yield return Wait(CommuteLoop.StreetGuide.MinGapSeconds + 2f, () => Loop.LastMessage == CommuteLoop.StreetHintWrongWay);
            Assert.AreEqual(CommuteLoop.StreetHintWrongWay, Loop.LastMessage, "越走越遠：提示往車站的反方向");

            // 走到玄關前：不再提示；「回家」對得到準心
            PlacePlayer(HomeStreetSpec.ApartmentEntranceSpot, HomeStreetSpec.ApartmentEntranceYaw + 180f);
            yield return Wait(1f);
            string before = Loop.LastMessage;
            yield return Wait(3f * CommuteLoop.StreetGuide.RepeatSeconds);
            Assert.AreEqual(before, Loop.LastMessage, "找到玄關之後就不再提示");
            Time.timeScale = 1f;
            Physics.SyncTransforms();
            LocationExit home = Loop.Exits.First(e => e.InteractableName == "回家");
            Assert.IsTrue(LocationAudit.CanAimAt(Root.Location.Walkable, home), "玄關的「回家」對得到準心");
            yield return Press("回家");
            Assert.AreEqual(CommutePhase.Elevator, Loop.Phase, "從自動門進去就是電梯");
        }
    }
}
