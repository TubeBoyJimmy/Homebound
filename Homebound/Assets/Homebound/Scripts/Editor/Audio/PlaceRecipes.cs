using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 地點的環境聲（聲音第三輪，2026-12-10）：咖啡廳和餐廳的交談聲（每個地方兩層：近的兩桌、遠的幾桌，人越多遠的那層越大）、
    /// 沒有人時的底噪（空調、冰箱、抽油煙機）、電影院的配樂（<see cref="CinemaScoreSynth"/>）、其他地點的底（水族館、公園的夜晚、街道、他的住處）。
    /// <para>
    /// 長的循環（超過 20 秒的）比照背景音樂放在不進版本控制的資料夾（<see cref="SoundRecipe.Untracked"/>），產生器先寫一個 GUID 由檔名算出來的 .meta。
    /// </para>
    /// </summary>
    public static class PlaceRecipes
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        public static IEnumerable<SoundRecipe> Recipes()
        {
            yield return new SoundRecipe
            {
                Id = "amb_cafe_chatter", Channels = 2, Loop = true, Untracked = true, Render = v => Chatter(Cafe, false, "amb_cafe_chatter"),
                Method = "咖啡廳・近的兩桌的交談聲（47 秒無縫循環）：合成的人聲（聲門脈衝＋四個共振峰、日語的五個母音隨機、子音只有聲學的形狀，組不出任何字），" +
                         "每秒約 5 個音節、一句四到十個音節、輪流說、偶爾「嗯」和笑；兩桌在左右不同的位置、3–5 公尺，送進 0.65 秒的暖的房間殘響，整體 4.5 kHz 以上再悶一點；" +
                         "偶爾杯子放回碟子、湯匙攪拌的輕響",
            };
            yield return new SoundRecipe
            {
                Id = "amb_cafe_crowd", Channels = 2, Loop = true, Untracked = true, Render = v => Chatter(Cafe, true, "amb_cafe_crowd"),
                Method = "咖啡廳・遠的三桌（59 秒無縫循環，長度和近的那層不同，兩層疊起來的花樣不會一直重複）：同樣的合成人聲，6–8 公尺、比較悶、殘響的比例高；人越多這層越大",
            };
            yield return new SoundRecipe
            {
                Id = "amb_restaurant_chatter", Channels = 2, Loop = true, Untracked = true, Render = v => Chatter(Restaurant, false, "amb_restaurant_chatter"),
                Method = "餐廳・近的兩桌（53 秒無縫循環）：男聲多一點、人聲小一點；刀叉碰盤子（陶瓷的共振＋金屬的高音＋一點刮擦）比咖啡廳多，偶爾放下水杯、盤子；" +
                         "0.75 秒的房間殘響",
            };
            yield return new SoundRecipe
            {
                Id = "amb_restaurant_crowd", Channels = 2, Loop = true, Untracked = true, Render = v => Chatter(Restaurant, true, "amb_restaurant_crowd"),
                Method = "餐廳・遠的四桌（61 秒無縫循環）：同樣的合成人聲＋遠處廚房很小的鍋碗聲，6–9 公尺；人越多這層越大",
            };
            yield return new SoundRecipe
            {
                Id = "amb_cafe_room", Channels = 2, Loop = true, Render = CafeRoom,
                Method = "咖啡廳沒有人時的底噪（16 秒無縫循環）：空調出風（左右不相關的帶通雜訊）、展示冰箱的壓縮機（100 Hz 一族的低鳴，慢慢起伏）、咖啡機鍋爐很小的嘶聲",
            };
            yield return new SoundRecipe
            {
                Id = "amb_restaurant_room", Channels = 2, Loop = true, Render = RestaurantRoom,
                Method = "餐廳沒有人時的底噪（16 秒無縫循環）：廚房抽油煙機的「轟——」（低通的粉紅雜訊＋800 Hz 的風切）、空調、冰箱的低鳴",
            };
            yield return new SoundRecipe
            {
                Id = "amb_aquarium", Channels = 2, Loop = true, Render = Aquarium,
                Method = "水族館的展示廳（20 秒無縫循環）：水循環的低鳴（幫浦 50 Hz 一族的很小的嗡、帶通的流水聲）＋隔著玻璃很悶的氣泡（Minnaert 的氣泡共振 0.8–3 kHz、" +
                         "每一個往上滑一點、很快散掉，從打氣石一串一串冒出來，1.2 kHz 低通＝隔著玻璃和水）＋很輕的空調；比背景音樂小",
            };
            foreach (SoundRecipe r in CinemaScoreSynth.Recipes()) yield return r;
        }

        // ===================================================================================
        // 交談聲
        // ===================================================================================

        /// <summary>一個地方的交談聲的設定。</summary>
        sealed class Venue
        {
            public string Name;
            public double NearSeconds, FarSeconds;
            /// <summary>近的幾桌、遠的幾桌：(左右, 距離, 幾個人, 幾個女生)。</summary>
            public (double pan, double distance, int people, int women)[] Near, Far;
            public double Effort;
            public double Level;
            public double LaughRate;
            public double Rt60;
            public double Muffle;
            /// <summary>杯碟、餐具：每秒幾次（近的那層；遠的那層一半）。</summary>
            public double ClinkRate;
            public bool Cutlery;
        }

        static readonly Venue Cafe = new Venue
        {
            Name = "cafe", NearSeconds = 47.0, FarSeconds = 59.0,
            Near = new[] { (-0.45, 3.2, 2, 1), (0.5, 4.6, 2, 2) },
            Far = new[] { (-0.8, 6.5, 3, 1), (0.15, 7.6, 2, 1), (0.85, 6.1, 2, 1) },
            Effort = 0.3, Level = 1.0, LaughRate = 0.03, Rt60 = 0.55, Muffle = 8000.0, ClinkRate = 0.22, Cutlery = false,
        };

        static readonly Venue Restaurant = new Venue
        {
            Name = "restaurant", NearSeconds = 53.0, FarSeconds = 61.0,
            Near = new[] { (-0.35, 3.5, 2, 1), (0.55, 4.3, 3, 1) },
            Far = new[] { (-0.85, 6.0, 2, 0), (-0.2, 8.4, 4, 2), (0.4, 7.2, 2, 1), (0.9, 5.6, 2, 0) },
            Effort = 0.2, Level = 0.85, LaughRate = 0.018, Rt60 = 0.65, Muffle = 7500.0, ClinkRate = 0.45, Cutlery = true,
        };

        static SynthClip Chatter(Venue venue, bool far, string id)
        {
            double seconds = far ? venue.FarSeconds : venue.NearSeconds;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "talk");
            var dry = new StereoBuffer(length);
            var send = new StereoBuffer(length);
            (double pan, double distance, int people, int women)[] tables = far ? venue.Far : venue.Near;
            for (int k = 0; k < tables.Length; k++)
            {
                (double pan, double distance, int people, int women) = tables[k];
                var talkers = new ChatterSynth.Talker[people];
                for (int p = 0; p < people; p++)
                {
                    talkers[p] = ChatterSynth.Talker.Random(rng, p < women, venue.Effort);
                    talkers[p].Level *= venue.Level;
                }
                var table = new ChatterSynth.Table
                {
                    Talkers = talkers, Pan = pan, Distance = distance, LaughRate = venue.LaughRate,
                    Occlusion = rng.Range(4500.0, 8000.0) * (far ? 0.75 : 1.0),
                };
                List<ChatterSynth.Utterance> talk = ChatterSynth.Conversation(rng, table, seconds, rng.Range(0.0, 3.0));
                ChatterSynth.Place(rng, table, talk, dry, send, 0.32);
                // 這一桌的杯碟、餐具
                AddClinks(rng, venue, table, seconds, dry, send, far ? 0.5 : 1.0);
            }
            if (far && venue.Cutlery) AddKitchen(rng, seconds, dry, send);
            // 房間的殘響（環上跑兩圈）：暖（高頻散得快）、一點點預延遲
            var room = new RoomReverb(venue.Rt60, 0.5, 1.0, 0.012);
            StereoBuffer wet = room.Run(send, circular: true);
            var mix = new StereoBuffer(length);
            mix.Mix(dry, 1.0);
            mix.Mix(wet, 0.75);
            // 整體：隔著一段距離（高頻少一點）、去掉最低的隆隆聲
            Dsp.Filter(mix, () => { Biquad a = Biquad.LowPass(venue.Muffle, 0.707); return x => a.Process(x); }, circular: true);
            Dsp.Filter(mix, () => { Eq a = Eq.HighShelf(3000.0, -2.0); return x => a.Process(x); }, circular: true);
            Dsp.Filter(mix, () => { Biquad a = Biquad.HighPass(90.0, 0.707); return x => a.Process(x); }, circular: true);
            double[] samples = RotateToQuietest(mix.Interleave(), 2);
            Synth.RemoveMean(samples, 2);
            // 大小：平均音量對齊（近的 -24、遠的 -25 dBFS），最大值不超過 -6 dBFS
            double rms = Synth.Rms(samples);
            double gain = Synth.DbToGain(far ? -25.0 : -24.0) / Math.Max(1e-12, rms);
            double peak = Synth.Peak(samples) * gain;
            if (peak > Synth.DbToGain(-6.0)) gain *= Synth.DbToGain(-6.0) / peak;
            for (int i = 0; i < samples.Length; i++) samples[i] *= gain;
            return new SynthClip { Samples = samples, Channels = 2, Loop = true };
        }

        /// <summary>
        /// 把一個環（交錯的取樣）轉到「最平穩的地方」當接縫：環上每 5 毫秒看一次——接縫前後各 50 毫秒的音量差（dB）越小越好，
        /// 接縫附近 ±2 毫秒的相鄰取樣差（高頻的跳動）比全檔平均大的話扣分。挑分數最低的那一點當第 0 個取樣。
        /// 環本來就是無縫的（事件都畫在環上、殘響和濾波器都跑兩圈），轉一下照樣無縫；只是讓接縫不要剛好落在一聲杯子的響、一個「ス」、
        /// 或一句話剛開口的地方（那種時候相鄰取樣、前後的音量本來就差很多，接縫的檢查分不出是不是真的斷掉）。
        /// </summary>
        public static double[] RotateToQuietest(double[] interleaved, int channels)
        {
            int frames = interleaved.Length / channels;
            int side = Frames(0.05), near = Frames(0.002), hop = Frames(0.005);
            // 每個取樣框的能量、相鄰差的能量（前綴和，環上查區間很快）
            var e = new double[frames + 1];
            var r = new double[frames + 1];
            for (int f = 0; f < frames; f++)
            {
                int g = (f + 1) % frames;
                double ef = 0.0, rf = 0.0;
                for (int c = 0; c < channels; c++)
                {
                    double v = interleaved[f * channels + c];
                    double d = interleaved[g * channels + c] - v;
                    ef += v * v;
                    rf += d * d;
                }
                e[f + 1] = e[f] + ef;
                r[f + 1] = r[f] + rf;
            }
            double Sum(double[] prefix, int from, int count)
            {
                double s = 0.0;
                int start = ((from % frames) + frames) % frames;
                int first = Math.Min(count, frames - start);
                s += prefix[start + first] - prefix[start];
                if (count > first) s += prefix[count - first] - prefix[0];
                return s;
            }
            double meanRough = r[frames] / frames;
            int best = 0;
            double bestScore = double.MaxValue;
            for (int center = 0; center < frames; center += hop)
            {
                double before = Sum(e, center - side, side), after = Sum(e, center, side);
                double levelDiff = Math.Abs(10.0 * Math.Log10((after + 1e-12) / (before + 1e-12)));
                double rough = Sum(r, center - near, 2 * near) / (2 * near);
                double roughDb = 10.0 * Math.Log10((rough + 1e-18) / (meanRough + 1e-18));
                double score = levelDiff + 3.0 * Math.Max(0.0, roughDb);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = center;
                }
            }
            var rotated = new double[interleaved.Length];
            for (int f = 0; f < frames; f++)
            {
                int src = (f + best) % frames;
                for (int c = 0; c < channels; c++) rotated[f * channels + c] = interleaved[src * channels + c];
            }
            return rotated;
        }

        /// <summary>杯碟（咖啡廳）或刀叉碰盤子（餐廳）：隨機的時間（Poisson），在這一桌的位置。</summary>
        static void AddClinks(SynthRandom rng, Venue venue, ChatterSynth.Table table, double seconds, StereoBuffer dry, StereoBuffer send, double rateScale)
        {
            double rate = venue.ClinkRate * rateScale / (venue.Cutlery ? 1.0 : 1.0);
            double t = rng.Range(0.0, 2.0);
            double gain = 1.0 / Math.Max(1.0, table.Distance);
            while (t < seconds)
            {
                double[] hit;
                double r = rng.NextDouble();
                if (!venue.Cutlery)
                    hit = r < 0.55 ? CupOnSaucer(rng) : r < 0.8 ? SpoonStir(rng) : CupLift(rng);
                else
                    hit = r < 0.6 ? CutleryOnPlate(rng) : r < 0.8 ? PlateDown(rng) : GlassOnTable(rng);
                double cutoff = Math.Min(table.Occlusion * 1.5, 14000.0 / (1.0 + table.Distance / 8.0));
                hit = FoleySynth.LowPass(hit, cutoff);
                (double gl, double gr) = Synth.Pan(Math.Max(-1.0, Math.Min(1.0, table.Pan + rng.Range(-0.1, 0.1))));
                int at = Frames(t);
                double level = 0.05 * rng.Range(0.5, 1.0);
                dry.AddMono(hit, at, gl * gain * level, gr * gain * level, circular: true);
                send.AddMono(hit, at, 0.32 * level * 0.7071, 0.32 * level * 0.7071, circular: true);
                t += -Math.Log(1.0 - rng.NextDouble() * 0.999) / rate;
            }
        }

        /// <summary>杯子放回碟子：陶瓷的共振（1.8–6 kHz、幾十毫秒）＋碰撞的一下。</summary>
        static double[] CupOnSaucer(SynthRandom rng)
        {
            var x = new double[Frames(0.35)];
            double[] cup = FoleySynth.Unit(FoleySynth.Modes(rng, 8, 1800.0, 6500.0, 0.06, 0.0003, 0.3, 0.2, 0.4));
            double[] click = FoleySynth.Unit(FoleySynth.Burst(rng, 0.01, 0.0002, 0.0012, 2000.0, 12000.0));
            Synth.Add(x, cup, 0, 0.8);
            Synth.Add(x, click, 0, 0.4);
            // 常常是碰兩下（放下去的時候碟子跟著輕輕一跳）
            if (rng.NextDouble() < 0.5)
            {
                double[] again = FoleySynth.Unit(FoleySynth.Modes(rng, 6, 1800.0, 6000.0, 0.04, 0.0003, 0.25, 0.2, 0.4));
                Synth.Add(x, again, Frames(rng.Range(0.03, 0.06)), 0.35);
            }
            return x;
        }

        /// <summary>湯匙在杯子裡攪拌：4–8 下很輕、很高的「叮」（每秒約 7 下）。</summary>
        static double[] SpoonStir(SynthRandom rng)
        {
            int count = 4 + (int)(rng.NextDouble() * 5);
            var x = new double[Frames(0.15 * count + 0.3)];
            double t = 0.0;
            for (int i = 0; i < count; i++)
            {
                double[] tink = FoleySynth.Unit(FoleySynth.Modes(rng, 5, 3000.0, 7500.0, 0.03, 0.0002, 0.15, 0.1, 0.3));
                Synth.Add(x, tink, Frames(t), rng.Range(0.25, 0.5));
                t += rng.Range(0.11, 0.17);
            }
            return x;
        }

        /// <summary>杯子從碟子上拿起來：很小的陶瓷摩擦＋一下輕響。</summary>
        static double[] CupLift(SynthRandom rng)
        {
            var x = new double[Frames(0.25)];
            double[] scrape = FoleySynth.Unit(FoleySynth.Grains(rng, 0.06, t => 1500.0, t => Synth.Swell(t, 0.005, 0.06, 0.04), 0.001,
                new[] { (3500.0, 1.5, 1.0) }));
            double[] tink = FoleySynth.Unit(FoleySynth.Modes(rng, 6, 2000.0, 6000.0, 0.04, 0.0003, 0.2, 0.2, 0.4));
            Synth.Add(x, scrape, 0, 0.3);
            Synth.Add(x, tink, Frames(0.05), 0.3);
            return x;
        }

        /// <summary>刀叉碰盤子：盤子的共振（1.2–3.5 kHz，散得慢）＋金屬的高音（3–8 kHz）＋有時候一點刮擦。</summary>
        static double[] CutleryOnPlate(SynthRandom rng)
        {
            var x = new double[Frames(0.5)];
            double[] plate = FoleySynth.Unit(FoleySynth.Modes(rng, 10, 1200.0, 3600.0, 0.12, 0.0003, 0.45, 0.2, 0.3));
            double[] metal = FoleySynth.Unit(FoleySynth.Modes(rng, 6, 3000.0, 8000.0, 0.08, 0.0002, 0.35, 0.0, 0.2));
            Synth.Add(x, plate, 0, 0.6);
            Synth.Add(x, metal, 0, 0.35);
            if (rng.NextDouble() < 0.35)
            {
                double[] scrape = FoleySynth.Unit(FoleySynth.Grains(rng, 0.15, t => 1200.0, t => Synth.Swell(t, 0.01, 0.15, 0.1), 0.0015,
                    new[] { (2400.0, 1.2, 1.0), (4800.0, 1.4, 0.5) }));
                Synth.Add(x, scrape, Frames(0.03), 0.25);
            }
            return x;
        }

        /// <summary>盤子放到桌上：比較低的陶瓷共振＋桌面的悶響。</summary>
        static double[] PlateDown(SynthRandom rng)
        {
            var x = new double[Frames(0.45)];
            double[] plate = FoleySynth.Unit(FoleySynth.Modes(rng, 10, 900.0, 3000.0, 0.10, 0.0005, 0.4, 0.2, 0.3));
            double[] table = FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.002, new[] { (rng.Range(160.0, 220.0), 1.0, 0.02), (rng.Range(380.0, 460.0), 0.5, 0.015) }));
            Synth.Add(x, plate, 0, 0.55);
            Synth.Add(x, table, 0, 0.45);
            return x;
        }

        /// <summary>水杯放到桌上：玻璃的共振（1.5–4.5 kHz，響得比較久）。</summary>
        static double[] GlassOnTable(SynthRandom rng)
        {
            var x = new double[Frames(0.6)];
            double[] glass = FoleySynth.Unit(FoleySynth.Modes(rng, 6, 1500.0, 4500.0, 0.2, 0.0004, 0.55, 0.1, 0.2));
            double[] table = FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.002, new[] { (rng.Range(180.0, 240.0), 1.0, 0.015) }));
            Synth.Add(x, glass, 0, 0.4);
            Synth.Add(x, table, 0, 0.3);
            return x;
        }

        /// <summary>遠處廚房很小的鍋碗聲（餐廳遠的那層）。</summary>
        static void AddKitchen(SynthRandom rng, double seconds, StereoBuffer dry, StereoBuffer send)
        {
            double t = rng.Range(1.0, 4.0);
            while (t < seconds)
            {
                double[] pan = FoleySynth.Unit(FoleySynth.Modes(rng, 12, 600.0, 4000.0, 0.15, 0.0005, 0.6, 0.2, 0.3));
                pan = FoleySynth.LowPass(pan, 2500.0);
                int at = Frames(t);
                double level = 0.012 * rng.Range(0.5, 1.0);
                dry.AddMono(pan, at, level * 0.55, level * 0.35, circular: true);
                send.AddMono(pan, at, 0.5 * level, 0.5 * level, circular: true);
                t += rng.Range(4.0, 11.0);
            }
        }

        // ===================================================================================
        // 沒有人時的底噪
        // ===================================================================================

        /// <summary>正弦音的頻率調成「循環長度裡剛好整數個週期」（接縫才連得起來）。</summary>
        static double LoopFrequency(double wanted, double loopSeconds) => Math.Round(wanted * loopSeconds) / loopSeconds;

        static double[] NoiseLayer(string id, string layer, int length, Func<double, double> filter, double rms)
        {
            var pink = new PinkNoise(SynthRandom.For(id, 0, layer));
            return Synth.ScaleRms(Synth.LoopLayer(length, Frames(1.0), Frames(0.5), () => filter(pink.Next())), rms);
        }

        /// <summary>冰箱、展示櫃的壓縮機：100 Hz 一族（日本東部的 50 Hz 電源的兩倍）的低鳴＋一點機械的嗡，慢慢起伏；整數個週期。</summary>
        static double[] Hum(string id, int length, double seconds, double baseHz, double rms)
        {
            var hum = new double[length];
            double f = LoopFrequency(baseHz, seconds);
            double[] h = { 1.0, 0.45, 0.25, 0.12, 0.06 };
            double wobble = LoopFrequency(0.25, seconds);
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                double s = 0.0;
                for (int k = 0; k < h.Length; k++) s += h[k] * Math.Sin(Synth.TwoPi * f * (k + 1) * t + k * 0.9);
                hum[i] = s * (1.0 + 0.15 * Math.Sin(Synth.TwoPi * wobble * t));
            }
            return Synth.ScaleRms(hum, rms);
        }

        static SynthClip CafeRoom(int variant)
        {
            const string id = "amb_cafe_room";
            const double seconds = 16.0;
            int length = Frames(seconds);
            Biquad aL1 = Biquad.HighPass(250.0, 0.7), aL2 = Biquad.LowPass(1800.0, 0.7), aR1 = Biquad.HighPass(250.0, 0.7), aR2 = Biquad.LowPass(1800.0, 0.7);
            double[] airL = NoiseLayer(id, "air_L", length, x => aL2.Process(aL1.Process(x)), 0.05);
            double[] airR = NoiseLayer(id, "air_R", length, x => aR2.Process(aR1.Process(x)), 0.05);
            double[] hum = Hum(id, length, seconds, 100.0, 0.018);
            Biquad b1 = Biquad.HighPass(3500.0, 0.7), b2 = Biquad.LowPass(9000.0, 0.7);
            double[] boiler = NoiseLayer(id, "boiler", length, x => b2.Process(b1.Process(x)), 0.006);
            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                left[i] = airL[i] + hum[i] * 0.8 + boiler[i] * 1.1;
                right[i] = airR[i] + hum[i] * 1.0 + boiler[i] * 0.7;
            }
            double[] s = Synth.Interleave(left, right);
            Synth.RemoveMean(s, 2);
            Synth.NormalizePeak(s, -6.0);
            return new SynthClip { Samples = s, Channels = 2, Loop = true };
        }

        /// <summary>
        /// 水族館的展示廳：水循環的低鳴＋隔著玻璃的氣泡。氣泡照 Minnaert 共振（半徑 r 毫米的氣泡約 3.26/r kHz：1–4 毫米 → 0.8–3.3 kHz），
        /// 冒出來的時候頻率往上滑一點（氣泡離開噴口、變小）、幾十毫秒散掉；一串一串（打氣石），隔著玻璃和水所以很悶（1.2 kHz 低通）。
        /// </summary>
        static SynthClip Aquarium(int variant)
        {
            const string id = "amb_aquarium";
            const double seconds = 20.0;
            int length = Frames(seconds);
            // 1. 水循環：帶通的流水聲（左右不相關、慢慢起伏）
            double[] Flow(string side)
            {
                Biquad b1 = Biquad.BandPass(420.0, 0.6), l1 = Biquad.LowPass(1400.0, 0.7);
                var mod = new SmoothRandom(SynthRandom.For(id, 0, "flow_mod_" + side), 0.3);
                return NoiseLayer(id, "flow_" + side, length, x => l1.Process(b1.Process(x)) * (1.0 + 0.15 * mod.Next()), 0.03);
            }
            double[] flowL = Flow("L"), flowR = Flow("R");
            double[] pump = Hum(id, length, seconds, 50.0, 0.012);
            // 2. 氣泡：環上的事件
            var bubL = new double[length];
            var bubR = new double[length];
            var rng = SynthRandom.For(id, 0, "bubbles");
            double t = 0.0;
            while (t < seconds)
            {
                // 一串：5–14 個、每秒 8–15 個
                int count = 5 + (int)(rng.NextDouble() * 10);
                double rate = rng.Range(8.0, 15.0);
                (double gl, double gr) = Synth.Pan(rng.Range(-0.8, 0.8));
                double at = t;
                for (int k = 0; k < count; k++)
                {
                    double radius = rng.Range(1.0, 4.0); // 毫米
                    double f0 = 3260.0 / radius;
                    double tau = rng.Range(0.012, 0.03);
                    int n = Frames(tau * 6);
                    var b = new double[n];
                    double phase = 0.0;
                    for (int i = 0; i < n; i++)
                    {
                        double tt = (double)i / Synth.SampleRate;
                        double f = f0 * (1.0 + 0.18 * (1.0 - Math.Exp(-tt / 0.02)));
                        phase += Synth.TwoPi * f / Synth.SampleRate;
                        b[i] = Math.Sin(phase) * Synth.Strike(tt, 0.001, tau) * rng.Range(0.5, 1.0);
                    }
                    b = FoleySynth.LowPass(FoleySynth.LowPass(b, 1200.0), 1200.0);
                    Synth.AddCircular(bubL, b, Frames(at), gl);
                    Synth.AddCircular(bubR, b, Frames(at), gr);
                    at += -Math.Log(1.0 - rng.NextDouble() * 0.999) / rate;
                }
                t = at + rng.Range(0.6, 2.2);
            }
            double bubRms = Math.Sqrt((Synth.Rms(bubL) * Synth.Rms(bubL) + Synth.Rms(bubR) * Synth.Rms(bubR)) / 2.0);
            double bubGain = bubRms > 0 ? 0.02 / bubRms : 0.0;
            // 3. 很輕的空調
            Biquad a1 = Biquad.HighPass(200.0, 0.7), a2 = Biquad.LowPass(2500.0, 0.7);
            double[] air = NoiseLayer(id, "air", length, x => a2.Process(a1.Process(x)), 0.012);
            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                double c = pump[i] + air[i];
                left[i] = flowL[i] + c + bubL[i] * bubGain;
                right[i] = flowR[i] + c + bubR[i] * bubGain;
            }
            double[] s = RotateToQuietest(Synth.Interleave(left, right), 2);
            Synth.RemoveMean(s, 2);
            Synth.NormalizePeak(s, -6.0);
            return new SynthClip { Samples = s, Channels = 2, Loop = true };
        }

        static SynthClip RestaurantRoom(int variant)
        {
            const string id = "amb_restaurant_room";
            const double seconds = 16.0;
            int length = Frames(seconds);
            Biquad h1 = Biquad.LowPass(380.0, 0.7), h2 = Biquad.HighPass(40.0, 0.7);
            double[] hood = NoiseLayer(id, "hood", length, x => h2.Process(h1.Process(x)), 0.07);
            Biquad w1 = Biquad.BandPass(820.0, 0.8);
            double[] whoosh = NoiseLayer(id, "whoosh", length, x => w1.Process(x), 0.02);
            Biquad aL1 = Biquad.HighPass(250.0, 0.7), aL2 = Biquad.LowPass(1600.0, 0.7), aR1 = Biquad.HighPass(250.0, 0.7), aR2 = Biquad.LowPass(1600.0, 0.7);
            double[] airL = NoiseLayer(id, "air_L", length, x => aL2.Process(aL1.Process(x)), 0.035);
            double[] airR = NoiseLayer(id, "air_R", length, x => aR2.Process(aR1.Process(x)), 0.035);
            double[] hum = Hum(id, length, seconds, 100.0, 0.012);
            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                double kitchen = hood[i] + whoosh[i];
                left[i] = kitchen * 0.85 + airL[i] + hum[i];
                right[i] = kitchen * 0.6 + airR[i] + hum[i] * 0.8;
            }
            double[] s = Synth.Interleave(left, right);
            Synth.RemoveMean(s, 2);
            Synth.NormalizePeak(s, -6.0);
            return new SynthClip { Samples = s, Channels = 2, Loop = true };
        }
    }
}
