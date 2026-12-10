using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Collection
{
    /// <summary>
    /// 讀收藏的資料（collect1）：Resources 的 Collection/keepsakes.json、Collection/eventbook.json（檔在 Content/Collection/Resources/Collection/）。
    /// 第一次用到時讀一次（每次進 Play Mode 重讀）；讀不到、讀不懂的檔當成沒有內容，有問題在 Console 留<b>一則</b>警告，遊戲照樣開。
    /// 和「她的事」一樣：沒有她的事的資料時（PlayMode 測試的預設），收藏整個不作用（<see cref="ActiveFor"/>）。
    /// </summary>
    public static class CollectionContent
    {
        public const string ResourceFolder = "Collection/";
        public const string KeepsakesFile = "keepsakes";
        public const string EventBookFile = "eventbook";

        /// <summary>測試用：設定之後直接用這一套資料（不讀 Resources）。</summary>
        public static CollectionCatalog Override;

        /// <summary>測試用：讀檔的方式（檔名不含 .json → 文字；沒有是 null）。沒有設定時讀 Resources。</summary>
        public static Func<string, string> TextSourceForTests;

        static CollectionCatalog _loaded;

        /// <summary>最近一次讀資料的說明（沒有問題是空字串）。</summary>
        public static string LastMessage { get; private set; } = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOverrides()
        {
            Override = null;
            TextSourceForTests = null;
            _loaded = null;
            LastMessage = string.Empty;
        }

        /// <summary>現在用的資料（有 <see cref="Override"/> 就用它；不然第一次用到時讀）。</summary>
        public static CollectionCatalog Catalog
        {
            get
            {
                if (Override != null) return Override;
                if (_loaded == null)
                {
                    _loaded = Load(TextSourceForTests ?? ReadResource, null, out string message);
                    LastMessage = message;
                    if (message.Length > 0) Debug.LogWarning(message);
                }
                return _loaded;
            }
        }

        /// <summary>重讀（測試換了讀檔的方式之後）。</summary>
        public static void Reload() => _loaded = null;

        /// <summary>
        /// 這一份遊戲狀態的收藏有沒有在作用：有她的事的資料、有收藏的資料。沒有的時候 &lt;&lt;keepsake&gt;&gt; 什麼都不做、
        /// 收藏頁說一句還沒有內容、她不會送你東西也不會提起（現有的測試照舊）。
        /// </summary>
        public static bool ActiveFor(GameState state) => state != null && state.Story.Catalog.HasStoryLayer && Catalog.HasContent;

        /// <summary>讀兩個檔、檢查（不寫 Console）。nodeExists：對話專案裡有沒有這個節點（沒給就不查）。</summary>
        public static CollectionCatalog Load(Func<string, string> readText, Func<string, bool> nodeExists, out string message)
        {
            var broken = new List<string>();
            KeepsakesFile keepsakes = Parse<KeepsakesFile>(readText, KeepsakesFile, broken);
            EventBookFile eventBook = Parse<EventBookFile>(readText, EventBookFile, broken);
            List<string> problems = CollectionCatalog.Validate(keepsakes, eventBook, nodeExists);
            message = Describe(broken, problems);
            return new CollectionCatalog(keepsakes, eventBook);
        }

        static T Parse<T>(Func<string, string> readText, string name, List<string> broken) where T : class
        {
            string text = null;
            try
            {
                text = readText?.Invoke(name);
            }
            catch (Exception e)
            {
                broken.Add($"{name}.json 讀不到：{e.Message}");
            }
            if (string.IsNullOrWhiteSpace(text))
            {
                broken.Add($"{name}.json 還沒有");
                return null;
            }
            try
            {
                T value = JsonUtility.FromJson<T>(text);
                if (value == null) throw new ArgumentException("最外層要是一個物件");
                return value;
            }
            catch (Exception e)
            {
                broken.Add($"{name}.json 讀不懂（當成沒有）：{e.Message}");
                return null;
            }
        }

        static string Describe(List<string> broken, List<string> problems)
        {
            if (broken.Count == 0 && problems.Count == 0) return string.Empty;
            var sb = new StringBuilder("收藏的資料有問題（遊戲照樣開：讀不懂的檔當成沒有內容、有問題的那幾筆不會出現）：");
            foreach (string b in broken) sb.Append("\n・").Append(b);
            foreach (string p in problems) sb.Append("\n・").Append(p);
            return sb.ToString();
        }

        static string ReadResource(string name)
        {
            var asset = Resources.Load<TextAsset>(ResourceFolder + name);
            return asset != null ? asset.text : null;
        }
    }
}
