using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 存檔內容（DESIGN.md §4.5）。只放純 C# 資料：公開欄位、List，不用 Dictionary，
    /// 讓 Runtime 能直接用 Unity 的 JsonUtility 讀寫。
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public int seed;
        public int day;
        public int minuteOfDay;
        public List<RelationshipState> relationships = new List<RelationshipState>();
        public List<EventFireRecord> firedEvents = new List<EventFireRecord>();
    }

    /// <summary>存檔的序列化介面。Core 只定義介面，實作在 Runtime（JsonUtility）。</summary>
    public interface ISaveSerializer
    {
        string Serialize(SaveData data);
        SaveData Deserialize(string text);
    }

    /// <summary>把舊版本的存檔升級成目前版本。</summary>
    public static class SaveMigrator
    {
        public static SaveData Upgrade(SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.version < 1) throw new NotSupportedException($"無法辨識的存檔版本：{data.version}");
            if (data.version > SaveData.CurrentVersion)
                throw new NotSupportedException($"存檔版本 {data.version} 比遊戲支援的 {SaveData.CurrentVersion} 新");

            // 之後改格式時，在這裡一版一版往上升級，例如：
            // if (data.version == 1) { ...搬移欄位...; data.version = 2; }

            if (data.relationships == null) data.relationships = new List<RelationshipState>();
            foreach (var r in data.relationships)
                if (r != null && r.flags == null) r.flags = new List<string>();
            if (data.firedEvents == null) data.firedEvents = new List<EventFireRecord>();
            return data;
        }
    }
}
