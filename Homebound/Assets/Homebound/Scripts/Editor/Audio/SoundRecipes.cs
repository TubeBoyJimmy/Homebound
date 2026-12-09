using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>合成出來的一個聲音檔的內容：交錯的取樣（-1…1）、聲道數、是不是循環。</summary>
    public sealed class SynthClip
    {
        public double[] Samples;
        public int Channels = 1;
        public bool Loop;

        public int FrameCount => Samples.Length / Channels;
        public double Seconds => (double)FrameCount / Synth.SampleRate;
    }

    /// <summary>一個聲音的做法：id、幾個變化、合成函式（變化編號 → 取樣），和一句「為什麼這樣合成會像那個聲音」。</summary>
    public sealed class SoundRecipe
    {
        public string Id;
        public int Variants = 1;
        public int Channels = 1;
        public bool Loop;
        /// <summary>合成的方法（一句話；聲音表的備註、sounds.md 都用這一句）。</summary>
        public string Method;
        public Func<int, SynthClip> Render;

        /// <summary>檔名（不含副檔名）：只有一個變化時就是 id，好幾個時是 id_1、id_2…。</summary>
        public string FileName(int variant) => Variants > 1 ? $"{Id}_{variant + 1}" : Id;
    }

    /// <summary>
    /// 第一批的聲音（DESIGN.md §5 M5 第七批）：每個聲音一個合成函式。沒有錄音、沒有現成的素材、沒有音樂、沒有人聲。
    /// 長度、節奏都照遊戲裡的實際數字（門開關的秒數、列車的軸距和車長、進站的減速），註解寫出處。
    /// 最大值一律調到 −6 dBFS（第 3 節的上限是 −3 dBFS）；遊戲裡實際多大聲由聲音表的音量決定。
    /// </summary>
    public static class SoundRecipes
    {
        /// <summary>每個檔的最大值（dBFS）。</summary>
        public const double PeakDb = -6.0;

        // ---- 列車的幾何和門的時間（和遊戲裡的一樣：TrainExteriorSpec、StationPlatformSpec；這裡是純 C#，所以把數字抄過來，
        //      EditMode 測試會確認兩邊一致）----

        /// <summary>同一個轉向架兩個輪軸的距離（公尺；TrainExteriorSpec.WheelBase）。</summary>
        public const double WheelBase = 2.1;
        /// <summary>同一節車兩個轉向架中心的距離（公尺；TrainExteriorSpec.BogieHalfSpacing × 2）。</summary>
        public const double BogieSpacing = 13.8;
        /// <summary>車廂的間距（公尺；StationPlatformSpec.CarPitch，連結面間 20 公尺）。</summary>
        public const double CarPitch = 20.0;
        /// <summary>一根鋼軌的長度（公尺）：日本在來線常見的 25 公尺定尺軌，每 25 公尺一個接縫（推估：不模仿特定路線）。</summary>
        public const double RailLength = 25.0;
        /// <summary>門打開要幾秒（TrainExteriorSpec.DoorOpenSeconds）：開門聲的滑動照這個長度。</summary>
        public const double DoorOpenSeconds = 1.0;
        /// <summary>門關上要幾秒（TrainExteriorSpec.DoorCloseSeconds）：關門的悶響在這個時間（加上開頭的 0.03 秒）。</summary>
        public const double DoorCloseSeconds = 1.2;
        /// <summary>關門的滑動從第幾秒開始（悶響在 DoorCloseStart + DoorCloseSeconds）。</summary>
        public const double DoorCloseStart = 0.03;

        static readonly List<SoundRecipe> _all = new List<SoundRecipe>
        {
            new SoundRecipe
            {
                Id = "amb_train_run", Channels = 2, Loop = true, Render = AmbTrainRun,
                Method = "車廂裡行駛：低通的粉紅雜訊（車體傳來的隆隆聲，125 Hz 附近加強）＋350／700 Hz 帶通的滾動聲＋很輕的空調嘶聲＋很輕的 680 Hz 方波（馬達）；" +
                         "軌道接縫照 20 m/s、25 公尺鋼軌、轉向架的軸距 2.1 公尺和間距 13.8 公尺排時間，每個輪軸一下低沉的敲擊（衰減的正弦＋濾過的雜訊），" +
                         "所以是「喀咚」一組、約 0.56／0.69 秒交替；10 秒無縫循環",
            },
            new SoundRecipe
            {
                Id = "amb_train_idle", Channels = 2, Loop = true, Render = AmbTrainIdle,
                Method = "停站的車內：空調出風的帶通雜訊（左右不相關）＋空調壓縮機 58.5 Hz 的嗡聲和它的泛音（兩個很接近的頻率慢慢拍頻）＋" +
                         "很輕的空氣壓縮機 7.5 Hz 脈動的低頻雜訊；8 秒無縫循環",
            },
            new SoundRecipe
            {
                Id = "amb_platform", Channels = 2, Loop = true, Render = AmbPlatform,
                Method = "月台：低通的棕色＋粉紅雜訊當城市底噪，帶通雜訊的陣風（慢慢起伏），四台遠方的車經過（帶通雜訊慢慢變大變小、" +
                         "中心頻率往下掃一點、從一邊移到另一邊）；12 秒無縫循環",
            },
            new SoundRecipe
            {
                Id = "train_roll", Loop = true, Render = TrainRoll,
                Method = "在月台邊聽列車滾過：帶通 1 kHz 的粉紅雜訊（輪子和鋼軌的滾動聲，用 25 Hz 的隨機變化做出粗糙感）＋低頻隆隆聲；" +
                         "接縫聲照 15 m/s、車長 20 公尺、每節四個輪軸的位置排時間（「噠噠…噠噠」），聲音比車廂裡尖一點；" +
                         "四節車的長度（5.33 秒）無縫循環。遊戲裡音高、音量跟著列車的速度調",
            },
            new SoundRecipe
            {
                Id = "train_brake", Render = TrainBrake,
                Method = "煞車的摩擦：帶通 1.2 kHz 和 2.2 kHz 的雜訊，用 28 Hz 的隨機變化做出刮擦的顆粒感，上面疊一個很小聲、慢慢往下滑的 1.6 kHz 音" +
                         "（煞車的鳴聲，刻意壓低）；整個用 4 kHz 的四階低通壓掉刺耳的高頻；慢慢收掉，最後停車那一下低沉的晃動",
            },
            new SoundRecipe
            {
                Id = "train_depart", Render = TrainDepart,
                Method = "發車的馬達：基音從 72 Hz 連續滑到約 300 Hz（等加速，頻率和速度成正比）＋2、3、4、6 倍的泛音（各自有一點失諧，聽起來是嗡鳴）＋低通的鋸齒波（電氣的嗡嗡）＋" +
                         "很輕的變頻器帶通雜訊；連續的滑音，沒有一階一階的音階",
            },
            new SoundRecipe
            {
                Id = "door_chime", Render = DoorChime,
                Method = "開關門的提示音：G5（784 Hz）→ D5（587 Hz）兩個音、重複兩次；每個音是正弦＋2 倍和 2.76 倍（像鐘的不諧和泛音）的泛音，" +
                         "高的泛音衰減得快；加一點簡單的殘響",
            },
            new SoundRecipe
            {
                Id = "door_open", Render = DoorOpen,
                Method = "門打開：開頭一下帶通雜訊的「噗咻」（氣壓）；滑動聲是低通和帶通的雜訊，音量照門板的速度（smoothstep 的導數，" +
                         "門 1.0 秒開完，TrainExteriorSpec.DoorOpenSeconds）＋滾輪的細碎顆粒；1.0 秒時碰到門檔輕輕一下",
            },
            new SoundRecipe
            {
                Id = "door_close", Render = DoorClose,
                Method = "門關上：滑動聲照門板的速度（1.2 秒關好，TrainExteriorSpec.DoorCloseSeconds），1.2 秒時兩片門的橡膠邊碰在一起的悶響" +
                         "（82／165／340 Hz 的衰減正弦＋低通雜訊）＋門鎖的一下小喀聲和一點餘震",
            },
            new SoundRecipe
            {
                Id = "car_arrival", Render = CarArrival,
                Method = "快到站的車內提示：同一個音（F5，698 Hz）兩下，柔和的正弦加一點 2 倍、4 倍泛音（像木琴的「咚、咚」）＋簡單的殘響；" +
                         "和開關門的兩個音（高→低）聽得出不同",
            },
            new SoundRecipe
            {
                Id = "step_hard", Variants = StepVariants, Render = StepHard,
                Method = "硬地板的腳步（8 個變化，左右腳各 4 個）：腳跟的悶響（95–135 Hz）＋鞋跟的「叩」（24 個 0.7–6 kHz、很快散掉的不諧和共振）＋接觸瞬間的寬頻雜訊；" +
                         "55–85 毫秒後前腳掌比較輕的一下＋鞋底摩擦的「沙」（2–7 kHz、一黏一滑的顆粒）；4 個早期反射＋很小的短殘響。" +
                         "每一步的力度、時間、共振都不一樣，右腳的鞋跟亮一點；開頭留 20 毫秒給播放時的淡入",
            },
            new SoundRecipe
            {
                Id = "ui_advance", Render = UiAdvance,
                Method = "對話前進：一個很短的正弦「滴」，1150 Hz 在 25 毫秒內滑到 930 Hz，很快衰減，加一點點高頻的雜訊讓它有邊緣",
            },
            new SoundRecipe
            {
                Id = "ui_choice", Render = UiChoice,
                Method = "選項確認：兩個很快的正弦音 E6 → A6（相隔 40 毫秒，像一下「嗶啵」），比對話前進清楚一點",
            },
            new SoundRecipe
            {
                Id = "phone_message", Render = PhoneMessage,
                Method = "手機訊息：兩個音 D6 → G6（相隔 0.13 秒），正弦＋一點 2 倍泛音、中等長度的衰減；起音疊一點調變比 4 的 FM（玻璃的感覺，25 毫秒散掉），加很短的殘響",
            },
        };

        public static IReadOnlyList<SoundRecipe> All => _all;

        public static SoundRecipe Find(string id)
        {
            foreach (SoundRecipe r in _all)
                if (r.Id == id) return r;
            return null;
        }

        static int Frames(double seconds) => Synth.Frames(seconds);

        static SynthClip FinishOneShot(double[] mono, double fadeOutSeconds)
        {
            Synth.HighPassDc(mono, 1);
            Synth.FadeIn(mono, 1, Frames(0.002));
            Synth.FadeOut(mono, 1, Frames(fadeOutSeconds));
            Synth.NormalizePeak(mono, PeakDb);
            return new SynthClip { Samples = mono, Channels = 1, Loop = false };
        }

        static SynthClip FinishLoop(double[] samples, int channels)
        {
            Synth.RemoveMean(samples, channels);
            Synth.NormalizePeak(samples, PeakDb);
            return new SynthClip { Samples = samples, Channels = channels, Loop = true };
        }

        /// <summary>正弦音，頻率是 cycles / 循環長度（整數個週期，循環的接縫就連得起來）。</summary>
        static double LoopFrequency(double wanted, double loopSeconds) => Math.Round(wanted * loopSeconds) / loopSeconds;

        // ===================================================================================
        // 車廂裡行駛（10 秒循環，立體聲）
        // ===================================================================================

        static SynthClip AmbTrainRun(int variant)
        {
            const string id = "amb_train_run";
            const double seconds = 10.0;
            const double speed = 20.0; // m/s（72 km/h）：接縫節奏用的速度
            int length = Frames(seconds);
            int crossfade = Frames(0.8);
            int preroll = Frames(0.5);

            // 1. 隆隆聲（中間）：粉紅雜訊經過兩次 250 Hz 低通＋125 Hz 附近的車體共振，慢慢起伏（0.7 Hz）和粗糙的變化（9 Hz）。
            //    40 Hz 以下濾掉（耳機放不太出來，只會吃掉音量）
            var pink = new PinkNoise(SynthRandom.For(id, variant, "rumble"));
            Biquad lp1 = Biquad.LowPass(250.0, 0.7), lp2 = Biquad.LowPass(250.0, 0.7), body = Biquad.BandPass(125.0, 1.2), hp = Biquad.HighPass(55.0, 0.7);
            var slow = new SmoothRandom(SynthRandom.For(id, variant, "rumble_slow"), 0.7);
            var rough = new SmoothRandom(SynthRandom.For(id, variant, "rumble_rough"), 9.0);
            double[] rumble = Synth.LoopLayer(length, crossfade, preroll, () =>
            {
                double n = pink.Next();
                double x = hp.Process(lp2.Process(lp1.Process(n)) + 0.8 * body.Process(n));
                return x * (1.0 + 0.12 * slow.Next() + 0.06 * rough.Next());
            });
            Synth.ScaleRms(rumble, 0.10);

            // 2. 中頻的滾動聲（左右各自一份，不相關 → 有寬度）：輪子在鋼軌上滾、從地板和窗傳進來的「轟——」，
            //    350 Hz 和 700 Hz 兩段。行駛中車廂裡聽起來最大聲的是這一段（停站的低鳴主要是空調，比它小聲）
            double[] Roar(string side)
            {
                var noise = new PinkNoise(SynthRandom.For(id, variant, "roar_" + side));
                Biquad bp = Biquad.BandPass(700.0, 0.6), low = Biquad.BandPass(350.0, 0.7), lp = Biquad.LowPass(2400.0, 0.7);
                var mod = new SmoothRandom(SynthRandom.For(id, variant, "roar_mod_" + side), 0.5);
                return Synth.ScaleRms(Synth.LoopLayer(length, crossfade, preroll, () =>
                {
                    double n = noise.Next();
                    return lp.Process(bp.Process(n) + 0.7 * low.Process(n)) * (1.0 + 0.15 * mod.Next());
                }), 0.10);
            }
            double[] roarL = Roar("L"), roarR = Roar("R");

            // 3. 很輕的空調（左右不相關）。2026-12-09：低通 4 kHz → 8.5 kHz（原本 5 kHz 以上只有 0.06% 的能量，整個車廂聽起來悶、像隔著一層）
            double[] Air(string side)
            {
                var noise = new PinkNoise(SynthRandom.For(id, variant, "air_" + side));
                Biquad h = Biquad.HighPass(400.0, 0.7), l = Biquad.LowPass(8500.0, 0.7);
                return Synth.ScaleRms(Synth.LoopLayer(length, crossfade, preroll, () => l.Process(h.Process(noise.Next()))), 0.025);
            }
            double[] airL = Air("L"), airR = Air("R");

            // 4. 很輕的馬達聲：680 Hz 的方波（PolyBLEP，只有奇次泛音，像變頻器那種「嗡」）經過 2 kHz 低通，0.5 Hz 的輕微顫音。
            //    10 秒裡是整數個週期（顫音也是），接得起來；低通在環上濾
            var whine = new double[length];
            double fw = LoopFrequency(680.0, seconds);
            var square = new Oscillator(Oscillator.Shape.Square);
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                whine[i] = square.Next(fw + 1.5 * Math.Sin(Synth.TwoPi * 0.5 * t));
            }
            Synth.FilterCircular(whine, Biquad.LowPass(2000.0, 0.7));
            Synth.ScaleRms(whine, 0.008);

            // 5. 軌道接縫：玩家在車廂中間，前後兩個轉向架離他一樣遠。一個接縫：前轉向架的兩個輪軸（相隔 2.1 m）→ 13.8 m 後後轉向架的兩個輪軸；
            //    下一個接縫在 25 m 後。前一節的後轉向架、後一節的前轉向架離得遠，很小聲、比較悶。
            var joints = new double[length];
            var rng = SynthRandom.For(id, variant, "joints");
            double cycle = RailLength / speed;          // 1.25 秒一個接縫
            double axleGap = WheelBase / speed;         // 0.105 秒
            double bogieGap = BogieSpacing / speed;     // 0.69 秒
            double neighbourGap = (CarPitch - BogieSpacing) / speed; // 0.31 秒（連結面兩邊的轉向架）
            int cycles = (int)Math.Round(seconds / cycle);
            for (int k = 0; k < cycles; k++)
            {
                double t0 = 0.30 + k * cycle;
                // 偶爾一個接縫比較平（焊得好），輕一點：不要每一下都一樣
                double joint = k == 3 ? 0.55 : k == 6 ? 0.8 : rng.Vary(0.10);
                AddJointPair(joints, rng, t0, axleGap, 1.0 * joint, near: true);
                AddJointPair(joints, rng, t0 + bogieGap, axleGap, 0.92 * joint, near: true);
                AddJointPair(joints, rng, t0 - neighbourGap, axleGap, 0.22 * joint, near: false);
                AddJointPair(joints, rng, t0 + bogieGap + neighbourGap, axleGap, 0.20 * joint, near: false);
            }
            Synth.ScalePeak(joints, 0.95);

            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                double center = rumble[i] + joints[i] + whine[i];
                left[i] = center + roarL[i] + airL[i];
                right[i] = center + roarR[i] + airR[i];
            }
            return FinishLoop(Synth.Interleave(left, right), 2);
        }

        /// <summary>一個轉向架的兩個輪軸壓過接縫：「喀」（第一軸，亮一點）「咚」（第二軸，低一點、圓一點）。畫在環上。</summary>
        static void AddJointPair(double[] loop, SynthRandom rng, double t, double axleGap, double amp, bool near)
        {
            for (int axle = 0; axle < 2; axle++)
            {
                double k = axle == 0 ? 1.0 : 0.88;
                double bright = near ? (axle == 0 ? 1.0 : 0.6) : 0.25;
                // 車體被敲一下：75／140／300 Hz 的衰減正弦（地板和車體的共振）＋500 Hz 附近的悶響＋一點點 1.8 kHz 的「喀」
                var modes = new[]
                {
                    (75.0 * k * rng.Vary(0.05), 0.55, 0.070),
                    (140.0 * k * rng.Vary(0.05), 0.60, 0.045),
                    (300.0 * k * rng.Vary(0.06), 0.50 * (near ? 1.0 : 0.5), 0.030),
                };
                // 中頻（500 Hz 的悶響、1.8 kHz 的「喀」）多一點：頭盔、耳機的小喇叭放不太出 100 Hz 以下，節奏要靠中頻聽出來
                var noises = new[]
                {
                    (500.0 * k, 0.9, 0.90 * (near ? 1.0 : 0.5), 0.030),
                    (1800.0 * k, 1.4, 0.25 * bright, 0.008),
                };
                double[] hit = Synth.Impact(rng, 0.40, 0.0015, modes, noises, pitchDrop: 0.08);
                double jitter = rng.Range(-0.004, 0.004);
                double gain = amp * (axle == 0 ? 1.0 : 0.9) * rng.Vary(0.08);
                Synth.AddCircular(loop, hit, Frames(t + axle * axleGap + jitter), gain);
            }
        }

        // ===================================================================================
        // 停站的車內（8 秒循環，立體聲）
        // ===================================================================================

        static SynthClip AmbTrainIdle(int variant)
        {
            const string id = "amb_train_idle";
            const double seconds = 8.0;
            int length = Frames(seconds);
            int crossfade = Frames(0.8);
            int preroll = Frames(0.5);

            // 1. 空調的出風（左右不相關）：200 Hz 以上、800 Hz 附近最多的雜訊，慢慢一點點起伏
            double[] Airflow(string side)
            {
                var noise = new PinkNoise(SynthRandom.For(id, variant, "air_" + side));
                // 2026-12-09：低通 5 kHz → 9.5 kHz（出風口的嘶聲本來就有高頻；太低聽起來悶）
                Biquad h = Biquad.HighPass(180.0, 0.7), bp = Biquad.BandPass(800.0, 0.5), l = Biquad.LowPass(9500.0, 0.7);
                var mod = new SmoothRandom(SynthRandom.For(id, variant, "air_mod_" + side), 0.4);
                return Synth.ScaleRms(Synth.LoopLayer(length, crossfade, preroll, () =>
                    l.Process(bp.Process(h.Process(noise.Next()))) * (1.0 + 0.05 * mod.Next())), 0.10);
            }
            double[] airL = Airflow("L"), airR = Airflow("R");

            // 2. 空調壓縮機的嗡聲：58.5 Hz 和 58.625 Hz（8 秒拍一次）＋泛音；8 秒裡都是整數個週期
            var hum = new double[length];
            double f1 = LoopFrequency(58.5, seconds), f2 = LoopFrequency(58.625, seconds);
            double[] harmonics = { 1.0, 0.6, 0.35, 0.2, 0.1 };
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double s = 0.0;
                for (int h = 0; h < harmonics.Length; h++)
                {
                    s += harmonics[h] * Math.Sin(Synth.TwoPi * f1 * (h + 1) * t + h * 0.7);
                    s += 0.5 * harmonics[h] * Math.Sin(Synth.TwoPi * f2 * (h + 1) * t + h * 1.3);
                }
                hum[i] = s;
            }
            Synth.ScaleRms(hum, 0.06);

            // 3. 空氣壓縮機：低通的棕色雜訊，用 7.5 Hz 的脈動調音量（「嗡嗡嗡」的低鳴）
            var brown = new BrownNoise(SynthRandom.For(id, variant, "compressor"));
            Biquad clp = Biquad.LowPass(180.0, 0.8), chp = Biquad.HighPass(35.0, 0.7);
            double pulse = LoopFrequency(7.5, seconds);
            int index = -preroll;
            double[] compressor = Synth.LoopLayer(length, crossfade, preroll, () =>
            {
                double t = (double)index++ / Synth.SampleRate;
                double p = 0.5 - 0.5 * Math.Cos(Synth.TwoPi * pulse * t);
                return chp.Process(clp.Process(brown.Next())) * (0.55 + 0.45 * p * p);
            });
            Synth.ScaleRms(compressor, 0.045);

            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                double center = hum[i] + compressor[i];
                left[i] = center + airL[i];
                right[i] = center + airR[i];
            }
            return FinishLoop(Synth.Interleave(left, right), 2);
        }

        // ===================================================================================
        // 月台（12 秒循環，立體聲）
        // ===================================================================================

        static SynthClip AmbPlatform(int variant)
        {
            const string id = "amb_platform";
            const double seconds = 12.0;
            int length = Frames(seconds);
            int crossfade = Frames(1.0);
            int preroll = Frames(0.5);

            // 1. 城市底噪：低通的棕色＋粉紅雜訊（左右大部分相同，一點點不同）
            var brown = new BrownNoise(SynthRandom.For(id, variant, "city_brown"));
            var pinkCity = new PinkNoise(SynthRandom.For(id, variant, "city_pink"));
            Biquad cl = Biquad.LowPass(380.0, 0.7), ch = Biquad.HighPass(45.0, 0.7);
            var cityMod = new SmoothRandom(SynthRandom.For(id, variant, "city_mod"), 0.12);
            double[] city = Synth.ScaleRms(Synth.LoopLayer(length, crossfade, preroll, () =>
                ch.Process(cl.Process(brown.Next() * 0.3 + pinkCity.Next())) * (1.0 + 0.2 * cityMod.Next())), 0.10);
            double[] CityEdge(string side)
            {
                var noise = new PinkNoise(SynthRandom.For(id, variant, "city_edge_" + side));
                Biquad l = Biquad.LowPass(500.0, 0.7);
                return Synth.ScaleRms(Synth.LoopLayer(length, crossfade, preroll, () => l.Process(noise.Next())), 0.03);
            }
            double[] cityL = CityEdge("L"), cityR = CityEdge("R");

            // 2. 風：帶通 350 Hz 的雜訊，陣風用 0.15 Hz 的慢變化控制（左右不相關）
            double[] Wind(string side)
            {
                var noise = new PinkNoise(SynthRandom.For(id, variant, "wind_" + side));
                Biquad bp = Biquad.BandPass(350.0, 0.5), lp = Biquad.LowPass(1200.0, 0.7);
                var gust = new SmoothRandom(SynthRandom.For(id, variant, "gust_" + side), 0.15);
                return Synth.ScaleRms(Synth.LoopLayer(length, crossfade, preroll, () =>
                {
                    double g = 0.5 + 0.5 * gust.Next();
                    return lp.Process(bp.Process(noise.Next())) * (0.35 + 0.65 * g * g);
                }), 0.055);
            }
            double[] windL = Wind("L"), windR = Wind("R");

            // 3. 遠方的車經過：帶通雜訊慢慢變大再變小（3.5–5 秒），中心頻率往下掃一點（遠去），從一邊移到另一邊。畫在環上
            var carL = new double[length];
            var carR = new double[length];
            var rng = SynthRandom.For(id, variant, "traffic");
            double[] starts = { 0.6, 3.6, 6.4, 9.6 };
            foreach (double start in starts)
            {
                double duration = rng.Range(3.5, 5.0);
                double center = rng.Range(450.0, 800.0);
                double panFrom = rng.Bipolar() * 0.7;
                double panTo = -panFrom * rng.Range(0.6, 1.0);
                double level = rng.Range(0.7, 1.0);
                var noise = new PinkNoise(SynthRandom.For(id, variant, "car_" + start));
                Biquad body = new Biquad(), tire = Biquad.BandPass(1800.0, 0.8), low = Biquad.LowPass(5000.0, 0.7);
                int n = Frames(duration);
                var mono = new double[n];
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / n;
                    body.SetBandPass(center * (1.08 - 0.16 * t), 0.7);
                    double x = noise.Next();
                    double env = Synth.RaisedCosine(Math.Min(t / 0.55, (1.0 - t) / 0.45));
                    mono[i] = low.Process(body.Process(x) + 0.3 * tire.Process(x)) * env * env * level;
                }
                var monoL = new double[n];
                var monoR = new double[n];
                for (int i = 0; i < n; i++)
                {
                    (double gl, double gr) = Synth.Pan(Synth.Lerp(panFrom, panTo, (double)i / n));
                    monoL[i] = mono[i] * gl;
                    monoR[i] = mono[i] * gr;
                }
                Synth.AddCircular(carL, monoL, Frames(start), 1.0);
                Synth.AddCircular(carR, monoR, Frames(start), 1.0);
            }
            double carRms = Math.Sqrt((Synth.Rms(carL) * Synth.Rms(carL) + Synth.Rms(carR) * Synth.Rms(carR)) / 2.0);
            double carGain = carRms > 0 ? 0.075 / carRms : 0.0;

            // 4. 一點點很高的空氣聲（開闊感）。2026-12-09：3.5–9 kHz → 2.5–15 kHz、0.008 → 0.011（原本 5 kHz 以上只有 0.12%）
            double[] Hiss(string side)
            {
                var noise = new PinkNoise(SynthRandom.For(id, variant, "hiss_" + side));
                Biquad h = Biquad.HighPass(2500.0, 0.7), l = Biquad.LowPass(15000.0, 0.7);
                return Synth.ScaleRms(Synth.LoopLayer(length, crossfade, preroll, () => l.Process(h.Process(noise.Next()))), 0.011);
            }
            double[] hissL = Hiss("L"), hissR = Hiss("R");

            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                left[i] = city[i] + cityL[i] + windL[i] + carL[i] * carGain + hissL[i];
                right[i] = city[i] + cityR[i] + windR[i] + carR[i] * carGain + hissR[i];
            }
            return FinishLoop(Synth.Interleave(left, right), 2);
        }

        // ===================================================================================
        // 列車滾過（月台上聽；5.33 秒循環，單聲道）
        // ===================================================================================

        static SynthClip TrainRoll(int variant)
        {
            const string id = "train_roll";
            const double speed = 15.0;                      // 參考速度（m/s）：遊戲裡用音高對應實際的速度
            const int cars = 4;
            double seconds = cars * CarPitch / speed;       // 4 節車的長度 = 5.333… 秒
            int length = Frames(seconds);
            int crossfade = Frames(0.6);
            int preroll = Frames(0.5);

            // 1. 滾動聲：粉紅雜訊帶通 1 kHz，粗糙（25 Hz）和慢的（2 Hz）隨機變化
            var pink = new PinkNoise(SynthRandom.For(id, variant, "roll"));
            // 2026-12-09：低通 5 kHz → 9 kHz；25 Hz 的隨機調幅 ±18% → ±10%（1–4 kHz 的包絡在 15–80 Hz 的調變是穩定雜訊的 2.3 倍，聽起來沙沙、像失真）
            Biquad bp = Biquad.BandPass(1000.0, 0.55), lp = Biquad.LowPass(9000.0, 0.7), lowMid = Biquad.BandPass(380.0, 0.7);
            var rough = new SmoothRandom(SynthRandom.For(id, variant, "rough"), 25.0);
            var slow = new SmoothRandom(SynthRandom.For(id, variant, "slow"), 2.0);
            double[] roll = Synth.ScaleRms(Synth.LoopLayer(length, crossfade, preroll, () =>
            {
                double n = pink.Next();
                return lp.Process(bp.Process(n) + 0.5 * lowMid.Process(n)) * (1.0 + 0.10 * rough.Next() + 0.10 * slow.Next());
            }), 0.10);

            // 2. 低頻隆隆聲
            var brown = new BrownNoise(SynthRandom.For(id, variant, "rumble"));
            Biquad rl = Biquad.LowPass(180.0, 0.7), rh = Biquad.HighPass(45.0, 0.7);
            double[] rumble = Synth.ScaleRms(Synth.LoopLayer(length, crossfade, preroll, () => rh.Process(rl.Process(brown.Next()))), 0.06);

            // 3. 接縫聲：月台邊的人前面有一個接縫，每個輪軸經過時「噠」一下。每節車的四個輪軸在車長方向的位置（從車廂的一端量）：
            //    兩個轉向架中心離車廂中心 ±6.9 m、輪軸再 ±1.05 m → 2.05、4.15、15.85、17.95 m，所以是「噠噠」（0.14 秒）…（0.78 秒）…「噠噠」（0.27 秒）
            var clacks = new double[length];
            var rng = SynthRandom.For(id, variant, "clacks");
            double[] axles = { 10.0 - BogieSpacing / 2 - WheelBase / 2, 10.0 - BogieSpacing / 2 + WheelBase / 2,
                               10.0 + BogieSpacing / 2 - WheelBase / 2, 10.0 + BogieSpacing / 2 + WheelBase / 2 };
            for (int car = 0; car < cars; car++)
            {
                foreach (double x in axles)
                {
                    double t = (car * CarPitch + x) / speed + rng.Range(-0.003, 0.003);
                    var modes = new[] { (185.0 * rng.Vary(0.05), 0.6, 0.030), (420.0 * rng.Vary(0.05), 0.4, 0.020) };
                    // 車外聽的「噠」比車廂裡脆：1.3 kHz 的雜訊和 3 kHz 的喀聲多一點
                    var noises = new[] { (1300.0, 1.0, 1.2, 0.020), (3000.0, 1.2, 0.25, 0.004) };
                    double[] hit = Synth.Impact(rng, 0.25, 0.0012, modes, noises, pitchDrop: 0.05);
                    Synth.AddCircular(clacks, hit, Frames(t), rng.Vary(0.15));
                }
            }
            // 接縫的「噠」不要有太多很高的成分（尖）：二階低通 9 kHz，在環上濾（接縫照樣連得起來）。2026-12-09 以前是 6 kHz 的四階，太悶
            Synth.FilterCircular(clacks, Biquad.LowPass(9000.0, 0.7));
            Synth.ScalePeak(clacks, 0.9);

            // 4. 很輕的馬達聲（整數個週期）
            var whine = new double[length];
            double fw = LoopFrequency(517.5, seconds);
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                whine[i] = Math.Sin(Synth.TwoPi * fw * t) + 0.35 * Math.Sin(Synth.TwoPi * 2.0 * fw * t + 0.4);
            }
            Synth.ScaleRms(whine, 0.015);

            var mono = new double[length];
            for (int i = 0; i < length; i++) mono[i] = roll[i] + rumble[i] + clacks[i] + whine[i];
            return FinishLoop(mono, 1);
        }

        // ===================================================================================
        // 煞車（約 2.5 秒，單聲道）
        // ===================================================================================

        static SynthClip TrainBrake(int variant)
        {
            const string id = "train_brake";
            const double seconds = 2.55;
            int n = Frames(seconds);
            var result = new double[n];

            // 摩擦聲：兩個帶通的雜訊，用 28 Hz（刮擦的顆粒）和 3 Hz（壓力的變化）的隨機變化調音量
            var pink = new PinkNoise(SynthRandom.For(id, variant, "friction"));
            // 耳朵最敏感（最容易覺得刺耳）的 3–6 kHz：4 kHz 附近輕輕壓 4 dB，再用 7.5 kHz 的二階低通收掉最尖的部分。
            // 2026-12-09 以前是 4 kHz 的四階低通：8 kHz 以上完全沒有、5 kHz 以上只有 0.09%，像隔著一面牆
            Biquad b1 = Biquad.BandPass(1200.0, 0.8), b2 = Biquad.BandPass(2200.0, 1.1), lp = Biquad.LowPass(7500.0, 0.7),
                hp = Biquad.HighPass(300.0, 0.7);
            Eq presence = Eq.Peak(4000.0, -4.0, 0.8);
            Biquad sheen = Biquad.BandPass(5200.0, 0.9);
            var grain = new SmoothRandom(SynthRandom.For(id, variant, "grain"), 28.0);
            var pressure = new SmoothRandom(SynthRandom.For(id, variant, "pressure"), 3.0);
            var friction = new double[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double x = pink.Next();
                double s = hp.Process(presence.Process(lp.Process(b1.Process(x) + 0.5 * b2.Process(x) + 0.12 * sheen.Process(x))));
                double env = Synth.RaisedCosine(t / 0.25) * (1.0 - 0.35 * Math.Min(1.0, t / 2.2)) * Synth.RaisedCosine((seconds - 0.05 - t) / 0.85);
                // 刮擦的顆粒：±35% → ±18%（調幅太深的時候聽起來像失真的「啪啦啪啦」）
                friction[i] = s * env * (1.0 + 0.18 * grain.Next() + 0.15 * pressure.Next());
            }
            Synth.ScalePeak(friction, 1.0);

            // 煞車的鳴聲：很小聲、慢慢往下滑一點（速度變慢），有一點顫動；只在中段出現
            var squeal = new double[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double f = 1580.0 * (1.0 - 0.03 * t / seconds) * (1.0 + 0.004 * Math.Sin(Synth.TwoPi * 5.5 * t));
                phase += Synth.TwoPi * f / Synth.SampleRate;
                double env = Synth.Swell(t - 0.4, 0.6, 1.9, 0.6);
                squeal[i] = env * (Math.Sin(phase) + 0.25 * Math.Sin(2.0 * phase + 0.3));
            }
            Synth.ScalePeak(squeal, 0.16);

            // 停住的那一下：低沉的晃動
            var rng = SynthRandom.For(id, variant, "settle");
            double[] settle = Synth.Impact(rng, 0.40, 0.02, new[] { (72.0, 1.0, 0.09), (140.0, 0.45, 0.05) },
                new[] { (320.0, 0.7, 0.25, 0.04) });
            Synth.ScalePeak(settle, 1.0);

            for (int i = 0; i < n; i++) result[i] = friction[i] + squeal[i];
            Synth.Add(result, settle, Frames(2.05), 0.22);
            return FinishOneShot(result, 0.08);
        }

        // ===================================================================================
        // 發車的馬達（約 5 秒，單聲道）
        // ===================================================================================

        static SynthClip TrainDepart(int variant)
        {
            const string id = "train_depart";
            const double seconds = 5.0;
            int n = Frames(seconds);
            var result = new double[n];
            (double ratio, double amp, double detune)[] partials =
            {
                (1.0, 1.0, 0.0), (2.0, 0.45, 0.004), (3.0, 0.30, -0.003), (4.0, 0.15, 0.002), (6.0, 0.08, -0.002),
            };
            var phases = new double[partials.Length];
            var buzzNoise = new PinkNoise(SynthRandom.For(id, variant, "inverter"));
            Biquad buzz = Biquad.BandPass(1200.0, 1.5), smooth = Biquad.LowPass(6000.0, 0.7), sawSoft = Biquad.LowPass(1500.0, 0.7);
            // 電氣的「嗡嗡」：同一個頻率的鋸齒波（PolyBLEP，所有的泛音都有），低通 1.5 kHz、小聲地疊在泛音上面
            var saw = new Oscillator(Oscillator.Shape.Saw);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                // 等加速：速度和時間成正比，馬達的頻率也是（一開始稍微慢一點，像剛通電）
                double f = 72.0 + 230.0 * Math.Pow(t / seconds, 1.1);
                double s = 0.0;
                for (int p = 0; p < partials.Length; p++)
                {
                    phases[p] += Synth.TwoPi * f * partials[p].ratio * (1.0 + partials[p].detune) / Synth.SampleRate;
                    s += partials[p].amp * Math.Sin(phases[p]);
                }
                s += 0.2 * sawSoft.Process(saw.Next(f * 2.0));
                double inverter = buzz.Process(buzzNoise.Next()) * (0.6 + 0.4 * Math.Abs(Math.Sin(phases[0])));
                double env = Synth.RaisedCosine(t / 0.25) * (0.8 + 0.2 * Math.Min(1.0, t / 2.0)) * Synth.RaisedCosine((seconds - t) / 1.6);
                result[i] = smooth.Process(s + 0.9 * inverter) * env;
            }
            return FinishOneShot(result, 0.05);
        }

        // ===================================================================================
        // 開關門的提示音（約 1.6 秒）
        // ===================================================================================

        static SynthClip DoorChime(int variant)
        {
            const double seconds = 1.65;
            var dry = new double[Frames(seconds)];
            (double at, double freq, double amp)[] notes =
            {
                (0.020, 783.99, 1.0), (0.370, 587.33, 0.95), (0.770, 783.99, 1.0), (1.120, 587.33, 0.95),
            };
            foreach ((double at, double freq, double amp) in notes)
            {
                double[] tone = Synth.Tone(freq, 1.2, 0.004, new[] { (1.0, 1.0, 0.42), (2.0, 0.18, 0.18), (2.76, 0.06, 0.08), (5.4, 0.015, 0.03) });
                Synth.Add(dry, tone, Frames(at), amp);
            }
            double[] wet = Synth.Reverb(dry, 0.6, 0.18, 0.35, 0.0);
            return FinishOneShot(wet, 0.25);
        }

        // ===================================================================================
        // 門打開（約 1.3 秒）、門關上（約 1.6 秒）
        // ===================================================================================

        /// <summary>門板滑動的速度（0…1）：位移是 smoothstep（TrainExteriorSpec.DoorDisplacement），速度是它的導數 6u(1−u)，正規化到最大 1。</summary>
        static double DoorSpeed(double t, double start, double duration)
        {
            double u = (t - start) / duration;
            if (u <= 0.0 || u >= 1.0) return 0.0;
            return 4.0 * u * (1.0 - u);
        }

        /// <summary>
        /// 門板滑動的聲音：滾輪在軌道上的「沙——」（帶通 700 Hz 的雜訊＋一點低頻）＋細碎的顆粒＋很輕的馬達嗡聲。
        /// 音量跟著門板的速度，但不會掉到 0（門關到底那一刻還在動，聲音不能在悶響之前斷掉）；開始和結束用短的餘弦淡入淡出。
        /// </summary>
        static double[] DoorSlide(string id, int variant, int n, double start, double duration, double amp)
        {
            var result = new double[n];
            var pink = new PinkNoise(SynthRandom.For(id, variant, "slide"));
            var brown = new BrownNoise(SynthRandom.For(id, variant, "slide_low"));
            // 2026-12-09：整體的低通 3.5 kHz → 8 kHz、滾輪顆粒的低通 3 kHz → 6 kHz，再加一層很小的滾輪嘶聲（3 kHz 以上）。
            // 原本 99% 的能量在 2–3.4 kHz 以下，聽起來像隔著毛毯
            Biquad bp = Biquad.BandPass(700.0, 0.7), low = Biquad.LowPass(200.0, 0.7), lowHp = Biquad.HighPass(60.0, 0.7),
                tick = Biquad.BandPass(1400.0, 1.2), tickSoft = Biquad.LowPass(6000.0, 0.7), top = Biquad.LowPass(8000.0, 0.7),
                hissHp = Biquad.HighPass(3000.0, 0.7);
            var hissNoise = new PinkNoise(SynthRandom.For(id, variant, "slide_hiss"));
            var rng = SynthRandom.For(id, variant, "rollers");
            var wobble = new SmoothRandom(SynthRandom.For(id, variant, "wobble"), 12.0);
            double tickTarget = 0.0, tickEnv = 0.0;
            double humPhase = 0.0;
            double attack = Math.Exp(-1.0 / (0.0008 * Synth.SampleRate));
            double decay = Math.Exp(-1.0 / (0.006 * Synth.SampleRate));
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double v = DoorSpeed(t, start, duration);
                // 滑到底再多 5 毫秒，接上悶響（中間不能有一段沒聲音）
                double gate = Synth.Swell(t - start, 0.06, duration + 0.005, 0.010);
                double level = gate * (0.35 + 0.65 * v) * (1.0 + 0.08 * wobble.Next());
                // 滾輪的細碎顆粒：速度越快越密；每一粒有 0.8 毫秒的起音（不會喀一聲）
                if (rng.NextDouble() < 50.0 * v / Synth.SampleRate) tickTarget = rng.Range(0.5, 1.0);
                tickEnv = tickTarget + (tickEnv - tickTarget) * attack;
                tickTarget *= decay;
                humPhase += Synth.TwoPi * 118.0 / Synth.SampleRate;
                double hum = (Math.Sin(humPhase) + 0.4 * Math.Sin(2.0 * humPhase)) * 0.05 * gate * v;
                double slide = bp.Process(pink.Next()) + 0.35 * lowHp.Process(low.Process(brown.Next())) + 0.10 * hissHp.Process(hissNoise.Next());
                double grains = tickEnv * tickSoft.Process(tick.Process(rng.Bipolar()));
                result[i] = top.Process(level * slide + 0.3 * gate * grains + hum);
            }
            // 滑動聲的最大值定在 amp（和後面的悶響、門檔、氣壓聲的比例才好調）
            return Synth.ScalePeak(result, amp);
        }

        static SynthClip DoorOpen(int variant)
        {
            const string id = "door_open";
            const double seconds = 1.3;
            const double duration = DoorOpenSeconds;
            int n = Frames(seconds);
            var result = DoorSlide(id, variant, n, 0.04, duration, 0.40);

            // 氣壓的「噗咻」：中高頻和中低頻兩段帶通雜訊，很快起來、0.06–0.09 秒衰減
            var air = new PinkNoise(SynthRandom.For(id, variant, "air"));
            Biquad hi = Biquad.BandPass(1800.0, 0.7), lo = Biquad.BandPass(500.0, 0.8), soft = Biquad.LowPass(11000.0, 0.7);
            var puff = new double[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate - 0.02;
                double x = air.Next();
                puff[i] = soft.Process(0.55 * Synth.Strike(t, 0.004, 0.06) * hi.Process(x) + 0.35 * Synth.Strike(t, 0.005, 0.09) * lo.Process(x));
            }
            Synth.ScalePeak(puff, 0.45);
            Synth.Add(result, puff, 0, 1.0);

            // 開到底：碰到門檔輕輕一下
            var rng = SynthRandom.For(id, variant, "stop");
            double[] stop = Synth.Impact(rng, 0.25, 0.002, new[] { (140.0, 1.0, 0.04), (310.0, 0.4, 0.02) }, new[] { (700.0, 1.0, 0.4, 0.015) });
            Synth.ScalePeak(stop, 1.0);
            Synth.Add(result, stop, Frames(0.04 + duration), 0.30);
            return FinishOneShot(result, 0.08);
        }

        static SynthClip DoorClose(int variant)
        {
            const string id = "door_close";
            const double seconds = 1.6;
            const double duration = DoorCloseSeconds;
            int n = Frames(seconds);
            var result = DoorSlide(id, variant, n, DoorCloseStart, duration, 0.30);

            // 開始關的時候一點點氣壓聲
            var air = new PinkNoise(SynthRandom.For(id, variant, "air"));
            Biquad hi = Biquad.BandPass(1500.0, 0.8);
            var puff = new double[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate - 0.02;
                puff[i] = Synth.Strike(t, 0.004, 0.04) * hi.Process(air.Next());
            }
            Synth.ScalePeak(puff, 0.20);
            Synth.Add(result, puff, 0, 1.0);

            // 關到底：兩片門的橡膠邊碰在一起的悶響＋門鎖的小喀聲＋一點餘震
            var rng = SynthRandom.For(id, variant, "thump");
            double[] thump = Synth.Impact(rng, 0.40, 0.003,
                new[] { (82.0, 1.0, 0.075), (165.0, 0.55, 0.045), (340.0, 0.25, 0.025) },
                new[] { (600.0, 0.8, 0.5, 0.03), (250.0, 0.7, 0.3, 0.05) }, pitchDrop: 0.06);
            Synth.ScalePeak(thump, 1.0);
            double hitAt = DoorCloseStart + duration;
            Synth.Add(result, thump, Frames(hitAt), 0.85);
            double[] latch = Synth.Impact(rng, 0.05, 0.0008, Array.Empty<(double, double, double)>(), new[] { (2300.0, 1.3, 1.0, 0.004) });
            Synth.ScalePeak(latch, 1.0);
            Synth.Add(result, latch, Frames(hitAt + 0.025), 0.10);
            foreach (double after in new[] { 0.06, 0.10 })
            {
                double[] rattle = Synth.Impact(rng, 0.08, 0.001, new[] { (260.0 * rng.Vary(0.1), 1.0, 0.015) }, Array.Empty<(double, double, double, double)>());
                Synth.ScalePeak(rattle, 1.0);
                Synth.Add(result, rattle, Frames(hitAt + after), 0.10);
            }
            return FinishOneShot(result, 0.10);
        }

        // ===================================================================================
        // 快到站的提示音（約 1.2 秒）
        // ===================================================================================

        static SynthClip CarArrival(int variant)
        {
            const double seconds = 1.2;
            var dry = new double[Frames(seconds)];
            foreach (double at in new[] { 0.02, 0.44 })
            {
                double[] tone = Synth.Tone(698.46, 0.9, 0.006, new[] { (1.0, 1.0, 0.26), (2.0, 0.12, 0.10), (4.0, 0.03, 0.04) });
                Synth.Add(dry, tone, Frames(at), 1.0);
            }
            double[] wet = Synth.Reverb(dry, 0.5, 0.15, 0.35, 0.0);
            return FinishOneShot(wet, 0.2);
        }

        // ===================================================================================
        // 腳步（硬地板，8 個變化：0、2、4、6 是左腳，1、3、5、7 是右腳）
        // ===================================================================================

        /// <summary>腳步的變化數：左右腳各 4 個（FootstepAudio 左右輪流；同一隻腳裡隨機、不連續兩次同一個）。</summary>
        public const int StepVariants = 8;

        /// <summary>
        /// 硬地板的一步（2026-12-09 重做；舊的是兩個衰減的正弦＋窄帶的雜訊，聽起來很假）。真的腳步是幾層疊起來的：
        /// <list type="number">
        /// <item>腳跟落地的悶響：身體的重量經過鞋跟壓到地板（95–135 Hz、12–18 毫秒散掉；撞下去那一瞬間音高高一點）。</item>
        /// <item>鞋跟的「叩」：硬鞋跟和地磚之間很多個不諧和的共振（24 個，0.7–6 kHz 隨機散開、1 kHz 約 9 毫秒散掉、高的更快）——有材質感、沒有音高。</item>
        /// <item>接觸瞬間的寬頻雜訊（1–2 毫秒，1.5 kHz 以上）：起音清楚，不悶。</item>
        /// <item>55–85 毫秒後前腳掌著地：比較輕的第二下（模態少一點、低一點）＋鞋底和地面的摩擦「沙」（2–7 kHz 的雜訊，
        /// 一連串很小的「黏、滑」顆粒，30–60 毫秒）。</item>
        /// <item>很短的室內反射：4 個 7–24 毫秒的早期反射（越晚越小、越悶）＋很小的密殘響（RT60 0.25 秒）。</item>
        /// </list>
        /// 每一步的力度、腳跟到前腳掌的時間、共振的位置、摩擦的長短都不一樣；左右腳的鞋跟磨損不一樣（右腳亮一點、摩擦少一點）。
        /// 開頭留 20 毫秒給播放的淡入。
        /// </summary>
        static SynthClip StepHard(int variant)
        {
            const string id = "step_hard";
            const double lead = 0.02;
            const double seconds = 0.30;
            bool right = variant % 2 == 1;
            var rng = SynthRandom.For(id, variant, "step");
            int n = Frames(seconds);
            var dry = new double[n];

            double force = rng.Range(0.82, 1.0);
            double shoe = right ? 1.035 : 0.975;
            double toeAt = lead + rng.Range(0.055, 0.085);
            double scuffAmp = rng.Range(0.55, 0.9) * (right ? 0.8 : 1.0);

            // 1. 腳跟的悶響
            double[] thud = Synth.Impact(rng, 0.25, 0.0015,
                new[] { (rng.Range(95.0, 135.0), 1.0, rng.Range(0.012, 0.018)), (rng.Range(210.0, 290.0), 0.40, 0.008) },
                Array.Empty<(double, double, double, double)>(), pitchDrop: 0.12);
            Synth.ScalePeak(thud, 1.0);
            // 2. 鞋跟的「叩」
            // 共振散得很快（1 kHz 約 9 毫秒）、數量多：太慢、太少的話每一個都聽得出音高，會像敲玻璃
            double[] tock = ManyModes(rng, 24, 700.0 * shoe, 6000.0 * shoe, 0.009, 0.0002, 0.08);
            Synth.ScalePeak(tock, 1.0);
            // 3. 接觸瞬間
            double[] contact = NoiseBurst(rng, 0.012, 0.0012, 1500.0 * shoe);
            Synth.ScalePeak(contact, 1.0);
            // 比例：聽到的主要是鞋跟的「叩」（1–3 kHz），悶響是「感覺」得到的重量（耳機裡太大會變成「咚咚」的鼓聲）
            Synth.Add(dry, thud, Frames(lead), 0.50 * force);
            Synth.Add(dry, tock, Frames(lead), 0.80 * force);
            Synth.Add(dry, contact, Frames(lead), 0.40 * force);

            // 4. 前腳掌＋摩擦
            double[] toe = ManyModes(rng, 12, 500.0 * shoe, 3500.0 * shoe, 0.007, 0.0008, 0.06);
            Synth.ScalePeak(toe, 1.0);
            double[] toeThud = Synth.Impact(rng, 0.15, 0.002, new[] { (rng.Range(150.0, 200.0), 1.0, 0.014) },
                Array.Empty<(double, double, double, double)>());
            Synth.ScalePeak(toeThud, 1.0);
            double[] scuff = Scuff(rng, rng.Range(0.030, 0.060));
            Synth.ScalePeak(scuff, 1.0);
            double toeForce = force * rng.Range(0.75, 1.0);
            Synth.Add(dry, toe, Frames(toeAt), 0.34 * toeForce);
            Synth.Add(dry, toeThud, Frames(toeAt), 0.20 * toeForce);
            Synth.Add(dry, scuff, Frames(toeAt - 0.004), 0.24 * scuffAmp);

            // 5. 早期反射（每一個比前一個悶一點）＋很小的殘響尾巴
            var room = (double[])dry.Clone();
            double[] delays = { 0.0073, 0.0119, 0.0171, 0.0236 };
            double[] gains = { 0.28, 0.20, 0.14, 0.10 };
            for (int k = 0; k < delays.Length; k++)
            {
                var echo = (double[])dry.Clone();
                Biquad dull = Biquad.LowPass(5500.0 / (1.0 + 0.45 * k), 0.7);
                for (int i = 0; i < echo.Length; i++) echo[i] = dull.Process(echo[i]);
                Synth.Add(room, echo, Frames(delays[k] * rng.Vary(0.10)), gains[k] * rng.Vary(0.15));
            }
            double[] wet = Synth.Reverb(room, 0.25, 0.10, 0.45, 0.0);
            return FinishStep(wet, force);
        }

        /// <summary>
        /// 腳步的收尾：和其他單次的聲音一樣去直流、頭尾淡入淡出，但音量不是把最大值調到 -6 dBFS，而是讓「聽得到的那一段」（700 Hz 以上的能量，
        /// 大約是耳朵聽到的「叩」）每個變化一樣大，再乘上這一步的力度（0.82–1.0，約 ±0.9 dB）。只用最大值的話，悶響比較大的變化聽起來反而比較小聲，
        /// 左右腳會像一輕一重（2026-12-09 量過：A 加權差到 3.8 dB）。最大值照樣不會超過 -3 dBFS。
        /// </summary>
        static SynthClip FinishStep(double[] mono, double force)
        {
            Synth.HighPassDc(mono, 1);
            Synth.FadeIn(mono, 1, Frames(0.002));
            Synth.FadeOut(mono, 1, Frames(0.06));
            var probe = (double[])mono.Clone();
            Biquad h1 = Biquad.HighPass(700.0, 0.7), h2 = Biquad.HighPass(700.0, 0.7);
            for (int i = 0; i < probe.Length; i++) probe[i] = h2.Process(h1.Process(probe[i]));
            double clickRms = Synth.Rms(probe);
            double gain = clickRms > 1e-12 ? StepClickRms * force / clickRms : 1.0;
            double peak = Synth.Peak(mono) * gain;
            double ceiling = Synth.DbToGain(-4.0);
            if (peak > ceiling) gain *= ceiling / peak;
            for (int i = 0; i < mono.Length; i++) mono[i] *= gain;
            return new SynthClip { Samples = mono, Channels = 1, Loop = false };
        }

        /// <summary>腳步 700 Hz 以上那一段的平均音量（線性 RMS，0.30 秒的檔裡）：所有變化都對齊這個值再乘上力度。</summary>
        public const double StepClickRms = 0.030;

        /// <summary>
        /// 很多個不諧和的衰減正弦（隨機散在 lo–hi 之間、對數均勻）：振幅 ∝ (1000/f)^0.3，時間常數 tau × (1000/f)^0.5（高的散得快），
        /// 相位隨機（起音有 attack 秒的餘弦，不會喀一聲）。敲擊硬的東西時，很多個共振疊在一起才有「材質」，兩三個正弦會像電子音。
        /// </summary>
        static double[] ManyModes(SynthRandom rng, int count, double lo, double hi, double tau, double attack, double seconds)
        {
            int n = Frames(seconds);
            var result = new double[n];
            for (int m = 0; m < count; m++)
            {
                double f = Math.Exp(rng.Range(Math.Log(lo), Math.Log(hi)));
                double amp = rng.Range(0.4, 1.0) * Math.Pow(1000.0 / f, 0.3);
                double decay = tau * Math.Pow(1000.0 / f, 0.5) * rng.Range(0.7, 1.3);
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
            return result;
        }

        /// <summary>很短的寬頻雜訊爆發（接觸的瞬間）：白雜訊，0.2 毫秒起音、tau 秒衰減，高通 highPass、低通 12 kHz。</summary>
        static double[] NoiseBurst(SynthRandom rng, double seconds, double tau, double highPass)
        {
            int n = Frames(seconds);
            var result = new double[n];
            Biquad hp = Biquad.HighPass(highPass, 0.7), lp = Biquad.LowPass(12000.0, 0.7);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                result[i] = lp.Process(hp.Process(rng.Bipolar())) * Synth.Strike(t, 0.0002, tau);
            }
            return result;
        }

        /// <summary>
        /// 鞋底和地面的摩擦（約 seconds 秒）：帶通 3.8 kHz（1.8–9 kHz）的雜訊，音量是一連串很小的「黏、滑」顆粒（每秒約 900 個、大小隨機、
        /// 每個 1.5 毫秒散掉）乘上很快起來、慢慢收掉的包絡。
        /// </summary>
        static double[] Scuff(SynthRandom rng, double seconds)
        {
            int n = Frames(seconds + 0.02);
            var result = new double[n];
            Biquad bp = Biquad.BandPass(3800.0, 0.6), hp = Biquad.HighPass(1800.0, 0.7), lp = Biquad.LowPass(9000.0, 0.7);
            double grainTarget = 0.0, grain = 0.0;
            double grainDecay = Math.Exp(-1.0 / (0.0015 * Synth.SampleRate));
            double grainAttack = Math.Exp(-1.0 / (0.0003 * Synth.SampleRate));
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                if (rng.NextDouble() < 900.0 / Synth.SampleRate) grainTarget = rng.Range(0.3, 1.0);
                grain = grainTarget + (grain - grainTarget) * grainAttack;
                grainTarget *= grainDecay;
                double env = Synth.Swell(t, 0.006, seconds, seconds * 0.7);
                double x = rng.Bipolar() * (0.45 + 0.55 * grain);
                result[i] = lp.Process(hp.Process(bp.Process(x))) * env;
            }
            return result;
        }

        // ===================================================================================
        // 介面
        // ===================================================================================

        static SynthClip UiAdvance(int variant)
        {
            const string id = "ui_advance";
            const double seconds = 0.085;
            const double lead = 0.012;
            int n = Frames(seconds);
            var result = new double[n];
            var rng = SynthRandom.For(id, variant, "edge");
            Biquad edge = Biquad.BandPass(3000.0, 1.5);
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate - lead;
                double f = 930.0 + 220.0 * Math.Exp(-Math.Max(0.0, t) / 0.012);
                phase += Synth.TwoPi * f / Synth.SampleRate;
                result[i] = Synth.Strike(t, 0.002, 0.016) * Math.Sin(phase) + 0.15 * Synth.Strike(t, 0.0008, 0.002) * edge.Process(rng.Bipolar());
            }
            return FinishOneShot(result, 0.02);
        }

        static SynthClip UiChoice(int variant)
        {
            const double seconds = 0.14;
            var result = new double[Frames(seconds)];
            double[] first = Synth.Tone(1318.51, 0.08, 0.002, new[] { (1.0, 1.0, 0.025), (2.0, 0.12, 0.012) });
            double[] second = Synth.Tone(1760.0, 0.1, 0.002, new[] { (1.0, 1.0, 0.035), (2.0, 0.10, 0.015) });
            Synth.Add(result, first, Frames(0.012), 0.8);
            Synth.Add(result, second, Frames(0.052), 1.0);
            return FinishOneShot(result, 0.03);
        }

        static SynthClip PhoneMessage(int variant)
        {
            const double seconds = 0.5;
            var dry = new double[Frames(seconds)];
            double[] first = Synth.Tone(1174.66, 0.35, 0.003, new[] { (1.0, 1.0, 0.08), (2.0, 0.10, 0.04) });
            double[] second = Synth.Tone(1567.98, 0.35, 0.003, new[] { (1.0, 1.0, 0.12), (2.0, 0.08, 0.05) });
            // 敲下去那一瞬間的「玻璃」感：調變比 4 的 FM（諧和的泛音），調變深度 25 毫秒左右就散掉
            double[] firstGlass = Synth.FmTone(1174.66, 4.0, 1.0, 0.0, 0.025, 0.35, 0.003, 0.05);
            double[] secondGlass = Synth.FmTone(1567.98, 4.0, 1.0, 0.0, 0.025, 0.35, 0.003, 0.07);
            Synth.Add(dry, first, Frames(0.02), 0.85);
            Synth.Add(dry, firstGlass, Frames(0.02), 0.85 * 0.3);
            Synth.Add(dry, second, Frames(0.15), 1.0);
            Synth.Add(dry, secondGlass, Frames(0.15), 0.3);
            double[] wet = Synth.Reverb(dry, 0.35, 0.12, 0.4, 0.0);
            return FinishOneShot(wet, 0.1);
        }
    }
}
