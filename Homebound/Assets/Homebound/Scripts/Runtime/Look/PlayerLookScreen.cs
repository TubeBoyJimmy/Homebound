using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Protagonist;

namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 「你的造型」畫面（IMGUI，和「她的造型」同一個骨架：左欄分組、中間展示台、右欄選項；打開時遊戲暫停；套用／取消／全部還原）。
    /// 另外寫一個類別、重用展示台（<see cref="ModelShowcase"/>）、色塊和換色（<see cref="LookApplier"/>），她的造型（<see cref="LookScreen"/>）一行都不用改。
    /// <list type="bullet">
    /// <item>分組：臉（11 條）、頭和比例（頭的大小、腿長、脖子、肩寬）、身形（胸、腹、腰、手臂、腿、肌肉、胖瘦）——照模型旁邊的滑桿清單列（模型多一條，畫面就多一條）；
    /// 顏色（膚、髮、瞳、外套、襯衫、褲子、鞋子、領帶）、身高、年齡；「隨機一套」。</item>
    /// <item>展示台上的他是男主角模型的另一份（和合照載的是同一個檔），改了立刻看得到；可以切換「平常的臉／微笑」看滑桿和表情合起來的樣子（表情修正鍵照樣算）。
    /// 身高照「量到的原本身高」整體縮放，旁邊的刻度尺和身高線看得出高矮。</item>
    /// <item>按「套用」才記下來（造型小檔、存檔的年齡），合照裡的他下一次就是新的樣子（已經載好的那一份也更新）。「取消」不留下改到一半的樣子。</item>
    /// </list>
    /// </summary>
    public sealed partial class PlayerLookScreen : MonoBehaviour
    {
        public enum Group
        {
            Face,
            Proportions,
            Body,
            Colors,
            Height,
            Age,
        }

        public static readonly Group[] Groups = { Group.Face, Group.Proportions, Group.Body, Group.Colors, Group.Height, Group.Age };

        public bool IsOpen { get; private set; }
        public Group CurrentGroup { get; set; } = Group.Face;
        public LookPart SelectedPart { get; set; } = LookPart.Skin;
        /// <summary>正在改的樣子（還沒套用）。</summary>
        public PlayerLookDraft Draft => _draft;
        public ModelShowcase Showcase => _showcase;
        public LookApplier ShowcaseColors => ShowcaseRoot != null ? ShowcaseRoot.GetComponent<LookApplier>() : null;
        public PlayerShapeApplier ShowcaseShapes => ShowcaseRoot != null ? ShowcaseRoot.GetComponent<PlayerShapeApplier>() : null;
        GameObject ShowcaseRoot => _showcase != null && _showcase.Model != null ? _showcase.Model.Root : null;
        /// <summary>展示台上的他已經換好正在改的樣子（載好、套上去了）。</summary>
        public bool ShowcaseReady => _appliedFor != null && _showcase != null && _appliedFor == _showcase.Model;
        public PlayerShapeManifest Manifest => _manifest;
        /// <summary>沒有清單時的原因（有清單是 null）。</summary>
        public string ManifestProblem => _manifestWhy;
        public string ModelPath => _modelPath;
        public string ModelSha => _modelSha;
        public string Notice { get; private set; } = string.Empty;
        public bool Smiling { get; private set; }
        /// <summary>展示台上的他原本的身高（公尺；滑桿套上之後、縮放之前量的）。</summary>
        public float NaturalHeight => _naturalHeight;
        /// <summary>畫面上顯示的身高（公分）：選了就是選的，沒選是量到的原本身高。</summary>
        public int DisplayHeightCm => _draft.HeightCm > 0 ? _draft.HeightCm : Mathf.RoundToInt(_naturalHeight * 100f);
        public double LastBakeMilliseconds { get; private set; }
        public int OpenCount { get; private set; }
        public int HerAge => _herAge;
        /// <summary>打開時年齡能不能改（開關，見 <see cref="PlayerLookSpec.LockAgeAfterSheKnows"/>）。</summary>
        public bool AgeLocked => _ageLocked;

        GameRoot _root;
        ModelShowcase _showcase;
        ShowcaseModel _appliedFor;
        PlayerLookDraft _draft = new PlayerLookDraft();
        PlayerLookDraft _atOpen = new PlayerLookDraft();
        PlayerShapeManifest _manifest;
        string _manifestWhy;
        string _modelPath;
        string _modelSha = string.Empty;
        float _naturalHeight;
        int _herAge = PlayerLookSpec.HerDefaultAge;
        bool _ageLocked;
        readonly List<Behaviour> _suspended = new List<Behaviour>();
        readonly List<Action> _pending = new List<Action>();
        bool _pausedByUs;
        System.Random _random = new System.Random();

        // ================================================================ 開、關

        /// <summary>打開畫面（不看入口的條件：暫停選單走 <see cref="PlayerLookService.OpenScreen"/>；測試、截圖直接呼叫這裡）。</summary>
        public bool Open(GameRoot root)
        {
            if (IsOpen) return true;
            if (root == null) root = FindAnyObjectByType<GameRoot>();
            if (root == null) return false;
            _root = root;
            Suspend();
            IsOpen = true;
            enabled = true;
            OpenCount++;
            Notice = string.Empty;
            Smiling = false;
            _modelPath = PlayerLookService.ModelPath();
            _modelSha = LookService.Fingerprint(_modelPath);
            _manifest = PlayerLookService.ManifestFor(_modelPath, out _manifestWhy);
            _draft = PlayerLookService.SavedDraft(_modelPath, root.State);
            _atOpen = _draft.Clone();
            _herAge = PlayerLookService.HerAge(root);
            _ageLocked = PlayerLookService.AgeLocked(root.State);
            _naturalHeight = 0f;
            EnsureShowcase();
            _appliedFor = null;
            if (!string.IsNullOrEmpty(_modelPath) && File.Exists(_modelPath)) _showcase.Load(_modelPath);
            else _showcase.Unload();
            return true;
        }

        /// <summary>關掉畫面：沒有套用的改動放掉（場景裡的他本來就沒動）。</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _pending.Clear();
            if (_showcase != null)
            {
                Destroy(_showcase.gameObject);
                _showcase = null;
            }
            _appliedFor = null;
            Resume();
            enabled = false;
        }

        void OnDisable()
        {
            if (IsOpen) Close();
        }

        void OnDestroy()
        {
            if (IsOpen) Close();
        }

        void Suspend()
        {
            _suspended.Clear();
            Behaviour dialogue = _root.Dialogue != null ? _root.Dialogue.View : null;
            foreach (Behaviour b in new Behaviour[] { _root.Desktop, dialogue, _root.Phone, _root.Overlay, _root.Commute })
            {
                if (b == null || !b.enabled) continue;
                b.enabled = false;
                _suspended.Add(b);
            }
            if (!GamePause.IsPaused)
            {
                GamePause.Pause();
                _pausedByUs = true;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Resume()
        {
            foreach (Behaviour b in _suspended)
                if (b != null) b.enabled = true;
            _suspended.Clear();
            if (_pausedByUs && GamePause.IsPaused) GamePause.Resume();
            _pausedByUs = false;
        }

        void EnsureShowcase()
        {
            if (_showcase != null) return;
            RuntimeAnimatorController controller = _root != null && _root.HeroineDefinition != null ? _root.HeroineDefinition.animatorController : null;
            _showcase = ModelShowcase.Create(transform, controller);
        }

        // ================================================================ 每一幀（只在打開時）

        void Update()
        {
            RunPending();
            if (!IsOpen) return;
            if (_root == null || _root.IsVr)
            {
                CancelDraft();
                return;
            }
            if (_showcase != null && _showcase.State == ShowcaseState.Ready && _showcase.Model != null && _appliedFor != _showcase.Model)
            {
                _appliedFor = _showcase.Model;
                SetUpShowcaseModel();
            }
        }

        /// <summary>展示台的模型載好了：男性的站姿（和合照一樣）、換色和滑桿的元件、布景（留刻度尺，藏 1.6 公尺的人形），換上正在改的樣子。</summary>
        void SetUpShowcaseModel()
        {
            ShowcaseModel model = _showcase.Model;
            RuntimeAnimatorController stand = ProtagonistBody.MaleStandController();
            if (stand != null && model.Animator != null)
            {
                model.Animator.runtimeAnimatorController = stand;
                model.Animator.Play(CharacterAnimatorIds.StandIdle, 0, 0f);
                model.Animator.Update(0f);
            }
            LookApplier.Attach(model.Root, Path.GetFileName(_modelPath), _modelSha, forPlayer: true);
            if (_manifest != null) PlayerShapeApplier.Attach(model.Root, _manifest);
            ArrangeStage(_showcase);
            _showcase.SetExpression(Smiling ? FaceExpression.Relaxed : FaceExpression.Neutral);
            ApplyToShowcase(remeasure: true);
        }

        /// <summary>布景：1.6 公尺的人形藏起來（會被當成比較的對象）；刻度尺留著（看得出高矮），身高線照你的身高畫。</summary>
        public static void ArrangeStage(ModelShowcase showcase)
        {
            if (showcase == null || showcase.Stage == null || showcase.Stage.Root == null) return;
            foreach (Transform t in showcase.Stage.Root.transform)
                if (t.name.StartsWith("比例尺人形", StringComparison.Ordinal)) t.gameObject.SetActive(false);
        }

        /// <summary>
        /// 展示台上的他換成正在改的樣子：顏色、滑桿；remeasure 時（滑桿變了）重新量原本的身高；再照身高縮放、畫身高線。
        /// </summary>
        public void ApplyToShowcase(bool remeasure)
        {
            GameObject root = ShowcaseRoot;
            if (root == null || !ShowcaseReady) return;
            PlayerApplyReport report = PlayerLookService.ApplyLook(root, _modelPath, _draft);
            if (report.Colors.HasValue && report.Colors.Value.Changed != null && report.Colors.Value.Changed.Count > 0) LastBakeMilliseconds = report.Colors.Value.Milliseconds;
            if (remeasure || _naturalHeight <= 0f)
            {
                root.transform.localScale = Vector3.one;
                _naturalHeight = MeasureTop(root);
            }
            ApplyHeight();
        }

        /// <summary>照選的身高縮放展示台上的他（沒有選：原本的大小），更新身高線和取景用的身高。</summary>
        void ApplyHeight()
        {
            GameObject root = ShowcaseRoot;
            if (root == null || _naturalHeight <= 0.3f) return;
            float scale = _draft.HeightCm > 0 ? _draft.HeightCm / 100f / _naturalHeight : 1f;
            root.transform.localScale = Vector3.one * scale;
            float shown = _naturalHeight * scale;
            float before = _showcase.Model.Stats != null ? _showcase.Model.Stats.HeightMeters : 0f;
            if (_showcase.Model.Stats != null) _showcase.Model.Stats.HeightMeters = shown;
            if (_showcase.Stage != null) _showcase.Stage.ShowHeight(shown);
            // 高矮差了一公分以上：重新取景（全身的視角放得下頭頂和腳）
            if (Mathf.Abs(before - shown) >= 0.01f && _showcase.View != ShowcaseView.Face) _showcase.ApplyView(_showcase.View);
        }

        /// <summary>模型現在最高的頂點離腳底多高（公尺，除掉整體縮放；含頭髮和鞋子）。</summary>
        public static float MeasureTop(GameObject root)
        {
            if (root == null) return 0f;
            float floor = root.transform.position.y;
            float top = float.NegativeInfinity;
            var baked = new Mesh();
            var vertices = new List<Vector3>();
            try
            {
                foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (r == null || !r.enabled || r.sharedMesh == null) continue;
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
            return float.IsNegativeInfinity(top) ? 0f : (top - floor) / Mathf.Max(1e-4f, root.transform.lossyScale.y);
        }

        void Later(Action action) => _pending.Add(action);

        void RunPending()
        {
            if (_pending.Count == 0) return;
            var actions = new List<Action>(_pending);
            _pending.Clear();
            foreach (Action a in actions)
            {
                try
                {
                    a();
                }
                catch (Exception e)
                {
                    Notice = "出錯了：" + e.Message;
                    Debug.LogException(e);
                }
            }
        }

        // ================================================================ 改（還沒套用）

        /// <summary>設一條滑桿（−100…+100）。這個模型不能調的（沒有清單、清單裡沒有、模型上找不到形狀鍵）不記。</summary>
        public void SetShape(string sliderId, int value)
        {
            PlayerShapeApplier shapes = ShowcaseShapes;
            if (_manifest == null || _manifest.Find(sliderId) == null || (shapes != null && !shapes.Supports(sliderId)))
            {
                Notice = PlayerLookText.CannotAdjust;
                return;
            }
            _draft.SetShape(sliderId, value);
            Notice = string.Empty;
            ApplyToShowcase(remeasure: true);
        }

        /// <summary>一條滑桿換到某一級（−N…+N）。</summary>
        public void SetStep(string sliderId, int step) => SetShape(sliderId, PlayerLookSpec.ValueOfStep(Mathf.Clamp(step, -PlayerLookSpec.StepsPerSide, PlayerLookSpec.StepsPerSide)));

        /// <summary>一條滑桿往某一邊一級。</summary>
        public void Nudge(string sliderId, int delta) => SetStep(sliderId, PlayerLookSpec.StepOfValue(_draft.ShapeValue(sliderId)) + delta);

        /// <summary>選一個顏色（null 或空字串：原本的顏色）。微調歸零。</summary>
        public void Choose(LookPart part, string colorId)
        {
            _draft.Colors.Set(part, colorId ?? "");
            SelectedPart = part;
            Notice = string.Empty;
            ApplyToShowcase(remeasure: false);
        }

        /// <summary>微調：深淺、鮮豔各加減一級（±<see cref="LookSpec.FineSteps"/>）。</summary>
        public void Fine(LookPart part, int toneDelta, int vividDelta)
        {
            LookChoice c = _draft.Colors.Get(part);
            _draft.Colors.Set(part, c.color, Mathf.Clamp(c.tone + toneDelta, -LookSpec.FineSteps, LookSpec.FineSteps), Mathf.Clamp(c.vivid + vividDelta, -LookSpec.FineSteps, LookSpec.FineSteps));
            ApplyToShowcase(remeasure: false);
        }

        /// <summary>一鍵換一套西裝的配色（髮色、瞳色、膚色不動）。</summary>
        public void ApplyPreset(LookPreset preset)
        {
            if (preset == null) return;
            _draft.Colors.ApplyPreset(preset);
            Notice = $"換上了「{preset.Name}」：{preset.Note}。";
            ApplyToShowcase(remeasure: false);
        }

        /// <summary>選一個身高（公分；收進刻度）。</summary>
        public void SetHeightCm(int cm)
        {
            _draft.HeightCm = PlayerLookSpec.SnapHeight(cm);
            Notice = string.Empty;
            ApplyHeight();
        }

        /// <summary>身高加減（公分）：還沒選過時從量到的原本身高開始。</summary>
        public void NudgeHeight(int deltaCm)
        {
            if (DisplayHeightCm <= 0) return; // 展示台還沒量到原本的身高
            SetHeightCm(DisplayHeightCm + deltaCm);
        }

        /// <summary>用模型原本的身高（不縮放）。</summary>
        public void UseOriginalHeight()
        {
            _draft.HeightCm = 0;
            ApplyHeight();
        }

        /// <summary>改年齡（還沒套用）：20 歲起（R1）、上限是畫面的刻度。她已經知道而且開關說不能改時不動。回傳有沒有改。</summary>
        public bool SetAge(int age)
        {
            if (_ageLocked)
            {
                Notice = PlayerLookText.AgeLocked;
                return false;
            }
            int clamped = Mathf.Clamp(age, PlayerLookSpec.MinAge, PlayerLookSpec.MaxAge);
            if (!PlayerLookSpec.IsAllowedAge(clamped)) return false;
            _draft.Age = clamped;
            Notice = string.Empty;
            return clamped == age;
        }

        public bool NudgeAge(int delta) => SetAge(_draft.Age + delta);

        /// <summary>外觀全部還原成原本的樣子（年齡不變；按「套用」才記住）。</summary>
        public void ResetAll()
        {
            int age = _draft.Age;
            _draft = new PlayerLookDraft { Age = age };
            Notice = PlayerLookText.ResetDone;
            ApplyToShowcase(remeasure: true);
        }

        /// <summary>
        /// 隨機一套（年齡不變：年齡會改台詞，不是外觀）：每一條滑桿照 <see cref="PlayerLookSpec.RandomStep"/>（中間多、兩端少，兩端照樣抽得到）、
        /// 膚色、髮色、瞳色有一定的機會留著原本的、衣服換一套配色或留著、身高照平均身高附近抽。全部都在畫面的刻度裡。
        /// </summary>
        public void Randomize(int? seed = null)
        {
            if (seed.HasValue) _random = new System.Random(seed.Value);
            _draft = PlayerLookSpec.RandomDraft(_random, _manifest, _draft.Age);
            Notice = PlayerLookText.Randomized;
            ApplyToShowcase(remeasure: true);
        }

        /// <summary>展示台上的他：平常的臉／微笑（閉著嘴的那一種，和合照一樣）。</summary>
        public void SetSmiling(bool smiling)
        {
            Smiling = smiling;
            if (_showcase != null) _showcase.SetExpression(smiling ? FaceExpression.Relaxed : FaceExpression.Neutral);
        }

        // ================================================================ 套用、取消

        /// <summary>套用：記下來（造型小檔、年齡），合照裡的他下一次就是這個樣子（已經載好的那一份也更新），關掉畫面。</summary>
        public void ApplyDraft()
        {
            bool ok = PlayerLookService.Commit(_draft, _modelPath, _root != null ? _root.State : null, out string why);
            Notice = ok ? PlayerLookText.Applied : why;
            GameRoot root = _root;
            Close();
            // 畫面關掉之後，遊戲畫面上的提示說一聲（存不了時說原因）
            if (root != null && !string.IsNullOrEmpty(Notice)) root.ShowHint(Notice);
        }

        /// <summary>取消：沒有套用的改動全部放掉，關掉畫面。</summary>
        public void CancelDraft()
        {
            Notice = PlayerLookText.Cancelled;
            Close();
        }

        /// <summary>和打開時比，外觀或年齡有沒有改。</summary>
        public bool HasChanges => !_draft.SameLookAs(_atOpen) || _draft.Age != _atOpen.Age;

        /// <summary>這一組的滑桿改了幾條（不是 0 的）。</summary>
        public int ChangedIn(PlayerShapeGroup group)
        {
            int n = 0;
            foreach (PlayerShapeSlider s in PlayerLookSpec.SlidersIn(_manifest, group))
                if (_draft.ShapeValue(s.id) != 0) n++;
            return n;
        }
    }
}
