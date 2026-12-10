using System;
using System.Collections.Generic;
using System.Linq;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 新去處「場景裡的音樂」（聲音第四輪，2026-12-10）：它們是那個地方的環境聲的一部分（遊樂園的旋轉設施放的音樂、百貨的天花板喇叭放的賣場音樂），
    /// 不是遊戲的背景音樂（不在曲目表裡、歸在「環境聲」）。作曲照第二輪音樂的做法：旋律一個音一個音寫的（強拍落在和弦音或可用的延伸音），
    /// 和弦進行用常見的；全部原創，不引用、不模仿任何現成的樂曲；樂理的自動檢查（<see cref="MusicChecks"/>）照樣要過（EditMode 測試）。
    /// </summary>
    public static class VenueMusic
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        public static IReadOnlyList<MusicPiece> All => new[] { CarouselWaltz(), StoreBgm() };

        // =====================================================================================
        // 遊樂園：遠處的鞦韆塔放的音樂盒風格的華爾茲
        // =====================================================================================

        /// <summary>
        /// 音樂盒（梳片撥出來的音）：一端固定的金屬片振動，模態是 1、6.27、17.55 倍（懸臂樑的頻率比，不諧和 → 「叮」的金屬感），高的模態散得很快；
        /// 低的音響得久（約 1.6 秒 × (523/f)^0.7）；撥下去那一瞬間有一點金屬的「喀」（3–8 kHz 的很短的雜訊）。
        /// </summary>
        public static double[] MusicBox(double freq, double seconds, double vel, SynthRandom rng)
        {
            double tau = Math.Max(0.35, Math.Min(3.5, 1.6 * Math.Pow(523.0 / freq, 0.7)));
            int n = Frames(Math.Max(seconds, tau * 4.0) + 0.02);
            var y = new double[n];
            (double ratio, double amp, double decay)[] modes =
            {
                (1.0, 1.0, tau), (6.27 * (1.0 + rng.Range(-0.004, 0.004)), 0.16, tau / 6.0), (17.55, 0.05, tau / 18.0),
            };
            foreach ((double ratio, double amp, double decay) in modes)
            {
                double f = freq * ratio;
                if (f > Synth.SampleRate * 0.42) continue;
                double ph = rng.NextDouble() * Synth.TwoPi;
                double step = Synth.TwoPi * f / Synth.SampleRate;
                double k = Math.Exp(-1.0 / (decay * Synth.SampleRate));
                double env = 1.0;
                for (int i = 0; i < n; i++)
                {
                    double a = i < 22 ? i / 22.0 : 1.0;
                    y[i] += amp * env * a * Math.Sin(ph + step * i);
                    env *= k;
                    if (env < 1e-5) break;
                }
            }
            // 撥的那一下
            Biquad bp = Biquad.BandPass(5200.0, 1.2);
            for (int i = 0; i < Frames(0.006); i++) y[i] += 0.06 * bp.Process(rng.Bipolar()) * Math.Exp(-i / (0.0015 * Synth.SampleRate));
            for (int i = 0; i < n; i++) y[i] *= vel;
            Synth.FadeOut(y, 1, Frames(0.01));
            return y;
        }

        /// <summary>三和弦的音（2–3 個）放在 [low, high] 裡，和上一個配置最近（「嗯—恰恰」的「恰」）。</summary>
        static int[] Triad(Chord chord, int[] previous, int low, int high, int count)
        {
            var pcs = chord.Tones.Select(t => (chord.Root + t) % 12).ToList();
            // 先 3 度、5 度、7 度（或 6 度），根音最後（低音已經有了）
            var order = pcs.Skip(1).Concat(pcs.Take(1)).ToList();
            var candidates = new List<int[]>();
            for (int a = low; a <= high; a++)
            {
                if (!order.Contains(MusicPitch.Class(a))) continue;
                for (int b = a + 3; b <= Math.Min(high, a + 9); b++)
                {
                    if (!order.Contains(MusicPitch.Class(b)) || MusicPitch.Class(b) == MusicPitch.Class(a)) continue;
                    if (count == 2) { candidates.Add(new[] { a, b }); continue; }
                    for (int c = b + 3; c <= Math.Min(high, b + 9); c++)
                        if (order.Contains(MusicPitch.Class(c)) && MusicPitch.Class(c) != MusicPitch.Class(a) && MusicPitch.Class(c) != MusicPitch.Class(b))
                            candidates.Add(new[] { a, b, c });
                }
            }
            if (candidates.Count == 0) return new[] { Compose.Nearest(order[0], (low + high) / 2, low, high) };
            // 有 3 度的優先（和弦的性質靠它）
            int third = order[0];
            return candidates.OrderBy(v => (v.Any(m => MusicPitch.Class(m) == third) ? 0.0 : 20.0)
                + (previous == null ? Math.Abs(v[0] - (low + high) / 2.0) : Compose.Movement(previous, v))).First();
        }

        /// <summary>
        /// 旋轉設施的華爾茲（音樂盒）：G 大調、3/4、每分鐘 144 拍、64 小節 = 剛好 80 秒（鞦韆塔一圈 40 秒的兩圈：遊戲裡的轉動和聲音的遠近起伏同週期），無縫循環。
        /// <list type="bullet">
        /// <item>曲式：前奏 4（G–D7 的「嗯恰恰」）＋ A 16 ＋ B 16 ＋ A' 16 ＋ C 8（小調的顏色）＋ 回到開頭的 4。</item>
        /// <item>和弦：A `G | G | Em | Em | Am | D7 | G | D7 | G | G7 | C | Cm | G | E7 | Am D7 | G`（I–vi–ii–V，I7 往 IV、借來的 iv 小調（有一點懷舊）、V/vi）；
        /// B `C | C | G | G | D7 | D7 | G | G | C | C | G | E7 | Am | D7 | G | D7`；C `Em | B7 | Em | B7 | C | G | A7 | D7`。</item>
        /// <item>旋律：每 4 小節一句，第 1 拍、第 3 拍落在和弦音（或可用的延伸音）；A 段的第二次變化、往上到 E6；B 段比較低、一步一步走；C 段短暫的小調。</item>
        /// <item>伴奏：第 1 拍低音（根音）、第 2、3 拍短的和弦（「嗯—恰恰」）。全部是音樂盒的梳片。</item>
        /// </list>
        /// </summary>
        public static MusicPiece CarouselWaltz()
        {
            return new MusicPiece
            {
                Id = "amb_amuse_musicbox_score",
                Title = "遊樂園・旋轉設施的華爾茲（音樂盒）",
                Playlist = "none",
                Volume = 0.5,
                Compose = () =>
                {
                    var s = new MusicScore
                    {
                        Id = "amb_amuse_musicbox_score",
                        Title = "遊樂園・旋轉設施的華爾茲",
                        Key = MusicKey.MajorKey("G"),
                        Bpm = 144,
                        BeatsPerBar = 3,
                        SeamlessLoop = true,
                        TailSeconds = 0.0,
                        Form = "前奏 4 ＋ A 16 ＋ B 16 ＋ A' 16 ＋ C 8 ＋ 回到開頭 4（64 小節，3/4）",
                        Progression = "A：G | G | Em | Em | Am | D7 | G | D7 | G | G7 | C | Cm | G | E7 | Am D7 | G；B：C | C | G | G | D7 | D7 | G | G | C | C | G | E7 | Am | D7 | G | D7；" +
                                      "C：Em | B7 | Em | B7 | C | G | A7 | D7；回到開頭：G | Em | Am D7 | D7",
                        Arrangement = "音樂盒的梳片：旋律、第 1 拍的低音、第 2、3 拍的短和弦（嗯—恰恰）",
                    };
                    s.Section("前奏", "G | G | D7 | D7");
                    s.Section("A", "G | G | Em | Em | Am | D7 | G | D7 | G | G7 | C | Cm | G | E7 | Am:2 D7:1 | G");
                    s.Section("B", "C | C | G | G | D7 | D7 | G | G | C | C | G | E7 | Am | D7 | G | D7");
                    s.Section("A'", "G | G | Em | Em | Am | D7 | G | D7 | G | G7 | C | Cm | G | E7 | Am:2 D7:1 | G");
                    s.Section("C", "Em | B7 | Em | B7 | C | G | A7 | D7");
                    s.Section("回到開頭", "G | Em | Am:2 D7:1 | D7");

                    MusicPart melody = s.AddPart("melody", "音樂盒（旋律）", PartKind.Melody, "G4", "E6");
                    MusicPart comp = s.AddPart("comp", "音樂盒（恰恰）", PartKind.Comp, "B3", "B4");
                    MusicPart bass = s.AddPart("bass", "音樂盒（低音）", PartKind.Bass, "E3", "D4");
                    melody.Swing = comp.Swing = bass.Swing = false;
                    melody.TimingJitter = 0.004;
                    comp.TimingJitter = 0.004;
                    bass.TimingJitter = 0.003;

                    Compose.Melody(s, melody, 0, 0.6, "r:3 | r:3 | r:3 | r:2 D5:1 |");
                    Compose.Melody(s, melody, 4, 0.66,
                        "D5:1 G5:1 B5:1 | A5:2 G5:1 | E5:2 G5:1 | B4:3 | C5:1 E5:1 A5:1 | F#5:2 E5:1 | D5:1 B4:1 G4:1 | A4:3 | " +
                        "D5:1 G5:1 B5:1 | D6:2 B5:1 | C6:1 B5:1 A5:1 | G5:2 Eb5:1 | D5:2 B4:1 | G#4:2 B4:1 | C5:1 E5:1 F#5:1 | G5:3 |");
                    Compose.Melody(s, melody, 20, 0.62,
                        "E5:2 G5:1 | C6:2 B5:1 | A5:1 G5:1 D5:1 | B4:3 | A4:1 C5:1 F#5:1 | E5:2 D5:1 | G4:1 B4:1 D5:1 | G5:3 | " +
                        "G5:1 E5:1 C5:1 | D5:2 E5:1 | D5:1 B4:1 G4:1 | G#4:2 B4:1 | A4:1 C5:1 E5:1 | F#5:2 A5:1 | G5:2 B5:1 | A5:2 F#5:1 |");
                    Compose.Melody(s, melody, 36, 0.68,
                        "B4:1 D5:1 G5:1 | B5:2 A5:1 | G5:1 F#5:1 E5:1 | B5:3 | A5:1 C6:1 E6:1 | D6:2 C6:1 | B5:1 G5:1 D5:1 | F#5:2 A5:1 | " +
                        "B4:1 D5:1 G5:1 | F5:2 D5:1 | E5:1 G5:1 C6:1 | Eb5:2 G5:1 | B5:2 G5:1 | E5:1 G#5:1 B5:1 | A5:1 C6:1 A5:1 | G5:2 r:1 |");
                    Compose.Melody(s, melody, 52, 0.6,
                        "B5:2 G5:1 | F#5:2 D#5:1 | E5:1 G5:1 B5:1 | A5:2 F#5:1 | G5:1 E5:1 C5:1 | D5:2 B4:1 | C#5:1 E5:1 G5:1 | F#5:2 A5:1 |");
                    Compose.Melody(s, melody, 60, 0.58, "G5:3 | E5:2 B4:1 | C5:1 A4:1 D5:1 | A4:2 r:1 |");

                    // 伴奏：每小節第 1 拍低音（那一拍的和弦的根音），第 2、3 拍短的和弦（各自照那一拍的和弦：一個小節裡兩個和弦時第 3 拍是第二個）
                    int[] prev = null;
                    for (int bar = 0; bar < s.Bars; bar++)
                    {
                        double b0 = s.BarBeat(bar);
                        Chord first = s.ChordAt(b0 + 1e-6).Chord;
                        bass.Add(b0, 0.9, Compose.Nearest(first.Bass, MusicPitch.Parse("G3"), bass.Low, bass.High), 0.52);
                        for (int k = 1; k < s.BeatsPerBar; k++)
                        {
                            Chord chord = s.ChordAt(b0 + k + 1e-6).Chord;
                            int[] v = Triad(chord, prev, comp.Low, comp.High, 2);
                            prev = v;
                            foreach (int m in v) comp.Add(b0 + k, 0.45, m, k == 1 ? 0.36 : 0.32);
                        }
                    }
                    return s;
                },
                Arrange = s =>
                {
                    var parts = new List<PartMix>
                    {
                        new PartMix { PartId = "melody", Mono = (n, r) => MusicBox(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r), Gain = 0.72, ReverbSend = 0.12 },
                        new PartMix { PartId = "comp", Mono = (n, r) => MusicBox(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r), Gain = 0.40, ReverbSend = 0.10 },
                        new PartMix { PartId = "bass", Mono = (n, r) => MusicBox(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r), Gain = 0.55, ReverbSend = 0.08 },
                    };
                    var mix = new MixSettings
                    {
                        ReverbRt60 = 0.8, ReverbDamping = 0.5, ReverbSize = 0.8, ReverbPreDelay = 0.01,
                        TargetLoudness = -21.0,
                        // 設施的喇叭：低頻少（小喇叭）、一點點飽和
                        Master = (b, loop) =>
                        {
                            Dsp.Filter(b, () => { Biquad hp = Biquad.HighPass(160.0, 0.7); return x => hp.Process(x); }, loop);
                            Dsp.Filter(b, () => { Eq e = Eq.Peak(2200.0, 3.0, 1.0); return x => e.Process(x); }, loop);
                        },
                    };
                    return (parts, mix);
                },
            };
        }

        // =====================================================================================
        // 百貨：天花板的喇叭放的賣場音樂
        // =====================================================================================

        static double[] Kit(MusicNote n, SynthRandom rng)
        {
            switch (n.Midi)
            {
                case Drum.Kick: return Instruments.Kick(n.Gain, rng, Instruments.KickKind.Feather);
                case Drum.Rim: return Instruments.Rim(n.Gain, rng);
                case Drum.Shaker: return Instruments.Shaker(n.Gain, rng);
                default: return Instruments.Hat(n.Gain, rng, n.Midi);
            }
        }

        /// <summary>
        /// 賣場的背景音樂（輕鬆、不搶耳）：D 大調、每分鐘 96 拍、4/4、40 小節 = 剛好 100 秒，無縫循環。
        /// <list type="bullet">
        /// <item>曲式：前奏 4 ＋ A 8 ＋ B 8 ＋ A' 8 ＋ C 8 ＋ 回到開頭 4。</item>
        /// <item>和弦：A `Dmaj7 | F#m7 | Gmaj7 | A7 | Bm7 | F#m7 | Em7 | A7`（I–iii–IV–V、vi–iii–ii–V）；
        /// B `Gmaj7 | A/G | F#m7 | Bm7 | Em7 | A7 | F#m7 B7 | Em7 A7`；A' 第 4 小節借來的 `Gm6`（iv 小調的 6 和弦）、`F#m7 | B7`；
        /// C `Bm7 | E7 | Gmaj7 | A7 | Bm7 | E7 | Gmaj7 | A7sus4`；回到開頭 `Dmaj7 | Bm7 | Em7 | A7`。</item>
        /// <item>旋律：鐵琴感的玻璃音色，兩小節一句、句尾留空；電鋼琴的和弦（每小節兩下）、圓的低音（根音和 5 度）、很輕的沙鈴和邊擊。</item>
        /// </list>
        /// 天花板的喇叭的音色在 <see cref="StoreRecipes"/> 另外做（小喇叭的頻寬、好幾個喇叭、賣場的殘響）。
        /// </summary>
        public static MusicPiece StoreBgm()
        {
            return new MusicPiece
            {
                Id = "amb_dept_music_score",
                Title = "百貨・賣場的背景音樂",
                Playlist = "none",
                Volume = 0.5,
                Compose = () =>
                {
                    var s = new MusicScore
                    {
                        Id = "amb_dept_music_score",
                        Title = "百貨・賣場的背景音樂",
                        Key = MusicKey.MajorKey("D"),
                        Bpm = 96,
                        Swing = 0.54,
                        SeamlessLoop = true,
                        TailSeconds = 0.0,
                        Form = "前奏 4 ＋ A 8 ＋ B 8 ＋ A' 8 ＋ C 8 ＋ 回到開頭 4（40 小節）",
                        Progression = "A：Dmaj7 | F#m7 | Gmaj7 | A7 | Bm7 | F#m7 | Em7 | A7；B：Gmaj7 | A/G | F#m7 | Bm7 | Em7 | A7 | F#m7 B7 | Em7 A7；" +
                                      "A'：Dmaj7 | F#m7 | Gmaj7 | Gm6 | F#m7 | B7 | Em7 | A7；C：Bm7 | E7 | Gmaj7 | A7 | Bm7 | E7 | Gmaj7 | A7sus4；回到開頭：Dmaj7 | Bm7 | Em7 | A7",
                        Arrangement = "玻璃（鐵琴感）的旋律、電鋼琴的和弦（每小節兩下）、圓的低音（根音、5 度）、很輕的沙鈴、邊擊、羽毛一樣輕的大鼓",
                    };
                    s.Section("前奏", "Dmaj7 | Bm7 | Em7 | A7");
                    s.Section("A", "Dmaj7 | F#m7 | Gmaj7 | A7 | Bm7 | F#m7 | Em7 | A7");
                    s.Section("B", "Gmaj7 | A/G | F#m7 | Bm7 | Em7 | A7 | F#m7 B7 | Em7 A7");
                    s.Section("A'", "Dmaj7 | F#m7 | Gmaj7 | Gm6 | F#m7 | B7 | Em7 | A7");
                    s.Section("C", "Bm7 | E7 | Gmaj7 | A7 | Bm7 | E7 | Gmaj7 | A7sus4");
                    s.Section("回到開頭", "Dmaj7 | Bm7 | Em7 | A7");

                    MusicPart melody = s.AddPart("melody", "玻璃（旋律）", PartKind.Melody, "A4", "D6");
                    MusicPart keys = s.AddPart("keys", "電鋼琴（和弦）", PartKind.Comp, "D3", "D5");
                    MusicPart bass = s.AddPart("bass", "低音", PartKind.Bass, "D1", "D3");
                    MusicPart drums = s.AddPart("drums", "沙鈴、邊擊", PartKind.Drums, "C1", "C8");
                    melody.TimingJitter = 0.008;
                    keys.TimingJitter = 0.008;
                    drums.TimingJitter = 0.004;

                    Compose.Melody(s, melody, 0, 0.5, "r:4 | r:4 | r:4 | r:4 |");
                    Compose.Melody(s, melody, 4, 0.56,
                        "F#5:1.5 E5:.5 D5:1 A4:1 | C#5:1.5 E5:.5 A5:2 | B5:1 A5:.5 F#5:.5 D5:2 | E5:1 C#5:1 r:2 | " +
                        "F#5:1.5 E5:.5 D5:1 B4:1 | C#5:1.5 B4:.5 A4:2 | G5:1 F#5:.5 E5:.5 B4:2 | C#5:2 r:2 |");
                    Compose.Melody(s, melody, 12, 0.54,
                        "D6:2 B5:1 A5:1 | C#6:2 A5:1 E5:1 | A5:1.5 E5:.5 F#5:2 | D5:1 F#5:1 A5:1 B5:1 | " +
                        "G5:1.5 F#5:.5 E5:2 | C#5:1 E5:1 G5:2 | F#5:1 A5:1 D#5:1 F#5:1 | E5:1 G5:1 C#5:1 E5:1 |");
                    Compose.Melody(s, melody, 20, 0.58,
                        "A5:1.5 F#5:.5 D5:1 E5:1 | F#5:1.5 E5:.5 C#5:2 | B5:1 D6:1 B5:2 | Bb5:2 G5:1 E5:1 | " +
                        "A5:1.5 F#5:.5 C#5:2 | D#5:1 F#5:1 A5:2 | G5:1.5 E5:.5 B4:2 | A4:1 C#5:1 E5:2 |");
                    Compose.Melody(s, melody, 28, 0.52,
                        "F#5:2 D5:2 | G#5:2 E5:1 D5:1 | F#5:2 B4:2 | E5:2 C#5:1 r:1 | " +
                        "B5:1.5 A5:.5 F#5:2 | D5:1 E5:1 G#5:2 | B5:1 A5:1 G5:2 | E5:2 D5:2 |");
                    Compose.Melody(s, melody, 36, 0.5, "F#5:4 | D5:2 B4:2 | E5:2 G5:2 | C#5:2 r:2 |");

                    // 電鋼琴：每個和弦一兩下（不帶根音的四音和弦，聲部進行最短，最高音在旋律下面）
                    int[] voicing = null;
                    foreach (ChordSpan span in s.Chords)
                    {
                        double[] hits = span.Length >= 4 - 1e-9 ? new[] { 0.0, 2.5 } : new[] { 0.0 };
                        foreach (double at in hits)
                        {
                            double beat = span.Beat + at;
                            double len = at == 0.0 ? (span.Length >= 4 ? 2.2 : 1.8) : 1.3;
                            int ceiling = 74;
                            foreach (MusicNote m in melody.Notes)
                                if (m.Beat < beat + len && m.End > beat) ceiling = Math.Min(ceiling, m.Midi - 1);
                            int[] v = Compose.Rootless(span.Chord, voicing, 52, 59, ceiling);
                            voicing = v;
                            foreach (int m in v) keys.Add(beat, len, m, at == 0.0 ? 0.36 : 0.30);
                        }
                    }
                    // 低音：根音（第 1 拍）、5 度（第 3 拍的反拍前）；兩個和弦的小節各一個根音
                    int prevBass = MusicPitch.Parse("D2");
                    foreach (ChordSpan span in s.Chords)
                    {
                        int root = Compose.Nearest(span.Chord.Bass, prevBass, bass.Low, bass.High - 7);
                        bass.Add(span.Beat, span.Length >= 4 ? 1.8 : 1.6, root, 0.5);
                        if (span.Length >= 4)
                        {
                            int fifth = root + 7;
                            if (span.Chord.Bass != span.Chord.Root) fifth = Compose.Nearest(span.Chord.Root, root, bass.Low, bass.High);
                            bass.Add(span.Beat + 2.5, 1.2, fifth, 0.42);
                        }
                        prevBass = root;
                    }
                    // 鼓：沙鈴八分音符（反拍重一點）、邊擊 2、4 拍、很輕的大鼓 1、3 拍（前奏只有沙鈴）
                    for (int bar = 0; bar < s.Bars; bar++)
                    {
                        double b0 = s.BarBeat(bar);
                        for (int k = 0; k < 8; k++) drums.Add(b0 + k * 0.5, 0.3, Drum.Shaker, k % 2 == 1 ? 0.30 : 0.20).Pan = 0.35;
                        if (bar < 4) continue;
                        drums.Add(b0 + 1, 0.4, Drum.Rim, 0.30).Pan = -0.1;
                        drums.Add(b0 + 3, 0.4, Drum.Rim, 0.32).Pan = -0.1;
                        drums.Add(b0, 0.5, Drum.Kick, 0.32).Pan = 0.0;
                        drums.Add(b0 + 2, 0.5, Drum.Kick, 0.24).Pan = 0.0;
                    }
                    return s;
                },
                Arrange = s =>
                {
                    var parts = new List<PartMix>
                    {
                        new PartMix { PartId = "melody", Mono = (n, r) => Instruments.Glass(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r), Gain = 0.55, Pan = 0.1, ReverbSend = 0.2 },
                        new PartMix { PartId = "keys", Mono = (n, r) => Instruments.ElectricPiano(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r), Gain = 0.5, Pan = -0.1, PanByPitch = 0.02, ReverbSend = 0.15 },
                        new PartMix { PartId = "bass", Mono = (n, r) => Instruments.RoundBass(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 500.0, 0.02), Gain = 0.5, ReverbSend = 0.03 },
                        new PartMix { PartId = "drums", Mono = Kit, Gain = 0.45, ReverbSend = 0.1 },
                    };
                    var mix = new MixSettings
                    {
                        ReverbRt60 = 1.0, ReverbDamping = 0.45, ReverbSize = 1.0, ReverbPreDelay = 0.012,
                        TargetLoudness = -21.0,
                    };
                    return (parts, mix);
                },
            };
        }
    }
}
