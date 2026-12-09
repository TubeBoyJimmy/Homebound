using System;
using System.Collections.Generic;
using System.Linq;

namespace Homebound.Editor.Audio
{
    public static partial class MusicPieces
    {
        // =====================================================================================
        // bgm_restaurant_1：街角的洋食屋（輕的 Bossa Nova）
        // =====================================================================================

        /// <summary>
        /// 洋食屋・Bossa Nova。G 大調、116 BPM、幾乎直的八分音符（52%）、4/4。曲式（42 小節，約 91 秒）：前奏 4 ＋ A 8 ＋ A' 8 ＋ B 8 ＋ A'' 8 ＋ 尾奏 6。
        /// <list type="bullet">
        /// <item>A：| Gmaj9 | Gmaj9 | A9 | A9 | Am9 | D13 D7b9 | Bm7 E7b9 | Am9 D7b9 |
        /// （I → II7（大調的 2 級變成屬七：Bossa Nova 很常見的明亮轉折）→ ii–V → iii–VI7 → ii–V）</item>
        /// <item>A'：前六小節一樣，最後 | Gmaj9 | Gmaj9 | 收在 I。</item>
        /// <item>B：| Dm9 G13 | Cmaj9 | Cm9 F13 | Gmaj9 | Bm7 E7b9 | Am9 | Cm6 | D7sus4 D7b9 |
        /// （IV 的 ii–V–I → iv 小調–bVII13（後門）回到 I → iii–VI7 → ii → iv 小調的 6 和弦（懷舊的一下）→ V 掛四 → V）</item>
        /// <item>A''：和 A 一樣；尾奏：| Gmaj9 | Em9 | Am9 | D7b9 | Gmaj9 | Gmaj9 |，最後兩小節漸慢。</item>
        /// </list>
        /// 尼龍吉他：兩小節一組的 Bossa Nova 節奏（第 1 小節 1、2 的反拍、4；第 2 小節 1 的反拍、3、4 的反拍），和弦換之前半拍的那一下先現下一個和弦；
        /// 四音的和弦（不帶根音、聲部進行最短），由低往高很快地撥（每根弦晚 9 毫秒）、短短的就悶掉。
        /// 低音：圓的低音，每小節「根—根—5—5」（1、2 的反拍、3、4 的反拍；換和弦的小節是兩個根音）。
        /// 打擊樂：邊擊打 Bossa Nova 的 clave（兩小節 1、2 的反拍、4、2、3 的反拍）、沙鈴八分音符（反拍重）、很輕的大鼓跟著低音。
        /// 旋律：A、A'、A'' 是像長笛的氣音（有抖音），B 段換電鋼琴（換個顏色）；強拍落在和弦音或延伸音，切分、長音、留白。
        /// 整體：溫暖（一點低中頻、柔的高頻、輕微飽和、很輕的磁帶漂移），中等的房間殘響。
        /// </summary>
        static MusicPiece Restaurant1()
        {
            return new MusicPiece
            {
                Id = "bgm_restaurant_1",
                Title = "洋食屋・Bossa Nova",
                Playlist = "restaurant",
                Volume = 0.5,
                Compose = () =>
                {
                    var s = new MusicScore
                    {
                        Id = "bgm_restaurant_1",
                        Title = "洋食屋・Bossa Nova",
                        Key = MusicKey.MajorKey("G"),
                        Bpm = 116,
                        Swing = 0.52,
                        TailSeconds = 4.0,
                        Form = "前奏 4 ＋ A 8 ＋ A' 8 ＋ B 8 ＋ A'' 8 ＋ 尾奏 6（42 小節）",
                        Progression = "A：Gmaj9 | Gmaj9 | A9 | A9 | Am9 | D13 D7b9 | Bm7 E7b9 | Am9 D7b9；A' 收在 Gmaj9 | Gmaj9；" +
                                      "B：Dm9 G13 | Cmaj9 | Cm9 F13 | Gmaj9 | Bm7 E7b9 | Am9 | Cm6 | D7sus4 D7b9；尾奏：Gmaj9 | Em9 | Am9 | D7b9 | Gmaj9 | Gmaj9",
                        Arrangement = "尼龍吉他（Bossa Nova 的節奏、先現音）、圓的低音（根—根—5—5）、邊擊的 clave、沙鈴、很輕的大鼓；旋律：長笛感的氣音（A 段）、電鋼琴（B 段）",
                    };
                    s.Section("前奏", "Gmaj9 | Em9 | Am9 | D7sus4 D7b9");
                    s.Section("A", "Gmaj9 | Gmaj9 | A9 | A9 | Am9 | D13 D7b9 | Bm7 E7b9 | Am9 D7b9");
                    s.Section("A'", "Gmaj9 | Gmaj9 | A9 | A9 | Am9 | D13 D7b9 | Gmaj9 | Gmaj9");
                    s.Section("B", "Dm9 G13 | Cmaj9 | Cm9 F13 | Gmaj9 | Bm7 E7b9 | Am9 | Cm6 | D7sus4 D7b9");
                    s.Section("A''", "Gmaj9 | Gmaj9 | A9 | A9 | Am9 | D13 D7b9 | Bm7 E7b9 | Am9 D7b9");
                    s.Section("尾奏", "Gmaj9 | Em9 | Am9 | D7b9 | Gmaj9 | Gmaj9");
                    s.RitardFromBeat = s.BarBeat(40);
                    s.RitardTo = 0.82;

                    MusicPart flute = s.AddPart("flute", "長笛感的氣音", PartKind.Melody, "D4", "A5");
                    MusicPart epMel = s.AddPart("ep", "電鋼琴（B 段旋律）", PartKind.Melody, "D4", "A5");
                    MusicPart guitar = s.AddPart("guitar", "尼龍吉他", PartKind.Guitar, "D3", "D5");
                    MusicPart bass = s.AddPart("bass", "低音", PartKind.Bass, "E1", "D3");
                    MusicPart perc = s.AddPart("perc", "打擊樂", PartKind.Drums, "C1", "C8");
                    flute.TimingJitter = 0.012;
                    epMel.TimingJitter = 0.010;
                    guitar.TimingJitter = 0.004;
                    bass.TimingJitter = 0.006;
                    perc.TimingJitter = 0.005;

                    // ---- 旋律 ----
                    Compose.Melody(s, flute, 4, 0.62,
                        "D5:1.5 B4:.5 A4:2 | r:1 F#4:.5 G4:.5 A4:.5 B4:1.5 | C#5:2 B4:1 A4:1 | G4:2 r:1 E4:.5 G4:.5 | " +
                        "A4:1.5 B4:.5 C5:2 | B4:1 A4:1 C5:1.5 Eb5:.5 | D5:1.5 B4:.5 G#4:1 F4:1 | E4:1 G4:.5 A4:.5 C5:1 r:1 |");
                    Compose.Melody(s, flute, 12, 0.62,
                        "D5:1.5 B4:.5 A4:1 G4:1 | r:.5 A4:.5 B4:.5 D5:.5 F#5:2 | E5:1.5 C#5:.5 B4:2 | A4:1 G4:1 E4:2 | " +
                        "G4:1.5 A4:.5 B4:1 C5:1 | E5:2 D5:1 C5:1 | B4:3 A4:1 | G4:2 r:2 |");
                    Compose.Melody(s, epMel, 20, 0.58,
                        "F4:1 A4:1 B4:1 E5:1 | D5:2 B4:1 G4:1 | Eb5:2 D5:1 C5:1 | B4:3 r:1 | " +
                        "A4:1 D5:1 G#4:1 B4:1 | C5:2 E5:1 D5:1 | Eb5:2 C5:1 A4:1 | G4:2 F#4:1 r:1 |");
                    Compose.Melody(s, flute, 28, 0.64,
                        "D5:1.5 B4:.5 A4:1.5 B4:.5 | D5:1 E5:.5 F#5:2.5 | E5:1.5 C#5:.5 B4:1 C#5:1 | A4:2 G4:1 E4:1 | " +
                        "C5:1.5 B4:.5 A4:2 | F#4:1 A4:1 C5:1 Eb5:1 | D5:2 B4:1 G#4:1 | A4:2 F#4:1 A4:1 |");
                    Compose.Melody(s, flute, 36, 0.58, "B4:2 D5:2 | F#5:2 E5:1 D5:1 | C5:2 B4:1 A4:1 | F#4:2 A4:1 C5:1 |");
                    flute.Add(s.BarBeat(40), 6.5, MusicPitch.Parse("B4"), 0.55);

                    // ---- 尼龍吉他：兩小節一組的節奏；和弦換之前半拍的那一下先現下一個和弦 ----
                    double[] pattern = { 0.0, 1.5, 3.0, 4.5, 6.0, 7.5 };
                    double[] lengths = { 0.45, 0.9, 0.55, 0.9, 0.45, 0.4 };
                    int[] prev = null;
                    for (int pair = 0; pair < s.Bars / 2; pair++)
                    {
                        double b0 = s.BarBeat(pair * 2);
                        for (int k = 0; k < pattern.Length; k++)
                        {
                            double beat = b0 + pattern[k];
                            if (beat >= s.BarBeat(40)) break;
                            ChordSpan here = s.ChordAt(beat);
                            bool ant = here.End - beat <= 0.5 + 1e-9 && here.End < s.TotalBeats - 1e-9;
                            double harmony = ant ? here.End : beat;
                            Chord chord = s.ChordAt(harmony).Chord;
                            double len = Math.Min(lengths[k], s.ChordAt(harmony).End - beat - 0.05);
                            if (ant) len = Math.Min(lengths[k], 1.4);
                            int ceiling = 70;
                            foreach (MusicNote m in flute.Notes.Concat(epMel.Notes))
                                if (m.Beat < beat + len && m.End > beat) ceiling = Math.Min(ceiling, m.Midi - 1);
                            int[] v = Compose.Rootless(chord, prev, 52, 59, ceiling);
                            prev = v;
                            double vel = (k == 1 || k == 3 || k == 5 ? 0.56 : 0.48);
                            for (int j = 0; j < v.Length; j++)
                            {
                                // 下撥：低弦先（每根弦晚 0.018 拍 ≈ 9 毫秒）；同一個音還在響的話先放開
                                double at = beat + j * 0.018;
                                foreach (MusicNote held in guitar.Notes.Where(x => x.Midi == v[j] && x.End > at)) held.Length = Math.Max(0.05, at - 0.02 - held.Beat);
                                MusicNote n = guitar.Add(at, len - j * 0.018, v[j], vel * (1.0 - 0.04 * j));
                                if (ant) { n.Role |= NoteRole.Anticipation; n.HarmonyBeat = harmony; }
                            }
                        }
                    }
                    // 最後的和弦：慢慢撥開，延長
                    {
                        int[] v = Compose.Rootless(s.ChordAt(s.BarBeat(40)).Chord, prev, 52, 59, 70);
                        for (int j = 0; j < v.Length; j++) guitar.Add(s.BarBeat(40) + j * 0.08, 7.0 - j * 0.08, v[j], 0.5 - 0.03 * j);
                    }

                    // ---- 低音：根—根—5—5（換和弦的小節：根—5、根—5）----
                    int prevBass = MusicPitch.Parse("G1");
                    for (int bar = 2; bar < s.Bars; bar++)
                    {
                        double b0 = s.BarBeat(bar);
                        var spans = s.Chords.Where(c => c.Beat >= b0 - 1e-9 && c.Beat < b0 + 4 - 1e-9).ToList();
                        if (bar >= 40)
                        {
                            if (bar == 40) bass.Add(b0, 7.0, Compose.Nearest(spans[0].Chord.Bass, prevBass, 31, 43), 0.62);
                            continue;
                        }
                        if (spans.Count == 0) spans.Add(s.ChordAt(b0));
                        Chord c1 = spans[0].Chord;
                        int r1 = Compose.Nearest(c1.Bass, prevBass, 28, 43);
                        int f1 = Compose.Nearest((c1.Root + 7) % 12, r1, 28, 47);
                        if (spans.Count == 1)
                        {
                            bass.Add(b0, 1.4, r1, 0.66);
                            bass.Add(b0 + 1.5, 0.45, r1, 0.46);
                            bass.Add(b0 + 2.0, 1.4, f1, 0.6);
                            bass.Add(b0 + 3.5, 0.45, f1, 0.42);
                            prevBass = r1;
                        }
                        else
                        {
                            Chord c2 = spans[1].Chord;
                            int r2 = Compose.Nearest(c2.Bass, r1, 28, 43);
                            int f2 = Compose.Nearest((c2.Root + 7) % 12, r2, 28, 47);
                            bass.Add(b0, 1.4, r1, 0.66);
                            bass.Add(b0 + 1.5, 0.45, f1, 0.44);
                            bass.Add(b0 + 2.0, 1.4, r2, 0.62);
                            bass.Add(b0 + 3.5, 0.45, f2, 0.42);
                            prevBass = r2;
                        }
                    }

                    // ---- 打擊樂 ----
                    double[] clave = { 0.0, 1.5, 3.0, 5.0, 6.5 };
                    for (int bar = 0; bar < 40; bar++)
                    {
                        double b0 = s.BarBeat(bar);
                        // 沙鈴：從第 1 小節就有（前奏只有吉他和沙鈴），反拍重
                        for (int e = 0; e < 8; e++) Hit(perc, b0 + e * 0.5, 0.2, Drum.Shaker, e % 2 == 1 ? 0.40 : 0.26, 0.62);
                        if (bar < 2) continue;
                        if (bar % 2 == 0)
                            foreach (double c in clave) Hit(perc, b0 + c, 0.2, Drum.Rim, c == 0.0 ? 0.42 : 0.36, 0.22);
                        Hit(perc, b0, 0.5, Drum.Kick, 0.26, 0.0);
                        Hit(perc, b0 + 1.5, 0.3, Drum.Kick, 0.12, 0.0);
                        Hit(perc, b0 + 2.0, 0.5, Drum.Kick, 0.22, 0.0);
                        Hit(perc, b0 + 3.5, 0.3, Drum.Kick, 0.12, 0.0);
                    }
                    Hit(perc, s.BarBeat(40), 0.5, Drum.Kick, 0.3, 0.0);
                    Hit(perc, s.BarBeat(40), 0.2, Drum.Rim, 0.3, 0.22);
                    return s;
                },
                Arrange = s =>
                {
                    var parts = new List<PartMix>
                    {
                        new PartMix { PartId = "flute", Mono = (n, r) => Instruments.Breath(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.50, Pan = 0.30, ReverbSend = 0.32, DelaySend = 0.10 },
                        new PartMix { PartId = "ep", Mono = (n, r) => Instruments.ElectricPiano(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.55, Pan = 0.25, PanByPitch = 0.02, ReverbSend = 0.30, Effects = (b, loop) => AutoPan(b, 4.0, 0.24) },
                        new PartMix { PartId = "guitar", Mono = (n, r) => Instruments.NylonGuitar(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.95, Pan = -0.38, PanByPitch = 0.03, ReverbSend = 0.24,
                            Effects = (b, loop) => Dsp.Chorus(b, 11.0, 1.2, 0.4, 0.3) },
                        new PartMix { PartId = "bass", Mono = (n, r) => Instruments.RoundBass(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 520.0),
                            Gain = 0.45, Pan = 0.0, ReverbSend = 0.04 },
                        new PartMix { PartId = "perc", Mono = (n, r) => DrumVoice(n, r, Instruments.KickKind.Soft), Gain = 0.50, ReverbSend = 0.14 },
                    };
                    var mix = new MixSettings
                    {
                        ReverbRt60 = 1.3, ReverbDamping = 0.45, ReverbSize = 1.1, ReverbPreDelay = 0.018,
                        DelaySeconds = 60.0 / s.Bpm * 1.5, DelayFeedback = 0.25, DelayLowPass = 3000.0, DelayReturn = 0.6,
                        TargetLoudness = -21.0,
                        FadeOutSeconds = 3.0,
                        Master = (b, loop) =>
                        {
                            Dsp.Filter(b, () => { Biquad hp = Biquad.HighPass(40.0, 0.7); return x => hp.Process(x); });
                            Dsp.Filter(b, () => { Eq e = Eq.Peak(260.0, 1.0, 0.8); return x => e.Process(x); });
                            Dsp.Filter(b, () => { Eq e = Eq.HighShelf(10000.0, -2.0); return x => e.Process(x); });
                            Dsp.Saturate(b.L, 1.3, 0.35);
                            Dsp.Saturate(b.R, 1.3, 0.35);
                            Dsp.TapeWow(b, SynthRandom.For(s.Id, 0, "wow"), 2.0, 0.3, 0.8);
                        },
                    };
                    return (parts, mix);
                },
            };
        }
    }
}
