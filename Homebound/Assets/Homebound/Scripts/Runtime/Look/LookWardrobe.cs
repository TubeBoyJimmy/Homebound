using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Debug = UnityEngine.Debug;

namespace Homebound.Runtime.Look
{
    /// <summary>衣櫃今天穿哪一套是怎麼決定的。</summary>
    public enum WardrobePickSource
    {
        /// <summary>照勾選和輪替（還沒固定下來）。</summary>
        Rotation,
        /// <summary>她今天第一次出現時固定下來的（同一天從頭到尾同一套）。</summary>
        Locked,
        /// <summary>玩家按了「今天改穿這一套」。</summary>
        Chosen,
        /// <summary>要穿的那一套穿不了（檔案不見了、不在採用清單裡、檢查沒過、讀不起來）：原本的套裝。</summary>
        Fallback,
    }

    /// <summary>衣櫃決定今天穿哪一套的結果。</summary>
    public sealed class WardrobePick
    {
        public int Day = -1;
        public int Seed;
        public WardrobeOccasion Occasion;
        /// <summary>approved.json 的 id；空字串是原本的套裝。</summary>
        public string OutfitId = WardrobeData.Original;
        /// <summary>模型檔（完整路徑）；原本的套裝是 null（定義檔的模型）。</summary>
        public string Path;
        /// <summary>畫面上的名字。</summary>
        public string Name = LookText.OriginalOutfitName;
        public WardrobePickSource Source;
        /// <summary>有一套穿不了時給玩家看的一句話（沒有是 null）。</summary>
        public string Problem;
        /// <summary>這個場合現在穿得了的有幾套。</summary>
        public int Candidates;

        public bool IsOriginal => string.IsNullOrEmpty(OutfitId);

        public override string ToString() =>
            $"第 {Day + 1} 天（{LookText.OccasionName(Occasion)}）：{Name}（{Source}；{Candidates} 套可以輪）{(Problem != null ? "；" + Problem : "")}";
    }

    /// <summary>衣櫃換了一次衣服（量時間用）。</summary>
    public struct WardrobeSwapReport
    {
        public string From, To;
        /// <summary>什麼時候換上的：她不在畫面上／換地點的淡出中。</summary>
        public string When;
        /// <summary>背景載入（CharacterLoader.SpawnAsync）花的時間（毫秒；這段時間舊的她照常在場景裡）。</summary>
        public double PreloadMs;
        /// <summary>載好之後等到可以換的時間（毫秒）。</summary>
        public double WaitMs;
        /// <summary>換上的那一下花的時間（毫秒：舊的刪掉、新的放到同一個位置）。</summary>
        public double SwapMs;
        /// <summary>背景載入期間最長的一幀（毫秒）、經過幾幀。</summary>
        public float MaxFrameMs;
        public int Frames;

        public override string ToString() =>
            $"{From} → {To}（{When}）：背景載入 {PreloadMs:F0} 毫秒（{Frames} 幀，最長一幀 {MaxFrameMs:F0} 毫秒），等時機 {WaitMs:F0} 毫秒，換上那一下 {SwapMs:F1} 毫秒";
    }

    /// <summary>
    /// 她的衣櫃（第八批 W4-G，2026-12-10）：選了的服裝會一直穿著；平日、假日各自勾幾套；同一個場合勾了好幾套時，她每天自己換一套。
    /// <list type="bullet">
    /// <item><b>她生成的那一刻就穿對</b>：<see cref="CharacterLoader.ModelPathProvider"/>（開機、換場景、讀檔、開發者模式「換回原本的」都走 CharacterLoader 生成她的那條路），
    /// 問「今天該穿哪一套」。開發者模式的試穿（<see cref="CharacterLoader.SetModelOverride"/>）優先：試穿中衣櫃什麼都不換。</item>
    /// <item><b>今天穿哪一套</b>（<see cref="Wanted"/>）：今天固定下來的那一套（玩家按了「今天改穿這一套」、或她今天已經出現過）→ 否則照今天的場合（平日／假日）勾了的服裝，
    /// 用存檔的種子和天數輪替（<see cref="WardrobeRules"/>）。檔案不見了、不在採用清單裡、檢查沒過、讀不起來的跳過；一套都穿不了就穿原本的套裝，畫面上提示一次。</item>
    /// <item><b>換衣服不能被看到</b>：一天變了（或設定變了），要換的那一套先用遊戲生成她的同一條路（<see cref="CharacterLoader.SpawnAsync"/>：虛化、裙襬封口、
    /// 端莊模式、表情、眨眼、視線、授權、造型的配色都照樣掛上）在背景載入、一載好就藏起來；等她不在畫面上（不在這個地點、沒有在換地點），
    /// 或下一次換地點畫面全黑的那一刻（<see cref="LocationSwitcher.Entered"/>），才把舊的換掉（站的位置、坐的座位照舊）。事件、對話進行中不換。
    /// 背景載入的那一兩秒，舊的她照常在場景裡（不會有她不見的空檔）。</item>
    /// <item><b>不重複載入</b>：她身上的就是今天要的那一套時什麼都不做（換地點、同一天再出現都不會重新生成）。</item>
    /// <item><b>存在哪</b>：造型的小檔（<see cref="LookBook.wardrobe"/>，跟著 SaveSlot 的路徑走；測試模式沒換存檔路徑時不寫檔）。</item>
    /// </list>
    /// 自己啟動（<see cref="LookService"/> 開機時掛上），不改 GameRoot、通勤流程、地點、存檔。
    /// </summary>
    public sealed class LookWardrobe : MonoBehaviour
    {
        public static LookWardrobe Instance { get; private set; }

