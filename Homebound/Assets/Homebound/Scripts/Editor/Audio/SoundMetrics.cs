using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 一個聲音檔的數字檢查（我們聽不到，只能量）：長度、最大值、平均音量、直流偏移、削波、頭尾、循環的接縫、頻譜重心。
    /// 輸入是交錯的取樣（-1…1），可以來自 AudioClip.GetData，也可以來自 WAV 檔。
    /// </summary>
    public sealed class SoundMetrics
    {
        // ---- 第 3 節的限制（EditMode 測試用同一組數字）----

        /// <summary>最大值的上限（dBFS）。</summary>
        public const double MaxPeakDb = -3.0;
        /// <summary>直流偏移的上限（平均值的絕對值）：約 −60 dBFS。</summary>
        public const double MaxDc = 0.001;
        /// <summary>單次的聲音：第一個、最後一個取樣的上限（淡入淡出到 0；16 位元的 2 個單位）。</summary>
        public const double MaxEdge = 2.0 / 32768.0;
        /// <summary>循環的接縫：兩邊的差、斜率的差，最多是全檔「相鄰兩個取樣的差」均方根的幾倍（不能是突出的跳動）。</summary>
        public const double SeamFactor = 4.0;

        public int Channels;
        public int SampleRate;
        public int Frames;
        public double Seconds;
        public double PeakDb;
        public double RmsDb;
        /// <summary>每個聲道平均值的絕對值中最大的一個。</summary>
        public double Dc;
        /// <summary>碰到滿格（±1）的取樣數。</summary>
        public int Clipped;
        /// <summary>第一個、最後一個取樣框裡最大的絕對值。</summary>
        public double StartAbs;
        public double EndAbs;
        /// <summary>循環：最後一個取樣到第一個取樣的差（各聲道最大的那個）。</summary>
        public double SeamJump;
        /// <summary>循環：接縫兩邊斜率的差。</summary>
        public double SeamSlope;
        /// <summary>全檔相鄰取樣差的均方根（接縫的比較基準）。</summary>
        public double DiffRms;
        /// <summary>全檔「斜率的差」（二階差分）的均方根。</summary>
        public double SecondDiffRms;
        /// <summary>接縫前後各 50 毫秒的平均音量差（dB）。</summary>
        public double SeamLevelDb;
        /// <summary>頻譜的重心（Hz）：能量加權的平均頻率，大概代表音色的高低。</summary>
        public double CentroidHz;

        public bool SeamOk => SeamJump <= SeamFactor * DiffRms + 1e-6 && SeamSlope <= SeamFactor * SecondDiffRms + 1e-6;

        public static SoundMetrics Measure(float[] samples, int channels, int sampleRate)
        {
            var m = new SoundMetrics { Channels = channels, SampleRate = sampleRate };
            int frames = samples.Length / channels;
            m.Frames = frames;
            m.Seconds = (double)frames / sampleRate;
            double peak = 0.0, sumSq = 0.0;
            var sums = new double[channels];
            for (int i = 0; i < samples.Length; i++)
            {
                double s = samples[i];
                peak = Math.Max(peak, Math.Abs(s));
                sumSq += s * s;
                sums[i % channels] += s;
                if (Math.Abs(s) >= 32767.0 / 32768.0) m.Clipped++;
            }
            m.PeakDb = Synth.GainToDb(peak);
            m.RmsDb = Synth.GainToDb(Math.Sqrt(sumSq / Math.Max(1, samples.Length)));
            for (int c = 0; c < channels; c++) m.Dc = Math.Max(m.Dc, Math.Abs(sums[c] / Math.Max(1, frames)));
            for (int c = 0; c < channels; c++)
            {
                m.StartAbs = Math.Max(m.StartAbs, Math.Abs(samples[c]));
                m.EndAbs = Math.Max(m.EndAbs, Math.Abs(samples[(frames - 1) * channels + c]));
            }

            // 接縫：最後一個 → 第一個；和全檔的相鄰差比較
            double diffSq = 0.0, diff2Sq = 0.0;
            long diffCount = 0, diff2Count = 0;
            for (int c = 0; c < channels; c++)
            {
                for (int f = 1; f < frames; f++)
                {
                    double d = samples[f * channels + c] - samples[(f - 1) * channels + c];
                    diffSq += d * d;
                    diffCount++;
                    if (f >= 2)
                    {
                        double d0 = samples[(f - 1) * channels + c] - samples[(f - 2) * channels + c];
                        diff2Sq += (d - d0) * (d - d0);
                        diff2Count++;
                    }
                }
                if (frames >= 3)
                {
                    double last = samples[(frames - 1) * channels + c];
                    double beforeLast = samples[(frames - 2) * channels + c];
                    double first = samples[c];
                    double second = samples[channels + c];
                    double jump = first - last;
                    m.SeamJump = Math.Max(m.SeamJump, Math.Abs(jump));
                    double slopeEnd = last - beforeLast;
                    double slopeStart = second - first;
                    // 跨過接縫的兩個二階差分（和全檔的二階差分同一種量）
                    m.SeamSlope = Math.Max(m.SeamSlope, Math.Max(Math.Abs(jump - slopeEnd), Math.Abs(slopeStart - jump)));
                }
            }
            m.DiffRms = Math.Sqrt(diffSq / Math.Max(1, diffCount));
            m.SecondDiffRms = Math.Sqrt(diff2Sq / Math.Max(1, diff2Count));
            int window = Math.Min(frames / 2, sampleRate / 20);
            m.SeamLevelDb = Synth.GainToDb(WindowRms(samples, channels, frames - window, window)) - Synth.GainToDb(WindowRms(samples, channels, 0, window));
            m.CentroidHz = Centroid(samples, channels, sampleRate);
            return m;
        }

        static double WindowRms(float[] samples, int channels, int startFrame, int frames)
        {
            double sum = 0.0;
            int count = 0;
            for (int f = Math.Max(0, startFrame); f < startFrame + frames; f++)
            {
                for (int c = 0; c < channels; c++)
                {
                    double s = samples[f * channels + c];
                    sum += s * s;
                    count++;
                }
            }
            return count > 0 ? Math.Sqrt(sum / count) : 0.0;
        }

        /// <summary>頻譜重心：2048 點、Hann 窗、跳 1024 點，把每一框的功率譜加起來再算加權平均頻率（聲道先混成單聲道）。</summary>
        public static double Centroid(float[] samples, int channels, int sampleRate)
        {
            const int size = 2048;
            int frames = samples.Length / channels;
            var power = new double[size / 2];
            var re = new double[size];
            var im = new double[size];
            for (int start = 0; start + size <= Math.Max(frames, size); start += size / 2)
            {
                for (int i = 0; i < size; i++)
                {
                    int f = start + i;
                    double s = 0.0;
                    if (f < frames)
                        for (int c = 0; c < channels; c++) s += samples[f * channels + c];
                    double w = 0.5 - 0.5 * Math.Cos(Synth.TwoPi * i / (size - 1));
                    re[i] = s / channels * w;
                    im[i] = 0.0;
                }
                Fft(re, im);
                for (int k = 0; k < size / 2; k++) power[k] += re[k] * re[k] + im[k] * im[k];
                if (start + size >= frames) break;
            }
            double num = 0.0, den = 0.0;
            for (int k = 1; k < size / 2; k++)
            {
                double f = (double)k * sampleRate / size;
                num += f * power[k];
                den += power[k];
            }
            return den > 0.0 ? num / den : 0.0;
        }

        /// <summary>就地的基 2 FFT（長度必須是 2 的次方）。</summary>
        public static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    (re[i], re[j]) = (re[j], re[i]);
                    (im[i], im[j]) = (im[j], im[i]);
                }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double angle = -Synth.TwoPi / len;
                double wr = Math.Cos(angle), wi = Math.Sin(angle);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1.0, ci = 0.0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = i + k + len / 2;
                        double tr = re[b] * cr - im[b] * ci;
                        double ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr;
                        im[b] = im[a] - ti;
                        re[a] += tr;
                        im[a] += ti;
                        double ncr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = ncr;
                    }
                }
            }
        }

        /// <summary>第 3 節的限制，回傳不合格的地方（空的代表合格）。</summary>
        public List<string> Problems(bool loop)
        {
            var problems = new List<string>();
            if (PeakDb > MaxPeakDb) problems.Add($"最大值 {PeakDb:F2} dBFS 超過 {MaxPeakDb} dBFS");
            if (Clipped > 0) problems.Add($"有 {Clipped} 個取樣削波");
            if (Dc > MaxDc) problems.Add($"直流偏移 {Dc:E2} 超過 {MaxDc:E0}");
            if (!loop)
            {
                if (StartAbs > MaxEdge) problems.Add($"開頭沒有淡入（第一個取樣 {StartAbs:E2}）");
                if (EndAbs > MaxEdge) problems.Add($"結尾沒有淡出（最後一個取樣 {EndAbs:E2}）");
            }
            else if (!SeamOk)
            {
                problems.Add($"循環的接縫有落差：差 {SeamJump:E2}（基準 {SeamFactor}×{DiffRms:E2}）、斜率差 {SeamSlope:E2}（基準 {SeamFactor}×{SecondDiffRms:E2}）");
            }
            return problems;
        }
    }
}
