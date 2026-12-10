using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 長的環境聲（聲音第四輪，2026-12-10：五個新去處）用的共用工具。純 C#，固定種子（同 <see cref="Synth"/>）。
    /// <list type="bullet">
    /// <item><see cref="LoopSignal"/>：一條「每個取樣都知道自己在環上第幾個」的連續層（雜訊、風），尾巴和開頭等功率淡接 → 無縫循環。</item>
    /// <item><see cref="Gusts"/>：一陣一陣的風的包絡（環上，整數個事件），海邊的風和松林、山上的風和樹葉共用同一條（同樣長、同時開始，陣風會對得上）。</item>
    /// <item><see cref="Bubbles"/>：很多個氣泡的「啵」（Minnaert 的共振：半徑 r 毫米約 3.26/r kHz，很快散掉、頻率往上滑一點）——水的聲音的質感。</item>
    /// <item><see cref="Crackle"/>：一連串很短的「喀」（落葉、沙、泡沫破掉、鐵板上的油）。</item>
    /// <item><see cref="FinishMono"/>／<see cref="FinishStereo"/>：去直流、對齊平均音量、最大值不超過上限。</item>
    /// </list>
    /// </summary>
    public static class AmbienceKit
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        /// <summary>
        /// 環上的連續層：sample(i) 依序被呼叫——先 preroll 個暖身（i 從環的尾巴繞回來），再 length + crossfade 個（i 取模）；
        /// 多出來的 crossfade 個和開頭等功率淡接（雜訊彼此不相關，sin／cos 淡接音量不會凹下去）。最後一個取樣的下一個就是第一個取樣。
        /// sample 拿到的 i 是「環上的位置」：用它查包絡（陣風、浪），接縫兩邊的包絡自然連續。
        /// </summary>
        public static double[] LoopSignal(int length, int crossfade, int preroll, Func<int, double> sample)
        {
            for (int k = 0; k < preroll; k++) sample(((length - preroll + k) % length + length) % length);
            var buffer = new double[length + crossfade];
            for (int i = 0; i < buffer.Length; i++) buffer[i] = sample(i % length);
            var loop = new double[length];
            for (int i = 0; i < length; i++)
            {
                if (i < crossfade)
                {
                    double t = (i + 0.5) / crossfade;
                    loop[i] = buffer[i] * Math.Sin(0.5 * Math.PI * t) + buffer[length + i] * Math.Cos(0.5 * Math.PI * t);
                }
                else loop[i] = buffer[i];
            }
            return loop;
        }

        /// <summary>
        /// 一陣一陣的風（環上、0–1）：底 base，每一陣 rise 秒起來（餘弦）、照 tau 秒慢慢散（指數），陣和陣的間隔在 gapMin–gapMax 秒之間；
        /// 再疊一點 0.15–0.4 Hz 的小起伏（風本來就不穩）。事件畫在環上（跨過結尾的接回開頭），所以接縫連續。
        /// </summary>
        public static double[] Gusts(SynthRandom rng, int length, double baseLevel, double gapMin, double gapMax, double riseMin, double riseMax,
            double tauMin, double tauMax, double strengthMin, double strengthMax)
        {
            double seconds = (double)length / Synth.SampleRate;
            var env = new double[length];
            // 事件：先排時間，再畫（每個事件的形狀在環上）
            double t = rng.Range(0.0, gapMin);
            int step = 32;
            var events = new List<(double at, double rise, double tau, double strength)>();
            while (t < seconds)
            {
                events.Add((t, rng.Range(riseMin, riseMax), rng.Range(tauMin, tauMax), rng.Range(strengthMin, strengthMax)));
                t += rng.Range(gapMin, gapMax);
            }
            // 每 step 個取樣算一次（包絡很慢），中間線性內插。環上：這一陣開始之後過了多久 = (tt − at) 對一圈取模
            int coarse = length / step + 2;
            var c = new double[coarse];
            for (int k = 0; k < coarse; k++)
            {
                double tt = (double)(k * step) / Synth.SampleRate;
                double g = 0.0;
                foreach ((double at, double rise, double tau, double strength) in events)
                {
                    double d = ((tt - at) % seconds + seconds) % seconds;
                    double shape = d < rise ? Synth.RaisedCosine(d / rise) : Math.Exp(-(d - rise) / tau);
                    g = Math.Max(g, strength * shape);
                }
                c[k] = g;
            }
            // 小起伏：整數個週期（環上連續）
            double w1 = Math.Round(0.17 * seconds) / seconds, w2 = Math.Round(0.31 * seconds) / seconds;
            double p1 = rng.NextDouble() * Synth.TwoPi, p2 = rng.NextDouble() * Synth.TwoPi;
            for (int i = 0; i < length; i++)
            {
                int k = i / step;
                double f = (double)(i % step) / step;
                double g = c[k] * (1.0 - f) + c[Math.Min(coarse - 1, k + 1)] * f;
                double tt = (double)i / Synth.SampleRate;
                double wobble = 0.06 * Math.Sin(Synth.TwoPi * w1 * tt + p1) + 0.04 * Math.Sin(Synth.TwoPi * w2 * tt + p2);
                env[i] = Math.Max(0.0, Math.Min(1.0, baseLevel + (1.0 - baseLevel) * g + wobble));
            }
            return env;
        }

        /// <summary>
        /// 一個氣泡的「啵」（Minnaert）：半徑 r 毫米 → 頻率約 3.26/r kHz；阻尼 δ 約 0.08–0.2 → 時間常數 1/(π f δ)；冒出來時頻率往上滑一點（chirp）。
        /// 直接加進 into（環上，offset 起）；amp 是最大振幅。
        /// </summary>
        public static void AddBubble(double[] into, int offset, double radiusMm, double amp, double damping, double chirp, bool circular)
        {
            double f0 = 3260.0 / Math.Max(0.2, radiusMm);
            if (f0 > Synth.SampleRate * 0.45) return;
            double tau = 1.0 / (Math.PI * f0 * damping);
            int n = Math.Min(Frames(tau * 7.0) + 2, Frames(0.06));
            double phase = 0.0;
            int len = into.Length;
            double decay = Math.Exp(-1.0 / (tau * Synth.SampleRate));
            double env = 1.0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double f = f0 * (1.0 + chirp * (1.0 - Math.Exp(-t / (tau * 2.0))));
                phase += Synth.TwoPi * f / Synth.SampleRate;
                // 0.15 毫秒的起音（不會喀一聲）
                double a = i < 7 ? i / 7.0 : 1.0;
                double v = amp * env * a * Math.Sin(phase);
                env *= decay;
                int j = offset + i;
                if (circular) { j %= len; if (j < 0) j += len; }
                else if (j < 0 || j >= len) continue;
                into[j] += v;
            }
        }

        /// <summary>
        /// 一段時間裡很多個氣泡：每秒 rate(t) 個（Poisson），半徑在 rMin–rMax 毫米之間（對數均勻，偏小的多一點），振幅 ∝ 半徑^0.8 × level(t)。
        /// t 是從 start 開始算的秒數（0–seconds）；畫在 into 的 start 位置之後（環上）。
        /// </summary>
        public static void Bubbles(double[] into, SynthRandom rng, double start, double seconds, Func<double, double> rate, Func<double, double> level,
            double rMin, double rMax, double dampMin = 0.08, double dampMax = 0.2, double chirp = 0.12, bool circular = true)
        {
            double t = 0.0;
            double maxRate = 1.0;
            for (double s = 0; s < seconds; s += 0.05) maxRate = Math.Max(maxRate, rate(s));
            // Poisson（thinning）：用最大的速率排候選，再照當下的速率留下來
            while (true)
            {
                t += -Math.Log(1.0 - rng.NextDouble() * 0.999999) / maxRate;
                if (t >= seconds) break;
                if (rng.NextDouble() * maxRate > rate(t)) continue;
                double u = rng.NextDouble();
                double r = Math.Exp(Math.Log(rMin) + (Math.Log(rMax) - Math.Log(rMin)) * u * u);
                double amp = Math.Pow(r / rMax, 0.8) * level(t) * rng.Range(0.4, 1.0);
                AddBubble(into, Frames(start + t), r, amp, rng.Range(dampMin, dampMax), chirp * rng.Range(0.3, 1.2), circular);
            }
        }

        /// <summary>
        /// 一連串很短的「喀」（2–4 個取樣的脈衝經過帶通 center、Q）：每秒 rate(t) 個、大小 level(t) × 0.2–1（對數均勻）。
        /// 落葉的碎裂、泡沫破掉、乾的沙、油爆。畫在 into 的 start 之後（環上）。
        /// </summary>
        public static void Crackle(double[] into, SynthRandom rng, double start, double seconds, Func<double, double> rate, Func<double, double> level,
            double center, double q, bool circular = true)
        {
            double maxRate = 1.0;
            for (double s = 0; s < seconds; s += 0.05) maxRate = Math.Max(maxRate, rate(s));
            double t = 0.0;
            int len = into.Length;
            while (true)
            {
                t += -Math.Log(1.0 - rng.NextDouble() * 0.999999) / maxRate;
                if (t >= seconds) break;
                if (rng.NextDouble() * maxRate > rate(t)) continue;
                double amp = level(t) * Math.Pow(5.0, -rng.NextDouble());
                double c = center * rng.Range(0.7, 1.4);
                var bp = Biquad.BandPass(c, q);
                int n = Frames(Math.Min(0.02, 8.0 / c + 0.002));
                int at = Frames(start + t);
                double sign = rng.NextDouble() < 0.5 ? -1.0 : 1.0;
                for (int i = 0; i < n; i++)
                {
                    double x = i < 2 ? sign : 0.0;
                    double y = bp.Process(x) * amp;
                    int j = at + i;
                    if (circular) { j %= len; if (j < 0) j += len; }
                    else if (j < 0 || j >= len) continue;
                    into[j] += y;
                }
            }
        }

        /// <summary>環上的一個濾波器（先繞一圈暖身，第二圈寫出）：x → f(x)。</summary>
        public static void FilterLoop(double[] x, Func<double, double> f)
        {
            for (int i = 0; i < x.Length; i++) f(x[i]);
            for (int i = 0; i < x.Length; i++) x[i] = f(x[i]);
        }

        /// <summary>
        /// 單聲道的循環收尾：去直流、平均音量調到 rmsDb（dBFS），最大值不超過 peakDb；回傳 SynthClip。
        /// rotateToQuietest：把環轉到「接縫前後音量最平」的地方當第 0 個取樣（有節拍的循環：接縫不要剛好落在一下大鼓上）。
        /// 要和畫面對時間的（海浪）不能轉。
        /// </summary>
        public static SynthClip FinishMono(double[] x, double rmsDb, double peakDb = -6.0, bool rotateToQuietest = false)
        {
            if (rotateToQuietest) x = PlaceRecipes.RotateToQuietest(x, 1);
            Synth.RemoveMean(x, 1);
            Level(x, rmsDb, peakDb);
            return new SynthClip { Samples = x, Channels = 1, Loop = true };
        }

        /// <summary>立體聲的循環收尾：交錯、去直流、平均音量（兩個聲道一起）調到 rmsDb，最大值不超過 peakDb。</summary>
        public static SynthClip FinishStereo(double[] left, double[] right, double rmsDb, double peakDb = -6.0, bool rotateToQuietest = false)
        {
            double[] s = Synth.Interleave(left, right);
            if (rotateToQuietest) s = PlaceRecipes.RotateToQuietest(s, 2);
            Synth.RemoveMean(s, 2);
            Level(s, rmsDb, peakDb);
            return new SynthClip { Samples = s, Channels = 2, Loop = true };
        }

        /// <summary>平均音量調到 rmsDb；超過最大值的上限就整個再降（不壓縮、不限幅：接縫和質感不會壞）。</summary>
        public static void Level(double[] x, double rmsDb, double peakDb)
        {
            double rms = Synth.Rms(x);
            if (rms <= 1e-12) return;
            double gain = Synth.DbToGain(rmsDb) / rms;
            double peak = Synth.Peak(x) * gain;
            if (peak > Synth.DbToGain(peakDb)) gain *= Synth.DbToGain(peakDb) / peak;
            for (int i = 0; i < x.Length; i++) x[i] *= gain;
        }

        /// <summary>單次的短音收尾：去直流、頭尾淡入淡出、最大值調到 peakDb。</summary>
        public static SynthClip FinishOneShot(double[] x, double fadeOutSeconds, double peakDb = -6.0, double leadSeconds = 0.0)
        {
            Synth.HighPassDc(x, 1);
            Synth.FadeIn(x, 1, Frames(0.002) + Frames(leadSeconds));
            Synth.FadeOut(x, 1, Frames(fadeOutSeconds));
            Synth.NormalizePeak(x, peakDb);
            return new SynthClip { Samples = x, Channels = 1, Loop = false };
        }

        /// <summary>粉紅雜訊的一條帶（高通 lo、低通 hi，各二階），每個取樣呼叫一次。</summary>
        public sealed class Band
        {
            readonly PinkNoise _pink;
            readonly Biquad _hp, _lp, _hp2, _lp2;

            public Band(SynthRandom rng, double lo, double hi, bool steep = false)
            {
                _pink = new PinkNoise(rng);
                _hp = Biquad.HighPass(lo, 0.707);
                _lp = Biquad.LowPass(hi, 0.707);
                if (steep)
                {
                    _hp2 = Biquad.HighPass(lo, 0.707);
                    _lp2 = Biquad.LowPass(hi, 0.707);
                }
            }

            public double Next()
            {
                double x = _lp.Process(_hp.Process(_pink.Next()));
                if (_hp2 != null) x = _lp2.Process(_hp2.Process(x));
                return x;
            }
        }

        /// <summary>白雜訊的一條帶（可以邊跑邊改的帶通，中心 center、Q）。</summary>
        public sealed class Sweep
        {
            readonly SynthRandom _rng;
            readonly Biquad _bp = new Biquad();
            double _center = -1.0, _q = -1.0;

            public Sweep(SynthRandom rng) { _rng = rng; }

            public double Next(double center, double q)
            {
                if (Math.Abs(center - _center) > _center * 0.01 || Math.Abs(q - _q) > 0.01)
                {
                    _bp.SetBandPass(center, q);
                    _center = center;
                    _q = q;
                }
                return _bp.Process(_rng.Bipolar());
            }
        }

        /// <summary>整數個週期的正弦（環上連續）：想要的頻率 wanted，環長 seconds。</summary>
        public static double LoopHz(double wanted, double seconds) => Math.Max(1.0, Math.Round(wanted * seconds)) / seconds;

        /// <summary>在環上加一段單聲道（從 offset 起，超過結尾的接回開頭）。</summary>
        public static void AddLoop(double[] into, double[] from, int offset, double gain) => Synth.AddCircular(into, from, offset, gain);
    }
}
