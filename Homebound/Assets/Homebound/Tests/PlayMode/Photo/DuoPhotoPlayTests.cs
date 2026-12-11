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
using Homebound.Runtime.Collection;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Photo;
using Homebound.Runtime.Protagonist;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode.Photo
{
    /// <summary>
    /// 【自動測試】合照＋預設的男主角（第八批 collect2），在 Boot 場景裡真的跑：
    /// <list type="bullet">
    /// <item>男主角：平常不在場景裡；約會時在背景載好、藏著（真的模型：有表情、眨眼、視線；沒有個人空間和準心的膠囊）；換地點就放掉。</item>
    /// <item>按 C → 一起拍一張？ → 她答應 → 自拍 → 拍一張：Photos/duo_…png、合照的紀錄、收藏多一樣、回憶的數量不變；離開之後她回到原本的樣子、他收回去。</item>
    /// <item>她說今天不要 → 好好接受（信任 +3 一次）→ 這次約會兩種拍照都不能再問。她提議、你婉拒：不扣分。</item>
    /// <item>請人幫忙拍：鏡頭在兩個人中間的正前方。私人地點不能拍。那天晚上的訊息。</item>
    /// <item>你很矮、很高（1.50、2.00）：在真的公園裡照樣構得出圖、規則照守（頭的大小在 EditMode 的 DuoPhotoTests 測）。</item>
    /// </list>
    /// 這個副本裡她是膠囊（身材照主專案量的 1.54 公尺算），男主角是真的模型（公版，不在時是 01-Navy-Tailoring；都沒有時略過）。存檔一律換到暫存的地方。
    /// </summary>
    public class DuoPhotoPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string TogetherLine = "一起拍一張？";
        const string SelfieLine = "自拍吧。我拿手機。";
        const string HelperLine = "請人幫忙拍。";
        const string RespectLine = "好，沒關係。下次再一起拍。";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        GameState State => Root.State;
        PhotoMode Mode => PhotoMode.Current;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _folder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "【自動測試】duo_" + System.Guid.NewGuid().ToString("N"));
            SaveSlot.PathOverride = Path.Combine(_folder, "save.json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            PhotoStore.Reload();
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            while ((Mode == null || !Mode.Ready) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(Mode);
            Assert.IsNotNull(Mode.Body, "男主角的身體跟著拍照模式建好了");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (Mode != null) Mode.EndNow("【自動測試】結束");
            ProtagonistBody.PreloadInTests = false;
            SaveSlot.PathOverride = null;
            PhotoStore.Reload();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            try
            {
                if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            }
            catch (IOException)
            {
                // 背景還在寫最後一張
            }
        }

        // ---- 工具（照 PhotoModePlayTests）----

        // 第八批 collect3：男主角是公版（Characters/Player/HB_M_Protagonist_Base.vrm），不在時退回 01-Navy-Tailoring：兩個檔有哪一個就用哪一個
        static bool HasModel() => File.Exists(ProtagonistBody.ResolveModelPath() ?? string.Empty);

        IEnumerator EnterSandbox(string locationId)
        {
            LocationDefinition definition = Root.Content.FindLocation(locationId);
            Assert.IsNotNull(definition, locationId);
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

        IEnumerator DateInThePark(Mood mood, RelationshipStage stage = RelationshipStage.Dating, int trust = 10)
        {
            yield return EnterSandbox(ParkSpec.LocationId);
            SetHer(stage, 20, trust, mood);
            Assert.IsNotNull(CharacterActor.Find(Heroine), "她在公園");
            State.Story.BeginDate(ParkSpec.LocationId, State.Clock.Day);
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
            seen.Add("［選］" + option);
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted);
        }

        IEnumerator FinishDialogue(List<string> seen)
        {
            yield return ContinueUntilChoiceOrEnd(seen);
            Assert.IsFalse(View.IsChoosing, "還有選項沒選：" + string.Join("／", View.Options));
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((State.ActiveEvent != null || Root.Dialogue.IsRunning) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(State.ActiveEvent, "問她的那一小段事件結束了");
        }

        IEnumerator WaitDuo()
        {
            float deadline = Time.realtimeSinceStartup + 25f;
            while ((Mode.State != PhotoMode.ModeState.Active || Mode.Duo == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(PhotoMode.ModeState.Active, Mode.State, "進了合照（" + Mode.LastMessage + "）");
            Assert.IsNotNull(Mode.Duo, "是合照，不是「你拍她」");
        }

        IEnumerator ShootDuo(int expected)
        {
            string group = Mode.Duo.Group;
            Assert.IsTrue(Mode.Duo.TryShoot(out string why), why);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline)
            {
                List<PhotoEntry> entries = PhotoStore.EntriesFor(group);
                if (entries.Count >= expected && entries.All(PhotoStore.PhotoExists) && !Mode.Duo.ShotPending) break;
                yield return null;
            }
            Assert.AreEqual(expected, PhotoStore.EntriesFor(group).Count, "合照收進索引");
        }

        const string CloseYes = "嗯，過來。";
        const string CloseNo = "今天並排拍就好。";

        /// <summary>
        /// 按 C → 一起拍一張？ → 她回答（答應的話選 kindLine；被拒絕時選 answerToRefusal）。
        /// 戀人：她答應之後會問可不可以靠著你拍，closeAnswer 是你的回答（<see cref="CloseYes"/> 或 <see cref="CloseNo"/>）。
        /// </summary>
        IEnumerator AskTogether(List<string> seen, string kindLine, string answerToRefusal = null, string closeAnswer = null)
        {
            Assert.IsTrue(Mode.TryStart(out string why), "可以問：" + why);
            Assert.AreEqual(PhotoDialogue.AskEventId, State.ActiveEvent.EventId);
            yield return Choose(seen, TogetherLine);
            if (answerToRefusal != null) yield return Choose(seen, answerToRefusal);
            else
            {
                if (closeAnswer != null) yield return Choose(seen, closeAnswer);
                if (kindLine != null) yield return Choose(seen, kindLine);
            }
            yield return FinishDialogue(seen);
        }

        // ---- 男主角的身體 ----

        [UnityTest]
        public IEnumerator Protagonist_NotInTheScene_LoadsInTheBackgroundOnADate_RealModel_ReleasedWhenTheLocationChanges()
        {
            if (!HasModel()) Assert.Ignore("沒有男主角的模型（公版和紺青西裝的母版都不在；不進版本控制）");
            ProtagonistBody body = Mode.Body;
            yield return EnterSandbox(ParkSpec.LocationId);
            ProtagonistBody.PreloadInTests = true;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.IsFalse(body.IsLoaded || body.IsLoading, "沒有約會：不載");
            SetHer(RelationshipStage.Dating, 20, 10, Mood.Neutral);
            State.Story.BeginDate(ParkSpec.LocationId, State.Clock.Day);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!body.IsLoaded && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(body.IsLoaded, "約會開始：在背景載好了（" + body.LastMessage + "）");
            CharacterActor him = body.Actor;
            Assert.IsFalse(him.IsPlaceholder, "真的模型");
            Assert.IsFalse(him.gameObject.activeSelf, "平常不在場景裡（藏著）");
            Assert.IsNull(CharacterActor.Find(CharacterIds.Player), "找不到啟用中的男主角");
            Assert.AreEqual(CharacterIds.Player, him.CharacterId);
            Assert.IsNotNull(him.Face, "有表情");
            Assert.IsNotNull(him.Blink, "會眨眼");
            Assert.IsNotNull(him.Gaze, "有視線");
            Assert.IsNull(him.GetComponentInChildren<CharacterPresence>(true), "沒有個人空間（她專用的）");
            Assert.IsNull(him.GetComponentInChildren<Collider>(true), "沒有準心用的膠囊");
            Assert.AreEqual(Path.GetFullPath(ProtagonistBody.ResolveModelPath()), Path.GetFullPath(CharacterLoader.ModelPathOf(him)), "模型是定義檔指定的那一個（公版；不在時是乘客的母版）");
            Assert.IsTrue(him.Face.Supports(FaceExpression.Happy), "合照的笑做得到（VRM 的 joy）");
            Assert.IsTrue(him.Face.Supports(FaceExpression.Relaxed), "合照的微笑做得到（VRM 的 fun：閉著嘴的笑）");
            // 臉不接影子（頭髮的影子落在臉上會變成一條一條的亮帶）；身體、頭髮照常接
            int shadowlessFace = 0, otherWithSwitch = 0;
            foreach (SkinnedMeshRenderer r in him.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty(CharacterFade.ShadowlessId)) continue;
                    bool face = r.name.StartsWith("Face");
                    Assert.AreEqual(face ? 1f : 0f, m.GetFloat(CharacterFade.ShadowlessId), 1e-4f, r.name + "／" + m.name + "：只有臉不接影子");
                    if (face) shadowlessFace++;
                    else otherWithSwitch++;
                }
            Assert.Greater(shadowlessFace, 0, "臉上真的有材質被設成不接影子（不是因為沒有這個開關而空過）");
            Assert.Greater(otherWithSwitch, 0, "身體、頭髮的材質也有這個開關，而且是關的");
            CharacterActor herNow = CharacterActor.Find(Heroine);
            if (herNow != null)
                foreach (Renderer r in herNow.GetComponentsInChildren<Renderer>(true))
                    foreach (Material m in r.sharedMaterials)
                        if (m != null && m.HasProperty(CharacterFade.ShadowlessId)) Assert.AreEqual(0f, m.GetFloat(CharacterFade.ShadowlessId), 1e-4f, "她的材質不動：" + m.name);
            Assert.AreEqual(1, body.LoadCount);

            // 擺出來、量骨頭：身高、頭、肩寬都是真的
            Assert.IsTrue(body.Show(CharacterActor.Find(Heroine).transform.position + Vector3.right * 2f, Vector3.forward));
            yield return null;
            yield return null;
            DuoBody measured = DuoBodies.Measure(him, male: true);
            Debug.Log("[合照・測試] 男主角量到的身體：" + measured + "；烘出來的身高 " + ProtagonistBody.MeasureStandingHeight(him).ToString("F3"));
            Assert.That(measured.Height, Is.InRange(1.70f, 1.86f), "男主角（公版或紺青西裝的母版）站直約 1.77 公尺");
            Assert.That(measured.ShoulderHalfWidth, Is.InRange(0.15f, 0.32f));
            Assert.That(measured.EyeHeight, Is.InRange(1.55f, 1.72f));
            body.Hide();
            Assert.IsFalse(him.gameObject.activeSelf);

            // 換地點：放掉
            State.Story.FinishDate();
            yield return EnterSandbox(AquariumSpec.LocationId);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(body.IsLoaded, "換了地點：放掉了");
            Assert.IsTrue(him == null, "模型刪掉了（貼圖跟著釋放）");
        }

        // ---- 一起拍一張 ----

        [UnityTest]
        public IEnumerator AskTogether_SheAgrees_Selfie_SavesADuoPng_CollectionPlusOne_NoMemory_NoNumbers()
        {
            if (!HasModel()) Assert.Ignore("沒有男主角的模型");
            yield return DateInThePark(Mood.Neutral);
            CharacterActor her = CharacterActor.Find(Heroine);
            Vector3 herPosition = her.transform.position;
            Quaternion herRotation = her.transform.rotation;
            Camera eye = Root.Rig.Camera;
            int cameras = Camera.allCamerasCount;
            int memories = State.Story.MemoryCount, milestone = State.Story.MilestoneMemoryCount;
            (int f, int a, int t, int w) before = (Her.familiarity, Her.affection, Her.trust, Her.wariness);
            int incidents = Root.PersonalSpace.IncidentCount;
            var seen = new List<string>();
            yield return AskTogether(seen, SelfieLine);
            ConsentResolution yes = State.Consent.Log.Last(r => r.RequestId == PhotoPermission.TogetherRequestId);
            Assert.AreEqual(ConsentOutcome.Accepted, yes.Outcome, "她答應了（同意閘門）：" + string.Join("／", seen));
            yield return WaitDuo();
            DuoPhotoSession duo = Mode.Duo;
            Assert.AreEqual(DuoKind.Selfie, duo.Kind);
            Assert.IsTrue(Mode.Body.IsShown, "男主角擺出來了");
            Assert.IsFalse(eye.enabled, "你的鏡頭停下來");
            Assert.IsTrue(Root.Desktop.InDialogue, "平常的操作停住");
            DuoCheck check = duo.Check();
            Debug.Log("[合照・測試] 自拍：" + check + "；她 " + duo.HerBody + "；你 " + duo.HisBody);
            Assert.IsTrue(check.Ok, check.ToString());
            Assert.GreaterOrEqual(duo.HerSurfaceDistance, PhotoSpec.BodyClearance, "到她身體表面（照她真的骨頭）至少 0.35");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(duo.PhoneHandOutOfFrame, "拿手機的那隻手在畫面外（照片裡看不到一隻空手）");

            yield return ShootDuo(1);
            PhotoEntry entry = PhotoStore.EntriesFor(duo.Group).Single();
            StringAssert.StartsWith("duo_d", entry.file);
            StringAssert.Contains("_park_01", entry.file);
            Assert.IsTrue(entry.duo);
            Assert.AreEqual("selfie", entry.kind);
            StringAssert.StartsWith(Path.GetFullPath(Path.Combine(_folder, PhotoStore.FolderName)), Path.GetFullPath(PhotoStore.FullPath(entry.file)), "照片在（換掉的）存檔旁邊");
            Assert.AreEqual(1, State.Collection.Duo.Count, "合照的紀錄：一筆");
            Assert.AreEqual("selfie", State.Collection.Duo[0].kind);
            if (CollectionContent.ActiveFor(State)) Assert.IsTrue(State.Collection.Has("duo_selfie_first"), "收藏多一樣：第一張一起拍的照片");
            Assert.AreEqual(memories, State.Story.MemoryCount, "合照不是回憶");
            Assert.AreEqual(milestone, State.Story.MilestoneMemoryCount);
            Assert.AreEqual(before, (Her.familiarity, Her.affection, Her.trust, Her.wariness), "答應合照、拍照都不改任何數值");
            if (CollectionContent.ActiveFor(State)) StringAssert.Contains("一起拍了 1 張", Root.Phone.BuildKeepsakesText(), "收藏頁的合照那一組：張數");
            Assert.AreEqual(1, Root.Phone.KeepsakeDuoThumbnailCount(), "收藏頁的合照那一組：畫一張縮圖");
            Assert.AreEqual(1, PhotoAlbum.DuoGroups(State).Count, "V 的相簿多一組「合照」");

            Mode.EndNow("【自動測試】離開");
            yield return null;
            Assert.AreEqual(PhotoMode.ModeState.Idle, Mode.State);
            Assert.IsTrue(eye.enabled, "你的鏡頭回來了");
            Assert.AreEqual(cameras, Camera.allCamerasCount, "沒有留下多的鏡頭");
            Assert.IsFalse(Root.Desktop.InDialogue);
            Assert.IsFalse(Mode.Body.IsShown, "男主角收回去了");
            Assert.IsTrue(Mode.Body.IsLoaded, "模型留著（同一次約會再拍不用重載）");
            Assert.AreEqual(herPosition, her.transform.position, "她回到原本的位置");
            Assert.AreEqual(herRotation.eulerAngles.y, her.transform.rotation.eulerAngles.y, 0.01f);
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount, "沒有侵入個人空間（R13）");

            // 這次約會、這個地點她答應過：再按 C 直接回到合照（不再問）
            int asked = State.Consent.Log.Count(r => r.RequestId == PhotoPermission.TogetherRequestId);
            Assert.IsTrue(Mode.TryStart(out string why), why);
            Assert.IsNull(State.ActiveEvent, "不用再問");
            yield return WaitDuo();
            Assert.AreEqual(asked, State.Consent.Log.Count(r => r.RequestId == PhotoPermission.TogetherRequestId));
            Mode.EndNow("【自動測試】");

            // 那天晚上：約會結束、她回家之後，她回一句
            int messages = State.Phone.Messages.Count;
            State.Story.FinishDate();
            DuoCollection.DeliverNow(State);
            Assert.AreEqual(messages + 1, State.Phone.Messages.Count, "她回了一則訊息");
            StringAssert.Contains("收到了", State.Phone.Messages.Last().text);
        }

        [UnityTest]
        public IEnumerator SheIsTired_SaysNotToday_YouTakeItWell_TrustOnce_AndBothKindsAreClosedThisDate()
        {
            yield return DateInThePark(Mood.Tired);
            int trust = Her.trust;
            var seen = new List<string>();
            yield return AskTogether(seen, null, RespectLine);
            Assert.AreEqual(ConsentOutcome.NotNow, State.Consent.Log.Last(r => r.RequestId == PhotoPermission.TogetherRequestId).Outcome);
            Assert.IsTrue(seen.Any(l => l.Contains("不太想拍")), string.Join("／", seen));
            Assert.AreEqual(trust + ContentRules.TrustBonusForRespectingRefusal, Her.trust, "好好接受：信任 +3（R10）");
            Assert.AreEqual(PhotoMode.ModeState.Idle, Mode.State, "沒有進合照");
            Assert.IsFalse(Mode.Body.IsShown);

            Assert.IsFalse(Mode.TryStart(out string why), "同一次約會兩種都不能再問（R7：拒絕算同一家）");
            Assert.AreEqual(PhotoTexts.AlreadyRefused, why);
            Assert.IsNull(State.ActiveEvent, "連對話都不開");
            Assert.IsFalse(Mode.ShouldOffer(State.Story.CurrentDate, out _), "她也不會提議「你拍她」");
            Assert.IsFalse(Mode.ShouldOfferTogether(State.Story.CurrentDate, out _), "也不會提議合照");
            Assert.AreEqual(trust + ContentRules.TrustBonusForRespectingRefusal, Her.trust, "一次約會最多加一次");
        }

        [UnityTest]
        public IEnumerator SheOffersTogether_WhenHappy_YouDecline_NoPenalty_YouCanStillAsk()
        {
            yield return DateInThePark(Mood.Happy);
            Assert.IsTrue(Mode.ShouldOfferTogether(State.Story.CurrentDate, out string why), why);
            (int f, int a, int t, int w) before = (Her.familiarity, Her.affection, Her.trust, Her.wariness);
            var seen = new List<string>();
            Assert.IsTrue(Mode.TryOfferTogetherNow(out why), why);
            yield return Choose(seen, "今天先不用了。");
            yield return FinishDialogue(seen);
            Assert.IsTrue(seen.Any(l => l.Contains("一起拍一張")), string.Join("／", seen));
            Assert.AreEqual(ConsentOutcome.Declined, State.Consent.Log.Last(r => r.RequestId == PhotoPermission.TogetherRequestId).Outcome);
            Assert.AreEqual(before, (Her.familiarity, Her.affection, Her.trust, Her.wariness), "婉拒不扣分");
            Assert.IsFalse(Mode.Permission.WasRefused(State.Story.CurrentDate), "你婉拒她不算她拒絕你：之後還是可以問");
            Assert.IsFalse(Mode.ShouldOfferTogether(State.Story.CurrentDate, out _), "她一次約會只提議一次");
        }

        [UnityTest]
        public IEnumerator Helper_TheCameraIsInFrontOfYouBoth_AndHerMessageComesThatNight()
        {
            if (!HasModel()) Assert.Ignore("沒有男主角的模型");
            yield return DateInThePark(Mood.Neutral, RelationshipStage.Lovers);
            (int f, int a, int t, int w) before = (Her.familiarity, Her.affection, Her.trust, Her.wariness);
            var seen = new List<string>();
            // 戀人：她答應之後問可不可以靠著你拍；這一次你說並排就好
            yield return AskTogether(seen, HelperLine, closeAnswer: CloseNo);
            Assert.IsTrue(seen.Any(l => l.Contains("靠著")), "她問了可不可以靠著你拍：" + string.Join("／", seen));
            Assert.IsTrue(seen.Any(l => l.Contains("幫忙")), "旁白：請人幫忙：" + string.Join("／", seen));
            Assert.AreEqual(ConsentOutcome.Declined, State.Consent.Log.Last(r => r.RequestId == PhotoPermission.CloseRequestId).Outcome);
            Assert.AreEqual(before, (Her.familiarity, Her.affection, Her.trust, Her.wariness), "你說並排就好：什麼都不扣");
            yield return WaitDuo();
            DuoPhotoSession duo = Mode.Duo;
            Assert.AreEqual(DuoKind.Helper, duo.Kind);
            Assert.AreSame(DuoStances.Near, duo.Stance, "戀人、你說並排就好：貼著並排");
            Assert.That(duo.Check().ShoulderGap, Is.InRange(-0.001f, 0.05f), "貼著並排：肩膀之間不到 5 公分");
            DuoCheck check = duo.Check();
            Assert.IsTrue(check.Ok, check.ToString());
            Vector3 mid = (duo.Shot.HerPosition + duo.Shot.HisPosition) * 0.5f;
            float distance = new Vector2(duo.Shot.CameraPosition.x - mid.x, duo.Shot.CameraPosition.z - mid.z).magnitude;
            Assert.That(distance, Is.InRange(DuoSpec.HelperMinDistance - 0.01f, DuoSpec.HelperDistance + 0.01f), "兩個人中間的正前方");
            yield return ShootDuo(1);
            Mode.EndNow("【自動測試】");
            State.Story.FinishDate();
            DuoCollection.DeliverNow(State);
            StringAssert.Contains("［照片］", State.Phone.Messages.Last().text, "請人拍用她的手機：晚上她傳給你");
        }

        /// <summary>
        /// 戀人的合照（2026-12-10 晚上你的話：「情侶拍照應該是合理的會依偎彼此」）：她答應一起拍之後問「可以靠著你拍嗎？」，你答應 →
        /// 依偎的站法（她在你前面一點、肩膀疊在你身前、頭靠過來）。同意只來自同意閘門；不改任何數值、不寫回憶、不算侵入個人空間。
        /// 同一次約會、同一個地點再按 C：直接回到依偎的合照，不再問。
        /// </summary>
        [UnityTest]
        public IEnumerator Lovers_SheAsksToLeanOnYou_YouSayYes_NestledStance_NoNumbers_AndItHoldsForThisDateHere()
        {
            if (!HasModel()) Assert.Ignore("沒有男主角的模型");
            yield return DateInThePark(Mood.Happy, RelationshipStage.Lovers);
            (int f, int a, int t, int w) before = (Her.familiarity, Her.affection, Her.trust, Her.wariness);
            int memories = State.Story.MemoryCount;
            int incidents = Root.PersonalSpace.IncidentCount;
            var seen = new List<string>();
            yield return AskTogether(seen, SelfieLine, closeAnswer: CloseYes);
            ConsentResolution close = State.Consent.Log.Last(r => r.RequestId == PhotoPermission.CloseRequestId);
            Assert.AreEqual(ConsentOutcome.Accepted, close.Outcome, string.Join("／", seen));
            Assert.AreEqual(Heroine, close.InitiatorId, "是她提的（你回答）");
            Assert.IsTrue(Mode.Permission.IsCloseGranted(State.Story.CurrentDate, Root.Location.Id));
            yield return WaitDuo();
            DuoPhotoSession duo = Mode.Duo;
            Assert.AreSame(DuoStances.Close, duo.Stance, "依偎");
            DuoCheck check = duo.Check();
            Debug.Log("[合照・測試] 依偎的自拍：" + check);
            Assert.IsTrue(check.Ok, check.ToString());
            Assert.Less(check.ShoulderGap, -0.05f, "肩膀重疊");
            Assert.Less(Vector3.Dot(duo.Shot.HisPosition - duo.Shot.HerPosition, duo.Shot.Forward), -0.05f, "她在你前面一點");
            Assert.GreaterOrEqual(duo.HerSurfaceDistance, PhotoSpec.BodyClearance, "鏡頭到她身體表面照舊至少 0.35");
            for (int i = 0; i < 5; i++) yield return null;
            yield return ShootDuo(1);
            Assert.AreEqual(before, (Her.familiarity, Her.affection, Her.trust, Her.wariness), "靠著拍不改任何數值");
            Assert.AreEqual(memories, State.Story.MemoryCount, "不是回憶");
            Assert.AreEqual(incidents, Root.PersonalSpace.IncidentCount, "不算侵入個人空間（她提議、你答應的）");
            Mode.EndNow("【自動測試】離開");
            yield return null;

            // 同一次約會、同一個地點再按 C：不再問，還是依偎
            int asked = State.Consent.Log.Count;
            Assert.IsTrue(Mode.TryStart(out string why), why);
            Assert.IsNull(State.ActiveEvent, "不用再問");
            yield return WaitDuo();
            Assert.AreSame(DuoStances.Close, Mode.Duo.Stance);
            Assert.AreEqual(asked, State.Consent.Log.Count);
            Mode.EndNow("【自動測試】");
        }

        /// <summary>曖昧（還不是戀人）：肩並肩——不問靠著拍，但也不再站得像陌生人。</summary>
        [UnityTest]
        public IEnumerator Dating_ShoulderToShoulder_NoCloseQuestion()
        {
            if (!HasModel()) Assert.Ignore("沒有男主角的模型");
            yield return DateInThePark(Mood.Happy);
            var seen = new List<string>();
            yield return AskTogether(seen, SelfieLine);
            Assert.IsFalse(State.Consent.Log.Any(r => r.RequestId == PhotoPermission.CloseRequestId), "曖昧：她不會問靠著拍");
            yield return WaitDuo();
            Assert.AreSame(DuoStances.Side, Mode.Duo.Stance);
            DuoCheck check = Mode.Duo.Check();
            Assert.IsTrue(check.Ok, check.ToString());
            Assert.That(check.ShoulderGap, Is.InRange(-0.001f, 0.06f), "肩並肩：肩膀之間不到 6 公分（原本 23 公分）");
            Mode.EndNow("【自動測試】");
        }

        /// <summary>拍照模式裡按 U 換成另一種：你拍她 → 一起拍（還沒問過：問她）→ 換回你拍她（答應過：不用再問）。</summary>
        [UnityTest]
        public IEnumerator Switch_FromYouPhotographingHer_ToTogether_AsksHer_AndBackWithoutAskingAgain()
        {
            if (!HasModel()) Assert.Ignore("沒有男主角的模型");
            yield return DateInThePark(Mood.Neutral);
            ConsentResolution yes = State.Consent.PlayerAsks("【自動測試】photo@switch", State.ConsentRequests.Get(PhotoPermission.RequestId),
                Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsTrue(yes.IsAccepted);
            Mode.Permission.Record(State.Story.CurrentDate, Root.Location.Id, yes);
            Assert.IsTrue(Mode.TryStart(out string why), why);
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((Mode.State != PhotoMode.ModeState.Active || Mode.Session == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(Mode.Session, "你拍她");
            StringAssert.Contains("U：換成一起拍", ((IPhotoView)Mode.Session).Controls, "畫面上寫著怎麼換");

            Assert.IsTrue(Mode.RequestSwitch(), "換成一起拍");
            deadline = Time.realtimeSinceStartup + 10f;
            while (State.ActiveEvent == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(PhotoDialogue.AskEventId, State.ActiveEvent.EventId, "一起拍還沒問過：問她（同意只在這一段事件裡有效）");
            var seen = new List<string>();
            yield return Choose(seen, SelfieLine);
            yield return FinishDialogue(seen);
            yield return WaitDuo();
            Assert.AreEqual(ConsentOutcome.Accepted, State.Consent.Log.Last(r => r.RequestId == PhotoPermission.TogetherRequestId).Outcome);

            int asked = State.Consent.Log.Count;
            Assert.IsTrue(Mode.RequestSwitch(), "換回你拍她");
            deadline = Time.realtimeSinceStartup + 10f;
            while ((Mode.State != PhotoMode.ModeState.Active || Mode.Session == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(Mode.Session, "回到你拍她");
            Assert.IsNull(Mode.Duo);
            Assert.IsNull(State.ActiveEvent, "你拍她答應過（這次約會、這個地點）：不用再問");
            Assert.AreEqual(asked, State.Consent.Log.Count, "沒有再問同意閘門");
            Assert.IsFalse(Mode.Body.IsShown, "男主角收回去了");
        }

        [UnityTest]
        public IEnumerator PrivatePlace_NoDuoEither()
        {
            yield return EnterSandbox("his_room");
            State.Story.BeginDate("his_room", State.Clock.Day);
            Assert.IsFalse(Mode.TryStart(out string why));
            Assert.AreEqual(PhotoTexts.PrivatePlace, why);
            Assert.IsFalse(Mode.TryOfferTogetherNow(out _));
            Assert.IsFalse(Mode.TryTakeDuoBoothPhoto(null, null, out why), "私人地點：拍貼機的合照也不行");
        }

        // ---- 很矮、很高 ----

        [UnityTest]
        public IEnumerator VeryShortAndVeryTall_InTheRealPark_BothHeadsInFrame_EveryRuleHolds()
        {
            if (!HasModel()) Assert.Ignore("沒有男主角的模型");
            yield return DateInThePark(Mood.Neutral);
            Mode.Body.BeginLoad();
            yield return Mode.Body.WaitLoaded(20f);
            Assert.IsTrue(Mode.Body.IsLoaded);
            CharacterActor him = Mode.Body.Actor;
            ConsentResolution yes = State.Consent.PlayerAsks("【自動測試】duo@heights", State.ConsentRequests.Get(PhotoPermission.TogetherRequestId),
                Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsTrue(yes.IsAccepted);
            Mode.Permission.Record(State.Story.CurrentDate, Root.Location.Id, yes);
            foreach (float height in new[] { 1.50f, 2.00f })
                foreach (DuoKind kind in new[] { DuoKind.Selfie, DuoKind.Helper })
                {
                    Mode.Body.Show(Vector3.down * 100f, Vector3.forward);
                    yield return null;
                    float natural = Mode.Body.NaturalHeight;
                    Assert.Greater(natural, 1.5f);
                    him.transform.localScale = Vector3.one * (height / natural);
                    Mode.Body.Hide();
                    Assert.IsTrue(Mode.TryStartDuo(kind, out string why), why);
                    yield return WaitDuo();
                    DuoPhotoSession duo = Mode.Duo;
                    DuoCheck check = duo.Check();
                    Debug.Log($"[合照・測試] 你 {height:F2} 公尺、{kind}：{check}；量到 {duo.HisBody}");
                    Assert.That(duo.HisBody.Height, Is.InRange(height - 0.08f, height + 0.08f), "量到的身高跟著縮放");
                    Assert.IsTrue(check.Ok, $"{height:F2}／{kind}：{check}");
                    Assert.IsTrue(check.HerHeadInFrame && check.HisHeadInFrame);
                    if (kind == DuoKind.Selfie) Assert.IsTrue(duo.PhoneHandOutOfFrame, "拿手機的那隻手在畫面外");
                    Mode.EndNow("【自動測試】");
                    yield return null;
                }
            him.transform.localScale = Vector3.one;
        }
    }
}
