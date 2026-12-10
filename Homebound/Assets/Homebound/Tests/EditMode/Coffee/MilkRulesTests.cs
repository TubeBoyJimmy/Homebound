using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 打奶泡的規則（吧台第二輪 A 段；設計 §2.3、§2.10）：<see cref="MilkSteam"/> 和 <see cref="MilkSettings"/>。
    /// 照常見的做法做（先進氣幾秒、再沉下去捲到溫度）是很棒或不錯；每一種明顯做錯都抓得到、說得出原因。
    /// 測試裡的「手」是寫好的腳本【自動測試】（<see cref="MilkScript"/>）。
    /// </summary>
    public class MilkRulesTests
    {
        const float Dt = MilkScript.Dt;

        static MilkSettings Settings() => new MilkSettings();

        static string Why(MilkResult r, MilkSteam m) => $"{r}（進氣 {m.StretchSeconds:0.0} 秒、蒸氣 {m.SteamSeconds:0.0} 秒）";

        // ---- 照做就會成功 ----

        [Test]
        public void Latte_TheUsualWay_IsGreat_AndSilky()
        {
            MilkSettings s = Settings();
            MilkSteam m = MilkScript.Standard(s, s.latte.pitcherLineG, stretchSeconds: 3f, stopC: 60f);
            MilkResult r = m.Finish(DrinkMenu.Latte);
            Assert.AreEqual(DrinkGrade.Great, r.Grade, Why(r, m));
            Assert.That(r.FoamRatio, Is.InRange(s.latte.foamGreatMin, s.latte.foamGreatMax), Why(r, m));
            Assert.That(r.TempC, Is.InRange(s.latte.tempGreatMinC, s.latte.tempGreatMaxC));
            Assert.IsTrue(r.Has(MilkNotes.SilkyFoam), Why(r, m));
            Assert.AreEqual(MilkNotes.SilkyFoam, r.Notes, "除了稱讚沒有別的話：" + Why(r, m));
            Assert.AreEqual(0f, m.SpilledG);
        }

        [Test]
        public void Latte_ALittleOffTheUsualWay_IsStillGoodOrGreat()
        {
            MilkSettings s = Settings();
            foreach (float stretch in new[] { 2f, 3f, 4f })
            foreach (float stop in new[] { 55.5f, 60f, 64f })
            {
                MilkSteam m = MilkScript.Standard(s, s.latte.pitcherLineG, stretch, stop);
                MilkResult r = m.Finish(DrinkMenu.Latte);
                Assert.AreNotEqual(DrinkGrade.Poor, r.Grade, $"進氣 {stretch} 秒、捲到 {stop} °C：{Why(r, m)}");
            }
        }

        [Test]
        public void Latte_LessDeepOrOffCentre_StillWorks()
        {
            // 管口在進氣區比較深的地方（5 mm）、捲入時偏心不在最好的範圍：慢一點，但照樣做得出來
            MilkSettings s = Settings();
            var m = new MilkSteam(s, s.latte.pitcherLineG);
            MilkScript.Run(m, Dt, 4f, 1f, 5f, 0.2f);
            MilkScript.RollUntil(m, Dt, 60f, depthMm: 25f, offCenter: 0.15f);
            MilkResult r = m.Finish(DrinkMenu.Latte);
            Assert.AreNotEqual(DrinkGrade.Poor, r.Grade, Why(r, m));
        }

        [Test]
        public void Cappuccino_StretchFourToSixSeconds_FoamIsInTheCappuccinoRange()
        {
            MilkSettings s = Settings();
            foreach (float stretch in new[] { 4f, 5f, 6f })
            {
                MilkSteam m = MilkScript.Standard(s, s.cappuccino.pitcherLineG, stretch, 60f);
                MilkResult r = m.Finish(DrinkMenu.Cappuccino);
                string why = $"進氣 {stretch} 秒：{Why(r, m)}";
                Assert.That(r.FoamRatio, Is.InRange(s.cappuccino.foamOkMin, s.cappuccino.foamOkMax), why);
                Assert.Greater(r.FoamRatio, s.latte.foamGreatMax, "卡布的泡比拿鐵多：" + why);
                Assert.AreNotEqual(DrinkGrade.Poor, r.Grade, why);
                if (stretch <= 5f)
                {
                    Assert.That(r.FoamRatio, Is.InRange(s.cappuccino.foamGreatMin, s.cappuccino.foamGreatMax), why);
                    Assert.AreEqual(DrinkGrade.Great, r.Grade, why);
                }
            }
        }

        [Test]
        public void HotCocoa_ShortStretch_AndALittleHotter_IsAtLeastGood()
        {
            MilkSettings s = Settings();
            foreach (float stretch in new[] { 1f, 1.5f, 2f })
            {
                MilkSteam m = MilkScript.Standard(s, s.hotCocoa.pitcherLineG, stretch, 64f);
                MilkResult r = m.Finish(DrinkMenu.HotCocoa);
                Assert.AreNotEqual(DrinkGrade.Poor, r.Grade, $"進氣 {stretch} 秒：{Why(r, m)}");
                Assert.That(r.FoamRatio, Is.InRange(s.hotCocoa.foamGreatMin, s.hotCocoa.foamGreatMax), $"進氣 {stretch} 秒：{Why(r, m)}");
            }
        }

        // ---- 每一種做錯都抓得到、說得出原因 ----

        [Test]
        public void TipAboveTheSurface_Sprays_CoarseFoam_AndSpills()
        {
            MilkSettings s = Settings();
            var m = new MilkSteam(s, s.latte.pitcherLineG);
            MilkScript.Run(m, Dt, 20f, 1f, -3f);
            Assert.AreEqual(SteamZone.Spray, m.Zone);
            m.Rest(Dt);
            MilkResult r = m.Finish(DrinkMenu.Latte);
            Assert.AreEqual(DrinkGrade.Poor, r.Grade, Why(r, m));
            Assert.IsTrue(r.Has(MilkNotes.CoarseFoam), "泡太粗：" + Why(r, m));
            Assert.IsTrue(r.Has(MilkNotes.MilkSpilled), "灑了：" + Why(r, m));
            Assert.That(m.SpilledG, Is.GreaterThan(s.spillToleranceG));
            Assert.AreEqual(s.latte.pitcherLineG - m.SpilledG, m.MilkG, 0.01f, "噴出去的不在奶缸裡");
            Assert.Less(m.TempC, 40f, "噴濺幾乎不熱");
        }

        [Test]
        public void TouchingTheSurfaceForAMoment_IsForgiven()
        {
            // 剛開蒸氣時管口碰到液面上一下（0.3 秒），之後照常做：不算灑
            MilkSettings s = Settings();
            var m = new MilkSteam(s, s.latte.pitcherLineG);
            MilkScript.Run(m, Dt, 0.3f, 1f, -2f);
            MilkScript.Run(m, Dt, 3f, 1f, MilkScript.StretchMm);
            MilkScript.RollUntil(m, Dt, 60f);
            MilkResult r = m.Finish(DrinkMenu.Latte);
            Assert.IsFalse(r.Has(MilkNotes.MilkSpilled), Why(r, m));
            Assert.AreNotEqual(DrinkGrade.Poor, r.Grade, Why(r, m));
        }

        [Test]
        public void NoAirAtAll_IsThinFoam()
        {
            MilkSettings s = Settings();
            var m = new MilkSteam(s, s.latte.pitcherLineG);
            MilkScript.RollUntil(m, Dt, 60f);
            MilkResult r = m.Finish(DrinkMenu.Latte);
            Assert.AreEqual(0f, m.AirMl);
            Assert.AreEqual(DrinkGrade.Poor, r.Grade, Why(r, m));
            Assert.IsTrue(r.Has(MilkNotes.ThinFoam), Why(r, m));
            Assert.IsFalse(r.Has(MilkNotes.CoarseFoam), "沒有泡，就沒有粗細可言");
            // 熱可可本來就可以幾乎沒有泡：不錯
            var cocoa = new MilkSteam(s, s.hotCocoa.pitcherLineG);
            MilkScript.RollUntil(cocoa, Dt, 62f);
            Assert.AreEqual(DrinkGrade.Good, cocoa.Finish(DrinkMenu.HotCocoa).Grade);
        }

        [Test]
        public void StretchTooLong_IsThickFoam()
        {
            MilkSettings s = Settings();
            // 拿鐵的牛奶進氣 8 秒（常見的是 2–4 秒）
            MilkSteam m = MilkScript.Standard(s, s.latte.pitcherLineG, stretchSeconds: 8f, stopC: 60f);
            MilkResult r = m.Finish(DrinkMenu.Latte);
            Assert.AreEqual(DrinkGrade.Poor, r.Grade, Why(r, m));
            Assert.IsTrue(r.Has(MilkNotes.ThickFoam), Why(r, m));
            // 同一缸拿去做卡布：泡的量剛好
            MilkResult asCappuccino = m.Finish(DrinkMenu.Cappuccino);
            Assert.IsFalse(asCappuccino.Has(MilkNotes.ThickFoam), asCappuccino.ToString());
        }

        [Test]
        public void SteamedTo80_IsTooHot_And68_IsGoodButTooHot()
        {
            MilkSettings s = Settings();
            MilkSteam hot = MilkScript.Standard(s, s.latte.pitcherLineG, 3f, 80f);
            MilkResult r = hot.Finish(DrinkMenu.Latte);
            Assert.AreEqual(DrinkGrade.Poor, r.Grade, Why(r, hot));
            Assert.IsTrue(r.Has(MilkNotes.TooHot), Why(r, hot));

            MilkSteam warm = MilkScript.Standard(s, s.latte.pitcherLineG, 3f, 68f);
            MilkResult w = warm.Finish(DrinkMenu.Latte);
            Assert.AreEqual(DrinkGrade.Good, w.Grade, Why(w, warm));
            Assert.IsTrue(w.Has(MilkNotes.TooHot), "「不錯」也可以帶一句太燙（她的台詞用得到）");
        }

        [Test]
        public void StoppedTooEarly_IsNotHot()
        {
            MilkSettings s = Settings();
            MilkSteam cold = MilkScript.Standard(s, s.latte.pitcherLineG, 3f, 40f);
            MilkResult r = cold.Finish(DrinkMenu.Latte);
            Assert.AreEqual(DrinkGrade.Poor, r.Grade, Why(r, cold));
            Assert.IsTrue(r.Has(MilkNotes.NotHot), Why(r, cold));

            MilkSteam lukewarm = MilkScript.Standard(s, s.latte.pitcherLineG, 3f, 52f);
            MilkResult l = lukewarm.Finish(DrinkMenu.Latte);
            Assert.AreEqual(DrinkGrade.Good, l.Grade, Why(l, lukewarm));
            Assert.IsTrue(l.Has(MilkNotes.NotHot));
        }

        [Test]
        public void AeratingAfterTheMilkIsHot_GivesCoarseFoam()
        {
            MilkSettings s = Settings();
            // 先捲到 45 °C，才進氣 3 秒，再捲到 60 °C
            var late = new MilkSteam(s, s.latte.pitcherLineG);
            MilkScript.RollUntil(late, Dt, 45f);
            MilkScript.Run(late, Dt, 3f, 1f, MilkScript.StretchMm);
            MilkScript.RollUntil(late, Dt, 60f);
            MilkResult r = late.Finish(DrinkMenu.Latte);
            Assert.IsTrue(r.Has(MilkNotes.CoarseFoam), Why(r, late));
            Assert.AreEqual(DrinkGrade.Poor, r.Grade, Why(r, late));
            // 一樣進氣 3 秒，冷的時候進：很棒
            Assert.AreEqual(DrinkGrade.Great, MilkScript.Standard(s, s.latte.pitcherLineG, 3f, 60f).Finish(DrinkMenu.Latte).Grade);
            // 捲久一點想救回來：泡還是粗，而且太燙
            var rescue = new MilkSteam(s, s.latte.pitcherLineG);
            MilkScript.RollUntil(rescue, Dt, 45f);
            MilkScript.Run(rescue, Dt, 3f, 1f, MilkScript.StretchMm);
            MilkScript.RollUntil(rescue, Dt, 75f);
            MilkResult rr = rescue.Finish(DrinkMenu.Latte);
            Assert.AreEqual(DrinkGrade.Poor, rr.Grade, Why(rr, rescue));
        }

        [Test]
        public void LeftStanding_Separates_AndASwirlBringsItBack()
        {
            MilkSettings s = Settings();
            MilkSteam m = MilkScript.Standard(s, s.latte.pitcherLineG, 3f, 60f);
            MilkScript.Rest(m, Dt, 20f);
            Assert.IsFalse(m.Finish(DrinkMenu.Latte).Has(MilkNotes.Separated), "放 20 秒還沒分層");
            MilkScript.Rest(m, Dt, 40f);
            MilkResult r = m.Finish(DrinkMenu.Latte);
            Assert.IsTrue(r.Has(MilkNotes.Separated), "放 60 秒不搖：" + Why(r, m));
            Assert.AreEqual(DrinkGrade.Good, r.Grade, "分層只是少了很棒（搖一搖是加分項）：" + Why(r, m));
            Assert.Less(m.TempC, 60f, "放著會變涼");

            for (float t = 0f; t < 2f; t += Dt)
            {
                m.Rest(Dt);
                m.Swirl(Dt, 1f);
            }
            MilkResult back = m.Finish(DrinkMenu.Latte);
            Assert.IsFalse(back.Has(MilkNotes.Separated), "搖兩秒：" + Why(back, m));
            Assert.AreEqual(DrinkGrade.Great, back.Grade, Why(back, m));
            Assert.AreEqual(0f, m.RestSeconds, 1e-4f, "搖過之後重新算放了多久");
            Assert.That(m.SwirlSeconds, Is.EqualTo(2f).Within(0.05f));
        }

        [Test]
        public void Tap_BreaksBigBubbles_ButOnlyALittle()
        {
            MilkSettings s = Settings();
            var m = new MilkSteam(s, s.latte.pitcherLineG);
            MilkScript.Run(m, Dt, 3f, 1f, 0.5f);   // 太淺：泡比較粗
            float before = m.Fine;
            for (int i = 0; i < 10; i++) m.Tap();
            Assert.AreEqual(10, m.Taps);
            Assert.AreEqual(before + s.tapFineGainMax, m.Fine, 1e-4f, "敲十下也只加到上限");
        }

        // ---- 加熱的時間 ----

        [Test]
        public void Heating_200gAtFullSteam_4To60_TakesAbout28Seconds_LessMilkIsFaster()
        {
            MilkSettings s = Settings();
            Assert.AreEqual(28f, MilkScript.SecondsToHeat(s, 200f, 1f, 60f), 0.5f, "滿開、200 g、4 °C 到 60 °C");
            float small = MilkScript.SecondsToHeat(s, 120f, 1f, 60f);
            Assert.Less(small, 20f, "120 g 比較快");
            Assert.AreEqual(28f * 120f / 200f, small, 0.5f, "照牛奶的量等比例");
            Assert.AreEqual(56f, MilkScript.SecondsToHeat(s, 200f, 0.5f, 60f), 1f, "蒸氣開一半，慢一倍");
            // 改設定就改得動
            s.heatCPerSecond = 4f;
            Assert.AreEqual(14f, MilkScript.SecondsToHeat(s, 200f, 1f, 60f), 0.5f);
        }

        // ---- 同樣的輸入、不同的步長 ----

        [Test]
        public void SameInput_SameResult()
        {
            MilkSettings s = Settings();
            MilkResult a = MilkScript.Standard(s, 200f, 3f, 60f).Finish(DrinkMenu.Latte);
            MilkResult b = MilkScript.Standard(s, 200f, 3f, 60f).Finish(DrinkMenu.Latte);
            Assert.AreEqual(a.Grade, b.Grade);
            Assert.AreEqual(a.Notes, b.Notes);
            Assert.AreEqual(a.TempC, b.TempC);
            Assert.AreEqual(a.FoamRatio, b.FoamRatio);
            Assert.AreEqual(a.Fine, b.Fine);
            Assert.AreEqual(a.Mixed, b.Mixed);
        }

        [Test]
        public void StepSize_30Or90PerSecond_GivesNearlyTheSameResult()
        {
            MilkSettings s = Settings();
            foreach (var (stretch, stop, label) in new[] { (3f, 60f, "拿鐵"), (5f, 60f, "卡布"), (10f, 60f, "進氣太久"), (3f, 80f, "太燙") })
            {
                MilkResult a = MilkScript.Standard(s, 200f, stretch, stop, 1f / 30f).Finish(DrinkMenu.Latte);
                MilkResult b = MilkScript.Standard(s, 200f, stretch, stop, 1f / 90f).Finish(DrinkMenu.Latte);
                Assert.AreEqual(a.Grade, b.Grade, $"{label}：{a} ／ {b}");
                Assert.AreEqual(a.Notes, b.Notes, $"{label}：{a} ／ {b}");
                Assert.AreEqual(a.TempC, b.TempC, 0.3f, label);
                Assert.AreEqual(a.FoamRatio, b.FoamRatio, 0.005f, label);
                Assert.AreEqual(a.Fine, b.Fine, 0.01f, label);
                Assert.AreEqual(a.Mixed, b.Mixed, 0.01f, label);
            }
            // 噴濺、放著分層也一樣
            var spray30 = new MilkSteam(s, 200f);
            var spray90 = new MilkSteam(s, 200f);
            MilkScript.Run(spray30, 1f / 30f, 10f, 1f, -3f);
            MilkScript.Run(spray90, 1f / 90f, 10f, 1f, -3f);
            Assert.AreEqual(spray30.SpilledG, spray90.SpilledG, 0.05f);
            Assert.AreEqual(spray30.Fine, spray90.Fine, 0.01f);
            MilkSteam rest30 = MilkScript.Standard(s, 200f, 3f, 60f, 1f / 30f);
            MilkSteam rest90 = MilkScript.Standard(s, 200f, 3f, 60f, 1f / 90f);
            MilkScript.Rest(rest30, 1f / 30f, 60f);
            MilkScript.Rest(rest90, 1f / 90f, 60f);
            Assert.AreEqual(rest30.Mixed, rest90.Mixed, 0.01f);
            Assert.AreEqual(rest30.TempC, rest90.TempC, 0.1f);
        }

        // ---- 區間、聲音要用的數字 ----

        [Test]
        public void Zones_FollowTheDepth()
        {
            MilkSettings s = Settings();
            Assert.AreEqual(SteamZone.Off, MilkSteam.ZoneAt(s, 0f, 3f));
            Assert.AreEqual(SteamZone.Air, MilkSteam.ZoneAt(s, 1f, -(s.sprayReachMm + 1f)));
            Assert.AreEqual(SteamZone.Spray, MilkSteam.ZoneAt(s, 1f, -1f));
            Assert.AreEqual(SteamZone.Stretch, MilkSteam.ZoneAt(s, 1f, 0f));
            Assert.AreEqual(SteamZone.Stretch, MilkSteam.ZoneAt(s, 1f, s.stretchMaxMm - 0.1f));
            Assert.AreEqual(SteamZone.Roll, MilkSteam.ZoneAt(s, 1f, s.stretchMaxMm));
            Assert.AreEqual(SteamZone.Roll, MilkSteam.ZoneAt(s, 1f, s.rollMaxMm));
            Assert.AreEqual(SteamZone.Deep, MilkSteam.ZoneAt(s, 1f, s.rollMaxMm + 1f));

            var m = new MilkSteam(s, 200f);
            m.Step(Dt, 1f, MilkScript.StretchMm, 0.45f);
            Assert.Greater(m.LastAirMl, 0f, "進氣：嘶嘶聲的音量");
            Assert.AreEqual(0f, m.Spin);
            m.Step(Dt, 1f, MilkScript.RollMm, 0.45f);
            Assert.AreEqual(0f, m.LastAirMl, "捲入不進氣");
            Assert.AreEqual(1f, m.Spin, 1e-4f, "滿開、偏心剛好：轉得最好");
            m.Step(Dt, 1f, 40f, 0.45f);
            Assert.AreEqual(s.deepSpinFactor, m.Spin, 1e-4f, "太深幾乎不轉");
            float air = m.AirMl;
            m.Step(Dt, 1f, -(s.sprayReachMm + 5f), 0.45f);
            Assert.AreEqual(SteamZone.Air, m.Zone);
            Assert.AreEqual(air, m.AirMl, "碰不到牛奶：什麼都沒變");

            var empty = new MilkSteam(s, 0f);
            empty.Step(Dt, 1f, MilkScript.StretchMm, 0.45f);
            Assert.AreEqual(SteamZone.Air, empty.Zone, "空的奶缸：沒有嘶嘶聲");
            Assert.AreEqual(0f, empty.LastAirMl);
        }

        [Test]
        public void HeatPitch_RisesWithTemperature()
        {
            MilkSettings s = Settings();
            var m = new MilkSteam(s, 200f);
            Assert.AreEqual(0f, m.HeatPitch01, 1e-4f);
            MilkScript.RollUntil(m, Dt, 34.5f);
            Assert.That(m.HeatPitch01, Is.InRange(0.45f, 0.55f));
            MilkScript.RollUntil(m, Dt, 70f);
            Assert.AreEqual(1f, m.HeatPitch01, 1e-4f);
        }

        [Test]
        public void TemperatureNeverPassesBoiling()
        {
            MilkSettings s = Settings();
            var m = new MilkSteam(s, 50f);
            MilkScript.Run(m, Dt, 120f, 1f, MilkScript.RollMm);
            Assert.LessOrEqual(m.TempC, 100f);
        }

        // ---- 倒出去 ----

        [Test]
        public void Pour_TakesTheFoamAlongInProportion()
        {
            MilkSettings s = Settings();
            MilkSteam m = MilkScript.Standard(s, 200f, 3f, 60f);
            float ratio = m.AirRatio;
            MilkPour half = m.Pour(100f);
            Assert.AreEqual(100f, half.MilkG, 1e-3f);
            Assert.AreEqual(100f, m.MilkG, 1e-3f);
            Assert.AreEqual(ratio, m.AirRatio, 1e-4f, "剩下的發泡量不變");
            Assert.AreEqual(ratio, half.FoamMl / (half.MilkG / s.milkGPerMl), 1e-4f);
            Assert.IsTrue(half.Steamed);
            MilkPour rest = m.Pour(500f);
            Assert.AreEqual(100f, rest.MilkG, 1e-3f, "沒有那麼多就倒出剩下的");
            Assert.AreEqual(0f, m.MilkG);
            Assert.AreEqual(0f, m.Pour(10f).MilkG, "空了");
        }

        [Test]
        public void AddingMilk_AveragesTheTemperature()
        {
            MilkSettings s = Settings();
            var m = new MilkSteam(s, 100f, 60f);
            m.AddMilk(100f, s.fridgeTempC);
            Assert.AreEqual(200f, m.MilkG, 1e-3f);
            Assert.AreEqual((60f + s.fridgeTempC) / 2f, m.TempC, 1e-3f);
        }

        // ---- 設定 ----

        [Test]
        public void Settings_DefaultsAreValid_AndBadNumbersAreReportedInChinese()
        {
            Assert.IsEmpty(Settings().Validate(), string.Join("；", Settings().Validate()));

            MilkSettings bad = Settings();
            bad.latte.foamGreatMin = 0.5f;          // 上下限顛倒
            bad.cappuccino.tempGreatMinC = 80f;     // 上下限顛倒
            bad.heatCPerSecond = -1f;               // 負的
            bad.aerateMlPerSecond = -12f;           // 負的
            bad.stretchMaxMm = 40f;                 // 進氣區比捲入區深
            bad.fineOk = 0.9f;                      // 「不錯」比「很棒」嚴
            var problems = bad.Validate();
            Assert.That(problems.Count, Is.GreaterThanOrEqualTo(6), string.Join("；", problems));
            foreach (string p in problems)
                Assert.IsTrue(Regex.IsMatch(p, @"[一-鿿]"), "訊息要是中文：" + p);
            Assert.IsTrue(problems.Exists(p => p.Contains("拿鐵")), "說得出是哪一種飲品：" + string.Join("；", problems));

            MilkSettings noTarget = Settings();
            noTarget.hotCocoa = null;
            Assert.IsNotEmpty(noTarget.Validate());
        }

        [Test]
        public void Settings_CloneIsDeep()
        {
            MilkSettings original = Settings();
            MilkSettings copy = original.Clone();
            copy.latte.foamGreatMin = 0.2f;
            copy.heatCPerSecond = 3f;
            Assert.AreEqual(0.15f, original.latte.foamGreatMin, "複本改了不影響原本的");
            Assert.AreEqual(2f, original.heatCPerSecond);
            Assert.AreNotSame(original.cappuccino, copy.cappuccino);
        }

        [Test]
        public void Settings_TargetFor_TheThreeMilkDrinks()
        {
            MilkSettings s = Settings();
            Assert.AreSame(s.latte, s.TargetFor(DrinkMenu.Latte));
            Assert.AreSame(s.cappuccino, s.TargetFor(DrinkMenu.Cappuccino));
            Assert.AreSame(s.hotCocoa, s.TargetFor(DrinkMenu.HotCocoa));
            Assert.IsNull(s.TargetFor(DrinkMenu.Espresso));
            Assert.IsNull(s.TargetFor(DrinkMenu.IcedLatte), "冰拿鐵的牛奶不用打");
        }
    }

    /// <summary>【自動測試】打奶泡的「手」：照秒數、蒸氣、管口深度、偏心一段一段做。</summary>
    static class MilkScript
    {
        public const float Dt = 1f / 60f;
        /// <summary>進氣的深度（最快、泡最細的那一段）、捲入的深度、偏心（轉得最好）。</summary>
        public const float StretchMm = 3f;
        public const float RollMm = 18f;
        public const float OffCenter = 0.45f;

        /// <summary>照同一個設定做 seconds 秒。</summary>
        public static void Run(MilkSteam m, float dt, float seconds, float steam, float depthMm, float offCenter = OffCenter)
        {
            int steps = (int)Math.Round(seconds / dt);
            for (int i = 0; i < steps; i++) m.Step(dt, steam, depthMm, offCenter);
        }

        /// <summary>捲到溫度到了就停（最多 maxSeconds 秒）。</summary>
        public static void RollUntil(MilkSteam m, float dt, float tempC, float depthMm = RollMm, float offCenter = OffCenter, float steam = 1f, float maxSeconds = 180f)
        {
            int max = (int)Math.Round(maxSeconds / dt);
            for (int i = 0; m.TempC < tempC && i < max; i++) m.Step(dt, steam, depthMm, offCenter);
        }

        /// <summary>關著蒸氣放 seconds 秒。</summary>
        public static void Rest(MilkSteam m, float dt, float seconds)
        {
            int steps = (int)Math.Round(seconds / dt);
            for (int i = 0; i < steps; i++) m.Step(dt, 0f, RollMm, OffCenter);
        }

        /// <summary>常見的做法：冷牛奶進氣 stretchSeconds 秒、沉下去捲到 stopC、關蒸氣。</summary>
        public static MilkSteam Standard(MilkSettings s, float milkG, float stretchSeconds, float stopC, float dt = Dt)
        {
            var m = new MilkSteam(s, milkG);
            Run(m, dt, stretchSeconds, 1f, StretchMm);
            RollUntil(m, dt, stopC);
            m.Step(dt, 0f, RollMm, OffCenter);
            return m;
        }

        /// <summary>從冰牛奶捲到 tempC 要幾秒。</summary>
        public static float SecondsToHeat(MilkSettings s, float milkG, float steam, float tempC)
        {
            var m = new MilkSteam(s, milkG);
            float t = 0f;
            const float dt = 1f / 120f;
            while (m.TempC < tempC && t < 600f)
            {
                m.Step(dt, steam, RollMm, OffCenter);
                t += dt;
            }
            return t;
        }
    }
}
