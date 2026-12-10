using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 海浪（聲音第四輪，2026-12-10；海邊最重要的聲音）。不是白雜訊的起伏：每一道浪是一連串照物理排好的事件——
    /// <list type="number">
    /// <item><b>碎開</b>（湧浪在碎浪帶前緣捲起來、崩下去）：寬頻的「嘩」（0.3–0.5 秒起來，約 1 秒散掉）＋很多個氣泡同時冒出來的「啵」（Minnaert 的共振）＋大一點的浪有很低的悶響（氣泡團整個在振動：100 Hz 以下）。</item>
    /// <item><b>白浪往岸邊推</b>：碎開之後 <see cref="BreakToShoreSeconds"/> 秒，翻滾的「轟——」（寬頻、能量在 0.4–1.5 kHz，Bolin &amp; Åbom 2010 的小浪頻譜在 1 kHz 附近有一個寬的峰），
    /// 一直有亂流的起伏（每秒 4–12 次）、氣泡一直在破；越推越近，聲音慢慢變大一點。</item>
    /// <item><b>沖上沙灘</b>（溯上）：一層薄薄的水衝上斜坡的「沙——」（2–9 kHz 的嘶聲，0.1 秒衝上來、1–2 秒慢下來）。</item>
    /// <item><b>退回去</b>（回流）：水往下流、拖著沙和泡沫的「嘶——」（比較低、比較長，2.5–4.5 秒），沙粒滾動的細碎聲、泡沫一顆一顆破掉。</item>
    /// <item>主浪之間偶爾有小的碎波拍上來（風吹出來的小浪：不規則），讓節奏不會像節拍器。</item>
    /// </list>
    /// <para>
    /// <b>和畫面對得上</b>：海邊的海面（BeachSpec、海面的著色器）是週期 <see cref="SwellPeriod"/> 秒、白浪從碎浪點（離水邊 16 公尺）以 2.67 m/s 推到水邊的規則湧浪。
    /// 這裡每一道浪「白浪的前緣到水邊」的時刻排在 j × <see cref="SwellPeriod"/> + <see cref="ArrivalInFile"/> 秒；遊戲裡照海面的時間（BeachWaves.WaveTime）算從檔案的哪裡開始播
    /// （OutingAmbience），看到浪打上來的那一刻剛好聽到它。所以「間隔」照畫面固定 9 秒，每一道的大小、碎開的位置、溯上和回流的長短、亂流都不一樣；
    /// 三個音源（西、中、東）的檔長度不同（81、90、63 秒：9、10、7 道浪），疊起來的花樣 75 分鐘才會重複一次。
    /// </para>
    /// 全部畫在一個環上（事件跨過結尾的接回開頭），接縫看不出來。單聲道（3D 的音源，沿著水邊放）。
    /// </summary>
    public static class SurfSynth
    {
        /// <summary>湧浪的週期（秒）：和 BeachSpec.SwellPeriod 一樣（EditMode 測試看住）。</summary>
        public const double SwellPeriod = 9.0;
        /// <summary>碎浪點離水邊的距離（公尺）：BeachSpec.BreakDistance。</summary>
        public const double BreakDistance = 16.0;
        /// <summary>碎浪帶的波長（公尺）：BeachSpec.SwellWavelength（白浪往岸邊推的速度 = 波長 ÷ 週期 = 2.67 m/s）。</summary>
        public const double SwellWavelength = 24.0;
        /// <summary>碎開到白浪的前緣到水邊：16 ÷ (24 ÷ 9) = 6.0 秒。</summary>
        public const double BreakToShoreSeconds = BreakDistance / (SwellWavelength / SwellPeriod);
        /// <summary>第 0 道浪「白浪的前緣到水邊」在檔案的第幾秒（之後每 <see cref="SwellPeriod"/> 秒一道）。遊戲裡用它對時間。</summary>
        public const double ArrivalInFile = 6.5;

        static int Frames(double seconds) => Synth.Frames(seconds);

        /// <summary>一個音源的海浪：幾道浪、每一道的大小（序列，再各自 ±10%）、整體早晚（秒：浪頭不是完全平行岸邊，西邊早一點）。</summary>
        public sealed class Shore
        {
            public string Id;
            public double[] Sizes;
            public double Skew;
            /// <summary>小碎波每一個主浪週期幾個（平均）。</summary>
            public double Wavelets = 1.6;
        }

        /// <summary>一個音源的海浪（單聲道、無縫循環，長度 = 浪的數目 × 9 秒）。</summary>
        public static SynthClip Render(Shore shore)
        {
            int waves = shore.Sizes.Length;
            double seconds = waves * SwellPeriod;
            int length = Frames(seconds);
            var rng = SynthRandom.For(shore.Id, 0, "surf");
            var mix = new double[length];
            var hiss = new double[length]; // 溯上、回流、小碎波：高頻的層，最後另外整形
            var body = new double[length]; // 碎開、白浪：中頻的層
            var low = new double[length];  // 很低的悶響
            for (int j = 0; j < waves; j++)
            {
                double size = shore.Sizes[j] * rng.Vary(0.1);
                double arrival = j * SwellPeriod + ArrivalInFile + shore.Skew + rng.Range(-0.12, 0.12);
                Wave(rng, size, arrival, body, hiss, low);
            }
            // 小的碎波（風浪）：不規則的時間，很小的溯上＋一點泡沫
            double t = rng.Range(0.0, 3.0);
            while (t < seconds)
            {
                Wavelet(rng, t, rng.Range(0.12, 0.3), hiss);
                t += -Math.Log(1.0 - rng.NextDouble() * 0.999) * SwellPeriod / shore.Wavelets;
            }
            // 碎浪帶裡一直有的泡沫：很稀的氣泡＋很小的嘶聲（浪和浪之間不會整個安靜）
            var fizzNoise = new AmbienceKit.Band(rng, 1200.0, 8000.0);
            var fizzMod = new SmoothRandom(rng, 0.7);
            double[] fizz = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i => fizzNoise.Next() * (1.0 + 0.3 * fizzMod.Next()));
            AmbienceKit.Bubbles(hiss, rng, 0.0, seconds, tt => 60.0, tt => 0.018, 0.5, 3.0, 0.1, 0.25, 0.1);
            // 整形：中頻的層（「轟」）照小浪的頻譜（1 kHz 附近寬的峰）；高頻的層保留空氣感，但在 10 kHz 以上柔一點
            AmbienceKit.FilterLoop(body, MakeChain(Eq.Peak(950.0, 3.0, 0.8), Eq.LowShelf(200.0, -3.0), Eq.HighShelf(5000.0, -4.0)));
            AmbienceKit.FilterLoop(hiss, MakeChain(Eq.HighShelf(11000.0, -5.0)));
            AmbienceKit.FilterLoop(low, MakeChain(Biquad.LowPass(160.0, 0.707), Biquad.HighPass(28.0, 0.707)));
            double bodyRms = Synth.Rms(body), fizzRms = Synth.Rms(fizz);
            for (int i = 0; i < length; i++) mix[i] = body[i] + hiss[i] * 0.85 + low[i] + fizz[i] / Math.Max(1e-12, fizzRms) * bodyRms * 0.06;
            return AmbienceKit.FinishMono(mix, -24.0, -6.0);
        }

        static Func<double, double> MakeChain(params object[] filters)
        {
            return x =>
            {
                foreach (object f in filters)
                {
                    if (f is Biquad b) x = b.Process(x);
                    else if (f is Eq e) x = e.Process(x);
                }
                return x;
            };
        }

        /// <summary>
        /// 一道浪。arrival：白浪的前緣到水邊的時刻（秒，環上）。size：0.4（很小）–1.3（這一組裡最大的）。
        /// 大的浪：在比較外面碎開（早一點）、聲音大、低頻多、溯上衝得遠（長）、回流長。
        /// </summary>
        static void Wave(SynthRandom rng, double size, double arrival, double[] body, double[] hiss, double[] low)
        {
            double breakAt = arrival - BreakToShoreSeconds - 0.6 * (size - 0.8) + rng.Range(-0.2, 0.2);
            double boreSeconds = arrival - breakAt;
            double swash = 1.1 + 0.7 * size * rng.Vary(0.15);
            double backwash = 3.2 + 2.0 * size * rng.Vary(0.2);
            double loud = Math.Pow(size, 1.3);

            // ---- 1. 碎開 → 白浪推過來 → 在水邊塌下來：中頻的「嘩——轟——刷」 ----
            //      碎開不是一下子：浪頭捲起來、崩下去約 0.5–0.9 秒（湧起來），之後降到白浪的大小；白浪越推越近，最後在沙灘的斜面上塌下來（第二個高點，比較亮）。
            {
                double lead = 0.9;
                double span = lead + boreSeconds + 1.6;
                int n = Frames(span);
                var x = new double[n];
                var bright = new double[n];
                var noise = new AmbienceKit.Band(rng, 160.0, 6500.0);
                var noiseHi = new AmbienceKit.Band(rng, 900.0, 9000.0);
                var rough = new SmoothRandom(rng, rng.Range(5.0, 8.0));
                var rough2 = new SmoothRandom(rng, rng.Range(11.0, 16.0));
                var swell = new SmoothRandom(rng, rng.Range(0.8, 1.4));
                double crashRise = rng.Range(0.5, 0.9), crashTau = rng.Range(0.8, 1.2) * (0.8 + 0.3 * size);
                double collapse = 0.75 + 0.15 * size;
                for (int i = 0; i < n; i++)
                {
                    double tt = (double)i / Synth.SampleRate - lead; // 0 = 碎開的高點
                    double crash = tt < 0 ? Synth.RaisedCosine((tt + crashRise) / crashRise) : Math.Exp(-tt / crashTau);
                    // 白浪：0.42 → 0.6（越推越近）；到水邊時轉成溯上
                    double u = Synth.Clamp01(tt / boreSeconds);
                    double bore = (0.42 + 0.18 * u) * Synth.Smoothstep(-0.3, 0.5, tt) * (tt < boreSeconds ? 1.0 : Math.Exp(-(tt - boreSeconds) / 0.6));
                    // 在水邊塌下來：前 0.35 秒湧起、之後 0.9 秒散掉
                    double dc = tt - boreSeconds;
                    double fall = dc < -0.35 ? 0.0 : dc < 0 ? Synth.RaisedCosine((dc + 0.35) / 0.35) : Math.Exp(-dc / 0.9);
                    double turb = 1.0 + 0.32 * rough.Next() + 0.18 * rough2.Next() + 0.12 * swell.Next();
                    double env = (0.9 * crash + bore) * Math.Max(0.1, turb);
                    x[i] = noise.Next() * env;
                    bright[i] = noiseHi.Next() * collapse * fall * Math.Max(0.1, turb);
                }
                AmbienceKit.AddLoop(body, x, Frames(breakAt - lead), 1.0 * loud);
                AmbienceKit.AddLoop(hiss, bright, Frames(breakAt - lead), 1.15 * loud);
                // 氣泡：碎開的那一下很密、白浪裡一直有、塌下來時又多一陣
                double bubbleLevel = 0.10 * loud;
                AmbienceKit.Bubbles(body, rng, breakAt - 0.3, boreSeconds + 1.8,
                    tt => tt < 1.0 ? 2400.0 * size : tt > boreSeconds - 0.2 && tt < boreSeconds + 0.8 ? 1800.0 * size : 650.0 * size,
                    tt => bubbleLevel * (tt < 1.0 ? 1.0 : 0.6), 1.2, 6.5, 0.07, 0.18, 0.15);
            }

            // ---- 2. 低頻：碎開時氣泡團整個在振動的悶響（小的浪幾乎沒有：可聽到的低頻很少，衝浪的能量大多在聽不到的次聲）----
            {
                double span = 2.2;
                int n = Frames(span);
                var x = new double[n];
                var noise = new AmbienceKit.Band(rng, 35.0, 200.0, steep: true);
                var mod = new SmoothRandom(rng, 3.0);
                for (int i = 0; i < n; i++)
                {
                    double tt = (double)i / Synth.SampleRate;
                    double thump = tt < 0.35 ? Synth.RaisedCosine(tt / 0.35) : Math.Exp(-(tt - 0.35) / 0.6);
                    x[i] = noise.Next() * thump * (1.0 + 0.3 * mod.Next());
                }
                AmbienceKit.AddLoop(low, x, Frames(breakAt - 0.25), 0.55 * Math.Pow(size, 2.2));
            }

            // ---- 3. 沖上沙灘：薄薄的一層水衝上斜坡的「沙——」 ----
            {
                double span = swash + 0.4;
                int n = Frames(span);
                var x = new double[n];
                var noise = new AmbienceKit.Band(rng, 1300.0, 10500.0);
                var rough = new SmoothRandom(rng, 18.0);
                for (int i = 0; i < n; i++)
                {
                    double tt = (double)i / Synth.SampleRate;
                    double env = tt < 0.18 ? Synth.RaisedCosine(tt / 0.18) : Math.Exp(-(tt - 0.18) / (swash * 0.55));
                    x[i] = noise.Next() * env * (1.0 + 0.25 * rough.Next());
                }
                AmbienceKit.AddLoop(hiss, x, Frames(arrival - 0.05), 0.6 * loud);
                AmbienceKit.Bubbles(hiss, rng, arrival, swash,
                    tt => 1400.0 * size * Math.Exp(-tt / (swash * 0.5)), tt => 0.05 * loud, 0.6, 3.2, 0.1, 0.25, 0.2);
            }

            // ---- 4. 退回去：水往下流、拖著沙和泡沫（一直拖到下一道浪碎開之後）----
            {
                double start = arrival + swash * 0.5;
                double span = backwash + 1.0;
                int n = Frames(span);
                var x = new double[n];
                var drain = new double[n];
                var noise = new AmbienceKit.Band(rng, 700.0, 7000.0);
                var deep = new AmbienceKit.Band(rng, 250.0, 1400.0);
                var rough = new SmoothRandom(rng, 9.0);
                for (int i = 0; i < n; i++)
                {
                    double tt = (double)i / Synth.SampleRate;
                    double env = Synth.Smoothstep(0.0, 0.6, tt) * Math.Exp(-tt / (backwash * 0.55));
                    double r = 1.0 + 0.3 * rough.Next();
                    x[i] = noise.Next() * env * r;
                    drain[i] = deep.Next() * env * r;
                }
                AmbienceKit.AddLoop(hiss, x, Frames(start), 0.32 * loud);
                AmbienceKit.AddLoop(body, drain, Frames(start), 0.18 * loud);
                // 沙粒滾動（很細、很密，3–10 kHz）、泡沫一顆一顆破掉（1.5–6 kHz 的小氣泡，越來越稀）
                AmbienceKit.Crackle(hiss, rng, start, backwash, tt => 1000.0 * size * Math.Exp(-tt / (backwash * 0.55)),
                    tt => 0.05 * loud * Math.Exp(-tt / (backwash * 0.7)), 5500.0, 1.2);
                AmbienceKit.Bubbles(hiss, rng, start, backwash + 2.0, tt => 180.0 * Math.Exp(-tt / (backwash * 0.8)),
                    tt => 0.035 * loud, 0.5, 2.2, 0.12, 0.3, 0.05);
            }
        }

        /// <summary>小碎波：很小的溯上（嘶聲 0.6–1 秒）＋幾個氣泡。</summary>
        static void Wavelet(SynthRandom rng, double at, double size, double[] hiss)
        {
            double span = rng.Range(0.6, 1.1);
            int n = Frames(span + 0.2);
            var x = new double[n];
            var noise = new AmbienceKit.Band(rng, 1800.0, 9000.0);
            for (int i = 0; i < n; i++)
            {
                double tt = (double)i / Synth.SampleRate;
                double env = tt < 0.08 ? Synth.RaisedCosine(tt / 0.08) : Math.Exp(-(tt - 0.08) / (span * 0.4));
                x[i] = noise.Next() * env;
            }
            AmbienceKit.AddLoop(hiss, x, Frames(at), 0.5 * size);
            AmbienceKit.Bubbles(hiss, rng, at, span, tt => 300.0 * Math.Exp(-tt / 0.4), tt => 0.04 * size, 0.5, 2.5, 0.1, 0.25, 0.15);
        }

        // ===================================================================================
        // 遠處的海（2D 的底）：整條海岸遠遠近近的浪疊在一起，連成一片的低沉的「轟——」
        // ===================================================================================

        /// <summary>
        /// 遠處的海：左右不相關的寬頻雜訊（60 Hz–1.6 kHz，能量偏低頻），很慢的不規則起伏（不跟著 9 秒：遠近不同的浪的時間錯開了，抹平成一片），
        /// 偶爾一聲遠處的浪碎開（低通、很鈍）。回傳 (左, 右)，長度 length。
        /// </summary>
        public static (double[] left, double[] right) FarSurf(SynthRandom rng, int length)
        {
            double seconds = (double)length / Synth.SampleRate;
            double[] Side(string side)
            {
                var r = new SynthRandom(rng.NextUInt());
                var band = new AmbienceKit.Band(r, 55.0, 1600.0);
                var deep = new AmbienceKit.Band(r, 35.0, 180.0, steep: true);
                var slow = new SmoothRandom(r, 0.12);
                var slower = new SmoothRandom(r, 0.05);
                double[] x = AmbienceKit.LoopSignal(length, Frames(2.0), Frames(0.5), i =>
                {
                    double m = 1.0 + 0.22 * slow.Next() + 0.15 * slower.Next();
                    return (band.Next() * 0.8 + deep.Next() * 0.9) * m;
                });
                // 遠處的浪偶爾碎開：低通、很鈍的「嘩」
                double t = r.Range(0.0, 6.0);
                while (t < seconds)
                {
                    int n = Frames(3.5);
                    var crash = new double[n];
                    var nb = new AmbienceKit.Band(r, 120.0, 1100.0);
                    double rise = r.Range(0.4, 0.9);
                    for (int i = 0; i < n; i++)
                    {
                        double tt = (double)i / Synth.SampleRate;
                        double env = tt < rise ? Synth.RaisedCosine(tt / rise) : Math.Exp(-(tt - rise) / 1.1);
                        crash[i] = nb.Next() * env;
                    }
                    AmbienceKit.AddLoop(x, crash, Frames(t), r.Range(0.25, 0.6));
                    t += r.Range(3.0, 8.0);
                }
                return x;
            }
            return (Side("L"), Side("R"));
        }
    }
}
