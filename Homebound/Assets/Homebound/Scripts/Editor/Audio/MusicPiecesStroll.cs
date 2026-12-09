using System;
using System.Collections.Generic;
using System.Linq;

namespace Homebound.Editor.Audio
{
    public static partial class MusicPieces
    {
        // =====================================================================================
        // bgm_stroll_1：下班回家的路上（溫暖的電鋼琴＋墊音）
        // =====================================================================================

        /// <summary>
        /// 散步 1・夜路（溫暖的電鋼琴＋墊音）。Eb 大調、70 BPM、直的、4/4。曲式（26 小節，約 92 秒）：A 8 ＋ A' 8 ＋ B 8 ＋ 結尾 2。沒有鼓。
        /// <list type="bullet">
        /// <item>A：| Ebmaj9 | Cm9 | Abmaj9 | Bb7sus4 | Gm7 | Cm9 | Fm9 | Bb7sus4 |（I–vi–IV–V 掛四，再 iii–vi–ii–V 掛四：掛四不解決，比較「鬆」）</item>
        /// <item>A'：| Ebmaj9 | Cm9 | Abmaj9 | Abm6 | Gm7 | Cm9 | Fm9 | Bb13sus |（第 4 小節換成 iv 小調的 6 和弦：夜裡一點點的寂寞）</item>
        /// <item>B：| Abmaj9 | Bb/Ab | Gm7 | Cm9 | Fm9 | Gm7 | Abmaj9 | Bb7sus4 |（從 IV 開始：IV → IV 上面的 V 三和弦（利地安的亮）→ iii → vi → ii → iii → IV → V 掛四）</item>
        /// <item>結尾：| Ebmaj9 | Ebmaj9 |，最後兩小節漸慢。</item>
        /// </list>
        /// 電鋼琴：每小節一開始慢慢撥開的四音和弦（每個音晚 50 毫秒），第 3 拍（偶爾第 3、4 拍）一兩個高一點的音——藏在和弦上面的一條慢慢走的線，
        /// 不是搶耳的旋律。墊音：同樣的和弦高八度、很輕、很慢地起來。低音：每小節一個根音（全音符），圓的、很輕。
        /// 為什麼這樣編：慢、音少、和聲溫暖（大九、小九、掛四），像下班之後走在夜裡的街上。
        /// </summary>
        static MusicPiece Stroll1()
        {
            return new MusicPiece
            {
                Id = "bgm_stroll_1",
                Title = "散步・夜路",
                Playlist = "stroll",
                Volume = 0.5,
                Compose = () =>
                {
                    var s = new MusicScore
                    {
                        Id = "bgm_stroll_1",
                        Title = "散步・夜路",
                        Key = MusicKey.MajorKey("Eb"),
                        Bpm = 70,
                        TailSeconds = 5.0,
                        Form = "A 8 ＋ A' 8 ＋ B 8 ＋ 結尾 2（26 小節）",
                        Progression = "A：Ebmaj9 | Cm9 | Abmaj9 | Bb7sus4 | Gm7 | Cm9 | Fm9 | Bb7sus4；A'：第 4 小節 Abm6、最後 Bb13sus；" +
                                      "B：Abmaj9 | Bb/Ab | Gm7 | Cm9 | Fm9 | Gm7 | Abmaj9 | Bb7sus4；結尾：Ebmaj9",
                        Arrangement = "電鋼琴（慢慢撥開的和弦＋藏在上面的一條線）、很輕的墊音、圓的低音（全音符）；沒有鼓",
                    };
                    s.Section("A", "Ebmaj9 | Cm9 | Abmaj9 | Bb7sus4 | Gm7 | Cm9 | Fm9 | Bb7sus4");
                    s.Section("A'", "Ebmaj9 | Cm9 | Abmaj9 | Abm6 | Gm7 | Cm9 | Fm9 | Bb13sus");
                    s.Section("B", "Abmaj9 | Bb/Ab | Gm7 | Cm9 | Fm9 | Gm7 | Abmaj9 | Bb7sus4");
                    s.Section("結尾", "Ebmaj9 | Ebmaj9");
                    s.RitardFromBeat = s.BarBeat(24);
                    s.RitardTo = 0.85;

                    MusicPart line = s.AddPart("line", "電鋼琴（上面的線）", PartKind.Melody, "F4", "Ab5");
                    MusicPart keys = s.AddPart("keys", "電鋼琴（和弦）", PartKind.Comp, "Eb3", "Eb5");
                    MusicPart pad = s.AddPart("pad", "墊音", PartKind.Pad, "Bb3", "Bb5");
                    MusicPart bass = s.AddPart("bass", "低音", PartKind.Bass, "Ab1", "Eb3");
                    line.TimingJitter = 0.015;
                    keys.TimingJitter = 0.010;
                    bass.TimingJitter = 0.006;

                    Compose.Melody(s, line, 0, 0.40,
                        "r:2 D5:2 | r:2 Eb5:1 D5:1 | r:2 C5:2 | r:2 Eb5:2 | r:2 D5:1 Bb4:1 | r:2 G4:2 | r:2 Ab4:1 C5:1 | r:2 C5:2 | " +
                        "r:2 G5:2 | r:2 F5:1 Eb5:1 | r:2 Eb5:2 | r:2 Cb5:1 Bb4:1 | r:2 D5:2 | r:2 Eb5:1 G5:1 | r:2 F5:2 | r:2 Eb5:2 | " +
                        "r:2 C5:2 | r:2 D5:2 | r:2 Bb4:1 D5:1 | r:2 Eb5:2 | r:2 Ab4:2 | r:2 F4:1 G4:1 | r:2 Eb5:2 | r:2 F5:2 | " +
                        "r:2 G5:2 |");
                    line.Add(s.BarBeat(25), 2.0, MusicPitch.Parse("F5"), 0.36);
                    line.Add(s.BarBeat(25) + 2.0, 5.0, MusicPitch.Parse("Eb5"), 0.34);

                    int[] prev = null, pv = null;
                    var heldPad = new Dictionary<int, MusicNote>();
                    foreach (ChordSpan span in s.Chords)
                    {
                        bool last = span.Beat >= s.BarBeat(24) - 1e-9;
                        int ceiling = 70;
                        foreach (MusicNote m in line.Notes)
                            if (m.Beat < span.End && m.End > span.Beat) ceiling = Math.Min(ceiling, m.Midi - 1);
                        int[] v = Compose.Rootless(span.Chord, prev, 51, 58, ceiling);
                        prev = v;
                        double len = last ? span.Length + 5.0 : span.Length - 0.1;
                        for (int k = 0; k < v.Length; k++) keys.Add(span.Beat + k * 0.06, len - k * 0.06, v[k], 0.42 - 0.03 * k);
                        // 墊音：高八度、和上一個和弦共同的音連著
                        int[] pvNext = Compose.Rootless(span.Chord, pv, 58, 65, 82);
                        pv = pvNext;
                        var next = new Dictionary<int, MusicNote>();
                        foreach (int m in pvNext)
                        {
                            if (heldPad.TryGetValue(m, out MusicNote h) && Math.Abs(h.End - span.Beat) < 1e-6) { h.Length += span.Length; next[m] = h; }
                            else next[m] = pad.Add(span.Beat, last ? span.Length + 3.0 : span.Length, m, 0.42);
                        }
                        heldPad = next;
                        // 低音：全音符的根音（斜線和弦是低音）
                        int root = Compose.Nearest(span.Chord.Bass, MusicPitch.Parse("Eb2"), MusicPitch.Parse("Ab1"), MusicPitch.Parse("G2"));
                        if (!(last && span.Beat > s.BarBeat(24) + 1e-9)) bass.Add(span.Beat, last ? 9.0 : span.Length - 0.1, root, 0.5);
                    }
                    // 結尾的第二小節是同一個和弦：不要重按（和弦、墊音在上面已經延長了）
                    keys.Notes.RemoveAll(n => n.Beat >= s.BarBeat(25) - 1e-9 && n.Beat < s.BarBeat(25) + 1);
                    return s;
                },
                Arrange = s =>
                {
                    var parts = new List<PartMix>
                    {
                        new PartMix { PartId = "keys", Mono = (n, r) => Instruments.ElectricPiano(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.62, Pan = -0.05, PanByPitch = 0.04, ReverbSend = 0.32, Effects = (b, loop) => { AutoPan(b, 3.4, 0.2); Dsp.Chorus(b, 15.0, 2.0, 0.3, 0.35); } },
                        new PartMix { PartId = "line", Mono = (n, r) => Instruments.ElectricPiano(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.55, Pan = 0.15, ReverbSend = 0.38, DelaySend = 0.12, Effects = (b, loop) => AutoPan(b, 3.4, 0.2) },
                        new PartMix
                        {
                            PartId = "pad", Stereo = (n, r) => Instruments.Pad(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 4, 7.0, 1.8, 3.0, 3.0),
                            Gain = 0.22, ReverbSend = 0.4,
                            Effects = (b, loop) => Dsp.SweepLowPass(b, 1800.0, 0.5, 1.5, 0.0, 0.6, false),
                        },
                        new PartMix { PartId = "bass", Mono = (n, r) => Instruments.RoundBass(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 400.0, 0.06),
                            Gain = 0.36, ReverbSend = 0.05 },
                    };
                    var mix = new MixSettings
                    {
                        ReverbRt60 = 2.2, ReverbDamping = 0.5, ReverbSize = 1.2, ReverbPreDelay = 0.022,
                        DelaySeconds = 60.0 / s.Bpm * 0.75, DelayFeedback = 0.3, DelayLowPass = 2500.0, DelayReturn = 0.6,
                        TargetLoudness = -21.0,
                        FadeOutSeconds = 3.5,
                        Master = (b, loop) =>
                        {
                            Dsp.Filter(b, () => { Biquad hp = Biquad.HighPass(40.0, 0.7); return x => hp.Process(x); });
                            Dsp.Filter(b, () => { Biquad lp = Biquad.LowPass(10000.0, 0.6); return x => lp.Process(x); });
                            Dsp.Saturate(b.L, 1.1, 0.25);
                            Dsp.Saturate(b.R, 1.1, 0.25);
                        },
                    };
                    return (parts, mix);
                },
            };
        }

        // =====================================================================================
        // bgm_stroll_2：安靜的環境音樂
        // =====================================================================================

        /// <summary>
        /// 散步 2・晚風（安靜的環境音樂）。A 大調、66 BPM、直的、4/4。曲式（24 小節，約 91 秒）：A 8 ＋ B 8 ＋ A' 8，每個和弦兩小節。沒有鼓。
        /// <list type="bullet">
        /// <item>A：Amaj9 | F#m11 | Dmaj9#11 | E7sus4（I–vi–IV（利地安的 #11）–V 掛四）</item>
        /// <item>B：Bm11 | C#m7 | Dmaj9 | E7sus4（ii–iii–IV–V 掛四：慢慢往上走）</item>
        /// <item>A'：Amaj9 | F#m11 | Dmaj9#11 | Aadd9（最後落在 I，九度留著不解決）</item>
        /// </list>
        /// 柔的鋼琴：每個和弦兩三個音、隔得很開（像遠處的燈一盞一盞），都是和弦音或延伸音；B 段多一條很輕的氣音長音（一個和弦一個音）。
        /// 墊音很軟（低通、慢慢開合）、低音是每個和弦一個很輕的根音。和水族館那首的差別：比較低、比較暖、沒有玻璃和左右延遲，殘響短一點。
        /// </summary>
        static MusicPiece Stroll2()
        {
            return new MusicPiece
            {
                Id = "bgm_stroll_2",
                Title = "散步・晚風",
                Playlist = "stroll",
                Volume = 0.5,
                Compose = () =>
                {
                    var s = new MusicScore
                    {
                        Id = "bgm_stroll_2",
                        Title = "散步・晚風",
                        Key = MusicKey.MajorKey("A"),
                        Bpm = 66,
                        TailSeconds = 5.0,
                        Form = "A 8 ＋ B 8 ＋ A' 8（24 小節，每個和弦兩小節）",
                        Progression = "A：Amaj9 | F#m11 | Dmaj9#11 | E7sus4；B：Bm11 | C#m7 | Dmaj9 | E7sus4；A'：Amaj9 | F#m11 | Dmaj9#11 | Aadd9",
                        Arrangement = "很軟的墊音、柔的鋼琴（每個和弦兩三個音）、B 段很輕的氣音長音、很輕的低音；沒有鼓",
                    };
                    s.Section("A", "Amaj9 | Amaj9 | F#m11 | F#m11 | Dmaj9#11 | Dmaj9#11 | E7sus4 | E7sus4");
                    s.Section("B", "Bm11 | Bm11 | C#m7 | C#m7 | Dmaj9 | Dmaj9 | E7sus4 | E7sus4");
                    s.Section("A'", "Amaj9 | Amaj9 | F#m11 | F#m11 | Dmaj9#11 | Dmaj9#11 | Aadd9 | Aadd9");
                    s.RitardFromBeat = s.BarBeat(22);
                    s.RitardTo = 0.88;

                    MusicPart piano = s.AddPart("piano", "柔的鋼琴", PartKind.Bell, "E4", "A5");
                    MusicPart breath = s.AddPart("breath", "氣音的長音", PartKind.Melody, "C#4", "A4");
                    MusicPart pad = s.AddPart("pad", "墊音", PartKind.Pad, "E3", "E5");
                    MusicPart bass = s.AddPart("bass", "低音", PartKind.Bass, "A1", "A2");
                    piano.TimingJitter = 0.02;
                    breath.TimingJitter = 0.02;

                    string[] lights =
                    {
                        "1:E5 3:C#5 5.5:B4",      // Amaj9
                        "0.5:C#5 2.5:A4 5:B4",    // F#m11
                        "1:F#5 3:E5 5.5:G#4",     // Dmaj9#11
                        "0.5:B4 2.5:A4 5:F#4",    // E7sus4
                        "1:D5 3:F#4 5:E5",        // Bm11
                        "0.5:E5 2.5:G#4 5.5:B4",  // C#m7
                        "1:C#5 3:A4 5:E5",        // Dmaj9
                        "0.5:D5 2.5:B4 5:A4",     // E7sus4
                        "1:E5 3:C#5 5.5:B4",      // Amaj9
                        "0.5:C#5 2.5:A4 5:B4",    // F#m11
                        "1:F#5 3:E5 5.5:G#4",     // Dmaj9#11
                        "1:E5 3:B4 5.5:C#5",      // Aadd9（最後）
                    };
                    for (int k = 0; k < lights.Length; k++)
                    {
                        ChordSpan span = s.Chords[k];
                        foreach (string token in lights[k].Split(' '))
                        {
                            string[] p = token.Split(':');
                            double at = Compose.ParseBeats(p[0]);
                            bool final = k == lights.Length - 1 && at > 5;
                            piano.Add(span.Beat + at, final ? 8.0 : 3.0, MusicPitch.Parse(p[1]), 0.42);
                        }
                    }
                    // B 段的氣音：一個和弦一個長音（b3 → b3 → 3 → 根音）
                    string[] tones = { "D4", "E4", "F#4", "E4" };
                    for (int k = 0; k < 4; k++) breath.Add(s.Chords[4 + k].Beat + 0.5, 6.5, MusicPitch.Parse(tones[k]), 0.32);

                    int[] pv = null;
                    var held = new Dictionary<int, MusicNote>();
                    foreach (ChordSpan span in s.Chords)
                    {
                        bool last = span == s.Chords[s.Chords.Count - 1];
                        int[] v = Compose.Rootless(span.Chord, pv, 52, 60, 70);
                        pv = v;
                        var next = new Dictionary<int, MusicNote>();
                        foreach (int m in v)
                        {
                            if (held.TryGetValue(m, out MusicNote h) && Math.Abs(h.End - span.Beat) < 1e-6) { h.Length += span.Length + (last ? 3.0 : 0.0); next[m] = h; }
                            else next[m] = pad.Add(span.Beat, span.Length + (last ? 3.0 : 0.0), m, 0.46);
                        }
                        held = next;
                        int root = Compose.Nearest(span.Chord.Bass, MusicPitch.Parse("A1"), MusicPitch.Parse("A1"), MusicPitch.Parse("G#2"));
                        bass.Add(span.Beat, span.Length + (last ? 3.0 : -0.1), root, 0.42);
                    }
                    return s;
                },
                Arrange = s =>
                {
                    var parts = new List<PartMix>
                    {
                        new PartMix
                        {
                            PartId = "pad", Stereo = (n, r) => Instruments.Pad(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 5, 8.0, 2.2, 3.2, 3.0),
                            Gain = 0.48, ReverbSend = 0.35,
                            Effects = (b, loop) => { Dsp.SweepLowPass(b, 1100.0, 0.6, 1.5, 1.0, 0.6, false); Dsp.Chorus(b, 16.0, 3.0, 0.21, 0.45); },
                        },
                        new PartMix { PartId = "piano", Mono = (n, r) => Instruments.SoftPiano(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.62, PanSpread = 0.45, ReverbSend = 0.45 },
                        new PartMix { PartId = "breath", Mono = (n, r) => Instruments.Breath(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 0.5),
                            Gain = 0.28, Pan = 0.1, ReverbSend = 0.4 },
                        new PartMix { PartId = "bass", Mono = (n, r) => Instruments.RoundBass(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 300.0, 0.08),
                            Gain = 0.32, ReverbSend = 0.05 },
                    };
                    var mix = new MixSettings
                    {
                        ReverbRt60 = 3.0, ReverbDamping = 0.42, ReverbSize = 1.3, ReverbPreDelay = 0.03,
                        TargetLoudness = -21.0,
                        FadeOutSeconds = 4.0,
                        Master = (b, loop) =>
                        {
                            Dsp.Filter(b, () => { Biquad hp = Biquad.HighPass(38.0, 0.7); return x => hp.Process(x); });
                            Dsp.Filter(b, () => { Biquad lp = Biquad.LowPass(10500.0, 0.6); return x => lp.Process(x); });
                        },
                    };
                    return (parts, mix);
                },
            };
        }
    }
}
