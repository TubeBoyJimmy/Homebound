using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Content;
using Homebound.Runtime.Dialogue;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】第八批 W4-H（balance）：量十二週節奏的工具——照遊戲的做法把機器人玩家放進「真的內容＋流程＋日常＋對話」的世界
    /// （<see cref="RouteSim.World.Flow"/>、<see cref="RouteSim.World.Daily"/>、<see cref="RouteSim.World.Dialogue"/> 都打開），
    /// 一次跑很多個種子，整理成表（結局、每個階段在第幾週、約會的三種結果、去處、回憶、知道的事、每週的收支、錢包、「想做的事錢不夠」的星期）。
    /// <see cref="Rules"/>／<see cref="Prices"/> 可以換掉（調數字時比較用），預設就是遊戲現在的數字和資料。
    /// </summary>
    public static class BalanceLab
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        public const int Seeds = 20;
        public const int Weeks = 12;

        /// <summary>去處、活動、禮物的價錢換成別的（調數字時用；null＝照資料）。key：venue.&lt;id&gt;、activity.&lt;id&gt;、item.&lt;id&gt;。</summary>
        public sealed class PriceChanges
        {
            public readonly Dictionary<string, int> Exact = new Dictionary<string, int>();
            public double VenueScale = 1, ActivityScale = 1, ItemScale = 1;
        }

        /// <summary>讀真的內容（和遊戲同一批檔案、同一個檢查器），價錢照 changes 換。</summary>
        public static StoryCatalog Catalog(StoryRules rules, PriceChanges changes, out string message)
        {
            string folder = Path.Combine(Application.dataPath, "Homebound/Content/Story/Resources/Story");
            return StoryContent.Load(name =>
            {
                string path = Path.Combine(folder, name + ".json");
                if (!File.Exists(path)) return null;
                string text = File.ReadAllText(path, Encoding.UTF8);
                if (changes == null) return text;
                if (name == "venues")
                {
                    var file = JsonUtility.FromJson<VenuesFile>(text);
                    foreach (VenueData v in file.venues)
                    {
                        v.cost = Price(changes, "venue." + v.id, v.cost, changes.VenueScale);
                        foreach (ActivityData a in v.activities) a.cost = Price(changes, "activity." + a.id, a.cost, changes.ActivityScale);
                    }
                    return JsonUtility.ToJson(file);
                }
                if (name == "items")
                {
                    var file = JsonUtility.FromJson<ItemsFile>(text);
                    foreach (ItemData i in file.items) i.price = Price(changes, "item." + i.id, i.price, changes.ItemScale);
                    return JsonUtility.ToJson(file);
                }
                return text;
            }, null, rules, out message);
        }

        static int Price(PriceChanges changes, string key, int original, double scale)
        {
            if (changes.Exact.TryGetValue(key, out int exact)) return exact;
            return (int)(Math.Round(original * scale / 100.0) * 100);
        }

        /// <summary>
        /// 【自動測試】假資料（<see cref="StoryFakeData"/>：40 件事，聊得來以前只有 10 件、朋友以前 22 件；去處和對話都比真的少）用的規則：
        /// 錢照遊戲的預設；里程碑的條件和約會的等級換回規則核心當初照假資料訂的那一組（交換聯絡方式 5 件；告白 20 件、深的 3 件、回憶 6 筆、
        /// 難忘 1 筆、好感 60、信任 18；第一次約會沒有條件；開心 5、難忘 11、去處合不合最多 2）。
        /// 遊戲的預設是照真的內容（51 件事、十個去處、對話裡的「記得」）調的（第八批 W4-H），放到假資料上會卡在交換聯絡方式以前、約會也到不了難忘——
        /// 假資料的測試看的是規則怎麼動，不是十二週的節奏（節奏看 <see cref="BalanceRouteTests"/>）。
        /// </summary>
        public static StoryRules FakeDataRules()
        {
            var rules = new StoryRules { happyAt = 5, unforgettableAt = 11, venueFitMax = 2 };
            rules.milestones = new List<MilestoneRequirement>
            {
                new MilestoneRequirement { requestId = "exchange_contacts", facts = 5 },
                new MilestoneRequirement { requestId = "confess", facts = 20, deepFacts = 3, memories = 6, unforgettable = 1, affection = 60, trust = 18 },
            };
            return rules;
        }

        public static RouteSim.World World(StoryRules rules, StoryCatalog catalog)
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            // 第八批（early）：她不在你這一班的那一天、一個人的回家路（一局一個，記著那一局的段落和花費；Tests/EditMode/Early/EarlyRouteSim）
            return new Homebound.Tests.EditMode.Early.EarlyRouteSim().Install(new RouteSim.World
            {
                Timetable = library.timetable.ToData(),
                HeroineSchedule = library.heroineSchedule.ToData(),
                Events = library.EventDefinitions(),
                ConsentRequests = library.ConsentDefinitions(),
                Route = library.RouteSettings(),
                Story = catalog,
                Rules = rules,
                Flow = true,
                Daily = true,
                Dialogue = true,
            });
        }

        /// <summary>一種機器人跑 seeds 個種子（1..seeds）。rules／changes 是 null 時照遊戲現在的數字。</summary>
        public static List<RouteSim> Play(Func<RouteSim.Bot> bot, StoryRules rules = null, PriceChanges changes = null, int seeds = Seeds)
        {
            rules = rules ?? new StoryRules();
            StoryCatalog catalog = Catalog(rules, changes, out string message);
            Assert.AreEqual(string.Empty, message, "真的內容要讀得乾淨");
            var list = new List<RouteSim>();
            for (int seed = 1; seed <= seeds; seed++)
                list.Add(new RouteSim(World(rules, catalog), bot(), seed).Run());
            return list;
        }

        // ---- 統計 ----

        public static double Median(IEnumerable<double> values)
        {
            var v = values.OrderBy(x => x).ToList();
            if (v.Count == 0) return double.NaN;
            return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2.0;
        }

        public static double Median(IEnumerable<int> values) => Median(values.Select(x => (double)x));

        static string F(double x) => double.IsNaN(x) ? "—" : x.ToString(x == Math.Floor(x) ? "0" : "0.0", CultureInfo.InvariantCulture);

        static string Money(double x) => double.IsNaN(x) ? "—" : ((int)Math.Round(x)).ToString("N0", CultureInfo.InvariantCulture);

        public static int Good(List<RouteSim> sims) => sims.Count(s => s.Ending == Ending.Good);

        /// <summary>成為戀人的週（沒走到的不算）。</summary>
        public static List<int> LoversWeeks(List<RouteSim> sims) => sims.Where(s => s.LoversWeek > 0).Select(s => s.LoversWeek).OrderBy(x => x).ToList();

        /// <summary>某個階段第一次走到是第幾週（沒走到的不算）。</summary>
        public static List<int> StageWeeks(List<RouteSim> sims, int stage) => sims.Where(s => s.StageDay[stage] >= 0).Select(s => s.StageDay[stage] / 7 + 1).ToList();

        /// <summary>這一局裡最短的階段待了幾天（從點頭之交起；第一次走到某一階到第一次走到下一階）。</summary>
        public static int ShortestStageDays(RouteSim s)
        {
            int shortest = int.MaxValue;
            for (int st = 2; st <= 5; st++)
                if (s.StageDay[st] >= 0 && s.StageDay[st - 1] >= 0) shortest = Math.Min(shortest, s.StageDay[st] - s.StageDay[st - 1]);
            return shortest == int.MaxValue ? -1 : shortest;
        }

        public static int VenuesBy(RouteSim s, int lastDay) => s.Story.Dates.Where(d => d.day <= lastDay).Select(d => d.venue).Distinct().Count();

        public static int Photos(RouteSim s) => s.Story.CountMemories(MemoryKind.Photo);

        /// <summary>告白的條件裡最後到的那一個（成為戀人的局）；沒走到的局：結束時還缺什麼。</summary>
        public static string Binding(RouteSim s)
        {
            if (s.LoversWeek > 0)
            {
                int last = -1, which = -1;
                for (int i = 0; i < s.ConfessGateDay.Length; i++)
                    if (s.ConfessGateDay[i] > last)
                    {
                        last = s.ConfessGateDay[i];
                        which = i;
                    }
                return which < 0 ? "?" : RouteSim.ConfessGateNames[which];
            }
            string missing = s.Story.MissingFor("confess");
            RelationshipStage stage = s.State.Relationships.StageOf(CharacterIds.Heroine);
            if (stage < RelationshipStage.Dating) return "停在" + RouteSim.StageName(stage);
            return missing.Length == 0 ? "條件到了但沒有告白成功" : "缺 " + missing;
        }

        public static string Header =
            "| 機器人 | 好結局 | 戀人的週（排序） | 中位數 | 最早 | 約會（中位數） | 普通／開心／難忘 | 去處（結局時／第 6 週底） | 回憶（難忘、照片） | 知道的事（深） | 最後的錢包 中位數［最少–最多］ | 錢不夠的星期 | 禮物 | 卡在哪 |\n" +
            "|---|---|---|---|---|---|---|---|---|---|---|---|---|---|";

        public static string Row(string name, List<RouteSim> sims)
        {
            List<int> weeks = LoversWeeks(sims);
            int ord = sims.Sum(s => s.Tiers[DateTier.Ordinary]), hap = sims.Sum(s => s.Tiers[DateTier.Happy]), unf = sims.Sum(s => s.Tiers[DateTier.Unforgettable]);
            int total = Math.Max(1, ord + hap + unf);
            string tiers = $"{100 * ord / total}%／{100 * hap / total}%／{100 * unf / total}%";
            var binding = sims.GroupBy(Binding).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}");
            return $"| {name} | {Good(sims)}/{sims.Count} | {(weeks.Count == 0 ? "—" : string.Join(",", weeks))} | {F(Median(weeks))} | {(weeks.Count == 0 ? "—" : weeks[0].ToString())} | " +
                $"{F(Median(sims.Select(s => s.DatesHad)))} | {tiers} | {F(Median(sims.Select(s => s.Story.VenuesVisited)))}／{F(Median(sims.Select(s => VenuesBy(s, 41))))} | " +
                $"{F(Median(sims.Select(s => s.Story.MemoryCount)))}（{F(Median(sims.Select(s => s.Story.CountMemories(MemoryKind.Unforgettable))))}、{F(Median(sims.Select(Photos)))}） | " +
                $"{F(Median(sims.Select(s => s.Story.KnownCount)))}（{F(Median(sims.Select(s => s.Story.KnownDeepCount)))}） | " +
                $"{Money(Median(sims.Select(s => s.Story.Money)))}［{Money(sims.Min(s => s.Story.Money))}–{Money(sims.Max(s => s.Story.Money))}］ | " +
                $"{F(Median(sims.Select(s => s.ShortfallWeeks)))} | {F(Median(sims.Select(s => s.GiftsGiven)))} | {string.Join("、", binding)} |";
        }

        public static string StageHeader =
            "| 機器人 | 點頭之交 | 聊得來 | 朋友 | 曖昧 | 戀人 | 每一階待幾天（中位數／最短）：點頭之交、聊得來、朋友、曖昧 |\n|---|---|---|---|---|---|---|";

        public static string StageRow(string name, List<RouteSim> sims)
        {
            var cells = new List<string>();
            for (int st = 1; st <= 5; st++)
            {
                List<int> w = StageWeeks(sims, st);
                cells.Add(w.Count == 0 ? "—" : $"第 {F(Median(w))} 週（{w.Count}/{sims.Count}）");
            }
            var stays = new List<string>();
            for (int st = 1; st <= 4; st++)
            {
                List<int> days = sims.Where(s => s.StageDay[st] >= 0 && s.StageDay[st + 1] >= 0).Select(s => s.StageDay[st + 1] - s.StageDay[st]).ToList();
                stays.Add(days.Count == 0 ? "—" : $"{F(Median(days))}／{days.Min()}");
            }
            return $"| {name} | {string.Join(" | ", cells)} | {string.Join("、", stays)} |";
        }

        /// <summary>每週的收入、支出、週末的錢包（中位數），和那一週碰到「錢不夠」的局數。</summary>
        public static string WeeklyMoney(string name, List<RouteSim> sims)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"**{name}**（{sims.Count} 個種子的中位數；錢包是那一週結束時）");
            sb.AppendLine();
            sb.AppendLine("| 週 | " + string.Join(" | ", Enumerable.Range(1, Weeks)) + " |");
            sb.AppendLine("|---|" + string.Concat(Enumerable.Repeat("---|", Weeks)));
            var weekly = sims.Select(s => s.Weekly(Weeks)).ToList();
            var wallets = sims.Select(s => WalletByWeek(s)).ToList();
            sb.AppendLine("| 收入 | " + string.Join(" | ", Enumerable.Range(1, Weeks).Select(w => Money(Median(weekly.Select(t => t[w].income))))) + " |");
            sb.AppendLine("| 支出 | " + string.Join(" | ", Enumerable.Range(1, Weeks).Select(w => Money(Median(weekly.Select(t => t[w].spent))))) + " |");
            sb.AppendLine("| 錢包 | " + string.Join(" | ", Enumerable.Range(1, Weeks).Select(w => Money(Median(wallets.Where(x => x[w] >= 0).Select(x => x[w])))))  + " |");
            sb.AppendLine("| 錢不夠的局 | " + string.Join(" | ", Enumerable.Range(1, Weeks).Select(w => sims.Count(s => s.Shortfalls.Any(x => x.day / 7 + 1 == w)).ToString())) + " |");
            return sb.ToString();
        }

        /// <summary>每一週結束時的錢包（照收支的紀錄從一開始的錢往下算；那一週還沒玩到是 -1）。</summary>
        public static int[] WalletByWeek(RouteSim s)
        {
            var result = new int[Weeks + 1];
            for (int i = 0; i <= Weeks; i++) result[i] = -1;
            int money = s.Story.Rules.startingMoney;
            int lastDay = s.Day;
            var byDay = s.Story.Ledger.GroupBy(r => r.day).ToDictionary(g => g.Key, g => g.Sum(r => r.amount));
            for (int day = 0; day <= Math.Min(lastDay, Weeks * 7 - 1); day++)
            {
                if (byDay.TryGetValue(day, out int delta)) money += delta;
                if (day % 7 == 6 || day == lastDay) result[day / 7 + 1] = money;
            }
            return result;
        }

        /// <summary>「想做的事錢不夠」是哪些事（全部的局加起來，最多的在前面）。</summary>
        public static string ShortfallSpread(List<RouteSim> sims)
        {
            var items = sims.SelectMany(s => s.Shortfalls.GroupBy(x => x.what).Select(g => g.Key)).GroupBy(x => x).OrderByDescending(g => g.Count());
            return string.Join("、", items.Take(12).Select(g => $"{g.Key}（{g.Count()} 局）"));
        }

        /// <summary>約會的分數分布（看門檻用）：每一次約會的總分 → 幾次。</summary>
        public static string ScoreSpread(List<RouteSim> sims)
        {
            var scores = sims.SelectMany(s => s.Story.Dates.Select(d => d.score)).GroupBy(x => x).OrderBy(g => g.Key);
            return string.Join("、", scores.Select(g => $"{g.Key} 分 {g.Count()}"));
        }

        /// <summary>每一局一行（看細節用）。</summary>
        public static string Lines(List<RouteSim> sims)
        {
            var sb = new StringBuilder();
            foreach (RouteSim s in sims)
            {
                string stages = string.Join("／", Enumerable.Range(1, 5).Select(st => s.StageDay[st] < 0 ? "-" : (s.StageDay[st] / 7 + 1).ToString()));
                sb.AppendLine($"  種子 {s.State.Seed}：{s.Ending}，階段的週 {stages}；約會 {s.DatesHad}（星期六 {s.SaturdayOutings}）普通 {s.Tiers[DateTier.Ordinary]} 開心 {s.Tiers[DateTier.Happy]} 難忘 {s.Tiers[DateTier.Unforgettable]}；" +
                    $"去處 {s.Story.VenuesVisited}；回憶 {s.Story.MemoryCount}（難忘 {s.Story.CountMemories(MemoryKind.Unforgettable)}、照片 {Photos(s)}、事件 {s.Story.CountMemories(MemoryKind.Event)}、日子 {s.Story.CountMemories(MemoryKind.Day)}、禮物 {s.Story.CountMemories(MemoryKind.Gift)}）；" +
                    $"知道 {s.Story.KnownCount}（深 {s.Story.KnownDeepCount}）；禮物 {s.GiftsGiven}；錢包 {s.Story.Money}；錢不夠 {s.ShortfallWeeks} 週；條件第一次到的週 " +
                    string.Join("、", Enumerable.Range(0, s.ConfessGateDay.Length).Select(i => $"{RouteSim.ConfessGateNames[i]} {(s.ConfessGateDay[i] < 0 ? "-" : (s.ConfessGateDay[i] / 7 + 1).ToString())}")) + $"；{Binding(s)}");
            }
            return sb.ToString();
        }

        public static void Write(string fileName, string text)
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, Encoding.UTF8);
        }

        // ---- 調數字用：把「名字=值」套到規則上（StoryRules 的欄位、里程碑的條件）----

        /// <summary>
        /// 一行改動，例如 <c>incomeOnTime=1000; confess.memories=10; first_date.facts=12; venue.cafe=1500; item*=1.5</c>。
        /// StoryRules 的欄位直接寫名字；里程碑的條件寫「請求 id.欄位」（沒有那個請求就加一筆）；價錢寫 venue.／activity.／item. 加 id，或 venue*=倍數。
        /// </summary>
        public static (StoryRules rules, PriceChanges prices) Apply(string changes)
        {
            var rules = new StoryRules();
            var prices = new PriceChanges();
            foreach (string raw in (changes ?? string.Empty).Split(';'))
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                int eq = part.IndexOf('=');
                if (eq < 0) throw new ArgumentException("看不懂：" + part);
                string key = part.Substring(0, eq).Trim(), value = part.Substring(eq + 1).Trim();
                if (key.EndsWith("*"))
                {
                    double scale = double.Parse(value, CultureInfo.InvariantCulture);
                    if (key == "venue*") prices.VenueScale = scale;
                    else if (key == "activity*") prices.ActivityScale = scale;
                    else if (key == "item*") prices.ItemScale = scale;
                    else throw new ArgumentException("看不懂：" + part);
                    continue;
                }
                if (key.StartsWith("venue.") || key.StartsWith("activity.") || key.StartsWith("item."))
                {
                    prices.Exact[key] = int.Parse(value, CultureInfo.InvariantCulture);
                    continue;
                }
                int dot = key.IndexOf('.');
                if (dot > 0)
                {
                    string request = key.Substring(0, dot), field = key.Substring(dot + 1);
                    MilestoneRequirement m = rules.Requirement(request);
                    if (m == null)
                    {
                        m = new MilestoneRequirement { requestId = request };
                        rules.milestones.Add(m);
                    }
                    FieldInfo f = typeof(MilestoneRequirement).GetField(field) ?? throw new ArgumentException("里程碑的條件沒有這個欄位：" + field);
                    f.SetValue(m, int.Parse(value, CultureInfo.InvariantCulture));
                    continue;
                }
                FieldInfo rf = typeof(StoryRules).GetField(key) ?? throw new ArgumentException("StoryRules 沒有這個欄位：" + key);
                if (rf.FieldType == typeof(int)) rf.SetValue(rules, int.Parse(value, CultureInfo.InvariantCulture));
                else if (rf.FieldType == typeof(double)) rf.SetValue(rules, double.Parse(value, CultureInfo.InvariantCulture));
                else if (rf.FieldType == typeof(bool)) rf.SetValue(rules, bool.Parse(value));
                else if (rf.FieldType == typeof(List<int>)) rf.SetValue(rules, value.Split(',').Select(x => int.Parse(x.Trim(), CultureInfo.InvariantCulture)).ToList());
                else throw new ArgumentException("這個欄位不能這樣改：" + key);
            }
            return (rules, prices);
        }
    }
}
