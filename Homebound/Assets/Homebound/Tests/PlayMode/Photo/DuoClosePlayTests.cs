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
using Homebound.Runtime.Protagonist;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode.Photo
{
    /// <summary>
    /// 【自動測試】合照的「靠著拍」（依偎；2026-12-10 晚上使用者看過照片之後加的）在 Boot 場景裡真的跑——補 <see cref="DuoPhotoPlayTests"/> 沒有走到的兩條路：
    /// <list type="bullet">
    /// <item>戀人、<b>她提議</b>一起拍（不是你問）→ 你答應 → 她接著問可不可以靠著你拍 → 你答應 → 依偎的站法。</item>
    /// <item>拍貼機裡的依偎（Explicit 的截圖）：機台有牆、站位不檢查「站不站得下」，而且他站在她後面一點——用她本人的模型看一眼。</item>
    /// </list>
    /// 男主角是真的模型（沒有模型檔時略過）。存檔一律換到暫存的地方。
    /// </summary>
    public class DuoClosePlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string Shots = "E:/Dev/hb/collect2-shots/";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        GameState State => Root.State;
        PhotoMode Mode => PhotoMode.Current;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _folder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "【自動測試】duo_close_" + System.Guid.NewGuid().ToString("N"));
            SaveSlot.PathOverride = Path.Combine(_folder, "save.json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            PhotoStore.Reload();
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            while ((Mode == null || !Mode.Ready) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(Mode);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (Mode != null) Mode.EndNow("【自動測試】結束");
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

        static bool HasModel()
        {
            CharacterDefinition definition = ProtagonistBody.LoadDefinition();
            return definition != null && !string.IsNullOrEmpty(definition.vrmFile)
                && File.Exists(Path.Combine(Application.streamingAssetsPath, definition.vrmFile));
        }

        IEnumerator Enter(string locationId)
        {
            LocationDefinition definition = Root.Content.FindLocation(locationId);
            Assert.IsNotNull(definition, locationId);
            Assert.IsTrue(Root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 15f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(locationId, Root.Location.Id);
        }

        void SetHer(RelationshipStage stage, Mood mood)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = 30;
            her.affection = 30;
            her.trust = 15;
            her.wariness = 0;
            State.Relationships.Restore(states);
            State.Relationships.SetMood(Heroine, mood);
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
            Assert.IsNull(State.ActiveEvent, "那一小段事件結束了");
        }

        IEnumerator WaitDuo()
        {
            float deadline = Time.realtimeSinceStartup + 25f;
            while ((Mode.State != PhotoMode.ModeState.Active || Mode.Duo == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(PhotoMode.ModeState.Active, Mode.State, "進了合照（" + Mode.LastMessage + "）");
            Assert.IsNotNull(Mode.Duo, "是合照");
        }

        /// <summary>戀人、她心情好：她自己提一起拍 → 你答應 → 她問可不可以靠著你拍 → 你答應 → 依偎。兩個同意都來自同意閘門，數值不變。</summary>
        [UnityTest]
        public IEnumerator Lovers_SheOffersThePhoto_ThenAsksToLean_YouSayYesToBoth_Nestled_NoNumbers()
        {
            if (!HasModel()) Assert.Ignore("沒有男主角的模型檔");
            yield return Enter(ParkSpec.LocationId);
            SetHer(RelationshipStage.Lovers, Mood.Happy);
            State.Story.BeginDate(ParkSpec.LocationId, State.Clock.Day);
            (int f, int a, int t, int w) before = (Her.familiarity, Her.affection, Her.trust, Her.wariness);
            Assert.IsTrue(Mode.ShouldOfferTogether(State.Story.CurrentDate, out string why), why);
            var seen = new List<string>();
            Assert.IsTrue(Mode.TryOfferTogetherNow(out why), why);
            yield return Choose(seen, "好啊，一起。");
            yield return Choose(seen, "嗯，過來。");
            yield return FinishDialogue(seen);
            Assert.IsTrue(seen.Any(l => l.Contains("靠著")), "她問了可不可以靠著你拍：" + string.Join("／", seen));
            ConsentResolution together = State.Consent.Log.Last(r => r.RequestId == PhotoPermission.TogetherRequestId);
            ConsentResolution close = State.Consent.Log.Last(r => r.RequestId == PhotoPermission.CloseRequestId);
            Assert.AreEqual(ConsentOutcome.Accepted, together.Outcome);
            Assert.AreEqual(ConsentOutcome.Accepted, close.Outcome);
            Assert.AreEqual(Heroine, together.InitiatorId, "一起拍是她提的");
            Assert.AreEqual(Heroine, close.InitiatorId, "靠著拍也是她提的");
            Assert.Greater(close.Sequence, together.Sequence, "先答應一起拍，才問靠著拍");
            yield return WaitDuo();
            Assert.AreSame(DuoStances.Close, Mode.Duo.Stance, "依偎");
            Assert.AreEqual(DuoKind.Selfie, Mode.Duo.Kind, "她提的是自拍");
            DuoCheck check = Mode.Duo.Check();
            Assert.IsTrue(check.Ok, check.ToString());
            // 2026-12-10 使用者看到的：依偎的自拍裡她的臉像穿到男主角的左手臂後面。照真的骨頭量：她的頭在他肩膀的前面、視線沒有穿過他的上臂
            float settle = Time.realtimeSinceStartup + 1.2f;
            while (Time.realtimeSinceStartup < settle) yield return null;
            AssertHerFaceInFrontOfHisShoulder();
            Assert.IsTrue(Mode.Duo.PhoneHandOutOfFrame, "拿手機的那隻手在畫面外（照片裡看不到一隻空手）");
            Assert.AreEqual(before, (Her.familiarity, Her.affection, Her.trust, Her.wariness), "兩個同意都不改任何數值");
            Mode.EndNow("【自動測試】");
        }

        /// <summary>
        /// 【自動測試】依偎的自拍：她的臉沒有被他的肩膀擋住。照兩個人真的骨頭量——從鏡頭看，她的頭比他靠她那一邊的肩關節近（至少 5 公分）；
        /// 鏡頭到她兩隻眼睛的視線，離他那隻上臂（肩關節到手肘）的中線至少 6 公分（上臂加袖子的半徑）。
        /// </summary>
        void AssertHerFaceInFrontOfHisShoulder()
        {
            DuoPhotoSession duo = Mode.Duo;
            Animator hers = duo.Her.Actor.Body != null ? duo.Her.Actor.Body.Animator : null;
            Animator his = duo.Him.Actor.Body != null ? duo.Him.Actor.Body.Animator : null;
            Assert.IsNotNull(hers, "她有骨架");
            Assert.IsNotNull(his, "他有骨架");
            // 他在她的右手邊（Side > 0）時，他靠她那一邊的是左手
            bool innerIsLeft = duo.Shot.Side > 0;
            Transform shoulder = his.GetBoneTransform(innerIsLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform elbow = his.GetBoneTransform(innerIsLeft ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform head = hers.GetBoneTransform(HumanBodyBones.Head);
            Assert.IsNotNull(shoulder, "他的上臂");
            Assert.IsNotNull(elbow, "他的前臂");
            Assert.IsNotNull(head, "她的頭");
            Transform cam = duo.Camera.transform;
            Vector3 headCenter = head.position + Vector3.up * (duo.HerBody.HeadRadius * 0.6f);
            float headDepth = Vector3.Dot(headCenter - cam.position, cam.forward);
            float shoulderDepth = Vector3.Dot(shoulder.position - cam.position, cam.forward);
            Debug.Log($"[合照・測試] 依偎的自拍：她的頭離鏡頭 {headDepth:F3}、他靠她那一邊的肩膀 {shoulderDepth:F3}（她在前 {shoulderDepth - headDepth:F3}）；{duo.Check()}");
            Assert.Greater(shoulderDepth - headDepth, 0.05f, "從鏡頭看，她的頭在他肩膀的前面");
            foreach (HumanBodyBones eyeBone in new[] { HumanBodyBones.LeftEye, HumanBodyBones.RightEye })
            {
                Transform eye = hers.GetBoneTransform(eyeBone);
                Vector3 target = eye != null ? eye.position : headCenter;
                float clearance = SegmentDistance(cam.position, target, shoulder.position, elbow.position);
                string which = eyeBone == HumanBodyBones.LeftEye ? "左" : "右";
                Assert.Greater(clearance, 0.06f, $"鏡頭到她{which}眼的視線沒有穿過他的上臂（離上臂的中線 {clearance:F3}）");
            }
        }

        /// <summary>兩條線段之間最近的距離。</summary>
        static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-8f && e <= 1e-8f) return r.magnitude;
            if (a <= 1e-8f)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-8f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                    s = denom > 1e-8f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
        }

        /// <summary>戀人、她提議一起拍、你答應；她問靠著拍、你說並排就好 → 貼著並排，照樣進合照、沒有任何代價。</summary>
        [UnityTest]
        public IEnumerator Lovers_SheOffersThePhoto_YouSaySideBySide_StillTakesThePhoto()
        {
            if (!HasModel()) Assert.Ignore("沒有男主角的模型檔");
            yield return Enter(ParkSpec.LocationId);
            SetHer(RelationshipStage.Lovers, Mood.Happy);
            State.Story.BeginDate(ParkSpec.LocationId, State.Clock.Day);
            (int f, int a, int t, int w) before = (Her.familiarity, Her.affection, Her.trust, Her.wariness);
            var seen = new List<string>();
            Assert.IsTrue(Mode.TryOfferTogetherNow(out string why), why);
            yield return Choose(seen, "好啊，一起。");
            yield return Choose(seen, "今天並排拍就好。");
            yield return FinishDialogue(seen);
            yield return WaitDuo();
            Assert.AreSame(DuoStances.Near, Mode.Duo.Stance, "貼著並排");
            Assert.IsFalse(Mode.Permission.IsCloseGranted(State.Story.CurrentDate, Root.Location.Id));
            Assert.IsFalse(Mode.Permission.WasRefused(State.Story.CurrentDate), "不是她拒絕你");
            Assert.AreEqual(before, (Her.familiarity, Her.affection, Her.trust, Her.wariness), "你說並排就好：什麼都不扣");
            Mode.EndNow("【自動測試】");
        }

        /// <summary>【自動測試】拍貼機裡的依偎（Explicit：交辦的人要看的時候才跑；圖寫到 E:/Dev/hb/collect2-shots/stance_close_booth_arcade.png）。</summary>
        [UnityTest, Explicit("截圖：交辦的人要看的時候才跑")]
        public IEnumerator Shot_Booth_Nestled()
        {
            if (!HasModel()) Assert.Ignore("沒有男主角的模型檔");
            if (Root.Content.FindLocation("arcade") == null) Assert.Ignore("沒有電玩場所");
            yield return Enter("arcade");
            ActivitySpot booth = ActivitySpot.Find(Root.Location.transform, "photo_booth");
            Assert.IsNotNull(booth);
            CharacterActor her = CharacterActor.Find(Heroine);
            Assert.IsNotNull(her, "她在電玩場所");
            her.transform.SetPositionAndRotation(booth.HeroineStand.position, booth.HeroineStand.rotation);
            SetHer(RelationshipStage.Lovers, Mood.Happy);
            State.Story.BeginDate("arcade", State.Clock.Day);
            ConsentResolution yes = State.Consent.PlayerAsks("【自動測試】duo@booth" + Time.frameCount, State.ConsentRequests.Get(PhotoPermission.TogetherRequestId),
                Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsTrue(yes.IsAccepted);
            Mode.Permission.Record(State.Story.CurrentDate, Root.Location.Id, yes);
            ConsentOffer offer = State.Consent.CharacterOffers("【自動測試】close@booth" + Time.frameCount, State.ConsentRequests.Get(PhotoPermission.CloseRequestId),
                Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsNotNull(offer);
            Mode.Permission.Record(State.Story.CurrentDate, Root.Location.Id, State.Consent.PlayerAnswers(offer, true, ParticipantCondition.Awake, ParticipantCondition.Awake));
            Mode.Body.BeginLoad();
            yield return Mode.Body.WaitLoaded(25f);
            Assert.IsTrue(Mode.TryStartDuo(DuoKind.Booth, out string why, booth.PhotoCamera), why);
            yield return WaitDuo();
            Assert.AreSame(DuoStances.Close, Mode.Duo.Stance);
            for (int i = 0; i < 20; i++) yield return null;
            DuoCheck check = Mode.Duo.Check();
            Directory.CreateDirectory(Shots);
            Mode.Duo.RenderToPng(Shots + "stance_close_booth_arcade.png");
            Debug.Log("[合照・測試] 拍貼機的依偎：" + check);
            Assert.IsTrue(check.Ok, check.ToString());
            Mode.EndNow("【自動測試】");
        }
    }
}
