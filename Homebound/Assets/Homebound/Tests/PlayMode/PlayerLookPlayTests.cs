using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Look;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Photo;
using Homebound.Runtime.Protagonist;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 你的造型（第八批 collect3）在 Boot 場景裡真的跑（這個副本裡男主角是真的模型：公版 HB_M_Protagonist_Base；她是膠囊）：
    /// <list type="bullet">
    /// <item>暫停選單 →「你的造型」（在「她的造型」旁邊）→ 畫面打開、遊戲停著。</item>
    /// <item>調一條臉的滑桿、一條身體的滑桿（三個網格都設）、膚色、身高 → 套用 → 展示台上的他真的變了（形狀鍵、材質、縮放）→
    /// 約會時載好的他也是新的樣子、臉的材質照樣不接影子（真的有材質被設到）→ 合照量到的身高是選的身高。</item>
    /// <item>微笑時表情修正鍵有值、平常的臉是 0；取消不留下改到一半的樣子；已經載好的那一份套用時也更新；存檔再讀檔還在。</item>
    /// <item>公版不在時退回乘客的母版（顏色、身高照樣能用，滑桿灰掉），母版也不在時是膠囊，都不報錯。</item>
    /// </list>
    /// 存檔、造型小檔都指到暫存資料夾（不碰真正的存檔）；乘客關掉（快）。
    /// </summary>
    public class PlayerLookPlayTests
    {
        const float LoadTimeout = 90f;
        const string Heroine = CharacterIds.Heroine;
        GameRoot Root => UnityEngine.Object.FindAnyObjectByType<GameRoot>();
        GameState State => Root.State;
        PhotoMode Mode => PhotoMode.Current;
        string _tmp;
        PassengerDensity? _densityBefore;

        static string BasePath => Path.Combine(Application.streamingAssetsPath, "Characters", "Player", "HB_M_Protagonist_Base.vrm");
        static string NavyPath => Path.Combine(Application.streamingAssetsPath, "Characters", "Passengers", "01-Navy-Tailoring.vrm");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _densityBefore = PassengerCrowd.DensityOverride;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _tmp = Path.Combine(Path.GetTempPath(), "【自動測試】hb-player-look-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
            SaveSlot.PathOverride = Path.Combine(_tmp, "save.json");
            LookService.Reload();
            PhotoStore.Reload();
            yield return LoadBoot();
            Assert.IsNotNull(Root);
            Assert.IsNotNull(PlayerLookService.Instance, "開機時自己掛上常駐的小物件");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            if (screen != null && screen.IsOpen) screen.CancelDraft();
            if (Mode != null) Mode.EndNow("【自動測試】結束");
            PlayerLookService.AllowDuringAutomatedTests = false;
            LookService.AllowDuringAutomatedTests = false;
            ProtagonistBody.ModelPathProvider = null;
            ProtagonistBody.FallbackModelsOverride = null;
            ProtagonistBody.PreloadInTests = false;
            foreach (ModelShowcase s in UnityEngine.Object.FindObjectsByType<ModelShowcase>())
                if (s != null) UnityEngine.Object.Destroy(s.gameObject);
            if (GamePause.IsPaused) GamePause.Resume();
            yield return null;
            GameRoot.PendingLoad = null;
            SaveSlot.PathOverride = null;
            LookService.Reload();
            PhotoStore.Reload();
            PassengerCrowd.DensityOverride = _densityBefore;
            try
            {
                if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
            }
            catch (IOException)
            {
            }
        }

        // ================================================================ 工具

        static IEnumerator LoadBoot()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            while ((PhotoMode.Current == null || !PhotoMode.Current.Ready) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        /// <summary>等（真實時間；畫面開著時遊戲是暫停的）。</summary>
        static IEnumerator Seconds(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        static IEnumerator OpenScreen()
        {
            PlayerLookService.AllowDuringAutomatedTests = true;
            Assert.IsNull(PlayerLookService.OpenScreen(), "打得開");
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            Assert.IsTrue(screen.IsOpen);
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (!screen.ShowcaseReady && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(screen.ShowcaseReady, "展示台上的他載好、換好了（" + (screen.Showcase != null ? screen.Showcase.Message : "沒有展示台") + "）");
            yield return Frames(2);
        }

        static bool IsBaked(Texture t) => t != null && t.name.StartsWith(LookBaker.BakedPrefix, StringComparison.Ordinal);

        /// <summary>臉（Face 開頭的網格）的材質都不接影子，而且真的有材質被設到（不是因為沒有這個開關而空過）。回傳設到的數量。</summary>
        static int AssertFaceShadowless(GameObject model, string who)
        {
            int set = 0;
            foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.name.StartsWith("Face", StringComparison.Ordinal)) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty(CharacterFade.ShadowlessId)) continue;
                    Assert.AreEqual(1f, m.GetFloat(CharacterFade.ShadowlessId), 1e-4f, $"{who}：{m.name} 不接影子");
                    set++;
                }
            }
            Assert.Greater(set, 0, who + "：臉上真的有材質被設成不接影子");
            return set;
        }

        IEnumerator EnterAndDate(string venue)
        {
            LocationDefinition definition = Root.Content.FindLocation(venue);
            Assert.IsNotNull(definition, venue);
            Assert.IsTrue(Root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 15f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(venue, Root.Location.Id);
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = RelationshipStage.Dating;
            her.familiarity = 30;
            her.affection = 30;
            her.trust = 15;
            State.Relationships.Restore(states);
            State.Relationships.SetMood(Heroine, Mood.Happy);
            if (State.Story.CurrentDate != null) State.Story.FinishDate();
            State.Story.BeginDate(venue, State.Clock.Day);
        }

        /// <summary>她答應一起拍（同意閘門；和 DuoShotsPlayTests 同一種做法）。</summary>
        void SheSaysYesToADuo(string venue)
        {
            ConsentResolution yes = State.Consent.PlayerAsks("【自動測試】player-look@" + venue + Time.frameCount, State.ConsentRequests.Get(PhotoPermission.TogetherRequestId),
                Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsTrue(yes.IsAccepted, yes.ToString());
            Mode.Permission.Record(State.Story.CurrentDate, Root.Location.Id, yes);
        }

        IEnumerator LoadHim()
        {
            ProtagonistBody body = Mode.Body;
            Assert.IsNotNull(body);
            body.BeginLoad();
            yield return body.WaitLoaded(LoadTimeout);
            Assert.IsTrue(body.IsLoaded, body.LastMessage);
        }

        // ================================================================ 入口

        [UnityTest]
        public IEnumerator PauseMenu_YourLook_SitsNextToHerLook_ClosesThePauseMenu_AndOpensTheScreen()
        {
            PlayerLookService.AllowDuringAutomatedTests = true;
            Assert.IsTrue(GamePause.Request(), "打開暫停選單");
            yield return null;
            MenuController menu = PauseMenu.Current.Controller;
            List<string> ids = menu.Current.Items.Select(i => i.Id).ToList();
            int her = ids.IndexOf("look"), mine = ids.IndexOf("you_look");
            Assert.GreaterOrEqual(her, 0, "有「她的造型」");
            Assert.AreEqual(her + 1, mine, "「你的造型」就在「她的造型」旁邊：" + string.Join("、", ids));
            Assert.AreEqual("你的造型", menu.Current.Items[mine].LabelText);
            Assert.IsTrue(menu.Activate("you_look"));
            Assert.IsFalse(GamePause.IsPaused, "選了就先回到遊戲");
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            Assert.IsNotNull(screen);
            for (int i = 0; i < 5 && !screen.IsOpen; i++) yield return null;
            Assert.IsTrue(screen.IsOpen, "你的造型打開了");
            Assert.IsTrue(GamePause.IsPaused, "打開時遊戲暫停");
            Assert.IsFalse(Root.Desktop.enabled, "桌面的按鍵輸入停用");
            Assert.IsFalse(PauseMenu.Current.IsOpen);
            LookService.AllowDuringAutomatedTests = true;
            Assert.IsNotNull(LookService.OpenScreen(), "你的造型開著時，她的造型打不開（兩個不會疊在一起）");
            LookService.AllowDuringAutomatedTests = false;
            screen.CancelDraft();
            yield return null;
            Assert.IsFalse(screen.IsOpen);
            Assert.IsFalse(GamePause.IsPaused, "關掉：遊戲恢復");
            Assert.IsTrue(Root.Desktop.enabled);
            // （合併時拿掉了「自動測試裡不列」的暫時做法：MenuGamePlayTests 寫死的那一行已經加上 you_look）
        }

        // ================================================================ 調、套用、合照

        [UnityTest, Timeout(300000)]
        public IEnumerator FaceBodySkinHeight_Apply_TheShowcaseChanged_AndTheNextDuoPhotoIsTheNewLook()
        {
            if (!File.Exists(BasePath)) Assert.Ignore("沒有男主角公版（不進版本控制）");
            yield return OpenScreen();
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            Assert.IsNotNull(screen.Manifest, screen.ManifestProblem);
            Assert.AreEqual(Path.GetFullPath(BasePath), Path.GetFullPath(screen.ModelPath), "展示台上是男主角公版（和合照同一個檔）");
            PlayerShapeApplier shapes = screen.ShowcaseShapes;
            Assert.IsNotNull(shapes, "展示台上的他有滑桿");
            Assert.AreEqual(22, shapes.SupportedCount, "22 條滑桿在模型上都找得到兩端的形狀鍵");
            Assert.AreEqual(192, shapes.CorrectiveCount, "192 個表情修正鍵都找得到");
            GameObject root = screen.Showcase.Model.Root;
            float natural = screen.NaturalHeight;
            Assert.That(natural, Is.InRange(1.70f, 1.83f), "公版站直約 1.765 公尺（含頭髮和鞋子）");

            // 臉的一條、身體的一條、跨三個網格的一條
            screen.SetStep("HB_Face_EyeSize", 2);
            screen.SetStep("HB_Body_Weight", -PlayerLookSpec.StepsPerSide);
            screen.SetStep("HB_Head_Size", 1);
            Assert.AreEqual(PlayerLookSpec.ValueOfStep(2), shapes.WeightOf("HB_Face_EyeSize_Plus"), 0.01f, "臉：中間級");
            Assert.AreEqual(0f, shapes.WeightOf("HB_Face_EyeSize_Minus"), 0.01f, "另一邊是 0");
            List<(string renderer, float weight)> belly = shapes.WeightsOf("HB_Body_Weight_Minus");
            Assert.GreaterOrEqual(belly.Count, 2, "整體胖瘦在身體和臉上都有");
            foreach ((string r, float w) in belly) Assert.AreEqual(100f, w, 0.01f, r + "：身體拉到底");
            List<(string renderer, float weight)> head = shapes.WeightsOf("HB_Head_Size_Plus");
            CollectionAssert.AreEquivalent(new[] { "Face", "Body", "Hair001" }, head.Select(h => h.renderer).ToArray(), "頭的大小：臉、身體、頭髮三個網格都有");
            foreach ((string r, float w) in head) Assert.AreEqual(PlayerLookSpec.ValueOfStep(1), w, 0.01f, r + "：三個都設");

            // 膚色：臉和身體一起換
            screen.Choose(LookPart.Skin, "mst06");
            LookApplier colors = screen.ShowcaseColors;
            Assert.IsNotNull(colors);
            Assert.IsTrue(colors.ForPlayer);
            Assert.AreEqual("mst06", colors.Current.Get(LookPart.Skin).color);
            List<LookMaterialInfo> skin = colors.Info.InPart(LookPart.Skin).ToList();
            Assert.IsTrue(skin.Any(mi => mi.Renderers.Any(r => r.StartsWith("Face", StringComparison.Ordinal))), "臉的皮膚");
            Assert.IsTrue(skin.Any(mi => mi.Renderers.Any(r => r.StartsWith("Body", StringComparison.Ordinal))), "身體的皮膚（手跟著身體）");
            foreach (LookMaterialInfo mi in skin) Assert.IsTrue(IsBaked(mi.Material.GetTexture("_MainTex")), mi.Name + "：換了");
            Assert.IsTrue(colors.Info.InPart(LookPart.Locked).Any(mi => mi.Name.Contains("Mouth")), "嘴照舊不能換");
            AssertFaceShadowless(root, "展示台");

            // 身高：整體等比縮放，顯示的是站著的身高
            screen.SetHeightCm(190);
            yield return null;
            Assert.AreEqual(190, screen.DisplayHeightCm);
            Assert.AreEqual(root.transform.localScale.x, root.transform.localScale.y, 1e-6f, "等比");
            Assert.AreEqual(1.90f, screen.NaturalHeight * root.transform.localScale.y, 0.005f, "站著的身高照滑桿之後量到的身高換算");
            Assert.IsTrue(screen.HasChanges);

            // 還沒套用：什麼都沒記
            Assert.IsTrue(PlayerLookService.Data.IsEmpty, "還沒套用");
            screen.ApplyDraft();
            yield return Frames(2);
            Assert.IsFalse(screen.IsOpen);
            Assert.IsFalse(GamePause.IsPaused, "套用之後遊戲恢復");
            PlayerLookData data = PlayerLookService.Data;
            Assert.AreEqual(190, data.heightCm);
            Assert.AreEqual("mst06", data.skin.color);
            Dictionary<string, int> saved = data.ShapesFor(LookService.Fingerprint(BasePath), Path.GetFileName(BasePath));
            Assert.AreEqual(PlayerLookSpec.ValueOfStep(2), saved["HB_Face_EyeSize"]);
            Assert.AreEqual(-100, saved["HB_Body_Weight"]);
            Assert.IsTrue(File.Exists(LookStore.FilePath), "記在造型小檔（測試的暫存路徑）");
            StringAssert.StartsWith(Path.GetFullPath(_tmp), Path.GetFullPath(LookStore.FilePath));
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (ModelShowcase.LoadsInFlight > 0 && Time.realtimeSinceStartup < deadline) yield return null;
            yield return Frames(2);
            Assert.AreEqual(0, ModelShowcase.LiveCount, "展示台刪掉了");

            // 下一次合照：約會時載好的他就是新的樣子
            yield return EnterAndDate(ParkSpec.LocationId);
            int applied = PlayerLookService.AutoApplyCount;
            yield return LoadHim();
            CharacterActor him = Mode.Body.Actor;
            Assert.IsFalse(him.IsPlaceholder, Mode.Body.LastMessage);
            Assert.AreEqual(applied + 1, PlayerLookService.AutoApplyCount, "載好時自動套上");
            PlayerShapeApplier hisShapes = him.GetComponent<PlayerShapeApplier>();
            Assert.IsNotNull(hisShapes, "他有滑桿");
            Assert.AreEqual(PlayerLookSpec.ValueOfStep(2), hisShapes.WeightOf("HB_Face_EyeSize_Plus"), 0.01f);
            Assert.AreEqual(100f, hisShapes.WeightOf("HB_Body_Weight_Minus"), 0.01f);
            LookApplier hisColors = him.GetComponent<LookApplier>();
            Assert.IsNotNull(hisColors);
            Assert.AreEqual("mst06", hisColors.Current.Get(LookPart.Skin).color);
            AssertFaceShadowless(him.gameObject, "約會時載好的他");

            SheSaysYesToADuo(ParkSpec.LocationId);
            Assert.IsTrue(Mode.TryStartDuo(DuoKind.Selfie, out string why), why);
            deadline = Time.realtimeSinceStartup + 30f;
            while ((Mode.State != PhotoMode.ModeState.Active || Mode.Duo == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(Mode.Duo, Mode.LastMessage);
            yield return Seconds(0.8f);
            Assert.AreEqual(1.90f, Mode.Duo.HisBody.Height, 0.02f, "合照量到的身高是你選的 190 公分");
            Assert.AreEqual(1.90f, ProtagonistBody.MeasureStandingHeight(him), 0.02f);
            DuoCheck check = Mode.Duo.Check();
            Assert.IsTrue(check.Ok, check.ToString());
            AssertFaceShadowless(him.gameObject, "合照裡的他");
            Assert.Greater(hisShapes.CorrectiveWeightOf("HB_Fix_Face_EyeSize_Plus_fun"), 1f, "合照的微笑（閉著嘴的那一種）：眼睛的修正鍵跟著動");
            Debug.Log("[你的造型・測試] 合照：" + check + "；你 " + Mode.Duo.HisBody + "；" + PlayerLookService.LastAutoApply);
            Mode.EndNow("【自動測試】");
            yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator AlreadyLoadedBody_IsUpdated_WhenYouApply()
        {
            if (!File.Exists(BasePath)) Assert.Ignore("沒有男主角公版（不進版本控制）");
            yield return EnterAndDate(ParkSpec.LocationId);
            yield return LoadHim();
            CharacterActor him = Mode.Body.Actor;
            int loads = Mode.Body.LoadCount;
            Assert.IsNull(him.GetComponent<PlayerShapeApplier>(), "什麼都沒改：連元件都不加（和以前一樣）");
            Assert.IsNull(him.GetComponent<LookApplier>());

            yield return OpenScreen();
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            screen.SetStep("HB_Body_Shoulder", PlayerLookSpec.StepsPerSide);
            screen.Choose(LookPart.Hair, "honey");
            screen.SetHeightCm(165);
            screen.ApplyDraft();
            yield return Frames(2);
            Assert.AreEqual(loads, Mode.Body.LoadCount, "沒有重新載入");
            Assert.AreSame(him, Mode.Body.Actor, "還是同一份");
            Assert.AreEqual(100f, him.GetComponent<PlayerShapeApplier>().WeightOf("HB_Body_Shoulder_Plus"), 0.01f, "已經載好的那一份也更新了");
            Assert.AreEqual("honey", him.GetComponent<LookApplier>().Current.Get(LookPart.Hair).color);
            AssertFaceShadowless(him.gameObject, "更新之後的他");
            Assert.IsTrue(Mode.Body.Show(CharacterActor.Find(Heroine).transform.position + Vector3.right * 2f, Vector3.forward));
            yield return Frames(2);
            Assert.AreEqual(1.65f, ProtagonistBody.MeasureStandingHeight(him), 0.02f, "擺出來時照新的身高縮放");
            DuoBody measured = DuoBodies.Measure(him, male: true);
            Vector3 shoulder = him.GetComponent<PlayerShapeApplier>().BoneOffset(HumanBodyBones.RightUpperArm);
            Assert.Greater(shoulder.x, 0.02f, "肩寬拉到底：右肩關節「應該」往外約 26 公釐（骨頭沒動，量的時候補上）");
            Debug.Log("[你的造型・測試] 肩寬拉到底、165 公分：" + measured);
            Mode.Body.Hide();
        }

        // ================================================================ 表情修正

        [UnityTest, Timeout(240000)]
        public IEnumerator Smile_DrivesTheCorrectives_TheNeutralFaceKeepsThemAtZero()
        {
            if (!File.Exists(BasePath)) Assert.Ignore("沒有男主角公版（不進版本控制）");
            yield return OpenScreen();
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            PlayerShapeApplier shapes = screen.ShowcaseShapes;
            screen.SetShape("HB_Face_Maturity", 100);
            screen.SetShape("HB_Face_MouthWidth", -100);
            screen.SetSmiling(false);
            yield return Seconds(0.3f);
            foreach ((PlayerShapeCorrective c, float w) in shapes.CorrectiveWeights())
                if (!c.expression.StartsWith("blink", StringComparison.Ordinal)) Assert.AreEqual(0f, w, 0.01f, c.name + "：平常的臉，修正鍵是 0");

            screen.SetSmiling(true);
            yield return Seconds(0.5f);
            Assert.AreEqual(100f, shapes.CorrectiveWeightOf("HB_Fix_Face_Maturity_Plus_fun"), 1f, "微笑（fun）× 成熟度拉到底：100 × 100% ÷ 100");
            Assert.AreEqual(100f, shapes.CorrectiveWeightOf("HB_Fix_Face_MouthWidth_Minus_fun"), 1f, "嘴寬拉到窄的那一邊");
            Assert.AreEqual(0f, shapes.CorrectiveWeightOf("HB_Fix_Face_Maturity_Minus_fun"), 0.01f, "滑桿不在那一邊：0");
            Assert.AreEqual(0f, shapes.CorrectiveWeightOf("HB_Fix_Face_Maturity_Plus_joy"), 0.01f, "別的表情（joy）沒有在做：0");

            screen.SetShape("HB_Face_Maturity", PlayerLookSpec.ValueOfStep(2));
            yield return Seconds(0.3f);
            Assert.AreEqual(PlayerLookSpec.ValueOfStep(2), shapes.CorrectiveWeightOf("HB_Fix_Face_Maturity_Plus_fun"), 1f, "滑桿在中間級：跟著減少");
            screen.SetShape("HB_Face_Maturity", 0);
            yield return Seconds(0.3f);
            Assert.AreEqual(0f, shapes.CorrectiveWeightOf("HB_Fix_Face_Maturity_Plus_fun"), 0.01f, "滑桿回到 0：修正鍵回到 0");

            screen.SetSmiling(false);
            yield return Seconds(0.5f);
            Assert.AreEqual(0f, shapes.CorrectiveWeightOf("HB_Fix_Face_MouthWidth_Minus_fun"), 0.01f, "回到平常的臉：0");
            screen.CancelDraft();
            yield return null;
        }

        // ================================================================ 取消、存檔

        [UnityTest, Timeout(240000)]
        public IEnumerator Cancel_LeavesNothingHalfDone_AndTheScreenShowsTheSavedLookAgain()
        {
            if (!File.Exists(ProtagonistBody.ResolveModelPath() ?? string.Empty)) Assert.Ignore("沒有男主角的模型");
            yield return OpenScreen();
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            int writes = LookStore.FileWrites;
            int age = State.Protagonist.Age;
            screen.SetStep("HB_Face_JawWidth", 3);
            screen.Choose(LookPart.Hair, "honey");
            screen.Choose(LookPart.Skin, "mst08");
            screen.SetHeightCm(150);
            Assert.IsTrue(screen.SetAge(41));
            screen.CancelDraft();
            yield return Frames(3);
            Assert.IsFalse(screen.IsOpen);
            Assert.IsFalse(GamePause.IsPaused);
            Assert.IsTrue(PlayerLookService.Data.IsEmpty, "取消：什麼都沒記");
            Assert.AreEqual(writes, LookStore.FileWrites, "取消：沒有寫檔");
            Assert.AreEqual(age, State.Protagonist.Age, "取消：年齡不變");
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (ModelShowcase.LoadsInFlight > 0 && Time.realtimeSinceStartup < deadline) yield return null;
            yield return Frames(2);
            Assert.AreEqual(0, ModelShowcase.LiveCount, "展示台刪掉了");

            yield return OpenScreen();
            Assert.AreEqual(0, screen.Draft.ShapeValue("HB_Face_JawWidth"), "再打開：原本的樣子");
            Assert.IsTrue(screen.Draft.Colors.Get(LookPart.Hair).IsOriginal);
            Assert.IsTrue(screen.Draft.Colors.Get(LookPart.Skin).IsOriginal);
            Assert.AreEqual(0, screen.Draft.HeightCm);
            Assert.AreEqual(age, screen.Draft.Age);
            if (screen.ShowcaseShapes != null) Assert.AreEqual(0f, screen.ShowcaseShapes.WeightOf("HB_Face_JawWidth_Plus"), 0.01f, "展示台上也是原本的樣子");
            Assert.IsFalse(screen.HasChanges);
            screen.CancelDraft();
            yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Apply_ThenSaveAndLoad_KeepsTheLookAndTheAge_AndTheLinesReadIt()
        {
            if (!File.Exists(ProtagonistBody.ResolveModelPath() ?? string.Empty)) Assert.Ignore("沒有男主角的模型");
            yield return OpenScreen();
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            Assert.IsFalse(screen.SetAge(19), "19 歲擋住（R1）");
            Assert.AreEqual(PlayerLookSpec.MinAge, screen.Draft.Age, "停在 20 歲");
            Assert.IsTrue(screen.SetAge(27));
            screen.SetStep("HB_Face_NoseLength", -2);
            screen.Choose(LookPart.Eyes, "green");
            screen.SetHeightCm(168);
            screen.ApplyDraft();
            yield return Frames(2);
            Assert.AreEqual(27, State.Protagonist.Age, "套用：年齡改了（存檔的狀態）");
            Assert.AreEqual(27, PlayerYarnActions.YouAge(), "對話的 you_age()");
            Assert.AreEqual("older", PlayerYarnActions.YouVsHer(), "27 比 24 大");
            Assert.AreEqual(3, PlayerYarnActions.YouAgeGap());
            string json = JsonUtility.ToJson(State.Capture());

            LookService.Reload();
            Assert.AreEqual("green", PlayerLookService.Data.eyes.color, "重新讀造型小檔：還在");
            GameRoot.PendingLoad = JsonUtility.FromJson<SaveData>(json);
            yield return LoadBoot();
            Assert.AreEqual(27, State.Protagonist.Age, "讀檔：年齡還在");
            LookService.Reload();
            PlayerLookData data = PlayerLookService.Data;
            Assert.AreEqual("green", data.eyes.color, "讀檔：瞳色還在");
            Assert.AreEqual(168, data.heightCm, "身高還在");
            string path = ProtagonistBody.ResolveModelPath();
            if (PlayerLookService.ManifestFor(path, out _) != null)
                Assert.AreEqual(PlayerLookSpec.ValueOfStep(-2), data.ShapesFor(LookService.Fingerprint(path), Path.GetFileName(path))["HB_Face_NoseLength"], "滑桿還在（照模型檔記）");
            yield return OpenScreen();
            Assert.AreEqual(27, PlayerLookService.ScreenUi.Draft.Age, "再打開：畫面上是 27 歲");
            Assert.AreEqual("green", PlayerLookService.ScreenUi.Draft.Colors.Get(LookPart.Eyes).color);
            PlayerLookService.ScreenUi.CancelDraft();
            yield return null;
        }

        // ================================================================ 模型不在時

        [UnityTest, Timeout(300000)]
        public IEnumerator BaseModelMissing_FallsBackToTheNavyMaster_ThenTheCapsule_NoErrors()
        {
            if (!File.Exists(NavyPath)) Assert.Ignore("沒有乘客的母版（不進版本控制）");
            ProtagonistBody.ModelPathProvider = _ => Path.Combine(Application.streamingAssetsPath, "Characters", "Player", "【自動測試】沒有這個檔.vrm");

            // 畫面照樣能用：顏色、身高；滑桿那幾組灰掉
            yield return OpenScreen();
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            Assert.AreEqual(Path.GetFullPath(NavyPath), Path.GetFullPath(screen.ModelPath), "公版不在：展示台上是紺青西裝的母版");
            Assert.IsNull(screen.Manifest, "母版旁邊沒有滑桿的清單");
            StringAssert.Contains(PlayerLookText.CannotAdjust, screen.GroupSummary(PlayerLookScreen.Group.Face), "臉那一組：這個模型不能調");
            Assert.IsNull(screen.ShowcaseShapes);
            screen.SetStep("HB_Face_EyeSize", 2);
            Assert.AreEqual(0, screen.Draft.ShapeValue("HB_Face_EyeSize"), "這個模型不能調的滑桿：不記（也不報錯）");
            screen.Choose(LookPart.Skin, "mst04");
            screen.SetHeightCm(172);
            Assert.AreEqual("mst04", screen.ShowcaseColors.Current.Get(LookPart.Skin).color, "母版的皮膚照樣能換");
            screen.ApplyDraft();
            yield return Frames(2);

            yield return EnterAndDate(ParkSpec.LocationId);
            yield return LoadHim();
            ProtagonistBody body = Mode.Body;
            CharacterActor him = body.Actor;
            Assert.IsFalse(him.IsPlaceholder, body.LastMessage);
            Assert.AreEqual(Path.GetFullPath(NavyPath), Path.GetFullPath(CharacterLoader.ModelPathOf(him)), "載的是紺青西裝的母版");
            StringAssert.Contains("乘客的母版", body.LastMessage, "說明退回了");
            Assert.AreEqual("mst04", him.GetComponent<LookApplier>().Current.Get(LookPart.Skin).color, "膚色照樣套上");
            Assert.IsNull(him.GetComponent<PlayerShapeApplier>(), "沒有清單：不加滑桿的元件");
            AssertFaceShadowless(him.gameObject, "退回母版的他");
            Assert.IsTrue(body.Show(CharacterActor.Find(Heroine).transform.position + Vector3.right * 2f, Vector3.forward));
            yield return Frames(2);
            Assert.AreEqual(1.72f, ProtagonistBody.MeasureStandingHeight(him), 0.02f, "身高照樣能選");
            body.Hide();

            // 母版也不在：膠囊，不報錯
            ProtagonistBody.FallbackModelsOverride = new[] { "Characters/Passengers/【自動測試】也沒有.vrm" };
            body.Release();
            body.BeginLoad();
            yield return body.WaitLoaded(30f);
            Assert.IsTrue(body.IsLoaded);
            Assert.IsTrue(body.Actor.IsPlaceholder, "都不在：膠囊");
            StringAssert.Contains("膠囊", body.LastMessage);
            // 不報錯：測試框架遇到任何 Error、Exception 的記錄會讓這個測試失敗（一般的 Log、Warning 不算）
        }
    }
}
