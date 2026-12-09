using System.Collections;
using System.Collections.Generic;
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
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 上車、下車（2026-12-10，使用者試玩：「列車來了，但按E無法正常上車…等列車來開車門後靠近按E沒反應 =&gt; 也許能設定直接走進去就好」）。
    /// 原因：列車進站後只有一道門的位置放了「上車」；改成停在可走區段的每一道門都有，而且面向開著的車門走到門前停一下就上（下）車。
    /// 這裡看住：每一道門都有、按哪一個都上得了車；面向車門走到門前會上車；背對、沿著月台走、站在兩道門中間、離門太遠都不會；
    /// 住家站面向開著的車門會下車，面向車廂的長邊不會，中途的站不會。真的 Boot 場景、真的通勤流程。
    /// </summary>
    public class BoardingWalkThroughPlayTests
    {
        const float Step = 1f / 30f;

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】boarding_" + System.Guid.NewGuid().ToString("N") + ".json");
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
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            LocationTestUtil.DestroyAllLocations();
        }

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        /// <summary>開始通勤：選一班她沒搭的準時班次（她不在、事件不會自動發生），沒有乘客，換到出發的月台，時間跳到列車到站。</summary>
        IEnumerator StartDayWithTheTrainAtThePlatform()
        {
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(Root.State.Seed, Root.State.Clock.Day);
            string pick = Loop.Timetable.Departures.First(d => hers == null || d.id != hers.id && d.period == DeparturePeriod.OnTime).id;
            Loop.StartDay(pick);
            Root.Passengers.SetTargetDensity(PassengerDensity.Empty);
            yield return WaitForSwitch();
            Root.Passengers.Clear();
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase);
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.IsTrue(Loop.TrainArrived);
        }

        List<LocationExit> Exits(string label) => Loop.Exits.Where(e => e != null && e.InteractableName == label).ToList();

        /// <summary>把玩家放到 position（地板上）、面向 look（水平方向）。</summary>
        void Place(Vector3 position, Vector3 look)
        {
            Root.Rig.PlaceAt(position, Quaternion.LookRotation(look, Vector3.up));
        }

        IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        /// <summary>等到車門（看得到的那一種）開好。</summary>
        IEnumerator WaitPlatformDoorsOpen()
        {
            PlatformTrain train = Root.Location.GetComponentInChildren<PlatformTrain>(true);
            Assert.IsNotNull(train, "月台上要掛著 PlatformTrain");
            for (int i = 0; i < 300 && train.DoorOpenness < 0.99f; i++) yield return null;
            Assert.GreaterOrEqual(train.DoorOpenness, 0.99f, "到站之後車門應該打開");
        }

        [UnityTest]
        public IEnumerator EveryOpenDoor_HasABoardingExit_AndTheFarthestOneBoardsToo()
        {
            yield return StartDayWithTheTrainAtThePlatform();
            List<LocationExit> exits = Exits("上車");
            List<float> doors = S.BoardingDoorZs();
            Assert.AreEqual(doors.Count, exits.Count, "停在可走區段的每一道門各一個「上車」（原本只有一個）");
            foreach (float z in doors)
                Assert.IsTrue(exits.Any(e => Mathf.Abs(e.transform.position.z - z) < 0.05f), $"z={z:F2} 的那道門沒有「上車」");
            foreach (LocationExit e in exits)
            {
                Assert.IsTrue(e.WalkThrough, "每一道門都可以直接走進去");
                Assert.AreEqual(exits[0].transform.position.x, e.transform.position.x, 1e-3f, "都在月台邊的同一條線上");
            }
            LocationExit far = exits.OrderByDescending(e => Mathf.Abs(e.transform.position.z - S.FromTrainPosition.z)).First();
            Assert.Greater(Mathf.Abs(far.transform.position.z - S.FromTrainPosition.z), 10f, "挑離原本那道門最遠的一道");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, far)).Accepted, "對準它按 E");
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase, "從最遠的那道門也上得了車");
        }

        [UnityTest]
        public IEnumerator WalkingUpToAnOpenDoor_FacingIt_Boards_ButPassingByDoesNot()
        {
            yield return StartDayWithTheTrainAtThePlatform();
            Time.captureDeltaTime = Step;
            yield return WaitPlatformDoorsOpen();

            float side = Mathf.Sign(S.FromTrainPosition.x);
            List<float> doors = S.BoardingDoorZs();
            float doorZ = doors.OrderByDescending(z => Mathf.Abs(z - S.FromTrainPosition.z)).First();
            var toTrain = new Vector3(side, 0f, 0f);
            var atDoor = new Vector3(side * (S.WalkableHalfWidth - 0.02f), 0f, doorZ);
            int wait = Mathf.CeilToInt(CommuteLoop.WalkThroughDwellSeconds / Step) + 20;

            Place(atDoor, -toTrain);
            yield return Frames(wait);
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase, "站在門前但背對車門：不會上車");

            Place(atDoor, Vector3.forward);
            yield return Frames(wait);
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase, "沿著月台邊走過門前（面向月台的長邊）：不會上車");

            float between = (doors[0] + doors[1]) / 2f;
            Assert.Greater(Mathf.Abs(between - doors[0]), 1.0f, "兩道門中間離門夠遠");
            Place(new Vector3(side * (S.WalkableHalfWidth - 0.02f), 0f, between), toTrain);
            yield return Frames(wait);
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase, "面向列車但站在兩道門中間（面前是車身）：不會上車");

            Place(new Vector3(side * (S.PlatformHalfWidth - S.QueueHeadFromEdge), 0f, doorZ), toTrain);
            yield return Frames(wait);
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase, "面向車門但還站在排隊的位置（離門一公尺多）：不會上車");

            Place(atDoor, toTrain);
            for (int i = 0; i < wait && Loop.Phase == CommutePhase.OriginPlatform && !Root.Locations.IsTransitioning; i++) yield return null;
            Time.captureDeltaTime = 0f;
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase, "面向開著的車門走到門前：上車");
        }

        [UnityTest]
        public IEnumerator AtTheHomeStation_FacingTheOpenDoor_Alights_ButFacingAlongTheCarOrAtOtherStopsDoesNot()
        {
            yield return StartDayWithTheTrainAtThePlatform();
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, Exits("上車")[0])).Accepted);
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase);
            Time.captureDeltaTime = Step;

            int side = TrainExteriorSpec.PlatformSide;
            float doorZ = TrainCarSpec.DoorCenters[1];
            var atDoor = new Vector3(side * (TrainCarSpec.DoorZoneHalfWidth - 0.02f), 0f, doorZ);
            var toDoor = new Vector3(side, 0f, 0f);
            int wait = Mathf.CeilToInt(CommuteLoop.WalkThroughDwellSeconds / Step) + 20;

            // 還在出發的那一站（門開著）：沒有「下車」，面向車門也不會下車
            Assert.IsEmpty(Exits("下車"), "出發的那一站沒有「下車」");
            Place(atDoor, toDoor);
            yield return Frames(wait);
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase, "不是住家站：面向車門不會下車");

            Time.captureDeltaTime = 0f;
            Loop.AdvanceMinutes(240);
            Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station);
            Assert.IsNotEmpty(Exits("下車"), "住家站有「下車」");
            Time.captureDeltaTime = Step;
            CarDoors doors = Root.Location.GetComponentInChildren<CarDoors>(true);
            Assert.IsNotNull(doors);
            for (int i = 0; i < 300 && doors.Openness < 0.99f; i++) yield return null;

            Place(atDoor, Vector3.forward);
            yield return Frames(wait);
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase, "站在門邊但面向車廂的長邊：不會下車");

            Place(new Vector3(-side * (TrainCarSpec.DoorZoneHalfWidth - 0.02f), 0f, doorZ), -toDoor);
            yield return Frames(wait);
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase, "面向另一側（沒開）的車門：不會下車");

            Place(atDoor, toDoor);
            for (int i = 0; i < wait && Loop.Phase == CommutePhase.Riding && !Root.Locations.IsTransitioning; i++) yield return null;
            Time.captureDeltaTime = 0f;
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase, "住家站面向開著的車門走到門前：下車");
        }
    }
}
