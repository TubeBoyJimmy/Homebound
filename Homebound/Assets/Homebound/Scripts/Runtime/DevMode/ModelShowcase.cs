using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UniGLTF;
using UniGLTF.Extensions.VRMC_vrm;
using UniVRM10;
using UniVRM10.Migration;
using Homebound.Runtime.Characters;
using Debug = UnityEngine.Debug;

namespace Homebound.Runtime.DevMode
{
    public enum ShowcasePose
    {
        Stand,
        Sit,
        Walk,
    }

    public enum ShowcaseView
    {
        Front,
        Back,
        Side,
        Face,
        FullBody,
    }

    public enum ShowcaseState
    {
        Empty,
        Loading,
        Ready,
        Failed,
    }

    /// <summary>展示台上載入好的模型。</summary>
    public sealed class ShowcaseModel
    {
        public string Path;
        public string FileName;
        public long SizeBytes;
        public Vrm10Instance Vrm;
        public Animator Animator;
        public CharacterBody Body;
        public ModelStats Stats;
        public ModelLicenseDetails License;
        /// <summary>從按下去到可以看，花了幾秒（讀檔、建模型、換著色器、量數字）。</summary>
        public float LoadSeconds;
        /// <summary>檔案的 SHA-256（背景算，算好之前是 null）。</summary>
        public string Sha256;
        /// <summary>載入時的說明（例如找不到裙子、有材質不是 MToon10）。</summary>
        public readonly List<string> Notes = new List<string>();
        public GameObject Root => Vrm != null ? Vrm.gameObject : null;
    }

    /// <summary>
    /// 開發者模式的展示台：在離所有地點很遠的地方（<see cref="DevModeSpec.StageOrigin"/>）放一個乾淨的小台子，用另一個鏡頭畫到
    /// RenderTexture（視窗中間顯示它）。關掉視窗時整個刪掉，回到原本的畫面。
    /// <list type="bullet">
    /// <item>載入照遊戲的做法：<c>Vrm10.LoadPathAsync</c>（授權從 meta 讀）→ 先建 Runtime 再移動（不然動畫會變鏡像）→
    /// 遊戲的 Animator（女主角的定義檔用的那一個）→ <see cref="CharacterFade.Attach"/>（著色器換成專案的 <c>Homebound/MToon10 Fade</c>）→
    /// <see cref="CharacterBody"/>（坐姿、併腿、通勤包）→ 有裙子時 <see cref="SkirtHemCap"/>。看到的就是遊戲裡的樣子。
    /// 不掛 CharacterPresence、CharacterActor：展示台上的不是遊戲裡的角色（不能讓遊戲把它當成她）。</item>
    /// <item>開著視窗時遊戲是暫停的（timeScale = 0），所以展示台自己用「不受暫停影響的時間」：Animator 用 UnscaledTime；
    /// 表情、眨眼自己設權重；彈簧骨（頭髮、裙子）：載入時給 UniVRM 一個什麼都不做的版本（遊戲裡是全域的 FastSpringBoneService 用 Time.deltaTime 算，
    /// 暫停時是 0），展示台另外替這個模型建一份 UniVRM 的 <see cref="Vrm10FastSpringboneRuntimeStandalone"/>，每一幀用不受暫停影響的時間推進一次。
    /// 不動全域的服務，場景裡的她照樣跟著遊戲暫停。</item>
    /// <item>燈光是中性的：展示台的鏡頭畫的時候（<see cref="RenderPipelineManager.beginCameraRendering"/>）關掉場景的燈、打開展示台的兩盞燈、
    /// 環境光換成均勻的淺灰、不要霧，畫完馬上換回來；遊戲的鏡頭看到的完全不受影響。</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(11010)]
    public sealed class ModelShowcase : MonoBehaviour
    {
        public ShowcaseState State { get; private set; } = ShowcaseState.Empty;
        /// <summary>給使用者看的一句話（載入中、失敗的原因）。</summary>
        public string Message { get; private set; } = string.Empty;
        public ShowcaseModel Model { get; private set; }
        /// <summary>正在載入的檔（完整路徑）。</summary>
        public string LoadingPath { get; private set; }
        public float LoadingSeconds => _loadWatch != null ? (float)_loadWatch.Elapsed.TotalSeconds : 0f;
        public ShowcasePose Pose { get; private set; } = ShowcasePose.Stand;
        public ShowcaseView View { get; private set; } = ShowcaseView.FullBody;
        public FaceExpression Expression { get; private set; } = FaceExpression.Neutral;
        /// <summary>表情自動輪流（每 <see cref="DevModeSpec.ExpressionCycleSeconds"/> 秒換一個）。</summary>
        public bool AutoExpressions { get; set; }
        /// <summary>有沒有走路的動畫（<see cref="DevModeClips"/>）。</summary>
        public bool HasWalk => _walkController != null;
        public Camera Camera => _camera;
        public RenderTexture Target => _target;
        public ShowcaseStage Stage => _stage;

