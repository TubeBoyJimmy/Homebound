using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Homebound.Runtime.Menu
{
    /// <summary>
    /// 銘謝的資料（<c>Assets/Homebound/Content/Menu/Resources/MenuCredits.json</c>）；畫面只負責顯示（可以捲動）。
    /// <list type="bullet">
    /// <item>分幾區：角色模型、動畫、程式套件和引擎、開發工具、本專案製作、外形的參考、開發協助。</item>
    /// <item>每一筆都有名稱、授權、出處（<see cref="Entry.source"/>：查得到的地方——專案裡的檔案、套件的 LICENSE、STATUS.md 的紀錄、
    /// 模型檔自己帶的授權欄位、查過的網址）。出處給維護的人核對用，畫面上不顯示。</item>
    /// <item><see cref="Entry.hidden"/> ＝ true 的項目預設不顯示，由使用者決定要不要打開（把資料檔裡的 hidden 改成 false）。</item>
    /// <item>說明的文字走選單的字串表（<see cref="Entry.roleKey"/>、<see cref="Entry.licenseKey"/>），名稱、作者照原文。</item>
    /// </list>
    /// </summary>
    [Serializable]
    public sealed class CreditsData
    {
        public const string ResourcePath = "MenuCredits";

        [Serializable]
        public sealed class Entry
        {
            public string id;
            /// <summary>名稱（照原文，不翻譯）。</summary>
            public string name;
            /// <summary>用在哪裡（字串表的鍵）。</summary>
            public string roleKey;
            /// <summary>作者、權利人（照原文）。</summary>
            public string author;
            /// <summary>授權（照原文，例如「MIT」「CC0 1.0」）。</summary>
            public string license;
            /// <summary>授權的說明（字串表的鍵，可以不填；有填時顯示它，沒填時顯示 <see cref="license"/>）。</summary>
            public string licenseKey;
            public string url;
            /// <summary>出處：在哪裡查得到這一筆（給維護的人核對，畫面不顯示）。</summary>
            public string source;
            /// <summary>預設不顯示（使用者決定要不要打開）。</summary>
            public bool hidden;

            public string DisplayTitle()
            {
                string role = string.IsNullOrEmpty(roleKey) ? string.Empty : MenuStrings.Get(roleKey);
                return role.Length > 0 ? $"{name}　—　{role}" : name;
            }

            public string DisplayDetail()
            {
                var sb = new StringBuilder();
                if (!string.IsNullOrEmpty(author)) sb.Append(author);
                string licenseText = !string.IsNullOrEmpty(licenseKey) && MenuStrings.Has(licenseKey) ? MenuStrings.Get(licenseKey) : license;
                if (!string.IsNullOrEmpty(licenseText))
                {
                    if (sb.Length > 0) sb.Append("　·　");
                    sb.Append(licenseText);
                }
                if (!string.IsNullOrEmpty(url))
                {
                    if (sb.Length > 0) sb.Append("　·　");
                    sb.Append(url);
                }
                return sb.ToString();
            }
        }

        [Serializable]
        public sealed class Section
        {
            public string id;
            /// <summary>這一區的標題（字串表的鍵）。</summary>
            public string titleKey;
            public List<Entry> entries = new List<Entry>();
        }

        public int version = 1;
        public List<Section> sections = new List<Section>();

        /// <summary>讀資料檔；讀不到時回傳空的（畫面上就沒有項目，不會當掉）。</summary>
        public static CreditsData Load()
        {
            TextAsset file = Resources.Load<TextAsset>(ResourcePath);
            if (file == null)
            {
                Debug.LogWarning("銘謝的資料檔不見了（Resources/" + ResourcePath + "）");
                return new CreditsData();
            }
            return Parse(file.text);
        }

        public static CreditsData Parse(string json)
        {
            CreditsData data;
            try
            {
                data = JsonUtility.FromJson<CreditsData>(json) ?? new CreditsData();
            }
            catch (Exception e)
            {
                Debug.LogWarning("銘謝的資料檔讀不懂：" + e.Message);
                data = new CreditsData();
            }
            if (data.sections == null) data.sections = new List<Section>();
            foreach (Section s in data.sections)
                if (s != null && s.entries == null) s.entries = new List<Entry>();
            data.sections.RemoveAll(s => s == null);
            return data;
        }

        /// <summary>所有的項目（含預設不顯示的）。</summary>
        public IEnumerable<Entry> AllEntries()
        {
            foreach (Section s in sections)
                foreach (Entry e in s.entries)
                    if (e != null) yield return e;
        }
    }
}
