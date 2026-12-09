using System;
using System.Collections.Generic;
using System.Linq;

namespace Homebound.Editor.Audio
{
    /// <summary>音高的小工具：MIDI 編號（C4 = 60、A4 = 69 = 440 Hz）、音名、頻率。</summary>
    public static class MusicPitch
    {
        static readonly string[] FlatNames = { "C", "Db", "D", "Eb", "E", "F", "Gb", "G", "Ab", "A", "Bb", "B" };
        static readonly string[] SharpNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        /// <summary>十二平均律的頻率（Hz）。</summary>
        public static double Frequency(double midi) => 440.0 * Math.Pow(2.0, (midi - 69.0) / 12.0);

        /// <summary>音級（0–11，C = 0）。</summary>
        public static int Class(int midi) => ((midi % 12) + 12) % 12;

        /// <summary>讀一個音級（C、C#、Db、…、B，可以重複升降：Cb、B#、E#、Fb 也行）；index 往後移到音名結束。</summary>
        public static int ParseClass(string text, ref int index)
        {
            if (index >= text.Length) throw new FormatException($"「{text}」少了音名");
            int pc;
            switch (char.ToUpperInvariant(text[index]))
            {
                case 'C': pc = 0; break;
                case 'D': pc = 2; break;
                case 'E': pc = 4; break;
                case 'F': pc = 5; break;
                case 'G': pc = 7; break;
                case 'A': pc = 9; break;
                case 'B': pc = 11; break;
                default: throw new FormatException($"「{text}」的音名不對");
            }
            index++;
            while (index < text.Length && (text[index] == '#' || text[index] == 'b'))
            {
                // 「Bb」的 b 是降記號；「Bbmaj7」「Ebm9」的第二個 b 也是。小寫 b 後面接數字時（例如「7b9」）不在這裡讀
                pc += text[index] == '#' ? 1 : -1;
                index++;
            }
            return ((pc % 12) + 12) % 12;
        }

        /// <summary>讀「C4」「Eb3」「F#5」這種寫法（八度的數字可以是負的：「C-1」= 0）。</summary>
        public static int Parse(string text)
        {
            int i = 0;
            int pc = ParseClass(text, ref i);
            // ParseClass 已經處理過升降；但「Cb4」的 b 會讓 pc 變成 B（同一個八度的 B 比 C 低）：照記譜的八度算
            int letterPc = "C D EF G A B".IndexOf(char.ToUpperInvariant(text[0]));
            int accidental = 0;
            for (int k = 1; k < i; k++) accidental += text[k] == '#' ? 1 : -1;
            if (!int.TryParse(text.Substring(i), out int octave)) throw new FormatException($"「{text}」少了八度的數字");
            return (octave + 1) * 12 + letterPc + accidental;
        }

        public static string Name(int midi, bool flats = true) => (flats ? FlatNames : SharpNames)[Class(midi)] + (midi / 12 - 1);

        public static string ClassName(int pc, bool flats = true) => (flats ? FlatNames : SharpNames)[((pc % 12) + 12) % 12];
    }

    /// <summary>調：主音＋音階（大調、利地安、自然小調、多利安…），七個音級。</summary>
    public sealed class MusicKey
    {
        public static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };
        public static readonly int[] Lydian = { 0, 2, 4, 6, 7, 9, 11 };
        public static readonly int[] Mixolydian = { 0, 2, 4, 5, 7, 9, 10 };
        public static readonly int[] Dorian = { 0, 2, 3, 5, 7, 9, 10 };
        public static readonly int[] Aeolian = { 0, 2, 3, 5, 7, 8, 10 };

        public readonly int Tonic;
        public readonly string ModeName;
        readonly int[] _intervals;

        public MusicKey(string tonic, int[] mode, string modeName)
        {
            int i = 0;
            Tonic = MusicPitch.ParseClass(tonic, ref i);
            _intervals = mode;
            ModeName = modeName;
        }

        public static MusicKey MajorKey(string tonic) => new MusicKey(tonic, Major, "大調");
        public static MusicKey LydianKey(string tonic) => new MusicKey(tonic, Lydian, "利地安");