        // 鏡頭（繞著看的那一點轉）
        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = 6f;
        public float Distance { get; private set; } = 4f;
        public float TargetHeight { get; private set; } = 0.85f;

        RuntimeAnimatorController _controller;
        AnimatorOverrideController _walkController;
        Camera _camera;
        RenderTexture _target;
        ShowcaseStage _stage;
        Light _key;
        Light _fill;
        CancellationTokenSource _loadCancel;
        int _loadGeneration;
        Stopwatch _loadWatch;
        /// <summary>展示台上的模型自己的彈簧骨計算（見類別的說明）。</summary>
        Vrm10FastSpringboneRuntimeStandalone _spring;
        readonly HashSet<FaceExpression> _supported = new HashSet<FaceExpression>();
        float _expressionTimer;
        float _blinkTimer;
        bool _visible = true;

        // 鏡頭畫的時候換掉的東西
        readonly List<Light> _turnedOff = new List<Light>();
        bool _overriding;
        SphericalHarmonicsL2 _savedProbe;
        SphericalHarmonicsL2 _neutralProbe;
        bool _savedFog;

        /// <summary>現在有幾個展示台（測試用：開關之後有沒有留下東西）。</summary>
        public static int LiveCount { get; private set; }
        /// <summary>還在讀的模型有幾個（包括展示台關掉之後、UniVRM 還沒讀完的；讀完會自己刪掉）。</summary>
        public static int LoadsInFlight { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            LiveCount = 0;
            LoadsInFlight = 0;
        }

        /// <summary>
        /// 建一個展示台。controller：遊戲的角色 Animator（女主角的定義檔用的那一個，坐姿、站姿和遊戲裡一樣）。
        /// </summary>
        public static ModelShowcase Create(Transform parent, RuntimeAnimatorController controller)
        {
            var go = new GameObject("開發者模式的展示台");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = DevModeSpec.StageOrigin;
            go.layer = DevModeSpec.StageLayer;
            var showcase = go.AddComponent<ModelShowcase>();
            showcase.Build(controller);
            return showcase;
        }

        void Build(RuntimeAnimatorController controller)
        {
            LiveCount++;
            _controller = controller;
            _stage = new ShowcaseStage(transform);

            var camGo = new GameObject("展示台的鏡頭");
            camGo.transform.SetParent(transform, false);
            camGo.layer = DevModeSpec.StageLayer;
            _camera = camGo.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = DevModeSpec.Background;
            _camera.cullingMask = 1 << DevModeSpec.StageLayer;
            _camera.fieldOfView = DevModeSpec.CameraFov;
            _camera.nearClipPlane = DevModeSpec.CameraNear;
            _camera.farClipPlane = DevModeSpec.CameraFar;
            _camera.depth = -50f;
            _camera.allowMSAA = false;
            UniversalAdditionalCameraData data = _camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.renderShadows = true;
            data.volumeLayerMask = 0; // 地點的後製（Bloom 之類）不套在展示台上，只用專案預設的（全部是關的）
            _camera.enabled = false; // 有目標貼圖之後才畫

            _key = MakeLight("主光", DevModeSpec.KeyLightColor, DevModeSpec.KeyLightIntensity, DevModeSpec.KeyLightEuler, LightShadows.Soft);
            _fill = MakeLight("補光", DevModeSpec.FillLightColor, DevModeSpec.FillLightIntensity, DevModeSpec.FillLightEuler, LightShadows.None);
            _neutralProbe = new SphericalHarmonicsL2();
            _neutralProbe.AddAmbientLight(DevModeSpec.Ambient);

            DevModeClips clips = DevModeClips.Load();
            if (controller != null && clips != null && clips.walk != null)
            {
                var walk = new AnimatorOverrideController(controller) { name = "開發者模式：走路" };
                var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                walk.GetOverrides(overrides);
                bool replaced = false;
                for (int i = 0; i < overrides.Count; i++)
                    if (overrides[i].Key != null && overrides[i].Key.name == CharacterAnimatorIds.StandIdleClip)
                    {
                        overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(overrides[i].Key, clips.walk);
                        replaced = true;
                    }
                if (replaced)
                {
                    walk.ApplyOverrides(overrides);
                    _walkController = walk;
                }
                else Destroy(walk);
            }

            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
            ApplyView(View);
        }

