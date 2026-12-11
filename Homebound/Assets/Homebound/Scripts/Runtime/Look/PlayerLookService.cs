using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Protagonist;

namespace Homebound.Runtime.Look
{
    /// <summary>一次套用你的造型的結果（測試、筆記用）。</summary>
    public struct PlayerApplyReport
    {
        public string ModelFile;
        public LookApplyReport? Colors;
        /// <summary>清單裡有幾條滑桿、模型上能調的有幾條、不是 0 的有幾條（沒有清單時都是 0）。</summary>
        public int Sliders, Supported, NonZero;
        /// <summary>臉上被設成不接影子的材質有幾個（真的有設到，不是因為沒有這個開關而空過）。</summary>
        public int ShadowlessFaceMaterials;

        public override string ToString() =>
            $"{ModelFile}：滑桿 {NonZero}/{Supported}（清單 {Sliders} 條）；顏色 {(Colors.HasValue ? Colors.Value.ToString() : "沒有換")}；臉不接影子的材質 {ShadowlessFaceMaterials} 個";
    }

    /// <summary>
    /// 你的造型（男主角；第八批 collect3，2026-12-10）：記住你選的顏色、滑桿、身高（造型小檔的 <see cref="LookBook.player"/>）和年齡（存檔），
    /// 男主角的身體每次載好時套上（<see cref="ProtagonistBody.Loaded"/>），合照時照你選的身高縮放（<see cref="ProtagonistBody.HeightProvider"/>）；打開「你的造型」畫面（<see cref="PlayerLookScreen"/>）。
    /// <list type="bullet">
    /// <item><b>自己啟動</b>：和她的造型一樣用 <see cref="RuntimeInitializeOnLoadMethodAttribute"/> 建一個常駐的小物件（不改 GameRoot、存檔的程式）。</item>
    /// <item><b>什麼都沒改時完全不動他</b>（連元件都不加，行為和以前一樣）。</item>
    /// <item><b>換色</b>用她的那一套（<see cref="LookApplier"/>，男主角的皮膚可以換：<see cref="LookPart.Skin"/>）；<b>滑桿</b>用 <see cref="PlayerShapeApplier"/>（照模型旁邊的清單）。
    /// 套完之後臉的材質照樣不接影子（<see cref="ProtagonistBody.MakeFaceShadowless"/>；換色不複製材質，開關本來就留著，這裡再設一次保險）。</item>
    /// <item><b>年齡</b>在存檔（<c>GameState.Protagonist</c>）；R1：20 歲起。她知道你幾歲之後還能不能改是一個開關（<see cref="PlayerLookSpec.LockAgeAfterSheKnows"/>，預設可以改）。</item>
    /// </list>
    /// </summary>
    public sealed class PlayerLookService : MonoBehaviour
    {
        public static PlayerLookService Instance { get; private set; }

        /// <summary>測試、截圖工具用：自動測試裡照樣能打開畫面、暫停選單照樣列出「你的造型」。每次進 Play Mode 清掉。</summary>
        public static bool AllowDuringAutomatedTests { get; set; }

        /// <summary>你的造型變了（套用）。</summary>
        public static event Action Changed;

        /// <summary>男主角載好時自動套用了幾次、最近一次的結果（測試用）。</summary>
        public static int AutoApplyCount { get; private set; }
        public static PlayerApplyReport? LastAutoApply { get; private set; }

        static readonly Dictionary<string, (long length, DateTime time, PlayerShapeManifest manifest, string why)> s_manifests =
            new Dictionary<string, (long, DateTime, PlayerShapeManifest, string)>(StringComparer.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            AllowDuringAutomatedTests = false;
            Changed = null;
            AutoApplyCount = 0;
            LastAutoApply = null;
            s_manifests.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            ProtagonistBody.Loaded -= OnBodyLoaded;
            ProtagonistBody.Loaded += OnBodyLoaded;
            ProtagonistBody.HeightProvider = () => TargetHeightMeters;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInstance();
            PrewarmFingerprint();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            EnsureInstance();
            PlayerLookScreen screen = ScreenUi;
            if (screen != null && screen.IsOpen) screen.CancelDraft();
            PrewarmFingerprint();
        }

