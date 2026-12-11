using System;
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
    /// 【自動測試】你的造型的截圖和讀本（Explicit：要看的時候才跑；圖寫進 E:/Dev/hb/collect3-shots/，筆記寫進 E:/Dev/hb/tools-collect3/results/）。
    /// 鏡頭一律在 1.2 公尺以上、不從下往上拍；他全程穿著西裝（模型本來就是）。她在這個副本是膠囊。
    /// <list type="bullet">
    /// <item>每一條滑桿兩端（臉的特寫或全身）、膚色 8 種、「頭最大＋腿最短」「頭最小＋腿最長」、微笑時滑桿拉到底（有修正鍵／沒有修正鍵並排）。</item>
    /// <item>最矮、最高和她的膠囊並排的合照（自拍、請人拍）。</item>
    /// <item>讀本：照玩家的操作走一次「暫停 → 你的造型 → 調幾樣 → 套用 → 約會中一起拍一張」，把畫面上的字記下來。</item>
    /// </list>
    /// </summary>
    public class PlayerLookShotsPlayTests
    {
        const string Shots = "E:/Dev/hb/collect3-shots/";
        const string Results = "E:/Dev/hb/tools-collect3/results/";
        const string Heroine = CharacterIds.Heroine;
        GameRoot Root => UnityEngine.Object.FindAnyObjectByType<GameRoot>();
        GameState State => Root.State;
        PhotoMode Mode => PhotoMode.Current;
        DialogueView View => Root.Dialogue.View;
        string _tmp;
        readonly StringBuilder _notes = new StringBuilder();

        static string BasePath => Path.Combine(Application.streamingAssetsPath, "Characters", "Player", "HB_M_Protagonist_Base.vrm");

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _tmp = Path.Combine(Path.GetTempPath(), "【自動測試】hb-player-shots-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
            SaveSlot.PathOverride = Path.Combine(_tmp, "save.json");
            LookService.Reload();
            PhotoStore.Reload();
            Directory.CreateDirectory(Shots);
            Directory.CreateDirectory(Results);
            _notes.Clear();
            _minCamera = float.MaxValue;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            while ((Mode == null || !Mode.Ready) && Time.realtimeSinceStartup < deadline) yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            if (screen != null && screen.IsOpen) screen.CancelDraft();
            if (Mode != null) Mode.EndNow("【自動測試】結束");
            PlayerLookService.AllowDuringAutomatedTests = false;
            foreach (ModelShowcase s in UnityEngine.Object.FindObjectsByType<ModelShowcase>())
                if (s != null) UnityEngine.Object.Destroy(s.gameObject);
            if (GamePause.IsPaused) GamePause.Resume();
            yield return null;
            SaveSlot.PathOverride = null;
            LookService.Reload();
            PhotoStore.Reload();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            try
            {
                if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
            }
            catch (IOException) { }
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        static IEnumerator Seconds(float s)
        {
            float until = Time.realtimeSinceStartup + s;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        // ================================================================ 展示台上拍

        ModelShowcase _showcase;
        PlayerShapeApplier _shapes;
        LookApplier _colors;
        PlayerShapeManifest _manifest;
        float _minCamera = float.MaxValue;

        IEnumerator LoadShowcase()
        {
            _showcase = ModelShowcase.Create(null, Root.HeroineDefinition.animatorController);
            _showcase.Load(BasePath);
            float deadline = Time.realtimeSinceStartup + 90f;
            while (_showcase.State == ShowcaseState.Loading && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(ShowcaseState.Ready, _showcase.State, _showcase.Message);
            ShowcaseModel model = _showcase.Model;
            RuntimeAnimatorController stand = ProtagonistBody.MaleStandController();
            if (stand != null)
            {
                model.Animator.runtimeAnimatorController = stand;
                model.Animator.Play(CharacterAnimatorIds.StandIdle, 0, 0f);
                model.Animator.Update(0f);
            }
            _manifest = PlayerLookService.ManifestFor(BasePath, out string why);
            Assert.IsNotNull(_manifest, why);
            _colors = LookApplier.Attach(model.Root, Path.GetFileName(BasePath), LookService.Fingerprint(BasePath), forPlayer: true);
            _shapes = PlayerShapeApplier.Attach(model.Root, _manifest);
            PlayerLookScreen.ArrangeStage(_showcase);
            _showcase.Stage.ShowHeight(0f);
            yield return Frames(3);
        }

        void SetLook(Dictionary<string, int> shapes, LookSelection colors = null)
        {
            _shapes.SetAll(shapes ?? new Dictionary<string, int>());
            _colors.Apply(colors ?? new LookSelection());
            ProtagonistBody.MakeFaceShadowless(_showcase.Model.Root);
            float h = PlayerLookScreen.MeasureTop(_showcase.Model.Root);
            _showcase.Model.Stats.HeightMeters = h;
        }

        IEnumerator Shot(ShowcaseView view, int w, int h, List<Texture2D> into, float yaw = float.NaN)
        {
            _showcase.EnsureTarget(w, h);
            _showcase.ApplyView(view);
            if (!float.IsNaN(yaw)) _showcase.Orbit(yaw - _showcase.Yaw, 0f);
            yield return Frames(3);
            _minCamera = Mathf.Min(_minCamera, _showcase.CameraHeight);
            Assert.GreaterOrEqual(_showcase.CameraHeight, 1.2f, "鏡頭在 1.2 公尺以上");
            _showcase.Camera.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = _showcase.Target;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            tex.Apply(false, false);
            RenderTexture.active = prev;
            into.Add(tex);
        }

        static void SaveSheet(List<Texture2D> tiles, int cols, string file)
        {
            int w = tiles[0].width, h = tiles[0].height, rows = (tiles.Count + cols - 1) / cols;
            const int gap = 4;
            var sheet = new Texture2D(cols * w + (cols - 1) * gap, rows * h + (rows - 1) * gap, TextureFormat.RGBA32, false, false);
            Color32[] fill = Enumerable.Repeat(new Color32(40, 40, 44, 255), sheet.width * sheet.height).ToArray();
            sheet.SetPixels32(fill);
            for (int i = 0; i < tiles.Count; i++)
            {
                int cx = i % cols, cy = rows - 1 - i / cols;
                sheet.SetPixels32(cx * (w + gap), cy * (h + gap), w, h, tiles[i].GetPixels32());
            }
            sheet.Apply(false, false);
            File.WriteAllBytes(Shots + file, sheet.EncodeToPNG());
            UnityEngine.Object.Destroy(sheet);
            foreach (Texture2D t in tiles) UnityEngine.Object.Destroy(t);
        }

        [UnityTest, Explicit("截圖：要看的時候才跑"), Timeout(1200000)]
        public IEnumerator Shots_EverySliderEnd_SkinTones_HeadAndLegs_SmileWithAndWithoutCorrectives()
        {
            if (!File.Exists(BasePath)) Assert.Ignore("沒有男主角公版");
            yield return LoadShowcase();
            _notes.AppendLine("# 你的造型的截圖（PlayerLookShotsPlayTests）\n");
            _notes.AppendLine($"模型：{Path.GetFileName(BasePath)}；滑桿 {_shapes.SupportedCount}/{_manifest.Sliders.Count}；修正鍵 {_shapes.CorrectiveCount}");
            SetLook(null);
            _notes.AppendLine($"原本的身高（含頭髮和鞋子）：{PlayerLookScreen.MeasureTop(_showcase.Model.Root):F3} m\n");

            // ---- 每一條滑桿：負的一端、原本、正的一端（臉的滑桿拍臉的特寫，其他拍全身）----
            foreach (PlayerShapeGroup group in new[] { PlayerShapeGroup.Face, PlayerShapeGroup.Proportions, PlayerShapeGroup.Body })
            {
                bool face = group == PlayerShapeGroup.Face;
                var tiles = new List<Texture2D>();
                _notes.AppendLine(face ? $"## 滑桿：{group}（每一行：負的一端｜原本｜正的一端）" : $"## 滑桿：{group}（每一行：正面的負、原本、正｜側面的負、原本、正）");
                foreach (PlayerShapeSlider s in PlayerLookSpec.SlidersIn(_manifest, group))
                {
                    var heights = new List<string>();
                    var side = new List<Texture2D>();
                    foreach (int v in new[] { -100, 0, 100 })
                    {
                        SetLook(new Dictionary<string, int> { [s.id] = v });
                        yield return Shot(face ? ShowcaseView.Face : ShowcaseView.Front, face ? 300 : 260, face ? 300 : 520, tiles);
                        if (!face) yield return Shot(ShowcaseView.Side, 260, 520, side);
                        heights.Add($"{PlayerLookScreen.MeasureTop(_showcase.Model.Root):F3}");
                    }
                    tiles.AddRange(side);
                    _notes.AppendLine($"- {s.label}（{s.id}）：{s.minus.description}｜原本｜{s.plus.description}；身高 {string.Join(" / ", heights)} m");
                }
                SaveSheet(tiles, face ? 3 : 6, $"sliders_{group.ToString().ToLowerInvariant()}.png");
                _notes.AppendLine();
            }

            // ---- 膚色 8 種（加原本）：上面一排臉、下面一排全身（看得到手）----
            {
                var faces = new List<Texture2D>();
                var bodies = new List<Texture2D>();
                var ids = new List<string> { "" };
                ids.AddRange(PlayerLookSpec.SkinTones.Select(t => t.Id));
                foreach (string id in ids)
                {
                    var sel = new LookSelection();
                    sel.Set(LookPart.Skin, id);
                    SetLook(null, sel);
                    yield return Shot(ShowcaseView.Face, 240, 300, faces);
                    yield return Shot(ShowcaseView.FullBody, 240, 420, bodies);
                }
                SaveSheet(faces, faces.Count, "skin_tones_face.png");
                SaveSheet(bodies, bodies.Count, "skin_tones_full.png");
                _notes.AppendLine("## 膚色：原本、" + string.Join("、", PlayerLookSpec.SkinTones.Select(t => t.Name)) + "（skin_tones_face.png、skin_tones_full.png）\n");
            }

            // ---- 頭身比的兩端 ----
            {
                var tiles = new List<Texture2D>();
                var lines = new List<string>();
                foreach ((string name, Dictionary<string, int> shapes) in new[]
                {
                    ("原本", new Dictionary<string, int>()),
                    ("頭最大＋腿最短", new Dictionary<string, int> { ["HB_Head_Size"] = 100, ["HB_Body_LegRatio"] = -100 }),
                    ("頭最小＋腿最長", new Dictionary<string, int> { ["HB_Head_Size"] = -100, ["HB_Body_LegRatio"] = 100 }),
                })
                {
                    SetLook(shapes);
                    yield return Shot(ShowcaseView.Front, 360, 680, tiles);
                    yield return Shot(ShowcaseView.Side, 360, 680, tiles);
                    lines.Add($"{name} {PlayerLookScreen.MeasureTop(_showcase.Model.Root):F3} m");
                }
                SaveSheet(tiles, 2, "head_and_legs.png");
                _notes.AppendLine("## 頭身比的兩端（每一行：正面｜側面）：" + string.Join("；", lines) + "（head_and_legs.png）\n");
            }

            // ---- 微笑時滑桿拉到底：平常的臉｜微笑（有修正鍵）｜微笑（沒有修正鍵）----
            {
                var tiles = new List<Texture2D>();
                _notes.AppendLine("## 微笑 × 滑桿拉到底（每一行：平常的臉｜微笑・有修正鍵｜微笑・沒有修正鍵）（smile_correctives.png）");
                foreach ((string name, Dictionary<string, int> shapes) in new[]
                {
                    ("成熟度 +100", new Dictionary<string, int> { ["HB_Face_Maturity"] = 100 }),
                    ("成熟度 −100", new Dictionary<string, int> { ["HB_Face_Maturity"] = -100 }),
                    ("嘴寬 −100", new Dictionary<string, int> { ["HB_Face_MouthWidth"] = -100 }),
                    ("嘴寬 +100", new Dictionary<string, int> { ["HB_Face_MouthWidth"] = 100 }),
                    ("眼睛大小 +100、眼型 +100", new Dictionary<string, int> { ["HB_Face_EyeSize"] = 100, ["HB_Face_EyeShape"] = 100 }),
                    ("下顎 +100、頭 +100、胖 +100", new Dictionary<string, int> { ["HB_Face_JawWidth"] = 100, ["HB_Head_Size"] = 100, ["HB_Body_Weight"] = 100 }),
                })
                {
                    SetLook(shapes);
                    _shapes.CorrectivesEnabled = true;
                    _showcase.SetExpression(FaceExpression.Neutral);
                    yield return Seconds(0.3f);
                    yield return Shot(ShowcaseView.Face, 300, 300, tiles);
                    _showcase.SetExpression(FaceExpression.Relaxed);
                    yield return Seconds(0.5f);
                    yield return Shot(ShowcaseView.Face, 300, 300, tiles);
                    float max = _shapes.CorrectiveWeights().Max(c => c.weight);
                    _shapes.CorrectivesEnabled = false;
                    yield return Seconds(0.2f);
                    yield return Shot(ShowcaseView.Face, 300, 300, tiles);
                    _shapes.CorrectivesEnabled = true;
                    _notes.AppendLine($"- {name}：微笑時最大的修正鍵 {max:F0}%");
                }
                _showcase.SetExpression(FaceExpression.Neutral);
                SaveSheet(tiles, 3, "smile_correctives.png");
            }
            _notes.AppendLine($"\n鏡頭最低離地 {_minCamera:F2} m（都在 1.2 公尺以上）。");
            File.WriteAllText(Results + "shots-notes.md", _notes.ToString(), new UTF8Encoding(false));
        }

        // ================================================================ 合照：最矮、最高

        IEnumerator EnterAndDate(string venue, Mood mood = Mood.Happy)
        {
            LocationDefinition definition = Root.Content.FindLocation(venue);
            Assert.IsTrue(Root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 15f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = RelationshipStage.Dating;
            her.familiarity = 30;
            her.affection = 30;
            her.trust = 15;
            State.Relationships.Restore(states);
            State.Relationships.SetMood(Heroine, mood);
            if (State.Story.CurrentDate != null) State.Story.FinishDate();
            State.Story.BeginDate(venue, State.Clock.Day);
        }

        /// <summary>
        /// 【自動測試】合照量到的男主角身材（Explicit）：原本的樣子、最矮、最高、頭和肩膀、腿的兩端、胖，各擺出來量一次（<see cref="DuoBodies.Measure"/>），
        /// 連同滑桿清單補上的骨頭位移（右肩關節的 x、左眼的 y）寫進 results/body-measure.md。
        /// </summary>
        [UnityTest, Explicit("量身材：要看的時候才跑"), Timeout(600000)]
        public IEnumerator Measure_HisBodyForThePhotos_DefaultAndExtremes()
        {
            if (!File.Exists(BasePath)) Assert.Ignore("沒有男主角公版");
            var md = new StringBuilder();
            md.AppendLine("# 合照量到的男主角身材（DuoBodies.Measure；PlayerLookShotsPlayTests.Measure_HisBodyForThePhotos_DefaultAndExtremes）");
            md.AppendLine();
            md.AppendLine("男主角公版站著擺出來（ProtagonistBody.Show）之後量；單位公尺。最後兩欄是滑桿清單的骨頭位移（jointPivotOffsets）補上的量：身形烘進網格、骨頭沒動，量的時候加上去。");
            md.AppendLine();
            md.AppendLine("| 造型 | 身高 | 眼睛 | 頭的中心 | 頭的半徑 | 肩寬一半 | 肩關節一半 | 手臂 | 胸口 | 腰 | 右肩關節補 x | 左眼補 y |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            yield return EnterAndDate(ParkSpec.LocationId);
            Mode.Body.BeginLoad();
            yield return Mode.Body.WaitLoaded(90f);
            Assert.IsTrue(Mode.Body.IsLoaded, Mode.Body.LastMessage);
            CharacterActor him = Mode.Body.Actor;
            Assert.IsFalse(him.IsPlaceholder, Mode.Body.LastMessage);
            Vector3 spot = CharacterActor.Find(Heroine).transform.position + Vector3.right * 2f;
            foreach ((string name, Dictionary<string, int> shapes, int height) in new[]
            {
                ("原本", new Dictionary<string, int>(), 0),
                ("身高 140", new Dictionary<string, int>(), 140),
                ("身高 210", new Dictionary<string, int>(), 210),
                ("頭最大", new Dictionary<string, int> { ["HB_Head_Size"] = 100 }, 0),
                ("頭最小", new Dictionary<string, int> { ["HB_Head_Size"] = -100 }, 0),
                ("肩最寬", new Dictionary<string, int> { ["HB_Body_Shoulder"] = 100 }, 0),
                ("肩最窄", new Dictionary<string, int> { ["HB_Body_Shoulder"] = -100 }, 0),
                ("腿最長", new Dictionary<string, int> { ["HB_Body_LegRatio"] = 100 }, 0),
                ("腿最短", new Dictionary<string, int> { ["HB_Body_LegRatio"] = -100 }, 0),
                ("頭最大＋腿最短", new Dictionary<string, int> { ["HB_Head_Size"] = 100, ["HB_Body_LegRatio"] = -100 }, 0),
                ("脖子最長", new Dictionary<string, int> { ["HB_Body_NeckLength"] = 100 }, 0),
                ("最胖", new Dictionary<string, int> { ["HB_Body_Weight"] = 100 }, 0),
            })
            {
                var draft = new PlayerLookDraft { Age = State.Protagonist.Age, HeightCm = height };
                foreach (KeyValuePair<string, int> kv in shapes) draft.SetShape(kv.Key, kv.Value);
                Assert.IsTrue(PlayerLookService.Commit(draft, BasePath, State, out string why), why);
                Mode.Body.Hide();
                Assert.IsTrue(Mode.Body.Show(spot, Vector3.forward));
                yield return Frames(3);
                DuoBody b = DuoBodies.Measure(him, male: true);
                PlayerShapeApplier s = him.GetComponent<PlayerShapeApplier>();
                Vector3 shoulder = s != null ? s.WorldBoneOffset(HumanBodyBones.RightUpperArm) : Vector3.zero;
                Vector3 eye = s != null ? s.WorldBoneOffset(HumanBodyBones.LeftEye) : Vector3.zero;
                md.AppendLine($"| {name} | {b.Height:F3} | {b.EyeHeight:F3} | {b.HeadCenterHeight:F3} | {b.HeadRadius:F3} | {b.ShoulderHalfWidth:F3} | {b.ShoulderJoint:F3} | {b.ArmLength:F3} | {b.ChestHeight:F3} | {b.WaistHeight:F3} | {shoulder.x * 1000f:F1} mm | {eye.y * 1000f:F1} mm |");
            }
            Mode.Body.Hide();
            File.WriteAllText(Results + "body-measure.md", md.ToString(), new UTF8Encoding(false));
        }

        void SheSaysYes(string venue)
        {
            ConsentResolution yes = State.Consent.PlayerAsks("【自動測試】player-shots@" + venue + Time.frameCount, State.ConsentRequests.Get(PhotoPermission.TogetherRequestId),
                Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsTrue(yes.IsAccepted, yes.ToString());
            Mode.Permission.Record(State.Story.CurrentDate, Root.Location.Id, yes);
        }

        IEnumerator Duo(DuoKind kind, string file)
        {
            Assert.IsTrue(Mode.TryStartDuo(kind, out string why), why);
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((Mode.State != PhotoMode.ModeState.Active || Mode.Duo == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(Mode.Duo, Mode.LastMessage);
            yield return Seconds(0.8f);
            DuoCheck check = Mode.Duo.Check();
            Mode.Duo.RenderToPng(Shots + file);
            _notes.AppendLine($"- {file}：{kind}、你 {Mode.Duo.HisBody.Height:F2} m、她 {Mode.Duo.HerBody.Height:F2} m、站法 {Mode.Duo.Stance.Name}；{(check.Ok ? "構圖的檢查都過" : "構圖的檢查沒過")}：{check}；視角 {Mode.Duo.Shot.Fov:F1}°");
            Mode.EndNow("【自動測試】");
            yield return Frames(2);
        }

        [UnityTest, Explicit("截圖：要看的時候才跑"), Timeout(900000)]
        public IEnumerator Shots_DuoPhoto_ShortestAndTallest_WithHerCapsule()
        {
            if (!File.Exists(BasePath)) Assert.Ignore("沒有男主角公版");
            _notes.AppendLine("# 合照：最矮、最高（PlayerLookShotsPlayTests）\n");
            yield return EnterAndDate(ParkSpec.LocationId);
            foreach (int cm in new[] { PlayerLookSpec.MinHeightCm, PlayerLookSpec.MaxHeightCm })
            {
                var draft = PlayerLookService.SavedDraft(BasePath, State);
                draft.HeightCm = cm;
                Assert.IsTrue(PlayerLookService.Commit(draft, BasePath, State, out string why), why);
                Mode.Body.BeginLoad();
                yield return Mode.Body.WaitLoaded(90f);
                Assert.IsTrue(Mode.Body.IsLoaded, Mode.Body.LastMessage);
                SheSaysYes(ParkSpec.LocationId);
                yield return Duo(DuoKind.Selfie, $"duo_{cm}_selfie.png");
                yield return Duo(DuoKind.Helper, $"duo_{cm}_helper.png");
            }
            File.WriteAllText(Results + "duo-notes.md", _notes.ToString(), new UTF8Encoding(false));
        }

        // ================================================================ 讀本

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
            Assert.IsTrue(View.IsChoosing, $"應該要出現選項「{option}」：{string.Join("／", seen)}");
            yield return null;
            seen.Add("（選項：" + string.Join("／", View.Options) + "）");
            int index = Array.IndexOf(View.Options.ToArray(), option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」");
            seen.Add("［選］" + option);
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(View, index)).Accepted);
        }

        [UnityTest, Explicit("讀本：要看的時候才跑"), Timeout(900000)]
        public IEnumerator Readthrough_PauseYourLookAdjustApply_ThenAPhotoTogetherOnADate()
        {
            if (!File.Exists(ProtagonistBody.ResolveModelPath() ?? string.Empty)) Assert.Ignore("沒有男主角的模型");
            var md = new StringBuilder();
            md.AppendLine("# 讀本：暫停 → 你的造型 → 調幾樣 → 套用 → 約會中一起拍一張");
            md.AppendLine();
            md.AppendLine("用 PlayMode 測試照玩家的操作走（PlayerLookShotsPlayTests.Readthrough_…），把畫面上的字照順序記下來。她在這個副本是膠囊。");
            md.AppendLine();

            // ---- 暫停選單 ----
            PlayerLookService.AllowDuringAutomatedTests = true;
            Assert.IsTrue(GamePause.Request());
            yield return null;
            MenuController menu = PauseMenu.Current.Controller;
            md.AppendLine("## 1. 按 Esc：暫停選單");
            foreach (MenuItem item in menu.Current.Items)
                md.AppendLine($"- {item.LabelText}{(string.IsNullOrEmpty(item.DetailText) ? "" : "（" + item.DetailText + "）")}");
            md.AppendLine();
            Assert.IsTrue(menu.Activate("you_look"));
            PlayerLookScreen screen = PlayerLookService.ScreenUi;
            for (int i = 0; i < 5 && !screen.IsOpen; i++) yield return null;
            float deadline = Time.realtimeSinceStartup + 90f;
            while (!screen.ShowcaseReady && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(screen.ShowcaseReady);

            // ---- 你的造型 ----
            md.AppendLine("## 2. 選「你的造型」");
            md.AppendLine($"**{PlayerLookText.Title}**　{PlayerLookText.Subtitle}");
            md.AppendLine($"上面的按鈕：{PlayerLookText.Randomize}｜{PlayerLookText.ResetAll}｜{PlayerLookText.Cancel}｜{PlayerLookText.Apply}");
            md.AppendLine($"中間：{PlayerLookText.Views}（{PlayerLookText.ViewFull}、{PlayerLookText.ViewFace}、{PlayerLookText.ViewFront}、{PlayerLookText.ViewBack}、{PlayerLookText.ViewSide}）；{PlayerLookText.FaceLabel}（{PlayerLookText.FaceNeutral}、{PlayerLookText.FaceSmile}）；{PlayerLookText.MouseHelp}");
            md.AppendLine("左邊的分組（打開時）：");
            foreach (PlayerLookScreen.Group g in PlayerLookScreen.Groups) md.AppendLine($"- {PlayerLookText.GroupName(g)}：{screen.GroupSummary(g)}");
            md.AppendLine();
            md.AppendLine("### 「臉」那一組（右邊）");
            md.AppendLine(PlayerLookText.Format(PlayerLookText.SliderHelp, PlayerLookSpec.StepsPerSide * 2 + 1));
            foreach (PlayerShapeSlider s in PlayerLookSpec.SlidersIn(screen.Manifest, PlayerShapeGroup.Face))
                md.AppendLine($"- {s.label}：{s.minus.description} ◀ ○○○○●○○○○ ▶ {s.plus.description}");
            screen.SetStep("HB_Face_EyeSize", 2);
            md.AppendLine($"→ 把「眼睛大小」點到 +2：右上角寫「{PlayerLookText.StepText(2)}」，左邊變成「{screen.GroupSummary(PlayerLookScreen.Group.Face)}」");
            md.AppendLine();
            md.AppendLine("### 「身形」那一組");
            foreach (PlayerShapeSlider s in PlayerLookSpec.SlidersIn(screen.Manifest, PlayerShapeGroup.Body))
                md.AppendLine($"- {s.label}：{s.minus.description} ◀ … ▶ {s.plus.description}");
            screen.SetStep("HB_Body_Muscle", 2);
            md.AppendLine($"→ 「肌肉輪廓」+2：{screen.GroupSummary(PlayerLookScreen.Group.Body)}");
            md.AppendLine();
            md.AppendLine("### 「顏色」那一組");
            md.AppendLine("部位的按鈕：" + string.Join("、", LookParts.PlayerChoosable.Select(PlayerLookSpec.PartName)));
            md.AppendLine("膚色的色塊：原本、" + string.Join("、", PlayerLookSpec.SkinTones.Select(t => t.Name)) + $"；{PlayerLookText.SkinNote}");
            screen.Choose(LookPart.Skin, "mst05");
            screen.ApplyPreset(PlayerLookSpec.FindPreset("charcoal_suit"));
            md.AppendLine($"→ 選「小麥色」，再按一鍵配色「炭灰西裝」：下面一行寫「{screen.Notice}」；左邊：{screen.GroupSummary(PlayerLookScreen.Group.Colors)}");
            md.AppendLine();
            md.AppendLine("### 「身高」那一組");
            screen.SetHeightCm(180);
            md.AppendLine($"{PlayerLookText.Format(PlayerLookText.HeightNow, screen.DisplayHeightCm)}；按鈕 −5、−1、（拉桿）、+1、+5、{PlayerLookText.HeightUseOriginal}");
            md.AppendLine(PlayerLookText.HeightNote);
            md.AppendLine(PlayerLookText.Format(PlayerLookText.HeightHer, PlayerLookSpec.HerHeightCm));
            md.AppendLine(PlayerLookText.HeightEyeNote);
            md.AppendLine(PlayerLookText.Format(PlayerLookText.HeightRange, PlayerLookSpec.MinHeightCm, PlayerLookSpec.MaxHeightCm, PlayerLookSpec.HeightStepCm));
            md.AppendLine();
            md.AppendLine("### 「年齡」那一組");
            screen.SetAge(28);
            md.AppendLine($"{PlayerLookText.Format(PlayerLookText.AgeNow, screen.Draft.Age)}　{PlayerLookText.Format(PlayerLookText.AgeHer, screen.HerAge)}（{PlayerLookText.Compare(PlayerLookSpec.Compare(screen.Draft.Age, screen.HerAge))}）");
            md.AppendLine(PlayerLookText.AgeNote);
            md.AppendLine(PlayerLookText.Format(PlayerLookText.AgeRule, PlayerLookSpec.MinAge));
            md.AppendLine();
            screen.ApplyDraft();
            yield return Frames(2);
            md.AppendLine($"## 3. 按「套用」：畫面關掉（{PlayerLookText.Applied}）");
            md.AppendLine();

            // ---- 約會中一起拍一張 ----
            yield return EnterAndDate(ParkSpec.LocationId, Mood.Neutral);
            var seen = new List<string>();
            Assert.IsTrue(Mode.TryStart(out string why), why);
            yield return Choose(seen, "一起拍一張？");
            yield return Choose(seen, "自拍吧。我拿手機。");
            yield return ContinueUntilChoiceOrEnd(seen);
            deadline = Time.realtimeSinceStartup + 30f;
            while ((Mode.State != PhotoMode.ModeState.Active || Mode.Duo == null) && Time.realtimeSinceStartup < deadline) yield return null;
            md.AppendLine("## 4. 公園的約會：按 C 拍照 →「一起拍一張？」→ 她答應 →「自拍吧。我拿手機。」");
            foreach (string line in seen) md.AppendLine("- " + line);
            Assert.IsNotNull(Mode.Duo, Mode.LastMessage);
            yield return Seconds(0.8f);
            md.AppendLine($"- （合照：你 {Mode.Duo.HisBody.Height:F2} 公尺、她 {Mode.Duo.HerBody.Height:F2} 公尺；{Mode.LastMessage}）");
            Mode.Duo.RenderToPng(Shots + "readthrough_duo_selfie.png");
            Assert.IsTrue(Mode.Duo.TryShoot(out why), why);
            yield return Seconds(1.5f);
            md.AppendLine($"- 拍了一張：{Mode.LastMessage}");
            Mode.EndNow("【自動測試】");
            yield return Frames(2);
            md.AppendLine();
            md.AppendLine("（合照的畫面：collect3-shots/readthrough_duo_selfie.png）");
            File.WriteAllText(Results + "readthrough.md", md.ToString(), new UTF8Encoding(false));
        }
    }
}
