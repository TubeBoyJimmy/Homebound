using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 聲音的量測（我們聽不到，只能量；聲音第三輪，2026-12-10）：A 加權、三分之一倍頻程的頻譜、調變頻譜（說話的節奏）、左右聲道的相關、
    /// 某個頻率以下的能量比例、殘響時間（Schroeder 的反向積分）。純 C#（不用 UnityEngine）：EditMode 測試和專案外面的試算程式用同一份。
    /// </summary>
    public static class AudioAnalysis
    {
        // ===================================================================================
        // A 加權（IEC 61672 的類比濾波器，用雙線性轉換做成數位的一階節：兩個 20.6 Hz、一個 107.7 Hz、一個 737.9 Hz 的高通，兩個 12.2 kHz 的低通）
        // ===================================================================================

        sealed class FirstOrder
        {
            readonly double _b0, _b1, _a1;
            double _x1, _y1;

            FirstOrder(double b0, double b1, double a1)
            {
                _b0 = b0;
                _b1 = b1;
                _a1 = a1;
            }

            public static FirstOrder HighPass(double fc, int rate)
            {
                double k = Math.Tan(Math.PI * fc / rate);
                return new FirstOrder(1.0 / (1.0 + k), -1.0 / (1.0 + k), (k - 1.0) / (k + 1.0));
            }

            public static FirstOrder LowPass(double fc, int rate)
            {
                double k = Math.Tan(Math.PI * fc / rate);
                return new FirstOrder(k / (1.0 + k), k / (1.0 + k), (k - 1.0) / (k + 1.0));
            }

            public double Process(double x)
            {
                double y = _b0 * x + _b1 * _x1 - _a1 * _y1;
                _x1 = x;
                _y1 = y;
                return y;
            }

            /// <summary>頻率響應的大小（f 赫茲）。</summary>
            public double Magnitude(double f, int rate)
            {
                double w = 2.0 * Math.PI * f / rate;
                // H(z) = (b0 + b1 z^-1) / (1 + a1 z^-1)
                double nr = _b0 + _b1 * Math.Cos(w), ni = -_b1 * Math.Sin(w);
                double dr = 1.0 + _a1 * Math.Cos(w), di = -_a1 * Math.Sin(w);
                return Math.Sqrt((nr * nr + ni * ni) / (dr * dr + di * di));
            }
        }

        static FirstOrder[] AStages(int rate) => new[]
        {
            FirstOrder.HighPass(20.598997, rate), FirstOrder.HighPass(20.598997, rate),
            FirstOrder.HighPass(107.65265, rate), FirstOrder.HighPass(737.86223, rate),
            FirstOrder.LowPass(12194.217, rate), FirstOrder.LowPass(12194.217, rate),
        };

        /// <summary>A 加權過的訊號（單聲道；1 kHz 的增益是 0 dB）。</summary>
        public static double[] AWeight(double[] x, int rate = Synth.SampleRate)
        {
            FirstOrder[] stages = AStages(rate);
            double norm = 1.0;
            foreach (FirstOrder s in stages) norm *= s.Magnitude(1000.0, rate);
            var y = new double[x.Length];
            for (int i = 0; i < x.Length; i++)
            {
                double v = x[i];
                foreach (FirstOrder s in stages) v = s.Process(v);
                y[i] = v / norm;
            }
            return y;
        }

        /// <summary>A 加權的能量（dB，平方和；不除以長度：一個短音「總共多大聲」，長度不同的音可以直接比）。</summary>
        public static double AEnergyDb(double[] x, int rate = Synth.SampleRate)
        {
            double[] a = AWeight(x, rate);
            double sum = 0.0;
            foreach (double v in a) sum += v * v;
            return 10.0 * Math.Log10(Math.Max(1e-30, sum));
        }

        /// <summary>A 加權的平均音量（dB，均方根）。</summary>
        public static double ARmsDb(double[] x, int rate = Synth.SampleRate)
        {
            double[] a = AWeight(x, rate);
            double sum = 0.0;
            foreach (double v in a) sum += v * v;
            return 10.0 * Math.Log10(Math.Max(1e-30, sum / Math.Max(1, a.Length)));
        }

        // ===================================================================================
        // 頻譜
        // ===================================================================================

        /// <summary>交錯的立體聲（或單聲道）混成單聲道。</summary>
        public static double[] Mono(double[] interleaved, int channels)
        {
            if (channels == 1) return (double[])interleaved.Clone();
            var m = new double[interleaved.Length / channels];
            for (int i = 0; i < m.Length; i++)
            {
                double s = 0.0;
                for (int c = 0; c < channels; c++) s += interleaved[i * channels + c];
                m[i] = s / channels;
            }
            return m;
        }

        public static double[] Channel(double[] interleaved, int channels, int channel)
        {
            var m = new double[interleaved.Length / channels];
            for (int i = 0; i < m.Length; i++) m[i] = interleaved[i * channels + channel];
            return m;
        }

        /// <summary>長時間平均的功率譜（Hann 窗、一半重疊；回傳每一格的功率，格寬 rate/size）。</summary>
        public static double[] PowerSpectrum(double[] x, int size = 8192)
        {
            var power = new double[size / 2];
            var re = new double[size];
            var im = new double[size];
            int frames = 0;
            for (int start = 0; start + size <= Math.Max(x.Length, size); start += size / 2)
            {
                for (int i = 0; i < size; i++)
                {
                    int j = start + i;
                    double w = 0.5 - 0.5 * Math.Cos(Synth.TwoPi * i / (size - 1));
                    re[i] = j < x.Length ? x[j] * w : 0.0;
                    im[i] = 0.0;
                }
                SoundMetrics.Fft(re, im);
                for (int k = 0; k < size / 2; k++) power[k] += re[k] * re[k] + im[k] * im[k];
                frames++;
                if (start + size >= x.Length) break;
            }
            for (int k = 0; k < power.Length; k++) power[k] /= Math.Max(1, frames);
            return power;
        }

        /// <summary>某個頻率以下的能量佔全部（20 Hz 以上）的比例（0–1）。</summary>
        public static double ShareBelow(double[] x, double hz, int rate = Synth.SampleRate)
        {
            const int size = 8192;
            double[] p = PowerSpectrum(x, size);
            double below = 0.0, all = 0.0;
            for (int k = 1; k < p.Length; k++)
            {
                double f = (double)k * rate / size;
                if (f < 20.0) continue;
                all += p[k];
                if (f < hz) below += p[k];
            }
            return all > 0.0 ? below / all : 0.0;
        }

        /// <summary>某個頻率以上的能量佔全部的比例（0–1）。</summary>
        public static double ShareAbove(double[] x, double hz, int rate = Synth.SampleRate) => 1.0 - ShareBelow(x, hz, rate);

        /// <summary>三分之一倍頻程的中心頻率（ISO 266 的標稱值，63 Hz–16 kHz）。</summary>
        public static readonly double[] ThirdOctaveCenters =
        {
            63, 80, 100, 125, 160, 200, 250, 315, 400, 500, 630, 800, 1000, 1250, 1600, 2000, 2500, 3150, 4000, 5000, 6300, 8000, 10000, 12500, 16000,
        };

        /// <summary>三分之一倍頻程的頻帶能量（dB，任意的零點；用 FFT 的格子加起來）。</summary>
        public static double[] ThirdOctaveDb(double[] x, int rate = Synth.SampleRate)
        {
            const int size = 16384;
            double[] p = PowerSpectrum(x, size);
            var bands = new double[ThirdOctaveCenters.Length];
            for (int b = 0; b < bands.Length; b++)
            {
                double fc = ThirdOctaveCenters[b];
                double lo = fc / Math.Pow(2.0, 1.0 / 6.0), hi = fc * Math.Pow(2.0, 1.0 / 6.0);
                double sum = 0.0;
                for (int k = 1; k < p.Length; k++)
                {
                    double f = (double)k * rate / size;
                    if (f >= lo && f < hi) sum += p[k];
                }
                bands[b] = 10.0 * Math.Log10(Math.Max(1e-30, sum));
            }
            return bands;
        }

        /// <summary>
        /// 國際的長時間平均語音頻譜（LTASS，Byrne et al. 1994，男聲，正常的音量）的頻譜位準（dB，每赫茲），中心頻率同 <see cref="ThirdOctaveCenters"/>
        /// 從 100 Hz 起（63、80 Hz 沒有資料，填 NaN）。數字轉載自 PMC2688776 的表 1（JASA 原文的表沒有直接讀到）。換成三分之一倍頻程的頻帶位準要加 10·log10(0.23·fc)。
        /// </summary>
        public static readonly double[] LtassMaleSpectrumLevel =
        {
            double.NaN, double.NaN, 37.7, 38.1, 36.1, 36.5, 37.1, 36.4, 37.7, 37.0, 34.0, 28.0, 24.5, 24.1, 21.6, 17.0, 16.3, 13.3, 11.3, 8.8, 6.7, 4.7, 1.5, -4.4, -3.9,
        };

        /// <summary>LTASS 換成三分之一倍頻程的頻帶位準（dB）。</summary>
        public static double LtassBandDb(int band) => LtassMaleSpectrumLevel[band] + 10.0 * Math.Log10(0.2316 * ThirdOctaveCenters[band]);

        // ===================================================================================
        // 調變頻譜：說話的音量起伏有多快（音節的節奏在 3–6 Hz 有峰）
        // ===================================================================================

        /// <summary>
        /// 調變頻譜（包絡的頻譜；Steeneken &amp; Houtgast 1983 的「語音的時間包絡頻譜」的做法）：先把訊號帶通（150 Hz–4 kHz，語音能量最多的地方）、
        /// 取包絡（全波整流＋30 Hz 低通）、降到 200 Hz 的取樣率，去掉平均值之後做 FFT（Hann 窗、一半重疊），
        /// 再照三分之一倍頻程的頻帶加起來（每 1/8 倍頻程一個點，頻帶寬 ±1/6 倍頻程）。回傳 0.25–32 Hz 每一點的頻率和 dB。
        /// 大小除以包絡平均值的平方（「調變深度」的意思，不同大小的訊號可以比）。照頻帶加起來（不是平均）是這種圖的慣例：一般的語音在 3–5 Hz 有峰（音節的節奏）。
        /// </summary>
        public static List<(double hz, double db)> ModulationSpectrum(double[] x, int rate = Synth.SampleRate)
        {
            Biquad hp = Biquad.HighPass(150.0, 0.707), lp = Biquad.LowPass(4000.0, 0.707), env1 = Biquad.LowPass(30.0, 0.707), env2 = Biquad.LowPass(30.0, 0.707);
            int decim = rate / 200;
            var env = new List<double>(x.Length / decim + 1);
            for (int i = 0; i < x.Length; i++)
            {
                double v = Math.Abs(lp.Process(hp.Process(x[i])));
                double e = env2.Process(env1.Process(v));
                if (i % decim == 0) env.Add(e);
            }
            // 頭 0.5 秒是濾波器暖身，丟掉
            int skip = Math.Min(env.Count / 4, 100);
            var e2 = env.GetRange(skip, env.Count - skip).ToArray();
            double mean = 0.0;
            foreach (double v in e2) mean += v;
            mean /= Math.Max(1, e2.Length);
            for (int i = 0; i < e2.Length; i++) e2[i] -= mean;
            int size = 1;
            while (size * 2 <= Math.Min(8192, e2.Length)) size *= 2;
            double[] p = PowerSpectrum(e2, size);
            double fs = rate / (double)decim;
            // 對數軸上平滑：每個點取 ±1/6 倍頻程裡的平均
            var result = new List<(double, double)>();
            for (double f = 0.25; f <= 32.0; f *= Math.Pow(2.0, 1.0 / 8.0))
            {
                double lo = f / Math.Pow(2.0, 1.0 / 6.0), hi = f * Math.Pow(2.0, 1.0 / 6.0);
                double sum = 0.0;
                int n = 0;
                for (int k = 1; k < p.Length; k++)
                {
                    double fk = k * fs / size;
                    if (fk >= lo && fk < hi)
                    {
                        sum += p[k];
                        n++;
                    }
                }
                if (n == 0) continue;
                double depth = sum / Math.Max(1e-30, mean * mean * size);
                result.Add((f, 10.0 * Math.Log10(Math.Max(1e-30, depth))));
            }
            return result;
        }

        /// <summary>調變頻譜在 lo–hi Hz 之間的峰（頻率、dB）。</summary>
        public static (double hz, double db) ModulationPeak(List<(double hz, double db)> spectrum, double lo = 0.5, double hi = 20.0)
        {
            (double hz, double db) best = (0.0, double.NegativeInfinity);
            foreach ((double hz, double db) in spectrum)
                if (hz >= lo && hz <= hi && db > best.db) best = (hz, db);
            return best;
        }

        /// <summary>調變頻譜在 lo–hi Hz 之間的平均（dB）。</summary>
        public static double ModulationMean(List<(double hz, double db)> spectrum, double lo, double hi)
        {
            double sum = 0.0;
            int n = 0;
            foreach ((double hz, double db) in spectrum)
            {
                if (hz < lo || hz > hi) continue;
                sum += db;
                n++;
            }
            return n > 0 ? sum / n : double.NaN;
        }

        // ===================================================================================
        // 立體聲、循環、殘響
        // ===================================================================================

        /// <summary>左右聲道的相關係數（Pearson，去掉平均值；1 = 單聲道、0 = 不相關、負的 = 相位相反）。</summary>
        public static double Correlation(double[] left, double[] right)
        {
            int n = Math.Min(left.Length, right.Length);
            double ml = 0.0, mr = 0.0;
            for (int i = 0; i < n; i++)
            {
                ml += left[i];
                mr += right[i];
            }
            ml /= Math.Max(1, n);
            mr /= Math.Max(1, n);
            double slr = 0.0, sll = 0.0, srr = 0.0;
            for (int i = 0; i < n; i++)
            {
                double a = left[i] - ml, b = right[i] - mr;
                slr += a * b;
                sll += a * a;
                srr += b * b;
            }
            return slr / Math.Sqrt(Math.Max(1e-30, sll * srr));
        }

        /// <summary>
        /// 循環的接縫前後的音量差在全檔「相鄰兩段的差」裡排第幾（0–1；0.5 = 一般、接近 1 = 全檔最大的跳動就在接縫）。
        /// 說話、杯子這種有起伏的聲音，接縫前後本來就可能差很多（一句話剛好在那裡開始）；要看的是接縫是不是「特別」。
        /// </summary>
        public static double SeamLevelPercentile(double[] mono, double window = 0.25, int rate = Synth.SampleRate)
        {
            int w = (int)(window * rate);
            int n = mono.Length;
            double Level(int start)
            {
                double s = 0.0;
                for (int i = 0; i < w; i++)
                {
                    double v = mono[((start + i) % n + n) % n];
                    s += v * v;
                }
                return 10.0 * Math.Log10(Math.Max(1e-30, s / w));
            }
            double seam = Math.Abs(Level(0) - Level(n - w));
            int below = 0, count = 0;
            for (int start = w; start + w < n; start += w / 2)
            {
                double d = Math.Abs(Level(start) - Level(start - w));
                if (d < seam) below++;
                count++;
            }
            return count > 0 ? (double)below / count : 0.0;
        }

        /// <summary>
        /// 循環的接縫前後的差：接縫前、後各 window 秒的平均音量差（dB），和這個長度的窗在全檔裡隨便取兩段相鄰的差的「一般大小」（均方根）比。
        /// 回傳（接縫的差，一般的差）：接縫的差不比一般的差大很多，就是聽不出接縫。
        /// </summary>
        public static (double seamDb, double typicalDb) SeamLevelJump(double[] mono, double window = 0.25, int rate = Synth.SampleRate)
        {
            int w = (int)(window * rate);
            int n = mono.Length;
            double Level(int start)
            {
                double s = 0.0;
                for (int i = 0; i < w; i++)
                {
                    double v = mono[((start + i) % n + n) % n];
                    s += v * v;
                }
                return 10.0 * Math.Log10(Math.Max(1e-30, s / w));
            }
            double seam = Level(0) - Level(n - w);
            double sum2 = 0.0;
            int count = 0;
            for (int start = w; start + w < n; start += w)
            {
                double d = Level(start) - Level(start - w);
                sum2 += d * d;
                count++;
            }
            return (seam, Math.Sqrt(sum2 / Math.Max(1, count)));
        }

        /// <summary>
        /// 殘響時間（Schroeder 的反向積分）：從脈衝響應（或拍手的錄音）算能量衰減曲線，取 -5 到 -25 dB 的斜率外推到 60 dB（T20）。
        /// 從最大值的地方開始；衰減不到 -25 dB 時回傳 NaN。
        /// </summary>
        public static double ReverbTimeT20(double[] x, int rate = Synth.SampleRate)
        {
            int peak = 0;
            for (int i = 1; i < x.Length; i++)
                if (Math.Abs(x[i]) > Math.Abs(x[peak])) peak = i;
            int n = x.Length - peak;
            var edc = new double[n];
            double acc = 0.0;
            for (int i = n - 1; i >= 0; i--)
            {
                acc += x[peak + i] * x[peak + i];
                edc[i] = acc;
            }
            double total = edc[0];
            if (total <= 0.0) return double.NaN;
            int i5 = -1, i25 = -1;
            for (int i = 0; i < n; i++)
            {
                double db = 10.0 * Math.Log10(Math.Max(1e-30, edc[i] / total));
                if (i5 < 0 && db <= -5.0) i5 = i;
                if (i25 < 0 && db <= -25.0)
                {
                    i25 = i;
                    break;
                }
            }
            if (i5 < 0 || i25 < 0 || i25 <= i5) return double.NaN;
            // 最小平方的直線
            double sx = 0, sy = 0, sxx = 0, sxy = 0;
            int m = 0;
            for (int i = i5; i <= i25; i++)
            {
                double t = (double)i / rate;
                double db = 10.0 * Math.Log10(Math.Max(1e-30, edc[i] / total));
                sx += t;
                sy += db;
                sxx += t * t;
                sxy += t * db;
                m++;
            }
            double slope = (m * sxy - sx * sy) / Math.Max(1e-30, m * sxx - sx * sx);
            return slope < 0.0 ? -60.0 / slope : double.NaN;
        }

        /// <summary>直達聲和殘響的能量比（dB）：最大值前後 split 秒以內算直達聲（含很早的反射），之後算殘響。</summary>
        public static double DirectToReverberantDb(double[] x, double split = 0.005, int rate = Synth.SampleRate)
        {
            int peak = 0;
            for (int i = 1; i < x.Length; i++)
                if (Math.Abs(x[i]) > Math.Abs(x[peak])) peak = i;
            int edge = peak + (int)(split * rate);
            double direct = 0.0, late = 0.0;
            for (int i = 0; i < x.Length; i++)
            {
                if (i < edge) direct += x[i] * x[i];
                else late += x[i] * x[i];
            }
            return 10.0 * Math.Log10(Math.Max(1e-30, direct) / Math.Max(1e-30, late));
        }

        /// <summary>
        /// 空氣吸收（ISO 9613-1 的公式，一大氣壓）：頻率 f（Hz）、溫度（°C）、相對濕度（%）時每公尺衰減幾 dB。
        /// 用在「距離越遠高頻越少」的曲線：純粹空氣吸收在遊戲的距離裡很小（20 °C、50%：8 kHz 約 0.1 dB/m），遠處的悶主要是直達聲變小、殘響和地面、遮擋。
        /// </summary>
        public static double AirAbsorptionDbPerMeter(double f, double celsius = 20.0, double humidity = 50.0)
        {
            const double pr = 101.325, pa = 101.325;
            double t = celsius + 273.15, t0 = 293.15, t01 = 273.16;
            double psat = pr * Math.Pow(10.0, -6.8346 * Math.Pow(t01 / t, 1.261) + 4.6151);
            double h = humidity * (psat / pa);
            double frO = (pa / pr) * (24.0 + 4.04e4 * h * (0.02 + h) / (0.391 + h));
            double frN = (pa / pr) * Math.Pow(t / t0, -0.5) * (9.0 + 280.0 * h * Math.Exp(-4.170 * (Math.Pow(t / t0, -1.0 / 3.0) - 1.0)));
            double f2 = f * f;
            double alpha = 8.686 * f2 * (1.84e-11 * (pr / pa) * Math.Pow(t / t0, 0.5)
                + Math.Pow(t / t0, -2.5) * (0.01275 * Math.Exp(-2239.1 / t) / (frO + f2 / frO) + 0.1068 * Math.Exp(-3352.0 / t) / (frN + f2 / frN)));
            return alpha;
        }
    }
}
