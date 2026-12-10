using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 飲料的種類表（吧台第二輪 A 段；設計 §2.7、§2.10）：<see cref="DrinkMenu"/>。
    /// id 不重複、每一種都有名稱、杯子、圖示、配方；「端上來的是不是點的那一種」照設計，現有的四個 id 和現在的 <c>DrinkTasting</c> 一樣。
    /// </summary>
    public class DrinkMenuTests
    {
        static readonly string[] ExpectedIds =
        {
            "espresso", "strada", "leva", "pour_over", "americano", "latte", "cappuccino", "hot_cocoa", "iced_latte", "iced_americano",
        };

        [Test]
        public void Ids_AreTheDesignedOnes_Unique_AndEachHasANameCupIconAndRecipe()
        {
            var ids = new List<string>();
            foreach (DrinkMenuEntry e in DrinkMenu.All) ids.Add(e.Id);
            CollectionAssert.AllItemsAreUnique(ids);
            CollectionAssert.AreEquivalent(ExpectedIds, ids);

            var milk = new MilkSettings();
            var coffee = new CoffeeSettings();
            foreach (DrinkMenuEntry e in DrinkMenu.All)
            {
                Assert.IsTrue(Regex.IsMatch(e.Name, @"[一-鿿]"), $"{e.Id} 的名稱要是中文：{e.Name}");
                Assert.IsNotEmpty(e.ShortName, e.Id);
                Assert.IsNotEmpty(e.Icon, $"{e.Id} 要有圖示的代號");
                Assert.IsNotEmpty(e.KindName, e.Id);
                Assert.IsTrue(Enum.IsDefined(typeof(CupKind), e.Cup), e.Id);
                Assert.AreEqual(e.Name, DrinkMenu.Name(e.Id));
                Assert.AreEqual(e.Icon, DrinkMenu.Icon(e.Id));
                Assert.AreEqual(e.Cup, DrinkMenu.CupFor(e.Id));
                Assert.IsTrue(DrinkMenu.Exists(e.Id));

                DrinkRecipe r = DrinkMenu.Recipe(e.Id, milk, coffee);
                Assert.IsNotNull(r, $"{e.Id} 要有配方");
                float total = r.EspressoG + r.PourOverWaterG + r.HotWaterG + r.ColdWaterG + r.SteamedMilkG + r.ColdMilkG + r.CocoaG + r.IceG;
                Assert.Greater(total, 0f, $"{e.Id} 的配方是空的");
                Assert.AreEqual(DrinkMenu.UsesSteamedMilk(e.Id), r.SteamedMilkG > 0f, $"{e.Id}：要不要打奶泡");
                Assert.AreEqual(DrinkMenu.UsesSteamedMilk(e.Id), r.Milk != null, e.Id);
            }
        }

        [Test]
        public void CupsAndNames_FollowTheDesignTable()
        {
            Assert.AreEqual(CupKind.EspressoCup, DrinkMenu.CupFor(DrinkMenu.Espresso));
            Assert.AreEqual(CupKind.EspressoCup, DrinkMenu.CupFor(DrinkMenu.Leva));
            Assert.AreEqual(CupKind.Mug, DrinkMenu.CupFor(DrinkMenu.PourOver));
            Assert.AreEqual(CupKind.Mug, DrinkMenu.CupFor(DrinkMenu.Americano));
            Assert.AreEqual(CupKind.LatteCup, DrinkMenu.CupFor(DrinkMenu.Latte));
            Assert.AreEqual(CupKind.CappuccinoCup, DrinkMenu.CupFor(DrinkMenu.Cappuccino));
            Assert.AreEqual(CupKind.Mug, DrinkMenu.CupFor(DrinkMenu.HotCocoa));
            Assert.AreEqual(CupKind.Glass, DrinkMenu.CupFor(DrinkMenu.IcedLatte));
            Assert.AreEqual(CupKind.Glass, DrinkMenu.CupFor(DrinkMenu.IcedAmericano));
            Assert.AreEqual("拿鐵", DrinkMenu.Name(DrinkMenu.Latte));
            Assert.AreEqual("熱可可", DrinkMenu.Name(DrinkMenu.HotCocoa));
            Assert.AreEqual("手沖", DrinkMenu.ShortName(DrinkMenu.PourOver), "現在的點單提示說「一杯手沖」");
            Assert.AreEqual("義式", DrinkMenu.ShortName(DrinkMenu.Espresso), "現在的點單提示說「一杯義式」");
            // 不認得的 id：名稱原樣、不畫圖示、不會出錯
            Assert.AreEqual("hot_coco", DrinkMenu.Name("hot_coco"));
            Assert.AreEqual(string.Empty, DrinkMenu.Icon("hot_coco"));
            Assert.IsFalse(DrinkMenu.Exists("hot_coco"));
            Assert.IsFalse(DrinkMenu.Exists(DrinkMenu.Other), "「其他」不能點");
            Assert.AreEqual(DrinkMenu.OtherName, DrinkMenu.Name(DrinkMenu.Other));
            Assert.IsNull(DrinkMenu.Get(null));
        }

        [Test]
        public void Recipes_ComeFromTheSettings()
        {
            var milk = new MilkSettings();
            var coffee = new CoffeeSettings();
            DrinkRecipe latte = DrinkMenu.Recipe(DrinkMenu.Latte, milk, coffee);
            Assert.AreEqual(coffee.espressoYieldG, latte.EspressoG);
            Assert.AreEqual(200f, latte.SteamedMilkG);
            Assert.AreSame(milk.latte, latte.Milk);
            Assert.AreEqual(140f, DrinkMenu.Recipe(DrinkMenu.Americano, milk, coffee).HotWaterG);
            DrinkRecipe cocoa = DrinkMenu.Recipe(DrinkMenu.HotCocoa, milk, coffee);
            Assert.AreEqual(20f, cocoa.CocoaG, "兩匙");
            Assert.AreEqual(20f, cocoa.HotWaterG, "攪糊的熱水");
            Assert.AreEqual(220f, cocoa.SteamedMilkG);
            DrinkRecipe iced = DrinkMenu.Recipe(DrinkMenu.IcedLatte, milk, coffee);
            Assert.AreEqual(120f, iced.IceG);
            Assert.AreEqual(150f, iced.ColdMilkG);
            Assert.AreEqual(0f, iced.SteamedMilkG);
            // 使用者改設定，配方跟著改
            milk.americanoWaterG = 180f;
            coffee.espressoYieldG = 40f;
            DrinkRecipe changed = DrinkMenu.Recipe(DrinkMenu.Americano, milk, coffee);
            Assert.AreEqual(180f, changed.HotWaterG);
            Assert.AreEqual(40f, changed.EspressoG);
            Assert.IsNull(DrinkMenu.Recipe("hot_coco", milk, coffee));
        }

        [Test]
        public void DrinkKind_ExistingValuesUnchanged_AndKindNamesAreTheOnesToAdd()
        {
            Assert.AreEqual(0, (int)DrinkKind.Espresso, "現有的數值不變");
            Assert.AreEqual(1, (int)DrinkKind.PourOver, "現有的數值不變");
            Assert.AreEqual(DrinkMenu.Espresso, DrinkMenu.IdForKind(DrinkKind.Espresso), "指定機器的那兩列不算");
            Assert.AreEqual(DrinkMenu.PourOver, DrinkMenu.IdForKind(DrinkKind.PourOver));
            // 之後要加到 DrinkKind 的名稱（照設計的順序）
            var toAdd = new List<string>();
            foreach (DrinkMenuEntry e in DrinkMenu.All)
                if (!Enum.IsDefined(typeof(DrinkKind), e.KindName) && !toAdd.Contains(e.KindName)) toAdd.Add(e.KindName);
            if (!Enum.IsDefined(typeof(DrinkKind), DrinkMenu.OtherKindName)) toAdd.Add(DrinkMenu.OtherKindName);
            var designed = new[] { "Americano", "Latte", "Cappuccino", "HotCocoa", "IcedLatte", "IcedAmericano", "Other" };
            // 下一段加完之後 toAdd 會是空的；加到一半時剩下的要照設計的順序
            var remaining = new List<string>();
            foreach (string name in designed)
                if (!Enum.IsDefined(typeof(DrinkKind), name)) remaining.Add(name);
            CollectionAssert.AreEqual(remaining, toAdd);
            foreach (string name in designed)
                Assert.IsNotEmpty(DrinkMenu.IdForKindName(name), name);
            Assert.AreEqual(DrinkMenu.Latte, DrinkMenu.IdForKindName("Latte"));
            Assert.AreEqual(DrinkMenu.Other, DrinkMenu.IdForKindName("Other"));
            Assert.AreEqual(string.Empty, DrinkMenu.IdForKindName("Mocha"));
        }

        // ---- 端上來的是不是點的那一種 ----

        /// <summary>【自動測試】現在的 <c>DrinkTasting.IsWhatSheWanted</c>（Runtime/Barista/DrinkTasting.cs 第 61–72 行，2026-12-10 抄來對照）。</summary>
        static bool DrinkTastingToday(DrinkResult result, string source, string wanted)
        {
            if (result == null) return false;
            switch (wanted)
            {
                case "espresso": return result.Kind == DrinkKind.Espresso;
                case "pour_over": return result.Kind == DrinkKind.PourOver;
                case "strada":
                case "leva": return result.Kind == DrinkKind.Espresso && source == wanted;
                default: return true;
            }
        }

        static DrinkResult Result(DrinkKind kind) => new DrinkResult(kind, DrinkGrade.Great, DrinkTaste.Balanced, DrinkNotes.None, 18f, 36f, 28f, 1f);

        [Test]
        public void Matches_TheExistingFourIds_BehaveLikeDrinkTastingToday()
        {
            var results = new[] { null, Result(DrinkKind.Espresso), Result(DrinkKind.PourOver) };
            var sources = new[] { "", "strada", "leva", "pour_over", null };
            var wanted = new[] { "", null, "espresso", "pour_over", "strada", "leva", "something_new" };
            int checkedCases = 0;
            foreach (DrinkResult r in results)
            foreach (string source in sources)
            foreach (string w in wanted)
            {
                bool today = DrinkTastingToday(r, source, w);
                bool menu = DrinkMenu.Matches(r, source, w);
                Assert.AreEqual(today, menu, $"結果 {r?.Kind.ToString() ?? "沒有"}、{source ?? "null"} 做的、點 {w ?? "null"}");
                checkedCases++;
            }
            Assert.AreEqual(3 * 5 * 7, checkedCases);
        }

        [Test]
        public void Matches_FollowTheDesign()
        {
            // 點 strada 端 leva 做的濃縮：不算；點義式：哪一台都算
            Assert.IsFalse(DrinkMenu.Matches(DrinkMenu.Espresso, DrinkMenu.Leva, DrinkMenu.Strada));
            Assert.IsTrue(DrinkMenu.Matches(DrinkMenu.Espresso, DrinkMenu.Strada, DrinkMenu.Strada));
            Assert.IsTrue(DrinkMenu.Matches(DrinkMenu.Espresso, DrinkMenu.Leva, DrinkMenu.Espresso));
            // 點拿鐵端卡布、點卡布端拿鐵：不算（她會說「咦，我點的是拿鐵……不過這杯我也想喝」）
            Assert.IsFalse(DrinkMenu.Matches(DrinkMenu.Cappuccino, DrinkMenu.Strada, DrinkMenu.Latte));
            Assert.IsFalse(DrinkMenu.Matches(DrinkMenu.Latte, DrinkMenu.Strada, DrinkMenu.Cappuccino));
            Assert.IsTrue(DrinkMenu.Matches(DrinkMenu.Latte, DrinkMenu.Leva, DrinkMenu.Latte), "拿鐵不管哪一台做的");
            // 點義式端美式、點熱可可端熱牛奶：不算
            Assert.IsFalse(DrinkMenu.Matches(DrinkMenu.Americano, DrinkMenu.Strada, DrinkMenu.Espresso));
            Assert.IsFalse(DrinkMenu.Matches(DrinkMenu.Other, "", DrinkMenu.HotCocoa));
            Assert.IsTrue(DrinkMenu.Matches(DrinkMenu.HotCocoa, "", DrinkMenu.HotCocoa));
            Assert.IsFalse(DrinkMenu.Matches(DrinkMenu.IcedLatte, DrinkMenu.Strada, DrinkMenu.Latte), "冰拿鐵不是拿鐵");
            // 沒點：什麼都算；端上來的是空的：不算
            Assert.IsTrue(DrinkMenu.Matches(DrinkMenu.Other, "", ""));
            Assert.IsFalse(DrinkMenu.Matches("", "", ""));
            Assert.IsFalse(DrinkMenu.Matches((string)null, "", DrinkMenu.Latte));
            // 指定機器的 id 當作端上來的 id 也可以（source 沒填）
            Assert.IsTrue(DrinkMenu.Matches(DrinkMenu.Leva, "", DrinkMenu.Leva));
            Assert.IsFalse(DrinkMenu.Matches(DrinkMenu.Leva, "", DrinkMenu.Strada));
        }
    }
}
