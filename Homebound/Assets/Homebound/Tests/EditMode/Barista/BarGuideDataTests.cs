using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Barista;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 順序指引的資料（第八批 bar1，使用者第 1 點）：步驟是資料、不是寫死在程式裡。
    /// 資料檔讀得懂、每個條件和目標的名稱程式都認得、三種做法都在；寫錯名稱抓得到；兩步對調，讀出來的順序跟著變。
    /// （「照著畫面上的順序真的做得出來」在 PlayMode 的 BarGuidePlayTests、VR 的 VrBarGuideTests。）
    /// </summary>
    public class BarGuideDataTests
    {
        const string FilePath = "Assets/Homebound/Content/Barista/Resources/Barista/guide.json";

        static string ReadFile() => File.ReadAllText(FilePath, Encoding.UTF8);

        [Test]
        public void DataFile_IsUtf8WithoutBom_OneTopLevelObject_AndValid()
        {
            byte[] bytes = File.ReadAllBytes(FilePath);
            Assert.IsFalse(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "UTF-8 沒有 BOM");
            string text = ReadFile().Trim();
            Assert.IsTrue(text.StartsWith("{") && text.EndsWith("}"), "最外層是一個物件");
            BarGuideData data = BarGuideData.Parse(text, out string error);
            Assert.IsNotNull(data, error);
            CollectionAssert.IsEmpty(data.Validate(), "資料檔沒有問題");
            var loaded = BarGuideData.Load(out string loadError);
            Assert.IsNotNull(loaded, "從 Resources 讀得到：" + loadError);
        }

        [Test]
        public void ThreeRecipes_PourOverStradaLeva_WithTheUsersSteps()
        {
            BarGuideData data = BarGuideData.Parse(ReadFile(), out _);
            BarRecipe pour = data.Find("pour_over"), strada = data.Find("strada"), leva = data.Find("leva");
            Assert.IsNotNull(pour);
            Assert.IsNotNull(strada);
            Assert.IsNotNull(leva);
            Assert.AreEqual(DrinkSources.Strada, strada.machine);
            Assert.AreEqual(DrinkSources.Leva, leva.machine);
            Assert.AreEqual(string.Empty, pour.machine);
            // 使用者說的：先折濾紙再放濾紙、接粉杯夾在出粉口、沖完丟濾紙；敲掉粉餅之後用毛巾擦粉碗
            Assert.Less(pour.IndexOf("fold_filter"), pour.IndexOf("place_filter"), "先折、再放");
            Assert.Less(pour.IndexOf("place_filter"), pour.IndexOf("dose_dripper"), "放好濾紙才倒粉");
            Assert.Less(pour.IndexOf("clamp_catch_cup"), pour.IndexOf("grind"), "接粉杯夾好才磨");
            Assert.AreEqual(pour.steps.Length - 1, pour.IndexOf("discard_filter"), "最後一步是丟濾紙");
            foreach (BarRecipe espresso in new[] { strada, leva })
            {
                Assert.AreEqual(espresso.IndexOf("knock_puck") + 1, espresso.IndexOf("wipe_basket"), $"{espresso.id}：敲掉粉餅的下一步是擦粉碗");
                Assert.Less(espresso.IndexOf("wipe_basket"), espresso.IndexOf("grind_dose"), $"{espresso.id}：擦好才接粉");
                Assert.IsTrue(espresso.steps.Last().optional, $"{espresso.id}：最後的收拾可以跳過");
            }
            // 「請確認」而且現在沒有的步驟（沖濕濾紙、搖平粉面、佈粉、擦粉碗邊緣、沖一下沖煮頭、沖濾杯）先不加
            foreach (string notYet in new[] { "rinse_filter", "level_bed", "distribute", "clean_rim", "flush_group", "rinse_dripper", "knock_spout" })
                foreach (BarRecipe r in data.recipes)
                    Assert.AreEqual(-1, r.IndexOf(notYet), $"{r.id} 不應該有 {notYet}（等使用者確認）");
            // 每一步都有說明、桌面和 VR 的「怎麼做」
            foreach (BarRecipe r in data.recipes)
                foreach (BarStep s in r.steps)
                {
                    Assert.IsNotEmpty(s.text, $"{r.id}/{s.id}");
                    Assert.IsNotEmpty(s.desktop, $"{r.id}/{s.id} 的桌面說明");
                    Assert.IsNotEmpty(s.vr, $"{r.id}/{s.id} 的 VR 說明");
                }
        }

        [Test]
        public void UnknownConditionOrTarget_IsCaught_WithTheStepName()
        {
            string json = ReadFile().Replace("\"done\": \"grind_set\"", "\"done\": \"grind_is_set\"");
            BarGuideData data = BarGuideData.Parse(json, out string error);
            Assert.IsNotNull(data, error);
            var problems = data.Validate();
            Assert.IsTrue(problems.Any(p => p.Contains("set_grind") && p.Contains("grind_is_set")), string.Join("\n", problems));
            string chain = ReadFile().Replace("\"target\": \"portafilter>towel\"", "\"target\": \"portafilter>tea_towel\"");
            var chainProblems = BarGuideData.Parse(chain, out _).Validate();
            Assert.IsTrue(chainProblems.Any(p => p.Contains("tea_towel")), "鏈裡不認得的目標也抓得到：" + string.Join("\n", chainProblems));
            Assert.IsNull(BarGuideData.Parse("這不是 JSON", out string bad));
            Assert.IsNotEmpty(bad);
        }

        [Test]
        public void SwappingTwoLines_SwapsTheOrder()
        {
            string original = ReadFile();
            string[] lines = original.Split('\n');
            int fold = System.Array.FindIndex(lines, l => l.Contains("\"id\": \"fold_filter\""));
            int place = System.Array.FindIndex(lines, l => l.Contains("\"id\": \"place_filter\""));
            Assert.Greater(fold, 0);
            Assert.AreEqual(fold + 1, place);
            (lines[fold], lines[place]) = (lines[place], lines[fold]);
            BarGuideData swapped = BarGuideData.Parse(string.Join("\n", lines), out string error);
            Assert.IsNotNull(swapped, error);
            BarRecipe pour = swapped.Find("pour_over");
            Assert.AreEqual("place_filter", pour.steps[0].id, "改一行就改順序");
            Assert.AreEqual("fold_filter", pour.steps[1].id);
            CollectionAssert.IsEmpty(swapped.Validate(), "對調之後資料照樣是對的");
        }

        [Test]
        public void EveryConditionTheDataUses_IsDefined_AndEveryDefinedTargetHasAName()
        {
            BarGuideData data = BarGuideData.Parse(ReadFile(), out _);
            foreach (BarRecipe r in data.recipes)
                foreach (BarStep s in r.steps)
                {
                    Assert.IsTrue(BarGuideConditions.IsKnown(s.done), $"{r.id}/{s.id}：{s.done}");
                    Assert.IsTrue(BarGuideConditions.IsKnownTarget(s.target), $"{r.id}/{s.id}：{s.target}");
                    Assert.AreNotEqual(s.done, s.skipWhen, $"{r.id}/{s.id}：skipWhen 不能和 done 一樣");
                }
            Assert.IsFalse(BarGuideConditions.IsKnown("no_such_thing"));
            Assert.IsFalse(BarGuideConditions.IsKnownTarget("bean_cup>no_such_thing"));
            Assert.IsTrue(BarGuideConditions.IsKnownTarget("bean_cup>hopper"));
        }
    }
}
