using System;
using System.IO;
using System.Text;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 16 位元 PCM 的 WAV 檔（RIFF）：自己寫檔頭，不用外部的函式庫。只寫最基本的 "fmt " 和 "data" 兩個區塊，
    /// 沒有時間戳記之類會變的欄位，所以同樣的取樣永遠寫出同樣的位元組。
    /// </summary>
    public static class WavFile
    {
        public static byte[] Encode(short[] samples, int channels, int sampleRate)
        {
            int dataBytes = samples.Length * 2;
            using (var stream = new MemoryStream(44 + dataBytes))
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + dataBytes);
                w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);                                 // fmt 區塊的大小
                w.Write((short)1);                           // PCM
                w.Write((short)channels);
                w.Write(sampleRate);
                w.Write(sampleRate * channels * 2);          // 每秒的位元組數
                w.Write((short)(channels * 2));              // 每個取樣框的位元組數
                w.Write((short)16);                          // 位元深度
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(dataBytes);
                foreach (short s in samples) w.Write(s);     // 小端序（BinaryWriter 一律小端序）
                w.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>讀 16 位元 PCM 的 WAV（自己寫的這種；其他格式丟出例外）。回傳交錯的取樣（-1…1）。</summary>
        public static float[] Decode(byte[] bytes, out int channels, out int sampleRate)
        {
            channels = 0;
            sampleRate = 0;
            using (var stream = new MemoryStream(bytes))
            using (var r = new BinaryReader(stream))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "RIFF") throw new InvalidDataException("不是 RIFF");
                r.ReadInt32();
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "WAVE") throw new InvalidDataException("不是 WAVE");
                int bits = 0;
                while (stream.Position + 8 <= stream.Length)
                {
                    string chunk = Encoding.ASCII.GetString(r.ReadBytes(4));
                    int size = r.ReadInt32();
                    if (chunk == "fmt ")
                    {
                        short format = r.ReadInt16();
                        channels = r.ReadInt16();
                        sampleRate = r.ReadInt32();
                        r.ReadInt32();
                        r.ReadInt16();
                        bits = r.ReadInt16();
                        if (format != 1 || bits != 16) throw new InvalidDataException("只支援 16 位元 PCM");
                        if (size > 16) r.ReadBytes(size - 16);
                    }
                    else if (chunk == "data")
                    {
                        int count = size / 2;
                        var result = new float[count];
                        for (int i = 0; i < count; i++) result[i] = r.ReadInt16() / 32768f;
                        return result;
                    }
                    else r.ReadBytes(size);
                }
            }
            throw new InvalidDataException("找不到 data 區塊");
        }
    }
}