        /// <summary>常駐的小物件（沒有就建一個）。</summary>
        public static PlayerLookService EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("你的造型");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PlayerLookService>();
            PlayerLookScreen screen = go.AddComponent<PlayerLookScreen>();
            screen.enabled = false;
            return Instance;
        }

        /// <summary>你的造型畫面（常駐的小物件上；關著時停用）。</summary>
        public static PlayerLookScreen ScreenUi => Instance != null ? Instance.GetComponent<PlayerLookScreen>() : null;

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

        /// <summary>
        /// 在背景先算男主角模型檔的指紋（公版 28 MB：不要卡在他載好、或打開你的造型的那一刻）。只算一次（同一個檔記著），在背景的執行緒算。
        /// </summary>
        static void PrewarmFingerprint()
        {
            LookService.PrewarmFingerprint(ProtagonistBody.ResolveModelPath());
        }

        // ================================================================ 資料

        /// <summary>你的造型的資料（造型小檔的 player；跟著存檔的路徑走，測試模式沒換路徑時只在記憶體裡）。</summary>
        public static PlayerLookData Data => LookService.Book.player;

        /// <summary>你選的身高（公尺）；0＝模型原本的身高。</summary>
        public static float TargetHeightMeters => Data.heightCm > 0 ? Data.heightCm / 100f : 0f;

        /// <summary>男主角這一次會載的模型檔（完整路徑；公版不在時是乘客的母版）。</summary>
        public static string ModelPath() => ProtagonistBody.ResolveModelPath();

        /// <summary>這個模型檔的滑桿清單（同一個檔讀一次；清單檔改了會重新讀）。沒有清單、讀不懂時回傳 null，原因在 why。</summary>
        public static PlayerShapeManifest ManifestFor(string modelPath, out string why)
        {
            why = null;
            string path = PlayerLookSpec.ManifestPathFor(modelPath);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                why = "沒有滑桿的清單檔";
                return null;
            }
            FileInfo fi;
            try
            {
                fi = new FileInfo(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                why = e.Message;
                return null;
            }
            if (s_manifests.TryGetValue(path, out var known) && known.length == fi.Length && known.time == fi.LastWriteTimeUtc)
            {
                why = known.why;
                return known.manifest;
            }
            PlayerShapeManifest manifest = PlayerShapeManifest.Load(path, out why);
            if (manifest == null) Debug.LogWarning("[你的造型] " + why);
            s_manifests[path] = (fi.Length, fi.LastWriteTimeUtc, manifest, why);
            return manifest;
        }

        /// <summary>記下的樣子（這個模型檔的顏色、滑桿；身高；年齡照存檔）。</summary>
        public static PlayerLookDraft SavedDraft(string modelPath, GameState state)
        {
            string sha = LookService.Fingerprint(modelPath);
            string file = string.IsNullOrEmpty(modelPath) ? string.Empty : Path.GetFileName(modelPath);
            PlayerLookData data = Data;
            return new PlayerLookDraft
            {
                Colors = data.SelectionFor(sha),
                Shapes = data.ShapesFor(sha, file),
                HeightCm = data.heightCm,
                Age = AgeOf(state),
            };
        }

        // ================================================================ 套用到模型上

