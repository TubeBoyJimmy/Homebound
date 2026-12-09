using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 開發者模式自己的小設定檔（<c>Application.persistentDataPath/devmode_model_viewer.json</c>）：最近用過的五個資料夾。
    /// 不動遊戲的設定檔（settings.json）。和遊戲設定一樣有測試模式：<see cref="GameSettings.TestMode"/> 時不讀寫真正的檔
    /// （只在記憶體裡；指定了 <see cref="PathOverride"/> 時讀寫那個暫存檔）。檔案壞掉、讀不懂時當作空的，不會當掉。
    /// </summary>
    public static class DevModePrefs
    {
        /// <summary>檔案的內容（第 1 版）。</summary>
        [Serializable]
        public sealed class Data
        {
            public int version = CurrentVersion;
            /// <summary>最近用過的資料夾（完整路徑，最新的在前，最多 <see cref="DevModeSpec.RecentFolderCount"/> 個）。</summary>
            public List<string> recentFolders = new List<string>();
        }

        public const int CurrentVersion = 1;

        static Data s_data;
        static string s_loadedFrom;

        /// <summary>測試用：設定之後讀寫這個路徑（暫存資料夾）。改了就丟掉記憶體裡的資料，下次用到時從這個路徑讀。</summary>
        public static string PathOverride
        {
            get => s_pathOverride;
            set
            {
                s_pathOverride = value;
                s_data = null;
            }
        }

        static string s_pathOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_data = null;
            s_loadedFrom = null;
            s_pathOverride = null;
        }

        /// <summary>真正的設定檔的位置。</summary>
        public static string RealFilePath => Path.Combine(Application.persistentDataPath, DevModeSpec.PrefsFileName);

        public static string FilePath => !string.IsNullOrEmpty(s_pathOverride) ? s_pathOverride : RealFilePath;

        /// <summary>這次會不會讀寫檔案：平常會；測試模式時只有指定了 PathOverride 才會（暫存檔）。</summary>
        public static bool UsesFile => !GameSettings.TestMode || !string.IsNullOrEmpty(s_pathOverride);

        /// <summary>最近一次讀檔遇到的問題（沒有問題是空字串）。</summary>
        public static string LastProblem { get; private set; } = string.Empty;

        public static IReadOnlyList<string> RecentFolders => Current.recentFolders;

        static Data Current
        {
            get
            {
                string from = UsesFile ? FilePath : null;
                if (s_data == null || s_loadedFrom != from)
                {
                    s_data = from != null ? Load(from) : new Data();
                    s_loadedFrom = from;
                }
                return s_data;
            }
        }

        /// <summary>記下最近用過的資料夾（移到最前面；最多 <see cref="DevModeSpec.RecentFolderCount"/> 個）並存檔。</summary>
        public static void AddRecentFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return;
            Data data = Current;
            data.recentFolders.RemoveAll(f => string.Equals(f, folder, StringComparison.OrdinalIgnoreCase));
            data.recentFolders.Insert(0, folder);
            while (data.recentFolders.Count > DevModeSpec.RecentFolderCount) data.recentFolders.RemoveAt(data.recentFolders.Count - 1);
            Save(data);
        }

        /// <summary>丟掉記憶體裡的資料，下次用到時重新讀（測試「重新讀之後還在」用）。</summary>
        public static void Reload()
        {
            s_data = null;
        }

        static Data Load(string path)
        {
            LastProblem = string.Empty;
            try
            {
                if (!File.Exists(path)) return new Data();
                Data data = JsonUtility.FromJson<Data>(File.ReadAllText(path, Encoding.UTF8));
                if (data == null) return new Data();
                if (data.recentFolders == null) data.recentFolders = new List<string>();
                data.recentFolders.RemoveAll(string.IsNullOrWhiteSpace);
                if (data.recentFolders.Count > DevModeSpec.RecentFolderCount)
                    data.recentFolders.RemoveRange(DevModeSpec.RecentFolderCount, data.recentFolders.Count - DevModeSpec.RecentFolderCount);
                return data;
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                LastProblem = "開發者模式的設定檔讀不懂，當作空的：" + e.Message;
                return new Data();
            }
        }

        static void Save(Data data)
        {
            if (!UsesFile) return;
            string path = FilePath;
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                data.version = CurrentVersion;
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data, true), new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // 存不了只影響「最近的資料夾」，不影響遊戲
                Debug.LogWarning("[開發者模式] 存不了最近用過的資料夾：" + e.Message);
            }
        }
    }
}
