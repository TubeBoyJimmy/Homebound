using System;
using System.Collections.Generic;
using System.Linq;

namespace Homebound.Editor.Audio
{
    /// <summary>樂理的自動檢查的結果。</summary>
    public sealed class TheoryReport
    {
        public readonly List<string> Problems = new List<string>();
        public readonly List<string> Info = new List<string>();
        public int PitchedNotes;
        public int FlaggedNotes;
        public bool Ok => Problems.Count == 0;
    }

    /// <summary>
    /// 樂理的自動檢查（看樂譜的資料，不用聽）：
    /// <list type="number">
    /// <item>曲式：段落一段接一段、小節數加起來對、每一拍都有和弦；至少兩種不同的段落（不是同一段重複到底）。</item>
    /// <item>每個音（打擊樂除外）都在那一刻的和弦音階裡（和弦音、延伸音、調內的音），除非標記成經過音、趨近音、倚音、持續音。</item>
    /// <item>旋律的強拍（第 1、3 拍開始的音，或比一拍長的音）、伴奏和墊音的每一個音：要是「可以用的音」（和弦音、延伸音、不是避免音），倚音除外。</item>
    /// <item>低音：和弦換的那一拍如果有低音開始，要是和弦的低音（根音或斜線和弦的低音），持續音除外。</item>
    /// <item>音域：每個音都在聲部的音域裡（低音不會跑到高音區）。</item>
    /// <item>同一個聲部、同一個音高不重疊（前一個還在響、同一個音又開始 → 相位抵消、爆音）。</item>
    /// <item>每一段的音符密度（每小節幾個音）在聲部種類的範圍裡（不是空一大段、也不是擠成一團）。</item>
    /// </list>
    /// </summary>
    public static class MusicChecks
    {
        /// <summary>每個聲部種類「每小節幾個音」的範圍（每一段平均；0 表示這一段可以不出現）。</summary>
        public static (double min, double max) DensityRange(PartKind kind)
        {
            switch (kind)
            {
                case PartKind.Melody: return (0.0, 10.0);
                case PartKind.Comp: return (0.0, 20.0);
                case PartKind.Bass: return (0.0, 8.0);
                case PartKind.Pad: return (0.0, 12.0);
                case PartKind.Drone: return (0.0, 4.0);
                case PartKind.Bell: return (0.0, 8.0);
                case PartKind.Guitar: return (0.0, 28.0);
                case PartKind.Arp: return (0.0, 16.0);
                default: return (0.0, 48.0);
            }
        }