        /// <summary>
        /// 把一份造型套到這個模型上（遊戲裡的他、展示台上的他）：顏色（皮膚可以換）、滑桿。身高不在這裡（遊戲裡在 <see cref="ProtagonistBody.Show"/>，展示台自己縮放）。
        /// 什麼都沒改、模型上也還沒有元件時不加元件。套完之後臉的材質照樣不接影子。
        /// </summary>
        public static PlayerApplyReport ApplyLook(GameObject model, string modelPath, PlayerLookDraft draft)
        {
            var report = new PlayerApplyReport { ModelFile = string.IsNullOrEmpty(modelPath) ? string.Empty : Path.GetFileName(modelPath) };
            if (model == null || draft == null) return report;
            string sha = LookService.Fingerprint(modelPath);
            LookApplier colors = model.GetComponent<LookApplier>();
            if (colors != null || !draft.Colors.IsAllOriginal)
            {
                colors = LookApplier.Attach(model, report.ModelFile, sha, forPlayer: true);
                report.Colors = colors.Apply(draft.Colors);
            }
            PlayerShapeManifest manifest = ManifestFor(modelPath, out _);
            PlayerShapeApplier shapes = model.GetComponent<PlayerShapeApplier>();
            if (manifest != null && (shapes != null || draft.Shapes.Count > 0))
            {
                shapes = PlayerShapeApplier.Attach(model, manifest);
                shapes.SetAll(draft.Shapes);
            }
            if (shapes != null)
            {
                report.Sliders = shapes.SliderCount;
                report.Supported = shapes.SupportedCount;
                foreach (PlayerShapeSlider s in manifest != null ? manifest.Sliders : new List<PlayerShapeSlider>())
                    if (shapes.Supports(s.id) && shapes.ValueOf(s.id) != 0) report.NonZero++;
            }
            report.ShadowlessFaceMaterials = ProtagonistBody.MakeFaceShadowless(model);
            return report;
        }

        /// <summary>男主角的身體載好、藏起來的那一刻（第一次被畫出來之前）：有改過造型就套上。</summary>
        static void OnBodyLoaded(CharacterActor actor)
        {
            if (actor == null || actor.IsPlaceholder) return;
            if (Data.IsEmpty) return; // 什麼都沒改：完全不動他
            string path = CharacterLoader.ModelPathOf(actor) ?? ModelPath();
            GameRoot root = FindAnyObjectByType<GameRoot>();
            PlayerApplyReport report = ApplyLook(actor.gameObject, path, SavedDraft(path, root != null ? root.State : null));
            LastAutoApply = report;
            AutoApplyCount++;
            Debug.Log("[你的造型] 男主角載好時換上了選好的樣子：" + report);
        }

        /// <summary>已經載好（藏著）的那一份男主角照現在記下的樣子更新，下一次擺出來時重新量身高。</summary>
        public static PlayerApplyReport? ApplyToLoadedBody()
        {
            ProtagonistBody body = ProtagonistBody.Current;
            CharacterActor actor = body != null ? body.Actor : null;
            if (actor == null || actor.IsPlaceholder) return null;
            string path = CharacterLoader.ModelPathOf(actor) ?? ModelPath();
            GameRoot root = FindAnyObjectByType<GameRoot>();
            PlayerApplyReport report = ApplyLook(actor.gameObject, path, SavedDraft(path, root != null ? root.State : null));
            body.ResetNaturalHeight();
            return report;
        }

        /// <summary>
        /// 記下一份造型（造型小檔）和年齡（存檔的狀態；下一次存檔時寫進去），套到已經載好的男主角身上。
        /// 年齡不合 R1（20 歲以下）、或她已經知道而且開關說不能改時，年齡不動（其他照樣記），原因在 why。
        /// </summary>
        public static bool Commit(PlayerLookDraft draft, string modelPath, GameState state, out string why)
        {
            why = null;
            if (draft == null) return false;
            string sha = LookService.Fingerprint(modelPath);
            string file = string.IsNullOrEmpty(modelPath) ? string.Empty : Path.GetFileName(modelPath);
            PlayerLookData data = Data;
            data.StoreColors(sha, file, draft.Colors);
            data.StoreShapes(sha, file, draft.Shapes);
            data.heightCm = draft.HeightCm > 0 ? draft.HeightCm : 0;
            bool ok = LookStore.Save(LookService.Book, out string saveWhy);
            if (!ok) why = saveWhy;
            if (state != null && draft.Age != state.Protagonist.Age && !TrySetAge(state, draft.Age, out string ageWhy))
            {
                why = why == null ? ageWhy : why + "；" + ageWhy;
                ok = false;
            }
            ApplyToLoadedBody();
            Changed?.Invoke();
            return ok;
        }

