using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.DevMode;

namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 她的造型（第八批 W4-C，2026-12-10）：記住玩家選的髮色、瞳色、衣服的配色，她的模型每次載入時自動換上；打開「造型」畫面（<see cref="LookScreen"/>）。
    /// <list type="bullet">
    /// <item><b>自己啟動</b>：<see cref="RuntimeInitializeOnLoadMethodAttribute"/> 建一個常駐的小物件（不改 GameRoot、選單、存檔）。</item>
    /// <item><b>自動套用</b>：訂閱 <see cref="CharacterLoader.ModelLoaded"/>：她（真的模型，不是膠囊）每次載入、重新生成（讀檔、開新遊戲、開發者模式換回原本的、換服裝）
    /// 的那一刻、第一次被畫出來之前換好。什麼都沒選時完全不動她（連元件都不加，行為和以前一樣）。</item>
    /// <item><b>照模型檔認</b>：衣服的配色記在模型檔的指紋（SHA-256，和 approved.json 同一種）底下；換了別的模型檔就用那個檔自己的配色（沒有就是原本的）；
    /// 髮色、瞳色跟著她走（換了服裝也延續，換到另一個模型時照那個模型的頭髮重新烘）。</item>
    /// <item><b>存檔</b>：存成存檔旁邊的小檔（<see cref="LookStore"/>，跟著 SaveSlot 的路徑走；測試模式不碰真正的檔）。</item>
    /// <item><b>入口</b>：桌面按 <see cref="LookSpec.HotkeyText"/>（不是對話、不是事件進行中、沒有暫停、不在換地點、不是 VR 的時候）。之後交辦的人會接到開新遊戲和手機：呼叫 <see cref="OpenScreen"/>。</item>
    /// </list>
    /// <para><b>給之後接存檔、手機、開新遊戲、拍照的人（公開介面）</b>：<see cref="Book"/>（全部的資料）、<see cref="ToJson"/>／<see cref="FromJson"/>、
    /// <see cref="SelectionForHeroine"/>（她現在的選擇）、<see cref="Commit"/>（記下並套用）、<see cref="OpenScreen"/>、<see cref="Changed"/>（變了的通知）、
    /// <see cref="Fingerprint"/>（模型檔的指紋）、<see cref="CharacterLoader.ModelLoaded"/>（載入完成的掛勾）。</para>
    /// </summary>
    public sealed class LookService : MonoBehaviour
    {
        public static LookService Instance { get; private set; }

        /// <summary>測試、截圖工具用：自動測試的測試模式裡，按鍵照樣能打開畫面。每次進 Play Mode 清掉。</summary>
        public static bool AllowDuringAutomatedTests { get; set; }

        /// <summary>造型的資料變了（套用、讀進新的資料）。</summary>
        public static event Action Changed;

        /// <summary>最近一次自動套用的結果（測試、驗證用；沒有套用過是 null）。</summary>
        public static LookApplyReport? LastAutoApply { get; private set; }

        /// <summary>這一個 Play 階段自動套用了幾次（測試用）。</summary>
        public static int AutoApplyCount { get; private set; }

        static LookBook s_book;
        static string s_loadedFrom;
        static readonly Dictionary<string, (long length, DateTime time, string sha)> s_hashes = new Dictionary<string, (long, DateTime, string)>();
        static readonly Dictionary<string, Task<string>> s_pending = new Dictionary<string, Task<string>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            AllowDuringAutomatedTests = false;
            Changed = null;
            LastAutoApply = null;
            AutoApplyCount = 0;
            s_book = null;
            s_loadedFrom = null;
            s_pending.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            CharacterLoader.ModelLoaded -= OnModelLoaded;
            CharacterLoader.ModelLoaded += OnModelLoaded;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInstance();
            PrewarmHeroineFingerprint();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            EnsureInstance();
            // 換場景（回標題、重新開始、讀檔）：畫面和預覽放掉，她重新生成時自動換上記下的樣子
            if (ScreenUi != null) ScreenUi.ForgetAfterSceneChange();
            PrewarmHeroineFingerprint();
        }

        /// <summary>常駐的小物件（沒有就建一個）。</summary>
        public static LookService EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("她的造型");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<LookService>();
            LookScreen screen = go.AddComponent<LookScreen>();
            screen.enabled = false;
            return Instance;
        }

        /// <summary>造型畫面（常駐的小物件上；關著時停用，不跑 OnGUI）。</summary>
        public static LookScreen ScreenUi => Instance != null ? Instance.GetComponent<LookScreen>() : null;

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
            if (Instance == this) Instance = null;
        }

        // ================================================================ 資料

        /// <summary>全部的造型資料（第一次用到時讀小檔；存檔的路徑換了會重新讀）。</summary>
        public static LookBook Book
        {
            get
            {
                string from = LookStore.UsesFile ? LookStore.FilePath : null;
                if (s_book == null || s_loadedFrom != from)
                {
                    s_book = LookStore.Load();
                    s_loadedFrom = from;
                }
                return s_book;
            }
        }

        /// <summary>全部的資料存成 JSON（之後併進存檔用）。</summary>
        public static string ToJson() => Book.ToJson();

        /// <summary>
        /// 讀進一份 JSON（例如讀檔時從存檔拿出來的）：取代現在的資料、存到小檔（save 為 true 時）、套用到場景裡的她。讀不懂時回傳 false，不改任何東西。
        /// </summary>
        public static bool FromJson(string json, bool save, out string why)
        {
            why = null;
            LookBook book;
            try
            {
                book = LookBook.FromJson(json);
            }
            catch (ArgumentException e)
            {
                why = "造型的資料讀不懂：" + e.Message;
                return false;
            }
            s_book = book;
            s_loadedFrom = LookStore.UsesFile ? LookStore.FilePath : null;
            if (save && !LookStore.Save(book, out why)) return false;
            ApplyToHeroine();
            Changed?.Invoke();
            return true;
        }

        /// <summary>丟掉記憶體裡的資料，下次用到時重新讀小檔（測試「重新讀之後還在」用）。</summary>
        public static void Reload()
        {
            s_book = null;
        }

        /// <summary>
        /// 記下一組選擇並存檔、套用到場景裡的她。sha256、fileName：這組衣服配色屬於哪一個模型檔（髮色、瞳色不分模型）。
        /// </summary>
        public static bool Commit(LookSelection selection, string sha256, string fileName, out string why)
        {
            Book.Store(sha256, fileName, selection);
            bool ok = LookStore.Save(Book, out why);
            ApplyToHeroine();
            Changed?.Invoke();
            return ok;
        }

        /// <summary>記下最後一次選的採用服裝（approved.json 的 id；空字串＝原本的服裝）並存檔。</summary>
        public static void RememberOutfit(string outfitId)
        {
            Book.outfitId = outfitId ?? "";
            LookStore.Save(Book, out _);
            Changed?.Invoke();
        }

        // ================================================================ 她

        /// <summary>場景裡的她（包括暫時不在場的）；沒有或是膠囊時是 null。</summary>
        public static CharacterActor Heroine
        {
            get
            {
                CharacterActor actor = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
                return actor != null && !actor.IsPlaceholder ? actor : null;
            }
        }

        /// <summary>她現在用的模型檔（完整路徑；開發者模式的試穿、換服裝時是那個檔）。沒有遊戲時是 null。</summary>
        public static string HeroineModelPath()
        {
            CharacterActor actor = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            CharacterDefinition def = actor != null ? actor.Definition : null;
            if (def == null)
            {
                GameRoot root = FindAnyObjectByType<GameRoot>();
                def = root != null ? root.HeroineDefinition : null;
            }
            return def != null ? CharacterLoader.ModelPathFor(def) : null;
        }

        /// <summary>她現在的模型檔的完整選擇（髮色、瞳色＋這個模型檔的衣服）。</summary>
        public static LookSelection SelectionForHeroine()
        {
            string path = HeroineModelPath();
            return Book.SelectionFor(path != null ? Fingerprint(path) : "");
        }

        /// <summary>把記下的造型（或指定的選擇）套用到場景裡的她（真的模型才會換）。她不在時回傳 null。</summary>
        public static LookApplyReport? ApplyToHeroine(LookSelection selection = null)
        {
            CharacterActor actor = Heroine;
            if (actor == null) return null;
            string path = CharacterLoader.ModelPathFor(actor.Definition);
            string sha = Fingerprint(path);
            selection = selection ?? Book.SelectionFor(sha);
            LookApplier applier = actor.GetComponent<LookApplier>();
            if (applier == null)
            {
                if (selection.IsAllOriginal) return null; // 什麼都沒選：不動她
                applier = LookApplier.Attach(actor.gameObject, Path.GetFileName(path), sha);
            }
            return applier.Apply(selection);
        }

        static void OnModelLoaded(CharacterActor actor)
        {
            if (actor == null || actor.IsPlaceholder || actor.CharacterId != CharacterIds.Heroine || actor.Definition == null) return;
            LookBook book = Book;
            if (book.IsEmpty) return; // 什麼都沒選過：完全不動（不算指紋、不加元件）
            string path = CharacterLoader.ModelPathFor(actor.Definition);
            string sha = Fingerprint(path);
            LookSelection selection = book.SelectionFor(sha);
            if (selection.IsAllOriginal) return;
            LookApplier applier = LookApplier.Attach(actor.gameObject, Path.GetFileName(path), sha);
            LookApplyReport report = applier.Apply(selection);
            LastAutoApply = report;
            AutoApplyCount++;
            Debug.Log($"[造型] 她載入時換上了選好的樣子（{Path.GetFileName(path)}）：{selection}；{report}");
        }

        // ================================================================ 模型檔的指紋

        /// <summary>
        /// 模型檔的 SHA-256（小寫十六進位，和 approved.json 的一樣）。同一個檔（路徑、大小、修改時間都一樣）只算一次；
        /// 她的模型在開機時就先在背景算（<see cref="PrewarmHeroineFingerprint"/>），載入完成時通常已經好了。檔案不在時回傳空字串。
        /// </summary>
        public static string Fingerprint(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return string.Empty;
            string key;
            FileInfo fi;
            try
            {
                key = Path.GetFullPath(path).ToLowerInvariant();
                fi = new FileInfo(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                return string.Empty;
            }
            if (s_hashes.TryGetValue(key, out var known) && known.length == fi.Length && known.time == fi.LastWriteTimeUtc) return known.sha;
            string sha = null;
            if (s_pending.TryGetValue(key, out Task<string> task))
            {
                s_pending.Remove(key);
                try
                {
                    sha = task.Result;
                }
                catch (AggregateException)
                {
                    sha = null;
                }
            }
            try
            {
                if (sha == null) sha = OutfitCatalog.Sha256Of(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return string.Empty;
            }
            s_hashes[key] = (fi.Length, fi.LastWriteTimeUtc, sha);
            return sha;
        }

        /// <summary>開機、換場景時：有造型的設定才在背景先算她的模型檔的指紋（大的檔要一點時間，不要卡在她出現的那一刻）。</summary>
        static void PrewarmHeroineFingerprint()
        {
            if (Book.IsEmpty) return;
            GameRoot root = FindAnyObjectByType<GameRoot>();
            if (root == null || root.HeroineDefinition == null) return;
            string path = CharacterLoader.ModelPathFor(root.HeroineDefinition);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            string key = Path.GetFullPath(path).ToLowerInvariant();
            if (s_hashes.ContainsKey(key) || s_pending.ContainsKey(key)) return;
            s_pending[key] = Task.Run(() => OutfitCatalog.Sha256Of(path));
        }

        // ================================================================ 入口（按鍵）

        /// <summary>這一幀有沒有按下 Ctrl+Shift+L（不含 Alt）。</summary>
        public static bool HotkeyPressedThisFrame(Keyboard kb)
        {
            return kb != null && kb.lKey.wasPressedThisFrame && kb.ctrlKey.isPressed && kb.shiftKey.isPressed && !kb.altKey.isPressed;
        }

        /// <summary>偵測到幾次按鍵（測試用）。</summary>
        public int HotkeyCount { get; private set; }

        /// <summary>最近一次按鍵沒有打開的原因（測試、除錯用）。</summary>
        public string LastBlockedReason { get; private set; }

        void Update()
        {
            if (!HotkeyPressedThisFrame(Keyboard.current)) return;
            HotkeyCount++;
            LookScreen screen = ScreenUi;
            if (screen == null) return;
            if (screen.IsOpen)
            {
                screen.Close(false);
                return;
            }
            LastBlockedReason = OpenScreen();
        }

        /// <summary>打開造型畫面（開新遊戲的流程、手機的頁面也呼叫這裡）。不能打開時回傳原因，可以打開時回傳 null。</summary>
        public static string OpenScreen()
        {
            EnsureInstance();
            GameRoot root = FindAnyObjectByType<GameRoot>();
            string why = LookGate.WhyBlocked(LookGate.Read(root, AllowDuringAutomatedTests));
            if (why != null) return why;
            return ScreenUi.Open(root) ? null : "打不開（見 Console）";
        }
    }
}