        /// <summary>這一個 Play 階段衣櫃自己換了幾次衣服（測試用）。</summary>
        public static int SwapCount { get; private set; }
        /// <summary>最近一次換衣服的時間（測試、回報用）。</summary>
        public static WardrobeSwapReport? LastSwap { get; private set; }
        /// <summary>最近一次畫面上的提示、提示了幾次（測試用）。</summary>
        public static string LastHint { get; private set; }
        public static int HintCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            SwapCount = 0;
            LastSwap = null;
            LastHint = null;
            HintCount = 0;
        }

        /// <summary>LookService 開機時呼叫：接上生成她的兩個掛勾、造型變了的通知、開發者模式試穿的等待。</summary>
        internal static void Register()
        {
            CharacterLoader.ModelPathProvider = ProvidePath;
            CharacterLoader.ModelLoaded -= OnModelLoaded;
            CharacterLoader.ModelLoaded += OnModelLoaded;
            LookService.Changed -= OnLookChanged;
            LookService.Changed += OnLookChanged;
            HeroineTryOn.ExtraWhyNot = WhyTryOnMustWait;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        GameRoot _root;
        float _nextRootSearch;
        LocationSwitcher _hooked;

        // 今天的決定（照 day、seed、版本記著；造型的資料、採用清單變了就重算）
        WardrobePick _pick;
        int _pickDay = int.MinValue;
        int _pickSeed;
        int _pickVersion = -1;
        LookBook _pickBook;
        int _version;

        OutfitCatalog _catalog;
        string _catalogFolder;
        DateTime _catalogStamp;
        float _nextCatalogCheck;

        /// <summary>這一次執行裡穿不了的（讀不起來、檔案和採用時不一樣）：id → 原因。</summary>
        readonly Dictionary<string, string> _failed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> _hinted = new HashSet<string>();
        string _pendingHint;
        CharacterActor _verifiedActor;

        // 換衣服（_running 在 StartCoroutine 之前就設好：協程可能在 StartCoroutine 裡面就整個跑完）
        bool _running;
        bool _cancel;
        float _nextAttempt;
        /// <summary>正在背景載入的檔（ModelLoaded 收到它就先藏起來）。</summary>
        string _expectPath;
        CharacterActor _preloadOld;
        /// <summary>背景載入用的是哪一個 CharacterLoader（只認它生成的：換了場景之後新場景的她不會被誤認）。</summary>
        Transform _preloadLoader;
        /// <summary>載好了、藏著，等時機換上的。</summary>
        CharacterActor _ready, _readyOld;
        WardrobePick _readyTarget;
        WardrobeSwapReport _readyReport;
        Stopwatch _readyWait;
        CharacterActor _lastSwapped;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ================================================================ 公開介面

        /// <summary>今天穿哪一套（衣櫃的決定；開發者模式的試穿不算）。沒有遊戲時是 null。</summary>
        public static WardrobePick Today()
        {
            LookWardrobe w = Instance;
            GameRoot root = w != null ? w.RootNow() : null;
            return root != null && root.State != null ? w.Wanted(root) : null;
        }

        /// <summary>今天要穿的模型檔（完整路徑；原本的套裝是定義檔的模型）。沒有遊戲時是 null。</summary>
        public static string PathToWear(GameRoot root)
        {
            if (root == null || root.HeroineDefinition == null) return null;
            WardrobePick pick = Instance != null && root.State != null ? Instance.Wanted(root) : null;
            return pick != null && pick.Path != null ? pick.Path : DefaultPath(root);
        }

        /// <summary>衣櫃正在背景準備下一套（還沒換上）。</summary>
        public static bool Busy => Instance != null && Instance._running;

        /// <summary>下一套已經在背景載好、藏著，等她不在畫面上、或下一次換地點的淡出中（測試、除錯看）。</summary>
        public static bool WaitingForAChance => Instance != null && Instance._ready != null;

        /// <summary>她身上的就是今天要的那一套、而且沒有在換（測試等它用）。試穿中、沒有她時回傳 false。</summary>
        public static bool Settled
        {
            get
            {
                LookWardrobe w = Instance;
                GameRoot root = w != null ? w.RootNow() : null;
                if (root == null || root.State == null || root.HeroineDefinition == null || Busy || HeroineTryOn.IsActive) return false;
                CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
                return her != null && SamePath(WornPath(root, her), PathToWear(root));
            }
        }

        /// <summary>
        /// 「今天改穿這一套」：今天固定穿這一套（只改今天，不改勾選）並存檔。穿不了時回傳 false 和原因，什麼都不改。
        /// 場景裡的她不會馬上換：等她不在畫面上、或下一次換地點的淡出中（造型畫面的「套用」會自己在畫面後面換好）。
        /// </summary>
        public static bool WearToday(string outfitId, out string why)
        {
            why = null;
            LookWardrobe w = Instance;
            GameRoot root = w != null ? w.RootNow() : null;
            if (root == null || root.State == null)
            {
                why = "不在遊戲裡";
                return false;
            }
            outfitId = (outfitId ?? string.Empty).Trim();
            OutfitCatalog catalog = Catalog;
            string reason = WhyCannotWear(outfitId, catalog, out _);
            if (reason != null)
            {
                why = LookText.HintCantWear(NameOf(outfitId, catalog), reason, true);
                return false;
            }
            WardrobeData data = LookService.Book.wardrobe;
            data.today = new WardrobeToday { day = TodayOf(root), seed = root.State.Seed, outfitId = outfitId, chosen = true };
            bool ok = LookService.SaveBook(out why);
            w._version++;
            Debug.Log($"[衣櫃] 今天改穿「{NameOf(outfitId, catalog)}」（第 {TodayOf(root) + 1} 天）");
            return ok;
        }

        /// <summary>
        /// 造型畫面按「套用」：記下勾選（取消採用的那幾套拿掉），todayOutfit 不是 null 時也今天改穿那一套。存檔。
        /// </summary>
        public static bool Commit(WardrobeData draft, string todayOutfit, out string why)
        {
            why = null;
            if (draft == null) return true;
            LookBook book = LookService.Book;
            WardrobeData data = draft.Clone();
            data.today = book.wardrobe.today != null ? book.wardrobe.today.Clone() : new WardrobeToday();
            data.Prune(ListedIds(Catalog));
            data.Tidy();
            book.wardrobe = data;
            if (Instance != null) Instance._version++;
            if (todayOutfit != null) return WearToday(todayOutfit, out why);
            return LookService.SaveBook(out why);
        }

        /// <summary>放掉還沒換上的那一套（造型畫面打開時：畫面自己會在套用時換）。衣櫃之後照新的決定重新準備。</summary>
        public static void CancelPending()
        {
            LookWardrobe w = Instance;
            if (w == null) return;
            if (w._running) w._cancel = true;
            w._version++;
        }

        /// <summary>測試用：忘掉這一次執行裡讀壞過的服裝和說過的提示（每個測試用自己的暫存清單，代號會重複）。</summary>
        public static void ForgetSessionState()
        {
            LookWardrobe w = Instance;
            if (w == null) return;
            w._failed.Clear();
            w._hinted.Clear();
            w._pendingHint = null;
            w._catalog = null;
            w._pick = null;
            w._verifiedActor = null;
            w._version++;
        }

        /// <summary>採用清單（approved.json；測試、截圖時資料夾可以換：見 <see cref="LookScreen.OutfitsFolderOverride"/>）。</summary>
        public static OutfitCatalog Catalog => Instance != null ? Instance.CatalogNow() : OutfitCatalog.Load(LookScreen.OutfitsFolder);

        /// <summary>畫面上列出來的服裝：原本的套裝，再照採用的順序。</summary>
        public static List<string> ListedIds(OutfitCatalog catalog)
        {
            var list = new List<string> { WardrobeData.Original };
            if (catalog != null)
                foreach (OutfitEntry e in catalog.Entries)
                    if (e != null && !string.IsNullOrEmpty(e.id) && !list.Contains(e.id)) list.Add(e.id);
            return list;
        }

        /// <summary>這一套畫面上的名字（原本的套裝、或採用時取的名稱）。</summary>
        public static string NameOf(string outfitId, OutfitCatalog catalog)
        {
            if (string.IsNullOrEmpty(outfitId)) return LookText.OriginalOutfitName;
            OutfitEntry e = catalog != null ? catalog.FindById(outfitId) : null;
            return e != null && !string.IsNullOrEmpty(e.displayName) ? e.displayName : outfitId;
        }

        /// <summary>
        /// 這一套現在穿得了嗎（原本的套裝一定可以）。不行時回傳原因（接在名稱後面的半句話），path 是 null；可以時回傳 null，path 是模型檔。
        /// 檢查：在採用清單裡、採用時的三個確認和用途都勾了、檔案在而且是 VRM、大小和採用時一樣、這一次執行沒有讀壞過。
        /// </summary>
        public static string WhyCannotWear(string outfitId, OutfitCatalog catalog, out string path)
        {
            path = null;
            if (string.IsNullOrEmpty(outfitId)) return null;
            if (Instance != null && Instance._failed.TryGetValue(outfitId, out string failed)) return failed;
            OutfitEntry entry = catalog != null ? catalog.FindById(outfitId) : null;
            if (entry == null) return LookText.ReasonNotListed;
            string check = entry.checklist != null ? entry.checklist.WhyIncomplete() : "沒有檢查表";
            if (check != null) return LookText.ReasonCheck(check);
            string file;
            try
            {
                file = Path.GetFullPath(catalog.FullPathOf(entry));
            }
            catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException)
            {
                return LookText.ReasonUnreadable(e.Message);
            }
            VrmFileProbe.Result probe = VrmFileProbe.Check(file, DevModeSpec.MaxModelBytes);
            if (!probe.Ok) return probe.Kind == VrmFileProbe.Kind.Missing ? LookText.ReasonMissingFile : LookText.ReasonUnreadable(probe.Message);
            if (entry.sizeBytes > 0 && probe.Size != entry.sizeBytes) return LookText.ReasonChanged;
            path = file;
            return null;
        }