        // ================================================================ 年齡

        /// <summary>你現在的年齡（存檔的狀態；沒有遊戲時是預設的 30）。</summary>
        public static int AgeOf(GameState state) => state != null ? state.Protagonist.Age : ProtagonistSaveData.DefaultAge;

        /// <summary>她的年齡（她的角色定義檔；讀不到時是小傳的 24）。</summary>
        public static int HerAge(GameRoot root)
        {
            CharacterDefinition her = root != null ? root.HeroineDefinition : null;
            return her != null && her.age > 0 ? her.age : PlayerLookSpec.HerDefaultAge;
        }

        /// <summary>年齡現在能不能改：開關（預設可以改）打開、而且她已經知道你幾歲時不能改。</summary>
        public static bool AgeLocked(GameState state)
        {
#pragma warning disable CS0162 // 開關是常數：關著時後面的判斷永遠不會跑（打開時才會）
            if (!PlayerLookSpec.LockAgeAfterSheKnows || state == null) return false;
            return state.Relationships.HasFlag(CharacterIds.Heroine, PlayerLookSpec.AgeToldFlag);
#pragma warning restore CS0162
        }

        /// <summary>改年齡（存檔的狀態）。R1：20 歲以下擋住（回傳 false、不改）；上限不擋（只是畫面的刻度）。</summary>
        public static bool TrySetAge(GameState state, int age, out string why)
        {
            why = null;
            if (state == null)
            {
                why = "沒有遊戲的狀態";
                return false;
            }
            if (!PlayerLookSpec.IsAllowedAge(age))
            {
                why = $"年齡要 {PlayerLookSpec.MinAge} 歲以上（所有角色都是成年人）";
                return false;
            }
            if (AgeLocked(state) && age != state.Protagonist.Age)
            {
                why = PlayerLookText.AgeLocked;
                return false;
            }
            state.Protagonist.Restore(new ProtagonistSaveData { age = age });
            return true;
        }

        // ================================================================ 入口

        /// <summary>打開你的造型（暫停選單也呼叫這裡）。不能打開時回傳原因，可以打開時回傳 null。</summary>
        public static string OpenScreen()
        {
            EnsureInstance();
            GameRoot root = FindAnyObjectByType<GameRoot>();
            string why = LookGate.WhyBlocked(LookGate.Read(root, AllowDuringAutomatedTests));
            if (why != null) return why;
            LookScreen her = LookService.ScreenUi;
            if (her != null && (her.IsOpen || her.Previewing)) return PlayerLookText.HerScreenOpen;
            return ScreenUi.Open(root) ? null : "打不開（見 Console）";
        }

        /// <summary>下一幀再打開（暫停選單用：它關上的那一幀遊戲的輸入還擋著）。打不開時用畫面上的提示說原因。</summary>
        public static void OpenScreenNextFrame()
        {
            EnsureInstance();
            if (Instance != null) Instance.StartCoroutine(Instance.OpenNextFrame());
        }

        IEnumerator OpenNextFrame()
        {
            yield return null;
            string why = OpenScreen();
            if (why == null) yield break;
            GameRoot root = FindAnyObjectByType<GameRoot>();
            if (root != null) root.ShowHint(PlayerLookText.CantOpenNow + why);
        }

        /// <summary>暫停選單要不要列出「你的造型」（自動測試裡除非 <see cref="AllowDuringAutomatedTests"/>：見 MenuScreens 的說明）。</summary>
        public static bool ListedInPauseMenu => !Homebound.Runtime.Settings.GameSettings.TestMode || AllowDuringAutomatedTests;
    }
}
