using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Photo
{
    /// <summary>一張照片的紀錄（<see cref="PhotoStore"/> 的索引檔裡的一筆）。</summary>
    [Serializable]
    public sealed class PhotoEntry
    {
        /// <summary>這張照片歸在哪一筆回憶底下（例如 photo_d12_park）。</summary>
        public string memoryId = string.Empty;
        /// <summary>照片檔名（在照片資料夾裡）。</summary>
        public string file = string.Empty;
        /// <summary>縮圖的檔名（在照片資料夾的 thumbs 底下）。</summary>
        public string thumb = string.Empty;
        public int seq;
        /// <summary>遊戲裡的第幾天（從 0 算；畫面上寫第 day + 1 天）。</summary>
        public int day;
        public string venue = string.Empty;
        public string pose = string.Empty;
        public string expression = string.Empty;
        /// <summary>按快門時她說的那一句（沒有就是空字串）。</summary>
        public string line = string.Empty;
        public string takenUtc = string.Empty;
        /// <summary>合照（兩個人都入鏡；第八批 collect2）。</summary>
        public bool duo;
        /// <summary>合照的種類：selfie、booth、helper（不是合照是空字串）。</summary>
        public string kind = string.Empty;
        /// <summary>寫在哪個照片資料夾（不存進索引檔；背景寫的途中存檔的路徑換掉時用來分辨）。</summary>
        [NonSerialized] public string folder;
    }

    [Serializable]
    sealed class PhotoIndex
    {
        public int version = 1;
        public List<PhotoEntry> photos = new List<PhotoEntry>();
    }

    /// <summary>
    /// 照片放哪裡（第八批 W3-C）：存檔旁邊的 <c>Photos/</c> 資料夾——跟著 <see cref="SaveSlot.FilePath"/> 走，
    /// 測試把存檔的路徑換到暫存的地方時，照片也跟著到那裡（<b>絕對不寫進使用者真正的存檔資料夾</b>，WAVE8.md 最後一節）。
    /// <list type="bullet">
    /// <item>檔名含第幾天、去處、序號：<c>photo_d12_park_03.png</c>（d 後面是遊戲內部的天數，第 1 天是 d0；和回憶的 id 一樣）。
    /// 縮圖在 <c>Photos/thumbs/</c> 底下同名。</item>
    /// <item>索引檔 <c>Photos/photos.json</c> 記每一張的回憶、姿勢、表情、她說的那一句。索引檔不見了、壞了也沒關係：照檔名重新找回來。</item>
    /// <item>照片要對得上存檔：相簿只列「這份存檔裡有的照片回憶」底下的照片；開新遊戲之後第一次留下同一個 id 的回憶時，
    /// 先把那個 id 舊的照片（另一份存檔留下的）收到 <c>Photos\old\</c>（<see cref="ResetMemory"/>；不刪），別的存檔的照片不會跑進來。</item>
    /// <item>照片檔不見了（被你刪掉）：相簿顯示「照片不見了」的灰格子，不會出錯。</item>
    /// <item>保險：自動測試（遊戲設定在測試模式）沒有把存檔的路徑換掉時，一張都不寫（<see cref="WritesAllowed"/>）。</item>
    /// </list>
    /// 這裡的讀寫都在主執行緒（索引檔很小）；照片本身在背景寫（<see cref="PhotoCapture"/>）。
    /// </summary>
    public static class PhotoStore
    {
        public const string FolderName = "Photos";
        public const string ThumbFolderName = "thumbs";
        public const string IndexFileName = "photos.json";
        public const string MemoryPrefix = "photo_";
        /// <summary>合照那一組的開頭（duo_d第幾天_去處；不是回憶，紀錄在 SaveData.collection.duo）。</summary>
        public const string DuoPrefix = "duo_";

        static readonly Regex FileNamePattern = new Regex(@"^((photo|duo)_d(\d+)_([a-z0-9_]+?))_(\d{2,3})\.png$");

        static string s_loadedFolder;
        static PhotoIndex s_index;
        /// <summary>正在背景寫的照片（還沒寫完，但已經算在這次約會的張數裡）。</summary>
        static readonly List<PhotoEntry> s_pending = new List<PhotoEntry>();

        /// <summary>照片和索引改了（相簿重畫、縮圖的快取清掉）。</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_loadedFolder = null;
            s_index = null;
            s_pending.Clear();
            Changed = null;
        }

        /// <summary>照片資料夾：存檔所在的資料夾底下的 Photos。</summary>
        public static string Folder
        {
            get
            {
                string save = SaveSlot.FilePath;
                string folder = Path.GetDirectoryName(save);
                return Path.Combine(string.IsNullOrEmpty(folder) ? Application.persistentDataPath : folder, FolderName);
            }
        }

        public static string ThumbFolder => Path.Combine(Folder, ThumbFolderName);

        /// <summary>
        /// 現在能不能寫照片。自動測試（<see cref="GameSettings.TestMode"/>）沒有換掉存檔的路徑時不能（照片會寫進使用者真正的存檔資料夾）。
        /// </summary>
        public static bool WritesAllowed(out string why)
        {
            why = null;
            if (GameSettings.TestMode && string.IsNullOrEmpty(SaveSlot.PathOverride))
                why = "自動測試沒有把存檔的路徑（SaveSlot.PathOverride）換掉：照片不寫，免得寫進真正的存檔資料夾";
            return why == null;
        }

        /// <summary>一次約會的照片那一筆回憶的 id（photo_d第幾天_去處）。</summary>
        public static string MemoryIdFor(int day, string venue) => $"{MemoryPrefix}d{day}_{(string.IsNullOrEmpty(venue) ? "somewhere" : venue)}";

        public static string FileNameFor(string memoryId, int seq) => $"{memoryId}_{seq:00}.png";

        /// <summary>一次約會的合照那一組的 id（duo_d第幾天_去處）：檔名 duo_d12_park_01.png。</summary>
        public static string DuoGroupFor(int day, string venue) => $"{DuoPrefix}d{day}_{(string.IsNullOrEmpty(venue) ? "somewhere" : venue)}";

        public static string FullPath(string fileName) => Path.Combine(Folder, fileName ?? string.Empty);
        public static string ThumbPath(string thumbName) => Path.Combine(ThumbFolder, thumbName ?? string.Empty);

        public static bool PhotoExists(PhotoEntry entry) => entry != null && !string.IsNullOrEmpty(entry.file) && File.Exists(FullPath(entry.file));

        // ---- 索引 ----

        static PhotoIndex Index
        {
            get
            {
                string folder = Folder;
                if (s_index == null || s_loadedFolder != folder)
                {
                    s_loadedFolder = folder;
                    s_index = Load(folder);
                    s_pending.Clear();
                }
                return s_index;
            }
        }

        static PhotoIndex Load(string folder)
        {
            var index = new PhotoIndex();
            string path = Path.Combine(folder, IndexFileName);
            try
            {
                if (File.Exists(path))
                {
                    PhotoIndex loaded = JsonUtility.FromJson<PhotoIndex>(File.ReadAllText(path));
                    if (loaded != null && loaded.photos != null) index = loaded;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[拍照] 照片的索引檔讀不懂，照檔名重新找：{e.Message}");
                index = new PhotoIndex();
            }
            index.photos.RemoveAll(p => p == null || string.IsNullOrEmpty(p.memoryId) || string.IsNullOrEmpty(p.file));
            // 索引檔裡沒有、但資料夾裡有的照片（例如寫到一半關掉遊戲、索引檔被刪掉）：照檔名找回來
            try
            {
                if (Directory.Exists(folder))
                {
                    var known = new HashSet<string>();
                    foreach (PhotoEntry p in index.photos) known.Add(p.file);
                    var files = new List<string>(Directory.GetFiles(folder, "photo_*.png"));
                    files.AddRange(Directory.GetFiles(folder, DuoPrefix + "*.png"));
                    foreach (string file in files)
                    {
                        string name = Path.GetFileName(file);
                        if (known.Contains(name)) continue;
                        Match m = FileNamePattern.Match(name);
                        if (!m.Success) continue;
                        index.photos.Add(new PhotoEntry
                        {
                            memoryId = m.Groups[1].Value,
                            file = name,
                            thumb = name,
                            seq = int.Parse(m.Groups[5].Value),
                            day = int.Parse(m.Groups[3].Value),
                            venue = m.Groups[4].Value,
                            duo = m.Groups[2].Value == "duo",
                        });
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[拍照] 找照片資料夾裡的檔案時出錯：{e.Message}");
            }
            index.photos.Sort((a, b) => a.memoryId == b.memoryId ? a.seq.CompareTo(b.seq) : string.CompareOrdinal(a.memoryId, b.memoryId));
            return index;
        }

        static void SaveIndex()
        {
            if (!WritesAllowed(out _)) return;
            try
            {
                string folder = Folder;
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, IndexFileName);
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(Index, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[拍照] 照片的索引檔寫不進去：{e.Message}");
            }
        }

        /// <summary>重新讀一次資料夾（存檔的路徑換了、或想確定和硬碟一致時）。</summary>
        public static void Reload()
        {
            s_index = null;
            s_loadedFolder = null;
            Changed?.Invoke();
        }

        // ---- 查 ----

        /// <summary>這一筆回憶底下的照片（照序號；包含檔案不見了的那幾張，相簿顯示成灰格子）。</summary>
        public static List<PhotoEntry> EntriesFor(string memoryId)
        {
            var list = new List<PhotoEntry>();
            if (string.IsNullOrEmpty(memoryId)) return list;
            foreach (PhotoEntry p in Index.photos)
                if (p.memoryId == memoryId) list.Add(p);
            return list;
        }

        /// <summary>這一筆回憶底下有幾張（含正在背景寫的）。</summary>
        public static int CountFor(string memoryId)
        {
            int count = EntriesFor(memoryId).Count;
            foreach (PhotoEntry p in s_pending)
                if (p.memoryId == memoryId) count++;
            return count;
        }

        static int NextSeq(string memoryId)
        {
            int max = 0;
            foreach (PhotoEntry p in Index.photos)
                if (p.memoryId == memoryId) max = Mathf.Max(max, p.seq);
            foreach (PhotoEntry p in s_pending)
                if (p.memoryId == memoryId) max = Mathf.Max(max, p.seq);
            return max + 1;
        }

        // ---- 寫 ----

        /// <summary>舊照片搬去的資料夾（在 Photos 底下；每次搬一個以時間命名的子資料夾）。</summary>
        public const string OldFolderName = "old";

        /// <summary>
        /// 這一筆回憶是這份存檔第一次留下：資料夾裡同一個 id 的舊照片（另一份存檔、或沒存檔就關掉的那一次留下的）先收走，
        /// 免得別的存檔的照片跑進來。<b>不刪</b>：搬到 <c>Photos\old\時間\</c>（刪掉救不回來，開新遊戲又是常做的事；
        /// 要不要真的刪等使用者決定。2026-12-10）。縮圖可以重做，直接刪。
        /// </summary>
        public static void ResetMemory(string memoryId)
        {
            if (string.IsNullOrEmpty(memoryId) || !WritesAllowed(out _)) return;
            List<PhotoEntry> old = EntriesFor(memoryId);
            if (old.Count == 0) return;
            MoveAside(old);
            Index.photos.RemoveAll(p => p.memoryId == memoryId);
            SaveIndex();
            Changed?.Invoke();
        }

        /// <summary>預留一張照片的檔名（序號照這筆回憶往下排），之後由 <see cref="Complete"/> 收進索引。</summary>
        public static PhotoEntry Reserve(string memoryId, int day, string venue, string pose, string expression, string line)
        {
            int seq = NextSeq(memoryId);
            string file = FileNameFor(memoryId, seq);
            var entry = new PhotoEntry
            {
                memoryId = memoryId,
                file = file,
                thumb = file,
                seq = seq,
                day = day,
                venue = venue ?? string.Empty,
                pose = pose ?? string.Empty,
                expression = expression ?? string.Empty,
                line = line ?? string.Empty,
                takenUtc = DateTime.UtcNow.ToString("o"),
            };
            entry.folder = Folder;
            _ = Index; // 先確定索引是這個資料夾的（存檔的路徑換了就重讀）
            s_pending.Add(entry);
            return entry;
        }

        /// <summary>背景寫完了（主執行緒呼叫）：寫成功就收進索引。</summary>
        public static void Complete(PhotoEntry entry, bool written)
        {
            if (entry == null) return;
            s_pending.Remove(entry);
            // 寫的途中存檔的路徑換掉了（例如測試換下一個）：這張屬於原本的資料夾，不收進現在的索引
            if (written && WritesAllowed(out _) && entry.folder == Folder)
            {
                Index.photos.RemoveAll(p => p.file == entry.file);
                Index.photos.Add(entry);
                Index.photos.Sort((a, b) => a.memoryId == b.memoryId ? a.seq.CompareTo(b.seq) : string.CompareOrdinal(a.memoryId, b.memoryId));
                SaveIndex();
            }
            Changed?.Invoke();
        }

        /// <summary>刪掉一張照片（相簿裡按兩次 Delete）。檔案已經不見了也算刪掉。</summary>
        public static bool Delete(PhotoEntry entry)
        {
            if (entry == null || !WritesAllowed(out _)) return false;
            DeleteFiles(entry);
            bool removed = Index.photos.RemoveAll(p => p.file == entry.file) > 0;
            SaveIndex();
            Changed?.Invoke();
            return removed;
        }

        /// <summary>把照片搬到 Photos\old\時間\（同名的加一段亂碼）；縮圖刪掉。搬不動的留在原地（下一張照片會照序號往下排，不會蓋掉）。</summary>
        static void MoveAside(List<PhotoEntry> entries)
        {
            string target = Path.Combine(Folder, OldFolderName, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            foreach (PhotoEntry entry in entries)
            {
                try
                {
                    string photo = FullPath(entry.file);
                    if (File.Exists(photo))
                    {
                        Directory.CreateDirectory(target);
                        string to = Path.Combine(target, entry.file);
                        if (File.Exists(to))
                            to = Path.Combine(target, Path.GetFileNameWithoutExtension(entry.file) + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + Path.GetExtension(entry.file));
                        File.Move(photo, to);
                    }
                    string thumb = ThumbPath(entry.thumb);
                    if (!string.IsNullOrEmpty(entry.thumb) && File.Exists(thumb)) File.Delete(thumb);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[拍照] 搬不動舊照片 {entry.file}：{e.Message}");
                }
            }
        }

        static void DeleteFiles(PhotoEntry entry)
        {
            try
            {
                string photo = FullPath(entry.file);
                if (File.Exists(photo)) File.Delete(photo);
                string thumb = ThumbPath(entry.thumb);
                if (!string.IsNullOrEmpty(entry.thumb) && File.Exists(thumb)) File.Delete(thumb);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[拍照] 刪不掉照片 {entry.file}：{e.Message}");
            }
        }
    }
}
