using System;
using System.Collections.Generic;
using System.Linq;

namespace Homebound.Editor.Audio
{
    public static partial class MusicPieces
    {
        // =====================================================================================
        // bgm_aquarium_aurora_1：水族館（夢幻、極光）
        // =====================================================================================

        /// <summary>
        /// 水族館・極光。D 利地安（D E F# G# A B C#：大調的 4 度升高，明亮、飄浮）、64 BPM、4/4、32 小節 = 剛好 120 秒，<b>無縫循環</b>。沒有鼓。
        /// 曲式（每個和弦兩小節、7.5 秒）：A 8 ＋ A' 8 ＋ B 8 ＋ A'' 8，A'' 的最後一個和弦（E/D）接回 A 的第一個（Dmaj9）。
        /// <list type="bullet">
        /// <item>A：Dmaj9 | E/D | Dmaj9 | E/D（I 和 II/I 來回：低音一直是 D，上面的三和弦從 D 換到 E——利地安最有代表性的「閃一下」）</item>
        /// <item>A'：Dmaj9 | E/D | Bm9 | A69（往 vi、V 走開一點）</item>
        /// <item>B：Gmaj9 | Em9 | Bm11 | A7sus4（換成大調的顏色：G 還原，像極光換了一種顏色；最後的 V 掛四不解決，飄回 A''）</item>
        /// <item>A''：Dmaj9 | E/D | C#m7 | E/D（C#m7 疊在 D 的長音上是 Dmaj13#11 的聲音，最亮的一刻）</item>
        /// </list>
        /// 墊音：五個微微走音的鋸齒波（±9 音分）、慢慢起來（2.5 秒）、慢慢收（3.5 秒），共同音連著不重按；低通的截止頻率每 60 秒開合一次。
        /// 很低的長音：D2＋A2＋很小聲的 D1（整首不換，整數個週期，左右差一點點 → 很慢的晃動）。
        /// 玻璃：每個和弦 3–5 個高音區的和弦音（一串往下掉的水滴，偶爾往上），很長的殘響（RT60 6.5 秒）和一拍的左右延遲。
        /// 每一段一串慢的琶音（柔的鋼琴，八分音符，兩個八度）。很寬的立體聲、6–14 kHz 很小聲的「空氣」。
        /// </summary>
        static MusicPiece AquariumAurora1()
        {
            return new MusicPiece
            {
                Id = "bgm_aquarium_aurora_1",
                Title = "水族館・極光",
                Playlist = "aquarium",
                Volume = 0.5,
                Compose = () =>
                {
                    var s = new MusicScore
                    {
                        Id = "bgm_aquarium_aurora_1",
                        Title = "水族館・極光",
                        Key = MusicKey.LydianKey("D"),
                        Bpm = 64,
                        SeamlessLoop = true,
                        TailSeconds = 0.0,
                        Form = "A 8 ＋ A' 8 ＋ B 8 ＋ A'' 8（32 小節、120 秒，無縫循環：A'' 接回 A）",
                        Progression = "A：Dmaj9 | E/D | Dmaj9 | E/D；A'：Dmaj9 | E/D | Bm9 | A69；B：Gmaj9 | Em9 | Bm11 | A7sus4；A''：Dmaj9 | E/D | C#m7 | E/D（每個和弦兩小節）",
                        Arrangement = "合成墊音（慢慢開合的低通）、D 的長音（D1、D2、A2）、玻璃的水滴（FM）、每段一串慢的琶音（柔的鋼琴）；很長的殘響、左右延遲、很寬的立體聲、高頻的空氣",
                    };
                    s.Section("A", "Dmaj9 | Dmaj9 | E/D | E/D | Dmaj9 | Dmaj9 | E/D | E/D");
                    s.Section("A'", "Dmaj9 | Dmaj9 | E/D | E/D | Bm9 | Bm9 | A69 | A69");
                    s.Section("B", "Gmaj9 | Gmaj9 | Em9 | Em9 | Bm11 | Bm11 | A7sus4 | A7sus4");
                    s.Section("A''", "Dmaj9 | Dmaj9 | E/D | E/D | C#m7 | C#m7 | E/D | E/D");

                    MusicPart pad = s.AddPart("pad", "合成墊音", PartKind.Pad, "D3", "D5");
                    MusicPart drone = s.AddPart("drone", "低的長音", PartKind.Drone, "D1", "A2");
                    MusicPart glass = s.AddPart("glass", "玻璃", PartKind.Bell, "E5", "A6");
                    MusicPart arp = s.AddPart("arp", "琶音（柔的鋼琴）", PartKind.Arp, "A3", "C#6");
                    pad.TimingJitter = 0.0;
                    drone.TimingJitter = 0.0;
                    glass.TimingJitter = 0.02;
                    glass.VelocityJitter = 0.10;
                    arp.TimingJitter = 0.012;

                    // ---- 墊音：每個和弦一組（不帶根音的配置、聲部進行最短）；和上一個和弦共同的音連著（不重按）----
                    int[] prev = null;
                    var holding = new Dictionary<int, MusicNote>();
                    foreach (ChordSpan span in s.Chords)
                    {
                        int[] v = Compose.Rootless(span.Chord, prev, 54, 62, 71);
                        prev = v;
                        var next = new Dictionary<int, MusicNote>();
                        foreach (int m in v)
                        {
                            if (holding.TryGetValue(m, out MusicNote held) && Math.Abs(held.End - span.Beat) < 1e-6)
                            {
                                held.Length += span.Length;
                                next[m] = held;
                            }
                            else next[m] = pad.Add(span.Beat, span.Length, m, 0.5);
                        }
                        holding = next;
                    }
                    // 循環：最後一個和弦（E/D）和第一個（Dmaj9）共同的音，接縫的兩邊都是「連著」的（兩邊各自起音、放開會在接縫處重疊成一樣的聲音）

                    // ---- 低的長音：整首 ----
                    drone.Add(0, s.TotalBeats, MusicPitch.Parse("D2"), 0.55, NoteRole.Pedal);
                    drone.Add(0, s.TotalBeats, MusicPitch.Parse("A2"), 0.30, NoteRole.Pedal);
                    drone.Add(0, s.TotalBeats, MusicPitch.Parse("D1"), 0.14, NoteRole.Pedal);

                    // ---- 玻璃：每個和弦一串水滴（拍是從和弦開始算）----
                    string[] drops =
                    {
                        "1:F#6 2.5:E6 3.75:C#6 5.5:A5",             // A：Dmaj9（往下掉）
                        "1:G#6 2.75:F#6 4:E6 6:B5",                 // E/D
                        "0.75:E6 1.75:C#6 3:A5 4.5:F#5",            // Dmaj9（後半是琶音）
                        "0.5:B5 2:E6 3.5:G#6 6.5:F#6",              // E/D（這次往上）
                        "1:A6 2.25:F#6 3.5:E6 5:C#6 6.75:A5",       // A'：Dmaj9
                        "0.75:G#6 2.5:E6 4.5:B5 6:F#6",             // E/D
                        "1:C#6 2.5:A5 4:F#5 5.5:D6",                // Bm9
                        "0.5:E6 2:C#6 3.25:B5",                     // A69（後半是琶音）
                        "1.5:F#6 4:D6 6.5:B5",                      // B：Gmaj9（少一點，墊音的顏色換了）
                        "1:F#6 3:D6 5:B5 7:G5",                     // Em9
                        "0.5:E6 2.5:C#6",                           // Bm11（後半是琶音）
                        "1:D6 3:B5 5.5:E6 7:G5",                    // A7sus4
                        "1:F#6 2.5:E6 3.75:C#6 5.5:A5",             // A''：Dmaj9（A 的第一串回來）
                        "1:G#6 2.75:F#6 4:E6 6:B5",                 // E/D
                        "0.75:E6 2:B5 3.5:G#5",                     // C#m7（後半是琶音）
                        "0.5:B5 2:E6 3.5:G#6 5.5:F#6",              // E/D（接回開頭）
                    };
                    for (int k = 0; k < drops.Length; k++)
                    {
                        ChordSpan span = s.Chords[k];
                        bool firstOfGroup = true;
                        foreach (string token in drops[k].Split(' '))
                        {
                            string[] parts = token.Split(':');
                            double at = Compose.ParseBeats(parts[0]);
                            glass.Add(span.Beat + at, 4.0, MusicPitch.Parse(parts[1]), firstOfGroup ? 0.62 : 0.5);
                            firstOfGroup = false;
                        }
                    }
                    // 同一個音再出現之前先放開（不重疊；環上也算：最後的音接到開頭）
                    foreach (MusicNote g in glass.Notes)
                    {
                        double nextSame = glass.Notes.Where(o => o != g && o.Midi == g.Midi)
                            .Select(o => o.Beat > g.Beat ? o.Beat : o.Beat + s.TotalBeats).DefaultIfEmpty(double.MaxValue).Min();
                        g.Length = Math.Min(g.Length, nextSame - g.Beat - 0.25);
                    }

                    // ---- 琶音：每一段一串（和弦的後半、八分音符、兩個八度往上）----
                    (int chord, string notes)[] arps =
                    {
                        (2, "D4 F#4 A4 C#5 E5 F#5 A5 C#6"),
                        (7, "A3 C#4 E4 F#4 B4 C#5 E5 F#5"),
                        (10, "B3 D4 F#4 A4 C#5 E5 F#5 A5"),
                        (14, "C#4 E4 G#4 B4 C#5 E5 G#5 B5"),
                    };
                    foreach ((int chord, string notes) in arps)
                    {
                        ChordSpan span = s.Chords[chord];
                        string[] list = notes.Split(' ');
                        for (int k = 0; k < list.Length; k++)
                            arp.Add(span.Beat + 4.0 + k * 0.5, 4.0 - k * 0.25, MusicPitch.Parse(list[k]), 0.42 + 0.02 * Math.Sin(k));
                    }
                    return s;
                },
                Arrange = s =>
                {
                    double loopSeconds = s.Seconds;
                    var parts = new List<PartMix>
                    {
                        new PartMix
                        {
                            PartId = "pad", Stereo = (n, r) => Instruments.Pad(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 5, 9.0, 2.5, 3.5, 4.0),
                            Gain = 0.55, ReverbSend = 0.45,
                            Effects = (b, loop) =>
                            {
                                Dsp.SweepLowPass(b, 1400.0, 0.7, 2.0, 0.0, 0.6, loop);
                                Dsp.Chorus(b, 18.0, 4.0, 30.0 / loopSeconds, 0.5, loop);
                            },
                        },
                        new PartMix { PartId = "drone", Stereo = (n, r) => Instruments.Drone(MusicPitch.Frequency(n.Midi), loopSeconds, n.Gain, r, 4),
                            Gain = 0.16, ReverbSend = 0.12 },
                        new PartMix { PartId = "glass", Mono = (n, r) => Instruments.Glass(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.30, PanSpread = 0.7, ReverbSend = 0.75, DelaySend = 0.35 },
                        new PartMix { PartId = "arp", Mono = (n, r) => Instruments.SoftPiano(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.40, PanByPitch = 0.035, ReverbSend = 0.6, DelaySend = 0.2 },
                    };
                    var mix = new MixSettings
                    {
                        ReverbRt60 = 6.5, ReverbDamping = 0.25, ReverbSize = 1.6, ReverbPreDelay = 0.045, ReverbReturn = 1.0,
                        DelaySeconds = 60.0 / s.Bpm, DelayFeedback = 0.45, DelayLowPass = 3000.0, DelayReturn = 0.7,
                        TargetLoudness = -21.0,
                        Master = (b, loop) =>
                        {
                            Dsp.Filter(b, () => { Eq e = Eq.LowShelf(100.0, -1.0); return x => e.Process(x); }, loop);
                            Dsp.Filter(b, () => { Eq e = Eq.HighShelf(8000.0, 1.5); return x => e.Process(x); }, loop);
                            Dsp.Air(b, SynthRandom.For(s.Id, 0, "air"), 30.0, 3.0, loop);
                        },
                    };
                    return (parts, mix);
                },
            };
        }
    }
}
