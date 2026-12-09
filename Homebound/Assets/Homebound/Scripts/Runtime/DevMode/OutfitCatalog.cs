using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Homebound.Runtime.DevMode
{
    // =====================================================================================================
    // approved.json 的格式（第 1 版）。之後的服裝系統讀這個檔；欄位的意思都寫在這裡。
    // 檔案放在 StreamingAssets/Characters/Outfits/approved.json，和採用的模型（outfit_001.vrm …）同一個資料夾。
    // 用 Unity 的 JsonUtility 讀寫（建置版也能用）；文字是 UTF-8、沒有 BOM，排版縮排過，人也看得懂。
    //
    // {
    //   "format": "homebound-outfits",        固定的字串：確認是這個檔
    //   "version": 1,                         格式的版本；比 OutfitCatalog.CurrentVersion 新的檔只讀不寫
    //   "lastNumber": 3,                      用過的最大號碼（outfit_003）：取消採用之後號碼也不再用
    //   "outfits": [ OutfitEntry, ... ]       採用的順序
    // }
    // =====================================================================================================

    /// <summary>approved.json 整個檔。</summary>
    [Serializable]
    public sealed class OutfitCatalogData
    {
        public string format = "";
        /// <summary>格式的版本。0 代表檔裡沒有寫（當作第 1 版讀）。</summary>
        public int version;
        /// <summary>用過的最大號碼：取消採用之後號碼也不再用（之後存檔、紀錄裡的 id 不會對到別套衣服）。</summary>
        public int lastNumber;
        public List<OutfitEntry> outfits = new List<OutfitEntry>();
    }

    /// <summary>採用的一套服裝（一個 VRM 檔）。</summary>
    [Serializable]
    public sealed class OutfitEntry
    {
        /// <summary>代號：outfit_001、outfit_002…（不重複；取消採用之後號碼不再用）。</summary>
        public string id = "";
        /// <summary>複製過來的檔名（和 approved.json 同一個資料夾）：id + ".vrm"。</summary>
        public string file = "";
        /// <summary>使用者取的短名稱（例如「米色風衣」，最多 <see cref="DevModeSpec.MaxOutfitNameLength"/> 個字）。</summary>
        public string displayName = "";
        /// <summary>原本的檔名（只有檔名，不記完整路徑：使用者的資料夾不留在專案裡）。</summary>
        public string originalFileName = "";
        /// <summary>檔案的 SHA-256（小寫十六進位）。同一個檔採用第二次時用它認出來。</summary>
        public string sha256 = "";
        /// <summary>檔案大小（位元組）。</summary>
        public long sizeBytes;
        /// <summary>採用的時間（UTC，ISO 8601，例如 2026-12-10T08:30:00Z）。</summary>
        public string adoptedAtUtc = "";
        /// <summary>最後一次改名稱或勾選的時間（UTC）；沒改過是空字串。</summary>
        public string updatedAtUtc = "";
        /// <summary>使用者自己勾的檢查表（不是程式判斷）。</summary>
        public OutfitChecklist checklist = new OutfitChecklist();
        /// <summary>授權的摘要（採用時讀的；只是紀錄，能不能用由使用者判斷）。</summary>
        public OutfitLicenseSummary license = new OutfitLicenseSummary();
        /// <summary>模型的基本數字（採用時量的）。</summary>
        public OutfitModelSummary model = new OutfitModelSummary();
    }

    /// <summary>使用者自己勾的檢查表。三個確認都要勾、用途至少選一個才能採用。</summary>
    [Serializable]
    public sealed class OutfitChecklist
    {
        /// <summary>用途的代號（uses 裡的字串）。</summary>
        public const string UseWork = "work";
        public const string UseCasual = "casual";
        public const string UseDate = "date";
        public const string UseHome = "home";
        public const string UseOther = "other";
        public static readonly string[] AllUses = { UseWork, UseCasual, UseDate, UseHome, UseOther };

        /// <summary>「外觀是成年人」</summary>
        public bool looksAdult;
        /// <summary>「不是學生制服」</summary>
        public bool notSchoolUniform;
        /// <summary>「沒有裸露」</summary>
        public bool noNudity;
        /// <summary>這一款想用在哪裡：work（上班）、casual（休閒）、date（約會）、home（居家）、other（其他）。</summary>
        public List<string> uses = new List<string>();
        /// <summary>選了「其他」時的說明（可以空白）。</summary>
        public string otherNote = "";

        public bool Has(string use) => uses != null && uses.Contains(use);

        public void Set(string use, bool on)
        {
            if (uses == null) uses = new List<string>();
            uses.Remove(use);
            if (on) uses.Add(use);
            // 固定的順序，存出來的檔才穩定
            uses.Sort((a, b) => Array.IndexOf(AllUses, a).CompareTo(Array.IndexOf(AllUses, b)));
        }

        /// <summary>還沒勾完時回傳原因；可以採用時回傳 null。</summary>
        public string WhyIncomplete()
        {
            if (!looksAdult) return "請確認「外觀是成年人」";
            if (!notSchoolUniform) return "請確認「不是學生制服」";
            if (!noNudity) return "請確認「沒有裸露」";
            if (uses == null || uses.Count == 0) return "請選這一款想用在哪裡（上班／休閒／約會／居家／其他）";
            return null;
        }

        public static string UseName(string use)
        {
            switch (use)
            {
                case UseWork: return "上班";
                case UseCasual: return "休閒";
                case UseDate: return "約會";
                case UseHome: return "居家";
                default: return "其他";
            }
        }

        public OutfitChecklist Clone()
        {
            return new OutfitChecklist
            {
                looksAdult = looksAdult,
                notSchoolUniform = notSchoolUniform,
                noNudity = noNudity,
                uses = uses != null ? new List<string>(uses) : new List<string>(),
                otherNote = otherNote ?? "",
            };
        }
    }

    /// <summary>授權的摘要（<see cref="ModelLicenseDetails.ToSummary"/>）。</summary>
    [Serializable]
    public sealed class OutfitLicenseSummary
    {
        /// <summary>「VRM 1.0」、「VRM 0.x」或「讀不到」。</summary>
        public string format = "";
        public string title = "";
        public string version = "";
        public string authors = "";
        public string licenseUrl = "";
        public string otherLicenseUrl = "";
        /// <summary>性表現：Allowed、NotAllowed、Unknown（和 Homebound.Core.LicensePermission 同名）。</summary>
        public string sexualUsage = "";
        /// <summary>每一項（名稱、值、和遊戲用途比起來的等級：Info、Ok、Caution、Conflict）。</summary>
        public List<OutfitLicenseItem> items = new List<OutfitLicenseItem>();
        /// <summary>要注意、有衝突的項目的白話說明。</summary>
        public List<string> cautions = new List<string>();
    }

    [Serializable]
    public sealed class OutfitLicenseItem
    {
        public string item = "";
        public string value = "";
        public string level = "";
    }

    /// <summary>模型的基本數字（<see cref="ModelStats.ToSummary"/>）。</summary>
    [Serializable]
    public sealed class OutfitModelSummary
    {
        public bool humanoid;
        /// <summary>缺的必要骨頭（Unity 人形的 15 根；缺了動畫不能用）。</summary>
        public List<string> missingRequiredBones = new List<string>();
        /// <summary>缺的建議骨頭（遊戲有用到：眼睛、脖子、胸、腳趾…）。</summary>
        public List<string> missingRecommendedBones = new List<string>();
        /// <summary>放鬆站姿的身高（公尺，含頭髮和鞋子）。</summary>
        public float heightMeters;
        public int meshCount;
        public int materialCount;
        public int opaqueMaterials;
        public int cutoutMaterials;
        public int transparentMaterials;
        /// <summary>不是 MToon10 的材質（虛化時只能「完全看不到」）。</summary>
        public int otherShaderMaterials;
        public long triangles;
        public int textureCount;
        /// <summary>貼圖大約佔多少顯示記憶體（MB，含 mipmap）。</summary>
        public float textureMegabytes;
        /// <summary>有的表情（VRM 的 preset 名稱，例如 happy、blink）。</summary>
        public List<string> expressions = new List<string>();
        public int customExpressions;
        public int springChains;
        public int springJoints;
        /// <summary>
        /// 名稱含 Bottoms 或 Skirt 的下身衣物材質（遊戲的裙襬封口照這個規則找裙子；VRoid 的褲子也叫 Bottoms）；沒有時是空字串。
        /// </summary>
        public string skirtMaterial = "";
    }

    /// <summary>
    /// 採用清單（approved.json）的讀寫和採用、取消採用（獨立的小類別，沒有畫面；之後的服裝系統也用它讀）。
    /// <list type="bullet">
    /// <item>讀：檔案不存在時是空的清單；JSON 壞掉、不是這個格式時不會當掉，<see cref="Problem"/> 有說明，而且<b>不會覆寫</b>它（只讀）；
    /// 比 <see cref="CurrentVersion"/> 新的檔照樣讀得到看得懂的欄位，但只讀不寫（不會弄丟新欄位）。</item>
    /// <item>採用：檔案<b>複製</b>（不是搬移）成 outfit_###.vrm，複製完再算一次 SHA-256 確認一樣；同一個檔（雜湊一樣）不會變兩筆。
    /// 存檔先寫暫存檔再換掉，寫到一半當掉也不會留下壞掉的 approved.json。</item>
    /// <item>取消採用：從清單拿掉、刪掉複製過來的檔（原本的檔不動）。</item>
    /// <item>資料夾可以指定（測試用暫存的資料夾，不碰真正的 Outfits/）。</item>
    /// </list>
    /// <para><b>給之後的服裝系統（2026-12-10 的建議）</b></para>
    /// <list type="number">
    /// <item>開機時用 <c>OutfitCatalog.Load(OutfitCatalog.DefaultFolder)</c> 讀清單（只有 JSON，很快）；模型要用到時才載入（一套的貼圖約 50–70 MB）。
    /// 檔案不在這台電腦（.vrm 不進 git）、或讀不起來的，跳過、用定義檔原本的模型。</item>
    /// <item>存檔裡記 <see cref="OutfitEntry.id"/>（outfit_003），不要記檔名：號碼不會重用（<see cref="OutfitCatalogData.lastNumber"/>）。</item>
    /// <item>挑哪一套：只用三個確認都勾了的；照 <see cref="OutfitChecklist.uses"/> 分場合（上班＝通勤的日子、約會＝約會事件、居家＝公寓），
    /// 隨機性用遊戲的種子加上日期（GameState 的 seed、第幾天），同一天重玩會是同一套。</item>
    /// <item>換裝走和 <see cref="HeroineTryOn"/> 一樣的路（站起來讓出座位 → 刪掉 → CharacterLoader.SpawnAsync → RefreshHeroine → 坐回原本的座位），
    /// 虛化、裙襬封口、視線、表情才會照樣掛上。正式的入口建議在 CharacterLoader 加一個「這次用這套」的參數，取代開發者模式的覆寫。</item>
    /// <item>內容規則：裙裝要像乘客目錄一樣記「通過 R16 低角度檢查的那一個檔的 SHA-256」（之後加欄位、升到第 2 版），沒通過的裙裝不上場；
    /// 遊戲的裙襬封口照材質名稱（Bottoms、Skirt）找裙子，找不到的裙裝要先處理。
    /// <see cref="OutfitLicenseSummary.sexualUsage"/> 不是 Allowed 的，成人內容層（Private 地點）不用它。</item>
    /// <item>加欄位時把 <see cref="CurrentVersion"/> 加一；讀到舊版在記憶體裡補預設值（和遊戲設定 GameSettings 的做法一樣）。</item>
    /// </list>
    /// </summary>
    public sealed class OutfitCatalog
    {
        public const string FormatName = "homebound-outfits";
        /// <summary>現在的格式版本。第 1 版：2026-12-10 第一版。</summary>
        public const int CurrentVersion = 1;

        public enum AdoptStatus
        {
            Adopted,
            AlreadyAdopted,
            Refused,
        }

        public struct AdoptResult
        {
            public AdoptStatus Status;
            public OutfitEntry Entry;
            public string Message;
        }

        public string Folder { get; }
        public string FilePath => Path.Combine(Folder, DevModeSpec.CatalogFileName);
        public OutfitCatalogData Data { get; private set; } = NewData();
        public IReadOnlyList<OutfitEntry> Entries => Data.outfits;
        /// <summary>只讀（檔案壞掉、或是比較新的版本）：採用、改名、取消採用都不做。</summary>
        public bool ReadOnly { get; private set; }
        /// <summary>讀檔遇到的問題（沒有是空字串）。</summary>
        public string Problem { get; private set; } = string.Empty;

        /// <summary>真正的採用資料夾：StreamingAssets/Characters/Outfits。</summary>
        public static string DefaultFolder => Path.Combine(Application.streamingAssetsPath, DevModeSpec.OutfitsFolderRelative);

        OutfitCatalog(string folder)
        {
            Folder = Path.GetFullPath(folder);
        }

        static OutfitCatalogData NewData() => new OutfitCatalogData { format = FormatName, version = CurrentVersion };

        /// <summary>讀這個資料夾的 approved.json（不存在時是空的清單）。不會丟例外。</summary>
        public static OutfitCatalog Load(string folder)
        {
            var catalog = new OutfitCatalog(folder);
            catalog.Reload();
            return catalog;
        }

        /// <summary>重新讀一次檔案。</summary>
        public void Reload()
        {
            ReadOnly = false;
            Problem = string.Empty;
            Data = NewData();
            string path = FilePath;
            string text;
            try
            {
                if (!File.Exists(path)) return;
                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                MarkReadOnly($"{DevModeSpec.CatalogFileName} 讀不到（{VrmFileProbe.ShortReason(e)}）：先不寫它");
                return;
            }
            if (string.IsNullOrWhiteSpace(text)) return;
            OutfitCatalogData data;
            try
            {
                data = JsonUtility.FromJson<OutfitCatalogData>(text);
            }
            catch (ArgumentException)
            {
                MarkReadOnly($"{DevModeSpec.CatalogFileName} 讀不懂（JSON 格式壞掉）：工具不會覆寫它；修好或改名之後再按「重新讀」");
                return;
            }
            if (data == null || (data.format != FormatName && !(string.IsNullOrEmpty(data.format) && data.outfits != null && data.outfits.Count > 0)))
            {
                MarkReadOnly($"{DevModeSpec.CatalogFileName} 不是採用清單的格式：工具不會覆寫它");
                return;
            }
            if (data.outfits == null) data.outfits = new List<OutfitEntry>();
            data.outfits.RemoveAll(e => e == null);
            foreach (OutfitEntry e in data.outfits)
            {
                if (e.checklist == null) e.checklist = new OutfitChecklist();
                if (e.checklist.uses == null) e.checklist.uses = new List<string>();
                if (e.license == null) e.license = new OutfitLicenseSummary();
                if (e.model == null) e.model = new OutfitModelSummary();
            }
            if (data.version <= 0) data.version = CurrentVersion;
            if (string.IsNullOrEmpty(data.format)) data.format = FormatName;
            Data = data;
            if (data.version > CurrentVersion)
                MarkReadOnly($"{DevModeSpec.CatalogFileName} 是比較新的版本（第 {data.version} 版，這個工具看得懂第 {CurrentVersion} 版）：只讀、不寫");
        }

        void MarkReadOnly(string problem)
        {
            ReadOnly = true;
            Problem = problem;
        }

        public OutfitEntry FindById(string id)
        {
            foreach (OutfitEntry e in Data.outfits)
                if (string.Equals(e.id, id, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        public OutfitEntry FindBySha256(string sha256)
        {
            if (string.IsNullOrEmpty(sha256)) return null;
            foreach (OutfitEntry e in Data.outfits)
                if (string.Equals(e.sha256, sha256, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        /// <summary>這一筆的模型檔的完整路徑。</summary>
        public string FullPathOf(OutfitEntry entry) => Path.Combine(Folder, entry.file);

        /// <summary>下一個代號：比用過的號碼（<see cref="OutfitCatalogData.lastNumber"/>）、清單裡、資料夾裡的都大（取消採用的號碼不再用，免得之後的紀錄對錯檔）。</summary>
        public string NextId()
        {
            int max = Math.Max(0, Data.lastNumber);
            foreach (OutfitEntry e in Data.outfits) max = Math.Max(max, NumberOf(e.id));
            try
            {
                if (Directory.Exists(Folder))
                    foreach (string f in Directory.GetFiles(Folder, DevModeSpec.OutfitFilePrefix + "*"))
                        max = Math.Max(max, NumberOf(Path.GetFileNameWithoutExtension(f)));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }
            return DevModeSpec.OutfitFilePrefix + (max + 1).ToString("000", CultureInfo.InvariantCulture);
        }

        static int NumberOf(string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith(DevModeSpec.OutfitFilePrefix, StringComparison.OrdinalIgnoreCase)) return 0;
            string digits = id.Substring(DevModeSpec.OutfitFilePrefix.Length);
            int dot = digits.IndexOf('.');
            if (dot >= 0) digits = digits.Substring(0, dot);
            return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
        }

        /// <summary>名稱整理過（去掉前後空白、控制字元）；不能用時回傳 null，原因在 why。</summary>
        public static string CleanName(string name, out string why)
        {
            var sb = new StringBuilder();
            foreach (char c in (name ?? string.Empty).Trim())
                if (!char.IsControl(c)) sb.Append(c);
            string clean = sb.ToString().Trim();
            why = null;
            if (clean.Length == 0) why = "請取一個短的名稱（例如「米色風衣」）";
            else if (new StringInfo(clean).LengthInTextElements > DevModeSpec.MaxOutfitNameLength) why = $"名稱最多 {DevModeSpec.MaxOutfitNameLength} 個字";
            return why == null ? clean : null;
        }

        /// <summary>
        /// 採用 sourcePath：複製成 outfit_###.vrm、在清單加一筆、存檔。同一個檔（SHA-256 一樣）已經採用過時不加，回傳 AlreadyAdopted 和那一筆
        /// （呼叫的人可以改用 <see cref="Update"/> 改名稱和勾選）。sha256 可以先算好傳進來（null 時這裡算）。
        /// </summary>
        public AdoptResult Adopt(string sourcePath, string displayName, OutfitChecklist checklist,
            OutfitLicenseSummary license, OutfitModelSummary model, DateTime nowUtc, string sha256 = null)
        {
            if (ReadOnly) return Refuse(Problem);
            string name = CleanName(displayName, out string why);
            if (name == null) return Refuse(why);
            if (checklist == null) return Refuse("請填檢查表");
            why = checklist.WhyIncomplete();
            if (why != null) return Refuse(why);
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) return Refuse("找不到要採用的檔");

            long size;
            try
            {
                size = new FileInfo(sourcePath).Length;
                if (sha256 == null) sha256 = Sha256Of(sourcePath);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return Refuse("讀不到要採用的檔：" + VrmFileProbe.ShortReason(e));
            }
            OutfitEntry existing = FindBySha256(sha256);
            if (existing != null)
                return new AdoptResult
                {
                    Status = AdoptStatus.AlreadyAdopted,
                    Entry = existing,
                    Message = $"這個檔已經採用過了（{existing.id}「{existing.displayName}」）：可以改名稱和勾選",
                };

            string id = NextId();
            string file = id + ".vrm";
            string destination = Path.Combine(Folder, file);
            string partial = destination + ".part";
            try
            {
                Directory.CreateDirectory(Folder);
                File.Copy(sourcePath, partial, true);
                string copied = Sha256Of(partial);
                if (!string.Equals(copied, sha256, StringComparison.OrdinalIgnoreCase))
                {
                    TryDelete(partial);
                    return Refuse("複製出來的檔和原本的不一樣（SHA-256 不同），沒有採用；請再試一次");
                }
                if (File.Exists(destination)) TryDelete(destination);
                File.Move(partial, destination);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                TryDelete(partial);
                return Refuse("複製不了：" + VrmFileProbe.ShortReason(e));
            }

            var entry = new OutfitEntry
            {
                id = id,
                file = file,
                displayName = name,
                originalFileName = Path.GetFileName(sourcePath),
                sha256 = sha256.ToLowerInvariant(),
                sizeBytes = size,
                adoptedAtUtc = FormatTime(nowUtc),
                checklist = checklist.Clone(),
                license = license ?? new OutfitLicenseSummary(),
                model = model ?? new OutfitModelSummary(),
            };
            int lastBefore = Data.lastNumber;
            Data.lastNumber = Math.Max(Data.lastNumber, NumberOf(id));
            Data.outfits.Add(entry);
            if (!Save(out why))
            {
                Data.outfits.Remove(entry);
                Data.lastNumber = lastBefore;
                TryDelete(destination);
                return Refuse(why);
            }
            return new AdoptResult { Status = AdoptStatus.Adopted, Entry = entry, Message = $"採用了：{id}「{name}」" };
        }

        /// <summary>改一筆的名稱和勾選（同一個檔第二次採用時）。</summary>
        public bool Update(string id, string displayName, OutfitChecklist checklist, DateTime nowUtc, out string why)
        {
            why = ReadOnly ? Problem : null;
            if (why != null) return false;
            OutfitEntry entry = FindById(id);
            if (entry == null)
            {
                why = "清單裡沒有這一筆";
                return false;
            }
            string name = CleanName(displayName, out why);
            if (name == null) return false;
            why = checklist != null ? checklist.WhyIncomplete() : "請填檢查表";
            if (why != null) return false;
            string oldName = entry.displayName;
            OutfitChecklist oldChecklist = entry.checklist;
            string oldUpdated = entry.updatedAtUtc;
            entry.displayName = name;
            entry.checklist = checklist.Clone();
            entry.updatedAtUtc = FormatTime(nowUtc);
            if (Save(out why)) return true;
            entry.displayName = oldName;
            entry.checklist = oldChecklist;
            entry.updatedAtUtc = oldUpdated;
            return false;
        }

        /// <summary>取消採用：從清單拿掉、存檔，再刪掉複製過來的檔（原本的檔不動）。</summary>
        public bool Unadopt(string id, out string why)
        {
            why = ReadOnly ? Problem : null;
            if (why != null) return false;
            OutfitEntry entry = FindById(id);
            if (entry == null)
            {
                why = "清單裡沒有這一筆";
                return false;
            }
            int index = Data.outfits.IndexOf(entry);
            Data.outfits.RemoveAt(index);
            if (!Save(out why))
            {
                Data.outfits.Insert(index, entry);
                return false;
            }
            string path = FullPathOf(entry);
            if (!TryDelete(path)) why = $"清單已經拿掉了，但檔案刪不掉（{entry.file}）：請自己刪";
            // Editor 會替 StreamingAssets 裡的檔產生 .meta：一起刪
            TryDelete(path + ".meta");
            return true;
        }

        /// <summary>存檔（先寫暫存檔再換掉）。只讀時不存。</summary>
        public bool Save(out string why)
        {
            why = null;
            if (ReadOnly)
            {
                why = Problem;
                return false;
            }
            string path = FilePath;
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Folder);
                Data.format = FormatName;
                Data.version = CurrentVersion;
                File.WriteAllText(temp, JsonUtility.ToJson(Data, true), new UTF8Encoding(false));
                if (!File.Exists(path)) File.Move(temp, path);
                else
                {
                    try
                    {
                        File.Replace(temp, path, null);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        // 不支援換檔的檔案系統：先刪再搬
                        File.Delete(path);
                        File.Move(temp, path);
                    }
                }
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                TryDelete(temp);
                why = $"存不了 {DevModeSpec.CatalogFileName}：{VrmFileProbe.ShortReason(e)}";
                return false;
            }
        }

        /// <summary>
        /// 檔案的 SHA-256（小寫十六進位）。讀不到時丟 IOException。
        /// 讀的時候允許別人刪除、寫入（展示台在背景算雜湊時，使用者按「取消採用」照樣刪得掉）。
        /// </summary>
        public static string Sha256Of(string path)
        {
            using (var sha = SHA256.Create())
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            {
                byte[] hash = sha.ComputeHash(stream);
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }

        public static string FormatTime(DateTime utc)
        {
            return utc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        }

        static AdoptResult Refuse(string why) => new AdoptResult { Status = AdoptStatus.Refused, Message = why };

        static bool TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
