using System;
using System.Collections.Generic;
using System.Linq;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 第一批的背景音樂（每一首：作曲＝樂譜、編曲＝混音）。全部原創：旋律一個音一個音寫的（強拍落在和弦音或可用的延伸音上），
    /// 和弦進行用常見的 ii–V–I 這類；沒有引用、模仿任何現成的樂曲，沒有人聲、沒有取樣。
    /// 和弦的配置、走路低音用「照樂理的規則」決定（<see cref="Compose"/>）；亂數只用在演奏的人味和「幾個一樣好的選擇挑哪一個」（固定種子）。
    /// </summary>
    public static partial class MusicPieces
    {
        static readonly List<MusicPiece> _all = new List<MusicPiece>();

        public static IReadOnlyList<MusicPiece> All
        {
            get
            {
                if (_all.Count == 0)
                {
                    _all.Add(CafeJazz1());
                    _all.Add(CafeLofi1());
                    _all.Add(AquariumAurora1());
                    _all.Add(Restaurant1());
                    _all.Add(Stroll1());
                    _all.Add(Stroll2());
                }
                return _all;
            }
        }

        public static MusicPiece Find(string id) => All.FirstOrDefault(p => p.Id == id);

        // =====================================================================================
        // 共用的小工具
        // =====================================================================================

        static MusicNote Hit(MusicPart drums, double beat, double length, int drum, double vel, double pan)
        {
            MusicNote n = drums.Add(beat, length, drum, vel);
            n.Pan = pan;
            return n;
        }

        /// <summary>鼓的音色：照鼓的編號換樂器（刷子的「掃」用音的長度）。</summary>
        static double[] DrumVoice(MusicNote n, SynthRandom rng, Instruments.KickKind kick)
        {
            switch (n.Midi)
            {
                case Drum.Kick: return Instruments.Kick(n.Gain, rng, kick);
                case Drum.Snare: return Instruments.Snare(n.Gain, rng);
                case Drum.Rim: return Instruments.Rim(n.Gain, rng);
                case Drum.BrushTap: return Instruments.BrushTap(n.Gain, rng);
                case Drum.BrushSwish: return Instruments.BrushSwish(n.Duration, n.Gain, rng);
                case Drum.Ride: return Instruments.Ride(n.Gain, rng, 0.6);
                case Drum.Shaker: return Instruments.Shaker(n.Gain, rng);
                default: return Instruments.Hat(n.Gain, rng, n.Midi);
            }
        }

        /// <summary>
        /// 爵士的伴奏（電鋼琴的左手）：一個小節一個節奏型（拍、長度；x 是先現音：那一下的和弦是下一個和弦），
        /// 每一下用不帶根音的四音和弦、和上一下的聲部進行最短；最高音不超過旋律（同時在響的旋律最低的音）減一個半音。
        /// 節奏型：L 長音、C Charleston（1、2 的反拍）、T 2 和 4、A 反拍、S 兩個和弦各一下、S2 第二個和弦提早半拍、P 第 4 拍的反拍先現下一小節、R 休息。
        /// </summary>
        static void JazzComp(MusicScore s, MusicPart comp, MusicPart melody, int firstBar, string cells, double vel, int low, int lowTop, ref int[] previous)
        {
            string[] list = cells.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int k = 0; k < list.Length; k++)
            {
                double bar = s.BarBeat(firstBar + k);
                (double at, double len, bool ant)[] hits;
                switch (list[k])
                {
                    case "L": hits = new[] { (0.0, 3.6, false) }; break;
                    case "C": hits = new[] { (0.0, 0.9, false), (1.5, 2.2, false) }; break;
                    case "T": hits = new[] { (1.0, 0.7, false), (3.0, 0.8, false) }; break;
                    case "A": hits = new[] { (0.5, 1.2, false), (2.5, 1.3, false) }; break;
                    case "S": hits = new[] { (0.0, 1.7, false), (2.0, 1.7, false) }; break;
                    case "S2": hits = new[] { (0.0, 0.9, false), (1.5, 2.2, true) }; break;
                    case "P": hits = new[] { (0.0, 1.4, false), (3.5, 1.4, true) }; break;
                    case "R": hits = Array.Empty<(double, double, bool)>(); break;
                    default: throw new FormatException("不認得的伴奏節奏型 " + list[k]);
                }
                foreach ((double at, double len, bool ant) in hits)
                {
                    double beat = bar + at;
                    double harmony = ant ? Math.Ceiling(beat + 1e-9) : beat;
                    if (ant && at == 1.5) harmony = bar + 2.0;
                    Chord chord = s.ChordAt(harmony).Chord;
                    int ceiling = 72;
                    foreach (MusicNote m in melody.Notes)
                        if (m.Beat < beat + len && m.End > beat) ceiling = Math.Min(ceiling, m.Midi - 1);
                    int[] voicing = Compose.Rootless(chord, previous, low, lowTop, ceiling);
                    previous = voicing;
                    double v = vel * (ant ? 1.08 : 1.0) * (at % 1.0 == 0.0 ? 1.0 : 1.04);
                    foreach (int m in voicing)
                    {
                        MusicNote n = comp.Add(beat, len, m, v);
                        if (ant) { n.Role |= NoteRole.Anticipation; n.HarmonyBeat = harmony; }
                    }
                }
            }
        }

        /// <summary>二分音符的低音（two-feel）：每個和弦的第 1 拍根音；四拍的和弦第 3 拍是 5 度，或下一個和弦根音的半音趨近。</summary>
        static void TwoFeelBass(MusicScore s, MusicPart bass, int firstBar, int bars, double vel, ref int previous)
        {
            double from = s.BarBeat(firstBar), to = s.BarBeat(firstBar + bars);
            for (double beat = from; beat < to - 1e-9; beat += 2.0)
            {
                ChordSpan span = s.ChordAt(beat);
                Chord chord = span.Chord;
                bool start = Math.Abs(span.Beat - beat) < 1e-9;
                int note;
                NoteRole role = NoteRole.None;
                if (start) note = Compose.Nearest(chord.Bass, previous, bass.Low, bass.High - 5);
                else
                {
                    // 第 3 拍：下一個和弦就在後面 → 往它的根音的半音趨近；不然用 5 度
                    ChordSpan next = s.ChordAt(beat + 2.0 + 1e-6);
                    int target = Compose.Nearest(next.Chord.Bass, previous, bass.Low, bass.High - 5);
                    if (next != span && next.Beat - beat <= 2.0 + 1e-9 && (s.Bars * s.BeatsPerBar > beat + 2.0))
                    {
                        note = target > previous ? target - 1 : target + 1;
                        role = NoteRole.Approach;
                        if (chord.InScale(MusicPitch.Class(note))) role = NoteRole.None;
                    }
                    else note = Compose.Nearest((chord.Root + 7) % 12, previous, bass.Low, bass.High);
                }
                MusicNote n = bass.Add(beat, 1.85, note, vel * (start ? 1.0 : 0.88), role);
                previous = note;
            }
        }

        // =====================================================================================
        // bgm_cafe_jazz_1：咖啡廳的爵士三重奏
        // =====================================================================================

        /// <summary>
        /// 咖啡廳・爵士三重奏（電鋼琴、木貝斯、刷子鼓）。F 大調、108 BPM、搖擺 64%（反拍的八分音符落在一拍的 64%）、4/4。
        /// 曲式（40 小節，約 92 秒）：前奏 4（ii–V 的迴圈）＋ A 8 ＋ A' 8 ＋ B 8 ＋ A'' 8 ＋ 尾奏 4（iii–VI–ii–V 的尾巴 → bII maj7 → I）。
        /// <list type="bullet">
        /// <item>A：| Fmaj9 | Am7 D7b9 | Gm9 | C13 C7b9 | Fmaj7 F7 | Bbmaj7 Eb9 | Am7 D7b9 | Gm7 C7 |
        /// （I → iii–VI7 → ii–V → I–I7（往 IV 去）→ IV–bVII9（後門的屬七）→ iii–VI7 → ii–V 回到開頭）</item>
        /// <item>A'：同樣的前六小節，最後兩小節 | Gm7 C7 | F69 | 收在 I（終止）。</item>
        /// <item>B（橋段，往 IV 去）：| Cm9 F13 | Bbmaj9 | Bbm9 Eb13 | Am7 D7b9 | Dm9 | G13 | Gm9 | C7sus4 C7b9 |
        /// （IV 的 ii–V–I → iv 小調（借來的，有一點苦澀）→ iii–VI7 → vi → II7（V 的 V）→ ii → V 掛四 → 回到 A''）</item>
        /// <item>A''：和 A 一樣的和弦，旋律多一點裝飾（到 A5 的高點）。尾奏：| Am7 D7b9 | Gm7 C7 | Gbmaj7#11 | Fmaj9 |，最後兩小節漸慢到 78%。</item>
        /// </list>
        /// 旋律（電鋼琴的右手）：三個音往上爬到一個長的延伸音（Fmaj9 的 7 度、9 度）、再往下回答；每一句後面都留呼吸（休止）。
        /// 強拍（第 1、3 拍）落在和弦音或可用的延伸音；屬七和弦上用 b9（Eb、Db）往下解決到下一個和弦的 5 度或 3 度。
        /// 伴奏（左手）：不帶根音的四音和弦（A／B 兩種排法、聲部進行最短），Charleston、2 和 4、先現音這些常見的節奏型，放在旋律下面。
        /// 低音：前奏和 A 是二分音符（two-feel，比較鬆），A' 之後是走路低音（每拍一個，換和弦時是根音，最後一拍半音趨近下一個根音）。
        /// 鼓：刷子在鼓皮上畫圈（每兩拍一圈）＋第 2、4 拍輕拍＋很輕的大鼓和踏鈸；B 段改成刷子打疊音鈸的「叮—叮噠」。
        /// 為什麼這樣編：店裡的喇叭小聲放的三重奏——中慢板、和聲是爵士的味道（七和弦、九和弦、十三和弦），旋律稀疏、不搶話。
        /// </summary>
        static MusicPiece CafeJazz1()
        {
            return new MusicPiece
            {
                Id = "bgm_cafe_jazz_1",
                Title = "咖啡廳・爵士三重奏",
                Playlist = "cafe",
                Volume = 0.5,
                Compose = () =>
                {
                    var s = new MusicScore
                    {
                        Id = "bgm_cafe_jazz_1",
                        Title = "咖啡廳・爵士三重奏",
                        Key = MusicKey.MajorKey("F"),
                        Bpm = 108,
                        Swing = 0.64,
                        TailSeconds = 5.0,
                        Form = "前奏 4 ＋ A 8 ＋ A' 8 ＋ B 8 ＋ A'' 8 ＋ 尾奏 4（40 小節）",
                        Progression = "A：Fmaj9 | Am7 D7b9 | Gm9 | C13 C7b9 | Fmaj7 F7 | Bbmaj7 Eb9 | Am7 D7b9 | Gm7 C7；A' 收在 Gm7 C7 | F69；" +
                                      "B：Cm9 F13 | Bbmaj9 | Bbm9 Eb13 | Am7 D7b9 | Dm9 | G13 | Gm9 | C7sus4 C7b9；尾奏：Am7 D7b9 | Gm7 C7 | Gbmaj7#11 | Fmaj9",
                        Arrangement = "電鋼琴（右手旋律、左手不帶根音的和弦）、木貝斯（two-feel → 走路低音）、刷子鼓（畫圈＋2、4 拍；B 段疊音鈸）",
                    };
                    s.Section("前奏", "Gm9 | C13 | Gm9 | C7b9");
                    s.Section("A", "Fmaj9 | Am7 D7b9 | Gm9 | C13 C7b9 | Fmaj7 F7 | Bbmaj7 Eb9 | Am7 D7b9 | Gm7 C7");
                    s.Section("A'", "Fmaj9 | Am7 D7b9 | Gm9 | C13 C7b9 | Fmaj7 F7 | Bbmaj7 Eb9 | Gm7 C7 | F69");
                    s.Section("B", "Cm9 F13 | Bbmaj9 | Bbm9 Eb13 | Am7 D7b9 | Dm9 | G13 | Gm9 | C7sus4 C7b9");
                    s.Section("A''", "Fmaj9 | Am7 D7b9 | Gm9 | C13 C7b9 | Fmaj7 F7 | Bbmaj7 Eb9 | Am7 D7b9 | Gm7 C7");
                    s.Section("尾奏", "Am7 D7b9 | Gm7 C7 | Gbmaj7#11 | Fmaj9");
                    s.RitardFromBeat = s.BarBeat(38);
                    s.RitardTo = 0.78;

                    MusicPart melody = s.AddPart("melody", "電鋼琴（旋律）", PartKind.Melody, "C4", "A5");
                    MusicPart comp = s.AddPart("comp", "電鋼琴（和弦）", PartKind.Comp, "C3", "C5");
                    MusicPart bass = s.AddPart("bass", "木貝斯", PartKind.Bass, "E1", "C3");
                    MusicPart drums = s.AddPart("drums", "刷子鼓", PartKind.Drums, "C1", "C8");
                    melody.TimingJitter = 0.010;
                    comp.TimingJitter = 0.009;
                    bass.TimingJitter = 0.006;
                    drums.TimingJitter = 0.005;
                    bass.Lag = -0.004; // 走路低音稍微「在拍子上面」推著走

                    // ---- 旋律 ----
                    Compose.Melody(s, melody, 4, 0.66,
                        "r:1 A4:.5 C5:.5 E5:1.5 D5:.5 | C5:1.5 A4:.5 F#4:1 A4:.5 C5:.5 | Bb4:2 r:1 D5:.5 F5:.5 | E5:1 D5:.5 Db5a:.5 C5:1 Bb4:1 | " +
                        "A4:2 r:.5 A4:.5 C5:.5 Eb5:.5 | D5:1.5 C5:.5 Bb4:1 G4:1 | r:1 E5:.5 D5:.5 C5:1 Eb5:.5 D5:.5 | Bb4:1 A4:.5 G4:.5 E4:2 |");
                    Compose.Melody(s, melody, 12, 0.66,
                        "r:1 A4:.5 C5:.5 E5:1 G5:1 | E5:1.5 D5:.5 C5:1 A4:1 | Bb4:1.5 A4:.5 G4:1 r:1 | r:.5 E4:.5 G4:.5 A4:.5 Bb4:1 Db5:1 | " +
                        "C5:2 r:1 Eb5:1 | D5:2 r:.5 F5:.5 Db5:1 | D5:1 Bb4:.5 G4:.5 E5:1 D5:.5 Bb4:.5 | A4:3 r:1 |");
                    Compose.Melody(s, melody, 20, 0.62,
                        "r:1 G4:.5 Bb4:.5 D5:1 Eb5:1 | D5:3 C5:1 | Db5:2 C5:1 Bb4:1 | C5:2 r:.5 A4:.5 Eb5:1 | " +
                        "D5:1 F5:1 E5:2 | D5:1.5 B4:.5 E5:2 | D5:1 Bb4:1 A4:1 G4:1 | F4:2 E4:1 r:1 |");
                    Compose.Melody(s, melody, 28, 0.68,
                        "r:.5 F4:.5 A4:.5 C5:.5 E5:1 G5:1 | E5:1.5 C5:.5 Eb5:1 D5:.5 C5:.5 | Bb4:1.5 D5:.5 F5:1 A5:1 | G5:1.5 E5:.5 Db5:1 Bb4:1 | " +
                        "A4:2 r:1 C5:.5 Eb5:.5 | D5:1.5 F5:.5 Db5:1 C5:1 | C5:1 A4:.5 G4:.5 F#4:1 A4:.5 C5:.5 | Bb4:2 r:2 |");
                    Compose.Melody(s, melody, 36, 0.62, "r:2 A4:.5 C5:.5 Eb5:1 | D5:1 Bb4:1 E5:2 | F5:2 C5:2 |");
                    melody.Add(s.BarBeat(39), 6.0, MusicPitch.Parse("A4"), 0.58); // 最後一個音：延長（fermata）

                    // ---- 伴奏（左手）----
                    int[] voicing = null;
                    JazzComp(s, comp, melody, 0, "L C A P", 0.44, 50, 58, ref voicing);
                    JazzComp(s, comp, melody, 4, "T S C S S2 S S S2", 0.42, 50, 58, ref voicing);
                    JazzComp(s, comp, melody, 12, "L S2 A S S S2 S L", 0.42, 50, 58, ref voicing);
                    JazzComp(s, comp, melody, 20, "S2 L S2 S C C A S2", 0.44, 50, 58, ref voicing);
                    JazzComp(s, comp, melody, 28, "T S2 C S2 S S S2 S", 0.43, 50, 58, ref voicing);
                    JazzComp(s, comp, melody, 36, "S2 S L", 0.40, 50, 58, ref voicing);
                    // 最後的和弦：由低往高慢慢「滾」上去（每個音晚 70 毫秒左右），延長
                    {
                        Chord last = s.ChordAt(s.BarBeat(39)).Chord;
                        int[] final = Compose.Rootless(last, voicing, 50, 58, 68);
                        for (int k = 0; k < final.Length; k++)
                            comp.Add(s.BarBeat(39) + k * 0.12, 6.0 - k * 0.12, final[k], 0.40 - k * 0.02);
                    }

                    // ---- 低音 ----
                    int prev = MusicPitch.Parse("G1");
                    TwoFeelBass(s, bass, 0, 12, 0.72, ref prev);
                    var walk = SynthRandom.For(s.Id, 0, "walk");
                    Compose.WalkingBass(s, bass, s.BarBeat(12), s.BarBeat(38), 0.70, walk, prev);
                    // 尾奏的最後兩小節：Gb（bII）的根音 → 半音往下解決到 F，延長
                    bass.Add(s.BarBeat(38), 2.0, MusicPitch.Parse("Gb1"), 0.68);
                    bass.Add(s.BarBeat(38) + 2.0, 1.0, MusicPitch.Parse("Db2"), 0.6);
                    bass.Add(s.BarBeat(38) + 3.0, 1.0, MusicPitch.Parse("Gb1"), 0.6);
                    bass.Add(s.BarBeat(39), 6.0, MusicPitch.Parse("F1"), 0.7);

                    // ---- 刷子鼓 ----
                    for (int bar = 0; bar < 39; bar++)
                    {
                        double b0 = s.BarBeat(bar);
                        string section = s.SectionAt(b0).Label;
                        bool ride = section == "B";
                        // 畫圈：每兩拍一圈（B 段只在第 1 拍畫一大圈，右手在疊音鈸上）
                        if (!ride)
                        {
                            Hit(drums, b0, 1.9, Drum.BrushSwish, 0.42, -0.30);
                            Hit(drums, b0 + 2, 1.9, Drum.BrushSwish, 0.40, -0.10);
                        }
                        else Hit(drums, b0, 3.8, Drum.BrushSwish, 0.34, -0.25);
                        // 踏鈸：2、4 拍
                        Hit(drums, b0 + 1, 0.3, Drum.HatPedal, 0.24, -0.45);
                        Hit(drums, b0 + 3, 0.3, Drum.HatPedal, 0.24, -0.45);
                        if (section == "前奏") continue;
                        // 第 2、4 拍輕拍；A' 之後偶爾在 4 拍的反拍多一下很輕的
                        Hit(drums, b0 + 1, 0.5, Drum.BrushTap, ride ? 0.36 : 0.48, 0.15);
                        Hit(drums, b0 + 3, 0.5, Drum.BrushTap, ride ? 0.38 : 0.50, 0.15);
                        if (section != "A" && bar % 2 == 1) Hit(drums, b0 + 3.5, 0.3, Drum.BrushTap, 0.20, 0.15);
                        // 很輕的大鼓（feathering）：1、3 拍
                        Hit(drums, b0, 0.5, Drum.Kick, 0.26, 0.0);
                        Hit(drums, b0 + 2, 0.5, Drum.Kick, 0.18, 0.0);
                        if (ride)
                        {
                            // 疊音鈸：1、2、2 的反拍、3、4、4 的反拍（「叮—叮噠」）
                            foreach ((double at, double v) in new[] { (0.0, 0.34), (1.0, 0.42), (1.5, 0.26), (2.0, 0.34), (3.0, 0.42), (3.5, 0.26) })
                                Hit(drums, b0 + at, 1.0, Drum.Ride, v, 0.55);
                        }
                    }
                    // 最後一小節：一個長的「沙——」、輕的大鼓、疊音鈸輕輕一下
                    Hit(drums, s.BarBeat(39), 3.5, Drum.BrushSwish, 0.36, -0.25);
                    Hit(drums, s.BarBeat(39), 0.5, Drum.Kick, 0.24, 0.0);
                    Hit(drums, s.BarBeat(39), 2.0, Drum.Ride, 0.30, 0.4);
                    return s;
                },
                Arrange = s =>
                {
                    // 電鋼琴的立體聲顫音（Suitcase 那種左右晃）：旋律和伴奏是同一台琴，同一個晃動
                    Action<StereoBuffer, bool> epFx = (b, loop) =>
                    {
                        Dsp.Filter(b, () => { Biquad lp = Biquad.LowPass(9000.0, 0.7); return x => lp.Process(x); });
                        AutoPan(b, 4.2, 0.26);
                    };
                    var parts = new List<PartMix>
                    {
                        new PartMix { PartId = "melody", Mono = (n, r) => Instruments.ElectricPiano(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.72, Pan = 0.05, PanByPitch = 0.02, ReverbSend = 0.26, Effects = epFx },
                        new PartMix { PartId = "comp", Mono = (n, r) => Instruments.ElectricPiano(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.44, Pan = -0.12, PanByPitch = 0.03, ReverbSend = 0.24, Effects = epFx },
                        new PartMix { PartId = "bass", Mono = (n, r) => Instruments.UprightBass(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                            Gain = 0.58, Pan = 0.0, ReverbSend = 0.06 },
                        new PartMix { PartId = "drums", Mono = (n, r) => DrumVoice(n, r, Instruments.KickKind.Feather),
                            Gain = 0.62, ReverbSend = 0.16 },
                    };
                    var mix = new MixSettings
                    {
                        ReverbRt60 = 1.2, ReverbDamping = 0.42, ReverbSize = 1.0, ReverbPreDelay = 0.014,
                        TargetLoudness = -21.0,
                        FadeOutSeconds = 3.0,
                        // 店裡的喇叭：低頻收一點（不轟）、最高的地方柔一點，一點點類比的飽和
                        Master = (b, loop) =>
                        {
                            Dsp.Filter(b, () => { Biquad hp = Biquad.HighPass(45.0, 0.7); return x => hp.Process(x); });
                            Dsp.Filter(b, () => { Eq e = Eq.LowShelf(120.0, -2.0); return x => e.Process(x); });
                            Dsp.Filter(b, () => { Eq e = Eq.HighShelf(11000.0, -1.0); return x => e.Process(x); });
                            Dsp.Saturate(b.L, 1.2, 0.35);
                            Dsp.Saturate(b.R, 1.2, 0.35);
                        },
                    };
                    return (parts, mix);
                },
            };
        }

        /// <summary>左右晃動的顫音（立體聲的自動平移）：rate Hz、depth（0–1）。</summary>
        static void AutoPan(StereoBuffer b, double rate, double depth)
        {
            for (int i = 0; i < b.Length; i++)
            {
                double m = depth * Math.Sin(Synth.TwoPi * rate * i / Synth.SampleRate);
                b.L[i] *= 1.0 - m;
                b.R[i] *= 1.0 + m;
            }
        }
    }
}
