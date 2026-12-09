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

        [Test]
        public void Steps_AreEightVariants_LeftAndRight_HeelThenToe_AndEquallyAudible()
        {
            SoundRecipe recipe = SoundRecipes.Find(Sounds.StepHard);
            Assert.AreEqual(8, recipe.Variants, "至少 6 個變化（左右腳各 4 個）");
            var clickRms = new List<double>();
            for (int v = 0; v < recipe.Variants; v++)
            {
                SynthClip clip = recipe.Render(v);
                double[] x = clip.Samples;
                // 前 20 毫秒是給播放淡入的空白
                Assert.Less(x.Take(Synth.Frames(0.010)).Max(Math.Abs), 0.005, $"第 {v + 1} 個：開頭留了空白");
                // 包絡（2 毫秒）找兩個起音：腳跟（約 20 毫秒）和前腳掌（再 55–85 毫秒）
                int w = Synth.Frames(0.002);
                var env = new List<double>();
                for (int i = 0; i + w <= x.Length; i += w) env.Add(Math.Sqrt(x.Skip(i).Take(w).Sum(s => s * s) / w));
                int heel = Enumerable.Range(0, env.Count).First(i => env[i] > 0.1 * env.Max());
                Assert.That(heel * 0.002, Is.InRange(0.016, 0.026), $"第 {v + 1} 個：腳跟在 20 毫秒附近");
                int toe = -1;
                for (int i = heel + 20; i < env.Count - 1; i++)
                    if (env[i] > 1.6 * env[i - 3] && env[i] > 0.04 * env.Max()) { toe = i; break; }
                Assert.GreaterOrEqual(toe, 0, $"第 {v + 1} 個：有前腳掌的第二下");
                // 設計是 55–85 毫秒；摩擦的「沙」比前腳掌早 4 毫秒開始、包絡是 2 毫秒一格，量到的會早一點
                Assert.That((toe - heel) * 0.002, Is.InRange(0.040, 0.095), $"第 {v + 1} 個：腳跟到前腳掌（{(toe - heel) * 2} 毫秒）");
                // 高頻的細節（鞋跟的「叩」、摩擦的「沙」），結尾淡到 0（不會被切斷）
                Assert.GreaterOrEqual(HighShare(x, 5000), 0.4, $"第 {v + 1} 個：5 kHz 以上的能量");
                Assert.AreEqual(0.0, x[x.Length - 1], 1e-12);
                var probe = (double[])x.Clone();
                Biquad h1 = Biquad.HighPass(700, 0.7), h2 = Biquad.HighPass(700, 0.7);
                for (int i = 0; i < probe.Length; i++) probe[i] = h2.Process(h1.Process(probe[i]));
                clickRms.Add(Synth.GainToDb(Synth.Rms(probe)));
                Assert.LessOrEqual(Synth.GainToDb(Synth.Peak(x)), -3.0, "最大值在 -3 dBFS 以下");
            }
            Assert.LessOrEqual(clickRms.Max() - clickRms.Min(), 2.5, $"每個變化聽得到的那一段差不多大（只有力度的變化）：{string.Join("、", clickRms.Select(d => d.ToString("F1")))}");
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
