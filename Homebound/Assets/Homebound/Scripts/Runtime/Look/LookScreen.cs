using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Menu;

namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 「造型」畫面（IMGUI，和開發者模式同一種）：中間是她（重用開發者模式的展示台 <see cref="ModelShowcase"/>：中性的白光、可以轉、拉近、看臉的特寫和全身），
    /// 左邊是部位的清單和一鍵配色，右邊是顏色和微調；改了立刻看得到。「全部還原」「取消」「套用」；「在現在的場景看」關掉畫面、讓她在場景裡先換上（還沒套用），
    /// 走過去看，再按 <see cref="LookSpec.HotkeyText"/> 回來決定。另一頁「服裝」是她的衣櫃（第八批 W4-G）：原本的套裝和採用的每一套（approved.json），
    /// 每一套勾「平日穿」「假日穿」、標出今天穿的那一套、可以「今天改穿這一套」（只改今天，不改勾選）；點名稱是在展示台上看那一套（改它的配色）。
    /// <list type="bullet">
    /// <item>打開時遊戲暫停（<see cref="GamePause"/>，和暫停選單一樣），桌面的按鍵、對話框、手機、除錯面板、通勤的畫面先停用；關掉時全部還原。</item>
    /// <item>展示台上的是她的模型的另一份（載入同一個檔），換色只在那一份上試；按「套用」才記下來、換到場景裡的她身上。</item>
    /// <item>關著的時候這個元件停用（不跑 OnGUI）；預覽中只畫上面一行提示。</item>
    /// </list>
    /// </summary>
    public sealed partial class LookScreen : MonoBehaviour
    {
        /// <summary>測試、截圖工具用：採用服裝的資料夾（null：StreamingAssets/Characters/Outfits）。每次進 Play Mode 清掉。</summary>
        public static string OutfitsFolderOverride { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            OutfitsFolderOverride = null;
        }

        public enum Tab
        {
            Colors,
            Outfits,
        }

        public bool IsOpen { get; private set; }
        /// <summary>「在現在的場景看」：畫面關著，場景裡的她先換上還沒套用的樣子。</summary>
        public bool Previewing { get; private set; }
        public Tab CurrentTab { get; set; } = Tab.Colors;
        public LookPart SelectedPart { get; set; } = LookPart.Hair;
        /// <summary>正在改的選擇（還沒套用）。</summary>
        public LookSelection Draft => _draft;
        /// <summary>正在看的服裝（approved.json 的 id；空字串是原本的服裝）。</summary>
        public string DraftOutfitId => _draftOutfit;
        public ModelShowcase Showcase => _showcase;
        /// <summary>展示台上的模型的換色（模型還沒載入好時是 null）。</summary>
        public LookApplier ShowcaseApplier => _showcase != null && _showcase.Model != null && _showcase.Model.Root != null ? _showcase.Model.Root.GetComponent<LookApplier>() : null;
        /// <summary>展示台上的模型檔（完整路徑）和它的指紋。</summary>
        public string ModelPath => _modelPath;
        public string ModelSha => _modelSha;
        public string Notice { get; private set; } = string.Empty;
        /// <summary>最近一次在展示台換色花的時間（毫秒）。</summary>
        public double LastBakeMilliseconds { get; private set; }
        public OutfitCatalog Catalog => _catalog;
        public bool Busy => _tryOn.Busy || _swapping;
        /// <summary>開過幾次（測試用）。</summary>
        public int OpenCount { get; private set; }

        /// <summary>衣櫃的勾選（還沒套用）。</summary>
        public WardrobeData DraftWardrobe => _draftWardrobe;
        /// <summary>今天要穿的那一套（還沒套用；approved.json 的 id，空字串是原本的套裝）。</summary>
        public string TodayDraftId => _todayDraft;
        /// <summary>這一次打開之後按過「今天改穿這一套」。</summary>
        public bool TodayChanged => _todayChanged;
        /// <summary>打開時衣櫃的決定（今天是哪一天、哪個場合、穿哪一套）。沒有遊戲時是 null。</summary>
        public WardrobePick TodayAtOpen => _todayAtOpen;

        /// <summary>這一套現在穿不了的原因（打開畫面時檢查的；穿得了是 null）。</summary>
        public string OutfitProblem(string outfitId) =>
            outfitId != null && _outfitProblems.TryGetValue(outfitId, out string why) ? why : null;

        WardrobeData _draftWardrobe = new WardrobeData();
        string _todayDraft = WardrobeData.Original;
        bool _todayChanged;
        WardrobePick _todayAtOpen;
        readonly Dictionary<string, string> _outfitProblems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>套用時要換她的模型：在畫面後面換好才關（看不到她換衣服）。</summary>
        bool _closeWhenSwapped;

        GameRoot _root;
        ModelShowcase _showcase;
        LookSelection _draft = new LookSelection();
        /// <summary>每個模型檔（指紋）正在改的衣服配色：在服裝之間切換時，改到一半的不會不見。</summary>
        readonly Dictionary<string, LookSelection> _draftByModel = new Dictionary<string, LookSelection>();
        string _draftOutfit = string.Empty;
        string _modelPath;
        string _modelSha = string.Empty;
        ShowcaseModel _appliedFor;
        OutfitCatalog _catalog;
        readonly HeroineTryOn _tryOn = new HeroineTryOn();
        bool _swapping;
        /// <summary>預覽時暫時換了她的模型（取消時要換回來）：換之前的檔（null＝定義檔原本的模型）。</summary>
        bool _previewSwapped;
        string _previewSwappedFrom;
        readonly List<Behaviour> _suspended = new List<Behaviour>();
        readonly List<Action> _pending = new List<Action>();
        bool _pausedByUs;

        // ================================================================ 開、關

        /// <summary>打開畫面（不看 <see cref="LookGate"/>：按鍵走 <see cref="LookService.OpenScreen"/>；測試、截圖直接呼叫這裡）。</summary>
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
            ReloadCatalog();
            // 衣櫃在背景準備的那一套先放掉（套用時這個畫面自己換；關掉之後衣櫃照新的決定再準備）
            LookWardrobe.CancelPending();
            if (!Previewing)
            {
                _draftByModel.Clear();
                _draft = LookService.SelectionForHeroine();
                _modelPath = LookService.HeroineModelPath();
                _draftOutfit = OutfitIdOf(_modelPath);
                _draftWardrobe = LookService.Book.wardrobe != null ? LookService.Book.wardrobe.Clone() : new WardrobeData();
                _todayAtOpen = LookWardrobe.Today();
                _todayDraft = _todayAtOpen != null ? _todayAtOpen.OutfitId : WardrobeData.Original;
                _todayChanged = false;
            }
            RefreshOutfitProblems();
            EnsureShowcase();
            LoadIntoShowcase(_modelPath);
            return true;
        }

        /// <summary>每一套現在穿不穿得了（打開畫面時看一次：要讀每個檔的開頭，不在每一幀做）。</summary>
        void RefreshOutfitProblems()
        {
            _outfitProblems.Clear();
            if (_catalog == null) return;
            foreach (OutfitEntry e in _catalog.Entries)
            {
                if (e == null || string.IsNullOrEmpty(e.id)) continue;
                string why = LookWardrobe.WhyCannotWear(e.id, _catalog, out _);
                if (why != null) _outfitProblems[e.id] = "「" + (string.IsNullOrEmpty(e.displayName) ? e.id : e.displayName) + "」" + why + "。";
            }
        }

        /// <summary>關掉畫面。keepPreview：「在現在的場景看」時留著預覽；否則（關閉鍵、取消）放棄沒有套用的改動。</summary>
        public void Close(bool keepPreview)
        {
            if (!keepPreview && Previewing) EndPreview(true);
            CloseCore();
            // 關著的時候停用（不跑 OnGUI）；預覽中、換模型中留著（畫上面一行提示、等換好）
            bool want = Previewing || _swapping;
            if (enabled != want) enabled = want;
        }

        void CloseCore()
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
        }

        void OnDisable()
        {
            CloseCore();
        }

        void OnDestroy()
        {
            CloseCore();
        }

        /// <summary>換場景時：預覽、畫面都放掉（她會重新生成，自動換上記下的樣子）。</summary>
        public void ForgetAfterSceneChange()
        {
            Previewing = false;
            _previewSwapped = false;
            _previewSwappedFrom = null;
            _swapping = false;
            _closeWhenSwapped = false;
            if (IsOpen) Close(true);
            enabled = false;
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

        void LoadIntoShowcase(string path)
        {
            _modelPath = path;
            _modelSha = LookService.Fingerprint(path);
            _appliedFor = null;
            if (_showcase == null) return;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                _showcase.Unload();
                return;
            }
            _showcase.Load(path);
            // 這個模型的衣服配色：改到一半的優先，否則照記下的
            if (!string.IsNullOrEmpty(_modelSha) && _draftByModel.TryGetValue(_modelSha, out LookSelection pending))
                foreach (LookPart p in LookParts.Clothing) _draft.Set(pending.Get(p));
            else
            {
                LookSelection saved = LookService.Book.SelectionFor(_modelSha);
                foreach (LookPart p in LookParts.Clothing) _draft.Set(saved.Get(p));
            }
        }

        // ================================================================ 每一幀（只在打開或預覽時）

        void Update()
        {
            RunPending();
            if (!IsOpen) return;
            if (_root == null || _root.IsVr)
            {
                Close(false);
                return;
            }
            // 展示台的模型載入好了：換上正在改的樣子
            if (_showcase != null && _showcase.State == ShowcaseState.Ready && _showcase.Model != null && _appliedFor != _showcase.Model)
            {
                _appliedFor = _showcase.Model;
                LookApplier.Attach(_showcase.Model.Root, Path.GetFileName(_modelPath), _modelSha);
                ApplyToShowcase();
                HideStageProps(_showcase);
            }
        }

        /// <summary>
        /// 展示台的刻度尺、1.6 公尺的人形、身高線是開發者模式量身高用的：造型畫面看的是顏色，藏起來（只用展示台公開的布景物件，不改展示台本身）。
        /// 換姿勢時展示台會把身高線再打開，所以換姿勢之後也呼叫一次。
        /// </summary>
        public static void HideStageProps(ModelShowcase showcase)
        {
            if (showcase == null || showcase.Stage == null || showcase.Stage.Root == null) return;
            foreach (Transform t in showcase.Stage.Root.transform)
                if (t.name == "刻度尺" || t.name.StartsWith("比例尺人形", StringComparison.Ordinal) || t.name == "身高") t.gameObject.SetActive(false);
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

        /// <summary>展示台上的模型換成正在改的樣子。</summary>
        public void ApplyToShowcase()
        {
            LookApplier applier = ShowcaseApplier;
            if (applier == null) return;
            LookApplyReport report = applier.Apply(_draft);
            if (report.Changed != null && report.Changed.Count > 0) LastBakeMilliseconds = report.Milliseconds;
            if (!string.IsNullOrEmpty(_modelSha)) _draftByModel[_modelSha] = _draft.Clone();
        }

        // ================================================================ 選擇

        /// <summary>選一個顏色（null 或空字串：原本的顏色）。微調歸零。</summary>
        public void Choose(LookPart part, string colorId)
        {
            _draft.Set(part, colorId ?? "");
            SelectedPart = part;
            Notice = string.Empty;
            ApplyToShowcase();
        }

        /// <summary>微調：深淺、鮮豔各加減一級（限制在 ±2）。</summary>
        public void Fine(LookPart part, int toneDelta, int vividDelta)
        {
            LookChoice c = _draft.Get(part);
            _draft.Set(part, c.color, Mathf.Clamp(c.tone + toneDelta, -LookSpec.FineSteps, LookSpec.FineSteps), Mathf.Clamp(c.vivid + vividDelta, -LookSpec.FineSteps, LookSpec.FineSteps));
            ApplyToShowcase();
        }

        /// <summary>一鍵換一套配色（髮色、瞳色不動）。</summary>
        public void ApplyPreset(LookPreset preset)
        {
            if (preset == null) return;
            _draft.ApplyPreset(preset);
            Notice = $"換上了「{preset.Name}」：{preset.Note}。";
            ApplyToShowcase();
        }

        /// <summary>全部還原成原本的顏色（還沒存：按「套用」才記住）。</summary>
        public void ResetAll()
        {
            _draft.ResetAll();
            _draftByModel.Clear();
            Notice = LookText.ResetDone;
            ApplyToShowcase();
        }

        // ================================================================ 服裝

        public static string OutfitsFolder => !string.IsNullOrEmpty(OutfitsFolderOverride) ? OutfitsFolderOverride : DevModelViewer.OutfitsFolder;

        void ReloadCatalog()
        {
            if (_catalog == null || !string.Equals(_catalog.Folder, Path.GetFullPath(OutfitsFolder), StringComparison.OrdinalIgnoreCase))
                _catalog = OutfitCatalog.Load(OutfitsFolder);
            else _catalog.Reload();
        }

        /// <summary>定義檔原本的模型（不看開發者模式的試穿）。</summary>
        string OriginalModelPath()
        {
            CharacterDefinition def = _root != null ? _root.HeroineDefinition : null;
            return def != null ? Path.Combine(Application.streamingAssetsPath, def.vrmFile) : null;
        }

        /// <summary>這個檔是哪一套採用的服裝（不是時回傳空字串）。</summary>
        string OutfitIdOf(string path)
        {
            if (string.IsNullOrEmpty(path) || _catalog == null) return string.Empty;
            foreach (OutfitEntry e in _catalog.Entries)
                if (string.Equals(Path.GetFullPath(_catalog.FullPathOf(e)), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)) return e.id;
            return string.Empty;
        }

        /// <summary>
        /// 選一套服裝（空字串：原本的套裝）：套用之後她今天穿這一套（＝按「今天改穿這一套」；只改今天，不改勾選）。展示台也換成那一套。
        /// </summary>
        public void ChooseOutfit(string outfitId) => WearToday(outfitId);

        /// <summary>「今天改穿這一套」（還沒套用）：展示台換成那一套；按「套用」之後她今天穿它（只改今天，勾選不變）。穿不了的不能選。</summary>
        public void WearToday(string outfitId)
        {
            outfitId = outfitId ?? WardrobeData.Original;
            string problem = OutfitProblem(outfitId);
            if (problem != null)
            {
                Notice = problem;
                return;
            }
            if (!ViewOutfit(outfitId)) return;
            _todayDraft = outfitId;
            _todayChanged = true;
            Notice = LookText.WearTodayPending(LookWardrobe.NameOf(outfitId, _catalog));
        }

        /// <summary>勾或取消「平日穿」「假日穿」（還沒套用）。每個場合至少要有一套：最後一個勾不能取消（回傳 false，畫面上說明）。</summary>
        public bool SetOccasion(string outfitId, WardrobeOccasion occasion, bool on)
        {
            outfitId = outfitId ?? WardrobeData.Original;
            List<string> listed = LookWardrobe.ListedIds(_catalog);
            if (!on && _draftWardrobe.Wears(outfitId, occasion) && !_draftWardrobe.CanUncheck(outfitId, occasion, listed))
            {
                Notice = LookText.LastCheckCannotGo;
                return false;
            }
            _draftWardrobe.Set(outfitId, occasion, on);
            Notice = LookText.OccasionChanged(LookWardrobe.NameOf(outfitId, _catalog), occasion, on);
            return true;
        }

        /// <summary>在展示台上看這一套（空字串：原本的套裝）：衣服用那一套自己的配色，髮色、瞳色照舊。不改她今天穿哪一套。看不了時回傳 false。</summary>
        public bool ViewOutfit(string outfitId)
        {
            string path;
            if (string.IsNullOrEmpty(outfitId))
            {
                path = HeroineTryOn.IsActive && string.IsNullOrEmpty(OutfitIdOf(HeroineTryOn.ActivePath)) ? HeroineTryOn.ActivePath : OriginalModelPath();
                outfitId = string.Empty;
            }
            else
            {
                OutfitEntry entry = _catalog != null ? _catalog.FindById(outfitId) : null;
                if (entry == null)
                {
                    Notice = "清單裡沒有這一套";
                    return false;
                }
                path = _catalog.FullPathOf(entry);
                if (!File.Exists(path))
                {
                    Notice = LookText.OutfitMissing;
                    return false;
                }
            }
            if (!string.IsNullOrEmpty(_modelSha)) _draftByModel[_modelSha] = _draft.Clone();
            _draftOutfit = outfitId;
            // 展示台上已經是（或正在載入）這一套：不重新載入（按「今天改穿這一套」時常常就是正在看的那一套）
            bool showing = _showcase != null && SamePath(path, _modelPath) && (_showcase.State == ShowcaseState.Ready || _showcase.State == ShowcaseState.Loading);
            if (!showing) LoadIntoShowcase(path);
            Notice = _todayDraft == outfitId ? string.Empty : LookText.ViewOnlyNote;
            return true;
        }

        // ================================================================ 套用、取消、在場景看

        /// <summary>
        /// 套用：記下配色、衣櫃的勾選和今天改穿的那一套（存檔），場景裡的她換成今天該穿的樣子，關掉畫面。
        /// 要換她的模型時（今天改穿了別套、或「在現在的場景看」換過模型要換回來），用開發者模式試穿的同一條路在這個畫面後面換好才關（看不到她換衣服）。
        /// 今天改穿了別套時，開發者模式的試穿（含預覽）一起結束：玩家明說今天要穿這一套。
        /// </summary>
        public void ApplyDraft()
        {
            if (Busy)
            {
                Notice = LookText.Busy;
                return;
            }
            if (!string.IsNullOrEmpty(_modelSha)) _draftByModel[_modelSha] = _draft.Clone();
            // 每個改過的模型檔都記下（衣服照各自的模型；髮色、瞳色用現在的）
            foreach (KeyValuePair<string, LookSelection> kv in _draftByModel)
            {
                LookSelection s = kv.Value.Clone();
                s.Set(_draft.Get(LookPart.Hair));
                s.Set(_draft.Get(LookPart.Eyes));
                LookService.Book.Store(kv.Key, kv.Key == _modelSha ? Path.GetFileName(_modelPath) : null, s);
            }
            bool ok = LookService.Commit(_draft, _modelSha, Path.GetFileName(_modelPath), out string why);
            // 衣櫃：勾選、今天改穿的那一套
            bool wardrobeOk = LookWardrobe.Commit(_draftWardrobe, _todayChanged ? _todayDraft : null, out string wardrobeWhy);
            if (_todayChanged) LookService.RememberOutfit(_todayDraft);
            string notice = !ok ? why : !wardrobeOk ? wardrobeWhy : LookText.Applied;

            // 場景裡的她
            GameRoot root = _root != null ? _root : FindAnyObjectByType<GameRoot>();
            string scene = CurrentSceneModelPath();
            bool swapping = false;
            if (_todayChanged)
            {
                string want = LookWardrobe.PathToWear(root);
                if (SamePath(scene, want))
                {
                    // 她身上已經是這個檔（試穿、預覽的就是它）：只把試穿的覆寫拿掉，不用重新載入
                    if (HeroineTryOn.IsActive) HeroineTryOn.Forget();
                }
                else swapping = StartSwap(null, null);
            }
            else if (_previewSwapped)
            {
                // 「在現在的場景看」換過模型：換回去（原本在試穿就回到試穿，否則回到衣櫃今天的那一套）
                string back = _previewSwappedFrom ?? LookWardrobe.PathToWear(root);
                if (SamePath(scene, back))
                {
                    if (_previewSwappedFrom == null) HeroineTryOn.Forget();
                    else CharacterLoader.SetModelOverride(CharacterIds.Heroine, _previewSwappedFrom);
                }
                else swapping = StartSwap(_previewSwappedFrom, null, revert: true);
            }
            _previewSwapped = false;
            _previewSwappedFrom = null;
            Previewing = false;
            _todayChanged = false;
            if (swapping)
            {
                // 在這個畫面後面換好才關
                _closeWhenSwapped = true;
                Notice = LookText.Busy;
                return;
            }
            Notice = notice;
            Close(true);
        }

        /// <summary>取消：沒有套用的改動全部放掉（預覽中的她換回記下的樣子），關掉畫面。</summary>
        public void CancelDraft()
        {
            if (Previewing) EndPreview(true);
            Notice = LookText.Cancelled;
            Close(false);
        }

        /// <summary>在現在的場景看：場景裡的她先換上正在改的樣子（服裝不一樣時暫時換模型），關掉畫面讓玩家走過去看。</summary>
        public void SeeInScene()
        {
            if (Busy)
            {
                Notice = LookText.Busy;
                return;
            }
            if (!string.IsNullOrEmpty(_modelSha)) _draftByModel[_modelSha] = _draft.Clone();
            Previewing = true;
            if (!SamePath(_modelPath, CurrentSceneModelPath()) && !string.IsNullOrEmpty(_modelPath) && File.Exists(_modelPath))
            {
                if (!_previewSwapped)
                {
                    _previewSwapped = true;
                    _previewSwappedFrom = HeroineTryOn.ActivePath;
                }
                StartSwap(_modelPath, _draft.Clone());
            }
            else LookService.ApplyToHeroine(_draft);
            Close(true);
        }

        /// <summary>結束預覽：她換回記下的樣子（暫時換了模型的換回來）。</summary>
        void EndPreview(bool restore)
        {
            Previewing = false;
            if (!restore) return;
            if (_previewSwapped)
            {
                _previewSwapped = false;
                string back = _previewSwappedFrom;
                _previewSwappedFrom = null;
                StartSwap(back, null, revert: true);
            }
            else LookService.ApplyToHeroine();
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

        /// <summary>場景裡的她現在用的模型檔。</summary>
        static string CurrentSceneModelPath() => LookService.HeroineModelPath();

        /// <summary>
        /// 換她的模型（走開發者模式試穿的同一條路：站起來讓出座位 → 刪掉 → 照遊戲的路重新生成 → 坐回去）；換好之後載入完成的掛勾會自動換上記下的樣子。
        /// path 是 null 時換回「沒有試穿」的樣子：衣櫃今天的那一套（CharacterLoader 生成她之前問衣櫃）。開始了回傳 true。
        /// </summary>
        bool StartSwap(string path, LookSelection previewSelection, bool revert = false)
        {
            GameRoot root = _root != null ? _root : FindAnyObjectByType<GameRoot>();
            if (root == null) return false;
            // 要換的就是衣櫃今天的那一套：不用試穿的覆寫（null：CharacterLoader 生成她之前會問衣櫃）；別的檔才暫時用覆寫（預覽）
            string target = revert ? path : (path == null || LookWardrobe.SamePath(LookWardrobe.PathToWear(root), path) ? null : path);
            _swapping = true;
            enabled = true;
            StartCoroutine(SwapRoutine(root, target, previewSelection));
            return true;
        }

        IEnumerator SwapRoutine(GameRoot root, string path, LookSelection previewSelection)
        {
            try
            {
                yield return _tryOn.Swap(root, path);
                if (!string.IsNullOrEmpty(_tryOn.LastMessage)) Notice = _tryOn.LastMessage;
                if (previewSelection != null && Previewing) LookService.ApplyToHeroine(previewSelection);
            }
            finally
            {
                _swapping = false;
                if (_closeWhenSwapped)
                {
                    _closeWhenSwapped = false;
                    if (IsOpen) Close(true);
                }
                if (!IsOpen && !Previewing) enabled = false;
            }
        }
    }
}
