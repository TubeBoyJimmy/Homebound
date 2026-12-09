using System;
using System.Collections.Generic;
using System.Linq;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 立體聲的一段取樣（左右各一個 double 陣列）：音樂的每一個聲部、送到殘響的量、整首的混音都用它。
    /// 純 C#，不用 UnityEngine（專案外面的試算程式也能編譯）。
    /// </summary>
    public sealed class StereoBuffer
    {
        public readonly double[] L;
        public readonly double[] R;

        public StereoBuffer(int frames)
        {
            L = new double[frames];
            R = new double[frames];
        }

        public int Length => L.Length;

        /// <summary>單聲道的一段加進來（從 offset 開始；超出範圍的部分丟掉，或 circular 時接回開頭——無縫循環用）。</summary>
        public void AddMono(double[] mono, int offset, double gainL, double gainR, bool circular = false)
        {
            int n = L.Length;
            for (int i = 0; i < mono.Length; i++)
            {
                int j = offset + i;
                if (circular)
                {
                    j %= n;
                    if (j < 0) j += n;
                }
                else if (j < 0 || j >= n) continue;
                L[j] += mono[i] * gainL;
                R[j] += mono[i] * gainR;
            }
        }

        /// <summary>另一段立體聲加進來（乘上 gain）。</summary>
        public void Mix(StereoBuffer other, double gain)
        {
            int n = Math.Min(L.Length, other.L.Length);
            for (int i = 0; i < n; i++)
            {
                L[i] += other.L[i] * gain;
                R[i] += other.R[i] * gain;
            }
        }

        public void Scale(double gain)
        {
            for (int i = 0; i < L.Length; i++)
            {
                L[i] *= gain;
                R[i] *= gain;
            }
        }

        public double Peak()
        {
            double p = 0.0;
            for (int i = 0; i < L.Length; i++) p = Math.Max(p, Math.Max(Math.Abs(L[i]), Math.Abs(R[i])));
            return p;
        }

        public double Rms()
        {
            double s = 0.0;
            for (int i = 0; i < L.Length; i++) s += L[i] * L[i] + R[i] * R[i];
            return Math.Sqrt(s / Math.Max(1, 2 * L.Length));
        }

        /// <summary>交錯成 L、R、L、R…（寫 WAV 用）。</summary>
        public double[] Interleave() => Synth.Interleave(L, R);
    }

    /// <summary>
    /// 比較密的殘響（Schroeder–Moorer 的結構，梳狀濾波器的長度用 Jezar 的 Freeverb 那一組互相不成倍數的數字）：
    /// 8 條並聯、迴授裡有低通的梳狀濾波器＋4 個串聯的全通，左右兩組長度差 23 個取樣（左右不相關 → 有寬度）。
    /// 每條梳狀濾波器的迴授照 RT60（聲音衰減 60 dB 要幾秒）算。另外有預延遲（直接聲和殘響之間的空隙）、大小（長度的倍率）。
    /// <para>
    /// 為什麼不用舊的 4 條梳狀＋2 個全通：2026-12-09 量過舊的脈衝響應，「回聲密度」（Abel &amp; Huang 的正規化回聲密度，1 = 完全擴散、像雜訊）
    /// 在 50–150 毫秒只有 0.35、200–500 毫秒 0.6，還有 7.4 毫秒週期的回聲（自相關 0.2）→ 尾巴聽起來一粒一粒、會顫動，像便宜的金屬聲。
    /// </para>
    /// 線性、非時變：無縫循環的曲子可以把整圈跑兩次、留第二圈（尾巴自然接回開頭）。
    /// </summary>
    public sealed class RoomReverb
    {
        static readonly int[] CombTuning = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
        static readonly int[] AllpassTuning = { 556, 441, 341, 225 };
        const int StereoSpread = 23;
        const double AllpassFeedback = 0.5;
        /// <summary>輸入的增益：讓 RT60 0.5 秒時的能量和舊的簡單殘響差不多（「濕的量」的意思不變）。</summary>
        public const double InputGain = 0.0322;

        readonly double[][] _combL, _combR;
        readonly int[] _ciL, _ciR;
        readonly double[] _fsL, _fsR, _gL, _gR;
        readonly double[][] _apL, _apR;
        readonly int[] _aiL, _aiR;
        readonly double[] _pre;
        int _preIndex;
        readonly double _damp;

        /// <param name="rt60">衰減 60 dB 要幾秒。</param>
        /// <param name="damping">高頻散得多快（0 = 不散、0.7 = 很悶）：迴授裡一階低通的係數。</param>
        /// <param name="size">梳狀、全通的長度倍率（大的空間 1.3–1.8）。</param>
        /// <param name="preDelay">預延遲（秒）。</param>
        public RoomReverb(double rt60, double damping, double size = 1.0, double preDelay = 0.0)
        {
            double scale = size * Synth.SampleRate / 44100.0;
            int n = CombTuning.Length;
            _combL = new double[n][];
            _combR = new double[n][];
            _ciL = new int[n];
            _ciR = new int[n];
            _fsL = new double[n];
            _fsR = new double[n];
            _gL = new double[n];
            _gR = new double[n];
            for (int k = 0; k < n; k++)
            {
                int dl = Math.Max(1, (int)Math.Round(CombTuning[k] * scale));
                int dr = Math.Max(1, (int)Math.Round((CombTuning[k] + StereoSpread) * scale));
                _combL[k] = new double[dl];
                _combR[k] = new double[dr];
                _gL[k] = Math.Pow(10.0, -3.0 * dl / (rt60 * Synth.SampleRate));
                _gR[k] = Math.Pow(10.0, -3.0 * dr / (rt60 * Synth.SampleRate));
            }
            int m = AllpassTuning.Length;
            _apL = new double[m][];
            _apR = new double[m][];
            _aiL = new int[m];
            _aiR = new int[m];
            for (int k = 0; k < m; k++)
            {
                _apL[k] = new double[Math.Max(1, (int)Math.Round(AllpassTuning[k] * scale))];
                _apR[k] = new double[Math.Max(1, (int)Math.Round((AllpassTuning[k] + StereoSpread) * scale))];
            }
            _pre = new double[Math.Max(1, (int)Math.Round(preDelay * Synth.SampleRate))];
            _damp = Math.Min(0.95, Math.Max(0.0, damping));
        }

        /// <summary>一個取樣框：輸入（左右會先混成單聲道進殘響的「池子」），輸出左右的濕聲。</summary>
        public void Process(double inL, double inR, out double outL, out double outR)
        {
            double x = (inL + inR) * 0.5 * InputGain;
            if (_pre.Length > 1)
            {
                double delayed = _pre[_preIndex];
                _pre[_preIndex] = x;
                _preIndex = (_preIndex + 1) % _pre.Length;
                x = delayed;
            }
            double sl = 0.0, sr = 0.0;
            for (int k = 0; k < _combL.Length; k++)
            {
                sl += Comb(_combL[k], ref _ciL[k], ref _fsL[k], _gL[k], x);
                sr += Comb(_combR[k], ref _ciR[k], ref _fsR[k], _gR[k], x);
            }
            for (int k = 0; k < _apL.Length; k++)
            {
                sl = Allpass(_apL[k], ref _aiL[k], sl);
                sr = Allpass(_apR[k], ref _aiR[k], sr);
            }
            outL = sl;
            outR = sr;
        }

        double Comb(double[] line, ref int index, ref double store, double g, double x)
        {
            double y = line[index];
            store = y * (1.0 - _damp) + store * _damp;
            line[index] = x + store * g;
            if (++index >= line.Length) index = 0;
            return y;
        }

        static double Allpass(double[] line, ref int index, double x)
        {
            double buffered = line[index];
            double y = -x + buffered;
            line[index] = x + buffered * AllpassFeedback;
            if (++index >= line.Length) index = 0;
            return y;
        }

        /// <summary>整段立體聲過殘響，回傳濕聲（長度一樣）。circular：把這段當成一圈（先跑一圈暖身，再跑一圈輸出）→ 無縫循環。</summary>
        public StereoBuffer Run(StereoBuffer input, bool circular)
        {
            var output = new StereoBuffer(input.Length);
            if (circular)
                for (int i = 0; i < input.Length; i++) Process(input.L[i], input.R[i], out _, out _);
            for (int i = 0; i < input.Length; i++)
            {
                Process(input.L[i], input.R[i], out double l, out double r);
                output.L[i] = l;
                output.R[i] = r;
            }
            return output;
        }
    }

    /// <summary>
    /// 雙二階的等化器（RBJ Audio EQ Cookbook）：低架、高架、峰值。SynthCore 的 <see cref="Biquad"/> 只有低通、高通、帶通，這裡補其他的。
    /// 轉置直接 II 型，和 Biquad 一樣。
    /// </summary>
    public sealed class Eq
    {
        double _b0, _b1, _b2, _a1, _a2, _z1, _z2;

        public static Eq LowShelf(double frequency, double gainDb, double slope = 1.0) => Make(frequency, gainDb, slope, 0);
        public static Eq HighShelf(double frequency, double gainDb, double slope = 1.0) => Make(frequency, gainDb, slope, 1);
        public static Eq Peak(double frequency, double gainDb, double q) => Make(frequency, gainDb, q, 2);

        static Eq Make(double frequency, double gainDb, double shape, int kind)
        {
            var e = new Eq();
            double a = Math.Pow(10.0, gainDb / 40.0);
            double f = Math.Min(Math.Max(frequency, 5.0), Synth.SampleRate * 0.49);
            double w0 = Synth.TwoPi * f / Synth.SampleRate;
            double cos = Math.Cos(w0), sin = Math.Sin(w0);
            double b0, b1, b2, a0, a1, a2;
            if (kind == 2)
            {
                double alpha = sin / (2.0 * shape);
                b0 = 1 + alpha * a; b1 = -2 * cos; b2 = 1 - alpha * a;
                a0 = 1 + alpha / a; a1 = -2 * cos; a2 = 1 - alpha / a;
            }
            else
            {
                double alpha = sin / 2.0 * Math.Sqrt((a + 1.0 / a) * (1.0 / shape - 1.0) + 2.0);
                double sq = 2.0 * Math.Sqrt(a) * alpha;
                if (kind == 0)
                {
                    b0 = a * ((a + 1) - (a - 1) * cos + sq);
                    b1 = 2 * a * ((a - 1) - (a + 1) * cos);
                    b2 = a * ((a + 1) - (a - 1) * cos - sq);
                    a0 = (a + 1) + (a - 1) * cos + sq;
                    a1 = -2 * ((a - 1) + (a + 1) * cos);
                    a2 = (a + 1) + (a - 1) * cos - sq;
                }
                else
                {
                    b0 = a * ((a + 1) + (a - 1) * cos + sq);
                    b1 = -2 * a * ((a - 1) + (a + 1) * cos);
                    b2 = a * ((a + 1) + (a - 1) * cos - sq);
                    a0 = (a + 1) - (a - 1) * cos + sq;
                    a1 = 2 * ((a - 1) - (a + 1) * cos);
                    a2 = (a + 1) - (a - 1) * cos - sq;
                }
            }
            e._b0 = b0 / a0;
            e._b1 = b1 / a0;
            e._b2 = b2 / a0;
            e._a1 = a1 / a0;
            e._a2 = a2 / a0;
            return e;
        }

        public double Process(double x)
        {
            double y = _b0 * x + _z1;
            _z1 = _b1 * x - _a1 * y + _z2;
            _z2 = _b2 * x - _a2 * y;
            return y;
        }
    }

    /// <summary>整段取樣的處理（音樂的聲部、總線用）。</summary>
    public static class Dsp
    {
        /// <summary>一個濾波器（每個聲道各一個）套在整段立體聲上。circular：當成一圈（先暖身一圈）。</summary>
        public static void Filter(StereoBuffer b, Func<Func<double, double>> make, bool circular = false)
        {
            Filter(b.L, make(), circular);
            Filter(b.R, make(), circular);
        }

        public static void Filter(double[] x, Func<double, double> f, bool circular = false)
        {
            if (circular)
                for (int i = 0; i < x.Length; i++) f(x[i]);
            for (int i = 0; i < x.Length; i++) x[i] = f(x[i]);
        }

        /// <summary>
        /// 輕微的飽和（類比的暖度）：tanh(drive·x)/drive——小訊號的增益是 1，大的地方慢慢被壓圓。用 4 倍超取樣做（非線性會產生新的泛音，
        /// 直接在 44.1 kHz 做的話高於 22 kHz 的泛音會折回來變成混疊）：先內插到 4 倍、做 tanh、再低通降回來。
        /// mix 是飽和的比例（0–1）。整段會晚 2–3 個取樣（濾波器的延遲），只用在整個聲部或總線上。
        /// </summary>
        public static void Saturate(double[] x, double drive, double mix)
        {
            if (drive <= 0.0 || mix <= 0.0) return;
            const int os = 4;
            double norm = drive;
            // 內插用的低通（4 倍取樣率上 18 kHz，兩級雙二階）；降頻前一樣
            var up1 = new OsLowPass(os);
            var down1 = new OsLowPass(os);
            for (int i = 0; i < x.Length; i++)
            {
                double acc = 0.0;
                for (int k = 0; k < os; k++)
                {
                    double u = up1.Process(k == 0 ? x[i] * os : 0.0);
                    // 乾、濕在降頻的低通之前混：兩條路經過同一個濾波器，相位一樣（不會互相抵消出梳狀的凹口）
                    double s = u * (1.0 - mix) + Math.Tanh(u * drive) / norm * mix;
                    double d = down1.Process(s);
                    if (k == os - 1) acc = d;
                }
                x[i] = acc;
            }
        }

        /// <summary>超取樣用的低通：在 os 倍的取樣率上，截止 18 kHz 的四級雙二階（約 -96 dB/倍頻程）。</summary>
        sealed class OsLowPass
        {
            readonly double[] _b0 = new double[4], _b1 = new double[4], _b2 = new double[4], _a1 = new double[4], _a2 = new double[4];
            readonly double[] _z1 = new double[4], _z2 = new double[4];

            public OsLowPass(int os)
            {
                double rate = Synth.SampleRate * (double)os;
                // 巴特沃斯八階的四組 Q
                double[] qs = { 0.5098, 0.6013, 0.9000, 2.5629 };
                for (int k = 0; k < 4; k++)
                {
                    double w0 = Synth.TwoPi * 18000.0 / rate;
                    double cos = Math.Cos(w0), alpha = Math.Sin(w0) / (2.0 * qs[k]);
                    double a0 = 1 + alpha;
                    _b0[k] = (1 - cos) / 2 / a0;
                    _b1[k] = (1 - cos) / a0;
                    _b2[k] = (1 - cos) / 2 / a0;
                    _a1[k] = -2 * cos / a0;
                    _a2[k] = (1 - alpha) / a0;
                }
            }

            public double Process(double x)
            {
                for (int k = 0; k < 4; k++)
                {
                    double y = _b0[k] * x + _z1[k];
                    _z1[k] = _b1[k] * x - _a1[k] * y + _z2[k];
                    _z2[k] = _b2[k] * x - _a2[k] * y;
                    x = y;
                }
                return x;
            }
        }

        /// <summary>
        /// 整段的峰值限制器（離線、預看）：每個取樣需要的增益 = min(1, 上限 / |x|)，取「接下來 window 個取樣裡最小的」，
        /// 再取前 window 個的平均（平滑地壓下去，壓到峰值的那一刻一定夠），之後照 release 秒慢慢放開。左右用同一個增益（定位不會飄）。
        /// 回傳最多壓了幾 dB。
        /// </summary>
        public static double Limit(StereoBuffer b, double ceiling, double window = 0.005, double release = 0.12)
        {
            int n = b.Length;
            int w = Math.Max(1, (int)(window * Synth.SampleRate));
            var need = new double[n];
            for (int i = 0; i < n; i++)
            {
                double a = Math.Max(Math.Abs(b.L[i]), Math.Abs(b.R[i]));
                need[i] = a > ceiling ? ceiling / a : 1.0;
            }
            // 往後看 w 個的最小值（單調佇列）
            var minAhead = new double[n];
            var deque = new int[n];
            int head = 0, tail = 0;
            for (int i = n - 1; i >= 0; i--)
            {
                while (tail > head && need[deque[tail - 1]] >= need[i]) tail--;
                deque[tail++] = i;
                while (deque[head] > i + w) head++;
                minAhead[i] = need[deque[head]];
            }
            // 往前 w 個的平均（每一個都 ≤ 峰值那一刻需要的增益）
            var gain = new double[n];
            double sum = 0.0;
            for (int i = 0; i < n; i++)
            {
                sum += minAhead[i];
                if (i >= w) sum -= minAhead[i - w];
                gain[i] = sum / Math.Min(i + 1, w);
            }
            double coef = 1.0 - Math.Exp(-1.0 / (release * Synth.SampleRate));
            double g = 1.0, most = 1.0;
            for (int i = 0; i < n; i++)
            {
                g = Math.Min(gain[i], g + (1.0 - g) * coef);
                most = Math.Min(most, g);
                b.L[i] *= g;
                b.R[i] *= g;
            }
            return -Synth.GainToDb(most);
        }

        /// <summary>
        /// 磁帶的抖動（wow & flutter）：很慢的音高漂移。用隨時間變化的延遲（三次內插讀取）做出來；左右同一個延遲（音像不會晃）。
        /// wowCents：慢的漂移（rate Hz 的正弦＋平滑的隨機）有幾音分；flutterCents：快的（約 7 Hz）。
        /// </summary>
        public static void TapeWow(StereoBuffer b, SynthRandom rng, double wowCents, double wowRate, double flutterCents)
        {
            int n = b.Length;
            double baseDelay = 0.012 * Synth.SampleRate;
            // 音高的偏移 = -d(延遲)/dt；正弦延遲 A·sin(2πft) 的最大音高偏移是 2πfA
            double wowAmp = (Math.Pow(2.0, wowCents / 1200.0) - 1.0) / (Synth.TwoPi * wowRate) * Synth.SampleRate;
            double flutterRate = 6.8;
            double flutterAmp = (Math.Pow(2.0, flutterCents / 1200.0) - 1.0) / (Synth.TwoPi * flutterRate) * Synth.SampleRate;
            var drift = new SmoothRandom(rng, wowRate * 0.7);
            var flutter = new SmoothRandom(rng, flutterRate);
            var srcL = (double[])b.L.Clone();
            var srcR = (double[])b.R.Clone();
            double phase = rng.NextDouble() * Synth.TwoPi;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double delay = baseDelay + wowAmp * (0.7 * Math.Sin(Synth.TwoPi * wowRate * t + phase) + 0.3 * drift.Next()) + flutterAmp * flutter.Next();
                double pos = i - delay;
                b.L[i] = Cubic(srcL, pos);
                b.R[i] = Cubic(srcR, pos);
            }
        }

        /// <summary>三次（Catmull–Rom）內插讀取；超出範圍的當 0。</summary>
        public static double Cubic(double[] x, double pos)
        {
            int i = (int)Math.Floor(pos);
            double f = pos - i;
            double xm1 = At(x, i - 1), x0 = At(x, i), x1 = At(x, i + 1), x2 = At(x, i + 2);
            return x0 + 0.5 * f * (x1 - xm1 + f * (2.0 * xm1 - 5.0 * x0 + 4.0 * x1 - x2 + f * (3.0 * (x0 - x1) + x2 - xm1)));
        }

        static double At(double[] x, int i) => i >= 0 && i < x.Length ? x[i] : 0.0;

        /// <summary>
        /// 合唱（立體聲加寬）：左右各一條調變的延遲（左右的調變差 90 度），和原本的訊號混。depthMs：延遲晃動的幅度。
        /// 讓同一個聲音左右有一點點不同，聽起來比較寬、比較「活」。
        /// </summary>
        public static void Chorus(StereoBuffer b, double baseMs, double depthMs, double rate, double mix, bool circular = false)
        {
            int n = b.Length;
            var srcL = (double[])b.L.Clone();
            var srcR = (double[])b.R.Clone();
            double baseD = baseMs * 0.001 * Synth.SampleRate, depth = depthMs * 0.001 * Synth.SampleRate;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double dl = baseD + depth * Math.Sin(Synth.TwoPi * rate * t);
                double dr = baseD + depth * Math.Cos(Synth.TwoPi * rate * t);
                double pl = i - dl, pr = i - dr;
                double wl = circular ? CubicWrap(srcL, pl) : Cubic(srcL, pl);
                double wr = circular ? CubicWrap(srcR, pr) : Cubic(srcR, pr);
                b.L[i] = srcL[i] * (1.0 - mix * 0.5) + wl * mix;
                b.R[i] = srcR[i] * (1.0 - mix * 0.5) + wr * mix;
            }
        }

        static double CubicWrap(double[] x, double pos)
        {
            int n = x.Length;
            int i = (int)Math.Floor(pos);
            double f = pos - i;
            double W(int k)
            {
                k %= n;
                if (k < 0) k += n;
                return x[k];
            }
            double xm1 = W(i - 1), x0 = W(i), x1 = W(i + 1), x2 = W(i + 2);
            return x0 + 0.5 * f * (x1 - xm1 + f * (2.0 * xm1 - 5.0 * x0 + 4.0 * x1 - x2 + f * (3.0 * (x0 - x1) + x2 - xm1)));
        }

        /// <summary>
        /// 慢慢開合的低通（墊音的「呼吸」）：截止頻率 = center × 2^(depth × sin(2π·cycles·t/長度 + phase))，整段剛好 cycles 個週期
        /// （無縫循環時頭尾接得起來）；每 32 個取樣更新一次係數。circular：當成一圈（先跑一圈暖身）。
        /// </summary>
        public static void SweepLowPass(StereoBuffer b, double center, double depthOctaves, double cycles, double phase, double q, bool circular)
        {
            int n = b.Length;
            foreach (double[] x in new[] { b.L, b.R })
            {
                var f1 = new Biquad();
                var f2 = new Biquad();
                int passes = circular ? 2 : 1;
                for (int pass = 0; pass < passes; pass++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        if (i % 32 == 0)
                        {
                            double fc = center * Math.Pow(2.0, depthOctaves * Math.Sin(Synth.TwoPi * cycles * i / n + phase));
                            f1.SetLowPass(fc, q);
                            f2.SetLowPass(fc, q);
                        }
                        double y = f2.Process(f1.Process(x[i]));
                        if (pass == passes - 1) x[i] = y;
                    }
                }
            }
        }

        /// <summary>
        /// 「空氣」：很高、很小聲的雜訊（6–14 kHz，左右不相關），音量慢慢起伏（整段整數個週期）。無縫循環用 <see cref="Synth.LoopLayer"/> 做雜訊（尾巴和開頭淡接）。
        /// 大小相對於音樂本身的平均音量（dB）。
        /// </summary>
        public static void Air(StereoBuffer b, SynthRandom rng, double dbBelowRms, double cycles, bool circular)
        {
            int n = b.Length;
            double rms = b.Rms();
            var air = new StereoBuffer(n);
            foreach (double[] x in new[] { air.L, air.R })
            {
                var white = new SynthRandom(rng.NextUInt());
                Biquad hp = Biquad.HighPass(6000.0, 0.7), lp = Biquad.LowPass(14000.0, 0.7);
                double[] layer = circular
                    ? Synth.LoopLayer(n, Synth.Frames(2.0), Synth.Frames(0.2), () => lp.Process(hp.Process(white.Bipolar())))
                    : Enumerable.Range(0, n).Select(_ => lp.Process(hp.Process(white.Bipolar()))).ToArray();
                double ph = rng.NextDouble() * Synth.TwoPi;
                for (int i = 0; i < n; i++) x[i] = layer[i] * (0.6 + 0.4 * Math.Sin(Synth.TwoPi * cycles * i / n + ph));
            }
            air.Scale(rms * Synth.DbToGain(-dbBelowRms) / Math.Max(1e-12, air.Rms()));
            b.Mix(air, 1.0);
        }

        /// <summary>
        /// 唱片的沙沙聲和底噪（LoFi 用，要很小聲；大小相對於音樂本身的平均音量，dB）：底噪是粉紅雜訊（700 Hz–7 kHz）；沙沙聲是隨機的小爆音（每秒 crackleRate 個，
        /// 大小在 1 到 1/30 之間對數均勻分布，帶通 3 kHz、1–2 毫秒），偶爾一個比較低沉的「噗」（每秒 0.3 個）。左右隨機（唱片的兩個聲道）。
        /// </summary>
        public static void VinylNoise(StereoBuffer b, SynthRandom rng, double crackleRate, double crackleDbBelowRms, double hissDbBelowRms)
        {
            int n = b.Length;
            // 大小照音樂本身的平均音量定（之後整首會再調響度，絕對的大小沒有意義）：先各自算好、量過，再調到要的大小
            double rms = b.Rms();
            var hiss = new StereoBuffer(n);
            var pinkL = new PinkNoise(rng);
            var pinkR = new PinkNoise(rng);
            Biquad hl = Biquad.HighPass(700.0, 0.7), hr = Biquad.HighPass(700.0, 0.7), ll = Biquad.LowPass(7000.0, 0.7), lr = Biquad.LowPass(7000.0, 0.7);
            for (int i = 0; i < n; i++)
            {
                hiss.L[i] = ll.Process(hl.Process(pinkL.Next()));
                hiss.R[i] = lr.Process(hr.Process(pinkR.Next()));
            }
            hiss.Scale(rms * Synth.DbToGain(-hissDbBelowRms) / Math.Max(1e-12, hiss.Rms()));
            b.Mix(hiss, 1.0);

            var crackle = new StereoBuffer(n);
            double p = crackleRate / Synth.SampleRate, pop = 0.3 / Synth.SampleRate;
            for (int i = 0; i < n - 400; i++)
            {
                double r = rng.NextDouble();
                if (r >= p + pop) continue;
                bool low = r >= p;
                double amp = Math.Pow(30.0, -rng.NextDouble()) * (low ? 1.6 : 1.0);
                (double gl, double gr) = Synth.Pan(rng.Range(-0.8, 0.8));
                Biquad shape = low ? Biquad.LowPass(900.0, 0.7) : Biquad.BandPass(3000.0, 0.9);
                int len = low ? 300 : 90;
                double sign = rng.NextDouble() < 0.5 ? -1.0 : 1.0;
                for (int k = 0; k < len; k++)
                {
                    double y = shape.Process(k < 2 ? sign : 0.0) * amp;
                    crackle.L[i + k] += y * gl;
                    crackle.R[i + k] += y * gr;
                }
            }
            crackle.Scale(rms * Synth.DbToGain(-crackleDbBelowRms) / Math.Max(1e-12, crackle.Peak()));
            b.Mix(crackle, 1.0);
        }

        /// <summary>
        /// 立體聲的延遲（左右來回，ping-pong）：左的輸出進右的延遲、右的進左的；迴授裡有低通（每次回來都暗一點）。回傳濕聲。
        /// circular：當成一圈（先跑一圈暖身）。
        /// </summary>
        public static StereoBuffer PingPong(StereoBuffer input, double seconds, double feedback, double lowPassHz, bool circular)
        {
            int d = Math.Max(1, (int)Math.Round(seconds * Synth.SampleRate));
            var lineL = new double[d];
            var lineR = new double[d];
            int idx = 0;
            double lpL = 0.0, lpR = 0.0;
            double a = Math.Exp(-Synth.TwoPi * lowPassHz / Synth.SampleRate);
            var output = new StereoBuffer(input.Length);
            int passes = circular ? 2 : 1;
            for (int pass = 0; pass < passes; pass++)
            {
                for (int i = 0; i < input.Length; i++)
                {
                    double outL = lineL[idx], outR = lineR[idx];
                    lpL = outL * (1 - a) + lpL * a;
                    lpR = outR * (1 - a) + lpR * a;
                    double mono = (input.L[i] + input.R[i]) * 0.5;
                    lineL[idx] = mono + lpR * feedback;
                    lineR[idx] = lpL * feedback;
                    if (++idx >= d) idx = 0;
                    if (pass == passes - 1)
                    {
                        output.L[i] = outL;
                        output.R[i] = outR;
                    }
                }
            }
            return output;
        }
    }
}
