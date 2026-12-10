using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 電玩場所（arcade）的聲音（聲音第四輪，2026-12-10）。真實的電玩場所很吵（日本環境省的噪音參考圖：電玩場所的店裡約 85 dB，比咖啡店約 67 dB 大 18 dB）；
    /// 這裡要「聽得出是電玩場所」但不能吵到不想待：遊戲裡的大小只比咖啡廳的交談聲大約 8–9 dB（見 audio4.md 的音量表）。
    /// <list type="bullet">
    /// <item>2D 的「牆」<c>amb_arcade_bed</c>：十幾台機器各自的待機音樂（自己寫的短旋律片段，各自不同的調、速度、音色）、零星的電子音、爆炸聲，
    /// 疊在一起、經過店裡的殘響；空調；人在吵雜裡說話。</item>
    /// <item>3D：夾娃娃機兩排 <c>amb_arcade_cranes_w／e</c>（每台的待機短旋律、有人玩時投幣的提示音、爪子的馬達、獎品掉下去的「咚」和小號角）；
    /// 音樂遊戲 <c>amb_arcade_rhythm_a／b</c>（機台的喇叭放的節拍——悶悶的大鼓和低音、有人玩時按鈕的「咚咚」）；
    /// 拍貼機 <c>amb_arcade_photo</c>（明亮的待機音樂、倒數的「嗶嗶嗶」和快門）；投幣、兌幣 <c>sfx_arcade_coin</c>。</item>
    /// <item>拍貼機的隔間裡 <c>amb_arcade_booth</c>（2D）：燈和風扇很輕的嗡、螢幕很小聲的待機音樂。</item>
    /// </list>
    /// 所有的旋律片段都是自己寫的（下面的 <see cref="Motifs"/>：大調的分解和弦、音階的片段），不像任何真實的遊戲音樂；沒有人聲、沒有任何字。
    /// </summary>
    public static class ArcadeRecipes
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        // ===================================================================================
        // 自己寫的短旋律片段（機台的待機音樂）
        // ===================================================================================

        /// <summary>八個短旋律片段（C 大調寫的，各台機器再移調）：分解和弦往上往下、音階的片段、重複的音型。拍數：0.25 = 十六分音符。</summary>
        public static readonly string[] Motifs =
        {
            "C5:.5 E5:.5 G5:.5 C6:.5 G5:.5 E5:.5 C5:1",
            "G5:.25 A5:.25 B5:.25 D6:.25 r:.5 B5:.5 D6:1 r:1",
            "E5:.5 E5:.5 G5:.5 E5:.5 D5:1 C5:1",
            "C6:.25 B5:.25 A5:.25 G5:.25 A5:.5 E5:.5 G5:1 r:1",
            "D5:.5 F5:.5 A5:.5 F5:.5 B4:1 G4:1",
            "G4:.5 C5:.5 E5:.5 G5:.5 F5:.5 D5:.5 C5:1",
            "A5:.25 r:.25 A5:.25 r:.25 C6:.5 A5:.5 E5:1 r:1",
            "F5:.5 A5:.5 C6:.5 A5:.5 G5:.5 E5:.5 F5:1",
        };

        /// <summary>獎品掉下去之後的小號角（自己寫的：I 的分解和弦往上、停一下、再一個高的主音）。</summary>
        public const string Fanfare = "C5:.25 E5:.25 G5:.25 C6:.75 r:.25 G5:.25 C6:1";

        /// <summary>一段「音:拍數」的旋律 → (開始的拍, 長度的拍, MIDI)。</summary>
        public static List<(double beat, double length, int midi)> Parse(string text, int transpose = 0)
        {
            var list = new List<(double, double, int)>();
            double pos = 0.0;
            foreach (string token in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = token.IndexOf(':');
                string pitch = token.Substring(0, colon);
                double len = Compose.ParseBeats(token.Substring(colon + 1));
                if (pitch != "r") list.Add((pos, len, MusicPitch.Parse(pitch) + transpose));
                pos += len;
            }
            return list;
        }

        /// <summary>片段的總拍數。</summary>
        public static double Beats(string text) => text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
            .Sum(t => Compose.ParseBeats(t.Substring(t.IndexOf(':') + 1)));

        /// <summary>
        /// 晶片音色的一個音：方波（duty 0.125–0.5）或三角波，很短的起音、有點衰減（像機台的小喇叭放出來的電子音），結尾淡出。
        /// </summary>
        public static double[] Chip(double freq, double seconds, double vel, double duty, bool triangle, double decay)
        {
            int n = Frames(seconds + 0.03);
            var y = new double[n];
            var osc = new Oscillator(Oscillator.Shape.Square, 0.0, duty);
            double tri = 0.0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double v = osc.Next(freq);
                if (triangle)
                {
                    tri += v * 4.0 * freq / Synth.SampleRate; // 方波積分 → 三角波
                    tri *= 0.9995;
                    v = tri;
                }
                double env = (t < 0.004 ? t / 0.004 : 1.0) * Math.Exp(-t / decay) * (t < seconds ? 1.0 : Math.Max(0.0, 1.0 - (t - seconds) / 0.03));
                y[i] = v * env * vel;
            }
            return y;
        }

        /// <summary>把一段旋律用晶片音色畫進 into（環上，從 start 秒起；bpm；transpose 半音；回傳結束的秒數）。</summary>
        static double PlayMotif(double[] into, string motif, double start, double bpm, int transpose, double gain, double duty, bool triangle, double decay)
        {
            double spb = 60.0 / bpm;
            foreach ((double beat, double length, int midi) in Parse(motif, transpose))
            {
                double[] note = Chip(MusicPitch.Frequency(midi), length * spb * 0.85, 1.0, duty, triangle, decay);
                AmbienceKit.AddLoop(into, note, Frames(start + beat * spb), gain);
            }
            return start + Beats(motif) * spb;
        }

        // ===================================================================================
        // 清單
        // ===================================================================================

        public static IEnumerable<SoundRecipe> Recipes()
        {
            yield return new SoundRecipe
            {
                Id = "amb_arcade_bed", Channels = 2, Loop = true, Untracked = true, Render = v => Bed(),
                Method = "電玩場所的「牆」（64 秒無縫循環，2D）：十二台機器各自的待機短旋律（自己寫的 8 個片段，各自移調、不同的速度和方波的音色，放一陣、停一陣）、" +
                         "零星的電子音和爆炸聲，左右遠近散開、經過店裡的殘響（0.6 秒）疊成一片；空調；三組人在吵雜裡提高音量說話（聽不出字）",
            };
            foreach (string side in new[] { "w", "e" })
            {
                string id = "amb_arcade_cranes_" + side;
                yield return new SoundRecipe
                {
                    Id = id, Loop = true, Untracked = true, Render = v => Cranes(id, side == "w"),
                    Method = "夾娃娃機的一排（" + (side == "w" ? "西" : "東") + "排，五台；3D、在那一排的中間）：每台自己的待機短旋律（移調、速度不同，輪流放）、" +
                             "有人玩一次：投幣的「嗶—啵」→ 爪子左右、前後移動的馬達聲 → 往下、夾起來（伺服的「嘰」）→ 往上 → 回到出口 → 獎品掉下去的「咚」和小號角",
                };
            }
            yield return new SoundRecipe
            {
                Id = "amb_arcade_rhythm_a", Loop = true, Untracked = true, Render = v => Rhythm("amb_arcade_rhythm_a", 150.0, "Am F C G", 3, 0),
                Method = "音樂遊戲機台（西邊兩台；3D）：機台的喇叭放的待機音樂（自己寫的四拍子電子節拍 150 BPM、Am–F–C–G 的低音和和弦）——在店裡聽到的是悶悶的大鼓和低音，" +
                         "高頻少；中間有人玩一段：大按鈕跟著節拍被拍下去的「咚、咚」（塑膠圓頂按鈕的悶響＋喀）",
            };
            yield return new SoundRecipe
            {
                Id = "amb_arcade_rhythm_b", Loop = true, Untracked = true, Render = v => Rhythm("amb_arcade_rhythm_b", 132.0, "Dm Bb C Am", 5, 1),
                Method = "音樂遊戲機台（最東邊、活動點那一台；3D）：另一首待機音樂（自己寫的 132 BPM、Dm–Bb–C–Am），沒有人在玩（只有待機的節拍和偶爾的提示音）",
            };
            yield return new SoundRecipe
            {
                Id = "amb_arcade_photo", Loop = true, Untracked = true, Render = v => Photo(),
                Method = "拍貼機（3D、在兩台中間）：機器放的明亮的待機音樂（自己寫的 120 BPM、C–G–Am–F，木琴一樣的分解和弦），隔著機身和布簾所以悶；" +
                         "另一台有人在拍：倒數的「嗶、嗶、嗶」和快門「喀嚓」三次、之後印貼紙的機器「嗡——」",
            };
            yield return new SoundRecipe
            {
                Id = "amb_arcade_booth", Channels = 2, Loop = true, Render = v => Booth(),
                Method = "拍貼機的隔間裡（16 秒無縫循環，2D）：燈和風扇很輕的嗡（電源的 100 Hz 一族、風扇的嘶聲），螢幕的小喇叭很小聲的待機音（很慢的兩個和弦）",
            };
            yield return new SoundRecipe
            {
                Id = "sfx_arcade_coin", Variants = 6, Render = Coin,
                Method = "硬幣（6 個，3D）：0–3 投幣進機台（投幣口的「叩」→ 硬幣在投幣器裡滾下去的金屬聲 → 落到盒子裡）、4–5 兌幣機吐出一把百圓硬幣（十個硬幣一個接一個掉進金屬盤、互相碰撞）",
            };
        }

        // ===================================================================================
        // 夾娃娃機的一排
        // ===================================================================================

        static SynthClip Cranes(string id, bool west)
        {
            double seconds = west ? 48.0 : 56.0;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "cranes");
            var x = new double[length];
            // 五台：各自的片段、調、速度、音色；離這一排的中間不同的距離（越遠越小、越悶）
            for (int m = 0; m < 5; m++)
            {
                string motif = Motifs[(m * 3 + (west ? 1 : 4)) % Motifs.Length];
                int transpose = new[] { 0, 2, -3, 5, -5 }[m] + (west ? 0 : 1);
                double bpm = 120.0 + 9.0 * ((m * 7 + (west ? 0 : 3)) % 5);
                double duty = new[] { 0.5, 0.25, 0.125, 0.25, 0.5 }[m];
                double distance = 1.0 + Math.Abs(m - 2) * 1.04;
                double gain = 0.12 / distance;
                var machine = new double[length];
                double t = rng.Range(0.0, 6.0);
                while (t < seconds)
                {
                    // 一輪待機：片段放兩次（第二次移高四度）→ 停一陣
                    double end = PlayMotif(machine, motif, t, bpm, transpose, 1.0, duty, m == 3, 0.25);
                    end = PlayMotif(machine, motif, end, bpm, transpose + 5, 0.9, duty, m == 3, 0.25);
                    t = end + rng.Range(4.0, 9.0);
                }
                double[] muffled = Filtered(machine, 6000.0 / (1.0 + distance * 0.3), 250.0);
                for (int i = 0; i < length; i++) x[i] += muffled[i] * gain;
            }
            // 有人玩一次（中間那一台附近）：投幣 → 移動 → 夾 → 回來 → 掉下去 → 小號角
            double p0 = west ? 12.0 : 30.0;
            Synth.Add(x, CoinInsert(rng), Frames(p0), 0.0); // （聲音在下面的「嗶—啵」）
            AddTones(x, p0, new[] { (88, 0.07), (95, 0.12) }, 0.05);
            AddMotor(x, rng, p0 + 1.2, 2.3, 150.0, 0.022);   // 往右
            AddMotor(x, rng, p0 + 4.0, 1.8, 165.0, 0.022);   // 往後
            AddMotor(x, rng, p0 + 6.4, 1.4, 118.0, 0.02);  // 往下
            AddServo(x, rng, p0 + 7.9, 0.02);                // 夾
            AddMotor(x, rng, p0 + 8.5, 1.4, 128.0, 0.02);  // 往上
            AddMotor(x, rng, p0 + 10.2, 2.6, 155.0, 0.022);  // 回到出口
            double[] thunk = FoleySynth.Unit(FoleySynth.Hit(rng, 0.3, 0.002, new[] { (rng.Range(140.0, 190.0), 1.0, 0.04), (rng.Range(380.0, 480.0), 0.4, 0.02) }));
            AmbienceKit.AddLoop(x, thunk, Frames(p0 + 13.2), 0.12);
            PlayMotif(x, Fanfare, p0 + 13.6, 160.0, west ? 2 : 0, 0.07, 0.25, false, 0.3);
            AmbienceKit.FilterLoop(x, Hp(120.0));
            return AmbienceKit.FinishMono(x, -24.0, -6.0, rotateToQuietest: true);
        }

        static Func<double, double> Hp(double hz)
        {
            Biquad a = Biquad.HighPass(hz, 0.707);
            return v => a.Process(v);
        }

        static double[] Filtered(double[] x, double lowPass, double highPass)
        {
            // 機台裡的小喇叭：四階的低通（方波的高次泛音收乾淨，不刺耳）、二階的高通
            var y = (double[])x.Clone();
            Biquad lp = Biquad.LowPass(lowPass, 0.707), lp2 = Biquad.LowPass(lowPass, 0.707), hp = Biquad.HighPass(highPass, 0.707);
            AmbienceKit.FilterLoop(y, v => hp.Process(lp2.Process(lp.Process(v))));
            return y;
        }

        static void AddTones(double[] into, double start, (int midi, double len)[] tones, double gain)
        {
            double t = start;
            foreach ((int midi, double len) in tones)
            {
                double[] n = Chip(MusicPitch.Frequency(midi), len, 1.0, 0.5, false, 0.2);
                AmbienceKit.AddLoop(into, n, Frames(t), gain);
                t += len;
            }
        }

        /// <summary>爪子的馬達：小的直流馬達＋齒輪（基音 hz、2、3、5 倍泛音、齒輪的細碎雜訊），起動和停下來時音高滑一下。</summary>
        static void AddMotor(double[] into, SynthRandom rng, double start, double seconds, double hz, double gain)
        {
            int n = Frames(seconds);
            var y = new double[n];
            var gear = new AmbienceKit.Band(rng, 1500.0, 6000.0);
            var wob = new SmoothRandom(rng, 12.0);
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double ramp = Synth.Smoothstep(0.0, 0.18, t) * Synth.Smoothstep(seconds, seconds - 0.15, t);
                double f = hz * (0.7 + 0.3 * ramp) * (1.0 + 0.01 * wob.Next());
                phase += Synth.TwoPi * f / Synth.SampleRate;
                double tone = Math.Sin(phase) + 0.5 * Math.Sin(2 * phase + 0.3) + 0.35 * Math.Sin(3 * phase + 0.8) + 0.15 * Math.Sin(5 * phase + 1.7);
                y[i] = (tone * 0.8 + gear.Next() * 0.8) * ramp;
            }
            AmbienceKit.AddLoop(into, y, Frames(start), gain);
        }

        /// <summary>爪子合起來的小伺服馬達：很快往上滑的「嘰」（0.3 秒）。</summary>
        static void AddServo(double[] into, SynthRandom rng, double start, double gain)
        {
            int n = Frames(0.35);
            var y = new double[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double f = 600.0 + 900.0 * t / 0.35;
                phase += Synth.TwoPi * f / Synth.SampleRate;
                y[i] = (Math.Sin(phase) + 0.4 * Math.Sin(2 * phase)) * Synth.Swell(t, 0.02, 0.35, 0.05);
            }
            AmbienceKit.AddLoop(into, y, Frames(start), gain);
        }

        // ===================================================================================
        // 音樂遊戲
        // ===================================================================================

        /// <summary>
        /// 機台的待機音樂：四拍子（大鼓每拍、反拍的踏鈸、2、4 拍的拍手）、低音（每拍八分音符的根音）、和弦的短音（反拍），四個和弦一小節一個，8 小節一段。
        /// 站在機台前聽到的：機台的喇叭（80 Hz–7 kHz、一點飽和）、再收一點高頻（5 kHz）；大鼓和低音最大，和弦的短音、踏鈸、拍手聽得清楚。
        /// 走遠了變悶交給遊戲（距離的低通、隔著夾娃娃機）。第一版照「在店裡另一頭聽到的」做（3.2 kHz 低通、和弦小 17 dB），站在機台前也只剩悶悶的「咚咚」，改掉。
        /// players：中間有幾段有人玩（按鈕跟著節拍）；seed：哪一個片段當成機台的提示音。
        /// </summary>
        static SynthClip Rhythm(string id, double bpm, string chords, int players, int seed)
        {
            double spb = 60.0 / bpm;
            double bar = 4 * spb;
            int bars = (int)Math.Round(48.0 / bar);
            double seconds = bars * bar;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "rhythm");
            var music = new double[length];
            string[] names = chords.Split(' ');
            var key = MusicKey.MajorKey("C");
            for (int b = 0; b < bars; b++)
            {
                double b0 = b * bar;
                Chord chord = Chord.Parse(names[b % names.Length], key);
                // 這一段是待機的音樂（大部分）；每 16 小節最後 2 小節停下來、只剩提示音（待機畫面換頁）
                bool rest = b % 16 >= 14;
                if (rest)
                {
                    if (b % 16 == 14) PlayMotif(music, Motifs[(seed * 3 + 2) % Motifs.Length], b0, bpm, -12 + seed, 0.25, 0.25, false, 0.2);
                    continue;
                }
                for (int k = 0; k < 4; k++)
                {
                    double t = b0 + k * spb;
                    AmbienceKit.AddLoop(music, Kick(rng), Frames(t), 0.7);
                    AmbienceKit.AddLoop(music, HatClosed(rng), Frames(t + spb * 0.5), 0.22);
                    if (k == 1 || k == 3) AmbienceKit.AddLoop(music, Clap(rng), Frames(t), 0.4);
                    // 低音：八分音符的根音（第二下高八度）
                    int root = 36 + chord.Root;
                    AmbienceKit.AddLoop(music, Bass(MusicPitch.Frequency(root), spb * 0.45), Frames(t), 0.35);
                    AmbienceKit.AddLoop(music, Bass(MusicPitch.Frequency(root + 12), spb * 0.4), Frames(t + spb * 0.5), 0.24);
                    // 和弦的短音（反拍）
                    foreach (int tone in chord.Tones.Take(3))
                    {
                        double f = MusicPitch.Frequency(60 + ((chord.Root + tone) % 12));
                        AmbienceKit.AddLoop(music, Chip(f, spb * 0.3, 1.0, 0.25, false, 0.12), Frames(t + spb * 0.5), 0.14);
                    }
                }
            }
            // 機台的喇叭：80 Hz–7 kHz、一點飽和；高頻再收一點（5 kHz）
            var shaped = Filtered(music, 7000.0, 80.0);
            for (int i = 0; i < length; i++) shaped[i] = Math.Tanh(shaped[i] * 1.8) / 1.8;
            shaped = Filtered(shaped, 5000.0, 60.0);
            // 有人在玩：按鈕跟著節拍被拍下去（塑膠圓頂按鈕：悶的「咚」＋喀），幾段、每段 8 小節
            var buttons = new double[length];
            for (int p = 0; p < players; p++)
            {
                int startBar = (int)(rng.NextDouble() * Math.Max(1, bars - 9));
                for (int b = startBar; b < Math.Min(bars, startBar + 8); b++)
                    for (int k = 0; k < 8; k++)
                    {
                        if (rng.NextDouble() < 0.45) continue;
                        double t = b * bar + k * spb * 0.5 + rng.Range(-0.012, 0.012);
                        double[] press = FoleySynth.Unit(FoleySynth.Hit(rng, 0.08, 0.001, new[] { (rng.Range(160.0, 240.0), 1.0, 0.012), (rng.Range(600.0, 900.0), 0.4, 0.006) }));
                        double[] click = FoleySynth.Unit(FoleySynth.Burst(rng, 0.01, 0.0002, 0.0008, 2500.0, 9000.0));
                        AmbienceKit.AddLoop(buttons, press, Frames(t), 0.35);
                        AmbienceKit.AddLoop(buttons, click, Frames(t), 0.12);
                    }
            }
            var x = new double[length];
            double sm = Synth.Rms(shaped), sb = Math.Max(1e-12, Synth.Rms(buttons));
            for (int i = 0; i < length; i++) x[i] = shaped[i] / sm + buttons[i] / sb * 0.35 * (players > 1 ? 1.0 : 0.0);
            return AmbienceKit.FinishMono(x, -23.0, -6.0, rotateToQuietest: true);
        }

        static double[] Kick(SynthRandom rng)
        {
            int n = Frames(0.25);
            var y = new double[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double f = 48.0 + 110.0 * Math.Exp(-t / 0.03);
                phase += Synth.TwoPi * f / Synth.SampleRate;
                y[i] = Math.Sin(phase) * Synth.Strike(t, 0.001, 0.09);
            }
            return y;
        }

        static double[] HatClosed(SynthRandom rng)
        {
            int n = Frames(0.05);
            var y = new double[n];
            Biquad hp = Biquad.HighPass(7000.0, 0.7);
            for (int i = 0; i < n; i++) y[i] = hp.Process(rng.Bipolar()) * Synth.Strike((double)i / Synth.SampleRate, 0.0005, 0.012);
            return y;
        }

        static double[] Clap(SynthRandom rng)
        {
            int n = Frames(0.18);
            var y = new double[n];
            Biquad bp = Biquad.BandPass(1400.0, 1.0);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                // 拍手：三下很近的小衝擊＋一段尾巴
                double env = Synth.Strike(t, 0.0005, 0.004) + 0.8 * Synth.Strike(t - 0.009, 0.0005, 0.004) + 0.7 * Synth.Strike(t - 0.018, 0.0005, 0.05);
                y[i] = bp.Process(rng.Bipolar()) * env;
            }
            return y;
        }

        static double[] Bass(double freq, double seconds)
        {
            int n = Frames(seconds + 0.02);
            var y = new double[n];
            var osc = new Oscillator(Oscillator.Shape.Saw);
            Biquad lp = Biquad.LowPass(600.0, 0.9);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double env = (t < 0.004 ? t / 0.004 : 1.0) * Math.Exp(-t / 0.25) * (t < seconds ? 1.0 : Math.Max(0.0, 1.0 - (t - seconds) / 0.02));
                y[i] = lp.Process(osc.Next(freq)) * env;
            }
            return y;
        }

        // ===================================================================================
        // 拍貼機
        // ===================================================================================

        static SynthClip Photo()
        {
            const string id = "amb_arcade_photo";
            const double bpm = 120.0;
            double spb = 60.0 / bpm, bar = 4 * spb;
            int bars = 20;
            double seconds = bars * bar; // 40 秒
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "photo");
            var music = new double[length];
            string[] progression = { "C", "G", "Am", "F" };
            var key = MusicKey.MajorKey("C");
            // 待機音樂：木琴一樣的分解和弦（FM 的短音）、軟的大鼓和拍手
            for (int b = 0; b < bars; b++)
            {
                Chord chord = Chord.Parse(progression[b % 4], key);
                int[] tones = chord.Tones.Take(3).Select(t => 72 + ((chord.Root + t) % 12)).OrderBy(m => m).ToArray();
                int[] pattern = { 0, 1, 2, 1, 0, 2, 1, 2 };
                for (int k = 0; k < 8; k++)
                {
                    double t = b * bar + k * spb * 0.5;
                    double[] mallet = Synth.FmTone(MusicPitch.Frequency(tones[pattern[k]]), 1.0, 2.5, 0.1, 0.02, 0.35, 0.002, 0.12);
                    AmbienceKit.AddLoop(music, mallet, Frames(t), 0.22);
                }
                AmbienceKit.AddLoop(music, Kick(rng), Frames(b * bar), 0.5);
                AmbienceKit.AddLoop(music, Kick(rng), Frames(b * bar + 2 * spb), 0.4);
                AmbienceKit.AddLoop(music, Clap(rng), Frames(b * bar + spb), 0.25);
                AmbienceKit.AddLoop(music, Clap(rng), Frames(b * bar + 3 * spb), 0.25);
                // 低音：根音
                AmbienceKit.AddLoop(music, Bass(MusicPitch.Frequency(48 + chord.Root), bar * 0.9), Frames(b * bar), 0.25);
            }
            // 隔著機身和布簾：悶
            double[] muffled = Filtered(music, 2600.0, 150.0);
            var x = new double[length];
            double ms = Synth.Rms(muffled);
            for (int i = 0; i < length; i++) x[i] = muffled[i] / ms * 0.5;
            // 另一台有人在拍：倒數「嗶、嗶、嗶（高）」→ 快門「喀嚓」，三張；之後印貼紙的機器
            double s0 = 9.0;
            for (int shot = 0; shot < 3; shot++)
            {
                double t0 = s0 + shot * 4.2;
                for (int k = 0; k < 3; k++)
                    AddTones(x, t0 + k * 0.6, new[] { (k == 2 ? 93 : 88, 0.09) }, 0.05);
                double[] shutter = Shutter(rng);
                AmbienceKit.AddLoop(x, shutter, Frames(t0 + 1.8), 0.2);
            }
            var printer = new double[Frames(7.0)];
            var pb = new AmbienceKit.Band(rng, 200.0, 2500.0);
            double pph = 0.0;
            for (int i = 0; i < printer.Length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                pph += Synth.TwoPi * 95.0 / Synth.SampleRate;
                printer[i] = (pb.Next() * 0.8 + 0.3 * Math.Sin(pph) + 0.1 * Math.Sin(3 * pph)) * Synth.Swell(t, 0.3, 7.0, 0.4) * (1.0 + 0.2 * Math.Sin(Synth.TwoPi * 2.0 * t));
            }
            AmbienceKit.AddLoop(x, FoleySynth.Unit(printer), Frames(s0 + 16.0), 0.08);
            return AmbienceKit.FinishMono(x, -25.0, -6.0, rotateToQuietest: true);
        }

        /// <summary>數位相機的假快門（「喀」「嚓」兩下很短的機械聲）。</summary>
        static double[] Shutter(SynthRandom rng)
        {
            var y = new double[Frames(0.2)];
            double[] a = FoleySynth.Unit(FoleySynth.Modes(rng, 8, 1500.0, 6000.0, 0.006, 0.0002, 0.05, 0.2, 0.4));
            double[] b = FoleySynth.Unit(FoleySynth.Modes(rng, 8, 1200.0, 5000.0, 0.008, 0.0002, 0.06, 0.2, 0.4));
            double[] c = FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.0005, 0.004, 2000.0, 9000.0));
            Synth.Add(y, a, 0, 0.8);
            Synth.Add(y, c, 0, 0.4);
            Synth.Add(y, b, Frames(0.07), 0.7);
            return y;
        }

        static SynthClip Booth()
        {
            const string id = "amb_arcade_booth";
            const double seconds = 16.0;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "booth");
            // 燈和電源的 100 Hz 一族、風扇的嘶聲（左右不相關）
            double hz = AmbienceKit.LoopHz(100.0, seconds);
            var fanL = new AmbienceKit.Band(rng, 200.0, 3000.0);
            var fanR = new AmbienceKit.Band(rng, 200.0, 3000.0);
            double[] airL = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i => fanL.Next());
            double[] airR = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i => fanR.Next());
            // 螢幕的小喇叭：很慢的兩個和弦（Cmaj7 → Fmaj7，每個 4 秒），很小聲、窄頻
            var pad = new double[length];
            double[][] chords = { new[] { 60.0, 64.0, 67.0, 71.0 }, new[] { 65.0, 69.0, 72.0, 76.0 } };
            for (int c = 0; c < 4; c++)
            {
                double[] chord = chords[c % 2];
                foreach (double m in chord)
                {
                    double f = AmbienceKit.LoopHz(MusicPitch.Frequency(m), 4.0);
                    for (int i = 0; i < Frames(4.0); i++)
                    {
                        double t = (double)i / Synth.SampleRate;
                        int j = (Frames(c * 4.0) + i) % length;
                        pad[j] += 0.05 * Math.Sin(Synth.TwoPi * f * t) * Synth.Swell(t, 0.8, 4.0, 0.8);
                    }
                }
            }
            double[] padF = Filtered(pad, 3000.0, 300.0);
            double sa = Synth.Rms(airL), sp = Math.Max(1e-12, Synth.Rms(padF));
            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double hum = 0.25 * (Math.Sin(Synth.TwoPi * hz * t) + 0.5 * Math.Sin(Synth.TwoPi * 2 * hz * t + 0.6));
                left[i] = airL[i] / sa * 0.6 + hum + padF[i] / sp * 0.35;
                right[i] = airR[i] / sa * 0.6 + hum * 0.9 + padF[i] / sp * 0.3;
            }
            return AmbienceKit.FinishStereo(left, right, -30.0);
        }

        // ===================================================================================
        // 投幣、兌幣
        // ===================================================================================

        /// <summary>硬幣投進投幣口：投幣口的「叩」→ 在投幣器裡滾下去（金屬的細碎聲）→ 落到盒子裡的「喀啦」。</summary>
        static double[] CoinInsert(SynthRandom rng)
        {
            var y = new double[Frames(0.6)];
            double[] slot = FoleySynth.Unit(FoleySynth.Modes(rng, 6, 2500.0, 7000.0, 0.01, 0.0002, 0.08, 0.2, 0.4));
            double[] roll = FoleySynth.Unit(FoleySynth.Grains(rng, 0.18, t => 300.0, t => Synth.Swell(t, 0.01, 0.18, 0.08), 0.002, new[] { (4200.0, 2.0, 1.0), (6100.0, 2.4, 0.6) }));
            double[] drop = FoleySynth.Unit(FoleySynth.Modes(rng, 10, 1800.0, 6000.0, 0.02, 0.0002, 0.15, 0.2, 0.4));
            Synth.Add(y, slot, Frames(0.02), 0.5);
            Synth.Add(y, roll, Frames(0.05), 0.25);
            Synth.Add(y, drop, Frames(0.26), 0.4);
            return y;
        }

        static SynthClip Coin(int variant)
        {
            var rng = SynthRandom.For("sfx_arcade_coin", variant, "coin");
            double[] y;
            if (variant < 4) y = CoinInsert(rng);
            else
            {
                // 兌幣機吐出十個百圓硬幣：一個接一個（每 0.07–0.1 秒）掉進金屬盤，互相碰撞
                y = new double[Frames(1.6)];
                double t = 0.03;
                for (int k = 0; k < 10; k++)
                {
                    double[] hit = FoleySynth.Unit(FoleySynth.Modes(rng, 9, 1600.0, 7500.0, 0.03, 0.0002, 0.25, 0.25, 0.4));
                    Synth.Add(y, hit, Frames(t), rng.Range(0.3, 0.55));
                    if (rng.NextDouble() < 0.5)
                    {
                        double[] chink = FoleySynth.Unit(FoleySynth.Modes(rng, 6, 3000.0, 8000.0, 0.015, 0.0002, 0.1, 0.2, 0.4));
                        Synth.Add(y, chink, Frames(t + rng.Range(0.02, 0.04)), 0.2);
                    }
                    t += rng.Range(0.07, 0.1);
                }
            }
            return AmbienceKit.FinishOneShot(y, 0.08, -6.0);
        }

        // ===================================================================================
        // 「牆」：十二台機器、空調、人
        // ===================================================================================

        static SynthClip Bed()
        {
            const string id = "amb_arcade_bed";
            const double seconds = 64.0;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "wall");
            var dryL = new double[length];
            var dryR = new double[length];
            var send = new StereoBuffer(length);
            for (int m = 0; m < 12; m++)
            {
                var machine = new double[length];
                string motif = Motifs[(m * 5 + 3) % Motifs.Length];
                int transpose = ((m * 7) % 12) - 5;
                double bpm = 112.0 + 7.0 * ((m * 3) % 8);
                double duty = new[] { 0.5, 0.25, 0.125 }[m % 3];
                double t = rng.Range(0.0, 8.0);
                while (t < seconds)
                {
                    double end = PlayMotif(machine, motif, t, bpm, transpose, 1.0, duty, m % 4 == 0, 0.3);
                    if (rng.NextDouble() < 0.5) end = PlayMotif(machine, motif, end, bpm, transpose + 7, 0.9, duty, m % 4 == 0, 0.3);
                    // 零星的電子音（選單的嗶）、爆炸（遊戲裡的）
                    if (rng.NextDouble() < 0.4) AddTones(machine, end + 0.5, new[] { (84 + (int)(rng.NextDouble() * 8), 0.06), (91 + (int)(rng.NextDouble() * 5), 0.08) }, 0.6);
                    if (m % 3 == 1 && rng.NextDouble() < 0.5) AmbienceKit.AddLoop(machine, Boom(rng), Frames(end + rng.Range(0.5, 2.0)), 0.8);
                    t = end + rng.Range(2.0, 7.0);
                }
                double distance = rng.Range(2.5, 10.0);
                double pan = rng.Range(-0.9, 0.9);
                double[] muffled = Filtered(machine, 9000.0 / (1.0 + distance * 0.25), 180.0);
                (double gl, double gr) = Synth.Pan(pan);
                double g = 1.0 / distance;
                for (int i = 0; i < length; i++)
                {
                    dryL[i] += muffled[i] * g * gl;
                    dryR[i] += muffled[i] * g * gr;
                }
                send.AddMono(muffled, 0, 0.35, 0.35);
            }
            // 店裡的殘響（天花板低、地毯、機台多：0.6 秒）
            var room = new RoomReverb(0.6, 0.55, 0.9, 0.008);
            StereoBuffer wet = room.Run(send, circular: true);
            // 三組人在吵雜裡提高音量說話（Lombard）
            var talkDry = new StereoBuffer(length);
            var talkSend = new StereoBuffer(length);
            foreach ((double pan, double distance) in new[] { (-0.5, 4.5), (0.3, 6.0), (0.85, 3.8) })
            {
                var talkers = new[] { ChatterSynth.Talker.Random(rng, rng.NextDouble() < 0.5, 0.8), ChatterSynth.Talker.Random(rng, true, 0.8) };
                var table = new ChatterSynth.Table { Talkers = talkers, Pan = pan, Distance = distance, LaughRate = 0.04, Occlusion = 6000.0 };
                ChatterSynth.Place(rng, table, ChatterSynth.Conversation(rng, table, seconds, rng.Range(0.0, 5.0), 0.8), talkDry, talkSend, 0.2);
            }
            StereoBuffer talkWet = new RoomReverb(0.6, 0.55, 0.9, 0.008).Run(talkSend, circular: true);
            // 空調（左右不相關）
            var hvL = new AmbienceKit.Band(rng, 80.0, 2500.0);
            var hvR = new AmbienceKit.Band(rng, 80.0, 2500.0);
            double[] airL = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i => hvL.Next());
            double[] airR = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i => hvR.Next());
            double machines = Math.Sqrt((Synth.Rms(dryL) * Synth.Rms(dryL) + Synth.Rms(dryR) * Synth.Rms(dryR)) / 2);
            double talk = Math.Max(1e-12, talkDry.Rms()), air = Synth.Rms(airL);
            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                left[i] = (dryL[i] + wet.L[i] * 0.8) / machines + (talkDry.L[i] + talkWet.L[i] * 0.5) / talk * 0.35 + airL[i] / air * 0.18;
                right[i] = (dryR[i] + wet.R[i] * 0.8) / machines + (talkDry.R[i] + talkWet.R[i] * 0.5) / talk * 0.35 + airR[i] / air * 0.18;
            }
            AmbienceKit.FilterLoop(left, Hp(70.0));
            AmbienceKit.FilterLoop(right, Hp(70.0));
            return AmbienceKit.FinishStereo(left, right, -24.0);
        }

        /// <summary>遊戲裡的爆炸：低通的雜訊、截止頻率往下滑（「轟—」），0.6 秒。</summary>
        static double[] Boom(SynthRandom rng)
        {
            int n = Frames(0.7);
            var y = new double[n];
            var lp = new Biquad();
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                if (i % 32 == 0) lp.SetLowPass(3000.0 * Math.Exp(-t / 0.15) + 150.0, 0.8);
                y[i] = lp.Process(rng.Bipolar()) * Synth.Strike(t, 0.002, 0.18);
            }
            return y;
        }
    }
}
