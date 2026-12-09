using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Homebound.Runtime.Audio;
using Debug = UnityEngine.Debug;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 背景音樂的產生器：把 <see cref="MusicPieces"/> 的每一首（樂譜＋編曲）算成立體聲 44.1 kHz 16 位元的 WAV，
    /// 存到 <see cref="GeneratedFolder"/>，設定匯入方式，更新曲目表（<see cref="LibraryPath"/>）並接到聲音表。
    /// 選單：Homebound → 聲音 → 重新產生音樂；命令列：<c>-executeMethod Homebound.Editor.Audio.MusicBuilder.BuildAll</c>。
    /// <list type="bullet">
    /// <item>固定的亂數種子：重跑出來的檔案逐位元組相同；內容沒變的檔不重寫。</item>
    /// <item><b>WAV 不進版本控制</b>（一分鐘約 10 MB；專案根目錄的 .gitignore 有一行）。.meta 要進版本控制，而且 GUID 是由曲子的 id 算出來的
    /// （<see cref="GuidFor"/>）：還沒有 .meta 時這裡先寫一個只有 GUID 的 .meta 再匯入，所以在新的電腦上重新產生，曲目表的引用照樣接得上。</item>
    /// <item>匯入：Vorbis（品質 <see cref="VorbisQuality"/>）、不強制單聲道；一般的曲子 Streaming（不佔記憶體），無縫循環的曲子 Compressed In Memory
    /// （循環的接縫在記憶體裡解碼比較穩）。</item>
    /// <item>曲目表：每一首一筆。已經有的那一筆，音量保留（在 Inspector 調過的不會被蓋掉）；檔案、播放清單、循環、長度、說明照產生器。</item>
    /// </list>
    /// </summary>
    public static class MusicBuilder
    {
        public const string GeneratedFolder = "Assets/Homebound/Audio/Music/Generated";
        public const string LibraryPath = SoundBuilder.BankFolder + "/MusicLibrary.asset";
        public const float VorbisQuality = 0.7f;

        [MenuItem("Homebound/聲音/重新產生音樂")]
        static void BuildFromMenu()
        {
            Debug.Log("[音樂] " + BuildAll());
        }

        public static string ClipPath(string id) => $"{GeneratedFolder}/{id}.wav";

        /// <summary>曲子的 .meta 用的 GUID：由 id 算出來（MD5），每台電腦都一樣。</summary>
        public static string GuidFor(string id)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes("homebound.music." + id));
                var sb = new StringBuilder(32);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>播放清單的名稱（產生器的 MusicPiece.Playlist）→ 遊戲的列舉。</summary>
        public static MusicPlaylist PlaylistOf(MusicPiece piece)
        {
            switch (piece.Playlist)
            {
                case "cafe": return MusicPlaylist.Cafe;
                case "aquarium": return MusicPlaylist.Aquarium;
                case "restaurant": return MusicPlaylist.Restaurant;
                default: return MusicPlaylist.Stroll;
            }
        }

        /// <summary>算出一首的 WAV 位元組（一首要幾秒）。</summary>
        public static byte[] Encode(MusicPiece piece, out MusicRender render)
        {
            render = MusicRenderer.Render(piece);
            return WavFile.Encode(Synth.ToPcm16(render.Audio.Interleave()), 2, Synth.SampleRate);
        }

        /// <summary>重新產生全部：寫檔、匯入設定、曲目表、接到聲音表。回傳一段摘要（含花了多久）。</summary>
        public static string BuildAll()
        {
            var watch = Stopwatch.StartNew();
            var report = new StringBuilder();
            EnsureFolder(GeneratedFolder);
            EnsureFolder(SoundBuilder.BankFolder);
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            int written = 0, same = 0;
            long bytesTotal = 0;
            var rendered = new Dictionary<string, MusicRender>();
            foreach (MusicPiece piece in MusicPieces.All)
            {
                string path = ClipPath(piece.Id);
                string full = Path.Combine(projectRoot, path);
                byte[] bytes = Encode(piece, out MusicRender render);
                rendered[piece.Id] = render;
                bytesTotal += bytes.Length;
                // 還沒有 .meta：先寫一個只有 GUID 的（由 id 算出來），匯入時 Unity 會補上其他的欄位
                string meta = full + ".meta";
                if (!File.Exists(meta)) File.WriteAllText(meta, $"fileFormatVersion: 2\nguid: {GuidFor(piece.Id)}\n");
                if (File.Exists(full) && File.ReadAllBytes(full).SequenceEqual(bytes)) same++;
                else
                {
                    File.WriteAllBytes(full, bytes);
                    written++;
                }
                render.Audio = null; // 放掉取樣（記憶體）
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            int reimported = 0;
            foreach (MusicPiece piece in MusicPieces.All)
                if (ApplyImportSettings(ClipPath(piece.Id), rendered[piece.Id].Score.SeamlessLoop)) reimported++;
            report.Append($"寫了 {written} 首、{same} 首沒變（WAV 共 {bytesTotal / 1048576.0:F1} MB）；重新設定匯入 {reimported} 首。");

            MusicLibrary library = UpdateLibrary(rendered, report);
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBuilder.BankPath);
            if (bank != null && bank.music != library)
            {
                bank.music = library;
                EditorUtility.SetDirty(bank);
                report.Append(" 聲音表接上了曲目表。");
            }
            else if (bank == null) report.Append(" 找不到聲音表（先跑「重新產生全部」）。");
            AssetDatabase.SaveAssets();
            List<string> problems = library.Validate();
            List<string> missing = library.MissingClips();
            report.Append(problems.Count == 0 ? " 曲目表檢查沒有問題。" : " 曲目表的問題：" + string.Join("；", problems));
            if (missing.Count > 0) report.Append(" 沒有檔的曲子：" + string.Join("、", missing));
            report.Append($" 花了 {watch.Elapsed.TotalSeconds:F1} 秒。");
            return report.ToString();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>這一首該用的載入方式：無縫循環 Compressed In Memory，其他 Streaming。</summary>
        public static AudioClipLoadType LoadTypeFor(bool seamlessLoop) => seamlessLoop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.Streaming;

        static bool ApplyImportSettings(string path, bool seamlessLoop)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new InvalidOperationException($"{path} 沒有匯入成聲音");
            AudioImporterSampleSettings wanted = importer.defaultSampleSettings;
            wanted.loadType = LoadTypeFor(seamlessLoop);
            wanted.compressionFormat = AudioCompressionFormat.Vorbis;
            wanted.quality = VorbisQuality;
            wanted.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            wanted.preloadAudioData = seamlessLoop;
            AudioImporterSampleSettings now = importer.defaultSampleSettings;
            var serialized = new SerializedObject(importer);
            SerializedProperty normalize = serialized.FindProperty("m_Normalize");
            bool normalizeOn = normalize != null && normalize.boolValue;
            bool changed = now.loadType != wanted.loadType || now.compressionFormat != wanted.compressionFormat
                || Math.Abs(now.quality - wanted.quality) > 1e-4f || now.sampleRateSetting != wanted.sampleRateSetting
                || now.preloadAudioData != wanted.preloadAudioData || importer.forceToMono || importer.loadInBackground || normalizeOn;
            if (!changed) return false;
            if (normalizeOn)
            {
                normalize.boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            importer.defaultSampleSettings = wanted;
            importer.forceToMono = false;
            importer.loadInBackground = false;
            importer.SaveAndReimport();
            return true;
        }

        /// <summary>建立或更新曲目表：照 <see cref="Music.All"/> 的順序每一首一筆，不認得的舊條目拿掉；已經有的音量保留。</summary>
        static MusicLibrary UpdateLibrary(Dictionary<string, MusicRender> rendered, StringBuilder report)
        {
            var library = AssetDatabase.LoadAssetAtPath<MusicLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<MusicLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
                report.Append(" 建了新的曲目表。");
            }
            var old = library.tracks.Where(t => t != null && !string.IsNullOrEmpty(t.id)).GroupBy(t => t.id).ToDictionary(g => g.Key, g => g.First());
            var tracks = new List<MusicTrack>();
            foreach (string id in Music.All)
            {
                MusicPiece piece = MusicPieces.Find(id);
                if (piece == null)
                {
                    report.Append($" 沒有「{id}」的作曲函式！");
                    continue;
                }
                MusicScore score = rendered.TryGetValue(id, out MusicRender r) ? r.Score : null;
                if (!old.TryGetValue(id, out MusicTrack track)) track = new MusicTrack { id = id, volume = (float)piece.Volume };
                track.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath(id));
                track.playlist = PlaylistOf(piece);
                track.seamlessLoop = score != null && score.SeamlessLoop;
                track.seconds = track.clip != null ? track.clip.length : score != null ? (float)(score.Seconds + (score.SeamlessLoop ? 0 : score.TailSeconds)) : 0f;
                track.note = score != null ? Describe(piece, score) : piece.Title;
                tracks.Add(track);
            }
            library.tracks = tracks;
            EditorUtility.SetDirty(library);
            return library;
        }

        /// <summary>給人看的說明：曲名、調、速度、曲式、和弦進行、編曲。</summary>
        public static string Describe(MusicPiece piece, MusicScore s)
        {
            return $"{piece.Title}：{s.Key}、{s.Bpm} BPM{(s.Swing > 0.505 ? $"、搖擺 {s.Swing * 100:0}%" : "")}、{s.Bars} 小節。曲式：{s.Form}。和弦：{s.Progression}。編曲：{s.Arrangement}";
        }
    }
}
