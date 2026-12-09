using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Menu;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 開發者模式「選模型」（2026-12-10，給使用者本人用的工具）：遊戲中按 <see cref="DevModeSpec.HotkeyText"/> 開關視窗。
    /// <list type="bullet">
    /// <item>入口：開機時用 <see cref="RuntimeInitializeOnLoadMethodAttribute"/> 自己掛一個常駐的小物件聽按鍵（不改 GameRoot、除錯面板、選單）。
    /// 只在桌面；VR 中、自動測試中、對話中、暫停選單開著、換地點中按了沒有反應（<see cref="DevModeGate"/>）。</item>
    /// <item>打開時：遊戲暫停（<see cref="GamePause.Pause"/>，和暫停選單一樣；遊戲收不到輸入、F12 不切換），
    /// 桌面的按鍵輸入停用（它自己會解除游標鎖定），對話框、手機、除錯面板、通勤的畫面先停用（它們是 IMGUI，會畫在上面、會自己讀鍵盤）；
    /// 關掉時全部還原，再點一下遊戲畫面就回到準心操作。</item>
    /// <item>左邊選檔（<see cref="VrmFileBrowser"/>）、中間展示台（<see cref="ModelShowcase"/>）、右邊授權和模型的檢查、檢查表、採用（<see cref="OutfitCatalog"/>）、
    /// 在遊戲裡試穿（<see cref="HeroineTryOn"/>）。畫面在 DevModelViewer.Gui.cs。</item>
    /// <item>工具不上傳、不連網路；程式裡沒有任何使用者的路徑（預設打開 StreamingAssets/Characters）。</item>
    /// </list>
    /// </summary>
    public sealed partial class DevModelViewer : MonoBehaviour
    {
        public static DevModelViewer Instance { get; private set; }

        /// <summary>測試、截圖工具用：自動測試的測試模式裡，按鍵照樣能打開視窗。每次進 Play Mode 清掉。</summary>
        public static bool AllowDuringAutomatedTests { get; set; }

        /// <summary>測試、截圖工具用：採用的資料夾（null：StreamingAssets/Characters/Outfits）。每次進 Play Mode 清掉。</summary>
        public static string OutfitsFolderOverride { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            AllowDuringAutomatedTests = false;
            OutfitsFolderOverride = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!DevModeSpec.Enabled) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInstance();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            // 換場景（回標題、重新開始、測試重開 Boot）：試穿的覆寫清掉，回到原本的模型
            HeroineTryOn.Forget();
            if (Instance != null) Instance.Close();
            EnsureInstance();
        }

        /// <summary>常駐的小物件（沒有就建一個）。</summary>
        public static DevModelViewer EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("開發者模式（選模型）");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DevModelViewer>();
            return Instance;
        }

        public bool IsOpen { get; private set; }
        /// <summary>視窗收起來（只剩上面一條），看得到後面的遊戲畫面；遊戲照樣暫停。</summary>
        public bool Collapsed { get; private set; }
        /// <summary>最近一次按鍵沒有打開的原因（測試、除錯用；畫面上不顯示）。</summary>
        public string LastBlockedReason { get; private set; }
        public GameRoot Root => _root;
        public ModelShowcase Showcase => _showcase;
        public VrmFileBrowser Browser => _browser;
        public OutfitCatalog Catalog => _catalog;
        public HeroineTryOn TryOn => _tryOn;
        /// <summary>給使用者看的最近一則訊息（採用、試穿、錯誤）。</summary>
        public string Notice { get; private set; } = string.Empty;
        /// <summary>開過幾次（測試用）。</summary>
        public int OpenCount { get; private set; }
        /// <summary>偵測到幾次 Ctrl+Shift+M（測試用：分得出「按鍵沒有傳到遊戲」和「傳到了但被擋下來」）。</summary>
        public int HotkeyCount { get; private set; }

        GameRoot _root;
        ModelShowcase _showcase;
        VrmFileBrowser _browser;
        OutfitCatalog _catalog;
        readonly HeroineTryOn _tryOn = new HeroineTryOn();
        readonly List<Behaviour> _suspended = new List<Behaviour>();
        readonly List<Action> _pending = new List<Action>();
        bool _pausedByUs;

        /// <summary>預設打開的資料夾：StreamingAssets/Characters。</summary>
        public static string DefaultFolder => Path.Combine(Application.streamingAssetsPath, DevModeSpec.DefaultFolderRelative);
        public static string OutfitsFolder => !string.IsNullOrEmpty(OutfitsFolderOverride) ? OutfitsFolderOverride : OutfitCatalog.DefaultFolder;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            Close();
            if (Instance == this) Instance = null;
        }

        // ================================================================ 按鍵

        /// <summary>這一幀有沒有按下 Ctrl+Shift+M（不含 Alt：有的鍵盤 AltGr 等於 Ctrl+Alt）。</summary>
        public static bool HotkeyPressedThisFrame(Keyboard kb)
        {
            return kb != null && kb.mKey.wasPressedThisFrame && kb.ctrlKey.isPressed && kb.shiftKey.isPressed && !kb.altKey.isPressed;
        }

        void Update()
        {
            RunPending();
            if (HotkeyPressedThisFrame(Keyboard.current))
            {
                HotkeyCount++;
                OnHotkey();
                return;
            }
            if (!IsOpen) return;
            // 遊戲物件不見了（換了場景）、切到 VR：關掉
            if (_root == null || _root.IsVr)
            {
                Close();
                return;
            }
            if (_showcase != null) _showcase.SetVisible(!Collapsed);
        }

        /// <summary>按鍵的處理：開著就關掉；關著時照 <see cref="DevModeGate"/> 決定要不要打開（不能開時沒有反應）。</summary>
        public void OnHotkey()
        {
            if (IsOpen)
            {
                Close();
                return;
            }
            GameRoot root = FindRoot();
            LastBlockedReason = DevModeGate.WhyBlocked(DevModeGate.Read(root, AllowDuringAutomatedTests));
            if (LastBlockedReason != null) return;
            Open();
        }

        static GameRoot FindRoot() => FindAnyObjectByType<GameRoot>();

        // ================================================================ 開、關

        /// <summary>打開視窗（不看 <see cref="DevModeGate"/> 的條件：按鍵走 <see cref="OnHotkey"/>；測試、截圖工具直接呼叫這裡）。沒有遊戲時回傳 false。</summary>
        public bool Open()
        {
            if (IsOpen) return true;
            GameRoot root = FindRoot();
            if (root == null) return false;
            _root = root;
            Suspend();
            IsOpen = true;
            Collapsed = false;
            OpenCount++;
            Notice = string.Empty;
            if (_browser == null)
            {
                _browser = new VrmFileBrowser();
                if (!_browser.Navigate(DefaultFolder)) _browser.ShowComputer();
                _pathField = _browser.CurrentFolder;
            }
            else _browser.Refresh();
            ReloadCatalog();
            _heroineStatsFor = null;
            _heroineStats = null;
            EnsureShowcase();
            return true;
        }

        /// <summary>關掉視窗：展示台整個刪掉（模型、鏡頭、燈、布景、貼圖），遊戲恢復。</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Collapsed = false;
            _confirmUnadopt = null;
            _pending.Clear();
            if (_showcase != null)
            {
                Destroy(_showcase.gameObject);
                _showcase = null;
            }
            Resume();
            _root = null;
        }

        /// <summary>收起來（只剩上面一條，看得到後面的遊戲畫面）／展開。</summary>
        public void SetCollapsed(bool collapsed)
        {
            Collapsed = collapsed;
            if (_showcase != null) _showcase.SetVisible(!collapsed);
        }

        void Suspend()
        {
            _suspended.Clear();
            // 桌面的按鍵輸入：停用時它自己會解除游標鎖定（DesktopInput.OnDisable），關掉視窗時再點一下畫面就鎖回去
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

        void ReloadCatalog()
        {
            if (_catalog == null || !string.Equals(_catalog.Folder, Path.GetFullPath(OutfitsFolder), StringComparison.OrdinalIgnoreCase))
                _catalog = OutfitCatalog.Load(OutfitsFolder);
            else _catalog.Reload();
        }

        // ================================================================ 動作（按鈕在 OnGUI 裡按，下一幀的 Update 才做：IMGUI 的版面才不會在同一幀裡變掉）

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

        /// <summary>在展示台載入這個檔（記下最近用過的資料夾）。</summary>
        public void LoadFile(string path)
        {
            if (!IsOpen || string.IsNullOrEmpty(path)) return;
            EnsureShowcase();
            _showcase.Load(path);
            _selectedPath = path;
            _formForPath = null;
            string folder = Path.GetDirectoryName(path);
            if (_showcase.State != ShowcaseState.Failed && !string.IsNullOrEmpty(folder) && !IsInside(folder, OutfitsFolder))
                DevModePrefs.AddRecentFolder(folder);
        }

        static bool IsInside(string folder, string parent)
        {
            try
            {
                string a = Path.GetFullPath(folder).TrimEnd('\\', '/');
                string b = Path.GetFullPath(parent).TrimEnd('\\', '/');
                return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>採用展示台上的模型（名稱和檢查表用視窗裡填的）。回傳結果（測試也用）。</summary>
        public OutfitCatalog.AdoptResult AdoptShown(string displayName, OutfitChecklist checklist)
        {
            ShowcaseModel model = _showcase != null ? _showcase.Model : null;
            if (model == null) return Refused("展示台上沒有模型");
            if (model.Sha256 == null) return Refused("還在算檔案的 SHA-256，等一下再按");
            if (_catalog == null) ReloadCatalog();
            OutfitCatalog.AdoptResult result = _catalog.Adopt(model.Path, displayName, checklist,
                model.License.ToSummary(), model.Stats.ToSummary(), DateTime.UtcNow, model.Sha256);
            Notice = result.Message;
            if (result.Status == OutfitCatalog.AdoptStatus.Adopted && _browser != null) _browser.Refresh();
            return result;
        }

        static OutfitCatalog.AdoptResult Refused(string why) => new OutfitCatalog.AdoptResult { Status = OutfitCatalog.AdoptStatus.Refused, Message = why };

        /// <summary>同一個檔第二次採用：改名稱和勾選。</summary>
        public bool UpdateAdopted(string id, string displayName, OutfitChecklist checklist)
        {
            bool ok = _catalog.Update(id, displayName, checklist, DateTime.UtcNow, out string why);
            Notice = ok ? "改好了" : why;
            return ok;
        }

        /// <summary>取消採用（她正在試穿這個檔時不行：先換回原本的）。</summary>
        public bool Unadopt(string id)
        {
            OutfitEntry entry = _catalog.FindById(id);
            if (entry == null)
            {
                Notice = "清單裡沒有這一筆";
                return false;
            }
            string path = _catalog.FullPathOf(entry);
            if (HeroineTryOn.IsActive && string.Equals(Path.GetFullPath(HeroineTryOn.ActivePath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
            {
                Notice = "她正在試穿這個檔：先按「換回原本的」再取消採用";
                return false;
            }
            if (_showcase != null && _showcase.Model != null && string.Equals(_showcase.Model.Path, path, StringComparison.OrdinalIgnoreCase)) _showcase.Unload();
            bool ok = _catalog.Unadopt(id, out string why);
            Notice = ok ? (why ?? $"取消採用了：{entry.id}「{entry.displayName}」（原本的檔沒有動）") : why;
            if (ok && _browser != null) _browser.Refresh();
            return ok;
        }

        /// <summary>在現在的場景把她換成展示台上的模型。</summary>
        public void TryOnShown()
        {
            ShowcaseModel model = _showcase != null ? _showcase.Model : null;
            if (model == null)
            {
                Notice = "先在展示台載入一個模型";
                return;
            }
            StartCoroutine(_tryOn.Swap(_root, model.Path));
        }

        /// <summary>換回原本的模型。</summary>
        public void RevertTryOn()
        {
            StartCoroutine(_tryOn.Swap(_root, null));
        }
    }
}
