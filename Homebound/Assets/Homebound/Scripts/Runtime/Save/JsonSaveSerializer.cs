using System;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Save
{
    /// <summary>
    /// 用 Unity 內建的 JsonUtility 讀寫存檔（DESIGN.md §4.3、§4.5）。
    /// 讀檔時會先經過 SaveMigrator，把舊版本存檔升級成目前版本。
    /// </summary>
    public sealed class JsonSaveSerializer : ISaveSerializer
    {
        readonly bool _prettyPrint;

        public JsonSaveSerializer(bool prettyPrint = true)
        {
            _prettyPrint = prettyPrint;
        }

        public string Serialize(SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            return JsonUtility.ToJson(data, _prettyPrint);
        }

        public SaveData Deserialize(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("存檔內容是空的", nameof(text));
            SaveData data = JsonUtility.FromJson<SaveData>(text);
            return SaveMigrator.Upgrade(data);
        }
    }
}
