using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 順序指引的資料（第八批 bar1，使用者 2026-12-10 第 1 點）：每一種做法是一串步驟，放在
    /// <c>Content/Barista/Resources/Barista/guide.json</c>（UTF-8、沒有 BOM、最外層一個物件，照 tools-common/STORY-DATA.md 的習慣）。
    /// 格式的說明給之後加做法（美式、拿鐵、熱可可…）的人看：tools-bar1/results/guide-format.md。
    /// <para>改一行就改順序、改說明的文字；「怎樣算做完」用名稱對到 <see cref="BarGuideConditions"/> 裡定義好的條件，
    /// 寫了不認得的名稱，<see cref="Validate"/> 會說是哪一步（EditMode 的測試會抓到）。</para>
    /// </summary>
    [Serializable]
    public sealed class BarGuideData
    {
        public const string ResourcePath = "Barista/guide";

        public int version = 1;
        public BarRecipe[] recipes = Array.Empty<BarRecipe>();

        public BarRecipe Find(string id)
        {
            if (recipes == null || string.IsNullOrEmpty(id)) return null;
            foreach (BarRecipe r in recipes)
                if (r != null && r.id == id) return r;
            return null;
        }

        /// <summary>讀 Resources 裡的資料檔；讀不到、讀不懂時回傳 null，問題寫進 error。</summary>
        public static BarGuideData Load(out string error)
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
            {
                error = "找不到順序指引的資料檔（Resources/" + ResourcePath + ".json）";
                return null;
            }
            return Parse(asset.text, out error);
        }

        /// <summary>讀一段 JSON（測試直接給字串）。讀不懂時回傳 null。</summary>
        public static BarGuideData Parse(string json, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "資料檔是空的";
                return null;
            }
            try
            {
                var data = JsonUtility.FromJson<BarGuideData>(json);
                if (data == null || data.recipes == null)
                {
                    error = "資料檔裡沒有 recipes";
                    return null;
                }
                return data;
            }
            catch (Exception e)
            {
                error = "資料檔讀不懂：" + e.Message;
                return null;
            }
        }

        /// <summary>
        /// 檢查資料：每一種做法有 id、名字、至少一步；每一步有 id、說明、目標、條件；條件、目標、機器都是程式認得的；
        /// 同一種做法裡步驟的 id 不重複。回傳問題的清單（空的就是沒問題）。
        /// </summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (recipes == null || recipes.Length == 0)
            {
                problems.Add("一種做法都沒有");
                return problems;
            }
            var recipeIds = new HashSet<string>();
            foreach (BarRecipe r in recipes)
            {
                if (r == null)
                {
                    problems.Add("有一種做法是空的");
                    continue;
                }
                string where = "做法「" + (string.IsNullOrEmpty(r.id) ? "（沒有 id）" : r.id) + "」";
                if (string.IsNullOrEmpty(r.id)) problems.Add(where + "沒有 id");
                else if (!recipeIds.Add(r.id)) problems.Add(where + "的 id 重複了");
                if (string.IsNullOrEmpty(r.name)) problems.Add(where + "沒有名字");
                if (!BarGuideConditions.IsKnownMachine(r.machine)) problems.Add(where + "的機器「" + r.machine + "」程式不認得（可以是 strada、leva，或空字串）");
                if (!BarGuideConditions.IsKnownDrink(r.drink)) problems.Add(where + "的飲料「" + r.drink + "」程式不認得");
                if (r.steps == null || r.steps.Length == 0)
                {
                    problems.Add(where + "沒有步驟");
                    continue;
                }
                var stepIds = new HashSet<string>();
                bool anyRequired = false;
                for (int i = 0; i < r.steps.Length; i++)
                {
                    BarStep s = r.steps[i];
                    string at = where + "第 " + (i + 1) + " 步";
                    if (s == null)
                    {
                        problems.Add(at + "是空的");
                        continue;
                    }
                    at += "（" + s.id + "）";
                    if (string.IsNullOrEmpty(s.id)) problems.Add(at + "沒有 id");
                    else if (!stepIds.Add(s.id)) problems.Add(at + "的 id 重複了");
                    if (string.IsNullOrEmpty(s.text)) problems.Add(at + "沒有說明的文字");
                    if (!BarGuideConditions.IsKnown(s.done)) problems.Add(at + "的條件「" + s.done + "」程式不認得");
                    if (!string.IsNullOrEmpty(s.skipWhen) && !BarGuideConditions.IsKnown(s.skipWhen)) problems.Add(at + "的 skipWhen「" + s.skipWhen + "」程式不認得");
                    if (!BarGuideConditions.IsKnownTarget(s.target)) problems.Add(at + "的目標「" + s.target + "」程式不認得");
                    if (!s.optional) anyRequired = true;
                }
                if (!anyRequired) problems.Add(where + "每一步都是可以跳過的");
            }
            return problems;
        }
    }

    /// <summary>一種做法（例如「一杯手沖」）。</summary>
    [Serializable]
    public sealed class BarRecipe
    {
        /// <summary>代號（小寫英文、底線）：pour_over、strada、leva…</summary>
        public string id = string.Empty;
        /// <summary>畫面上的名字，例如「一杯手沖」。</summary>
        public string name = string.Empty;
        /// <summary>用哪一台義式機（strada、leva）；手沖是空字串。</summary>
        public string machine = string.Empty;
        /// <summary>做出來的是哪一種（點單用的字串：espresso、pour_over…；見 <see cref="DrinkTasting"/>）。</summary>
        public string drink = string.Empty;
        public BarStep[] steps = Array.Empty<BarStep>();

        public int IndexOf(string stepId)
        {
            if (steps == null) return -1;
            for (int i = 0; i < steps.Length; i++)
                if (steps[i] != null && steps[i].id == stepId) return i;
            return -1;
        }
    }

    /// <summary>一步。</summary>
    [Serializable]
    public sealed class BarStep
    {
        /// <summary>代號（同一種做法裡不重複）：fold_filter、load_beans…</summary>
        public string id = string.Empty;
        /// <summary>一句白話的說明（像店長在旁邊講）。術語第一次出現時括號補一句。</summary>
        public string text = string.Empty;
        /// <summary>桌面「怎麼按」（對準什麼、按哪個鍵）。</summary>
        public string desktop = string.Empty;
        /// <summary>VR「怎麼做」（手怎麼動）。</summary>
        public string vr = string.Empty;
        /// <summary>這一步要對哪一樣東西動手（場景裡標出來的那一樣；名稱見 <see cref="BarGuideConditions.Targets"/>）。</summary>
        public string target = string.Empty;
        /// <summary>怎樣算做完（條件的名稱，見 <see cref="BarGuideConditions"/>）。</summary>
        public string done = string.Empty;
        /// <summary>可以跳過：畫面上淡一點，不做也走得下去（只是少一句稱讚）。</summary>
        public bool optional;
        /// <summary>
        /// 這個條件成立時，這一步就過了（沒做也過：例如還沒轉刻度盤就磨完了，「轉刻度盤」那一步就過了，畫面上標「沒做」）。空字串＝不會過。
        /// </summary>
        public string skipWhen = string.Empty;
    }
}
