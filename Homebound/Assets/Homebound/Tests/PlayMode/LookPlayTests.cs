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
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Look;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 她的造型（第八批 W4-C）：用副本裡的乘客模型當她的替身（她的模型只在主專案）。
    /// 分類、換色的結果（主要顏色、明暗、上限）、白和黑、陰影和描邊跟著換、全部還原、開關十次不留東西、沒有造型時完全不動、
    /// 記下的樣子每次生成都自動換上而且照模型檔認、小檔跟著存檔的路徑走、虛化用的是換色後的材質、造型畫面、採用服裝的假清單。
    /// 存檔的路徑指到暫存資料夾（造型的小檔跟著走），不碰真正的存檔；採用服裝的清單也是暫存資料夾裡的【自動測試】假清單。
    /// </summary>
    public class LookPlayTests
    {
        const float LoadTimeout = 60f;
        GameRoot _root;
        string _tmp;
        PassengerDensity? _densityBefore;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _densityBefore = PassengerCrowd.DensityOverride;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _tmp = Path.Combine(Path.GetTempPath(), "hb-look-play-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
            SaveSlot.PathOverride = Path.Combine(_tmp, "save.json");
            DevModePrefs.PathOverride = Path.Combine(_tmp, "prefs.json");
            DevModelViewer.OutfitsFolderOverride = Path.Combine(_tmp, "Outfits");
            LookScreen.OutfitsFolderOverride = Path.Combine(_tmp, "Outfits");
            LookService.Reload();
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            _root = UnityEngine.Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(_root);
            Assert.IsNotNull(LookService.Instance, "開機時自己掛上常駐的小物件");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            LookScreen screen = LookService.ScreenUi;
            if (screen != null && (screen.IsOpen || screen.Previewing)) screen.Close(false);
            HeroineTryOn.Forget();
            LookService.AllowDuringAutomatedTests = false;
            foreach (ModelShowcase s in UnityEngine.Object.FindObjectsByType<ModelShowcase>())
                if (s != null) UnityEngine.Object.Destroy(s.gameObject);
            yield return null;
            SaveSlot.PathOverride = null;
            DevModePrefs.PathOverride = null;
            DevModelViewer.OutfitsFolderOverride = null;
            LookScreen.OutfitsFolderOverride = null;
            LookService.Reload();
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

        static string Passenger(string name)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Characters", "Passengers", name);
            if (!File.Exists(path)) Assert.Inconclusive("這台電腦沒有乘客的模型檔（StreamingAssets/Characters/Passengers，不進版本控制），這個測試沒有執行");
            return path;
        }

        static string[] PassengerFiles()
        {
            string folder = Path.Combine(Application.streamingAssetsPath, "Characters", "Passengers");
            string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.vrm").OrderBy(f => f, StringComparer.Ordinal).ToArray() : new string[0];
            if (files.Length == 0) Assert.Inconclusive("這台電腦沒有乘客的模型檔（StreamingAssets/Characters/Passengers，不進版本控制），這個測試沒有執行");
            return files;
        }

        ModelShowcase _showcase;

        IEnumerator LoadShowcase(string path)
        {
            if (_showcase == null) _showcase = ModelShowcase.Create(null, _root.HeroineDefinition.animatorController);
            _showcase.Load(path);
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (_showcase.State == ShowcaseState.Loading && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(ShowcaseState.Ready, _showcase.State, Path.GetFileName(path) + "：" + _showcase.Message);
            yield return null;
        }

        void DestroyShowcase()
        {
            if (_showcase != null) UnityEngine.Object.Destroy(_showcase.gameObject);
            _showcase = null;
        }

        LookApplier AttachToShowcase(string path) => LookApplier.Attach(_showcase.Model.Root, Path.GetFileName(path), LookService.Fingerprint(path));

        /// <summary>場景裡的她換成這個檔（開發者模式試穿的同一條路；null：換回原本的）。</summary>
        IEnumerator SwapHeroine(string path)
        {
            var tryOn = new HeroineTryOn();
            yield return tryOn.Swap(_root, path);
            yield return null;
            Assert.IsFalse(tryOn.Busy, "換裝要完成");
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        /// <summary>量一個材質現在的亮部貼圖（只算它的網格的 UV 蓋到的地方）。</summary>
        static LookStats MeasureNow(LookMaterialInfo mi)
        {
            Texture tex = mi.Material.GetTexture("_MainTex");
            Color32[] px = LookBaker.ReadSmall(tex, out int w, out int h);
            return LookBaker.Measure(px, LookBaker.UvMask(mi.Uses, w, h), mi.Material.GetColor("_Color").linear);
        }

        static bool IsBaked(Texture t) => t != null && t.name.StartsWith(LookBaker.BakedPrefix, StringComparison.Ordinal);

        // ================================================================ 分類

        [UnityTest]
        public IEnumerator Classification_OfTheSixPassengers_IsReasonable_AndPrintsTheTable()
        {
            var table = new StringBuilder();
            foreach (string path in PassengerFiles())
            {
                yield return LoadShowcase(path);
                LookApplier a = AttachToShowcase(path);
                LookModelInfo info = a.Info;
                string name = Path.GetFileName(path);
                table.Append(info.Table());
                Assert.IsTrue(info.Has(LookPart.Hair), name + "：分得到頭髮");
                Assert.IsTrue(info.Has(LookPart.Eyes), name + "：分得到瞳孔");
                Assert.GreaterOrEqual(LookParts.Clothing.Count(info.Has), 2, name + "：至少分得到兩件衣服");
                foreach (LookMaterialInfo mi in info.Materials)
                {
                    string n = mi.Name;
                    bool skin = n.Contains("肌") || n.IndexOf("skin", StringComparison.OrdinalIgnoreCase) >= 0 || n.Contains("手部") || n.Contains("白目") || n.IndexOf("EyeWhite", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (skin) Assert.AreEqual(LookPart.Locked, mi.Part, $"{name}：{n} 是皮膚或眼白，不能改（R2）");
                    if (mi.Part == LookPart.Eyes) Assert.IsTrue(n.Contains("瞳") || n.IndexOf("Iris", StringComparison.OrdinalIgnoreCase) >= 0, $"{name}：{n} 分到瞳色");
                }
                LookStats hair = info.StatsOf(LookPart.Hair);
                Assert.IsTrue(hair.Valid, name + "：量得到頭髮的顏色");
                Assert.Greater(hair.Coverage, 0.3f, name + "：頭髮的網格蓋到貼圖的大部分");
                yield return null;
            }
            TestContext.WriteLine(table.ToString());
            Debug.Log("[造型的測試] 六個乘客模型的分類：\n" + table);
            DestroyShowcase();
        }

        // ================================================================ 換色的結果

        [UnityTest]
        public IEnumerator Recolor_HitsTheTarget_KeepsTheContrast_AndStaysUnderTheBloomLimit()
        {
            var picks = new Dictionary<LookPart, string>
            {
                [LookPart.Hair] = "silver_ash",
                [LookPart.Eyes] = "blue",
                [LookPart.Outer] = "burgundy",
                [LookPart.Tops] = "navy",
                [LookPart.Bottoms] = "camel",
                [LookPart.Shoes] = "white",
            };
            var report = new StringBuilder();
            foreach (string file in new[] { "HB_F_01_Aoi.vrm", "HB_F_02_Ritsu.vrm" })
            {
                string path = Passenger(file);
                yield return LoadShowcase(path);
                LookApplier a = AttachToShowcase(path);
                var before = new Dictionary<LookPart, LookStats>();
                foreach (LookPart p in picks.Keys)
                    if (a.Info.Has(p)) before[p] = a.Info.StatsOf(p);
                var sel = new LookSelection();
                foreach (KeyValuePair<LookPart, string> kv in picks) sel.Set(kv.Key, kv.Value);
                LookApplyReport r = a.Apply(sel);
                report.AppendLine($"{file}：{r}");
                foreach (KeyValuePair<LookPart, LookStats> kv in before)
                {
                    LookMaterialInfo reference = a.Info.ReferenceOf(kv.Key);
                    LookStats after = MeasureNow(reference);
                    Assert.IsTrue(a.TryGetTransform(kv.Key, out LookTransform t), $"{file} {kv.Key}：有換");
                    float dist = LookColor.Distance(after.Dominant, t.Target);
                    report.AppendLine($"  {LookText.PartName(kv.Key)}（{reference.Name}）：目標 {t.Target}；換後 {after.Dominant}（差 {dist:F3}）；明暗 σ {kv.Value.StdL:F3}→{after.StdL:F3}；最亮通道 {after.MaxChannelP995:F3}");
                    Assert.Less(dist, 0.05f, $"{file} {kv.Key}：換色之後主要的顏色是目標");
                    if (kv.Value.StdL > 0.01f) Assert.Greater(after.StdL, 0.004f, $"{file} {kv.Key}：明暗的變化還在（不是一片平的顏色）");
                    float ratio = after.StdL / Mathf.Max(kv.Value.StdL, 1e-4f);
                    Assert.That(ratio, Is.InRange(0.3f, 4f), $"{file} {kv.Key}：明暗的對比保留（和原圖比亮度的變異）");
                    Assert.LessOrEqual(after.MaxChannelP995, LookSpec.MaxAlbedoLinear + 0.015f, $"{file} {kv.Key}：最亮的地方不超過上限（不會在泛光下發光）");
                }
                Assert.Greater(r.BakedBytes, 0);
                yield return null;
            }
            TestContext.WriteLine(report.ToString());
            Debug.Log("[造型的測試] 換色的結果：\n" + report);
            DestroyShowcase();
        }

        [UnityTest]
        public IEnumerator WhiteAndBlack_CanBeMade_FromDarkAndLightClothes()
        {
            string path = Passenger("HB_F_01_Aoi.vrm");
            yield return LoadShowcase(path);
            LookApplier a = AttachToShowcase(path);
            LookMaterialInfo jacket = a.Info.ReferenceOf(LookPart.Outer);
            LookStats navy = a.Info.StatsOf(LookPart.Outer);
            Assert.Less(navy.Dominant.L, 0.45f, "這件外套原本是深色的");
            var sel = new LookSelection();
            sel.Set(LookPart.Outer, "white");
            a.Apply(sel);
            LookStats white = MeasureNow(jacket);
            Assert.Greater(white.Dominant.L, 0.9f, "深色換成白色：夠白（不是灰泥）");
            Assert.Less(white.Dominant.C, 0.03f, "白色沒有色偏");
            Assert.Greater(white.StdL, navy.StdL, "白布上的皺褶比深色布上的明顯");
            sel.Set(LookPart.Outer, "black");
            a.Apply(sel);
            LookStats black = MeasureNow(jacket);
            Assert.Less(black.Dominant.L, 0.3f, "黑色");
            Assert.Less(black.Dominant.C, 0.03f);
            Assert.Greater(black.StdL, 0.004f, "黑布也有層次");

            LookMaterialInfo shirt = a.Info.ReferenceOf(LookPart.Tops);
            Assert.Greater(a.Info.StatsOf(LookPart.Tops).Dominant.L, 0.85f, "這件上衣原本是淺色的");
            sel.Set(LookPart.Tops, "black");
            a.Apply(sel);
            Assert.Less(MeasureNow(shirt).Dominant.L, 0.3f, "淺色換成黑色");
            DestroyShowcase();
        }

        [UnityTest]
        public IEnumerator ShadeAndOutline_FollowTheNewColor()
        {
            string path = Passenger("HB_F_01_Aoi.vrm");
            yield return LoadShowcase(path);
            // 【自動測試】把頭髮的描邊改成照頭髮顏色調的深棕、拿掉陰影貼圖（陰影就是 _ShadeColor 本身）：看這兩個會不會跟著換
            LookModelInfo probe = LookModelInfo.Analyze(_showcase.Model.Root, "", "");
            Material hair = probe.ReferenceOf(LookPart.Hair).Material;
            Lab dominant = probe.StatsOf(LookPart.Hair).Dominant;
            Color brownLine = LookColor.ToLinear(LookColor.FromSrgb255ToLab(70, 40, 24));
            // 陰影色：頭髮的顏色暗一點（照頭髮的顏色調的陰影）
            Color brownShade = LookColor.ToLinearClamped(new Lab(dominant.L * 0.8f, dominant.a * 0.8f, dominant.b * 0.8f));
            hair.SetColor("_OutlineColor", brownLine.gamma);
            hair.SetTexture("_ShadeTex", null);
            hair.SetColor("_ShadeColor", brownShade.gamma);
            LookApplier a = AttachToShowcase(path);
            LookMaterialInfo jacket = a.Info.ReferenceOf(LookPart.Outer);
            Texture jacketShadeBefore = jacket.Material.GetTexture("_ShadeTex");
            Assert.AreSame(jacket.Material.GetTexture("_MainTex"), jacketShadeBefore, "這個模型的陰影貼圖和亮部是同一張");

            var sel = new LookSelection();
            sel.Set(LookPart.Hair, "blue_black");
            sel.Set(LookPart.Outer, "olive");
            a.Apply(sel);
            Assert.IsTrue(IsBaked(jacket.Material.GetTexture("_ShadeTex")), "陰影貼圖也換成換色後的（不會有一圈舊顏色的陰影）");
            Assert.AreSame(jacket.Material.GetTexture("_MainTex"), jacket.Material.GetTexture("_ShadeTex"), "同一張烘一次、兩個地方共用");
            Lab target = a.TryGetTransform(LookPart.Hair, out LookTransform t) ? t.Target : default;
            Lab line = LookColor.ToLab(hair.GetColor("_OutlineColor").linear);
            Assert.AreEqual(0f, Mathf.DeltaAngle(target.H * Mathf.Rad2Deg, line.H * Mathf.Rad2Deg), 25f, "有顏色的描邊換成新的色相");
            Lab shade = LookColor.ToLab(hair.GetColor("_ShadeColor").linear);
            Assert.AreEqual(0f, Mathf.DeltaAngle(target.H * Mathf.Rad2Deg, shade.H * Mathf.Rad2Deg), 30f, "沒有陰影貼圖時，陰影色整個換成新的色相");
            Assert.Less(shade.L, target.L + 0.05f, "陰影還是比亮部暗");
            DestroyShowcase();
        }

        // ================================================================ 還原、資源

        static Dictionary<Material, object[]> SnapshotMaterials(GameObject root)
        {
            var map = new Dictionary<Material, object[]>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials)
                    if (m != null && !map.ContainsKey(m) && LookModelInfo.IsModelMaterial(m))
                        map[m] = new object[]
                        {
                            m.GetTexture("_MainTex"), m.GetTexture("_ShadeTex"), m.GetColor("_Color"), m.GetColor("_ShadeColor"),
                            m.GetColor("_OutlineColor"), m.GetColor("_RimColor"), m.GetColor("_MatcapColor"), m.GetColor("_EmissionColor"), m.shader,
                        };
            return map;
        }

        [UnityTest]
        public IEnumerator RestoreAll_PutsEveryMaterialBackExactly()
        {
            string path = Passenger("HB_F_02_Ritsu.vrm");
            yield return LoadShowcase(path);
            Dictionary<Material, object[]> before = SnapshotMaterials(_showcase.Model.Root);
            int liveBefore = LookBaker.LiveTextures;
            LookApplier a = AttachToShowcase(path);
            var sel = new LookSelection();
            sel.Set(LookPart.Hair, "honey", 1, -1);
            sel.Set(LookPart.Eyes, "green");
            sel.ApplyPreset(LookSpec.FindPreset("winter_date"));
            a.Apply(sel);
            Assert.Greater(LookBaker.LiveTextures, liveBefore);
            a.RestoreAll();
            Dictionary<Material, object[]> after = SnapshotMaterials(_showcase.Model.Root);
            Assert.AreEqual(before.Count, after.Count);
            foreach (KeyValuePair<Material, object[]> kv in before)
                for (int i = 0; i < kv.Value.Length; i++)
                {
                    object x = kv.Value[i], y = after[kv.Key][i];
                    // 貼圖、著色器：同一個物件；顏色：Unity 在材質裡存線性、API 給 sRGB，來回轉一次會差第七、八位小數（看不出來）
                    if (x is Color cx && y is Color cy)
                        Assert.IsTrue(Mathf.Abs(cx.r - cy.r) < 1e-5f && Mathf.Abs(cx.g - cy.g) < 1e-5f && Mathf.Abs(cx.b - cy.b) < 1e-5f && Mathf.Abs(cx.a - cy.a) < 1e-5f,
                            $"{kv.Key.name} 的第 {i} 個值（顏色）和原本相同：{cx} → {cy}");
                    else Assert.AreSame(x, y, $"{kv.Key.name} 的第 {i} 個值和原本逐一相同（材質指回原本的貼圖）");
                }
            Assert.AreEqual(liveBefore, LookBaker.LiveTextures, "烘的貼圖全部釋放");
            Assert.IsTrue(a.Current.IsAllOriginal);
            DestroyShowcase();
        }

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

        /// <summary>之後新出現、留下來的東西（不算字型的圖集、IMGUI、URP 自己的暫存畫面、從磁碟讀的資源）。</summary>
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
                if (o is RenderTexture && !name.StartsWith(LookBaker.BakedPrefix, StringComparison.Ordinal) && name != "開發者模式：展示台的畫面") continue;
                if (name.Contains("Atlas") || name.StartsWith("Hidden/") || name == "開發者模式：底色" || name == "造型：選取的框") continue;
                if (o is GameObject && (name == "UniGLTF UnityThreadScheduler" || name == "FastSpringBone Service")) continue;
#if UNITY_EDITOR
                if (!(o is GameObject) && UnityEditor.EditorUtility.IsPersistent(o)) continue;
#endif
                left.Add($"{o.GetType().Name}「{name}」");
            }
            return left;
        }

        [UnityTest]
        public IEnumerator LoadRecolorUnload_TenTimes_LeavesNoTexturesOrMaterials()
        {
            string[] files = { Passenger("HB_F_01_Aoi.vrm"), Passenger("HB_F_03_Sumi.vrm") };
            // 暖身：烘色的著色器和材質、展示台第一次要的東西（一個 Play 階段只做一次）
            foreach (string f in files)
            {
                yield return LoadShowcase(f);
                var warm = new LookSelection();
                warm.Set(LookPart.Hair, "chestnut");
                AttachToShowcase(f).Apply(warm);
                yield return null;
            }
            DestroyShowcase();
            yield return Frames(5);
            HashSet<UnityEngine.Object> snapshot = Snapshot();
            int liveBefore = LookBaker.LiveTextures;
            long bytesBefore = LookBaker.LiveBytes;
            for (int i = 0; i < 10; i++)
            {
                string f = files[i % files.Length];
                yield return LoadShowcase(f);
                LookApplier a = AttachToShowcase(f);
                var sel = new LookSelection();
                sel.Set(LookPart.Hair, LookSpec.HairColors[i % LookSpec.HairColors.Length].Id);
                sel.Set(LookPart.Eyes, LookSpec.EyeColors[i % LookSpec.EyeColors.Length].Id);
                sel.ApplyPreset(LookSpec.Presets[i % LookSpec.Presets.Length]);
                a.Apply(sel);
                if (i % 2 == 0)
                {
                    // 同一個模型再換一次：舊的貼圖要放掉
                    sel.Set(LookPart.Outer, "white");
                    a.Apply(sel);
                }
                DestroyShowcase();
                yield return Frames(3);
            }
            yield return Frames(5);
            Assert.AreEqual(liveBefore, LookBaker.LiveTextures, "換色的貼圖都釋放了");
            Assert.AreEqual(bytesBefore, LookBaker.LiveBytes);
            List<string> left = LeftoversSince(snapshot);
            Assert.IsEmpty(left, "載入、換色、刪掉十次之後，沒有留下任何材質、貼圖、網格、物件：" + string.Join("、", left));
        }

        // ================================================================ 她：自動套用、照模型檔認

        [UnityTest]
        public IEnumerator NoLook_LeavesHerExactlyAsBefore()
        {
            Assert.IsTrue(LookService.Book.IsEmpty, "暫存的存檔路徑：什麼都沒選過");
            int autoApplied = LookService.AutoApplyCount;
            yield return SwapHeroine(Passenger("HB_F_01_Aoi.vrm"));
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            Assert.IsFalse(her.IsPlaceholder);
            Assert.IsNull(her.GetComponent<LookApplier>(), "沒有造型設定時連元件都不加（行為和以前一樣）");
            foreach (Renderer r in her.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials)
                    if (m != null && m.HasProperty("_MainTex")) Assert.IsFalse(IsBaked(m.GetTexture("_MainTex")), m.name + "：還是原本的貼圖");
            Assert.AreEqual(autoApplied, LookService.AutoApplyCount, "沒有自動套用");
        }

        [UnityTest]
        public IEnumerator SavedLook_IsAppliedOnEverySpawn_AndFollowsTheModelFile()
        {
            string aoi = Passenger("HB_F_01_Aoi.vrm");
            string ritsu = Passenger("HB_F_02_Ritsu.vrm");
            var sel = new LookSelection();
            sel.Set(LookPart.Hair, "chestnut");
            sel.Set(LookPart.Eyes, "amber");
            sel.Set(LookPart.Outer, "camel");
            Assert.IsTrue(LookService.Commit(sel, LookService.Fingerprint(aoi), Path.GetFileName(aoi), out string why), why);
            Assert.IsTrue(File.Exists(LookStore.FilePath), "存成存檔旁邊的小檔");

            yield return SwapHeroine(aoi);
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            LookApplier a = her.GetComponent<LookApplier>();
            Assert.IsNotNull(a, "她載入完成時自動換上");
            Assert.AreEqual("chestnut", a.Current.Get(LookPart.Hair).color);
            Assert.AreEqual("camel", a.Current.Get(LookPart.Outer).color);
            Assert.IsTrue(IsBaked(a.Info.ReferenceOf(LookPart.Outer).Material.GetTexture("_MainTex")), "外套換了");
            // 現有的角色系統照常：換色只換貼圖和顏色，不換材質的種類、不改網格
            Assert.IsNotNull(her.Face, "表情");
            Assert.IsNotNull(her.Blink, "眨眼");
            Assert.IsNotNull(her.Gaze, "視線");
            Assert.IsNotNull(her.Body, "坐姿");
            Assert.IsNotNull(her.GetComponent<CharacterFade>(), "虛化");
            foreach (LookMaterialInfo mi in a.Info.Materials)
                Assert.AreEqual(CharacterFade.FadeShaderName, mi.Material.shader.name, mi.Name + "：還是虛化用的那個著色器");

            // 換成另一個模型檔：髮色、瞳色延續，衣服是那個模型自己的（沒記過＝原本的）
            yield return SwapHeroine(ritsu);
            her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            a = her.GetComponent<LookApplier>();
            Assert.IsNotNull(a);
            Assert.AreEqual("chestnut", a.Current.Get(LookPart.Hair).color, "髮色跟著她走");
            Assert.IsTrue(IsBaked(a.Info.ReferenceOf(LookPart.Hair).Material.GetTexture("_MainTex")), "另一個模型的頭髮重新烘");
            Assert.IsTrue(a.Current.Get(LookPart.Outer).IsOriginal, "這個模型的衣服沒有記過：原本的顏色");
            Assert.IsFalse(IsBaked(a.Info.ReferenceOf(LookPart.Outer).Material.GetTexture("_MainTex")));

            // 換回來（重新讀小檔）：外套又是駝色
            LookService.Reload();
            yield return SwapHeroine(aoi);
            her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            a = her.GetComponent<LookApplier>();
            Assert.AreEqual("camel", a.Current.Get(LookPart.Outer).color, "照模型檔的指紋認回自己的配色");
            Assert.IsNotNull(LookService.LastAutoApply);
            TestContext.WriteLine("自動套用：" + LookService.LastAutoApply);
        }

        [UnityTest]
        public IEnumerator LookFile_FollowsTheSavePath_AndRoundTripsThroughJson()
        {
            string folder = Path.Combine(_tmp, "另一個存檔");
            SaveSlot.PathOverride = Path.Combine(folder, "slot2.json");
            Assert.IsTrue(LookService.Book.IsEmpty, "換了存檔的路徑：從新的位置讀（沒有）");
            var sel = new LookSelection();
            sel.Set(LookPart.Hair, "wine");
            sel.Set(LookPart.Shoes, "black");
            Assert.IsTrue(LookService.Commit(sel, "0123abcd", "x.vrm", out string why), why);
            Assert.AreEqual(Path.Combine(folder, "slot2" + LookSpec.FileSuffix), LookStore.FilePath);
            Assert.IsTrue(File.Exists(LookStore.FilePath), "小檔跟著存檔的路徑");
            Assert.AreEqual(1, Directory.GetFiles(folder).Length, "只多了這一個檔");
            string json = LookService.ToJson();
            LookService.Reload();
            Assert.AreEqual(json, LookService.ToJson(), "重新讀之後一樣");
            Assert.IsTrue(LookService.FromJson(json.Replace("\"wine\"", "\"flax\""), false, out why), why);
            Assert.AreEqual("flax", LookService.Book.hair.color, "讀進一份 JSON（之後從存檔拿出來的）");
            Assert.IsFalse(LookService.FromJson("壞掉", false, out why), "讀不懂時不改任何東西");
            Assert.AreEqual("flax", LookService.Book.hair.color);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Fade_DrawsTheRecoloredMaterials()
        {
            string aoi = Passenger("HB_F_01_Aoi.vrm");
            var sel = new LookSelection();
            sel.Set(LookPart.Hair, "silver_ash");
            sel.Set(LookPart.Bottoms, "black");
            Assert.IsTrue(LookService.Commit(sel, LookService.Fingerprint(aoi), Path.GetFileName(aoi), out string why), why);
            yield return SwapHeroine(aoi);
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            LookApplier a = her.GetComponent<LookApplier>();
            CharacterFade fade = her.GetComponent<CharacterFade>();
            Material trousers = a.Info.ReferenceOf(LookPart.Bottoms).Material;
            Texture baked = trousers.GetTexture("_MainTex");
            Assert.IsTrue(IsBaked(baked));
            Assert.IsTrue(fade.SupportsPartialFade);
            fade.SetFade(0.5f);
            yield return null;
            Assert.AreSame(baked, trousers.GetTexture("_MainTex"), "虛化中畫的是換色後的貼圖");
            Assert.AreEqual(CharacterFade.FadeShaderName, trousers.shader.name);
            fade.SetFade(1f);
            fade.SetFade(0f);
            yield return null;
            Assert.AreSame(baked, trousers.GetTexture("_MainTex"), "虛化完回來還是換色後的");
        }

        // ================================================================ 造型畫面

        [UnityTest]
        public IEnumerator PauseMenu_HerLook_ClosesThePauseMenu_AndOpensTheScreen()
        {
            LookService.AllowDuringAutomatedTests = true;
            try
            {
                Assert.IsTrue(GamePause.Request(), "打開暫停選單");
                yield return null;
                MenuController menu = PauseMenu.Current.Controller;
                CollectionAssert.Contains(menu.Current.Items.Select(i => i.Id).ToList(), "look", "暫停選單有「她的造型」");
                Assert.IsTrue(menu.Activate("look"));
                Assert.IsFalse(GamePause.IsPaused, "選了就先回到遊戲");
                LookScreen screen = LookService.ScreenUi;
                Assert.IsNotNull(screen);
                // 暫停關上的那一幀遊戲的輸入還擋著，造型畫面下一幀才開
                for (int i = 0; i < 5 && !screen.IsOpen; i++) yield return null;
                Assert.IsTrue(screen.IsOpen, "造型畫面打開了");
                Assert.IsFalse(PauseMenu.Current.IsOpen, "暫停選單關掉了（造型畫面自己會讓遊戲停著）");
                screen.Close(false);
                yield return null;
                Assert.IsFalse(screen.IsOpen);
            }
            finally
            {
                if (GamePause.IsPaused) GamePause.Resume();
            }
        }

        IEnumerator OpenScreen()
        {
            LookService.AllowDuringAutomatedTests = true;
            Assert.IsNull(LookService.OpenScreen(), "打得開");
            LookScreen screen = LookService.ScreenUi;
            Assert.IsTrue(screen.IsOpen);
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (screen.ShowcaseApplier == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(screen.ShowcaseApplier, "展示台上的她載入好了");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Screen_ChooseApplyCancelPreview_AndOpenCloseTenTimes()
        {
            string aoi = Passenger("HB_F_01_Aoi.vrm");
            yield return SwapHeroine(aoi);
            LookScreen screen = LookService.ScreenUi;
            LookService.AllowDuringAutomatedTests = false;
            Assert.IsNotNull(LookService.OpenScreen(), "自動測試中按鍵沒有反應（和開發者模式一樣）");

            yield return OpenScreen();
            Assert.IsTrue(GamePause.IsPaused, "打開時遊戲暫停");
            Assert.IsFalse(_root.Desktop.enabled, "桌面的按鍵輸入停用");
            screen.Choose(LookPart.Hair, "honey");
            screen.Fine(LookPart.Hair, -1, 1);
            Assert.AreEqual("honey", screen.ShowcaseApplier.Current.Get(LookPart.Hair).color, "改了立刻在展示台上看得到");
            Assert.Greater(screen.LastBakeMilliseconds, 0);
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            Assert.IsNull(her.GetComponent<LookApplier>(), "還沒套用：場景裡的她不動");
            screen.ApplyDraft();
            yield return Frames(2);
            Assert.IsFalse(screen.IsOpen);
            Assert.IsFalse(GamePause.IsPaused, "關掉：遊戲恢復");
            Assert.IsTrue(_root.Desktop.enabled);
            Assert.AreEqual("honey", LookService.Book.hair.color, "套用：記下來");
            Assert.AreEqual(-1, LookService.Book.hair.tone);
            LookApplier hers = her.GetComponent<LookApplier>();
            Assert.IsNotNull(hers, "套用：換到場景裡的她身上");
            Assert.AreEqual("honey", hers.Current.Get(LookPart.Hair).color);

            // 取消：沒有套用的改動放掉
            yield return OpenScreen();
            screen.Choose(LookPart.Outer, "black");
            screen.CancelDraft();
            yield return null;
            Assert.IsTrue(hers.Current.Get(LookPart.Outer).IsOriginal, "取消：她不變");
            Assert.IsNull(LookService.Book.ModelFor(LookService.Fingerprint(aoi), false)?.Get(LookPart.Outer), "取消：沒有記下來");

            // 在現在的場景看：先換上（還沒套用），回來取消就換回去
            yield return OpenScreen();
            screen.Choose(LookPart.Outer, "olive");
            screen.SeeInScene();
            yield return Frames(2);
            Assert.IsTrue(screen.Previewing);
            Assert.IsFalse(screen.IsOpen);
            Assert.IsFalse(GamePause.IsPaused, "預覽時可以走過去看");
            Assert.AreEqual("olive", hers.Current.Get(LookPart.Outer).color, "場景裡的她先換上");
            yield return OpenScreen();
            Assert.AreEqual("olive", screen.Draft.Get(LookPart.Outer).color, "回來時正在改的還在");
            screen.CancelDraft();
            yield return null;
            Assert.IsFalse(screen.Previewing);
            Assert.IsTrue(hers.Current.Get(LookPart.Outer).IsOriginal, "取消預覽：換回記下的樣子");
            Assert.AreEqual("honey", hers.Current.Get(LookPart.Hair).color, "記下的髮色還在");

            // 一鍵配色、全部還原
            yield return OpenScreen();
            screen.ApplyPreset(LookSpec.FindPreset("office"));
            Assert.AreEqual("navy", screen.Draft.Get(LookPart.Outer).color);
            Assert.AreEqual("honey", screen.Draft.Get(LookPart.Hair).color, "一鍵配色不動髮色");
            screen.ResetAll();
            Assert.IsTrue(screen.Draft.IsAllOriginal, "全部還原");
            screen.CancelDraft();
            yield return Frames(3);

            // 開關十次不留東西
            yield return OpenScreen();
            screen.Close(false);
            yield return Frames(3);
            HashSet<UnityEngine.Object> snapshot = Snapshot();
            int live = LookBaker.LiveTextures;
            for (int i = 0; i < 10; i++)
            {
                yield return OpenScreen();
                screen.Choose(LookPart.Eyes, LookSpec.EyeColors[i % LookSpec.EyeColors.Length].Id);
                screen.Close(false);
                Assert.IsFalse(GamePause.IsPaused, $"第 {i + 1} 次關掉：遊戲恢復");
                yield return Frames(2);
            }
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (ModelShowcase.LoadsInFlight > 0 && Time.realtimeSinceStartup < deadline) yield return null;
            yield return Frames(5);
            Assert.AreEqual(0, ModelShowcase.LiveCount, "展示台都刪掉了");
            Assert.AreEqual(live, LookBaker.LiveTextures, "展示台上換色的貼圖都釋放了");
            List<string> left = LeftoversSince(snapshot);
            Assert.IsEmpty(left, "開關造型畫面十次之後沒有留下東西：" + string.Join("、", left));
        }

        [UnityTest]
        public IEnumerator Outfits_FakeCatalog_ListsThemAndSwitchesWithTheirOwnColors()
        {
            string aoi = Passenger("HB_F_01_Aoi.vrm");
            string ritsu = Passenger("HB_F_02_Ritsu.vrm");
            // 【自動測試】假的採用清單：兩套「服裝」指到乘客模型（file 寫完整路徑，不複製模型檔）
            string folder = Path.Combine(_tmp, "Outfits");
            Directory.CreateDirectory(folder);
            var data = new OutfitCatalogData { format = OutfitCatalog.FormatName, version = OutfitCatalog.CurrentVersion, lastNumber = 2 };
            int n = 0;
            foreach ((string path, string name, string use) in new[] { (aoi, "【自動測試】海軍藍套裝", OutfitChecklist.UseWork), (ritsu, "【自動測試】風衣", OutfitChecklist.UseCasual) })
            {
                var checklist = new OutfitChecklist { looksAdult = true, notSchoolUniform = true, noNudity = true };
                checklist.Set(use, true);
                n++;
                data.outfits.Add(new OutfitEntry { id = $"outfit_00{n}", file = path, displayName = name, originalFileName = Path.GetFileName(path), sha256 = OutfitCatalog.Sha256Of(path), checklist = checklist });
            }
            File.WriteAllText(Path.Combine(folder, "approved.json"), JsonUtility.ToJson(data, true));

            yield return SwapHeroine(aoi);
            LookScreen screen = LookService.ScreenUi;
            yield return OpenScreen();
            Assert.AreEqual(2, screen.Catalog.Entries.Count, "列出採用的每一套");
            Assert.AreEqual("outfit_001", screen.DraftOutfitId, "她現在穿的那一套");
            screen.Choose(LookPart.Hair, "mint_ash");
            screen.ChooseOutfit("outfit_002");
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while ((screen.ShowcaseApplier == null || !string.Equals(Path.GetFullPath(screen.ModelPath), Path.GetFullPath(ritsu), StringComparison.OrdinalIgnoreCase)) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(screen.ShowcaseApplier, "展示台換成那一套");
            Assert.AreEqual("mint_ash", screen.ShowcaseApplier.Current.Get(LookPart.Hair).color, "髮色延續到另一套");
            screen.Choose(LookPart.Outer, "olive");
            screen.ApplyDraft();
            deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (screen.Busy && Time.realtimeSinceStartup < deadline) yield return null;
            yield return Frames(3);
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            // 第八批 W4-G：換服裝不再是暫時的試穿覆寫，而是衣櫃記住「今天穿這一套」（換場景、重開遊戲都還在），
            // 換的時候照樣用開發者模式試穿的同一條路重新生成她。所以檢查「她身上的檔」和衣櫃的紀錄，而且試穿的覆寫沒有留著。
            Assert.IsTrue(string.Equals(Path.GetFullPath(CharacterLoader.ModelPathOf(her)), Path.GetFullPath(ritsu), StringComparison.OrdinalIgnoreCase), "她換成那一套（開發者模式試穿的同一條路重新生成）");
            Assert.IsFalse(HeroineTryOn.IsActive, "不是暫時的試穿：衣櫃記住的");
            Assert.AreEqual("outfit_002", LookService.Book.wardrobe.today.outfitId, "衣櫃記下今天穿這一套");
            Assert.IsTrue(LookService.Book.wardrobe.today.chosen);
            Assert.IsFalse(screen.IsOpen, "在畫面後面換好才關");
            LookApplier a = her.GetComponent<LookApplier>();
            Assert.IsNotNull(a, "換好之後自動換上那一套的配色");
            Assert.AreEqual("olive", a.Current.Get(LookPart.Outer).color, "那一套有它自己的配色");
            Assert.AreEqual("mint_ash", a.Current.Get(LookPart.Hair).color, "髮色跟著她走");
            Assert.AreEqual("outfit_002", LookService.Book.outfitId);
            Assert.IsNull(LookService.Book.ModelFor(LookService.Fingerprint(aoi), false)?.Get(LookPart.Outer), "另一套的外套沒有被改到");
        }
    }
}
