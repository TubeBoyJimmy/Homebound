using System;
using System.Collections.Generic;
using System.Linq;

namespace Homebound.Editor.Audio
{
    /// <summary>一個聲部在混音裡的設定：用哪個樂器算每個音、音量、左右、送多少到殘響和延遲、聲部的效果、要不要被大鼓「吸」。</summary>
    public sealed class PartMix
    {
        public string PartId;
        /// <summary>單聲道的樂器（照 Pan 放左右）。</summary>
        public Func<MusicNote, SynthRandom, double[]> Mono;
        /// <summary>立體聲的樂器（墊音）。</summary>
        public Func<MusicNote, SynthRandom, StereoBuffer> Stereo;
        public double Gain = 1.0;
        /// <summary>預設的左右（-1 左、1 右）。</summary>
        public double Pan;
        /// <summary>每個音的左右在 Pan ± PanSpread 之間（固定種子；玻璃、沙鈴）。</summary>
        public double PanSpread;
        /// <summary>音高越高越往右（每個半音，從 E4 算）：像立體聲收音的鋼琴，低音在左、高音在右。</summary>
        public double PanByPitch;
        public double ReverbSend;
        public double DelaySend;
        /// <summary>聲部的效果（濾波、顫音、合唱…）；bool：是不是無縫循環（效果要當成一圈處理）。</summary>
        public Action<StereoBuffer, bool> Effects;
        /// <summary>被大鼓「吸」（側鏈壓縮，LoFi 的呼吸感）。</summary>
        public bool Ducked;
    }

    /// <summary>整首的混音：殘響、延遲、側鏈、總線的效果、最後的音量。</summary>
    public sealed class MixSettings
    {
        public double ReverbRt60 = 1.4;
        public double ReverbDamping = 0.4;
        public double ReverbSize = 1.0;
        public double ReverbPreDelay = 0.015;
        public double ReverbReturn = 1.0;
        public double DelaySeconds = 0.3;
        public double DelayFeedback = 0.35;
        public double DelayLowPass = 3500.0;
        public double DelayReturn = 1.0;
        /// <summary>側鏈：被吸的聲部在每一下大鼓之後降多少（0–1）、多快回來（秒）。</summary>
        public double SidechainDepth;
        public double SidechainRelease = 0.16;
        /// <summary>總線的效果（等化、飽和、低通、磁帶抖動、唱片的沙沙聲…）。</summary>
        public Action<StereoBuffer, bool> Master;
        /// <summary>目標的響度（類似 LUFS：K 加權、門檻；dB）。</summary>
        public double TargetLoudness = -21.0;
        /// <summary>最大值的上限（dBFS）。說明書的上限是 -3 dBFS，這裡留一點給 Vorbis 壓縮之後的小變化。</summary>
        public double CeilingDb = -3.6;
        /// <summary>單次的曲子：最後幾秒淡出。</summary>
        public double FadeOutSeconds = 2.0;
    }

    /// <summary>一首曲子：id、作曲（樂譜）、編曲（混音）、放在哪個播放清單、建議的音量、給人看的說明。</summary>
    public sealed class MusicPiece
    {
        public string Id;
        public string Title;
        public string Playlist;
        public double Volume = 0.5;
        public Func<MusicScore> Compose;
        public Func<MusicScore, (List<PartMix> parts, MixSettings mix)> Arrange;
    }

    /// <summary>算出來的結果：立體聲的取樣、樂譜（演奏過的）、幾個數字。</summary>
    public sealed class MusicRender
    {
        public StereoBuffer Audio;
        public MusicScore Score;
        public double LimiterDb;
        public double Gain;
    }

    /// <summary>
    /// 把樂譜算成立體聲：每個聲部各自一條總線（每個音用它的樂器算、放到左右），做聲部的效果、側鏈，
    /// 再加起來、送一部分到共用的殘響和延遲，最後是總線的效果、去直流、淡入淡出、調到目標響度（最大值超過上限的話用限制器輕輕壓）。
    /// <para>
    /// 無縫循環的曲子：所有東西都畫在一個「環」上——跨過結尾的音、殘響和延遲的尾巴接回開頭（殘響、延遲、濾波器都先跑一圈暖身，
    /// 第二圈才輸出），調變（濾波器的開合、顫音）用整數個週期，所以最後一個取樣的下一個就是第一個取樣。
    /// </para>
    /// </summary>
    public static class MusicRenderer
    {
        public static MusicRender Render(MusicPiece piece) => Render(piece, piece.Compose());

