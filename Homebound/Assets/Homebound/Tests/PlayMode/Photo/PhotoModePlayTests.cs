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
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Photo;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode.Photo
{
    /// <summary>
    /// 約會的拍照模式（第八批 W3-C），在 Boot 場景裡真的跑：按拍照鍵（TryStart）→ 對話裡問她 → 同意閘門 → 拍照模式 → 快門 → 照片檔、相簿、回憶。
    /// <list type="bullet">
    /// <item>問她：答應、拒絕、好好接受（信任 +3）、同一次約會不能再問、換一天（新的約會）要重問、換了地點要重問；
    /// 不在約會中、私人地點、對話進行中按了不會進拍照模式。</item>
    /// <item>拍一張：檔案在存檔旁邊的 Photos、1920×1080、不是全黑也不是全白、沒有取景框和提示（和不畫提示的參考圖比）。</item>
    /// <item>回憶：同一次約會拍三張只有一筆，標題和去處對；一次約會最多 12 張。</item>
    /// <item>存檔的路徑換掉時照片跟著走；照片檔被刪掉不出錯（灰格子）；另一份存檔留下的同名照片不會跑進來。</item>
    /// <item>離開之後：她的位置、面向、表情、視線，你的鏡頭、平常的操作和提示都回來；沒有拍照的時候沒有多開的鏡頭和貼圖。</item>
    /// <item>鏡頭的限制在真的地點（公園的碰撞體）用很多組隨機輸入打。</item>
    /// <item>她提議拍照、拍貼機的自動拍一張。</item>
    /// </list>
    /// 這個副本裡她是膠囊：姿勢在 <see cref="PhotoPosePlayTests"/> 用乘客模型當替身測。存檔一律換到暫存的地方（【自動測試】）。
    /// </summary>
    public class PhotoModePlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string AskLine = "可以幫你拍一張嗎？";
        const string RespectLine = "好，沒關係。下次再拍。";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        GameState State => Root.State;
        PhotoMode Mode => PhotoMode.Current;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _folder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "【自動測試】photo_" + System.Guid.NewGuid().ToString("N"));
            SaveSlot.PathOverride = Path.Combine(_folder, "save.json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            PhotoStore.Reload();
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            while ((Mode == null || !Mode.Ready) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(Mode, "拍照模式自己啟動了（RuntimeInitializeOnLoadMethod）");
            Assert.IsTrue(Mode.Ready, "GameRoot 準備好之後拍照模式也準備好了");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (Mode != null) Mode.EndNow("【自動測試】結束");
            SaveSlot.PathOverride = null;
            PhotoStore.Reload();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            PhotoMode.ActivitySpotProvider = null;
            try
            {
                if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            }
            catch (IOException)
            {
                // 背景還在寫最後一張：留給暫存資料夾的清理
            }
        }

        // ---- 工具 ----

        IEnumerator EnterSandbox(string locationId)
        {
            LocationDefinition definition = Root.Content.FindLocation(locationId);
            Assert.IsNotNull(definition, $"內容清單裡沒有 {locationId}");
            Assert.IsTrue(Root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 15f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(locationId, Root.Location.Id);
        }

        void SetHer(RelationshipStage stage, int affection, int trust, Mood mood)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = 20;
            her.affection = affection;
            her.trust = trust;
            her.wariness = 0;
            State.Relationships.Restore(states);
            State.Relationships.SetMood(Heroine, mood);
        }

        /// <summary>在公園開始一次約會（她曖昧、信任夠、心情 mood）。</summary>
        IEnumerator DateInThePark(Mood mood, int trust = 10, int day = -1)
        {
            yield return EnterSandbox(ParkSpec.LocationId);
            SetHer(RelationshipStage.Dating, 20, trust, mood);
            Assert.IsNotNull(CharacterActor.Find(Heroine), "她在公園");
            State.Story.BeginDate(ParkSpec.LocationId, day >= 0 ? day : State.Clock.Day);
        }

        IEnumerator ContinueUntilChoiceOrEnd(List<string> seen)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (View.IsChoosing) yield break;
                if (State.ActiveEvent == null && !Root.Dialogue.IsRunning) yield break;
                if (View.IsShowingLine)
                {
                    string line = View.Text;
                    if (View.Continue()) seen.Add(line);
                }
            }
            Assert.Fail("對話卡住了：" + string.Join("／", seen));
        }

        IEnumerator Choose(List<string> seen, string option)
        {
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsTrue(View.IsChoosing, $"應該要出現選項「{option}」。看過的台詞：{string.Join("／", seen)}");
            yield return null;
            int index = System.Array.IndexOf(View.Options.ToArray(), option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", View.Options)}");
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted);
        }

        IEnumerator FinishDialogue(List<string> seen)
        {
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsFalse(View.IsChoosing, "還有選項沒選：" + string.Join("／", View.Options));
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "問她的那一小段事件結束了（同意只在事件裡有效，R11）");
        }

        /// <summary>按拍照鍵 → 問她（選「可以幫你拍一張嗎？」）→ 她回答；被拒絕時選 answerToRefusal。</summary>
        IEnumerator AskHer(List<string> seen, string answerToRefusal = null)
        {
            Assert.IsTrue(Mode.TryStart(out string why), "可以問：" + why);
            Assert.AreEqual(PhotoMode.ModeState.Asking, Mode.State);
            Assert.AreEqual(PhotoDialogue.AskEventId, State.ActiveEvent.EventId, "問她是一小段事件（程式裡定義的，照 TrainChat 的做法）");
            yield return Choose(seen, AskLine);
            if (answerToRefusal != null) yield return Choose(seen, answerToRefusal);
            yield return FinishDialogue(seen);
        }

        IEnumerator WaitActive()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Mode.State != PhotoMode.ModeState.Active && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(PhotoMode.ModeState.Active, Mode.State, "她答應了：進拍照模式（" + Mode.LastMessage + "）");
            Assert.IsNotNull(Mode.Session);
        }

        /// <summary>按快門、等照片寫好（背景壓縮、寫檔，回到主執行緒收進索引）。</summary>
        IEnumerator Shoot(int expectedCount)
        {
            string memoryId = Mode.Session.MemoryId;
            Assert.IsTrue(Mode.Session.TryShoot(out string why), why);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline)
            {
                List<PhotoEntry> entries = PhotoStore.EntriesFor(memoryId);
                if (entries.Count >= expectedCount && entries.All(PhotoStore.PhotoExists) && !Mode.Session.ShotPending) break;
                yield return null;
            }
            List<PhotoEntry> done = PhotoStore.EntriesFor(memoryId);
            Assert.AreEqual(expectedCount, done.Count, "照片收進索引：" + PhotoCapture.LastStats.Path);
            Assert.IsTrue(done.All(PhotoStore.PhotoExists));
        }

        static Texture2D Load(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(t.LoadImage(File.ReadAllBytes(path)), "讀得懂 PNG：" + path);
            return t;
        }

        // ---- 不能拍的時候 ----

        [UnityTest]
        public IEnumerator NotOnADate_PressingTheKey_OnlyHints()
        {
            yield return EnterSandbox(ParkSpec.LocationId);
            Assert.IsNull(State.Story.CurrentDate);
            Assert.IsFalse(Mode.TryStart(out string why));
            Assert.AreEqual(PhotoTexts.NotInDate, why);
            Assert.AreEqual(PhotoMode.ModeState.Idle, Mode.State);
            Assert.IsNull(State.ActiveEvent, "沒有開始任何對話");
        }

        [UnityTest]
        public IEnumerator InAPrivatePlace_NotThisTime()
        {
            yield return EnterSandbox("his_room");
            State.Story.BeginDate("his_room", State.Clock.Day); // 【自動測試】就算有約會的紀錄
            Assert.IsFalse(Mode.TryStart(out string why));
            Assert.AreEqual(PhotoTexts.PrivatePlace, why, "私人地點這一輪不開放（之後由使用者決定）");
            Assert.IsNull(State.ActiveEvent);
        }

        [UnityTest]
        public IEnumerator DuringADialogue_NothingHappens()
        {
            yield return DateInThePark(Mood.Neutral);
            // 別的對話正在進行（這裡用一段事件和對話佔住）
            EventSession other = State.BeginEvent(new EventDefinition { id = "【自動測試】other_talk", characterId = Heroine });
            _ = Root.Dialogue.RunAsync(other, CharacterActor.Find(Heroine), PhotoDialogue.AskNode);
            yield return null;
            Assert.IsFalse(Mode.TryStart(out string why), "對話中按了不會進拍照模式");
            Assert.IsNull(Mode.Session);
            Assert.AreSame(other, State.ActiveEvent, "原本的事件沒有被換掉");
            yield return Root.Dialogue.StopAsync();
            other.End();
        }

        // ---- 問她 ----

        [UnityTest]
        public IEnumerator SheAgrees_PhotoMode_ThenLeavingPutsEverythingBack()
        {
            yield return DateInThePark(Mood.Neutral);
            CharacterActor her = CharacterActor.Find(Heroine);
            Vector3 herPosition = her.transform.position;
            Quaternion herRotation = her.transform.rotation;
            Camera eye = Root.Rig.Camera;
            int cameras = Camera.allCamerasCount;
            int wariness = Her.wariness, incidents = Root.PersonalSpace.IncidentCount;
            var seen = new List<string>();
            yield return AskHer(seen);
            ConsentResolution yes = State.Consent.Log.Last(r => r.RequestId == PhotoPermission.RequestId);
            Assert.AreEqual(ConsentOutcome.Accepted, yes.Outcome, "她答應了（同意閘門的結果）：" + string.Join("／", seen));
            yield return WaitActive();

            // 拍照模式：你的鏡頭停下來，多一台拍照的鏡頭和一台清成黑色的，平常的操作停住
            Assert.IsFalse(eye.enabled, "你的鏡頭先停下來");
            Assert.AreEqual(cameras + 1, Camera.allCamerasCount, "拍照的鏡頭＋畫面底色，你的鏡頭停下來");
            Assert.IsTrue(Root.Desktop.InDialogue, "平常的操作（走路、E、F、Q、左鍵、準心）停住");
            Assert.IsFalse(Root.PlayerController.enabled, "走路、轉頭停住");
            Camera photo = Mode.Session.Camera;
            Assert.AreSame(Mode.Session.Capture.Target, photo.targetTexture, "拍照的鏡頭算到 16:9 的貼圖");
            Assert.AreEqual(1920, photo.targetTexture.width);
            Assert.AreEqual(1080, photo.targetTexture.height);
            Assert.GreaterOrEqual(Mode.Session.Rig.HeightOf(photo.transform.position), PhotoSpec.MinCameraHeight - 1e-3f);

            Mode.EndNow("【自動測試】離開");
            yield return null;
            Assert.AreEqual(PhotoMode.ModeState.Idle, Mode.State);
            Assert.IsTrue(eye.enabled, "你的鏡頭回來了");
            Assert.AreEqual(cameras, Camera.allCamerasCount, "沒有留下多的鏡頭");
            Assert.IsFalse(Root.Desktop.InDialogue, "平常的操作回來了");
            Assert.AreSame(View, Root.Desktop.Dialogue, "桌面的按鍵接回原本的對話框");
            Assert.IsTrue(Root.PlayerController.enabled);
            Assert.AreEqual(herPosition, her.transform.position, "她回到原本的位置");
            Assert.AreEqual(herRotation.eulerAngles.y, her.transform.rotation.eulerAngles.y, 0.01f, "面向也回來了");
            Assert.IsNull(her.GetComponentInChildren<PhotoPoser>(), "姿勢拿掉了");
            Assert.AreEqual(wariness, Her.wariness, "拍照不碰戒心");
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount, "拍照模式沒有侵入個人空間（R13）");
            Assert.IsEmpty(Resources.FindObjectsOfTypeAll<RenderTexture>().Where(t => t != null && t.name.StartsWith("拍照：")).Select(t => t.name).ToArray(),
                "離開之後拍照的貼圖都放掉了（沒有拍照的時候不多開）");
        }

        [UnityTest]
        public IEnumerator SheIsTired_SaysNotToday_YouTakeItWell_TrustUp_NoAskingAgainThisDate_ButTheNextDateAsks()
        {
            yield return DateInThePark(Mood.Tired);
            int trust = Her.trust;
            var seen = new List<string>();
            yield return AskHer(seen, RespectLine);
            ConsentResolution no = State.Consent.Log.Last(r => r.RequestId == PhotoPermission.RequestId);
            Assert.AreEqual(ConsentOutcome.NotNow, no.Outcome, "她累的時候：今天不太想拍（R6）");
            Assert.IsTrue(seen.Any(l => l.Contains("不太想拍")), string.Join("／", seen));
            Assert.AreEqual(trust + ContentRules.TrustBonusForRespectingRefusal, Her.trust, "好好接受：信任 +3（R10）");
            Assert.AreEqual(PhotoMode.ModeState.Idle, Mode.State, "沒有進拍照模式");

            int asked = State.Consent.Log.Count(r => r.RequestId == PhotoPermission.RequestId);
            Assert.IsFalse(Mode.TryStart(out string why), "同一次約會不能再問（R7）");
            Assert.AreEqual(PhotoTexts.AlreadyRefused, why);
            Assert.IsNull(State.ActiveEvent, "連對話都不開");
            Assert.AreEqual(asked, State.Consent.Log.Count(r => r.RequestId == PhotoPermission.RequestId), "沒有再問同意閘門");

            // 隔天、新的約會：可以再問（她心情好了就答應）
            State.Story.FinishDate();
            State.Clock.Set(State.Clock.Day + 1, 19 * 60);
            State.Relationships.SetMood(Heroine, Mood.Happy);
            State.Story.BeginDate(ParkSpec.LocationId, State.Clock.Day);
            seen.Clear();
            yield return AskHer(seen);
            Assert.AreEqual(ConsentOutcome.Accepted, State.Consent.Log.Last(r => r.RequestId == PhotoPermission.RequestId).Outcome);
            yield return WaitActive();
        }

        [UnityTest]
        public IEnumerator EarlyInTheRelationship_NotYet()
        {
            yield return DateInThePark(Mood.Happy, trust: 0);
            var seen = new List<string>();
            yield return AskHer(seen, RespectLine);
            Assert.AreEqual(ConsentOutcome.NotYet, State.Consent.Log.Last(r => r.RequestId == PhotoPermission.RequestId).Outcome);
            Assert.IsTrue(seen.Any(l => l.Contains("還不太習慣被拍")), string.Join("／", seen));
        }

        [UnityTest]
        public IEnumerator Agreed_CountsForThisDateAndPlace_NoAskingAgain_ButAnotherPlaceAsks()
        {
            yield return DateInThePark(Mood.Neutral);
            var seen = new List<string>();
            yield return AskHer(seen);
            yield return WaitActive();
            Mode.EndNow("【自動測試】離開一下");
            int asked = State.Consent.Log.Count(r => r.RequestId == PhotoPermission.RequestId);
            Assert.IsTrue(Mode.TryStart(out string why), "這次約會、這個地點她答應過：直接進拍照模式 " + why);
            Assert.IsNull(State.ActiveEvent, "不用再問");
            yield return WaitActive();
            Assert.AreEqual(asked, State.Consent.Log.Count(r => r.RequestId == PhotoPermission.RequestId));
            Mode.EndNow("【自動測試】換地點");

            // 換了地點（新的約會）：要重問
            State.Story.FinishDate();
            yield return EnterSandbox(AquariumSpec.LocationId);
            State.Story.BeginDate(AquariumSpec.LocationId, State.Clock.Day);
            Assert.IsTrue(Mode.TryStart(out why), why);
            Assert.AreEqual(PhotoMode.ModeState.Asking, Mode.State, "換了地點要重問（R11）");
            yield return Choose(seen, AskLine);
            yield return FinishDialogue(seen);
        }

        // ---- 拍一張 ----

        [UnityTest]
        public IEnumerator Shoot_SavesA1920x1080Png_NextToTheSave_NotBlackOrWhite_AndWithoutTheOverlay()
        {
            yield return DateInThePark(Mood.Neutral);
            var seen = new List<string>();
            yield return AskHer(seen);
            yield return WaitActive();
            yield return null;
            int sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Length;
            Assert.IsNull(Mode.GetComponentInChildren<AudioSource>(true), "拍照模式沒有自己的音源");
            Time.timeScale = 0f; // 她不動（呼吸、眨眼都停住），參考圖和照片才比得起來
            yield return Shoot(1);
            Assert.AreEqual(sources, Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Length,
                "快門聲不常駐自己的音源（音源都在聲音服務的池裡；測試靜音時連暫時的都不建）");
            PhotoEntry entry = PhotoStore.EntriesFor(Mode.Session.MemoryId).Single();
            string path = PhotoStore.FullPath(entry.file);
            StringAssert.StartsWith(Path.GetFullPath(Path.Combine(_folder, PhotoStore.FolderName)), Path.GetFullPath(path), "照片在（換掉的）存檔旁邊");
            StringAssert.Contains("photo_d", entry.file);
            StringAssert.Contains("_park_01", entry.file);

            Texture2D photo = Load(path);
            Assert.AreEqual(PhotoSpec.Width, photo.width);
            Assert.AreEqual(PhotoSpec.Height, photo.height);
            Color32[] p = photo.GetPixels32();
            double mean = 0, sq = 0;
            foreach (Color32 c in p)
            {
                double l = 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
                mean += l;
                sq += l * l;
            }
            mean /= p.Length;
            double sd = System.Math.Sqrt(System.Math.Max(0, sq / p.Length - mean * mean));
            Debug.Log($"[拍照・測試] 照片平均亮度 {mean:F1}、標準差 {sd:F1}（0–255）；存檔 {PhotoCapture.LastStats.TotalMs:F0} ms、{PhotoCapture.LastStats.Bytes / 1024} KB");
            Assert.That(mean, Is.InRange(6.0, 245.0), "不是全黑也不是全白");
            Assert.Greater(sd, 4.0, "有內容（不是一片同樣的顏色）");

            // 和不畫提示的參考圖比：同一台鏡頭、同一個姿勢，只算場景
            string reference = Path.Combine(_folder, "【自動測試】reference.png");
            Mode.Session.RenderToPng(reference);
            Texture2D clean = Load(reference);
            Color32[] q = clean.GetPixels32();
            int brighter = 0;
            for (int i = 0; i < p.Length; i++)
            {
                float lp = 0.2126f * p[i].r + 0.7152f * p[i].g + 0.0722f * p[i].b;
                float lq = 0.2126f * q[i].r + 0.7152f * q[i].g + 0.0722f * q[i].b;
                if (lp - lq > 90f) brighter++;
            }
            float ratio = brighter / (float)p.Length;
            Debug.Log($"[拍照・測試] 照片比參考圖亮很多的像素：{ratio:P3}");
            Assert.Less(ratio, 0.003f, "照片裡沒有取景框、三分線、提示的字（白色的字和線會讓很多像素變亮）");
            Object.Destroy(photo);
            Object.Destroy(clean);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator ThreeShots_OneMemory_WithTheVenueTitle_AndTheAlbumLoadsEveryThumbnail()
        {
            yield return DateInThePark(Mood.Neutral);
            int memories = State.Story.MemoryCount;
            var seen = new List<string>();
            yield return AskHer(seen);
            yield return WaitActive();
            for (int i = 1; i <= 3; i++) yield return Shoot(i);
            Assert.AreEqual(memories + 1, State.Story.MemoryCount, "同一次約會拍三張只有一筆回憶（回憶的筆數是告白的條件，不能靠多按快門增加）");
            MemoryRecord m = State.Story.Memories.Last();
            Assert.AreEqual(PhotoStore.MemoryIdFor(State.Story.CurrentDate.Day, ParkSpec.LocationId), m.id);
            Assert.AreEqual(MemoryKind.Photo.ToString(), m.kind);
            Assert.AreEqual(ParkSpec.LocationId, m.venue);
            Assert.AreEqual("在公園拍的照片", m.title);
            Assert.IsFalse(string.IsNullOrEmpty(m.text), "那一句話是她當時說的");
            Assert.AreEqual(3, PhotoStore.EntriesFor(m.id).Count);
            Assert.IsTrue(PhotoAlbum.HasPhotos(m.id));
            Texture2D thumb = PhotoAlbum.Thumbnail(m.id);
            Assert.IsNotNull(thumb, "手機的相簿頁拿得到縮圖");
            Assert.AreEqual(PhotoSpec.ThumbWidth, thumb.width);

            // 相簿的縮圖牆：每一格的縮圖都讀得出來（不會有幾格一直停在「讀取中」）
            Mode.EndNow("【自動測試】看相簿");
            PhotoThumbnails.Clear();
            Assert.IsTrue(Mode.OpenAlbum(m.id, out string why), why);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(3, Mode.Album.Cells.Count);
            Assert.IsTrue(Mode.Album.Cells.All(c => !c.Missing && PhotoThumbnails.Get(c.Entry, loadNow: false) != null), "三格都有縮圖");
            Mode.Album.Close();
            yield return null;

            // 手機的相簿頁：這一筆回憶算「有照片」（旁邊會畫縮圖）；文字照舊
            Assert.AreEqual(1, Root.Phone.AlbumPhotoRowCount(), "手機的相簿頁：一筆有照片的回憶");
            StringAssert.Contains("在公園拍的照片", Root.Phone.BuildAlbumText());
        }

        [UnityTest]
        public IEnumerator TwelvePerDate_ThenEnough()
        {
            yield return DateInThePark(Mood.Neutral);
            var seen = new List<string>();
            yield return AskHer(seen);
            yield return WaitActive();
            for (int i = 1; i <= PhotoSpec.MaxPhotosPerDate; i++) yield return Shoot(i);
            Assert.IsFalse(Mode.Session.TryShoot(out string why), "第 13 張不拍");
            Assert.AreEqual(PhotoTexts.TooMany, why);
            Assert.AreEqual(PhotoTexts.TooMany, Mode.Session.Notice, "畫面上提示「這次拍得夠多了」");
        }

        [UnityTest]
        public IEnumerator MissingFiles_ShowAsGray_AndAnotherSavesPhotosNeverShowUp()
        {
            yield return DateInThePark(Mood.Neutral);
            string memoryId = PhotoStore.MemoryIdFor(State.Story.CurrentDate.Day, ParkSpec.LocationId);
            // 另一份存檔留下的同名照片（這份存檔沒有這筆回憶）
            Directory.CreateDirectory(PhotoStore.Folder);
            var stale = new Texture2D(8, 8);
            File.WriteAllBytes(PhotoStore.FullPath(PhotoStore.FileNameFor(memoryId, 1)), stale.EncodeToPNG());
            Object.Destroy(stale);
            PhotoStore.Reload();
            Assert.IsTrue(Mode.OpenAlbum(null, out string why), why);
            yield return null;
            Assert.AreEqual(0, Mode.Album.Cells.Count, "這份存檔沒有這筆回憶：別的存檔的照片不會跑進來");
            Mode.Album.Close();
            yield return null;

            var seen = new List<string>();
            yield return AskHer(seen);
            yield return WaitActive();
            yield return Shoot(1);
            yield return Shoot(2);
            List<PhotoEntry> entries = PhotoStore.EntriesFor(memoryId);
            Assert.AreEqual(new[] { 1, 2 }, entries.Select(e => e.seq).ToArray(), "第一次留下這筆回憶時，舊的同名照片清掉了");
            Mode.EndNow("【自動測試】看相簿");

            File.Delete(PhotoStore.FullPath(entries[0].file)); // 你把照片檔刪掉了
            Assert.IsTrue(Mode.OpenAlbum(memoryId, out why), why);
            yield return null;
            yield return null;
            Assert.AreEqual(2, Mode.Album.Cells.Count);
            Assert.IsTrue(Mode.Album.Cells[0].Missing, "照片不見了：灰格子");
            Assert.IsFalse(Mode.Album.Cells[1].Missing);
            Mode.Album.Enlarge();
            yield return null;
            Assert.IsTrue(Mode.Album.Enlarged, "放大不見的那一張也不出錯");
            Mode.Album.Move(1);
            yield return null;

            // 刪除要按兩次
            Mode.Album.Delete();
            Assert.IsTrue(Mode.Album.ConfirmingDelete, "第一次只是問");
            Assert.IsTrue(File.Exists(PhotoStore.FullPath(entries[1].file)));
            Mode.Album.Delete();
            Assert.IsFalse(File.Exists(PhotoStore.FullPath(entries[1].file)), "第二次才刪");
            Assert.AreEqual(1, PhotoStore.EntriesFor(memoryId).Count);
            Mode.Album.Close();
            yield return null;
            Assert.IsFalse(Root.Desktop.InDialogue, "相簿關上之後平常的操作回來了");
        }

        // ---- 鏡頭的限制（真的地點）----

        [UnityTest]
        public IEnumerator CameraRules_HoldUnderRandomInput_InTheRealPark()
        {
            yield return DateInThePark(Mood.Neutral);
            var seen = new List<string>();
            yield return AskHer(seen);
            yield return WaitActive();
            PhotoCameraRig rig = Mode.Session.Rig;
            Transform camera = Mode.Session.Camera.transform;
            var random = new System.Random(20261210);
            for (int step = 0; step < 1500; step++)
            {
                var c = PhotoCommand.None;
                c.Orbit = (float)(random.NextDouble() * 2 - 1) * 60f;
                c.Rise = (float)(random.NextDouble() * 2 - 1) * 0.8f;
                c.Dolly = (float)(random.NextDouble() * 2 - 1) * 1.2f;
                c.Zoom = (float)(random.NextDouble() * 2 - 1) * 20f;
                c.Pan = new Vector2((float)(random.NextDouble() * 2 - 1) * 0.5f, (float)(random.NextDouble() * 2 - 1) * 0.6f);
                Mode.Session.Tick(c, 0.016f);
                string where = $"第 {step} 步 {camera.position:F2}";
                Assert.GreaterOrEqual(rig.HeightOf(camera.position), PhotoSpec.MinCameraHeight - 1e-3f, where + "：太低（R16）");
                Assert.LessOrEqual(rig.HeightOf(camera.position), PhotoSpec.MaxCameraHeight + 1e-3f, where + "：太高");
                Assert.LessOrEqual(PhotoCameraRig.PitchUpDegrees(camera.rotation), PhotoSpec.MaxPitchUpDegrees + 0.05f, where + "：往上仰（R16）");
                Assert.GreaterOrEqual(rig.HorizontalDistance(camera.position), PhotoSpec.MinDistance - 1e-3f, where + "：太近（R13）");
                if (step % 100 == 0) yield return null;
            }
        }

        /// <summary>
        /// R16 的鏡頭高度是照<b>她腳下的地</b>量的（2026-12-10 合併時查到：以前照「進拍照模式那一刻你腳下的地」量）。
        /// 她站得比你高（階梯、平台、斜坡）或地板會動（摩天輪的車廂往上升）的時候，鏡頭的下限要跟著她走，
        /// 不會變成從比她低的地方往上拍；她比你低的時候，下限也是照她的地算。
        /// </summary>
        [UnityTest]
        public IEnumerator CameraFloor_IsHerFloor_FollowsWhenSheIsHigherOrTheFloorMoves()
        {
            yield return DateInThePark(Mood.Neutral);
            var seen = new List<string>();
            yield return AskHer(seen);
            yield return WaitActive();
            PhotoCameraRig rig = Mode.Session.Rig;
            Transform camera = Mode.Session.Camera.transform;
            CharacterActor her = CharacterActor.Find(Heroine);
            Assert.IsNotNull(her);
            float playerFloor = Root.Rig.Body.position.y;
            var random = new System.Random(20261210);
            foreach (float lift in new[] { 1.0f, 6.0f, -7.5f })
            {
                // 【自動測試】她腳下的地變高（平台、往上升的車廂）、再變低
                her.transform.position += Vector3.up * lift;
                for (int step = 0; step < 300; step++)
                {
                    var c = PhotoCommand.None;
                    c.Orbit = (float)(random.NextDouble() * 2 - 1) * 60f;
                    c.Rise = step < 150 ? -0.8f : (float)(random.NextDouble() * 2 - 1) * 0.8f; // 前一半一直往下推
                    c.Dolly = (float)(random.NextDouble() * 2 - 1) * 1.2f;
                    c.Pan = new Vector2((float)(random.NextDouble() * 2 - 1) * 0.5f, (float)(random.NextDouble() * 2 - 1) * 0.6f);
                    Mode.Session.Tick(c, 0.016f);
                    float herFloor = her.transform.position.y;
                    string where = $"她的地比你的高 {herFloor - playerFloor:F2}、第 {step} 步、鏡頭 {camera.position:F2}";
                    Assert.GreaterOrEqual(camera.position.y - herFloor, PhotoSpec.MinCameraHeight - 1e-3f, where + "：比她腳下的地高不到 1.2 公尺（R16）");
                    Assert.LessOrEqual(camera.position.y - herFloor, PhotoSpec.MaxCameraHeight + 1e-3f, where + "：太高");
                    Assert.AreEqual(camera.position.y - herFloor, rig.HeightOf(camera.position), 1e-3f, where + "：HeightOf 量的就是離她腳下的地多高");
                    Assert.LessOrEqual(PhotoCameraRig.PitchUpDegrees(camera.rotation), PhotoSpec.MaxPitchUpDegrees + 0.05f, where + "：往上仰（R16）");
                    Assert.GreaterOrEqual(rig.HorizontalDistance(camera.position), PhotoSpec.MinDistance - 1e-3f, where + "：太近（R13）");
                    if (step % 100 == 0) yield return null;
                }
            }
        }

        // ---- 她提議、拍貼機 ----

        [UnityTest]
        public IEnumerator SheOffers_WhenHappyDatingAndANewPlace_YouCanDeclineWithoutPenalty_OrAccept()
        {
            yield return DateInThePark(Mood.Happy);
            Assert.IsTrue(Mode.ShouldOffer(State.Story.CurrentDate, out string why), why);
            int trust = Her.trust, affection = Her.affection;
            var seen = new List<string>();
            Assert.IsTrue(Mode.TryOfferNow(out why), why);
            yield return Choose(seen, "今天先不用了。");
            yield return FinishDialogue(seen);
            Assert.IsTrue(seen.Any(l => l.Contains("要不要拍一張")), string.Join("／", seen));
            Assert.AreEqual(ConsentOutcome.Declined, State.Consent.Log.Last(r => r.RequestId == PhotoPermission.RequestId).Outcome);
            Assert.AreEqual(trust, Her.trust, "婉拒不扣分");
            Assert.AreEqual(affection, Her.affection);
            Assert.IsFalse(Mode.ShouldOffer(State.Story.CurrentDate, out _), "她一次約會只提議一次");
            Assert.IsFalse(Mode.Permission.WasRefused(State.Story.CurrentDate), "你婉拒她不算她拒絕你：你之後還是可以問");

            // 隔天：她又提議，這次答應
            State.Story.FinishDate();
            State.Clock.Set(State.Clock.Day + 1, 19 * 60);
            State.Story.BeginDate(ParkSpec.LocationId, State.Clock.Day);
            seen.Clear();
            Assert.IsTrue(Mode.TryOfferNow(out why), why);
            yield return Choose(seen, "好啊，我幫你拍。");
            yield return FinishDialogue(seen);
            yield return WaitActive();
            yield return Shoot(1);
            Mode.EndNow("【自動測試】");

            // 這個地方拍過了：之後的約會不再提議
            State.Story.FinishDate();
            State.Clock.Set(State.Clock.Day + 1, 19 * 60);
            State.Story.BeginDate(ParkSpec.LocationId, State.Clock.Day);
            Assert.IsFalse(Mode.ShouldOffer(State.Story.CurrentDate, out why));
            Assert.AreEqual("這個地方拍過了", why);
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            Assert.IsFalse(Mode.ShouldOffer(State.Story.CurrentDate, out _), "心情普通的時候不提議");
        }

        [UnityTest]
        public IEnumerator PhotoBooth_AutoShot_FixedCamera_CutePose_GoesIntoTheDateMemory()
        {
            yield return DateInThePark(Mood.Neutral);
            var booth = new GameObject("【自動測試】拍貼機的鏡頭");
            CharacterActor her = CharacterActor.Find(Heroine);
            booth.transform.position = her.transform.position + her.transform.forward * 0.7f + Vector3.up * 1.4f; // 太近、太低：照樣被限制推到合格的地方
            bool? result = null;
            Assert.IsTrue(Mode.TryTakeBoothPhoto(booth.transform, ok => result = ok, out string why), why);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (result == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(result == true, "自動拍好了");
            while (Mode.State != PhotoMode.ModeState.Idle && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(PhotoMode.ModeState.Idle, Mode.State, "拍完自己回去");
            while (PhotoStore.EntriesFor(PhotoStore.MemoryIdFor(State.Story.CurrentDate.Day, ParkSpec.LocationId)).Count == 0 && Time.realtimeSinceStartup < deadline)
                yield return null;
            List<PhotoEntry> entries = PhotoStore.EntriesFor(PhotoStore.MemoryIdFor(State.Story.CurrentDate.Day, ParkSpec.LocationId));
            Assert.AreEqual(1, entries.Count, "歸進這次約會的那一筆照片回憶");
            Assert.IsTrue(PhotoPoses.BoothPoses.Any(p => p.ToString() == entries[0].pose) || entries[0].pose == PhotoPoseId.SitPeace.ToString(),
                "可愛的姿勢：" + entries[0].pose);
            Assert.IsTrue(State.Story.HasMemory(entries[0].memoryId));
            Object.Destroy(booth);
        }
    }
}
