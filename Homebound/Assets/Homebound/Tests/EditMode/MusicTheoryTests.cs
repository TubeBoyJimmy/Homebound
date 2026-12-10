using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Editor.Audio;
using Homebound.Runtime.Audio;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 背景音樂（用程式作曲、合成）：樂理的自動檢查（看樂譜的資料）、作曲的規則、在記憶體裡現場合成一小段來驗聲音、曲目表和產生器。
    /// <b>不依賴 WAV 檔存在</b>（WAV 不進版本控制）：要看檔案的檢查，沒有檔時照樣通過（寫明「沒有檔」）。
    /// </summary>
    public class MusicTheoryTests
    {
        static IEnumerable<string> PieceIds() => Music.All;

        static MusicScore ComposeOf(string id) => MusicPieces.Find(id).Compose();

        // ---- 曲子和說明書 ----

        [Test]
        public void Pieces_AreTheSixInTheBrief_WithTheirPlaylists()
        {
            CollectionAssert.AreEqual(Music.All, MusicPieces.All.Select(p => p.Id).ToArray(), "Music.All 和產生器的曲子一一對應");
            Assert.AreEqual(MusicPlaylist.Cafe, MusicBuilder.PlaylistOf(MusicPieces.Find(Music.CafeJazz1)));
            Assert.AreEqual(MusicPlaylist.Cafe, MusicBuilder.PlaylistOf(MusicPieces.Find(Music.CafeLofi1)));
            Assert.AreEqual(MusicPlaylist.Aquarium, MusicBuilder.PlaylistOf(MusicPieces.Find(Music.AquariumAurora1)));
            Assert.AreEqual(MusicPlaylist.Restaurant, MusicBuilder.PlaylistOf(MusicPieces.Find(Music.Restaurant1)));
            Assert.AreEqual(MusicPlaylist.Stroll, MusicBuilder.PlaylistOf(MusicPieces.Find(Music.Stroll1)));
            Assert.AreEqual(MusicPlaylist.Stroll, MusicBuilder.PlaylistOf(MusicPieces.Find(Music.Stroll2)));
        }

        [TestCaseSource(nameof(PieceIds))]
        public void Score_PassesTheTheoryChecks(string id)
        {
            MusicScore s = ComposeOf(id);
            TheoryReport r = MusicChecks.Check(s);
            Assert.IsTrue(r.Ok, $"{id}：\n" + string.Join("\n", r.Problems.Take(20)));
            Assert.Greater(r.PitchedNotes, 50, "不是空的");
            Assert.Less((double)r.FlaggedNotes / r.PitchedNotes, 0.15, "標記成經過音、趨近音的音不能太多（大部分要在和弦、音階裡）");
            Assert.IsNotEmpty(s.Form, "寫了曲式");
            Assert.IsNotEmpty(s.Progression, "寫了和弦進行");
            Assert.IsNotEmpty(s.Arrangement, "寫了編曲");
        }

        [TestCaseSource(nameof(PieceIds))]
        public void Score_HasAtLeastTwoDifferentSections_NotOneBarRepeated(string id)
        {
            MusicScore s = ComposeOf(id);
            var labels = s.Sections.Select(x => x.Label.TrimEnd('\'')).Distinct().ToList();
            Assert.GreaterOrEqual(labels.Count, 2, "至少有 A、B 兩種段落");
            // 每一段的和弦和音（相對段落開頭的位置）不能全部一樣：例如 A 和 B 的和弦不同
            var signatures = s.Sections.Select(sec =>
                string.Join(",", s.Chords.Where(c => c.Section == sec.Label).Select(c => c.Chord.Symbol))).Distinct().Count();
            Assert.GreaterOrEqual(signatures, 2, "各段的和弦進行不是同一個");
            // 不是同一個小節重複到底：小節的「和弦＋音高」組合至少有 8 種
            var bars = new HashSet<string>();
            for (int bar = 0; bar < s.Bars; bar++)
            {
                double from = s.BarBeat(bar), to = from + s.BeatsPerBar;
                string chord = string.Join(" ", s.Chords.Where(c => c.Beat < to && c.End > from).Select(c => c.Chord.Symbol));
                string notes = string.Join(" ", s.Parts.Where(p => !p.Percussion).SelectMany(p => p.Notes)
                    .Where(n => n.Beat >= from && n.Beat < to).OrderBy(n => n.Beat).Select(n => n.Midi));
                bars.Add(chord + "|" + notes);
            }
            Assert.GreaterOrEqual(bars.Count, 8, $"不同的小節只有 {bars.Count} 種");
        }

        [Test]
        public void Tempos_Lengths_AndSwing_MatchTheBrief()
        {
            var expect = new Dictionary<string, (double bpmMin, double bpmMax, double secMin, double secMax)>
            {
                { Music.CafeJazz1, (100, 120, 80, 100) },
                { Music.CafeLofi1, (70, 85, 72, 90) },
                { Music.AquariumAurora1, (40, 90, 110, 130) },
                { Music.Restaurant1, (100, 140, 80, 100) },
                { Music.Stroll1, (50, 90, 80, 100) },
                { Music.Stroll2, (50, 90, 80, 100) },
            };
            foreach (KeyValuePair<string, (double, double, double, double)> e in expect)
            {
                MusicScore s = ComposeOf(e.Key);
                (double bpmMin, double bpmMax, double secMin, double secMax) = e.Value;
                Assert.That(s.Bpm, Is.InRange(bpmMin, bpmMax), $"{e.Key} 的速度");
                double seconds = s.Seconds + (s.SeamlessLoop ? 0 : s.TailSeconds);
                Assert.That(seconds, Is.InRange(secMin, secMax), $"{e.Key} 的長度");
            }
            Assert.That(ComposeOf(Music.CafeJazz1).Swing, Is.InRange(0.60, 0.66), "爵士的搖擺約 60–66%");
            Assert.That(ComposeOf(Music.CafeLofi1).Swing, Is.InRange(0.54, 0.62), "LoFi 有一點搖擺");
            MusicScore aquarium = ComposeOf(Music.AquariumAurora1);
            Assert.IsTrue(aquarium.SeamlessLoop, "水族館是無縫循環");
            Assert.AreEqual(120.0, aquarium.Seconds, 0.01, "水族館剛好 120 秒（64 BPM × 32 小節）");
            Assert.IsFalse(aquarium.Parts.Any(p => p.Percussion), "水族館沒有鼓");
            foreach (string id in Music.All.Where(x => x != Music.AquariumAurora1)) Assert.IsFalse(ComposeOf(id).SeamlessLoop, id);
            foreach (string id in new[] { Music.Stroll1, Music.Stroll2 }) Assert.IsFalse(ComposeOf(id).Parts.Any(p => p.Percussion), $"{id}：不干擾，沒有鼓");
        }

        [TestCaseSource(nameof(PieceIds))]
        public void Ranges_BassStaysLow_MelodyAboveTheAccompaniment(string id)
        {
            MusicScore s = ComposeOf(id);
            foreach (MusicPart bass in s.Parts.Where(p => p.Kind == PartKind.Bass))
                Assert.LessOrEqual(bass.Notes.Max(n => n.Midi), MusicPitch.Parse("Eb3"), $"{bass.Label}：低音不會跑到高音區");
            foreach (MusicPart melody in s.Parts.Where(p => p.Kind == PartKind.Melody && p.Notes.Count > 0))
            {
                double mean = melody.Notes.Average(n => n.Midi);
                foreach (MusicPart comp in s.Parts.Where(p => (p.Kind == PartKind.Comp || p.Kind == PartKind.Guitar) && p.Notes.Count > 0))
                    Assert.Greater(mean, comp.Notes.Average(n => n.Midi), $"{melody.Label} 平均在 {comp.Label} 上面");
            }
        }

        // ---- 樂理的檢查本身抓得到錯 ----

        [Test]
        public void TheoryChecks_CatchWrongNotes_BassNotOnTheRoot_OutOfRange_Overlaps_AndCrowding()
        {
            var s = new MusicScore { Id = "【自動測試】錯的樂譜", Key = MusicKey.MajorKey("C"), Bpm = 100 };
            s.Section("A", "Cmaj7 | Dm7 G7");
            s.Section("B", "Am7 | Fmaj7");
            MusicPart melody = s.AddPart("m", "旋律", PartKind.Melody, "C4", "C6");
            MusicPart bass = s.AddPart("b", "低音", PartKind.Bass, "E1", "C3");
            MusicPart comp = s.AddPart("c", "和弦", PartKind.Comp, "C3", "C5");
            melody.Add(0, 1, MusicPitch.Parse("C#5"), 0.6);               // 不在 Cmaj7 的音階、沒有標記
            melody.Add(1, 1, MusicPitch.Parse("C#5"), 0.6, NoteRole.Approach); // 標記過：可以
            melody.Add(4, 1, MusicPitch.Parse("E6"), 0.6);                // 超出音域
            melody.Add(8, 2, MusicPitch.Parse("A4"), 0.6);
            melody.Add(9, 2, MusicPitch.Parse("A4"), 0.6);                // 和前一個同音重疊
            bass.Add(4, 2, MusicPitch.Parse("E2"), 0.6);                  // Dm7 換的那一拍，低音不是 D
            comp.Add(12, 1, MusicPitch.Parse("B3"), 0.5);                 // Fmaj7 上的 B：利地安的 #11，可以
            comp.Add(13, 1, MusicPitch.Parse("Bb3"), 0.5);                // Fmaj7 上的 Bb（大調的 4 度）：避免音
            for (int i = 0; i < 60; i++) comp.Add(i * 0.08, 0.04, MusicPitch.Parse("E4") + (i % 2) * 3, 0.5); // 擠成一團（每小節 30 個）
            TheoryReport r = MusicChecks.Check(s);
            string all = string.Join("\n", r.Problems);
            StringAssert.Contains("Db5（Cmaj7）：不在和弦音階裡", all);
            Assert.IsFalse(r.Problems.Any(p => p.Contains("第 1.25 小節 Db5")), "標記成趨近音的不算錯：\n" + all);
            StringAssert.Contains("超出音域", all);
            StringAssert.Contains("同音重疊", all);
            StringAssert.Contains("低音不是 D", all);
            StringAssert.Contains("Bb3（Fmaj7）：和弦裡是避免音", all);
            Assert.IsFalse(r.Problems.Any(p => p.Contains("B3（Fmaj7）")), "#11 不是避免音：\n" + all);
            StringAssert.Contains("每小節", all);
        }

        // ---- 和弦、配置、走路低音 ----

        [Test]
        public void Chords_ParseTonesScalesAndSlashBass()
        {
            MusicKey f = MusicKey.MajorKey("F");
            Chord fmaj9 = Chord.Parse("Fmaj9", f);
            CollectionAssert.AreEquivalent(new[] { 5, 9, 0, 4, 7 }, fmaj9.ChordClasses, "Fmaj9 = F A C E G");
            Chord d7b9 = Chord.Parse("D7b9", f);
            Assert.IsTrue(d7b9.InScale(MusicPitch.Class(MusicPitch.Parse("Eb4"))), "D7b9 有 b9（Eb）");
            Assert.IsTrue(d7b9.InScale(MusicPitch.Class(MusicPitch.Parse("Bb4"))), "D7b9（往 G 小調去）的音階是 b9 b13：有 Bb");
            Assert.IsFalse(d7b9.InScale(MusicPitch.Class(MusicPitch.Parse("B4"))), "沒有還原的 13 度");
            Chord slash = Chord.Parse("E/D", MusicKey.LydianKey("D"));
            Assert.AreEqual(2, slash.Bass, "E/D 的低音是 D");
            Assert.AreEqual(4, slash.Root);
            Chord am7 = Chord.Parse("Am7", f);
            Assert.IsFalse(am7.IsAvailable(MusicPitch.Class(MusicPitch.Parse("Bb4"))), "F 大調的 iii（弗里吉安）：b9 是避免音");
            Assert.IsTrue(Chord.Parse("C7b9", f).IsAvailable(MusicPitch.Class(MusicPitch.Parse("Ab4"))), "屬七的變化延伸音 b13 可以用");
            Assert.AreEqual(MusicPitch.Parse("A4"), 69);
            Assert.AreEqual(MusicPitch.Parse("Cb5"), MusicPitch.Parse("B4"));
            Assert.AreEqual(440.0, MusicPitch.Frequency(69), 1e-9);
        }

        [Test]
        public void RootlessVoicings_UseTheChordScale_AndMoveSmoothly()
        {
            MusicKey f = MusicKey.MajorKey("F");
            int[] am7 = Compose.Rootless(Chord.Parse("Am7", f), null, 50, 58, 72);
            Assert.IsFalse(am7.Any(m => MusicPitch.Class(m) == 11), "Am7（iii）不放還原的 B（9 度不在音階裡，改用 11 度）");
            int[] c7b9 = Compose.Rootless(Chord.Parse("C7b9", f), null, 50, 58, 72);
            Assert.IsTrue(c7b9.Any(m => MusicPitch.Class(m) == 8), "C7b9 的 13 度位置用 b13（Ab）");
            Assert.IsFalse(c7b9.Any(m => MusicPitch.Class(m) == 9), "不放還原的 A");
            // ii–V–I：聲部進行最短（每個聲部最多動 3 個半音）
            int[] gm9 = Compose.Rootless(Chord.Parse("Gm9", f), null, 50, 58, 72);
            int[] c13 = Compose.Rootless(Chord.Parse("C13", f), gm9, 50, 58, 72);
            int[] fmaj9 = Compose.Rootless(Chord.Parse("Fmaj9", f), c13, 50, 58, 72);
            for (int k = 0; k < 4; k++)
            {
                Assert.LessOrEqual(Math.Abs(gm9[k] - c13[k]), 3, $"Gm9 → C13 第 {k + 1} 個聲部");
                Assert.LessOrEqual(Math.Abs(c13[k] - fmaj9[k]), 3, $"C13 → Fmaj9 第 {k + 1} 個聲部");
            }
            // 最高音不超過上限（旋律）
            int[] low = Compose.Rootless(Chord.Parse("C7", f), null, 50, 58, 63);
            Assert.LessOrEqual(low.Max(), 63);
        }

        [Test]
        public void WalkingBass_RootOnTheChange_ApproachOnBeatFour_NoRepeatedNotes()
        {
            MusicScore s = ComposeOf(Music.CafeJazz1);
            MusicPart bass = s.Part("bass");
            var walking = bass.Notes.Where(n => n.Beat >= s.BarBeat(12) && n.Beat < s.BarBeat(38)).OrderBy(n => n.Beat).ToList();
            Assert.Greater(walking.Count, 90, "A' 之後每拍一個");
            int repeats = 0;
            for (int k = 1; k < walking.Count; k++) if (walking[k].Midi == walking[k - 1].Midi) repeats++;
            Assert.LessOrEqual(repeats, 2, "幾乎不連續重複同一個音");
            int leaps = 0;
            for (int k = 1; k < walking.Count; k++) if (Math.Abs(walking[k].Midi - walking[k - 1].Midi) > 7) leaps++;
            Assert.LessOrEqual(leaps, walking.Count / 10, "大跳很少（線條連貫）");
            foreach (MusicNote n in walking)
            {
                ChordSpan c = s.ChordAt(n.Beat + 1e-6);
                if (Math.Abs(c.Beat - n.Beat) < 1e-6) Assert.AreEqual(c.Chord.Bass, MusicPitch.Class(n.Midi), $"第 {n.Beat / 4 + 1:0.##} 小節換和弦的那一拍是根音");
            }
        }

        // ---- 在記憶體裡現場合成一小段 ----

        [TestCaseSource(nameof(PieceIds))]
        public void Excerpt_RendersTheSameTwice_IsStereo_AndHasNoNaNOrClipping(string id)
        {
            MusicPiece piece = MusicPieces.Find(id);
            MusicRender a = MusicRenderer.RenderExcerpt(piece, 4);
            MusicRender b = MusicRenderer.RenderExcerpt(piece, 4);
            Assert.AreEqual(a.Audio.Length, b.Audio.Length);
            CollectionAssert.AreEqual(Synth.ToPcm16(a.Audio.Interleave()), Synth.ToPcm16(b.Audio.Interleave()), "固定種子：跑兩次逐位元組相同");
            double peak = a.Audio.Peak();
            Assert.That(peak, Is.InRange(1e-3, Synth.DbToGain(-3.0)), "最大值在 -3 dBFS 以下、不是靜音");
            Assert.IsFalse(a.Audio.L.Any(double.IsNaN) || a.Audio.R.Any(double.IsNaN), "沒有 NaN");
            double corr = MusicMetrics.Correlation(a.Audio);
            Assert.That(corr, Is.InRange(0.05, 0.97), $"左右有立體感、也沒有反相（相關 {corr:F2}）");
        }

        [Test]
        public void LoopRendering_IsSeamless_OnAMiniLoop()
        {
            // 一個 4 小節的小循環（墊音、長音、玻璃、殘響、延遲都有）：環上畫的音、殘響、延遲、濾波器的接縫要接得起來
            var piece = new MusicPiece
            {
                Id = "【自動測試】小循環",
                Compose = () =>
                {
                    var s = new MusicScore { Id = "【自動測試】小循環", Key = MusicKey.LydianKey("D"), Bpm = 120, SeamlessLoop = true, TailSeconds = 0 };
                    s.Section("A", "Dmaj9 | E/D");
                    s.Section("B", "Bm9 | A69");
                    MusicPart pad = s.AddPart("pad", "墊音", PartKind.Pad, "D3", "D5");
                    MusicPart glass = s.AddPart("glass", "玻璃", PartKind.Bell, "E5", "A6");
                    MusicPart drone = s.AddPart("drone", "長音", PartKind.Drone, "D1", "A2");
                    pad.TimingJitter = 0;
                    drone.TimingJitter = 0;
                    int[] prev = null;
                    foreach (ChordSpan c in s.Chords)
                    {
                        prev = Compose.Rootless(c.Chord, prev, 54, 62, 71);
                        foreach (int m in prev) pad.Add(c.Beat, c.Length, m, 0.5);
                    }
                    glass.Add(14.5, 3, MusicPitch.Parse("F#6"), 0.6); // 跨過結尾，接回開頭
                    glass.Add(3, 3, MusicPitch.Parse("E6"), 0.5);
                    drone.Add(0, s.TotalBeats, MusicPitch.Parse("D2"), 0.5, NoteRole.Pedal);
                    return s;
                },
                Arrange = s => (new List<PartMix>
                {
                    new PartMix { PartId = "pad", Stereo = (n, r) => Instruments.Pad(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r, 4, 8, 0.5, 1.0, 4),
                        Gain = 0.5, ReverbSend = 0.4, Effects = (b, loop) => Dsp.SweepLowPass(b, 1500, 0.5, 1, 0, 0.6, loop) },
                    new PartMix { PartId = "glass", Mono = (n, r) => Instruments.Glass(MusicPitch.Frequency(n.Midi), n.Duration, n.Gain, r),
                        Gain = 0.3, PanSpread = 0.6, ReverbSend = 0.7, DelaySend = 0.3 },
                    new PartMix { PartId = "drone", Stereo = (n, r) => Instruments.Drone(MusicPitch.Frequency(n.Midi), s.Seconds, n.Gain, r, 2), Gain = 0.2 },
                }, new MixSettings { ReverbRt60 = 3, DelaySeconds = 0.5, DelayFeedback = 0.4 }),
            };
            MusicRender r1 = MusicRenderer.Render(piece);
            float[] samples = Array.ConvertAll(r1.Audio.Interleave(), x => (float)x);
            SoundMetrics m = SoundMetrics.Measure(samples, 2, Synth.SampleRate);
            Assert.AreEqual(8.0, m.Seconds, 1e-3, "長度剛好是 4 小節");
            Assert.IsTrue(m.SeamOk, $"接縫：差 {m.SeamJump:E2}（上限 {SoundMetrics.SeamFactor * m.DiffRms:E2}）、斜率差 {m.SeamSlope:E2}（上限 {SoundMetrics.SeamFactor * m.SecondDiffRms:E2}）");
            Assert.Less(Math.Abs(m.SeamLevelDb), 3.0, "接縫前後的音量差不多");
        }

        // ---- 曲目表、產生器、檔案（有檔的時候） ----

        [Test]
        public void MusicLibrary_ValidatesWithOrWithoutTheWavs_AndTheSoundBankLinksIt()
        {
            var library = AssetDatabase.LoadAssetAtPath<MusicLibrary>(MusicBuilder.LibraryPath);
            Assert.IsNotNull(library, "有曲目表（Assets/Homebound/Content/Audio/MusicLibrary.asset）");
            Assert.IsEmpty(library.Validate(), string.Join("\n", library.Validate()));
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBuilder.BankPath);
            Assert.AreSame(library, bank.music, "聲音表接上了曲目表");
            foreach (MusicTrack t in library.tracks)
            {
                Assert.That(t.volume, Is.InRange(0.2f, 0.7f), $"{t.id}：音量保守");
                Assert.AreEqual(MusicBuilder.PlaylistOf(MusicPieces.Find(t.id)), t.playlist, t.id);
                Assert.AreEqual(t.id == Music.AquariumAurora1, t.seamlessLoop, $"{t.id}：只有水族館是無縫循環");
                StringAssert.Contains("BPM", t.note, "寫了調、速度、曲式");
            }
            // 沒有檔是正常的（WAV 不進版本控制）：Validate 不把它當問題，遊戲會跳過
            var empty = ScriptableObject.CreateInstance<MusicLibrary>();
            foreach (string id in Music.All) empty.tracks.Add(new MusicTrack { id = id, playlist = MusicPlaylist.Stroll, seamlessLoop = false });
            empty.tracks[2].playlist = MusicPlaylist.Aquarium;
            Assert.IsEmpty(empty.Validate(), "沒有檔不算問題");
            Assert.AreEqual(Music.All.Length, empty.MissingClips().Count);
            UnityEngine.Object.DestroyImmediate(empty);
        }

        [Test]
        public void Builder_GuidsComeFromTheIds_ImportIsVorbis_NotForcedMono()
        {
            Assert.AreEqual(MusicBuilder.GuidFor(Music.CafeJazz1), MusicBuilder.GuidFor(Music.CafeJazz1));
            Assert.AreNotEqual(MusicBuilder.GuidFor(Music.CafeJazz1), MusicBuilder.GuidFor(Music.CafeLofi1));
            Assert.AreEqual(32, MusicBuilder.GuidFor(Music.Stroll1).Length);
            int checkedFiles = 0;
            foreach (string id in Music.All)
            {
                string path = MusicBuilder.ClipPath(id);
                string meta = Path.Combine(Path.GetDirectoryName(Application.dataPath), path + ".meta");
                if (File.Exists(meta)) StringAssert.Contains("guid: " + MusicBuilder.GuidFor(id), File.ReadAllText(meta), $"{id} 的 .meta 用 id 算出來的 GUID（重新產生時引用接得上）");
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;
                checkedFiles++;
                AudioImporterSampleSettings st = importer.defaultSampleSettings;
                Assert.AreEqual(AudioCompressionFormat.Vorbis, st.compressionFormat, id);
                Assert.AreEqual(MusicBuilder.LoadTypeFor(id == Music.AquariumAurora1), st.loadType, id);
                Assert.IsFalse(importer.forceToMono, $"{id}：不強制單聲道");
            }
            if (checkedFiles == 0) Assert.Pass("沒有音樂的 WAV（還沒產生）：只檢查了 GUID 的算法");
        }

        [Test]
        public void Files_WhenGenerated_AreWithinLimits_LoudnessMatched_AndTheLoopIsSeamless()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            var rms = new List<double>();
            foreach (string id in Music.All)
            {
                string full = Path.Combine(root, MusicBuilder.ClipPath(id));
                if (!File.Exists(full)) continue;
                float[] data = WavFile.Decode(File.ReadAllBytes(full), out int ch, out int rate);
                Assert.AreEqual(2, ch, $"{id}：立體聲");
                Assert.AreEqual(44100, rate);
                SoundMetrics m = SoundMetrics.Measure(data, ch, rate);
                Assert.IsEmpty(m.Problems(id == Music.AquariumAurora1), $"{id}：" + string.Join("；", m.Problems(id == Music.AquariumAurora1)));
                rms.Add(m.RmsDb);
            }
            if (rms.Count == 0) Assert.Pass("沒有音樂的 WAV（還沒產生）");
            Assert.LessOrEqual(rms.Max() - rms.Min(), 2.0, $"各首的平均音量差不超過 2 dB（{string.Join("、", rms.Select(x => x.ToString("F2")))}）");
        }

        [Test]
        public void PlaylistFor_TheLocationTable()
        {
            Assert.AreEqual(MusicPlaylist.Cafe, Music.PlaylistFor("cafe"));
            Assert.AreEqual(MusicPlaylist.Aquarium, Music.PlaylistFor("aquarium"));
            Assert.AreEqual(MusicPlaylist.Restaurant, Music.PlaylistFor("restaurant"));
            foreach (string quiet in new[] { "cinema", "depot_car", "apartment_elevator_stuck" })
                Assert.AreEqual(MusicPlaylist.None, Music.PlaylistFor(quiet), $"{quiet} 不放音樂");
            foreach (string other in new[] { "station_platform", "train_car", "home_street", "apartment_elevator", "his_room", "park", "某個新地點" })
                Assert.AreEqual(MusicPlaylist.Stroll, Music.PlaylistFor(other), $"{other} 放散步");
            // 第四輪：海邊（海浪本身就是音樂）、有「場景裡的音樂」的百貨、遊樂園、電玩場所不放；山上的步道放散步、壓低 6 dB
            foreach (string quiet in new[] { "beach", "department_store", "amusement_park", "arcade" })
                Assert.AreEqual(MusicPlaylist.None, Music.PlaylistFor(quiet), $"{quiet} 不放遊戲的背景音樂");
            Assert.AreEqual(MusicPlaylist.Stroll, Music.PlaylistFor("hill_trail"));
            Assert.AreEqual(-6f, Music.PlaceDuckDb("hill_trail"), 1e-4f);
            Assert.AreEqual(0f, Music.PlaceDuckDb("cafe"), 1e-4f, "其他地方不壓");
        }
    }
}