        /// <summary>這個調的七個音級（絕對的，0–11）。</summary>
        public int[] Classes => _intervals.Select(x => (Tonic + x) % 12).ToArray();

        public bool Contains(int pc) => Classes.Contains(((pc % 12) + 12) % 12);

        public override string ToString() => MusicPitch.ClassName(Tonic) + " " + ModeName;
    }

    /// <summary>
    /// 一個和弦：根音、（斜線和弦的）低音、和弦音、延伸音（9、11、13 和變化音），和它用的音階（和弦音階理論：檢查旋律、即興的音用）。
    /// 寫法：C、Cm、Cmaj7、Cmaj9、Cmaj9#11、Cmaj7#11、C6、C69（＝6/9）、Cadd9、Cm7、Cm9、Cm11、Cm6、Cm7b5、C7、C9、C13、C7b9、C7b13、C7b9b13、
    /// C7sus4、C9sus4、C13sus、Csus4、E/D（斜線和弦：斜線後面是低音）。
    /// </summary>
    public sealed class Chord
    {
        public string Symbol;
        public int Root;
        public int Bass;
        /// <summary>和弦音（相對根音的半音數，0–11）：1、3、5、7（或 6、sus4）。</summary>
        public int[] Tones;
        /// <summary>寫出來的延伸音（相對根音，0–11）：9、11、13、b9、#11、b13…</summary>
        public int[] Extensions;
        /// <summary>和弦音階（絕對音級）。</summary>
        public int[] Scale;
        public bool IsDominant;
        public bool IsMinor;

        /// <summary>和弦音＋延伸音（絕對音級）。</summary>
        public int[] ChordClasses => Tones.Concat(Extensions).Select(x => (Root + x) % 12).Distinct().ToArray();

        /// <summary>
        /// 「可以用的音」（絕對音級）：和弦音、延伸音、音階裡不是「避免音」的音。避免音＝比某個和弦音高半音、又不是和弦音或寫出來的延伸音
        /// （例如大七和弦上的 4 度、屬七和弦上的 4 度、大調 iii 上的 b9）——放在強拍上會和和弦打架。屬七和弦的變化延伸音（b9、#9、#11、b13）例外。
        /// </summary>
        public int[] Available
        {
            get
            {
                var chord = new HashSet<int>(ChordClasses);
                var result = new List<int>(chord);
                foreach (int pc in Scale)
                {
                    if (chord.Contains(pc)) continue;
                    int rel = ((pc - Root) % 12 + 12) % 12;
                    // 屬七和弦的變化延伸音（b9、#9、#11、b13）是可以用的張力音，不算避免音
                    bool altered = IsDominant && (rel == 1 || rel == 3 || rel == 6 || rel == 8);
                    bool avoid = !altered && Tones.Any(t => ((pc - (Root + t)) % 12 + 12) % 12 == 1);
                    if (!avoid) result.Add(pc);
                }
                if (!chord.Contains(Bass)) result.Add(Bass);
                return result.Distinct().ToArray();
            }
        }

        public bool InScale(int pc) => Scale.Contains(((pc % 12) + 12) % 12) || ChordClasses.Contains(((pc % 12) + 12) % 12) || ((pc % 12) + 12) % 12 == Bass;

        public bool IsAvailable(int pc) => Available.Contains(((pc % 12) + 12) % 12);

        public bool IsChordTone(int pc) => ChordClasses.Contains(((pc % 12) + 12) % 12) || ((pc % 12) + 12) % 12 == Bass;

        public override string ToString() => Symbol;

        /// <summary>讀和弦記號；key 用來決定和弦音階（和弦都在調內時用調的音階，不在時照和弦的性質選）。</summary>
        public static Chord Parse(string symbol, MusicKey key)
        {
            string main = symbol;
            string bassText = null;
            int slash = symbol.IndexOf('/');
            if (slash > 0)
            {
                main = symbol.Substring(0, slash);
                bassText = symbol.Substring(slash + 1);
            }
            int i = 0;
            int root = MusicPitch.ParseClass(main, ref i);
            string q = main.Substring(i);
            var c = new Chord { Symbol = symbol, Root = root };
            List<int> tones, ext = new List<int>();
            switch (q)
            {
                case "": tones = new List<int> { 0, 4, 7 }; break;
                case "m": tones = new List<int> { 0, 3, 7 }; c.IsMinor = true; break;
                case "maj7": tones = new List<int> { 0, 4, 7, 11 }; break;
                case "maj9": tones = new List<int> { 0, 4, 7, 11 }; ext.Add(2); break;
                case "maj9#11": tones = new List<int> { 0, 4, 7, 11 }; ext.Add(2); ext.Add(6); break;
                case "maj7#11": tones = new List<int> { 0, 4, 7, 11 }; ext.Add(6); break;
                case "maj13": tones = new List<int> { 0, 4, 7, 11 }; ext.Add(2); ext.Add(9); break;
                case "6": tones = new List<int> { 0, 4, 7, 9 }; break;
                case "69": tones = new List<int> { 0, 4, 7, 9 }; ext.Add(2); break;
                case "add9": tones = new List<int> { 0, 4, 7 }; ext.Add(2); break;
                case "m7": tones = new List<int> { 0, 3, 7, 10 }; c.IsMinor = true; break;
                case "m9": tones = new List<int> { 0, 3, 7, 10 }; ext.Add(2); c.IsMinor = true; break;
                case "m11": tones = new List<int> { 0, 3, 7, 10 }; ext.Add(2); ext.Add(5); c.IsMinor = true; break;
                case "m6": tones = new List<int> { 0, 3, 7, 9 }; ext.Add(2); c.IsMinor = true; break;
                case "m7b5": tones = new List<int> { 0, 3, 6, 10 }; c.IsMinor = true; break;
                case "7": tones = new List<int> { 0, 4, 7, 10 }; c.IsDominant = true; break;
                case "9": tones = new List<int> { 0, 4, 7, 10 }; ext.Add(2); c.IsDominant = true; break;
                case "13": tones = new List<int> { 0, 4, 7, 10 }; ext.Add(2); ext.Add(9); c.IsDominant = true; break;
                case "7b9": tones = new List<int> { 0, 4, 7, 10 }; ext.Add(1); c.IsDominant = true; break;
                case "7b13": tones = new List<int> { 0, 4, 7, 10 }; ext.Add(8); c.IsDominant = true; break;
                case "7b9b13": tones = new List<int> { 0, 4, 7, 10 }; ext.Add(1); ext.Add(8); c.IsDominant = true; break;
                case "9#11": tones = new List<int> { 0, 4, 7, 10 }; ext.Add(2); ext.Add(6); c.IsDominant = true; break;
                case "7sus4": tones = new List<int> { 0, 5, 7, 10 }; c.IsDominant = true; break;
                case "9sus4": tones = new List<int> { 0, 5, 7, 10 }; ext.Add(2); c.IsDominant = true; break;
                case "13sus": tones = new List<int> { 0, 5, 7, 10 }; ext.Add(2); ext.Add(9); c.IsDominant = true; break;
                case "sus4": tones = new List<int> { 0, 5, 7 }; break;
                default: throw new FormatException($"不認得的和弦「{symbol}」");
            }
            c.Tones = tones.ToArray();
            c.Extensions = ext.ToArray();
            int bass = root;
            if (bassText != null)
            {
                int j = 0;
                bass = MusicPitch.ParseClass(bassText, ref j);
            }
            c.Bass = bass;
            c.Scale = ChooseScale(c, key);
            return c;
        }

        /// <summary>
        /// 和弦音階（和弦音階理論）：和弦音、延伸音、斜線的低音都在調內 → 用調的音階（調內和弦的調式：ii 是多利安、IV 是利地安…）；
        /// 不在調內（次屬和弦、借來的和弦）→ 照和弦的性質：屬七 = 混合利地安（寫了 b9 → 混合利地安 b9 b13；b13 → 混合利地安 b13；#11 → 利地安屬七），
        /// 小七 = 多利安，m7b5 = 洛克利安，大七 = 大調（寫了 #11 → 利地安），sus = 混合利地安。
        /// </summary>
        static int[] ChooseScale(Chord c, MusicKey key)
        {
            int[] all = c.Tones.Concat(c.Extensions).Select(x => (c.Root + x) % 12).Append(c.Bass).ToArray();
            if (all.All(key.Contains)) return key.Classes;
            int[] mode;
            bool has(int x) => c.Extensions.Contains(x);
            if (c.IsDominant)
            {
                if (has(1)) mode = new[] { 0, 1, 4, 5, 7, 8, 10 };
                else if (has(8)) mode = new[] { 0, 2, 4, 5, 7, 8, 10 };
                else if (has(6)) mode = new[] { 0, 2, 4, 6, 7, 9, 10 };
                else mode = MusicKey.Mixolydian;
            }
            else if (c.Tones.Contains(6) && c.IsMinor) mode = new[] { 0, 1, 3, 5, 6, 8, 10 };
            else if (c.IsMinor) mode = MusicKey.Dorian;
            else if (has(6)) mode = MusicKey.Lydian;
            else if (c.Tones.Contains(5)) mode = MusicKey.Mixolydian;
            else mode = MusicKey.Major;
            var scale = mode.Select(x => (c.Root + x) % 12).ToList();
            foreach (int pc in all)
                if (!scale.Contains(pc)) scale.Add(pc);
            return scale.ToArray();
        }

        /// <summary>
        /// 不帶根音的四音和弦配置（Bill Evans 式的 A／B 兩種排法，左手的爵士和弦）：回傳相對根音的半音數（由低到高、可以超過 12）。
        /// A：3-5-7-9（屬七：3-13-7-9）；B：7-9-3-5（屬七：7-9-3-13）。sus：4-5-7-9／7-9-4-5。m7b5：3-5-7-1。6、69：3-5-6-9／6-9-3-5。
        /// </summary>
        public int[][] RootlessShapes()
        {
            bool inScale(int x) => Scale.Contains((Root + x) % 12);
            int third = Tones.Contains(3) ? 3 : Tones.Contains(5) && !Tones.Contains(4) ? 5 : 4;
            int fifth = Tones.Contains(6) ? 6 : 7;
            // 三和弦（沒有 7 度、6 度）：7 度的位置放根音（例如 E/D 的上面是 E 三和弦：G#-B-E-F#），不要自己加大七度
            int seventh = Tones.Contains(10) ? 10 : Tones.Contains(11) ? 11 : Tones.Contains(9) ? 9 : 0;
            // 9 度的位置：寫出來的 b9、#9；不然用音階裡的 9 度；音階裡沒有 9 度（例如大調的 iii，弗里吉安的 b9 是避免音）→ 小和弦用 11 度，其他用根音
            int ninth = Extensions.Contains(1) ? 1 : Extensions.Contains(3) ? 3 : inScale(2) ? 2 : IsMinor && inScale(5) ? 5 : 0;
            if (Tones.Contains(6) && IsMinor) ninth = 0; // m7b5：用根音代替 9（b9 太刺）
            int top5 = fifth;
            if (IsDominant && third != 5)
            {
                // 屬七：5 度換成 13（音階裡是 b13 就用 b13：例如往小調去的 V7b9）
                top5 = Extensions.Contains(8) ? 8 : inScale(9) ? 9 : inScale(8) ? 8 : 7;
            }
            if (!Tones.Contains(10) && !Tones.Contains(11) && Tones.Contains(9))
            {
                // 6、69、m6：3-5-6-9／6-9-3-5
                int nine6 = inScale(2) ? 2 : 0;
                return new[] { Stack(third, fifth, 9, nine6), Stack(9, nine6, third, fifth) };
            }
            return new[] { Stack(third, top5, seventh, ninth), Stack(seventh, ninth, third, top5) };
        }

        /// <summary>把音級由低到高往上疊（每個都比前一個高，0–11 之間的數字變成實際的半音數）。</summary>
        static int[] Stack(params int[] classes)
        {
            var result = new int[classes.Length];
            int last = -1;
            for (int k = 0; k < classes.Length; k++)
            {
                int v = classes[k];
                while (v <= last) v += 12;
                result[k] = v;
                last = v;
            }
            return result;
        }
    }
}
