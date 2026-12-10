using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Editor.Audio;
using Homebound.Runtime.Audio;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 音效「低清、失真」的修正（2026-12-09，使用者聽過第一批之後的意見）和重做的腳步。量法和修之前的數字見 tools-music/results/sfx-fidelity.md：
    /// <list type="bullet">
    /// <item>16 位元有 TPDF 抖動（安靜的尾巴不再是跟著訊號走的顆粒）、數位靜音照樣是 0、同樣的取樣同樣的結果。</item>
    /// <item>殘響夠密（不再一粒一粒、顫動）。</item>
    /// <item>敲擊的緩衝區結尾淡出（不會把還在響的聲音切斷成一個「喀」）。</item>
    /// <item>雜訊類的聲音有足夠的高頻細節（不再像隔著一層）。</item>
    /// <item>腳步 8 個變化、左右腳、腳跟到前腳掌 55–85 毫秒、每個變化「聽得到的那一段」一樣大。</item>
    /// </list>
    /// </summary>
    public class AudioFidelityTests
    {
        static float[] Wav(string file, out int channels)
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), SoundBuilder.GeneratedFolder, file + ".wav");
            return WavFile.Decode(File.ReadAllBytes(path), out channels, out _);
        }

        static double[] Mono(float[] data, int channels)
        {
            var m = new double[data.Length / channels];
            for (int i = 0; i < m.Length; i++)
            {
                double s = 0;
                for (int c = 0; c < channels; c++) s += data[i * channels + c];
                m[i] = s / channels;
            }
            return m;
        }

        /// <summary>5 kHz 以上的能量佔多少（%）。4096 點、Hann 窗。</summary>
        static double HighShare(double[] x, double above)
        {
            const int n = 4096;
            var re = new double[n];
            var im = new double[n];
            double hi = 0, all = 0;
            for (int start = 0; start + n <= x.Length; start += n / 2)
            {
                for (int i = 0; i < n; i++)
                {
                    re[i] = x[start + i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (n - 1)));
                    im[i] = 0;
                }
                SoundMetrics.Fft(re, im);
                for (int k = 1; k < n / 2; k++)
                {
                    double p = re[k] * re[k] + im[k] * im[k];
                    all += p;
                    if (k * (double)Synth.SampleRate / n >= above) hi += p;
                }
            }
            return 100 * hi / Math.Max(1e-30, all);
        }

        [Test]
        public void Pcm16_HasDeterministicDither_KeepsDigitalSilence_AndStaysWithinOneAndAHalfLsb()
        {
            var x = new double[20000];
            for (int i = 1000; i < 19000; i++) x[i] = 0.3 * Math.Sin(i * 0.05) * Math.Exp(-(i - 1000) / 3000.0);
            short[] a = Synth.ToPcm16(x), b = Synth.ToPcm16(x);
            CollectionAssert.AreEqual(a, b, "同樣的取樣同樣的結果（固定種子）");
            for (int i = 0; i < 1000; i++) Assert.AreEqual(0, a[i], "數位靜音照樣是 0（頭尾的淡入淡出照樣到 0）");
            double maxErr = 0;
            for (int i = 0; i < x.Length; i++) maxErr = Math.Max(maxErr, Math.Abs(a[i] - x[i] * 32767.0));
            Assert.LessOrEqual(maxErr, 1.5 + 1e-9, "抖動 ±1 LSB＋四捨五入");
            // 很小聲的地方（尾巴）：量化之後不是一直四捨五入成同一個值（有抖動）
            int distinct = a.Skip(17000).Take(1000).Distinct().Count();
            Assert.GreaterOrEqual(distinct, 3, "很小聲的尾巴有抖動");
        }

        [Test]
        public void Reverb_IsDense_WithoutPeriodicFlutter()
        {
            var impulse = new double[100];
            impulse[0] = 1.0;
            double[] wet = Synth.Reverb(impulse, 0.6, 1.0, 0.35, 1.5);
            wet[0] -= 1.0;
            // Abel & Huang 的正規化回聲密度（20 毫秒的窗）：50–150 毫秒的平均
            int win = Synth.Frames(0.02);
            var ned = new List<double>();
            for (int start = Synth.Frames(0.05); start + win <= Synth.Frames(0.15); start += win / 2)
            {
                double sumW = 0, sum2 = 0;
                for (int i = 0; i < win; i++)
                {
                    double w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (win - 1));
                    sumW += w;
                    sum2 += w * wet[start + i] * wet[start + i];
                }
                double sd = Math.Sqrt(sum2 / sumW);
                double outside = 0;
                for (int i = 0; i < win; i++)
                {
                    double w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (win - 1));
                    if (Math.Abs(wet[start + i]) > sd) outside += w;
                }
                ned.Add(outside / sumW / 0.3173);
            }
            Assert.GreaterOrEqual(ned.Average(), 0.7, $"回聲密度 {ned.Average():F2}（舊的 4 條梳狀＋2 個全通只有 0.35）");
            // 週期性的回聲：自相關在 4–100 毫秒之間沒有明顯的峰
            double e0 = wet.Sum(v => v * v);
            double worst = 0;
            for (int lag = Synth.Frames(0.004); lag < Synth.Frames(0.1); lag += 3)
            {
                double s = 0;
                for (int i = 0; i + lag < wet.Length; i++) s += wet[i] * wet[i + lag];
                worst = Math.Max(worst, s / e0);
            }
            Assert.Less(worst, 0.16, $"自相關最大 {worst:F2}（舊的 0.2，7.4 毫秒的顫動）");
        }

        [Test]
        public void Impact_FadesOut_InsteadOfCuttingARingingDecay()
        {
            var rng = new SynthRandom(7);
            double[] hit = Synth.Impact(rng, 0.10, 0.002, new[] { (80.0, 1.0, 0.09) }, Array.Empty<(double, double, double, double)>());
            Assert.AreEqual(0.0, hit[hit.Length - 1], 1e-12, "最後一個取樣是 0");
            double before = 0;
            for (int i = hit.Length - Synth.Frames(0.02); i < hit.Length - Synth.Frames(0.008); i++) before = Math.Max(before, Math.Abs(hit[i]));
            Assert.Greater(before, 0.05, "（這個例子在結尾還在響：沒有淡出的話會是一個「喀」）");
        }

        /// <summary>腳跟、前腳掌照遊戲裡的間隔接起來（FootstepAudio.HeelToToe：1.6 m/s 約 80 毫秒），看起來像一步。</summary>
        static double[] HeelPlusToe(SoundRecipe recipe, int heel, int toe, double gap)
        {
            double[] h = recipe.Render(heel).Samples, t = recipe.Render(toe).Samples;
            var x = new double[Math.Max(h.Length, Synth.Frames(gap) + t.Length)];
            for (int i = 0; i < h.Length; i++) x[i] += h[i];
            int o = Synth.Frames(gap);
            for (int i = 0; i < t.Length; i++) x[o + i] += t[i];
            return x;
        }

        /// <summary>
        /// 腳跟（第一個起音，2 毫秒一格）和前腳掌（腳跟之後 36 毫秒起，4 毫秒一格的包絡裡第一個比前 12 毫秒的最低點大 1.5 倍的地方）相隔幾秒；找不到回傳 -1。
        /// 前腳掌用 4 毫秒一格：木板的兩個共振（約 110、220 Hz）疊起來，2 毫秒一格的包絡會有 100 Hz 的起伏，會被誤認成第二下。
        /// </summary>
        static double HeelToToeOnsets(double[] x, out double heelAt)
        {
            List<double> Envelope(double seconds)
            {
                int w = Synth.Frames(seconds);
                var e = new List<double>();
                for (int i = 0; i + w <= x.Length; i += w) e.Add(Math.Sqrt(x.Skip(i).Take(w).Sum(s => s * s) / w));
                return e;
            }
            List<double> fine = Envelope(0.002), coarse = Envelope(0.004);
            double max = fine.Max();
            int heel = Enumerable.Range(0, fine.Count).First(i => fine[i] > 0.1 * max);
            heelAt = heel * 0.002;
            int from = (int)Math.Ceiling((heelAt + 0.036) / 0.004);
            double cmax = coarse.Max();
            for (int i = Math.Max(3, from); i < coarse.Count - 1; i++)
            {
                double low = Math.Min(coarse[i - 1], Math.Min(coarse[i - 2], coarse[i - 3]));
                if (coarse[i] > 1.5 * low && coarse[i] > 0.04 * cmax) return i * 0.004 - heelAt;
            }
            return -1;
        }

        [Test]
        public void Steps_TenSurfaces_SixteenFilesEach_HeelThenToe_LeftAndRight_AndEquallyAudible()
        {
            // 2026-12-10 聲音第三輪：七種地面，每一種 16 個檔（變化編號 % 4：0 左腳跟、1 右腳跟、2 前腳掌、3 收腳），乾的（空間感交給地點的殘響）；
            // 第四輪加了木棧道、沙、土和落葉
            CollectionAssert.AreEquivalent(Sounds.Steps, StepRecipes.SurfaceIds(), "十種地面");
            // 5 kHz 以上至少要有的細節（%）：硬的地面有鞋跟的「叩」、碎石和落葉有「沙沙」「啪啦」；地毯、地墊、電梯本來就悶；沙是悶的顆粒
            var minHigh = new Dictionary<string, double>
            {
                { Sounds.StepHard, 0.4 }, { Sounds.StepWood, 0.3 }, { Sounds.StepAsphalt, 0.4 }, { Sounds.StepGravel, 2.0 },
                { Sounds.StepTrain, 0.01 }, { Sounds.StepCarpet, 0.01 }, { Sounds.StepElevator, 0.01 },
                { Sounds.StepBoardwalk, 0.2 }, { Sounds.StepSand, 0.3 }, { Sounds.StepLeaves, 2.0 },
            };
            foreach (string id in Sounds.Steps)
            {
                SoundRecipe recipe = SoundRecipes.Find(id);
                Assert.AreEqual(16, recipe.Variants, $"{id}：16 個檔（左右腳跟、前腳掌、收腳各 4 個）");
                var energy = new Dictionary<int, List<double>>();
                for (int v = 0; v < recipe.Variants; v++)
                {
                    double[] x = recipe.Render(v).Samples;
                    Assert.Less(x.Take(Synth.Frames(0.010)).Max(Math.Abs), 0.005, $"{id} 第 {v + 1} 個：開頭留了空白（播放的淡入）");
                    Assert.AreEqual(0.0, x[x.Length - 1], 1e-12, $"{id} 第 {v + 1} 個：結尾淡到 0");
                    Assert.LessOrEqual(Synth.GainToDb(Synth.Peak(x)), -3.0, $"{id} 第 {v + 1} 個：最大值在 -3 dBFS 以下");
                    int kind = v % StepRecipes.Kinds;
                    if (!energy.ContainsKey(kind)) energy[kind] = new List<double>();
                    energy[kind].Add(AudioAnalysis.AEnergyDb(x));
                }
                // 同一種檔「聽得到的大小」差不多（只有力度的變化）：A 加權的能量差 ≤ 2.5 dB
                foreach (KeyValuePair<int, List<double>> e in energy)
                    Assert.LessOrEqual(e.Value.Max() - e.Value.Min(), 2.5, $"{id}：第 {e.Key} 種的大小 {string.Join("、", e.Value.Select(d => d.ToString("F1")))}");
                // 左右腳跟一樣大（不會一輕一重）
                Assert.AreEqual(energy[0].Average(), energy[1].Average(), 1.5, $"{id}：左右腳跟的大小");
                // 腳跟＋前腳掌照 1.6 m/s 的間隔接起來：兩個起音，間隔在 50–130 毫秒（設計是 80 毫秒，包絡 2 毫秒一格）
                double gap = FootstepAudio.HeelToToe(FootstepAudio.WalkSpeed);
                double[] step = HeelPlusToe(recipe, 0, 2, gap);
                double interval = HeelToToeOnsets(step, out double heelAt);
                Assert.That(heelAt, Is.InRange(0.016, 0.028), $"{id}：腳跟在 20 毫秒附近");
                // 顆粒的地面（碎石、沙、落葉）、地毯：「沙沙」連成一片、沒有清楚的第二下起音，這個量法量不準（照設計排的間隔一樣）
                if (id != Sounds.StepGravel && id != Sounds.StepCarpet && id != Sounds.StepSand && id != Sounds.StepLeaves)
                    Assert.That(interval, Is.InRange(0.05, 0.13), $"{id}：腳跟到前腳掌（{interval * 1000:F0} 毫秒）");
                Assert.GreaterOrEqual(HighShare(step, 5000), minHigh[id], $"{id}：5 kHz 以上的能量（%）");
            }
            // 地面之間的大小差是刻意的：地毯最小、磁磚最大（A 加權的能量，腳跟）
            double hard = AudioAnalysis.AEnergyDb(SoundRecipes.Find(Sounds.StepHard).Render(0).Samples);
            double carpet = AudioAnalysis.AEnergyDb(SoundRecipes.Find(Sounds.StepCarpet).Render(0).Samples);
            double train = AudioAnalysis.AEnergyDb(SoundRecipes.Find(Sounds.StepTrain).Render(0).Samples);
            Assert.Greater(hard - carpet, 8.0, "地毯比磁磚小很多");
            Assert.Greater(hard - train, 3.0, "電車的地墊比磁磚悶、小");
            // 第四輪：沙比磁磚小（沒有腳跟敲地的那一下）；木棧道比室內的木地板低、長（底下是空的）
            double sand = AudioAnalysis.AEnergyDb(SoundRecipes.Find(Sounds.StepSand).Render(0).Samples);
            Assert.Greater(hard - sand, 4.0, "沙比磁磚悶、小");
            double[] board = SoundRecipes.Find(Sounds.StepBoardwalk).Render(0).Samples, wood = SoundRecipes.Find(Sounds.StepWood).Render(0).Samples;
            Assert.Greater(AudioAnalysis.ShareBelow(board, 300.0), AudioAnalysis.ShareBelow(wood, 300.0), "木棧道的「咚」比室內的木地板低（300 Hz 以下的能量多）");
            Assert.Greater(TailEnergy(board, 0.05), TailEnergy(wood, 0.05), "木棧道的腳跟散得比室內的木地板慢（腳跟之後 50 毫秒以後的能量比例高）");
        }

        /// <summary>最大值之後 after 秒以後的能量佔全部的比例（散得慢 → 大）。</summary>
        static double TailEnergy(double[] x, double after)
        {
            int peak = 0;
            for (int i = 1; i < x.Length; i++) if (Math.Abs(x[i]) > Math.Abs(x[peak])) peak = i;
            double all = 0, tail = 0;
            for (int i = 0; i < x.Length; i++)
            {
                all += x[i] * x[i];
                if (i > peak + Synth.Frames(after)) tail += x[i] * x[i];
            }
            return tail / Math.Max(1e-30, all);
        }

        // ---- 交談聲、電影院的配樂（不進版本控制的長循環：直接在記憶體裡合成來量，不依賴檔案存在）----

        static readonly Dictionary<string, SynthClip> Rendered = new Dictionary<string, SynthClip>();

        static SynthClip Render(string id)
        {
            if (!Rendered.TryGetValue(id, out SynthClip clip))
            {
                clip = SoundRecipes.Find(id).Render(0);
                Rendered[id] = clip;
            }
            return clip;
        }

        [Test]
        public void Chatter_IsDistantSpeech_SyllableRhythmPeakIn3To6Hz_SpeechLikeSpectrum_Wide_AndSeamless()
        {
            foreach (string id in new[] { Sounds.AmbCafeChatter, Sounds.AmbRestaurantChatter, Sounds.AmbCafeCrowd, Sounds.AmbRestaurantCrowd })
            {
                SynthClip clip = Render(id);
                Assert.GreaterOrEqual(clip.Seconds, 40.0, $"{id}：至少 40 秒");
                double[] mono = AudioAnalysis.Mono(clip.Samples, 2);
                var mod = AudioAnalysis.ModulationSpectrum(mono);
                (double hz, double db) syllable = AudioAnalysis.ModulationPeak(mod, 1.5, 16.0);
                double rhythm = AudioAnalysis.ModulationMean(mod, 3.0, 6.0), fast = AudioAnalysis.ModulationMean(mod, 12.0, 24.0);
                bool near = id == Sounds.AmbCafeChatter || id == Sounds.AmbRestaurantChatter;
                // 說話的節奏：近的兩桌在 1.5–16 Hz 裡的峰落在 3–6 Hz（音節）；遠的（人多、殘響多）比較平，至少比 12–24 Hz 高
                if (near) Assert.That(syllable.hz, Is.InRange(3.0, 6.0), $"{id}：調變頻譜的峰在 {syllable.hz:F2} Hz");
                Assert.Greater(rhythm, fast + 3.0, $"{id}：3–6 Hz（{rhythm:F1} dB）比 12–24 Hz（{fast:F1} dB）明顯");
                // 長時間平均頻譜：和語音（LTASS）一樣低頻多、高頻少；4 kHz 以上比 LTASS 少（隔著一段距離），但不是悶到沒有
                double[] bands = AudioAnalysis.ThirdOctaveDb(mono);
                int b500 = Array.IndexOf(AudioAnalysis.ThirdOctaveCenters, 500.0), b2k = Array.IndexOf(AudioAnalysis.ThirdOctaveCenters, 2000.0),
                    b4k = Array.IndexOf(AudioAnalysis.ThirdOctaveCenters, 4000.0);
                double rel2k = bands[b2k] - bands[b500], ltass2k = AudioAnalysis.LtassBandDb(b2k) - AudioAnalysis.LtassBandDb(b500);
                double rel4k = bands[b4k] - bands[b500], ltass4k = AudioAnalysis.LtassBandDb(b4k) - AudioAnalysis.LtassBandDb(b500);
                Assert.That(rel2k - ltass2k, Is.InRange(-8.0, 8.0), $"{id}：2 kHz（相對 500 Hz）{rel2k:F1} dB，LTASS {ltass2k:F1} dB");
                Assert.That(rel4k - ltass4k, Is.InRange(-20.0, 0.0), $"{id}：4 kHz（相對 500 Hz）{rel4k:F1} dB，LTASS {ltass4k:F1} dB：比較悶（遠）");
                // 立體聲：有寬度、不是相位相反
                double corr = AudioAnalysis.Correlation(AudioAnalysis.Channel(clip.Samples, 2, 0), AudioAnalysis.Channel(clip.Samples, 2, 1));
                Assert.That(corr, Is.InRange(0.05, 0.85), $"{id}：左右相關 {corr:F2}");
                // 循環的接縫：在全檔的「相鄰 0.25 秒的音量差」裡不特別
                Assert.Less(AudioAnalysis.SeamLevelPercentile(mono), 0.98, $"{id}：接縫前後的音量差");
            }
        }

        [Test]
        public void CinemaScore_ThreeMoods_MuffledLowFrequency_MostEnergyBelow400Hz_LeftRightDiffer()
        {
            foreach (string mood in new[] { "calm", "bright", "tense" })
            {
                SynthClip left = Render($"amb_cinema_{mood}_l"), right = Render($"amb_cinema_{mood}_r");
                Assert.AreEqual(1, left.Channels, "單聲道（3D 的音源）");
                Assert.That(left.Seconds, Is.InRange(40.0, 90.0));
                var sum = new double[left.Samples.Length];
                for (int i = 0; i < sum.Length; i++) sum[i] = 0.5 * (left.Samples[i] + right.Samples[i]);
                double below = AudioAnalysis.ShareBelow(sum, 400.0);
                Assert.GreaterOrEqual(below, 0.8, $"{mood}：400 Hz 以下 {below * 100:F1}%（說明書：大部分的能量在 400 Hz 以下）");
                Assert.Less(AudioAnalysis.ShareAbove(sum, 4000.0), 0.005, $"{mood}：4 kHz 以上只剩一點點");
                double corr = AudioAnalysis.Correlation(left.Samples, right.Samples);
                Assert.Less(corr, 0.98, $"{mood}：左右不是同一個聲音（{corr:F2}）");
                Assert.Greater(corr, 0.0, $"{mood}：左右不是相位相反（{corr:F2}）");
            }
        }

        [Test]
        public void NoisySounds_KeepTheirHighFrequencyDetail()
        {
            // 修之前（2026-12-09）5 kHz 以上的能量：brake 0.09%、roll 0.29%、door_open 0.19%、door_close 0.05%、platform 0.12%、idle 0.22%、run 0.06%
            var minimum = new Dictionary<string, double>
            {
                { "train_brake", 1.0 }, { "train_roll", 0.5 }, { "door_open", 0.4 }, { "door_close", 0.12 },
                { "amb_platform", 0.2 }, { "amb_train_idle", 0.4 }, { "amb_train_run", 0.12 },
            };
            foreach (KeyValuePair<string, double> e in minimum)
            {
                float[] data = Wav(e.Key, out int ch);
                double share = HighShare(Mono(data, ch), 5000);
                Assert.GreaterOrEqual(share, e.Value, $"{e.Key}：5 kHz 以上 {share:F2}%（不能再回到悶的樣子）");
            }
        }
    }
}
