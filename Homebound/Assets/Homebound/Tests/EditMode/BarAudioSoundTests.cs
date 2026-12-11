using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Editor.Audio;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Barista;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 第八批 barsfx：吧台的聲音接進遊戲——不用進 Play Mode 就能檢查的部分。
    /// 合成的（barsound）：每個 bar_ 的 id 在聲音表裡、有檔、是音效的群組、3D、屬於地點；同一個家族同一個音量；配方抄的遊戲數字和遊戲一樣。
    /// 音效包（使用者試聽過的）：原檔和交接包逐位元組相同、衍生的剪輯和來源紀錄的 SHA-256 一樣、循環的接縫（連播也是）、授權檔在、總開關關掉就一個都不用。
    /// 我們聽不到：全部用數字檢查。
    /// </summary>
    public class BarAudioSoundTests
    {
        static SoundBank Bank()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBuilder.BankPath);
            Assert.IsNotNull(bank, "聲音表");
            return bank;
        }

        static string Full(string assetPath) => Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);

        static string Sha256(string assetPath)
        {
            using (SHA256 sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(File.ReadAllBytes(Full(assetPath))).Select(b => b.ToString("x2")));
        }

        static float[] Samples(string assetPath, out int channels)
        {
            float[] x = WavFile.Decode(File.ReadAllBytes(Full(assetPath)), out channels, out int rate);
            Assert.AreEqual(Synth.SampleRate, rate, assetPath);
            return x;
        }

        // ---- 合成的（barsound）----

        [Test]
        public void EveryBarSound_IsInTheBank_WithFiles_AnEffect_3D_BelongsToTheLocation()
        {
            SoundBank bank = Bank();
            Assert.Greater(Sounds.Bar.Length, 80);
            foreach (string id in Sounds.Bar)
            {
                StringAssert.StartsWith("bar_", id);
                CollectionAssert.Contains(Sounds.All, id, "Sounds.All 裡有（聲音表、檔案的檢查照 All）");
                SoundEntry e = bank.Find(id);
                Assert.IsNotNull(e, $"{id}：聲音表裡有");
                SoundRecipe recipe = BaristaRecipes.Recipes().First(r => r.Id == id);
                Assert.AreEqual(recipe.Variants, e.clips.Count, $"{id}：檔案數");
                Assert.IsTrue(e.clips.All(c => c != null), $"{id}：每一個檔都在");
                Assert.AreEqual(recipe.Loop, e.loop, $"{id}：循環");
                Assert.AreEqual(SoundGroup.Effects, e.group, $"{id}：音效的群組（不是環境聲）");
                Assert.IsTrue(e.spatial, $"{id}：3D（在機器上、在手上的東西的位置）");
                Assert.IsTrue(e.followsLocation, $"{id}：屬於地點（換地點就停）");
                Assert.AreEqual(1f, e.minDistance, 1e-4f, $"{id}：最近 1 公尺（站在吧台前都在這裡面）");
                Assert.AreEqual(12f, e.maxDistance, 1e-4f, $"{id}：最遠 12 公尺");
                if (e.loop) Assert.IsTrue(e.pitchMin == 1f && e.pitchMax == 1f, $"{id}：循環不加隨機音高（音高由 BarAudio 每一幀設）");
                if (!e.loop && e.clips.Count > 1) Assert.That(e.pitchMax - e.pitchMin, Is.InRange(0.05f, 0.07f), $"{id}：好幾個變化的單次聲音音高 ±3%");
                Assert.IsFalse(e.untracked, $"{id}：都短於 20 秒，進版本控制");
            }
        }

        static readonly string[][] SynthFamilies =
        {
            new[] { Sounds.BarEk43StartA, Sounds.BarEk43IdleA, Sounds.BarEk43GrindA, Sounds.BarEk43LastA, Sounds.BarEk43StopA },
            new[] { Sounds.BarEk43StartB, Sounds.BarEk43IdleB, Sounds.BarEk43GrindB, Sounds.BarEk43LastB, Sounds.BarEk43StopB },
            new[] { Sounds.BarE80sDoseA, Sounds.BarE80sStartA, Sounds.BarE80sGrindA, Sounds.BarE80sStopA },
            new[] { Sounds.BarE80sDoseB, Sounds.BarE80sStartB, Sounds.BarE80sGrindB, Sounds.BarE80sStopB },
            new[] { Sounds.BarPourLowA, Sounds.BarPourMidA, Sounds.BarPourHighA, Sounds.BarPourLowB, Sounds.BarPourMidB, Sounds.BarPourHighB, Sounds.BarPourBloom, Sounds.BarPourStart, Sounds.BarPourStop },
            new[] { Sounds.BarServerStream1, Sounds.BarServerStream2, Sounds.BarServerStream3, Sounds.BarServerDrop },
            new[] { Sounds.BarStradaValve, Sounds.BarStradaPumpA, Sounds.BarStradaPumpB, Sounds.BarStradaPumpStartB, Sounds.BarStradaPumpStopB, Sounds.BarStradaLine, Sounds.BarStradaRelease },
            new[] { Sounds.BarEspressoStream, Sounds.BarEspressoDrips },
            new[] { Sounds.BarLevaPullA, Sounds.BarLevaPullB, Sounds.BarLevaRise, Sounds.BarLevaTop },
            new[] { Sounds.BarSteamPurge, Sounds.BarSteamStretch, Sounds.BarSteamRoll, Sounds.BarSteamSpit, Sounds.BarSteamDeep, Sounds.BarSteamOff },
        };

        [Test]
        public void Families_HaveOneVolume_InTheDefaultsAndInTheBank()
        {
            // 同一台機器（家族）的幾段用同一個增益合成（音效包：同步分軌、同一個原檔剪的）：音量不一樣，段和段接起來會跳
            SoundBank bank = Bank();
            foreach (string[] family in SynthFamilies)
            {
                float first = SoundBuilder.Defaults[family[0]].Volume;
                foreach (string id in family)
                {
                    Assert.AreEqual(first, SoundBuilder.Defaults[id].Volume, 1e-5f, $"{id}：預設的音量和 {family[0]} 一樣");
                    Assert.AreEqual(bank.Find(family[0]).volume, bank.Find(id).volume, 1e-5f, $"{id}：聲音表的音量和 {family[0]} 一樣");
                }
            }
            foreach (string[] family in BarPackSounds.Families)
            {
                float first = BarPackSounds.Find(family[0]).Volume;
                foreach (string id in family)
                {
                    Assert.AreEqual(first, BarPackSounds.Find(id).Volume, 1e-5f, $"{id}：音效包的預設音量和 {family[0]} 一樣（保留分軌的比例）");
                    Assert.AreEqual(bank.Find(family[0]).volume, bank.Find(id).volume, 1e-5f, $"{id}：聲音表的音量和 {family[0]} 一樣");
                }
            }
            // 預設保守（和 AudioSoundTests 一樣的上限）
            foreach (BarPackSounds.Entry e in BarPackSounds.All) Assert.LessOrEqual(e.Volume, 0.9f, e.Id);
        }

        [Test]
        public void RecipeNumbers_MatchTheGame_AndTheSpec()
        {
            // 純 C# 的合成程式碼不能讀遊戲的常數：抄了一份，這裡看住兩邊一樣（遊戲改了，聲音要跟著重新產生、帶動的數字要跟著改）
            var feel = new BaristaFeel();
            var coffee = new CoffeeSettings();
            Assert.AreEqual(feel.ek43GramsPerSecond, BaristaRecipes.Ek43GramsPerSecond, 1e-6, "EK43 每秒幾公克");
            Assert.AreEqual(feel.grinderGramsPerSecond, BaristaRecipes.E80GramsPerSecond, 1e-6, "E80S 每秒幾公克");
            Assert.AreEqual(feel.kettleMinDesktopFlow, BaristaRecipes.KettleMinFlow, 1e-6, "細口壺最小的水量");
            Assert.AreEqual(feel.kettleMaxFlow, BaristaRecipes.KettleMaxFlow, 1e-6, "細口壺最大的水量");
            Assert.AreEqual(coffee.espressoDoseG, BaristaRecipes.DoseG, 1e-6, "一份粉");
            Assert.AreEqual(coffee.fullPressureBar, BaristaRecipes.FullBar, 1e-6, "Strada 撥到底的壓力");
            Assert.AreEqual(BaristaRecipes.DoseG / BaristaRecipes.E80GramsPerSecond, BarAudioSpec.E80sDoseSeconds, 1e-4, "「磨一份」的檔裡磨了幾秒");
            Assert.AreEqual(BaristaRecipes.PourLowFlow, BarAudioSpec.PourLowFlow, 1e-6);
            Assert.AreEqual(BaristaRecipes.PourMidFlow, BarAudioSpec.PourMidFlow, 1e-6);
            Assert.AreEqual(BaristaRecipes.PourHighFlow, BarAudioSpec.PourHighFlow, 1e-6);
            Assert.AreEqual(BaristaRecipes.PourHeight, BarAudioSpec.PourRefHeight, 1e-6, "注水錄的落差");
            Assert.AreEqual(BaristaRecipes.FullBar, BarAudioSpec.PumpFullBar, 1e-6, "幫浦錄的壓力");
            CollectionAssert.AreEqual(BaristaRecipes.ServerFills.Select(v => (float)v).ToArray(), BarAudioSpec.ServerFills, "下壺三個循環錄的滿度");
            Assert.AreEqual(BaristaRecipes.DropFills.Length, BarAudioSpec.DropFillSteps.Length + 1, "水滴的變化數");
            for (int k = 0; k < BaristaRecipes.DropFills.Length; k++)
                Assert.AreEqual(k, BarAudioSpec.DropIndex((float)BaristaRecipes.DropFills[k]), $"第 {k + 1} 滴錄的滿度挑到它自己");
            // 起動的檔接循環的時間：檔的長度 − 最後淡出的那一段
            SoundBank bank = Bank();
            Assert.AreEqual(bank.Find(Sounds.BarEk43StartA).clips[0].length - BarAudioSpec.Ek43IdleFade, BarAudioSpec.Ek43IdleAt, 0.005f, "EK43 開機的檔放完時接上空轉");
            Assert.AreEqual(bank.Find(Sounds.BarE80sStartA).clips[0].length - BarAudioSpec.E80sGrindFade, BarAudioSpec.E80sGrindAt, 0.005f, "E80S 起動接磨豆");
            Assert.AreEqual(bank.Find(Sounds.BarStradaPumpStartB).clips[0].length - BarAudioSpec.VanePumpFade, BarAudioSpec.VanePumpAt, 0.005f, "葉片泵起動接循環");
            Assert.AreEqual(bank.Find(Sounds.BarPackE80sStart).clips[0].length - BarAudioSpec.E80sPackGrindFade, BarAudioSpec.E80sPackGrindAt, 0.005f, "音效包的 E80S 起聲接研磨的循環");
        }

        [Test]
        public void Spec_CrossfadesAreEqualPower_PumpAndRollPitchFollowTheDesign()
        {
            for (float f = 2f; f <= 9f; f += 0.25f)
            {
                BarAudioSpec.PourWeights(f, out float low, out float mid, out float high);
                Assert.AreEqual(1f, low * low + mid * mid + high * high, 1e-4f, $"注水 {f} g/s：等功率");
            }
            BarAudioSpec.PourWeights(2f, out float l2, out _, out _);
            BarAudioSpec.PourWeights(5f, out _, out float m5, out _);
            BarAudioSpec.PourWeights(9f, out _, out _, out float h9);
            Assert.AreEqual(1f, l2, 1e-4f);
            Assert.AreEqual(1f, m5, 1e-4f);
            Assert.AreEqual(1f, h9, 1e-4f);
            for (float fill = 0f; fill <= 1f; fill += 0.05f)
            {
                BarAudioSpec.ServerWeights(fill, out float a, out float b, out float c);
                Assert.AreEqual(1f, a * a + b * b + c * c, 1e-4f, $"下壺 {fill:P0}：等功率");
            }
            Assert.AreEqual(0.3f + 0.7f / 3f, BarAudioSpec.PumpPitch(3f), 1e-4f, "預浸 3 bar 的音高 0.53");
            Assert.AreEqual(1f, BarAudioSpec.PumpPitch(9f), 1e-4f);
            Assert.AreEqual(Mathf.Pow(BarAudioSpec.PumpPitch(3f), 1.5f), BarAudioSpec.PumpVolume(BarAudioSpec.PumpPitch(3f)), 1e-4f, "音量 = 音高^1.5（小約 4 dB）");
            string roll = BarAudioSpec.RollPitchTake;
            try
            {
                BarAudioSpec.RollPitchTake = "a";
                Assert.AreEqual(1f, BarAudioSpec.RollPitch(0f), 1e-5f, "冰牛奶：原本的音高");
                Assert.AreEqual(Mathf.Pow(2f, 4f / 12f), BarAudioSpec.RollPitch(1f), 1e-4f, "65 °C：升 4 個半音（1.26）");
                BarAudioSpec.RollPitchTake = "b";
                Assert.AreEqual(Mathf.Pow(2f, -2f / 12f), BarAudioSpec.RollPitch(1f), 1e-4f, "版本 b：越熱越低");
                BarAudioSpec.RollPitchTake = "m";
                Assert.AreEqual(1f, BarAudioSpec.RollPitch(1f), 1e-5f, "m：照錄音的音高，不變");
            }
            finally
            {
                BarAudioSpec.RollPitchTake = roll;
            }
            Assert.AreEqual(0.6f, BarAudioSpec.PourDropGain(0.02f), 1e-4f, "很低的落差：最小 0.6");
            Assert.AreEqual(1f, BarAudioSpec.PourDropGain(0.14f), 1e-4f, "桌面的 14 公分：1");
            Assert.Less(BarAudioSpec.PourMuffleHz(0.02f), BarAudioSpec.PourMuffleHz(0.14f), "低的悶、高的亮");
            // 杯子放下照地方挑
            Assert.IsTrue(BarAudioSpec.PlacedSound(ItemKind.Cup, BarSurface.DripTray, false, out string tray, out _));
            Assert.AreEqual(Sounds.BarCupTray, tray);
            BarAudioSpec.PlacedSound(ItemKind.Cup, BarSurface.CupWarmer, false, out string warmer, out _);
            Assert.AreEqual(Sounds.BarCupWarmer, warmer);
            BarAudioSpec.PlacedSound(ItemKind.Cup, BarSurface.Serving, true, out string saucer, out _);
            Assert.AreEqual(Sounds.BarCappaSaucer, saucer, "卡布杯放到出杯的位置時墊杯碟");
            BarAudioSpec.PlacedSound(ItemKind.Cup, BarSurface.Counter, false, out string counter, out _);
            Assert.AreEqual(Sounds.BarCupCounter, counter);
            Assert.IsFalse(BarAudioSpec.PlacedSound(ItemKind.Filter, BarSurface.Dripper, false, out _, out _), "濾紙有自己的聲音");
        }

        // ---- 音效包 ----

        [Test]
        public void Pack_OriginalsAreTheHandoffBytes_CutsMatchTheirRecord_BankUsesTheCuts()
        {
            SoundBank bank = Bank();
            // 原檔：15 個，SHA-256 和交接包的 manifest 一樣
            string manifest = File.ReadAllText(Full(BarPackSounds.OriginalFolder + "/manifest.json"));
            string[] originals = Directory.GetFiles(Full(BarPackSounds.OriginalFolder), "*.wav", SearchOption.AllDirectories);
            Assert.AreEqual(15, originals.Length, "交接包的 15 個 WAV");
            foreach (string path in originals)
            {
                string asset = "Assets" + path.Substring(Application.dataPath.Length).Replace('\\', '/');
                StringAssert.Contains(Sha256(asset), manifest, $"{asset}：和交接包逐位元組相同");
            }
            // 衍生的剪輯：來源紀錄（cuts.tsv）的每一行，檔案的 SHA-256 一樣；聲音表照 BarPackSounds 用這些檔
            string[] lines = File.ReadAllLines(Full(BarPackSounds.CutsTable));
            string[] header = lines[0].Split('\t');
            int idCol = Array.IndexOf(header, "id"), shaCol = Array.IndexOf(header, "sha256"), srcCol = Array.IndexOf(header, "source");
            var recorded = new HashSet<string>();
            foreach (string line in lines.Skip(1).Where(l => l.Length > 0))
            {
                string[] f = line.Split('\t');
                string asset = BarPackSounds.CutsFolder + "/" + f[idCol] + ".wav";
                Assert.AreEqual(f[shaCol], Sha256(asset), $"{asset}：和來源紀錄一樣");
                Assert.IsTrue(File.Exists(Full(BarPackSounds.OriginalFolder + "/" + f[srcCol])), $"{asset}：原檔 {f[srcCol]} 在");
                recorded.Add(f[idCol]);
            }
            foreach (BarPackSounds.Entry e in BarPackSounds.All)
            {
                CollectionAssert.Contains(recorded, e.Id, $"{e.Id}：有來源紀錄");
                CollectionAssert.Contains(Sounds.BarPack, e.Id);
                CollectionAssert.DoesNotContain(Sounds.All, e.Id, $"{e.Id}：不在 Sounds.All（沒有合成函式）");
                SoundEntry entry = bank.Find(e.Id);
                Assert.IsNotNull(entry, $"{e.Id}：聲音表裡有");
                Assert.AreEqual(1, entry.clips.Count);
                Assert.AreEqual(e.Path, AssetDatabase.GetAssetPath(entry.clips[0]), $"{e.Id}：用 Cuts 的檔（不是產生器的資料夾）");
                Assert.AreEqual(e.Loop, entry.loop, $"{e.Id}：循環");
                Assert.AreEqual(SoundGroup.Effects, entry.group, $"{e.Id}：音效");
                Assert.IsTrue(entry.spatial && entry.followsLocation, $"{e.Id}：3D、屬於地點");
                Assert.IsFalse(entry.untracked, e.Id);
                StringAssert.Contains("MOSS-SoundEffect", entry.note, $"{e.Id}：備註寫了來源");
                var importer = (AudioImporter)AssetImporter.GetAtPath(e.Path);
                Assert.IsTrue(importer.forceToMono, $"{e.Id}：3D 是單聲道");
                Assert.AreEqual(SoundBuilder.LoadTypeFor(e.Loop, entry.clips[0].length), importer.defaultSampleSettings.loadType, $"{e.Id}：載入方式");
                var so = new SerializedObject(importer);
                SerializedProperty normalize = so.FindProperty("m_Normalize");
                if (normalize != null) Assert.IsFalse(normalize.boolValue, $"{e.Id}：匯入時不正規化");
            }
            Assert.IsFalse(BarPackSounds.CutsFolder.StartsWith(SoundBuilder.GeneratedFolder, StringComparison.Ordinal), "和產生器的資料夾分開");
        }

        [Test]
        public void Pack_LoopSeamsAreInvisible_AlsoWhenPlayedThreeRoundsInARow()
        {
            foreach (BarPackSounds.Entry e in BarPackSounds.All.Where(x => x.Loop))
            {
                float[] y = Samples(e.Path, out int channels);
                Assert.AreEqual(1, channels, e.Id);
                SoundMetrics m = SoundMetrics.Measure(y, 1, Synth.SampleRate);
                Assert.IsTrue(m.SeamOk, $"{e.Id}：取樣的接縫 {m.SeamJump:E2}（上限 {SoundMetrics.SeamFactor * m.DiffRms:E2}）");
                Assert.IsEmpty(m.Problems(true), e.Id + "：" + string.Join("；", m.Problems(true)));
                double[] d = y.Select(v => (double)v).ToArray();
                (double seam, double typical) = AudioAnalysis.SeamLevelJump(d, 0.1);
                Assert.LessOrEqual(Math.Abs(seam), Math.Max(1.5, 2.0 * typical), $"{e.Id}：接縫前後 0.1 秒的大小差 {seam:F2} dB（一般 {typical:F2}）");
                // 連播三輪：每 50 毫秒的大小，接縫兩邊的差不比全部相鄰兩格的差的 99 百分位大
                double[] three = d.Concat(d).Concat(d).ToArray();
                int w = Synth.Frames(0.05);
                var levels = new List<double>();
                for (int i = 0; i + w <= three.Length; i += w)
                {
                    double s = 0.0;
                    for (int k = 0; k < w; k++) s += three[i + k] * three[i + k];
                    levels.Add(10.0 * Math.Log10(s / w + 1e-30));
                }
                var diffs = new List<double>();
                for (int k = 1; k < levels.Count; k++) diffs.Add(Math.Abs(levels[k] - levels[k - 1]));
                diffs.Sort();
                double p99 = diffs[(int)(diffs.Count * 0.99)];
                foreach (int seamAt in new[] { d.Length, 2 * d.Length })
                {
                    int k = seamAt / w;
                    double jump = Math.Abs(levels[k] - levels[k - 1]);
                    Assert.LessOrEqual(jump, Math.Max(2.0, p99), $"{e.Id}：連播的接縫 {jump:F2} dB（全檔相鄰兩格的 99 百分位 {p99:F2}）");
                }
            }
        }

        [Test]
        public void Pack_LicensesAreInTheThirdPartyFolder_WithTheRegionRestriction()
        {
            const string folder = "Assets/ThirdParty/BarSfx";
            string manifest = File.ReadAllText(Full(BarPackSounds.OriginalFolder + "/manifest.json"));
            foreach (string name in new[] { "Apache-2.0.txt", "NOTICE.txt", "Qwen3-LICENSE.txt", "Tencent-Hunyuan-LICENSE.txt" })
            {
                string asset = folder + "/Licenses/" + name;
                Assert.IsTrue(File.Exists(Full(asset)), asset);
                StringAssert.Contains(Sha256(asset), manifest, $"{asset}：原樣（和交接包的 manifest 一樣）");
            }
            string readme = File.ReadAllText(Full(folder + "/README.md"));
            StringAssert.Contains("MOSS-SoundEffect v2.0", readme, "標示");
            foreach (string region in new[] { "歐盟", "英國", "南韓" }) StringAssert.Contains(region, readme, "發行地區的限制");
            StringAssert.Contains("UseGeneratedPack", readme, "怎麼整組換掉");
        }

        [Test]
        public void MasterSwitch_Off_NothingFromThePack_On_TheFiveFamiliesUseIt_EachTakeIsRegistered()
        {
            bool pack = BarAudioSpec.UseGeneratedPack;
            string ek43 = BarAudioSpec.Ek43Take, e80 = BarAudioSpec.E80sTake, strada = BarAudioSpec.StradaTake, leva = BarAudioSpec.LevaTake, steam = BarAudioSpec.SteamTake;
            SoundBank bank = Bank();
            try
            {
                // 預設：五組用音效包（m），打奶泡是近拍版
                Assert.AreEqual("m", ek43);
                Assert.AreEqual("m", e80);
                Assert.AreEqual("m", strada);
                Assert.AreEqual("m", leva);
                Assert.AreEqual("m", steam);
                Assert.AreEqual("a", BarAudioSpec.PourTake, "注水：合成的 a");
                Assert.AreEqual("a", BarAudioSpec.RollPitchTake, "捲入：越熱越高");
                Assert.IsTrue(pack, "總開關預設開著");
                BarAudioSpec.UseGeneratedPack = true;
                Assert.AreEqual(Sounds.BarPackEk43Idle, BarAudioSpec.Ek43Idle);
                Assert.AreEqual(Sounds.BarPackE80sGrind, BarAudioSpec.E80sGrind);
                Assert.AreEqual(Sounds.BarPackStradaRelease, BarAudioSpec.StradaRelease);
                Assert.AreEqual(Sounds.BarPackLevaPress, BarAudioSpec.LevaPull);
                Assert.AreEqual(Sounds.BarPackSteamRoll, BarAudioSpec.SteamRoll);
                BarAudioSpec.SteamTake = "m2";
                Assert.AreEqual(Sounds.BarPackSteam2Roll, BarAudioSpec.SteamRoll, "m2：Micra 版");
                foreach (string id in BarAudioSpec.CurrentIds()) Assert.IsNotNull(bank.Find(id), $"{id}：聲音表裡有");
                // 總開關關掉：一個都不是音效包的
                BarAudioSpec.UseGeneratedPack = false;
                foreach (string id in BarAudioSpec.CurrentIds())
                {
                    Assert.IsFalse(Sounds.IsBarPack(id), $"總開關關掉：{id} 不是音效包的");
                    CollectionAssert.Contains(Sounds.Bar, id, $"{id}：是合成的");
                }
                Assert.AreEqual(Sounds.BarEk43IdleA, BarAudioSpec.Ek43Idle, "選 m、總開關關掉：換成 a");
                // 每一組的每一個版本都在聲音表裡（改一個字就能換）
                BarAudioSpec.UseGeneratedPack = true;
                foreach (string take in new[] { "a", "b", "m", "m2" })
                {
                    BarAudioSpec.Ek43Take = BarAudioSpec.E80sTake = BarAudioSpec.StradaTake = BarAudioSpec.LevaTake = BarAudioSpec.SteamTake = take;
                    BarAudioSpec.PourTake = take == "b" ? "b" : "a";
                    foreach (string id in BarAudioSpec.CurrentIds()) Assert.IsNotNull(bank.Find(id), $"版本 {take}：{id} 在聲音表裡");
                }
                BarAudioSpec.Ek43Take = "b";
                Assert.AreEqual(Sounds.BarEk43GrindB, BarAudioSpec.Ek43Grind);
                BarAudioSpec.StradaTake = "b";
                Assert.IsTrue(BarAudioSpec.VanePump, "Strada 選 b：葉片泵");
            }
            finally
            {
                BarAudioSpec.UseGeneratedPack = pack;
                BarAudioSpec.Ek43Take = ek43;
                BarAudioSpec.E80sTake = e80;
                BarAudioSpec.StradaTake = strada;
                BarAudioSpec.LevaTake = leva;
                BarAudioSpec.SteamTake = steam;
                BarAudioSpec.PourTake = "a";
            }
        }
    }
}
