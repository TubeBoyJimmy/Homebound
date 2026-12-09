using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 合成聲音用的小工具（純 C#，不用 UnityEngine：同一份程式碼也能在專案外面跑，方便量數字、畫頻譜圖）：
    /// 振盪器（<see cref="Oscillator"/>：正弦、鋸齒、方波）、頻率調變（<see cref="FmTone"/>）、雙二階濾波器（<see cref="Biquad"/>：低通、高通、帶通）、
    /// 雜訊（白、粉紅、棕色）、包絡線、敲擊（模態合成）、泛音、簡單的殘響、無縫循環、輕微的隨機變化（<see cref="SmoothRandom"/>、<see cref="SynthRandom.Vary"/>）。
    /// <list type="bullet">
    /// <item>所有的隨機都來自固定種子的 <see cref="SynthRandom"/>：同一個種子、同一份程式碼，算出來的取樣逐位元相同。</item>
    /// <item>內部用 double 計算，最後才轉成 16 位元的整數。</item>
    /// <item>循環的聲音分兩種做法：雜訊類的「底」多算一段、尾巴和開頭重疊淡接（<see cref="LoopLayer"/>）；
    /// 有節奏的事件（軌道接縫、遠方的車）直接畫在一個環上（<see cref="AddCircular"/>），跨過結尾的部分接回開頭。
    /// 兩種都讓最後一個取樣的下一個剛好是第一個取樣，接縫看不出來。</item>
    /// </list>
    /// </summary>
    public static class Synth
    {
        public const int SampleRate = 44100;
        public const double TwoPi = Math.PI * 2.0;

        /// <summary>秒數換成取樣數（四捨五入）。</summary>
        public static int Frames(double seconds) => (int)Math.Round(seconds * SampleRate);

        // ---- 曲線 ----

        public static double Clamp01(double x) => x < 0.0 ? 0.0 : x > 1.0 ? 1.0 : x;

        public static double Lerp(double a, double b, double t) => a + (b - a) * t;

        /// <summary>0→1 的平滑曲線（餘弦），兩端斜率是 0。</summary>
        public static double RaisedCosine(double x) => 0.5 - 0.5 * Math.Cos(Math.PI * Clamp01(x));

        public static double Smoothstep(double edge0, double edge1, double x)
        {
            double t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3.0 - 2.0 * t);
        }

        public static double DbToGain(double db) => Math.Pow(10.0, db / 20.0);

        public static double GainToDb(double gain) => gain <= 1e-12 ? -240.0 : 20.0 * Math.Log10(gain);

        // ---- 包絡線 ----

        /// <summary>
        /// 敲擊的包絡線：attack 秒內用餘弦升到 1（不會喀一聲），之後指數衰減（時間常數 tau 秒）。t &lt; 0 時是 0。
        /// </summary>
        public static double Strike(double t, double attack, double tau)
        {
            if (t < 0.0) return 0.0;
            if (t < attack) return RaisedCosine(t / attack);
            return Math.Exp(-(t - attack) / tau);
        }

        /// <summary>梯形包絡線：0 → rise 秒升到 1 → 保持到 end − fall → fall 秒降到 0（兩端都是餘弦）。</summary>
        public static double Swell(double t, double rise, double end, double fall)
        {
            if (t <= 0.0 || t >= end) return 0.0;
            double a = rise > 0.0 ? RaisedCosine(t / rise) : 1.0;
            double b = fall > 0.0 ? RaisedCosine((end - t) / fall) : 1.0;
            return Math.Min(a, b);
        }

        // ---- 整段的處理 ----

        /// <summary>單聲道的一段加進另一段（從 offset 開始，超出範圍的部分丟掉）。</summary>
        public static void Add(double[] into, double[] from, int offset, double gain)
        {
            for (int i = 0; i < from.Length; i++)
            {
                int j = offset + i;
                if (j < 0 || j >= into.Length) continue;
                into[j] += from[i] * gain;
            }
        }

        /// <summary>單聲道的一段畫在長度是 loop.Length 的環上：超過結尾的部分接回開頭（循環的事件用）。</summary>
        public static void AddCircular(double[] loop, double[] from, int offset, double gain)
        {
            int n = loop.Length;
            for (int i = 0; i < from.Length; i++)
            {
                int j = (offset + i) % n;
                if (j < 0) j += n;
                loop[j] += from[i] * gain;
            }
        }

        /// <summary>
        /// 雜訊類的循環底：先跑 preroll 個取樣讓濾波器穩定（丟掉），再算 length＋crossfade 個；
        /// 多出來的那一段（接在結尾後面的）和開頭重疊淡接。淡接後第 0 個取樣正好是「第 length 個」，
        /// 所以從最後一個取樣接回第 0 個就像沒有斷過。雜訊彼此不相關，用等功率（sin／cos）淡接，接縫的音量不會凹下去。
        /// </summary>
        public static double[] LoopLayer(int length, int crossfade, int preroll, Func<double> next)
        {
            for (int i = 0; i < preroll; i++) next();
            var buffer = new double[length + crossfade];
            for (int i = 0; i < buffer.Length; i++) buffer[i] = next();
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
        /// 在環上濾波（循環的事件層用）：先整圈跑一次讓濾波器的狀態接上「結尾之後」，再跑一次寫出結果。
        /// 第 0 個取樣用的是繞完一圈之後的狀態，所以接縫兩邊照樣連得起來。
        /// </summary>
        public static void FilterCircular(double[] loop, Biquad filter)
        {
            for (int i = 0; i < loop.Length; i++) filter.Process(loop[i]);
            for (int i = 0; i < loop.Length; i++) loop[i] = filter.Process(loop[i]);
        }

        /// <summary>兩個單聲道合成交錯的立體聲（L、R、L、R…）。</summary>
        public static double[] Interleave(double[] left, double[] right)
        {
            var result = new double[left.Length * 2];
            for (int i = 0; i < left.Length; i++)
            {
                result[2 * i] = left[i];
                result[2 * i + 1] = right[i];
            }
            return result;
        }

        /// <summary>循環的直流偏移：直接減掉平均值（每個聲道各自算），減完照樣是無縫的。</summary>
        public static void RemoveMean(double[] samples, int channels)
        {
            for (int c = 0; c < channels; c++)
            {
                double sum = 0.0;
                int count = 0;
                for (int i = c; i < samples.Length; i += channels)
                {
                    sum += samples[i];
                    count++;
                }
                double mean = count > 0 ? sum / count : 0.0;
                for (int i = c; i < samples.Length; i += channels) samples[i] -= mean;
            }
        }

        /// <summary>單次的聲音的直流偏移：二階高通 18 Hz（聽不到的頻率），每個聲道各自濾。</summary>
        public static void HighPassDc(double[] samples, int channels)
        {
            for (int c = 0; c < channels; c++)
            {
                Biquad hp = Biquad.HighPass(18.0, 0.707);
                for (int i = c; i < samples.Length; i += channels) samples[i] = hp.Process(samples[i]);
            }
        }

        /// <summary>開頭 frames 個取樣用餘弦淡入（第 0 個是 0）。</summary>
        public static void FadeIn(double[] samples, int channels, int frames)
        {
            int total = samples.Length / channels;
            frames = Math.Min(frames, total);
            for (int f = 0; f < frames; f++)
            {
                double g = RaisedCosine((double)f / frames);
                for (int c = 0; c < channels; c++) samples[f * channels + c] *= g;
            }
        }

        /// <summary>結尾 frames 個取樣用餘弦淡出（最後一個是 0）。</summary>
        public static void FadeOut(double[] samples, int channels, int frames)
        {
            int total = samples.Length / channels;
            frames = Math.Min(frames, total);
            for (int f = 0; f < frames; f++)
            {
                double g = RaisedCosine((double)f / Math.Max(1, frames - 1));
                int frame = total - 1 - f;
                for (int c = 0; c < channels; c++) samples[frame * channels + c] *= g;
            }
        }

        public static double Rms(double[] samples)
        {
            if (samples.Length == 0) return 0.0;
            double sum = 0.0;
            foreach (double s in samples) sum += s * s;
            return Math.Sqrt(sum / samples.Length);
        }

        /// <summary>把一層的平均音量（RMS）調到 target（各層先各自定好音量再混，比例才好調）。</summary>
        public static double[] ScaleRms(double[] samples, double target)
        {
            double rms = Rms(samples);
            if (rms <= 1e-12) return samples;
            double gain = target / rms;
            for (int i = 0; i < samples.Length; i++) samples[i] *= gain;
            return samples;
        }

        /// <summary>把一層的最大值調到 target（敲擊的事件用）。</summary>
        public static double[] ScalePeak(double[] samples, double target)
        {
            double peak = Peak(samples);
            if (peak <= 1e-12) return samples;
            double gain = target / peak;
            for (int i = 0; i < samples.Length; i++) samples[i] *= gain;
            return samples;
        }

        /// <summary>等功率的左右定位：pan −1（左）… 1（右）。</summary>
        public static (double left, double right) Pan(double pan)
        {
            double angle = (Clamp01((pan + 1.0) / 2.0)) * Math.PI / 2.0;
            return (Math.Cos(angle), Math.Sin(angle));
        }

        public static double Peak(double[] samples)
        {
            double peak = 0.0;
            foreach (double s in samples) peak = Math.Max(peak, Math.Abs(s));
            return peak;
        }

        /// <summary>把最大值調到 targetDb（dBFS）。</summary>
        public static void NormalizePeak(double[] samples, double targetDb)
        {
            double peak = Peak(samples);
            if (peak <= 1e-12) return;
            double gain = DbToGain(targetDb) / peak;
            for (int i = 0; i < samples.Length; i++) samples[i] *= gain;
        }

        /// <summary>轉成 16 位元整數（四捨五入、超出範圍就夾住；正常的流程不會超出，-3 dBFS 以下）。</summary>
        public static short[] ToPcm16(double[] samples)
        {
            var pcm = new short[samples.Length];
            for (int i = 0; i < samples.Length; i++)
            {
                double v = Math.Round(samples[i] * 32767.0);
                if (v > 32767.0) v = 32767.0;
                if (v < -32768.0) v = -32768.0;
                pcm[i] = (short)v;
            }
            return pcm;
        }

        // ---- 敲擊（模態合成）----

        /// <summary>
        /// 一下敲擊：幾個衰減的正弦（物體共振的「模態」）＋一段濾過的雜訊（撞擊瞬間的寬頻成分）。
        /// 每個模態：頻率、振幅、時間常數；pitchDrop：開頭的頻率比結尾高多少（比例，撞得越重越明顯）。
        /// </summary>
        public static double[] Impact(SynthRandom rng, double seconds, double attack, (double freq, double amp, double tau)[] modes,
            (double center, double q, double amp, double tau)[] noises, double pitchDrop = 0.0)
        {
            int n = Frames(seconds);
            var result = new double[n];
            foreach ((double freq, double amp, double tau) in modes)
            {
                double phase = rng.NextDouble() * TwoPi;
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / SampleRate;
                    double f = freq * (1.0 + pitchDrop * Math.Exp(-t / 0.02));
                    phase += TwoPi * f / SampleRate;
                    result[i] += amp * Strike(t, attack, tau) * Math.Sin(phase);
                }
            }
            foreach ((double center, double q, double amp, double tau) in noises)
            {
                Biquad bp = Biquad.BandPass(center, q);
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / SampleRate;
                    result[i] += amp * Strike(t, Math.Min(attack, 0.002), tau) * bp.Process(rng.Bipolar());
                }
            }
            return result;
        }

        // ---- 音色（提示音）----

        /// <summary>
        /// 一個有音高的音：基音＋幾個泛音（倍率、振幅、時間常數），每個泛音各自衰減（高的衰減快，像敲擊樂器）。
        /// attack 秒的餘弦起音，最後 0.01 秒淡出到 0。
        /// </summary>
        public static double[] Tone(double frequency, double seconds, double attack, (double ratio, double amp, double tau)[] partials)
        {
            int n = Frames(seconds);
            var result = new double[n];
            foreach ((double ratio, double amp, double tau) in partials)
            {
                double f = frequency * ratio;
                if (f >= SampleRate * 0.45) continue;
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / SampleRate;
                    result[i] += amp * Strike(t, attack, tau) * Math.Sin(TwoPi * f * t);
                }
            }
            FadeOut(result, 1, Frames(0.01));
            return result;
        }

        /// <summary>
        /// 頻率調變（FM）的音：載波（音高 frequency）的相位被調變波（頻率 × ratio）推動，調變的深度（index）從 indexStart 指數衰減到 indexEnd
        /// （時間常數 indexTau）。index 大時泛音多（敲下去那一瞬間亮、金屬或玻璃的感覺），衰減之後只剩接近正弦的音，像真的敲擊樂器。
        /// ratio 是整數時泛音是諧和的（木琴、玻璃），不是整數時是不諧和的（鐘）。
        /// </summary>
        public static double[] FmTone(double frequency, double ratio, double indexStart, double indexEnd, double indexTau,
            double seconds, double attack, double tau)
        {
            int n = Frames(seconds);
            var result = new double[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SampleRate;
                double index = indexEnd + (indexStart - indexEnd) * Math.Exp(-t / indexTau);
                double modulator = Math.Sin(TwoPi * frequency * ratio * t);
                result[i] = Strike(t, attack, tau) * Math.Sin(TwoPi * frequency * t + index * modulator);
            }
            FadeOut(result, 1, Frames(0.01));
            return result;
        }

        /// <summary>簡單的殘響（提示音用）：4 條並聯的梳狀濾波器（迴授裡有低通，高頻散得快）＋2 個串聯的全通。</summary>
        public static double[] Reverb(double[] dry, double rt60, double wet, double damping, double tailSeconds)
        {
            int n = dry.Length + Frames(tailSeconds);
            var output = new double[n];
            int[] combDelays = { Frames(0.0297), Frames(0.0371), Frames(0.0411), Frames(0.0437) };
            int[] allpassDelays = { Frames(0.0050), Frames(0.0017) };
            var combs = new double[combDelays.Length][];
            var combIndex = new int[combDelays.Length];
            var combFilter = new double[combDelays.Length];
            var combGain = new double[combDelays.Length];
            for (int k = 0; k < combDelays.Length; k++)
            {
                combs[k] = new double[combDelays[k]];
                combGain[k] = Math.Pow(10.0, -3.0 * combDelays[k] / (rt60 * SampleRate));
            }
            var allpasses = new double[allpassDelays.Length][];
            var allpassIndex = new int[allpassDelays.Length];
            for (int k = 0; k < allpassDelays.Length; k++) allpasses[k] = new double[allpassDelays[k]];

            for (int i = 0; i < n; i++)
            {
                double x = i < dry.Length ? dry[i] : 0.0;
                double sum = 0.0;
                for (int k = 0; k < combs.Length; k++)
                {
                    double[] line = combs[k];
                    double y = line[combIndex[k]];
                    combFilter[k] = y * (1.0 - damping) + combFilter[k] * damping;
                    line[combIndex[k]] = x + combFilter[k] * combGain[k];
                    combIndex[k] = (combIndex[k] + 1) % line.Length;
                    sum += y;
                }
                double s = sum * 0.25;
                for (int k = 0; k < allpasses.Length; k++)
                {
                    // Schroeder 全通：v = x + g·v[n−D]；y = −g·v + v[n−D]
                    double[] line = allpasses[k];
                    double buffered = line[allpassIndex[k]];
                    double v = s + 0.6 * buffered;
                    double y = -0.6 * v + buffered;
                    line[allpassIndex[k]] = v;
                    allpassIndex[k] = (allpassIndex[k] + 1) % line.Length;
                    s = y;
                }
                output[i] = x + s * wet;
            }
            return output;
        }
    }

    /// <summary>
    /// 固定種子的亂數（PCG32，O'Neill 2014）。不用 System.Random（不同的執行環境實作可能不一樣），
    /// 也不用字串的 GetHashCode（.NET 每次執行都不一樣）：種子由 id 的 FNV-1a 雜湊決定。
    /// </summary>
    public sealed class SynthRandom
    {
        ulong _state;
        readonly ulong _increment;

        public SynthRandom(ulong seed, ulong stream = 0xDA3E39CB94B95BDBUL)
        {
            _state = 0UL;
            _increment = (stream << 1) | 1UL;
            NextUInt();
            _state += seed;
            NextUInt();
        }

        /// <summary>這個聲音、這個變化、這一層的亂數（同樣的三個值永遠得到同樣的序列）。</summary>
        public static SynthRandom For(string soundId, int variant, string layer)
        {
            return new SynthRandom(Hash(soundId + "#" + variant + "#" + layer));
        }

        /// <summary>FNV-1a（64 位元），逐個 UTF-16 字元算。</summary>
        public static ulong Hash(string text)
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in text)
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }
            return hash;
        }

        public uint NextUInt()
        {
            ulong old = _state;
            _state = unchecked(old * 6364136223846793005UL + _increment);
            uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
            int rotation = (int)(old >> 59);
            return (xorshifted >> rotation) | (xorshifted << ((-rotation) & 31));
        }

        /// <summary>[0, 1)。</summary>
        public double NextDouble() => NextUInt() * (1.0 / 4294967296.0);

        public double Range(double min, double max) => min + (max - min) * NextDouble();

        /// <summary>[-1, 1) 的均勻分布（白雜訊）。</summary>
        public double Bipolar() => NextDouble() * 2.0 - 1.0;

        /// <summary>常態分布（Box–Muller）。</summary>
        public double Gaussian()
        {
            double u1 = 1.0 - NextDouble();
            double u2 = NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(Synth.TwoPi * u2);
        }

        /// <summary>1 ± amount 之間的隨機倍率（輕微的隨機變化）。</summary>
        public double Vary(double amount) => 1.0 + Bipolar() * amount;
    }

    /// <summary>
    /// 雙二階濾波器（RBJ Audio EQ Cookbook）：低通、高通、帶通（峰值 0 dB）。轉置直接 II 型，係數可以邊跑邊改（慢慢掃頻用）。
    /// </summary>
    public sealed class Biquad
    {
        double _b0, _b1, _b2, _a1, _a2;
        double _z1, _z2;

        public static Biquad LowPass(double frequency, double q)
        {
            var f = new Biquad();
            f.SetLowPass(frequency, q);
            return f;
        }

        public static Biquad HighPass(double frequency, double q)
        {
            var f = new Biquad();
            f.SetHighPass(frequency, q);
            return f;
        }

        public static Biquad BandPass(double frequency, double q)
        {
            var f = new Biquad();
            f.SetBandPass(frequency, q);
            return f;
        }

        public void SetLowPass(double frequency, double q)
        {
            Prepare(frequency, q, out double cos, out double alpha);
            Set((1.0 - cos) / 2.0, 1.0 - cos, (1.0 - cos) / 2.0, 1.0 + alpha, -2.0 * cos, 1.0 - alpha);
        }

        public void SetHighPass(double frequency, double q)
        {
            Prepare(frequency, q, out double cos, out double alpha);
            Set((1.0 + cos) / 2.0, -(1.0 + cos), (1.0 + cos) / 2.0, 1.0 + alpha, -2.0 * cos, 1.0 - alpha);
        }

        public void SetBandPass(double frequency, double q)
        {
            Prepare(frequency, q, out double cos, out double alpha);
            Set(alpha, 0.0, -alpha, 1.0 + alpha, -2.0 * cos, 1.0 - alpha);
        }

        static void Prepare(double frequency, double q, out double cos, out double alpha)
        {
            double f = Math.Min(Math.Max(frequency, 5.0), Synth.SampleRate * 0.49);
            double w0 = Synth.TwoPi * f / Synth.SampleRate;
            cos = Math.Cos(w0);
            alpha = Math.Sin(w0) / (2.0 * q);
        }

        void Set(double b0, double b1, double b2, double a0, double a1, double a2)
        {
            _b0 = b0 / a0;
            _b1 = b1 / a0;
            _b2 = b2 / a0;
            _a1 = a1 / a0;
            _a2 = a2 / a0;
        }

        public double Process(double x)
        {
            double y = _b0 * x + _z1;
            _z1 = _b1 * x - _a1 * y + _z2;
            _z2 = _b2 * x - _a2 * y;
            return y;
        }
    }

    /// <summary>
    /// 振盪器：正弦、鋸齒、方波。頻率可以每個取樣改（滑音、顫音）。鋸齒和方波的跳變用 PolyBLEP 修圓，
    /// 去掉超過取樣率一半的泛音摺回來的混疊（不然高一點的音會有刺耳、不和諧的雜音）。輸出大約在 −1…1。
    /// </summary>
    public sealed class Oscillator
    {
        public enum Shape { Sine, Saw, Square }

        readonly Shape _shape;
        readonly double _duty;
        double _phase;

        /// <param name="startPhase">開始的相位（0–1，一個週期）。</param>
        /// <param name="duty">方波「高」的那一段占一個週期的比例（0.5 是對稱的方波）。</param>
        public Oscillator(Shape shape, double startPhase = 0.0, double duty = 0.5)
        {
            _shape = shape;
            _phase = startPhase - Math.Floor(startPhase);
            _duty = Math.Min(0.95, Math.Max(0.05, duty));
        }

        /// <summary>這一個取樣的值，然後相位往前走 frequency / 取樣率。</summary>
        public double Next(double frequency)
        {
            double dt = Math.Min(0.5, Math.Max(0.0, frequency / Synth.SampleRate));
            double t = _phase;
            double value;
            switch (_shape)
            {
                case Shape.Saw:
                    value = 2.0 * t - 1.0 - PolyBlep(t, dt);
                    break;
                case Shape.Square:
                    value = (t < _duty ? 1.0 : -1.0) + PolyBlep(t, dt) - PolyBlep(Wrap(t - _duty), dt);
                    break;
                default:
                    value = Math.Sin(Synth.TwoPi * t);
                    break;
            }
            _phase = Wrap(_phase + dt);
            return value;
        }

        static double Wrap(double x) => x - Math.Floor(x);

        /// <summary>PolyBLEP：在跳變前後各一個取樣的範圍裡，用二次多項式把階梯修圓（Välimäki 等人的做法）。</summary>
        static double PolyBlep(double t, double dt)
        {
            if (dt <= 0.0) return 0.0;
            if (t < dt)
            {
                t /= dt;
                return t + t - t * t - 1.0;
            }
            if (t > 1.0 - dt)
            {
                t = (t - 1.0) / dt;
                return t * t + t + t + 1.0;
            }
            return 0.0;
        }
    }

    /// <summary>粉紅雜訊（每倍頻程能量一樣；Paul Kellet 的濾波器組）。</summary>
    public sealed class PinkNoise
    {
        readonly SynthRandom _rng;
        double _b0, _b1, _b2, _b3, _b4, _b5, _b6;

        public PinkNoise(SynthRandom rng)
        {
            _rng = rng;
        }

        public double Next()
        {
            double white = _rng.Bipolar();
            _b0 = 0.99886 * _b0 + white * 0.0555179;
            _b1 = 0.99332 * _b1 + white * 0.0750759;
            _b2 = 0.96900 * _b2 + white * 0.1538520;
            _b3 = 0.86650 * _b3 + white * 0.3104856;
            _b4 = 0.55000 * _b4 + white * 0.5329522;
            _b5 = -0.7616 * _b5 - white * 0.0168980;
            double pink = _b0 + _b1 + _b2 + _b3 + _b4 + _b5 + _b6 + white * 0.5362;
            _b6 = white * 0.115926;
            return pink * 0.11;
        }
    }

    /// <summary>棕色雜訊（低頻多，像遠方的隆隆聲）：白雜訊積分、帶一點洩漏，不會飄走。</summary>
    public sealed class BrownNoise
    {
        readonly SynthRandom _rng;
        double _value;

        public BrownNoise(SynthRandom rng)
        {
            _rng = rng;
        }

        public double Next()
        {
            _value = 0.996 * _value + 0.06 * _rng.Bipolar();
            return _value;
        }
    }

    /// <summary>
    /// 平滑的隨機變化（給音量、音色慢慢晃動用）：每 1/rate 秒取一個新的隨機值，中間用餘弦接起來，輸出在 [-1, 1]。
    /// </summary>
    public sealed class SmoothRandom
    {
        readonly SynthRandom _rng;
        readonly int _period;
        int _count;
        double _from;
        double _to;

        public SmoothRandom(SynthRandom rng, double rate)
        {
            _rng = rng;
            _period = Math.Max(1, (int)(Synth.SampleRate / rate));
            _from = rng.Bipolar();
            _to = rng.Bipolar();
        }

        public double Next()
        {
            if (_count >= _period)
            {
                _count = 0;
                _from = _to;
                _to = _rng.Bipolar();
            }
            double t = (double)_count / _period;
            _count++;
            return Synth.Lerp(_from, _to, Synth.RaisedCosine(t));
        }
    }
}
