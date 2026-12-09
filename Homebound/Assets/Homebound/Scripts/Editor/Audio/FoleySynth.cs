using System;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 擬音（腳步、杯碟、餐具、衣服）用的合成小工具（聲音第三輪，2026-12-10）。純 C#，和 <see cref="Synth"/> 一樣全部用固定種子的亂數。
    /// <list type="bullet">
    /// <item><see cref="Modes"/>：很多個不諧和的衰減正弦（硬的東西被敲的「材質」）。</item>
    /// <item><see cref="Burst"/>：很短的濾過的雜訊（接觸的瞬間、鞋底拍下去）。</item>
    /// <item><see cref="Grains"/>：一連串的小顆粒（Cook 的 PhISEM：碰撞照 Poisson 隨機發生，每一下給「系統能量」加一點，能量指數衰減，乘上雜訊再過共振）——
    /// 碎石、砂粒、鞋底摩擦的「一黏一滑」。</item>
    /// <item><see cref="Fabric"/>：布料的摩擦（地毯的毛、褲管）。</item>
    /// <item><see cref="Creak"/>：木頭的嘎吱（一黏一滑的脈衝串經過木板的共振）。</item>
    /// </list>
    /// </summary>
    public static class FoleySynth
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        /// <summary>
        /// 很多個不諧和的衰減正弦，頻率在 lo–hi 之間對數均勻地隨機散開：振幅 ∝ (1000/f)^ampTilt，時間常數 tau1k × (1000/f)^decayTilt（高的散得快）。
        /// attack 秒的餘弦起音（不會喀一聲）。敲擊硬的東西時很多個共振疊在一起才有「材質」，兩三個正弦會像電子音。
        /// </summary>
        public static double[] Modes(SynthRandom rng, int count, double lo, double hi, double tau1k, double attack, double seconds,
            double ampTilt = 0.3, double decayTilt = 0.5)
        {
            int n = Frames(seconds);
            var result = new double[n];
            for (int m = 0; m < count; m++)
            {
                double f = Math.Exp(rng.Range(Math.Log(lo), Math.Log(hi)));
                if (f >= Synth.SampleRate * 0.45) continue;
                double amp = rng.Range(0.4, 1.0) * Math.Pow(1000.0 / f, ampTilt);
                double decay = tau1k * Math.Pow(1000.0 / f, decayTilt) * rng.Range(0.7, 1.3);
                double phase = rng.NextDouble() * Synth.TwoPi;
                double step = Synth.TwoPi * f / Synth.SampleRate;
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / Synth.SampleRate;
                    double env = Synth.Strike(t, attack, decay);
                    if (env < 1e-6 && t > attack) break;
                    result[i] += amp * env * Math.Sin(phase + step * i);
                }
            }
            Synth.FadeOut(result, 1, Math.Min(Frames(0.004), Math.Max(1, n / 10)));
            return result;
        }

        /// <summary>幾個指定的共振（頻率、振幅、時間常數）的一下敲擊；pitchDrop：撞下去那一瞬間頻率高一點（比例）。</summary>
        public static double[] Hit(SynthRandom rng, double seconds, double attack, (double freq, double amp, double tau)[] modes, double pitchDrop = 0.0)
        {
            return Synth.Impact(rng, seconds, attack, modes, Array.Empty<(double, double, double, double)>(), pitchDrop);
        }

        /// <summary>很短的濾過的白雜訊：attack 秒起音、tau 秒指數衰減，高通 hp、低通 lp（Hz；0 = 不濾）。</summary>
        public static double[] Burst(SynthRandom rng, double seconds, double attack, double tau, double hp, double lp)
        {
            int n = Frames(seconds);
            var result = new double[n];
            Biquad h = hp > 0 ? Biquad.HighPass(hp, 0.707) : null, l = lp > 0 ? Biquad.LowPass(lp, 0.707) : null;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double x = rng.Bipolar();
                if (h != null) x = h.Process(x);
                if (l != null) x = l.Process(x);
                result[i] = x * Synth.Strike(t, attack, tau);
            }
            Synth.FadeOut(result, 1, Math.Min(Frames(0.004), Math.Max(1, n / 10)));
            return result;
        }

        /// <summary>
        /// 一連串的小顆粒（PhISEM，Cook 1997／2002）：每個取樣以 rate(t)/取樣率 的機率發生一次碰撞，碰撞時把「聲音的能量」設成（至少）這一刻的大小（0.3–1 隨機）；
        /// 能量以 grainTau 秒指數衰減，乘上白雜訊，再經過 resonances（中心頻率、Q、比例）的帶通（並聯相加）。shape(t) 是整體的包絡（0–1）。
        /// 碎石：rate 每秒幾百到幾千、grainTau 1–3 毫秒、共振 2–8 kHz；鞋底摩擦：每秒約 900、1.5 毫秒。
        /// </summary>
        public static double[] Grains(SynthRandom rng, double seconds, Func<double, double> rate, Func<double, double> shape, double grainTau,
            (double center, double q, double gain)[] resonances, double lowPass = 12000.0)
        {
            int n = Frames(seconds);
            var result = new double[n];
            var filters = new Biquad[resonances.Length];
            for (int k = 0; k < resonances.Length; k++) filters[k] = Biquad.BandPass(resonances[k].center, resonances[k].q);
            Biquad lp = Biquad.LowPass(lowPass, 0.707);
            double energy = 0.0;
            double decay = Math.Exp(-1.0 / (grainTau * Synth.SampleRate));
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                if (rng.NextDouble() < rate(t) / Synth.SampleRate) energy = Math.Max(energy, rng.Range(0.3, 1.0));
                double x = rng.Bipolar() * energy;
                energy *= decay;
                double y = 0.0;
                for (int k = 0; k < filters.Length; k++) y += resonances[k].gain * filters[k].Process(x);
                result[i] = lp.Process(y) * shape(t);
            }
            Synth.FadeOut(result, 1, Math.Min(Frames(0.004), Math.Max(1, n / 10)));
            return result;
        }

        /// <summary>
        /// 布料的摩擦（地毯的毛、褲管）：粉紅雜訊帶通 lo–hi，慢慢起來（attack 秒）、照 seconds 收掉，上面疊很淺的細碎起伏（每秒約 300 個、每個 4 毫秒）。
        /// 沒有敲擊的起音：布就是「沙——」。
        /// </summary>
        public static double[] Fabric(SynthRandom rng, double seconds, double attack, double lo, double hi)
        {
            int n = Frames(seconds);
            var result = new double[n];
            var pink = new PinkNoise(rng);
            Biquad h = Biquad.HighPass(lo, 0.6), l = Biquad.LowPass(hi, 0.6);
            double grain = 0.0, decay = Math.Exp(-1.0 / (0.004 * Synth.SampleRate));
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                if (rng.NextDouble() < 300.0 / Synth.SampleRate) grain = Math.Max(grain, rng.Range(0.2, 0.6));
                grain *= decay;
                double env = Synth.Swell(t, attack, seconds, seconds * 0.6);
                result[i] = l.Process(h.Process(pink.Next())) * env * (0.75 + grain);
            }
            return result;
        }

        /// <summary>
        /// 木頭的嘎吱：一黏一滑的脈衝串（基本週期 1/f0，每一下 ±15% 隨機、慢慢往下滑 glide 倍），經過木板的兩個共振（f0 的 2.3 倍、5.1 倍附近），
        /// 中間大、頭尾小。很少出現（腳步的四個變化裡最多一個），太常出現會像鬼屋。
        /// </summary>
        public static double[] Creak(SynthRandom rng, double seconds, double f0, double glide)
        {
            int n = Frames(seconds);
            var pulses = new double[n];
            double t = 0.0;
            while (t < seconds)
            {
                double u = t / seconds;
                double f = f0 * (1.0 - glide * u);
                int i = Frames(t);
                if (i < n) pulses[i] += rng.Range(0.6, 1.0) * Math.Sin(Math.PI * Math.Min(1.0, u * 1.2));
                t += (1.0 / f) * rng.Range(0.85, 1.15);
            }
            Biquad r1 = Biquad.BandPass(f0 * 2.3, 6.0), r2 = Biquad.BandPass(f0 * 5.1, 5.0), lp = Biquad.LowPass(3500.0, 0.707);
            var result = new double[n];
            for (int i = 0; i < n; i++) result[i] = lp.Process(r1.Process(pulses[i]) + 0.5 * r2.Process(pulses[i]));
            Synth.FadeOut(result, 1, Math.Min(Frames(0.01), n));
            return result;
        }

        /// <summary>整段一起過一個低通（二階，q）。</summary>
        public static double[] LowPass(double[] x, double hz, double q = 0.707)
        {
            Biquad f = Biquad.LowPass(hz, q);
            var y = new double[x.Length];
            for (int i = 0; i < x.Length; i++) y[i] = f.Process(x[i]);
            return y;
        }

        /// <summary>整段一起過一個高通（二階）。</summary>
        public static double[] HighPass(double[] x, double hz, double q = 0.707)
        {
            Biquad f = Biquad.HighPass(hz, q);
            var y = new double[x.Length];
            for (int i = 0; i < x.Length; i++) y[i] = f.Process(x[i]);
            return y;
        }

        /// <summary>整段一起過一個峰值等化（Hz、dB、Q）。</summary>
        public static double[] Peak(double[] x, double hz, double db, double q)
        {
            Eq f = Eq.Peak(hz, db, q);
            var y = new double[x.Length];
            for (int i = 0; i < x.Length; i++) y[i] = f.Process(x[i]);
            return y;
        }

        /// <summary>把一段的最大值調到 1（各層先各自定好大小再混）。</summary>
        public static double[] Unit(double[] x) => Synth.ScalePeak(x, 1.0);
    }
}
