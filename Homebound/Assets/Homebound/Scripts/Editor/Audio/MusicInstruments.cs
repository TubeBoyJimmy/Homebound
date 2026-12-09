using System;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 音樂用的合成樂器：每個函式算出一個音（從音頭到放開之後的尾音），單聲道或左右兩聲道。純 C#、固定種子。
    /// <list type="bullet">
    /// <item>防混疊：頻率調變（FM）的旁波帶、加法合成的泛音都先算「最高的明顯成分」，超過 0.42×取樣率的就降低調變深度或不加
    /// （2026-12-09 量過：音效裡的 FM 混疊在 -126 dB 以下；音樂裡音域比較高，照規則擋住）。鋸齒波用 PolyBLEP。</item>
    /// <item>每個音的結尾最後幾毫秒淡出：緩衝區的長度不會切斷還在響的聲音（不會「喀」一聲）。</item>
    /// </list>
    /// </summary>
    public static class Instruments
    {
        static int Frames(double seconds) => Synth.Frames(seconds);
        static double Clamp(double x, double lo, double hi) => x < lo ? lo : x > hi ? hi : x;
        const double Nyquist = Synth.SampleRate * 0.42;

        static double Attack(double t, double seconds) => t >= seconds ? 1.0 : Synth.RaisedCosine(t / seconds);

        /// <summary>放開之後的衰減（noteOff 秒之後，時間常數 release 秒）。</summary>
        static double Release(double t, double noteOff, double release) => t <= noteOff ? 1.0 : Math.Exp(-(t - noteOff) / release);

        // =====================================================================================
        // 電鋼琴（Rhodes 的感覺）
        // =====================================================================================

        /// <summary>
        /// 電鋼琴：調變比 1 的 FM（音頭亮、慢慢變圓：琴槌敲音叉的「身體」）＋調變比 14 的 FM（音頭一瞬間的「叮」，13、15 倍的泛音）。
        /// 力度越大調變越深（越亮、越有「咬」的感覺）；低的音衰減慢、高的快；放開之後很快收掉（制音器）。
        /// 顫音（左右的晃動）在聲部的總線上做（整個樂器一起晃，像 Suitcase 的立體聲顫音）。
        /// </summary>
        public static double[] ElectricPiano(double freq, double seconds, double vel, SynthRandom rng)
        {
            const double release = 0.10;
            double decay = Clamp(2.4 * Math.Pow(220.0 / freq, 0.5), 0.7, 5.0);
            int n = Frames(seconds + release * 7);
            var y = new double[n];
            double f = freq * (1.0 + rng.Range(-0.0008, 0.0008));
            double w = Synth.TwoPi * f / Synth.SampleRate;
            double velShape = Math.Pow(vel, 1.3);
            double bright = Clamp(Math.Pow(330.0 / f, 0.35), 0.5, 1.4);
            // 「叮」：最高的明顯旁波帶約 (1 + 2×調變比) 倍（深度 ~1）。超過上限就改用調變比 7，再不行就不加
            double tineRatio = f * 29.0 < Nyquist ? 14.0 : f * 15.0 < Nyquist ? 7.0 : 0.0;
            double tineAmp = 0.30 * vel;
            double startPhase = rng.NextDouble() * 0.2;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double phase = w * i + startPhase;
                double env = Attack(t, 0.003) * Math.Exp(-t / decay) * Release(t, seconds, release);
                double index = (0.25 + 1.6 * velShape * bright) * Math.Exp(-t / 0.22) + 0.12 * bright;
                double s = Math.Sin(phase + index * Math.Sin(phase));
                if (tineRatio > 0.0 && t < 1.5)
                {
                    double ti = 1.1 * vel * Math.Exp(-t / 0.035);
                    s += tineAmp * Math.Exp(-t / 0.5) * Math.Sin(phase + ti * Math.Sin(phase * tineRatio));
                }
                y[i] = env * s;
            }
            Synth.FadeOut(y, 1, Frames(0.005));
            return y;
        }

        // =====================================================================================
        // 柔的鋼琴（毛氈的感覺）
        // =====================================================================================

        /// <summary>
        /// 柔音的鋼琴：加法合成，10 個泛音（有一點點不諧和：越高的泛音越偏高，像真的琴弦），每個泛音兩根弦、差一點點音分（慢慢拍動）；
        /// 高的泛音衰減快、力度小的時候少（毛氈的琴槌）。用旋轉的相量算正弦（很省）。
        /// </summary>
        public static double[] SoftPiano(double freq, double seconds, double vel, SynthRandom rng)
        {
            const double release = 0.18;
            double decay0 = Clamp(4.0 * Math.Pow(261.6 / freq, 0.6), 1.2, 9.0);
            int n = Frames(seconds + release * 7);
            var y = new double[n];
            double b = 0.00018 * Math.Pow(freq / 261.6, 1.0);
            double cutoff = 800.0 + 2600.0 * vel;
            for (int k = 1; k <= 10; k++)
            {
                double fk = k * freq * Math.Sqrt(1.0 + b * k * k);
                if (fk > Nyquist) break;
                double amp = Math.Pow(vel, 0.35 + 0.1 * k) / Math.Pow(k, 1.4) / (1.0 + Math.Pow(fk / cutoff, 2.0));
                double tau = decay0 / (1.0 + 0.5 * (k - 1));
                for (int s = -1; s <= 1; s += 2)
                {
                    double fs = fk * (1.0 + s * 0.00035 * rng.Range(0.6, 1.4));
                    double w = Synth.TwoPi * fs / Synth.SampleRate;
                    double c = Math.Cos(w), sn = Math.Sin(w);
                    double ph = rng.NextDouble() * Synth.TwoPi;
                    double x = Math.Cos(ph), z = Math.Sin(ph);
                    double decayPer = Math.Exp(-1.0 / (tau * Synth.SampleRate));
                    double level = 0.5 * amp;
                    for (int i = 0; i < n; i++)
                    {
                        double t = (double)i / Synth.SampleRate;
                        double env = Attack(t, 0.004) * level * Release(t, seconds, release);
                        y[i] += env * z;
                        level *= decayPer;
                        double nx = x * c - z * sn;
                        z = x * sn + z * c;
                        x = nx;
                        if (level < 1e-7) break;
                    }
                }
            }
            // 琴槌碰到弦的一點點「咚」（低通的雜訊）
            Biquad lp = Biquad.LowPass(Math.Min(2500.0, freq * 4.0), 0.7);
            for (int i = 0; i < Math.Min(n, Frames(0.012)); i++)
            {
                double t = (double)i / Synth.SampleRate;
                y[i] += 0.03 * vel * lp.Process(rng.Bipolar()) * Synth.Strike(t, 0.0008, 0.003);
            }
            Synth.FadeOut(y, 1, Frames(0.005));
            return y;
        }

        // =====================================================================================
        // 低音
        // =====================================================================================

        /// <summary>
        /// 木貝斯（撥弦）：基音＋2、3、4 倍泛音（高的散得快），兩段的衰減（撥下去的「彈」很快、之後的長音慢），
        /// 音頭從低 22 音分滑到準的音（手指壓弦、弦被拉了一下），加一點低通的雜訊（「噗」的撥弦聲）和很小的手指摩擦聲。
        /// </summary>
        public static double[] UprightBass(double freq, double seconds, double vel, SynthRandom rng)
        {
            const double release = 0.06;
            double tau = Clamp(1.4 * Math.Pow(55.0 / freq, 0.3), 0.6, 2.2);
            int n = Frames(seconds + release * 7);
            var y = new double[n];
            double phase = rng.NextDouble() * 0.3;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double f = freq * Math.Pow(2.0, -0.22 / 12.0 * Math.Exp(-t / 0.03));
                phase += Synth.TwoPi * f / Synth.SampleRate;
                double env = Attack(t, 0.006) * (0.45 * Math.Exp(-t / 0.15) + 0.55 * Math.Exp(-t / tau)) * Release(t, seconds, release);
                double h = Math.Sin(phase) + 0.32 * Math.Exp(-t / 0.45) * Math.Sin(2.0 * phase + 0.3)
                    + 0.16 * Math.Exp(-t / 0.25) * Math.Sin(3.0 * phase + 0.9) + 0.06 * Math.Exp(-t / 0.15) * Math.Sin(4.0 * phase + 1.7);
                y[i] = env * h * (0.6 + 0.4 * vel);
            }
            Biquad thump = Biquad.LowPass(280.0, 0.7), finger = Biquad.BandPass(1200.0, 1.0);
            for (int i = 0; i < Math.Min(n, Frames(0.05)); i++)
            {
                double t = (double)i / Synth.SampleRate;
                double noise = rng.Bipolar();
                y[i] += 0.35 * vel * thump.Process(noise) * Synth.Strike(t, 0.002, 0.012)
                      + 0.04 * vel * finger.Process(noise) * Synth.Strike(t, 0.001, 0.006);
            }
            Synth.FadeOut(y, 1, Frames(0.005));
            return y;
        }

        /// <summary>
        /// 圓的電貝斯（LoFi、Bossa Nova 用）：1–8 倍泛音（1/k），用一個「柔的低通」的權重（cutoff 以上很快變小）；
        /// 音頭滑 8 音分、8 毫秒的起音、慢慢衰減到一半左右。
        /// </summary>
        public static double[] RoundBass(double freq, double seconds, double vel, SynthRandom rng, double cutoff, double attack = 0.008)
        {
            const double release = 0.07;
            int n = Frames(seconds + release * 7);
            var y = new double[n];
            var amps = new double[9];
            for (int k = 1; k <= 8; k++)
            {
                double fk = k * freq;
                amps[k] = fk > Nyquist ? 0.0 : 1.0 / k / (1.0 + Math.Pow(fk / cutoff, 4.0));
            }
            double phase = rng.NextDouble() * 0.3;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double f = freq * Math.Pow(2.0, -0.08 / 12.0 * Math.Exp(-t / 0.02));
                phase += Synth.TwoPi * f / Synth.SampleRate;
                double env = Attack(t, attack) * (0.35 * Math.Exp(-t / 0.25) + 0.65 * Math.Exp(-t / 3.0)) * Release(t, seconds, release);
                double h = 0.0;
                for (int k = 1; k <= 8; k++)
                    if (amps[k] > 0.0) h += amps[k] * Math.Sin(k * phase + k * 0.4);
                y[i] = env * h * (0.65 + 0.35 * vel);
            }
            Synth.FadeOut(y, 1, Frames(0.005));
            return y;
        }

        // =====================================================================================
        // 鼓、打擊樂
        // =====================================================================================

        public enum KickKind { Feather, Lofi, Soft }

        /// <summary>大鼓：正弦，頻率從高往下掃（鼓皮被打下去的那一瞬間比較緊），音量很快衰減；LoFi 的多一點「喀」。</summary>
        public static double[] Kick(double vel, SynthRandom rng, KickKind kind)
        {
            double f0, f1, tp, ta, click;
            switch (kind)
            {
                case KickKind.Feather: f0 = 85; f1 = 52; tp = 0.025; ta = 0.20; click = 0.0; break;
                case KickKind.Lofi: f0 = 150; f1 = 48; tp = 0.035; ta = 0.28; click = 0.10; break;
                default: f0 = 110; f1 = 55; tp = 0.03; ta = 0.18; click = 0.03; break;
            }
            int n = Frames(0.7);
            var y = new double[n];
            double phase = 0.0;
            Biquad hp = Biquad.HighPass(2500.0, 0.7);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double f = f1 + (f0 - f1) * Math.Exp(-t / tp);
                phase += Synth.TwoPi * f / Synth.SampleRate;
                double env = Attack(t, 0.0015) * Math.Exp(-t / ta);
                y[i] = vel * (env * Math.Sin(phase) + click * hp.Process(rng.Bipolar()) * Synth.Strike(t, 0.0003, 0.002));
            }
            Synth.FadeOut(y, 1, Frames(0.01));
            return y;
        }

        /// <summary>小鼓（LoFi）：185／330 Hz 的鼓身＋高通、帶通的雜訊（響弦）。</summary>
        public static double[] Snare(double vel, SynthRandom rng)
        {
            int n = Frames(0.45);
            var y = new double[n];
            Biquad hp = Biquad.HighPass(900.0, 0.7), bp = Biquad.BandPass(2500.0, 0.6);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double tone = (Math.Sin(Synth.TwoPi * 185.0 * t) + 0.5 * Math.Sin(Synth.TwoPi * 330.0 * t + 0.7)) * Synth.Strike(t, 0.001, 0.07);
                double noise = bp.Process(hp.Process(rng.Bipolar())) * Synth.Strike(t, 0.001, 0.13);
                y[i] = vel * (0.45 * tone + 1.1 * noise);
            }
            Synth.FadeOut(y, 1, Frames(0.01));
            return y;
        }

        /// <summary>邊擊（鼓棒橫放敲鼓框，Bossa Nova 的「喀」）：木頭感的兩個共振＋很短的高頻雜訊。</summary>
        public static double[] Rim(double vel, SynthRandom rng)
        {
            int n = Frames(0.15);
            var y = new double[n];
            Biquad bp = Biquad.BandPass(3200.0, 1.2);
            double f1 = 520.0 * rng.Vary(0.02), f2 = 1650.0 * rng.Vary(0.02);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                y[i] = vel * (Math.Sin(Synth.TwoPi * f1 * t) * Synth.Strike(t, 0.0005, 0.03)
                    + 0.5 * Math.Sin(Synth.TwoPi * f2 * t) * Synth.Strike(t, 0.0004, 0.012)
                    + 0.6 * bp.Process(rng.Bipolar()) * Synth.Strike(t, 0.0002, 0.004));
            }
            Synth.FadeOut(y, 1, Frames(0.01));
            return y;
        }

        /// <summary>
        /// 鈸（閉合、開放、腳踩）：六個方波（PolyBLEP，不諧和的頻率，像金屬片）加高通的雜訊，兩級高通 7 kHz。
        /// 閉合 35 毫秒散掉、開放 0.25 秒、腳踩的更短更悶。
        /// </summary>
        public static double[] Hat(double vel, SynthRandom rng, int kind)
        {
            double decay = kind == Drum.HatOpen ? 0.25 : kind == Drum.HatPedal ? 0.025 : 0.035;
            int n = Frames(kind == Drum.HatOpen ? 0.9 : 0.15);
            var y = new double[n];
            double[] ratios = { 205.3, 304.4, 369.6, 522.7, 540.0, 800.0 };
            var osc = new Oscillator[ratios.Length];
            for (int k = 0; k < osc.Length; k++) osc[k] = new Oscillator(Oscillator.Shape.Square, rng.NextDouble());
            Biquad h1 = Biquad.HighPass(7000.0, 0.7), h2 = Biquad.HighPass(7000.0, 0.7), nh = Biquad.HighPass(8000.0, 0.7);
            Biquad pedalLp = Biquad.LowPass(9000.0, 0.7);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double metal = 0.0;
                for (int k = 0; k < osc.Length; k++) metal += osc[k].Next(ratios[k] * 1.6);
                double s = 0.6 * h2.Process(h1.Process(metal / 6.0)) + 0.5 * nh.Process(rng.Bipolar());
                if (kind == Drum.HatPedal) s = pedalLp.Process(s);
                y[i] = vel * s * Synth.Strike(t, 0.0005, decay);
            }
            Synth.FadeOut(y, 1, Frames(0.01));
            return y;
        }

        /// <summary>疊音鈸（用刷子或輕輕的鼓棒）：不諧和的鐘一樣的泛音（慢慢散）＋高通的雜訊（「沙——」的尾巴）。</summary>
        public static double[] Ride(double vel, SynthRandom rng, double ping)
        {
            int n = Frames(2.2);
            var y = new double[n];
            double[] ratios = { 1.0, 1.43, 2.11, 2.73, 3.37, 4.19, 5.03 };
            double f0 = 455.0 * rng.Vary(0.01);
            var phases = new double[ratios.Length];
            for (int k = 0; k < phases.Length; k++) phases[k] = rng.NextDouble() * Synth.TwoPi;
            Biquad hp = Biquad.HighPass(5000.0, 0.7), hp2 = Biquad.HighPass(3000.0, 0.7);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double bell = 0.0;
                for (int k = 0; k < ratios.Length; k++)
                    bell += Math.Sin(Synth.TwoPi * f0 * ratios[k] * t + phases[k]) / (1.0 + k * 0.6) * Math.Exp(-t / (1.4 / (1.0 + 0.25 * k)));
                double wash = hp.Process(rng.Bipolar()) * Synth.Strike(t, 0.001, 0.35);
                y[i] = vel * (ping * 0.25 * hp2.Process(bell) * Attack(t, 0.0008) + 0.55 * wash);
            }
            Synth.FadeOut(y, 1, Frames(0.02));
            return y;
        }

        /// <summary>刷子拍在小鼓上（第 2、4 拍）：帶通 2.8 kHz 的雜訊（刷毛）、很快起來、70 毫秒散掉，下面一點點鼓身的 200 Hz。</summary>
        public static double[] BrushTap(double vel, SynthRandom rng)
        {
            int n = Frames(0.35);
            var y = new double[n];
            Biquad bp = Biquad.BandPass(2800.0, 0.5), hp = Biquad.HighPass(600.0, 0.7);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                y[i] = vel * (bp.Process(hp.Process(rng.Bipolar())) * Synth.Strike(t, 0.0015, 0.07)
                    + 0.18 * Math.Sin(Synth.TwoPi * 200.0 * t) * Synth.Strike(t, 0.002, 0.03));
            }
            Synth.FadeOut(y, 1, Frames(0.01));
            return y;
        }

        /// <summary>
        /// 刷子在鼓皮上畫圈（「沙——」的長音，seconds 秒）：雜訊經過中心頻率慢慢移動的帶通（1.8 → 3.2 → 2.4 kHz，刷子轉一圈），
        /// 慢慢起來、慢慢收掉，中間有一點畫圈的起伏。
        /// </summary>
        public static double[] BrushSwish(double seconds, double vel, SynthRandom rng)
        {
            int n = Frames(seconds + 0.05);
            var y = new double[n];
            var bp = new Biquad();
            Biquad hp = Biquad.HighPass(500.0, 0.7);
            var pink = new PinkNoise(rng);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double u = Clamp(t / seconds, 0.0, 1.0);
                double center = u < 0.6 ? 1800.0 + 1400.0 * (u / 0.6) : 3200.0 - 800.0 * ((u - 0.6) / 0.4);
                if (i % 32 == 0) bp.SetBandPass(center, 0.7);
                double env = Synth.Swell(t, seconds * 0.35, seconds, seconds * 0.45) * (1.0 + 0.15 * Math.Sin(Synth.TwoPi * 2.0 * u));
                y[i] = vel * env * bp.Process(hp.Process(pink.Next() * 3.0));
            }
            return y;
        }

        /// <summary>沙鈴：帶通 6.5 kHz、高通 3 kHz 的雜訊，6 毫秒起來、40 毫秒散掉（沙粒撞到殼的那一下）。</summary>
        public static double[] Shaker(double vel, SynthRandom rng)
        {
            int n = Frames(0.16);
            var y = new double[n];
            Biquad bp = Biquad.BandPass(6500.0, 1.0), hp = Biquad.HighPass(3000.0, 0.7);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double env = t < 0.006 ? Synth.RaisedCosine(t / 0.006) : Math.Exp(-(t - 0.006) / 0.04);
                y[i] = vel * env * hp.Process(bp.Process(rng.Bipolar()));
            }
            Synth.FadeOut(y, 1, Frames(0.01));
            return y;
        }

        // =====================================================================================
        // 尼龍吉他（Karplus–Strong 撥弦）
        // =====================================================================================

        /// <summary>
        /// 尼龍吉他：Karplus–Strong 撥弦。一段延遲線（長度 = 一個週期）裡放一段濾過的雜訊（撥弦的那一下），每繞一圈經過「兩點平均」
        /// 和一個一階低通（高的泛音散得快，尼龍弦溫暖），再乘上每圈的衰減（照 T60 算）。小數的延遲用一階全通補（音準），
        /// 低通的相位延遲也算進去（不然整個會偏低）。撥弦的位置用梳狀濾波器做（離琴橋約 0.18 弦長）。
        /// 放開（seconds 秒）之後衰減變很快（手指制音），再過幾個共振的琴身（100／205／410 Hz）。
        /// </summary>
        public static double[] NylonGuitar(double freq, double seconds, double vel, SynthRandom rng)
        {
            double sr = Synth.SampleRate;
            double period = sr / freq;
            double lpCoef = 0.18 + 0.20 * (1.0 - vel);           // 迴圈裡的低通（越輕越暗）
            double w = Synth.TwoPi * freq / sr;
            // 一階低通 y = (1-b)x + b y[n-1] 在基頻的相位延遲（取樣數）
            double lpDelay = Math.Atan2(lpCoef * Math.Sin(w), 1.0 - lpCoef * Math.Cos(w)) / w;
            int delay = (int)Math.Floor(period - 0.5 - lpDelay - 0.5);
            double frac = period - 0.5 - lpDelay - delay;      // 0.5–1.5：一階全通的延遲
            double apCoef = (1.0 - frac) / (1.0 + frac);
            double t60 = Clamp(3.6 * Math.Pow(110.0 / freq, 0.5), 1.2, 4.5);
            double rho = Math.Pow(10.0, -3.0 / (t60 * freq));
            double rhoOff = Math.Pow(10.0, -3.0 / (0.09 * freq));
            int total = Frames(seconds + 0.6);
            var line = new double[delay + 2];
            // 撥弦：一個週期長的雜訊，一階低通（力度越小越暗）＋撥弦位置的梳狀濾波
            var burst = new double[delay];
            double exLp = 0.0, exCoef = 0.55 - 0.35 * vel;
            for (int i = 0; i < delay; i++)
            {
                exLp = (1.0 - exCoef) * rng.Bipolar() + exCoef * exLp;
                burst[i] = exLp;
            }
            int pluck = Math.Max(1, (int)Math.Round(0.18 * delay));
            var excite = new double[delay];
            for (int i = 0; i < delay; i++) excite[i] = burst[i] - (i >= pluck ? burst[i - pluck] : 0.0);
            double mean = 0.0;
            foreach (double v in excite) mean += v;
            mean /= delay;
            for (int i = 0; i < delay; i++) excite[i] -= mean;
            var y = new double[total];
            int write = 0;
            double lpState = 0.0, apX1 = 0.0, apY1 = 0.0;
            int size = line.Length;
            for (int i = 0; i < total; i++)
            {
                double t = (double)i / sr;
                int r1 = (write - delay + size * 4) % size;
                int r2 = (write - delay - 1 + size * 4) % size;
                double avg = 0.5 * (line[r1] + line[r2]);
                lpState = (1.0 - lpCoef) * avg + lpCoef * lpState;
                double ap = apCoef * lpState + apX1 - apCoef * apY1;
                apX1 = lpState;
                apY1 = ap;
                double loss = t < seconds ? rho : rhoOff;
                double v = (i < delay ? excite[i] * vel : 0.0) + loss * ap;
                line[write] = v;
                write = (write + 1) % size;
                y[i] = v;
            }
            // 琴身：三個共振（加在直接的聲音上）
            Biquad b1 = Biquad.BandPass(100.0, 2.5), b2 = Biquad.BandPass(205.0, 2.5), b3 = Biquad.BandPass(410.0, 1.8);
            Biquad top = Biquad.LowPass(7000.0, 0.7);
            for (int i = 0; i < total; i++)
            {
                double x = y[i];
                y[i] = top.Process(x + 0.30 * b1.Process(x) + 0.25 * b2.Process(x) + 0.15 * b3.Process(x));
            }
            Synth.FadeOut(y, 1, Frames(0.01));
            return y;
        }

        // =====================================================================================
        // 合成墊音、玻璃、氣音的長音
        // =====================================================================================

        /// <summary>
        /// 合成墊音：好幾個微微走音的鋸齒波（PolyBLEP）疊起來，左右散開（寬），慢慢起來（attack 秒）、放開之後慢慢收（release 秒）。
        /// 每個音先過一個柔的二階低通（cutoff = brightness × 音高，鋸齒的高頻不刺）；「慢慢開合」的濾波器在聲部的總線上做。
        /// </summary>
        public static StereoBuffer Pad(double freq, double seconds, double vel, SynthRandom rng, int voices, double detuneCents,
            double attack, double release, double brightness)
        {
            int n = Frames(seconds + release * 5);
            var b = new StereoBuffer(n);
            for (int v = 0; v < voices; v++)
            {
                double spread = voices > 1 ? v / (voices - 1.0) * 2.0 - 1.0 : 0.0;
                double cents = detuneCents * spread + rng.Range(-1.5, 1.5);
                double f = freq * Math.Pow(2.0, cents / 1200.0);
                var osc = new Oscillator(Oscillator.Shape.Saw, rng.NextDouble());
                (double gl, double gr) = Synth.Pan(spread * 0.85);
                Biquad lp = Biquad.LowPass(Math.Min(Nyquist, freq * brightness), 0.6);
                double level = vel / Math.Sqrt(voices);
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / Synth.SampleRate;
                    double env = Attack(t, attack) * Release(t, seconds, release / 2.5);
                    double s = lp.Process(osc.Next(f)) * env * level;
                    b.L[i] += s * gl;
                    b.R[i] += s * gr;
                }
            }
            Synth.FadeOut(b.L, 1, Frames(0.02));
            Synth.FadeOut(b.R, 1, Frames(0.02));
            return b;
        }

        /// <summary>
        /// 很低的長音（無縫循環用）：整段 loopSeconds 秒、沒有起音也沒有放開；頻率調成「整段剛好整數個週期」。
        /// 左右是同一個頻率、相位差 0.9 弧度（有寬度；混成單聲道時音量也是固定的——左右頻率不同的話，單聲道會每幾秒抵消一次），
        /// 基音＋一點 2、3 倍泛音，音量用整數個週期的慢起伏。
        /// </summary>
        public static StereoBuffer Drone(double freq, double loopSeconds, double vel, SynthRandom rng, int swells)
        {
            int n = Frames(loopSeconds);
            var b = new StereoBuffer(n);
            double f = Math.Round(freq * loopSeconds) / loopSeconds;
            double pl = rng.NextDouble() * Synth.TwoPi, pr = pl + 0.9, ps = rng.NextDouble() * Synth.TwoPi;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double swell = 0.75 + 0.25 * Math.Sin(Synth.TwoPi * swells * t / loopSeconds + ps);
                double w = Synth.TwoPi * f * t;
                double l = Math.Sin(w + pl) + 0.18 * Math.Sin(2 * (w + pl)) + 0.05 * Math.Sin(3 * (w + pl));
                double r = Math.Sin(w + pr) + 0.18 * Math.Sin(2 * (w + pr)) + 0.05 * Math.Sin(3 * (w + pr));
                b.L[i] = vel * swell * l;
                b.R[i] = vel * swell * r;
            }
            return b;
        }

        /// <summary>
        /// 玻璃／鐘的音色（FM）：調變比 3（諧和、玻璃一樣亮）的一對，調變深度很快變淺（敲下去那一瞬間亮）；
        /// 加一對調變比 1.41（不諧和，一點點閃爍），很小聲。慢慢衰減（高的快）。旁波帶超過上限的話把深度降下來（不混疊）。
        /// </summary>
        public static double[] Glass(double freq, double seconds, double vel, SynthRandom rng)
        {
            double tau = Clamp(1.8 * Math.Pow(880.0 / freq, 0.4), 0.6, 3.2);
            int n = Frames(Math.Max(seconds, tau * 5.0));
            var y = new double[n];
            // 調變比 3：最高的明顯旁波帶約 f(1 + 3(I+1))；I 最大 1.4
            double maxIndex = Math.Max(0.0, Math.Min(1.4, (Nyquist / freq - 1.0) / 3.0 - 1.0));
            double maxIndex2 = Math.Max(0.0, Math.Min(0.6, (Nyquist / freq - 1.0) / 1.41 - 1.0));
            double p0 = rng.NextDouble() * Synth.TwoPi;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double ph = Synth.TwoPi * freq * t + p0;
                double env = Attack(t, 0.0015) * Math.Exp(-t / tau);
                double i1 = maxIndex * vel * Math.Exp(-t / 0.15) + 0.08;
                double i2 = maxIndex2 * Math.Exp(-t / 0.08);
                y[i] = env * (Math.Sin(ph + i1 * Math.Sin(3.0 * ph)) + 0.3 * Math.Sin(ph * 1.0015 + i2 * Math.Sin(1.41 * ph)));
            }
            Synth.FadeOut(y, 1, Frames(0.02));
            return y;
        }

        /// <summary>
        /// 氣音的長音（像長笛）：基音＋一點 2、3、4 倍泛音，音頭從低 15 音分滑上來，0.35 秒之後慢慢加上 5 Hz 的抖音（±11 音分）；
        /// 帶通的氣聲（吹氣的「嘶」），音頭有一小段比較多（chiff）。慢慢起來、慢慢收。
        /// </summary>
        public static double[] Breath(double freq, double seconds, double vel, SynthRandom rng, double breathiness = 1.0)
        {
            const double release = 0.16;
            int n = Frames(seconds + release * 6);
            var y = new double[n];
            double rate = 5.0 + rng.Range(-0.3, 0.3);
            double vibPhase = rng.NextDouble() * Synth.TwoPi;
            Biquad breath = Biquad.BandPass(2500.0, 0.8), breathHp = Biquad.HighPass(1000.0, 0.7);
            double phase = 0.0;
            var drift = new SmoothRandom(rng, 1.5);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double vib = 11.0 * Clamp((t - 0.35) / 0.4, 0.0, 1.0) * Math.Sin(Synth.TwoPi * rate * t + vibPhase);
                double cents = vib - 15.0 * Math.Exp(-t / 0.05) + 2.0 * drift.Next();
                double f = freq * Math.Pow(2.0, cents / 1200.0);
                phase += Synth.TwoPi * f / Synth.SampleRate;
                double swell = 1.0 + 0.08 * Math.Sin(Math.PI * Clamp(t / Math.Max(0.1, seconds), 0.0, 1.0));
                double env = Attack(t, 0.09) * swell * Release(t, seconds, release);
                double tone = Math.Sin(phase) + 0.22 * Math.Sin(2.0 * phase + 0.4) + 0.07 * Math.Sin(3.0 * phase + 1.1) + 0.025 * Math.Sin(4.0 * phase);
                double chiff = 0.10 * Synth.Strike(t, 0.004, 0.04);
                double air = breathHp.Process(breath.Process(rng.Bipolar())) * (0.06 * env + chiff) * breathiness;
                y[i] = vel * (env * tone + air);
            }
            Synth.FadeOut(y, 1, Frames(0.01));
            return y;
        }
    }
}