        /// <summary>今天是哪一天：通勤時是出發那天（末班車過了午夜也不變，和事件、同行同一個日子），其他時候是時鐘的日期。</summary>
        public static int TodayOf(GameRoot root)
        {
            if (root == null || root.State == null) return -1;
            return root.Events != null ? root.Events.Today : root.State.Clock.Day;
        }

        /// <summary>她身上的模型檔（生成時用的檔；不是 CharacterLoader 生成的時候當作定義檔的模型）。</summary>
        public static string WornPath(GameRoot root, CharacterActor her)
        {
            return CharacterLoader.ModelPathOf(her) ?? DefaultPath(root);
        }

        /// <summary>原本的套裝（定義檔的模型）。</summary>
        public static string DefaultPath(GameRoot root)
        {
            if (root == null || root.HeroineDefinition == null) return null;
            return Path.GetFullPath(Path.Combine(Application.streamingAssetsPath, root.HeroineDefinition.vrmFile));
        }

        public static bool SamePath(string a, string b)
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

        // ================================================================ 今天穿哪一套

        GameRoot RootNow()
        {
            if (_root == null) _root = FindAnyObjectByType<GameRoot>();
            return _root;
        }

        /// <summary>Update 用：找不到遊戲時每半秒才再找一次（標題畫面）。</summary>
        GameRoot Root
        {
            get
            {
                if (_root != null) return _root;
                if (Time.realtimeSinceStartup < _nextRootSearch) return null;
                _nextRootSearch = Time.realtimeSinceStartup + 0.5f;
                _root = FindAnyObjectByType<GameRoot>();
                return _root;
            }
        }

