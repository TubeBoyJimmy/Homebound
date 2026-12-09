using System;
using System.Collections.Generic;
using System.Linq;

namespace Homebound.Editor.Audio
{
    public static partial class MusicPieces
    {
        // =====================================================================================
        // bgm_cafe_lofi_1：咖啡廳的 LoFi
        // =====================================================================================

        /// <summary>
        /// 咖啡廳・LoFi。D 大調、80 BPM、八分音符的搖擺 58%、4/4。曲式（26 小節，約 82 秒）：前奏 2 ＋ A 8 ＋ B 8 ＋ A' 8。
        /// <list type="bullet">
        /// <item>A：| Gmaj9 | F#m7 B7b13 | Em9 | A13 | Gmaj9 | F#m7 B7b13 | Em9 | A7sus4 A13 |
        /// （IV → iii–VI7（往 ii 去的次屬和弦）→ ii → V；V 之後又回到 IV，不落在 I：一直「懸著」，LoFi 的那種慵懶）</item>
        /// <item>B：| Bm9 | Bm9/A | Gmaj9 | Gm6 | F#m7 | B7b9 | Em9 | A13 |（vi → 低音往下走到 b7 → IV → iv 小調（借來的，有點懷舊的苦）→ iii–VI7 → ii–V）</item>
        /// <item>A'：同 A，最後兩小節 | Em9 A13 | Dmaj9 | 終於落在 I。</item>
        /// </list>
        /// 鍵盤：電鋼琴的四音和弦（不帶根音、聲部進行最短），由低往高「撥」開（每個音晚 20 毫秒），偶爾在第 3 拍的反拍輕輕再按一次；
        /// 一段兩小節的小動機（三個音往上、一個長音），問、答、再問、答，B 段只在後半回應一次。
        /// 低音：圓的電貝斯，根音為主、跟著大鼓的節奏，換和弦前偶爾用 5 度或八度。
        /// 鼓：大鼓在 1 和 3 拍的反拍、小鼓在 2、4 拍但晚 22 毫秒（懶）、閉合鈸八分音符有搖擺、每兩小節一個開放鈸；B 段大鼓多一下、鈸多一點十六分音符。
        /// 整體：低通 4.2 kHz（悶、暖）、飽和、磁帶的音高漂移（±6 音分、0.45 Hz）、唱片的沙沙聲（很小聲）、大鼓讓鍵盤和低音「吸」一下（側鏈）。
        /// </summary>
        static MusicPiece CafeLofi1()
        {
            return new MusicPiece
            {
                Id = "bgm_cafe_lofi_1",
                Title = "咖啡廳・LoFi",
                Playlist = "cafe",
                Volume = 0.5,
                Compose = () =>
                {
                    var s = new MusicScore
                    {
                        Id = "bgm_cafe_lofi_1",
                        Title = "咖啡廳・LoFi",
                        Key = MusicKey.MajorKey("D"),
                        Bpm = 80,
                        Swing = 0.58,
                        TailSeconds = 4.0,
                        Form = "前奏 2 ＋ A 8 ＋ B 8 ＋ A' 8（26 小節）",
                        Progression = "A：Gmaj9 | F#m7 B7b13 | Em9 | A13 | Gmaj9 | F#m7 B7b13 | Em9 | A7sus4 A13；" +
                                      "B：Bm9 | Bm9/A | Gmaj9 | Gm6 | F#m7 | B7b9 | Em9 | A13；A' 收在 Em9 A13 | Dmaj9",
                        Arrangement = "電鋼琴（撥開的和弦＋兩小節的小動機）、圓的電貝斯、懶懶的鼓（小鼓晚 22 毫秒、鈸有搖擺）、B 段很輕的墊音；低通、飽和、磁帶漂移、唱片沙沙聲、側鏈",
                    };
                    s.Section("前奏", "Gmaj9 | F#m7 B7b13");
                    s.Section("A", "Gmaj9 | F#m7 B7b13 | Em9 | A13 | Gmaj9 | F#m7 B7b13 | Em9 | A7sus4 A13");
                    s.Section("B", "Bm9 | Bm9/A | Gmaj9 | Gm6 | F#m7 | B7b9 | Em9 | A13");
                    s.Section("A'", "Gmaj9 | F#m7 B7b13 | Em9 | A13 | Gmaj9 | F#m7 B7b13 | Em9 A13 | Dmaj9");
                    s.RitardFromBeat = s.BarBeat(25);
                    s.RitardTo = 0.9;

                    MusicPart keys = s.AddPart("keys", "電鋼琴（和弦）", PartKind.Comp, "F#3", "C#5");
                    MusicPart lead = s.AddPart("lead", "電鋼琴（動機）", PartKind.Melody, "E4", "A5");
                    MusicPart bass = s.AddPart("bass", "電貝斯", PartKind.Bass, "C1", "D3");
                    MusicPart pad = s.AddPart("pad", "墊音", PartKind.Pad, "D3", "A4");
                    MusicPart kick = s.AddPart("kick", "大鼓", PartKind.Drums, "C1", "C8");
                    MusicPart snare = s.AddPart("snare", "小鼓", PartKind.Drums, "C1", "C8");
                    MusicPart hats = s.AddPart("hats", "鈸", PartKind.Drums, "C1", "C8");
                    keys.TimingJitter = 0.012;
                    lead.TimingJitter = 0.014;
                    bass.TimingJitter = 0.008;
                    kick.TimingJitter = 0.004;
                    snare.TimingJitter = 0.006;
                    snare.Lag = 0.022;   // 小鼓在拍子後面：懶
                    hats.TimingJitter = 0.007;
                    hats.Lag = 0.008;
                    keys.Lag = 0.010;

                    // ---- 小動機（電鋼琴的右手）----
                    Compose.Melody(s, lead, 2, 0.56,
                        "r:2.5 A4:.5 B4:.5 D5:.5 | C#5:1.5 A4:.5 r:2 | r:2.5 G4:.5 A4:.5 B4:.5 | C#5:2 B4:1 r:1 | " +
                        "r:2.5 A4:.5 B4:.5 F#5:.5 | E5:1.5 C#5:.5 B4:1 D#5:1 | E5:2 r:2 | r:4 |");
                    Compose.Melody(s, lead, 14, 0.5, "r:1 C#5:1 E5:1 A5:1 | A5:1.5 F#5:.5 D#5:1 C5:1 | B4:2 G4:1 F#4:1 | E4:2 r:2 |");
                    Compose.Melody(s, lead, 18, 0.56,
                        "r:2.5 A4:.5 B4:.5 D5:.5 | C#5:1.5 A4:.5 B4:1 r:1 | r:2.5 G4:.5 A4:.5 B4:.5 | C#5:2 B4:1 r:1 | " +
                        "r:2.5 A4:.5 B4:.5 F#5:.5 | E5:1.5 C#5:.5 B4:1 D#5:1 | E5:2 C#5:2 |");
                    lead.Add(s.BarBeat(25), 5.0, MusicPitch.Parse("D5"), 0.5);

                    // ---- 和弦：每個和弦一開始撥開（低到高、每個音晚 0.027 拍 ≈ 20 毫秒）；四拍的和弦偶爾在第 3 拍的反拍輕輕再按 ----
                    int[] prev = null;
                    for (int bar = 0; bar < s.Bars; bar++)
                    {
                        double b0 = s.BarBeat(bar);
                        foreach (ChordSpan span in s.Chords.Where(c => c.Beat >= b0 - 1e-9 && c.Beat < b0 + 4 - 1e-9))
                        {
                            int ceiling = 76;
                            foreach (MusicNote m in lead.Notes)
                                if (m.Beat < span.End && m.End > span.Beat) ceiling = Math.Min(ceiling, m.Midi - 1);
                            int[] v = Compose.Rootless(span.Chord, prev, 54, 62, ceiling);
                            prev = v;
                            bool last = bar == s.Bars - 1;
                            double len = last ? 5.0 : span.Length - 0.15;
                            for (int k = 0; k < v.Length; k++)
                                keys.Add(span.Beat + k * 0.027, len - k * 0.027, v[k], 0.46 - 0.02 * k);
                            if (span.Length >= 4 && !last && bar % 2 == 1)
                                foreach (int m in v.Skip(1))
                                {
                                    // 再按一次之前先放開（同一個音不重疊）
                                    foreach (MusicNote held in keys.Notes.Where(x => x.Midi == m && x.End > span.Beat + 2.5)) held.Length = span.Beat + 2.45 - held.Beat;
                                    keys.Add(span.Beat + 2.5, 1.35, m, 0.30);
                                }
                        }
                    }

                    // ---- 低音：跟著大鼓（第 1 拍、第 3 拍的反拍）；兩個和弦的小節各一個根音 ----
                    for (int bar = 2; bar < s.Bars; bar++)
                    {
                        double b0 = s.BarBeat(bar);
                        var spans = s.Chords.Where(c => c.Beat >= b0 - 1e-9 && c.Beat < b0 + 4 - 1e-9).ToList();
                        Chord first = spans[0].Chord;
                        int root = Compose.Nearest(first.Bass, MusicPitch.Parse("D2"), MusicPitch.Parse("E1"), MusicPitch.Parse("C#2") + 5);
                        if (bar == s.Bars - 1)
                        {
                            bass.Add(b0, 5.0, Compose.Nearest(first.Bass, root, 33, 45), 0.7);
                            continue;
                        }
                        if (spans.Count == 1)
                        {
                            bass.Add(b0, 1.4, root, 0.72);
                            // 八度或 5 度的小裝飾（在第 2 拍的反拍），每兩小節一次
                            if (bar % 2 == 0) bass.Add(b0 + 1.5, 0.4, root + 12 <= bass.High ? root + 12 : root + 7, 0.45);
                            bass.Add(b0 + 2.5, 1.3, root, 0.62);
                        }
                        else
                        {
                            bass.Add(b0, 1.8, root, 0.72);
                            Chord second = spans[1].Chord;
                            int r2 = Compose.Nearest(second.Bass, root, 28, 45);
                            bass.Add(b0 + 2.0, 1.8, r2, 0.66);
                        }
                    }

                    // ---- 墊音：只在 B 段，很輕 ----
                    int[] pv = null;
                    foreach (ChordSpan span in s.Chords.Where(c => c.Section == "B"))
                    {
                        int[] v = Compose.Rootless(span.Chord, pv, 50, 57, 69);
                        pv = v;
                        foreach (int m in v) pad.Add(span.Beat, span.Length, m, 0.5);
                    }

                    // ---- 鼓 ----
                    for (int bar = 0; bar < s.Bars; bar++)
                    {
                        double b0 = s.BarBeat(bar);
                        string sec = s.SectionAt(b0).Label;
                        bool last = bar == s.Bars - 1;
                        if (sec == "前奏")
                        {
                            if (bar == 1)
                                foreach ((double at, double v) in new[] { (2.0, 0.18), (2.5, 0.22), (3.0, 0.26), (3.5, 0.30) })
                                    Hit(hats, b0 + at, 0.2, Drum.HatClosed, v, 0.38);
                            continue;
                        }
                        if (last)
                        {
                            Hit(kick, b0, 0.5, Drum.Kick, 0.7, 0.0);
                            Hit(hats, b0, 1.0, Drum.HatOpen, 0.24, 0.38);
                            continue;
                        }
                        bool b = sec == "B";
                        Hit(kick, b0, 0.5, Drum.Kick, 0.78, 0.0);
                        if (b && bar % 2 == 0) Hit(kick, b0 + 1.5, 0.5, Drum.Kick, 0.5, 0.0);
                        Hit(kick, b0 + 2.5, 0.5, Drum.Kick, 0.66, 0.0);
                        if (bar % 4 == 3) Hit(kick, b0 + 2.75, 0.3, Drum.Kick, 0.4, 0.0);
                        Hit(snare, b0 + 1, 0.5, Drum.Snare, 0.62, -0.05);
                        Hit(snare, b0 + 3, 0.5, Drum.Snare, 0.66, -0.05);
                        if (bar % 4 == 1) Hit(snare, b0 + 3.75, 0.2, Drum.Rim, 0.20, 0.1);
                        for (int e = 0; e < 8; e++)
                        {
                            double at = e * 0.5;
                            bool open = e == 7 && bar % 2 == 1;
                            if (open) Hit(hats, b0 + at, 0.5, Drum.HatOpen, 0.26, 0.38);
                            else Hit(hats, b0 + at, 0.2, Drum.HatClosed, e % 2 == 0 ? 0.40 : 0.26, 0.38);
                        }
                        if (b) foreach (double at in new[] { 1.75, 3.25 }) Hit(hats, b0 + at, 0.1, Drum.HatClosed, 0.14, 0.3);
                    }
                    return s;
                },
                Arrange = s =>
                {
                    Action<StereoBuffer, bool> epFx = (b, loop) =>
                    {
                        Dsp.Filter(b, () => { Biquad lp = Biquad.LowPass(5000.0, 0.7); return x => lp.Process(x); });
                        AutoPan(b, 3.1, 0.22);
                        Dsp.Chorus(b, 14.0, 2.5, 0.33, 0.45);
                    };
                    var parts = new List<PartMix>
                    {
                        new PartMix { PartId = "keys", Mono = (n, r) => Instruments.ElectricPiano(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain * 0.85, r),
                            Gain = 0.62, Pan = -0.08, PanByPitch = 0.045, ReverbSend = 0.26, Ducked = true, Effects = epFx },
                        new PartMix { PartId = "lead", Mono = (n, r) => Instruments.ElectricPiano(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain * 0.9, r),
                            Gain = 0.55, Pan = 0.18, ReverbSend = 0.30, DelaySend = 0.18, Ducked = true, Effects = epFx },
                        new PartMix { PartId = "bass", Mono = (n, r) => Instruments.RoundBass(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 650.0),
                            Gain = 0.78, Pan = 0.0, ReverbSend = 0.02, Ducked = true },
                        new PartMix { PartId = "pad", Stereo = (n, r) => Instruments.Pad(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 4, 9.0, 1.2, 2.0, 3.0),
                            Gain = 0.20, ReverbSend = 0.3, Ducked = true },
                        new PartMix { PartId = "kick", Mono = (n, r) => DrumVoice(n, r, Instruments.KickKind.Lofi), Gain = 0.72, ReverbSend = 0.03 },
                        new PartMix { PartId = "snare", Mono = (n, r) => DrumVoice(n, r, Instruments.KickKind.Lofi), Gain = 0.42, ReverbSend = 0.14 },
                        new PartMix { PartId = "hats", Mono = (n, r) => DrumVoice(n, r, Instruments.KickKind.Lofi), Gain = 0.30, ReverbSend = 0.06 },
                    };
                    var mix = new MixSettings
                    {
                        ReverbRt60 = 1.5, ReverbDamping = 0.55, ReverbSize = 1.0, ReverbPreDelay = 0.02,
                        DelaySeconds = 60.0 / s.Bpm * 0.75, DelayFeedback = 0.3, DelayLowPass = 2500.0, DelayReturn = 0.8,
                        SidechainDepth = 0.28, SidechainRelease = 0.18,
                        TargetLoudness = -21.0,
                        FadeOutSeconds = 3.0,
                        Master = (b, loop) =>
                        {
                            Dsp.Filter(b, () => { Biquad hp = Biquad.HighPass(38.0, 0.7); return x => hp.Process(x); });
                            Dsp.Saturate(b.L, 1.7, 0.5);
                            Dsp.Saturate(b.R, 1.7, 0.5);
                            Dsp.TapeWow(b, SynthRandom.For(s.Id, 0, "wow"), 6.0, 0.45, 2.5);
                            // 整體的低通（悶、暖）：柔的二階 6 kHz＋5 kHz 以上再輕輕壓 3 dB，低頻多一點
                            Dsp.Filter(b, () => { Biquad lp = Biquad.LowPass(6000.0, 0.5); return x => lp.Process(x); });
                            Dsp.Filter(b, () => { Eq e = Eq.HighShelf(5000.0, -3.0); return x => e.Process(x); });
                            Dsp.Filter(b, () => { Eq e = Eq.LowShelf(150.0, 1.5); return x => e.Process(x); });
                            // 唱片的沙沙聲放在低通之後（不然會被濾掉），很小聲
                            Dsp.VinylNoise(b, SynthRandom.For(s.Id, 0, "vinyl"), 6.0, 8.0, 42.0);
                        },
                    };
                    return (parts, mix);
                },
            };
        }
    }
}