        /// <summary>
        /// 只算前面幾小節（測試用：在記憶體裡現場合成一小段，不需要 WAV 檔、比整首快很多）。比 bars 晚開始的音拿掉、長的音截短，
        /// 不循環、不漸慢，尾巴 1 秒。
        /// </summary>
        public static MusicRender RenderExcerpt(MusicPiece piece, int bars)
        {
            MusicScore score = piece.Compose();
            double end = Math.Min(score.TotalBeats, bars * score.BeatsPerBar);
            foreach (MusicPart part in score.Parts)
            {
                part.Notes.RemoveAll(n => n.Beat >= end);
                foreach (MusicNote n in part.Notes) n.Length = Math.Min(n.Length, end + 2.0 - n.Beat);
            }
            score.Chords.RemoveAll(c => c.Beat >= end);
            foreach (ChordSpan c in score.Chords) c.Length = Math.Min(c.Length, end - c.Beat);
            int kept = 0;
            for (int i = 0; i < score.Sections.Count; i++)
            {
                MusicSection sec = score.Sections[i];
                int sectionEnd = sec.StartBar + sec.Bars;
                if (sec.StartBar >= bars) break;
                if (sectionEnd > bars) sec.Bars = bars - sec.StartBar;
                kept = i + 1;
            }
            score.Sections.RemoveRange(kept, score.Sections.Count - kept);
            score.SeamlessLoop = false;
            score.TailSeconds = 1.0;
            score.RitardFromBeat = double.NaN;
            return Render(piece, score);
        }

