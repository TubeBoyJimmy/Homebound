using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UniVRM10;
using Homebound.Core;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Look;
using Homebound.Runtime.Protagonist;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 你的造型（第八批 collect3）：滑桿清單讀得懂（22 條、每條兩個方向、192 個修正鍵）、滑桿的值 → 形狀鍵的百分比（含中間級）、修正鍵的公式、
    /// 清單不在時不報錯、年齡 19 擋住 20 可以（R1；上限不擋）、you_vs_her() 的三段、舊的造型小檔（沒有 player）讀得進來而且存回去之後還在、
    /// 隨機一套都在範圍裡、膚色 8 種從很淺到很深、頭髮和每一種膚色都有對比、模型不在時退回乘客的母版。
    /// 真的清單檔（StreamingAssets/Characters/Player，不進版本控制）不在的電腦上，用到它的那幾個測試標成未執行。
    /// </summary>
    public class PlayerLookEditTests
    {
        static string RealManifestPath => Path.Combine(Application.streamingAssetsPath, "Characters", "Player", "HB_M_Protagonist_Base" + PlayerLookSpec.ManifestSuffix);

        static PlayerShapeManifest RealManifest()
        {
            if (!File.Exists(RealManifestPath)) Assert.Inconclusive("這台電腦沒有男主角公版的滑桿清單（StreamingAssets/Characters/Player，不進版本控制），這個測試沒有執行");
            PlayerShapeManifest m = PlayerShapeManifest.Load(RealManifestPath, out string why);
            Assert.IsNotNull(m, why);
            return m;
        }

        /// <summary>【自動測試】一份小的假清單：兩條好的、一條寫不完整的、一個滑桿不在清單裡的修正鍵、骨頭位移。</summary>
        const string FakeManifest = @"{
  ""formatVersion"": 1, ""model"": ""fake.vrm"",
  ""sliders"": [
    { ""id"": ""HB_Face_Ears"", ""label"": ""耳朵"", ""meshes"": [""Face.baked""], ""minus"": { ""name"": ""HB_Face_Ears_Minus"", ""description"": ""小"" }, ""plus"": { ""name"": ""HB_Face_Ears_Plus"", ""description"": ""大"" } },
    { ""id"": ""HB_Head_Size"", ""label"": ""頭"", ""meshes"": [], ""minus"": { ""name"": ""HB_Head_Size_Minus"", ""description"": ""小"" }, ""plus"": { ""name"": ""HB_Head_Size_Plus"", ""description"": ""大"" } },
    { ""id"": ""HB_Broken"", ""label"": ""壞的"", ""minus"": { ""name"": """" }, ""plus"": { ""name"": ""HB_Broken_Plus"" } }
  ],
  ""correctives"": [
    { ""name"": ""HB_Fix_Face_Ears_Plus_joy"", ""mesh"": ""Face.baked"", ""slider"": ""HB_Face_Ears"", ""side"": ""plus"", ""expression"": ""joy"" },
    { ""name"": ""HB_Fix_Nothing_Plus_a"", ""mesh"": ""Face.baked"", ""slider"": ""HB_Nothing"", ""side"": ""plus"", ""expression"": ""a"" }
  ],
  ""correctiveFormula"": ""修正鍵百分比 = 同方向滑桿百分比 × 對應表情百分比 ÷ 100"",
  ""jointPivotOffsets"": { ""HB_Head_Size"": { ""minus"": { ""head"": [0.0, -0.01, 0.002] }, ""plus"": { ""leftEye"": [-0.005, 0.0257, -0.0077] } } }
}";

        // ================================================================ 清單

        [Test]
        public void RealManifest_Has22Sliders_TwoDirectionsEach_And192Correctives_ThatMapToVrmExpressions()
        {
            PlayerShapeManifest m = RealManifest();
            Assert.AreEqual(22, m.Sliders.Count, "22 條滑桿");
            Assert.AreEqual(22, m.Sliders.Select(s => s.id).Distinct().Count(), "id 不重複");
            foreach (PlayerShapeSlider s in m.Sliders)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.label), s.id + "：有中文名");
                Assert.AreEqual(s.id + "_Minus", s.minus.name, s.id + "：負的一端");
                Assert.AreEqual(s.id + "_Plus", s.plus.name, s.id + "：正的一端");
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.minus.description) || string.IsNullOrWhiteSpace(s.plus.description), s.id + "：兩端的說明");
            }
            Assert.AreEqual(192, m.Correctives.Count, "192 個表情修正鍵");
            Assert.AreEqual(96, m.Correctives.Count(c => c.IsPlus), "正負各一半");
            var expressions = new HashSet<string>(m.Correctives.Select(c => c.expression));
            foreach (string e in expressions)
                Assert.AreNotEqual(ExpressionPreset.custom, PlayerShapeMath.KeyOf(e).Preset, $"修正鍵對應的表情「{e}」要認得出是 VRM 的哪一個預設表情");
            CollectionAssert.IsSubsetOf(new[] { "a", "i", "u", "e", "o", "blink", "joy", "fun" }, expressions, "說明書列的八個表情都在");
            Assert.That(m.CorrectiveFormula, Does.Contain("÷ 100"));

            // 分組：臉 11、頭和比例 4、身形 7
            Assert.AreEqual(11, PlayerLookSpec.SlidersIn(m, PlayerShapeGroup.Face).Count, "臉");
            Assert.AreEqual(4, PlayerLookSpec.SlidersIn(m, PlayerShapeGroup.Proportions).Count, "頭和比例");
            Assert.AreEqual(7, PlayerLookSpec.SlidersIn(m, PlayerShapeGroup.Body).Count, "身形");

            // 骨頭的位移（換成 Unity 的軸）：肩寬拉寬時左上臂往左（−X）、右上臂往右；頭放大時眼睛往上
            CollectionAssert.AreEquivalent(new[] { "HB_Body_LegRatio", "HB_Body_NeckLength", "HB_Head_Size", "HB_Body_Shoulder" }, m.PivotSliders.ToArray());
            Assert.Less(m.PivotOffset("HB_Body_Shoulder", true, "leftUpperArm").x, -0.02f);
            Assert.Greater(m.PivotOffset("HB_Body_Shoulder", true, "rightUpperArm").x, 0.02f);
            Assert.Greater(m.PivotOffset("HB_Head_Size", true, "leftEye").y, 0.02f);
            Assert.Less(m.PivotOffset("HB_Head_Size", false, "leftEye").y, -0.01f);
            Assert.AreEqual(0.0664f, m.PivotOffset("HB_Body_LegRatio", true, "hips").y, 1e-3f, "腿長拉長：髖關節上移約 66 公釐");
        }

        [Test]
        public void FakeManifest_SkipsBrokenEntries_GroupsByTheId_AndFlipsZToUnity()
        {
            PlayerShapeManifest m = PlayerShapeManifest.Parse(FakeManifest);
            CollectionAssert.AreEqual(new[] { "HB_Face_Ears", "HB_Head_Size" }, m.Sliders.Select(s => s.id).ToArray(), "寫不完整的那一條略過");
            Assert.AreEqual(1, m.Correctives.Count, "滑桿不在清單裡的修正鍵略過");
            Assert.IsNotEmpty(m.Notes, "略過的東西有說明");
            Assert.AreEqual(PlayerShapeGroup.Face, PlayerLookSpec.GroupOf("HB_Face_Ears"), "新的臉部滑桿自己出現在「臉」");
            Assert.AreEqual(PlayerShapeGroup.Proportions, PlayerLookSpec.GroupOf("HB_Head_Size"));
            Assert.AreEqual(PlayerShapeGroup.Body, PlayerLookSpec.GroupOf("HB_Body_Something_New"), "其他的在「身形」");
            Vector3 eye = m.PivotOffset("HB_Head_Size", true, "leftEye");
            Assert.AreEqual(0.0257f, eye.y, 1e-5f);
            Assert.AreEqual(0.0077f, eye.z, 1e-5f, "檔案的正面是 −Z：換成 Unity（正面 +Z）時 z 反過來");
            Assert.AreEqual(-0.005f, eye.x, 1e-5f, "x 不變");
            Assert.AreEqual(Vector3.zero, m.PivotOffset("HB_Face_Ears", true, "head"), "沒有寫的是 0");
        }

        [Test]
        public void MissingOrBrokenManifest_ReturnsNull_WithAReason_NoException()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "【自動測試】player-look-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                Assert.IsNull(PlayerShapeManifest.Load(Path.Combine(tmp, "沒有這個檔.blendshapes.json"), out string why));
                Assert.IsNotEmpty(why);
                string broken = Path.Combine(tmp, "壞的.blendshapes.json");
                File.WriteAllText(broken, "{ 這不是 JSON");
                Assert.IsNull(PlayerShapeManifest.Load(broken, out why));
                StringAssert.Contains("讀不懂", why);
                File.WriteAllText(broken, "{\"formatVersion\":1,\"sliders\":[]}");
                Assert.IsNull(PlayerShapeManifest.Load(broken, out why), "沒有滑桿");
                Assert.IsNull(PlayerShapeManifest.Load(null, out _));
                Assert.Throws<ArgumentException>(() => PlayerShapeManifest.Parse(""));
                Assert.AreEqual(Path.Combine(tmp, "模型.blendshapes.json"), PlayerLookSpec.ManifestPathFor(Path.Combine(tmp, "模型.vrm")), "清單檔和模型檔同一個資料夾、同一個名字");
            }
            finally
            {
                Directory.Delete(tmp, true);
            }
        }

        // ================================================================ 滑桿的值、修正鍵

        [Test]
        public void SliderSteps_MapToShapeKeyPercent_IncludingTheMiddleSteps()
        {
            int n = PlayerLookSpec.StepsPerSide;
            Assert.GreaterOrEqual(n, 2, "至少五級");
            for (int step = -n; step <= n; step++)
            {
                int value = PlayerLookSpec.ValueOfStep(step);
                Assert.AreEqual(Mathf.RoundToInt(100f * step / n), value, $"第 {step} 級");
                Assert.AreEqual(step, PlayerLookSpec.StepOfValue(value), "換回來是同一級");
                (float minus, float plus) = PlayerShapeMath.SideWeights(value);
                Assert.AreEqual(step < 0 ? -value : 0f, minus, 1e-4f, $"第 {step} 級：負的一端");
                Assert.AreEqual(step > 0 ? value : 0f, plus, 1e-4f, $"第 {step} 級：正的一端（另一邊固定是 0）");
            }
            Assert.AreEqual(100, PlayerLookSpec.ValueOfStep(n), "拉到底是 100%");
            Assert.AreEqual((50f, 0f), PlayerShapeMath.SideWeights(-50), "中間級：一半");
            Assert.AreEqual((0f, 100f), PlayerShapeMath.SideWeights(250), "超出範圍收進 100");
            if (n == 4) Assert.AreEqual(25, PlayerLookSpec.ValueOfStep(1), "九級時每級 25%");
        }

        [Test]
        public void Corrective_IsSidePercent_TimesExpressionPercent_Over100()
        {
            Assert.AreEqual(25f, PlayerShapeMath.CorrectiveWeight(50f, 0.5f), 1e-4f, "50% × 50% ÷ 100 = 25%");
            Assert.AreEqual(100f, PlayerShapeMath.CorrectiveWeight(100f, 1f), 1e-4f);
            Assert.AreEqual(0f, PlayerShapeMath.CorrectiveWeight(0f, 1f), 1e-4f, "滑桿在 0：沒有修正");
            Assert.AreEqual(0f, PlayerShapeMath.CorrectiveWeight(100f, 0f), 1e-4f, "平常的臉：沒有修正");
            Assert.AreEqual(75f, PlayerShapeMath.CorrectiveWeight(75f, 1.4f), 1e-4f, "表情的力道收進 0–1");
        }

        [TestCase("a", ExpressionPreset.aa)]
        [TestCase("i", ExpressionPreset.ih)]
        [TestCase("u", ExpressionPreset.ou)]
        [TestCase("e", ExpressionPreset.ee)]
        [TestCase("o", ExpressionPreset.oh)]
        [TestCase("blink", ExpressionPreset.blink)]
        [TestCase("blink_l", ExpressionPreset.blinkLeft)]
        [TestCase("blink_r", ExpressionPreset.blinkRight)]
        [TestCase("joy", ExpressionPreset.happy)]
        [TestCase("angry", ExpressionPreset.angry)]
        [TestCase("sorrow", ExpressionPreset.sad)]
        [TestCase("fun", ExpressionPreset.relaxed)]
        [TestCase("surprised", ExpressionPreset.surprised)]
        [TestCase("happy", ExpressionPreset.happy)]
        public void ExpressionNames_FromTheManifest_MapToVrm10(string name, ExpressionPreset expected)
        {
            Assert.AreEqual(expected, PlayerShapeMath.KeyOf(name).Preset);
        }

        // ================================================================ 年齡

        [Test]
        public void Age_19IsBlocked_20IsAllowed_TheUpperEndIsOnlyAScale()
        {
            Assert.AreEqual(20, PlayerLookSpec.MinAge, "R1：門檻 20 歲");
            Assert.IsFalse(PlayerLookSpec.IsAllowedAge(19));
            Assert.IsTrue(PlayerLookSpec.IsAllowedAge(20));
            Assert.IsTrue(PlayerLookSpec.IsAllowedAge(PlayerLookSpec.MaxAge));
            Assert.IsTrue(PlayerLookSpec.IsAllowedAge(PlayerLookSpec.MaxAge + 30), "上限只是畫面的刻度，不是規則");
            var state = new GameState(seed: 1234, events: null);
            Assert.AreEqual(ProtagonistSaveData.DefaultAge, state.Protagonist.Age);
            Assert.IsFalse(PlayerLookService.TrySetAge(state, 19, out string why), "19 歲擋住");
            StringAssert.Contains("20", why);
            Assert.AreEqual(ProtagonistSaveData.DefaultAge, state.Protagonist.Age, "擋住時不改");
            Assert.IsTrue(PlayerLookService.TrySetAge(state, 20, out why), why);
            Assert.AreEqual(20, state.Protagonist.Age);
            Assert.IsTrue(PlayerLookService.TrySetAge(state, 61, out why), why);
            Assert.AreEqual(61, state.Protagonist.Age);
            Assert.AreEqual(61, state.Capture().protagonist.age, "存檔裡的年齡跟著改");
            Assert.IsFalse(PlayerLookSpec.LockAgeAfterSheKnows, "預設：她知道之後照樣可以改（開關，給使用者決定）");
            state.Relationships.SetFlag(CharacterIds.Heroine, PlayerLookSpec.AgeToldFlag);
            Assert.IsFalse(PlayerLookService.AgeLocked(state), "開關關著：她知道了也不鎖");
            Assert.IsTrue(PlayerLookService.TrySetAge(state, 33, out why), why);
        }

        [TestCase(20, "younger")]
        [TestCase(22, "younger")]
        [TestCase(23, "same")]
        [TestCase(24, "same")]
        [TestCase(25, "same")]
        [TestCase(26, "older")]
        [TestCase(80, "older")]
        public void YouVsHer_ThreeBands_HerAt24(int you, string expected)
        {
            Assert.AreEqual(expected, PlayerLookSpec.Compare(you, 24));
        }

        [Test]
        public void YarnFunctions_WithoutAGame_UseTheDefaultAge()
        {
            Assert.AreEqual(ProtagonistSaveData.DefaultAge, PlayerYarnActions.YouAge());
            Assert.AreEqual("older", PlayerYarnActions.YouVsHer(), "預設 30 歲，她 24 歲");
            Assert.AreEqual(6, PlayerYarnActions.YouAgeGap());
        }

        [TestCase(140, "shorter")]
        [TestCase(151, "shorter")]
        [TestCase(152, "same")]
        [TestCase(161, "same")]
        [TestCase(162, "taller")]
        [TestCase(210, "taller")]
        public void HeightVsHer_ThreeBands_HerAt154(int you, string expected)
        {
            Assert.AreEqual(expected, PlayerLookSpec.CompareHeight(you, 154));
        }

        [Test]
        public void Lines_SheAsksYourAge_AndTheConfessionKnowsTheGap_AndNoLineAssumesYouAreFresh()
        {
            string e8 = File.ReadAllText("Assets/Homebound/Dialogue/E8_ExchangeContacts.yarn");
            StringAssert.Contains("你: {you_age()} 歲。", e8, "E8：她問你幾歲，你答");
            StringAssert.Contains("<<flag \"" + PlayerLookSpec.AgeToldFlag + "\">>", e8, "之後她就知道了");
            foreach (string band in new[] { "younger", "same" }) StringAssert.Contains($"you_vs_her() == \"{band}\"", e8);
            string e9 = File.ReadAllText("Assets/Homebound/Dialogue/E9_Farewell.yarn");
            StringAssert.Contains("you_vs_her() == \"younger\"", e9, "E9 告白：比她小");
            StringAssert.Contains("you_age_gap() >= 8", e9, "E9 告白：比她大很多");
            string early = File.ReadAllText("Assets/Homebound/Dialogue/Early/Early.yarn");
            StringAssert.DoesNotContain("剛出社會", early, "Early_headphones 不再預設你剛出社會（20 歲到 80 歲都說得通）");
            foreach (string text in new[] { e8, e9 }) StringAssert.DoesNotContain("妳", text);
        }

        // ================================================================ 造型的小檔

        [Test]
        public void OldLookFile_WithoutPlayer_Reads_AndThePlayerBlockSurvivesASaveRoundTrip()
        {
            LookBook v2 = LookBook.FromJson("{\"format\":\"homebound-look\",\"version\":2,\"hair\":{\"part\":\"Hair\",\"color\":\"chestnut\",\"tone\":0,\"vivid\":0}}");
            Assert.IsNotNull(v2.player, "第 2 版沒有 player：補上原本的樣子");
            Assert.IsTrue(v2.player.IsEmpty);
            Assert.AreEqual("chestnut", v2.hair.color, "她的部分照舊");
            LookBook v1 = LookBook.FromJson("{\"format\":\"homebound-look\",\"version\":1}");
            Assert.IsTrue(v1.player.IsEmpty, "第 1 版也讀得進來");

            var colors = new LookSelection();
            colors.Set(LookPart.Skin, "mst05");
            colors.Set(LookPart.Hair, "ash_brown", -1, 0);
            colors.Set(LookPart.Outer, "charcoal");
            v2.player.StoreColors("abcd", "HB_M_Protagonist_Base.vrm", colors);
            v2.player.StoreShapes("abcd", "HB_M_Protagonist_Base.vrm", new Dictionary<string, int> { ["HB_Face_EyeSize"] = 50, ["HB_Head_Size"] = -25, ["HB_Body_Belly"] = 0 });
            v2.player.heightCm = 182;
            LookBook back = LookBook.FromJson(v2.ToJson());
            Assert.AreEqual(3, LookBook.CurrentVersion, "第 3 版：加了你的造型");
            Assert.AreEqual(LookBook.CurrentVersion, new LookBook().version, "新的小檔是第 3 版（讀進來的舊檔照原本的版本號，存檔時 LookStore 改成第 3 版）");
            Assert.AreEqual("chestnut", back.hair.color, "她的髮色還在");
            LookSelection mine = back.player.SelectionFor("abcd");
            Assert.AreEqual("mst05", mine.Get(LookPart.Skin).color);
            Assert.AreEqual(-1, mine.Get(LookPart.Hair).tone);
            Assert.AreEqual("charcoal", mine.Get(LookPart.Outer).color);
            Dictionary<string, int> shapes = back.player.ShapesFor("abcd", "HB_M_Protagonist_Base.vrm");
            Assert.AreEqual(2, shapes.Count, "0 的不記");
            Assert.AreEqual(50, shapes["HB_Face_EyeSize"]);
            Assert.AreEqual(-25, shapes["HB_Head_Size"]);
            Assert.AreEqual(182, back.player.heightCm);
            Assert.IsFalse(back.player.IsEmpty);
            Assert.IsTrue(LookBook.FromJson("{\"format\":\"homebound-look\",\"version\":3,\"player\":{\"heightCm\":182}}").IsEmpty, "她什麼都沒選時，你的造型不影響她的「完全不動」");
        }

        [Test]
        public void Shapes_AreKeptPerModelFile_ANewVersionWithTheSameNameReusesThem()
        {
            var data = new PlayerLookData();
            data.StoreShapes("aaaa", "HB_M_Protagonist_Base.vrm", new Dictionary<string, int> { ["HB_Face_EyeSize"] = 75 });
            Assert.AreEqual(75, data.ShapesFor("aaaa", "HB_M_Protagonist_Base.vrm")["HB_Face_EyeSize"]);
            Assert.AreEqual(75, data.ShapesFor("bbbb", "HB_M_Protagonist_Base.vrm")["HB_Face_EyeSize"], "同一個檔名的新版本：沿用");
            Assert.IsEmpty(data.ShapesFor("cccc", "別的模型.vrm"), "別的模型：不套錯");
            data.StoreShapes("bbbb", "HB_M_Protagonist_Base.vrm", new Dictionary<string, int> { ["HB_Face_EyeSize"] = -25 });
            Assert.AreEqual(75, data.ShapesFor("aaaa", "HB_M_Protagonist_Base.vrm")["HB_Face_EyeSize"], "舊版本那一筆留著");
            Assert.AreEqual(-25, data.ShapesFor("bbbb", "HB_M_Protagonist_Base.vrm")["HB_Face_EyeSize"]);
            data.StoreShapes("aaaa", "HB_M_Protagonist_Base.vrm", new Dictionary<string, int>());
            Assert.AreEqual(1, data.shapes.Count, "全部 0：拿掉那一筆");
            data.shapes.Add(new PlayerShapeEntry { sha256 = "dddd", keys = new List<PlayerShapeValue> { new PlayerShapeValue { id = "HB_X", value = 999 } } });
            data.heightCm = 9999;
            data.Sanitize();
            Assert.AreEqual(PlayerLookSpec.MaxShapeValue, data.shapes.Last().keys[0].value, "壞掉的值收進 −100…+100");
            Assert.AreEqual(0, data.heightCm, "不合理的身高（壞掉的檔）當作原本的身高");
            data.heightCm = 215;
            data.Sanitize();
            Assert.AreEqual(215, data.heightCm, "畫面的刻度外、但合理的身高照樣留著（刻度不是規則）");
        }

        // ================================================================ 隨機一套、身高

        [Test]
        public void Random_StaysInsideEveryScale()
        {
            PlayerShapeManifest m = PlayerShapeManifest.Parse(FakeManifest);
            int extremes = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var random = new System.Random(seed);
                PlayerLookDraft d = PlayerLookSpec.RandomDraft(random, m, 33);
                Assert.AreEqual(33, d.Age, "年齡不變");
                Assert.That(d.HeightCm, Is.InRange(PlayerLookSpec.MinHeightCm, PlayerLookSpec.MaxHeightCm), $"種子 {seed}：身高");
                foreach (KeyValuePair<string, int> kv in d.Shapes)
                {
                    Assert.IsNotNull(m.Find(kv.Key));
                    Assert.That(kv.Value, Is.InRange(-100, 100));
                    Assert.AreEqual(kv.Value, PlayerLookSpec.ValueOfStep(PlayerLookSpec.StepOfValue(kv.Value)), "落在某一級上");
                    if (Math.Abs(kv.Value) == 100) extremes++;
                }
                foreach (LookPart p in LookParts.PlayerChoosable)
                {
                    LookChoice c = d.Colors.Get(p);
                    if (!c.IsOriginal) Assert.IsNotNull(LookSpec.FindSwatch(p, c.color), $"{p} 的 {c.color} 在顏色表裡");
                }
            }
            Assert.Greater(extremes, 0, "兩端照樣抽得到（只是比較少）");
            Assert.AreEqual(PlayerLookSpec.MinHeightCm, PlayerLookSpec.SnapHeight(PlayerLookSpec.MinHeightCm - 9));
            Assert.AreEqual(PlayerLookSpec.MaxHeightCm, PlayerLookSpec.SnapHeight(PlayerLookSpec.MaxHeightCm + 9));
            Assert.AreEqual(176, PlayerLookSpec.SnapHeight(176));
            Assert.AreEqual((140, 210), (PlayerLookSpec.MinHeightCm, PlayerLookSpec.MaxHeightCm), "身高的刻度：140–210 公分（說明書先訂的）");
            Assert.AreEqual(80, PlayerLookSpec.MaxAge, "年齡的刻度上限先訂 80");
        }

        // ================================================================ 膚色

        [Test]
        public void SkinTones_EightFromVeryLightToVeryDeep_OnlyThePlayerCanChooseSkin()
        {
            LookSwatch[] tones = PlayerLookSpec.SkinTones;
            Assert.AreEqual(8, tones.Length, "膚色 8 種");
            Assert.AreEqual(8, tones.Select(t => t.Id).Distinct().Count());
            Assert.AreEqual(8, tones.Select(t => t.Name).Distinct().Count());
            for (int i = 1; i < tones.Length; i++) Assert.Less(tones[i].Lab.L, tones[i - 1].Lab.L, $"{tones[i].Name} 比 {tones[i - 1].Name} 深");
            Assert.Greater(tones[0].Lab.L, 0.9f, "最淺的很淺");
            Assert.Less(tones[tones.Length - 1].Lab.L, 0.3f, "最深的很深");
            Assert.AreSame(tones, LookSpec.SwatchesFor(LookPart.Skin));
            CollectionAssert.DoesNotContain(LookParts.Choosable, LookPart.Skin, "她的皮膚照舊鎖著");
            Assert.AreEqual(LookPart.Skin, LookParts.PlayerChoosable[0], "你的造型：膚色先換（頭髮的對比照新的膚色算）");
            Assert.IsTrue(LookModelInfo.IsSkinName("M00_000_00_Face_00_SKIN"));
            Assert.IsTrue(LookModelInfo.IsSkinName("M00_001_01_Body_00_SKIN"));
            Assert.IsFalse(LookModelInfo.IsSkinName("M00_000_00_FaceMouth_00_FACE"), "嘴不是皮膚");
            Assert.IsFalse(LookModelInfo.IsSkinName("M00_000_00_EyeWhite_00_EYE"), "眼白不是皮膚");
            Assert.AreEqual("膚色", LookText.PartName(LookPart.Skin));
            foreach (LookSwatch s in tones)
            {
                Lab t = LookSelection.TargetOf(new LookChoice(LookPart.Skin, s.Id), default, default).Value;
                Color rgb = LookColor.ToLinear(t);
                Assert.LessOrEqual(Mathf.Max(rgb.r, Mathf.Max(rgb.g, rgb.b)), LookSpec.MaxAlbedoLinear + 2e-3f, s.Name + "：不會亮到在後製下發光");
            }
        }

        [Test]
        public void Hair_KeepsContrastWithEverySkinTone_AndLightHairStaysLightOnDeepSkin()
        {
            int lighter = 0;
            foreach (LookSwatch skinSwatch in PlayerLookSpec.SkinTones)
            {
                Lab skin = LookSelection.TargetOf(new LookChoice(LookPart.Skin, skinSwatch.Id), default, default).Value;
                foreach (LookSwatch hair in LookSpec.HairColors)
                    for (int tone = -LookSpec.FineSteps; tone <= LookSpec.FineSteps; tone++)
                        for (int vivid = -LookSpec.FineSteps; vivid <= LookSpec.FineSteps; vivid++)
                        {
                            Lab t = LookSelection.TargetOf(new LookChoice(LookPart.Hair, hair.Id, tone, vivid), default, skin, twoWay: true).Value;
                            // 對比留好之後還要收進色域（可能削掉一點彩度），所以留 0.01 的餘裕
                            Assert.GreaterOrEqual(LookColor.Distance(t, skin), LookSpec.HairSkinMinDistance - 0.01f, $"{hair.Name}（{tone}、{vivid}）配{skinSwatch.Name}：頭髮不會和臉糊在一起");
                            if (t.L > skin.L) lighter++;
                        }
            }
            Assert.Greater(lighter, 100, "深的膚色配淺色的頭髮：頭髮照樣是淺的（不會被壓成深灰）");
            // 她的規則不變：不傳 twoWay 時頭髮一律比皮膚暗
            Lab deep = LookSelection.TargetOf(new LookChoice(LookPart.Skin, "mst08"), default, default).Value;
            Lab herRule = LookSelection.TargetOf(new LookChoice(LookPart.Hair, "silver_ash"), default, deep).Value;
            Assert.Less(herRule.L, deep.L, "她的造型照舊：頭髮比皮膚暗");
        }

        // ================================================================ 模型不在時

        [Test]
        public void Protagonist_FallsBackToTheNavyMaster_ThenToTheCapsule_WithoutErrors()
        {
            CharacterDefinitionGuard();
            string navy = Path.Combine(Application.streamingAssetsPath, ProtagonistBody.DefaultFallbackModels[0]);
            try
            {
                ProtagonistBody.ModelPathProvider = _ => Path.Combine(Application.streamingAssetsPath, "Characters", "Player", "【自動測試】沒有這個檔.vrm");
                if (File.Exists(navy)) Assert.AreEqual(Path.GetFullPath(navy), Path.GetFullPath(ProtagonistBody.ResolveModelPath()), "公版不在：退回紺青西裝的母版");
                ProtagonistBody.FallbackModelsOverride = new[] { "Characters/Passengers/【自動測試】也沒有.vrm" };
                StringAssert.EndsWith("【自動測試】沒有這個檔.vrm", ProtagonistBody.ResolveModelPath(), "都不在：照原本的檔（載入時放膠囊，不報錯）");
            }
            finally
            {
                ProtagonistBody.ModelPathProvider = null;
                ProtagonistBody.FallbackModelsOverride = null;
            }
            string base_ = Path.Combine(Application.streamingAssetsPath, ProtagonistBody.LoadDefinition().vrmFile);
            if (File.Exists(base_)) Assert.AreEqual(Path.GetFullPath(base_), Path.GetFullPath(ProtagonistBody.ResolveModelPath()), "公版在：用公版");
        }

        static void CharacterDefinitionGuard()
        {
            Assert.IsNotNull(ProtagonistBody.LoadDefinition(), "Resources 裡要有 Player");
            StringAssert.EndsWith("HB_M_Protagonist_Base.vrm", ProtagonistBody.LoadDefinition().vrmFile);
        }
    }
}
