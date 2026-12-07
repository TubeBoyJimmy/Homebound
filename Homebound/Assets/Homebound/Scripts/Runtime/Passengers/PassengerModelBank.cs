using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UniGLTF;
using UniVRM10;
using Homebound.Core;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Passengers
{
    /// <summary>一個載入好的乘客母版：它的臉、頭髮、身體和衣服可以和同性別的其他母版互換（<see cref="PassengerModelBank.Compose"/>）。</summary>
    public sealed class PassengerTemplate
    {
        public PassengerMasterEntry Entry;
        /// <summary>拆掉 VRM 元件的範本（掛在不啟用的物件底下，本身不會出現在畫面上）。</summary>
        public GameObject Prefab;
        /// <summary>待機站姿、沒有縮放時的最高點（公尺，含頭髮和鞋子）。</summary>
        public float StandingHeight;
        public ModelLicense License;
        public List<string> LicenseWarnings = new List<string>();
        /// <summary>頭髮的網格（材質全部是頭髮的）。</summary>
        public readonly List<SkinnedMeshRenderer> HairRenderers = new List<SkinnedMeshRenderer>();
        /// <summary>臉的網格（有表情的形狀鍵、不是頭髮）。</summary>
        public readonly List<SkinnedMeshRenderer> FaceRenderers = new List<SkinnedMeshRenderer>();

        public string Id => Entry.id;
    }

    /// <summary>
    /// 一種組合：某個母版的身體和衣服，配上（同性別的）某個母版的頭髮、某個母版的臉。乘客是 <see cref="Prefab"/> 的複製品。
    /// 三個都來自同一個母版時，就是母版原本的樣子。
    /// </summary>
    public sealed class PassengerComposition
    {
        public PassengerTemplate Outfit;
        public PassengerTemplate Hair;
        public PassengerTemplate Face;
        public GameObject Prefab;
        /// <summary>待機站姿、沒有縮放時的最高點（公尺）。乘客的身高＝這個數字 × 縮放。</summary>
        public float StandingHeight;
        /// <summary>可以用的縮放範圍：縮放後的身高落在成年人的範圍裡（R1–R3，見 <see cref="PassengerModelBank.HeightRange"/>）。</summary>
        public float MinScale;
        public float MaxScale;
    }

    /// <summary>
    /// 乘客母版的載入與快取（DESIGN.md §5 M2 延到 M5 的「同一個模型只載一次再複製」）。
    /// <list type="bullet">
    /// <item>從 StreamingAssets/Characters/Passengers/ 讀目錄裡每個打開的母版（VRM），每個只讀一次；
    /// 讀的時候一次做完（六個約 1.6 秒，2026-12-07 實測），所以排乘客的程式不用等。</item>
    /// <item>每個 Play 階段只讀一次：換場景（測試每個案例都重開 Boot）不會重讀。六個母版的貼圖約 730 MB、網格約 80 MB。</item>
    /// <item>讀進來的原件留著當「資源的主人」（它被刪掉時 UniVRM 會把網格、材質、貼圖一起刪）；
    /// 乘客複製的是另一份拆掉 <c>Vrm10Instance</c>、<c>RuntimeGltfInstance</c> 的範本。</item>
    /// <item>互換（<see cref="Compose"/>）：同性別的母版共用同一副骨架（骨頭名稱相同），別的母版的頭髮、臉照骨頭名稱接到這個母版的身體上。
    /// 每一種組合只組一次，之後直接複製。</item>
    /// <item>換色（<see cref="Recolored"/>）：衣服、頭髮的材質複製一份，換成《Homebound》的 MToon10（MToon10Fade，多了換色），
    /// 設定目標顏色。同樣的「材質＋顏色」只做一份，大家共用（不用 MaterialPropertyBlock，SRP Batcher 照樣合批）。</item>
    /// <item>沒有模型檔（例如剛從 git 取出專案）或 <see cref="ForceFallback"/> 時沒有範本，乘客系統改用人偶（<see cref="PassengerLook"/>）。</item>
    /// </list>
    /// </summary>
    public static class PassengerModelBank
    {
        /// <summary>
        /// 測試用：一律當作沒有母版，乘客用人偶。每次進 Play Mode 會清掉
        /// （專案關掉了「進 Play Mode 時重新載入程式」，靜態欄位會留著）。
        /// </summary>
        public static bool ForceFallback;

        /// <summary>乘客身高的範圍（公尺，R1–R3；和人偶用的 <see cref="PassengerLook.MinHeight"/>、<see cref="PassengerLook.MaxHeight"/> 一樣）。</summary>
        public const float MinHeight = PassengerLook.MinHeight;
        public const float MaxHeight = PassengerLook.MaxHeight;
        /// <summary>女性、男性各自的身高範圍（調查報告 §3.9 的提案），都在 <see cref="MinHeight"/>–<see cref="MaxHeight"/> 裡。</summary>
        public const float FemaleMaxHeight = 1.72f;
        public const float MaleMinHeight = 1.65f;
        /// <summary>縮放的上下限：身材差太多的不硬縮（頭身比不會變，但衣服的布紋、鈕扣大小會跟著變）。</summary>
        public const float ScaleFloor = 0.94f;
        public const float ScaleCeiling = 1.08f;

        static readonly int RecolorId = Shader.PropertyToID("_HbRecolor");
        static readonly int ColorizeId = Shader.PropertyToID("_HbColorize");
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        static readonly List<PassengerTemplate> Loaded = new List<PassengerTemplate>();
        static readonly List<string> Missing = new List<string>();
        static readonly Dictionary<(PassengerTemplate, PassengerTemplate, PassengerTemplate), PassengerComposition> Compositions =
            new Dictionary<(PassengerTemplate, PassengerTemplate, PassengerTemplate), PassengerComposition>();
        static readonly Dictionary<(Material, Color32), Material> Variants = new Dictionary<(Material, Color32), Material>();
        static readonly Dictionary<Material, Color> Averages = new Dictionary<Material, Color>();
        static GameObject _holder;
        static PassengerCatalog _catalog;
        static RuntimeAnimatorController _controller;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // 離開 Play Mode 時物件都刪掉了，這裡只清掉留下來的參考
            ForceFallback = false;
            Loaded.Clear();
            Missing.Clear();
            Compositions.Clear();
            Variants.Clear();
            Averages.Clear();
            _holder = null;
            _catalog = null;
            _controller = null;
        }

        /// <summary>目錄裡有、但磁碟上找不到的檔名（除錯面板顯示用）。</summary>
        public static IReadOnlyList<string> MissingFiles => Missing;

        /// <summary>已經載入的範本（不看 <see cref="ForceFallback"/>）。</summary>
        public static IReadOnlyList<PassengerTemplate> LoadedTemplates => Loaded;

        /// <summary>已經做出來的換色材質有幾份（除錯、測試用）。</summary>
        public static int VariantCount => Variants.Count;

        /// <summary>已經組出來的組合有幾種（除錯、測試用）。</summary>
        public static int CompositionCount => Compositions.Count;

        /// <summary>男、女各自的身高範圍。</summary>
        public static void HeightRange(PassengerSex sex, out float min, out float max)
        {
            min = sex == PassengerSex.Male ? MaleMinHeight : MinHeight;
            max = sex == PassengerSex.Female ? FemaleMaxHeight : MaxHeight;
        }

        /// <summary>
        /// 現在可以用的範本。第一次呼叫（或換了目錄）時載入，會讓畫面停一下（六個約 1.6 秒）；之後直接回傳。
        /// 沒有目錄、沒有檔案、或 <see cref="ForceFallback"/> 時回傳空的清單。
        /// 清單裡包含「衣服還不能上場、只借出臉和頭髮」的母版（<see cref="PassengerMasterEntry.Usable"/> 是 false）。
        /// </summary>
        public static IReadOnlyList<PassengerTemplate> Templates(PassengerCatalog catalog, RuntimeAnimatorController controller)
        {
            if (ForceFallback || catalog == null) return Array.Empty<PassengerTemplate>();
            if (_holder == null || _catalog != catalog || _controller != controller) Load(catalog, controller);
            return Loaded;
        }

        /// <summary>有沒有任何一套衣服可以上場（沒有的話乘客系統用人偶）。</summary>
        public static bool HasUsableOutfit(IReadOnlyList<PassengerTemplate> templates)
        {
            foreach (PassengerTemplate t in templates)
                if (t.Entry.Usable) return true;
            return false;
        }

        /// <summary>把載入的母版全部刪掉（網格、材質、貼圖一起釋放）。還在場上的乘客會變成沒有網格，呼叫前先清掉乘客。</summary>
        public static void Unload()
        {
            foreach (Material m in Variants.Values)
                if (m != null) UnityEngine.Object.Destroy(m);
            Variants.Clear();
            Averages.Clear();
            Compositions.Clear();
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            _holder = null;
            _catalog = null;
            _controller = null;
            Loaded.Clear();
            Missing.Clear();
        }

        static void Load(PassengerCatalog catalog, RuntimeAnimatorController controller)
        {
            Unload();
            _catalog = catalog;
            _controller = controller;
            // 不啟用的容器：底下的原件和範本都不會出現、不會執行；範本本身維持「啟用」，複製出來的乘客一放到場上就是啟用的
            _holder = new GameObject("PassengerModelBank");
            _holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(_holder);

            List<string> problems = catalog.Validate();
            if (problems.Count > 0)
            {
                Debug.LogError($"[乘客] 乘客目錄「{catalog.name}」沒有通過檢查，不載入母版：{string.Join("；", problems)}");
                return;
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            string folder = Path.Combine(Application.streamingAssetsPath, PassengerCatalog.Folder);
            foreach (PassengerMasterEntry entry in catalog.masters)
            {
                if (!entry.PartsUsable) continue;
                string path = Path.Combine(folder, entry.vrmFile);
                if (!File.Exists(path))
                {
                    Missing.Add(entry.vrmFile);
                    continue;
                }
                PassengerTemplate template = LoadOne(catalog, entry, path, controller);
                if (template != null) Loaded.Add(template);
            }
            watch.Stop();
            if (Loaded.Count > 0)
                Debug.Log($"[乘客] 載入 {Loaded.Count} 個母版，{watch.Elapsed.TotalSeconds:F2} 秒" +
                          (Missing.Count > 0 ? $"；找不到 {Missing.Count} 個檔：{string.Join("、", Missing)}" : ""));
            else if (Missing.Count > 0)
                Debug.Log($"[乘客] {folder} 裡沒有乘客母版（{Missing.Count} 個檔都找不到），乘客改用人偶。");
        }

        static PassengerTemplate LoadOne(PassengerCatalog catalog, PassengerMasterEntry entry, string path, RuntimeAnimatorController controller)
        {
            ModelLicense license = null;
            Vrm10Instance instance;
            try
            {
                // ImmediateCaller：整個載入在這一行做完（不分幀、不開執行緒），回來時工作已經完成
                Task<Vrm10Instance> task = Vrm10.LoadPathAsync(path,
                    controlRigGenerationOption: ControlRigGenerationOption.None,
                    awaitCaller: new ImmediateCaller(),
                    vrmMetaInformationCallback: (thumbnail, vrm10Meta, vrm0Meta) => license = ModelLicenseReader.From(vrm10Meta, vrm0Meta));
                if (!task.IsCompleted)
                {
                    Debug.LogWarning($"[乘客] 母版 {entry.vrmFile} 沒有一次載入完成，這次不用它。");
                    return null;
                }
                if (task.IsFaulted)
                {
                    Exception inner = task.Exception != null ? task.Exception.GetBaseException() : null;
                    Debug.LogWarning($"[乘客] 母版 {entry.vrmFile} 載入失敗：{(inner != null ? inner.GetType().Name + "：" + inner.Message : "原因不明")}");
                    return null;
                }
                instance = task.Result;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[乘客] 母版 {entry.vrmFile} 載入失敗：{e.GetType().Name}：{e.Message}");
                return null;
            }
            if (instance == null) return null;

            // 原件：資源的主人，留在不啟用的容器底下，不拿來複製
            GameObject owner = instance.gameObject;
            owner.name = "原件 " + entry.id;
            owner.transform.SetParent(_holder.transform, false);

            Animator ownerAnimator = owner.GetComponent<Animator>();
            if (ownerAnimator == null || !ownerAnimator.isHuman || ownerAnimator.avatar == null || !ownerAnimator.avatar.isValid)
            {
                Debug.LogWarning($"[乘客] 母版 {entry.vrmFile} 不是有效的人形模型，這次不用它。");
                UnityEngine.Object.Destroy(owner);
                return null;
            }

            // 範本：複製一份，拆掉 UniVRM 的元件（表情、視線每幀的處理乘客用不到；RuntimeGltfInstance 是資源的主人，只留在原件上）
            GameObject prefab = UnityEngine.Object.Instantiate(owner, _holder.transform);
            prefab.name = "範本 " + entry.id;
            StripVrmComponents(prefab);
            Animator animator = prefab.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            FixBounds(prefab, animator);

            var template = new PassengerTemplate { Entry = entry, Prefab = prefab, License = license };
            template.LicenseWarnings = ModelLicenseReader.Report(license, entry.vrmFile);
            foreach (SkinnedMeshRenderer r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (IsHairRenderer(catalog, r)) template.HairRenderers.Add(r);
                else if (r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0) template.FaceRenderers.Add(r);
            }
            template.StandingHeight = MeasureStandingHeight(prefab, controller);
            if (template.StandingHeight < 0.5f)
            {
                Debug.LogWarning($"[乘客] 母版 {entry.vrmFile} 量不到站姿高度（{template.StandingHeight:F3} m），這次不用它。");
                UnityEngine.Object.Destroy(prefab);
                UnityEngine.Object.Destroy(owner);
                return null;
            }
            if (!ScaleRange(entry.sex, template.StandingHeight, out _, out _))
            {
                HeightRange(entry.sex, out float min, out float max);
                Debug.LogWarning($"[乘客] 母版 {entry.vrmFile} 的站姿高度 {template.StandingHeight:F3} m 縮放後也進不了 {min:F2}–{max:F2} m（R1–R3），這次不用它。");
                UnityEngine.Object.Destroy(prefab);
                UnityEngine.Object.Destroy(owner);
                return null;
            }
            return template;
        }

        /// <summary>這個站姿高度可以用的縮放範圍；縮放後進不了成年人的身高範圍時回傳 false。</summary>
        static bool ScaleRange(PassengerSex sex, float standingHeight, out float minScale, out float maxScale)
        {
            HeightRange(sex, out float min, out float max);
            minScale = Mathf.Max(ScaleFloor, min / standingHeight);
            maxScale = Mathf.Min(ScaleCeiling, max / standingHeight);
            return minScale <= maxScale;
        }

        static bool IsHairRenderer(PassengerCatalog catalog, SkinnedMeshRenderer r)
        {
            Material[] materials = r.sharedMaterials;
            if (materials.Length == 0) return false;
            foreach (Material m in materials)
                if (m == null || !catalog.IsHairMaterial(m.name)) return false;
            return true;
        }

        static void StripVrmComponents(GameObject prefab)
        {
            // 範本在不啟用的容器底下，元件都還沒醒來，直接拆掉（用 Destroy 要等到這一幀結束，複製品會把元件一起帶走）
            foreach (Vrm10Instance c in prefab.GetComponentsInChildren<Vrm10Instance>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (RuntimeGltfInstance c in prefab.GetComponentsInChildren<RuntimeGltfInstance>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (MonoBehaviour c in prefab.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (c == null) continue;
                string ns = c.GetType().Namespace ?? "";
                if (ns.StartsWith("UniVRM10", StringComparison.Ordinal) || ns.StartsWith("UniGLTF", StringComparison.Ordinal))
                    UnityEngine.Object.DestroyImmediate(c);
            }
        }

        /// <summary>骨盆座標裡夠大的固定外框盒：腳底約在下方 1.1 m、頭頂約在上方 0.8 m、手臂張開約 0.8 m；坐下、彎腰都還在裡面。</summary>
        static readonly Bounds BodyBox = new Bounds(new Vector3(0f, -0.15f, 0f), new Vector3(2.0f, 2.4f, 2.0f));

        /// <summary>
        /// 判斷看不看得到用的外框盒：UniVRM 讀進來的盒子固定在站姿的位置，坐下之後身體離開盒子，
        /// 盒子一出畫面整個人就不畫了（女主角 2026-12-06 的「臉部穿模」）。女主角是每幀重算（updateWhenOffscreen）；
        /// 乘客每人有 3–64 個網格，改成跟著骨盆走、夠大的固定盒子，不用每幀重算。
        /// </summary>
        static void FixBounds(GameObject prefab, Animator animator)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            foreach (SkinnedMeshRenderer r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.updateWhenOffscreen = false;
                if (hips != null) r.rootBone = hips;
                r.localBounds = BodyBox;
            }
        }

        /// <summary>複製一份放到場景裡，取樣待機的站姿，量所有網格的最高點；量完就刪掉。</summary>
        static float MeasureStandingHeight(GameObject prefab, RuntimeAnimatorController controller)
        {
            // 放在很遠的地方量，量完同一幀就刪掉，不會被畫出來
            var origin = new Vector3(0f, -500f, 0f);
            GameObject probe = UnityEngine.Object.Instantiate(prefab, origin, Quaternion.identity);
            float top = float.NegativeInfinity;
            var baked = new Mesh();
            var vertices = new List<Vector3>();
            try
            {
                Animator animator = probe.GetComponent<Animator>();
                if (animator != null && controller != null)
                {
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Play(CharacterAnimatorIds.StandIdle, 0, 0f);
                    animator.Update(0f);
                }
                foreach (SkinnedMeshRenderer r in probe.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r.sharedMesh == null) continue;
                    // useScale = true：烘出來的頂點在這個 Renderer 自己的座標裡（還沒乘縮放），用它完整的矩陣換到世界座標
                    r.BakeMesh(baked, true);
                    baked.GetVertices(vertices);
                    Matrix4x4 toWorld = r.transform.localToWorldMatrix;
                    foreach (Vector3 v in vertices)
                    {
                        float y = toWorld.MultiplyPoint3x4(v).y;
                        if (y > top) top = y;
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
                UnityEngine.Object.DestroyImmediate(probe);
            }
            return float.IsNegativeInfinity(top) ? 0f : top - origin.y;
        }

        // ---------------------------------------------------------------- 互換

        /// <summary>
        /// 一種組合（outfit 的身體和衣服＋hair 的頭髮＋face 的臉）；三個要是同性別、已經載入的母版。
        /// 第一次要的時候組出來（複製 outfit 的範本，把頭髮、臉換成另外兩個母版的），之後直接回傳。
        /// 組不出來（性別不同、或縮放後進不了成年人的身高範圍）時回傳 null。
        /// </summary>
        public static PassengerComposition Compose(PassengerTemplate outfit, PassengerTemplate hair, PassengerTemplate face)
        {
            if (outfit == null || _holder == null || _catalog == null) return null;
            hair = hair ?? outfit;
            face = face ?? outfit;
            if (hair.Entry.sex != outfit.Entry.sex || face.Entry.sex != outfit.Entry.sex) return null;
            var key = (outfit, hair, face);
            if (Compositions.TryGetValue(key, out PassengerComposition found)) return found;

            var composition = new PassengerComposition { Outfit = outfit, Hair = hair, Face = face };
            if (hair == outfit && face == outfit)
            {
                composition.Prefab = outfit.Prefab;
                composition.StandingHeight = outfit.StandingHeight;
            }
            else
            {
                GameObject prefab = UnityEngine.Object.Instantiate(outfit.Prefab, _holder.transform);
                prefab.name = $"組合 {outfit.Id}＋髮 {hair.Id}＋臉 {face.Id}";
                Animator animator = prefab.GetComponent<Animator>();
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                var byName = new Dictionary<string, Transform>();
                foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                    if (!byName.ContainsKey(t.name)) byName[t.name] = t;
                if (hair != outfit)
                {
                    ReplacePart(prefab, hips, byName, outfit.HairRenderers, hair, hair.HairRenderers);
                    // 身體的網格裡如果還有頭髮的材質（男款頭皮上那一層髮根），換成頭髮來源的同名材質，髮色才會一致
                    FollowHairMaterials(prefab, hair);
                }
                if (face != outfit) ReplacePart(prefab, hips, byName, outfit.FaceRenderers, face, face.FaceRenderers);
                composition.Prefab = prefab;
                composition.StandingHeight = MeasureStandingHeight(prefab, _controller);
            }
            if (composition.StandingHeight < 0.5f || !ScaleRange(outfit.Entry.sex, composition.StandingHeight, out composition.MinScale, out composition.MaxScale))
            {
                Debug.LogWarning($"[乘客] 組合「{outfit.Id}＋髮 {hair.Id}＋臉 {face.Id}」的站姿高度 {composition.StandingHeight:F3} m 進不了成年人的身高範圍（R1–R3），不用它。");
                if (composition.Prefab != null && composition.Prefab != outfit.Prefab) UnityEngine.Object.Destroy(composition.Prefab);
                Compositions[key] = null;
                return null;
            }
            Compositions[key] = composition;
            return composition;
        }

        /// <summary>
        /// 把 prefab（outfit 範本的複製品）裡對應 own 的網格拿掉，接上 donor 的 parts：
        /// 網格、材質照用，骨頭照名稱對到 prefab 的骨架；prefab 沒有的骨頭（例如髮型自己的骨頭）照 donor 的相對位置補上。
        /// </summary>
        static void ReplacePart(GameObject prefab, Transform hips, Dictionary<string, Transform> byName,
            List<SkinnedMeshRenderer> own, PassengerTemplate donor, List<SkinnedMeshRenderer> parts)
        {
            // prefab 是 outfit 範本的複製品：階層和名稱一樣，用名稱的相對路徑找到對應的網格。先全部找到再刪（邊找邊刪，順序會亂）
            var copies = new List<Transform>();
            foreach (SkinnedMeshRenderer original in own)
            {
                Transform copy = prefab.transform.Find(RelativePath(original.transform, TemplateRootOf(original.transform)));
                if (copy != null && copy.GetComponent<SkinnedMeshRenderer>() != null) copies.Add(copy);
            }
            foreach (Transform copy in copies)
            {
                if (byName.TryGetValue(copy.name, out Transform mapped) && mapped == copy) byName.Remove(copy.name);
                UnityEngine.Object.DestroyImmediate(copy.gameObject);
            }
            foreach (SkinnedMeshRenderer source in parts)
            {
                var go = new GameObject(source.name);
                go.transform.SetParent(prefab.transform, false);
                var r = go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = source.sharedMesh;
                r.sharedMaterials = source.sharedMaterials;
                Transform[] sourceBones = source.bones;
                var bones = new Transform[sourceBones.Length];
                for (int i = 0; i < bones.Length; i++) bones[i] = EnsureBone(sourceBones[i], donor.Prefab.transform, prefab.transform, byName);
                r.bones = bones;
                r.rootBone = hips;
                r.localBounds = BodyBox;
                r.updateWhenOffscreen = false;
                r.shadowCastingMode = source.shadowCastingMode;
                r.receiveShadows = source.receiveShadows;
                r.gameObject.layer = source.gameObject.layer;
                if (source.sharedMesh != null)
                    for (int i = 0; i < source.sharedMesh.blendShapeCount; i++) r.SetBlendShapeWeight(i, source.GetBlendShapeWeight(i));
            }
        }

        /// <summary>範本裡某個物件所屬的範本根節點（容器底下的那一層）。</summary>
        static Transform TemplateRootOf(Transform t)
        {
            while (t.parent != null && (_holder == null || t.parent != _holder.transform)) t = t.parent;
            return t;
        }

        /// <summary>t 相對於 root 的路徑（用名稱，"a/b/c"）。</summary>
        static string RelativePath(Transform t, Transform root)
        {
            var names = new List<string>();
            for (Transform c = t; c != null && c != root; c = c.parent) names.Add(c.name);
            names.Reverse();
            return string.Join("/", names);
        }

        static Transform EnsureBone(Transform donorBone, Transform donorRoot, Transform targetRoot, Dictionary<string, Transform> byName)
        {
            if (donorBone == null || donorBone == donorRoot) return targetRoot;
            if (byName.TryGetValue(donorBone.name, out Transform found) && found != null) return found;
            Transform parent = EnsureBone(donorBone.parent, donorRoot, targetRoot, byName);
            var go = new GameObject(donorBone.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = donorBone.localPosition;
            go.transform.localRotation = donorBone.localRotation;
            go.transform.localScale = donorBone.localScale;
            byName[donorBone.name] = go.transform;
            return go.transform;
        }

        static void FollowHairMaterials(GameObject prefab, PassengerTemplate hair)
        {
            // 頭髮來源的「不是頭髮網格」裡的頭髮材質（依名稱）
            var donorMaterials = new Dictionary<string, Material>();
            foreach (SkinnedMeshRenderer r in hair.Prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (hair.HairRenderers.Contains(r)) continue;
                foreach (Material m in r.sharedMaterials)
                    if (m != null && _catalog.IsHairMaterial(m.name) && !donorMaterials.ContainsKey(m.name)) donorMaterials[m.name] = m;
            }
            if (donorMaterials.Count == 0) return;
            foreach (SkinnedMeshRenderer r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Material[] materials = r.sharedMaterials;
                bool changed = false;
                bool allHair = true;
                foreach (Material m in materials)
                    if (m == null || !_catalog.IsHairMaterial(m.name)) allHair = false;
                if (allHair) continue; // 頭髮的網格已經整個換過了
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] != null && donorMaterials.TryGetValue(materials[i].name, out Material replacement) && replacement != materials[i])
                    {
                        materials[i] = replacement;
                        changed = true;
                    }
                if (changed) r.sharedMaterials = materials;
            }
        }

        // ---------------------------------------------------------------- 換色

        /// <summary>
        /// 替一位乘客（某個組合的複製品）上色：衣服照配色（palette 是 null 或沒有列到的材質組保持原樣），
        /// 頭髮換成 hairColor（null、或就是這個髮型原本的顏色時保持原樣）。
        /// </summary>
        public static void ApplyColors(GameObject passenger, PassengerComposition composition, PassengerOutfitPalette palette, PassengerHairColor hairColor)
        {
            if (passenger == null || composition == null || _catalog == null) return;
            bool recolorHair = hairColor != null && hairColor.id != composition.Hair.Entry.naturalHairColor;
            bool recolorOutfit = palette != null && palette.colors.Count > 0;
            if (!recolorHair && !recolorOutfit) return;
            PassengerMasterEntry outfit = composition.Outfit.Entry;
            foreach (SkinnedMeshRenderer r in passenger.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Material[] materials = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material m = materials[i];
                    if (m == null) continue;
                    Material variant = null;
                    if (_catalog.IsHairMaterial(m.name))
                    {
                        if (recolorHair) variant = Recolored(m, hairColor.color);
                    }
                    else if (recolorOutfit)
                    {
                        string group = outfit.GroupOf(m.name);
                        if (group != null && palette.TryGetColor(group, out Color target)) variant = Recolored(m, target);
                    }
                    if (variant != null && variant != m)
                    {
                        materials[i] = variant;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = materials;
            }
        }

        /// <summary>
        /// source 換成目標顏色的版本（同樣的「材質＋顏色」只做一份）。貼圖的明暗、布紋保留：
        /// 色相和飽和度直接用目標的，明度乘上「目標明度 ÷ 貼圖平均明度」。換色用的著色程式不能用時回傳 source。
        /// </summary>
        public static Material Recolored(Material source, Color target)
        {
            if (source == null) return null;
            var key = (source, (Color32)target);
            if (Variants.TryGetValue(key, out Material variant) && variant != null) return variant;
            Shader shader = CharacterFade.FadeShader;
            if (shader == null) return source;
            variant = new Material(source) { name = source.name + "（換色）" };
            if (!CharacterFade.TryConvert(variant, shader))
            {
                UnityEngine.Object.Destroy(variant);
                Variants[key] = source;
                return source;
            }
            // 著色程式在線性色彩空間裡算，所以兩邊都換成線性再轉 HSV
            Color.RGBToHSV(target.linear, out float hue, out float saturation, out float value);
            Color.RGBToHSV(AverageColor(source), out _, out _, out float sourceValue);
            float gain = Mathf.Clamp(value / Mathf.Max(sourceValue, 0.02f), 0.1f, 6f);
            variant.SetVector(RecolorId, new Vector4(0f, 1f, gain, 1f));
            variant.SetVector(ColorizeId, new Vector4(hue, saturation, 0f, 1f));
            Variants[key] = variant;
            return variant;
        }

        /// <summary>材質的平均顏色（線性色彩空間；主貼圖縮到 16×16 再平均，透明的地方不算，再乘上 _Color）。每個材質只算一次。</summary>
        static Color AverageColor(Material material)
        {
            if (Averages.TryGetValue(material, out Color cached)) return cached;
            Color tint = material.HasProperty(ColorId) ? material.GetColor(ColorId).linear : Color.white;
            Color average = tint;
            Texture texture = material.HasProperty(MainTexId) ? material.GetTexture(MainTexId) : null;
            if (texture != null)
            {
                const int size = 16;
                RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                RenderTexture previous = RenderTexture.active;
                var read = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true);
                try
                {
                    Graphics.Blit(texture, rt);
                    RenderTexture.active = rt;
                    read.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                    read.Apply(false);
                    Color[] pixels = read.GetPixels();
                    float r = 0f, g = 0f, b = 0f, weight = 0f;
                    foreach (Color p in pixels)
                    {
                        float a = Mathf.Clamp01(p.a);
                        r += p.r * a;
                        g += p.g * a;
                        b += p.b * a;
                        weight += a;
                    }
                    if (weight > 1e-3f) average = new Color(r / weight * tint.r, g / weight * tint.g, b / weight * tint.b, 1f);
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(rt);
                    UnityEngine.Object.Destroy(read);
                }
            }
            Averages[material] = average;
            return average;
        }

        // ---------------------------------------------------------------- 選角用的部件清單

        /// <summary>把載入的母版整理成選角（<see cref="PassengerCasting"/>）要的部件清單；Parts 的順序和 templates 一樣。</summary>
        public static PassengerCasting.Pool CastingPool(PassengerCatalog catalog, IReadOnlyList<PassengerTemplate> templates)
        {
            var pool = new PassengerCasting.Pool { MaleShare = catalog != null ? catalog.maleShare : 0.55f };
            foreach (PassengerTemplate t in templates)
                pool.Parts.Add(new PassengerCasting.Part
                {
                    Id = t.Id,
                    Sex = t.Entry.sex,
                    MaxAge = t.Entry.maxAge,
                    OutfitUsable = t.Entry.Usable,
                    PaletteCount = Mathf.Max(1, t.Entry.palettes.Count),
                });
            if (catalog != null)
                foreach (PassengerHairColor c in catalog.hairColors)
                    pool.HairColors.Add(new PassengerCasting.HairColor { Id = c.id, MinAge = c.minAge });
            return pool;
        }
    }
}
