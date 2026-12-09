using System;
using System.Collections.Generic;
using System.IO;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 開發者模式的檔案瀏覽器（資料的部分，沒有畫面；畫面在 <see cref="DevModelViewer"/>）：
    /// 目前的資料夾、裡面的子資料夾和 <c>.vrm</c> 檔（檔名、大小、修改日期），照名稱或日期排、打字篩選、上一層、
    /// 貼上一個資料夾或 <c>.vrm</c> 檔的完整路徑。磁碟機的根目錄再按「上一層」會列出所有磁碟機。
    /// 讀不到的資料夾（權限不足、不存在）只留一句說明、停在原本的資料夾，不會丟例外。
    /// 中文、日文的資料夾和檔名照原樣（.NET 的字串是 Unicode；畫面用有中日文字的字型，見 <see cref="DevModeStyles"/>）。
    /// </summary>
    public sealed class VrmFileBrowser
    {
        public enum SortMode
        {
            Name,
            Date,
        }

        public sealed class Entry
        {
            public string Name;
            public string FullPath;
            public bool IsFolder;
            /// <summary>磁碟機（「電腦」這一層的項目）。</summary>
            public bool IsDrive;
            public long Size;
            public DateTime Modified;
        }

        readonly List<Entry> _all = new List<Entry>();
        readonly List<Entry> _shown = new List<Entry>();
        string _filter = string.Empty;
        SortMode _sort = SortMode.Name;
        bool _descending;

        /// <summary>目前的資料夾（完整路徑）。在「電腦」這一層（列出磁碟機）時是空字串。</summary>
        public string CurrentFolder { get; private set; } = string.Empty;
        /// <summary>現在列的是所有磁碟機（從磁碟機的根目錄按了上一層）。</summary>
        public bool AtComputer { get; private set; }
        /// <summary>篩選、排序之後要顯示的項目：資料夾在前（照名稱），檔案在後（照 <see cref="Sort"/>）。</summary>
        public IReadOnlyList<Entry> Entries => _shown;
        /// <summary>最近一次的說明（讀不到資料夾、路徑不對…）；沒有問題時是空字串。</summary>
        public string Message { get; private set; } = string.Empty;
        /// <summary>這個資料夾裡有幾個 .vrm 檔（篩選前）。</summary>
        public int VrmCount { get; private set; }

        public string Filter
        {
            get => _filter;
            set
            {
                value = value ?? string.Empty;
                if (value == _filter) return;
                _filter = value;
                Apply();
            }
        }

        public SortMode Sort
        {
            get => _sort;
            set
            {
                if (value == _sort) return;
                _sort = value;
                // 日期預設新的在前，名稱預設 A→Z
                _descending = value == SortMode.Date;
                Apply();
            }
        }

        public bool Descending
        {
            get => _descending;
            set
            {
                if (value == _descending) return;
                _descending = value;
                Apply();
            }
        }

        /// <summary>換到這個資料夾。讀不到時回傳 false、留一句說明，停在原本的資料夾。</summary>
        public bool Navigate(string folder)
        {
            string full;
            try
            {
                full = Path.GetFullPath(Unquote(folder));
            }
            catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException || e is System.Security.SecurityException)
            {
                Message = "這不是一個正確的路徑：" + VrmFileProbe.ShortReason(e);
                return false;
            }
            if (!Directory.Exists(full))
            {
                Message = "找不到這個資料夾";
                return false;
            }
            var entries = new List<Entry>();
            int vrmCount = 0;
            try
            {
                var dir = new DirectoryInfo(full);
                foreach (DirectoryInfo sub in dir.EnumerateDirectories())
                {
                    try
                    {
                        if ((sub.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                        entries.Add(new Entry { Name = sub.Name, FullPath = sub.FullName, IsFolder = true, Modified = sub.LastWriteTime });
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        // 個別的項目讀不到屬性：略過那一個
                    }
                }
                foreach (FileInfo file in dir.EnumerateFiles("*.vrm"))
                {
                    try
                    {
                        // EnumerateFiles 的 *.vrm 在 Windows 也會配到 .vrmx 這種三個字以上的副檔名：再確認一次
                        if (!string.Equals(file.Extension, ".vrm", StringComparison.OrdinalIgnoreCase)) continue;
                        entries.Add(new Entry { Name = file.Name, FullPath = file.FullName, Size = file.Length, Modified = file.LastWriteTime });
                        vrmCount++;
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                Message = "讀不到這個資料夾：沒有權限";
                return false;
            }
            catch (Exception e) when (e is IOException || e is System.Security.SecurityException)
            {
                Message = "讀不到這個資料夾：" + VrmFileProbe.ShortReason(e);
                return false;
            }
            CurrentFolder = full;
            AtComputer = false;
            VrmCount = vrmCount;
            _all.Clear();
            _all.AddRange(entries);
            Message = string.Empty;
            Apply();
            return true;
        }

        /// <summary>重新讀一次目前的資料夾（例如採用之後多了檔）。</summary>
        public void Refresh()
        {
            if (AtComputer) ShowComputer();
            else if (!string.IsNullOrEmpty(CurrentFolder) && !Navigate(CurrentFolder))
            {
                // 資料夾不見了：往上找到還在的那一層
                string parent = CurrentFolder;
                while (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent)) parent = SafeParent(parent);
                string why = Message;
                if (!string.IsNullOrEmpty(parent) && Navigate(parent)) Message = why;
                else ShowComputer();
            }
        }

        /// <summary>上一層。磁碟機的根目錄再往上是「電腦」（列出所有磁碟機）。</summary>
        public bool GoUp()
        {
            if (AtComputer) return false;
            string parent = SafeParent(CurrentFolder);
            if (string.IsNullOrEmpty(parent))
            {
                ShowComputer();
                return true;
            }
            return Navigate(parent);
        }

        /// <summary>列出所有磁碟機。</summary>
        public void ShowComputer()
        {
            _all.Clear();
            try
            {
                foreach (string drive in Directory.GetLogicalDrives())
                    _all.Add(new Entry { Name = drive, FullPath = drive, IsFolder = true, IsDrive = true });
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Message = "讀不到磁碟機清單：" + VrmFileProbe.ShortReason(e);
            }
            AtComputer = true;
            CurrentFolder = string.Empty;
            VrmCount = 0;
            Apply();
        }

        /// <summary>
        /// 使用者在路徑欄貼上或打的路徑：資料夾就換過去；<c>.vrm</c> 檔就換到它所在的資料夾，並回傳這個檔（要載入的）。
        /// 前後的引號（Windows「複製路徑」會加）、空白會去掉。不對的時候回傳 null，說明在 <see cref="Message"/>。
        /// </summary>
        public string Open(string typed)
        {
            string path = Unquote(typed);
            if (path.Length == 0)
            {
                Message = "請貼上一個資料夾或 .vrm 檔的完整路徑";
                return null;
            }
            try
            {
                if (!Path.IsPathRooted(path) && !string.IsNullOrEmpty(CurrentFolder)) path = Path.Combine(CurrentFolder, path);
                path = Path.GetFullPath(path);
            }
            catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException || e is System.Security.SecurityException)
            {
                Message = "這不是一個正確的路徑：" + VrmFileProbe.ShortReason(e);
                return null;
            }
            if (Directory.Exists(path))
            {
                Navigate(path);
                return null;
            }
            if (File.Exists(path))
            {
                if (!string.Equals(Path.GetExtension(path), ".vrm", StringComparison.OrdinalIgnoreCase))
                {
                    Message = "只能選 .vrm 檔";
                    return null;
                }
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder) && !Navigate(folder)) return null;
                return path;
            }
            Message = "找不到這個路徑";
            return null;
        }

        /// <summary>去掉前後的空白和引號。</summary>
        public static string Unquote(string typed)
        {
            string s = (typed ?? string.Empty).Trim();
            if (s.Length >= 2 && ((s[0] == '"' && s[s.Length - 1] == '"') || (s[0] == '\'' && s[s.Length - 1] == '\'')))
                s = s.Substring(1, s.Length - 2).Trim();
            return s;
        }

        /// <summary>大小的寫法（KB、MB）。</summary>
        public static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024d).ToString("F0") + " KB";
            return (bytes / (1024d * 1024d)).ToString("F1") + " MB";
        }

        static string SafeParent(string folder)
        {
            try
            {
                DirectoryInfo parent = Directory.GetParent(folder);
                return parent != null ? parent.FullName : string.Empty;
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
            {
                return string.Empty;
            }
        }

        void Apply()
        {
            _shown.Clear();
            foreach (Entry e in _all)
                if (_filter.Length == 0 || e.Name.IndexOf(_filter.Trim(), StringComparison.OrdinalIgnoreCase) >= 0) _shown.Add(e);
            _shown.Sort(Compare);
        }

        int Compare(Entry a, Entry b)
        {
            if (a.IsFolder != b.IsFolder) return a.IsFolder ? -1 : 1;
            int c;
            if (a.IsFolder || _sort == SortMode.Name) c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            else c = a.Modified.CompareTo(b.Modified);
            if (c == 0) c = string.CompareOrdinal(a.Name, b.Name);
            // 資料夾一律照名稱 A→Z；檔案照目前的方向
            return !a.IsFolder && _descending ? -c : c;
        }
    }
}