        /// <summary>今天穿哪一套（記著；日子、種子、造型的資料、採用清單變了才重算）。</summary>
        public WardrobePick Wanted(GameRoot root)
        {
            int day = TodayOf(root);
            int seed = root.State.Seed;
            LookBook book = LookService.Book;
            if (_pick != null && _pickDay == day && _pickSeed == seed && _pickVersion == _version && ReferenceEquals(_pickBook, book)) return _pick;
            _pick = Resolve(root, day, seed, book);
            _pickDay = day;
            _pickSeed = seed;
            _pickVersion = _version;
            _pickBook = book;
            if (_pick.Problem != null) QueueHint(_pick.Problem);
            // 指紋（SHA-256）先在背景算：換上之前要對採用時的指紋，造型的配色也照它認
            if (_pick.Path != null) LookService.PrewarmFingerprint(_pick.Path);
            return _pick;
        }

        WardrobePick Resolve(GameRoot root, int day, int seed, LookBook book)
        {
            var pick = new WardrobePick { Day = day, Seed = seed, Occasion = WardrobeRules.OccasionOf(day) };
            OutfitCatalog catalog = CatalogNow();
            WardrobeData data = book.wardrobe ?? new WardrobeData();

            // 1. 今天已經固定下來的（玩家按了「今天改穿這一套」、或她今天已經出現過）
            if (data.today != null && data.today.AppliesTo(day, seed))
            {
                string id = data.today.outfitId ?? string.Empty;
                string why = WhyCannotWear(id, catalog, out string path);
                if (why == null) return Fill(pick, id, path, catalog, data.today.chosen ? WardrobePickSource.Chosen : WardrobePickSource.Locked, 1);
                pick.Problem = LookText.HintCantWear(NameOf(id, catalog), why, true);
                return Fill(pick, WardrobeData.Original, null, catalog, WardrobePickSource.Fallback, 0);
            }

            // 2. 照今天的場合勾了的服裝輪替（勾了卻不在採用清單裡的也列進來，才說得出「不在清單裡」）
            List<string> listed = ListedIds(catalog);
            foreach (WardrobeSlot s in data.slots)
                if (s != null && !listed.Contains(s.outfitId ?? string.Empty)) listed.Add(s.outfitId ?? string.Empty);
            List<string> wanted = data.Checked(pick.Occasion, listed);
            var ok = new List<string>();
            var paths = new Dictionary<string, string>();
            string skippedName = null, skippedWhy = null;
            foreach (string id in wanted)
            {
                string why = WhyCannotWear(id, catalog, out string path);
                if (why == null)
                {
                    ok.Add(id);
                    paths[id] = path;
                }
                else if (skippedName == null)
                {
                    skippedName = NameOf(id, catalog);
                    skippedWhy = why;
                }
            }
            if (ok.Count == 0)
            {
                if (skippedName != null) pick.Problem = LookText.HintCantWear(skippedName, skippedWhy, true);
                return Fill(pick, WardrobeData.Original, null, catalog, wanted.Count > 0 ? WardrobePickSource.Fallback : WardrobePickSource.Rotation, 0);
            }
            string chosen = WardrobeRules.Pick(seed, pick.Occasion, WardrobeRules.OrdinalOf(day), ok);
            if (skippedName != null) pick.Problem = LookText.HintCantWear(skippedName, skippedWhy, false);
            return Fill(pick, chosen, paths[chosen], catalog, WardrobePickSource.Rotation, ok.Count);
        }

