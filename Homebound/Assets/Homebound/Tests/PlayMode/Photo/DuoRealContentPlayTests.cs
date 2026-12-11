using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Collection;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Photo;
using Homebound.Runtime.Protagonist;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode.Photo
{
    /// <summary>
    /// 【自動測試】合照，用真的內容（真的「她的事」、真的對話、真的收藏資料）跑：
    /// <list type="bullet">
    /// <item>電玩場所的拍貼機：她說今天不要 → 好好接受 → 不拍、不印（沒有倒數、沒有「印出來了」），那件事照樣算做過、只收一次錢。</item>
    /// <item>拍貼機她答應：兩個人一起入鏡（男主角擺出來）、照舊存進這次約會的照片回憶、合照的紀錄是 booth、印出來之後她撕一半給你（收藏多了大頭貼的一半）。</item>
    /// <item>讀本（Explicit，交辦的人要看的時候跑）：照玩家的操作走一次「按 C → 一起拍一張 → 她答應 → 自拍 → 相簿和收藏多一張 → 晚上她回訊息」
    /// 和一次「她說今天不要 → 你好好接受」，把畫面上的字寫進 tools-collect2/results/readthrough.md。</item>
    /// </list>
    /// </summary>
    public class DuoRealContentPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string TestTag = "【自動測試】";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        PhotoMode Mode => PhotoMode.Current;
        string _saveFolder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _saveFolder = Path.Combine(Application.temporaryCachePath, TestTag + "duo_real_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveFolder);
            SaveSlot.PathOverride = Path.Combine(_saveFolder, "save.json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = null;
            StoryContent.TextSourceForTests = null;
            PhotoStore.Reload();
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            while ((Mode == null || !Mode.Ready) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (Mode != null) Mode.EndNow(TestTag + "結束");
            SaveSlot.PathOverride = null;
            PhotoThumbnails.Clear();
            PhotoStore.Reload();
            try
            {
                if (Directory.Exists(_saveFolder)) Directory.Delete(_saveFolder, true);
            }
            catch (IOException) { }
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = StoryCatalog.Empty;
            StoryContent.TextSourceForTests = null;
            DateSpots.ResetRegistry();
            ProtagonistBody.PreloadInTests = false;
        }

        // 第八批 collect3：男主角是公版（Characters/Player/HB_M_Protagonist_Base.vrm），不在時退回 01-Navy-Tailoring：兩個檔有哪一個就用哪一個
        static bool HasModel() => File.Exists(ProtagonistBody.ResolveModelPath() ?? string.Empty);

        // ---- 拍貼機 ----

        [UnityTest]
        public IEnumerator Booth_SheSaysNotToday_YouTakeItWell_NoShotNoPrint_TheActivityStillCounts()
        {
            if (Root.Content.FindLocation("arcade") == null) Assert.Ignore("沒有電玩場所");
            var seen = new List<string>();
            yield return SaturdayAtTheArcade(seen);
            State.Relationships.SetMood(Heroine, Mood.Tired);
            int trust = State.Relationships.Get(Heroine).trust;
            int money = State.Story.Money;
            ActivityInfo booth = State.Story.Catalog.Venue("arcade").Activity(CommuteLoop.PhotoBoothActivity);
            int day = State.Story.CurrentDate.Day;
            seen.Clear();
            yield return PressMarker(CommuteLoop.PhotoBoothActivity);
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen, new[] { "好，那今天就不拍。" });
            yield return FinishActivity(seen);

            Assert.IsTrue(seen.Any(l => l.Contains("今天的臉，不想被印出來")), "她說今天不要：" + string.Join("／", seen));
            Assert.IsFalse(seen.Any(l => l.Contains("三、二、一")), "她說不要：不倒數");
            Assert.IsFalse(seen.Any(l => l.Contains("照片印出來了")), "不印");
            Assert.AreEqual(0, PhotoStore.EntriesFor(PhotoStore.MemoryIdFor(day, "arcade")).Count, "沒有拍");
            Assert.AreEqual(0, State.Collection.Duo.Count, "沒有合照的紀錄");
            Assert.IsFalse(State.Collection.Has("duo_booth"));
            Assert.AreEqual(1, State.Story.CurrentDate.Activities.Count(a => a == CommuteLoop.PhotoBoothActivity), "那件事照樣算做過（一次）");
            Assert.AreEqual(money - booth.Cost, State.Story.Money, "只收一次錢");
            Assert.AreEqual(trust + ContentRules.TrustBonusForRespectingRefusal, State.Relationships.Get(Heroine).trust, "好好接受：信任 +3");
            Assert.IsTrue(Mode.Permission.WasRefused(State.Story.CurrentDate), "這次約會她拒絕過：之後按 C 也不再問（R7）");
            Assert.IsFalse(Mode.TryStart(out string why));
            Assert.AreEqual(PhotoTexts.AlreadyRefused, why);
        }

        [UnityTest]
        public IEnumerator Booth_SheSaysYes_BothOfYouInTheShot_StillTheDatesPhotoMemory_AndSheTearsOffYourHalf()
        {
            if (Root.Content.FindLocation("arcade") == null) Assert.Ignore("沒有電玩場所");
            if (!HasModel()) Assert.Ignore("沒有男主角的模型");
            var seen = new List<string>();
            yield return SaturdayAtTheArcade(seen);
            int day = State.Story.CurrentDate.Day;
            string memoryId = PhotoStore.MemoryIdFor(day, "arcade");
            seen.Clear();
            yield return PressMarker(CommuteLoop.PhotoBoothActivity);
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen);
            Assert.AreEqual(ConsentOutcome.Accepted, State.Consent.Log.Last(r => r.RequestId == PhotoPermission.TogetherRequestId).Outcome, "她答應一起進去拍");
            Assert.IsTrue(seen.Any(l => l.Contains("三、二、一")), "她答應了才倒數");
            bool sawBoth = false;
            float deadline = Time.realtimeSinceStartup + 25f;
            while (PhotoStore.EntriesFor(memoryId).Count == 0 && Time.realtimeSinceStartup < deadline)
            {
                if (Mode.Duo != null && Mode.Body.IsShown) sawBoth = true;
                yield return null;
            }
            Assert.IsTrue(sawBoth, "拍的時候男主角擺出來了（兩個人一起入鏡）");
            Assert.AreEqual(1, PhotoStore.EntriesFor(memoryId).Count, "照舊存進這次約會的照片回憶");
            Assert.IsTrue(PhotoStore.EntriesFor(memoryId)[0].duo);
            Assert.AreEqual("booth", PhotoStore.EntriesFor(memoryId)[0].kind);
            yield return WaitForEvent(FlowActivityEvent.EventId);
            yield return PlayToEnd(seen);
            yield return FinishActivity(seen);
            Assert.IsTrue(seen.Any(l => l.Contains("照片印出來了")), string.Join("／", seen));
            Assert.IsTrue(seen.Any(l => l.Contains("撕成兩半")), "她撕一半給你：" + string.Join("／", seen));
            Assert.IsTrue(State.Collection.Has("duo_booth"), "收藏多了大頭貼的一半");
            Assert.AreEqual("booth", State.Collection.Duo.Single().kind);
        }

        // ---- 讀本 ----

        [UnityTest, Explicit("讀本：交辦的人要看畫面上的字時才跑（寫 tools-collect2/results/readthrough.md）")]
        public IEnumerator Readthrough_AskTogether_Selfie_AlbumAndCollection_HerMessage_AndANotToday()
        {
            var md = new StringBuilder();
            md.AppendLine("# 讀本：合照（collect2）");
            md.AppendLine();
            md.AppendLine("用 PlayMode 測試照玩家的操作走（真的內容、真的對話）。她在這個副本是膠囊；男主角是真的模型（公版；不在時是 01-Navy-Tailoring）。");
            md.AppendLine("`【選】` 是你選的選項，`［提示］` 是畫面中間的那一行，`［拍照模式］` 是取景框上面、下面的字。");
            md.AppendLine();

            // 第一段：公園的約會（戀人以前：曖昧、心情普通），按 C → 一起拍一張 → 她答應 → 自拍
            yield return EnterSandbox(ParkSpec.LocationId);
            SetHer(RelationshipStage.Dating, Mood.Neutral);
            State.Story.BeginDate(ParkSpec.LocationId, State.Clock.Day);
            md.AppendLine("## 一、按 C → 一起拍一張？ → 她答應 → 自拍");
            md.AppendLine();
            md.AppendLine("（曖昧、她心情普通、在公園的約會中）");
            md.AppendLine();
            var seen = new List<string>();
            md.AppendLine("［畫面右下角］" + PhotoTexts.KeyPrompt);
            Assert.IsTrue(Mode.TryStart(out string why), why);
            yield return ContinueUntilChoiceOrEnd(seen);
            md.AppendLine("選項：" + string.Join("／", View.Options));
            yield return Choose(seen, "一起拍一張？");
            yield return ContinueUntilChoiceOrEnd(seen);
            if (View.IsChoosing) md.AppendLine("選項：" + string.Join("／", View.Options));
            yield return Choose(seen, "自拍吧。我拿手機。");
            yield return FinishDialogue(seen);
            foreach (string l in seen) md.AppendLine("- " + l);
            seen.Clear();
            float deadline = Time.realtimeSinceStartup + 25f;
            while ((Mode.State != PhotoMode.ModeState.Active || Mode.Duo == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(Mode.Duo, "進了合照：" + Mode.LastMessage);
            IPhotoView view = Mode.Duo;
            md.AppendLine();
            md.AppendLine("［拍照模式］" + view.Title + "　" + view.CounterText);
            md.AppendLine("［拍照模式］" + view.Info);
            foreach (string c in view.Controls.Split('\n')) md.AppendLine("［拍照模式・操作］" + c);
            Mode.Duo.TryShoot(out _);
            deadline = Time.realtimeSinceStartup + 20f;
            while ((PhotoStore.EntriesFor(Mode.Duo.Group).Count == 0 || Mode.Duo.ShotPending) && Time.realtimeSinceStartup < deadline) yield return null;
            md.AppendLine("［拍照模式・她說］" + Mode.Duo.CurrentLine);
            md.AppendLine("［拍照模式・右上角］" + view.CounterText);
            Mode.EndNow(TestTag + "離開");
            for (int i = 0; i < 5; i++) yield return null;
            md.AppendLine();
            md.AppendLine("### 收藏多一樣（提示：畫面中間偏上那一行，排隊一次出一行）");
            deadline = Time.realtimeSinceStartup + 20f;
            while (!CollectionTracker.Recent.Any(r => r.Contains("合照")) && Time.realtimeSinceStartup < deadline) yield return null;
            foreach (string r in CollectionTracker.Recent) md.AppendLine("［提示］" + r);
            md.AppendLine();
            md.AppendLine("### 手機「收藏」頁的合照那一段");
            md.AppendLine("```");
            string page = Root.Phone.BuildKeepsakesText();
            foreach (string line in page.Split('\n').SkipWhile(l => !l.StartsWith("【合照】")).TakeWhile(l => l.Length > 0)) md.AppendLine(line.TrimEnd('\r'));
            md.AppendLine("```");
            md.AppendLine();
            md.AppendLine("### V 的全螢幕相簿");
            Assert.IsTrue(Mode.OpenAlbum(null, out why), why);
            for (int i = 0; i < 3; i++) yield return null;
            foreach (string g in Mode.Album.GroupTitles) md.AppendLine("［相簿］" + g);
            Mode.Album.Close();
            yield return null;
            md.AppendLine();
            md.AppendLine("### 那天晚上（約會結束、她回家之後）");
            State.Story.FinishDate();
            DuoCollection.DeliverNow(State);
            md.AppendLine("［手機・訊息］" + Root.Phone.BuildMessagesText().Split('\n').Last());
            md.AppendLine();

            // 第二段：隔天，她累了，說今天不要 → 你好好接受
            State.Clock.Set(State.Clock.Day + 1, 19 * 60);
            SetHer(RelationshipStage.Dating, Mood.Tired);
            State.Story.BeginDate(ParkSpec.LocationId, State.Clock.Day);
            md.AppendLine("## 二、她說今天不要 → 你好好接受");
            md.AppendLine();
            md.AppendLine("（隔天、她累了）");
            md.AppendLine();
            int trust = State.Relationships.Get(Heroine).trust;
            Assert.IsTrue(Mode.TryStart(out why), why);
            yield return Choose(seen, "一起拍一張？");
            yield return ContinueUntilChoiceOrEnd(seen);
            md.AppendLine("選項：" + string.Join("／", View.Options));
            yield return Choose(seen, "好，沒關係。下次再一起拍。");
            yield return FinishDialogue(seen);
            foreach (string l in seen) md.AppendLine("- " + l);
            md.AppendLine();
            Assert.IsFalse(Mode.TryStart(out why));
            md.AppendLine("（再按一次 C）［提示］" + why);
            md.AppendLine();
            md.AppendLine($"信任：{trust} → {State.Relationships.Get(Heroine).trust}（好好接受 +{ContentRules.TrustBonusForRespectingRefusal}，一次約會最多一次）");
            string path = "E:/Dev/hb/tools-collect2/results/readthrough.md";
            File.WriteAllText(path, md.ToString(), new UTF8Encoding(false));
            Debug.Log("[合照・讀本] 寫好了：" + path);
        }

        // ---- 工具 ----

        void SetHer(RelationshipStage stage, Mood mood)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = 40;
            her.affection = 40;
            her.trust = 15;
            State.Relationships.Restore(states);
            State.Relationships.SetMood(Heroine, mood);
        }

        IEnumerator EnterSandbox(string locationId)
        {
            LocationDefinition definition = Root.Content.FindLocation(locationId);
            Assert.IsTrue(Root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 15f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
        }

        IEnumerator SaturdayAtTheArcade(List<string> seen)
        {
            SetHer(RelationshipStage.Dating, Mood.Neutral);
            State.Story.Earn(0, 30000, TestTag);
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            yield return null;
            for (int i = 0; i < 14 && State.Story.SaturdayPlanVenue != "arcade"; i++) Loop.DebugPlanSaturday();
            Assert.AreEqual("arcade", State.Story.SaturdayPlanVenue, "約得到電玩場所");
            Assert.IsTrue(Loop.DebugJumpToSaturday());
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Saturday && View.IsChoosing && View.Options.Count > 0 && View.Options[0].StartsWith("和她出門："), "星期六的選單");
            yield return ChooseOption(View.Options[0]);
            yield return WaitUntil(() => Root.Location != null && Root.Location.Id == "arcade" && !Root.Locations.IsTransitioning, "到了電玩場所");
            yield return WaitForEvent(FlowSaturdayArriveEvent.EventId);
            yield return PlayToEnd(seen);
        }

        IEnumerator PressMarker(string activityId)
        {
            yield return WaitUntil(() => Loop.CurrentActivitySpot == null && !Root.Locations.IsTransitioning && State.ActiveEvent == null, "上一件事收尾了");
            yield return null;
            ActivityMarker marker = Loop.ActivityMarkers.FirstOrDefault(m => m != null && m.ActivityId == activityId);
            Assert.IsNotNull(marker, activityId);
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, marker)).Accepted);
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
        }

        /// <summary>那件事的後面（第二段、話題、禮物）一段一段說完，直到那件事收尾。</summary>
        IEnumerator FinishActivity(List<string> seen)
        {
            float deadline = Time.realtimeSinceStartup + 40f;
            int quiet = 0;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (State.ActiveEvent != null)
                {
                    quiet = 0;
                    yield return PlayToEnd(seen);
                    continue;
                }
                if (Loop.CurrentActivitySpot == null && !Root.Locations.IsTransitioning && Mode.State == PhotoMode.ModeState.Idle && ++quiet > 10) yield break;
                yield return null;
            }
            Assert.Fail("那件事沒有收尾：" + string.Join("／", seen));
        }

        IEnumerator WaitForEvent(string eventId)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((State.ActiveEvent == null || State.ActiveEvent.EventId != eventId) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(State.ActiveEvent, $"事件 {eventId}（{Loop.LastMessage}）");
            Assert.AreEqual(eventId, State.ActiveEvent.EventId);
        }

        IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + 25f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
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
            Assert.Fail("對話卡住了：" + string.Join("／", seen));
        }

        IEnumerator ChooseOption(string option)
        {
            Assert.IsTrue(View.IsChoosing, option);
            yield return null;
            int index = View.Options.ToList().IndexOf(option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", View.Options)}");
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted);
        }

        IEnumerator Choose(List<string> seen, string option)
        {
            yield return ContinueUntilChoiceOrEnd(seen);
            seen.Add("【選】" + option);
            yield return ChooseOption(option);
        }

        IEnumerator FinishDialogue(List<string> seen)
        {
            yield return ContinueUntilChoiceOrEnd(seen);
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
        }

        IEnumerator PlayToEnd(List<string> seen, string[] prefer = null)
        {
            for (int step = 0; step < 40; step++)
            {
                yield return ContinueUntilChoiceOrEnd(seen);
                if (!View.IsChoosing) break;
                List<string> options = View.Options.ToList();
                string pick = (prefer ?? new string[0]).FirstOrDefault(p => options.Contains(p)) ?? options.Where((o, i) => View.IsOptionEnabled(i)).First();
                seen.Add("【選】" + pick);
                yield return ChooseOption(pick);
            }
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
        }
    }
}
