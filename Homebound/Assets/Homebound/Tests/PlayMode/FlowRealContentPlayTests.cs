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
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Photo;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 【自動測試】第八批第三波（flow）的真的內容版（說明書第 5 節第 2 點）：不給假資料，讓遊戲照平常讀 Resources 裡真的「她的事」和 Dialogue/Story 的對話。
    /// 一個星期五到星期六：車上約這個星期六去水族館 → 星期六和她出門（到了、旁白帶過路程）→ 坐下（大水槽前，E16）→ 水母廳（活動點，真的 Act 節點）
    /// → 把準備的東西拿給她（真的禮物名稱）→ 離開、評分 → 送她到路口 → 回家 → 總結。
    /// 不寫死台詞（之後會改寫），只看真的節點、真的名稱出得來。
    /// </summary>
    public class FlowRealContentPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string TestTag = "【自動測試】";
        const string AskSaturday = "這個星期六有空嗎？想約你出去走走。";
        const string EndChat = "今天就聊到這裡。";
        const string GiveIt = "（把準備的東西拿給她）";
        const string Gift = "cocoa_tin";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        string _savePath;
        string _saveFolder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // 每個測試自己的資料夾：照片存在存檔旁邊（PhotoStore.Folder），共用資料夾的話會數到上一次跑留下的照片
            _saveFolder = Path.Combine(Application.temporaryCachePath, TestTag + "flow_real_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveFolder);
            _savePath = Path.Combine(_saveFolder, "save.json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = null;   // 不給假資料：照遊戲平常的方式讀 Resources
            StoryContent.TextSourceForTests = null;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PhotoThumbnails.Clear();
            try
            {
                if (!string.IsNullOrEmpty(_saveFolder) && Directory.Exists(_saveFolder)) Directory.Delete(_saveFolder, true);
            }
            catch (IOException)
            {
                // 檔案還被佔著就留著（暫存資料夾，系統會清）
            }
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = StoryCatalog.Empty;
            StoryContent.TextSourceForTests = null;
            DateSpots.ResetRegistry();
        }

        [UnityTest]
        public IEnumerator RealContent_FridayAskSaturday_Aquarium_TwoThings_RealGift_Home()
        {
            StoryCatalog catalog = State.Story.Catalog;
            Assert.AreEqual(string.Empty, StoryContent.LastMessage, "開機時讀真的內容沒有問題");
            Assert.IsTrue(State.Story.RequirementsActive);
            ActivityInfo jelly = catalog.Venue("aquarium")?.Activity("jelly_hall");
            Assert.IsNotNull(jelly, "水族館要有「去水母廳」");
            ItemInfo cocoa = catalog.Item(Gift);
            Assert.IsNotNull(cocoa, "要有罐裝的可可粉");
            StringAssert.DoesNotContain(TestTag, jelly.Name + cocoa.Name, "用的是真的內容");

            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 40, 40, 15);
            State.Story.Earn(0, 30000, TestTag);
            DepartureData hers = NextFridaySheRides();
            int friday = State.Clock.Day;
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");

            // 車上：真的話題 → 約這個星期六 → 水族館
            Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
            yield return PlayToEnd(seen, new[] { AskSaturday, EndChat }, o => o.StartsWith("水族館（"));
            Assert.IsTrue(State.Story.HasSaturdayPlan(friday + 1), "約好了這個星期六：" + string.Join("／", seen.Skip(System.Math.Max(0, seen.Count - 10))));
            Assert.AreEqual("aquarium", State.Story.SaturdayPlanVenue);

            // 準備一樣東西（百貨還沒進這個副本：用 Core 的 Buy 代替逛百貨）
            Assert.IsTrue(State.Story.Buy(Gift, friday));
            yield return FinishDay();
            Loop.ContinueToNextDay();
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.Saturday, Loop.Phase);
            yield return WaitUntil(() => View.IsChoosing, "星期六的選單");
            StringAssert.StartsWith("和她出門：去水族館", View.Options[0]);
            yield return Choose(View.Options[0]);
            yield return WaitForSwitch();
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase);
            Assert.AreEqual("aquarium", Root.Location.Id);
            yield return WaitForEvent(FlowSaturdayArriveEvent.EventId);
            yield return PlayToEnd(seen);
            Assert.IsTrue(seen.Any(l => l.StartsWith("（星期六。")), "一句旁白帶過路程");
            Assert.AreEqual(1, Loop.ActivityMarkers.Count, "水族館的第二件事（水母廳）有標記");
            Assert.AreEqual("jelly_hall", Loop.ActivityMarkers[0].ActivityId);

            // 坐下：大水槽前（E16，坐下的那一件照舊）
            SeatSpot mine = Root.Location.GetComponentsInChildren<SeatSpot>().First(s => s.name == AquariumSpec.PlayerDateSeatName);
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(mine)).Accepted);
            yield return WaitForEvent(E16AquariumDate.EventId);
            yield return PlayToEnd(seen, new[] { GiveIt });
            CollectionAssert.Contains(State.Story.CurrentDate.Activities, "big_tank");

            // 第二件：水母廳（活動點，真的 Act 節點）
            int linesBefore = seen.Count;
            yield return PressMarker("jelly_hall");
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen, new[] { GiveIt });
            CollectionAssert.AreEqual(new[] { "big_tank", "jelly_hall" }, State.Story.CurrentDate.Activities);
            Assert.Greater(seen.Count - linesBefore, 4, "水母廳有自己的一段對話（真的節點）：" + string.Join("／", seen.Skip(linesBefore)));
            Assert.IsTrue(State.Story.Gifts.Any(g => g.item == Gift && g.accepted), "把準備的東西拿給她，她收下了");
            Assert.IsTrue(seen.Any(l => l.Contains(cocoa.Name)), "她的反應說得出真的禮物名稱：" + string.Join("／", seen.Skip(linesBefore)));

            // 離開 → 評分 → 送她到路口 → 回家 → 總結
            yield return Press("離開");
            DateScore score = State.Story.LastDate;
            CollectionAssert.AreEqual(new[] { "big_tank", "jelly_hall" }, score.Activities);
            Assert.Greater(score.PointsOf("禮物"), 0, "合她的禮物算進約會的評分：" + score.Describe());
            yield return WaitForEvent(E9Farewell.EventId);
            yield return PlayToEnd(seen, new[] { "路上小心。車上見。", "路上小心。到家傳訊息給我。" });
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "她回家了");
            yield return FinishDay();
            StringAssert.Contains("和她去了水族館", Loop.Summary);
            StringAssert.Contains("禮物：" + cocoa.Name + "（她收下了）", Loop.Summary);
            StringAssert.DoesNotContain(TestTag, Loop.Summary, "總結裡是真的名稱");
        }

        /// <summary>
        /// 真的遊樂園、真的摩天輪（2026-12-10 交辦的人實機試玩抓到的）：按「坐摩天輪」的圓圈，兩個人坐進車廂——車廂在很遠的另一個佈景裡——
        /// 對話說完、你站起來之後，兩個人要回到摩天輪前面的廣場。原本沒有人把你帶回來：出口和別的圓圈都在廣場上，人被困在車廂裡
        /// （自動測試直接送意圖，不用走過去，所以沒有發現）。還坐著的時候不帶：想多看一下夜景可以。
        /// </summary>
        [UnityTest]
        public IEnumerator RealContent_Saturday_AmusementPark_FerrisWheel_StandingUpBringsYouBackToThePlaza()
        {
            if (Root.Content.FindLocation("amusement_park") == null) Assert.Ignore("這個專案還沒有遊樂園的地點（內容清單裡沒有 amusement_park）");
            var seen = new List<string>();
            SetHer(RelationshipStage.Dating, 40, 40, 15);
            State.Story.Earn(0, 30000, TestTag);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            yield return null;
            // 和除錯面板同一條路：Ctrl+F11 約好這個星期六（每按一次換下一個去處）、Ctrl+F9 跳到星期六
            for (int i = 0; i < 14 && State.Story.SaturdayPlanVenue != "amusement_park"; i++)
                StringAssert.StartsWith("約好了", Loop.DebugPlanSaturday());
            Assert.AreEqual("amusement_park", State.Story.SaturdayPlanVenue, "約得到遊樂園（去處表照資料和內容清單自動有它）");
            Assert.IsTrue(Loop.DebugJumpToSaturday());
            // 選班次的選單被收掉、星期六的選單擺出來要一兩幀：等到第一項真的是「和她出門」
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Saturday && View.IsChoosing && View.Options.Count > 0
                && View.Options[0].StartsWith("和她出門：去遊樂園"), "星期六的選單（第一項是和她出門：去遊樂園）");
            yield return Choose(View.Options[0]);
            // 選了之後過一兩幀才開始換地點：等到真的到了遊樂園
            yield return WaitUntil(() => Root.Location != null && Root.Location.Id == "amusement_park" && !Root.Locations.IsTransitioning,
                () => $"到了遊樂園（現在：{Loop.Phase}／{(Root.Location != null ? Root.Location.Id : "-")}；畫面上：{Loop.LastMessage}；選單：{string.Join("／", View.Options)}）");
            yield return WaitForEvent(FlowSaturdayArriveEvent.EventId);
            yield return PlayToEnd(seen);

            ActivitySpot wheel = ActivitySpot.Find(Root.Location.transform, "ferris_wheel");
            Assert.IsNotNull(wheel, "遊樂園有「坐摩天輪」的活動點");
            Assert.IsTrue(wheel.IsSeated, "摩天輪是坐著的活動（車廂的座位）");
            yield return PressMarker("ferris_wheel");
            yield return WaitForEvent(FlowActivityEvent.EventId);
            Assert.IsTrue(Root.Router.IsSeated, "你坐在車廂裡");
            Assert.Greater(Apart(Root.Rig.Body.position, wheel.PlayerStand.position), 100f, "車廂在很遠的另一個佈景裡");
            yield return PlayToEnd(seen);
            yield return WaitUntil(() => Loop.CurrentActivitySpot == null && !Root.Locations.IsTransitioning, "那件事做完了");
            yield return null;
            yield return null;
            Assert.IsTrue(Root.Router.IsSeated, "對話說完你還坐著");
            Assert.Greater(Apart(Root.Rig.Body.position, wheel.PlayerStand.position), 100f, "還坐著的時候不會被帶走：想多待一下可以");

            // 車廂裡拍照（拍照 × 流程，2026-12-10 合併時補的）：鏡頭的「離地」照她腳下的地（車廂的地板）量、不往上仰；
            // 離開拍照模式之後兩個人還坐在車廂裡（不會被「站起來就帶回廣場」誤帶走）
            PhotoMode photo = PhotoMode.Current;
            Assert.IsNotNull(photo, "拍照模式自己啟動了");
            CharacterActor seatedHer = CharacterActor.Find(Heroine);
            Assert.IsTrue(seatedHer != null && seatedHer.Body != null && seatedHer.Body.IsSeated && seatedHer.Body.Seat != null, "她坐在車廂裡");
            ConsentResolution yes = State.Consent.PlayerAsks(TestTag + "photo@gondola", State.ConsentRequests.Get(PhotoPermission.RequestId),
                Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsTrue(yes.IsAccepted, yes.ToString());
            photo.Permission.Record(State.Story.CurrentDate, Root.Location.Id, yes);
            Assert.IsTrue(photo.TryStart(out string whyNoPhoto), whyNoPhoto);
            yield return WaitUntil(() => photo.State == PhotoMode.ModeState.Active, () => "進了拍照模式（" + photo.LastMessage + "）");
            float photoUntil = Time.realtimeSinceStartup + 3f;
            int photoFrames = 0;
            while (Time.realtimeSinceStartup < photoUntil)
            {
                // 每一幀把鏡頭往下、往近推（玩家一直按著）：下限要守住
                PhotoCommand push = PhotoCommand.None;
                push.Rise = -0.8f;
                push.Dolly = -1.2f;
                push.Orbit = 40f;
                photo.Session.Tick(push, 0.016f);
                Transform photoCamera = photo.Session.Camera.transform;
                float seatFloor = seatedHer.Body.Seat.SitPosition.y;
                Assert.GreaterOrEqual(photoCamera.position.y - seatFloor, PhotoSpec.MinCameraHeight - 0.02f,
                    $"車廂裡：鏡頭離她腳下的地板至少 {PhotoSpec.MinCameraHeight} 公尺（R16；鏡頭 y {photoCamera.position.y:F2}、車廂地板 y {seatFloor:F2}）");
                Assert.LessOrEqual(PhotoCameraRig.PitchUpDegrees(photoCamera.rotation), PhotoSpec.MaxPitchUpDegrees + 0.05f, "車廂裡：鏡頭不往上仰（R16）");
                Assert.GreaterOrEqual(photo.Session.Rig.HorizontalDistance(photoCamera.position), PhotoSpec.MinDistance - 1e-3f, "車廂裡：鏡頭不貼到她身上（R13）");
                photoFrames++;
                yield return null;
            }
            Assert.Greater(photoFrames, 10, "拍照模式開著跑了好幾幀");
            photo.EndNow(TestTag + "拍完了");
            yield return null;
            yield return null;
            Assert.IsTrue(seatedHer.Body.IsSeated, "離開拍照模式之後她還坐著");
            Assert.IsTrue(Root.Router.IsSeated, "你也還坐著");
            Assert.Greater(Apart(Root.Rig.Body.position, wheel.PlayerStand.position), 100f, "拍完照不會被帶回廣場");

            // 站起來：回到摩天輪前面的廣場
            Assert.IsTrue(Root.Router.Submit(Intent.Stand()).Accepted);
            yield return WaitUntil(() => !Root.Locations.IsTransitioning && Apart(Root.Rig.Body.position, wheel.PlayerStand.position) < 1.5f, "站起來之後回到摩天輪前面");
            Vector3 feet = Root.Rig.Body.position;
            Assert.IsTrue(Root.Location.Walkable.Contains(new Vector3(feet.x, 0f, feet.z)), "站在廣場可以走的範圍裡");
            CharacterActor her = CharacterActor.Find(Heroine);
            Assert.IsNotNull(her, "她也在");
            Assert.Less(Apart(her.transform.position, wheel.HeroineStand.position), 0.5f, "她也回到摩天輪前面（站著）");
            Assert.GreaterOrEqual(Apart(feet, her.transform.position), FlowSpec.ActivityMinApart - 0.01f, "兩個人不會站得太近（R13）");

            // 出口照常按得到：離開、評分
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Farewell, Loop.Phase);
            CollectionAssert.Contains(State.Story.LastDate.Activities, "ferris_wheel");
        }

        /// <summary>
        /// 電玩場所的拍貼機（2026-12-10 整合）：聊到倒數 → 真的拍一張（存進這次約會的照片回憶）→「照片印出來了」的那一段。
        /// 那件事只算一次、只收一次錢。
        /// </summary>
        [UnityTest]
        public IEnumerator RealContent_Saturday_Arcade_PhotoBooth_TakesARealPhoto_ThenThePrintScene()
        {
            if (Root.Content.FindLocation("arcade") == null) Assert.Ignore("這個專案還沒有電玩場所的地點（內容清單裡沒有 arcade）");
            var seen = new List<string>();
            yield return SaturdayAtTheArcade(seen);
            int day = State.Story.CurrentDate.Day;
            string memoryId = PhotoStore.MemoryIdFor(day, "arcade");
            Assert.AreEqual(0, PhotoStore.EntriesFor(memoryId).Count, "還沒拍");
            int money = State.Story.Money;
            ActivityInfo booth = State.Story.Catalog.Venue("arcade").Activity(CommuteLoop.PhotoBoothActivity);
            Assert.IsNotNull(booth, "電玩場所有拍貼機這件事");

            seen.Clear();
            yield return PressMarker(CommuteLoop.PhotoBoothActivity);
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen);
            Assert.IsTrue(seen.Any(l => l.Contains("三、二、一")), "第一段聊到倒數：" + string.Join("／", seen));
            Assert.IsFalse(seen.Any(l => l.Contains("照片印出來了")), "第一段還沒有印出來");

            // 真的拍一張：存進這次約會的照片回憶；拍的時候那件事還沒結束
            yield return WaitUntil(() => PhotoStore.EntriesFor(memoryId).Count == 1, "拍貼機拍了一張、存進相簿");
            Assert.IsNotNull(Loop.CurrentActivitySpot, "拍照的時候那件事還在進行");
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen);
            Assert.IsTrue(seen.Any(l => l.Contains("照片印出來了")), "第二段：照片印出來了：" + string.Join("／", seen));
            yield return WaitUntil(() => Loop.CurrentActivitySpot == null && !Root.Locations.IsTransitioning, "那件事做完了");

            Assert.AreEqual(1, State.Story.CurrentDate.Activities.Count(a => a == CommuteLoop.PhotoBoothActivity), "那件事只算一次");
            Assert.AreEqual(money - booth.Cost, State.Story.Money, "只收一次錢");
            Assert.AreEqual(1, PhotoStore.EntriesFor(memoryId).Count, "只拍一張");
            Assert.IsTrue(State.Story.Memories.Any(m => m.id == memoryId), "這次約會多了一筆照片的回憶");
            Assert.IsTrue(PhotoAlbum.HasPhotos(memoryId), "相簿裡看得到");
        }

        /// <summary>
        /// 戀人的拍貼機（2026-12-10 晚上加的「靠著拍」）：她答應一起進去拍之後，倒數之前問可不可以靠著你；你答應 →
        /// 機台拍的那一張是依偎的站法（她在你身前一點、頭靠過來），構圖的每一條規則照守；那件事照樣只算一次、只收一次錢、印出來的那一段照常。
        /// </summary>
        [UnityTest]
        public IEnumerator RealContent_Saturday_Arcade_PhotoBooth_Lovers_SheAsksToLean_NestledShot()
        {
            if (Root.Content.FindLocation("arcade") == null) Assert.Ignore("這個專案還沒有電玩場所的地點（內容清單裡沒有 arcade）");
            var seen = new List<string>();
            yield return SaturdayAtTheArcade(seen);
            SetHer(RelationshipStage.Lovers, 60, 60, 25);
            int day = State.Story.CurrentDate.Day;
            string memoryId = PhotoStore.MemoryIdFor(day, "arcade");
            int money = State.Story.Money;
            ActivityInfo booth = State.Story.Catalog.Venue("arcade").Activity(CommuteLoop.PhotoBoothActivity);

            seen.Clear();
            yield return PressMarker(CommuteLoop.PhotoBoothActivity);
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen, new[] { "嗯，過來。" });
            Assert.IsTrue(seen.Any(l => l.Contains("靠著")), "倒數之前她問了可不可以靠著你拍：" + string.Join("／", seen));
            Assert.IsTrue(seen.Any(l => l.Contains("三、二、一")), "然後才倒數：" + string.Join("／", seen));
            ConsentResolution close = State.Consent.Log.LastOrDefault(r => r.RequestId == PhotoPermission.CloseRequestId);
            Assert.IsNotNull(close, "靠著拍經過了同意閘門");
            Assert.AreEqual(ConsentOutcome.Accepted, close.Outcome);
            Assert.AreEqual(Heroine, close.InitiatorId, "是她提的");

            // 機台拍的那一張：依偎的站法，規則照守
            DuoStance stance = null;
            DuoCheck check = default;
            bool sawDuo = false;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline && PhotoStore.EntriesFor(memoryId).Count < 1)
            {
                DuoPhotoSession duo = PhotoMode.Current != null ? PhotoMode.Current.Duo : null;
                if (duo != null)
                {
                    sawDuo = true;
                    stance = duo.Stance;
                    check = duo.Check();
                }
                yield return null;
            }
            Assert.AreEqual(1, PhotoStore.EntriesFor(memoryId).Count, "拍貼機拍了一張");
            Assert.IsTrue(sawDuo, "拍的是兩個人的合照");
            Assert.AreSame(DuoStances.Close, stance, "依偎");
            Assert.IsTrue(check.Ok, check.ToString());

            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen);
            Assert.IsTrue(seen.Any(l => l.Contains("照片印出來了")), "第二段：照片印出來了：" + string.Join("／", seen));
            yield return WaitUntil(() => Loop.CurrentActivitySpot == null && !Root.Locations.IsTransitioning, "那件事做完了");
            Assert.AreEqual(1, State.Story.CurrentDate.Activities.Count(x => x == CommuteLoop.PhotoBoothActivity), "那件事只算一次");
            Assert.AreEqual(money - booth.Cost, State.Story.Money, "只收一次錢");
        }

        /// <summary>
        /// 拍貼機拍到一半被打斷（暫停、離開時拍照模式會把自己的流程整個停掉，不會通知）：那件事照樣收得了尾——
        /// 沒有照片，但「照片印出來了」的那一段照常、之後的活動點照常按得到。
        /// </summary>
        [UnityTest]
        public IEnumerator RealContent_Saturday_Arcade_PhotoBooth_InterruptedShot_StillFinishes()
        {
            if (Root.Content.FindLocation("arcade") == null) Assert.Ignore("這個專案還沒有電玩場所的地點（內容清單裡沒有 arcade）");
            var seen = new List<string>();
            yield return SaturdayAtTheArcade(seen);
            string memoryId = PhotoStore.MemoryIdFor(State.Story.CurrentDate.Day, "arcade");

            seen.Clear();
            yield return PressMarker(CommuteLoop.PhotoBoothActivity);
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen);
            yield return WaitUntil(() => PhotoMode.Current.State != PhotoMode.ModeState.Idle, "拍貼機開始拍了");
            PhotoMode.Current.EndNow("【自動測試】拍到一半被打斷");
            Assert.AreEqual(PhotoMode.ModeState.Idle, PhotoMode.Current.State);

            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen);
            Assert.IsTrue(seen.Any(l => l.Contains("照片印出來了")), "第二段照常：" + string.Join("／", seen));
            yield return WaitUntil(() => Loop.CurrentActivitySpot == null && !Root.Locations.IsTransitioning, "那件事做完了（沒有卡住）");
            Assert.AreEqual(0, PhotoStore.EntriesFor(memoryId).Count, "被打斷的那一張沒有存");
            Assert.AreEqual(1, State.Story.CurrentDate.Activities.Count(a => a == CommuteLoop.PhotoBoothActivity), "那件事只算一次");

            // 之後別的活動點照常按得到（沒有被卡死）
            yield return PressMarker("crane_game");
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen);
            yield return WaitUntil(() => Loop.CurrentActivitySpot == null && !Root.Locations.IsTransitioning, "夾娃娃機也做完了");
            CollectionAssert.Contains(State.Story.CurrentDate.Activities, "crane_game");
        }

        /// <summary>約好星期六去電玩場所、跳到星期六、和她出門、到了之後她說的那幾句說完。</summary>
        IEnumerator SaturdayAtTheArcade(List<string> seen)
        {
            SetHer(RelationshipStage.Dating, 40, 40, 15);
            State.Story.Earn(0, 30000, TestTag);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            yield return null;
            for (int i = 0; i < 14 && State.Story.SaturdayPlanVenue != "arcade"; i++)
                StringAssert.StartsWith("約好了", Loop.DebugPlanSaturday());
            Assert.AreEqual("arcade", State.Story.SaturdayPlanVenue, "約得到電玩場所");
            Assert.IsTrue(Loop.DebugJumpToSaturday());
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Saturday && View.IsChoosing && View.Options.Count > 0
                && View.Options[0].StartsWith("和她出門："), "星期六的選單（第一項是和她出門）");
            yield return Choose(View.Options[0]);
            yield return WaitUntil(() => Root.Location != null && Root.Location.Id == "arcade" && !Root.Locations.IsTransitioning,
                () => $"到了電玩場所（現在：{Loop.Phase}／{(Root.Location != null ? Root.Location.Id : "-")}；畫面上：{Loop.LastMessage}）");
            yield return WaitForEvent(FlowSaturdayArriveEvent.EventId);
            yield return PlayToEnd(seen);
            Assert.IsNotNull(PhotoMode.Current, "拍照模式自己啟動了");
        }

        static float Apart(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---- 工具 ----

        void SetHer(RelationshipStage stage, int familiarity, int affection, int trust)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = familiarity;
            her.affection = affection;
            her.trust = trust;
            State.Relationships.Restore(states);
        }

        DepartureData NextFridaySheRides()
        {
            for (int day = State.Clock.Day; day < State.Clock.Day + 84; day++)
            {
                if (GameClock.WeekdayOf(day) != Weekday.Friday) continue;
                DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers == null) continue;
                State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
                return hers;
            }
            Assert.Fail("十二週內找不到她搭車的星期五");
            return null;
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

        IEnumerator PressMarker(string activityId)
        {
            yield return WaitUntil(() => Loop.CurrentActivitySpot == null && !Root.Locations.IsTransitioning && State.ActiveEvent == null, "上一件事收尾了");
            yield return null;
            ActivityMarker marker = Loop.ActivityMarkers.FirstOrDefault(m => m != null && m.ActivityId == activityId);
            Assert.IsNotNull(marker, $"找不到活動點「{activityId}」的標記");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, marker)).Accepted);
            yield return WaitForSwitch();
        }

        IEnumerator WaitForEvent(string eventId)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((State.ActiveEvent == null || State.ActiveEvent.EventId != eventId) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(State.ActiveEvent, $"事件 {eventId} 應該要開始（{Loop.LastMessage}）");
            Assert.AreEqual(eventId, State.ActiveEvent.EventId);
        }

        IEnumerator WaitUntil(System.Func<bool> condition, System.Func<string> what)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what());
        }

        IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        IEnumerator FinishDay()
        {
            for (int step = 0; step < 40 && Loop.Phase != CommutePhase.DaySummary; step++)
            {
                if (View.IsChoosing)
                {
                    yield return Choose(View.Options[0]);
                    yield return WaitForSwitch();
                    continue;
                }
                CommutePhase before = Loop.Phase;
                Loop.SkipPhase();
                yield return WaitForSwitch();
                if (before == CommutePhase.Elevator)
                {
                    float deadline = Time.realtimeSinceStartup + 10f;
                    while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
                    yield return WaitForSwitch();
                }
            }
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase, "一天走得完");
        }

        IEnumerator ContinueUntilChoiceOrEnd(List<string> seen)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (View.IsChoosing || State.ActiveEvent == null) yield break;
                if (!Root.Dialogue.IsRunning && !View.IsActive) yield break;
                if (View.IsShowingLine)
                {
                    string line = View.Text;
                    if (View.Continue()) seen.Add(line);
                }
            }
            Assert.Fail("對話卡住了：沒有出現選項，也沒有結束。看過的台詞：" + string.Join("／", seen));
        }

        IEnumerator Choose(string option)
        {
            Assert.IsTrue(View.IsChoosing, $"應該要出現選項「{option}」");
            yield return null;
            int index = View.Options.ToList().IndexOf(option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", View.Options)}");
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted);
        }

        IEnumerator PlayToEnd(List<string> seen, string[] prefer = null, System.Func<string, bool> match = null)
        {
            for (int step = 0; step < 40; step++)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                if (!View.IsChoosing) break;
                List<string> options = View.Options.ToList();
                string pick = (prefer ?? new string[0]).FirstOrDefault(p => options.Contains(p))
                    ?? (match != null ? options.FirstOrDefault(match) : null)
                    ?? options.Where((o, i) => View.IsOptionEnabled(i)).First();
                seen.Add("【選】" + pick);
                yield return Choose(pick);
            }
            Assert.IsFalse(View.IsChoosing, $"選了四十次還有選項：{string.Join("／", View.Options)}");
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "事件結束了");
        }
    }
}