        static WardrobePick Fill(WardrobePick pick, string id, string path, OutfitCatalog catalog, WardrobePickSource source, int candidates)
        {
            pick.OutfitId = id ?? string.Empty;
            pick.Path = string.IsNullOrEmpty(pick.OutfitId) ? null : path;
            pick.Name = NameOf(pick.OutfitId, catalog);
            pick.Source = source;
            pick.Candidates = candidates;
            return pick;
        }

        OutfitCatalog CatalogNow()
        {
            string folder = SafeFullPath(LookScreen.OutfitsFolder);
            if (_catalog == null || !string.Equals(_catalogFolder, folder, StringComparison.OrdinalIgnoreCase))
            {
                if (_catalogFolder != null && !string.Equals(_catalogFolder, folder, StringComparison.OrdinalIgnoreCase))
                {
                    // 換了另一份採用清單（測試的暫存資料夾）：代號可能重複，讀壞過的、說過的提示都重來
                    _failed.Clear();
                    _hinted.Clear();
                }
                _catalog = OutfitCatalog.Load(folder);
                _catalogFolder = folder;
                _catalogStamp = Stamp(folder);
                _version++;
            }
            return _catalog;
        }

        /// <summary>每隔幾秒看一次 approved.json 有沒有改（開發者模式採用、取消採用之後）。</summary>
        void CheckCatalog()
        {
            if (Time.realtimeSinceStartup < _nextCatalogCheck) return;
            _nextCatalogCheck = Time.realtimeSinceStartup + LookSpec.CatalogCheckSeconds;
            string folder = SafeFullPath(LookScreen.OutfitsFolder);
            if (_catalog == null) return;
            if (!string.Equals(_catalogFolder, folder, StringComparison.OrdinalIgnoreCase) || Stamp(folder) != _catalogStamp)
            {
                _catalog = null;
                _version++;
            }
        }

        static string SafeFullPath(string path)
        {
            try
            {
                return Path.GetFullPath(path);
            }
            catch (Exception)
            {
                return path ?? string.Empty;
            }
        }

        static DateTime Stamp(string folder)
        {
            try
            {
                string file = Path.Combine(folder, DevModeSpec.CatalogFileName);
                return File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return DateTime.MinValue;
            }
        }

        // ================================================================ 掛勾

        /// <summary>CharacterLoader 生成她之前問的：今天穿的那一套（原本的套裝回傳 null）。</summary>
        static string ProvidePath(CharacterDefinition definition)
        {
            if (definition == null || definition.characterId != CharacterIds.Heroine) return null;
            LookWardrobe w = Instance;
            GameRoot root = w != null ? w.RootNow() : null;
            if (root == null || root.State == null) return null;
            // 衣櫃自己在背景載入時：就是那一套（中途資料變了也不改，OnModelLoaded 才認得出來、藏得起來）
            if (w._expectPath != null) return SamePath(w._expectPath, DefaultPath(root)) ? null : w._expectPath;
            return w.Wanted(root).Path;
        }

