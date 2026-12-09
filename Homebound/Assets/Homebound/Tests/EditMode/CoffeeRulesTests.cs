using System;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 咖啡吧台的規則（DESIGN.md §5 M5 第五批）：義式萃取（<see cref="EspressoShot"/>）、拉霸的彈簧（<see cref="LeverSpring"/>）、
    /// 手沖（<see cref="PourOverBrew"/>）。照目標做會是「很棒、剛好」；太快偏酸、太慢偏苦；粉不夠、沒壓、沒悶蒸各有對應的結果。
    /// </summary>
    public class CoffeeRulesTests
    {
        const float Dt = 0.02f;

        static CoffeeSettings Settings() => new CoffeeSettings();

        /// <summary>全壓一路沖到杯子裡有 stopAtG 公克就停（撥桿撥回）；回傳結果。preinfuse 是先用 3 bar 幾秒。</summary>
        static DrinkResult Pull(CoffeeSettings s, EspressoShot shot, float stopAtG, float preinfuse = 0f)
        {
            float t = 0f;
            while (shot.YieldG < stopAtG && t < 120f)
            {
                shot.Step(Dt, t < preinfuse ? 3f : s.fullPressureBar);
                t += Dt;
            }
            // 撥回之後滴完
            for (int i = 0; i < 150; i++) shot.Step(Dt, 0f);
            return shot.Finish(shot.YieldG);
        }

        // ---- 義式 ----

        [Test]
        public void Espresso_OnTarget_IsGreatAndBalanced()
        {
            CoffeeSettings s = Settings();
            var shot = new EspressoShot(s, s.espressoDoseG, 1f, 0f);
            DrinkResult result = Pull(s, shot, s.espressoYieldG - 0.5f);
            Assert.That(shot.FirstDropSeconds, Is.InRange(4.5f, 8f), "9 bar 時大約 6 秒看到第一滴");
            Assert.That(result.Seconds, Is.InRange(s.espressoSecondsGreatMin, s.espressoSecondsGreatMax), $"照目標做的秒數（{result.Seconds:F1}）");
            Assert.AreEqual(DrinkGrade.Great, result.Grade, result.ToString());
            Assert.AreEqual(DrinkTaste.Balanced, result.Taste, result.ToString());
            Assert.AreEqual(DrinkNotes.None, result.Notes);
            Assert.That(result.WaterG, Is.InRange(s.espressoYieldG - s.espressoYieldGreatG, s.espressoYieldG + s.espressoYieldGreatG));
        }

        [Test]
        public void Espresso_WithPreinfusion_IsStillGreat_AndGetsTheNote()
        {
            CoffeeSettings s = Settings();
            foreach (float seconds in new[] { 4f, 8f, 11f })
            {
                var shot = new EspressoShot(s, s.espressoDoseG, 1f, 0f);
                DrinkResult result = Pull(s, shot, s.espressoYieldG - 0.5f, preinfuse: seconds);
                Assert.That(shot.PreinfusionSeconds, Is.EqualTo(seconds).Within(0.1f));
                Assert.AreEqual(DrinkGrade.Great, result.Grade, $"預浸 {seconds} 秒：{result}（評分用 {shot.ScoredSeconds:F1} 秒）");
                Assert.IsTrue(result.Has(DrinkNotes.GoodPreinfusion));
                Assert.Greater(result.Seconds, shot.ScoredSeconds, "碼表上的秒數比評分用的長（預浸打折）");
            }
        }

        [Test]
        public void Espresso_NoPressure_NothingHappens_AndTheClockDoesNotRun()
        {
            CoffeeSettings s = Settings();
            var shot = new EspressoShot(s, s.espressoDoseG, 1f, 0f);
            for (int i = 0; i < 500; i++) shot.Step(Dt, 0f);
            Assert.IsFalse(shot.Started);
            Assert.AreEqual(0f, shot.Seconds);
            Assert.AreEqual(0f, shot.YieldG);
            Assert.AreEqual(-1f, shot.FirstDropSeconds);
        }

        [Test]
        public void Espresso_UnderDosed_RunsFast_AndIsSour()
        {
            CoffeeSettings s = Settings();
            var shot = new EspressoShot(s, 13f, 1f, 0f);
            DrinkResult result = Pull(s, shot, s.espressoYieldG - 0.5f);
            Assert.IsTrue(result.Has(DrinkNotes.UnderDosed));
            Assert.IsTrue(result.Has(DrinkNotes.TooFast), result.ToString());
            Assert.AreEqual(DrinkTaste.Sour, result.Taste, result.ToString());
            Assert.AreNotEqual(DrinkGrade.Great, result.Grade);
        }

        [Test]
        public void Espresso_NotTamped_RunsFast()
        {
            CoffeeSettings s = Settings();
            var loose = new EspressoShot(s, s.espressoDoseG, 0f, 0f);
            var firm = new EspressoShot(s, s.espressoDoseG, 1f, 0f);
            DrinkResult looseResult = Pull(s, loose, s.espressoYieldG - 0.5f);
            DrinkResult firmResult = Pull(s, firm, s.espressoYieldG - 0.5f);
            Assert.IsTrue(looseResult.Has(DrinkNotes.LightTamp));
            Assert.Less(looseResult.Seconds, firmResult.Seconds - 5f, "沒壓的那一杯快很多");
            Assert.IsTrue(looseResult.Has(DrinkNotes.TooFast));
            Assert.AreNotEqual(DrinkGrade.Great, looseResult.Grade);
            // 壓到「夠」就好，再用力沒有差別
            var enough = new EspressoShot(s, s.espressoDoseG, s.tampEnough, 0f);
            Assert.AreEqual(firm.PuckFlowFactor, enough.PuckFlowFactor, 1e-4f);
        }

        [Test]
        public void Espresso_TampedCrooked_IsNeverGreat()
        {
            CoffeeSettings s = Settings();
            var shot = new EspressoShot(s, s.espressoDoseG, 1f, 12f);
            DrinkResult result = Pull(s, shot, s.espressoYieldG - 0.5f);
            Assert.IsTrue(result.Has(DrinkNotes.UnevenTamp));
            Assert.AreNotEqual(DrinkGrade.Great, result.Grade, result.ToString());
            // 歪一點點（容許範圍內）不算
            var slight = new EspressoShot(s, s.espressoDoseG, 1f, s.tampLevelDegrees - 0.5f);
            Assert.IsFalse(Pull(s, slight, s.espressoYieldG - 0.5f).Has(DrinkNotes.UnevenTamp));
        }

        [Test]
        public void Espresso_StoppedEarly_IsSour_AndRunLong_IsBitter()
        {
            CoffeeSettings s = Settings();
            DrinkResult early = Pull(s, new EspressoShot(s, s.espressoDoseG, 1f, 0f), 18f);
            Assert.IsTrue(early.Has(DrinkNotes.TooLittle));
            Assert.AreEqual(DrinkTaste.Sour, early.Taste, early.ToString());
            Assert.AreEqual(DrinkGrade.Poor, early.Grade);

            DrinkResult late = Pull(s, new EspressoShot(s, s.espressoDoseG, 1f, 0f), 62f);
            Assert.IsTrue(late.Has(DrinkNotes.TooMuch));
            Assert.AreEqual(DrinkTaste.Bitter, late.Taste, late.ToString());
            Assert.AreEqual(DrinkGrade.Poor, late.Grade);

            // 差一點點：不錯
            DrinkResult near = Pull(s, new EspressoShot(s, s.espressoDoseG, 1f, 0f), s.espressoYieldG + s.espressoYieldGreatG + 1.5f);
            Assert.AreEqual(DrinkGrade.Good, near.Grade, near.ToString());
        }

        [Test]
        public void Espresso_WhatCountsIsWhatLandsInTheCup()
        {
            CoffeeSettings s = Settings();
            var shot = new EspressoShot(s, s.espressoDoseG, 1f, 0f);
            Pull(s, shot, s.espressoYieldG - 0.5f);
            // 同一次萃取，杯子太晚放上去只接到一半
            DrinkResult half = shot.Finish(shot.YieldG / 2f);
            Assert.IsTrue(half.Has(DrinkNotes.TooLittle));
            Assert.AreEqual(DrinkGrade.Poor, half.Grade);
            Assert.AreEqual(DrinkGrade.Poor, shot.Finish(0f).Grade, "沒放杯子");
        }

        [Test]
        public void Espresso_AfterTheLeverGoesBack_ItDripsOnlyALittleMore()
        {
            CoffeeSettings s = Settings();
            var shot = new EspressoShot(s, s.espressoDoseG, 1f, 0f);
            float t = 0f;
            while (shot.YieldG < 30f && t < 120f)
            {
                shot.Step(Dt, s.fullPressureBar);
                t += Dt;
            }
            float atStop = shot.YieldG;
            float secondsAtStop = shot.Seconds;
            for (int i = 0; i < 500; i++) shot.Step(Dt, 0f);
            Assert.That(shot.YieldG - atStop, Is.InRange(0.1f, 2.5f), "撥回之後再滴一點點");
            Assert.AreEqual(secondsAtStop, shot.Seconds, 1e-4f, "壓力歸零後碼表不走");
            Assert.IsFalse(shot.Dripping);
        }

        // ---- 拉霸 ----

        /// <summary>拉到底預浸 hold 秒、放手，杯子接到 takeCupAtG 公克就拿走（-1 = 放到彈簧走完）。回傳（結果, 彈簧, 萃取）。</summary>
        static (DrinkResult result, LeverSpring spring, EspressoShot shot) PullLever(CoffeeSettings s, float hold, float takeCupAtG)
        {
            var shot = new EspressoShot(s, s.espressoDoseG, 1f, 0f, s.leverFlowScale);
            var spring = new LeverSpring(s);
            spring.Cock();
            for (float t = 0f; t < hold; t += Dt) shot.Step(Dt, spring.PressureBar);
            spring.Release();
            // 杯子拿走的那一刻就是這一杯的結果（之後彈簧還會繼續走，那一段不算）
            DrinkResult atCup = null;
            for (int i = 0; i < 20000 && (spring.Returning || shot.Dripping); i++)
            {
                shot.Step(Dt, spring.PressureBar);
                spring.Advance(shot.LastMovedG);
                if (atCup == null && takeCupAtG > 0f && shot.YieldG >= takeCupAtG) atCup = shot.Finish(shot.YieldG);
            }
            return (atCup ?? shot.Finish(shot.YieldG), spring, shot);
        }

        [Test]
        public void Lever_PullHoldRelease_TheSpringDoesTheRest()
        {
            CoffeeSettings s = Settings();
            var (result, spring, shot) = PullLever(s, hold: 6f, takeCupAtG: s.espressoYieldG - 0.5f);
            Assert.IsFalse(spring.Returning, "彈簧走完了");
            Assert.AreEqual(1f, spring.Travel, 1e-4f, "拉霸回到頂");
            Assert.AreEqual(0f, spring.PressureBar, 1e-4f);
            Assert.That(spring.PushedG, Is.GreaterThanOrEqualTo(s.leverStrokeG));
            Assert.That(shot.PreinfusionSeconds, Is.GreaterThanOrEqualTo(6f - 0.1f), "拉到底的那幾秒是預浸");
            Assert.That(shot.PeakBar, Is.EqualTo(s.leverPeakBar).Within(0.5f));
            Assert.AreEqual(DrinkGrade.Great, result.Grade, result.ToString());
            Assert.AreEqual(DrinkTaste.Balanced, result.Taste);
            Assert.IsTrue(result.Has(DrinkNotes.GoodPreinfusion));
            Assert.Greater(shot.Seconds, result.Seconds, "杯子拿走之後彈簧還繼續走了一段，那一段不算在這一杯裡");
            // 拉住久一點、短一點都還是很棒（預浸的時間打折）
            foreach (float hold in new[] { 3f, 10f })
                Assert.AreEqual(DrinkGrade.Great, PullLever(s, hold, s.espressoYieldG - 0.5f).result.Grade, $"拉住 {hold} 秒");
        }

        [Test]
        public void Lever_LeftToFinish_RunsALittleLong_ButIsStillFine()
        {
            CoffeeSettings s = Settings();
            var (result, _, shot) = PullLever(s, hold: 6f, takeCupAtG: -1f);
            Assert.That(shot.YieldG, Is.GreaterThan(s.espressoYieldG), "一次行程的水量比目標多一點：要自己把杯子拿走");
            Assert.That(shot.YieldG, Is.LessThan(s.espressoYieldG + s.espressoYieldOkG + 6f));
            Assert.AreNotEqual(DrinkGrade.Great, result.Grade, result.ToString());
        }

        [Test]
        public void Lever_PressureFallsAsItReturns_AndReleasingWithoutCockingDoesNothing()
        {
            CoffeeSettings s = Settings();
            var spring = new LeverSpring(s);
            spring.Release();
            Assert.IsFalse(spring.Returning, "沒拉到底就放手");
            Assert.AreEqual(0f, spring.PressureBar);
            Assert.AreEqual(1f, spring.Travel, "拉霸在頂");

            spring.Cock();
            Assert.AreEqual(s.leverLineBar, spring.PressureBar, 1e-4f, "拉到底：水壓（預浸）");
            Assert.AreEqual(0f, spring.Travel);
            spring.Release();
            float start = spring.PressureBar;
            spring.Advance(s.leverStrokeG / 2f);
            float middle = spring.PressureBar;
            Assert.AreEqual(s.leverPeakBar, start, 1e-4f);
            Assert.Less(middle, start);
            Assert.Greater(middle, s.leverEndBar);
            Assert.AreEqual(0.5f, spring.Travel, 1e-4f);
            spring.Advance(s.leverStrokeG);
            Assert.AreEqual(0f, spring.PressureBar);
            Assert.IsFalse(spring.Returning);
        }

        // ---- 手沖 ----

        /// <summary>
        /// 照「碼表的秒數」寫的注水腳本：每一段是（從第幾秒、到第幾秒、注到總共幾公克、落點）。段和段之間不注水。
        /// 最後等到滴完。回傳結果。腳本用碼表的秒數寫，所以時間倍速不同也應該得到一樣的結果。
        /// </summary>
        static DrinkResult Brew(CoffeeSettings s, PourOverBrew brew, Func<float, float> radius, params (float from, float to, float untilG)[] pours)
        {
            float realDt = Dt / s.pourTimeScale;
            float sim = 0f;
            foreach (var (from, to, untilG) in pours)
            {
                while (sim < from)
                {
                    brew.Step(realDt, 0f, 0f);
                    sim += Dt;
                }
                // 這一段要注的量平均分在這段時間裡（公克／碼表秒 → 實際的每秒公克數要乘上倍速）
                float perSimSecond = (untilG - brew.PouredG) / Math.Max(Dt, to - from);
                while (sim < to)
                {
                    brew.Step(realDt, perSimSecond * s.pourTimeScale, radius(sim));
                    sim += Dt;
                }
            }
            for (int i = 0; i < 200000 && !brew.Drained; i++) brew.Step(realDt, 0f, 0f);
            return brew.Finish();
        }

        /// <summary>繞圈：落點在中心和外圈之間來回。</summary>
        static float Circles(float t) => 0.5f + 0.45f * (float)Math.Sin(t * 1.3f);

        static (float, float, float)[] TargetRecipe(CoffeeSettings s) => new[]
        {
            (0f, 8f, 40f), (30f, 60f, 140f), (70f, 105f, s.pourWaterG),
        };

        [Test]
        public void PourOver_OnTarget_IsGreatAndBalanced()
        {
            CoffeeSettings s = Settings();
            var brew = new PourOverBrew(s, s.pourDoseG, s.grindTarget);
            DrinkResult result = Brew(s, brew, Circles, TargetRecipe(s));
            Assert.That(result.Seconds, Is.InRange(s.pourSecondsGreatMin, s.pourSecondsGreatMax), $"照目標做的秒數（{result.Seconds:F0}）");
            Assert.That(brew.BloomWaterG, Is.InRange(s.bloomWaterMinG, s.bloomWaterMaxG));
            Assert.That(brew.Evenness, Is.GreaterThanOrEqualTo(s.evenPourMin), $"繞圈的均勻程度 {brew.Evenness:F2}");
            Assert.AreEqual(DrinkGrade.Great, result.Grade, result.ToString());
            Assert.AreEqual(DrinkTaste.Balanced, result.Taste, result.ToString());
            Assert.AreEqual(DrinkNotes.None, result.Notes);
            // 水的去向：粉吸住的 + 下壺 = 注進去的
            Assert.AreEqual(brew.PouredG, brew.HeldG + brew.ServerG + brew.BedG, 0.05f);
            Assert.AreEqual(s.groundsHoldGPerG * s.pourDoseG, brew.HeldG, 0.01f);
        }

        [Test]
        public void PourOver_TimeScale_DoesNotChangeTheResult()
        {
            DrinkResult previous = null;
            foreach (float scale in new[] { 1f, 2f, 4f })
            {
                CoffeeSettings s = Settings();
                s.pourTimeScale = scale;
                DrinkResult result = Brew(s, new PourOverBrew(s, s.pourDoseG, s.grindTarget), Circles, TargetRecipe(s));
                Assert.AreEqual(DrinkGrade.Great, result.Grade, $"倍速 {scale}：{result}");
                if (previous != null)
                {
                    Assert.AreEqual(previous.Seconds, result.Seconds, 1.5f, $"倍速 {scale} 的碼表秒數");
                    Assert.AreEqual(previous.WaterG, result.WaterG, 0.5f);
                }
                previous = result;
            }
        }

        [Test]
        public void PourOver_NoBloom_GetsTheNote()
        {
            CoffeeSettings s = Settings();
            var brew = new PourOverBrew(s, s.pourDoseG, s.grindTarget);
            // 一開始就一路注到底，沒有停
            DrinkResult result = Brew(s, brew, Circles, (0f, 100f, s.pourWaterG));
            Assert.IsFalse(brew.Bloomed);
            Assert.IsTrue(result.Has(DrinkNotes.NoBloom));
            Assert.AreNotEqual(DrinkGrade.Great, result.Grade);

            // 有停，但第一次就注太多（一半的水）才停：不算悶蒸
            var tooMuch = new PourOverBrew(s, s.pourDoseG, s.grindTarget);
            DrinkResult tooMuchResult = Brew(s, tooMuch, Circles, (0f, 20f, 120f), (50f, 100f, s.pourWaterG));
            Assert.IsTrue(tooMuchResult.Has(DrinkNotes.NoBloom));
            // 有注一點、但只停 5 秒就繼續：也不算
            var tooShort = new PourOverBrew(s, s.pourDoseG, s.grindTarget);
            DrinkResult tooShortResult = Brew(s, tooShort, Circles, (0f, 8f, 40f), (13f, 100f, s.pourWaterG));
            Assert.IsTrue(tooShortResult.Has(DrinkNotes.NoBloom));
        }

        [Test]
        public void PourOver_OnlyTheCentre_OrOnlyTheEdge_IsUneven()
        {
            CoffeeSettings s = Settings();
            var centre = new PourOverBrew(s, s.pourDoseG, s.grindTarget);
            DrinkResult centreResult = Brew(s, centre, _ => 0.05f, TargetRecipe(s));
            Assert.IsTrue(centreResult.Has(DrinkNotes.UnevenPour), $"只沖中間：{centre.Evenness:F2}");
            Assert.AreNotEqual(DrinkGrade.Great, centreResult.Grade);

            var edge = new PourOverBrew(s, s.pourDoseG, s.grindTarget);
            DrinkResult edgeResult = Brew(s, edge, _ => 0.95f, TargetRecipe(s));
            Assert.IsTrue(edgeResult.Has(DrinkNotes.UnevenPour), $"一直沖濾紙邊：{edge.Evenness:F2}");
        }

        [Test]
        public void PourOver_GrindTooFine_IsSlowAndBitter_TooCoarse_IsFastAndSour()
        {
            CoffeeSettings s = Settings();
            var fine = new PourOverBrew(s, s.pourDoseG, 5f);
            DrinkResult fineResult = Brew(s, fine, Circles, TargetRecipe(s));
            Assert.IsTrue(fineResult.Has(DrinkNotes.TooFine));
            Assert.IsTrue(fineResult.Has(DrinkNotes.TooSlow), fineResult.ToString());
            Assert.AreEqual(DrinkTaste.Bitter, fineResult.Taste, fineResult.ToString());

            var coarse = new PourOverBrew(s, s.pourDoseG, 13f);
            DrinkResult coarseResult = Brew(s, coarse, Circles, TargetRecipe(s));
            Assert.IsTrue(coarseResult.Has(DrinkNotes.TooCoarse));
            Assert.AreEqual(DrinkTaste.Sour, coarseResult.Taste, coarseResult.ToString());
            Assert.Less(coarseResult.Seconds, fineResult.Seconds - 40f, "粗的那一杯快很多");
            Assert.AreNotEqual(DrinkGrade.Great, fineResult.Grade);
            Assert.AreNotEqual(DrinkGrade.Great, coarseResult.Grade);

            // 刻度差一點點（「不錯」的範圍內）
            var near = new PourOverBrew(s, s.pourDoseG, s.grindTarget + s.grindGreat + 0.5f);
            Assert.AreEqual(DrinkGrade.Good, Brew(s, near, Circles, TargetRecipe(s)).Grade);
        }

        [Test]
        public void PourOver_TooLittleWater_AndSpilling()
        {
            CoffeeSettings s = Settings();
            var little = new PourOverBrew(s, s.pourDoseG, s.grindTarget);
            DrinkResult littleResult = Brew(s, little, Circles, (0f, 8f, 40f), (30f, 60f, 150f));
            Assert.IsTrue(littleResult.Has(DrinkNotes.TooLittle));
            Assert.AreEqual(DrinkGrade.Poor, littleResult.Grade, littleResult.ToString());

            // 水柱落在濾杯外面：不算注進去，算灑了
            var spill = new PourOverBrew(s, s.pourDoseG, s.grindTarget);
            for (int i = 0; i < 500; i++) spill.Step(Dt, 5f, 1.3f);
            Assert.AreEqual(0f, spill.PouredG);
            Assert.IsFalse(spill.Started, "灑在外面不算開始");
            Assert.That(spill.SpilledG, Is.GreaterThan(s.spillToleranceG));
            DrinkResult spillResult = Brew(s, spill, Circles, TargetRecipe(s));
            Assert.IsTrue(spillResult.Has(DrinkNotes.Spilled));
            Assert.AreNotEqual(DrinkGrade.Great, spillResult.Grade);
        }

        [Test]
        public void PourOver_TheClockKeepsRunningThroughTheBloomPause()
        {
            CoffeeSettings s = Settings();
            var brew = new PourOverBrew(s, s.pourDoseG, s.grindTarget);
            float realDt = Dt / s.pourTimeScale;
            for (float sim = 0f; sim < 6f; sim += Dt) brew.Step(realDt, 40f / 6f * s.pourTimeScale, 0.5f);
            // 悶蒸等很久：濾杯會滴完，但碼表照樣走
            for (float sim = 6f; sim < 90f; sim += Dt) brew.Step(realDt, 0f, 0f);
            Assert.IsTrue(brew.Drained, "悶蒸的水滴完了");
            Assert.That(brew.Seconds, Is.EqualTo(90f).Within(1f), "碼表沒有停");
            float drainedAt = brew.BrewSeconds;
            Assert.Less(drainedAt, 80f);
            // 再注水：還沒結束
            brew.Step(realDt, 5f, 0.5f);
            Assert.IsFalse(brew.Drained);
            Assert.AreEqual(-1f, brew.BrewSeconds);
        }

        // ---- 設定 ----

        [Test]
        public void Settings_DefaultsAreValid_AndBadNumbersAreReported()
        {
            Assert.IsEmpty(Settings().Validate());
            CoffeeSettings bad = Settings();
            bad.espressoSecondsGreatMin = 40f;
            bad.pourTimeScale = 0f;
            bad.grindTarget = 99f;
            Assert.That(bad.Validate().Count, Is.GreaterThanOrEqualTo(3));
            CoffeeSettings copy = Settings().Clone();
            copy.espressoDoseG = 20f;
            Assert.AreEqual(18f, Settings().espressoDoseG, "複本改了不影響預設");
        }
    }
}
