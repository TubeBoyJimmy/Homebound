using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Passengers;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 乘客母版（2026-12-07，docs/passenger-integration-plan.md 的 P1）：有模型檔時乘客是母版的複製品，
    /// 全部來自目錄、是成年人的身高（R1–R3）、裙裝沒過 R16 的檢查不上場、坐下時臀部貼座面而且腳在地上、
    /// 誰坐哪裡和用人偶時一模一樣、母版每個 Play 階段只載入一次。
    /// 這台電腦沒有模型檔（StreamingAssets/Characters/Passengers/*.vrm 不進版本控制）時，需要母版的測試標成「未執行」。
    /// </summary>
    public class M5PassengerMasterPlayTests
    {
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();

        IEnumerator Boot(PassengerDensity? density, bool mannequins = false)
        {
            PassengerCrowd.DensityOverride = density;
            PassengerModelBank.ForceFallback = mannequins;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            PassengerModelBank.ForceFallback = false;
        }

        void RequireMasters()
        {
            if (PassengerModelBank.LoadedTemplates.Count == 0)
                Assert.Inconclusive("這台電腦沒有乘客母版的模型檔（StreamingAssets/Characters/Passengers），這個測試沒有執行");
        }

        [UnityTest]
        public IEnumerator Masters_AreAdultCommuters_FromTheCatalog()
        {
            yield return Boot(PassengerDensity.Crowded);
            RequireMasters();
            PassengerCrowd crowd = Root.Passengers;
            Assert.IsTrue(crowd.UsingMasters, "有模型檔時乘客用母版");
            PassengerCatalog catalog = Root.Content.passengerCatalog;
            Assert.IsNotNull(catalog, "內容清單要指定乘客目錄");
            var used = new HashSet<string>();
            var sexes = new HashSet<PassengerSex>();
            foreach (CharacterBody p in crowd.Passengers)
            {
                var presence = p.GetComponent<PassengerPresence>();
                Assert.IsNotNull(presence.MasterId, "每位乘客都記下用的是哪個母版");
                PassengerMasterEntry entry = catalog.masters.FirstOrDefault(m => m.id == presence.MasterId);
                Assert.IsNotNull(entry, $"母版 {presence.MasterId} 要在目錄裡");
                Assert.IsTrue(entry.Usable, $"{entry.id} 要是可以上場的母版");
                Assert.IsTrue(!entry.skirt || entry.r16Verified, $"{entry.id}：裙裝沒有通過 R16 的檢查不能上場");
                Assert.GreaterOrEqual(entry.minAge, PassengerCatalog.MinimumAge, $"{entry.id}：全員成年（R1–R3）");
                PassengerModelBank.HeightRange(entry.sex, out float min, out float max);
                Assert.GreaterOrEqual(presence.Height, min - 1e-3f, $"{entry.id}：身高在成年人的範圍裡（R1–R3）");
                Assert.LessOrEqual(presence.Height, max + 1e-3f, $"{entry.id}：身高在成年人的範圍裡（R1–R3）");
                Assert.IsEmpty(p.GetComponentsInChildren<UniVRM10.Vrm10Instance>(true), "乘客身上不帶 UniVRM 每幀處理表情、視線的元件");
                Assert.IsEmpty(p.GetComponentsInChildren<UniGLTF.RuntimeGltfInstance>(true), "乘客不是資源的主人：刪掉乘客不能把共用的網格、貼圖一起刪掉");
                Assert.IsFalse(p.PublicModesty, "乘客不用通勤包和深色布料");
                used.Add(entry.id);
                sexes.Add(entry.sex);
            }
            Assert.GreaterOrEqual(used.Count, 2, "擁擠的車廂裡不會只有一種母版");
            Assert.AreEqual(2, sexes.Count, "男女都有");

            // 刪掉乘客之後，母版的網格還在（再排一次照樣畫得出來）
            crowd.Populate(Root.Location, PassengerDensity.Few, Root.State.Seed, Root.State.Clock.Day);
            yield return null;
            foreach (CharacterBody p in crowd.Passengers)
                foreach (SkinnedMeshRenderer r in p.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    Assert.IsNotNull(r.sharedMesh, "重排之後乘客的網格還在");
                    Assert.IsTrue(r.sharedMaterials.All(m => m != null), "重排之後乘客的材質還在");
                }

            // 女主角的坐法不變（臀部貼座面的修正只給乘客）
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            if (heroine != null && heroine.Body != null) Assert.IsFalse(heroine.Body.SeatHipsOnSurface, "女主角照原本的坐法（R16 的檢查是照這個坐法做的）");
        }

        [UnityTest]
        public IEnumerator Masters_RecordedHeight_MatchesTheMesh()
        {
            yield return Boot(PassengerDensity.Crowded);
            RequireMasters();
            var standing = Root.Passengers.Passengers.Where(p => !p.IsSeated)
                .GroupBy(p => p.GetComponent<PassengerPresence>().MasterId).Select(g => g.First()).ToList();
            Assert.IsNotEmpty(standing);
            foreach (CharacterBody p in standing) p.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            for (int i = 0; i < 10; i++) yield return null;
            var baked = new Mesh();
            var vertices = new List<Vector3>();
            foreach (CharacterBody p in standing)
            {
                float top = float.NegativeInfinity;
                foreach (SkinnedMeshRenderer r in p.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    r.BakeMesh(baked, true);
                    baked.GetVertices(vertices);
                    Matrix4x4 toWorld = r.transform.localToWorldMatrix;
                    foreach (Vector3 v in vertices) top = Mathf.Max(top, toWorld.MultiplyPoint3x4(v).y);
                }
                // 待機動作會讓頭上下動不到 1 公分
                Assert.AreEqual(PassengerCrowd.HeightOf(p), top - p.transform.position.y, 0.03f,
                    $"{p.name}：記下的身高要和畫出來的一樣（縮放 {p.transform.localScale.y:F3}）");
            }
            Object.Destroy(baked);
        }

        [UnityTest]
        public IEnumerator Masters_SitOnTheSeat_WithFeetOnTheFloor()
        {
            yield return Boot(PassengerDensity.Crowded);
            RequireMasters();
            List<CharacterBody> seated = Root.Passengers.Passengers.Where(p => p.IsSeated).ToList();
            Assert.IsNotEmpty(seated);
            foreach (CharacterBody p in seated) p.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // 等動畫和腳的 IK 生效
            for (int i = 0; i < 30; i++) yield return null;
            float deepest = 0f;
            foreach (CharacterBody p in seated)
            {
                Animator a = p.Animator;
                float hips = a.GetBoneTransform(HumanBodyBones.Hips).position.y - p.Seat.SurfaceHeight;
                Assert.AreEqual(CharacterBody.HipsAboveSeat, hips, 0.012f, $"{p.name}：臀部貼著座面（不是坐在座位前緣）");
                float floor = p.Seat.SitPosition.y;
                float scale = p.transform.lossyScale.y;
                foreach (HumanBodyBones foot in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                {
                    float ankle = (a.GetBoneTransform(foot).position.y - floor) / scale;
                    Assert.Greater(ankle, 0.07f, $"{p.name}：腳沒有沉進地板（腳踝離地 {ankle:F3} m）");
                    Assert.Less(ankle, 0.16f, $"{p.name}：腳沒有懸空（腳踝離地 {ankle:F3} m）");
                }
                deepest = Mathf.Max(deepest, floor - p.transform.position.y);
            }
            Assert.Greater(deepest, 0.03f, "至少有一位腿比較長的乘客，根節點放到地板以下才坐得到座面（沒有的話這個測試沒有測到修正）");
        }

        /// <summary>
        /// 站著的乘客用放鬆的站姿（2026-12-07）：兩腳沒有張開、腳在地上、手垂在身體兩側、手指不是握拳；
        /// 用的是「角色共用的 Animator 換掉待機片段」的版本，共用的 Animator 本身沒有改。
        /// </summary>
        [UnityTest]
        public IEnumerator StandingMasters_StandRelaxed_NotInTheFightingIdle()
        {
            yield return Boot(PassengerDensity.Crowded);
            RequireMasters();
            List<CharacterBody> standing = Root.Passengers.Passengers.Where(p => !p.IsSeated).ToList();
            Assert.IsNotEmpty(standing);
            foreach (CharacterBody p in standing) p.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            for (int i = 0; i < 10; i++) yield return null;
            RuntimeAnimatorController shared = null;
            var poses = new HashSet<string>();
            foreach (CharacterBody p in standing)
            {
                Animator a = p.Animator;
                var overridden = a.runtimeAnimatorController as AnimatorOverrideController;
                Assert.IsNotNull(overridden, $"{p.name}：站姿是用 AnimatorOverrideController 換的");
                shared = shared != null ? shared : overridden.runtimeAnimatorController;
                Assert.AreSame(shared, overridden.runtimeAnimatorController, "底下都是同一個角色共用的 Animator");
                poses.Add(overridden.name);
                float scale = p.transform.lossyScale.y;
                Transform lf = a.GetBoneTransform(HumanBodyBones.LeftFoot), rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
                Vector3 between = lf.position - rf.position;
                between.y = 0f;
                Assert.Less(between.magnitude / scale, 0.26f, $"{p.name}：兩腳沒有張開（原本的待機是 0.32–0.35 m）");
                foreach (Transform foot in new[] { lf, rf })
                {
                    float ankle = (foot.position.y - p.transform.position.y) / scale;
                    Assert.Greater(ankle, 0.08f, $"{p.name}：腳沒有沉進地板");
                    Assert.Less(ankle, 0.15f, $"{p.name}：腳沒有懸空");
                }
                Transform hips = a.GetBoneTransform(HumanBodyBones.Hips);
                foreach (HumanBodyBones hand in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                {
                    Transform h = a.GetBoneTransform(hand);
                    Assert.Less(h.position.y, hips.position.y + 0.02f * scale, $"{p.name}：手垂在身體兩側（不高過臀部）");
                }
            }
            Assert.GreaterOrEqual(poses.Count, 3, "擁擠的車廂裡站姿不只一種");

            // 手指放鬆：指尖離手腕比握拳時遠（握拳時食指指尖收到手掌裡）
            CharacterBody one = standing[0];
            Transform wrist = one.Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform tip = one.Animator.GetBoneTransform(HumanBodyBones.LeftIndexDistal);
            Transform knuckle = one.Animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            if (tip != null && knuckle != null)
                Assert.Greater(Vector3.Distance(wrist.position, tip.position), Vector3.Distance(wrist.position, knuckle.position) * 1.25f,
                    "手指是放鬆伸開的，不是握拳");

            // 女主角有她自己的換片段設定（2026-12-08 起她也是放鬆的站姿）：底下是同一個共用的 Animator，
            // 而且不是乘客的那幾份——乘客換站姿不會動到她，她換站姿也不會動到乘客
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            if (heroine != null && heroine.Body != null && !heroine.IsPlaceholder)
            {
                var hers = heroine.Body.Animator.runtimeAnimatorController as AnimatorOverrideController;
                Assert.IsNotNull(hers, "女主角用她自己的換片段設定");
                Assert.AreSame(shared, hers.runtimeAnimatorController, "她底下也是同一個共用的 Animator");
                foreach (CharacterBody p in standing)
                    Assert.AreNotSame(hers, p.Animator.runtimeAnimatorController, $"{p.name}：乘客用的不是女主角那一份");
            }
            Assert.IsNotInstanceOf<AnimatorOverrideController>(shared, "乘客底下是共用的 Animator 本身，不是誰換過片段的版本");
        }

        /// <summary>
        /// 合併網格（2026-12-07）：每位乘客最多三個蒙皮網格（臉、頭髮、身體和衣服）；
        /// 和不合併比，三角形一個不少、畫出來一樣（同一個母版、同一個姿勢，各畫一張比像素）。
        /// </summary>
        [UnityTest]
        public IEnumerator MergedMeshes_AreThreePerPassenger_AndLookTheSame()
        {
            yield return Boot(PassengerDensity.Crowded);
            RequireMasters();
            PassengerCrowd crowd = Root.Passengers;
            Assert.IsTrue(PassengerModelBank.MergeMeshes, "預設要合併");
            foreach (CharacterBody p in crowd.Passengers)
            {
                SkinnedMeshRenderer[] renderers = p.GetComponentsInChildren<SkinnedMeshRenderer>();
                Assert.LessOrEqual(renderers.Length, 3, $"{p.name}：合併後最多三個蒙皮網格（臉、頭髮、身體和衣服）");
                foreach (SkinnedMeshRenderer r in renderers)
                    Assert.AreEqual(r.sharedMesh.subMeshCount, r.sharedMaterials.Length, $"{p.name} 的 {r.name}：子網格和材質對得上");
            }

            PassengerCatalog catalog = Root.Content.passengerCatalog;
            RuntimeAnimatorController controller = PassengerModelBank.LoadedTemplates[0].Prefab.GetComponent<Animator>().runtimeAnimatorController;
            string[] ids = PassengerModelBank.LoadedTemplates.Select(x => x.Id).ToArray();
            var mergedTriangles = new Dictionary<string, int>();
            var mergedPixels = new Dictionary<string, Color32[]>();
            var camera = new GameObject("【自動測試】合併網格的鏡頭").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.2f, 0.4f, 0.6f);
            camera.fieldOfView = 40f;
            camera.enabled = false;
            const int size = 256;
            try
            {
                // 先各畫幾次，等著色程式編好
                for (int warm = 0; warm < 30; warm++)
                {
                    foreach (PassengerTemplate tpl in PassengerModelBank.LoadedTemplates) Capture(tpl, camera, size, out _);
                    yield return null;
                    if (warm >= 2 && !ShadersCompiling()) break;
                }
                Assume.That(!ShadersCompiling(), "shader 還在編譯，這次不比");
                foreach (PassengerTemplate tpl in PassengerModelBank.LoadedTemplates)
                {
                    mergedPixels[tpl.Id] = Capture(tpl, camera, size, out int triangles);
                    mergedTriangles[tpl.Id] = triangles;
                    Assert.LessOrEqual(tpl.Prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, 3, $"{tpl.Id}：範本合併成三個網格");
                }

                // 重新載入、不合併，同樣的鏡頭再畫一次
                crowd.Clear();
                PassengerModelBank.MergeMeshes = false;
                PassengerModelBank.Unload();
                yield return null;
                IReadOnlyList<PassengerTemplate> plain = PassengerModelBank.Templates(catalog, controller);
                CollectionAssert.AreEqual(ids, plain.Select(x => x.Id).ToArray());
                for (int warm = 0; warm < 3; warm++)
                {
                    foreach (PassengerTemplate tpl in plain) Capture(tpl, camera, size, out _);
                    yield return null;
                }
                foreach (PassengerTemplate tpl in plain)
                {
                    Color32[] pixels = Capture(tpl, camera, size, out int triangles);
                    Assert.AreEqual(triangles, mergedTriangles[tpl.Id], $"{tpl.Id}：合併前後三角形一樣多");
                    int character = 0, different = 0;
                    Color32 background = pixels[0];
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        Color32 a = pixels[i], b = mergedPixels[tpl.Id][i];
                        if (Mathf.Abs(a.r - background.r) > 2 || Mathf.Abs(a.g - background.g) > 2 || Mathf.Abs(a.b - background.b) > 2) character++;
                        if (Mathf.Abs(a.r - b.r) > 3 || Mathf.Abs(a.g - b.g) > 3 || Mathf.Abs(a.b - b.b) > 3) different++;
                    }
                    Assert.Greater(character, size * size / 30, $"{tpl.Id}：畫面裡看得到人");
                    // 半透明的地方（髮根、睫毛）畫的先後可能不同，容許極少數像素有差
                    Assert.Less(different, Mathf.Max(8, character / 200), $"{tpl.Id}：合併前後畫出來一樣（{different}／{character} 個像素不同）");
                }
            }
            finally
            {
                Object.Destroy(camera.gameObject);
                crowd.Clear();
                PassengerModelBank.MergeMeshes = true;
                PassengerModelBank.Unload();
            }
            yield return null;
            // 恢復之後照樣排得出來
            crowd.Populate(Root.Location, PassengerDensity.Some, Root.State.Seed, Root.State.Clock.Day);
            Assert.IsTrue(crowd.UsingMasters);
            Assert.Greater(crowd.Count, 10);
        }

        static bool ShadersCompiling()
        {
#if UNITY_EDITOR
            return UnityEditor.ShaderUtil.anythingCompiling;
#else
            return false;
#endif
        }

        /// <summary>
        /// 把範本複製一份放到很遠的地方，擺成放鬆的站姿，用測試的鏡頭畫一張；順便數三角形。畫完就刪掉。
        /// 要擺姿勢再畫：靜止的 T 字姿勢時每根骨頭都還在原位，骨頭或權重接錯了也畫得一模一樣，比不出來（2026-12-07）。
        /// </summary>
        static Color32[] Capture(PassengerTemplate template, Camera camera, int size, out int triangles)
        {
            var origin = new Vector3(0f, 800f, 0f);
            GameObject go = Object.Instantiate(template.Prefab, origin, Quaternion.Euler(0f, 180f, 0f));
            Animator animator = go.GetComponent<Animator>();
            animator.runtimeAnimatorController = PassengerModelBank.StandController(template.Entry.sex, 0f);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.speed = 0f;
            animator.Play(CharacterAnimatorIds.StandIdle, 0, 0.3f);
            animator.Update(0f);
            triangles = 0;
            foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                for (int s = 0; s < r.sharedMesh.subMeshCount; s++) triangles += (int)(r.sharedMesh.GetIndexCount(s) / 3);
            camera.transform.position = origin + new Vector3(0f, 0.95f, -3.2f);
            camera.transform.rotation = Quaternion.identity;
            var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            try
            {
                camera.aspect = 1f;
                var request = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt };
                if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera, request))
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
                else
                {
                    camera.targetTexture = rt;
                    camera.Render();
                    camera.targetTexture = null;
                }
                RenderTexture.active = rt;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                texture.Apply();
                Color32[] pixels = texture.GetPixels32();
                Object.DestroyImmediate(texture);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Codex 交接第 3 點：外觀的做法不能動到誰坐哪裡、誰站哪裡（位置和外觀用兩串亂數）。</summary>
        [UnityTest]
        public IEnumerator Placement_IsTheSame_WithMastersAndMannequins()
        {
            yield return Boot(PassengerDensity.Empty);
            RequireMasters();
            PassengerCrowd crowd = Root.Passengers;
            int seed = Root.State.Seed;
            foreach (PassengerDensity density in new[] { PassengerDensity.Some, PassengerDensity.Crowded })
                foreach (int day in new[] { 0, 3 })
                {
                    PassengerModelBank.ForceFallback = false;
                    crowd.Populate(Root.Location, density, seed, day);
                    Assert.IsTrue(crowd.UsingMasters);
                    List<string> withMasters = Describe(crowd);
                    PassengerModelBank.ForceFallback = true;
                    crowd.Populate(Root.Location, density, seed, day);
                    Assert.IsFalse(crowd.UsingMasters);
                    CollectionAssert.AreEqual(Describe(crowd), withMasters, $"{density}、第 {day} 天：母版和人偶的位置、順序、動作快慢都一樣");
                }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Fallback_UsesTheMannequin_WhenForced()
        {
            yield return Boot(PassengerDensity.Some, mannequins: true);
            PassengerCrowd crowd = Root.Passengers;
            Assert.Greater(crowd.Count, 10);
            Assert.IsFalse(crowd.UsingMasters);
            foreach (CharacterBody p in crowd.Passengers)
            {
                Assert.IsNull(p.GetComponent<PassengerPresence>().MasterId, "人偶沒有母版代號");
                Assert.AreEqual(p.transform.lossyScale.y * PassengerLook.ModelHeight, PassengerCrowd.HeightOf(p), 1e-3f);
                Assert.IsFalse(p.SeatHipsOnSurface, "人偶照原本的坐法");
            }
        }

        [UnityTest]
        public IEnumerator Masters_AreLoadedOnce_AcrossSceneLoads()
        {
            yield return Boot(PassengerDensity.Some);
            RequireMasters();
            GameObject[] first = PassengerModelBank.LoadedTemplates.Select(t => t.Prefab).ToArray();
            yield return Boot(PassengerDensity.Some);
            GameObject[] second = PassengerModelBank.LoadedTemplates.Select(t => t.Prefab).ToArray();
            Assert.AreEqual(first.Length, second.Length);
            for (int i = 0; i < first.Length; i++)
            {
                Assert.IsTrue(first[i] != null, "換場景之後母版的範本還在");
                Assert.AreSame(first[i], second[i], "換場景不會重新載入母版");
            }
            Assert.IsTrue(Root.Passengers.UsingMasters);
        }

        /// <summary>
        /// 避免「複製人」（docs/passenger-integration-plan.md §3.4）：真的車廂、擁擠（83 人）、10 個存檔種子 × 3 天，
        /// 沒有兩個人的「臉＋髮型＋髮色＋衣服」一樣；不看顏色的款式（臉＋髮型＋衣服）全部用上；
        /// 相鄰的人不會同款又同色，同性別的不會同臉又同髮型。
        /// 相鄰關係在這裡照位置重算一次，不靠選角自己的統計。
        /// </summary>
        [UnityTest]
        public IEnumerator Cast_InTheRealCar_HasNoClones_AndNeighboursDiffer()
        {
            yield return Boot(PassengerDensity.Empty);
            RequireMasters();
            PassengerCrowd crowd = Root.Passengers;
            PassengerCatalog catalog = Root.Content.passengerCatalog;
            var seeds = new List<int> { Root.State.Seed };
            for (int k = 1; k < 10; k++) seeds.Add(1000 + k * 7919);
            foreach (int seed in seeds)
            for (int day = 0; day < 3; day++)
            {
                crowd.Populate(Root.Location, PassengerDensity.Crowded, seed, day);
                Assert.IsTrue(crowd.UsingMasters);
                Assert.Greater(crowd.Count, 60);
                PassengerCasting.Stats cast = crowd.LastCast;
                Assert.IsNotNull(cast, "用母版時要留下選角的統計");
                Assert.AreEqual(0, cast.Reshuffles, $"種子 {seed}、第 {day} 天：組合夠用，不會重複");
                Assert.AreEqual(0, cast.NeighbourSameFaceAndHair, $"種子 {seed}、第 {day} 天");
                Assert.AreEqual(0, cast.NeighbourSameOutfitAndPalette, $"種子 {seed}、第 {day} 天");

                List<CharacterBody> bodies = crowd.Passengers.ToList();
                List<PassengerPresence> people = bodies.Select(p => p.GetComponent<PassengerPresence>()).ToList();
                int usableShapes = 0;
                foreach (PassengerSex sex in new[] { PassengerSex.Female, PassengerSex.Male })
                {
                    int parts = catalog.masters.Count(m => m.sex == sex && m.PartsUsable);
                    usableShapes += parts * parts * catalog.masters.Count(m => m.sex == sex && m.Usable);
                }
                Assert.GreaterOrEqual(cast.DistinctShapes, Mathf.Min(people.Count, usableShapes) - 3,
                    $"種子 {seed}、第 {day} 天：不看顏色的款式（臉＋髮型＋衣服，共 {usableShapes} 種）要全部用上");
                Assert.AreEqual(people.Count, people.Select(p => p.LookKey).Distinct().Count(),
                    $"種子 {seed}、第 {day} 天：沒有兩個人的「臉＋髮型＋髮色＋衣服」一樣");
                foreach (PassengerPresence p in people)
                {
                    PassengerMasterEntry outfit = catalog.Find(p.MasterId);
                    PassengerMasterEntry hair = catalog.Find(p.HairId);
                    PassengerMasterEntry face = catalog.Find(p.FaceId);
                    Assert.IsTrue(outfit != null && hair != null && face != null, "衣服、頭髮、臉都來自目錄裡的母版");
                    Assert.IsTrue(outfit.Usable, $"{outfit.id}：這套衣服要可以上場（裙裝沒過 R16 的檢查不行）");
                    Assert.AreEqual(outfit.sex, hair.sex, "頭髮來自同性別的母版");
                    Assert.AreEqual(outfit.sex, face.sex, "臉來自同性別的母版");
                    PassengerHairColor colour = catalog.FindHairColor(p.HairColorId);
                    Assert.IsNotNull(colour, $"髮色 {p.HairColorId} 要在目錄裡");
                    Assert.GreaterOrEqual(face.maxAge, colour.minAge, $"{colour.id} 不能配 {face.id} 的臉");
                    Assert.IsTrue(outfit.palettes.Any(x => x.id == p.PaletteId), $"配色 {p.PaletteId} 要是 {outfit.id} 的配色");
                }
                int clashes = 0;
                for (int i = 0; i < bodies.Count; i++)
                    for (int j = 0; j < i; j++)
                    {
                        Vector3 a = bodies[i].IsSeated ? bodies[i].Seat.SitPosition : bodies[i].transform.position;
                        Vector3 b = bodies[j].IsSeated ? bodies[j].Seat.SitPosition : bodies[j].transform.position;
                        float limit = bodies[i].IsSeated && bodies[j].IsSeated ? PassengerCrowd.SeatNeighbourDistance : PassengerCrowd.StandNeighbourDistance;
                        a.y = b.y = 0f;
                        if (Vector3.Distance(a, b) >= limit) continue;
                        PassengerPresence x = people[i], y = people[j];
                        if (x.MasterId == y.MasterId)
                        {
                            clashes++;
                            Assert.AreNotEqual(x.PaletteId, y.PaletteId, $"種子 {seed}、第 {day} 天：相鄰的人撞款時配色一定不同（{bodies[i].name}、{bodies[j].name}）");
                        }
                        Assert.IsFalse(catalog.Find(x.MasterId).sex == catalog.Find(y.MasterId).sex && x.FaceId == y.FaceId && x.HairId == y.HairId,
                            $"種子 {seed}、第 {day} 天：相鄰的同性別的人，臉和髮型至少一項不同（{bodies[i].name}、{bodies[j].name}）");
                    }
                Assert.LessOrEqual(clashes, 4, $"種子 {seed}、第 {day} 天：相鄰撞款要很少（只有五款衣服、周圍站滿人時才會發生）");
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Recolour_SharesMaterials_AndDoesNotGrowOnRepeat()
        {
            yield return Boot(PassengerDensity.Crowded);
            RequireMasters();
            PassengerCrowd crowd = Root.Passengers;
            crowd.Populate(Root.Location, PassengerDensity.Crowded, Root.State.Seed, Root.State.Clock.Day);
            int variants = PassengerModelBank.VariantCount;
            int compositions = PassengerModelBank.CompositionCount;
            Assert.Greater(variants, 0, "擁擠的車廂裡有人換了顏色");
            Assert.Greater(compositions, 5, "擁擠的車廂裡有人換了頭髮或臉");
            crowd.Populate(Root.Location, PassengerDensity.Crowded, Root.State.Seed, Root.State.Clock.Day);
            Assert.AreEqual(variants, PassengerModelBank.VariantCount, "同一天重排，不會多做換色的材質");
            Assert.AreEqual(compositions, PassengerModelBank.CompositionCount, "同一天重排，不會多組新的組合");

            var recoloured = new HashSet<Material>();
            foreach (CharacterBody p in crowd.Passengers)
                foreach (SkinnedMeshRenderer r in p.GetComponentsInChildren<SkinnedMeshRenderer>())
                    foreach (Material m in r.sharedMaterials)
                    {
                        Assert.IsNotNull(m, $"{p.name} 的 {r.name} 有材質不見了");
                        if (m.name.EndsWith("（換色）")) recoloured.Add(m);
                    }
            Assert.IsNotEmpty(recoloured);
            Assert.LessOrEqual(recoloured.Count, variants, "換色的材質大家共用（同樣的材質＋顏色只有一份）");
            foreach (Material m in recoloured)
            {
                Assert.AreEqual(CharacterFade.FadeShaderName, m.shader.name, "換色用《Homebound》的 MToon10");
                Assert.Greater(m.GetVector("_HbRecolor").w, 0f, $"{m.name} 要有換色的設定");
            }
            // 母版自己的材質沒被換色改掉。著色器是《Homebound》的 MToon10（2026-12-09 起母版載入時就換成這個版本：畫面一樣、多了移動向量的 pass，
            // 預設的抗鋸齒才不會在乘客身上拖影），但沒有換色的設定
            foreach (PassengerTemplate t in PassengerModelBank.LoadedTemplates)
                foreach (SkinnedMeshRenderer r in t.Prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    foreach (Material m in r.sharedMaterials)
                    {
                        Assert.AreEqual(CharacterFade.FadeShaderName, m.shader.name, $"{t.Id} 的 {m.name}：母版的材質載入時換成《Homebound》的 MToon10");
                        Assert.AreEqual(0f, m.GetVector("_HbRecolor").w, 1e-6f, $"{t.Id} 的 {m.name}：母版的材質不能被換色改掉");
                    }
            yield return null;
        }

        static List<string> Describe(PassengerCrowd crowd)
        {
            var list = new List<string>();
            foreach (CharacterBody p in crowd.Passengers)
            {
                if (p.IsSeated)
                {
                    Vector3 s = p.Seat.SitPosition;
                    list.Add($"seat ({s.x:F3},{s.z:F3}) speed {p.Animator.speed:F4}");
                }
                else
                {
                    Vector3 t = p.transform.position;
                    list.Add($"stand ({t.x:F3},{t.z:F3}) yaw {Mathf.Repeat(p.transform.eulerAngles.y, 360f):F1} speed {p.Animator.speed:F4}");
                }
            }
            return list;
        }
    }
}
