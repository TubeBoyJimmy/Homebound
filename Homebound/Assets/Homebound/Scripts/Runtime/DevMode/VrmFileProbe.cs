using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 載入前先看一眼檔案（只讀檔頭和 glTF 的 JSON 區塊，不讀貼圖）：不存在、空的、太大、不是 glTF 二進位格式、不完整、
    /// 不是 VRM 的檔，都在這裡擋下來，回一句白話的說明；通過了才交給 UniVRM 載入（載入時壞掉的檔另外處理）。
    /// <para>格式：VRM 是 GLB（glTF 2.0 二進位）：12 位元組的檔頭（"glTF"、版本 2、總長度），接著第一個區塊是 JSON。
    /// VRM 1.0 的 JSON 有 <c>VRMC_vrm</c> 擴充，VRM 0.x 有 <c>VRM</c> 擴充。</para>
    /// </summary>
    public static class VrmFileProbe
    {
        public enum Kind
        {
            Ok,
            Missing,
            WrongExtension,
            Empty,
            TooLarge,
            NotGlb,
            Truncated,
            NotVrm,
            Unreadable,
            Corrupt,
        }

        public struct Result
        {
            public Kind Kind;
            /// <summary>給使用者看的一句話（Ok 時是空字串）。</summary>
            public string Message;
            public long Size;
            /// <summary>「VRM 1.0」或「VRM 0.x」（看 JSON 的擴充判斷；Ok 時才有）。</summary>
            public string VrmVersion;

            public bool Ok => Kind == Kind.Ok;
        }

        const uint GlbMagic = 0x46546C67;   // "glTF"
        const uint JsonChunkType = 0x4E4F534A; // "JSON"

        static readonly Regex ExtensionsUsed = new Regex("\"extensionsUsed\"\\s*:\\s*\\[(?<list>[^\\]]*)\\]", RegexOptions.Singleline);
        static readonly Regex Vrm1Key = new Regex("\"VRMC_vrm\"", RegexOptions.None);
        static readonly Regex Vrm0Key = new Regex("\"VRM\"\\s*:", RegexOptions.None);

        /// <summary>看這個檔能不能交給 UniVRM 載入；maxBytes 是大小的上限（<see cref="DevModeSpec.MaxModelBytes"/>）。</summary>
        public static Result Check(string path, long maxBytes)
        {
            var result = new Result { Kind = Kind.Ok, Message = string.Empty };
            if (string.IsNullOrWhiteSpace(path)) return Fail(result, Kind.Missing, "沒有選檔");
            FileInfo info;
            try
            {
                info = new FileInfo(path);
                if (!info.Exists) return Fail(result, Kind.Missing, "找不到這個檔（可能被移動或刪掉了）");
                result.Size = info.Length;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return Fail(result, Kind.Unreadable, "讀不到這個檔：" + ShortReason(e));
            }
            if (!string.Equals(info.Extension, ".vrm", StringComparison.OrdinalIgnoreCase))
                return Fail(result, Kind.WrongExtension, "只能選 .vrm 檔");
            if (info.Length == 0) return Fail(result, Kind.Empty, "這個檔是空的（0 位元組）");
            if (info.Length > maxBytes)
                return Fail(result, Kind.TooLarge,
                    $"檔案太大（{info.Length / (1024d * 1024d):F0} MB，上限 {maxBytes / (1024 * 1024)} MB）：這麼大的模型在遊戲裡會很吃記憶體，先不載入");

            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new BinaryReader(stream))
                {
                    if (stream.Length < 12 || reader.ReadUInt32() != GlbMagic)
                        return Fail(result, Kind.NotGlb, "這不是 VRM 檔（VRM 是 glTF 二進位格式，這個檔的開頭不對）");
                    uint version = reader.ReadUInt32();
                    uint declared = reader.ReadUInt32();
                    if (version != 2) return Fail(result, Kind.NotGlb, $"這不是 VRM 檔（glTF 的版本是 {version}，VRM 要 2）");
                    if (declared > stream.Length)
                        return Fail(result, Kind.Truncated, "檔案不完整（檔頭寫的大小比實際的檔大，可能是下載或複製到一半）");
                    if (stream.Length < 20) return Fail(result, Kind.Truncated, "檔案不完整（沒有 JSON 區塊）");
                    uint chunkLength = reader.ReadUInt32();
                    uint chunkType = reader.ReadUInt32();
                    if (chunkType != JsonChunkType) return Fail(result, Kind.Corrupt, "檔案壞掉了（第一個區塊不是 glTF 的 JSON）");
                    if (chunkLength == 0 || chunkLength > DevModeSpec.MaxJsonChunkBytes || 20L + chunkLength > stream.Length)
                        return Fail(result, Kind.Truncated, "檔案不完整（glTF 的 JSON 區塊被截斷了）");
                    byte[] json = reader.ReadBytes((int)chunkLength);
                    if (json.Length != chunkLength) return Fail(result, Kind.Truncated, "檔案不完整（glTF 的 JSON 區塊被截斷了）");
                    string text;
                    try
                    {
                        text = new UTF8Encoding(false, true).GetString(json);
                    }
                    catch (DecoderFallbackException)
                    {
                        return Fail(result, Kind.Corrupt, "檔案壞掉了（glTF 的 JSON 區塊不是正確的文字）");
                    }
                    string version1or0 = DetectVrmVersion(text);
                    if (version1or0 == null)
                        return Fail(result, Kind.NotVrm, "這是一般的 glTF／GLB 模型，不是 VRM（沒有 VRM 的設定：沒有人形骨架的對應和授權資訊）");
                    result.VrmVersion = version1or0;
                    return result;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return Fail(result, Kind.Unreadable, "讀不到這個檔：" + ShortReason(e));
            }
        }

        /// <summary>從 glTF 的 JSON 判斷 VRM 的版本：「VRM 1.0」、「VRM 0.x」，不是 VRM 時回傳 null。</summary>
        public static string DetectVrmVersion(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            Match used = ExtensionsUsed.Match(json);
            if (used.Success)
            {
                string list = used.Groups["list"].Value;
                if (list.Contains("\"VRMC_vrm\"")) return "VRM 1.0";
                if (list.Contains("\"VRM\"")) return "VRM 0.x";
            }
            // 有的匯出工具沒有寫 extensionsUsed：直接找擴充的名稱
            if (Vrm1Key.IsMatch(json)) return "VRM 1.0";
            if (Vrm0Key.IsMatch(json)) return "VRM 0.x";
            return null;
        }

        /// <summary>例外的簡短原因（白話）。</summary>
        public static string ShortReason(Exception e)
        {
            switch (e)
            {
                case UnauthorizedAccessException _: return "沒有權限";
                case PathTooLongException _: return "路徑太長";
                case DirectoryNotFoundException _: return "找不到資料夾";
                case FileNotFoundException _: return "找不到檔案";
                case IOException io when io.HResult == unchecked((int)0x80070020): return "檔案正被別的程式使用";
                default: return e.Message;
            }
        }

        static Result Fail(Result result, Kind kind, string message)
        {
            result.Kind = kind;
            result.Message = message;
            return result;
        }
    }
}
