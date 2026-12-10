using System;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 杯子裡的成分 → 是哪一種飲品、等級（吧台第二輪 A 段；設計 §2.7、§2.3 的評分表）：<see cref="DrinkBuild"/>、<see cref="CupContents"/>。
    /// 設計 §2.7 的每一條規則各一個測試，加上奇怪的組合（只有牛奶、只有熱水、冰塊加熱牛奶…）都有合理的結果、不會出錯。
    /// 濃縮、手沖的結果是直接造出來的【自動測試】（它們自己的規則在 CoffeeRulesTests）。
    /// </summary>
    public class DrinkBuildTests
    {
        static MilkSettings Settings() => new MilkSettings();

        static DrinkResult Shot(DrinkGrade grade, DrinkTaste taste = DrinkTaste.Balanced, DrinkNotes notes = DrinkNotes.None)
            => new DrinkResult(DrinkKind.Espresso, grade, taste, notes, 18f, 36f, 28f, 1f);

        static DrinkResult PourOverResult(DrinkGrade grade) => new DrinkResult(DrinkKind.PourOver, grade, DrinkTaste.Balanced, DrinkNotes.None, 15f, 240f, 165f, 1f);

        static CupContents Cup(CupKind kind, MilkSettings s) => new CupContents(kind, DrinkMenu.DefaultCapacityG(kind, s));

        static void AddShot(CupContents c, DrinkGrade grade = DrinkGrade.Great, string source = DrinkMenu.Strada)
        {
            c.AddEspresso(36f);
            c.SetEspresso(Shot(grade), source);
        }

        /// <summary>把奶缸裡的牛奶一點一點倒進杯子，倒到杯子 fill 成滿（或奶缸倒完）。</summary>
        static void PourUntil(CupContents c, MilkSteam m, MilkSettings s, float fill)
        {
            for (int i = 0; i < 1000 && m.MilkG > 0f && c.VolumeMl(s) < fill * c.CapacityG; i++)
                c.AddMilk(m.Pour(1f));
        }

        static BuiltDrink Latte(MilkSettings s, DrinkGrade shot, float stopC = 60f)
        {
            CupContents c = Cup(CupKind.LatteCup, s);
            AddShot(c, shot);
            MilkSteam m = MilkScript.Standard(s, s.latte.pitcherLineG, 3f, stopC);
            c.AddMilk(m.Pour(m.MilkG));
            return DrinkBuild.Evaluate(c, s);
        }

        // ---- 設計 §2.7 的規則 ----

        [Test]
        public void EspressoAlone_IsEspresso_AndKeepsItsOwnResult()
        {
            MilkSettings s = Settings();
            CupContents c = Cup(CupKind.EspressoCup, s);
            c.AddEspresso(36f);
            c.SetEspresso(Shot(DrinkGrade.Good, DrinkTaste.Sour, DrinkNotes.TooFast), DrinkMenu.Leva);
            BuiltDrink d = DrinkBuild.Evaluate(c, s);
            Assert.AreEqual(DrinkMenu.Espresso, d.Id, d.ToString());
            Assert.AreEqual(DrinkGrade.Good, d.Grade, "照濃縮自己的等級");
            Assert.AreEqual(DrinkTaste.Sour, d.Taste);
            Assert.IsTrue(d.Has(DrinkNotes.TooFast));
            Assert.AreEqual(DrinkMenu.Leva, d.Source);
            Assert.AreEqual("Espresso", d.KindName);
            Assert.IsTrue(DrinkMenu.Matches(d, DrinkMenu.Leva));
            Assert.IsFalse(DrinkMenu.Matches(d, DrinkMenu.Strada));
        }

        [Test]
        public void PourOver_IsPourOver_EvenWithALittleHotWater()
        {
            MilkSettings s = Settings();
            CupContents c = Cup(CupKind.Mug, s);
            c.AddPourOver(205f);
            c.SetPourOver(PourOverResult(DrinkGrade.Great));
            Assert.AreEqual(DrinkMenu.PourOver, DrinkBuild.Classify(c, s));
            c.AddHotWater(20f);
            BuiltDrink d = DrinkBuild.Evaluate(c, s);
            Assert.AreEqual(DrinkMenu.PourOver, d.Id);
            Assert.AreEqual(DrinkGrade.Great, d.Grade);
        }

        [Test]
        public void EspressoPlusHotWater_60gOrMore_IsAmericano()
        {
            MilkSettings s = Settings();
            CupContents c = Cup(CupKind.Mug, s);
            c.AddHotWater(s.americanoWaterG);
            AddShot(c);
            BuiltDrink d = DrinkBuild.Evaluate(c, s);
            Assert.AreEqual(DrinkMenu.Americano, d.Id, d.ToString());
            Assert.AreEqual(DrinkGrade.Great, d.Grade, d.ToString());

            CupContents little = Cup(CupKind.Mug, s);
            AddShot(little);
            little.AddHotWater(s.americanoMinWaterG - 1f);
            Assert.AreEqual(DrinkMenu.Espresso, DrinkBuild.Classify(little, s), "熱水不到 60 g 還是濃縮");
            little.AddHotWater(1f);
            Assert.AreEqual(DrinkMenu.Americano, DrinkBuild.Classify(little, s));
        }

        [Test]
        public void EspressoPlusSteamedMilk_InALatteCup_IsAGreatLatte()
        {
            MilkSettings s = Settings();
            BuiltDrink d = Latte(s, DrinkGrade.Great);
            Assert.AreEqual(DrinkMenu.Latte, d.Id, d.ToString());
            Assert.AreEqual(DrinkGrade.Great, d.Grade, d.ToString());
            Assert.That(d.FillRatio, Is.InRange(s.fillGreatMin, 1f), "一缸 200 g 倒進拿鐵杯：九成到滿");
            Assert.IsNotNull(d.Milk);
            Assert.IsTrue(d.Has(MilkNotes.SilkyFoam), d.ToString());
            Assert.AreEqual("Latte", d.KindName);
        }

        [Test]
        public void EspressoPlusSteamedMilk_InACappuccinoCup_IsCappuccino_OtherCupsAreLatte()
        {
            MilkSettings s = Settings();
            CupContents c = Cup(CupKind.CappuccinoCup, s);
            AddShot(c);
            MilkSteam m = MilkScript.Standard(s, s.cappuccino.pitcherLineG, 5f, 60f);
            PourUntil(c, m, s, 0.97f);
            BuiltDrink d = DrinkBuild.Evaluate(c, s);
            Assert.AreEqual(DrinkMenu.Cappuccino, d.Id, d.ToString());
            Assert.AreEqual(DrinkGrade.Great, d.Grade, d.ToString());
            Assert.Greater(m.MilkG, 0f, "刻線的量倒不完：卡布杯小，剩下的留在奶缸");

            foreach (CupKind other in new[] { CupKind.Mug, CupKind.EspressoCup, CupKind.Glass })
            {
                CupContents o = Cup(other, s);
                AddShot(o);
                o.AddMilk(MilkScript.Standard(s, 100f, 2f, 60f).Pour(100f));
                Assert.AreEqual(DrinkMenu.Latte, DrinkBuild.Classify(o, s), $"{other}：卡布杯以外都是拿鐵");
            }
        }

        [Test]
        public void CocoaPasteAndSteamedMilk_IsHotCocoa()
        {
            MilkSettings s = Settings();
            BuiltDrink d = Cocoa(s, scoops: 2, stirTurns: 8f);
            Assert.AreEqual(DrinkMenu.HotCocoa, d.Id, d.ToString());
            Assert.AreEqual(DrinkGrade.Great, d.Grade, d.ToString());
            Assert.AreEqual(DrinkTaste.Balanced, d.Taste);
            Assert.IsNull(d.Coffee);

            BuiltDrink lumpy = Cocoa(s, scoops: 2, stirTurns: 1f);
            Assert.IsTrue(lumpy.Has(MilkNotes.Lumpy), lumpy.ToString());
            Assert.AreEqual(DrinkGrade.Poor, lumpy.Grade, "沒攪開：可惜（她：底下有一點粉沒有化開）");

            BuiltDrink weak = Cocoa(s, scoops: 1, stirTurns: 8f);
            Assert.IsTrue(weak.Has(MilkNotes.Watery), "一匙：太淡　" + weak);
            Assert.AreEqual(DrinkGrade.Good, weak.Grade, weak.ToString());

            BuiltDrink sweet = Cocoa(s, scoops: 4, stirTurns: 8f);
            Assert.IsTrue(sweet.Has(MilkNotes.TooSweet), sweet.ToString());
            Assert.AreEqual(DrinkGrade.Poor, sweet.Grade, sweet.ToString());
        }

        static BuiltDrink Cocoa(MilkSettings s, int scoops, float stirTurns)
        {
            CupContents c = Cup(CupKind.Mug, s);
            c.AddCocoa(scoops * s.cocoaScoopG);
            c.AddHotWater(s.cocoaPasteWaterG);
            c.Stir(stirTurns);
            MilkSteam m = MilkScript.Standard(s, s.hotCocoa.pitcherLineG, 1.5f, 63f);
            PourUntil(c, m, s, 0.97f);
            return DrinkBuild.Evaluate(c, s);
        }

        [Test]
        public void IceColdMilkAndEspresso_IsIcedLatte_IceWaterAndEspresso_IsIcedAmericano()
        {
            MilkSettings s = Settings();
            CupContents latte = Cup(CupKind.Glass, s);
            latte.AddIce(s.iceScoopG);
            latte.AddMilk(MilkPour.Cold(s.icedLatteMilkG, s.fridgeTempC));
            AddShot(latte);
            BuiltDrink d = DrinkBuild.Evaluate(latte, s);
            Assert.AreEqual(DrinkMenu.IcedLatte, d.Id, d.ToString());
            Assert.AreEqual(DrinkGrade.Great, d.Grade, d.ToString());
            Assert.IsNull(d.Milk, "冰拿鐵的牛奶不用打，不評奶泡");

            CupContents americano = Cup(CupKind.Glass, s);
            americano.AddIce(s.iceScoopG);
            americano.AddColdWater(s.icedAmericanoWaterG);
            AddShot(americano, DrinkGrade.Good);
            BuiltDrink a = DrinkBuild.Evaluate(americano, s);
            Assert.AreEqual(DrinkMenu.IcedAmericano, a.Id, a.ToString());
            Assert.AreEqual(DrinkGrade.Good, a.Grade, "照濃縮的等級");
        }

        // ---- 奇怪的組合：合理的結果、不會出錯 ----

        [Test]
        public void OnlyMilk_OnlyHotWater_AndOtherOddCups_AreOther()
        {
            MilkSettings s = Settings();
            CupContents milkOnly = Cup(CupKind.LatteCup, s);
            milkOnly.AddMilk(MilkScript.Standard(s, 200f, 3f, 60f).Pour(200f));
            BuiltDrink hotMilk = DrinkBuild.Evaluate(milkOnly, s);
            Assert.AreEqual(DrinkMenu.Other, hotMilk.Id, "只有牛奶（客人：這杯是熱牛奶？）");
            Assert.AreEqual(DrinkGrade.Poor, hotMilk.Grade);
            Assert.AreEqual("Other", hotMilk.KindName);
            Assert.AreEqual(DrinkMenu.OtherName, hotMilk.Name);

            Assert.AreEqual(DrinkMenu.Other, Classify(s, CupKind.Mug, c => c.AddHotWater(200f)), "只有熱水");
            Assert.AreEqual(DrinkMenu.Other, Classify(s, CupKind.Glass, c => c.AddIce(120f)), "只有冰塊");
            Assert.AreEqual(DrinkMenu.Other, Classify(s, CupKind.Mug, c => c.AddCocoa(20f)), "只有可可粉");
            Assert.AreEqual(DrinkMenu.Other, Classify(s, CupKind.Mug, c => { c.AddCocoa(20f); c.AddHotWater(200f); c.Stir(10f); }), "用水泡的可可");
            Assert.AreEqual(DrinkMenu.Other, Classify(s, CupKind.Glass, c => { c.AddIce(120f); c.AddMilk(MilkScript.Standard(s, 150f, 2f, 60f).Pour(150f)); }), "冰塊加熱牛奶（沒有濃縮）");
            Assert.AreEqual(DrinkMenu.Other, Classify(s, CupKind.Mug, c => { c.AddPourOver(200f); c.AddMilk(MilkPour.Cold(50f, 4f)); }), "手沖加牛奶");
            Assert.AreEqual(DrinkMenu.Other, Classify(s, CupKind.Mug, c => { AddShot(c); c.AddCocoa(20f); c.Stir(8f); c.AddMilk(MilkScript.Standard(s, 200f, 2f, 60f).Pour(200f)); }), "摩卡不在表上");
            Assert.AreEqual(DrinkMenu.Other, Classify(s, CupKind.Mug, c => c.AddColdWater(200f)), "只有冷水");
            Assert.AreEqual(string.Empty, Classify(s, CupKind.Mug, c => { }), "空杯");
            Assert.AreEqual(string.Empty, Classify(s, CupKind.Mug, c => c.AddMilk(MilkPour.Cold(1f, 4f))), "滴到一點點還是空杯");
            Assert.IsTrue(DrinkBuild.Evaluate(Cup(CupKind.Mug, s), s).IsEmpty);
        }

        static string Classify(MilkSettings s, CupKind cup, Action<CupContents> fill)
        {
            CupContents c = Cup(cup, s);
            fill(c);
            BuiltDrink d = null;
            Assert.DoesNotThrow(() => d = DrinkBuild.Evaluate(c, s));
            Assert.AreEqual(DrinkBuild.Classify(c, s), d.Id);
            return d.Id;
        }

        [Test]
        public void IceWithHotMilkAndEspresso_IsAWateryIcedLatte()
        {
            MilkSettings s = Settings();
            CupContents c = Cup(CupKind.Glass, s);
            c.AddIce(s.iceScoopG);
            c.AddMilk(MilkScript.Standard(s, 150f, 2f, 60f).Pour(150f));
            AddShot(c);
            BuiltDrink d = DrinkBuild.Evaluate(c, s);
            Assert.AreEqual(DrinkMenu.IcedLatte, d.Id);
            Assert.IsTrue(d.Has(MilkNotes.Watery), "熱牛奶倒在冰塊上：冰化掉了　" + d);
            Assert.AreEqual(DrinkGrade.Good, d.Grade);

            CupContents hotWater = Cup(CupKind.Glass, s);
            hotWater.AddIce(s.iceScoopG);
            hotWater.AddHotWater(120f);
            AddShot(hotWater);
            BuiltDrink h = DrinkBuild.Evaluate(hotWater, s);
            Assert.AreEqual(DrinkMenu.IcedAmericano, h.Id);
            Assert.IsTrue(h.Has(MilkNotes.Watery), h.ToString());
        }

        [Test]
        public void EspressoWithColdMilk_NoIce_IsAColdLatte()
        {
            MilkSettings s = Settings();
            CupContents c = Cup(CupKind.LatteCup, s);
            AddShot(c);
            c.AddMilk(MilkPour.Cold(200f, s.fridgeTempC));
            BuiltDrink d = DrinkBuild.Evaluate(c, s);
            Assert.AreEqual(DrinkMenu.Latte, d.Id);
            Assert.IsTrue(d.Has(MilkNotes.NotHot), d.ToString());
            Assert.IsTrue(d.Has(MilkNotes.ThinFoam), d.ToString());
            Assert.AreEqual(DrinkGrade.Poor, d.Grade);
        }

        [Test]
        public void PouringTooLittle_OrOverflowing_IsCalledOut()
        {
            MilkSettings s = Settings();
            CupContents half = Cup(CupKind.LatteCup, s);
            AddShot(half);
            MilkSteam m = MilkScript.Standard(s, 200f, 3f, 60f);
            PourUntil(half, m, s, 0.8f);
            BuiltDrink d = DrinkBuild.Evaluate(half, s);
            Assert.IsTrue(d.Has(MilkNotes.CupShort), d.ToString());
            Assert.AreEqual(DrinkGrade.Good, d.Grade, "八成滿：不錯");

            CupContents low = Cup(CupKind.LatteCup, s);
            AddShot(low);
            PourUntil(low, MilkScript.Standard(s, 200f, 3f, 60f), s, 0.5f);
            Assert.AreEqual(DrinkGrade.Poor, DrinkBuild.Evaluate(low, s).Grade, "半杯：可惜");

            CupContents over = Cup(CupKind.CappuccinoCup, s);
            AddShot(over);
            over.AddMilk(MilkScript.Standard(s, s.latte.pitcherLineG, 5f, 60f).Pour(500f));
            BuiltDrink o = DrinkBuild.Evaluate(over, s);
            Assert.AreEqual(DrinkMenu.Cappuccino, o.Id);
            Assert.IsTrue(o.Has(MilkNotes.CupOverflow), o.ToString());
            Assert.AreEqual(DrinkGrade.Poor, o.Grade, "滿出來：可惜");
        }

        [Test]
        public void SprayedMilk_CarriesItsNotesIntoTheCup()
        {
            MilkSettings s = Settings();
            var m = new MilkSteam(s, 200f);
            MilkScript.Run(m, MilkScript.Dt, 10f, 1f, -3f);
            MilkScript.RollUntil(m, MilkScript.Dt, 60f);
            CupContents c = Cup(CupKind.LatteCup, s);
            AddShot(c);
            PourUntil(c, m, s, 0.95f);
            BuiltDrink d = DrinkBuild.Evaluate(c, s);
            Assert.AreEqual(DrinkMenu.Latte, d.Id);
            Assert.IsTrue(d.Has(MilkNotes.CoarseFoam), d.ToString());
            Assert.IsTrue(d.Has(MilkNotes.MilkSpilled), d.ToString());
            Assert.AreEqual(DrinkGrade.Poor, d.Grade);
        }

        // ---- 等級：濃縮和牛奶取低的，或比較寬鬆的平均 ----

        [Test]
        public void MilkDrinkGrade_IsTheLowerOfEspressoAndMilk()
        {
            MilkSettings s = Settings();
            Assert.AreEqual(DrinkGrade.Good, Latte(s, DrinkGrade.Good).Grade, "濃縮不錯、牛奶很棒");
            Assert.AreEqual(DrinkGrade.Poor, Latte(s, DrinkGrade.Poor).Grade, "濃縮可惜、牛奶很棒");
            BuiltDrink hotMilk = Latte(s, DrinkGrade.Great, stopC: 80f);
            Assert.AreEqual(DrinkGrade.Poor, hotMilk.Grade, "濃縮很棒、牛奶太燙");
            Assert.AreEqual(DrinkGrade.Great, hotMilk.CoffeeGrade);
            Assert.AreEqual(DrinkGrade.Poor, hotMilk.OtherGrade);
            Assert.IsTrue(hotMilk.Has(MilkNotes.TooHot));
        }

        [Test]
        public void MilkDrinkGrade_TheLenientSetting_AveragesAndRoundsUp()
        {
            MilkSettings s = Settings();
            s.drinkGrading = MilkDrinkGrading.AverageRoundUp;
            Assert.AreEqual(DrinkGrade.Great, Latte(s, DrinkGrade.Good).Grade, "不錯＋很棒＝很棒");
            Assert.AreEqual(DrinkGrade.Good, Latte(s, DrinkGrade.Poor).Grade, "可惜＋很棒＝不錯");
            Assert.AreEqual(DrinkGrade.Good, Latte(s, DrinkGrade.Great, stopC: 80f).Grade, "很棒＋可惜＝不錯");

            // 整張表
            foreach (DrinkGrade a in new[] { DrinkGrade.Poor, DrinkGrade.Good, DrinkGrade.Great })
            foreach (DrinkGrade b in new[] { DrinkGrade.Poor, DrinkGrade.Good, DrinkGrade.Great })
            {
                DrinkGrade low = DrinkBuild.Combine(a, b, MilkDrinkGrading.Lowest);
                DrinkGrade avg = DrinkBuild.Combine(a, b, MilkDrinkGrading.AverageRoundUp);
                Assert.AreEqual((DrinkGrade)Math.Min((int)a, (int)b), low);
                Assert.AreEqual((DrinkGrade)(int)Math.Ceiling(((int)a + (int)b) / 2.0), avg, $"{a}＋{b}");
                Assert.GreaterOrEqual((int)avg, (int)low, "寬鬆的不會比較嚴");
            }
        }

        [Test]
        public void TwoShotsInOneCup_KeepTheWorseResult()
        {
            MilkSettings s = Settings();
            CupContents c = Cup(CupKind.Mug, s);
            AddShot(c, DrinkGrade.Great, DrinkMenu.Strada);
            AddShot(c, DrinkGrade.Good, DrinkMenu.Leva);
            Assert.AreEqual(72f, c.EspressoG);
            Assert.AreEqual(DrinkGrade.Good, c.Espresso.Grade);
            Assert.AreEqual(DrinkMenu.Leva, c.EspressoSource);
            c.Clear();
            Assert.IsTrue(c.IsEmpty(s));
            Assert.IsNull(c.Espresso);
        }
    }
}
