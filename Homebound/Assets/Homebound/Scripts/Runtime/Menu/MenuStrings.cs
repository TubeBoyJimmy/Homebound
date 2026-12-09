using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Menu
{
    /// <summary>
    /// 選單的字串表（每個語言一份，鍵值對）：<c>Assets/Homebound/Content/Menu/Resources/MenuStrings/*.txt</c>。
    /// 這一輪新做的畫面（標題、暫停、設定、場景選擇、銘謝、提示）全部走字串表；遊戲其他地方（對話、手機、提示列）還沒有翻譯。
    /// <para>
    /// 檔案格式：一行一筆 <c>鍵 = 值</c>；<c>#</c> 開頭是註解；值裡的 <c>\n</c> 是換行。開頭的 <c>@code</c>、<c>@name</c> 是語言代碼和顯示名稱。
    /// 之後加語言只要多一份表（檔名不限，<c>@code</c> 不重複）。
    /// </para>
    /// 找字的順序：目前語言的表 → 預設語言（繁體中文）的表 → 鍵本身（畫面上看得出漏了哪一個）。
    /// </summary>
    public static class MenuStrings
    {
        public const string ResourceFolder = "MenuStrings";

        public sealed class Language
        {
            public string Code;
            public string Name;
            public readonly Dictionary<string, string> Table = new Dictionary<string, string>();
        }

        static List<Language> s_languages;

        /// <summary>讀到的語言（第一次用到時從 Resources 讀；繁體中文排第一個）。</summary>
        public static IReadOnlyList<Language> Languages
        {
            get
            {
                EnsureLoaded();
                return s_languages;
            }
        }

        public static bool HasLanguage(string code)
        {
            foreach (Language l in Languages)
                if (l.Code == code) return true;
            return false;
        }

        public static Language Find(string code)
        {
            foreach (Language l in Languages)
                if (l.Code == code) return l;
            return null;
        }

        /// <summary>現在的語言代碼（設定裡的；設定裡的語言沒有表時用預設語言）。</summary>
        public static string CurrentCode
        {
            get
            {
                string code = GameSettings.Current.language;
                return HasLanguage(code) ? code : GameSettings.DefaultLanguage;
            }
        }

        /// <summary>找一個字串；找不到時回傳鍵本身。</summary>
        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            Language current = Find(CurrentCode);
            if (current != null && current.Table.TryGetValue(key, out string value)) return value;
            Language fallback = Find(GameSettings.DefaultLanguage);
            if (fallback != null && fallback.Table.TryGetValue(key, out value)) return value;
            return key;
        }

        /// <summary>有沒有這個鍵（目前語言或預設語言）。</summary>
        public static bool Has(string key)
        {
            Language current = Find(CurrentCode);
            if (current != null && current.Table.ContainsKey(key)) return true;
            Language fallback = Find(GameSettings.DefaultLanguage);
            return fallback != null && fallback.Table.ContainsKey(key);
        }

        /// <summary>有這個鍵就用字串表的，沒有就用 fallback（例如地點的顯示名稱、超解析度的方法名稱：沒有翻譯時顯示原名）。</summary>
        public static string GetOr(string key, string fallback) => Has(key) ? Get(key) : fallback;

        /// <summary>找字串再填參數（{0}、{1}…）。</summary>
        public static string Format(string key, params object[] args)
        {
            string pattern = Get(key);
            try
            {
                return string.Format(pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        /// <summary>
        /// 讀一份字串表（純函式，EditMode 測試用）。problems 收集格式問題（重複的鍵、空的值、看不懂的行）。
        /// </summary>
        public static Language Parse(string text, List<string> problems = null)
        {
            var language = new Language();
            if (string.IsNullOrEmpty(text)) return language;
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    problems?.Add($"第 {i + 1} 行看不懂：{line}");
                    continue;
                }
                string key = line.Substring(0, eq).Trim();
                string value = Unescape(line.Substring(eq + 1).Trim());
                if (key == "@code")
                {
                    language.Code = value;
                    continue;
                }
                if (key == "@name")
                {
                    language.Name = value;
                    continue;
                }
                if (value.Length == 0) problems?.Add($"第 {i + 1} 行：{key} 是空的");
                if (language.Table.ContainsKey(key)) problems?.Add($"第 {i + 1} 行：{key} 重複了");
                language.Table[key] = value;
            }
            if (string.IsNullOrEmpty(language.Code)) problems?.Add("沒有 @code");
            if (string.IsNullOrEmpty(language.Name)) problems?.Add("沒有 @name");
            return language;
        }

        static string Unescape(string value)
        {
            if (value.IndexOf('\\') < 0) return value;
            var sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\' && i + 1 < value.Length)
                {
                    char n = value[i + 1];
                    if (n == 'n')
                    {
                        sb.Append('\n');
                        i++;
                        continue;
                    }
                    if (n == '\\')
                    {
                        sb.Append('\\');
                        i++;
                        continue;
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>重新讀字串表（測試、Editor 改了檔案之後）。</summary>
        public static void Reload()
        {
            s_languages = null;
            EnsureLoaded();
        }

        static void EnsureLoaded()
        {
            if (s_languages != null) return;
            s_languages = new List<Language>();
            TextAsset[] files = Resources.LoadAll<TextAsset>(ResourceFolder);
            foreach (TextAsset file in files)
            {
                var problems = new List<string>();
                Language language = Parse(file.text, problems);
                if (string.IsNullOrEmpty(language.Code))
                {
                    Debug.LogWarning($"選單的字串表 {file.name} 沒有 @code，略過");
                    continue;
                }
                if (s_languages.Exists(l => l.Code == language.Code))
                {
                    Debug.LogWarning($"選單的字串表 {file.name}：語言 {language.Code} 重複了，略過");
                    continue;
                }
                s_languages.Add(language);
            }
            // 預設語言排第一個，其他照代碼排
            s_languages.Sort((a, b) =>
            {
                if (a.Code == GameSettings.DefaultLanguage) return -1;
                if (b.Code == GameSettings.DefaultLanguage) return 1;
                return string.CompareOrdinal(a.Code, b.Code);
            });
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_languages = null;
        }
    }
}
