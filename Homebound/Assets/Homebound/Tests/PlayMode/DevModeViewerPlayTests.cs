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
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.DebugTools;
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 開發者模式「選模型」（2026-12-10）：展示台載入六個乘客模型（三個姿勢）、開關視窗十次不留下東西、連續載入六個模型之後資源回到原本、
    /// 壞掉的檔只有一句說明、從視窗採用（暫存資料夾）、在遊戲裡試穿（坐下、站起、換地點、換回原本的）。
    /// 視窗用 API 直接打開（按鍵在測試模式裡沒有反應，按鍵的測試在 VR 組件的 DevModeHotkeyVrTests）。
    /// 工具自己的設定檔、採用的資料夾都指到暫存資料夾，不碰真正的 Outfits/ 和 persistentDataPath。
    /// 只用副本裡的乘客模型（StreamingAssets/Characters/Passengers，不進版本控制；沒有時標成未執行）。
    /// </summary>
    public class DevModeViewerPlayTests
    {
        const float LoadTimeout = 60f;
        GameRoot _root;
        DevModelViewer _viewer;
        string _tmp;
        PassengerDensity? _densityBefore;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _densityBefore = PassengerCrowd.DensityOverride;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _tmp = Path.Combine(Path.GetTempPath(), "hb-devmode-play-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
            DevModePrefs.PathOverride = Path.Combine(_tmp, "prefs.json");
            DevModelViewer.OutfitsFolderOverride = Path.Combine(_tmp, "Outfits");
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            _root = UnityEngine.Object.FindAnyObjectByType<GameRoot>();
            _viewer = DevModelViewer.EnsureInstance();
            Assert.IsNotNull(_root);
            Assert.IsNotNull(_viewer, "開機時自己掛上常駐的小物件");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_viewer != null) _viewer.Close();
            HeroineTryOn.Forget();
            yield return null;
            DevModePrefs.PathOverride = null;
            DevModelViewer.OutfitsFolderOverride = null;
            DevModelViewer.AllowDuringAutomatedTests = false;
            PassengerCrowd.DensityOverride = _densityBefore;
            try
            {
                if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
            }
            catch (IOException)
            {
            }
        }

        static string[] PassengerFiles()
        {
            string folder = Path.Combine(Application.streamingAssetsPath, "Characters", "Passengers");
            string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.vrm").OrderBy(f => f, StringComparer.Ordinal).ToArray() : new string[0];
            if (files.Length == 0) Assert.Inconclusive("這台電腦沒有乘客的模型檔（StreamingAssets/Characters/Passengers，不進版本控制），這個測試沒有執行");
            return files;
        }

        IEnumerator LoadInShowcase(string path)
        {
            _viewer.LoadFile(path);
            ModelShowcase s = _viewer.Showcase;
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (s.State == ShowcaseState.Loading && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        struct Counts
        {
            public int Objects, Materials, Textures, Meshes;
            public override string ToString() => $"物件 {Objects}、材質 {Materials}、貼圖 {Textures}、網格 {Meshes}";
        }

        /// <summary>
        /// 數場景裡的物件、材質、貼圖、網格。貼圖不算 RenderTexture：URP 自己的暫存畫面會隨時建、隨時放掉（數量自己會變），
        /// 展示台自己的那一張另外檢查（<see cref="ShowcaseTargets"/>）。
        /// </summary>
        static Counts Count()
        {
            return new Counts
            {
                Objects = Resources.FindObjectsOfTypeAll<GameObject>().Count(g => g.scene.IsValid()),
                Materials = Resources.FindObjectsOfTypeAll<Material>().Length,
                Textures = Resources.FindObjectsOfTypeAll<Texture>().Count(t => !(t is RenderTexture)),
                Meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length,
            };
        }

        /// <summary>展示台的畫面（RenderTexture）還有幾張。</summary>
        static int ShowcaseTargets() => Resources.FindObjectsOfTypeAll<RenderTexture>().Count(t => t != null && t.name == "開發者模式：展示台的畫面");

        /// <summary>現在所有的材質、貼圖、網格、場景裡的物件（之後用 <see cref="LeftoversSince"/> 找新出現的）。</summary>
        static HashSet<UnityEngine.Object> Snapshot()
        {
            var all = new HashSet<UnityEngine.Object>();
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>()) all.Add(m);
            foreach (Texture t in Resources.FindObjectsOfTypeAll<Texture>()) all.Add(t);
            foreach (Mesh m in Resources.FindObjectsOfTypeAll<Mesh>()) all.Add(m);
            foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>())
                if (g.scene.IsValid()) all.Add(g);
            return all;
        }

        /// <summary>
        /// 拍照之後新出現、留下來的東西（名稱清單）。不算會自己長大或自己來去的快取，它們不是展示台留下的：
        /// 字型的圖集（畫面上第一次出現某個字時才做）、IMGUI 內部的材質、URP 自己的暫存畫面（RenderTexture；展示台自己的那一張照樣算）、
        /// 視窗第一次畫的時候做一次的底色貼圖。
        /// </summary>
        static List<string> LeftoversSince(HashSet<UnityEngine.Object> before)
        {
            var fontAssets = new HashSet<UnityEngine.Object>();
            foreach (Font f in Resources.FindObjectsOfTypeAll<Font>())
            {
                if (f.material == null) continue;
                fontAssets.Add(f.material);
                if (f.material.mainTexture != null) fontAssets.Add(f.material.mainTexture);
            }
            var left = new List<string>();
            foreach (UnityEngine.Object o in Snapshot())
            {
                if (before.Contains(o) || fontAssets.Contains(o)) continue;
                string name = o.name ?? "";
                if (o is RenderTexture && name != "開發者模式：展示台的畫面") continue;
                if (name.Contains("Atlas") || name.StartsWith("Hidden/") || name == "開發者模式：底色") continue;
                // UniVRM、UniGLTF 第一次載入時自己建的常駐物件（一個 Play 階段一個）
                if (o is GameObject && (name == "UniGLTF UnityThreadScheduler" || name == "FastSpringBone Service")) continue;
#if UNITY_EDITOR
                // 從磁碟讀進來的資源（例如 Editor 第一次畫某個按鈕時讀的圖示）不是執行時做出來的：展示台只做執行時的東西
                if (!(o is GameObject) && UnityEditor.EditorUtility.IsPersistent(o)) continue;
#endif
                left.Add($"{o.GetType().Name}「{name}」");
            }
            return left;
        }

        /// <summary>
        /// 暖身：遊戲第一次需要時才做、之後一直共用的東西（第一次坐下的通勤包和深色布料、第一套裙裝的裙襬封口材質；一個 Play 階段只做一次）、
        /// 走路的動畫資源，先每個模型載一次、坐一次，之後才量「開始時的數字」。
        /// </summary>
        IEnumerator WarmUp(string[] files)
        {
            Assert.IsTrue(_viewer.Open());
            _viewer.Showcase.EnsureTarget(320, 240);
            foreach (string path in files)
            {
                yield return LoadInShowcase(path);
                _viewer.Showcase.SetPose(ShowcasePose.Sit);
                yield return Frames(2);
                _viewer.Showcase.SetPose(ShowcasePose.Walk);
                yield return Frames(2);
            }
            _viewer.Close();
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (ModelShowcase.LoadsInFlight > 0 && Time.realtimeSinceStartup < deadline) yield return null;
            yield return Frames(3);
        }

        [UnityTest]
        public IEnumerator Showcase_LoadsEveryPassenger_InThreePoses_AndResourcesReturnToTheStart()
        {
            string[] files = PassengerFiles();
            yield return WarmUp(files);
            Counts before = Count();
            HashSet<UnityEngine.Object> snapshot = Snapshot();

            Assert.IsTrue(_viewer.Open());
            Assert.IsTrue(GamePause.IsPaused, "開著視窗時遊戲暫停");
            Assert.IsFalse(_root.Desktop.enabled, "桌面的按鍵輸入停用（游標解鎖）");
            ModelShowcase s = _viewer.Showcase;
            s.EnsureTarget(480, 640);
            var seconds = new StringBuilder();
            foreach (string file in files)
            {
                yield return LoadInShowcase(file);
                string name = Path.GetFileName(file);
                Assert.AreEqual(ShowcaseState.Ready, s.State, name + "：" + s.Message);
                ShowcaseModel m = s.Model;
                Assert.IsTrue(m.Stats.Humanoid, name + "：人形");
                Assert.IsEmpty(m.Stats.MissingRequiredBones, name + "：必要的骨頭齊全");
                Assert.That(m.Stats.HeightMeters, Is.InRange(1.4f, 2.0f), name + "：身高是成年人的範圍");
                Assert.Greater(m.Stats.Triangles, 1000, name);
                Assert.Greater(m.Stats.TextureCount, 0, name);
                Assert.Greater(m.Stats.TextureBytes, 0, name);
                Assert.IsTrue(m.License.HasMeta, name + "：讀得到授權");
                Assert.AreEqual(DevModeSpec.StageLayer, m.Root.layer, name + "：在展示台的圖層");
                Assert.IsNotNull(m.Root.GetComponent<CharacterFade>(), name + "：著色器照遊戲的做法換成專案的 MToon10 Fade");
                Assert.IsTrue(m.Root.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(r => r.sharedMaterials).Where(x => x != null)
                    .All(x => x.shader.name == CharacterFade.FadeShaderName || x.shader.name != CharacterFade.StockShaderName), name + "：沒有留下 UniVRM 原本的 MToon10");
                Assert.IsNull(m.Root.GetComponent<CharacterActor>(), name + "：展示台上的不是遊戲裡的角色");
                Assert.IsNull(m.Root.GetComponent<CharacterPresence>(), name);
                seconds.Append($"{name} {m.LoadSeconds:F2} 秒；");

                // 展示台的鏡頭畫完之後，場景的燈、霧、環境光、太陽都換回原本的（遊戲的鏡頭看到的不受影響）
                bool fog = RenderSettings.fog;
                Light sun = RenderSettings.sun;
                UnityEngine.Rendering.SphericalHarmonicsL2 probe = RenderSettings.ambientProbe;
                Light[] lightsOn = UnityEngine.Object.FindObjectsByType<Light>().Where(l => l.enabled).ToArray();
                s.Camera.Render();
                Assert.AreEqual(fog, RenderSettings.fog, name + "：霧換回來");
                Assert.AreSame(sun, RenderSettings.sun, name + "：太陽換回來");
                Assert.IsTrue(probe == RenderSettings.ambientProbe, name + "：環境光換回來");
                CollectionAssert.AreEquivalent(lightsOn, UnityEngine.Object.FindObjectsByType<Light>().Where(l => l.enabled).ToArray(), name + "：場景的燈都開回來，展示台的燈關掉");

                Assert.IsTrue(s.SetPose(ShowcasePose.Sit));
                yield return Frames(3);
                Assert.IsTrue(m.Body.IsSeated, name + "：坐在座位方塊上");
                Assert.AreSame(s.Stage.Seat, m.Body.Seat);
                Assert.IsTrue(s.Stage.Bench.activeSelf, "坐著時才有座位方塊");
                Assert.IsTrue(m.Root.GetComponentsInChildren<Transform>(true).All(t => t.gameObject.layer == DevModeSpec.StageLayer),
                    name + "：坐下時遊戲才產生的通勤包、深色布料也在展示台的圖層（展示台的鏡頭才看得到）");
                Assert.IsTrue(s.HasWalk, "有走路的動畫（Resources/HB_DevMode_Clips）");
                Assert.IsTrue(s.SetPose(ShowcasePose.Walk));
                yield return Frames(3);
                Assert.IsFalse(m.Body.IsSeated);
                Assert.IsFalse(s.Stage.Bench.activeSelf);
                Assert.Less(Vector3.Distance(m.Root.transform.position, s.transform.position), 0.01f, name + "：站起來之後回到台子中央");
                Assert.IsTrue(s.SetPose(ShowcasePose.Stand));
                foreach (ShowcaseView view in Enum.GetValues(typeof(ShowcaseView)))
                {
                    s.ApplyView(view);
                    Assert.GreaterOrEqual(s.CameraHeight, DevModeSpec.PresetMinCameraHeight - 0.01f, $"{name} {view}：固定的視角鏡頭至少 1.2 公尺");
                }
                s.NextExpression();
                yield return null;
            }
            TestContext.WriteLine("載入時間：" + seconds);
            Debug.Log("[開發者模式的測試] 載入時間：" + seconds);
            _viewer.Close();
            Assert.IsFalse(GamePause.IsPaused, "關掉視窗：遊戲恢復");
            Assert.IsTrue(_root.Desktop.enabled, "桌面的按鍵輸入還原");
            yield return Frames(3);
            Counts after = Count();
            Assert.AreEqual(0, ModelShowcase.LiveCount);
            Assert.AreEqual(0, ShowcaseTargets(), "展示台的畫面（RenderTexture）也刪掉了");
            TestContext.WriteLine($"開始：{before}；六個模型載入、關掉之後：{after}");
            List<string> left = LeftoversSince(snapshot);
            Assert.IsEmpty(left, "連續載入、關掉六個模型之後，沒有留下任何東西（材質、網格、貼圖、物件回到開始時的樣子）：" + string.Join("、", left));
        }

        [UnityTest]
        public IEnumerator OpenAndClose_TenTimes_LeavesNothingOfTheShowcase()
        {
            string[] files = PassengerFiles();
            yield return WarmUp(files);
            Counts before = Count();
            HashSet<UnityEngine.Object> snapshot = Snapshot();
            for (int i = 0; i < 10; i++)
            {
                Assert.IsTrue(_viewer.Open(), $"第 {i + 1} 次打開");
                Assert.IsTrue(_viewer.IsOpen);
                _viewer.Showcase.EnsureTarget(320 + i * 8, 240);
                if (i % 3 == 0)
                {
                    yield return LoadInShowcase(files[i % files.Length]);
                    _viewer.Showcase.SetPose(ShowcasePose.Sit);
                }
                else if (i == 4)
                {
                    // 載入到一半就關掉：載好的也要刪掉，不會留下半個模型
                    _viewer.LoadFile(files[1 % files.Length]);
                }
                yield return null;
                _viewer.Close();
                Assert.IsFalse(_viewer.IsOpen);
                Assert.IsFalse(GamePause.IsPaused, $"第 {i + 1} 次關掉：遊戲恢復");
                yield return Frames(2);
            }
            // 載入到一半關掉的那一個：等 UniVRM 讀完、自己刪掉
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (ModelShowcase.LoadsInFlight > 0 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(0, ModelShowcase.LoadsInFlight, "載入到一半關掉的也結束了");
            yield return Frames(5);
            Counts after = Count();
            Assert.AreEqual(0, ModelShowcase.LiveCount, "展示台都刪掉了");
            Assert.AreEqual(0, ShowcaseTargets(), "展示台的畫面（RenderTexture）也刪掉了");
            TestContext.WriteLine($"開始：{before}；開關十次之後：{after}");
            List<string> left = LeftoversSince(snapshot);
            Assert.IsEmpty(left, "開關視窗十次之後，場景裡沒有留下展示台的物件、材質、貼圖、網格：" + string.Join("、", left));
            Assert.IsTrue(_root.Desktop.enabled);
            Assert.IsTrue(_root.Overlay.enabled, "除錯面板還原");
        }

        /// <summary>做一個最小的 GLB：檔頭 + JSON 區塊（沒有 BIN）。</summary>
        static byte[] Glb(string json, uint? declared = null)
        {
            byte[] j = Encoding.UTF8.GetBytes(json);
            int pad = (4 - j.Length % 4) % 4;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(0x46546C67u);
                w.Write(2u);
                w.Write(declared ?? (uint)(20 + j.Length + pad));
                w.Write((uint)(j.Length + pad));
                w.Write(0x4E4F534Au);
                w.Write(j);
                for (int i = 0; i < pad; i++) w.Write((byte)' ');
                w.Flush();
                return ms.ToArray();
            }
        }

        [UnityTest]
        public IEnumerator BadFiles_OnlyGiveOneSentence_AndLeaveNoHalfModel()
        {
            Assert.IsTrue(_viewer.Open());
            yield return Frames(2);
            Counts before = Count();
            HashSet<UnityEngine.Object> snapshot = Snapshot();
            string notVrm = Path.Combine(_tmp, "其實是文字.vrm");
            File.WriteAllText(notVrm, "【自動測試】這不是模型");
            string broken = Path.Combine(_tmp, "壞掉的.vrm");
            // 檔頭、JSON 都像 VRM 1.0，但裡面什麼都沒有：UniVRM 載入時失敗
            File.WriteAllBytes(broken, Glb("{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"VRMC_vrm\"],\"extensions\":{\"VRMC_vrm\":{\"specVersion\":\"1.0\"}}}"));
            string truncated = Path.Combine(_tmp, "下載到一半.vrm");
            File.WriteAllBytes(truncated, Glb("{\"extensionsUsed\":[\"VRMC_vrm\"]}", declared: 5000000));
            string gltf = Path.Combine(_tmp, "一般的模型.vrm");
            File.WriteAllBytes(gltf, Glb("{\"asset\":{\"version\":\"2.0\"},\"scenes\":[{}],\"scene\":0}"));
            string huge = Path.Combine(_tmp, "超大的.vrm");
            using (FileStream f = File.Create(huge)) f.SetLength(DevModeSpec.MaxModelBytes + 1);
            string missing = Path.Combine(_tmp, "不存在.vrm");

            foreach (string path in new[] { notVrm, broken, truncated, gltf, huge, missing })
            {
                yield return LoadInShowcase(path);
                ModelShowcase s = _viewer.Showcase;
                string name = Path.GetFileName(path);
                Assert.AreEqual(ShowcaseState.Failed, s.State, name);
                Assert.IsNull(s.Model, name + "：沒有模型");
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Message), name + "：有一句說明");
                Assert.IsFalse(s.Message.Contains("\n"), name + "：只有一句");
                Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<ModelShowcase>().Length, name);
                TestContext.WriteLine($"{name}：{s.Message}");
            }
            yield return Frames(3);
            Counts after = Count();
            TestContext.WriteLine($"開始：{before}；六個壞掉的檔之後：{after}");
            List<string> left = LeftoversSince(snapshot);
            Assert.IsEmpty(left, "壞掉的檔不會留下半個模型（物件、材質、貼圖、網格）：" + string.Join("、", left));
            Assert.IsTrue(_viewer.IsOpen, "不會當掉");
        }

        [UnityTest]
        public IEnumerator Adopt_FromTheWindow_CopiesIntoTheOutfitsFolder_Once_AndCanBeUndone()
        {
            string[] files = PassengerFiles();
            Assert.IsTrue(_viewer.Open());
            Assert.AreEqual(Path.GetFullPath(DevModelViewer.OutfitsFolderOverride), _viewer.Catalog.Folder, "測試用暫存的資料夾");
            yield return LoadInShowcase(files[0]);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (_viewer.Showcase.Model.Sha256 == null && Time.realtimeSinceStartup < deadline) yield return null;
            string sha = OutfitCatalog.Sha256Of(files[0]);
            Assert.AreEqual(sha, _viewer.Showcase.Model.Sha256, "背景算的雜湊正確");

            var checklist = new OutfitChecklist { looksAdult = true, notSchoolUniform = true, noNudity = true };
            checklist.Set(OutfitChecklist.UseCasual, true);
            OutfitCatalog.AdoptResult result = _viewer.AdoptShown("【自動測試】乘客的衣服", checklist);
            Assert.AreEqual(OutfitCatalog.AdoptStatus.Adopted, result.Status, result.Message);
            string copy = _viewer.Catalog.FullPathOf(result.Entry);
            Assert.IsTrue(File.Exists(copy));
            Assert.AreEqual(sha, OutfitCatalog.Sha256Of(copy));
            Assert.IsTrue(File.Exists(Path.Combine(_viewer.Catalog.Folder, "approved.json")));
            Assert.AreEqual(Path.GetFileName(files[0]), result.Entry.originalFileName);
            Assert.That(result.Entry.model.heightMeters, Is.InRange(1.4f, 2.0f), "模型的基本數字跟著記下來");
            Assert.IsNotEmpty(result.Entry.license.format, "授權的摘要跟著記下來");

            OutfitCatalog.AdoptResult again = _viewer.AdoptShown("【自動測試】第二次", checklist);
            Assert.AreEqual(OutfitCatalog.AdoptStatus.AlreadyAdopted, again.Status, "同一個檔：已經採用過");
            Assert.AreEqual(1, _viewer.Catalog.Entries.Count);
            Assert.IsTrue(_viewer.UpdateAdopted(result.Entry.id, "【自動測試】改名", checklist), _viewer.Notice);

            // 採用的清單可以直接看
            yield return LoadInShowcase(copy);
            Assert.AreEqual(ShowcaseState.Ready, _viewer.Showcase.State, _viewer.Showcase.Message);
            deadline = Time.realtimeSinceStartup + 20f;
            while (ModelShowcase.LoadsInFlight > 0 && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.IsTrue(_viewer.Unadopt(result.Entry.id), _viewer.Notice);
            Assert.IsFalse(File.Exists(copy), "取消採用：複製過來的檔刪掉");
            Assert.IsTrue(File.Exists(files[0]), "原本的檔不動");
            Assert.IsEmpty(_viewer.Catalog.Entries);
        }

        [UnityTest]
        public IEnumerator TryOn_InTheTrainCar_SitStandChangeLocation_AndRevert()
        {
            string[] files = PassengerFiles();
            CharacterActor before = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            Assert.IsNotNull(before);
            bool originalWasPlaceholder = before.IsPlaceholder;
            Vector3 position = before.transform.position;
            string original = before.name;

            Assert.IsTrue(_viewer.Open());
            yield return LoadInShowcase(files[files.Length - 1]);
            Assert.AreEqual(ShowcaseState.Ready, _viewer.Showcase.State, _viewer.Showcase.Message);
            bool skirt = _viewer.Showcase.Model.Stats.SkirtMaterial != null;
            _viewer.TryOnShown();
            yield return WaitTryOn();
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            Assert.IsNotNull(her);
            Assert.IsFalse(her.IsPlaceholder, "換成了乘客的模型：" + _viewer.TryOn.LastMessage);
            Assert.AreNotSame(before, her);
            Assert.IsTrue(HeroineTryOn.IsActive);
            Assert.Less(Vector3.Distance(position, her.transform.position), 0.02f, "位置照舊");
            // 同一條載入的路：原本會掛上去的東西都要有
            Assert.IsNotNull(her.GetComponent<CharacterFade>(), "虛化");
            Assert.IsNotNull(her.Body, "坐姿");
            Assert.IsNotNull(her.Face, "表情");
            Assert.IsNotNull(her.Blink, "眨眼");
            Assert.IsNotNull(her.Gaze, "視線");
            Assert.AreSame(_root.Rig.Camera.transform, her.Gaze.Viewer, "視線看玩家的鏡頭");
            Assert.IsNotNull(her.GetComponent<CharacterPresence>(), "個人空間（R13）");
            Assert.AreEqual(skirt, her.GetComponent<SkirtHemCap>() != null, "有裙子的模型掛上裙襬封口（R16）");
            Assert.IsNotNull(her.License, "授權照樣讀");
            Assert.AreEqual(1, CharacterActor.Active.Count(a => a.CharacterId == CharacterIds.Heroine), "場景裡只有一個她");
            _viewer.Close();

            // 坐下、站起
            Assert.IsTrue(DebugOverlay.ToggleHeroineSeated(), "她坐到最近的空座位");
            yield return WaitSeconds(3f);
            Assert.IsTrue(her.Body.IsSeated);
            // 坐著時再換一個模型：坐在同一個座位
            Homebound.Runtime.Interactables.SeatSpot seat = her.Body.Seat;
            Assert.IsTrue(_viewer.Open());
            yield return LoadInShowcase(files[0]);
            _viewer.TryOnShown();
            yield return WaitTryOn();
            CharacterActor seated = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            Assert.AreNotSame(her, seated);
            Assert.IsTrue(seated.Body.IsSeated, "坐著時換：照樣坐著");
            Assert.AreSame(seat, seated.Body.Seat, "坐同一個座位");
            _viewer.Close();
            Assert.IsFalse(DebugOverlay.ToggleHeroineSeated(), "站起來");
            yield return WaitSeconds(3f);
            Assert.IsFalse(seated.Body.IsSeated);

            // 換地點：試穿的模型留著（保留到按「換回原本的」為止）
            Assert.IsTrue(_root.Locations.TryEnter(_root.Content.FindLocation("station_platform"), LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 20f;
            yield return null;
            while (_root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            CharacterActor onPlatform = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            Assert.AreSame(seated, onPlatform, "換地點：還是試穿的模型");
            Assert.IsTrue(HeroineTryOn.IsActive);

            // 換回原本的
            Assert.IsTrue(_viewer.Open());
            _viewer.RevertTryOn();
            yield return WaitTryOn();
            CharacterActor back = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            Assert.IsFalse(HeroineTryOn.IsActive, "覆寫清掉了");
            Assert.AreEqual(originalWasPlaceholder, back.IsPlaceholder, "回到原本的模型（這個副本沒有她的模型檔：膠囊）");
            Assert.AreEqual(original, back.name);
            Assert.AreEqual(1, Resources.FindObjectsOfTypeAll<CharacterActor>().Count(a => a.gameObject.scene.IsValid() && a.CharacterId == CharacterIds.Heroine),
                "場景裡還是只有一個她（換掉的都刪了）");
        }

        IEnumerator WaitTryOn()
        {
            yield return null;
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (_viewer.TryOn.Busy && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(_viewer.TryOn.Busy, "換裝要完成");
            yield return null;
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator SceneChange_ClearsTheTryOn()
        {
            string[] files = PassengerFiles();
            CharacterLoader.SetModelOverride(CharacterIds.Heroine, files[0]);
            Assert.IsTrue(HeroineTryOn.IsActive);
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            Assert.IsFalse(HeroineTryOn.IsActive, "換場景（重新開始）：回到原本的模型");
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            Assert.IsNotNull(her);
            Assert.AreEqual(Path.Combine(Application.streamingAssetsPath, her.Definition.vrmFile), CharacterLoader.ModelPathFor(her.Definition), "沒有覆寫時照定義檔");
        }
    }
}
