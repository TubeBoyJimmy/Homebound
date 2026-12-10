using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 百貨的禮品樓層（department_store）的聲音（聲音第四輪，2026-12-10）。
    /// <list type="bullet">
    /// <item>2D：<c>amb_dept_bed</c> 賣場的底（空調、遠處很多人的說話和腳步、偶爾收銀的嗶、紙袋）；<c>amb_dept_music</c> 天花板的喇叭放的賣場音樂（<see cref="VenueMusic.StoreBgm"/>：
    /// 自己寫的、輕鬆；好幾個小喇叭的音色、賣場的殘響）——這是環境聲的一部分，不是遊戲的背景音樂。</item>
    /// <item>3D：<c>amb_dept_escalator</c> 電扶梯（馬達很低的嗡、踏板經過梳齒板的「喀噠」每 0.8 秒、扶手帶的摩擦）；<c>amb_dept_fridge</c> 甜點的冷藏展示櫃（壓縮機的低鳴、風扇，靠近才聽得到）。</item>
    /// </list>
    /// </summary>
    public static class StoreRecipes
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        /// <summary>電扶梯的速度（m/s）、踏板的節距（m）：DepartmentStoreSpec.EscalatorSpeed、EscalatorStepPitch（EditMode 測試看住）。每 0.8 秒一階經過梳齒板。</summary>
        public const double EscalatorSpeed = 0.5;
        public const double EscalatorStepPitch = 0.4;
        public static double StepSeconds => EscalatorStepPitch / EscalatorSpeed;

        public static IEnumerable<SoundRecipe> Recipes()
        {
            yield return new SoundRecipe
            {
                Id = "amb_dept_bed", Channels = 2, Loop = true, Untracked = true, Render = v => Bed(),
                Method = "百貨的底（61 秒無縫循環，2D）：空調（左右不相關的寬頻、穩定）、遠處很多人說話（合成的人聲，10–25 公尺、賣場的殘響多、聽不出字）、" +
                         "遠處硬地板上的腳步（零星的「叩」）、偶爾收銀的兩聲「嗶」、紙袋的窸窣",
            };
            yield return new SoundRecipe
            {
                Id = "amb_dept_music", Channels = 2, Loop = true, Untracked = true, Render = v => Music(),
                Method = "賣場的背景音樂（100 秒無縫循環，2D）：自己寫的輕鬆的曲子（D 大調、96 BPM：玻璃音色的旋律、電鋼琴、圓的低音、沙鈴和邊擊）；" +
                         "從天花板好幾個小喇叭放出來——150 Hz 以下和 8 kHz 以上少、2.5 kHz 一點點喇叭的峰，四個喇叭遠近不同（6–24 毫秒的延遲）、賣場的殘響（1.0 秒）",
            };
            yield return new SoundRecipe
            {
                Id = "amb_dept_escalator", Loop = true, Render = v => Escalator(),
                Method = "電扶梯（16 秒無縫循環，3D、在上來的那一端）：機房的馬達很低的嗡（50 Hz 一族）和減速機的細鳴、" +
                         "踏板每 0.8 秒經過梳齒板一下輕的「喀噠」（0.4 公尺的節距 ÷ 0.5 m/s）、扶手帶的橡膠摩擦、鋼構的低沉轟聲",
            };
            yield return new SoundRecipe
            {
                Id = "amb_dept_fridge", Loop = true, Render = v => Fridge(),
                Method = "甜點的冷藏展示櫃（12 秒無縫循環，3D、在展示櫃底下）：壓縮機的低鳴（100 Hz 一族、兩個很接近的頻率慢慢拍頻）、冷凝器的風扇（寬頻的呼——）、偶爾一下膨脹的「滴答」；靠近才聽得到",
            };
        }

        // ===================================================================================
        // 賣場的底
        // ===================================================================================

        static SynthClip Bed()
        {
            const string id = "amb_dept_bed";
            const double seconds = 61.0;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "bed");
            var dry = new StereoBuffer(length);
            var send = new StereoBuffer(length);
            // 遠處的人：六組、10–25 公尺
            foreach ((double pan, double distance, int people, int women) in new[] { (-0.8, 12.0, 2, 2), (-0.3, 18.0, 3, 2), (0.2, 22.0, 2, 1), (0.6, 14.0, 2, 1), (0.9, 25.0, 3, 2), (-0.55, 24.0, 2, 1) })
            {
                var talkers = new ChatterSynth.Talker[people];
                for (int p = 0; p < people; p++) talkers[p] = ChatterSynth.Talker.Random(rng, p < women, 0.3);
                var table = new ChatterSynth.Table { Talkers = talkers, Pan = pan, Distance = distance, LaughRate = 0.02, Occlusion = 4500.0 };
                ChatterSynth.Place(rng, table, ChatterSynth.Conversation(rng, table, seconds, rng.Range(0.0, 5.0), 0.85), dry, send, 0.35);
            }
            // 遠處硬地板上的腳步：零星的「叩」（很多人走，聽得到的是最近的幾個）
            double t = rng.Range(0.0, 0.5);
            while (t < seconds)
            {
                double[] heel = FoleySynth.Unit(FoleySynth.Modes(rng, 12, 700.0, 5000.0, 0.006, 0.0002, 0.06));
                (double gl, double gr) = Synth.Pan(rng.Range(-0.9, 0.9));
                double lvl = 0.012 * rng.Range(0.3, 1.0);
                dry.AddMono(FoleySynth.LowPass(heel, 4000.0), Frames(t), gl * lvl, gr * lvl, circular: true);
                send.AddMono(heel, Frames(t), lvl * 0.6, lvl * 0.6, circular: true);
                t += rng.Range(0.15, 0.7);
            }
            // 收銀的兩聲「嗶」（遠，三次）、紙袋的窸窣（兩次）
            foreach (double at in new[] { 9.0, 31.5, 50.0 })
            {
                var beep = new double[Frames(0.3)];
                for (int k = 0; k < 2; k++)
                    for (int i = 0; i < Frames(0.08); i++)
                    {
                        double tt = (double)i / Synth.SampleRate;
                        beep[Frames(k * 0.12) + i] += Math.Sin(Synth.TwoPi * 2400.0 * tt) * Synth.Swell(tt, 0.004, 0.08, 0.01);
                    }
                dry.AddMono(FoleySynth.LowPass(beep, 4000.0), Frames(at), 0.006, 0.004, circular: true);
                send.AddMono(beep, Frames(at), 0.008, 0.008, circular: true);
            }
            foreach (double at in new[] { 20.0, 44.0 })
            {
                double[] bag = FoleySynth.Unit(FoleySynth.Grains(rng, 0.8, tt => 700.0, tt => Synth.Swell(tt, 0.08, 0.8, 0.3), 0.0025,
                    new[] { (2600.0, 0.9, 1.0), (5200.0, 1.1, 0.5) }));
                (double gl, double gr) = Synth.Pan(rng.Range(-0.6, 0.6));
                dry.AddMono(bag, Frames(at), gl * 0.02, gr * 0.02, circular: true);
                send.AddMono(bag, Frames(at), 0.01, 0.01, circular: true);
            }
            // 賣場的殘響（約 1,000 m³、1.0 秒）：遠的人聲殘響的比例高
            var room = new RoomReverb(1.0, 0.5, 1.4, 0.02);
            StereoBuffer wet = room.Run(send, circular: true);
            var crowd = new StereoBuffer(length);
            crowd.Mix(dry, 1.0);
            crowd.Mix(wet, 1.1);
            Dsp.Filter(crowd, () => { Biquad lp = Biquad.LowPass(6000.0, 0.707); return v => lp.Process(v); }, circular: true);
            // 空調：穩定的寬頻（左右不相關）
            var hvL = new AmbienceKit.Band(rng, 70.0, 3000.0);
            var hvR = new AmbienceKit.Band(rng, 70.0, 3000.0);
            double[] airL = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i => hvL.Next());
            double[] airR = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i => hvR.Next());
            double sc = crowd.Rms(), sa = Synth.Rms(airL);
            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                left[i] = crowd.L[i] / sc + airL[i] / sa * 0.55;
                right[i] = crowd.R[i] / sc + airR[i] / sa * 0.55;
            }
            return AmbienceKit.FinishStereo(left, right, -25.0, -6.0, rotateToQuietest: true);
        }

        // ===================================================================================
        // 賣場的音樂（天花板的喇叭）
        // ===================================================================================

        static SynthClip Music()
        {
            MusicRender render = MusicRenderer.Render(VenueMusic.StoreBgm());
            int n = render.Audio.Length;
            // 賣場的喇叭系統通常是單聲道：先混成一聲道，再從四個天花板的喇叭（遠近、左右不同）放出來
            var mono = new double[n];
            for (int i = 0; i < n; i++) mono[i] = 0.5 * (render.Audio.L[i] + render.Audio.R[i]);
            // 小喇叭的音色：150 Hz 以下、8 kHz 以上少，2.5 kHz 一點點喇叭的峰（小喇叭的中高頻比較突出：聽起來「從天花板來」而不是悶在牆後面）
            Biquad hp1 = Biquad.HighPass(150.0, 0.707), hp2 = Biquad.HighPass(150.0, 0.707), lp = Biquad.LowPass(8000.0, 0.707);
            Eq cone = Eq.Peak(2500.0, 4.0, 1.0), presence = Eq.HighShelf(1800.0, 4.0), body = Eq.LowShelf(350.0, -3.0);
            AmbienceKit.FilterLoop(mono, v => body.Process(presence.Process(cone.Process(lp.Process(hp2.Process(hp1.Process(v)))))));
            var speakers = new StereoBuffer(n);
            foreach ((double delay, double gain, double pan) in new[] { (0.006, 1.0, -0.3), (0.011, 0.7, 0.45), (0.017, 0.5, -0.7), (0.024, 0.4, 0.8) })
            {
                (double gl, double gr) = Synth.Pan(pan);
                speakers.AddMono(mono, Frames(delay), gl * gain, gr * gain, circular: true);
            }
            var send = new StereoBuffer(n);
            send.AddMono(mono, 0, 1.0, 1.0);
            var room = new RoomReverb(1.0, 0.45, 1.4, 0.02);
            StereoBuffer wet = room.Run(send, circular: true);
            speakers.Mix(wet, 0.6);
            return AmbienceKit.FinishStereo(speakers.L, speakers.R, -24.0, -6.0, rotateToQuietest: true);
        }

        // ===================================================================================
        // 電扶梯、冷藏展示櫃
        // ===================================================================================

        static SynthClip Escalator()
        {
            const string id = "amb_dept_escalator";
            const double seconds = 16.0;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "escalator");
            var x = new double[length];
            // 馬達的嗡：100 Hz 為主（電源頻率的兩倍）、50 Hz 很小。第一版 50 Hz 的基音最大（佔整個檔 40% 的能量），
            // 試聽的混音整層樓都有一條 50 Hz 的線（16 公尺外的書店角也有），改掉
            double f50 = AmbienceKit.LoopHz(50.0, seconds), gear = AmbienceKit.LoopHz(420.0, seconds), beat = AmbienceKit.LoopHz(0.25, seconds);
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                x[i] = 0.02 * (0.35 * Math.Sin(Synth.TwoPi * f50 * t) + Math.Sin(Synth.TwoPi * 2 * f50 * t + 0.4) + 0.3 * Math.Sin(Synth.TwoPi * 3 * f50 * t + 1.2))
                     + 0.008 * Math.Sin(Synth.TwoPi * gear * t) * (1.0 + 0.3 * Math.Sin(Synth.TwoPi * beat * t));
            }
            // 鋼構的低沉轟聲、扶手帶的摩擦
            var rumble = new AmbienceKit.Band(rng, 40.0, 220.0, steep: true);
            var rub = new AmbienceKit.Band(rng, 700.0, 3500.0);
            var rubMod = new SmoothRandom(rng, 2.0);
            double[] r1 = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i => rumble.Next());
            double[] r2 = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i => rub.Next() * (1.0 + 0.3 * rubMod.Next()));
            double s1 = Synth.Rms(r1), s2 = Synth.Rms(r2);
            for (int i = 0; i < length; i++) x[i] += r1[i] / s1 * 0.04 + r2[i] / s2 * 0.012;
            // 踏板經過梳齒板：每 0.8 秒一下輕的「喀噠」（前輪、後輪兩下）
            int steps = (int)Math.Round(seconds / StepSeconds);
            for (int k = 0; k < steps; k++)
            {
                double t0 = k * seconds / steps;
                double[] a = FoleySynth.Unit(FoleySynth.Hit(rng, 0.06, 0.001, new[] { (rng.Range(900.0, 1300.0), 1.0, 0.008), (rng.Range(2200.0, 3000.0), 0.4, 0.004) }));
                double[] b = FoleySynth.Unit(FoleySynth.Hit(rng, 0.06, 0.001, new[] { (rng.Range(800.0, 1100.0), 1.0, 0.007) }));
                AmbienceKit.AddLoop(x, a, Frames(t0), 0.05 * rng.Range(0.8, 1.0));
                AmbienceKit.AddLoop(x, b, Frames(t0 + rng.Range(0.035, 0.05)), 0.035 * rng.Range(0.8, 1.0));
            }
            // 檔案做大一點（第一版 -26 dB：站在電扶梯口只比店裡的聲音小 12 dB，聽不到）；嗡小了之後 RMS -21.5 的 A 加權和 -19 時一樣（約 -31）
            return AmbienceKit.FinishMono(x, -21.5, -6.0, rotateToQuietest: true);
        }

        static SynthClip Fridge()
        {
            const string id = "amb_dept_fridge";
            const double seconds = 12.0;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "fridge");
            var x = new double[length];
            // 壓縮機：100 Hz 一族，兩個差 0.25 Hz 的頻率慢慢拍頻（整數個週期：接縫連續）
            double fa = AmbienceKit.LoopHz(100.0, seconds), fb = AmbienceKit.LoopHz(100.25, seconds), f50 = AmbienceKit.LoopHz(50.0, seconds);
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Synth.SampleRate;
                x[i] = 0.05 * (Math.Sin(Synth.TwoPi * fa * t) + 0.8 * Math.Sin(Synth.TwoPi * fb * t + 0.5)) + 0.04 * Math.Sin(Synth.TwoPi * 2 * fa * t + 0.9)
                     + 0.015 * Math.Sin(Synth.TwoPi * 3 * fa * t + 0.2) + 0.02 * Math.Sin(Synth.TwoPi * f50 * t);
            }
            // 冷凝器的風扇：寬頻的呼——（葉片通過的頻率約 120 Hz 一點點）
            var fan = new AmbienceKit.Band(rng, 150.0, 2500.0);
            double[] air = AmbienceKit.LoopSignal(length, Frames(1.0), Frames(0.3), i => fan.Next());
            double sa = Synth.Rms(air);
            double blade = AmbienceKit.LoopHz(120.0, seconds);
            for (int i = 0; i < length; i++) x[i] += air[i] / sa * 0.025 * (1.0 + 0.15 * Math.Sin(Synth.TwoPi * blade * i / Synth.SampleRate));
            // 偶爾一下膨脹的「滴答」
            foreach (double at in new[] { 3.4, 9.1 })
            {
                double[] tick = FoleySynth.Unit(FoleySynth.Hit(rng, 0.05, 0.0008, new[] { (rng.Range(1800.0, 2600.0), 1.0, 0.004) }));
                AmbienceKit.AddLoop(x, tick, Frames(at), 0.04);
            }
            return AmbienceKit.FinishMono(x, -28.0);
        }
    }
}
