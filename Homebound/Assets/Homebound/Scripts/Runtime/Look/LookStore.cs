using System;
using System.IO;
using System.Text;
using UnityEngine;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 造型的小檔：放在存檔旁邊（<see cref="SaveSlot.FilePath"/> 去掉副檔名加 <see cref="LookSpec.FileSuffix"/>，例如 save_slot1.look.json）。
    /// <list type="bullet">
    /// <item><b>跟著存檔的路徑走</b>：測試、工具把 <see cref="SaveSlot.PathOverride"/> 指到暫存檔時，它也跟著到同一個資料夾；不會寫到存檔資料夾以外的地方。</item>
    /// <item><b>測試模式</b>（<see cref="GameSettings.TestMode"/>）而且存檔路徑沒有換掉時：不讀也不寫（只在記憶體裡），使用者真正的那一份完全不碰。</item>
    /// <item>先寫暫存檔再換掉，寫到一半當掉也不會留下壞掉的檔；讀不懂時當作空的（不會當掉），而且<b>不會覆寫</b>它，直到玩家按「套用」。</item>
    /// </list>
    /// 之後交辦的人會把 <see cref="LookBook"/> 併進存檔（<see cref="LookBook.ToJson"/>／<see cref="LookBook.FromJson"/>）。
    /// </summary>
    public static class LookStore
    {
        /// <summary>小檔的位置（跟著存檔的路徑）。</summary>
        public static string FilePath
        {
            get
            {
                string save = SaveSlot.FilePath;
                string folder = Path.GetDirectoryName(save) ?? string.Empty;
                return Path.Combine(folder, Path.GetFileNameWithoutExtension(save) + LookSpec.FileSuffix);
            }
        }

        /// <summary>這次會不會讀寫檔案：平常會；測試模式時只有存檔的路徑換掉了才會（暫存檔）。</summary>
        public static bool UsesFile => !GameSettings.TestMode || !string.IsNullOrEmpty(SaveSlot.PathOverride);

        /// <summary>最近一次讀檔遇到的問題（沒有是空字串）。</summary>
        public static string LastProblem { get; private set; } = string.Empty;

        /// <summary>真的寫了幾次檔（測試用：測試模式沒換存檔路徑時，衣櫃、造型怎麼改都不能增加）。</summary>
        public static int FileWrites { get; private set; }

        /// <summary>讀小檔；沒有檔、測試模式、讀不懂時回傳空的造型（原因在 <see cref="LastProblem"/>）。</summary>
        public static LookBook Load()
        {
            LastProblem = string.Empty;
            if (!UsesFile) return new LookBook();
            string path = FilePath;
            try
            {
                if (!File.Exists(path)) return new LookBook();
                return LookBook.FromJson(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                LastProblem = "造型的檔讀不懂，先用原本的樣子（按「套用」時才會覆寫）：" + e.Message;
                Debug.LogWarning("[造型] " + LastProblem);
                return new LookBook();
            }
        }

        /// <summary>存小檔。測試模式而且存檔路徑沒有換掉時不寫，回傳 true。寫不了回傳 false，原因在 why。</summary>
        public static bool Save(LookBook book, out string why)
        {
            why = null;
            if (!UsesFile) return true;
            string path = FilePath;
            string temp = path + ".tmp";
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                book.format = LookBook.FormatName;
                book.version = LookBook.CurrentVersion;
                File.WriteAllText(temp, book.ToJson(), new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                FileWrites++;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                try
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                catch (Exception) { }
                why = "造型存不了：" + e.Message;
                Debug.LogWarning("[造型] " + why);
                return false;
            }
        }
    }
}
