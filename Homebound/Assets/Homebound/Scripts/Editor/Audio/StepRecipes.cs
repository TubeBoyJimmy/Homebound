using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 腳步聲（聲音第三輪，2026-12-10 重做；使用者：「走路我覺得還是算不真實」）。十種地面（第四輪加了木棧道、沙、土和落葉），每一種 16 個檔：
    /// <list type="bullet">
    /// <item>變化編號 % 4 是「哪一種」：0 = 左腳跟落地、1 = 右腳跟落地、2 = 前腳掌拍下＋鞋底的摩擦＋另一條腿擺過去的褲管聲、3 = 收腳（停下來時後腳跟上、
    /// 小碎步的輕輕一放）。每一種 4 個變化（力度、共振的位置、摩擦的長短都不一樣）。</item>
    /// <item>腳跟和前腳掌分成兩個檔，遊戲裡照走路的速度排兩個檔之間的時間（<c>FootstepAudio</c>：慢的時候前腳掌晚一點、快的時候早一點，
    /// 用 AudioSource.PlayScheduled 排到取樣的準確度）。4 個腳跟 × 4 個前腳掌 × 不同的間隔，比一個檔一步的變化多很多，不會「機關槍」。</item>
    /// <item>檔案是「乾」的（沒有房間的殘響）：空間感交給遊戲裡每個地點自己的殘響（<c>RoomAcoustics</c>）。同一個腳步在月台、車廂、電影院聽起來不一樣，
    /// 這才是真的。第一版把小房間的殘響直接做進檔案裡，在戶外也有房間的聲音。</item>
    /// <item>大小：每一種地面的每一種檔都對齊同一個「A 加權的能量」（再乘上這一步的力度），所以換地面時的大小差是刻意的（照真實的材質：地毯最小、磁磚最大），
    /// 不是合成出來剛好大或小。</item>
    /// </list>
    /// 構成（照 Cook 2002、Nordahl／Serafin／Turchet 2010 的分析：腳步是腳跟和前腳掌兩個事件，每個事件是「鞋和地面的接觸」激發「地面／鞋的共振」，
    /// 碎石這類顆粒的地面是一連串隨機的小碰撞）：腳跟的悶響（身體的重量，80–160 Hz）、鞋跟的「叩」（很多個 0.6–6 kHz 很快散掉的共振）、
    /// 接觸瞬間的寬頻雜訊、前腳掌的拍擊和摩擦、褲管的窸窣。開頭留 20 毫秒的空白給播放的淡入。
    /// </summary>
    public static class StepRecipes
    {
        /// <summary>每一種地面的檔數：4 種 × 4 個變化。</summary>
        public const int Variants = 16;
        /// <summary>變化編號 % <see cref="Kinds"/> 是哪一種（0 左腳跟、1 右腳跟、2 前腳掌、3 收腳）。</summary>
        public const int Kinds = 4;
        public const int HeelLeft = 0, HeelRight = 1, Toe = 2, Settle = 3;
        /// <summary>開頭的空白（秒）：播放時的淡入在這段裡做完，敲擊的瞬間不會被削掉。</summary>
        public const double Lead = 0.02;

        /// <summary>
        /// 每一種檔對齊的 A 加權能量（dB，<see cref="AudioAnalysis.AEnergyDb"/>）：硬地板的腳跟是 0（基準），其他照真實的材質差。
        /// 基準的絕對大小：和第二輪的 step_hard（腳跟＋前腳掌一個檔）的 A 加權能量一樣（腳跟＋前腳掌加起來），聲音表的音量不用重調。
        /// </summary>
        public const double ReferenceAEnergyDb = 10.2;

        /// <summary>一種地面：id、名稱、腳跟／前腳掌／收腳的大小（相對於硬地板的腳跟，dB）、合成函式。</summary>
        sealed class Surface
        {
            public string Id;
            public string Name;
            public double HeelDb;
            public double ToeDb;
            public double SettleDb;
            public double Seconds = 0.30;
            public string Method;
            /// <summary>合成（rng、種類、變化、左右、力度）→ 乾的取樣（還沒對齊大小）。</summary>
            public Func<SynthRandom, int, int, bool, double, double[]> Make;
        }

        static List<Surface> _surfaces;

        static List<Surface> Surfaces()
        {
            if (_surfaces != null) return _surfaces;
            _surfaces = new List<Surface>
            {
                new Surface
                {
                    Id = "step_hard", Name = "硬的磁磚、水泥（月台、車站）", HeelDb = 0.0, ToeDb = -3.0, SettleDb = -7.0, Make = Hard,
                    Method = "硬的磁磚、水泥（月台）：皮鞋的硬鞋跟落地——腳跟的悶響（95–135 Hz）＋鞋跟的「叩」（24 個 0.7–6 kHz、1 kHz 約 9 毫秒散掉的不諧和共振）＋接觸瞬間的寬頻雜訊＋" +
                             "鞋跟一點點滑動的摩擦；前腳掌：比較輕的拍擊＋鞋底摩擦的「沙」＋褲管；收腳：鞋底平放的「啪」。乾的（沒有殘響），空間感交給地點的殘響",
                },
                new Surface
                {
                    Id = "step_train", Name = "電車的地板（塑膠地墊）", HeelDb = -5.5, ToeDb = -8.5, SettleDb = -12.0, Make = Train,
                    Method = "電車的地板：塑膠地墊鋪在車體的地板上——高頻被地墊吃掉（共振只到 2.5 kHz、整體 4.5 kHz 低通），多一點地板的「咚」（110–160、380–520 Hz）；" +
                             "前腳掌悶悶的拍擊，偶爾一下很小的橡膠摩擦聲",
                },
                new Surface
                {
                    Id = "step_wood", Name = "木地板（咖啡廳、餐廳）", HeelDb = -1.5, ToeDb = -4.5, SettleDb = -8.0, Make = Wood,
                    Method = "木地板：木板的「叩」——中頻的板共振（180–260、320–480、550–800 Hz，比磁磚散得慢）＋鞋跟的高頻共振少一點、軟一點；" +
                             "前腳掌和摩擦；四個前腳掌裡有一個帶一聲很小的木頭嘎吱",
                },
                new Surface
                {
                    Id = "step_carpet", Name = "地毯（電影院、水族館的展示廳、他的住處）", HeelDb = -11.0, ToeDb = -13.0, SettleDb = -16.0, Make = Carpet, Seconds = 0.32,
                    Method = "地毯：幾乎沒有起音——低沉的悶響（70–110、150–220 Hz）＋軟的接觸（1.5 kHz 以下）＋地毯的毛和鞋底摩擦的「沙」（1–5 kHz、慢慢起來）；" +
                             "前腳掌也是悶響＋比較長的「沙——」。整體比磁磚小 11 dB",
                },
                new Surface
                {
                    Id = "step_asphalt", Name = "柏油、人行道（街道）", HeelDb = -1.5, ToeDb = -4.0, SettleDb = -7.5, Make = Asphalt,
                    Method = "柏油、人行道：比磁磚粗、短一點的「叩」（0.6–5 kHz）＋悶響＋路面的砂粒被踩到的細碎顆粒（3–9 kHz、一開始很密）；前腳掌是帶砂粒的摩擦",
                },
                new Surface
                {
                    Id = "step_gravel", Name = "公園的步道（細碎石）", HeelDb = -0.5, ToeDb = -2.0, SettleDb = -6.0, Make = Gravel, Seconds = 0.36,
                    Method = "公園的細碎石步道：Cook 的 PhISEM——踩下去的一瞬間每秒幾千下的小石頭碰撞、慢慢變稀（共振：大一點的石頭 2–3.5 kHz、小的 5–8 kHz、" +
                             "很低的 0.5–0.9 kHz 被壓實的聲音），加上很悶的悶響；前腳掌是第二陣比較短的「沙沙」",
                },
                new Surface
                {
                    Id = "step_elevator", Name = "電梯（鋼板上的塑膠地磚）", HeelDb = -3.5, ToeDb = -6.5, SettleDb = -10.0, Make = Elevator,
                    Method = "電梯：塑膠地磚下面是鋼板——空心、帶一點金屬的「咚」（150–210、330–460、700–1100 Hz，散得比地面慢）＋很小的鋼板的響＋悶的接觸；" +
                             "電梯本身很小，箱子的感覺交給殘響",
                },
                // ---- 第四輪（2026-12-10）：五個新去處的地面（順序要和 GroundSurface 的列舉一樣：接在電梯後面）----
                new Surface
                {
                    Id = "step_boardwalk", Name = "木棧道（海邊的步道、山頂的觀景台）", HeelDb = -0.5, ToeDb = -3.5, SettleDb = -7.0, Make = Boardwalk,
                    Method = "木棧道：3 公分厚的硬木床板架在根太上、底下是空的——腳跟的「咚」比室內的木地板低、長（床板和底下空腔的共振 90–130 Hz 35–45 毫秒才散掉，" +
                             "上面的板共振 230–300、480–650 Hz 很快散掉），四個腳跟裡有一個是鬆一點的板子多晃一下；鞋跟的「叩」軟一點；板子上被風吹上來的細沙被踩到的沙沙聲（3–9 kHz，很小）",
                },
                new Surface
                {
                    Id = "step_sand", Name = "沙（海邊西端的沙地）", HeelDb = -6.0, ToeDb = -7.0, SettleDb = -11.0, Make = Sand, Seconds = 0.36,
                    Method = "乾的沙：沒有腳跟敲地的那一下——很悶的「噗」（60–110 Hz、軟的起音）＋沙子被壓下去的顆粒聲（PhISEM：踩下去的一瞬間每秒幾千下的小碰撞、" +
                             "0.1–0.2 秒慢慢變稀，1–3 kHz 為主）；前腳掌往後推的「沙」＋一點被踢起來的細沙",
                },
                new Surface
                {
                    Id = "step_leaves", Name = "土和落葉（山上的步道）", HeelDb = -1.5, ToeDb = -3.0, SettleDb = -7.0, Make = Leaves, Seconds = 0.36,
                    Method = "夯實的土路上鋪著秋天的乾落葉：土的悶響（80–150 Hz）＋落葉被踩碎的脆聲（很多個 1.5–9 kHz 的小碎裂，0.08–0.15 秒）＋葉子被帶動的窸窣；" +
                             "四個腳跟裡有一個踩到小樹枝（很短的「啪」）",
                },
            };
            return _surfaces;
        }

        /// <summary>十種地面的 id（腳步的聲音表條目）。</summary>
        public static IEnumerable<string> SurfaceIds()
        {
            foreach (Surface s in Surfaces()) yield return s.Id;
        }

        /// <summary>這一種地面的名稱。</summary>
        public static string SurfaceName(string id)
        {
            foreach (Surface s in Surfaces())
                if (s.Id == id) return s.Name;
            return id;
        }

        /// <summary>十種地面的合成函式（產生器的聲音清單用）。</summary>
        public static IEnumerable<SoundRecipe> Recipes()
        {
            foreach (Surface s in Surfaces())
            {
                Surface surface = s;
                yield return new SoundRecipe
                {
                    Id = surface.Id,
                    Variants = Variants,
                    Method = surface.Method + "（16 個檔：變化編號 % 4 = 0 左腳跟、1 右腳跟、2 前腳掌、3 收腳；遊戲裡照速度排腳跟和前腳掌的間隔）",
                    Render = v => Render(surface, v),
                };
            }
        }

        /// <summary>坐下、站起來的檔數：變化編號 % 2 = 0 軟的座位（電車的長椅、電影院、沙發）、1 硬的椅子（木椅、長凳）；各 4 個。</summary>
        public const int SeatVariants = 8;

        /// <summary>坐下、站起來（衣服和椅子的輕響）。</summary>
        public static IEnumerable<SoundRecipe> SeatRecipes()
        {
            yield return new SoundRecipe
            {
                Id = "seat_sit", Variants = SeatVariants, Render = v => Seat(v, true),
                Method = "坐下：衣服的窸窣（褲子、外套和座位摩擦，0.3–0.45 秒）＋軟的座位是坐墊被壓下去的「噗」（低通的雜訊）和很低的悶響，" +
                         "硬的椅子是木頭的一下（150–600 Hz 的共振）和很小的嘎吱；8 個檔（變化編號 % 2：0 軟、1 硬）",
            };
            yield return new SoundRecipe
            {
                Id = "seat_stand", Variants = SeatVariants, Render = v => Seat(v, false),
                Method = "站起來：衣服的窸窣＋軟的座位是坐墊回彈的「咻」，硬的椅子是椅子被推開一點的輕響；8 個檔（變化編號 % 2：0 軟、1 硬）",
            };
        }

        static SynthClip Seat(int variant, bool sit)
        {
            bool soft = variant % 2 == 0;
            var rng = SynthRandom.For(sit ? "seat_sit" : "seat_stand", variant, "seat");
            double seconds = 0.7;
            var x = new double[Synth.Frames(seconds)];
            double clothLength = rng.Range(0.30, 0.45);
            double[] cloth = FoleySynth.Unit(FoleySynth.Fabric(rng, clothLength, sit ? 0.06 : 0.04, 700.0, 6000.0));
            Synth.Add(x, cloth, Synth.Frames(Lead), 0.45);
            double hit = Lead + (sit ? rng.Range(0.18, 0.26) : rng.Range(0.04, 0.08));
            if (soft)
            {
                // 坐墊：壓下去（或回彈）的空氣聲＋很低的悶響
                double[] puff = FoleySynth.Unit(FoleySynth.Burst(rng, 0.25, sit ? 0.01 : 0.03, sit ? 0.07 : 0.05, 120.0, sit ? 900.0 : 1400.0));
                Synth.Add(x, puff, Synth.Frames(hit), 0.55);
                if (sit)
                {
                    double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.25, 0.008, new[] { (rng.Range(70.0, 100.0), 1.0, 0.04), (rng.Range(150.0, 210.0), 0.35, 0.025) }));
                    Synth.Add(x, thud, Synth.Frames(hit), 0.5);
                }
            }
            else
            {
                // 木椅、長凳：木頭的一下＋很小的嘎吱
                double[] wood = FoleySynth.Unit(FoleySynth.Hit(rng, 0.25, 0.002,
                    new[] { (rng.Range(150.0, 220.0), 1.0, 0.03), (rng.Range(330.0, 450.0), 0.6, 0.02), (rng.Range(520.0, 640.0), 0.35, 0.012) }));
                Synth.Add(x, wood, Synth.Frames(hit), sit ? 0.55 : 0.3);
                if (rng.NextDouble() < 0.6)
                {
                    double[] creak = FoleySynth.Unit(FoleySynth.Creak(rng, rng.Range(0.08, 0.14), rng.Range(220.0, 320.0), 0.1));
                    Synth.Add(x, creak, Synth.Frames(hit + rng.Range(0.02, 0.06)), 0.12);
                }
            }
            Synth.HighPassDc(x, 1);
            Synth.FadeIn(x, 1, Synth.Frames(0.002));
            Synth.FadeOut(x, 1, Synth.Frames(0.08));
            // 大小：A 加權的能量是硬地板腳跟的 -4 dB（坐下比走路的一步小聲）
            double target = ReferenceAEnergyDb - (sit ? 4.0 : 7.0) + Synth.GainToDb(rng.Range(0.88, 1.0));
            double gain = Synth.DbToGain(target - AudioAnalysis.AEnergyDb(x));
            double peak = Synth.Peak(x) * gain;
            if (peak > Synth.DbToGain(-4.0)) gain *= Synth.DbToGain(-4.0) / peak;
            for (int i = 0; i < x.Length; i++) x[i] *= gain;
            return new SynthClip { Samples = x, Channels = 1, Loop = false };
        }

        /// <summary>這一種檔要對齊的 A 加權能量（dB）。</summary>
        public static double TargetDb(string id, int variant)
        {
            foreach (Surface s in Surfaces())
            {
                if (s.Id != id) continue;
                switch (variant % Kinds)
                {
                    case Toe: return ReferenceAEnergyDb + s.ToeDb;
                    case Settle: return ReferenceAEnergyDb + s.SettleDb;
                    default: return ReferenceAEnergyDb + s.HeelDb;
                }
            }
            return ReferenceAEnergyDb;
        }

        static SynthClip Render(Surface s, int variant)
        {
            int kind = variant % Kinds;
            var rng = SynthRandom.For(s.Id, variant, "step");
            bool right = kind == HeelRight || (kind != HeelLeft && rng.NextDouble() < 0.5);
            double force = rng.Range(0.86, 1.0);
            double[] dry = s.Make(rng, kind, variant / Kinds, right, force);
            var buffer = new double[Synth.Frames(s.Seconds)];
            Synth.Add(buffer, dry, Synth.Frames(Lead), 1.0);
            // 去直流、頭尾淡入淡出、對齊大小（A 加權的能量＝目標＋力度），最大值不超過 -4 dBFS
            Synth.HighPassDc(buffer, 1);
            Synth.FadeIn(buffer, 1, Synth.Frames(0.002));
            Synth.FadeOut(buffer, 1, Synth.Frames(0.05));
            double target = TargetDb(s.Id, variant) + Synth.GainToDb(force);
            double now = AudioAnalysis.AEnergyDb(buffer);
            double gain = Synth.DbToGain(target - now);
            double peak = Synth.Peak(buffer) * gain;
            double ceiling = Synth.DbToGain(-4.0);
            if (peak > ceiling) gain *= ceiling / peak;
            for (int i = 0; i < buffer.Length; i++) buffer[i] *= gain;
            return new SynthClip { Samples = buffer, Channels = 1, Loop = false };
        }

        // ===================================================================================
        // 共用的零件
        // ===================================================================================

        /// <summary>鞋跟落地瞬間的寬頻雜訊（1–2 毫秒）。</summary>
        static double[] Contact(SynthRandom rng, double hp, double lp, double tau = 0.0012) =>
            FoleySynth.Unit(FoleySynth.Burst(rng, 0.012, 0.0002, tau, hp, lp));

        /// <summary>鞋底和地面的摩擦（一黏一滑的小顆粒）：center 附近（Hz）、seconds 秒。</summary>
        static double[] Scuff(SynthRandom rng, double seconds, double center, double rate = 900.0)
        {
            double[] x = FoleySynth.Grains(rng, seconds + 0.02, t => rate, t => Synth.Swell(t, 0.006, seconds, seconds * 0.7), 0.0015,
                new[] { (center, 0.7, 1.0), (center * 1.8, 0.8, 0.5) });
            return FoleySynth.Unit(FoleySynth.HighPass(x, center * 0.45));
        }

        /// <summary>另一條腿擺過去的褲管窸窣（很小聲，前腳掌之後 delay 秒開始）。</summary>
        static void AddRustle(double[] into, SynthRandom rng, double delay, double amp)
        {
            double[] r = FoleySynth.Unit(FoleySynth.Fabric(rng, rng.Range(0.16, 0.24), 0.05, 1200.0, 6500.0));
            Synth.Add(into, r, Synth.Frames(delay), amp);
        }

        static double[] Buffer(double seconds) => new double[Synth.Frames(seconds)];

        // ===================================================================================
        // 十種地面（第三輪七種＋第四輪的木棧道、沙、土和落葉）
        // ===================================================================================

        /// <summary>硬的磁磚、水泥：第二輪 step_hard 的腳跟、前腳掌（分開），去掉做進檔案裡的房間。</summary>
        static double[] Hard(SynthRandom rng, int kind, int k, bool right, double force)
        {
            double shoe = right ? 1.035 : 0.975;
            var x = Buffer(0.28);
            if (kind == HeelLeft || kind == HeelRight)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.0015,
                    new[] { (rng.Range(95.0, 135.0), 1.0, rng.Range(0.012, 0.018)), (rng.Range(210.0, 290.0), 0.40, 0.008) }, 0.12));
                double[] tock = FoleySynth.Unit(FoleySynth.Modes(rng, 24, 700.0 * shoe, 6000.0 * shoe, 0.009, 0.0002, 0.08));
                double[] contact = Contact(rng, 1500.0 * shoe, 12000.0);
                double[] slip = Scuff(rng, rng.Range(0.010, 0.022), 4200.0 * shoe);
                Synth.Add(x, thud, 0, 0.50);
                Synth.Add(x, tock, 0, 0.80);
                Synth.Add(x, contact, 0, 0.40);
                Synth.Add(x, slip, Synth.Frames(0.004), 0.10 * (right ? 0.8 : 1.0));
            }
            else if (kind == Toe)
            {
                double[] toe = FoleySynth.Unit(FoleySynth.Modes(rng, 12, 500.0 * shoe, 3500.0 * shoe, 0.007, 0.0008, 0.06));
                double[] toeThud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.002, new[] { (rng.Range(150.0, 200.0), 1.0, 0.014) }));
                double[] slap = FoleySynth.Unit(FoleySynth.Burst(rng, 0.02, 0.0006, 0.003, 800.0, 8000.0));
                double[] scuff = Scuff(rng, rng.Range(0.030, 0.060), 3800.0);
                Synth.Add(x, toe, 0, 0.34);
                Synth.Add(x, toeThud, 0, 0.20);
                Synth.Add(x, slap, 0, 0.20);
                Synth.Add(x, scuff, Synth.Frames(0.002), 0.24 * rng.Range(0.7, 1.0));
                AddRustle(x, rng, rng.Range(0.08, 0.13), 0.035);
            }
            else
            {
                double[] slap = FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.001, 0.004, 600.0, 7000.0));
                double[] toe = FoleySynth.Unit(FoleySynth.Modes(rng, 8, 500.0, 3000.0, 0.005, 0.001, 0.05));
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.12, 0.003, new[] { (rng.Range(130.0, 170.0), 1.0, 0.012) }));
                double[] scuff = Scuff(rng, rng.Range(0.02, 0.04), 3500.0);
                Synth.Add(x, slap, 0, 0.30);
                Synth.Add(x, toe, 0, 0.20);
                Synth.Add(x, thud, 0, 0.18);
                Synth.Add(x, scuff, Synth.Frames(0.01), 0.10);
            }
            return x;
        }

        /// <summary>電車的地板：塑膠地墊（高頻少、悶），地板結構的「咚」。</summary>
        static double[] Train(SynthRandom rng, int kind, int k, bool right, double force)
        {
            double shoe = right ? 1.03 : 0.98;
            var x = Buffer(0.28);
            if (kind == HeelLeft || kind == HeelRight)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.25, 0.002,
                    new[] { (rng.Range(110.0, 160.0), 1.0, rng.Range(0.018, 0.026)), (rng.Range(240.0, 330.0), 0.45, 0.012), (rng.Range(380.0, 520.0), 0.28, 0.022) }, 0.10));
                double[] tock = FoleySynth.Unit(FoleySynth.Modes(rng, 14, 500.0 * shoe, 2500.0 * shoe, 0.006, 0.0006, 0.06));
                double[] contact = Contact(rng, 400.0, 2500.0, 0.002);
                Synth.Add(x, thud, 0, 0.62);
                Synth.Add(x, tock, 0, 0.45);
                Synth.Add(x, contact, 0, 0.30);
            }
            else if (kind == Toe)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.18, 0.003, new[] { (rng.Range(150.0, 210.0), 1.0, 0.016), (rng.Range(400.0, 520.0), 0.3, 0.015) }));
                double[] slap = FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.001, 0.004, 300.0, 2200.0));
                double[] scuff = Scuff(rng, rng.Range(0.03, 0.05), 2200.0, 700.0);
                Synth.Add(x, thud, 0, 0.45);
                Synth.Add(x, slap, 0, 0.30);
                Synth.Add(x, scuff, Synth.Frames(0.004), 0.14);
                // 橡膠在塑膠地墊上偶爾一下很小的「吱」（第 2 個變化）
                if (k == 2)
                {
                    var squeak = new double[Synth.Frames(0.05)];
                    double f0 = rng.Range(1600.0, 2400.0), phase = 0.0;
                    for (int i = 0; i < squeak.Length; i++)
                    {
                        double t = (double)i / Synth.SampleRate;
                        phase += Synth.TwoPi * f0 * (1.0 + 0.25 * t / 0.05) / Synth.SampleRate;
                        squeak[i] = Math.Sin(phase) * Synth.Swell(t, 0.008, 0.05, 0.03);
                    }
                    Synth.Add(x, squeak, Synth.Frames(0.02), 0.05);
                }
                AddRustle(x, rng, rng.Range(0.08, 0.13), 0.04);
            }
            else
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.004, new[] { (rng.Range(130.0, 180.0), 1.0, 0.014) }));
                double[] slap = FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.0015, 0.005, 250.0, 2000.0));
                Synth.Add(x, thud, 0, 0.40);
                Synth.Add(x, slap, 0, 0.30);
            }
            return FoleySynth.LowPass(x, 4500.0);
        }

        /// <summary>木地板：中頻的板共振（「叩」），偶爾一聲很小的嘎吱。</summary>
        static double[] Wood(SynthRandom rng, int kind, int k, bool right, double force)
        {
            double shoe = right ? 1.03 : 0.98;
            var x = Buffer(0.28);
            if (kind == HeelLeft || kind == HeelRight)
            {
                double[] boards = FoleySynth.Unit(FoleySynth.Hit(rng, 0.22, 0.0015,
                    new[]
                    {
                        (rng.Range(95.0, 125.0), 0.7, 0.015), (rng.Range(180.0, 260.0), 0.9, rng.Range(0.022, 0.03)),
                        (rng.Range(320.0, 480.0), 0.6, rng.Range(0.016, 0.022)), (rng.Range(550.0, 800.0), 0.38, 0.012),
                    }, 0.08));
                double[] tock = FoleySynth.Unit(FoleySynth.Modes(rng, 18, 600.0 * shoe, 4500.0 * shoe, 0.007, 0.0003, 0.07, 0.4));
                double[] contact = Contact(rng, 1200.0, 9000.0);
                Synth.Add(x, boards, 0, 0.62);
                Synth.Add(x, tock, 0, 0.55);
                Synth.Add(x, contact, 0, 0.28);
            }
            else if (kind == Toe)
            {
                double[] boards = FoleySynth.Unit(FoleySynth.Hit(rng, 0.18, 0.002,
                    new[] { (rng.Range(200.0, 280.0), 1.0, 0.018), (rng.Range(380.0, 520.0), 0.55, 0.012) }));
                double[] toe = FoleySynth.Unit(FoleySynth.Modes(rng, 10, 500.0, 3000.0, 0.006, 0.0008, 0.05, 0.4));
                double[] scuff = Scuff(rng, rng.Range(0.03, 0.055), 3000.0);
                Synth.Add(x, boards, 0, 0.42);
                Synth.Add(x, toe, 0, 0.30);
                Synth.Add(x, scuff, Synth.Frames(0.003), 0.20);
                if (k == 1)
                {
                    double[] creak = FoleySynth.Unit(FoleySynth.Creak(rng, rng.Range(0.12, 0.18), rng.Range(240.0, 340.0), 0.15));
                    Synth.Add(x, creak, Synth.Frames(0.03), 0.06);
                }
                AddRustle(x, rng, rng.Range(0.08, 0.13), 0.035);
            }
            else
            {
                double[] boards = FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.003, new[] { (rng.Range(190.0, 260.0), 1.0, 0.016), (rng.Range(420.0, 560.0), 0.4, 0.01) }));
                double[] slap = FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.001, 0.004, 500.0, 6000.0));
                Synth.Add(x, boards, 0, 0.38);
                Synth.Add(x, slap, 0, 0.25);
            }
            return x;
        }

        /// <summary>地毯：沒有起音，低沉的悶響＋毛和鞋底的「沙」。</summary>
        static double[] Carpet(SynthRandom rng, int kind, int k, bool right, double force)
        {
            var x = Buffer(0.30);
            if (kind == HeelLeft || kind == HeelRight)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.004,
                    new[] { (rng.Range(70.0, 110.0), 1.0, rng.Range(0.018, 0.026)), (rng.Range(150.0, 220.0), 0.45, 0.012) }, 0.06));
                double[] soft = FoleySynth.Unit(FoleySynth.Burst(rng, 0.04, 0.003, 0.006, 150.0, 1500.0));
                double[] brush = FoleySynth.Unit(FoleySynth.Fabric(rng, rng.Range(0.05, 0.08), 0.008, 1000.0, right ? 5200.0 : 4800.0));
                Synth.Add(x, thud, 0, 0.70);
                Synth.Add(x, soft, 0, 0.35);
                Synth.Add(x, brush, Synth.Frames(0.002), 0.16);
            }
            else if (kind == Toe)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.18, 0.005, new[] { (rng.Range(110.0, 160.0), 1.0, 0.016) }));
                double[] brush = FoleySynth.Unit(FoleySynth.Fabric(rng, rng.Range(0.08, 0.12), 0.012, 900.0, 4500.0));
                Synth.Add(x, thud, 0, 0.45);
                Synth.Add(x, brush, 0, 0.26);
                AddRustle(x, rng, rng.Range(0.08, 0.13), 0.06);
            }
            else
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.006, new[] { (rng.Range(100.0, 140.0), 1.0, 0.014) }));
                double[] brush = FoleySynth.Unit(FoleySynth.Fabric(rng, rng.Range(0.06, 0.09), 0.01, 900.0, 4200.0));
                Synth.Add(x, thud, 0, 0.35);
                Synth.Add(x, brush, 0, 0.26);
            }
            return x;
        }

        /// <summary>柏油、人行道：粗一點、短一點的「叩」＋砂粒。</summary>
        static double[] Asphalt(SynthRandom rng, int kind, int k, bool right, double force)
        {
            double shoe = right ? 1.035 : 0.975;
            var x = Buffer(0.28);
            double[] Grit(double seconds, double rate) => FoleySynth.Unit(FoleySynth.Grains(rng, seconds, t => rate * Math.Exp(-t / (seconds * 0.35)),
                t => Synth.Swell(t, 0.002, seconds, seconds * 0.8), 0.0010, new[] { (3800.0, 1.2, 1.0), (7500.0, 1.4, 0.6) }, 11000.0));
            if (kind == HeelLeft || kind == HeelRight)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.0015,
                    new[] { (rng.Range(90.0, 130.0), 1.0, rng.Range(0.011, 0.016)), (rng.Range(200.0, 280.0), 0.35, 0.007) }, 0.12));
                double[] tock = FoleySynth.Unit(FoleySynth.Modes(rng, 18, 600.0 * shoe, 5000.0 * shoe, 0.006, 0.0002, 0.06));
                double[] contact = Contact(rng, 1500.0 * shoe, 12000.0);
                Synth.Add(x, thud, 0, 0.45);
                Synth.Add(x, tock, 0, 0.70);
                Synth.Add(x, contact, 0, 0.38);
                Synth.Add(x, Grit(rng.Range(0.03, 0.05), 2500.0), 0, 0.22);
            }
            else if (kind == Toe)
            {
                double[] toe = FoleySynth.Unit(FoleySynth.Modes(rng, 10, 500.0, 3500.0, 0.006, 0.0008, 0.05));
                double[] slap = FoleySynth.Unit(FoleySynth.Burst(rng, 0.02, 0.0006, 0.003, 800.0, 8000.0));
                double[] scuff = Scuff(rng, rng.Range(0.04, 0.07), 3600.0, 1400.0);
                Synth.Add(x, toe, 0, 0.30);
                Synth.Add(x, slap, 0, 0.20);
                Synth.Add(x, scuff, Synth.Frames(0.002), 0.28);
                Synth.Add(x, Grit(rng.Range(0.05, 0.08), 1800.0), Synth.Frames(0.004), 0.22);
                AddRustle(x, rng, rng.Range(0.08, 0.13), 0.035);
            }
            else
            {
                double[] slap = FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.001, 0.004, 600.0, 7000.0));
                Synth.Add(x, slap, 0, 0.30);
                Synth.Add(x, Grit(rng.Range(0.04, 0.06), 1500.0), Synth.Frames(0.005), 0.25);
            }
            return x;
        }

        /// <summary>細碎石的步道：PhISEM 的「沙沙」（Cook：大一點的碎石共振約 6.5 kHz、小的約 12.7 kHz；步道的細碎石取中間、再加一點低頻的壓實聲）。</summary>
        static double[] Gravel(SynthRandom rng, int kind, int k, bool right, double force)
        {
            var x = Buffer(0.34);
            double[] Crunch(double seconds, double rate, double tauShape)
            {
                double[] c = FoleySynth.Grains(rng, seconds, t => rate * Math.Exp(-t / tauShape), t => Synth.Swell(t, 0.003, seconds, seconds * 0.75), 0.0016,
                    new[] { (rng.Range(2200.0, 3200.0), 1.4, 1.0), (rng.Range(5200.0, 7200.0), 1.6, 0.7), (rng.Range(500.0, 850.0), 1.2, 0.35) }, 12000.0);
                return FoleySynth.Unit(c);
            }
            if (kind == HeelLeft || kind == HeelRight)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.004, new[] { (rng.Range(80.0, 120.0), 1.0, 0.018), (rng.Range(180.0, 240.0), 0.4, 0.01) }));
                Synth.Add(x, thud, 0, 0.35);
                Synth.Add(x, Crunch(rng.Range(0.13, 0.19), rng.Range(2600.0, 3600.0), 0.05), 0, 0.85);
            }
            else if (kind == Toe)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.005, new[] { (rng.Range(120.0, 170.0), 1.0, 0.014) }));
                Synth.Add(x, thud, 0, 0.25);
                Synth.Add(x, Crunch(rng.Range(0.10, 0.15), rng.Range(1800.0, 2600.0), 0.045), 0, 0.80);
                // 往前推的時候後面一點點碎石被踢開
                Synth.Add(x, Crunch(rng.Range(0.05, 0.08), 900.0, 0.03), Synth.Frames(rng.Range(0.15, 0.2)), 0.25);
            }
            else
            {
                Synth.Add(x, Crunch(rng.Range(0.06, 0.09), rng.Range(1200.0, 1800.0), 0.03), 0, 0.70);
            }
            return x;
        }

        /// <summary>電梯：鋼板上的塑膠地磚——空心、帶一點金屬的「咚」。</summary>
        static double[] Elevator(SynthRandom rng, int kind, int k, bool right, double force)
        {
            var x = Buffer(0.28);
            if (kind == HeelLeft || kind == HeelRight)
            {
                double[] plate = FoleySynth.Unit(FoleySynth.Hit(rng, 0.25, 0.002,
                    new[]
                    {
                        (rng.Range(150.0, 210.0), 1.0, rng.Range(0.03, 0.04)), (rng.Range(330.0, 460.0), 0.55, 0.028),
                        (rng.Range(700.0, 1100.0), 0.32, 0.022),
                    }, 0.06));
                double[] ring = FoleySynth.Unit(FoleySynth.Modes(rng, 10, 900.0, 3000.0, 0.02, 0.001, 0.15));
                double[] contact = Contact(rng, 500.0, 3000.0, 0.0015);
                Synth.Add(x, plate, 0, 0.66);
                Synth.Add(x, ring, 0, 0.12);
                Synth.Add(x, contact, 0, 0.35);
            }
            else if (kind == Toe)
            {
                double[] plate = FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.003, new[] { (rng.Range(170.0, 230.0), 1.0, 0.03), (rng.Range(380.0, 500.0), 0.4, 0.02) }));
                double[] slap = FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.001, 0.004, 300.0, 2500.0));
                double[] scuff = Scuff(rng, rng.Range(0.03, 0.05), 2500.0, 700.0);
                Synth.Add(x, plate, 0, 0.45);
                Synth.Add(x, slap, 0, 0.28);
                Synth.Add(x, scuff, Synth.Frames(0.004), 0.12);
                AddRustle(x, rng, rng.Range(0.08, 0.13), 0.04);
            }
            else
            {
                double[] plate = FoleySynth.Unit(FoleySynth.Hit(rng, 0.18, 0.004, new[] { (rng.Range(160.0, 220.0), 1.0, 0.026) }));
                double[] slap = FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.0015, 0.005, 250.0, 2200.0));
                Synth.Add(x, plate, 0, 0.40);
                Synth.Add(x, slap, 0, 0.28);
            }
            return FoleySynth.LowPass(x, 5500.0);
        }

        // ===================================================================================
        // 第四輪（2026-12-10）：木棧道、沙、土和落葉
        // ===================================================================================

        /// <summary>板子上被風吹上來的細沙被踩到：很細、很快散掉的顆粒（3–9 kHz）。</summary>
        static double[] Grit(SynthRandom rng, double seconds, double rate)
        {
            double[] g = FoleySynth.Grains(rng, seconds, t => rate * Math.Exp(-t / (seconds * 0.4)), t => Synth.Swell(t, 0.002, seconds, seconds * 0.8), 0.0008,
                new[] { (4200.0, 1.3, 1.0), (7800.0, 1.5, 0.6) }, 11000.0);
            return FoleySynth.Unit(g);
        }

        /// <summary>
        /// 木棧道：硬木床板（約 3 公分）架在根太上，底下是 15–20 公分的空間（海邊的步道）或更空的架子（展望台、觀景台）。
        /// 腳跟：床板和底下空腔的共振比室內的木地板低、散得慢（「咚」：85–140 Hz 的空腔、170–260、300–430 Hz 的板）＋鞋跟的「叩」＋接觸；
        /// 第 2 個變化是一塊鬆一點的板子：15–25 毫秒後多一下小的、音高不一樣的「喀」。板子上有一點細沙。
        /// </summary>
        static double[] Boardwalk(SynthRandom rng, int kind, int k, bool right, double force)
        {
            double shoe = right ? 1.03 : 0.98;
            var x = Buffer(0.30);
            if (kind == HeelLeft || kind == HeelRight)
            {
                double[] boards = FoleySynth.Unit(FoleySynth.Hit(rng, 0.26, 0.0018,
                    new[]
                    {
                        // 最低的「咚」（床板＋底下的空腔）散得最慢；上面的板共振很快散掉——兩個差不多大的共振一起拖長會互相拍（像腳跟敲了兩下）
                        (rng.Range(90.0, 130.0), 1.0, rng.Range(0.034, 0.045)), (rng.Range(230.0, 300.0), 0.5, 0.015),
                        (rng.Range(480.0, 650.0), 0.25, 0.010), (rng.Range(800.0, 1100.0), 0.12, 0.006),
                    }, 0.07));
                double[] tock = FoleySynth.Unit(FoleySynth.Modes(rng, 16, 550.0 * shoe, 4200.0 * shoe, 0.007, 0.0003, 0.07, 0.4));
                double[] contact = Contact(rng, 1100.0, 9000.0);
                Synth.Add(x, boards, 0, 0.70);
                Synth.Add(x, tock, 0, 0.42);
                Synth.Add(x, contact, 0, 0.24);
                Synth.Add(x, Grit(rng, rng.Range(0.025, 0.04), 1800.0), Synth.Frames(0.002), 0.07);
                if (k == 1)
                {
                    // 鬆一點的板子：晃一下又碰回去
                    double[] rattle = FoleySynth.Unit(FoleySynth.Hit(rng, 0.1, 0.001,
                        new[] { (rng.Range(220.0, 300.0), 1.0, 0.012), (rng.Range(520.0, 700.0), 0.5, 0.008) }));
                    Synth.Add(x, rattle, Synth.Frames(rng.Range(0.015, 0.025)), 0.28);
                }
            }
            else if (kind == Toe)
            {
                double[] boards = FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.002,
                    new[] { (rng.Range(120.0, 170.0), 0.8, 0.03), (rng.Range(200.0, 280.0), 1.0, 0.024), (rng.Range(380.0, 520.0), 0.45, 0.014) }));
                double[] toe = FoleySynth.Unit(FoleySynth.Modes(rng, 10, 500.0, 3000.0, 0.006, 0.0008, 0.05, 0.4));
                double[] scuff = Scuff(rng, rng.Range(0.03, 0.05), 3200.0);
                Synth.Add(x, boards, 0, 0.46);
                Synth.Add(x, toe, 0, 0.26);
                Synth.Add(x, scuff, Synth.Frames(0.003), 0.16);
                Synth.Add(x, Grit(rng, rng.Range(0.04, 0.07), 1400.0), Synth.Frames(0.004), 0.10);
                AddRustle(x, rng, rng.Range(0.08, 0.13), 0.035);
            }
            else
            {
                double[] boards = FoleySynth.Unit(FoleySynth.Hit(rng, 0.18, 0.003, new[] { (rng.Range(110.0, 160.0), 0.8, 0.028), (rng.Range(210.0, 290.0), 1.0, 0.02) }));
                double[] slap = FoleySynth.Unit(FoleySynth.Burst(rng, 0.03, 0.001, 0.004, 500.0, 6000.0));
                Synth.Add(x, boards, 0, 0.42);
                Synth.Add(x, slap, 0, 0.22);
                Synth.Add(x, Grit(rng, 0.03, 1000.0), Synth.Frames(0.003), 0.06);
            }
            return x;
        }

        /// <summary>
        /// 乾的沙：腳跟陷進去，沒有敲擊的起音——很悶的「噗」（60–110 Hz、6 毫秒才起來）＋沙子被壓下去的顆粒聲（PhISEM：一開始每秒幾千下、0.1–0.2 秒慢慢變稀，
        /// 共振 1–1.5 kHz、2.5–3.5 kHz，很小的 6 kHz）；前腳掌往後推的「沙」（比較長）＋被踢起來的細沙（稀疏的高頻顆粒，晚 40–80 毫秒）。
        /// </summary>
        static double[] Sand(SynthRandom rng, int kind, int k, bool right, double force)
        {
            var x = Buffer(0.34);
            double[] Crunch(double seconds, double rate, double tauShape, double bright)
            {
                double[] c = FoleySynth.Grains(rng, seconds, t => rate * Math.Exp(-t / tauShape), t => Synth.Swell(t, 0.006, seconds, seconds * 0.8), 0.0011,
                    new[] { (rng.Range(1000.0, 1500.0), 1.1, 1.0), (rng.Range(2500.0, 3500.0), 1.3, 0.55 * bright), (rng.Range(5500.0, 6800.0), 1.4, 0.18 * bright) }, 9000.0);
                return FoleySynth.Unit(c);
            }
            if (kind == HeelLeft || kind == HeelRight)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.006, new[] { (rng.Range(60.0, 110.0), 1.0, 0.022), (rng.Range(140.0, 200.0), 0.35, 0.012) }));
                Synth.Add(x, thud, 0, 0.55);
                Synth.Add(x, Crunch(rng.Range(0.13, 0.19), rng.Range(3500.0, 4500.0), 0.06, right ? 1.05 : 0.95), Synth.Frames(0.003), 0.80);
            }
            else if (kind == Toe)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.008, new[] { (rng.Range(90.0, 140.0), 1.0, 0.016) }));
                Synth.Add(x, thud, 0, 0.30);
                Synth.Add(x, Crunch(rng.Range(0.14, 0.2), rng.Range(2500.0, 3200.0), 0.08, 1.0), 0, 0.80);
                // 被踢起來的細沙：稀疏、很高、很小
                double[] spray = FoleySynth.Unit(FoleySynth.Grains(rng, 0.12, t => 600.0 * Math.Exp(-t / 0.05), t => Synth.Swell(t, 0.002, 0.12, 0.09), 0.0005,
                    new[] { (6500.0, 1.2, 1.0) }, 12000.0));
                Synth.Add(x, spray, Synth.Frames(rng.Range(0.04, 0.08)), 0.14);
                AddRustle(x, rng, rng.Range(0.09, 0.14), 0.03);
            }
            else
            {
                Synth.Add(x, Crunch(rng.Range(0.07, 0.1), rng.Range(1800.0, 2400.0), 0.04, 0.8), 0, 0.70);
            }
            return x;
        }

        /// <summary>
        /// 土和落葉：夯實的土路（悶響 80–150 Hz、15–20 毫秒）上一層乾的落葉——葉子被踩碎（很多個 1.5–9 kHz 的小碎裂，一開始很密、0.08–0.15 秒變稀）、
        /// 被鞋帶動的窸窣；第 3 個變化踩到一根小樹枝（很短、很乾的「啪」：2–4 kHz 的共振）。前腳掌：第二陣碎裂＋葉子被往後撥。
        /// </summary>
        static double[] Leaves(SynthRandom rng, int kind, int k, bool right, double force)
        {
            var x = Buffer(0.34);
            double[] Crunch(double seconds, double rate)
            {
                var c = new double[Synth.Frames(seconds + 0.02)];
                AmbienceKit.Crackle(c, rng, 0.0, seconds, t => rate * Math.Exp(-t / (seconds * 0.35)), t => Synth.Swell(t, 0.002, seconds, seconds * 0.8),
                    4200.0, 0.8, circular: false);
                AmbienceKit.Crackle(c, rng, 0.0, seconds, t => rate * 0.4 * Math.Exp(-t / (seconds * 0.3)), t => 0.7 * Synth.Swell(t, 0.002, seconds, seconds * 0.8),
                    2000.0, 0.7, circular: false);
                return FoleySynth.Unit(c);
            }
            if (kind == HeelLeft || kind == HeelRight)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.2, 0.003, new[] { (rng.Range(80.0, 150.0), 1.0, rng.Range(0.015, 0.02)), (rng.Range(180.0, 260.0), 0.35, 0.01) }));
                double[] rustle = FoleySynth.Unit(FoleySynth.Fabric(rng, rng.Range(0.08, 0.12), 0.006, 2000.0, 8000.0));
                Synth.Add(x, thud, 0, 0.45);
                Synth.Add(x, Crunch(rng.Range(0.09, 0.15), rng.Range(1800.0, 2800.0) * (right ? 1.05 : 0.95)), Synth.Frames(0.002), 0.85);
                Synth.Add(x, rustle, Synth.Frames(0.01), 0.18);
                if (k == 2)
                {
                    // 小樹枝：很短、很乾的「啪」
                    double[] twig = FoleySynth.Unit(FoleySynth.Modes(rng, 6, 1800.0, 4500.0, 0.004, 0.0002, 0.04, 0.2, 0.3));
                    Synth.Add(x, twig, Synth.Frames(rng.Range(0.02, 0.04)), 0.45);
                }
            }
            else if (kind == Toe)
            {
                double[] thud = FoleySynth.Unit(FoleySynth.Hit(rng, 0.15, 0.004, new[] { (rng.Range(120.0, 180.0), 1.0, 0.014) }));
                double[] rustle = FoleySynth.Unit(FoleySynth.Fabric(rng, rng.Range(0.12, 0.18), 0.01, 1800.0, 7500.0));
                Synth.Add(x, thud, 0, 0.25);
                Synth.Add(x, Crunch(rng.Range(0.08, 0.13), rng.Range(1400.0, 2000.0)), 0, 0.75);
                Synth.Add(x, rustle, Synth.Frames(0.02), 0.30);
                AddRustle(x, rng, rng.Range(0.09, 0.14), 0.03);
            }
            else
            {
                Synth.Add(x, Crunch(rng.Range(0.05, 0.08), rng.Range(900.0, 1400.0)), 0, 0.65);
                double[] rustle = FoleySynth.Unit(FoleySynth.Fabric(rng, 0.08, 0.006, 2000.0, 7000.0));
                Synth.Add(x, rustle, 0, 0.2);
            }
            return x;
        }
    }
}