        public static TheoryReport Check(MusicScore s)
        {
            var r = new TheoryReport();
            // 1. 曲式
            int bar = 0;
            foreach (MusicSection sec in s.Sections)
            {
                if (sec.StartBar != bar) r.Problems.Add($"段落「{sec.Label}」從第 {sec.StartBar + 1} 小節開始，應該是第 {bar + 1} 小節");
                bar += sec.Bars;
            }
            if (bar != s.Bars) r.Problems.Add($"段落的小節數加起來 {bar}，樂譜是 {s.Bars}");
            for (double b = 0; b < s.TotalBeats; b += 1.0)
            {
                ChordSpan c = s.Chords.FirstOrDefault(x => b >= x.Beat - 1e-9 && b < x.End - 1e-9);
                if (c == null) r.Problems.Add($"第 {b / s.BeatsPerBar + 1:0.##} 小節第 {b % s.BeatsPerBar + 1} 拍沒有和弦");
            }
            var labels = s.Sections.Select(x => x.Label.TrimEnd('\'', '’')).Distinct().ToList();
            if (labels.Count < 2) r.Problems.Add("曲式只有一種段落（至少要有 A、B 兩段）");
            r.Info.Add($"曲式：{string.Join(" ", s.Sections.Select(x => x.Label + "(" + x.Bars + ")"))}，共 {s.Bars} 小節");

            foreach (MusicPart part in s.Parts)
            {
                if (part.Percussion) continue;
                var ordered = part.Notes.OrderBy(n => n.Beat).ToList();
                foreach (MusicNote n in ordered)
                {
                    r.PitchedNotes++;
                    bool flagged = (n.Role & (NoteRole.Passing | NoteRole.Approach | NoteRole.Appoggiatura | NoteRole.Pedal)) != 0;
                    if (flagged) r.FlaggedNotes++;
                    ChordSpan span = s.ChordAt(n.HarmonyAt + 1e-6);
                    Chord chord = span.Chord;
                    int pc = MusicPitch.Class(n.Midi);
                    string where = $"{part.Label} 第 {n.Beat / s.BeatsPerBar + 1:0.##} 小節 {MusicPitch.Name(n.Midi)}（{chord.Symbol}）";
                    // 5. 音域
                    if (n.Midi < part.Low || n.Midi > part.High) r.Problems.Add($"{where}：超出音域 {MusicPitch.Name(part.Low)}–{MusicPitch.Name(part.High)}");
                    // 2. 和弦音階
                    if (!flagged && !chord.InScale(pc)) r.Problems.Add($"{where}：不在和弦音階裡，也沒有標記");
                    // 3. 可以用的音
                    double inBar = n.Beat % s.BeatsPerBar;
                    bool strong = Math.Abs(inBar) < 1e-6 || Math.Abs(inBar - 2.0) < 1e-6 || n.Length > 1.0 + 1e-6;
                    bool chordal = part.Kind == PartKind.Comp || part.Kind == PartKind.Pad || part.Kind == PartKind.Guitar;
                    if ((chordal || (part.Kind == PartKind.Melody && strong)) && (n.Role & (NoteRole.Appoggiatura | NoteRole.Pedal)) == 0 && !chord.IsAvailable(pc))
                        r.Problems.Add($"{where}：{(chordal ? "和弦裡" : "強拍上")}是避免音");
                    // 4. 低音
                    if (part.Kind == PartKind.Bass && Math.Abs(n.Beat - span.Beat) < 1e-6 && (n.Role & NoteRole.Pedal) == 0 && pc != chord.Bass)
                        r.Problems.Add($"{where}：和弦換的那一拍，低音不是 {MusicPitch.ClassName(chord.Bass)}");
                }
                // 6. 同一個音高不重疊
                foreach (var group in ordered.GroupBy(n => n.Midi))
                {
                    var list = group.OrderBy(n => n.Beat).ToList();
                    for (int k = 1; k < list.Count; k++)
                        if (list[k].Beat < list[k - 1].End - 1e-6)
                            r.Problems.Add($"{part.Label} {MusicPitch.Name(group.Key)}：第 {list[k].Beat / s.BeatsPerBar + 1:0.##} 小節的音和前一個同音重疊");
                }
                // 7. 每一段的密度
                (double min, double max) = DensityRange(part.Kind);
                foreach (MusicSection sec in s.Sections)
                {
                    double from = sec.StartBeat, to = sec.StartBeat + sec.Bars * s.BeatsPerBar;
                    int count = part.Notes.Count(n => n.Beat >= from - 1e-9 && n.Beat < to - 1e-9);
                    double perBar = (double)count / sec.Bars;
                    if (perBar < min || perBar > max) r.Problems.Add($"{part.Label}：「{sec.Label}」每小節 {perBar:0.#} 個音，不在 {min}–{max}");
                }
            }
            foreach (MusicPart part in s.Parts.Where(p => p.Percussion))
            {
                (double min, double max) = DensityRange(part.Kind);
                foreach (MusicSection sec in s.Sections)
                {
                    double from = sec.StartBeat, to = sec.StartBeat + sec.Bars * s.BeatsPerBar;
                    double perBar = (double)part.Notes.Count(n => n.Beat >= from - 1e-9 && n.Beat < to - 1e-9) / sec.Bars;
                    if (perBar > max) r.Problems.Add($"{part.Label}：「{sec.Label}」每小節 {perBar:0.#} 下，太擠");
                }
            }
            r.Info.Add($"有音高的音 {r.PitchedNotes} 個，標記成經過音、趨近音、倚音、持續音的 {r.FlaggedNotes} 個（{100.0 * r.FlaggedNotes / Math.Max(1, r.PitchedNotes):0.#}%）");
            return r;
        }

        /// <summary>每一段、每個聲部每小節幾個音（樂譜的說明用）。</summary>
        public static string DensityTable(MusicScore s)
        {
            var lines = new List<string>();
            foreach (MusicPart part in s.Parts)
            {
                var cells = new List<string>();
                foreach (MusicSection sec in s.Sections)
                {
                    double from = sec.StartBeat, to = sec.StartBeat + sec.Bars * s.BeatsPerBar;
                    cells.Add($"{sec.Label} {(double)part.Notes.Count(n => n.Beat >= from - 1e-9 && n.Beat < to - 1e-9) / sec.Bars:0.#}");
                }
                lines.Add($"{part.Label}：{string.Join("、", cells)}");
            }
            return string.Join("\n", lines);
        }
    }
}