        static MusicRender Render(MusicPiece piece, MusicScore score)
        {
            score.Perform();
            (List<PartMix> parts, MixSettings mix) = piece.Arrange(score);
            bool loop = score.SeamlessLoop;
            double seconds = loop ? score.Seconds : score.Seconds + score.TailSeconds;
            int frames = Synth.Frames(seconds);
            var master = new StereoBuffer(frames);
            var reverbSend = new StereoBuffer(frames);
            var delaySend = new StereoBuffer(frames);
            double[] duck = mix.SidechainDepth > 0.0 ? SidechainCurve(score, frames, mix, loop) : null;

            foreach (PartMix pm in parts)
            {
                MusicPart part = score.Part(pm.PartId);
                var bus = new StereoBuffer(frames);
                var panRng = SynthRandom.For(piece.Id, 0, "pan_" + part.Id);
                int index = 0;
                foreach (MusicNote note in part.Notes.OrderBy(n => n.Start).ThenBy(n => n.Midi))
                {
                    var rng = SynthRandom.For(piece.Id, index++, part.Id);
                    int at = Synth.Frames(note.Start);
                    double pan = !double.IsNaN(note.Pan) ? note.Pan : pm.Pan + (pm.PanSpread > 0 ? panRng.Bipolar() * pm.PanSpread : 0.0);
                    if (!part.Percussion && pm.PanByPitch != 0.0) pan += (note.Midi - 64) * pm.PanByPitch;
                    pan = Math.Max(-1.0, Math.Min(1.0, pan));
                    if (pm.Stereo != null)
                    {
                        // 立體聲的樂器本身就有左右：這裡只做平衡（往右放時左邊小一點）
                        StereoBuffer s = pm.Stereo(note, rng);
                        double gl = pan > 0 ? 1.0 - pan : 1.0, gr = pan < 0 ? 1.0 + pan : 1.0;
                        bus.AddMono(s.L, at, gl, 0.0, loop);
                        bus.AddMono(s.R, at, 0.0, gr, loop);
                    }
                    else
                    {
                        double[] s = pm.Mono(note, rng);
                        (double gl, double gr) = Synth.Pan(pan);
                        bus.AddMono(s, at, gl, gr, loop);
                    }
                }
                pm.Effects?.Invoke(bus, loop);
                if (pm.Ducked && duck != null)
                    for (int i = 0; i < frames; i++)
                    {
                        bus.L[i] *= duck[i];
                        bus.R[i] *= duck[i];
                    }
                master.Mix(bus, pm.Gain);
                if (pm.ReverbSend > 0) reverbSend.Mix(bus, pm.Gain * pm.ReverbSend);
                if (pm.DelaySend > 0) delaySend.Mix(bus, pm.Gain * pm.DelaySend);
            }

            if (parts.Any(p => p.DelaySend > 0))
            {
                StereoBuffer echoes = Dsp.PingPong(delaySend, mix.DelaySeconds, mix.DelayFeedback, mix.DelayLowPass, loop);
                master.Mix(echoes, mix.DelayReturn);
                reverbSend.Mix(echoes, 0.5);
            }
            if (parts.Any(p => p.ReverbSend > 0))
            {
                var reverb = new RoomReverb(mix.ReverbRt60, mix.ReverbDamping, mix.ReverbSize, mix.ReverbPreDelay);
                master.Mix(reverb.Run(reverbSend, loop), mix.ReverbReturn);
            }
            mix.Master?.Invoke(master, loop);

            // 去直流、淡入淡出
            if (loop)
            {
                RemoveMean(master.L);
                RemoveMean(master.R);
            }
            else
            {
                Synth.HighPassDc(master.L, 1);
                Synth.HighPassDc(master.R, 1);
                Synth.FadeIn(master.L, 1, Synth.Frames(0.01));
                Synth.FadeIn(master.R, 1, Synth.Frames(0.01));
                Synth.FadeOut(master.L, 1, Synth.Frames(mix.FadeOutSeconds));
                Synth.FadeOut(master.R, 1, Synth.Frames(mix.FadeOutSeconds));
            }

            // 響度：調到目標；超過上限的話（只有單次的曲子）用限制器壓，再補一次響度（最多三次）
            double ceiling = Synth.DbToGain(mix.CeilingDb);
            double limited = 0.0, totalGain = 1.0;
            for (int pass = 0; pass < 3; pass++)
            {
                double loud = MusicMetrics.Loudness(master);
                double gain = Synth.DbToGain(mix.TargetLoudness - loud);
                master.Scale(gain);
                totalGain *= gain;
                double peak = master.Peak();
                if (peak <= ceiling) break;
                if (loop)
                {
                    // 無縫循環不用限制器（會壞掉接縫）：直接降到上限以下（響度會比目標小一點，報告裡看得到）
                    master.Scale(ceiling / peak * 0.999);
                    totalGain *= ceiling / peak * 0.999;
                    break;
                }
                limited = Math.Max(limited, Dsp.Limit(master, ceiling));
            }
            if (!loop && master.Peak() > ceiling)
            {
                double g = ceiling / master.Peak() * 0.999;
                master.Scale(g);
                totalGain *= g;
            }
            return new MusicRender { Audio = master, Score = score, LimiterDb = limited, Gain = totalGain };
        }

        static void RemoveMean(double[] x)
        {
            double m = x.Average();
            for (int i = 0; i < x.Length; i++) x[i] -= m;
        }

        /// <summary>
        /// 側鏈的增益曲線：每一下大鼓（聲部 id 是 drums、音是 Kick）之後，增益在 5 毫秒內降到 1 - depth，再照 release 指數回來。
        /// 用大鼓的力度調深淺。
        /// </summary>
        static double[] SidechainCurve(MusicScore score, int frames, MixSettings mix, bool loop)
        {
            var g = new double[frames];
            for (int i = 0; i < frames; i++) g[i] = 1.0;
            foreach (MusicPart part in score.Parts.Where(p => p.Kind == PartKind.Drums))
                foreach (MusicNote n in part.Notes.Where(x => x.Midi == Drum.Kick))
                {
                    int at = Synth.Frames(n.Start);
                    double depth = mix.SidechainDepth * Math.Min(1.0, n.Gain / 0.8);
                    int len = Synth.Frames(mix.SidechainRelease * 6.0);
                    for (int k = 0; k < len; k++)
                    {
                        int i = at + k;
                        if (loop) i = ((i % frames) + frames) % frames;
                        else if (i < 0 || i >= frames) continue;
                        double t = (double)k / Synth.SampleRate;
                        double shape = t < 0.005 ? t / 0.005 : Math.Exp(-(t - 0.005) / mix.SidechainRelease);
                        g[i] = Math.Min(g[i], 1.0 - depth * shape);
                    }
                }
            return g;
        }
    }

