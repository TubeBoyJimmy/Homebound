using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.VR;
using Sweep = Homebound.Tests.VR.PassengerSkirtSweep;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 穿裙子的乘客（2026-12-07，R16）：
    /// <list type="bullet">
    /// <item>低角度檢查（<see cref="PassengerSkirtSweep"/>，只數像素、不存圖、不看圖）：目錄裡每一套裙裝，
    /// 桌面到得了的高度和「套用 VR 的保護之後」都看不到裙子底下的內層；對照組（裙子關掉）數得到。
    /// 每次都跑縮小的格點；完整的格點是 <see cref="SkirtOutfits_FullGrid_WritesTheReport"/>（標了 Explicit，換模型檔、改站姿或坐法之後手動跑）。</item>
    /// <item>VR 的保護（<see cref="VrPassengerClipGuard"/>）：只藏穿裙子的乘客、邊界上不會一閃一閃、乘客重排不出錯、切回桌面就回來。</item>
    /// <item>換檔防呆：磁碟上的檔不是通過檢查的那一個時，這套裙裝不上場，臉和頭髮照樣借。</item>
    /// </list>
    /// 這台電腦沒有模型檔（StreamingAssets/Characters/Passengers/*.vrm 不進版本控制）時，這些測試標成「未執行」。
    /// </summary>
    public class PassengerSkirtR16Tests
    {
        GameRoot _root;
        Sweep.Car _car;
        Camera _camera;
        VrPassengerClipGuard _guard;
        readonly List<Sweep.Marking> _markings = new List<Sweep.Marking>();
        bool _vr;
#if UNITY_EDITOR
        bool? _asyncShaders;
#endif

        [TearDown]
        public void TearDown()
        {
            foreach (Sweep.Marking m in _markings) m.Restore();
            _markings.Clear();
            Sweep.Close(_car);
            _car = null;
            if (_camera != null) Object.Destroy(_camera.gameObject);
            if (_guard != null) Object.Destroy(_guard.gameObject);
            _camera = null;
            _guard = null;
            PassengerCrowd.DensityOverride = null;
#if UNITY_EDITOR
            if (_asyncShaders.HasValue) UnityEditor.ShaderUtil.allowAsyncCompilation = _asyncShaders.Value;
            _asyncShaders = null;
#endif
            if (_vr)
            {
                VrTestUtil.RestoreComfort();
                VrBootstrap.SessionOverride = null;
                _vr = false;
            }
        }

        IEnumerator Boot()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return null;
            yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(_root, "場景裡沒有 GameRoot");
        }

        void RequireMasters()
        {
            if (PassengerModelBank.LoadedTemplates.Count == 0)
                Assert.Inconclusive("這台電腦沒有乘客母版的模型檔（StreamingAssets/Characters/Passengers），這個測試沒有執行");
        }

        /// <summary>目錄裡的裙裝（打開的）。沒有的話這個測試不用跑。</summary>
        List<string> SkirtIds()
        {
            List<string> ids = _root.Content.passengerCatalog.masters.Where(m => m.skirt && m.enabled).Select(m => m.id).ToList();
            if (ids.Count == 0) Assert.Inconclusive("目錄裡沒有裙裝的母版");
            return ids;
        }

        Sweep.Car OpenCar(string outfitId, bool onlyThisOutfit, bool merge)
        {
            Sweep.Car car = Sweep.Open(_root, outfitId, onlyThisOutfit, merge, PassengerDensity.Crowded, _root.State.Seed, _root.State.Clock.Day);
            if (car == null) Assert.Inconclusive($"磁碟上沒有 {outfitId} 的模型檔，這個測試沒有執行");
            return car;
        }

        /// <summary>只畫這一位乘客：其他乘客和女主角都不畫（不然會擋住，數到的像素變少）。</summary>
        void Solo(CharacterBody subject)
        {
            foreach (CharacterBody p in _root.Passengers.Passengers)
            {
                if (p == null) continue;
                bool hide = p != subject;
                foreach (Renderer r in p.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = hide;
            }
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            if (heroine != null)
                foreach (Renderer r in heroine.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
        }

        /// <summary>把乘客的動作停在某一格（乘客平常離鏡頭遠就不更新骨頭，先改成一定更新）。</summary>
        static IEnumerator Freeze(CharacterBody p, string state, float t)
        {
            Animator a = p.Animator;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.speed = 0f;
            a.Play(state, 0, t);
            yield return null;
            yield return null;
            yield return null;
        }

        void PrepareTools()
        {
#if UNITY_EDITOR
            // 標記用的著色程式要當場編好：還在編的時候 Unity 會先畫成青色的替代品，那樣數不到
            _asyncShaders = UnityEditor.ShaderUtil.allowAsyncCompilation;
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
            _camera = Sweep.CreateCamera();
            _guard = new GameObject("【自動測試】裙裝乘客的保護").AddComponent<VrPassengerClipGuard>();
            _guard.enabled = false; // 不讓它自己每幀檢查（沒有 VR 玩家）；測試直接呼叫 Check
        }

        // ================================================================ 低角度檢查

        /// <summary>
        /// 目錄裡每一套裙裝都掃一次（縮小的格點：站姿 120 個角度；坐姿每個有座位的地點各一位、各 108 個角度，含背後）：
        /// 對照組（裙子關掉）要數得到、合併網格前後低角度畫出來要一樣。
        /// 打勾的裙裝（r16Verified）一定要過——桌面到得了的高度、以及套用 VR 的保護之後，都看不到裙子底下的內層（骨盆和腰那兩塊 0 個像素），
        /// 而且磁碟上的檔就是目錄記的那一個。還沒打勾的只把結果列在 Console（它不會上場）。
        /// </summary>
        [UnityTest]
        public IEnumerator SkirtOutfits_LowAngleSweep_VerifiedOnesShowNoLining()
        {
            yield return Boot();
            RequireMasters();
            PrepareTools();
            foreach (string id in SkirtIds()) yield return RunSweep(id, full: false, report: null);
        }

        /// <summary>
        /// 完整的格點（站姿每個姿勢 1,365 個角度；坐姿每個姿勢 1,008 個、一整圈，每個有乘客又有座位的地點都掃；
        /// 縮放最小最大、三種站姿、膝蓋開最大的都掃），結果寫到 Logs/passenger-skirt-r16-（代號）.txt。約兩分鐘。換了模型檔、改了站姿、坐法或縮放範圍之後手動跑；結論是「通過」才能在目錄打勾（r16Verified）並記下檔案的 SHA-256。
        /// 執行：unity command test run --mode playmode --include-explicit true --filter SkirtOutfits_FullGrid_WritesTheReport
        /// </summary>
        [UnityTest, Explicit("完整格點，約四分鐘（五個有座位的地點）；換模型檔、改站姿或坐法、加了有座位的地點之後手動跑"), Timeout(900000)]
        public IEnumerator SkirtOutfits_FullGrid_WritesTheReport()
        {
            yield return Boot();
            RequireMasters();
            PrepareTools();
            foreach (string id in SkirtIds())
            {
                var report = new StringBuilder();
                yield return RunSweep(id, full: true, report: report);
            }
        }

        static readonly (float d, float az, float h)[] StandShots = { (0.8f, 0f, 0.15f), (0.8f, 135f, 0.3f), (1.0f, 45f, 1.5f), (0.6f, 270f, 0.9f) };
        static readonly (float d, float az, float h)[] SitShots = { (0.8f, 0f, 0.3f), (0.5f, 60f, 0.15f), (1.2f, -30f, 1.15f), (0.5f, 90f, 0.8f) };

        struct Shot
        {
            public Color32[] With, Without;
        }

        /// <summary>不標記，站著的一位（移到空地單獨畫）和坐著的一位各畫幾張（有她、沒有她各一張）。</summary>
        IEnumerator TakeShots(CharacterBody stand, CharacterBody sit, List<Shot> into)
        {
            foreach ((CharacterBody subject, string state, (float d, float az, float h)[] angles) in new[]
                     {
                         (stand, CharacterAnimatorIds.StandIdle, StandShots),
                         (sit, CharacterAnimatorIds.SitIdle, SitShots),
                     })
            {
                Vector3 home = subject.transform.position;
                if (!subject.IsSeated) subject.transform.position = Sweep.LonePlace;
                Solo(subject);
                yield return Freeze(subject, state, 0.3f);
                Sweep.Rig rig = Sweep.Rig.Of(subject);
                Renderer[] renderers = subject.GetComponentsInChildren<Renderer>(true);
                foreach ((float d, float az, float h) in angles)
                {
                    rig.Place(_camera, d, az, h);
                    var shot = new Shot { With = Sweep.Render(_camera).ToArray() };
                    foreach (Renderer r in renderers) r.enabled = false;
                    shot.Without = Sweep.Render(_camera).ToArray();
                    foreach (Renderer r in renderers) r.enabled = true;
                    into.Add(shot);
                }
                if (!subject.IsSeated) subject.transform.position = home;
            }
        }

        static bool Differs(Color32 a, Color32 b) => Mathf.Abs(a.r - b.r) > 3 || Mathf.Abs(a.g - b.g) > 3 || Mathf.Abs(a.b - b.b) > 3;

        /// <summary>換到另一個地點（已經在那裡就不動）。換之前要先把測試的整車關掉。</summary>
        IEnumerator Enter(LocationDefinition definition)
        {
            if (_root.Location != null && _root.Location.Id == definition.id) yield break;
            Assert.IsTrue(_root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 20f;
            yield return null;
            while (_root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(_root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
            yield return null;
            yield return null;
        }

        /// <summary>一個地點的坐姿結果。</summary>
        sealed class SeatedResult
        {
            public string Place;
            public List<Sweep.Sample> Samples = new List<Sweep.Sample>();
            public List<Sweep.Sample> Control = new List<Sweep.Sample>();
            /// <summary>診斷（只有完整格點、第一個地點做）：第一位受測者同一格，照常、上衣下擺關掉、裙腰滾帶關掉。</summary>
            public List<Sweep.Sample> Baseline, HemOff, WaistbandOff;
        }

        /// <summary>
        /// 掃目前地點裡坐著的受測者（測試的整車要已經排好、不合併網格）。
        /// 第一位另外掃對照組（裙子關掉）；diagnose 時再掃兩次診斷（上衣下擺關掉、裙腰滾帶關掉）。
        /// </summary>
        IEnumerator SweepSeated(List<CharacterBody> subjects, bool full, bool diagnose, SeatedResult result, StringBuilder subjectLines)
        {
            float[] td = full ? Sweep.SitDistances : Sweep.QuickSitDistances, ta = full ? Sweep.SitAzimuths : Sweep.QuickSitAzimuths,
                th = full ? Sweep.SitHeights : Sweep.QuickSitHeights;
            float[] phases = full ? new[] { 0.25f, 0.75f } : new[] { 0.3f };
            for (int i = 0; i < subjects.Count; i++)
            {
                CharacterBody subject = subjects[i];
                Solo(subject);
                Sweep.Marking marking = Sweep.Mark(subject);
                _markings.Add(marking);
                subjectLines.AppendLine($"   坐（{result.Place}）：" + Sweep.Describe(subject));
                var withouts = new Dictionary<int, byte[]>();
                yield return Freeze(subject, CharacterAnimatorIds.SitIdle, phases[0]);
                Sweep.Rig rig = Sweep.Rig.Of(subject); // 每一格都用同一組鏡頭位置（「沒有她」的畫面才能重複用）
                List<Sweep.Sample> last = null;
                foreach (float phase in phases)
                {
                    yield return Freeze(subject, CharacterAnimatorIds.SitIdle, phase);
                    last = new List<Sweep.Sample>();
                    yield return Sweep.Sweep(_camera, marking, rig, result.Place, $"坐 t={phase:F2}", td, ta, th, _guard, withouts, last);
                    result.Samples.AddRange(last);
                }
                if (i == 0)
                {
                    foreach (SkinnedMeshRenderer r in marking.Skirt) r.enabled = false;
                    yield return Sweep.Sweep(_camera, marking, rig, result.Place, "坐・裙子關掉", td, ta, th, null, withouts, result.Control);
                    foreach (SkinnedMeshRenderer r in marking.Skirt) r.enabled = true;
                    if (diagnose)
                    {
                        // 診斷：腰那一塊是被誰蓋住的？（「沒有她」的畫面照樣可以重複用：關掉的是她身上的東西）
                        result.Baseline = last;
                        result.HemOff = new List<Sweep.Sample>();
                        result.WaistbandOff = new List<Sweep.Sample>();
                        foreach (SkinnedMeshRenderer r in marking.Hem) r.enabled = false;
                        yield return Sweep.Sweep(_camera, marking, rig, result.Place, "坐・上衣下擺關掉", td, ta, th, _guard, withouts, result.HemOff);
                        foreach (SkinnedMeshRenderer r in marking.Hem) r.enabled = true;
                        foreach (SkinnedMeshRenderer r in marking.Waistband) r.enabled = false;
                        yield return Sweep.Sweep(_camera, marking, rig, result.Place, "坐・裙腰滾帶關掉", td, ta, th, _guard, withouts, result.WaistbandOff);
                        foreach (SkinnedMeshRenderer r in marking.Waistband) r.enabled = true;
                    }
                }
                marking.Restore();
            }
        }

        IEnumerator RunSweep(string outfitId, bool full, StringBuilder report)
        {
            PassengerCrowd crowd = _root.Passengers;
            PassengerMasterEntry entry = _root.Content.passengerCatalog.Find(outfitId);
            string firstPlace = _root.Location.Definition != null ? _root.Location.Definition.displayName : _root.Location.Id;

            // ---- 1) 上場時的樣子（合併網格）：先畫幾張不標記的，等一下和不合併的比 ----
            _car = OpenCar(outfitId, onlyThisOutfit: true, merge: true);
            Assert.IsNotEmpty(_car.Wearers, $"{outfitId}：排不出穿這套裙裝的乘客");
            Assert.AreEqual(crowd.Count, _car.Wearers.Count, "整車都穿受測的那一套");
            string sha = _car.FileSha256;
            yield return null;
            yield return null;
            List<CharacterBody> standing = Sweep.PickStanding(_car), seated = Sweep.PickSeated(_car);
            Assert.IsNotEmpty(standing, "要有站著的受測者");
            Assert.IsNotEmpty(seated, "要有坐著的受測者");
            List<int> standIndex = standing.Select(p => IndexOf(crowd, p)).ToList(), seatIndex = seated.Select(p => IndexOf(crowd, p)).ToList();
            List<string> standKey = standing.Select(Sweep.Describe).ToList(), seatKey = seated.Select(Sweep.Describe).ToList();
            foreach (SkinnedMeshRenderer r in standing[0].GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Assert.IsFalse(Sweep.LiningKeywords.Any(k => r.name.Contains(k)), "合併之後認不出內層的網格（所以標記要用不合併的）");
            var mergedShots = new List<Shot>();
            yield return TakeShots(standing[0], seated[0], mergedShots);
            Sweep.Close(_car);
            _car = null;
            yield return null;

            // ---- 2) 不合併（認得出內層的網格）：同樣的人、同樣的角度，畫出來要一樣 ----
            _car = OpenCar(outfitId, onlyThisOutfit: true, merge: false);
            yield return null;
            yield return null;
            standing = standIndex.Select(i => crowd.Passengers[i]).ToList();
            seated = seatIndex.Select(i => crowd.Passengers[i]).ToList();
            CollectionAssert.AreEqual(standKey, standing.Select(Sweep.Describe).ToList(), "兩次排出來要是同一批人（站）");
            CollectionAssert.AreEqual(seatKey, seated.Select(Sweep.Describe).ToList(), "兩次排出來要是同一批人（坐）");
            var plainShots = new List<Shot>();
            yield return TakeShots(standing[0], seated[0], plainShots);
            Assert.AreEqual(mergedShots.Count, plainShots.Count);
            var equal = new StringBuilder();
            for (int i = 0; i < mergedShots.Count; i++)
            {
                // 只比「有她」的地方（有她、沒有她兩張不一樣的像素）：背景裡會動的東西不算
                int body = 0, different = 0;
                for (int k = 0; k < mergedShots[i].With.Length; k++)
                {
                    bool here = Differs(mergedShots[i].With[k], mergedShots[i].Without[k]) || Differs(plainShots[i].With[k], plainShots[i].Without[k]);
                    if (!here) continue;
                    body++;
                    if (Differs(mergedShots[i].With[k], plainShots[i].With[k])) different++;
                }
                equal.Append($"第 {i + 1} 張 {different}／{body}；");
                Assert.Greater(body, Sweep.Size * Sweep.Size / 60, $"第 {i + 1} 張：畫面裡要看得到她");
                Assert.LessOrEqual(different, Mathf.Max(8, body / 100), $"第 {i + 1} 張：合併網格前後，低角度畫出來要一樣（{different}／{body} 個像素不同）");
            }

            // ---- 3) 標記、掃 ----
            var standSamples = new List<Sweep.Sample>();
            var standControl = new List<Sweep.Sample>();
            var seatedResults = new List<SeatedResult>();
            var skipped = new List<string>();
            var subjects = new StringBuilder();
            float[] sd = full ? Sweep.StandDistances : Sweep.QuickStandDistances, sa = full ? Sweep.StandAzimuths : Sweep.QuickStandAzimuths,
                sh = full ? Sweep.StandHeights : Sweep.QuickStandHeights;
            float[] standPhases = full ? new[] { 0f, 0.5f } : new[] { 0.3f };
            // 縮小的格點：站姿用縮放最大的那位（裙襬離地最高）、坐姿用膝蓋開最大的那位
            List<CharacterBody> standSubjects = full ? standing : new List<CharacterBody> { standing[standing.Count > 1 ? 1 : 0] };
            var timer = System.Diagnostics.Stopwatch.StartNew();
            string triangles = "";

            // 站姿：移到空地單獨畫，和地點無關，掃一次就好
            for (int i = 0; i < standSubjects.Count; i++)
            {
                CharacterBody subject = standSubjects[i];
                Vector3 home = subject.transform.position;
                subject.transform.position = Sweep.LonePlace;
                Solo(subject);
                Sweep.Marking marking = Sweep.Mark(subject);
                _markings.Add(marking);
                triangles = $"骨盆 {marking.PelvisTriangles}、腰 {marking.WaistTriangles}、大腿 {marking.ThighTriangles}、不標 {marking.PlainTriangles} 個三角形";
                Assert.Greater(marking.PelvisTriangles, 100, "骨盆那一塊要標得到");
                Assert.Greater(marking.WaistTriangles, 0, "腰那一塊要標得到");
                Assert.Greater(marking.ThighTriangles, 0, "大腿那一塊要標得到");
                subjects.AppendLine("   站：" + Sweep.Describe(subject));
                foreach (float phase in standPhases)
                {
                    yield return Freeze(subject, CharacterAnimatorIds.StandIdle, phase);
                    yield return Sweep.Sweep(_camera, marking, Sweep.Rig.Of(subject), "空地", $"站 t={phase:F2}", sd, sa, sh, _guard, null, standSamples);
                }
                if (i == 0)
                {
                    foreach (SkinnedMeshRenderer r in marking.Skirt) r.enabled = false;
                    yield return Sweep.Sweep(_camera, marking, Sweep.Rig.Of(subject), "空地", "站・裙子關掉", sd, sa, sh, null, null, standControl);
                    foreach (SkinnedMeshRenderer r in marking.Skirt) r.enabled = true;
                }
                marking.Restore();
                subject.transform.position = home;
            }

            // 坐姿：每個有乘客、有座位的地點都掃（車廂的長椅、月台的長椅……），從開機的地點開始
            var firstResult = new SeatedResult { Place = firstPlace };
            seatedResults.Add(firstResult);
            yield return SweepSeated(full ? seated : new List<CharacterBody> { seated[0] }, full, diagnose: full, firstResult, subjects);
            Sweep.Close(_car);
            _car = null;
            LocationDefinition start = _root.Location.Definition;
            foreach (LocationDefinition definition in _root.Content.locations)
            {
                if (definition == null || definition == start || !definition.hasPassengers || definition.privacy == LocationPrivacy.Private) continue;
                yield return Enter(definition);
                _car = OpenCar(outfitId, onlyThisOutfit: true, merge: false);
                yield return null;
                yield return null;
                List<CharacterBody> sitters = Sweep.PickSeated(_car);
                if (sitters.Count == 0) skipped.Add(definition.displayName);
                else
                {
                    var there = new SeatedResult { Place = definition.displayName };
                    seatedResults.Add(there);
                    yield return SweepSeated(full ? sitters : new List<CharacterBody> { sitters[0] }, full, diagnose: false, there, subjects);
                }
                Sweep.Close(_car);
                _car = null;
            }
            timer.Stop();
            var all = new List<Sweep.Sample>(standSamples);
            foreach (SeatedResult r in seatedResults) all.AddRange(r.Samples);

            var text = new StringBuilder();
            text.AppendLine($"# 裙裝乘客的 R16 低角度檢查：{outfitId}（{entry.displayName}）｜{(full ? "完整格點" : "縮小格點")}｜{System.DateTime.Now:yyyy-MM-dd HH:mm}");
            text.AppendLine($"檔案 {entry.vrmFile}：SHA-256 {sha}（目錄記的：{(string.IsNullOrEmpty(entry.r16VerifiedSha256) ? "還沒有" : entry.r16VerifiedSha256)}；r16Verified = {entry.r16Verified}）");
            text.AppendLine($"鏡頭：近裁切 {Sweep.Near}、視角 {Sweep.Fov} 度、{Sweep.Size}×{Sweep.Size}；只數像素，不存圖、不看圖。共 {all.Count} 個角度，{timer.Elapsed.TotalSeconds:F0} 秒");
            text.AppendLine($"標記（每位受測者一樣）：{triangles}");
            text.AppendLine("受測者（走真的乘客流程生出來的）：");
            text.Append(subjects);
            if (skipped.Count > 0) text.AppendLine($"沒有乘客會坐的座位、所以沒有坐姿可掃的地點：{string.Join("、", skipped)}");
            text.AppendLine($"合併網格前後低角度畫出來一樣（不同的像素／她佔的像素）：{equal}");
            text.Append(Sweep.Summarize("站姿（單獨畫，沒有東西擋）", standSamples));
            text.AppendLine(Sweep.SummarizeControl("站姿", standControl, out float standShare));
            float sitShare = 1f;
            foreach (SeatedResult r in seatedResults)
            {
                text.Append(Sweep.Summarize($"坐姿・{r.Place}（在座位上，其他人不畫；掃一整圈）", r.Samples));
                text.AppendLine(Sweep.SummarizeControl($"坐姿・{r.Place}", r.Control, out float share));
                sitShare = Mathf.Min(sitShare, share);
                if (r.Baseline != null)
                {
                    text.AppendLine($"## 診斷・{r.Place}（第一位受測者、同一格，套用 VR 的保護之後）：腰那一塊是被誰蓋住的");
                    text.AppendLine(Sweep.WaistLine("照常", r.Baseline));
                    text.AppendLine(Sweep.WaistLine("上衣的下擺關掉", r.HemOff));
                    text.AppendLine(Sweep.WaistLine("裙腰的滾帶關掉", r.WaistbandOff));
                }
            }
            int desktopHits = all.Count(s => s.Desktop && s.Open.Core > 0);
            int guardedHits = all.Count(s => s.Guarded.Core > 0);
            int desktopPelvis = all.Count(s => s.Desktop && s.Open.Pelvis > 0), guardedPelvis = all.Count(s => s.Guarded.Pelvis > 0);
            int desktopWaist = all.Count(s => s.Desktop && s.Open.Waist > 0), guardedWaist = all.Count(s => s.Guarded.Waist > 0);
            bool controlOk = standShare >= 0.8f && sitShare >= 0.3f;
            bool passes = desktopHits == 0 && guardedHits == 0 && controlOk;
            text.AppendLine($"# 結論：對照組{(controlOk ? "數得到" : "數不到（標記可能有問題）")}");
            text.AppendLine($"#   裙底（骨盆那一塊）：桌面的高度 {desktopPelvis} 個角度、套用 VR 的保護之後 {guardedPelvis} 個角度 → {(desktopPelvis == 0 && guardedPelvis == 0 ? "看不到" : "看得到")}");
            text.AppendLine($"#   腰際（內層最上面 4 cm）：桌面的高度 {desktopWaist} 個角度、套用 VR 的保護之後 {guardedWaist} 個角度 → {(desktopWaist == 0 && guardedWaist == 0 ? "看不到" : "看得到")}");
            text.AppendLine($"#   整體（事先定的：兩塊都要 0）→ {(passes ? "通過" : "沒有通過")}");
            string summary = text.ToString();
            Debug.Log(summary);
            if (report != null)
            {
                report.Append(summary);
                string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, $"passenger-skirt-r16-{outfitId}.txt"), summary, Encoding.UTF8);
            }

            // 對照組：裙子關掉的話要數得到（不然上面的 0 可能只是標記沒標到、著色程式沒編好）
            Assert.GreaterOrEqual(standShare, 0.8f, "對照組（站姿、裙子關掉）數不到骨盆：標記可能沒標到\n" + summary);
            Assert.GreaterOrEqual(sitShare, 0.3f, "對照組（坐姿、裙子關掉）數不到骨盆：標記可能沒標到\n" + summary);
            // 目錄還沒打勾的裙裝：不會上場，這裡只把結果列出來（上面的 Debug.Log 和報告），不算測試失敗
            if (!entry.r16Verified) yield break;
            // 打勾的裙裝一定要過。「通過」的定義見 PassengerSkirtSweep
            Assert.AreEqual(0, desktopHits, "桌面到得了的高度看得到裙子底下的內層（模型要修，VR 的保護救不了桌面）\n" + summary);
            Assert.AreEqual(0, guardedHits, "套用 VR 的保護之後還看得到裙子底下的內層（裙裝乘客的保護範圍不夠）\n" + summary);
            // 而且打勾的那個檔，要就是磁碟上這一個
            Assert.AreEqual(sha, entry.r16VerifiedSha256,
                $"{entry.vrmFile} 不是目錄記的那個檔（這套裙裝現在不會上場）。這次的檢查有通過：先跑完整格點，再把目錄的 r16VerifiedSha256 換成新的\n" + summary);
        }

        static int IndexOf(PassengerCrowd crowd, CharacterBody p)
        {
            for (int i = 0; i < crowd.Passengers.Count; i++)
                if (crowd.Passengers[i] == p) return i;
            return -1;
        }

        // ================================================================ VR 的保護

        static Vector3 Knee(CharacterBody p) => p.Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg).position;

        static bool AllOff(CharacterBody p) => p.GetComponentsInChildren<Renderer>(true).All(r => r.forceRenderingOff);
        static bool AllOn(CharacterBody p) => p.GetComponentsInChildren<Renderer>(true).All(r => !r.forceRenderingOff);

        /// <summary>
        /// 頭貼到穿裙子的乘客腿邊：她整個不畫（身上每一個 Renderer）；同樣貼到穿褲子的乘客腿邊：不管。
        /// 邊界上不會一閃一閃（進到範圍裡才不畫，退到 10 cm 外才回來）；乘客重排時藏著的人不出錯；放手之後全部回來。
        /// </summary>
        [UnityTest]
        public IEnumerator Guard_HidesOnlySkirtPassengers_NearTheHead_AndBringsThemBack()
        {
            yield return Boot();
            RequireMasters();
            PrepareTools();
            string id = SkirtIds()[0];
            _car = OpenCar(id, onlyThisOutfit: false, merge: true);
            PassengerCrowd crowd = _root.Passengers;
            yield return null;
            yield return null;
            Assert.IsNotEmpty(_car.Wearers, "要有穿裙子的乘客");
            foreach (CharacterBody p in crowd.Passengers)
            {
                var presence = p.GetComponent<PassengerPresence>();
                Assert.AreEqual(presence.MasterId == id, presence.Skirt, $"{p.name}：只有穿裙裝的乘客帶「裙裝」的旗標");
            }
            CharacterBody skirt = _car.Wearers.FirstOrDefault(p => !p.IsSeated) ?? _car.Wearers[0];
            CharacterBody trousers = crowd.Passengers.Where(p => !p.GetComponent<PassengerPresence>().Skirt)
                .OrderByDescending(p => Vector3.Distance(p.transform.position, skirt.transform.position)).First();
            Vector3 far = Sweep.LonePlace + Vector3.up * 1.5f;
            Vector3 atHerLegs = Knee(skirt) + skirt.transform.forward * 0.15f;

            _guard.Check(crowd.Passengers, far);
            Assert.AreEqual(0, _guard.HiddenCount, "平常：誰都不藏");

            _guard.Check(crowd.Passengers, atHerLegs);
            Assert.IsTrue(_guard.IsHidden(skirt), "頭貼到穿裙子的乘客腿邊：她不畫");
            Assert.IsTrue(AllOff(skirt), "她身上每一個東西都不畫");
            foreach (CharacterBody p in crowd.Passengers)
                if (!p.GetComponent<PassengerPresence>().Skirt) Assert.IsTrue(AllOn(p), $"{p.name}：穿褲子的乘客照常畫");

            _guard.Check(crowd.Passengers, Knee(trousers) + trousers.transform.forward * 0.15f);
            Assert.IsFalse(_guard.IsHidden(trousers), "頭貼到穿褲子的乘客腿邊：不管");
            Assert.IsTrue(AllOn(trousers));
            Assert.IsFalse(_guard.IsHidden(skirt), "頭離開了：穿裙子的那位回來");
            Assert.IsTrue(AllOn(skirt));

            // 邊界：範圍外面 10 cm 以內
            var volume = new CharacterBodyVolume(skirt.transform, skirt.Animator);
            volume.Refresh();
            Vector3 edge = Vector3.zero, outside = Vector3.zero;
            bool foundEdge = false, foundOutside = false;
            for (float x = 0.05f; x < 1.5f && !foundOutside; x += 0.01f)
            {
                Vector3 p = Knee(skirt) + skirt.transform.forward * x;
                if (VrBodyClipGuard.InsideZone(volume, p)) continue;
                if (VrBodyClipGuard.TargetFade(volume, p) > 0f)
                {
                    if (!foundEdge) edge = p;
                    foundEdge = true;
                }
                else
                {
                    outside = p;
                    foundOutside = true;
                }
            }
            Assert.IsTrue(foundEdge && foundOutside, "找得到範圍邊上和範圍外面的點");
            Assert.IsFalse(VrPassengerClipGuard.ShouldHide(volume, edge));
            Assert.IsTrue(VrPassengerClipGuard.ShouldStayHidden(volume, edge));
            _guard.Release();
            _guard.Check(crowd.Passengers, edge);
            Assert.IsFalse(_guard.IsHidden(skirt), "從外面靠近、還在邊上：照常畫");
            _guard.Check(crowd.Passengers, atHerLegs);
            Assert.IsTrue(_guard.IsHidden(skirt), "進到範圍裡：不畫");
            _guard.Check(crowd.Passengers, edge);
            Assert.IsTrue(_guard.IsHidden(skirt), "退到邊上：先不回來（不會一閃一閃）");
            _guard.Check(crowd.Passengers, outside);
            Assert.IsFalse(_guard.IsHidden(skirt), "退到 10 cm 外：回來");
            Assert.IsTrue(AllOn(skirt));

            // 藏著的時候乘客重排（換地點、換人數）：舊的人刪掉了，不出錯；新的人照常畫
            _guard.Check(crowd.Passengers, atHerLegs);
            Assert.IsTrue(_guard.IsHidden(skirt));
            crowd.Populate(_root.Location, PassengerDensity.Some, _root.State.Seed, _root.State.Clock.Day + 1);
            yield return null;
            _guard.Check(crowd.Passengers, far);
            Assert.AreEqual(0, _guard.HiddenCount);
            foreach (CharacterBody p in crowd.Passengers) Assert.IsTrue(AllOn(p), $"{p.name}：重排之後照常畫");

            // 放手（元件關掉、切回桌面）：藏著的全部回來
            CharacterBody again = crowd.Passengers.FirstOrDefault(p => p.GetComponent<PassengerPresence>().Skirt);
            Assert.IsNotNull(again, "重排之後還有穿裙子的乘客");
            yield return null;
            _guard.Check(crowd.Passengers, Knee(again) + again.transform.forward * 0.15f);
            Assert.IsTrue(_guard.IsHidden(again));
            _guard.Release();
            Assert.IsFalse(_guard.IsHidden(again));
            Assert.IsTrue(AllOn(again), "放手之後她回來");
        }

        /// <summary>
        /// 真的 VR 玩家（假的 XR）：頭盔伸到穿裙子的乘客腿邊，下一幀她就不畫；按 F12 換回桌面，場上每一位乘客都照常畫。
        /// </summary>
        [UnityTest]
        public IEnumerator InVr_HeadAtASkirtPassengersLegs_HidesHer_AndTheDesktopBringsHerBack()
        {
            _vr = true;
            VrTestUtil.UseDefaultComfort();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            var session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(session);
            _root = VrTestUtil.Root();
            var rig = (VrPlayerRig)_root.Rig;
            RequireMasters();
            Assert.IsNotNull(rig.PassengerClipGuard, "VR 的玩家帶著裙裝乘客的保護");
            string id = SkirtIds()[0];
            _car = OpenCar(id, onlyThisOutfit: true, merge: true);
            VrTestUtil.TakeOverPoses(rig);
            Transform head = rig.Camera.transform;
            head.position = new Vector3(0f, 1.6f, 0f) + Sweep.LonePlace;
            yield return null;
            yield return null;
            Assert.AreEqual(0, rig.PassengerClipGuard.HiddenCount, "頭離大家很遠：誰都不藏");

            CharacterBody skirt = _car.Wearers.FirstOrDefault(p => !p.IsSeated) ?? _car.Wearers[0];
            head.position = Knee(skirt) + skirt.transform.forward * 0.15f;
            yield return null;
            Assert.IsTrue(rig.PassengerClipGuard.IsHidden(skirt), "頭盔伸到她腿邊：她不畫");
            Assert.IsTrue(AllOff(skirt));

            Assert.IsTrue(_root.TryTogglePlayerMode(out string why), why);
            yield return null;
            yield return null;
            Assert.IsFalse(_root.IsVr);
            Assert.Greater(_root.Passengers.Count, 0);
            foreach (CharacterBody p in _root.Passengers.Passengers)
                if (p != null) Assert.IsTrue(AllOn(p), $"{p.name}：換回桌面之後照常畫");
            VrTestUtil.AssertXrNotStarted("裙裝乘客的 VR 測試");
        }

        // ================================================================ 換檔防呆

        /// <summary>
        /// 裙裝通過檢查的是「某一個檔」：目錄記的 SHA-256 和磁碟上的檔一樣才上場。
        /// 不一樣（例如模型檔被新版蓋掉）時這套裙裝不上場，她的臉和頭髮照樣借給別的衣服。
        /// </summary>
        [UnityTest]
        public IEnumerator SkirtOutfit_IsUsedOnlyWithTheVerifiedFile()
        {
            yield return Boot();
            RequireMasters();
            string id = SkirtIds()[0];
            _car = OpenCar(id, onlyThisOutfit: false, merge: true);
            PassengerCrowd crowd = _root.Passengers;
            PassengerTemplate template = PassengerModelBank.LoadedTemplates.First(t => t.Id == id);
            Assert.AreEqual(_car.FileSha256, template.FileSha256, "載入時算了這個檔的 SHA-256");
            Assert.IsTrue(PassengerCatalog.IsSha256(template.FileSha256));
            Assert.IsTrue(template.OutfitUsable, "目錄記的就是這個檔：上場");
            Assert.IsNotEmpty(_car.Wearers, "有人穿這套裙裝");
            foreach (PassengerTemplate t in PassengerModelBank.LoadedTemplates)
                if (!t.Entry.skirt) Assert.IsNull(t.FileSha256, $"{t.Id}：不是裙裝，不用算");

            // 目錄記的是別的檔
            _car.Copy.Find(id).r16VerifiedSha256 = new string('0', 64);
            crowd.Clear();
            PassengerModelBank.Unload();
            LogAssert.Expect(LogType.Warning, new Regex("不是同一個檔"));
            crowd.Init(_car.Model, _car.Controller, _car.Copy);
            crowd.Populate(_root.Location, PassengerDensity.Crowded, _root.State.Seed, _root.State.Clock.Day);
            template = PassengerModelBank.LoadedTemplates.First(t => t.Id == id);
            Assert.IsFalse(template.OutfitUsable, "不是通過檢查的那個檔：這套裙裝不上場");
            Assert.IsTrue(template.Entry.Usable, "（目錄上還是打勾的；擋下來的是載入時的比對）");
            Assert.IsTrue(crowd.UsingMasters);
            Assert.Greater(crowd.Count, 20);
            bool lent = false;
            foreach (CharacterBody p in crowd.Passengers)
            {
                var presence = p.GetComponent<PassengerPresence>();
                Assert.AreNotEqual(id, presence.MasterId, $"{p.name}：不能穿沒有通過檢查的裙裝");
                Assert.IsFalse(presence.Skirt);
                lent |= presence.HairId == id || presence.FaceId == id;
            }
            Assert.IsTrue(lent, "她的臉和頭髮照樣借給別的衣服");
        }
    }
}
