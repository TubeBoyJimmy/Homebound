using System.IO;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Save
{
    /// <summary>
    /// 存檔的位置與讀寫（DESIGN.md §4.5）：`Application.persistentDataPath/save_slot1.json`，JSON 格式（<see cref="JsonSaveSerializer"/>）。
    /// 只在一天結束時、沒有事件進行中才存（通勤流程呼叫）；按 Play 不會自動讀檔，要在通勤場景一開始選「繼續」。
    /// 測試把 <see cref="PathOverride"/> 指到暫存資料夾，不碰真正的存檔。
    /// </summary>
    public static class SaveSlot
    {
        public const string FileName = "save_slot1.json";

        /// <summary>測試用：設定之後讀寫這個路徑。每次進 Play Mode 會清掉（專案關掉了重新載入程式，靜態欄位會留著）。</summary>
        public static string PathOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOverride()
        {
            PathOverride = null;
        }

        public static string FilePath => !string.IsNullOrEmpty(PathOverride) ? PathOverride : Path.Combine(Application.persistentDataPath, FileName);

        public static bool Exists => File.Exists(FilePath);

        public static void Write(SaveData data)
        {
            string text = new JsonSaveSerializer().Serialize(data);
            string path = FilePath;
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            // 先寫到暫存檔再換名字，寫到一半當機也不會弄壞原本的存檔
            string temp = path + ".tmp";
            File.WriteAllText(temp, text);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        /// <summary>讀存檔；沒有存檔或讀不懂時回傳 null，原因寫在 error。</summary>
        public static SaveData Read(out string error)
        {
            error = null;
            if (!Exists)
            {
                error = "沒有存檔";
                return null;
            }
            try
            {
                return new JsonSaveSerializer().Deserialize(File.ReadAllText(FilePath));
            }
            catch (System.Exception e)
            {
                error = "存檔讀不懂：" + e.Message;
                return null;
            }
        }
    }
}
