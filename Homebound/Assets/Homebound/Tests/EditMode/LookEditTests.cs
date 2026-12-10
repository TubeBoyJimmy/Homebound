using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Look;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 她的造型（第八批 W4-C）：色彩數學、換色的規則、顏色表的兩個檢查（和皮膚的對比、不會亮到發光）、材質的分類、造型的資料和小檔的位置、打開畫面的條件。
    /// 小檔的測試一律把存檔的路徑換到暫存資料夾（造型的小檔跟著走），不碰真正的存檔資料夾。
    /// </summary>
    public class LookEditTests
    {
        // ================================================================ 色彩數學

        [Test]
        public void OkLab_RoundTrips_AndGamutMapStaysInsideTheBox()
        {
            var rng = new System.Random(20261210);
            for (int i = 0; i < 500; i++)
            {
                var c = new Color((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble(), 1f);
                Color back = LookColor.ToLinear(LookColor.ToLab(c));
                Assert.AreEqual(c.r, back.r, 1e-3f);
                Assert.AreEqual(c.g, back.g, 1e-3f);
                Assert.AreEqual(c.b, back.b, 1e-3f);
                var wild = new Lab((float)rng.NextDouble(), (float)(rng.NextDouble() - 0.5) * 0.6f, (float)(rng.NextDouble() - 0.5) * 0.6f);
                Lab mapped = LookColor.GamutMap(wild, LookSpec.MaxAlbedoLinear);
                Color rgb = LookColor.ToLinear(mapped);
                Assert.That(Mathf.Max(rgb.r, Mathf.Max(rgb.g, rgb.b)), Is.LessThanOrEqualTo(LookSpec.MaxAlbedoLinear + 2e-3f), "收進 0–上限");
                Assert.That(Mathf.Min(rgb.r, Mathf.Min(rgb.g, rgb.b)), Is.GreaterThanOrEqualTo(-2e-3f));
                if (mapped.C > 0.01f && wild.C > 0.01f) Assert.AreEqual(0f, Mathf.DeltaAngle(wild.H * Mathf.Rad2Deg, mapped.H * Mathf.Rad2Deg), 0.5f, "收的時候色相不變");
            }
        }

        // ================================================================ 換色的規則

        static Lab Srgb(int r, int g, int b) => LookColor.FromSrgb255ToLab(r, g, b);

        [Test]
        public void Transform_MapsTheMainColorToTheTarget_AndKeepsTheShadingOrder()
        {
            Lab navy = Srgb(42, 53, 72);
            foreach (LookSwatch target in LookSpec.ClothColors)
            {
                LookTransform t = LookTransform.Build(navy, target.Lab);
                Lab main = t.Apply(navy);
                Assert.Less(LookColor.Distance(main, LookColor.GamutMap(target.Lab, LookSpec.MaxAlbedoLinear)), 0.01f, target.Name + "：主要的顏色換成目標");
                // 同一塊布上的筆觸：暗的還是比較暗、亮的還是比較亮（順序不會反過來）
                float previous = -1f;
                for (int step = -6; step <= 6; step++)
                {
                    Lab shade = new Lab(navy.L + step * 0.02f, navy.a * (1f + step * 0.05f), navy.b * (1f + step * 0.05f));
                    float l = t.Apply(shade).L;
                    Assert.Greater(l, previous - 1e-5f, $"{target.Name}：明暗的順序保留（第 {step} 級）");
                    previous = l;
                }
            }
        }

        [Test]
        public void Transform_WhiteAndBlackCanBeMade_WithVisibleFolds_AndWhiteStaysUnderTheBloomLimit()
        {
            Lab navy = Srgb(42, 53, 72);
            LookSwatch white = LookSpec.FindSwatch(LookPart.Outer, "white");
            LookSwatch black = LookSpec.FindSwatch(LookPart.Outer, "black");
            LookTransform toWhite = LookTransform.Build(navy, white.Lab);
            Lab w = toWhite.Apply(navy);
            Assert.Greater(w.L, 0.9f, "深色的衣服換成白色：明度夠（不是灰泥）");
            Assert.Less(w.C, 0.03f, "白色沒有色偏");
            Lab fold = toWhite.Apply(new Lab(navy.L - 0.04f, navy.a * 0.9f, navy.b * 0.9f));
            Assert.Greater(w.L - fold.L, 0.05f, "白布上的皺褶看得出來（明暗的倍率放大了深色布上的小筆觸）");
            Lab highlight = toWhite.Apply(new Lab(0.99f, 0f, 0f));
            Color hl = LookColor.ToLinear(highlight);
            Assert.LessOrEqual(Mathf.Max(hl.r, Mathf.Max(hl.g, hl.b)), LookSpec.MaxAlbedoLinear + 2e-3f, "最亮的地方也不超過上限（後製的泛光不會讓它發光）");

            Lab shirt = Srgb(240, 236, 224);
            LookTransform toBlack = LookTransform.Build(shirt, black.Lab);
            Lab k = toBlack.Apply(shirt);
            Assert.Less(k.L, 0.3f, "淺色換成黑色");
            Assert.Greater(k.L, LookSpec.MinLightness - 1e-4f, "黑色也留一點層次，不是死黑");
            Assert.Less(k.C, 0.03f);
        }

        [Test]
        public void Transform_KeepsNeutralDetailsNeutral_AndDesignDifferencesAsTheyWere()
        {
            Lab navy = Srgb(42, 53, 72);
            Lab burgundy = LookSpec.FindSwatch(LookPart.Outer, "burgundy").Lab;
            LookTransform t = LookTransform.Build(navy, burgundy);
            Lab whiteTrim = t.Apply(Srgb(238, 238, 236));
            Assert.Less(whiteTrim.C, 0.03f, "海軍藍外套上的白色滾邊，換成酒紅之後還是白的（沒有染到顏色）");
            Assert.Greater(whiteTrim.L, 0.85f);
            Lab blackButton = t.Apply(Srgb(16, 16, 18));
            Assert.Less(blackButton.C, 0.035f, "黑色的扣子還是黑的");
            // 同一件衣服的另一個材質（翻領比外衣淺一點）：用「設計的換色」，換色後還是淺一點，而不是被放大成另一個顏色
            LookTransform design = LookTransform.BuildDesign(navy, LookSpec.FindSwatch(LookPart.Outer, "camel").Lab);
            Lab lapel = Srgb(58, 72, 97);
            float before = lapel.L - navy.L;
            float after = design.Apply(lapel).L - design.Apply(navy).L;
            Assert.AreEqual(before, after, 0.02f, "翻領和外衣的明度差照原樣");
        }

        [Test]
        public void Transform_FromNeutralBlackHair_GivesTheTargetHue_AndKeepsStrandContrast()
        {
            Lab black = Srgb(40, 39, 50);
            foreach (LookSwatch target in LookSpec.HairColors)
            {
                LookTransform t = LookTransform.Build(black, target.Lab);
                Lab main = t.Apply(black);
                Lab strand = t.Apply(new Lab(black.L - 0.03f, black.a, black.b));
                Assert.Less(LookColor.Distance(main, LookColor.GamutMap(target.Lab, LookSpec.MaxAlbedoLinear)), 0.01f, target.Name);
                Assert.Greater(main.L - strand.L, 0.015f, target.Name + "：髮絲的暗線留著");
                if (target.Lab.C > 0.03f)
                    Assert.AreEqual(0f, Mathf.DeltaAngle(target.Lab.H * Mathf.Rad2Deg, strand.H * Mathf.Rad2Deg), 25f, target.Name + "：暗的髮絲也是同一個色相（不會殘留原本的顏色）");
            }
        }

        [Test]
        public void Outline_PlainDarkLinesStay_TintedLinesFollowTheTarget()
        {
            Lab brownHair = Srgb(110, 70, 48);
            Lab blue = LookSpec.FindSwatch(LookPart.Hair, "blue_black").Lab;
            LookTransform t = LookTransform.Build(brownHair, blue);
            var plain = new Color(0.058f, 0.036f, 0.053f, 1f);
            Assert.AreEqual(plain, t.OutlineLinear(plain), "一般的深色線不動（每件衣服和皮膚常常共用同一個描邊色）");
            Color tinted = LookColor.ToLinear(Srgb(70, 40, 24));
            Lab after = LookColor.ToLab(t.OutlineLinear(tinted));
            Assert.AreEqual(0f, Mathf.DeltaAngle(blue.H * Mathf.Rad2Deg, after.H * Mathf.Rad2Deg), 20f, "照頭髮的顏色調的深棕描邊換成新的色相（不會留著一圈棕色的線）");
            Assert.Less(after.L, t.Apply(brownHair).L, "描邊還是比頭髮暗");
        }

        [Test]
        public void Brows_FollowHairPartly_AndStayDarkerThanTheHair()
        {
            Lab blackHair = Srgb(40, 39, 50);
            Lab honey = LookSpec.FindSwatch(LookPart.Hair, "honey").Lab;
            float cap = honey.L - LookSpec.BrowDarkerThanHair;
            LookTransform design = LookTransform.BuildDesign(blackHair, honey);
            Lab brow = Srgb(26, 20, 18);
            LookTransform t = LookTransform.Build(brow, design.Apply(brow), LookSpec.BrowStrength, cap);
            Lab after = t.Apply(brow);
            Assert.Greater(after.L, brow.L + 0.05f, "眉毛跟著變淺一點");
            Assert.LessOrEqual(after.L, cap + 1e-4f, "眉毛比頭髮暗");

            // 2026-12-10 實測抓到的：帶一點藍的黑髮（色相幾乎沒有意義）換成栗色時，暖棕色的眉毛被轉成相反的顏色（綠色）
            Lab chestnut = LookSpec.FindSwatch(LookPart.Hair, "chestnut").Lab;
            LookTransform toChestnut = LookTransform.BuildDesign(blackHair, chestnut);
            Lab browTarget = toChestnut.Apply(brow);
            Lab browAfter = LookTransform.Build(brow, browTarget, LookSpec.BrowStrength, chestnut.L - LookSpec.BrowDarkerThanHair).Apply(brow);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(chestnut.H * Mathf.Rad2Deg, browAfter.H * Mathf.Rad2Deg)), 60f, "眉毛是暖的棕色（和栗色同一邊），不是綠色");
        }

        // ================================================================ 顏色表的兩個檢查

        static IEnumerable<LookChoice> EveryChoice(LookPart part)
        {
            foreach (LookSwatch s in LookSpec.SwatchesFor(part))
                for (int tone = -LookSpec.FineSteps; tone <= LookSpec.FineSteps; tone++)
                    for (int vivid = -LookSpec.FineSteps; vivid <= LookSpec.FineSteps; vivid++)
                        yield return new LookChoice(part, s.Id, tone, vivid);
        }

        [Test]
        public void Palette_CountsNamesAndPresets()
        {
            Assert.That(LookSpec.HairColors.Length, Is.InRange(10, 14), "髮色 12 種上下");
            Assert.That(LookSpec.EyeColors.Length, Is.InRange(8, 12), "瞳色 10 種上下");
            Assert.That(LookSpec.ClothColors.Length, Is.InRange(8, 12), "衣服 10 種上下");
            Assert.AreEqual(6, LookSpec.Presets.Length, "預設的組合六組");
            foreach (LookSwatch[] table in new[] { LookSpec.HairColors, LookSpec.EyeColors, LookSpec.ClothColors })
            {
                Assert.AreEqual(table.Length, table.Select(s => s.Id).Distinct().Count(), "代號不重複");
                Assert.AreEqual(table.Length, table.Select(s => s.Name).Distinct().Count(), "名字不重複");
                foreach (LookSwatch s in table)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(s.Name), s.Id);
                    Assert.IsFalse(s.Name.StartsWith("#"), s.Id + "：名字要看得懂，不是色碼");
                }
            }
            foreach (LookPreset p in LookSpec.Presets)
                foreach (KeyValuePair<LookPart, string> kv in p.Colors)
                    Assert.IsNotNull(LookSpec.FindSwatch(kv.Key, kv.Value), $"{p.Name}：{kv.Key} 的 {kv.Value} 要在顏色表裡");
            Assert.IsNotNull(LookSpec.FindSwatch(LookPart.Outer, "white"), "做得出白色");
            Assert.IsNotNull(LookSpec.FindSwatch(LookPart.Outer, "black"), "做得出黑色");
        }

        [Test]
        public void Palette_HairKeepsContrastWithEverySkin_EvenWhenFineTunedLighter()
        {
            Color32 d = LookSpec.DefaultSkinSrgb;
            Lab defaultSkin = Srgb(d.r, d.g, d.b);
            foreach (LookSwatch s in LookSpec.HairColors)
            {
                // 顏色表本身就要和常見的淺膚色有足夠的對比（不靠自動壓暗）
                Assert.GreaterOrEqual(LookColor.Distance(s.Lab, defaultSkin), LookSpec.HairSkinMinDistance, s.Name + "：和預設的膚色");
                Assert.LessOrEqual(s.Lab.L, defaultSkin.L - LookSpec.HairBelowSkinLightness + 1e-4f, s.Name + "：比預設的膚色暗");
            }
            foreach (Color32 skin in LookSpec.TestSkinsSrgb)
            {
                Lab sk = Srgb(skin.r, skin.g, skin.b);
                foreach (LookChoice c in EveryChoice(LookPart.Hair))
                {
                    Lab t = LookSelection.TargetOf(c, default, sk).Value;
                    Assert.GreaterOrEqual(LookColor.Distance(t, sk), LookSpec.HairSkinMinDistance - 1e-3f, $"{c}：頭髮不會和臉糊在一起（膚色 {skin}）");
                    Assert.LessOrEqual(t.L, sk.L - LookSpec.HairBelowSkinLightness + 1e-3f, $"{c}：比膚色暗（膚色 {skin}）");
                }
            }
        }

        [Test]
        public void Palette_NeverBrighterThanTheBloomLimit_AndNotNeon()
        {
            Color32 d = LookSpec.DefaultSkinSrgb;
            Lab skin = Srgb(d.r, d.g, d.b);
            foreach (LookPart part in LookParts.Choosable)
                foreach (LookChoice c in EveryChoice(part))
                {
                    Lab t = LookSelection.TargetOf(c, default, skin).Value;
                    Color rgb = LookColor.ToLinear(t);
                    Assert.LessOrEqual(Mathf.Max(rgb.r, Mathf.Max(rgb.g, rgb.b)), LookSpec.MaxAlbedoLinear + 2e-3f, $"{LookText.PartName(part)} {c}：不會亮到在後製下發光");
                    Assert.LessOrEqual(t.C, LookSpec.MaxChromaFor(part) + 1e-3f, $"{LookText.PartName(part)} {c}：不是螢光色");
                }
        }

        // ================================================================ 材質的分類

        [TestCase("F00_000_Hair_00_HAIR", LookPart.Hair)]
        [TestCase("N00_000_00_HairBack_00_HAIR (Instance)", LookPart.Hair)]
        [TestCase("M00_000_00_EyeIris_00_EYE", LookPart.Eyes)]
        [TestCase("M00_000_00_EyeWhite_00_EYE", LookPart.Locked)]
        [TestCase("M00_000_00_EyeHighlight_00_EYE", LookPart.Locked)]
        [TestCase("M00_000_00_Face_00_SKIN", LookPart.Locked)]
        [TestCase("M00_001_01_Body_00_SKIN", LookPart.Locked)]
        [TestCase("M00_000_00_FaceMouth_00_FACE", LookPart.Locked)]
        [TestCase("M00_000_00_FaceBrow_00_FACE", LookPart.Brows)]
        [TestCase("M00_000_00_FaceEyelash_00_FACE", LookPart.Lashes)]
        [TestCase("M00_000_00_FaceEyeline_00_FACE", LookPart.Lashes)]
        [TestCase("N00_002_03_Tops_01_CLOTH", LookPart.Tops)]
        [TestCase("N00_010_01_Onepiece_00_CLOTH", LookPart.Tops)]
        [TestCase("M00_001_01_Bottoms_01_CLOTH", LookPart.Bottoms)]
        [TestCase("M00_001_01_Shoes_01_CLOTH", LookPart.Shoes)]
        [TestCase("N00_000_00_Accessory_01_CLOTH", LookPart.Accessory)]
        [TestCase("HB_02-Teal-Field-Jacket_shirt", LookPart.Tops)]
        [TestCase("HB_03-Camel-Trench_tie", LookPart.Accessory)]
        [TestCase("HB_01-Navy-Tailoring_outer", LookPart.Outer)]
        [TestCase("髪", LookPart.Hair)]
        [TestCase("ベースヘア", LookPart.Hair)]
        [TestCase("栗色髮髻", LookPart.Hair)]
        [TestCase("瞳", LookPart.Eyes)]
        [TestCase("顔肌", LookPart.Locked)]
        [TestCase("手部與頸部", LookPart.Locked)]
        [TestCase("白目", LookPart.Locked)]
        [TestCase("まゆげ", LookPart.Brows)]
        [TestCase("まつげ", LookPart.Lashes)]
        [TestCase("アイライン", LookPart.Lashes)]
        [TestCase("パンプス", LookPart.Shoes)]
        [TestCase("外衣", LookPart.Outer)]
        [TestCase("翻領", LookPart.Outer)]
        [TestCase("襯衣", LookPart.Tops)]
        [TestCase("褲料", LookPart.Bottoms)]
        [TestCase("眉框眼鏡與鏡腳", LookPart.Accessory)]
        public void Classifier_ByMaterialName(string name, LookPart expected)
        {
            LookClassifier.Kind kind = LookClassifier.ByMaterialName(name, out LookPart part, out string reason);
            Assert.AreEqual(LookClassifier.Kind.Part, kind, $"{name}：{reason}");
            Assert.AreEqual(expected, part, $"{name}：{reason}");
        }

        [TestCase("金屬", LookClassifier.Kind.Metal)]
        [TestCase("霧金鼻橋與下框", LookClassifier.Kind.Metal)]
        [TestCase("HB_01-Navy-Tailoring_hardware", LookClassifier.Kind.Metal)]
        [TestCase("縫線", LookClassifier.Kind.Detail)]
        [TestCase("滾邊", LookClassifier.Kind.Detail)]
        [TestCase("暗部", LookClassifier.Kind.Detail)]
        [TestCase("HB_02-Teal-Field-Jacket_thread", LookClassifier.Kind.Detail)]
        [TestCase("HB_01-Navy-Tailoring_collar", LookClassifier.Kind.Piece)]
        [TestCase("Material.003", LookClassifier.Kind.Unknown)]
        public void Classifier_MetalDetailsPiecesAndUnknown(string name, LookClassifier.Kind expected)
        {
            Assert.AreEqual(expected, LookClassifier.ByMaterialName(name, out _, out string reason), $"{name}：{reason}");
        }

        [Test]
        public void Classifier_DetailsVoteByTheMeshNames()
        {
            Assert.AreEqual(LookPart.Bottoms, LookClassifier.VoteDetail(new[] { "西褲外側窄縫・-1", "西褲外側窄縫・1" }, true, out _), "西褲的滾邊跟著下身");
            var buttons = new List<string> { "鞋口深襪・左", "鞋口深襪・右" };
            for (int i = 0; i < 12; i++) buttons.Add("雙排鈕扣・扣眼" + i);
            Assert.AreEqual(LookPart.Other, LookClassifier.VoteDetail(buttons, true, out _), "大多是扣眼的暗部：不換");
            Assert.AreEqual(LookPart.Outer, LookClassifier.VoteDetail(new[] { "領邊車線・-1", "領邊車線・1" }, true, out _), "領子的車線：有外套歸外套");
            Assert.AreEqual(LookPart.Tops, LookClassifier.VoteDetail(new[] { "領邊車線・-1" }, false, out _), "沒有外套時歸上衣");
            Assert.AreEqual(LookPart.Tops, LookClassifier.GarmentOfRenderer("內搭與前領口完整接縫", true), "真的衣服的名字（內搭）比衣服的一片（領）優先");
            Assert.AreEqual(LookPart.Shoes, LookClassifier.GarmentOfRenderer("不透明褲襪・右", true), "褲襪：名稱最後面的「襪」算數");
        }

        [Test]
        public void Overrides_FileRulesLoad_AndExtraRulesWin()
        {
            Assert.IsTrue(LookPartOverrides.TryFind("HB_F_03_Sumi.vrm", "", "襯衣", out LookPart brooch), "檔案裡的規則讀得到");
            Assert.AreEqual(LookPart.Accessory, brooch);
            Assert.IsFalse(LookPartOverrides.TryFind("HB_F_01_Aoi.vrm", "", "襯衣", out _), "別的模型不受影響");
            try
            {
                LookPartOverrides.Extra.Add(new LookPartOverrides.Rule { model = "*", material = "Material.003", part = "Bottoms" });
                Assert.IsTrue(LookPartOverrides.TryFind("x.vrm", "", "Material.003 (Instance)", out LookPart p));
                Assert.AreEqual(LookPart.Bottoms, p, "「 (Instance)」也比對得到");
            }
            finally
            {
                LookPartOverrides.Extra.Clear();
            }
        }

        // ================================================================ 造型的資料、小檔

        [Test]
        public void Book_RoundTrips_AndKeepsHairPersonal_ClothesPerModel()
        {
            var book = new LookBook();
            var a = new LookSelection();
            a.Set(LookPart.Hair, "chestnut", 1, 0);
            a.Set(LookPart.Eyes, "amber");
            a.Set(LookPart.Outer, "camel", 0, -1);
            book.Store("aaaa", "a.vrm", a);
            var b = new LookSelection();
            b.Set(LookPart.Hair, "chestnut", 1, 0);
            b.Set(LookPart.Eyes, "amber");
            b.Set(LookPart.Bottoms, "black");
            book.Store("bbbb", "b.vrm", b);

            LookBook back = LookBook.FromJson(book.ToJson());
            LookSelection forA = back.SelectionFor("aaaa");
            Assert.AreEqual("chestnut", forA.Get(LookPart.Hair).color);
            Assert.AreEqual(1, forA.Get(LookPart.Hair).tone);
            Assert.AreEqual("camel", forA.Get(LookPart.Outer).color);
            Assert.AreEqual(-1, forA.Get(LookPart.Outer).vivid);
            Assert.IsTrue(forA.Get(LookPart.Bottoms).IsOriginal, "a 的下身沒有選：原本的顏色");
            LookSelection forB = back.SelectionFor("bbbb");
            Assert.AreEqual("black", forB.Get(LookPart.Bottoms).color);
            Assert.IsTrue(forB.Get(LookPart.Outer).IsOriginal, "衣服照模型檔各自記");
            LookSelection other = back.SelectionFor("cccc");
            Assert.AreEqual("chestnut", other.Get(LookPart.Hair).color, "沒記過的模型：髮色、瞳色延續");
            Assert.IsTrue(other.Get(LookPart.Outer).IsOriginal, "沒記過的模型：衣服是原本的顏色");
        }

        [Test]
        public void Book_ReadsOldOrOddFilesSafely()
        {
            Assert.Throws<ArgumentException>(() => LookBook.FromJson("這不是 JSON"));
            Assert.Throws<ArgumentException>(() => LookBook.FromJson("{\"format\":\"homebound-outfits\",\"version\":1}"));
            LookBook book = LookBook.FromJson("{\"format\":\"homebound-look\",\"version\":1,\"hair\":{\"part\":\"Hair\",\"color\":\"no_such_color\",\"tone\":9,\"vivid\":-9}}");
            Assert.AreEqual("", book.hair.color, "看不懂的顏色當作原本的顏色");
            Assert.AreEqual(LookSpec.FineSteps, book.hair.tone, "微調限制在範圍內");
            Assert.AreEqual(-LookSpec.FineSteps, book.hair.vivid);
            Assert.IsNotNull(book.eyes, "缺的欄位補預設值");
            Assert.IsNotNull(book.models);
            Assert.IsTrue(new LookBook().IsEmpty);
        }

        [Test]
        public void Store_FollowsTheSavePath_AndTestModeWithoutOverrideTouchesNothing()
        {
            string saveBefore = SaveSlot.PathOverride;
            bool testModeBefore = GameSettings.TestMode;
            string tmp = Path.Combine(Path.GetTempPath(), "hb-look-edit-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tmp);
                SaveSlot.PathOverride = Path.Combine(tmp, "存檔", "slot.json");
                Assert.AreEqual(Path.Combine(tmp, "存檔", "slot" + LookSpec.FileSuffix), LookStore.FilePath, "造型的小檔在存檔旁邊");
                var book = new LookBook();
                book.hair = new LookChoice(LookPart.Hair, "silver_ash");
                Assert.IsTrue(LookStore.Save(book, out string why), why);
                Assert.IsTrue(File.Exists(LookStore.FilePath));
                Assert.AreEqual("silver_ash", LookStore.Load().hair.color, "讀回來一樣");
                Assert.AreEqual(1, Directory.GetFiles(Path.Combine(tmp, "存檔")).Length, "只寫了那一個檔（沒有留下暫存檔）");

                File.WriteAllText(LookStore.FilePath, "壞掉的檔");
                Assert.IsTrue(LookStore.Load().IsEmpty, "讀不懂時當作空的，不會當掉");
                Assert.IsNotEmpty(LookStore.LastProblem);
                Assert.AreEqual("壞掉的檔", File.ReadAllText(LookStore.FilePath), "讀不懂時不會覆寫它");

                // 測試模式而且存檔路徑沒有換掉：不讀也不寫（連看都不看真正的存檔資料夾）
                SaveSlot.PathOverride = null;
                GameSettings.TestMode = true;
                Assert.IsFalse(LookStore.UsesFile, "測試模式不碰真正的小檔");
                Assert.IsTrue(LookStore.Save(book, out _), "存檔直接略過（回傳成功）");
                Assert.IsTrue(LookStore.Load().IsEmpty, "讀檔直接給空的");
            }
            finally
            {
                SaveSlot.PathOverride = saveBefore;
                GameSettings.TestMode = testModeBefore;
                try
                {
                    Directory.Delete(tmp, true);
                }
                catch (IOException)
                {
                }
            }
        }

        // ================================================================ 打開畫面的條件

        [Test]
        public void Gate_OnlyOpensInPlainGameplay()
        {
            var ok = new LookGate.Situation { InGame = true };
            Assert.IsNull(LookGate.WhyBlocked(ok));
            Assert.IsNotNull(LookGate.WhyBlocked(new LookGate.Situation { InGame = false }), "標題畫面");
            Assert.IsNotNull(LookGate.WhyBlocked(new LookGate.Situation { InGame = true, InDialogue = true }), "對話進行中");
            Assert.IsNotNull(LookGate.WhyBlocked(new LookGate.Situation { InGame = true, InEvent = true }), "事件進行中");
            Assert.IsNotNull(LookGate.WhyBlocked(new LookGate.Situation { InGame = true, Vr = true }), "VR");
            Assert.IsNotNull(LookGate.WhyBlocked(new LookGate.Situation { InGame = true, Paused = true }), "暫停選單");
            Assert.IsNotNull(LookGate.WhyBlocked(new LookGate.Situation { InGame = true, Transitioning = true }), "換地點中");
            Assert.IsNotNull(LookGate.WhyBlocked(new LookGate.Situation { InGame = true, DevModeOpen = true }), "開發者模式開著");
            Assert.IsNotNull(LookGate.WhyBlocked(new LookGate.Situation { InGame = true, AutomatedTest = true }), "自動測試中");
        }

        [Test]
        public void Text_UsesFullSentences_AndEveryPartHasAName()
        {
            foreach (LookPart p in Enum.GetValues(typeof(LookPart)))
                Assert.IsFalse(string.IsNullOrWhiteSpace(LookText.PartName(p)), p.ToString());
            Assert.IsTrue(LookText.OutfitsEmpty.Contains("採用"), "服裝的清單是空的時候說明怎麼採用");
            Assert.IsTrue(LookText.PreviewBanner.Contains(LookSpec.HotkeyText), "預覽的提示說怎麼回來");
        }
    }
}
