using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Protagonist
{
    /// <summary>
    /// 男主角（你）的身體（第八批 collect2；設計 collection-design.md 第 7.3 節）。
    /// <list type="bullet">
    /// <item><b>平常不在場景裡</b>：第一人稱看不到自己（和現在一樣）。約會開始時在背景載入一份（和她同一條路：<see cref="CharacterLoader.SpawnAsync"/>，
    /// 所以表情、眨眼、視線、站姿都照她那一套），載好的那一刻就藏起來（不啟用）；合照時才擺出來（<see cref="Show"/>）、拍完收回（<see cref="Hide"/>），
    /// 換地點、回標題時放掉（<see cref="Release"/>；多一份大約 100–150 MB 的貼圖，只在約會的地點存在）。</item>
    /// <item>模型是角色定義檔 <c>Characters/Resources/Player.asset</c> 的 <c>vrmFile</c>（第八批 collect3 起是男主角公版 <c>HB_M_Protagonist_Base</c>；不在時退回 <c>01-Navy-Tailoring</c> 原樣）：之後換預設的模型只改定義檔，不改程式。
    /// 年齡照 R1 填 30（真正的年齡在存檔 <c>SaveData.protagonist</c>）。</item>
    /// <item>她專用的元件不掛在他身上：個人空間（<see cref="CharacterPresence"/>）、準心用的膠囊都拿掉（他不是互動的對象，鏡頭的檢查另外算他的身體）。
    /// 端莊模式（通勤包、裙子的深色布料）只在坐著時出現，他不坐。</item>
    /// <item>站姿用乘客目錄裡男性的放鬆站姿（角色共用的待機動作是握拳、兩腳張開的）。</item>
    /// <item>下一段（你的造型）接這裡：<see cref="ModelPathProvider"/>（換臉、髮型、衣服時給另一個檔）、<see cref="Loaded"/>（載好的那一刻套顏色、身高、頭的大小），
    /// 背景乘客的選角看 <see cref="FaceHairMasterIds"/>（同一張臉、同一個髮型的牌拿掉）。</item>
    /// <item>第八批 collect3（你的造型）：定義檔指到男主角公版（<c>Characters/Player/HB_M_Protagonist_Base.vrm</c>，不進版本控制）；這個檔不在時退回乘客的紺青西裝母版
    /// （<see cref="DefaultFallbackModels"/>），再沒有就是膠囊——三種情況都不報錯（<see cref="ResolveModelPath"/>）。
    /// 你選的身高在擺出來時照「量到的原本身高」換算成整體縮放（<see cref="HeightProvider"/>）；造型改了之後 <see cref="ResetNaturalHeight"/> 讓下一次重新量。</item>
    /// </list>
    /// 自動測試（設定在測試模式）預設不在約會開始時先載（很多測試都會開始約會，每次都載一個模型太慢）：合照時才載，或測試設 <see cref="PreloadInTests"/>。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProtagonistBody : MonoBehaviour
    {
        /// <summary>角色定義檔在 Resources 裡的名字（Assets/Homebound/Characters/Resources/Player.asset）。</summary>
        public const string DefinitionResource = "Player";

        public static ProtagonistBody Current { get; private set; }
        /// <summary>測試用：測試模式下也在約會開始時先載。</summary>
        public static bool PreloadInTests;
        /// <summary>
        /// 不要再自己開始載入（自動測試全部跑完、正要離開 Play Mode 的那幾幀用）：那時測試模式已經關掉，約會如果還開著就會開始載，
        /// 載到一半離開 Play Mode，UniVRM 讀貼圖的那幾步會在 Editor 裡各報一個錯（2026-12-10 實測 34 個）。下一次進 Play Mode 自動還原。
        /// </summary>
        public static bool SuppressPreload;
        /// <summary>下一段（你的造型）用：這次要載哪個檔（完整路徑；null 或空字串＝定義檔的 vrmFile）。</summary>
        public static Func<CharacterDefinition, string> ModelPathProvider;
        /// <summary>載好、藏起來之後通知一次（造型套顏色、身高、頭的大小用）。</summary>
        public static event Action<CharacterActor> Loaded;

        /// <summary>
        /// 定義檔的模型不在時（男主角公版不進版本控制），照順序找第一個存在的檔（StreamingAssets 底下的相對路徑）：乘客的紺青西裝母版原樣。都不在時是膠囊。
        /// </summary>
        public static readonly string[] DefaultFallbackModels = { "Characters/Passengers/01-Navy-Tailoring.vrm" };
        /// <summary>測試用：換掉退回的檔（null＝<see cref="DefaultFallbackModels"/>）。每次進 Play Mode 清掉。</summary>
        public static string[] FallbackModelsOverride;
        /// <summary>
        /// 你選的身高（公尺，站著、含鞋子和頭髮；0＝模型原本的身高、不縮放）。你的造型設定（<c>PlayerLookService</c>）。
        /// 擺出來（<see cref="Show"/>）時照量到的原本身高換算成整體縮放；沒有設定時不動別人設的縮放（截圖的工具會自己設）。
        /// </summary>
        public static Func<float> HeightProvider;

        /// <summary>
        /// 不是乘客母版、但臉和髮型來自某個母版的模型（檔名 → 臉、髮型的母版 id）：背景乘客照樣拿掉那一組牌。
        /// 男主角公版：髮型、骨架、西裝來自 m_navy；臉是 m_navy 和 m_teal 各一半（做模型的那一邊的報告）——照說明書拿掉 m_navy 臉＋m_navy 髮型的牌。
        /// </summary>
        public static readonly (string File, string Face, string Hair)[] DerivedFaceHair =
        {
            ("HB_M_Protagonist_Base.vrm", "m_navy", "m_navy"),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = null;
            PreloadInTests = false;
            SuppressPreload = false;
            ModelPathProvider = null;
            FaceHairProvider = null;
            Loaded = null;
            s_definition = null;
            FallbackModelsOverride = null;
            HeightProvider = null;
        }

        static CharacterDefinition s_definition;

        /// <summary>男主角的角色定義檔（Resources 裡的 Player）；找不到是 null。</summary>
        public static CharacterDefinition LoadDefinition()
        {
            if (s_definition == null) s_definition = Resources.Load<CharacterDefinition>(DefinitionResource);
            return s_definition;
        }

        // 序列化欄位：還在場景裡的時候，Unity 清理資源不會把定義檔銷毀（和 CharacterActor 一樣的理由）
        [SerializeField] CharacterDefinition _definition;
        GameRoot _root;
        CharacterActor _actor;
        Task<CharacterActor> _loading;
        bool _shown;
        float _naturalHeight;
        string _loadedPath;
        /// <summary>現在的縮放是照你選的身高設的（沒有選身高時才知道要不要還原成 1）。</summary>
        bool _heightApplied;

        public CharacterDefinition Definition => _definition;
        /// <summary>載好的身體（膠囊佔位也算）；還沒載或放掉了是 null。</summary>
        public CharacterActor Actor => _actor != null ? _actor : null;
        public bool IsLoaded => _actor != null;
        public bool IsLoading => _loading != null && !_loading.IsCompleted;
        /// <summary>現在擺在畫面上（合照中）。</summary>
        public bool IsShown => _shown && _actor != null && _actor.gameObject.activeSelf;
        /// <summary>模型原本的身高（公尺，沒有縮放、站姿）：調身高時用（下一段）。</summary>
        public float NaturalHeight => _naturalHeight;
        /// <summary>載入了幾次（測試用：同一次約會不會重載）。</summary>
        public int LoadCount { get; private set; }
        public string LastMessage { get; private set; } = string.Empty;

        /// <summary>在這個 GameRoot 底下建（已經有就回傳原本的）。</summary>
        public static ProtagonistBody Attach(GameRoot root)
        {
            if (root == null) return null;
            ProtagonistBody existing = root.GetComponentInChildren<ProtagonistBody>(true);
            if (existing != null) return existing;
            var go = new GameObject("Protagonist");
            go.transform.SetParent(root.transform, false);
            ProtagonistBody body = go.AddComponent<ProtagonistBody>();
            body._root = root;
            body._definition = LoadDefinition();
            return body;
        }

        void OnEnable()
        {
            Current = this;
            CharacterLoader.ModelLoaded -= OnModelLoaded;
            CharacterLoader.ModelLoaded += OnModelLoaded;
        }

        void OnDisable()
        {
            CharacterLoader.ModelLoaded -= OnModelLoaded;
            if (Current == this) Current = null;
        }

        void OnDestroy()
        {
            Release();
        }

        LocationRoot _location;

        void Update()
        {
            if (_root == null) _root = GetComponentInParent<GameRoot>();
            if (_root == null || _root.State == null) return;
            // 換了地點：放掉（只在約會的地點存在）。比的是參照本身：舊的地點刪掉之後 Unity 會把它當成 null，用 == 比不出「換了」
            LocationRoot here = LocationRoot.Current;
            if (!ReferenceEquals(here, _location))
            {
                if (!ReferenceEquals(_location, null) && (_actor != null || _loading != null)) Release();
                _location = here;
            }
            if (!_shown && _actor == null && _loading == null && ShouldPreload()) BeginLoad();
        }

        /// <summary>約會中、在公共地點、不是 VR：在背景先載好（測試模式除非 <see cref="PreloadInTests"/>）。</summary>
        bool ShouldPreload()
        {
            if (SuppressPreload) return false;
            if (GameSettings.TestMode && !PreloadInTests) return false;
            if (_root.IsVr || _root.State.Story.CurrentDate == null) return false;
            LocationRoot here = LocationRoot.Current;
            return here != null && (here.Definition == null || here.Definition.privacy != LocationPrivacy.Private) && !_root.Locations.IsTransitioning;
        }

        /// <summary>
        /// 先在背景載（例如拍貼機的聊天一開始：等一下兩個人都要入鏡）。自動測試除非 <see cref="PreloadInTests"/> 不先載：
        /// 合照真的開始時才載、測試會等它（不會有一個載到一半的模型留到測試結束之後）。
        /// </summary>
        public void Preload()
        {
            if (GameSettings.TestMode && !PreloadInTests) return;
            BeginLoad();
        }

        /// <summary>開始在背景載入（已經在載或載好了就什麼都不做）。</summary>
        public void BeginLoad()
        {
            if (_actor != null || (_loading != null && !_loading.IsCompleted)) return;
            if (_root == null) _root = GetComponentInParent<GameRoot>();
            if (_definition == null) _definition = LoadDefinition();
            if (_root == null || _root.Characters == null || _definition == null)
            {
                LastMessage = _definition == null ? "找不到男主角的角色定義檔（Resources/Player）" : "還沒準備好";
                return;
            }
            StartCoroutine(LoadRoutine());
        }

        IEnumerator LoadRoutine()
        {
            CharacterDefinition definition = DefinitionForThisLoad();
            LoadCount++;
            // 放在很低的地方生成，載好的那一刻（ModelLoaded）就藏起來：不會有任何一幀被畫出來
            Task<CharacterActor> task = _root.Characters.SpawnAsync(definition, new Vector3(0f, -500f, 0f), 0f);
            _loading = task;
            while (!task.IsCompleted) yield return null;
            CharacterActor actor = task.Status == TaskStatus.RanToCompletion ? task.Result : null;
            if (_loading != task)
            {
                // 載入途中被放掉了（換地點）
                if (actor != null) Destroy(actor.gameObject);
                yield break;
            }
            _loading = null;
            if (actor == null)
            {
                LastMessage = "男主角沒有生成（見 Console）";
                yield break;
            }
            Prepare(actor);
            _actor = actor;
            _loadedPath = CharacterLoader.ModelPathOf(actor);
            _heightApplied = false;
            bool fellBack = !actor.IsPlaceholder && _definition != null && !SamePath(_loadedPath, Path.Combine(Application.streamingAssetsPath, _definition.vrmFile))
                && IsFallbackModel(_loadedPath);
            LastMessage = actor.IsPlaceholder ? "男主角的模型找不到，用膠囊佔位"
                : fellBack ? "男主角的公版模型不在這台電腦上，先用乘客的母版：" + Path.GetFileName(_loadedPath)
                : "男主角載好了：" + Path.GetFileName(_loadedPath);
            Action<CharacterActor> handlers = Loaded;
            if (handlers != null)
                foreach (Action<CharacterActor> h in handlers.GetInvocationList())
                {
                    try { h(actor); }
                    catch (Exception e) { Debug.LogException(e); }
                }
        }

        /// <summary>
        /// 這一次要載的定義檔：要載的檔（<see cref="ResolveModelPath"/>）不是定義檔原本的那一個時，複製一份定義檔換掉 vrmFile（不改原本的定義檔）。
        /// </summary>
        CharacterDefinition DefinitionForThisLoad()
        {
            string path = ResolveModelPath(_definition);
            if (string.IsNullOrEmpty(path) || SamePath(path, Path.Combine(Application.streamingAssetsPath, _definition.vrmFile))) return _definition;
            CharacterDefinition copy = Instantiate(_definition);
            copy.name = _definition.name;
            copy.vrmFile = path;
            return copy;
        }

        /// <summary>
        /// 男主角這一次要載的模型檔（完整路徑）：<see cref="ModelPathProvider"/> 給的檔，沒有就是定義檔的 vrmFile；那個檔不在時退回 <see cref="DefaultFallbackModels"/>
        /// 裡第一個存在的（乘客的紺青西裝母版）；都不在時回傳原本那一個（<see cref="CharacterLoader"/> 會放膠囊，不報錯）。沒有定義檔時是 null。
        /// 你的造型畫面也用這個（展示台上載的和合照裡的是同一個檔）。
        /// </summary>
        public static string ResolveModelPath(CharacterDefinition definition = null)
        {
            if (definition == null) definition = LoadDefinition();
            if (definition == null) return null;
            string provided = null;
            try { provided = ModelPathProvider?.Invoke(definition); }
            catch (Exception e) { Debug.LogException(e); }
            string primary = !string.IsNullOrEmpty(provided) ? provided : Path.Combine(Application.streamingAssetsPath, definition.vrmFile ?? string.Empty);
            if (File.Exists(primary)) return primary;
            foreach (string file in FallbackModelsOverride ?? DefaultFallbackModels)
            {
                if (string.IsNullOrEmpty(file)) continue;
                string path = Path.Combine(Application.streamingAssetsPath, file);
                if (File.Exists(path)) return path;
            }
            return primary;
        }

        /// <summary>這個檔是不是退回用的母版（<see cref="DefaultFallbackModels"/> 或測試換的那一份）。</summary>
        static bool IsFallbackModel(string path)
        {
            foreach (string file in FallbackModelsOverride ?? DefaultFallbackModels)
                if (!string.IsNullOrEmpty(file) && SamePath(path, Path.Combine(Application.streamingAssetsPath, file))) return true;
            return false;
        }

        static bool SamePath(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return string.IsNullOrEmpty(a) == string.IsNullOrEmpty(b);
            try
            {
                return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>她專用的元件拿掉（個人空間、準心的膠囊），站姿換成男性的放鬆站姿；藏起來。</summary>
        void Prepare(CharacterActor actor)
        {
            if (actor.gameObject.activeSelf) actor.gameObject.SetActive(false);
            actor.name = "男主角（" + (actor.Definition != null ? actor.Definition.name : "Player") + "）";
            // 物件還沒啟用過（載好的那一刻就藏起來了）：馬上拿掉，不會有任何一幀留著
            foreach (CharacterPresence presence in actor.GetComponentsInChildren<CharacterPresence>(true)) DestroyImmediate(presence);
            foreach (Collider c in actor.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            MakeFaceShadowless(actor.gameObject);
            Animator animator = actor.Body != null ? actor.Body.Animator : actor.GetComponentInChildren<Animator>(true);
            RuntimeAnimatorController stand = MaleStandController();
            if (animator != null && stand != null) animator.runtimeAnimatorController = stand;
            if (actor.Gaze != null && _root != null && _root.Rig != null && _root.Rig.Camera != null) actor.Gaze.Viewer = _root.Rig.Camera.transform;
            _naturalHeight = 0f;
        }

        /// <summary>
        /// 臉（名字是 Face 開頭的蒙皮網格）不接別人投過來的影子：頭髮的影子落在臉上會變成一條一條的亮帶（<see cref="CharacterFade.SetShadowless"/>）。
        /// 回傳改了幾個材質。下一段（你的造型）換了臉之後，新的臉也要呼叫一次。
        /// </summary>
        public static int MakeFaceShadowless(GameObject model)
        {
            if (model == null) return 0;
            int changed = 0;
            foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name.StartsWith("Face", StringComparison.Ordinal)) changed += CharacterFade.SetShadowless(r, true);
            return changed;
        }

        /// <summary>
        /// 男性乘客的放鬆站姿（乘客目錄的第一種；乘客的母版開機時已經載好）。母版沒有載入（例如測試關掉了乘客）時是 null：用定義檔的 Animator。
        /// 不在這裡載入母版（換一個 Animator 載入會把場上乘客的母版整個重載）。你的造型的展示台也用這個站姿（和合照一樣）。
        /// </summary>
        public static RuntimeAnimatorController MaleStandController()
        {
            RuntimeAnimatorController controller = PassengerModelBank.StandController(PassengerSex.Male, 0f);
            return controller is AnimatorOverrideController ? controller : null;
        }

        /// <summary>載好的那一刻（在第一次被畫出來之前）：是這裡在載的男主角就先藏起來。</summary>
        void OnModelLoaded(CharacterActor actor)
        {
            if (actor == null || actor.CharacterId != CharacterIds.Player || _loading == null) return;
            if (actor.gameObject.activeSelf) actor.gameObject.SetActive(false);
        }

        /// <summary>
        /// 擺出來：站在 position（腳下）、面向 facing（水平）。還沒載好時回傳 false。擺在 CharacterLoader 底下（和她同一個地方），
        /// 啟用後量一次原本的身高（調身高、量骨頭用）。
        /// </summary>
        public bool Show(Vector3 position, Vector3 facing)
        {
            if (_actor == null) return false;
            facing.y = 0f;
            Quaternion rotation = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing.normalized, Vector3.up) : Quaternion.identity;
            _actor.transform.SetPositionAndRotation(position, rotation);
            if (!_actor.gameObject.activeSelf) _actor.gameObject.SetActive(true);
            Animator animator = _actor.Body != null ? _actor.Body.Animator : null;
            if (animator != null)
            {
                animator.Play(CharacterAnimatorIds.StandIdle, 0, 0f);
                animator.Update(0f);
            }
            if (_naturalHeight <= 0f && !_actor.IsPlaceholder) _naturalHeight = MeasureStandingHeight(_actor) / Mathf.Max(1e-4f, _actor.transform.lossyScale.y);
            ApplyHeight();
            _shown = true;
            return true;
        }

        /// <summary>
        /// 你選的身高（<see cref="HeightProvider"/>）換算成整體縮放：選的身高 ÷ 量到的原本身高（含頭的大小、腿長這些滑桿之後的）。
        /// 沒有選身高時：之前是這裡縮放的就還原成 1；別人設的縮放（截圖的工具）不動。
        /// </summary>
        void ApplyHeight()
        {
            if (_actor == null || _actor.IsPlaceholder || _naturalHeight <= 0f) return;
            float want = 0f;
            try { want = HeightProvider != null ? HeightProvider() : 0f; }
            catch (Exception e) { Debug.LogException(e); }
            Transform parent = _actor.transform.parent;
            float parentScale = parent != null ? Mathf.Max(1e-4f, parent.lossyScale.y) : 1f;
            if (want > 0.3f)
            {
                _actor.transform.localScale = Vector3.one * (want / _naturalHeight / parentScale);
                _heightApplied = true;
            }
            else if (_heightApplied)
            {
                _actor.transform.localScale = Vector3.one;
                _heightApplied = false;
            }
        }

        /// <summary>
        /// 你的造型改了（頭的大小、腿長這些會改變原本的身高；或改了選的身高）：下一次擺出來時重新量原本的身高、重新換算縮放。現在擺著的話馬上重算。
        /// </summary>
        public void ResetNaturalHeight()
        {
            _naturalHeight = 0f;
            if (!IsShown || _actor.IsPlaceholder) return;
            _naturalHeight = MeasureStandingHeight(_actor) / Mathf.Max(1e-4f, _actor.transform.lossyScale.y);
            ApplyHeight();
        }

        /// <summary>收回（不啟用；模型留著，同一次約會再拍不用重載）。</summary>
        public void Hide()
        {
            _shown = false;
            if (_actor != null && _actor.gameObject.activeSelf) _actor.gameObject.SetActive(false);
        }

        /// <summary>放掉（換地點、回標題）：刪掉模型（貼圖跟著釋放），載入中的也不要了。</summary>
        public void Release()
        {
            _shown = false;
            _loading = null;
            if (_actor != null) Destroy(_actor.gameObject);
            _actor = null;
            _loadedPath = null;
            _naturalHeight = 0f;
            _heightApplied = false;
        }

        /// <summary>
        /// 等它載好（沒有在載就開始載）：最多 timeout 秒。合照的淡出期間用。
        /// </summary>
        public IEnumerator WaitLoaded(float timeout)
        {
            if (_actor == null && (_loading == null || _loading.IsCompleted)) BeginLoad();
            float until = Time.realtimeSinceStartup + timeout;
            while (_actor == null && _loading != null && Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>站姿下所有網格烘出來的最高點（公尺，含縮放）：調身高時換算縮放用。</summary>
        public static float MeasureStandingHeight(CharacterActor actor)
        {
            if (actor == null) return 0f;
            float floor = actor.transform.position.y;
            float top = float.NegativeInfinity;
            var baked = new Mesh();
            var vertices = new System.Collections.Generic.List<Vector3>();
            try
            {
                foreach (SkinnedMeshRenderer r in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (r.sharedMesh == null) continue;
                    r.BakeMesh(baked, true);
                    baked.GetVertices(vertices);
                    Matrix4x4 toWorld = r.transform.localToWorldMatrix;
                    foreach (Vector3 v in vertices) top = Mathf.Max(top, toWorld.MultiplyPoint3x4(v).y);
                }
            }
            finally
            {
                Destroy(baked);
            }
            return float.IsNegativeInfinity(top) ? 0f : top - floor;
        }

        // ---- 背景乘客的選角（設計第 7.4 節）----

        /// <summary>
        /// 男主角現在的「臉、髮型」是乘客目錄裡哪一個母版的（母版 id 的一對）；不是乘客的母版（例如之後自己採用的模型）時兩個都是空字串。
        /// 預設照定義檔的模型檔名找（01-Navy-Tailoring.vrm → m_navy 的臉和髮型）；下一段換了臉、髮型時改 <see cref="FaceHairProvider"/>。
        /// </summary>
        public static (string Face, string Hair) FaceHairMasterIds(PassengerCatalog catalog)
        {
            if (FaceHairProvider != null)
            {
                try { return FaceHairProvider(catalog); }
                catch (Exception e) { Debug.LogException(e); }
            }
            CharacterDefinition definition = LoadDefinition();
            if (catalog == null || definition == null || string.IsNullOrEmpty(definition.vrmFile)) return (string.Empty, string.Empty);
            string file = Path.GetFileName(definition.vrmFile);
            foreach (PassengerMasterEntry entry in catalog.masters)
                if (entry != null && string.Equals(entry.vrmFile, file, StringComparison.OrdinalIgnoreCase)) return (entry.id, entry.id);
            // 不是母版、但臉和髮型來自母版的模型（男主角公版：m_navy）。公版不在、退回紺青西裝母版時也是 m_navy，結果一樣
            foreach ((string File, string Face, string Hair) d in DerivedFaceHair)
                if (string.Equals(d.File, file, StringComparison.OrdinalIgnoreCase)) return (d.Face, d.Hair);
            return (string.Empty, string.Empty);
        }

        /// <summary>下一段（你的造型）用：男主角現在的臉、髮型是哪個母版的。null 時照定義檔的模型。</summary>
        public static Func<PassengerCatalog, (string Face, string Hair)> FaceHairProvider;
    }
}
