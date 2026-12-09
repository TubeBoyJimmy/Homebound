using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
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
using X = Homebound.Runtime.Locations.TrainExteriorSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 月台上的列車和車廂裡的門（M5）：真的 Boot 場景、真的通勤流程，時間用固定步進（Time.captureDeltaTime）推。
    /// 出發的月台（2026-12-09 改）：換地點的畫面淡入時列車已經在月台邊、原本的亮度 → 到月台時正在進站（14–17 m/s）→ 一路等減速（≤ 1.5 m/s²、只減不增）
    /// → 到站那一幀停在乘車位置 → 約 1 秒開門；看得到列車出現的那一刻時從全黑淡入（0.5 秒）；時間跳過去時直接停好、開著門，「上車」照樣按得下去。
    /// 住家站：下車後列車在背後開著門 → 關門 → 開走 → 月台邊沒有車。沒有通勤流程時沒有車。
    /// 車廂裡：行駛中門關著；到站時月台那一側打開、另一側不動；開車前關上；「下車」只在開門那一側；門外看得到月台；機廠車廂的門一直關著。
    /// 數量（三角形、Renderer、材質、即時燈）在預算內、來回進出不留東西、沒有任何文字元件。
    /// </summary>
    public class TrainOnPlatformPlayTests
    {
        const float Step = 1f / 30f;
        const string PlatformDefinitionPath = "Assets/Homebound/Content/Locations/StationPlatform/StationPlatform.asset";
        const string DepotDefinitionPath = "Assets/Homebound/Content/Locations/DepotCar/DepotCar.asset";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】train_" + System.Guid.NewGuid().ToString("N") + ".json");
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

        // ---- 共用的步驟 ----

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        /// <summary>對準出入口按 E（經過意圖路由器的「按壓」），然後等換地點。</summary>
        IEnumerator Press(string label)
        {
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」（{Loop.Phase}）");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exit)).Accepted);
            yield return WaitForSwitch();
        }

        /// <summary>開始通勤（不等換地點）：選一班她沒搭的準時班次（她不在、事件不會自動發生），車上沒有乘客，換到出發的月台。</summary>
        void BeginDay()
        {
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(Root.State.Seed, Root.State.Clock.Day);
            string pick = Loop.Timetable.Departures.First(d => hers == null || d.id != hers.id && d.period == DeparturePeriod.OnTime).id;
            Loop.StartDay(pick);
            Root.Passengers.SetTargetDensity(PassengerDensity.Empty);
        }

        /// <summary>開始通勤，等換到出發的月台。</summary>
        IEnumerator StartDay()
        {
            BeginDay();
            yield return WaitForSwitch();
            Root.Passengers.Clear();
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase);
        }

        /// <summary>時間跳到到站、按「上車」，到車廂（出發的那一站，停在站上）。</summary>
        IEnumerator Board()
        {
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.IsTrue(Loop.TrainArrived);
            yield return Press("上車");
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase);
            Assert.IsTrue(Loop.AtStation, "剛上車時還停在出發的那一站");
        }

        PlatformTrain Train()
        {
            PlatformTrain train = Root.Location.GetComponentInChildren<PlatformTrain>(true);
            Assert.IsNotNull(train, "月台上要掛著 PlatformTrain");
            return train;
        }

        CarDoors Doors()
        {
            CarDoors doors = Root.Location.GetComponentInChildren<CarDoors>(true);
            Assert.IsNotNull(doors, "營運中的車廂要掛著 CarDoors");
            return doors;
        }

        /// <summary>固定步進往前走，直到 until 成立或過了 seconds 秒（遊戲時間）。</summary>
        static IEnumerator Advance(float seconds, System.Func<bool> until = null)
        {
            float start = Time.time;
            while (Time.time - start < seconds && (until == null || !until())) yield return null;
        }

        // ---- 2. 進站的時間線 ----

        /// <summary>進站的速度、減速度的上限（交辦的人 2026-12-09 定的：初速 14–17 m/s、減速度 ≤ 1.5 m/s²）。</summary>
        const float MinApproachSpeed = 14f;
        const float MaxApproachSpeed = 17f;
        const float MaxApproachDeceleration = 1.5f;

        [UnityTest]
        public IEnumerator OriginPlatform_TrainIsAlreadyComingInWhenYouArrive_SlowsDownEvenly_StopsOnTime_ThenOpensTheDoorsInAboutASecond()
        {
            // 換地點的過程也要看（不用 StartDay，它會等到換完）：畫面淡入的時候，列車已經在月台邊進站、是原本的亮度（不是從全黑、從看不見的地方冒出來）
            BeginDay();
            int seenWhileFadingIn = 0;
            float lastDistance = float.MaxValue, lastSpeed = float.MaxValue;
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline)
            {
                PlatformTrain fading = Root.Location != null && Root.Location.Id == CommuteLoop.PlatformId
                    ? Root.Location.GetComponentInChildren<PlatformTrain>(true) : null;
                if (fading != null && fading.IsVisible)
                {
                    seenWhileFadingIn++;
                    Assert.AreEqual(PlatformTrain.TrainState.Approaching, fading.State, "淡入的時候列車正在進站");
                    Assert.AreEqual(1f, fading.Materials.Brightness, 1e-4f, "畫面淡入的時候列車已經是原本的亮度（不是從全黑冒出來）");
                    Assert.That(fading.Speed, Is.InRange(MinApproachSpeed, MaxApproachSpeed), $"淡入的時候 {fading.Speed:F2} m/s");
                    Assert.LessOrEqual(fading.Speed, lastSpeed + 1e-4f, "速度只減不增");
                    Assert.LessOrEqual(fading.DistanceToStop, lastDistance + 1e-3f, "一直往乘車位置靠近");
                    lastDistance = fading.DistanceToStop;
                    lastSpeed = fading.Speed;
                }
                yield return null;
            }
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
            Root.Passengers.Clear();
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase);
            Assert.Greater(seenWhileFadingIn, 0, "畫面淡入的時候列車已經在月台邊");

            // 到月台（淡入結束）：列車已經在、正在靠近，14–17 m/s，車頭在停車位置前約 90–100 公尺；接上通勤的時間（不比它慢，到站時一定停好）
            PlatformTrain train = Train();
            float secondsLeft = Loop.SecondsUntilTrain;
            Assert.IsTrue(train.IsVisible, "到月台時列車已經在月台邊");
            Assert.AreEqual(PlatformTrain.TrainState.Approaching, train.State, "到月台時正在進站");
            Assert.That(train.Speed, Is.InRange(MinApproachSpeed, MaxApproachSpeed), $"到月台時 {train.Speed:F2} m/s");
            Assert.That(train.DistanceToStop, Is.InRange(85f, 100f), $"到月台時車頭離停車位置 {train.DistanceToStop:F1} 公尺");
            Assert.LessOrEqual(train.DistanceToStop, X.ApproachRemaining(secondsLeft) + 0.01f, "不比通勤的時間慢");
            Assert.AreEqual(1f, train.Materials.Brightness, 1e-4f);
            Assert.AreEqual(X.TrackX, train.Body.position.x, 1e-3f, "在 2 號線（月台的 +X 側）");
            Debug.Log($"到月台（換地點淡入結束）：離到站 {secondsLeft:F2} 秒，車頭離停車位置 {train.DistanceToStop:F2} 公尺、{train.Speed:F2} m/s（淡入中看到 {seenWhileFadingIn} 幀）");

            Time.captureDeltaTime = Step;
            lastDistance = train.DistanceToStop;
            lastSpeed = train.Speed;
            float maxDeceleration = 0f, stoppedEarly = 0f;
            int frames = 0;
            while (!Loop.TrainArrived && frames < 30 * 30)
            {
                yield return null;
                frames++;
                if (Loop.TrainArrived) break;
                float distance = train.DistanceToStop, speed = train.Speed;
                Assert.IsTrue(train.IsVisible, "進站中一直看得到");
                Assert.LessOrEqual(distance, lastDistance + 1e-3f, "一直往乘車位置靠近");
                Assert.LessOrEqual(speed, lastSpeed + 1e-4f, $"速度只減不增（{lastSpeed:F3} → {speed:F3}）");
                Assert.LessOrEqual(speed, MaxApproachSpeed);
                float deceleration = (lastSpeed - speed) / Time.deltaTime;
                maxDeceleration = Mathf.Max(maxDeceleration, deceleration);
                Assert.LessOrEqual(deceleration, MaxApproachDeceleration + 1e-3f, $"減速度 {deceleration:F3} m/s²");
                Assert.AreEqual(speed * speed / (2f * X.ApproachDeceleration), distance, 0.01f, "等減速：v² = 2 × 減速度 × 距離（位置和速度對得上，沒有跳）");
                Assert.Greater(distance, -1e-3f, "不會開過頭");
                Assert.AreEqual(0f, train.DoorOpenness, "進站中門關著");
                Assert.AreEqual(X.TrackX, train.Body.position.x, 1e-3f, "在 2 號線（月台的 +X 側）");
                if (train.State == PlatformTrain.TrainState.Waiting) stoppedEarly += Time.deltaTime;
                lastDistance = distance;
                lastSpeed = speed;
            }
            Assert.IsTrue(Loop.TrainArrived, "時間到了電車自己進站");
            Assert.AreEqual(0f, train.DistanceToStop, 0.05f, "TrainArrived 變 true 的那一幀，列車在停車位置");
            Assert.AreEqual(0f, train.Speed, 1e-4f);
            Assert.LessOrEqual(stoppedEarly, 0.35f, $"到站那一刻剛好停住（只早了 {stoppedEarly:F3} 秒停好）");
            Debug.Log($"進站：最大減速度 {maxDeceleration:F3} m/s²，比到站早 {stoppedEarly:F3} 秒停好");
            Assert.IsTrue(Loop.Exits.Any(e => e != null && e.InteractableName == "上車"), "「上車」不等動畫，到站的那一刻就有");

            float t0 = Time.time;
            yield return Advance(3f, () => train.DoorOpenness >= 1f);
            float opened = Time.time - t0;
            Assert.AreEqual(1f, train.DoorOpenness, "門開了");
            Assert.That(opened, Is.InRange(X.DoorOpenSeconds - 0.1f, 1.25f), $"門在約 1 秒內打開（{opened:F2} 秒）");
            // 開著的門對上地上的乘車位置：每節開門的車，往 ±Z 滑的門板各滑開半個門寬
            foreach (Transform leaves in train.DoorLeafGroups)
                Assert.AreEqual(X.DoorOpenDistance, Mathf.Abs(leaves.localPosition.z), 1e-3f, "門板滑開半個門寬");
            Time.captureDeltaTime = 0f;
            yield return Press("上車");
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase);
        }

        // ---- 3. 時間跳過去 ----

        [UnityTest]
        public IEnumerator TimeJumpsPastTheArrival_TrainIsAlreadyStoppedWithTheDoorsOpen_AndBoardingWorksAtOnce()
        {
            yield return StartDay();
            PlatformTrain train = Train();
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            Assert.IsTrue(Loop.TrainArrived);
            yield return null;
            Assert.IsTrue(train.IsVisible, "跳過去之後列車在月台邊");
            Assert.AreEqual(PlatformTrain.TrainState.Stopped, train.State);
            Assert.AreEqual(0f, train.DistanceToStop, 0.05f, "直接停在停車位置，不在半路");
            Assert.AreEqual(1f, train.DoorOpenness, "門直接開著，不慢慢補播");
            Assert.IsTrue(train.AlongsidePlatform);

            // 按「上車」：畫面淡出的時候，列車還停在那裡、門開著（不會在你眼前突然消失）
            LocationExit board = Loop.Exits.First(e => e != null && e.InteractableName == "上車");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, board)).Accepted, "「上車」馬上按得下去");
            int fading = 0;
            for (int i = 0; i < 120 && train != null && Root.Locations.IsTransitioning; i++)
            {
                Assert.IsTrue(train.IsVisible, "淡出的時候列車還在");
                Assert.AreEqual(1f, train.DoorOpenness, "淡出的時候門還開著");
                fading++;
                yield return null;
            }
            Assert.Greater(fading, 0, "有淡出的過程");
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase, "照樣換到車廂");
            Assert.AreEqual(CommuteLoop.CarId, Root.Location.Id);
        }

        [UnityTest]
        public IEnumerator TimeJumpsWhileTheTrainIsStillComingIn_ItSnapsToTheStopWithTheDoorsOpen()
        {
            yield return StartDay();
            PlatformTrain train = Train();
            Time.captureDeltaTime = Step;
            yield return Advance(20f, () => train.IsVisible && train.DistanceToStop < X.ApproachDistance / 2f);
            Assert.IsTrue(train.IsVisible && train.DistanceToStop > 10f, "還在半路上");
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return null;
            Assert.AreEqual(0f, train.DistanceToStop, 0.05f, "跳到停好的位置");
            Assert.AreEqual(1f, train.DoorOpenness, "門直接開著");
        }

        [UnityTest]
        public IEnumerator WhenYouCanSeeItAppear_TheTrainFadesInFromBlack_InHalfASecond()
        {
            yield return StartDay();
            PlatformTrain train = Train();
            // 換地點已經結束、畫面亮著：這時才出現的列車（例如時間被往回設）看得到出現的那一刻，要從全黑淡入。
            // 不經過換地點、在月台上多掛一列【自動測試】的列車來看它出現的樣子
            PlatformTrain extra = PlatformTrain.Attach(Root.Location.transform);
            extra.gameObject.name = "【自動測試】PlatformTrain";
            try
            {
                yield return null;
                Assert.IsTrue(extra.IsVisible, "正在進站的時間：一出現就在月台邊");
                Assert.AreEqual(PlatformTrain.TrainState.Approaching, extra.State);
                Assert.Less(extra.Materials.Brightness, 0.1f, "看得到出現的那一刻：從全黑開始");
                Assert.AreEqual(X.ApproachRemaining(Loop.SecondsUntilTrain), extra.DistanceToStop, 0.05f, "位置照通勤的時間（不在換地點，不多算淡入的時間）");

                Time.captureDeltaTime = Step;
                float t0 = Time.time, last = extra.Materials.Brightness;
                while (extra.Materials.Brightness < 1f && Time.time - t0 < 2f)
                {
                    yield return null;
                    Assert.GreaterOrEqual(extra.Materials.Brightness, last, "越來越亮");
                    last = extra.Materials.Brightness;
                }
                float took = Time.time - t0;
                Assert.AreEqual(1f, extra.Materials.Brightness, 1e-4f, "淡入完成");
                Assert.That(took, Is.InRange(X.AppearFadeSeconds - 0.1f, X.AppearFadeSeconds + 0.1f), $"從全黑淡入 {took:F2} 秒");
                Assert.AreEqual(1f, train.Materials.Brightness, 1e-4f, "原本那一列（換地點時就在）一直是原本的亮度");
            }
            finally
            {
                Time.captureDeltaTime = 0f;
                if (extra != null) Object.Destroy(extra.gameObject);
            }
        }

        // ---- 4. 住家站 ----

        [UnityTest]
        public IEnumerator HomePlatform_TrainIsBehindYouWithTheDoorsOpen_ThenClosesAndLeaves_AndTheEdgeIsEmpty()
        {
            yield return StartDay();
            yield return Board();
            Loop.AdvanceMinutes(240);
            Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station);
            yield return Press("下車");
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase);
            yield return null;

            PlatformTrain train = Train();
            Assert.IsTrue(train.IsVisible, "下車時列車停在月台邊");
            Assert.AreEqual(0f, train.DistanceToStop, 0.05f);
            Assert.AreEqual(1f, train.DoorOpenness, "開著門");
            Transform player = Root.PlayerController.transform;
            Vector3 toTrack = new Vector3(X.TrackX, player.position.y, player.position.z) - player.position;
            Assert.Less(Vector3.Dot(player.forward, toTrack), 0f, "列車在你背後");
            Assert.Less(Mathf.Abs(player.position.z - X.StopDoorZs().OrderBy(z => Mathf.Abs(z - player.position.z)).First()), 0.05f, "你站在一道開著的車門前");

            Time.captureDeltaTime = Step;
            float t0 = Time.time;
            yield return Advance(20f, () => train.DoorOpenness < 1f);
            float closingAt = Time.time - t0;
            Assert.That(closingAt, Is.InRange(X.HomeDoorsOpenSeconds - 0.5f, X.HomeDoorsOpenSeconds + 1f), $"過幾秒才關門（{closingAt:F2} 秒）");
            Assert.AreEqual(PlatformTrain.TrainState.Stopped, train.State, "關門時還沒開");
            yield return Advance(5f, () => train.State == PlatformTrain.TrainState.Departing);
            Assert.AreEqual(PlatformTrain.TrainState.Departing, train.State, "關好門之後開走");
            Assert.AreEqual(0f, train.DoorOpenness, "開走時門是關的");
            float z0 = train.HeadFrontZ;
            yield return Advance(3f);
            Assert.Less(train.HeadFrontZ, z0 - 1f, "往 -Z 開走");
            Assert.Greater(train.Speed, 0f, "加速中");
            yield return Advance(40f, () => !train.AlongsidePlatform);
            Assert.IsFalse(train.AlongsidePlatform, $"開走之後月台邊沒有車（車尾在 z = {train.TailEndZ:F1}）");
            yield return Advance(60f, () => !train.IsVisible);
            Assert.IsFalse(train.IsVisible, "開進遠方之後整列車拿掉");
            Assert.AreEqual(PlatformTrain.TrainState.Gone, train.State);
            yield return Advance(1f);
            Assert.IsFalse(train.IsVisible, "開走了就不會再回來");
        }

        // ---- 5. 沒有通勤流程 ----

        [UnityTest]
        public IEnumerator WithoutTheCommute_ThePlatformHasNoTrain_AndNothingIsBuilt()
        {
            Assert.AreEqual(CommutePhase.Off, Loop.Phase, "Boot 場景是沙盒，沒有通勤流程");
            LocationDefinition platform = Root.Content.FindLocation(CommuteLoop.PlatformId);
            Assert.IsTrue(Root.Locations.TryEnter(platform, LocationRoot.DefaultSpawnId, out string why), why);
            yield return WaitForSwitch();
            yield return Advance(1f);
            PlatformTrain train = Train();
            Assert.IsFalse(train.IsVisible, "除錯直接換到月台：沒有車");
            Assert.IsNull(train.Body, "沒有通勤流程時什麼都不建");
            Assert.AreEqual(PlatformTrain.TrainState.None, train.State);

            // 單獨建月台（沒有 GameRoot）：一樣沒有車、沒有錯誤
            LocationTestUtil.ClearScene();
            var definition = LocationTestUtil.LoadAsset<LocationDefinition>(PlatformDefinitionPath);
            LocationRoot root = LocationTestUtil.BuildStandalone<StationPlatformLocation>(definition: definition);
            for (int i = 0; i < 5; i++) yield return null;
            PlatformTrain standalone = root.GetComponentInChildren<PlatformTrain>(true);
            Assert.IsNotNull(standalone);
            Assert.IsNull(standalone.Body, "單獨建的月台：沒有車");
            Assert.AreEqual(0, standalone.GetComponentsInChildren<Renderer>(true).Length);
            LogAssert.NoUnexpectedReceived();
        }

        // ---- 6. 車廂裡的門 ----

        /// <summary>這一側的固定門板（不會開的那一側）的位置。</summary>
        static List<Vector3> FixedLeafPositions(Transform car, string side)
        {
            return car.Find(side).GetComponentsInChildren<Transform>().Where(t => t.name == "DoorLeaf" || t.name == "DoorGlass").Select(t => t.position).ToList();
        }

        [UnityTest]
        public IEnumerator CarDoors_ClosedWhileRunning_OpenOnThePlatformSideAtStations_CloseBeforeLeaving()
        {
            yield return StartDay();
            yield return Board();
            CarDoors doors = Doors();
            Transform car = Root.Location.GetComponentInChildren<TrainCarLocation>().Car.transform;
            string platformSide = X.PlatformSide > 0 ? "SideRight" : "SideLeft";
            string otherSide = X.PlatformSide > 0 ? "SideLeft" : "SideRight";
            Assert.IsNotNull(doors.LeavesMinusZ);
            Assert.IsTrue(doors.LeavesMinusZ.IsChildOf(car.Find(platformSide)), "會動的門板在月台那一側");
            List<Vector3> fixedLeaves = FixedLeafPositions(car, otherSide);
            Assert.AreEqual(2 * TrainCarSpec.DoorsPerSide * 5, fixedLeaves.Count, "另一側照原本的樣子：每道門兩片固定的門板");
            Assert.AreEqual(0, car.Find(platformSide).GetComponentsInChildren<Transform>().Count(t => t.name == "DoorLeaf"), "月台那一側沒有固定的門板");

            yield return null;
            Assert.AreEqual(1f, doors.Openness, "剛上車（停在出發的那一站）：門開著");
            Assert.IsTrue(doors.PlatformStopped, "門外是停好的月台");

            Time.captureDeltaTime = Step;
            // 開車前關上
            float lastOpen = 1f;
            while (Loop.AtStation)
            {
                lastOpen = doors.Openness;
                yield return null;
            }
            Assert.AreEqual(0f, lastOpen, 1e-4f, "開車前門已經關好");
            Assert.AreEqual(0f, doors.Openness);

            // 行駛中關著；下一站到站時月台那一側打開
            bool sawStoppedBeforeOpen = false;
            int frames = 0;
            while (!Loop.AtStation && frames++ < 30 * 60)
            {
                Assert.AreEqual(0f, doors.Openness, "行駛中門關著");
                yield return null;
            }
            Assert.IsTrue(Loop.AtStation, "到了下一站");
            Assert.AreNotEqual(Loop.Plan.HomeStation, Loop.Station, "這個測試要看中間的站");
            float arrivedAt = Time.time;
            while (Loop.AtStation && doors.Openness < 1f && Time.time - arrivedAt < 5f)
            {
                if (doors.Openness > 0f && doors.PlatformStopped) sawStoppedBeforeOpen = true;
                Assert.IsTrue(doors.Openness == 0f || doors.PlatformStopped, "月台停好之後才開門");
                yield return null;
            }
            Assert.AreEqual(1f, doors.Openness, $"到站後門打開（{Time.time - arrivedAt:F2} 秒）");
            Assert.IsTrue(sawStoppedBeforeOpen);
            Assert.AreEqual(X.DoorOpenDistance, -doors.LeavesMinusZ.localPosition.z, 1e-3f, "往 −Z 那一組滑開半個門寬");
            Assert.AreEqual(X.DoorOpenDistance, doors.LeavesPlusZ.localPosition.z, 1e-3f, "往 +Z 那一組滑開半個門寬");
            CollectionAssert.AreEqual(fixedLeaves, FixedLeafPositions(car, otherSide), "另一側的門不動");

            // 門開著時走不出車外（可走範圍不變）
            foreach (float door in TrainCarSpec.DoorCenters)
            {
                Vector3 clamped = Root.Location.Walkable.Clamp(new Vector3(0f, 0f, door), new Vector3(X.PlatformSide * 3f, 0f, door));
                Assert.LessOrEqual(Mathf.Abs(clamped.x), TrainCarSpec.HalfWidth - 0.2f, "走到門口就停住，出不去");
            }

            // 開車前又關上
            lastOpen = 1f;
            while (Loop.AtStation)
            {
                lastOpen = doors.Openness;
                yield return null;
            }
            Assert.AreEqual(0f, lastOpen, 1e-4f, "這一站開車前門也關好了");
            Time.captureDeltaTime = 0f;

            // 住家站：「下車」只在開門的那一側
            Loop.AdvanceMinutes(240);
            Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station);
            List<LocationExit> exits = Loop.Exits.Where(e => e != null && e.InteractableName == "下車").ToList();
            Assert.AreEqual(TrainCarSpec.DoorsPerSide, exits.Count, "每道會開的門一個「下車」");
            foreach (LocationExit exit in exits)
                Assert.AreEqual(X.PlatformSide, (int)Mathf.Sign(Root.Location.transform.InverseTransformPoint(exit.transform.position).x), "「下車」只在開門的那一側");
            Time.captureDeltaTime = Step;
            yield return Advance(6f, () => doors.Openness >= 1f);
            Assert.AreEqual(1f, doors.Openness, "住家站門打開");
            yield return Advance(10f);
            Assert.AreEqual(1f, doors.Openness, "住家站等你下車，門一直開著");
            Time.captureDeltaTime = 0f;

            // 按「下車」：畫面淡出的時候門還開著、門外的月台還在（不會在你眼前突然關上）
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exits[0])).Accepted);
            int fading = 0;
            for (int i = 0; i < 120 && doors != null && Root.Locations.IsTransitioning; i++)
            {
                Assert.AreEqual(1f, doors.Openness, "淡出的時候門還開著");
                Assert.IsTrue(doors.PlatformStopped, "淡出的時候門外的月台還在");
                fading++;
                yield return null;
            }
            Assert.Greater(fading, 0, "有淡出的過程");
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase);
        }

        [UnityTest]
        public IEnumerator WithoutTheCommute_CarDoorsStayClosed_AndTheDepotCarKeepsItsFixedDoors()
        {
            Assert.AreEqual(CommutePhase.Off, Loop.Phase);
            LocationTestUtil.ClearScene();
            LocationRoot car = LocationTestUtil.BuildStandalone<TrainCarLocation>();
            yield return null;
            yield return null;
            CarDoors doors = car.GetComponentInChildren<CarDoors>();
            Assert.IsNotNull(doors);
            Assert.AreEqual(0f, doors.Openness, "沒有通勤流程：門關著");
            Assert.IsFalse(doors.PlatformInView, "沒有停站，門外沒有月台");
            Object.DestroyImmediate(car.gameObject);

            var definition = LocationTestUtil.LoadAsset<LocationDefinition>(DepotDefinitionPath);
            LocationRoot depot = LocationTestUtil.BuildStandalone<TrainCarLocation>(b => b.Configure(20261205, depot: true), definition);
            yield return null;
            Assert.IsNull(depot.GetComponentInChildren<CarDoors>(true), "機廠的車廂不掛開關門的元件");
            Assert.IsNull(depot.GetComponentInChildren<StationSetPiece>(true), "機廠沒有月台佈景");
            Transform depotCar = depot.transform.Find("TrainCar");
            foreach (string side in new[] { "SideLeft", "SideRight" })
            {
                Transform group = depotCar.Find(side);
                Assert.AreEqual(2 * TrainCarSpec.DoorsPerSide * 4, group.GetComponentsInChildren<Transform>().Count(t => t.name == "DoorLeaf"), $"{side}：兩片固定的門板（照原本的樣子）");
                Assert.AreEqual(0, group.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("DoorLeaves")), $"{side}：沒有會動的門板");
            }
        }

        // ---- 7. 門外看得到月台 ----

        /// <summary>從 eye 看向 target，算一張 w × h 的小圖（線性的 0–1），回傳門洞範圍裡的像素。</summary>
        static List<Color> RenderDoorway(Camera cam, Vector3 eye, Vector3 target, Bounds doorway, out int total)
        {
            const int w = 96, h = 72;
            Transform t = cam.transform;
            Vector3 savedPos = t.position;
            Quaternion savedRot = t.rotation;
            float savedFov = cam.fieldOfView;
            float savedAspect = cam.aspect;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                t.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
                cam.fieldOfView = 70f;
                cam.aspect = (float)w / h;
                var request = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                }
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                read.Apply();
                // 門洞（車內這一面的開口）投影到畫面上的範圍，往內縮一點避開門框
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
                foreach (float x in new[] { doorway.min.x, doorway.max.x })
                    foreach (float y in new[] { doorway.min.y, doorway.max.y })
                        foreach (float z in new[] { doorway.min.z, doorway.max.z })
                        {
                            Vector3 v = cam.WorldToViewportPoint(new Vector3(x, y, z));
                            min = Vector2.Min(min, v);
                            max = Vector2.Max(max, v);
                        }
                var pixels = new List<Color>();
                int x0 = Mathf.Clamp(Mathf.CeilToInt(min.x * w) + 2, 0, w), x1 = Mathf.Clamp(Mathf.FloorToInt(max.x * w) - 2, 0, w);
                int y0 = Mathf.Clamp(Mathf.CeilToInt(min.y * h) + 2, 0, h), y1 = Mathf.Clamp(Mathf.FloorToInt(max.y * h) - 2, 0, h);
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                        pixels.Add(read.GetPixel(x, y));
                total = pixels.Count;
                return pixels;
            }
            finally
            {
                t.SetPositionAndRotation(savedPos, savedRot);
                cam.fieldOfView = savedFov;
                cam.aspect = savedAspect;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(read);
            }
        }

        static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        static float MeanDifference(List<Color> a, List<Color> b)
        {
            float sum = 0f;
            for (int i = 0; i < a.Count; i++) sum += Mathf.Abs(Luminance(a[i]) - Luminance(b[i]));
            return a.Count > 0 ? sum / a.Count : 0f;
        }

        /// <summary>兩張圖裡亮度差超過 0.04 的像素有幾個。</summary>
        static int Changed(List<Color> a, List<Color> b)
        {
            int count = 0;
            for (int i = 0; i < a.Count; i++)
                if (Mathf.Abs(Luminance(a[i]) - Luminance(b[i])) > 0.04f) count++;
            return count;
        }

        [UnityTest]
        public IEnumerator DoorView_AtAStation_ShowsTheStillPlatform_NotBlackNorTheRunningScenery()
        {
            yield return StartDay();
            yield return Board();
            Root.Passengers.Clear();
            CarDoors doors = Doors();
            yield return null;
            Assert.AreEqual(1f, doors.Openness, "停在站上，門開著");
            Transform location = Root.Location.transform;
            float door = TrainCarSpec.DoorCenters[1];
            Vector3 eye = location.TransformPoint(new Vector3(0f, LocationAudit.EyeHeight, door));
            Vector3 target = location.TransformPoint(new Vector3(X.PlatformSide * 2f, 1.0f, door));
            var doorway = new Bounds(location.TransformPoint(new Vector3(X.PlatformSide * TrainCarSpec.HalfWidth, TrainCarSpec.DoorHeight / 2f, door)),
                new Vector3(0.01f, TrainCarSpec.DoorHeight, TrainCarSpec.DoorWidth));
            Camera cam = Root.Rig.Camera;
            Assert.IsNotNull(cam);

            List<Color> atStation = RenderDoorway(cam, eye, target, doorway, out int count);
            Assert.Greater(count, 300, "門洞在畫面上夠大");
            int lit = atStation.Count(c => Luminance(c) > 0.12f);
            int tactile = atStation.Count(c => c.r > 0.45f && c.g > 0.32f && c.b < 0.25f && c.r > c.b + 0.25f);
            Debug.Log($"門外（停站）：門洞 {count} 個像素，亮的 {lit} 個、警示磚的黃色 {tactile} 個");
            Assert.Greater(lit, count / 3, $"門外不是黑的：亮的像素 {lit} / {count}");
            Assert.Greater(tactile, 3, $"看得到月台的黃色警示磚（{tactile} 個像素）");

            Time.captureDeltaTime = Step;
            yield return Advance(0.5f);
            List<Color> later = RenderDoorway(cam, eye, target, doorway, out _);
            float still = MeanDifference(atStation, later);
            int stillChanged = Changed(atStation, later);
            Assert.Less(still, 0.01f, $"停站時門外不動（半秒前後的平均差 {still:F4}）");
            Assert.LessOrEqual(stillChanged, count / 100, $"停站時門外不動（半秒前後變了的像素 {stillChanged} 個）");

            // 對照：讓門一直開著、把月台佈景收起來，開車之後看到的是會動的窗外景色
            doors.enabled = false;
            doors.SetPiece.Shown = false;
            Root.Location.GetComponentInChildren<WindowScenery>().SetTracksideVisible(X.PlatformSide, true);
            yield return Advance(15f, () => !Loop.AtStation);
            Assert.IsFalse(Loop.AtStation, "開車了");
            yield return Advance(2f);
            List<Color> running = RenderDoorway(cam, eye, target, doorway, out _);
            yield return Advance(0.3f);
            List<Color> running2 = RenderDoorway(cam, eye, target, doorway, out _);
            int movingChanged = Changed(running, running2);
            float differs = MeanDifference(atStation, running);
            int runningTactile = running.Count(c => c.r > 0.45f && c.g > 0.32f && c.b < 0.25f && c.r > c.b + 0.25f);
            int runningLit = running.Count(c => Luminance(c) > 0.12f);
            Debug.Log($"對照（行駛中、沒有月台）：0.3 秒前後變了的像素 {movingChanged} 個，和停站時的平均差 {differs:F4}，亮的 {runningLit} 個、黃色 {runningTactile} 個");
            Assert.Greater(movingChanged, stillChanged, "對照組：行駛中的窗外景色在動（停站時不動）");
            Assert.Greater(differs, 0.05f, "停站時門外看到的不是行駛中的景色");
            Assert.AreEqual(0, runningTactile, "對照組看不到月台");
            Assert.Greater(lit, runningLit * 2, "停站時門外比行駛中的夜景亮得多（月台有燈）");
        }

        // ---- 8. 數量和資源、9. 沒有文字 ----

        static int Triangles(Renderer r)
        {
            Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
            int count = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) count += (int)mesh.GetIndexCount(s) / 3;
            return count;
        }

        static void AssertNoText(Transform root, string what)
        {
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                Assert.IsFalse(type.Contains("Text") || type.Contains("TMP"), $"{c.name} 上有文字元件 {type}：{what}不能有任何文字");
            }
        }

        [UnityTest]
        public IEnumerator Budgets_NoTextAnywhere_AndGoingInAndOutLeavesNothingBehind()
        {
            yield return StartDay();
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return null;
            PlatformTrain train = Train();
            Assert.IsTrue(train.IsVisible);

            // 每節車：三角形 ≤ 6,000、Renderer ≤ 4（會動的門另外算）；整列車：新的材質 ≤ 6、沒有即時燈、沒有碰撞體
            var report = new List<string>();
            int totalTriangles = 0, totalRenderers = 0;
            foreach (Transform car in train.Cars)
            {
                MeshRenderer[] all = car.GetComponentsInChildren<MeshRenderer>(true);
                MeshRenderer[] body = all.Where(r => !r.name.StartsWith("DoorLeaves")).ToArray();
                MeshRenderer[] leaves = all.Where(r => r.name.StartsWith("DoorLeaves")).ToArray();
                int bodyTriangles = body.Sum(Triangles), leafTriangles = leaves.Sum(Triangles);
                report.Add($"{car.name}：三角形 {bodyTriangles}（門板另外 {leafTriangles}）、Renderer {body.Length}＋門 {leaves.Length}");
                Assert.LessOrEqual(bodyTriangles, 6000, $"{car.name} 的三角形");
                Assert.LessOrEqual(bodyTriangles + leafTriangles, 6000, $"{car.name} 連門板的三角形");
                Assert.LessOrEqual(body.Length, 4, $"{car.name} 的 Renderer");
                Assert.LessOrEqual(leaves.Length, 2, $"{car.name} 會動的門最多兩組");
                totalTriangles += bodyTriangles + leafTriangles;
                totalRenderers += all.Length;
            }
            List<Material> materials = train.Body.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().ToList();
            report.Add($"整列車：三角形 {totalTriangles}、Renderer {totalRenderers}、材質 {materials.Count}");
            Debug.Log("列車的數量：" + string.Join("；", report));
            Assert.LessOrEqual(materials.Count, 6, "整列車新增的材質");
            Assert.AreEqual(0, train.GetComponentsInChildren<Light>(true).Length, "不新增即時的燈");
            Assert.AreEqual(0, train.GetComponentsInChildren<Collider>(true).Length, "列車沒有碰撞體");
            AssertNoText(train.transform, "列車");
            foreach (Object asset in train.OwnedAssets) Assert.IsNotNull(asset);

            yield return Press("上車");
            CarDoors doors = Doors();
            StationSetPiece piece = doors.SetPiece;
            MeshRenderer[] pieceRenderers = piece.GetComponentsInChildren<MeshRenderer>(true);
            int pieceTriangles = pieceRenderers.Sum(Triangles);
            Debug.Log($"門外的月台佈景：三角形 {pieceTriangles}、Renderer {pieceRenderers.Length}、材質 {pieceRenderers.SelectMany(r => r.sharedMaterials).Distinct().Count()}");
            Assert.LessOrEqual(pieceTriangles, 1500, "月台佈景的三角形");
            Assert.LessOrEqual(pieceRenderers.Length, 2, "月台佈景的 Renderer");
            Assert.AreEqual(0, piece.GetComponentsInChildren<Light>(true).Length, "月台佈景沒有即時燈");
            Assert.AreEqual(0, piece.GetComponentsInChildren<Collider>(true).Length, "月台佈景沒有碰撞體");
            AssertNoText(piece.transform, "月台佈景");

            // 進出月台（列車出現）、車廂（門外的月台）各再兩次：材質、貼圖、網格的數量不能增加。
            // 先暖身一輪再開始量：有模型的主專案裡，第二次回到月台時角色模型的一個材質會多一份（只有那一次，之後不再增加；
            // 2026-12-09 逐步量過：6 → 7 → 7，和列車、乘客都無關）。量的是穩定之後的兩輪。
            yield return GoAnotherDay();
            int before = CountAssets();
            Dictionary<string, int> beforeAssets = AssetCounts();
            for (int round = 0; round < 2; round++) yield return GoAnotherDay();
            yield return null;
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回進出月台、車廂兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個；多出來的：{DescribeNewAssets(beforeAssets)}");
        }

        static IEnumerable<Object> AllAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Cast<Object>()
                .Concat(Resources.FindObjectsOfTypeAll<Texture2D>())
                .Concat(Resources.FindObjectsOfTypeAll<Mesh>());
        }

        /// <summary>每一種「型別＋名稱」現在有幾個。</summary>
        static Dictionary<string, int> AssetCounts()
        {
            return AllAssets().GroupBy(o => $"{o.GetType().Name}「{o.name}」").ToDictionary(g => g.Key, g => g.Count());
        }

        /// <summary>失敗時說清楚哪一種東西變多了（型別、名稱、多幾個），才分得出是沒刪乾淨還是別的系統的快取。</summary>
        static string DescribeNewAssets(Dictionary<string, int> before)
        {
            return string.Join("、", AssetCounts()
                .Select(pair => (pair.Key, extra: pair.Value - (before.TryGetValue(pair.Key, out int had) ? had : 0)))
                .Where(x => x.extra > 0).Select(x => $"{x.Key} 多 {x.extra} 個（{WhoUses(x.Key)}）").Take(40));
        }

        /// <summary>這個名稱的材質，每一個各被誰用著（Renderer 的路徑）；沒有人用的就是沒刪乾淨的。</summary>
        static string WhoUses(string key)
        {
            Renderer[] renderers = Resources.FindObjectsOfTypeAll<Renderer>();
            var parts = new List<string>();
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>().Where(m => $"Material「{m.name}」" == key))
            {
                List<string> users = renderers.Where(r => r.sharedMaterials.Contains(m)).Select(PathOf).Take(3).ToList();
                parts.Add(users.Count == 0 ? "沒有人用" : string.Join("｜", users));
            }
            return string.Join("；", parts);
        }

        static string PathOf(Component c)
        {
            var names = new List<string>();
            for (Transform t = c.transform; t != null; t = t.parent) names.Add(t.name);
            names.Reverse();
            return string.Join("/", names.Skip(System.Math.Max(0, names.Count - 4))) + (c.gameObject.scene.IsValid() ? "" : "（不在場景裡）");
        }

        /// <summary>再過一天：到月台、列車進站、上車（停在站上，門外看得到月台）。</summary>
        IEnumerator GoAnotherDay()
        {
            yield return StartDay();
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return null;
            Assert.IsTrue(Train().IsVisible);
            yield return Press("上車");
            yield return null;
            Assert.IsTrue(Doors().PlatformInView);
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        // ---- 外觀的窗對得上車內的窗 ----

        [UnityTest]
        public IEnumerator ExteriorWindows_LineUpWithTheWindowsInsideTheCar()
        {
            LocationTestUtil.ClearScene();
            LocationRoot car = LocationTestUtil.BuildStandalone<TrainCarLocation>();
            yield return null;
            Transform side = car.transform.Find("TrainCar/" + (X.PlatformSide > 0 ? "SideRight" : "SideLeft"));
            List<(float a, float b)> inside = side.GetComponentsInChildren<Transform>().Where(t => t.name == "WindowGlass")
                .Select(t => (t.localPosition.z - t.localScale.z / 2f, t.localPosition.z + t.localScale.z / 2f)).OrderBy(p => p.Item1).ToList();
            List<TrainExteriorBuilder.Opening> outside = TrainExteriorBuilder.Openings(false).Where(o => !o.Door).ToList();
            Assert.AreEqual(inside.Count, outside.Count, "窗的數量一樣");
            for (int i = 0; i < inside.Count; i++)
            {
                Assert.AreEqual(inside[i].a, outside[i].Z0, 0.01f, $"第 {i} 扇窗的 −Z 端");
                Assert.AreEqual(inside[i].b, outside[i].Z1, 0.01f, $"第 {i} 扇窗的 +Z 端");
            }
            foreach (Transform glass in side.GetComponentsInChildren<Transform>().Where(t => t.name == "WindowGlass"))
            {
                Assert.AreEqual(TrainCarSpec.WindowBottom, glass.localPosition.y - glass.localScale.y / 2f, 0.01f);
                Assert.AreEqual(TrainCarSpec.WindowTop, glass.localPosition.y + glass.localScale.y / 2f, 0.01f);
            }
            Object.DestroyImmediate(car.gameObject);
        }
    }
}
