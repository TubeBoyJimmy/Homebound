using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 「隔著一段距離、聽不清楚內容的人聲」（咖啡廳、餐廳的交談聲；聲音第三輪，2026-12-10）。沒有錄音、沒有任何真的字：
    /// 每一個「說話的人」是聲門的脈衝（頻帶限制的鋸齒波＋氣音）經過四個共振峰（Klatt 的串聯共振器），母音照日語的五個母音隨機挑、
    /// 子音只是「這裡有一段摩擦／爆破／鼻音」的聲學形狀，所以聽起來像說話、但組不出任何一個字。
    /// <list type="bullet">
    /// <item>節奏：一個音節 150–220 毫秒（每秒約 5 個），四到十個音節一句、句和句之間停 0.2–0.6 秒；兩三個人一桌輪流說（換人時停 0.15–0.8 秒），
    /// 聽的人偶爾「嗯」一聲；偶爾一陣笑（3–6 個「哈」，每秒約 4.5 個、音高高）。說話的節奏讓音量在 3–6 Hz 起伏（調變頻譜的峰）。</item>
    /// <item>音高：男聲 100–130 Hz、女聲 185–235 Hz；每一句從高往低（下傾），句中有一兩個重音的起伏、偶爾句尾上揚，每一聲都有一點點抖動。</item>
    /// <item>空間：每一桌在不同的左右位置、不同的距離（越遠越小、越悶），全部送進同一個房間的殘響（遠的桌子殘響的比例高），最後整體再悶一點（隔著一段距離）。</item>
    /// <item>無縫循環：每一句各自算好，照開始的時間畫在一個環上（超過結尾的接回開頭）；殘響、濾波器都在環上跑兩圈。</item>
    /// </list>
    /// 母音的共振峰（男聲）：日語的 a 765／1138、i 302／2463、u 295／1071、e 517／2066、o 465／794 Hz（F1／F2；Graaf &amp; Beinum 1983 的一位說話的人；
    /// 日語的 u 不圓唇，F2 取高一點 1250 Hz），女聲乘 1.12–1.2。
    /// </summary>
    public static class ChatterSynth
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        /// <summary>日語的五個母音（男聲的 F1、F2、F3、F4）。</summary>
        static readonly double[][] Vowels =
        {
            new[] { 765.0, 1138.0, 2450.0, 3400.0 }, // a
            new[] { 302.0, 2263.0, 2950.0, 3600.0 }, // i
            new[] { 320.0, 1450.0, 2300.0, 3300.0 }, // u（不圓唇、偏前）
            new[] { 517.0, 1966.0, 2600.0, 3500.0 }, // e
            new[] { 465.0, 794.0, 2450.0, 3300.0 },  // o
        };

        /// <summary>母音出現的機率（日語的 a、i、u、e、o 大約的比例）。</summary>
        static readonly double[] VowelWeights = { 0.26, 0.20, 0.20, 0.13, 0.21 };

        /// <summary>子音的種類：只描述聲學的形狀（多長、有沒有聲帶振動、摩擦在哪個頻帶、有沒有爆破）。</summary>
        enum Consonant { None, StopVoiceless, StopVoiced, Fricative, Sh, H, Nasal, Tap, Glide }

        static readonly (Consonant kind, double weight)[] ConsonantWeights =
        {
            (Consonant.None, 0.10), (Consonant.StopVoiceless, 0.26), (Consonant.StopVoiced, 0.08), (Consonant.Fricative, 0.12), (Consonant.Sh, 0.08),
            (Consonant.H, 0.07), (Consonant.Nasal, 0.17), (Consonant.Tap, 0.07), (Consonant.Glide, 0.05),
        };

        /// <summary>一個說話的人。</summary>
        public sealed class Talker
        {
            public bool Female;
            public double BaseF0;
            public double FormantScale;
            public double Breathiness;
            /// <summary>聲門的柔和程度：聲源的一階低通（Hz）；小聲、放鬆的聲音比較暗。</summary>
            public double SourceTilt;
            /// <summary>這個人說話的速度（倍率，1 = 一般）。</summary>
            public double Rate;
            /// <summary>這個人的音量（倍率）。</summary>
            public double Level;

            public static Talker Random(SynthRandom rng, bool female, double effort)
            {
                return new Talker
                {
                    Female = female,
                    BaseF0 = female ? rng.Range(185.0, 235.0) : rng.Range(100.0, 130.0),
                    FormantScale = female ? rng.Range(1.12, 1.2) : rng.Range(0.96, 1.04),
                    Breathiness = female ? rng.Range(0.10, 0.18) : rng.Range(0.05, 0.10),
                    SourceTilt = (female ? 1700.0 : 1500.0) * (0.85 + 0.3 * effort) * rng.Vary(0.1),
                    Rate = rng.Range(0.9, 1.12),
                    Level = rng.Range(0.8, 1.0),
                };
            }
        }

        /// <summary>一段話（一句、一聲「嗯」、一陣笑）：在環上的開始時間、誰說的、算好的取樣（單聲道）。</summary>
        public sealed class Utterance
        {
            public double Start;
            public int Talker;
            public double[] Samples;
        }

        /// <summary>一桌：幾個人、在哪裡（左右 -1…1、距離公尺）。</summary>
        public sealed class Table
        {
            public Talker[] Talkers;
            public double Pan;
            public double Distance;
            /// <summary>中間隔著別人、家具：再悶一點（低通 Hz）。</summary>
            public double Occlusion;
            /// <summary>這一桌多愛笑（每秒的機率）。</summary>
            public double LaughRate;
        }

        // ===================================================================================
        // 一句話
        // ===================================================================================

        /// <summary>一個音節的計畫：子音、母音、長度、音高的倍率、音量。</summary>
        struct Syllable
        {
            public Consonant C;
            public double ConsonantSeconds;
            public int Vowel;
            public double VowelSeconds;
            public double Pitch;
            public double Amp;
            public bool Devoiced;
            /// <summary>這個音節的母音稍微偏一點（說話時母音不會每次都到位：弱化、前後音的影響）。</summary>
            public double[] Formant;
        }

        static T Pick<T>(SynthRandom rng, (T item, double weight)[] table)
        {
            double total = 0.0;
            foreach ((T _, double w) in table) total += w;
            double r = rng.NextDouble() * total;
            foreach ((T item, double w) in table)
            {
                r -= w;
                if (r <= 0.0) return item;
            }
            return table[table.Length - 1].item;
        }

        /// <summary>母音的共振峰往中間偏一點（弱化）：F1、F2 各 ±10% 左右。</summary>
        static double[] Reduction(SynthRandom rng) => new[] { rng.Vary(0.10), rng.Vary(0.10), rng.Vary(0.04), 1.0 };

        static int PickVowel(SynthRandom rng)
        {
            double r = rng.NextDouble();
            for (int i = 0; i < VowelWeights.Length; i++)
            {
                r -= VowelWeights[i];
                if (r <= 0.0) return i;
            }
            return 0;
        }

        /// <summary>一句話：count 個音節。question：句尾上揚。回傳單聲道的取樣（頭尾是 0）。</summary>
        public static double[] Phrase(SynthRandom rng, Talker talker, int count, double loudness, bool question)
        {
            var plan = new List<Syllable>(count);
            // 重音（日語的音高重音：某個音節之後往下掉）：一句話裡一兩個
            int accent1 = rng.NextDouble() < 0.8 ? (int)(rng.NextDouble() * Math.Min(3, count)) : -1;
            int accent2 = count > 5 && rng.NextDouble() < 0.6 ? 3 + (int)(rng.NextDouble() * (count - 4)) : -1;
            for (int i = 0; i < count; i++)
            {
                var s = new Syllable
                {
                    C = Pick(rng, ConsonantWeights),
                    Vowel = PickVowel(rng),
                    Formant = Reduction(rng),
                };
                double rate = talker.Rate;
                s.ConsonantSeconds = s.C switch
                {
                    Consonant.None => 0.0,
                    Consonant.StopVoiceless => rng.Range(0.060, 0.095),
                    Consonant.StopVoiced => rng.Range(0.045, 0.070),
                    Consonant.Fricative => rng.Range(0.075, 0.110),
                    Consonant.Sh => rng.Range(0.080, 0.115),
                    Consonant.H => rng.Range(0.050, 0.075),
                    Consonant.Nasal => rng.Range(0.050, 0.075),
                    Consonant.Tap => rng.Range(0.018, 0.028),
                    _ => rng.Range(0.035, 0.055),
                } / rate;
                s.VowelSeconds = rng.Range(0.095, 0.145) / rate * (rng.NextDouble() < 0.12 ? 1.8 : 1.0); // 偶爾長音
                // 句尾拉長
                if (i == count - 1) s.VowelSeconds *= rng.Range(1.25, 1.6);
                // 無聲化：無聲子音後面的 i、u 有時候變成氣音（日語的特徵）
                s.Devoiced = (s.Vowel == 1 || s.Vowel == 2) && (s.C == Consonant.StopVoiceless || s.C == Consonant.Fricative || s.C == Consonant.Sh)
                             && i < count - 1 && rng.NextDouble() < 0.35;
                // 音高：下傾（句首 1.12 → 句尾 0.86）× 重音 × 一點點隨機
                double u = count > 1 ? (double)i / (count - 1) : 0.0;
                double pitch = 1.12 - 0.26 * u;
                if (i == accent1 || i == accent2) pitch *= rng.Range(1.10, 1.22);
                else if ((accent1 >= 0 && i == accent1 + 1) || (accent2 >= 0 && i == accent2 + 1)) pitch *= 0.93;
                if (question && i == count - 1) pitch *= 1.25;
                s.Pitch = pitch * rng.Vary(0.03);
                s.Amp = (i == count - 1 ? 0.8 : 1.0) * (i == accent1 || i == accent2 ? 1.12 : 1.0) * rng.Range(0.85, 1.0);
                plan.Add(s);
            }
            return Render(rng, talker, plan, loudness, question);
        }

        /// <summary>一聲「嗯」「ええ」之類的回應（很短、小聲、鼻音或母音）。</summary>
        public static double[] Backchannel(SynthRandom rng, Talker talker)
        {
            var s = new Syllable
            {
                C = rng.NextDouble() < 0.6 ? Consonant.Nasal : Consonant.None,
                Vowel = rng.NextDouble() < 0.5 ? 3 : 2,
                VowelSeconds = rng.Range(0.12, 0.22),
                Pitch = rng.Range(0.92, 1.05),
                Amp = 0.8,
                Formant = Reduction(rng),
            };
            s.ConsonantSeconds = s.C == Consonant.Nasal ? rng.Range(0.10, 0.16) : 0.0;
            return Render(rng, talker, new List<Syllable> { s }, 0.55, false);
        }

        /// <summary>
        /// 一陣笑：3–6 個「哈」（氣音開頭的 a），每秒約 4.5 個、音高比說話高 1.4–1.8 倍、一個比一個小、一個比一個低（笑的研究：Bachorowski 等 2001 的描述）。
        /// </summary>
        public static double[] Laugh(SynthRandom rng, Talker talker)
        {
            int calls = 3 + (int)(rng.NextDouble() * 4);
            var plan = new List<Syllable>(calls);
            double high = rng.Range(1.4, 1.8);
            for (int i = 0; i < calls; i++)
            {
                double u = (double)i / Math.Max(1, calls - 1);
                plan.Add(new Syllable
                {
                    C = Consonant.H,
                    ConsonantSeconds = rng.Range(0.06, 0.09),
                    Vowel = rng.NextDouble() < 0.75 ? 0 : 3,
                    VowelSeconds = rng.Range(0.07, 0.10),
                    Pitch = high * (1.0 - 0.18 * u) * rng.Vary(0.04),
                    Amp = (1.0 - 0.45 * u) * rng.Range(0.85, 1.0),
                    Formant = Reduction(rng),
                });
            }
            var breathy = new Talker
            {
                Female = talker.Female, BaseF0 = talker.BaseF0, FormantScale = talker.FormantScale, Breathiness = Math.Min(0.6, talker.Breathiness * 3.0),
                SourceTilt = talker.SourceTilt * 1.2, Rate = talker.Rate, Level = talker.Level,
            };
            return Render(rng, breathy, plan, 0.95, false);
        }

        /// <summary>
        /// 照音節的計畫算出取樣：聲源（頻帶限制的鋸齒波＋氣音）→ 四個串聯的共振峰；摩擦音、爆破的雜訊走另一條並聯的帶通。
        /// 參數每 16 個取樣更新一次（共振峰往下一個母音滑過去，約 35 毫秒的轉換）。
        /// </summary>
        static double[] Render(SynthRandom rng, Talker talker, List<Syllable> plan, double loudness, bool question)
        {
            const int block = 16;
            // 時間軸：每個音節的子音、母音的開始時間
            var cStart = new double[plan.Count];
            var vStart = new double[plan.Count];
            double t0 = 0.03;
            for (int i = 0; i < plan.Count; i++)
            {
                cStart[i] = t0;
                vStart[i] = t0 + plan[i].ConsonantSeconds;
                t0 = vStart[i] + plan[i].VowelSeconds;
            }
            double total = t0 + 0.08;
            int n = Frames(total);
            var output = new double[n];

            var saw = new Oscillator(Oscillator.Shape.Saw, rng.NextDouble());
            var jitter = new SmoothRandom(rng, 30.0);
            var drift = new SmoothRandom(rng, 3.0);
            var shimmer = new SmoothRandom(rng, 40.0);
            double tiltCoeff = Math.Exp(-Synth.TwoPi * talker.SourceTilt / Synth.SampleRate);
            double tilt = 0.0;
            var formants = new Resonator[5];
            for (int k = 0; k < 5; k++) formants[k] = new Resonator();
            // 第五個共振峰（固定）：Klatt 的串聯式合成器也有 F5 和高頻的修正，少了它 3 kHz 以上掉得太快、聽起來悶在罐子裡
            formants[4].Set((talker.Female ? 5200.0 : 4500.0) * talker.FormantScale / (talker.Female ? 1.12 : 1.0), 300.0);
            Biquad fricS = Biquad.BandPass(6200.0 * (talker.Female ? 1.08 : 1.0), 1.4), fricSh = Biquad.BandPass(3300.0 * (talker.Female ? 1.08 : 1.0), 1.1);
            Biquad burstK = Biquad.BandPass(1800.0, 1.0), burstT = Biquad.BandPass(4200.0, 1.0);
            Biquad nasalLp = Biquad.LowPass(900.0, 0.707);
            // 高頻的修正（Klatt 的 higher-pole correction）：串聯的五個共振峰之外還有更高的共振，少了它們 2 kHz 以上掉得太快
            Eq presence = Eq.HighShelf(2500.0, 14.0, 0.8);
            // 長時間平均頻譜的校正（和 Byrne 1994 的 LTASS 比過）：母音 a、o 的 F1／F2 在 0.7–1.2 kHz 疊在一起太多，F2 的兩群之間（1.6 kHz）太空
            Eq midDip = Eq.Peak(950.0, -4.0, 1.0), gapFill = Eq.Peak(1650.0, 6.0, 1.4), f45Fill = Eq.Peak(4000.0, 5.0, 1.4);
            double fs = talker.FormantScale;
            double[] scale = { fs * (talker.Female ? 1.05 : 1.0), fs, fs * 0.98, fs * 0.96 };
            // 目前的共振峰（平滑地往目標滑）
            var cur = new double[4];
            var target = new double[4];
            for (int k = 0; k < 4; k++) cur[k] = Vowels[plan[0].Vowel][k] * scale[k];
            double voicing = 0.0, frication = 0.0, aspiration = 0.0, burst = 0.0, nasal = 0.0, amp = 0.0, f0 = talker.BaseF0;
            int burstKind = 0;
            double formantGlide = 1.0 - Math.Exp(-block / (0.035 * Synth.SampleRate));
            double envGlide = 1.0 - Math.Exp(-block / (0.006 * Synth.SampleRate));
            double pitchGlide = 1.0 - Math.Exp(-block / (0.04 * Synth.SampleRate));
            double wantVoicing = 0, wantFric = 0, wantAsp = 0, wantNasal = 0, wantAmp = 0, wantF0 = talker.BaseF0;
            int seg = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Synth.SampleRate;
                if (i % block == 0)
                {
                    // 現在在哪一個音節的哪一段
                    while (seg < plan.Count - 1 && t >= cStart[seg + 1]) seg++;
                    Syllable s = plan[seg];
                    bool inConsonant = t >= cStart[seg] && t < vStart[seg];
                    bool inVowel = t >= vStart[seg] && t < vStart[seg] + s.VowelSeconds;
                    bool after = t >= vStart[plan.Count - 1] + plan[plan.Count - 1].VowelSeconds;
                    double[] v = Vowels[s.Vowel];
                    for (int k = 0; k < 4; k++) target[k] = v[k] * scale[k] * s.Formant[k];
                    wantFric = 0.0;
                    wantAsp = talker.Breathiness;
                    wantNasal = 0.0;
                    wantAmp = s.Amp;
                    burstKind = 0;
                    if (after || t < cStart[0])
                    {
                        wantVoicing = 0.0;
                        wantAsp = 0.0;
                        wantAmp = 0.0;
                    }
                    else if (inConsonant)
                    {
                        double into = (t - cStart[seg]) / Math.Max(1e-4, s.ConsonantSeconds);
                        switch (s.C)
                        {
                            case Consonant.StopVoiceless:
                                // 閉鎖（安靜）→ 最後 12 毫秒爆破＋送氣
                                wantVoicing = 0.0;
                                wantAsp = into > 0.75 ? 0.35 : 0.0;
                                if (into > 0.7 && into < 0.85) burstKind = rng.NextDouble() < 0.5 ? 1 : 2;
                                break;
                            case Consonant.StopVoiced:
                                wantVoicing = into < 0.8 ? 0.08 : 0.5;
                                wantAsp = 0.0;
                                target[0] = 250.0 * scale[0];
                                if (into > 0.75 && into < 0.9) burstKind = 1;
                                break;
                            case Consonant.Fricative:
                                wantVoicing = 0.0;
                                wantFric = 1.0;
                                wantAsp = 0.0;
                                break;
                            case Consonant.Sh:
                                wantVoicing = 0.0;
                                wantFric = -1.0; // 負的代表「シ」的帶通
                                wantAsp = 0.0;
                                break;
                            case Consonant.H:
                                wantVoicing = 0.0;
                                wantAsp = 0.9;
                                break;
                            case Consonant.Nasal:
                                wantVoicing = 0.25;
                                wantNasal = 1.0;
                                target[0] = 260.0 * scale[0];
                                break;
                            case Consonant.Tap:
                                wantVoicing = 0.25;
                                target[2] *= 0.85;
                                break;
                            default:
                                wantVoicing = 0.45;
                                // 滑音：從 i 或 u 的位置滑過來
                                double[] from = Vowels[rng.NextDouble() < 0.5 ? 1 : 2];
                                for (int k = 0; k < 2; k++) target[k] = from[k] * scale[k];
                                break;
                        }
                    }
                    else if (inVowel)
                    {
                        wantVoicing = s.Devoiced ? 0.0 : 1.0;
                        if (s.Devoiced) wantAsp = 0.7;
                    }
                    else
                    {
                        wantVoicing = 0.0;
                    }
                    wantF0 = talker.BaseF0 * s.Pitch;
                    // 母音的音量：中間大一點
                    if (inVowel)
                    {
                        double vu = (t - vStart[seg]) / Math.Max(1e-4, s.VowelSeconds);
                        wantAmp *= 0.35 + 0.65 * Math.Sin(Math.PI * Math.Min(1.0, vu));
                    }
                    for (int k = 0; k < 4; k++) cur[k] += (target[k] - cur[k]) * formantGlide;
                    voicing += (wantVoicing - voicing) * envGlide;
                    frication += (Math.Abs(wantFric) - frication) * envGlide;
                    aspiration += (wantAsp - aspiration) * envGlide;
                    nasal += (wantNasal - nasal) * envGlide;
                    amp += (wantAmp - amp) * envGlide;
                    f0 += (wantF0 - f0) * pitchGlide;
                    double[] bw = { 70.0 + 0.06 * cur[0], 110.0 + 0.04 * cur[1], 170.0, 240.0 };
                    if (nasal > 0.5) bw[0] = 110.0;
                    for (int k = 0; k < 4; k++) formants[k].Set(cur[k], bw[k]);
                    if (burstKind != 0) burst = 1.0;
                }
                // 聲源：鋸齒波（頻帶限制）＋一點點抖動和閃爍，經過一階低通（聲門的柔和）＋氣音
                double pitchNow = f0 * (1.0 + 0.006 * jitter.Next() + 0.01 * drift.Next());
                double buzz = saw.Next(pitchNow) * (1.0 + 0.05 * shimmer.Next());
                double noise = rng.Bipolar();
                tilt = buzz * (1.0 - tiltCoeff) + tilt * tiltCoeff;
                double source = tilt * voicing * 3.0 + noise * aspiration * 0.5;
                double y = source;
                for (int k = 0; k < 5; k++) y = formants[k].Process(y);
                y = f45Fill.Process(gapFill.Process(midDip.Process(presence.Process(y))));
                // 鼻音：比較悶、比較小
                if (nasal > 0.01) y = y * (1.0 - 0.55 * nasal) + nasalLp.Process(y) * 0.25 * nasal;
                // 摩擦音（ス、シ）
                double fric = 0.0;
                if (frication > 0.001)
                {
                    double ns = rng.Bipolar();
                    fric = (fricS.Process(ns) * 0.9 + fricSh.Process(ns) * 0.25) * frication;
                }
                // 爆破
                double b = 0.0;
                if (burst > 0.001)
                {
                    double nb = rng.Bipolar();
                    b = (burstK.Process(nb) * 0.7 + burstT.Process(nb) * 0.5) * burst;
                    burst *= Math.Exp(-1.0 / (0.004 * Synth.SampleRate));
                }
                output[i] = (y + fric + b * 0.6) * amp;
            }
            Synth.HighPassDc(output, 1);
            Synth.FadeIn(output, 1, Frames(0.01));
            Synth.FadeOut(output, 1, Frames(0.03));
            double rms = 0.0;
            foreach (double v in output) rms += v * v;
            rms = Math.Sqrt(rms / Math.Max(1, output.Length));
            double gain = rms > 1e-9 ? 0.1 * loudness * talker.Level / rms : 0.0;
            for (int i = 0; i < output.Length; i++) output[i] *= gain;
            return output;
        }

        /// <summary>Klatt 的二階共振器（直流增益 1）：共振峰的頻率、頻寬可以邊跑邊改。</summary>
        sealed class Resonator
        {
            double _a, _b, _c, _y1, _y2;

            public void Set(double f, double bw)
            {
                double t = 1.0 / Synth.SampleRate;
                f = Math.Min(f, Synth.SampleRate * 0.45);
                _c = -Math.Exp(-Synth.TwoPi * bw * t);
                _b = 2.0 * Math.Exp(-Math.PI * bw * t) * Math.Cos(Synth.TwoPi * f * t);
                _a = 1.0 - _b - _c;
            }

            public double Process(double x)
            {
                double y = _a * x + _b * _y1 + _c * _y2;
                _y2 = _y1;
                _y1 = y;
                return y;
            }
        }

        // ===================================================================================
        // 一桌的對話（畫在環上）
        // ===================================================================================

        /// <summary>
        /// 一桌在 seconds 秒的環上的對話：輪流說話（每一輪一到三句），換人時停一下，聽的人偶爾「嗯」，偶爾一陣笑。
        /// 回傳這一桌全部的話（開始時間、誰、取樣）；startOffset 讓不同桌子不要同時開口。
        /// </summary>
        public static List<Utterance> Conversation(SynthRandom rng, Table table, double seconds, double startOffset, double talkiness = 1.0)
        {
            var list = new List<Utterance>();
            double t = startOffset;
            int speaker = (int)(rng.NextDouble() * table.Talkers.Length);
            while (t < seconds + startOffset)
            {
                Talker who = table.Talkers[speaker];
                int phrases = 1 + (int)(rng.NextDouble() * 3);
                for (int p = 0; p < phrases; p++)
                {
                    int syllables = 4 + (int)(rng.NextDouble() * 7);
                    double[] phrase = Phrase(rng, who, syllables, rng.Range(0.88, 1.0), rng.NextDouble() < 0.18);
                    list.Add(new Utterance { Start = t, Talker = speaker, Samples = phrase });
                    double length = (double)phrase.Length / Synth.SampleRate;
                    // 聽的人在句子之間「嗯」一聲
                    if (table.Talkers.Length > 1 && rng.NextDouble() < 0.3)
                    {
                        int listener = (speaker + 1 + (int)(rng.NextDouble() * (table.Talkers.Length - 1))) % table.Talkers.Length;
                        double[] bc = Backchannel(rng, table.Talkers[listener]);
                        list.Add(new Utterance { Start = t + length - rng.Range(0.05, 0.15), Talker = listener, Samples = bc });
                    }
                    t += length + rng.Range(0.10, 0.30) / talkiness;
                }
                // 偶爾一陣笑（說的人、或另一個人、或兩個一起）
                if (rng.NextDouble() < table.LaughRate * 6.0)
                {
                    int laugher = (int)(rng.NextDouble() * table.Talkers.Length);
                    double at = t - rng.Range(0.1, 0.3);
                    list.Add(new Utterance { Start = at, Talker = laugher, Samples = Laugh(rng, table.Talkers[laugher]) });
                    if (table.Talkers.Length > 1 && rng.NextDouble() < 0.4)
                    {
                        int other = (laugher + 1) % table.Talkers.Length;
                        list.Add(new Utterance { Start = at + rng.Range(0.05, 0.25), Talker = other, Samples = Laugh(rng, table.Talkers[other]) });
                    }
                    t += rng.Range(0.5, 0.9);
                }
                // 換人；偶爾停比較久（喝一口咖啡、吃東西）
                speaker = (speaker + 1 + (int)(rng.NextDouble() * Math.Max(1, table.Talkers.Length - 1))) % table.Talkers.Length;
                t += rng.NextDouble() < 0.06 ? rng.Range(1.0, 2.5) : rng.Range(0.08, 0.45) / talkiness;
            }
            return list;
        }

        /// <summary>
        /// 把一桌的話放進立體聲的環：越遠越小（1/距離）、越悶（低通照距離＋遮擋）、照左右位置等功率定位（每個人在桌子的範圍裡稍微不同）。
        /// dry：直達聲的環；send：送進房間殘響的環（大小不隨距離變：房間裡的殘響到處差不多大，所以遠的桌子殘響的比例高）。
        /// </summary>
        public static void Place(SynthRandom rng, Table table, List<Utterance> talk, StereoBuffer dry, StereoBuffer send, double sendLevel)
        {
            double distance = Math.Max(1.0, table.Distance);
            double gain = 1.0 / distance;
            // 距離越遠、高頻越少（空氣、人和家具的遮擋）：低通 12 kHz /（1 + 距離/8），再加這一桌的遮擋
            double cutoff = Math.Min(table.Occlusion, 12000.0 / (1.0 + distance / 8.0));
            var pans = new double[table.Talkers.Length];
            for (int k = 0; k < pans.Length; k++) pans[k] = Math.Max(-1.0, Math.Min(1.0, table.Pan + rng.Range(-0.08, 0.08)));
            foreach (Utterance u in talk)
            {
                double[] s = u.Samples;
                Biquad lp1 = Biquad.LowPass(cutoff, 0.707);
                var filtered = new double[s.Length];
                for (int i = 0; i < s.Length; i++) filtered[i] = lp1.Process(s[i]);
                (double gl, double gr) = Synth.Pan(pans[u.Talker]);
                int at = Frames(u.Start);
                dry.AddMono(filtered, at, gl * gain, gr * gain, circular: true);
                send.AddMono(filtered, at, sendLevel * 0.7071, sendLevel * 0.7071, circular: true);
            }
        }
    }
}