    /// <summary>
    /// 音樂的數字：響度（ITU-R BS.1770 的做法：K 加權、400 毫秒的區塊、絕對 -70 和相對 -10 的門檻）、平均音量、最大值、
    /// 左右的相關係數、頻譜重心、高頻的比例、循環的接縫。
    /// </summary>
    public static class MusicMetrics
    {
        /// <summary>響度（dB，和 LUFS 同一個算法；這裡沒有 -0.691 的校正，只用來比較曲子之間）。</summary>
        public static double Loudness(StereoBuffer b)
        {
            int n = b.Length;
            var kl = (double[])b.L.Clone();
            var kr = (double[])b.R.Clone();
            KWeight(kl);
            KWeight(kr);
            int block = Synth.Frames(0.4), hop = Synth.Frames(0.1);
            var powers = new List<double>();
            for (int s = 0; s + block <= n; s += hop)
            {
                double sum = 0.0;
                for (int i = s; i < s + block; i++) sum += kl[i] * kl[i] + kr[i] * kr[i];
                powers.Add(sum / block);
            }
            if (powers.Count == 0) return -120.0;
            var gated = powers.Where(p => 10 * Math.Log10(p + 1e-30) > -70.0).ToList();
            if (gated.Count == 0) return -120.0;
            double mean = gated.Average();
            double relative = 10 * Math.Log10(mean + 1e-30) - 10.0;
            var final = gated.Where(p => 10 * Math.Log10(p + 1e-30) > relative).ToList();
            return 10 * Math.Log10(final.Average() + 1e-30);
        }

        /// <summary>K 加權：1.7 kHz 以上的高架 +4 dB（頭的形狀）、38 Hz 的高通（RLB）。</summary>
        static void KWeight(double[] x)
        {
            Eq shelf = Eq.HighShelf(1681.97, 3.99984, 1.0);
            Biquad hp = Biquad.HighPass(38.13547, 0.5003270);
            for (int i = 0; i < x.Length; i++) x[i] = hp.Process(shelf.Process(x[i]));
        }

        /// <summary>左右的相關係數（1 = 單聲道、0 = 左右無關、負的 = 相位相反會互相抵消）。</summary>
        public static double Correlation(StereoBuffer b)
        {
            double lr = 0, ll = 0, rr = 0;
            for (int i = 0; i < b.Length; i++)
            {
                lr += b.L[i] * b.R[i];
                ll += b.L[i] * b.L[i];
                rr += b.R[i] * b.R[i];
            }
            return lr / Math.Sqrt(ll * rr + 1e-30);
        }

        /// <summary>頻譜重心（Hz）和 4 kHz、8 kHz 以上能量的比例（%）。</summary>
        public static (double centroid, double above4k, double above8k) Spectrum(StereoBuffer b)
        {
            const int size = 4096;
            var power = new double[size / 2];
            var re = new double[size];
            var im = new double[size];
            int n = b.Length;
            for (int start = 0; start + size <= n; start += size)
            {
                for (int i = 0; i < size; i++)
                {
                    double w = 0.5 - 0.5 * Math.Cos(Synth.TwoPi * i / (size - 1));
                    re[i] = 0.5 * (b.L[start + i] + b.R[start + i]) * w;
                    im[i] = 0.0;
                }
                SoundMetrics.Fft(re, im);
                for (int k = 0; k < size / 2; k++) power[k] += re[k] * re[k] + im[k] * im[k];
            }
            double num = 0, den = 0, a4 = 0, a8 = 0;
            for (int k = 1; k < size / 2; k++)
            {
                double f = (double)k * Synth.SampleRate / size;
                num += f * power[k];
                den += power[k];
                if (f >= 4000) a4 += power[k];
                if (f >= 8000) a8 += power[k];
            }
            return (num / (den + 1e-30), 100 * a4 / (den + 1e-30), 100 * a8 / (den + 1e-30));
        }

        /// <summary>平均音量（RMS，dBFS，整個檔）。</summary>
        public static double RmsDb(StereoBuffer b) => Synth.GainToDb(b.Rms());
    }
}
