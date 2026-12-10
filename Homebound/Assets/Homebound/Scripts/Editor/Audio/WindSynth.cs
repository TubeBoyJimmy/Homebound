using System;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 風和被風吹的東西（聲音第四輪，2026-12-10）。全部照一條陣風的包絡 g（0–1，<see cref="AmbienceKit.Gusts"/>）走：
    /// 風大的時候不只是大聲，音色也跟著變（流過東西的速度變快 → 頻率變高：細的東西在風裡發出的聲音頻率 ≈ 0.2 × 風速 ÷ 粗細，Strouhal）。
    /// <list type="bullet">
    /// <item><see cref="Air"/>：耳邊的風（寬頻、偏低頻的「呼——」）。</item>
    /// <item><see cref="Pines"/>：黑松林的「松籟」：松針粗約 1.5–2 毫米，風速 2–6 m/s 時 0.2 × U ÷ d ≈ 250–750 Hz，很多根松針一起 → 有一點音高感的柔和「颯——」。</item>
    /// <item><see cref="Leaves"/>：秋天乾的闊葉：葉子互相碰、翻動的細碎「沙沙」（很多個 1.5–8 kHz 的小顆粒）＋樹冠的「呼——」。</item>
    /// <item><see cref="Whistle"/>：欄杆、車廂的縫被風吹出來很輕的口哨（窄帶、頻率跟著風速滑）。</item>
    /// </list>
    /// lag：被吹的東西比耳邊的風晚多少取樣（陣風從海上來：先吹到你、再吹到背後的松林）。
    /// </summary>
    public static class WindSynth
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        static double G(double[] gust, int i, int lag)
        {
            int n = gust.Length;
            int j = ((i - lag) % n + n) % n;
            return gust[j];
        }

        /// <summary>耳邊的風：粉紅雜訊，風大時音量 ∝ g^1.5、帶通的中心往上（lo–hi 之間）、一直有亂流的小起伏。</summary>
        public static double[] Air(SynthRandom rng, double[] gust, double lo, double hi, int lag = 0, double deepGain = 0.8)
        {
            int length = gust.Length;
            var sweep = new AmbienceKit.Sweep(rng);
            var deep = new AmbienceKit.Band(rng, 40.0, 160.0, steep: true);
            var pink = new PinkNoise(rng);
            var turb = new SmoothRandom(rng, 4.0);
            var turb2 = new SmoothRandom(rng, 11.0);
            Biquad lp = Biquad.LowPass(hi * 1.5, 0.6);
            return AmbienceKit.LoopSignal(length, Frames(1.5), Frames(0.4), i =>
            {
                double g = G(gust, i, lag);
                double center = lo * Math.Pow(hi / lo, 0.25 + 0.6 * g);
                double tone = sweep.Next(center, 0.55);
                double level = Math.Pow(g, 1.5) * (1.0 + 0.25 * turb.Next() + 0.12 * turb2.Next());
                return (tone * 0.9 + lp.Process(pink.Next()) * 0.25 + deep.Next() * deepGain * g) * level;
            });
        }

        /// <summary>
        /// 松林被風吹（松籟）：兩條跟著風速滑的帶通（主要的 ≈ 420 Hz ×（0.75 + 0.8 g），再高 2.3 倍一條小一點的）＋松針成束抖動的細碎起伏（每秒 15–30 次）。
        /// 音量 ∝ g²（風速的影響很陡：風小時幾乎沒有、陣風來時湧起來）。
        /// </summary>
        public static double[] Pines(SynthRandom rng, double[] gust, int lag)
        {
            int length = gust.Length;
            var a = new AmbienceKit.Sweep(rng);
            var b = new AmbienceKit.Sweep(rng);
            var c = new AmbienceKit.Sweep(rng);
            var flutter = new SmoothRandom(rng, 22.0);
            var flutter2 = new SmoothRandom(rng, 7.0);
            var drift = new SmoothRandom(rng, 0.35);
            return AmbienceKit.LoopSignal(length, Frames(1.5), Frames(0.4), i =>
            {
                double g = G(gust, i, lag);
                double f = 420.0 * (0.75 + 0.8 * g) * (1.0 + 0.08 * drift.Next());
                double x = a.Next(f, 0.9) + 0.55 * b.Next(f * 2.3, 1.2) + 0.25 * c.Next(f * 5.0, 1.0);
                double level = g * g * (1.0 + (0.18 * flutter.Next() + 0.15 * flutter2.Next()) * (0.4 + g));
                return x * level;
            });
        }

        /// <summary>
        /// 乾的闊葉（秋天的樹）：樹冠的「呼——」（300–2500 Hz，跟著風速滑）＋葉子互相碰的細碎顆粒（每秒最多約 2500 個、1.5–8 kHz，很脆）。
        /// 葉子的顆粒數 ∝ g²（風小時零星幾下，陣風來時一片沙沙）。回傳的層已經混好。
        /// </summary>
        public static double[] Leaves(SynthRandom rng, double[] gust, int lag, double crispness = 1.0)
        {
            int length = gust.Length;
            double seconds = (double)length / Synth.SampleRate;
            var a = new AmbienceKit.Sweep(rng);
            var turb = new SmoothRandom(rng, 6.0);
            double[] canopy = AmbienceKit.LoopSignal(length, Frames(1.5), Frames(0.4), i =>
            {
                double g = G(gust, i, lag);
                double f = 600.0 * (0.8 + 0.9 * g);
                return a.Next(f, 0.6) * Math.Pow(g, 1.8) * (1.0 + 0.2 * turb.Next());
            });
            var grains = new double[length];
            AmbienceKit.Crackle(grains, rng, 0.0, seconds, t => 60.0 + 2400.0 * Math.Pow(G(gust, Frames(t), lag), 2.2),
                t => 0.35 + 0.65 * G(gust, Frames(t), lag), 3800.0 * crispness, 0.9);
            AmbienceKit.Crackle(grains, rng, 0.0, seconds, t => 20.0 + 700.0 * Math.Pow(G(gust, Frames(t), lag), 2.0),
                t => 0.3 + 0.5 * G(gust, Frames(t), lag), 1900.0, 0.8);
            double gc = Synth.Rms(canopy), gg = Synth.Rms(grains);
            var mix = new double[length];
            for (int i = 0; i < length; i++) mix[i] = canopy[i] / Math.Max(1e-12, gc) * 0.75 + grains[i] / Math.Max(1e-12, gg) * 0.38;
            return mix;
        }

        /// <summary>
        /// 很輕的風切口哨：窄帶（Q 12），頻率 ≈ baseHz ×（0.7 + 0.6 g）（風速快 → 高），只有陣風大的時候出來（g 超過 0.55 之後）。
        /// </summary>
        public static double[] Whistle(SynthRandom rng, double[] gust, double baseHz, int lag = 0)
        {
            int length = gust.Length;
            var a = new AmbienceKit.Sweep(rng);
            var b = new AmbienceKit.Sweep(rng);
            var wob = new SmoothRandom(rng, 1.3);
            return AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i =>
            {
                double g = G(gust, i, lag);
                double on = Synth.Smoothstep(0.5, 0.85, g);
                double f = baseHz * (0.7 + 0.6 * g) * (1.0 + 0.03 * wob.Next());
                return (a.Next(f, 12.0) + 0.4 * b.Next(f * 1.52, 10.0)) * on;
            });
        }
    }
}