        /// <summary>她的模型載入完成：衣櫃在背景準備的那一套先藏起來（在第一次被畫出來之前）。</summary>
        static void OnModelLoaded(CharacterActor actor)
        {
            LookWardrobe w = Instance;
            if (w == null || w._expectPath == null || actor == null || actor == w._preloadOld) return;
            if (actor.CharacterId != CharacterIds.Heroine) return;
            if (w._preloadLoader == null || actor.transform.parent != w._preloadLoader) return;
            if (!SamePath(CharacterLoader.ModelPathOf(actor), w._expectPath)) return;
            actor.gameObject.SetActive(false);
        }

        static void OnLookChanged()
        {
            if (Instance != null) Instance._version++;
        }

        static string WhyTryOnMustWait()
        {
            return Instance != null && Instance._running ? LookText.WardrobeBusy : null;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            LookWardrobe w = Instance;
            if (w == null) return;
            // 換場景（回標題、重新開始、讀檔）：她會重新生成（直接穿今天的那一套）；還在準備的那一套跟著舊場景刪掉。
            // 背景載入的那個檔馬上忘掉：新場景生成她的時候要問今天的那一套，載好時也不能被當成衣櫃準備的藏起來
            w._root = null;
            w._nextRootSearch = 0f;
            w._hooked = null;
            w._pick = null;
            w._verifiedActor = null;
            w._expectPath = null;
            w._preloadOld = null;
            w._preloadLoader = null;
            if (w._running) w._cancel = true;
        }

        // ================================================================ 每一幀

        void Update()
        {
            GameRoot root = Root;
            if (root == null || root.State == null || root.HeroineDefinition == null || root.Characters == null) return;
            HookSwitcher(root);
            CheckCatalog();
            FlushHint(root);
            if (_running || Time.realtimeSinceStartup < _nextAttempt || WhyWait(root) != null) return;
            CharacterActor her = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            if (her == null) return; // 開機時還在載入
            WardrobePick want = Wanted(root);
            string wantPath = want.Path ?? DefaultPath(root);
            if (SamePath(WornPath(root, her), wantPath))
            {
                if (want.Path != null && her.IsPlaceholder)
                {
                    // 開機時就讀壞了（變成膠囊）：這一次執行不穿它
                    Fail(want.OutfitId, LookText.ReasonLoadFailed);
                    return;
                }
                if (want.Path != null && _verifiedActor != her)
                {
                    _verifiedActor = her;
                    if (!FingerprintMatches(want))
                    {
                        Fail(want.OutfitId, LookText.ReasonChanged);
                        return;
                    }
                }
                LockToday(her, want);
                return;
            }
            _running = true;
            _cancel = false;
            StartCoroutine(SwapRoutine(root, her, want));
        }

        /// <summary>現在先不要自己換的原因（開發者模式在試穿、造型畫面開著…）；可以時回傳 null。</summary>
        static string WhyWait(GameRoot root)
        {
            if (HeroineTryOn.IsActive) return "開發者模式的試穿中";
            DevModelViewer dev = DevModelViewer.Instance;
            if (dev != null && (dev.IsOpen || (dev.TryOn != null && dev.TryOn.Busy))) return "開發者模式開著";
            LookScreen screen = LookService.ScreenUi;
            if (screen != null && (screen.IsOpen || screen.Previewing || screen.Busy)) return "造型畫面開著";
            return null;
        }

        /// <summary>
        /// 事件、對話進行中不換（事件拿著她的參照；對話裡她在說話、換表情）。只是選單開著（一天開始選班次、星期六要做什麼）可以換：
        /// 那時候她不在畫面上，正是換衣服的時候（對話框的選單也算「對話框開著」，所以這裡不用 DevModeGate.InDialogue）。
        /// </summary>
        static bool SafeForSwap(GameRoot root)
        {
            if (root.State != null && root.State.ActiveEvent != null) return false;
            if (root.Events != null && root.Events.ActiveScript != null) return false;
            return root.Dialogue == null || !root.Dialogue.IsRunning;
        }

        void HookSwitcher(GameRoot root)
        {
            LocationSwitcher switcher = root.Locations;
            if (switcher == null || switcher == _hooked) return;
            if (_hooked != null) _hooked.Entered -= OnEntered;
            switcher.Entered += OnEntered;
            _hooked = switcher;
        }

