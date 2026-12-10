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
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Photo;
using Homebound.Runtime.Protagonist;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode.Photo
{
    /// <summary>
    /// 【自動測試】合照的截圖（Explicit：交辦的人要看的時候才跑；寫進 E:/Dev/hb/collect2-shots/）。鏡頭一律在 1.2 公尺以上、不從下往上拍。
    /// <list type="bullet">
    /// <item>男主角站著：全身、半身，各正面和四分之三。</item>
    /// <item>三種情境的構圖（自拍、請人幫忙拍在公園；大頭貼在電玩場所的拍貼機裡）。</item>
    /// <item>你的身高 1.50、1.78、2.00：請人幫忙拍、自拍各一張。</item>
    /// </list>
    /// 這個副本裡她是膠囊（站姿的身材照主專案量的 1.54 公尺算）；兩個人真正的截圖交辦的人會在主專案補拍。
    /// </summary>
    public class DuoShotsPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string Shots = "E:/Dev/hb/collect2-shots/";
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        GameState State => Root.State;
        PhotoMode Mode => PhotoMode.Current;
        string _folder;
        readonly StringBuilder _notes = new StringBuilder();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "【自動測試】duo_shots_" + System.Guid.NewGuid().ToString("N"));
            SaveSlot.PathOverride = Path.Combine(_folder, "save.json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            PhotoStore.Reload();
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            while ((Mode == null || !Mode.Ready) && Time.realtimeSinceStartup < deadline) yield return null;
            Directory.CreateDirectory(Shots);
        }

        [TearDown]
        public void TearDown()
        {
            if (Mode != null) Mode.EndNow("【自動測試】結束");
            SaveSlot.PathOverride = null;
            PhotoStore.Reload();
            try
            {
                if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            }
            catch (IOException) { }
        }

        IEnumerator Enter(string locationId)
        {
            LocationDefinition definition = Root.Content.FindLocation(locationId);
            Assert.IsTrue(Root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 15f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
        }

        void DateAndYes(string locationId, RelationshipStage stage, bool close = false)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = 30;
            her.affection = 30;
            her.trust = 15;
            State.Relationships.Restore(states);
            State.Relationships.SetMood(Heroine, Mood.Happy);
            if (State.Story.CurrentDate != null) State.Story.FinishDate();
            State.Story.BeginDate(locationId, State.Clock.Day);
            ConsentResolution yes = State.Consent.PlayerAsks("【自動測試】duo@shots" + locationId + Time.frameCount, State.ConsentRequests.Get(PhotoPermission.TogetherRequestId),
                Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsTrue(yes.IsAccepted, yes.ToString());
            Mode.Permission.Record(State.Story.CurrentDate, Root.Location.Id, yes);
            if (!close) return;
            // 靠著拍：她提議、你答應（同意閘門）
            ConsentOffer offer = State.Consent.CharacterOffers("【自動測試】close@shots" + locationId + Time.frameCount, State.ConsentRequests.Get(PhotoPermission.CloseRequestId),
                Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsNotNull(offer, "戀人、心情好：她會提靠著拍");
            Mode.Permission.Record(State.Story.CurrentDate, Root.Location.Id, State.Consent.PlayerAnswers(offer, true, ParticipantCondition.Awake, ParticipantCondition.Awake));
            Assert.IsTrue(Mode.Permission.IsCloseGranted(State.Story.CurrentDate, Root.Location.Id));
        }

        IEnumerator Duo(DuoKind kind, string file, Transform lens = null, bool peace = true, PhotoPoseId herPose = PhotoPoseId.StandNatural)
        {
            Assert.IsTrue(Mode.TryStartDuo(kind, out string why, lens), why);
            float deadline = Time.realtimeSinceStartup + 25f;
            while ((Mode.State != PhotoMode.ModeState.Active || Mode.Duo == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(Mode.Duo, Mode.LastMessage);
            if (kind != DuoKind.Booth && peace) Mode.Duo.SetHisPose(DuoHisPose.Peace, instant: true);
            if (kind != DuoKind.Booth && herPose != PhotoPoseId.StandNatural) Mode.Duo.SetHerPose(herPose, instant: true);
            for (int i = 0; i < 20; i++) yield return null;
            DuoCheck check = Mode.Duo.Check();
            Assert.IsTrue(check.Ok, check.ToString());
            Mode.Duo.RenderToPng(Shots + file);
            _notes.AppendLine($"{file}：{kind}、你 {Mode.Duo.HisBody.Height:F2} m、她 {Mode.Duo.HerBody.Height:F2} m、站法 {Mode.Duo.Stance.Name}；{check}；視角 {Mode.Duo.Shot.Fov:F1}°");
            Mode.EndNow("【自動測試】");
            yield return null;
        }

        [UnityTest, Explicit("截圖：交辦的人要看的時候才跑")]
        public IEnumerator Shots_Protagonist_ThreeKinds_ThreeHeights()
        {
            if (!File.Exists(Path.Combine(Application.streamingAssetsPath, "Characters/Passengers/01-Navy-Tailoring.vrm"))) Assert.Ignore("沒有男主角的模型");
            yield return Enter(ParkSpec.LocationId);
            DateAndYes(ParkSpec.LocationId, RelationshipStage.Dating);
            ProtagonistBody body = Mode.Body;
            body.BeginLoad();
            yield return body.WaitLoaded(25f);
            Assert.IsTrue(body.IsLoaded, body.LastMessage);
            CharacterActor him = body.Actor;

            // ---- 男主角站著：全身、半身 × 正面、四分之三（她先藏起來，鏡頭在 1.2 公尺以上）----
            CharacterActor her = CharacterActor.Find(Heroine);
            Vector3 spot = her.transform.position + her.transform.forward * 1.5f;
            her.gameObject.SetActive(false);
            body.Show(spot, Vector3.forward);
            if (him.Face != null) him.Face.SetExpression(FaceExpression.Relaxed, 0.7f);
            var camObject = new GameObject("【自動測試】男主角的鏡頭");
            Camera camera = camObject.AddComponent<Camera>();
            PhotoSession.ConfigureCamera(camera, Root.Rig.Camera, Root);
            camera.aspect = (float)PhotoSpec.Width / PhotoSpec.Height;
            if (him.Gaze != null) him.Gaze.Viewer = camObject.transform;
            for (int i = 0; i < 10; i++) yield return null;
            float h = ProtagonistBody.MeasureStandingHeight(him);
            _notes.AppendLine($"男主角（01-Navy-Tailoring 原樣）站著的身高 {h:F3} m；量到的身體：{DuoBodies.Measure(him, true)}");
            foreach ((string name, float yaw, float distance, float height, float aim, float fov) in new[]
            {
                ("hero_full_front.png", 0f, 3.2f, 1.25f, 0.95f, 40f),
                ("hero_full_34.png", 40f, 3.2f, 1.25f, 0.95f, 40f),
                ("hero_half_front.png", 0f, 1.45f, 1.45f, 1.38f, 38f),
                ("hero_half_34.png", 40f, 1.45f, 1.45f, 1.38f, 38f),
            })
            {
                Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * Vector3.forward;
                camObject.transform.position = spot + dir * distance + Vector3.up * height;
                camObject.transform.LookAt(spot + Vector3.up * aim);
                camera.fieldOfView = fov;
                if (him.Gaze != null) him.Gaze.LookAtViewer(1e6f);
                for (int i = 0; i < 12; i++) yield return null;
                Assert.GreaterOrEqual(camObject.transform.position.y - spot.y, 1.2f, "鏡頭在 1.2 公尺以上");
                PhotoSession.RenderCameraToPng(camera, Shots + name);
                _notes.AppendLine($"{name}：鏡頭離地 {camObject.transform.position.y - spot.y:F2} m、距離 {distance:F2} m、視角 {fov:F0}°");
            }
            Object.Destroy(camObject);
            body.Hide();
            her.gameObject.SetActive(true);
            yield return null;

            // ---- 三種情境（自拍、請人幫忙拍：公園）----
            yield return Duo(DuoKind.Selfie, "duo_selfie_park.png");
            yield return Duo(DuoKind.Helper, "duo_helper_park.png");

            // ---- 身高 1.50、1.78、2.00 ----
            foreach (float height in new[] { 1.50f, 1.78f, 2.00f })
            {
                him.transform.localScale = Vector3.one * (height / h);
                yield return Duo(DuoKind.Helper, $"duo_height_{height * 100:F0}_helper.png");
                yield return Duo(DuoKind.Selfie, $"duo_height_{height * 100:F0}_selfie.png");
            }
            him.transform.localScale = Vector3.one;

            // ---- 大頭貼：電玩場所的拍貼機（她站在機台裡她的位置，鏡頭是機台的）----
            if (Root.Content.FindLocation("arcade") != null)
            {
                State.Story.FinishDate();
                yield return Enter("arcade");
                ActivitySpot booth = ActivitySpot.Find(Root.Location.transform, "photo_booth");
                Assert.IsNotNull(booth);
                CharacterActor h2 = CharacterActor.Find(Heroine);
                Assert.IsNotNull(h2, "她在電玩場所");
                h2.transform.SetPositionAndRotation(booth.HeroineStand.position, booth.HeroineStand.rotation);
                DateAndYes("arcade", RelationshipStage.Dating);
                body.BeginLoad();
                yield return body.WaitLoaded(25f);
                yield return Duo(DuoKind.Booth, "duo_booth_arcade.png", booth.PhotoCamera);
            }
            File.WriteAllText("E:/Dev/hb/tools-collect2/results/shots-notes.md", "# 截圖的數字（DuoShotsPlayTests）\n\n" + _notes, new UTF8Encoding(false));
        }

        /// <summary>
        /// 【自動測試】三種站法各拍幾張（Explicit；2026-12-10 晚上你說合照「跟陌生人差不多」之後重訂的）：
        /// 肩並肩（曖昧）、貼著並排（戀人、你說並排就好）、依偎（戀人、她提議你答應）。公園（晚上）和海邊（白天）各一輪。
        /// </summary>
        [UnityTest, Explicit("截圖：交辦的人要看的時候才跑")]
        public IEnumerator Shots_Stances_ShoulderToShoulder_Near_Nestled()
        {
            if (!File.Exists(Path.Combine(Application.streamingAssetsPath, "Characters/Passengers/01-Navy-Tailoring.vrm"))) Assert.Ignore("沒有男主角的模型");
            foreach (string venue in new[] { ParkSpec.LocationId, "beach" })
            {
                if (Root.Content.FindLocation(venue) == null) continue;
                if (State.Story.CurrentDate != null) State.Story.FinishDate();
                yield return Enter(venue);
                if (CharacterActor.Find(Heroine) == null)
                {
                    _notes.AppendLine($"{venue}：她不在場");
                    continue;
                }
                foreach ((string name, RelationshipStage stage, bool close) in new[]
                {
                    ("side", RelationshipStage.Dating, false),
                    ("near", RelationshipStage.Lovers, false),
                    ("close", RelationshipStage.Lovers, true),
                })
                {
                    DateAndYes(venue, stage, close);
                    ProtagonistBody body = Mode.Body;
                    body.BeginLoad();
                    yield return body.WaitLoaded(25f);
                    Assert.IsTrue(body.IsLoaded, body.LastMessage);
                    foreach (DuoKind kind in new[] { DuoKind.Selfie, DuoKind.Helper })
                    {
                        if (!DuoSpec.Allows(venue, kind)) continue;
                        yield return Duo(kind, $"stance_{name}_{DuoSpec.KindName(kind)}_{venue}.png", null, peace: false);
                        yield return Duo(kind, $"stance_{name}_{DuoSpec.KindName(kind)}_{venue}_ya.png", null, peace: true, herPose: PhotoPoseId.StandPeace);
                    }
                }
            }
            File.WriteAllText("E:/Dev/hb/tools-collect2/results/stance-notes.md", "# 三種站法（DuoShotsPlayTests）\n\n" + _notes, new UTF8Encoding(false));
        }

        /// <summary>
        /// 【自動測試】另一台電腦做的男主角公版（StreamingAssets/Characters/Player/HB_M_Protagonist_Base.vrm）在遊戲裡的樣子（Explicit）：
        /// 載不載得進來、站姿、微笑、幾條滑桿的兩端（直接設形狀鍵）、和她一起的合照。只拍穿著西裝的全身和肩膀以上，鏡頭 1.2 公尺以上。
        /// </summary>
        [UnityTest, Explicit("截圖：交辦的人要看的時候才跑")]
        public IEnumerator Shots_ProtagonistBase_InEngine()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Characters/Player/HB_M_Protagonist_Base.vrm");
            if (!File.Exists(path)) Assert.Ignore("沒有男主角的公版模型");
            string venue = Root.Content.FindLocation("beach") != null ? "beach" : ParkSpec.LocationId;
            ProtagonistBody.ModelPathProvider = _ => path;
            try
            {
                yield return Enter(venue);
                DateAndYes(venue, RelationshipStage.Lovers, close: true);
                ProtagonistBody body = Mode.Body;
                body.Release();
                float t0 = Time.realtimeSinceStartup;
                body.BeginLoad();
                yield return body.WaitLoaded(60f);
                Assert.IsTrue(body.IsLoaded, body.LastMessage);
                CharacterActor him = body.Actor;
                Assert.IsFalse(him.IsPlaceholder, "真的模型：" + body.LastMessage);
                _notes.AppendLine($"載入：{Time.realtimeSinceStartup - t0:F1} 秒；{body.LastMessage}；表情 Relaxed {(him.Face != null && him.Face.Supports(FaceExpression.Relaxed))}、Happy {(him.Face != null && him.Face.Supports(FaceExpression.Happy))}");
                SkinnedMeshRenderer[] meshes = him.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (SkinnedMeshRenderer r in meshes)
                {
                    int hb = 0, fix = 0;
                    for (int i = 0; i < r.sharedMesh.blendShapeCount; i++)
                    {
                        string n = r.sharedMesh.GetBlendShapeName(i);
                        if (n.StartsWith("HB_Fix_")) fix++;
                        else if (n.StartsWith("HB_")) hb++;
                    }
                    _notes.AppendLine($"網格 {r.name}：形狀鍵 {r.sharedMesh.blendShapeCount} 個（滑桿的方向鍵 {hb}、表情修正 {fix}）、材質 {r.sharedMaterials.Length}、頂點 {r.sharedMesh.vertexCount}");
                }

                CharacterActor her = CharacterActor.Find(Heroine);
                Vector3 spot = her.transform.position + her.transform.forward * 1.5f;
                her.gameObject.SetActive(false);
                body.Show(spot, Vector3.forward);
                if (him.Face != null) him.Face.SetExpression(FaceExpression.Relaxed, 0.7f);
                var camObject = new GameObject("【自動測試】男主角的鏡頭");
                Camera camera = camObject.AddComponent<Camera>();
                PhotoSession.ConfigureCamera(camera, Root.Rig.Camera, Root);
                camera.aspect = (float)PhotoSpec.Width / PhotoSpec.Height;
                if (him.Gaze != null) him.Gaze.Viewer = camObject.transform;
                for (int i = 0; i < 10; i++) yield return null;
                _notes.AppendLine($"站著的身高 {ProtagonistBody.MeasureStandingHeight(him):F3} m；量到的身體：{DuoBodies.Measure(him, true)}");
                Animator animator = him.Body != null ? him.Body.Animator : him.GetComponentInChildren<Animator>();
                Transform headBone = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

                void SetKeys((string key, float weight)[] keys)
                {
                    foreach (SkinnedMeshRenderer r in meshes)
                        for (int i = 0; i < r.sharedMesh.blendShapeCount; i++)
                            if (r.sharedMesh.GetBlendShapeName(i).StartsWith("HB_") && !r.sharedMesh.GetBlendShapeName(i).StartsWith("HB_Fix_")) r.SetBlendShapeWeight(i, 0f);
                    foreach ((string key, float weight) in keys)
                    {
                        int found = 0;
                        foreach (SkinnedMeshRenderer r in meshes)
                        {
                            int index = r.sharedMesh.GetBlendShapeIndex(key);
                            if (index < 0) continue;
                            r.SetBlendShapeWeight(index, weight);
                            found++;
                        }
                        if (found == 0) _notes.AppendLine($"！找不到形狀鍵 {key}");
                    }
                }

                foreach ((string name, (string, float)[] keys) in new (string, (string, float)[])[]
                {
                    ("default", new (string, float)[0]),
                    ("head_plus", new[] { ("HB_Head_Size_Plus", 100f) }),
                    ("head_minus", new[] { ("HB_Head_Size_Minus", 100f) }),
                    ("weight_plus", new[] { ("HB_Body_Weight_Plus", 100f) }),
                    ("weight_minus", new[] { ("HB_Body_Weight_Minus", 100f) }),
                    ("muscle_plus", new[] { ("HB_Body_Muscle_Plus", 100f) }),
                    ("legratio_minus", new[] { ("HB_Body_LegRatio_Minus", 100f) }),
                    ("legratio_plus", new[] { ("HB_Body_LegRatio_Plus", 100f) }),
                    ("maturity_plus", new[] { ("HB_Face_Maturity_Plus", 100f) }),
                    ("maturity_minus", new[] { ("HB_Face_Maturity_Minus", 100f) }),
                    ("combo_soft", new[] { ("HB_Face_Maturity_Minus", 100f), ("HB_Face_EyeSize_Plus", 100f), ("HB_Face_JawWidth_Minus", 60f), ("HB_Body_Weight_Minus", 60f) }),
                    ("combo_mature", new[] { ("HB_Face_Maturity_Plus", 100f), ("HB_Face_EyeSize_Minus", 60f), ("HB_Face_JawWidth_Plus", 80f), ("HB_Body_Belly_Plus", 60f), ("HB_Body_Weight_Plus", 60f), ("HB_Body_Shoulder_Plus", 60f) }),
                    ("combo_short_bighead", new[] { ("HB_Head_Size_Plus", 100f), ("HB_Body_LegRatio_Minus", 100f) }),
                })
                {
                    SetKeys(keys);
                    for (int i = 0; i < 4; i++) yield return null;
                    // 全身（正面）
                    camObject.transform.position = spot + Vector3.forward * 3.2f + Vector3.up * 1.25f;
                    camObject.transform.LookAt(spot + Vector3.up * 0.95f);
                    camera.fieldOfView = 40f;
                    if (him.Gaze != null) him.Gaze.LookAtViewer(1e6f);
                    for (int i = 0; i < 8; i++) yield return null;
                    PhotoSession.RenderCameraToPng(camera, Shots + $"base_{name}_full.png");
                    // 臉（稍微側一點；看頭骨現在的高度）
                    float headY = headBone != null ? headBone.position.y - spot.y + 0.07f : 1.58f;
                    Vector3 dir = Quaternion.AngleAxis(15f, Vector3.up) * Vector3.forward;
                    camObject.transform.position = spot + dir * 0.9f + Vector3.up * Mathf.Max(1.25f, headY + 0.04f);
                    camObject.transform.LookAt(spot + Vector3.up * headY);
                    camera.fieldOfView = 30f;
                    if (him.Gaze != null) him.Gaze.LookAtViewer(1e6f);
                    for (int i = 0; i < 12; i++) yield return null;
                    Assert.GreaterOrEqual(camObject.transform.position.y - spot.y, 1.2f, "鏡頭在 1.2 公尺以上");
                    PhotoSession.RenderCameraToPng(camera, Shots + $"base_{name}_face.png");
                    _notes.AppendLine($"base_{name}：{string.Join("、", keys.Select(k => k.Item1 + "=" + k.Item2))}；身高 {ProtagonistBody.MeasureStandingHeight(him):F3} m");
                }
                SetKeys(new (string, float)[0]);
                Object.Destroy(camObject);
                body.Hide();
                her.gameObject.SetActive(true);
                yield return null;

                // 和她一起（依偎）
                yield return Duo(DuoKind.Selfie, "base_duo_close_selfie.png", null, peace: false);
                yield return Duo(DuoKind.Helper, "base_duo_close_helper.png", null, peace: false);
            }
            finally
            {
                ProtagonistBody.ModelPathProvider = null;
                if (Mode != null && Mode.Body != null) Mode.Body.Release();
            }
            File.WriteAllText("E:/Dev/hb/tools-collect2/results/base-notes.md", "# 男主角公版在遊戲裡（DuoShotsPlayTests）\n\n" + _notes, new UTF8Encoding(false));
        }

        /// <summary>
        /// 【自動測試】每個去處各拍一張自拍、一張請人幫忙拍（Explicit）：看有屋頂、有樹蔭、白天有太陽的地方，他的臉（不接影子）
        /// 和他自己的脖子、手，還有她的臉，亮度對不對得上。拍不了的去處（那一種不能拍、站的地方構不出圖）記在筆記裡、不算失敗。
        /// </summary>
        [UnityTest, Explicit("截圖：交辦的人要看的時候才跑")]
        public IEnumerator Shots_EveryVenue_SelfieAndHelper()
        {
            if (!File.Exists(Path.Combine(Application.streamingAssetsPath, "Characters/Passengers/01-Navy-Tailoring.vrm"))) Assert.Ignore("沒有男主角的模型");
            foreach (string venue in new[] { "cafe", "aquarium", "restaurant", "cinema", "department_store", "beach", "hill_trail", "amusement_park" })
            {
                if (Root.Content.FindLocation(venue) == null)
                {
                    _notes.AppendLine($"{venue}：沒有這個地點");
                    continue;
                }
                if (State.Story.CurrentDate != null) State.Story.FinishDate();
                yield return Enter(venue);
                if (CharacterActor.Find(Heroine) == null)
                {
                    _notes.AppendLine($"{venue}：她不在場");
                    continue;
                }
                // 戀人、靠著拍（依偎）：每個去處都看一次
                DateAndYes(venue, RelationshipStage.Lovers, close: true);
                ProtagonistBody body = Mode.Body;
                body.BeginLoad();
                yield return body.WaitLoaded(25f);
                if (!body.IsLoaded)
                {
                    _notes.AppendLine($"{venue}：男主角沒有載好（{body.LastMessage}）");
                    continue;
                }
                foreach (DuoKind kind in new[] { DuoKind.Selfie, DuoKind.Helper })
                {
                    if (!Mode.TryStartDuo(kind, out string why))
                    {
                        _notes.AppendLine($"{venue}／{kind}：不能拍（{why}）");
                        continue;
                    }
                    float deadline = Time.realtimeSinceStartup + 25f;
                    while ((Mode.State != PhotoMode.ModeState.Active || Mode.Duo == null) && Time.realtimeSinceStartup < deadline) yield return null;
                    if (Mode.Duo == null)
                    {
                        _notes.AppendLine($"{venue}／{kind}：沒有開始（{Mode.LastMessage}）");
                        Mode.EndNow("【自動測試】");
                        yield return null;
                        continue;
                    }
                    Mode.Duo.SetHisPose(DuoHisPose.Peace, instant: true);
                    for (int i = 0; i < 20; i++) yield return null;
                    DuoCheck check = Mode.Duo.Check();
                    string file = $"venue_{venue}_{DuoSpec.KindName(kind)}.png";
                    Mode.Duo.RenderToPng(Shots + file);
                    _notes.AppendLine($"{file}：{(check.Ok ? "構圖的檢查都過" : "構圖的檢查沒過")}；{check}");
                    Mode.EndNow("【自動測試】");
                    yield return null;
                }
            }
            File.WriteAllText("E:/Dev/hb/tools-collect2/results/venue-notes.md", "# 每個去處的合照（DuoShotsPlayTests）\n\n" + _notes, new UTF8Encoding(false));
        }

        /// <summary>
        /// 【自動測試】男主角的臉的特寫（Explicit）：幾種表情、幾種力道各一張，另外幾張比較「臉／頭髮投不投影子」（查臉上一條一條的亮帶）。
        /// 鏡頭在眼睛的高度（1.2 公尺以上）、只拍肩膀以上。
        /// </summary>
        [UnityTest, Explicit("截圖：交辦的人要看的時候才跑")]
        public IEnumerator Shots_Protagonist_FaceCloseups()
        {
            if (!File.Exists(Path.Combine(Application.streamingAssetsPath, "Characters/Passengers/01-Navy-Tailoring.vrm"))) Assert.Ignore("沒有男主角的模型");
            yield return Enter(ParkSpec.LocationId);
            DateAndYes(ParkSpec.LocationId, RelationshipStage.Dating);
            ProtagonistBody body = Mode.Body;
            body.BeginLoad();
            yield return body.WaitLoaded(25f);
            Assert.IsTrue(body.IsLoaded, body.LastMessage);
            CharacterActor him = body.Actor;
            CharacterActor her = CharacterActor.Find(Heroine);
            Vector3 spot = her.transform.position + her.transform.forward * 1.5f;

            // 兩個人的網格各自的陰影設定（比較用）
            foreach (CharacterActor who in new[] { her, him })
                foreach (SkinnedMeshRenderer r in who.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    _notes.AppendLine($"{who.name}／{r.name}：投影子 {r.shadowCastingMode}、接影子 {r.receiveShadows}、材質 {string.Join("、", r.sharedMaterials.Select(m => m == null ? "(無)" : m.name + "[" + m.shader.name + "]"))}");

            her.gameObject.SetActive(false);
            body.Show(spot, Vector3.forward);
            var camObject = new GameObject("【自動測試】男主角的鏡頭");
            Camera camera = camObject.AddComponent<Camera>();
            PhotoSession.ConfigureCamera(camera, Root.Rig.Camera, Root);
            camera.aspect = (float)PhotoSpec.Width / PhotoSpec.Height;
            if (him.Gaze != null) him.Gaze.Viewer = camObject.transform;
            for (int i = 0; i < 10; i++) yield return null;

            void Aim(float yaw)
            {
                Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * Vector3.forward;
                camObject.transform.position = spot + dir * 0.85f + Vector3.up * 1.62f;
                camObject.transform.LookAt(spot + Vector3.up * 1.58f);
                camera.fieldOfView = 30f;
            }

            // ---- 表情 ----
            Aim(15f);
            foreach ((string name, FaceExpression expression, float weight) in new[]
            {
                ("face_neutral.png", FaceExpression.Neutral, 1f),
                ("face_relaxed_040.png", FaceExpression.Relaxed, 0.4f),
                ("face_relaxed_070.png", FaceExpression.Relaxed, 0.7f),
                ("face_relaxed_100.png", FaceExpression.Relaxed, 1f),
                ("face_happy_025.png", FaceExpression.Happy, 0.25f),
                ("face_happy_045.png", FaceExpression.Happy, 0.45f),
                ("face_happy_085.png", FaceExpression.Happy, 0.85f),
                ("face_surprised_035.png", FaceExpression.Surprised, 0.35f),
            })
            {
                bool ok = him.Face != null && him.Face.SetExpression(expression, weight);
                if (him.Gaze != null) him.Gaze.LookAtViewer(1e6f);
                float until = Time.time + 0.9f;
                while (Time.time < until) yield return null;
                Assert.GreaterOrEqual(camObject.transform.position.y - spot.y, 1.2f, "鏡頭在 1.2 公尺以上");
                PhotoSession.RenderCameraToPng(camera, Shots + name);
                _notes.AppendLine($"{name}：{expression} {weight:F2}（{(ok ? "有" : "模型沒有這個表情")}）");
            }

            // ---- 臉上的亮帶：臉、頭髮投不投影子 ----
            if (him.Face != null) him.Face.SetExpression(FaceExpression.Relaxed, 0.7f);
            SkinnedMeshRenderer[] parts = him.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer face = parts.FirstOrDefault(r => r.name.StartsWith("Face"));
            SkinnedMeshRenderer hair = parts.FirstOrDefault(r => r.name.StartsWith("Hair"));
            foreach ((string name, bool faceCasts, bool hairCasts) in new[]
            {
                ("band_a_default.png", true, true),
                ("band_b_face_no_cast.png", false, true),
                ("band_c_hair_no_cast.png", true, false),
                ("band_d_both_no_cast.png", false, false),
            })
            {
                if (face != null) face.shadowCastingMode = faceCasts ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (hair != null) hair.shadowCastingMode = hairCasts ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (float yaw in new[] { 0f, 40f })
                {
                    Aim(yaw);
                    if (him.Gaze != null) him.Gaze.LookAtViewer(1e6f);
                    float until = Time.time + 0.5f;
                    while (Time.time < until) yield return null;
                    PhotoSession.RenderCameraToPng(camera, Shots + name.Replace(".png", yaw > 1f ? "_34.png" : "_front.png"));
                }
                _notes.AppendLine($"{name}：臉投影子 {faceCasts}、頭髮投影子 {hairCasts}（找到臉 {face != null}、頭髮 {hair != null}）");
            }
            if (face != null) face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (hair != null) hair.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            Object.Destroy(camObject);
            body.Hide();
            her.gameObject.SetActive(true);
            yield return null;
            File.WriteAllText("E:/Dev/hb/tools-collect2/results/face-notes.md", "# 男主角臉的特寫（DuoShotsPlayTests）\n\n" + _notes, new UTF8Encoding(false));
        }
    }
}
