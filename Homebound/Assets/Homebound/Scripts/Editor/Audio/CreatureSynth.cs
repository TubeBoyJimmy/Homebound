using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 鳥和蟲（聲音第四輪，2026-12-10）：海鳥（海邊）、樹林的鳥和秋天的蟲（山上的步道）。沒有錄音：每一聲是「有音高的聲源（脈衝串或正弦）＋共振峰＋音高的走向」，
    /// 照野外的叫聲描述做出輪廓（不模仿特定的錄音）。遊戲裡很少響、從遠處來（3D），所以這裡做的是「遠遠的一聲」：高頻收一點、帶一點空間。
    /// </summary>
    public static class CreatureSynth
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        // ===================================================================================
        // 海鳥：海貓（黑尾鷗）那種帶鼻音、像貓的「咪—啊歐」
        // ===================================================================================

        /// <summary>
        /// 一隻鷗的一串叫聲：calls 聲（每聲 0.3–0.65 秒，間隔 0.25–0.5 秒），每一聲的音高先往上、再往下掉（「咪—啊歐」）；
        /// 聲源是頻帶限制的鋸齒波（泛音多 → 鼻音、沙啞），加 30–45 Hz 的粗糙起伏和一點抖動；經過三個共振（約 1.3、2.6、4.2 kHz，帶鼻音的音色）。
        /// 最後整體 4 kHz 以上收一點（遠）、加一點點空間。回傳單聲道。
        /// </summary>
        public static double[] Gull(SynthRandom rng, int calls, double f0, double hoarse)
        {
            var output = new List<double>();
            double total = 0.15;
            var callStarts = new List<(double at, double len, double peak, double end, double amp)>();
            for (int c = 0; c < calls; c++)
            {
                double len = rng.Range(0.3, 0.65) * (c == calls - 1 ? 1.15 : 1.0);
                callStarts.Add((total, len, rng.Range(1.12, 1.3), rng.Range(0.62, 0.8), (c == 0 ? 1.0 : rng.Range(0.75, 1.0))));
                total += len + rng.Range(0.22, 0.5);
            }
            total += 0.6;
            int n = Frames(total);
            var x = new double[n];
            foreach ((double at, double len, double peak, double end, double amp) in callStarts)
            {
                var saw = new Oscillator(Oscillator.Shape.Saw, rng.NextDouble());
                var jitter = new SmoothRandom(rng, 25.0);
                var rasp = new SmoothRandom(rng, rng.Range(30.0, 45.0));
                int m = Frames(len);
                var call = new double[m];
                double f = f0 * rng.Vary(0.05);
                double crest = rng.Range(0.2, 0.32);
                for (int i = 0; i < m; i++)
                {
                    double u = (double)i / m;
                    // 音高：0.85 → peak（30%）→ end（結尾）
                    double contour = u < 0.3 ? Synth.Lerp(0.86, peak, Synth.Smoothstep(0.0, 0.3, u)) : Synth.Lerp(peak, end, Synth.Smoothstep(0.3, 1.0, u));
                    double pitch = f * contour * (1.0 + 0.012 * jitter.Next());
                    // 音量：很快起來（帶一點氣聲）、在前 20–30% 最大，之後一路往下（「啊—歐」的尾巴變小），最後 60 毫秒收掉
                    double shape = u < crest ? Synth.Smoothstep(0.0, crest, u) : 1.0 - 0.62 * Synth.Smoothstep(crest, 1.0, u);
                    double env = Synth.Swell(u * len, 0.025, len, 0.06) * shape;
                    double r = 1.0 + hoarse * 0.45 * rasp.Next();
                    call[i] = (saw.Next(pitch) * r + 0.12 * rng.Bipolar() * (1.0 - u)) * env;
                }
                // 共振：鼻音（1.3、2.6、4.2 kHz）、低頻少一點
                double[] shaped = new double[m];
                Biquad f1 = Biquad.BandPass(1300.0 * rng.Vary(0.06), 2.2), f2 = Biquad.BandPass(2600.0 * rng.Vary(0.06), 2.6), f3 = Biquad.BandPass(4200.0, 3.0);
                Biquad hp = Biquad.HighPass(450.0, 0.707);
                for (int i = 0; i < m; i++)
                {
                    double s = hp.Process(call[i]);
                    shaped[i] = f1.Process(s) * 1.0 + f2.Process(s) * 0.7 + f3.Process(s) * 0.3 + s * 0.08;
                }
                Synth.Add(x, shaped, Frames(at), amp);
            }
            // 遠：4 kHz 以上收一點。空間交給遊戲裡海邊的殘響（3D 的聲音會經過它）；這裡只留很少（不然殘響的共振會在尾巴留下一條一條的音）
            x = FoleySynth.LowPass(x, 5500.0);
            double[] wet = Synth.Reverb(x, 0.5, 0.06, 0.5, 0.0);
            Array.Resize(ref wet, n);
            return wet;
        }

        // ===================================================================================
        // 樹林的鳥（郊山、秋天的下午）：鵯（ピーヨ）、山雀（ツピー）、遠處的烏鴉
        // ===================================================================================

        /// <summary>
        /// 鵯那種響亮的「ピーヨ」：兩段口哨（先高、短，再往下滑的長一點），2.5–4 kHz，有很快的顫動（每秒約 40 次、深 4%）。
        /// </summary>
        public static double[] Bulbul(SynthRandom rng)
        {
            int n = Frames(1.6);
            var x = new double[n];
            double t0 = 0.05;
            int notes = rng.NextDouble() < 0.5 ? 2 : 3;
            for (int k = 0; k < notes; k++)
            {
                double len = k == notes - 1 ? rng.Range(0.32, 0.45) : rng.Range(0.12, 0.2);
                double fStart = k == notes - 1 ? rng.Range(3400.0, 3900.0) : rng.Range(3000.0, 3600.0);
                double fEnd = k == notes - 1 ? fStart * rng.Range(0.68, 0.78) : fStart * rng.Range(1.05, 1.15);
                double phase = 0.0;
                var vib = new SmoothRandom(rng, 40.0);
                for (int i = 0; i < Frames(len); i++)
                {
                    double u = (double)i / Frames(len);
                    double f = Synth.Lerp(fStart, fEnd, u * u) * (1.0 + 0.04 * vib.Next());
                    phase += Synth.TwoPi * f / Synth.SampleRate;
                    double env = Synth.Swell(u * len, 0.015, len, 0.05);
                    int j = Frames(t0) + i;
                    if (j < n) x[j] += env * (Math.Sin(phase) + 0.18 * Math.Sin(2.0 * phase));
                }
                t0 += len + rng.Range(0.04, 0.09);
            }
            return Distant(x, 4200.0, 1.4);
        }

        /// <summary>山雀的「ツピー ツピー」：每組一個很短的高音（5–6 kHz、40 毫秒）接一個低一點的長音（3.3–3.8 kHz、0.16 秒），重複 2–3 組。</summary>
        public static double[] Tit(SynthRandom rng)
        {
            int n = Frames(1.8);
            var x = new double[n];
            double t0 = 0.05;
            int pairs = rng.NextDouble() < 0.5 ? 2 : 3;
            double hi = rng.Range(5000.0, 6000.0), lo = rng.Range(3300.0, 3800.0);
            for (int k = 0; k < pairs; k++)
            {
                AddWhistle(x, t0, 0.045, hi, hi * 0.95, 0.8);
                AddWhistle(x, t0 + 0.07, rng.Range(0.14, 0.18), lo * 1.02, lo, 1.0);
                t0 += rng.Range(0.34, 0.42);
            }
            return Distant(x, 6500.0, 1.2);
        }

        /// <summary>遠處的烏鴉：沙啞的「嘎」（1–1.4 kHz 的脈衝串、很多泛音、粗糙），一到三聲。</summary>
        public static double[] Crow(SynthRandom rng)
        {
            int calls = 1 + (int)(rng.NextDouble() * 3);
            int n = Frames(0.3 + calls * 0.62);
            var x = new double[n];
            double t0 = 0.05;
            for (int c = 0; c < calls; c++)
            {
                double len = rng.Range(0.28, 0.4);
                var saw = new Oscillator(Oscillator.Shape.Saw, rng.NextDouble());
                var rasp = new SmoothRandom(rng, 70.0);
                double f = rng.Range(480.0, 620.0);
                Biquad f1 = Biquad.BandPass(1200.0, 1.8), f2 = Biquad.BandPass(2300.0, 2.0);
                for (int i = 0; i < Frames(len); i++)
                {
                    double u = (double)i / Frames(len);
                    double pitch = f * (1.0 - 0.12 * u);
                    double s = saw.Next(pitch) * (1.0 + 0.6 * rasp.Next()) * Synth.Swell(u * len, 0.02, len, 0.12);
                    int j = Frames(t0) + i;
                    if (j < n) x[j] += f1.Process(s) + 0.6 * f2.Process(s);
                }
                t0 += len + rng.Range(0.2, 0.32);
            }
            return Distant(x, 3000.0, 1.6);
        }

        static void AddWhistle(double[] x, double at, double len, double f0, double f1, double amp)
        {
            double phase = 0.0;
            int m = Frames(len);
            for (int i = 0; i < m; i++)
            {
                double u = (double)i / m;
                double f = Synth.Lerp(f0, f1, u);
                phase += Synth.TwoPi * f / Synth.SampleRate;
                int j = Frames(at) + i;
                if (j < x.Length) x[j] += amp * Synth.Swell(u * len, 0.008, len, 0.02) * Math.Sin(phase);
            }
        }

        /// <summary>從遠處的樹上來：低通、樹林裡的殘響（樹幹散回來的，比較長、比較稀）。</summary>
        static double[] Distant(double[] x, double lowPass, double rt60)
        {
            x = FoleySynth.LowPass(FoleySynth.HighPass(x, 900.0), lowPass);
            double[] wet = Synth.Reverb(x, rt60, 0.35, 0.45, 0.0);
            Array.Resize(ref wet, x.Length);
            return wet;
        }

        // ===================================================================================
        // 秋天的蟲（很輕、很稀）
        // ===================================================================================

        /// <summary>
        /// 一隻蟋蟀斷斷續續的「コロコロリー」：4.2–4.8 kHz 的載波，每秒約 30 個脈衝的顫音（一段 0.4–0.9 秒）、段和段之間停 0.6–2 秒。
        /// 畫在環上（into 的 start 起 seconds 秒），level 是振幅。
        /// </summary>
        public static void Cricket(double[] into, SynthRandom rng, double start, double seconds, double level)
        {
            double f = rng.Range(4200.0, 4800.0);
            double t = 0.0;
            int len = into.Length;
            while (t < seconds)
            {
                double phrase = rng.Range(0.4, 0.9);
                double pulse = rng.Range(28.0, 34.0);
                for (int i = 0; i < Frames(phrase); i++)
                {
                    double tt = (double)i / Synth.SampleRate;
                    double gate = Math.Max(0.0, Math.Sin(Math.PI * ((tt * pulse) % 1.0)));
                    double env = Synth.Swell(tt, 0.04, phrase, 0.12) * gate * gate;
                    int j = (Frames(start + t) + i) % len;
                    if (j < 0) j += len;
                    into[j] += level * env * Math.Sin(Synth.TwoPi * f * tt);
                }
                t += phrase + rng.Range(0.6, 2.0);
            }
        }
    }
}