        /// <summary>
        /// 她今天第一次出現（在畫面上）時，把今天穿的那一套固定下來：之後同一天改了勾選也不會換（從下一個那種日子開始算）。
        /// 沒有設定衣櫃時（只有原本的套裝）什麼都不寫。
        /// </summary>
        void LockToday(CharacterActor her, WardrobePick want)
        {
            if (!her.gameObject.activeInHierarchy) return;
            WardrobeData data = LookService.Book.wardrobe;
            if (data == null || data.SlotsAreDefault || (data.today != null && data.today.AppliesTo(want.Day, want.Seed))) return;
            data.today = new WardrobeToday { day = want.Day, seed = want.Seed, outfitId = want.OutfitId, chosen = false };
            LookService.SaveBook(out _);
            _version++;
            Debug.Log($"[衣櫃] 她今天第一次出現：第 {want.Day + 1} 天固定穿「{want.Name}」");
        }

        bool FingerprintMatches(WardrobePick pick)
        {
            if (pick == null || pick.Path == null) return true;
            OutfitEntry entry = CatalogNow().FindById(pick.OutfitId);
            if (entry == null || string.IsNullOrEmpty(entry.sha256)) return true;
            string sha = LookService.Fingerprint(pick.Path);
            return string.IsNullOrEmpty(sha) || string.Equals(sha, entry.sha256, StringComparison.OrdinalIgnoreCase);
        }

        void Fail(string outfitId, string why)
        {
            if (string.IsNullOrEmpty(outfitId)) return;
            _failed[outfitId] = why;
            _version++;
            Debug.LogWarning($"[衣櫃] 「{NameOf(outfitId, CatalogNow())}」{why}：這一次執行先不穿它");
        }

        void QueueHint(string text)
        {
            if (string.IsNullOrEmpty(text) || !_hinted.Add(text)) return;
            _pendingHint = text;
        }

        /// <summary>提示等畫面亮著、造型畫面沒開的時候才說（一句話，一次）。</summary>
        void FlushHint(GameRoot root)
        {
            if (_pendingHint == null || root.Dialogue == null || root.Dialogue.View == null) return;
            if (root.Locations != null && root.Locations.IsTransitioning) return;
            LookScreen screen = LookService.ScreenUi;
            if (screen != null && screen.IsOpen) return;
            root.ShowHint(_pendingHint);
            LastHint = _pendingHint;
            HintCount++;
            Debug.Log("[衣櫃] 提示：" + _pendingHint);
            _pendingHint = null;
        }

        // ================================================================ 換衣服

        IEnumerator SwapRoutine(GameRoot root, CharacterActor old, WardrobePick target)
        {
            var watch = Stopwatch.StartNew();
            int frames = 0;
            float maxFrame = 0f;
            CharacterActor fresh = null;
            string targetPath = target.Path ?? DefaultPath(root);
            string fromName = Path.GetFileName(WornPath(root, old));
            try
            {
                Transform loader = root.Characters.transform;
                Vector3 local = loader.InverseTransformPoint(old.transform.position);
                float yaw = (Quaternion.Inverse(loader.rotation) * old.transform.rotation).eulerAngles.y;
                _expectPath = targetPath;
                _preloadOld = old;
                _preloadLoader = loader;
                Debug.Log($"[衣櫃] {target}：先在背景載入，等她不在畫面上、或下一次換地點的淡出中才換上");
                // 遊戲生成她的同一條路（虛化、裙襬封口、端莊模式、表情、眨眼、視線、授權、造型的配色都照樣掛上）；載好的那一刻 OnModelLoaded 先藏起來
                Task<CharacterActor> spawn = root.Characters.SpawnAsync(root.HeroineDefinition, local, yaw);
                while (!spawn.IsCompleted)
                {
                    yield return null;
                    frames++;
                    maxFrame = Mathf.Max(maxFrame, Time.unscaledDeltaTime);
                }
                bool sceneChanged = _preloadLoader == null; // 換場景時 OnSceneLoaded 已經忘掉了
                _expectPath = null;
                _preloadLoader = null;
                fresh = spawn.Status == TaskStatus.RanToCompletion ? spawn.Result : null;
                if (sceneChanged && fresh != null && fresh.transform.parent != loader) fresh = null; // 不是這一次生成的，不碰
                double preloadMs = watch.Elapsed.TotalMilliseconds;
                if (_cancel || root == null) yield break;
                if (fresh == null)
                {
                    // 不是讀壞（讀壞會變成膠囊）：角色定義檔、生成的地方出了問題。過幾秒再試，不要每一幀重來
                    Debug.LogWarning("[衣櫃] 她沒有生成（見 Console），過幾秒再試");
                    _nextAttempt = Time.realtimeSinceStartup + LookSpec.RetrySeconds;
                    _version++;
                    yield break;
                }
                if (fresh.gameObject.activeSelf) fresh.gameObject.SetActive(false); // 膠囊（這台電腦沒有原本的模型檔）不會經過 OnModelLoaded
                if (target.Path != null && fresh.IsPlaceholder)
                {
                    Fail(target.OutfitId, LookText.ReasonLoadFailed);
                    yield break;
                }
                if (!FingerprintMatches(target))
                {
                    Fail(target.OutfitId, LookText.ReasonChanged);
                    yield break;
                }

                // 載好了：等她不在畫面上（不在這個地點、沒有在換地點），或下一次換地點的淡出中（OnEntered）
                _readyReport = new WardrobeSwapReport { From = fromName, To = Path.GetFileName(targetPath), PreloadMs = preloadMs, Frames = frames, MaxFrameMs = maxFrame * 1000f };
                _readyWait = Stopwatch.StartNew();
                _ready = fresh;
                _readyOld = old;
                _readyTarget = target;
                while (_ready != null)
                {
                    if (_cancel || root == null || old == null || fresh == null) yield break;
                    if (WhyWait(root) != null || !SamePath(PathToWear(root), targetPath)) yield break; // 試穿開始了、今天要的換了：重新來
                    if (!old.gameObject.activeInHierarchy && (root.Locations == null || !root.Locations.IsTransitioning) && SafeForSwap(root))
                    {
                        DoSwap(root, "她不在畫面上");
                        break;
                    }
                    yield return null;
                }
            }
            finally
            {
                _expectPath = null;
                _preloadOld = null;
                _preloadLoader = null;
                _ready = null;
                _readyOld = null;
                _readyTarget = null;
                if (fresh != null && fresh != _lastSwapped)
                {
                    // 沒有換上（取消、讀壞了、試穿開始了）：載好的那一套刪掉
                    fresh.gameObject.SetActive(false);
                    Destroy(fresh.gameObject);
                }
                _running = false;
                _cancel = false;
            }
        }

