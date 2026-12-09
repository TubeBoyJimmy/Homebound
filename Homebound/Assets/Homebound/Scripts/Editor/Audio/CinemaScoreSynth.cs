using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 電影院裡「正在放的電影的配樂」（聲音第三輪，2026-12-10；使用者：「電影院背景可以加一點模糊的低頻OST音樂」）。
    /// 坐在影廳裡聽到的、隔著一層的配樂：悶、低頻為主（大部分的能量在 400 Hz 以下）、慢、沒有可以跟著哼的旋律，
    /// 偶爾一波慢慢起來又退下去的弦樂或銅管的墊音、很低的定音鼓滾奏。三種氣氛（<c>CinemaMood</c> 的平靜、明亮、緊張）各一段 64 秒的無縫循環。
    /// <list type="bullet">
    /// <item>樂器（全部合成）：弦樂群（每個音 6 個微微走音的鋸齒波、慢的抖音、低通）、低音銅管（鋸齒波，越大聲越亮）、定音鼓（膜的不諧和泛音 1、1.50、1.98、2.44、2.89 倍，
    /// 每秒約 14 下的滾奏、漸強到最後一下）、很低的持續音（正弦）、緊張的那一段多一個很低的「心跳」。</item>
    /// <item>和聲：平靜——D 大調（利地安的 #4 偶爾出現），每 8 秒換一個和弦，全部在低音區；明亮——E 大調，每 4 秒換和弦，加一個很輕的撥弦低音的固定音型（有節奏、沒有旋律）；
    /// 緊張——D 小調的低音持續音上疊小二度的音群，銅管慢慢漸強，定音鼓滾奏。</item>
    /// <item>「隔著一層」：配樂本身有一點大廳的殘響（電影配樂錄音的樣子），然後整體四階低通（平靜 800、明亮 1000、緊張 800 Hz），
    /// 只留一點點很小聲的高頻「空氣」。</item>
    /// <item>左右：每一種氣氛算成立體聲，再拆成左、右兩個單聲道的檔（<c>_l</c>、<c>_r</c>）——遊戲裡放在銀幕後面左右兩個 3D 音源，聲音從銀幕的方向來。</item>
    /// </list>
    /// 原創：和弦進行用常見的，沒有任何旋律；不模仿任何電影、任何作曲家的作品。
    /// </summary>
    public static class CinemaScoreSynth
    {
        public const double LoopSeconds = 64.0;
        /// <summary>三種氣氛對齊的 A 加權平均音量（dB，AudioAnalysis.ARmsDb）。</summary>
        public const double TargetARmsDb = -36.0;
        static int Frames(double seconds) => Synth.Frames(seconds);

        static readonly string[] Moods = { "calm", "bright", "tense" };
        static readonly Dictionary<string, StereoBuffer> Cache = new Dictionary<string, StereoBuffer>();

        public static IEnumerable<SoundRecipe> Recipes()
        {
            foreach (string mood in Moods)
            {
                foreach (int side in new[] { 0, 1 })
                {
                    string m = mood;
                    int s = side;
                    yield return new SoundRecipe
                    {
                        Id = $"amb_cinema_{mood}_{(side == 0 ? "l" : "r")}",
                        Loop = true,
                        Untracked = true,
                        Render = v => Side(m, s),
                        Method = Describe(mood) + $"（{(side == 0 ? "左" : "右")}聲道；64 秒無縫循環，放在銀幕後面{(side == 0 ? "左" : "右")}邊的 3D 音源）",
                    };
                }
            }
        }

        static string Describe(string mood)
        {
            switch (mood)
            {
                case "calm":
                    return "電影院・平靜的配樂：D 大調的低音區弦樂墊音（每 8 秒換和弦：Dmaj9、Bm9、Gmaj7#11、Em9…），偶爾一聲法國號的長音慢慢起來又退下去；" +
                           "整體四階低通 800 Hz、一點大廳的殘響";
                case "bright":
                    return "電影院・明亮的配樂：E 大調，每 4 秒換和弦，弦樂墊音＋很輕的撥弦低音固定音型（有節奏、沒有旋律）＋偶爾的銅管墊音；四階低通 1 kHz";
                default:
                    return "電影院・緊張的配樂：D 小調的很低的持續音、小二度的音群慢慢漲起來、低音銅管漸強、定音鼓的滾奏、很低的心跳；四階低通 800 Hz";
            }
        }

        static SynthClip Side(string mood, int side)
        {
            StereoBuffer mix = Render(mood);
            double[] ch = side == 0 ? mix.L : mix.R;
            var copy = (double[])ch.Clone();
            return new SynthClip { Samples = copy, Channels = 1, Loop = true };
        }

        /// <summary>算一種氣氛的立體聲（同一次產生裡算過的直接拿；固定種子，結果一樣）。</summary>
        public static StereoBuffer Render(string mood)
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(mood, out StereoBuffer cached)) return cached;
            }
            int length = Frames(LoopSeconds);
            var rng = SynthRandom.For("amb_cinema_" + mood, 0, "score");
            var dry = new StereoBuffer(length);
            double cutoff;
            switch (mood)
            {
                case "calm": cutoff = Calm(rng, dry); break;
                case "bright": cutoff = Bright(rng, dry); break;
                default: cutoff = Tense(rng, dry); break;
            }
            // 配樂本身的大廳殘響（錄音的樣子），環上跑兩圈
            var hall = new RoomReverb(2.4, 0.45, 1.5, 0.02);
            StereoBuffer wet = hall.Run(dry, circular: true);
            var mix = new StereoBuffer(length);
            mix.Mix(dry, 1.0);
            mix.Mix(wet, 1.6);
            // 「空氣」：在四階低通之前分出一點點 3 kHz 以上的，最後很小聲地加回去
            var air = new StereoBuffer(length);
            air.Mix(mix, 1.0);
            Dsp.Filter(air, () => { Biquad h1 = Biquad.HighPass(3000.0, 0.707), h2 = Biquad.HighPass(3000.0, 0.707); return x => h2.Process(h1.Process(x)); }, circular: true);
            // 隔著一層：四階低通
            Dsp.Filter(mix, () => { Biquad a = Biquad.LowPass(cutoff, 0.707), b = Biquad.LowPass(cutoff, 0.707); return x => b.Process(a.Process(x)); }, circular: true);
            Dsp.Filter(mix, () => { Biquad a = Biquad.HighPass(28.0, 0.707); return x => a.Process(x); }, circular: true);
            double airGain = Synth.DbToGain(-14.0);
            mix.Mix(air, airGain);
            double[] inter = PlaceRecipes.RotateToQuietest(mix.Interleave(), 2);
            Synth.RemoveMean(inter, 2);
            // 大小：三種氣氛「聽起來」一樣大——A 加權的平均音量對齊（緊張的那一段幾乎都在 100 Hz 以下，平均音量一樣的話聽起來小 8 dB），最大值不超過 -6 dBFS
            double aRms = AudioAnalysis.ARmsDb(AudioAnalysis.Mono(inter, 2));
            double gain = Synth.DbToGain(TargetARmsDb - aRms);
            double peak = Synth.Peak(inter) * gain;
            if (peak > Synth.DbToGain(-6.0)) gain *= Synth.DbToGain(-6.0) / peak;
            var result = new StereoBuffer(length);
            for (int i = 0; i < length; i++)
            {
                result.L[i] = inter[2 * i] * gain;
                result.R[i] = inter[2 * i + 1] * gain;
            }
            lock (Cache) Cache[mood] = result;
            return result;
        }

        // ===================================================================================
        // 樂器
        // ===================================================================================

        static double Midi(int note) => 440.0 * Math.Pow(2.0, (note - 69) / 12.0);

        /// <summary>
        /// 弦樂群的一個音：6 個微微走音（±9 音分）的鋸齒波、每個有自己的慢抖音（約 5 Hz）、低通 1.6 kHz（琴身）；
        /// 包絡：attack 秒慢慢起來、保持、release 秒慢慢收（弓）。畫在環上。
        /// </summary>
        static void StringNote(SynthRandom rng, StereoBuffer into, int note, double start, double length, double attack, double release, double amp, double pan)
        {
            double f = Midi(note);
            int n = Frames(length + release);
            var x = new double[n];
            for (int v = 0; v < 6; v++)
            {
                var saw = new Oscillator(Oscillator.Shape.Saw, rng.NextDouble());
                double detune = Math.Pow(2.0, rng.Range(-9.0, 9.0) / 1200.0);
                double vibRate = rng.Range(4.6, 5.6), vibPhase = rng.NextDouble() * Synth.TwoPi, vibDepth = rng.Range(0.0012, 0.0024);
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / Synth.SampleRate;
                    double vib = 1.0 + vibDepth * Math.Sin(Synth.TwoPi * vibRate * t + vibPhase) * Synth.Clamp01(t / 0.8);
                    x[i] += saw.Next(f * detune * vib);
                }
            }
            Biquad lp = Biquad.LowPass(1600.0, 0.6), lp2 = Biquad.LowPass(2400.0, 0.6);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double env = Synth.Swell(t, attack, length + release, release);
                x[i] = lp2.Process(lp.Process(x[i])) * env * amp / 6.0;
            }
            (double gl, double gr) = Synth.Pan(pan);
            into.AddMono(x, Frames(start), gl, gr, circular: true);
        }

        /// <summary>
        /// 低音銅管（法國號、長號的長音）：鋸齒波＋一點方波，低通的截止頻率跟著音量走（越大聲越亮，銅管的特徵），慢慢起來（swell 秒）又退下去。
        /// </summary>
        static void BrassSwell(SynthRandom rng, StereoBuffer into, int note, double start, double length, double amp, double pan)
        {
            double f = Midi(note);
            int n = Frames(length);
            var x = new double[n];
            var saw = new Oscillator(Oscillator.Shape.Saw, rng.NextDouble());
            var saw2 = new Oscillator(Oscillator.Shape.Saw, rng.NextDouble());
            var lp = new Biquad();
            var lp2 = new Biquad();
            double vibPhase = rng.NextDouble() * Synth.TwoPi;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double u = t / length;
                // 慢慢漲起來（60% 的時間）再退下去
                double env = u < 0.6 ? Synth.RaisedCosine(u / 0.6) : Synth.RaisedCosine((1.0 - u) / 0.4);
                if (i % 32 == 0)
                {
                    double c = 250.0 + 1400.0 * env * env;
                    lp.SetLowPass(c, 0.9);
                    lp2.SetLowPass(c * 1.5, 0.7);
                }
                double vib = 1.0 + 0.0015 * Math.Sin(Synth.TwoPi * 4.8 * t + vibPhase) * env;
                double s = saw.Next(f * vib) + 0.6 * saw2.Next(f * 1.003 * vib);
                x[i] = lp2.Process(lp.Process(s)) * env * amp;
            }
            (double gl, double gr) = Synth.Pan(pan);
            into.AddMono(x, Frames(start), gl, gr, circular: true);
        }

        /// <summary>
        /// 定音鼓的滾奏：每秒約 14 下（時間 ±8 毫秒、力度隨機），從 from 漸強到 to，最後一下重一點。
        /// 每一下是膜的不諧和泛音（1、1.50、1.98、2.44、2.89 倍；基音散得慢）＋一點槌子的悶響。
        /// </summary>
        static void TimpaniRoll(SynthRandom rng, StereoBuffer into, int note, double start, double length, double from, double to, double pan)
        {
            double f = Midi(note);
            int n = Frames(length + 2.5);
            var x = new double[n];
            double t = 0.0;
            while (t < length)
            {
                double u = t / length;
                double level = Synth.Lerp(from, to, u * u) * rng.Range(0.75, 1.0);
                AddTimpaniHit(rng, x, f, Frames(t + rng.Range(-0.008, 0.008) + 0.01), level);
                t += 1.0 / 14.0;
            }
            AddTimpaniHit(rng, x, f, Frames(length + 0.01), to * 1.15);
            (double gl, double gr) = Synth.Pan(pan);
            into.AddMono(x, Frames(start), gl, gr, circular: true);
        }

        static void AddTimpaniHit(SynthRandom rng, double[] x, double f, int at, double level)
        {
            double[] ratios = { 1.0, 1.50, 1.98, 2.44, 2.89 };
            double[] amps = { 1.0, 0.55, 0.32, 0.18, 0.1 };
            double[] taus = { 0.9, 0.5, 0.35, 0.25, 0.18 };
            for (int k = 0; k < ratios.Length; k++)
            {
                double fk = f * ratios[k] * rng.Vary(0.004);
                double phase = rng.NextDouble() * Synth.TwoPi;
                double step = Synth.TwoPi * fk / Synth.SampleRate;
                int len = Math.Min(x.Length - at, Frames(taus[k] * 5));
                for (int i = 0; i < len; i++)
                {
                    double tt = (double)i / Synth.SampleRate;
                    double pitch = 1.0 + 0.02 * Math.Exp(-tt / 0.03);
                    x[at + i] += level * amps[k] * Synth.Strike(tt, 0.002, taus[k]) * Math.Sin(phase + step * i * pitch);
                }
            }
        }

        /// <summary>很低的持續音：正弦＋一點二倍音，慢慢起伏（整個循環剛好整數個週期）。</summary>
        static void Drone(StereoBuffer into, int note, double amp, double pan)
        {
            double f = Math.Round(Midi(note) * LoopSeconds) / LoopSeconds;
            double lfo = 2.0 / LoopSeconds;
            int n = into.Length;
            (double gl, double gr) = Synth.Pan(pan);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double env = 0.75 + 0.25 * Math.Sin(Synth.TwoPi * lfo * t);
                double s = (Math.Sin(Synth.TwoPi * f * t) + 0.25 * Math.Sin(Synth.TwoPi * 2.0 * f * t + 0.6)) * env * amp;
                into.L[i] += s * gl;
                into.R[i] += s * gr;
            }
        }

        /// <summary>撥弦的低音（大提琴、低音提琴的 pizzicato 的感覺）：幾個泛音、快速衰減。</summary>
        static void Pizz(SynthRandom rng, StereoBuffer into, int note, double start, double amp, double pan)
        {
            double f = Midi(note);
            int n = Frames(0.9);
            var x = new double[n];
            double[] ratios = { 1.0, 2.0, 3.0, 4.0 };
            double[] amps = { 1.0, 0.45, 0.22, 0.1 };
            double[] taus = { 0.35, 0.18, 0.1, 0.06 };
            for (int k = 0; k < ratios.Length; k++)
            {
                double phase = rng.NextDouble() * Synth.TwoPi;
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / Synth.SampleRate;
                    x[i] += amps[k] * Synth.Strike(t, 0.004, taus[k]) * Math.Sin(phase + Synth.TwoPi * f * ratios[k] * t);
                }
            }
            Synth.FadeOut(x, 1, Frames(0.05));
            (double gl, double gr) = Synth.Pan(pan);
            into.AddMono(x, Frames(start), gl * amp, gr * amp, circular: true);
        }

        /// <summary>心跳（緊張）：一組兩下的很低的悶響（正弦從 70 往 42 Hz 滑、很快散掉）。</summary>
        static void Heartbeat(SynthRandom rng, StereoBuffer into, double start, double amp)
        {
            foreach ((double at, double a) in new[] { (0.0, 1.0), (0.24, 0.7) })
            {
                int n = Frames(0.5);
                var x = new double[n];
                double phase = 0.0;
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / Synth.SampleRate;
                    double f = 42.0 + 28.0 * Math.Exp(-t / 0.05);
                    phase += Synth.TwoPi * f / Synth.SampleRate;
                    x[i] = Math.Sin(phase) * Synth.Strike(t, 0.006, 0.09) * a;
                }
                Synth.FadeOut(x, 1, Frames(0.02));
                into.AddMono(x, Frames(start + at), amp * 0.707, amp * 0.707, circular: true);
            }
        }

        // ===================================================================================
        // 三種氣氛
        // ===================================================================================

        /// <summary>平靜：D 大調，每 8 秒一個和弦（全部在低音區），弦樂的墊音一個接一個（重疊淡接），偶爾法國號。回傳四階低通的頻率。</summary>
        static double Calm(SynthRandom rng, StereoBuffer x)
        {
            // MIDI：D2=38、A2=45、E3=52、F#3=54、C#4=61……
            int[][] chords =
            {
                new[] { 38, 45, 52, 54, 61 },  // Dmaj9
                new[] { 35, 42, 49, 50, 57 },  // Bm9
                new[] { 31, 38, 54, 59, 61 },  // Gmaj7#11
                new[] { 40, 47, 54, 55, 62 },  // Em9
                new[] { 38, 45, 49, 54, 57 },  // Dmaj7
                new[] { 42, 49, 52, 57 },      // F#m7
                new[] { 31, 38, 45, 47, 54 },  // Gmaj9
                new[] { 33, 40, 47, 50, 54 },  // A6sus4
            };
            double bar = LoopSeconds / chords.Length; // 8 秒
            for (int c = 0; c < chords.Length; c++)
            {
                double start = c * bar;
                foreach (int note in chords[c])
                {
                    double pan = note < 45 ? rng.Range(-0.1, 0.1) : rng.Range(-0.6, 0.6);
                    StringNote(rng, x, note, start, bar + 1.0, rng.Range(1.8, 2.6), 2.8, note < 40 ? 0.30 : 0.22, pan);
                }
            }
            // 法國號：16 秒一次，在和弦音上慢慢起來又退下去（不是旋律：一個長音）
            for (int k = 0; k < 4; k++)
            {
                int[] chord = chords[k * 2 + 1];
                BrassSwell(rng, x, chord[chord.Length - 2], k * 16.0 + rng.Range(9.0, 10.5), rng.Range(5.0, 6.5), 0.10, 0.45);
            }
            Drone(x, 26, 0.06, 0.0); // D1
            return 800.0;
        }

        /// <summary>明亮：E 大調，每 4 秒換和弦，撥弦低音的固定音型（八分音符、96 BPM 的感覺），弦樂墊音、偶爾銅管。</summary>
        static double Bright(SynthRandom rng, StereoBuffer x)
        {
            int[][] chords =
            {
                new[] { 40, 47, 52, 56, 59 },  // E
                new[] { 39, 47, 51, 54, 59 },  // B/D#
                new[] { 37, 44, 49, 52, 56 },  // C#m7
                new[] { 33, 45, 49, 52, 59 },  // A(add9)
                new[] { 44, 47, 52, 56, 59 },  // E/G#
                new[] { 33, 45, 49, 52, 56 },  // Amaj7
                new[] { 35, 47, 51, 54, 56 },  // B6
                new[] { 40, 47, 52, 57, 59 },  // Esus4
            };
            double bar = 4.0;
            int bars = (int)Math.Round(LoopSeconds / bar); // 16
            for (int b = 0; b < bars; b++)
            {
                int[] chord = chords[b % chords.Length];
                double start = b * bar;
                foreach (int note in chord)
                {
                    double pan = note < 45 ? rng.Range(-0.1, 0.1) : rng.Range(-0.6, 0.6);
                    StringNote(rng, x, note, start, bar + 0.6, rng.Range(0.9, 1.4), 1.6, note < 42 ? 0.26 : 0.18, pan);
                }
                // 撥弦低音：根音、五度、八度、五度……（每 0.3125 秒一下＝96 BPM 的八分音符），音量有一點起伏
                int root = chord[0];
                int[] pattern = { root, root + 7, root + 12, root + 7, root, root + 7, root + 12, root + 14, root + 12, root + 7, root, root + 7, root };
                for (int k = 0; k < 12; k++)
                    Pizz(rng, x, pattern[k], start + k * 0.3333, 0.22 * (k % 4 == 0 ? 1.0 : 0.7) * rng.Range(0.85, 1.0), -0.25);
            }
            for (int k = 0; k < 4; k++)
                BrassSwell(rng, x, chords[(k * 2) % chords.Length][1], k * 16.0 + rng.Range(4.0, 6.0), rng.Range(4.5, 6.0), 0.09, 0.5);
            TimpaniRoll(rng, x, 40, 58.0, 2.5, 0.02, 0.16, -0.2); // E2，循環的最後一段（接回開頭）
            return 1000.0;
        }

        /// <summary>緊張：D 小調的很低的持續音、小二度的音群慢慢漲起來、低音銅管漸強、定音鼓滾奏、心跳。</summary>
        static double Tense(SynthRandom rng, StereoBuffer x)
        {
            Drone(x, 26, 0.06, 0.0); // D1
            Drone(x, 33, 0.03, 0.0); // A1
            // 音群：8 秒一次漲起來（D3+Eb3+A3、Bb2+B2+F3……）
            int[][] clusters =
            {
                new[] { 50, 51, 57 }, new[] { 46, 47, 53 }, new[] { 50, 51, 56 }, new[] { 45, 46, 52 },
                new[] { 49, 50, 55 }, new[] { 46, 47, 53 }, new[] { 50, 51, 57 }, new[] { 44, 45, 50 },
            };
            for (int c = 0; c < clusters.Length; c++)
                foreach (int note in clusters[c])
                    StringNote(rng, x, note, c * 8.0 + 0.5, 5.5, 3.5, 2.5, 0.22, rng.Range(-0.6, 0.6));
            // 低音銅管：12、28、44、60 秒左右漸強（F2+Gb2 的小二度）
            foreach (double at in new[] { 11.0, 27.0, 43.0, 59.0 })
            {
                BrassSwell(rng, x, 41, at, 5.0, 0.14, 0.4);
                BrassSwell(rng, x, 42, at + 0.4, 4.6, 0.10, 0.55);
            }
            // 定音鼓滾奏：四次，漸強到最後一下（D2）
            foreach (double at in new[] { 6.0, 22.0, 38.0, 54.5 })
                TimpaniRoll(rng, x, 38, at, rng.Range(2.5, 3.8), 0.015, 0.11, -0.15);
            // 心跳：每分鐘 66 下
            for (double t = 0.0; t < LoopSeconds - 0.01; t += 60.0 / 66.0) Heartbeat(rng, x, t, 0.15);
            return 800.0;
        }
    }
}
