using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 遊樂園（amusement_park）的聲音（聲音第四輪，2026-12-10）：黃昏到剛入夜的小遊樂園。
    /// <list type="bullet">
    /// <item>2D：<c>amb_amuse_crowd</c> 廣場上的人（上一輪交談聲的做法，但在戶外：比較散、比較遠、幾乎沒有殘響、笑聲多一點；人越多越大）；
    /// <c>amb_amuse_bed</c> 園區和城市的底（遠處的雲霄飛車一趟、城市的低鳴、攤位的機器、一點風）；<c>amb_amuse_gondola</c> 摩天輪車廂裡（很輕的機械聲、吊臂的嘎吱、風）。</item>
    /// <item>3D：<c>amb_amuse_musicbox</c> 遠處旋轉的鞦韆塔放的音樂盒華爾茲（<see cref="VenueMusic.CarouselWaltz"/>，帶轉動的遠近起伏）；<c>amb_amuse_griddle</c> 可麗餅的鐵板；
    /// <c>amb_amuse_wheel</c> 摩天輪的驅動（很慢的低鳴、輪胎、偶爾一下鋼構的「咚」）；<c>sfx_amuse_cork</c> 射擊攤的軟木塞槍「啵」。</item>
    /// </list>
    /// </summary>
    public static class AmusementRecipes
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        /// <summary>鞦韆塔轉一圈的秒數：和 AmusementParkSpec.SwingTowerRevolutionSeconds 一樣（EditMode 測試看住）。音樂盒的檔是兩圈（80 秒）。</summary>
        public const double SwingTowerRevolutionSeconds = 40.0;
        /// <summary>摩天輪一圈的秒數（AmusementParkSpec.RevolutionSeconds）、車廂數（GondolaCount）：輪緣的接頭每 540 ÷ 24 = 22.5 秒經過驅動的輪胎一次。</summary>
        public const double WheelRevolutionSeconds = 540.0;
        public const int WheelGondolas = 24;
        public static double WheelJointSeconds => WheelRevolutionSeconds / WheelGondolas;

        public static IEnumerable<SoundRecipe> Recipes()
        {
            yield return new SoundRecipe
            {
                Id = "amb_amuse_crowd", Channels = 2, Loop = true, Untracked = true, Render = v => Crowd(),
                Method = "遊樂園的人（61 秒無縫循環，2D）：上一輪交談聲的合成人聲（沒有任何字），戶外——七組人在 5–22 公尺、左右散開，笑聲多一點，" +
                         "幾乎沒有殘響（攤位的牆反射回來的一點點、短的回聲），偶爾一組人從旁邊走過（從一邊移到另一邊）；人越多這一層越大",
            };
            yield return new SoundRecipe
            {
                Id = "amb_amuse_bed", Channels = 2, Loop = true, Untracked = true, Render = v => Bed(),
                Method = "遊樂園的底（64 秒無縫循環，2D）：城市和遠處的車流的低鳴、攤位的機器很小的嗡、一點晚風；遠處的雲霄飛車跑一趟（爬坡的鍊條「喀喀喀」15 秒、" +
                         "衝下去的軌道轟聲 8 秒，很遠、很悶）",
            };
            yield return new SoundRecipe
            {
                Id = "amb_amuse_musicbox", Loop = true, Untracked = true, Render = v => MusicBox(),
                Method = "遠處的鞦韆塔放的音樂（80 秒無縫循環，3D、從設施的方向來）：自己寫的音樂盒風格華爾茲（G 大調、3/4、144 BPM，梳片的音色：1、6.27、17.55 倍的模態）；" +
                         "喇叭裝在轉動的頂蓋上（半徑 7 公尺、一圈 40 秒，和畫面一樣）：照真的轉動算延遲（都卜勒：±0.3%、約 ±5 音分）、遠近（±1 dB）、喇叭朝向（±4 dB、背對時高頻少）；" +
                         "整體很模糊（小喇叭的頻寬、廣場的牆反射回來的兩下回聲）",
            };
            yield return new SoundRecipe
            {
                Id = "amb_amuse_griddle", Loop = true, Untracked = true, Render = v => Griddle(),
                Method = "可麗餅的鐵板（48 秒無縫循環，3D、在攤位的鐵板上）：一直有的很小的滋滋聲（油、水氣爆開的細碎「喀」3–7 kHz＋嘶聲）；兩個鐵板各倒一次麵糊" +
                         "（倒下去的一瞬間一大片滋——、T 字的刮板轉三圈的刮擦、翻面時鏟子碰鐵板的「叮」）",
            };
            yield return new SoundRecipe
            {
                Id = "amb_amuse_wheel", Loop = true, Untracked = true, Render = v => Wheel(),
                Method = "摩天輪的驅動（45 秒無縫循環，3D、在輪子下面的驅動）：減速機的馬達很低的嗡（50 Hz 一族）和齒輪的細鳴、橡膠輪胎壓著輪緣滾的低沉轟聲、" +
                         "每 22.5 秒輪緣的接頭經過輪胎一下「咚」（540 秒一圈、24 台車廂）；偶爾車廂的吊臂「嘎——」",
            };
            yield return new SoundRecipe
            {
                Id = "amb_amuse_gondola", Channels = 2, Loop = true, Untracked = true, Render = v => Gondola(),
                Method = "摩天輪車廂裡（45 秒無縫循環，2D）：從鋼構傳進來很輕的低鳴、每 22.5 秒一下很遠的「咚」（輪緣的接頭經過驅動）、頭上的吊臂偶爾「嘎」一聲、" +
                         "車廂外的風（輕的呼——、門縫很輕的口哨）；遊戲裡照高度調風的大小",
            };
            yield return new SoundRecipe
            {
                Id = "sfx_amuse_cork", Variants = 6, Render = Cork,
                Method = "射擊攤的軟木塞槍（6 個，3D）：扳機和彈簧的「喀」→ 軟木塞離開槍管的「啵」（很短的壓力脈衝＋槍管 0.4–0.9 kHz 的共振）→ 0.1–0.15 秒後打中獎品的「叩」、" +
                         "打到後面的布的「噗」、或獎品倒下來的「喀噠」",
            };
        }

        // ===================================================================================
        // 廣場的人
        // ===================================================================================

        static SynthClip Crowd()
        {
            const string id = "amb_amuse_crowd";
            const double seconds = 61.0;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "talk");
            var dry = new StereoBuffer(length);
            var send = new StereoBuffer(length);
            // (左右, 距離, 幾個人, 幾個女生, 多愛笑)
            (double pan, double distance, int people, int women, double laugh)[] groups =
            {
                (-0.75, 6.5, 2, 1, 0.05), (-0.35, 11.0, 3, 2, 0.06), (0.05, 16.0, 2, 1, 0.04), (0.4, 8.0, 2, 1, 0.06),
                (0.8, 13.0, 3, 1, 0.05), (-0.9, 19.0, 2, 2, 0.04), (0.65, 22.0, 4, 2, 0.05),
            };
            foreach ((double pan, double distance, int people, int women, double laugh) in groups)
            {
                var talkers = new ChatterSynth.Talker[people];
                for (int p = 0; p < people; p++) talkers[p] = ChatterSynth.Talker.Random(rng, p < women, 0.45);
                var table = new ChatterSynth.Table { Talkers = talkers, Pan = pan, Distance = distance, LaughRate = laugh, Occlusion = rng.Range(6000.0, 9000.0) };
                List<ChatterSynth.Utterance> talk = ChatterSynth.Conversation(rng, table, seconds, rng.Range(0.0, 4.0), 0.9);
                ChatterSynth.Place(rng, table, talk, dry, send, 0.12);
            }
            // 一組人從旁邊走過：從左走到右（約 7 秒），近（3 公尺）
            for (int pass = 0; pass < 2; pass++)
            {
                double start = pass == 0 ? 14.0 : 41.0;
                var talkers = new[] { ChatterSynth.Talker.Random(rng, pass == 0, 0.5), ChatterSynth.Talker.Random(rng, true, 0.5) };
                var table = new ChatterSynth.Table { Talkers = talkers, Pan = 0.0, Distance = 3.0, LaughRate = 0.08, Occlusion = 9000.0 };
                List<ChatterSynth.Utterance> talk = ChatterSynth.Conversation(rng, table, 7.0, 0.0);
                foreach (ChatterSynth.Utterance u in talk)
                {
                    double at = start + u.Start;
                    double prog = Synth.Clamp01(u.Start / 7.0);
                    double pan = pass == 0 ? -0.9 + 1.8 * prog : 0.9 - 1.8 * prog;
                    double near = 1.0 - Math.Abs(prog - 0.5) * 1.2;
                    (double gl, double gr) = Synth.Pan(pan);
                    double[] s = FoleySynth.LowPass(u.Samples, 9000.0);
                    dry.AddMono(s, Frames(at), gl * 0.33 * near, gr * 0.33 * near, circular: true);
                    send.AddMono(s, Frames(at), 0.03, 0.03, circular: true);
                }
            }
            // 戶外：很短的殘響（攤位、地面）＋攤位的牆反射回來的兩下回聲
            var room = new RoomReverb(0.45, 0.55, 0.8, 0.01);
            StereoBuffer wet = room.Run(send, circular: true);
            var mix = new StereoBuffer(length);
            mix.Mix(dry, 1.0);
            mix.Mix(wet, 0.6);
            var echo = new StereoBuffer(length);
            echo.AddMono(Mono(dry), Frames(0.055), 0.18, 0.10, circular: true);
            echo.AddMono(Mono(dry), Frames(0.11), 0.07, 0.12, circular: true);
            Dsp.Filter(echo, () => { Biquad lp = Biquad.LowPass(2500.0, 0.7); return x => lp.Process(x); }, circular: true);
            mix.Mix(echo, 1.0);
            Dsp.Filter(mix, () => { Biquad lp = Biquad.LowPass(9500.0, 0.707); return x => lp.Process(x); }, circular: true);
            Dsp.Filter(mix, () => { Biquad hp = Biquad.HighPass(100.0, 0.707); return x => hp.Process(x); }, circular: true);
            return AmbienceKit.FinishStereo(mix.L, mix.R, -24.0, -6.0, rotateToQuietest: true);
        }

        static double[] Mono(StereoBuffer b)
        {
            var m = new double[b.Length];
            for (int i = 0; i < m.Length; i++) m[i] = 0.5 * (b.L[i] + b.R[i]);
            return m;
        }

        // ===================================================================================
        // 園區的底
        // ===================================================================================

        static SynthClip Bed()
        {
            const string id = "amb_amuse_bed";
            const double seconds = 64.0;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "bed");
            double[] Side(string side)
            {
                var r = SynthRandom.For(id, 0, "city_" + side);
                var city = new AmbienceKit.Band(r, 40.0, 500.0, steep: true);
                var hum = new AmbienceKit.Band(r, 180.0, 1800.0);
                var slow = new SmoothRandom(r, 0.08);
                return AmbienceKit.LoopSignal(length, Frames(2.0), Frames(0.5), i => city.Next() * (1.0 + 0.2 * slow.Next()) + hum.Next() * 0.25);
            }
            double[] left = Side("L"), right = Side("R");
            // 攤位的機器（冷藏、發電）：很小的 100 Hz 一族，偏左一點
            double hz = AmbienceKit.LoopHz(100.0, seconds);
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double m = 0.012 * (Math.Sin(Synth.TwoPi * hz * t) + 0.4 * Math.Sin(Synth.TwoPi * 2 * hz * t + 0.7) + 0.2 * Math.Sin(Synth.TwoPi * 3 * hz * t + 1.3));
                left[i] += m * 1.0;
                right[i] += m * 0.6;
            }
            // 晚風（很輕）
            double[] gust = AmbienceKit.Gusts(SynthRandom.For(id, 0, "gust"), length, 0.3, 9.0, 18.0, 2.0, 4.0, 3.0, 6.0, 0.3, 0.7);
            double[] windL = WindSynth.Air(SynthRandom.For(id, 0, "wind_L"), gust, 100.0, 1200.0);
            double[] windR = WindSynth.Air(SynthRandom.For(id, 0, "wind_R"), gust, 100.0, 1200.0);
            // 遠處的雲霄飛車：爬坡的鍊條（每秒約 7 下的「喀」、慢慢變快）→ 衝下去、轉彎的軌道轟聲（左邊遠處移到右邊）
            var coaster = new double[length];
            double c0 = 18.0;
            double tt = 0.0;
            while (tt < 15.0)
            {
                double rate = 6.5 + 0.8 * tt / 15.0;
                double[] click = FoleySynth.Unit(FoleySynth.Hit(rng, 0.05, 0.001, new[] { (rng.Range(900.0, 1300.0), 1.0, 0.006), (rng.Range(2200.0, 2800.0), 0.5, 0.004) }));
                AmbienceKit.AddLoop(coaster, click, Frames(c0 + tt), 0.25 * Synth.Smoothstep(0.0, 2.0, tt));
                tt += 1.0 / rate;
            }
            var roar = new AmbienceKit.Band(rng, 80.0, 1400.0);
            int roarStart = Frames(c0 + 15.5), roarLen = Frames(9.0);
            var roarBuf = new double[roarLen];
            for (int i = 0; i < roarLen; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double env = Synth.Swell(t, 0.6, 9.0, 3.5) * (0.6 + 0.4 * Math.Sin(Math.PI * t / 9.0));
                roarBuf[i] = roar.Next() * env;
            }
            AmbienceKit.AddLoop(coaster, roarBuf, roarStart, 1.0);
            double[] coasterL = FoleySynth.LowPass(coaster, 1600.0), coasterR = FoleySynth.LowPass(coaster, 1600.0);
            double sc = Synth.Rms(left), sw = Synth.Rms(windL), scs = Math.Max(1e-12, Synth.Rms(coaster));
            for (int i = 0; i < length; i++)
            {
                // 飛車從左（遠）慢慢移到右邊
                double p = Synth.Clamp01(((double)i / Synth.SampleRate - c0) / 25.0);
                (double gl, double gr) = Synth.Pan(-0.7 + 1.2 * p);
                left[i] = left[i] / sc + windL[i] / sw * 0.35 + coasterL[i] / scs * 0.32 * gl;
                right[i] = right[i] / sc + windR[i] / sw * 0.35 + coasterR[i] / scs * 0.32 * gr;
            }
            return AmbienceKit.FinishStereo(left, right, -24.0);
        }

        // ===================================================================================
        // 鞦韆塔的音樂（音樂盒的華爾茲＋轉動）
        // ===================================================================================

        /// <summary>
        /// 把華爾茲放進轉動的喇叭：喇叭在半徑 R = 7 公尺、一圈 40 秒的頂蓋上，聽的人在遠處（遊戲裡的距離由 3D 算，這裡只做「轉動」造成的變化）：
        /// 延遲 = R cos(2πt/T) ÷ 343（都卜勒的音高變化就是延遲的斜率：最大 2πR/T ÷ 343 ≈ 0.32%）；遠近的音量 ±1 dB；喇叭朝外：朝向你時大聲、亮，背對時小聲 4 dB、高頻少。
        /// 然後是廣場的牆反射回來的兩下回聲、一點殘響、整體 5 kHz 以上收掉（很模糊）。全部在環上做（無縫循環）。
        /// </summary>
        static SynthClip MusicBox()
        {
            MusicRender render = MusicRenderer.Render(VenueMusic.CarouselWaltz());
            double[] src = new double[render.Audio.Length];
            for (int i = 0; i < src.Length; i++) src[i] = 0.5 * (render.Audio.L[i] + render.Audio.R[i]);
            int n = src.Length;
            double seconds = (double)n / Synth.SampleRate;
            double period = SwingTowerRevolutionSeconds;
            const double radius = 7.0, sound = 343.0;
            var y = new double[n];
            Biquad lpA = new Biquad(), lpB = new Biquad();
            double lastCut = -1.0;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / Synth.SampleRate;
                    double ph = Synth.TwoPi * t / period;
                    double delay = (0.02 + radius * Math.Cos(ph) / sound) * Synth.SampleRate; // 20 毫秒的固定延遲＋轉動
                    double pos = i - delay;
                    double v = CubicWrap(src, pos);
                    double facing = 0.5 + 0.5 * Math.Cos(ph + 0.3);   // 1 = 喇叭朝向你
                    double gain = Synth.DbToGain(-4.0 * (1.0 - facing)) * (1.0 - 0.11 * Math.Cos(ph));
                    double cut = 2200.0 * Math.Pow(7000.0 / 2200.0, facing);
                    if (i % 64 == 0 && Math.Abs(cut - lastCut) > 1.0) { lpA.SetLowPass(cut, 0.6); lpB.SetLowPass(cut, 0.6); lastCut = cut; }
                    double o = lpB.Process(lpA.Process(v)) * gain;
                    if (pass == 1) y[i] = o;
                }
            }
            // 廣場的牆、攤位反射回來的回聲（70、160 毫秒）和一點殘響
            var echoes = new double[n];
            AmbienceKit.AddLoop(echoes, y, Frames(0.07), 0.32);
            AmbienceKit.AddLoop(echoes, y, Frames(0.16), 0.18);
            AmbienceKit.FilterLoop(echoes, MakeLowPass(2200.0));
            var send = new StereoBuffer(n);
            send.AddMono(y, 0, 1.0, 1.0);
            var rv = new RoomReverb(1.2, 0.6, 1.2, 0.03);
            StereoBuffer wet = rv.Run(send, circular: true);
            var mix = new double[n];
            for (int i = 0; i < n; i++) mix[i] = y[i] + echoes[i] + 0.35 * (wet.L[i] + wet.R[i]);
            AmbienceKit.FilterLoop(mix, MakeLowPass(7000.0));
            return AmbienceKit.FinishMono(mix, -24.0);
        }

        static Func<double, double> MakeLowPass(double hz)
        {
            Biquad a = Biquad.LowPass(hz, 0.707);
            return x => a.Process(x);
        }

        static double CubicWrap(double[] x, double pos)
        {
            int n = x.Length;
            int i = (int)Math.Floor(pos);
            double f = pos - i;
            double W(int k) { k %= n; if (k < 0) k += n; return x[k]; }
            double xm1 = W(i - 1), x0 = W(i), x1 = W(i + 1), x2 = W(i + 2);
            return x0 + 0.5 * f * (x1 - xm1 + f * (2.0 * xm1 - 5.0 * x0 + 4.0 * x1 - x2 + f * (3.0 * (x0 - x1) + x2 - xm1)));
        }

        // ===================================================================================
        // 可麗餅的鐵板
        // ===================================================================================

        static SynthClip Griddle()
        {
            const string id = "amb_amuse_griddle";
            const double seconds = 48.0;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "griddle");
            var x = new double[length];
            // 一直有的很小的滋滋聲：細碎的「喀」＋嘶聲
            var hissBand = new AmbienceKit.Band(rng, 2500.0, 11000.0);
            var hmod = new SmoothRandom(rng, 1.5);
            double[] hiss = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.2), i => hissBand.Next() * (1.0 + 0.3 * hmod.Next()));
            double hr = Synth.Rms(hiss);
            for (int i = 0; i < length; i++) x[i] = hiss[i] / hr * 0.012;
            AmbienceKit.Crackle(x, rng, 0.0, seconds, t => 140.0, t => 0.05, 4800.0, 1.1);
            // 兩個鐵板各倒一次麵糊
            foreach (double pour in new[] { 6.0, 29.0 })
            {
                // 倒下去：一大片滋——（2.5 秒慢慢小下來）
                AmbienceKit.Crackle(x, rng, pour, 4.0, t => 2200.0 * Math.Exp(-t / 1.3) + 200.0, t => 0.16 * Math.Exp(-t / 1.6) + 0.04, 4200.0, 0.9);
                var burst = new double[Frames(4.0)];
                var nb = new AmbienceKit.Band(rng, 1800.0, 9000.0);
                for (int i = 0; i < burst.Length; i++)
                {
                    double t = (double)i / Synth.SampleRate;
                    burst[i] = nb.Next() * Synth.Swell(t, 0.05, 4.0, 3.5) * Math.Exp(-t / 1.4);
                }
                AmbienceKit.AddLoop(x, FoleySynth.Unit(burst), Frames(pour), 0.12);
                // T 字的刮板轉三圈：每圈約 0.7 秒的刮擦
                for (int k = 0; k < 3; k++)
                {
                    var scrape = new double[Frames(0.8)];
                    var sb = new AmbienceKit.Sweep(rng);
                    for (int i = 0; i < scrape.Length; i++)
                    {
                        double t = (double)i / Synth.SampleRate;
                        double env = Synth.Swell(t, 0.12, 0.75, 0.3);
                        scrape[i] = sb.Next(1500.0 + 900.0 * Math.Sin(Math.PI * t / 0.75), 1.4) * env;
                    }
                    AmbienceKit.AddLoop(x, FoleySynth.Unit(scrape), Frames(pour + 1.6 + k * 0.75), 0.05);
                }
                // 翻面：鏟子碰鐵板的「叮」＋一陣滋——
                double flip = pour + 14.0;
                double[] tink = FoleySynth.Unit(FoleySynth.Modes(rng, 8, 1800.0, 5500.0, 0.05, 0.0004, 0.3, 0.2, 0.4));
                AmbienceKit.AddLoop(x, tink, Frames(flip), 0.10);
                AmbienceKit.Crackle(x, rng, flip + 0.1, 2.0, t => 900.0 * Math.Exp(-t / 0.7), t => 0.09 * Math.Exp(-t / 0.9), 4200.0, 0.9);
                // 摺起來、鏟起來：兩下刮
                for (int k = 0; k < 2; k++)
                {
                    double[] scr = FoleySynth.Unit(FoleySynth.Grains(rng, 0.3, t => 900.0, t => Synth.Swell(t, 0.03, 0.3, 0.15), 0.0012, new[] { (2600.0, 1.2, 1.0) }));
                    AmbienceKit.AddLoop(x, scr, Frames(flip + 7.0 + k * 0.6), 0.06);
                }
            }
            AmbienceKit.FilterLoop(x, MakeHighPass(300.0));
            return AmbienceKit.FinishMono(x, -26.0);
        }

        static Func<double, double> MakeHighPass(double hz)
        {
            Biquad a = Biquad.HighPass(hz, 0.707);
            return x => a.Process(x);
        }

        // ===================================================================================
        // 摩天輪的驅動
        // ===================================================================================

        static SynthClip Wheel()
        {
            const string id = "amb_amuse_wheel";
            double seconds = 2 * WheelJointSeconds; // 45 秒：接頭經過兩次
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "wheel");
            var x = new double[length];
            // 馬達、減速機：50 Hz 一族（100 Hz 最大：馬達的嗡在電源頻率的兩倍）＋齒輪的細鳴（約 310 Hz，很小）。
            // 第一版 50 Hz 的基音最大，試聽的混音整個廣場都有一條 50 Hz 的線，耳機裡像電器的雜音；改成輪胎的轟聲為主、嗡小一點
            double f1 = AmbienceKit.LoopHz(50.0, seconds), fg = AmbienceKit.LoopHz(312.0, seconds), wob = AmbienceKit.LoopHz(0.2, seconds);
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double m = 0.3 * Math.Sin(Synth.TwoPi * f1 * t) + 0.6 * Math.Sin(Synth.TwoPi * 2 * f1 * t + 0.4) + 0.25 * Math.Sin(Synth.TwoPi * 3 * f1 * t + 1.1)
                           + 0.12 * Math.Sin(Synth.TwoPi * fg * t) * (1.0 + 0.3 * Math.Sin(Synth.TwoPi * wob * t));
                x[i] = 0.035 * m;
            }
            // 輪胎壓著輪緣滾：低沉的轟聲（很慢的起伏）
            var rumble = new AmbienceKit.Band(rng, 40.0, 400.0, steep: true);
            var slow = new SmoothRandom(rng, 0.4);
            double[] roll = AmbienceKit.LoopSignal(length, Frames(1.5), Frames(0.4), i => rumble.Next() * (1.0 + 0.25 * slow.Next()));
            double rr = Synth.Rms(roll);
            for (int i = 0; i < length; i++) x[i] += roll[i] / rr * 0.06;
            // 輪緣的接頭經過輪胎：每 22.5 秒一下低沉的「咚」（鋼構的共振）
            for (int k = 0; k < 2; k++)
            {
                double[] clunk = FoleySynth.Unit(FoleySynth.Hit(rng, 1.2, 0.004,
                    new[] { (rng.Range(55.0, 70.0), 1.0, 0.25), (rng.Range(130.0, 160.0), 0.6, 0.18), (rng.Range(310.0, 380.0), 0.3, 0.08) }));
                AmbienceKit.AddLoop(x, clunk, Frames(3.0 + k * WheelJointSeconds), 0.18);
            }
            // 車廂的吊臂偶爾「嘎——」（金屬的摩擦：一黏一滑）
            foreach (double at in new[] { 11.0, 33.5 })
            {
                double[] creak = FoleySynth.Unit(FoleySynth.Creak(rng, rng.Range(0.5, 0.8), rng.Range(330.0, 420.0), 0.12));
                AmbienceKit.AddLoop(x, creak, Frames(at), 0.035);
            }
            return AmbienceKit.FinishMono(x, -26.0);
        }

        // ===================================================================================
        // 摩天輪的車廂裡
        // ===================================================================================

        static SynthClip Gondola()
        {
            const string id = "amb_amuse_gondola";
            double seconds = 2 * WheelJointSeconds;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "gondola");
            // 鋼構傳進來的很低的嗡（只剩 50、100 Hz）：比風聲小 12 dB（第一版和「咚」「嘎」一起照它們自己的 RMS 放大，嗡變成整個檔最大的東西，
            // 耳機裡一直有 50 Hz 的嗡，像電器的雜音，改掉）
            var hum = new double[length];
            double f1 = AmbienceKit.LoopHz(50.0, seconds);
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                hum[i] = Math.Sin(Synth.TwoPi * f1 * t) + 0.6 * Math.Sin(Synth.TwoPi * 2 * f1 * t + 0.5);
            }
            var events = new double[length];
            // 很遠的「咚」（接頭經過驅動，從鋼構傳上來）：輕輕的（第一版比風聲大 13 dB，最高點安靜的時候會嚇一跳）
            for (int k = 0; k < 2; k++)
            {
                double[] clunk = FoleySynth.Unit(FoleySynth.Hit(rng, 1.0, 0.01, new[] { (rng.Range(48.0, 60.0), 1.0, 0.3), (rng.Range(110.0, 130.0), 0.4, 0.2) }));
                AmbienceKit.AddLoop(events, clunk, Frames(8.0 + k * WheelJointSeconds), 1.0);
            }
            // 頭上的吊臂：很近的「嘎」（車廂輕輕晃的時候）
            foreach (double at in new[] { 4.5, 27.0, 38.5 })
            {
                double[] creak = FoleySynth.Unit(FoleySynth.Creak(rng, rng.Range(0.35, 0.6), rng.Range(380.0, 520.0), 0.1));
                AmbienceKit.AddLoop(events, creak, Frames(at), 0.9);
            }
            var mono = new double[length];
            double shum = Synth.Rms(hum);
            for (int i = 0; i < length; i++) mono[i] = hum[i] / shum * 0.12 + events[i] * 1.2;
            // 車廂外的風：輕的「呼——」（左右不相關）＋門縫很輕的口哨
            double[] gust = AmbienceKit.Gusts(SynthRandom.For(id, 0, "gust"), length, 0.35, 7.0, 14.0, 1.5, 3.0, 2.5, 5.0, 0.4, 0.85);
            double[] windL = WindSynth.Air(SynthRandom.For(id, 0, "wind_L"), gust, 120.0, 1500.0);
            double[] windR = WindSynth.Air(SynthRandom.For(id, 0, "wind_R"), gust, 120.0, 1500.0);
            double[] whistle = WindSynth.Whistle(SynthRandom.For(id, 0, "whistle"), gust, 900.0);
            double sw = Synth.Rms(windL), sh = Math.Max(1e-12, Synth.Rms(whistle));
            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                double m = mono[i];
                left[i] = m + windL[i] / sw * 0.5 + whistle[i] / sh * 0.08;
                right[i] = m + windR[i] / sw * 0.5 + whistle[i] / sh * 0.04;
            }
            return AmbienceKit.FinishStereo(left, right, -26.0);
        }

        // ===================================================================================
        // 軟木塞槍
        // ===================================================================================

        static SynthClip Cork(int variant)
        {
            var rng = SynthRandom.For("sfx_amuse_cork", variant, "cork");
            var x = new double[Frames(0.9)];
            double lead = 0.02;
            // 扳機、彈簧：很小的金屬「喀」
            double[] trigger = FoleySynth.Unit(FoleySynth.Modes(rng, 6, 2500.0, 6000.0, 0.004, 0.0002, 0.03, 0.2, 0.3));
            Synth.Add(x, trigger, Frames(lead), 0.25);
            // 「啵」：很短的壓力脈衝（低通的單一脈衝）＋槍管的共振（0.4–0.9 kHz，很快散掉）
            double pop = lead + rng.Range(0.012, 0.02);
            var pulse = new double[Frames(0.08)];
            for (int i = 0; i < pulse.Length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                pulse[i] = Math.Exp(-t / 0.0012) * (1.0 - t / 0.0016 > 0 ? 1.0 : -0.4 * Math.Exp(-(t - 0.0016) / 0.004));
            }
            pulse = FoleySynth.LowPass(FoleySynth.HighPass(pulse, 120.0), 6000.0);
            double[] barrel = FoleySynth.Unit(FoleySynth.Hit(rng, 0.08, 0.0005, new[] { (rng.Range(420.0, 900.0), 1.0, 0.006), (rng.Range(1500.0, 2200.0), 0.4, 0.003) }));
            Synth.Add(x, FoleySynth.Unit(pulse), Frames(pop), 0.9);
            Synth.Add(x, barrel, Frames(pop), 0.45);
            // 打到哪裡：0、1 沒打中（後面的布：低沉的噗）、2、3 打中獎品（叩）、4 打中、獎品倒下來、5 沒打中（擦過獎品台的邊）
            double hit = pop + rng.Range(0.1, 0.15);
            switch (variant % 6)
            {
                case 0:
                case 1:
                {
                    double[] cloth = FoleySynth.Unit(FoleySynth.Burst(rng, 0.06, 0.003, 0.012, 100.0, 900.0));
                    Synth.Add(x, cloth, Frames(hit), 0.25);
                    break;
                }
                case 2:
                case 3:
                {
                    double[] tok = FoleySynth.Unit(FoleySynth.Hit(rng, 0.12, 0.001, new[] { (rng.Range(500.0, 800.0), 1.0, 0.018), (rng.Range(1200.0, 1700.0), 0.5, 0.01) }));
                    Synth.Add(x, tok, Frames(hit), 0.4);
                    break;
                }
                case 4:
                {
                    double[] tok = FoleySynth.Unit(FoleySynth.Hit(rng, 0.12, 0.001, new[] { (rng.Range(500.0, 800.0), 1.0, 0.018), (rng.Range(1200.0, 1700.0), 0.5, 0.01) }));
                    Synth.Add(x, tok, Frames(hit), 0.4);
                    // 倒下來：喀、噠（輕的東西倒在架子上、滾一下）
                    double[] fall1 = FoleySynth.Unit(FoleySynth.Hit(rng, 0.1, 0.001, new[] { (rng.Range(300.0, 450.0), 1.0, 0.02), (rng.Range(900.0, 1200.0), 0.4, 0.01) }));
                    double[] fall2 = FoleySynth.Unit(FoleySynth.Hit(rng, 0.1, 0.001, new[] { (rng.Range(280.0, 420.0), 1.0, 0.018) }));
                    Synth.Add(x, fall1, Frames(hit + 0.22), 0.35);
                    Synth.Add(x, fall2, Frames(hit + 0.34), 0.2);
                    break;
                }
                default:
                {
                    double[] graze = FoleySynth.Unit(FoleySynth.Hit(rng, 0.08, 0.001, new[] { (rng.Range(900.0, 1300.0), 1.0, 0.008) }));
                    Synth.Add(x, graze, Frames(hit), 0.2);
                    break;
                }
            }
            return AmbienceKit.FinishOneShot(x, 0.1, -6.0, lead * 0.5);
        }
    }
}
