using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Homebound.Editor.Audio
{
    /// <summary>一個音在樂理上的角色（樂理的自動檢查用：標記過的音可以不在和弦或調內）。</summary>
    [Flags]
    public enum NoteRole
    {
        None = 0,
        /// <summary>經過音：兩個和弦音之間、弱拍上的音階音或半音。</summary>
        Passing = 1,
        /// <summary>趨近音：往下一個目標音（通常是下一個和弦的根音）的半音或全音。</summary>
        Approach = 2,
        /// <summary>倚音：強拍上的非和弦音，馬上解決到和弦音。</summary>
        Appoggiatura = 4,
        /// <summary>持續音（踏板音）：和弦換了它不換。</summary>
        Pedal = 8,
        /// <summary>先現音：提早半拍出現的下一個和弦（和聲看下一個和弦）。</summary>
        Anticipation = 16,
        Ghost = 32,
        Accent = 64,
    }

    /// <summary>聲部的種類（音域的檢查、樂譜圖的分組用）。</summary>
    public enum PartKind
    {
        Melody,
        Comp,
        Bass,
        Pad,
        Drone,
        Bell,
        Guitar,
        Arp,
        Drums,
    }

    /// <summary>樂譜上的一個音（拍是從曲子開頭算的「格子」位置，還沒套搖擺；演奏之後才有秒數）。</summary>
    public sealed class MusicNote
    {
        public double Beat;
        public double Length;
        /// <summary>音高（MIDI；打擊樂是鼓的編號，見 <see cref="Drum"/>）。</summary>
        public int Midi;
        /// <summary>力度（0–1）。</summary>
        public double Velocity = 0.7;
        public NoteRole Role;
        /// <summary>這個音屬於哪一拍的和弦（NaN = 自己開始的那一拍；先現音是下一個和弦的那一拍）。</summary>
        public double HarmonyBeat = double.NaN;
        /// <summary>左右的位置（NaN = 聲部的預設）。</summary>
        public double Pan = double.NaN;

        // ---- 演奏（Perform 之後）----
        public double Start;
        public double Duration;
        public double Gain;

        public double HarmonyAt => double.IsNaN(HarmonyBeat) ? Beat : HarmonyBeat;
        public double End => Beat + Length;

        public override string ToString() => $"{MusicPitch.Name(Midi)}@{Beat:0.###}+{Length:0.###}";
    }

    /// <summary>打擊樂的編號（MusicNote.Midi）。</summary>
    public static class Drum
    {
        public const int Kick = 36;
        public const int Rim = 37;
        public const int Snare = 38;
        public const int BrushTap = 40;
        public const int HatClosed = 42;
        public const int HatPedal = 44;
        public const int HatOpen = 46;
        public const int Ride = 51;
        public const int Shaker = 70;
        public const int BrushSwish = 71;
        public const int Cymbal = 57;

        public static string Name(int id)
        {
            switch (id)
            {
                case Kick: return "大鼓";
                case Rim: return "邊擊";
                case Snare: return "小鼓";
                case BrushTap: return "刷子（拍）";
                case HatClosed: return "閉合鈸";
                case HatPedal: return "踏鈸";
                case HatOpen: return "開放鈸";
                case Ride: return "疊音鈸";
                case Shaker: return "沙鈴";
                case BrushSwish: return "刷子（掃）";
                case Cymbal: return "吊鈸";
                default: return id.ToString();
            }
        }
    }

    /// <summary>一個聲部：名稱、種類、音域、音符，和演奏的人味（時間、力度的隨機幅度、整體的拖拍）。</summary>
    public sealed class MusicPart
    {
        public string Id;
        public string Label;
        public PartKind Kind;
        public int Low;
        public int High;
        public bool Percussion => Kind == PartKind.Drums;
        public readonly List<MusicNote> Notes = new List<MusicNote>();
        /// <summary>每個音的時間隨機（秒，標準差；最多 ±2.5 倍）。</summary>
        public double TimingJitter = 0.008;
        /// <summary>每個音的力度隨機（比例，標準差）。</summary>
        public double VelocityJitter = 0.06;
        /// <summary>整個聲部晚一點（秒）：LoFi 的懶鼓、爵士的「在拍子後面」。</summary>
        public double Lag;
        /// <summary>套不套搖擺（直的八分音符的聲部，例如 Bossa Nova 的吉他，設 false）。</summary>
        public bool Swing = true;

        public MusicPart(string id, string label, PartKind kind, int low, int high)
        {
            Id = id;
            Label = label;
            Kind = kind;
            Low = low;
            High = high;
        }

        public MusicNote Add(double beat, double length, int midi, double velocity, NoteRole role = NoteRole.None)
        {
            var n = new MusicNote { Beat = beat, Length = length, Midi = midi, Velocity = velocity, Role = role };
            Notes.Add(n);
            return n;
        }
    }

    public sealed class ChordSpan
    {
        public double Beat;
        public double Length;
        public Chord Chord;
        public string Section;
        public double End => Beat + Length;
    }

    public sealed class MusicSection
    {
        public string Label;
        public int StartBar;
        public int Bars;
        public double StartBeat;
    }

    /// <summary>
    /// 一首曲子的樂譜：調、速度、拍號、搖擺、段落（曲式）、每一拍的和弦、各聲部的音符。
    /// 「格子」上的拍（Beat）是樂理用的；套上搖擺、速度（含結尾的漸慢）、演奏的人味之後才變成秒（<see cref="Perform"/>）。
    /// </summary>
    public sealed class MusicScore
    {
        public string Id;
        public string Title;
        public MusicKey Key;
        public double Bpm;
        public int BeatsPerBar = 4;
        /// <summary>搖擺：反拍的八分音符落在一拍裡的這個位置（0.5 = 直的；爵士約 0.62–0.66）。</summary>
        public double Swing = 0.5;
        public bool SeamlessLoop;
        /// <summary>曲子結束之後留給尾音、殘響的秒數（無縫循環的曲子：尾巴會接回開頭）。</summary>
        public double TailSeconds = 4.0;
        /// <summary>從這一拍開始漸慢到 <see cref="RitardTo"/> 倍的速度（NaN = 不漸慢）。</summary>
        public double RitardFromBeat = double.NaN;
        public double RitardTo = 1.0;
        /// <summary>給人看的說明：曲式、和弦進行、為什麼這樣編。</summary>
        public string Form = "";
        public string Progression = "";
        public string Arrangement = "";

        public readonly List<MusicSection> Sections = new List<MusicSection>();
        public readonly List<ChordSpan> Chords = new List<ChordSpan>();
        public readonly List<MusicPart> Parts = new List<MusicPart>();

        public int Bars => Sections.Sum(s => s.Bars);
        public double TotalBeats => Bars * BeatsPerBar;
        public double SecondsPerBeat => 60.0 / Bpm;

        public MusicPart Part(string id) => Parts.First(p => p.Id == id);

        public MusicPart AddPart(string id, string label, PartKind kind, string low, string high)
        {
            var p = new MusicPart(id, label, kind, MusicPitch.Parse(low), MusicPitch.Parse(high));
            Parts.Add(p);
            return p;
        }

        /// <summary>
        /// 加一段（曲式的一段）和它每一小節的和弦。bars：「Fmaj9 | Am7 D7b9 | Gm9 | …」——小節用 | 分開，同一小節裡的和弦平分拍子
        /// （也可以寫「Am7:3 D7:1」指定拍數）。
        /// </summary>
        public MusicSection Section(string label, string bars)
        {
            string[] cells = bars.Split('|').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
            var section = new MusicSection { Label = label, StartBar = Bars, Bars = cells.Length, StartBeat = TotalBeats };
            double beat = section.StartBeat;
            foreach (string cell in cells)
            {
                string[] chords = cell.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var lengths = new double[chords.Length];
                double given = 0.0;
                int free = 0;
                for (int k = 0; k < chords.Length; k++)
                {
                    int colon = chords[k].IndexOf(':');
                    if (colon > 0)
                    {
                        lengths[k] = double.Parse(chords[k].Substring(colon + 1), CultureInfo.InvariantCulture);
                        chords[k] = chords[k].Substring(0, colon);
                        given += lengths[k];
                    }
                    else free++;
                }
                for (int k = 0; k < chords.Length; k++)
                    if (lengths[k] == 0.0) lengths[k] = (BeatsPerBar - given) / free;
                if (Math.Abs(lengths.Sum() - BeatsPerBar) > 1e-9) throw new FormatException($"{Id} {label}：「{cell}」的拍數不是 {BeatsPerBar}");
                for (int k = 0; k < chords.Length; k++)
                {
                    Chord chord = chords[k] == "%" ? Chords[Chords.Count - 1].Chord : Chord.Parse(chords[k], Key);
                    // 同一個和弦連著寫（「%」或一樣的記號）：接成一段
                    ChordSpan last = Chords.Count > 0 ? Chords[Chords.Count - 1] : null;
                    if (last != null && last.Chord.Symbol == chord.Symbol && Math.Abs(last.End - beat) < 1e-9 && last.Section == label)
                        last.Length += lengths[k];
                    else Chords.Add(new ChordSpan { Beat = beat, Length = lengths[k], Chord = chord, Section = label });
                    beat += lengths[k];
                }
            }
            Sections.Add(section);
            return section;
        }

        public ChordSpan ChordAt(double beat)
        {
            double b = beat;
            if (SeamlessLoop) b = ((b % TotalBeats) + TotalBeats) % TotalBeats;
            foreach (ChordSpan c in Chords)
                if (b >= c.Beat - 1e-9 && b < c.End - 1e-9) return c;
            return Chords[Chords.Count - 1];
        }

        public MusicSection SectionAt(double beat)
        {
            MusicSection found = Sections[0];
            foreach (MusicSection s in Sections)
                if (beat >= s.StartBeat - 1e-9) found = s;
            return found;
        }

        public double BarBeat(int bar) => bar * BeatsPerBar;

        // ---- 時間：搖擺、速度、漸慢 ----

        /// <summary>搖擺：每一拍裡，前半拍的格子拉長到 swing、後半拍縮短（直的八分音符 → 長短的「咚—噠」）。</summary>
        public double Swung(double beat, bool swing)
        {
            if (!swing || Math.Abs(Swing - 0.5) < 1e-9) return beat;
            double whole = Math.Floor(beat);
            double f = beat - whole;
            double g = f < 0.5 ? f / 0.5 * Swing : Swing + (f - 0.5) / 0.5 * (1.0 - Swing);
            return whole + g;
        }

        /// <summary>從曲子開頭到這一拍是幾秒（含結尾的漸慢；超過結尾用最後的速度）。</summary>
        public double SecondsAt(double beat)
        {
            double spb = SecondsPerBeat;
            if (double.IsNaN(RitardFromBeat) || beat <= RitardFromBeat) return beat * spb;
            double r = RitardFromBeat, total = TotalBeats;
            double k = (1.0 - RitardTo) / Math.Max(1e-9, total - r);
            double within = Math.Min(beat, total) - r;
            double t = r * spb - spb / k * Math.Log(1.0 - k * within);
            if (beat > total) t += (beat - total) * spb / RitardTo;
            return t;
        }

        /// <summary>整首的長度（秒，不含尾巴）。</summary>
        public double Seconds => SecondsAt(TotalBeats);

        /// <summary>
        /// 演奏：每個音套上搖擺、速度，加上這個聲部的拖拍和人味（時間、力度的小幅隨機；固定種子，重算一樣）。
        /// 無縫循環的曲子，跑出開頭的音會接到結尾（渲染時在環上加）。
        /// </summary>
        public void Perform()
        {
            foreach (MusicPart part in Parts)
            {
                var rng = SynthRandom.For(Id, 0, "perform_" + part.Id);
                foreach (MusicNote n in part.Notes.OrderBy(x => x.Beat).ThenBy(x => x.Midi))
                {
                    double start = SecondsAt(Swung(n.Beat, part.Swing));
                    double end = SecondsAt(Swung(n.End, part.Swing));
                    double jitter = Clamp(rng.Gaussian(), -2.5, 2.5) * part.TimingJitter;
                    n.Start = start + part.Lag + jitter;
                    if (!SeamlessLoop && n.Start < 0.0) n.Start = 0.0;
                    n.Duration = Math.Max(0.02, end - start);
                    n.Gain = Clamp(n.Velocity * (1.0 + Clamp(rng.Gaussian(), -2.5, 2.5) * part.VelocityJitter), 0.02, 1.0);
                }
            }
        }

        static double Clamp(double x, double lo, double hi) => x < lo ? lo : x > hi ? hi : x;
    }

    /// <summary>
    /// 作曲用的小工具：旋律的寫法、和弦的配置（不帶根音的爵士和弦、聲部進行最短）、走路低音。
    /// 這些都是「照樂理決定音」的規則，不是亂數：亂數只用在演奏的人味（時間、力度），和規則裡「幾個一樣好的選擇挑哪一個」。
    /// </summary>
    public static class Compose
    {
        /// <summary>
        /// 寫旋律：「r:1 A4:.5 C5:.5 E5:2 | D5:1.5 …」。每個記號是「音:拍數」或「r:拍數」（休止）；拍數可以寫小數或分數（1/3）。
        /// 音名後面可以加：p（經過音）、a（趨近音、半音）、g（倚音）、x（先現音：和聲看下一個和弦）；前面加 &gt; 是重音、加 - 是輕的。
        /// 小節線 | 會檢查拍數剛好；音要延到下一小節時在拍數後面加 ~。回傳加了幾個音。
        /// </summary>
        public static int Melody(MusicScore score, MusicPart part, int startBar, double velocity, string text)
        {
            double pos = score.BarBeat(startBar);
            double barEnd = pos + score.BeatsPerBar;
            bool tied = false;
            int count = 0;
            foreach (string raw in text.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (raw == "|")
                {
                    if (!(Math.Abs(pos - barEnd) < 1e-6 || (tied && pos > barEnd)))
                        throw new FormatException($"{score.Id} {part.Id}：第 {Math.Round(barEnd / score.BeatsPerBar)} 小節的拍數不對（到 {pos - (barEnd - score.BeatsPerBar):0.###} 拍）");
                    barEnd += score.BeatsPerBar;
                    tied = false;
                    continue;
                }
                string token = raw;
                double vel = velocity;
                if (token.StartsWith(">")) { vel = Math.Min(1.0, velocity + 0.15); token = token.Substring(1); }
                else if (token.StartsWith("-")) { vel = Math.Max(0.05, velocity - 0.2); token = token.Substring(1); }
                int colon = token.IndexOf(':');
                if (colon < 0) throw new FormatException($"{score.Id} {part.Id}：「{raw}」少了拍數");
                string pitch = token.Substring(0, colon);
                string dur = token.Substring(colon + 1);
                bool tie = dur.EndsWith("~");
                if (tie) dur = dur.TrimEnd('~');
                double length = ParseBeats(dur);
                if (pitch != "r")
                {
                    NoteRole role = NoteRole.None;
                    int end = pitch.Length;
                    while (end > 0 && "pagx".IndexOf(pitch[end - 1]) >= 0 && !char.IsDigit(pitch[end - 1]))
                    {
                        char f = pitch[end - 1];
                        if (f == 'p') role |= NoteRole.Passing;
                        else if (f == 'a') role |= NoteRole.Approach;
                        else if (f == 'g') role |= NoteRole.Appoggiatura;
                        else if (f == 'x') role |= NoteRole.Anticipation;
                        end--;
                    }
                    var note = part.Add(pos, length, MusicPitch.Parse(pitch.Substring(0, end)), vel, role);
                    if ((role & NoteRole.Anticipation) != 0) note.HarmonyBeat = Math.Ceiling(pos + 1e-9);
                    count++;
                }
                pos += length;
                tied = tie;
            }
            return count;
        }

        public static double ParseBeats(string text)
        {
            int slash = text.IndexOf('/');
            if (slash > 0)
                return double.Parse(text.Substring(0, slash), CultureInfo.InvariantCulture) / double.Parse(text.Substring(slash + 1), CultureInfo.InvariantCulture);
            if (text.StartsWith(".")) text = "0" + text;
            return double.Parse(text, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 不帶根音的四音和弦（A／B 兩種排法、各種八度）裡挑一個：最低音在 [low, lowTop]、最高音不超過 ceiling，
        /// 和上一個配置比「每個聲部移動的半音數加起來」最小（聲部進行最順）。previous 是 null 時挑最低音最接近 (low+lowTop)/2 的。
        /// </summary>
        public static int[] Rootless(Chord chord, int[] previous, int low, int lowTop, int ceiling)
        {
            int[] best = null;
            double bestScore = double.MaxValue;
            foreach (int[] shape in chord.RootlessShapes())
            {
                for (int octave = 1; octave <= 8; octave++)
                {
                    int baseMidi = octave * 12 + chord.Root;
                    int[] notes = shape.Select(x => baseMidi + x).ToArray();
                    if (notes[0] < low || notes[0] > lowTop || notes[notes.Length - 1] > ceiling) continue;
                    double score = previous == null ? Math.Abs(notes[0] - (low + lowTop) / 2.0) : Movement(previous, notes);
                    if (score < bestScore - 1e-9)
                    {
                        bestScore = score;
                        best = notes;
                    }
                }
            }
            if (best == null)
            {
                // 太擠（旋律很低）：去掉最上面的音再試
                int[] three = Rootless(chord, previous, low, lowTop, ceiling + 12);
                best = three.Take(3).ToArray();
                while (best.Length > 2 && best[best.Length - 1] > ceiling) best = best.Take(best.Length - 1).ToArray();
            }
            return best;
        }

        /// <summary>兩個配置之間聲部移動的量：照順序配對（多出來的音和最近的比）。</summary>
        public static double Movement(int[] a, int[] b)
        {
            double sum = 0.0;
            for (int k = 0; k < b.Length; k++)
            {
                int target = b[k];
                int nearest = a.OrderBy(x => Math.Abs(x - target)).First();
                sum += k < a.Length ? Math.Abs(a[k] - target) * 0.7 + Math.Abs(nearest - target) * 0.3 : Math.Abs(nearest - target);
            }
            return sum;
        }

        /// <summary>
        /// 走路低音（爵士）：每一拍一個四分音符。和弦換的那一拍是根音（斜線和弦是低音）；最後一拍是往下一個和弦根音的趨近音
        /// （從下面或上面的半音、或調內的全音、或下一個和弦的 5 度，看線條往哪個方向走）；中間的拍子用和弦音、音階音把兩頭接起來，
        /// 挑「跳得最少、不重複同一個音、待在音域裡」的那一條。同樣好的路線之間用固定種子挑（每次重算都一樣）。
        /// </summary>
        public static void WalkingBass(MusicScore score, MusicPart bass, double fromBeat, double toBeat, double velocity, SynthRandom rng, int startMidi)
        {
            int prev = startMidi;
            double beat = fromBeat;
            int pattern = 0;
            while (beat < toBeat - 1e-9)
            {
                ChordSpan span = score.ChordAt(beat);
                double spanEnd = Math.Min(span.End, toBeat);
                int beats = (int)Math.Round(spanEnd - beat);
                if (beats <= 0) { beat = spanEnd; continue; }
                Chord chord = span.Chord;
                ChordSpan next = score.ChordAt(spanEnd + 1e-6);
                int nextRoot = next.Chord.Bass;
                // 這一段的第一個音：根音（低音），離上一個音最近的八度、在音域裡
                int first = Nearest(chord.Bass, prev, bass.Low, bass.High - 5);
                var line = new List<(int midi, NoteRole role)> { (first, NoteRole.None) };
                // 下一個目標（下一段的第一個音）：先估計它的八度，才知道趨近音從哪邊來
                int target = Nearest(nextRoot, first, bass.Low, bass.High - 5);
                if (beats >= 2)
                {
                    // 最後一拍：趨近音
                    (int approach, NoteRole role) = Approach(chord, next.Chord, first, target, bass.Low, bass.High, rng, beats);
                    var middle = new List<int>();
                    if (beats > 2)
                    {
                        // 中間的拍子：在和弦音、音階音裡找一條從 first 到 approach 的路
                        middle = Connect(chord, first, approach, beats - 2, bass.Low, bass.High, rng, ref pattern);
                    }
                    foreach (int m in middle) line.Add((m, chord.IsChordTone(m) ? NoteRole.None : NoteRole.Passing));
                    line.Add((approach, role));
                }
                for (int k = 0; k < line.Count && k < beats; k++)
                {
                    double v = velocity * (k == 0 ? 1.0 : k == 2 ? 0.92 : 0.86);
                    var n = bass.Add(beat + k, 0.92, line[k].midi, v, line[k].role);
                    if ((line[k].role & NoteRole.Approach) != 0) n.HarmonyBeat = beat + k;
                }
                prev = line[Math.Min(line.Count, beats) - 1].midi;
                beat = spanEnd;
            }
        }

        /// <summary>pc 在 [low, high] 裡離 near 最近的那個音。</summary>
        public static int Nearest(int pc, int near, int low, int high)
        {
            int best = -1;
            for (int m = low; m <= high; m++)
                if (MusicPitch.Class(m) == pc && (best < 0 || Math.Abs(m - near) < Math.Abs(best - near))) best = m;
            if (best < 0)
            {
                best = low + ((pc - MusicPitch.Class(low)) % 12 + 12) % 12;
            }
            return best;
        }

        static (int, NoteRole) Approach(Chord chord, Chord next, int from, int target, int low, int high, SynthRandom rng, int beats)
        {
            // 線條往上走（目標比較高）→ 多半從下面的半音趨近；往下走 → 從上面。也可以用下一個和弦的 5 度（屬音的趨近）或音階裡的全音
            bool up = target > from;
            int fifth = Math.Abs(target + 7 - from) < Math.Abs(target - 5 - from) ? target + 7 : target - 5;
            var candidates = new List<(int midi, NoteRole role, double weight)>
            {
                (up ? target - 1 : target + 1, NoteRole.Approach, 0.45),
                (up ? target + 1 : target - 1, NoteRole.Approach, 0.15),
                (fifth, chord.InScale(MusicPitch.Class(fifth)) ? NoteRole.None : NoteRole.Approach, 0.20),
                (up ? target - 2 : target + 2, NoteRole.Passing, 0.20),
            };
            candidates.RemoveAll(c => c.midi < low || c.midi > high);
            // 不和上一拍一樣的音；全音的趨近要在這個和弦的音階裡
            candidates.RemoveAll(c => c.midi == from && beats == 2);
            candidates.RemoveAll(c => c.role == NoteRole.Passing && !chord.InScale(MusicPitch.Class(c.midi)));
            if (candidates.Count == 0) return (up ? target - 1 : target + 1, NoteRole.Approach);
            double pick = rng.NextDouble() * candidates.Sum(c => c.weight);
            foreach (var c in candidates)
            {
                pick -= c.weight;
                if (pick <= 0) return (c.midi, c.role);
            }
            var last = candidates[candidates.Count - 1];
            return (last.midi, last.role);
        }

        static List<int> Connect(Chord chord, int from, int to, int count, int low, int high, SynthRandom rng, ref int pattern)
        {
            // 候選：和弦音（優先）和音階音，在 from、to 附近一個八度內
            var pool = new List<int>();
            for (int m = Math.Max(low, Math.Min(from, to) - 9); m <= Math.Min(high, Math.Max(from, to) + 9); m++)
                if (chord.InScale(MusicPitch.Class(m))) pool.Add(m);
            List<int> best = null;
            double bestScore = double.MaxValue;
            var current = new List<int>();
            void Search(int depth, int last)
            {
                if (depth == count)
                {
                    double score = 0.0;
                    int p = from;
                    var path = new List<int>(current) { to };
                    int dir = 0, turns = 0;
                    for (int k = 0; k < path.Count; k++)
                    {
                        int step = path[k] - p;
                        int a = Math.Abs(step);
                        score += a <= 2 ? a * 0.6 : a <= 5 ? a * 0.9 : a * 1.6;
                        if (a == 0) score += 6.0;
                        int d = Math.Sign(step);
                        if (d != 0 && dir != 0 && d != dir) turns++;
                        if (d != 0) dir = d;
                        p = path[k];
                    }
                    score += turns * 1.5;
                    // 中間的拍子：強拍（第 3 拍）用和弦音比較穩
                    for (int k = 0; k < current.Count; k++)
                        if (!chord.IsChordTone(MusicPitch.Class(current[k]))) score += k == 1 ? 2.5 : 1.2;
                    score += rng.NextDouble() * 0.8; // 一樣好的路線之間挑一個（固定種子）
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = new List<int>(current);
                    }
                    return;
                }
                foreach (int m in pool)
                {
                    if (m == last || Math.Abs(m - last) > 7) continue;
                    current.Add(m);
                    Search(depth + 1, m);
                    current.RemoveAt(current.Count - 1);
                }
            }
            Search(0, from);
            pattern++;
            return best ?? Enumerable.Repeat(from, count).ToList();
        }
    }
}
