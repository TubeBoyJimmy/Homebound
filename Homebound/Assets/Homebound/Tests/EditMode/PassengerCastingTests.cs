using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Homebound.Core;
using Homebound.Runtime.Passengers;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 乘客的「選角」（PassengerCasting，2026-12-07；docs/passenger-integration-plan.md §3.4 避免「複製人」的規則）：
    /// 同樣的種子結果相同；整副牌發完之前沒有兩個一樣的人；相鄰的人不會同款又同色、同性別的不會同臉又同髮型；
    /// 灰髮只配年長的臉；裙裝沒過 R16 的檢查時衣服不上場、臉和頭髮照樣借出；同一張臉不會太多。
    /// 只測邏輯（不需要模型檔）：部件清單照目錄的六個母版，相鄰關係模擬車廂（7 人一排的長椅，加上站著的人）。
    /// </summary>
    public class PassengerCastingTests
    {
        const int Seeds = 100;

        static PassengerCasting.Pool Pool(bool sumiOutfit = false)
        {
            var pool = new PassengerCasting.Pool { MaleShare = 0.55f };
            pool.Parts.Add(new PassengerCasting.Part { Id = "f_aoi", Sex = PassengerSex.Female, MaxAge = 43, OutfitUsable = true, PaletteCount = 6 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "f_ritsu", Sex = PassengerSex.Female, MaxAge = 50, OutfitUsable = true, PaletteCount = 6 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "f_sumi", Sex = PassengerSex.Female, MaxAge = 38, OutfitUsable = sumiOutfit, PaletteCount = 5 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "m_navy", Sex = PassengerSex.Male, MaxAge = 42, OutfitUsable = true, PaletteCount = 6 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "m_teal", Sex = PassengerSex.Male, MaxAge = 37, OutfitUsable = true, PaletteCount = 6 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "m_camel", Sex = PassengerSex.Male, MaxAge = 57, OutfitUsable = true, PaletteCount = 6 });
            pool.HairColors.Add(new PassengerCasting.HairColor { Id = "black", MinAge = 0 });
            pool.HairColors.Add(new PassengerCasting.HairColor { Id = "dark_brown", MinAge = 0 });
            pool.HairColors.Add(new PassengerCasting.HairColor { Id = "brown", MinAge = 0 });
            pool.HairColors.Add(new PassengerCasting.HairColor { Id = "gray", MinAge = 45 });
            pool.HairColors.Add(new PassengerCasting.HairColor { Id = "silver", MinAge = 50 });
            return pool;
        }

        /// <summary>模擬車廂的相鄰關係：前 seated 人坐在 7 人一排的長椅上（隔壁座位相鄰），其餘站著（每人和 3 個別人相鄰）。</summary>
        static List<IReadOnlyList<int>> CarNeighbours(int count, int seated, int seed)
        {
            var sets = new List<HashSet<int>>();
            for (int i = 0; i < count; i++) sets.Add(new HashSet<int>());
            for (int i = 0; i < seated; i++)
                if (i % 7 != 0)
                {
                    sets[i].Add(i - 1);
                    sets[i - 1].Add(i);
                }
            var rng = new DeterministicRandom((ulong)(seed * 7919 + 13));
            for (int i = seated; i < count; i++)
                for (int k = 0; k < 3; k++)
                {
                    int j = rng.NextInt(0, count);
                    if (j == i) continue;
                    sets[i].Add(j);
                    sets[j].Add(i);
                }
            return sets.Select(s => (IReadOnlyList<int>)s.OrderBy(x => x).ToList()).ToList();
        }

        static List<PassengerCasting.Look> Cast(PassengerCasting.Pool pool, int count, int seed, out PassengerCasting.Stats stats,
            out List<IReadOnlyList<int>> neighbours)
        {
            neighbours = CarNeighbours(count, Math.Min(count, 56), seed);
            return PassengerCasting.Cast(pool, count, neighbours, DeterministicRandom.For(seed, 0, "passenger-look:test"), out stats);
        }

        [Test]
        public void SameSeed_GivesTheSameCast_AndAnotherSeedDiffers()
        {
            PassengerCasting.Pool pool = Pool();
            List<PassengerCasting.Look> a = Cast(pool, 83, 7, out _, out _);
            List<PassengerCasting.Look> b = Cast(pool, 83, 7, out _, out _);
            List<PassengerCasting.Look> c = Cast(pool, 83, 8, out _, out _);
            Assert.AreEqual(83, a.Count);
            CollectionAssert.AreEqual(a.Select(Describe), b.Select(Describe), "同樣的種子要排出同樣的結果");
            CollectionAssert.AreNotEqual(a.Select(Describe), c.Select(Describe), "換一個種子結果不同");
        }

        [Test]
        public void CrowdedCar_HasNoClones()
        {
            PassengerCasting.Pool pool = Pool();
            foreach (int count in new[] { 8, 39, 83 })
                for (int seed = 0; seed < Seeds; seed++)
                {
                    List<PassengerCasting.Look> looks = Cast(pool, count, seed, out PassengerCasting.Stats stats, out _);
                    Assert.AreEqual(count, looks.Count);
                    Assert.AreEqual(count, looks.Select(l => l.Key).Distinct().Count(),
                        $"{count} 人、種子 {seed}：沒有兩個人的「臉＋髮型＋髮色＋衣服」一樣（只換顏色不算不同）");
                    Assert.AreEqual(count, stats.DistinctKeys);
                    Assert.AreEqual(0, stats.Reshuffles, "六個母版的組合夠 83 人用，不用重新洗牌");
                    Assert.AreEqual(count, stats.Male + stats.Female);
                    // 不看顏色的款式（臉＋髮型＋衣服）：男 3×3×3 = 27 種、女 3×3×2 = 18 種（澄的裙裝不上場）。
                    // 每一種先各發一張：人數不超過種數時幾乎每個人的款式都不同；超過時所有款式都用上
                    Assert.AreEqual(looks.Select(l => l.Shape).Distinct().Count(), stats.DistinctShapes);
                    int expected = Math.Min(stats.Male, 27) + Math.Min(stats.Female, 18);
                    Assert.GreaterOrEqual(stats.DistinctShapes, expected - 3,
                        $"{count} 人、種子 {seed}：款式（臉＋髮型＋衣服）要先全部輪過一遍（男 {stats.Male}、女 {stats.Female}）");
                }
        }

        [Test]
        public void Neighbours_NeverMatch()
        {
            PassengerCasting.Pool pool = Pool();
            int pairs = 0, sameOutfit = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                List<PassengerCasting.Look> looks = Cast(pool, 83, seed, out PassengerCasting.Stats stats, out List<IReadOnlyList<int>> neighbours);
                for (int i = 0; i < looks.Count; i++)
                    foreach (int j in neighbours[i])
                    {
                        if (j >= i) continue;
                        pairs++;
                        PassengerCasting.Look a = looks[i], b = looks[j];
                        if (a.Outfit == b.Outfit)
                        {
                            sameOutfit++;
                            Assert.AreNotEqual(a.Palette, b.Palette, $"種子 {seed}：相鄰的人撞款時配色一定不同（{i}、{j}）");
                        }
                        Assert.IsFalse(a.Sex == b.Sex && a.Face == b.Face && a.Hair == b.Hair,
                            $"種子 {seed}：相鄰的同性別的人，臉和髮型至少一項不同（{i}、{j}）");
                    }
                Assert.AreEqual(0, stats.NeighbourSameOutfitAndPalette);
                Assert.AreEqual(0, stats.NeighbourSameFaceAndHair);
            }
            Assert.Greater(pairs, 1000);
            Assert.Less(sameOutfit / (float)pairs, 0.02f, $"相鄰撞款要很少（{sameOutfit}／{pairs}）；五款衣服、站著的人周圍有很多人時才會發生");
        }

        [Test]
        public void GrayHair_OnlyGoesWithOlderFaces()
        {
            PassengerCasting.Pool pool = Pool();
            bool sawGray = false;
            for (int seed = 0; seed < Seeds; seed++)
                foreach (PassengerCasting.Look look in Cast(pool, 83, seed, out _, out _))
                {
                    PassengerCasting.HairColor colour = pool.HairColors[look.HairColor];
                    Assert.GreaterOrEqual(pool.Parts[look.Face].MaxAge, colour.MinAge, $"{colour.Id} 不能配 {pool.Parts[look.Face].Id} 的臉");
                    if (colour.MinAge > 0) sawGray = true;
                }
            Assert.IsTrue(sawGray, "年長的臉要抽得到灰髮、銀髮");
        }

        [Test]
        public void SkirtOutfit_StaysOffStage_ButLendsItsHairAndFace()
        {
            PassengerCasting.Pool pool = Pool(sumiOutfit: false);
            int sumi = pool.Parts.FindIndex(p => p.Id == "f_sumi");
            bool hair = false, face = false;
            for (int seed = 0; seed < Seeds; seed++)
                foreach (PassengerCasting.Look look in Cast(pool, 83, seed, out _, out _))
                {
                    Assert.AreNotEqual(sumi, look.Outfit, "沒過 R16 檢查的裙裝不能上場");
                    Assert.IsTrue(pool.Parts[look.Outfit].OutfitUsable);
                    Assert.AreEqual(look.Sex, pool.Parts[look.Outfit].Sex);
                    Assert.AreEqual(look.Sex, pool.Parts[look.Hair].Sex, "頭髮來自同性別的母版");
                    Assert.AreEqual(look.Sex, pool.Parts[look.Face].Sex, "臉來自同性別的母版");
                    Assert.Less(look.Palette, pool.Parts[look.Outfit].PaletteCount);
                    hair |= look.Hair == sumi;
                    face |= look.Face == sumi;
                }
            Assert.IsTrue(hair && face, "裙裝母版的頭髮和臉照樣借給別的衣服用");

            // 檢查通過之後衣服也會上場
            PassengerCasting.Pool verified = Pool(sumiOutfit: true);
            Assert.IsTrue(Enumerable.Range(0, 20).Any(seed => Cast(verified, 83, seed, out _, out _).Any(l => l.Outfit == sumi)));
        }

        [Test]
        public void NoFace_TakesOverTheCar_AndTheSexMixIsAboutRight()
        {
            PassengerCasting.Pool pool = Pool();
            int male = 0, total = 0;
            for (int seed = 0; seed < Seeds; seed++)
            {
                List<PassengerCasting.Look> looks = Cast(pool, 83, seed, out PassengerCasting.Stats stats, out _);
                Assert.LessOrEqual(stats.FaceCapExceeded, 3, $"種子 {seed}：同一張臉的上限是「盡量」，只有找不到合規的牌時才會超過");
                foreach (PassengerSex sex in new[] { PassengerSex.Female, PassengerSex.Male })
                {
                    int people = looks.Count(l => l.Sex == sex);
                    int faces = pool.Parts.Count(p => p.Sex == sex);
                    int cap = (int)Math.Ceiling(people / (double)faces * 1.5) + 4; // 上限是「盡量」；換性別的人也算在原本的性別裡，多留幾個
                    foreach (IGrouping<int, PassengerCasting.Look> g in looks.Where(l => l.Sex == sex).GroupBy(l => l.Face))
                        Assert.LessOrEqual(g.Count(), cap, $"種子 {seed}：{pool.Parts[g.Key].Id} 的臉太多了");
                }
                male += stats.Male;
                total += looks.Count;
            }
            Assert.AreEqual(0.55f, male / (float)total, 0.05f, "男性的比例大約是設定的 55%");
        }

        [Test]
        public void TinyPool_RepeatsLooks_ButNeighboursStillDifferInColour()
        {
            // 只有一男一女兩個母版（例如模型檔只放了兩個）：一定會重複，但相鄰的人至少配色不同
            var pool = new PassengerCasting.Pool { MaleShare = 0.5f };
            pool.Parts.Add(new PassengerCasting.Part { Id = "f", Sex = PassengerSex.Female, MaxAge = 40, PaletteCount = 6 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "m", Sex = PassengerSex.Male, MaxAge = 40, PaletteCount = 6 });
            pool.HairColors.Add(new PassengerCasting.HairColor { Id = "black", MinAge = 0 });
            for (int seed = 0; seed < 30; seed++)
            {
                // 只有長椅（每人最多兩個鄰居）：六種配色一定錯得開
                var neighbours = CarNeighbours(42, 42, seed);
                List<PassengerCasting.Look> looks = PassengerCasting.Cast(pool, 42, neighbours, DeterministicRandom.For(seed, 0, "t"), out PassengerCasting.Stats stats);
                Assert.AreEqual(42, looks.Count);
                Assert.Greater(stats.Reshuffles, 0, "兩個母版不夠 42 人用，會重複");
                Assert.AreEqual(0, stats.NeighbourSameOutfitAndPalette, "撞款時配色不同");
            }
        }

        [Test]
        public void OnlyMaleOutfits_GivesAnAllMaleCar_AndNoOutfitsGivesNobody()
        {
            var pool = new PassengerCasting.Pool();
            pool.Parts.Add(new PassengerCasting.Part { Id = "m", Sex = PassengerSex.Male, MaxAge = 40 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "f", Sex = PassengerSex.Female, MaxAge = 40, OutfitUsable = false });
            List<PassengerCasting.Look> looks = PassengerCasting.Cast(pool, 10, null, DeterministicRandom.For(1, 0, "t"), out PassengerCasting.Stats stats);
            Assert.AreEqual(10, looks.Count);
            Assert.IsTrue(looks.All(l => l.Sex == PassengerSex.Male && l.Outfit == 0 && l.HairColor == -1));
            Assert.AreEqual(10, stats.Male);

            pool.Parts[0].OutfitUsable = false;
            Assert.IsEmpty(PassengerCasting.Cast(pool, 10, null, DeterministicRandom.For(1, 0, "t"), out _), "沒有可以上場的衣服就沒有乘客（乘客系統會改用人偶）");
        }

        static string Describe(PassengerCasting.Look l)
        {
            return $"{l.Sex}|{l.Outfit}|{l.Hair}|{l.Face}|{l.HairColor}|{l.Palette}|{l.HeightT:F4}|{l.KneeT:F4}";
        }
    }
}
