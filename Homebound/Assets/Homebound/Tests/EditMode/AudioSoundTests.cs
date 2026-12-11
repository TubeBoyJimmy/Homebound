using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Editor.Audio;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Content;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 聲音（M5 第七批）：聲音表、每個檔的數字（第 3 節的限制）、循環的接縫、產生器重跑逐位元組相同、匯入設定、長度和遊戲裡的時間一致。
    /// 我們聽不到，所以全部用數字檢查；頻譜圖在 E:\Dev\hb\audio1-shots\（人看）。
    /// </summary>
    public class AudioSoundTests
    {
        static SoundBank Bank()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBuilder.BankPath);
            Assert.IsNotNull(bank, $"找不到聲音表 {SoundBuilder.BankPath}（選單：Homebound／聲音／重新產生全部）");
            return bank;
        }

        /// <summary>每個檔：(id, 變化編號)。</summary>
        static IEnumerable<TestCaseData> Files()
        {
            foreach (SoundRecipe recipe in SoundRecipes.All)
                for (int v = 0; v < recipe.Variants; v++)
                    yield return new TestCaseData(recipe.Id, v).SetName($"{recipe.FileName(v)}");
        }

        static string FullPath(string assetPath) => Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);

        /// <summary>不進版本控制的長循環還沒產生（新的電腦上跑「重新產生全部」之前）：這種時候改用記憶體裡現場合成的取樣檢查內容。</summary>
        static bool NotGeneratedYet(SoundRecipe recipe, int variant) => recipe.Untracked && !File.Exists(FullPath(SoundBuilder.ClipPath(recipe, variant)));

        static float[] Rendered(SoundRecipe recipe, int variant, out int channels)
        {
            SynthClip clip = recipe.Render(variant);
            channels = clip.Channels;
            return clip.Samples.Select(v => (float)v).ToArray();
        }

        /// <summary>
        /// 讀出一個檔的取樣：Decompress On Load 的用 AudioClip.GetData（Unity 實際載入的資料）。
        /// Compressed In Memory 的（長的循環）Unity 不給 GetData（實測回傳 false、全是 0），改讀 WAV 原檔。
        /// </summary>
        static float[] ReadSamples(SoundRecipe recipe, int variant, out int channels, out int rate, out string source)
        {
            string path = SoundBuilder.ClipPath(recipe, variant);
            if (NotGeneratedYet(recipe, variant))
            {
                rate = Synth.SampleRate;
                source = "還沒產生（不進版本控制的長循環）：記憶體裡現場合成";
                return Rendered(recipe, variant, out channels);
            }
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.IsNotNull(clip, $"{path} 沒有匯入成 AudioClip");
            if (clip.loadType == AudioClipLoadType.DecompressOnLoad)
            {
                var data = new float[clip.samples * clip.channels];
                Assert.IsTrue(clip.GetData(data, 0), $"{path}：GetData 失敗");
                channels = clip.channels;
                rate = clip.frequency;
                source = "AudioClip.GetData";
                return data;
            }
            float[] wav = WavFile.Decode(File.ReadAllBytes(FullPath(path)), out channels, out rate);
            Assert.AreEqual(clip.channels, channels, $"{path}：聲道數和匯入的不一樣");
            Assert.AreEqual(clip.samples, wav.Length / channels, $"{path}：長度和匯入的不一樣");
            source = "WAV 原檔（Compressed In Memory 不能 GetData）";
            return wav;
        }

        // ---- 聲音表 ----

        [Test]
        public void SoundBank_Validates_IsReferencedByTheContentLibrary_AndEveryIdHasARecipe()
        {
            SoundBank bank = Bank();
            List<string> problems = bank.Validate();
            Assert.IsEmpty(problems, string.Join("\n", problems));
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(SoundBuilder.LibraryPath);
            Assert.AreSame(bank, library.sounds, "內容清單要引用聲音表");
            CollectionAssert.AreEquivalent(Sounds.All, SoundRecipes.All.Select(r => r.Id), "每個 id 一個合成函式，沒有多的");
            Assert.AreEqual(Sounds.All.Length, Sounds.All.Distinct().Count(), "id 不重複");
            foreach (string id in Sounds.All)
            {
                SoundEntry entry = bank.Find(id);
                SoundRecipe recipe = SoundRecipes.Find(id);
                Assert.AreEqual(recipe.Variants, entry.clips.Count, $"{id}：檔案數和變化數一樣");
                Assert.AreEqual(recipe.Loop, entry.loop, $"{id}：循環的設定和合成的一樣");
                Assert.AreEqual(recipe.Untracked, entry.untracked, $"{id}：不進版本控制的長循環要標記（檔案可能還沒產生）");
                for (int v = 0; v < recipe.Variants; v++)
                {
                    if (NotGeneratedYet(recipe, v)) continue;
                    Assert.AreEqual(SoundBuilder.ClipPath(recipe, v), AssetDatabase.GetAssetPath(entry.clips[v]), $"{id}：第 {v + 1} 個檔");
                }
                Assert.IsFalse(string.IsNullOrEmpty(entry.note), $"{id}：備註寫了合成的方法");
            }
        }

        [Test]
        public void SoundBank_Validate_CatchesProblems()
        {
            var bank = ScriptableObject.CreateInstance<SoundBank>();
            try
            {
                bank.entries.Add(new SoundEntry { id = "【自動測試】a", volume = 1.5f });
                bank.entries.Add(new SoundEntry { id = "【自動測試】a", spatial = true, minDistance = 5f, maxDistance = 2f });
                bank.entries.Add(new SoundEntry { id = "【自動測試】b", pitchMin = 1.2f, pitchMax = 0.9f, group = SoundGroup.Interface, followsLocation = true });
                List<string> problems = bank.Validate();
                string all = string.Join("\n", problems);
                StringAssert.Contains("id 重複", all);
                StringAssert.Contains("沒有檔", all);
                StringAssert.Contains("音量", all);
                StringAssert.Contains("3D 的距離", all);
                StringAssert.Contains("音高範圍", all);
                StringAssert.Contains("介面的聲音不屬於地點", all);
                StringAssert.Contains(Sounds.DoorChime, all, "Sounds.All 裡的每一個都要有");
            }
            finally
            {
                Object.DestroyImmediate(bank);
            }
        }

        [Test]
        public void Defaults_AreConservative_InterfaceTheQuietest()
        {
            // 程式的預設（SoundBuilder.Defaults、AudioService.Default*）；聲音表裡的值使用者可以在 Inspector 調，這裡不管
            foreach (KeyValuePair<string, SoundBuilder.Mix> pair in SoundBuilder.Defaults)
            {
                SoundBuilder.Mix mix = pair.Value;
                Assert.LessOrEqual(mix.Volume, 0.9f, $"{pair.Key}：預設音量保守");
                if (mix.Group == SoundGroup.Interface) Assert.LessOrEqual(mix.Volume, 0.3f, $"{pair.Key}：介面的聲音最小");
                if (mix.Group == SoundGroup.Ambience) Assert.LessOrEqual(mix.Volume, 0.8f, $"{pair.Key}：環境聲在那裡但不吵");
            }
            CollectionAssert.AreEquivalent(Sounds.All, SoundBuilder.Defaults.Keys, "每個 id 都有預設");
            Assert.LessOrEqual(AudioService.DefaultInterfaceVolume, AudioService.DefaultEffectsVolume, "介面的群組最小");
            Assert.LessOrEqual(AudioService.DefaultInterfaceVolume, AudioService.DefaultAmbienceVolume, "介面的群組最小");
            Assert.LessOrEqual(AudioService.DefaultMasterVolume, 0.8f, "總音量保守");
        }

        [Test]
        public void Positional_SoundsAre3D_WithSensibleDistances_UiAndAmbience2D()
        {
            SoundBank bank = Bank();
            // 2026-12-10 聲音第三輪：腳步（在腳的位置）、坐下站起（在座位）、車內的提示音（門上、天花板的喇叭）、電影院的配樂（銀幕後面）改成 3D
            foreach (string id in Sounds.Steps.Concat(new[] { Sounds.SeatSit, Sounds.SeatStand, Sounds.CarArrival }))
            {
                SoundEntry e = bank.Find(id);
                Assert.IsTrue(e.spatial, $"{id}：3D");
                Assert.That(e.minDistance, Is.InRange(1.4f, 2.5f), $"{id}：最近距離（腳在聽者下方約 1.5 公尺、座位、頭上的喇叭都在這個距離以內，不衰減）");
                Assert.That(e.maxDistance, Is.InRange(10f, 30f), $"{id}：最遠距離");
            }
            foreach (string id in new[] { Sounds.AmbCinemaCalmL, Sounds.AmbCinemaCalmR, Sounds.AmbCinemaBrightL, Sounds.AmbCinemaBrightR, Sounds.AmbCinemaTenseL, Sounds.AmbCinemaTenseR })
            {
                SoundEntry e = bank.Find(id);
                Assert.IsTrue(e.spatial, $"{id}：銀幕後面的 3D 音源");
                Assert.That(e.minDistance, Is.InRange(5f, 12f), $"{id}：最近距離（整個廳差不多一樣大）");
                Assert.IsTrue(e.followsLocation, $"{id}：屬於電影院");
                Assert.AreEqual(SoundGroup.Ambience, e.group, $"{id}：環境聲（不是背景音樂）");
            }
            foreach (string id in new[] { Sounds.AmbCafeChatter, Sounds.AmbCafeCrowd, Sounds.AmbCafeRoom, Sounds.AmbRestaurantChatter, Sounds.AmbRestaurantCrowd, Sounds.AmbRestaurantRoom, Sounds.AmbAquarium })
            {
                SoundEntry e = bank.Find(id);
                Assert.IsFalse(e.spatial, $"{id}：2D 的環境底（自己帶著房間）");
                Assert.IsTrue(e.followsLocation, $"{id}：屬於地點");
                Assert.AreEqual(SoundGroup.Ambience, e.group, $"{id}：環境聲");
                Assert.IsTrue(e.loop, $"{id}：循環");
            }
            foreach (string id in new[] { Sounds.TrainRoll, Sounds.TrainBrake, Sounds.TrainDepart })
            {
                SoundEntry e = bank.Find(id);
                Assert.IsTrue(e.spatial, $"{id}：列車的聲音是 3D");
                Assert.That(e.minDistance, Is.InRange(1f, 6f), $"{id}：最近距離（列車 3–60 公尺這個量級）");
                Assert.That(e.maxDistance, Is.InRange(30f, 120f), $"{id}：最遠距離");
            }
            foreach (string id in new[] { Sounds.DoorChime, Sounds.DoorOpen, Sounds.DoorClose })
            {
                SoundEntry e = bank.Find(id);
                Assert.IsTrue(e.spatial, $"{id}：門的聲音是 3D");
                Assert.That(e.minDistance, Is.InRange(0.5f, 2f), $"{id}：最近距離（門 1–15 公尺這個量級）");
                Assert.That(e.maxDistance, Is.InRange(8f, 25f), $"{id}：最遠距離");
            }
            foreach (string id in new[] { Sounds.AmbTrainRun, Sounds.AmbTrainIdle, Sounds.AmbPlatform, Sounds.UiAdvance, Sounds.UiChoice, Sounds.PhoneMessage })
                Assert.IsFalse(bank.Find(id).spatial, $"{id}：2D");
            // 第四輪：五個新去處——2D 的底（自己帶著空間、四面八方）、3D 的有位置的音源；都是環境聲、都屬於地點
            string[] beds = { Sounds.AmbBeachBed, Sounds.AmbAmuseCrowd, Sounds.AmbAmuseBed, Sounds.AmbAmuseGondola, Sounds.AmbArcadeBed, Sounds.AmbArcadeBooth,
                              Sounds.AmbDeptBed, Sounds.AmbDeptMusic, Sounds.AmbHillForest, Sounds.AmbHillLookout };
            foreach (string id in Sounds.Outings)
            {
                SoundEntry e = bank.Find(id);
                Assert.AreEqual(SoundGroup.Ambience, e.group, $"{id}：環境聲");
                Assert.IsTrue(e.followsLocation, $"{id}：屬於地點（換地點就停）");
                Assert.AreEqual(!beds.Contains(id), e.spatial, $"{id}：{(beds.Contains(id) ? "2D 的底" : "3D 的音源")}");
                if (e.spatial) Assert.Less(e.minDistance, e.maxDistance, $"{id}：最近、最遠距離");
            }
            Assert.That(bank.Find(Sounds.AmbBeachWavesC).minDistance, Is.InRange(6f, 15f), "海浪：一整條水邊的聲音，近處不會一下子變很大");
            Assert.That(bank.Find(Sounds.AmbAmuseMusicBox).maxDistance, Is.GreaterThan(80f), "鞦韆塔在約 60 公尺外：最遠距離要比它遠");
            Assert.That(bank.Find(Sounds.AmbDeptFridge).maxDistance, Is.LessThanOrEqualTo(10f), "展示櫃：靠近才聽得到");
            foreach (string id in Sounds.Steps.Concat(new[] { Sounds.SeatSit, Sounds.SeatStand, Sounds.UiAdvance, Sounds.UiChoice, Sounds.PhoneMessage }))
                Assert.IsFalse(bank.Find(id).followsLocation, $"{id}：不屬於地點（換地點不會被切掉）");
        }

        // ---- 每個檔的數字 ----

        [TestCaseSource(nameof(Files))]
        public void File_IsWithinTheLimits(string id, int variant)
        {
            SoundRecipe recipe = SoundRecipes.Find(id);
            float[] samples = ReadSamples(recipe, variant, out int channels, out int rate, out string source);
            Assert.AreEqual(Synth.SampleRate, rate, "44.1 kHz");
            SoundMetrics m = SoundMetrics.Measure(samples, channels, rate);
            List<string> problems = m.Problems(recipe.Loop);
            Debug.Log($"{recipe.FileName(variant)}（{source}）：{m.Seconds:F3} 秒、{channels} 聲道、最大 {m.PeakDb:F2} dBFS、RMS {m.RmsDb:F2} dBFS、" +
                      $"直流 {m.Dc:E1}、削波 {m.Clipped}、頻譜重心 {m.CentroidHz:F0} Hz" +
                      (recipe.Loop ? $"、接縫差 {m.SeamJump:E2}（上限 {SoundMetrics.SeamFactor * m.DiffRms:E2}）、斜率差 {m.SeamSlope:E2}（上限 {SoundMetrics.SeamFactor * m.SecondDiffRms:E2}）" : ""));
            Assert.IsEmpty(problems, $"{recipe.FileName(variant)}：" + string.Join("；", problems));
            Assert.LessOrEqual(m.PeakDb, SoundMetrics.MaxPeakDb);
            Assert.Greater(m.PeakDb, -30.0, "不是空的檔");
        }

        [Test]
        public void Loops_SeamIsInvisible_AndTheLevelDoesNotJump()
        {
            foreach (SoundRecipe recipe in SoundRecipes.All.Where(r => r.Loop))
            {
                int channels, rate = Synth.SampleRate;
                float[] samples = NotGeneratedYet(recipe, 0) ? Rendered(recipe, 0, out channels)
                    : WavFile.Decode(File.ReadAllBytes(FullPath(SoundBuilder.ClipPath(recipe, 0))), out channels, out rate);
                SoundMetrics m = SoundMetrics.Measure(samples, channels, rate);
                Assert.IsTrue(m.SeamOk, $"{recipe.Id}：接縫差 {m.SeamJump:E2}、斜率差 {m.SeamSlope:E2}");
                Assert.Less(System.Math.Abs(m.SeamLevelDb), 4.0, $"{recipe.Id}：接縫前後 50 毫秒的音量差 {m.SeamLevelDb:F2} dB");
            }
        }

        [Test]
        public void Lengths_MatchTheBrief_AndTheDoorsInTheGame()
        {
            var expected = new Dictionary<string, (double min, double max)>
            {
                { Sounds.AmbTrainRun, (8, 12) }, { Sounds.AmbTrainIdle, (6, 10) }, { Sounds.AmbPlatform, (10, 15) }, { Sounds.TrainRoll, (4, 6) },
                { Sounds.TrainBrake, (2.2, 2.8) }, { Sounds.TrainDepart, (4.5, 5.5) }, { Sounds.DoorChime, (1.4, 1.8) },
                { Sounds.DoorOpen, (TrainExteriorSpec.DoorOpenSeconds + 0.1, TrainExteriorSpec.DoorOpenSeconds + 0.5) },
                { Sounds.DoorClose, (TrainExteriorSpec.DoorCloseSeconds + 0.2, TrainExteriorSpec.DoorCloseSeconds + 0.6) },
                // 腳步：2026-12-09 重做（交辦的人轉達使用者「step 聽起來很假」），多了很短的室內反射，0.30 秒（原本 0.14–0.16 秒）；
                // 2026-12-10 聲音第三輪：腳跟、前腳掌分開的乾的檔，0.28–0.36 秒（碎石的「沙沙」長一點）
                { Sounds.CarArrival, (1.0, 1.4) }, { Sounds.StepHard, (0.25, 0.35) }, { Sounds.UiAdvance, (0.03, 0.0999) },
                { Sounds.UiChoice, (0.05, 0.1499) }, { Sounds.PhoneMessage, (0.4, 0.6) },
                { Sounds.StepTrain, (0.25, 0.4) }, { Sounds.StepWood, (0.25, 0.4) }, { Sounds.StepCarpet, (0.25, 0.4) }, { Sounds.StepAsphalt, (0.25, 0.4) },
                { Sounds.StepGravel, (0.25, 0.4) }, { Sounds.StepElevator, (0.25, 0.4) }, { Sounds.SeatSit, (0.5, 0.9) }, { Sounds.SeatStand, (0.5, 0.9) },
                // 交談聲：說明書「長度至少 40 秒」；底噪 16 秒；電影院的配樂 64 秒
                { Sounds.AmbCafeChatter, (40, 90) }, { Sounds.AmbCafeCrowd, (40, 90) }, { Sounds.AmbRestaurantChatter, (40, 90) }, { Sounds.AmbRestaurantCrowd, (40, 90) },
                { Sounds.AmbCafeRoom, (12, 20) }, { Sounds.AmbRestaurantRoom, (12, 20) }, { Sounds.AmbAquarium, (15, 20.5) },
                { Sounds.AmbCinemaCalmL, (40, 90) }, { Sounds.AmbCinemaCalmR, (40, 90) }, { Sounds.AmbCinemaBrightL, (40, 90) }, { Sounds.AmbCinemaBrightR, (40, 90) },
                { Sounds.AmbCinemaTenseL, (40, 90) }, { Sounds.AmbCinemaTenseR, (40, 90) },
                // 第四輪：五個新去處（說明書：長的循環至少 40 秒；短的、只在小空間裡的 12–20 秒；新的地面同其他地面）
                { Sounds.StepBoardwalk, (0.25, 0.4) }, { Sounds.StepSand, (0.25, 0.4) }, { Sounds.StepLeaves, (0.25, 0.4) },
                { Sounds.AmbBeachBed, (40, 90) }, { Sounds.AmbBeachWavesW, (40, 95) }, { Sounds.AmbBeachWavesC, (40, 95) }, { Sounds.AmbBeachWavesE, (40, 95) },
                { Sounds.AmbBeachPinesW, (40, 90) }, { Sounds.AmbBeachPinesE, (40, 90) }, { Sounds.SfxBeachGull, (1.0, 3.5) },
                { Sounds.AmbAmuseCrowd, (40, 90) }, { Sounds.AmbAmuseBed, (40, 90) }, { Sounds.AmbAmuseMusicBox, (40, 90) }, { Sounds.AmbAmuseGriddle, (40, 90) },
                { Sounds.AmbAmuseWheel, (40, 90) }, { Sounds.AmbAmuseGondola, (40, 90) }, { Sounds.SfxAmuseCork, (0.5, 1.2) },
                { Sounds.AmbArcadeBed, (40, 90) }, { Sounds.AmbArcadeCranesW, (40, 90) }, { Sounds.AmbArcadeCranesE, (40, 90) }, { Sounds.AmbArcadeRhythmA, (40, 90) },
                { Sounds.AmbArcadeRhythmB, (40, 90) }, { Sounds.AmbArcadePhoto, (40, 90) }, { Sounds.AmbArcadeBooth, (12, 20) }, { Sounds.SfxArcadeCoin, (0.4, 2.0) },
                { Sounds.AmbDeptBed, (40, 90) }, { Sounds.AmbDeptMusic, (90, 110) }, { Sounds.AmbDeptEscalator, (12, 20) }, { Sounds.AmbDeptFridge, (10, 20) },
                { Sounds.AmbHillForest, (40, 90) }, { Sounds.AmbHillLookout, (40, 90) }, { Sounds.SfxHillBird, (0.8, 2.5) },
            };
            // 第八批：咖啡吧台（barsound 的 sounds.md 列的長度，±0.05 秒）
            foreach ((string id, double seconds) in BarSeconds) expected[id] = (seconds - 0.05, seconds + 0.05);
            foreach (SoundRecipe recipe in SoundRecipes.All)
            {
                for (int v = 0; v < recipe.Variants; v++)
                {
                    (double min, double max) = expected[recipe.Id];
                    if (NotGeneratedYet(recipe, v))
                    {
                        Assert.That(recipe.Render(v).Seconds, Is.InRange(min, max), $"{recipe.FileName(v)} 的長度（還沒產生：現場合成）");
                        continue;
                    }
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundBuilder.ClipPath(recipe, v));
                    Assert.That(clip.length, Is.InRange(min, max), $"{recipe.FileName(v)} 的長度");
                }
            }
            // 合成用的數字和遊戲裡的一樣（純 C# 的合成程式碼不能直接讀遊戲的常數，抄了一份）
            Assert.AreEqual(TrainExteriorSpec.DoorOpenSeconds, SoundRecipes.DoorOpenSeconds, 1e-6, "開門的秒數");
            Assert.AreEqual(TrainExteriorSpec.DoorCloseSeconds, SoundRecipes.DoorCloseSeconds, 1e-6, "關門的秒數");
            Assert.AreEqual(TrainExteriorSpec.WheelBase, SoundRecipes.WheelBase, 1e-6, "軸距");
            Assert.AreEqual(TrainExteriorSpec.BogieHalfSpacing * 2.0, SoundRecipes.BogieSpacing, 1e-4, "轉向架的間距");
            Assert.AreEqual(StationPlatformSpec.CarPitch, SoundRecipes.CarPitch, 1e-6, "車廂的間距");
        }

        /// <summary>咖啡吧台的聲音的長度（tools-barsound/results/sounds.md 的「秒」欄；好幾個變化的每一個都一樣長）。</summary>
        static readonly (string id, double seconds)[] BarSeconds =
        {
            (Sounds.BarEk43StartA, 1.80), (Sounds.BarEk43IdleA, 4.00), (Sounds.BarEk43GrindA, 4.00), (Sounds.BarEk43LastA, 1.00), (Sounds.BarEk43StopA, 3.60),
            (Sounds.BarEk43StartB, 1.80), (Sounds.BarEk43IdleB, 4.00), (Sounds.BarEk43GrindB, 4.00), (Sounds.BarEk43LastB, 1.00), (Sounds.BarEk43StopB, 3.60),
            (Sounds.BarE80sDoseA, 5.15), (Sounds.BarE80sStartA, 0.60), (Sounds.BarE80sGrindA, 4.00), (Sounds.BarE80sStopA, 1.00),
            (Sounds.BarE80sDoseB, 5.15), (Sounds.BarE80sStartB, 0.60), (Sounds.BarE80sGrindB, 4.00), (Sounds.BarE80sStopB, 1.00),
            (Sounds.BarPourLowA, 6.00), (Sounds.BarPourMidA, 6.00), (Sounds.BarPourHighA, 6.00), (Sounds.BarPourLowB, 6.00), (Sounds.BarPourMidB, 6.00), (Sounds.BarPourHighB, 6.00),
            (Sounds.BarPourBloom, 6.00), (Sounds.BarPourStart, 0.40), (Sounds.BarPourStop, 0.90),
            (Sounds.BarServerStream1, 6.00), (Sounds.BarServerStream2, 6.00), (Sounds.BarServerStream3, 6.00), (Sounds.BarServerDrop, 0.25),
            (Sounds.BarStradaValve, 0.90), (Sounds.BarStradaPumpA, 4.00), (Sounds.BarStradaPumpB, 4.00), (Sounds.BarStradaPumpStartB, 0.60), (Sounds.BarStradaPumpStopB, 0.60),
            (Sounds.BarStradaLine, 4.00), (Sounds.BarStradaRelease, 1.30), (Sounds.BarEspressoStream, 4.00), (Sounds.BarEspressoDrips, 2.50),
            (Sounds.BarLevaPullA, 1.80), (Sounds.BarLevaPullB, 1.80), (Sounds.BarLevaRise, 6.00), (Sounds.BarLevaTop, 0.40),
            (Sounds.BarPfLock, 0.80), (Sounds.BarPfUnlock, 0.80), (Sounds.BarTampPress, 0.40), (Sounds.BarTampTap, 0.20), (Sounds.BarKnock, 0.60),
            (Sounds.BarCupTray, 0.50), (Sounds.BarCupCounter, 0.50), (Sounds.BarCupWarmer, 0.50), (Sounds.BarBeansHopper, 0.90), (Sounds.BarGroundsPour, 1.10),
            (Sounds.BarFilterFold, 0.90), (Sounds.BarFilterPlace, 0.50), (Sounds.BarFilterToss, 1.00), (Sounds.BarTowelWipe, 0.90), (Sounds.BarEk43Switch, 0.15),
            (Sounds.BarEk43Knock, 0.30), (Sounds.BarReadyBell, 1.60),
            (Sounds.BarSteamPurge, 1.10), (Sounds.BarSteamStretch, 4.00), (Sounds.BarSteamRoll, 4.00), (Sounds.BarSteamSpit, 4.00), (Sounds.BarSteamDeep, 4.00),
            (Sounds.BarSteamOff, 0.70), (Sounds.BarSteamLever, 0.12), (Sounds.BarTowelWand, 0.80), (Sounds.BarPitcherSwirl, 2.00), (Sounds.BarHotWater, 4.00),
            (Sounds.BarMilkBottle, 4.00), (Sounds.BarSpoonStir, 4.00), (Sounds.BarOrderBell, 0.50), (Sounds.BarCaseOpen, 0.70), (Sounds.BarCaseClose, 0.70),
            (Sounds.BarCappaSaucer, 0.50), (Sounds.BarMilkPour, 4.00), (Sounds.BarPitcherTap, 0.40), (Sounds.BarIceGlass, 1.00), (Sounds.BarFridgeOpen, 0.80),
            (Sounds.BarFridgeClose, 0.70), (Sounds.BarPlateCounter, 0.50),
        };

        [Test]
        public void DoorClose_ThumpLandsWhenTheDoorIsShut()
        {
            SoundRecipe recipe = SoundRecipes.Find(Sounds.DoorClose);
            float[] samples = ReadSamples(recipe, 0, out int channels, out int rate, out _);
            int loudest = 0;
            for (int i = 1; i < samples.Length; i++)
                if (Mathf.Abs(samples[i]) > Mathf.Abs(samples[loudest])) loudest = i;
            double at = (double)loudest / channels / rate;
            double shut = SoundRecipes.DoorCloseStart + TrainExteriorSpec.DoorCloseSeconds;
            Assert.That(at, Is.InRange(shut - 0.01, shut + 0.08), $"關門最大聲的那一下在 {at:F3} 秒（門 {shut:F2} 秒關好）");
        }

        [Test]
        public void OneShots_StartWithRoomForThePlaybackFadeIn()
        {
            // 播放時有至少 20 毫秒的淡入（AudioService.MinStartFade）：敲擊類的短音開頭先留一點空白，敲擊的瞬間才不會被削掉
            foreach (string id in Sounds.Steps.Concat(new[] { Sounds.SeatSit, Sounds.SeatStand, Sounds.UiAdvance, Sounds.UiChoice }))
            {
                SoundRecipe recipe = SoundRecipes.Find(id);
                for (int v = 0; v < recipe.Variants; v++)
                {
                    float[] samples = ReadSamples(recipe, v, out int channels, out int rate, out _);
                    int lead = (int)(0.010 * rate) * channels;
                    float before = samples.Take(lead).Max(Mathf.Abs);
                    Assert.Less(before, 0.01f, $"{recipe.FileName(v)}：前 10 毫秒幾乎沒有聲音（{before:F4}）");
                }
            }
        }

        // ---- 產生器 ----

        [TestCaseSource(nameof(Files))]
        public void Generator_IsDeterministic_AndMatchesTheFileOnDisk(string id, int variant)
        {
            SoundRecipe recipe = SoundRecipes.Find(id);
            byte[] first = SoundBuilder.Encode(recipe, variant);
            byte[] second = SoundBuilder.Encode(recipe, variant);
            Assert.IsTrue(first.SequenceEqual(second), $"{recipe.FileName(variant)}：同一個合成函式跑兩次，結果要逐位元組相同");
            if (NotGeneratedYet(recipe, variant))
            {
                Debug.Log($"{recipe.FileName(variant)}：不進版本控制的長循環還沒產生，只檢查重跑相同（Homebound／聲音／重新產生全部 之後會比對檔案）");
                return;
            }
            byte[] onDisk = File.ReadAllBytes(FullPath(SoundBuilder.ClipPath(recipe, variant)));
            Assert.IsTrue(first.SequenceEqual(onDisk), $"{recipe.FileName(variant)}：專案裡的檔和產生器算出來的不一樣（改了合成函式要重新產生：Homebound／聲音／重新產生全部）");
        }

        [Test]
        public void SynthTools_OscillatorsAreInTuneAndBandLimited_FmAddsOvertones()
        {
            const int n = 16384;
            double f0 = Synth.SampleRate * 1141.0 / n; // 約 3071 Hz，剛好落在 FFT 的格子上
            // 正弦、鋸齒、方波：頻率對（數往上穿過 0 的次數）、範圍在 ±1.1 以內
            foreach (Oscillator.Shape shape in new[] { Oscillator.Shape.Sine, Oscillator.Shape.Saw, Oscillator.Shape.Square })
            {
                var osc = new Oscillator(shape, 0.25);
                var x = new double[Synth.SampleRate];
                for (int i = 0; i < x.Length; i++) x[i] = osc.Next(440.0);
                int crossings = 0;
                for (int i = 1; i < x.Length; i++)
                    if (x[i - 1] < 0.0 && x[i] >= 0.0) crossings++;
                Assert.That(crossings, Is.InRange(439, 441), $"{shape}：440 Hz 一秒穿過 0 的次數");
                Assert.LessOrEqual(x.Max(System.Math.Abs), 1.1, $"{shape}：範圍");
            }

            // PolyBLEP 的鋸齒：諧波以外的成分（摺回來的混疊）比沒有修圓的鋸齒小很多
            double AliasDb(System.Func<double, double> next)
            {
                var re = new double[n];
                var im = new double[n];
                for (int i = 0; i < n; i++) re[i] = next(f0) * (0.5 - 0.5 * System.Math.Cos(Synth.TwoPi * i / (n - 1)));
                SoundMetrics.Fft(re, im);
                double harmonic = 0.0, other = 0.0;
                for (int k = 1; k < n / 2; k++)
                {
                    double p = re[k] * re[k] + im[k] * im[k];
                    int nearest = (int)System.Math.Round(k / 1141.0) * 1141;
                    if (nearest > 0 && System.Math.Abs(k - nearest) <= 4) harmonic += p;
                    else other += p;
                }
                return 10.0 * System.Math.Log10(other / harmonic);
            }
            var blep = new Oscillator(Oscillator.Shape.Saw);
            double naivePhase = 0.0;
            double polyBlep = AliasDb(f => blep.Next(f));
            double naive = AliasDb(f =>
            {
                double v = 2.0 * naivePhase - 1.0;
                naivePhase += f / Synth.SampleRate;
                naivePhase -= System.Math.Floor(naivePhase);
                return v;
            });
            Debug.Log($"3 kHz 的鋸齒：混疊（諧波以外的能量）PolyBLEP {polyBlep:F1} dB、沒有修圓 {naive:F1} dB");
            Assert.Less(polyBlep, naive - 6.0, "PolyBLEP 的鋸齒混疊比較少");

            // FM：調變深度 0 時就是正弦；深度大時多了泛音（頻譜重心往上）
            double[] plain = Synth.FmTone(1000.0, 4.0, 0.0, 0.0, 0.05, 0.5, 0.003, 10.0);
            double[] bright = Synth.FmTone(1000.0, 4.0, 2.0, 2.0, 0.05, 0.5, 0.003, 10.0);
            float[] ToFloat(double[] d) => d.Select(v => (float)v).ToArray();
            double plainCentroid = SoundMetrics.Centroid(ToFloat(plain), 1, Synth.SampleRate);
            double brightCentroid = SoundMetrics.Centroid(ToFloat(bright), 1, Synth.SampleRate);
            Assert.AreEqual(1000.0, plainCentroid, 30.0, "調變深度 0：就是 1 kHz 的正弦");
            Assert.Greater(brightCentroid, plainCentroid + 500.0, "調變深度 2：多了 5 kHz、9 kHz 的泛音");
        }

        [Test]
        public void WavFile_HeaderIsPlainPcm16()
        {
            byte[] bytes = WavFile.Encode(new short[] { 0, 1000, -1000, 0 }, 2, 44100);
            Assert.AreEqual(44 + 8, bytes.Length, "44 位元組的檔頭＋資料");
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.AreEqual("WAVE", System.Text.Encoding.ASCII.GetString(bytes, 8, 4));
            Assert.AreEqual(1, System.BitConverter.ToInt16(bytes, 20), "PCM");
            Assert.AreEqual(2, System.BitConverter.ToInt16(bytes, 22), "聲道");
            Assert.AreEqual(44100, System.BitConverter.ToInt32(bytes, 24), "取樣率");
            Assert.AreEqual(16, System.BitConverter.ToInt16(bytes, 34), "16 位元");
            float[] back = WavFile.Decode(bytes, out int channels, out int rate);
            Assert.AreEqual(2, channels);
            Assert.AreEqual(44100, rate);
            Assert.AreEqual(1000f / 32768f, back[1], 1e-6f);
        }

        [Test]
        public void ImportSettings_ShortDecompressOnLoad_LongLoopsCompressedInMemory_3DMono()
        {
            SoundBank bank = Bank();
            foreach (SoundRecipe recipe in SoundRecipes.All)
            {
                SoundEntry entry = bank.Find(recipe.Id);
                for (int v = 0; v < recipe.Variants; v++)
                {
                    if (NotGeneratedYet(recipe, v)) continue;
                    string path = SoundBuilder.ClipPath(recipe, v);
                    var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    AudioImporterSampleSettings s = importer.defaultSampleSettings;
                    AudioClipLoadType expected = SoundBuilder.LoadTypeFor(recipe, clip.length);
                    Assert.AreEqual(expected, s.loadType, $"{path}：載入方式");
                    if (recipe.Loop && clip.length > SoundBuilder.CompressAbove) Assert.AreEqual(AudioClipLoadType.CompressedInMemory, s.loadType, $"{path}：長的循環");
                    if (!recipe.Loop) Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, s.loadType, $"{path}：短的");
                    Assert.AreEqual(entry.spatial, importer.forceToMono, $"{path}：3D 的強制單聲道");
                    if (entry.spatial) Assert.AreEqual(1, clip.channels, $"{path}：3D 是單聲道");
                    Assert.IsTrue(s.preloadAudioData, $"{path}：預先載入（播放的那一刻不用等）");
                    Assert.IsFalse(importer.loadInBackground, $"{path}");
                    var so = new SerializedObject(importer);
                    SerializedProperty normalize = so.FindProperty("m_Normalize");
                    if (normalize != null) Assert.IsFalse(normalize.boolValue, $"{path}：匯入時不要正規化（會把 −6 dBFS 拉到 0 dBFS）");
                }
            }
        }
    }
}