        Light MakeLight(string name, Color color, float intensity, Vector3 euler, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(euler);
            go.layer = DevModeSpec.StageLayer;
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows;
            light.shadowStrength = 0.55f;
            light.cullingMask = 1 << DevModeSpec.StageLayer;
            light.enabled = false; // 只在展示台的鏡頭畫的時候打開（OnBeginCamera）
            return light;
        }

        // ================================================================ 目標貼圖、要不要畫

        /// <summary>展示台的畫面大小（像素）。大小變了就換一張貼圖。</summary>
        public void EnsureTarget(int width, int height)
        {
            width = Mathf.Clamp(width, 64, 4096);
            height = Mathf.Clamp(height, 64, 4096);
            if (_target != null && _target.width == width && _target.height == height) return;
            ReleaseTarget();
            _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "開發者模式：展示台的畫面",
                antiAliasing = 1,
            };
            _target.Create();
            _camera.targetTexture = _target;
            _camera.aspect = width / (float)height;
            _camera.enabled = _visible;
            ApplyView(View);
        }

        /// <summary>視窗收起來時不畫（省顯示卡）。</summary>
        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_camera != null) _camera.enabled = visible && _target != null;
        }

        void ReleaseTarget()
        {
            if (_target == null) return;
            if (_camera != null) _camera.targetTexture = null;
            _target.Release();
            Destroy(_target);
            _target = null;
        }

        // ================================================================ 載入

        /// <summary>
        /// 載入這個檔（先刪掉現在的模型）。檔案不對（不存在、太大、不是 VRM…）時馬上失敗，<see cref="Message"/> 有一句說明；
        /// 載入中又選了別的檔、或關掉視窗：前一個取消，載好的也會刪掉，不會留下半個模型。
        /// </summary>
        public void Load(string path)
        {
            Unload();
            int generation = ++_loadGeneration;
            _loadWatch = Stopwatch.StartNew();
            LoadingPath = path;
            VrmFileProbe.Result probe = VrmFileProbe.Check(path, DevModeSpec.MaxModelBytes);
            if (!probe.Ok)
            {
                Fail(probe.Message);
                return;
            }
            State = ShowcaseState.Loading;
            Message = "載入中…";
            _loadCancel = new CancellationTokenSource();
            _ = LoadAsync(path, probe.Size, generation, _loadCancel.Token);
        }

        async Task LoadAsync(string path, long size, int generation, CancellationToken ct)
        {
            LoadsInFlight++;
            try
            {
                await LoadCoreAsync(path, size, generation, ct);
            }
            finally
            {
                LoadsInFlight--;
            }
        }

        async Task LoadCoreAsync(string path, long size, int generation, CancellationToken ct)
        {
            Meta vrm10Meta = null;
            Vrm0Meta vrm0Meta = null;
            Vrm10Instance instance = null;
            try
            {
                // 彈簧骨給什麼都不做的版本：展示台自己算（SetUp 的最後，見類別的說明）
                instance = await Vrm10.LoadPathAsync(path,
                    vrmMetaInformationCallback: (thumbnail, m1, m0) =>
                    {
                        vrm10Meta = m1;
                        vrm0Meta = m0;
                    },
                    ct: ct,
                    springboneRuntime: new Vrm10NopSpringboneRuntime());
            }
            catch (OperationCanceledException)
            {
                return; // UniVRM 取消時自己刪掉載到一半的模型
            }
            catch (Exception e)
            {
                if (this == null || generation != _loadGeneration) return;
                Fail(FriendlyLoadError(e));
                return;
            }
            if (this == null || generation != _loadGeneration || ct.IsCancellationRequested)
            {
                if (instance != null) Destroy(instance.gameObject);
                return;
            }
            if (instance == null)
            {
                Fail("模型讀取失敗（UniVRM 沒有傳回模型）");
                return;
            }
            try
            {
                Model = SetUp(instance, path, size, ModelLicenseDetails.Read(vrm10Meta, vrm0Meta, System.IO.Path.GetFileName(path)));
            }
            catch (Exception e)
            {
                Destroy(instance.gameObject);
                Model = null;
                Fail(e is ShowcaseSetupException ? e.Message : "模型設定失敗：" + e.Message);
                if (!(e is ShowcaseSetupException)) Debug.LogWarning("[開發者模式] 模型設定失敗：" + e);
                return;
            }
            _loadWatch.Stop();
            Model.LoadSeconds = (float)_loadWatch.Elapsed.TotalSeconds;
            State = ShowcaseState.Ready;
            Message = string.Empty;
            LoadingPath = null;
            SetPose(ShowcasePose.Stand);
            ApplyView(View);
            // 檔案的雜湊在背景算（大的檔要一點時間），算好之後才知道是不是已經採用過
            ShowcaseModel model = Model;
            try
            {
                model.Sha256 = await Task.Run(() => OutfitCatalog.Sha256Of(path));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                model.Notes.Add("算不出檔案的 SHA-256：" + VrmFileProbe.ShortReason(e));
            }
        }

        sealed class ShowcaseSetupException : Exception
        {
            public ShowcaseSetupException(string message) : base(message) { }
        }

        ShowcaseModel SetUp(Vrm10Instance instance, string path, long size, ModelLicenseDetails license)
        {
            Animator animator = instance.GetComponent<Animator>();
            if (animator == null || !animator.isHuman || animator.avatar == null || !animator.avatar.isValid)
                throw new ShowcaseSetupException("這個模型不是有效的人形（Humanoid），遊戲的動畫不能用");
            // 和 CharacterLoader 一樣：一定要在移動或旋轉之前建立 Runtime（UniVRM 的控制骨架會記下這時的姿勢，晚了動畫會變成鏡像）
            try
            {
                _ = instance.Runtime;
            }
            catch (Exception)
            {
                throw new ShowcaseSetupException("這個模型缺必要的骨頭（例如頭），UniVRM 不能動它");
            }

            GameObject go = instance.gameObject;
            go.name = "展示台上的模型：" + System.IO.Path.GetFileName(path);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            animator.runtimeAnimatorController = _controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime; // 開著視窗時遊戲暫停，展示台照樣動
            foreach (SkinnedMeshRenderer skinned in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                skinned.updateWhenOffscreen = true;

            var model = new ShowcaseModel
            {
                Path = path,
                FileName = System.IO.Path.GetFileName(path),
                SizeBytes = size,
                Vrm = instance,
                Animator = animator,
                License = license,
            };
            var body = go.AddComponent<CharacterBody>();
            body.Init(animator);
            model.Body = body;
            // 和遊戲一樣的順序：虛化（換著色器）在裙襬封口之前
            CharacterFade fade = CharacterFade.Attach(go);
            if (!fade.SupportsPartialFade) model.Notes.Add("有材質不是 MToon10：VR 靠太近時她只會「完全看不到」，不會慢慢淡出");
            bool hasSkirt = false;
            foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (Material m in r.sharedMaterials)
                    if (m != null && ModelInspector.IsSkirtName(m.name)) hasSkirt = true;
            if (hasSkirt)
            {
                SkirtHemCap cap = SkirtHemCap.TryAttach(go, body, animator);
                if (cap == null) model.Notes.Add("找到裙子的材質，但裙襬封口掛不上（見 Console 的 [R16] 警告）");
            }

            _supported.Clear();
            _supported.Add(FaceExpression.Neutral);
            if (instance.Vrm != null)
                foreach ((ExpressionPreset preset, VRM10Expression clip) in instance.Vrm.Expression.Clips)
                {
                    if (clip == null || IsEmpty(clip)) continue;
                    switch (preset)
                    {
                        case ExpressionPreset.happy: _supported.Add(FaceExpression.Happy); break;
                        case ExpressionPreset.surprised: _supported.Add(FaceExpression.Surprised); break;
                        case ExpressionPreset.sad: _supported.Add(FaceExpression.Sad); break;
                        case ExpressionPreset.angry: _supported.Add(FaceExpression.Angry); break;
                        case ExpressionPreset.relaxed: _supported.Add(FaceExpression.Relaxed); break;
                    }
                }
            // 眼睛看前方（不是看鏡頭）
            var look = new GameObject("視線的目標").transform;
            look.SetParent(go.transform, false);
            look.localPosition = new Vector3(0f, 1.5f, 2f);
            instance.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
            instance.LookAtTarget = look;

            ShowcaseStage.SetLayer(go, DevModeSpec.StageLayer);

            // 站姿：讓 Animator 和 UniVRM 立刻算一次，再量身高、數字
            animator.Play(CharacterAnimatorIds.StandIdle, 0, 0f);
            animator.Update(0f);
            instance.Runtime.Process();
            model.Stats = ModelInspector.Inspect(instance, measureHeight: true);
            Expression = FaceExpression.Neutral;
            _expressionTimer = 0f;

            // 彈簧骨：這個模型自己的一份（在站姿、還沒擺動時建，記下的初始姿勢才對）
            DisposeSpring();
            var spring = new Vrm10FastSpringboneRuntimeStandalone();
            Task init = spring.InitializeAsync(instance, new ImmediateCaller());
            if (init.IsCompleted && !init.IsFaulted) _spring = spring;
            else
            {
                spring.Dispose();
                model.Notes.Add("彈簧骨（頭髮、裙子的擺動）建不起來，展示台上不會擺動");
            }
            return model;
        }

        void DisposeSpring()
        {
            if (_spring == null) return;
            _spring.Dispose();
            _spring = null;
        }

        static bool IsEmpty(VRM10Expression clip)
        {
            return (clip.MorphTargetBindings == null || clip.MorphTargetBindings.Length == 0)
                && (clip.MaterialColorBindings == null || clip.MaterialColorBindings.Length == 0)
                && (clip.MaterialUVBindings == null || clip.MaterialUVBindings.Length == 0);
        }

        void Fail(string message)
        {
            State = ShowcaseState.Failed;
            Message = message;
            _loadWatch?.Stop();
        }

        /// <summary>載入失敗的原因（白話）。</summary>
        public static string FriendlyLoadError(Exception e)
        {
            Exception inner = e is AggregateException agg && agg.InnerException != null ? agg.GetBaseException() : e;
            string text = inner.Message ?? string.Empty;
            if (inner is IOException || inner is UnauthorizedAccessException) return "讀不到這個檔：" + VrmFileProbe.ShortReason(inner);
            if (text.IndexOf("migrat", StringComparison.OrdinalIgnoreCase) >= 0)
                return "這個 VRM 0.x 的檔轉換失敗（檔案可能壞了，或用了不支援的設定）：" + Short(text);
            return "模型讀取失敗（檔案可能壞了）：" + Short(text);
        }

        static string Short(string text)
        {
            text = text.Replace('\n', ' ').Replace('\r', ' ');
            return text.Length > 120 ? text.Substring(0, 120) + "…" : text;
        }

        /// <summary>刪掉現在的模型（載入中的也取消）。</summary>
        public void Unload()
        {
            _loadGeneration++;
            if (_loadCancel != null)
            {
                _loadCancel.Cancel();
                _loadCancel.Dispose();
                _loadCancel = null;
            }
            DisposeSpring();
            if (Model != null)
            {
                if (Model.Body != null && Model.Body.IsSeated) Model.Body.ResetToStanding();
                if (Model.Root != null) Destroy(Model.Root);
                Model = null;
            }
            _stage?.SetBenchVisible(false);
            _stage?.ShowHeight(0f);
            State = ShowcaseState.Empty;
            Message = string.Empty;
            LoadingPath = null;
        }

        // ================================================================ 姿勢、表情

        /// <summary>站著（遊戲的放鬆站姿）、坐著（遊戲的坐姿，坐在電車座位高的方塊上）、走路（原地走的循環）。</summary>
        public bool SetPose(ShowcasePose pose)
        {
            if (pose == ShowcasePose.Walk && !HasWalk) return false;
            Pose = pose;
            ShowcaseModel model = Model;
            _stage.SetBenchVisible(pose == ShowcasePose.Sit && model != null);
            if (model == null) return true;
            CharacterBody body = model.Body;
            Animator animator = model.Animator;
            // 先回到站姿（讓出座位、回到台子中央）
            if (body.IsSeated || pose != ShowcasePose.Sit) body.ResetToStanding();
            RuntimeAnimatorController wanted = pose == ShowcasePose.Walk ? _walkController : _controller;
            if (animator.runtimeAnimatorController != wanted) animator.runtimeAnimatorController = wanted;
            model.Root.transform.localPosition = Vector3.zero;
            model.Root.transform.localRotation = Quaternion.identity;
            if (pose == ShowcasePose.Sit)
            {
                if (!_stage.Seat.IsOccupied) body.SitOn(_stage.Seat, animate: false);
                // 第一次坐下時遊戲才產生通勤包、深色布料（在預設的圖層）：放到展示台的圖層，展示台的鏡頭才看得到
                ShowcaseStage.SetLayer(model.Root, DevModeSpec.StageLayer);
            }
            else
            {
                animator.Play(CharacterAnimatorIds.StandIdle, 0, 0f);
            }
            _stage.ShowHeight(pose == ShowcasePose.Stand ? model.Stats.HeightMeters : 0f);
            ApplyView(View);
            return true;
        }

        /// <summary>模型有沒有這個表情（VRM 的預設表情有內容的）。</summary>
        public bool Supports(FaceExpression expression) => _supported.Contains(expression);

        /// <summary>換下一個表情（只換模型有的；順序和除錯面板的 F2 一樣）。</summary>
        public FaceExpression NextExpression()
        {
            int start = Array.IndexOf(CharacterFace.CycleOrder, Expression);
            for (int step = 1; step <= CharacterFace.CycleOrder.Length; step++)
            {
                FaceExpression next = CharacterFace.CycleOrder[(start + step) % CharacterFace.CycleOrder.Length];
                if (Supports(next))
                {
                    SetExpression(next);
                    break;
                }
            }
            return Expression;
        }

        public void SetExpression(FaceExpression expression)
        {
            if (!Supports(expression)) expression = FaceExpression.Neutral;
            Expression = expression;
            _expressionTimer = 0f;
        }

        void ApplyExpression()
        {
            ShowcaseModel model = Model;
            if (model == null || model.Vrm == null) return;
            Vrm10RuntimeExpression expression = model.Vrm.Runtime.Expression;
            foreach (FaceExpression e in CharacterFace.CycleOrder)
            {
                if (e == FaceExpression.Neutral) continue;
                expression.SetWeight(CharacterFace.KeyOf(e), e == Expression ? 1f : 0f);
            }
            // 眨眼（每 3.5 秒一次，曲線和遊戲的 CharacterBlink 一樣）
            float t = _blinkTimer - (DevModeSpec.BlinkIntervalSeconds - 0.2f);
            expression.SetWeight(ExpressionKey.Blink, t > 0f ? CharacterBlink.Curve(t) : 0f);
        }

        // ================================================================ 鏡頭

        /// <summary>五個視角：正面、背面、側面（全身），臉的特寫，全身（斜前方，看得到刻度尺和人形）。</summary>
        public void ApplyView(ShowcaseView view)
        {
            View = view;
            float height = ModelHeight();
            bool seated = Pose == ShowcasePose.Sit;
            float top = seated ? Mathf.Max(0.9f, height * 0.78f) : Mathf.Max(1.0f, height);
            switch (view)
            {
                case ShowcaseView.Face:
                    Yaw = 0f;
                    Pitch = 4f;
                    TargetHeight = HeadHeight(top - 0.1f);
                    Distance = 0.62f;
                    _faceLift = 0f;
                    break;
                case ShowcaseView.FullBody:
                    // 斜前方，看得到旁邊的刻度尺和 1.6 公尺的人形
                    Yaw = 24f;
                    Pitch = 10f;
                    TargetHeight = top * 0.5f;
                    Distance = FitDistance(top + 0.15f, 2.7f);
                    break;
                default:
                    Yaw = view == ShowcaseView.Back ? 180f : view == ShowcaseView.Side ? 90f : 0f;
                    Pitch = 7f;
                    TargetHeight = top * 0.5f;
                    Distance = FitDistance(top + 0.1f, 1.1f);
                    break;
            }
            ClampCamera();
            // 五個固定的視角：鏡頭至少在站著、坐著的人的眼睛高度（1.2 公尺），不從下往上看
            float y = TargetHeight + Mathf.Sin(Pitch * Mathf.Deg2Rad) * Distance;
            if (y < DevModeSpec.PresetMinCameraHeight)
                Pitch = Mathf.Min(DevModeSpec.MaxPitch, Mathf.Asin(Mathf.Clamp01((DevModeSpec.PresetMinCameraHeight - TargetHeight) / Distance)) * Mathf.Rad2Deg);
            PlaceCamera();
        }

        /// <summary>拖曳繞著轉（度）。</summary>
        public void Orbit(float yawDelta, float pitchDelta)
        {
            Yaw = Mathf.Repeat(Yaw + yawDelta, 360f);
            Pitch += pitchDelta;
            ClampCamera();
            PlaceCamera();
        }

        /// <summary>拉近拉遠（正的是拉近）。</summary>
        public void Zoom(float amount)
        {
            Distance *= Mathf.Exp(-amount);
            ClampCamera();
            PlaceCamera();
        }

        /// <summary>視點上下移（公尺）。臉的特寫時是「頭的上下」（看的那一點跟著頭走）。</summary>
        public void MoveTarget(float meters)
        {
            if (View == ShowcaseView.Face) _faceLift = Mathf.Clamp(_faceLift + meters, -0.4f, 0.4f);
            else TargetHeight += meters;
            ClampCamera();
            PlaceCamera();
        }

        void ClampCamera()
        {
            Distance = Mathf.Clamp(Distance, DevModeSpec.MinDistance, DevModeSpec.MaxDistance);
            TargetHeight = Mathf.Clamp(TargetHeight, DevModeSpec.MinTargetHeight, DevModeSpec.MaxTargetHeight);
            Pitch = Mathf.Clamp(Pitch, DevModeSpec.MinPitch, DevModeSpec.MaxPitch);
            // 鏡頭不低於 MinCameraHeight：太低時把俯角加大
            float y = TargetHeight + Mathf.Sin(Pitch * Mathf.Deg2Rad) * Distance;
            if (y < DevModeSpec.MinCameraHeight)
            {
                float sin = Mathf.Clamp((DevModeSpec.MinCameraHeight - TargetHeight) / Distance, -1f, 1f);
                Pitch = Mathf.Clamp(Mathf.Asin(sin) * Mathf.Rad2Deg, DevModeSpec.MinPitch, DevModeSpec.MaxPitch);
            }
        }

        void PlaceCamera()
        {
            if (_camera == null) return;
            Vector3 target = transform.TransformPoint(new Vector3(0f, TargetHeight, 0f));
            // 臉的特寫：看的那一點跟著頭的骨頭（走路時頭會往前、上下晃；坐下、站起之後高度也不一樣）
            Transform head = View == ShowcaseView.Face ? HeadBone() : null;
            if (head != null) target = head.position + Vector3.up * (FaceAboveHeadBone + _faceLift);
            // Yaw 0：在模型正前方（模型面向 +Z）；90：在模型的右手邊（+X）；Pitch 正的是從上往下看
            float flat = Mathf.Cos(Pitch * Mathf.Deg2Rad) * Distance;
            var offset = new Vector3(Mathf.Sin(Yaw * Mathf.Deg2Rad) * flat, Mathf.Sin(Pitch * Mathf.Deg2Rad) * Distance, Mathf.Cos(Yaw * Mathf.Deg2Rad) * flat);
            _camera.transform.position = target + transform.rotation * offset;
            _camera.transform.rotation = Quaternion.LookRotation(target - _camera.transform.position, Vector3.up);
        }

        /// <summary>鏡頭現在的高度（離地，公尺）。</summary>
        public float CameraHeight => _camera != null ? _camera.transform.position.y - transform.position.y : 0f;

        /// <summary>鏡頭要退多遠，才放得下這麼高的東西（也看寬度）。</summary>
        float FitDistance(float height, float width)
        {
            float vHalf = DevModeSpec.CameraFov * 0.5f * Mathf.Deg2Rad;
            float aspect = _camera != null && _camera.aspect > 0f ? _camera.aspect : 0.75f;
            float hHalf = Mathf.Atan(Mathf.Tan(vHalf) * aspect);
            float byHeight = height * 0.5f / Mathf.Tan(vHalf);
            float byWidth = width * 0.5f / Mathf.Tan(hHalf);
            return Mathf.Max(byHeight, byWidth) * 1.06f;
        }

        float ModelHeight()
        {
            ShowcaseModel model = Model;
            return model != null && model.Stats != null && model.Stats.HeightMeters > 0.3f ? model.Stats.HeightMeters : DevModeSpec.ScaleFigureHeight;
        }

        /// <summary>臉的中心在頭的骨頭（脖子上端）上方多高（公尺）。</summary>
        const float FaceAboveHeadBone = 0.06f;
        float _faceLift;

        Transform HeadBone()
        {
            ShowcaseModel model = Model;
            return model != null && model.Animator != null ? model.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
        }

        float HeadHeight(float fallback)
        {
            Transform head = HeadBone();
            return head != null ? transform.InverseTransformPoint(head.position).y + FaceAboveHeadBone : fallback;
        }

        // ================================================================ 每一幀

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _blinkTimer += dt;
            if (_blinkTimer > DevModeSpec.BlinkIntervalSeconds) _blinkTimer = 0f;
            if (AutoExpressions && Model != null)
            {
                _expressionTimer += dt;
                if (_expressionTimer >= DevModeSpec.ExpressionCycleSeconds) NextExpression();
            }
            ApplyExpression();
            // 臉的特寫跟著頭（坐下、站起之後頭的高度不一樣）
            if (View == ShowcaseView.Face && Model != null) PlaceCamera();
        }

        void LateUpdate()
        {
            // UniVRM 的 Vrm10Instance（11000）已經把動畫套到模型上；這裡（11010）推進彈簧骨，裙襬封口（12000）再照最後的骨頭算
            if (_spring != null && Model != null && Model.Root != null)
                _spring.Process(Mathf.Min(Time.unscaledDeltaTime, DevModeSpec.MaxSpringStep));
        }

        // ================================================================ 中性的燈光（只在展示台的鏡頭畫的時候）

        void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _overriding) return;
            _overriding = true;
            _turnedOff.Clear();
            foreach (Light light in FindObjectsByType<Light>())
            {
                if (light == null || !light.enabled || light == _key || light == _fill) continue;
                light.enabled = false;
                _turnedOff.Add(light);
            }
            // 場景的燈都關了，展示台的主光就是最亮的方向光，URP 會拿它當主光：不用改 RenderSettings.sun
            // （它沒有指定時讀出來的是「現在最亮的方向光」，改了再還原反而會把展示台的燈留在全域設定裡）
            _key.enabled = true;
            _fill.enabled = true;
            _savedProbe = RenderSettings.ambientProbe;
            RenderSettings.ambientProbe = _neutralProbe;
            _savedFog = RenderSettings.fog;
            RenderSettings.fog = false;
        }

        void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera) RestoreLighting();
        }

        void RestoreLighting()
        {
            if (!_overriding) return;
            foreach (Light light in _turnedOff)
                if (light != null) light.enabled = true;
            _turnedOff.Clear();
            if (_key != null) _key.enabled = false;
            if (_fill != null) _fill.enabled = false;
            RenderSettings.ambientProbe = _savedProbe;
            RenderSettings.fog = _savedFog;
            _overriding = false;
        }

        void OnDestroy()
        {
            LiveCount--;
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            RestoreLighting();
            _loadGeneration++;
            if (_loadCancel != null)
            {
                _loadCancel.Cancel();
                _loadCancel.Dispose();
                _loadCancel = null;
            }
            DisposeSpring();
            if (Model != null && Model.Root != null) Destroy(Model.Root);
            Model = null;
            if (_walkController != null) Destroy(_walkController);
            ReleaseTarget();
            _stage?.Dispose();
        }
    }
}