        /// <summary>換地點、畫面全黑的那一刻（地點建好、她已經放好、還沒淡入）：載好的那一套在這時換上。</summary>
        void OnEntered(LocationRoot location)
        {
            if (_ready == null || _readyOld == null || _readyTarget == null) return;
            GameRoot root = RootNow();
            if (root == null || WhyWait(root) != null || !SafeForSwap(root)) return;
            if (!SamePath(PathToWear(root), _readyTarget.Path ?? DefaultPath(root))) return;
            DoSwap(root, "換地點的淡出中");
        }

        /// <summary>
        /// 舊的換成載好的那一套（同一幀）：舊的先站起來讓出座位、停用、刪掉（和開發者模式的試穿同一個順序）；
        /// 新的站在同一個地方（坐著就坐同一個座位），在不在場和舊的一樣。
        /// </summary>
        void DoSwap(GameRoot root, string when)
        {
            var watch = Stopwatch.StartNew();
            CharacterActor old = _readyOld, fresh = _ready;
            WardrobePick target = _readyTarget;
            WardrobeSwapReport report = _readyReport;
            report.WaitMs = _readyWait != null ? _readyWait.Elapsed.TotalMilliseconds : 0d;
            _ready = null;
            _readyOld = null;
            _readyTarget = null;

            bool present = old.gameObject.activeSelf;
            SeatSpot seat = old.Body != null ? old.Body.Seat : null;
            if (seat == null) seat = null; // 座位已經刪掉時是假的 null
            Vector3 position = old.transform.position;
            Quaternion rotation = old.transform.rotation;
            if (old.Body != null) old.Body.ResetToStanding();
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);

            fresh.transform.SetPositionAndRotation(position, rotation);
            if (present)
            {
                fresh.gameObject.SetActive(true);
                if (seat != null && fresh.Body != null && !seat.IsOccupied) fresh.Body.SitOn(seat, animate: false);
                else
                {
                    if (fresh.Body != null) fresh.Body.ResetToStanding();
                    fresh.transform.SetPositionAndRotation(position, rotation);
                }
            }
            // 視線看現在的鏡頭（載入的時候如果切換過桌面／VR，GameRoot 也會改；這裡再確認一次）
            if (fresh.Gaze != null && root.Rig != null && root.Rig.Camera != null) fresh.Gaze.Viewer = root.Rig.Camera.transform;
            // 背景載入之後造型改過：照現在記下的配色再換一次（沒有改就什麼都不做）
            LookService.ApplyTo(fresh);
            _lastSwapped = fresh;
            _verifiedActor = fresh;
            _version++;

            report.When = when;
            report.SwapMs = watch.Elapsed.TotalMilliseconds;
            LastSwap = report;
            SwapCount++;
            Debug.Log($"[衣櫃] 換好了，{target}：{report}");
        }
    }
}
