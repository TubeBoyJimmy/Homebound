using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Homebound.Core;
using Homebound.Runtime.Content;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Save;

namespace Homebound.Runtime.Menu
{
    /// <summary>從標題進遊戲的方式：通勤（開始或繼續）、參觀（場景選擇）。</summary>
    public enum LaunchMode
    {
        Commute,
        Tour,
    }

    /// <summary>這一場是怎麼開始的（標題記下來，GameRoot 開機時讀）。</summary>
    public sealed class LaunchRequest
    {
        public LaunchMode Mode;
        /// <summary>參觀：從哪個地點開始（地點 id）。</summary>
        public string LocationId;
        /// <summary>通勤：新的遊戲（不是讀存檔）。</summary>
        public bool NewGame;
        /// <summary>參觀咖啡廳：吧台開放（可以直接練習沖咖啡）。</summary>
        public bool OpenBar;

        public bool IsTour => Mode == LaunchMode.Tour;

        /// <summary>GameRoot 開機時用：照這一場的方式決定開機的模式和地點（GameRoot 只加一行呼叫）。</summary>
        public void ApplyTo(ref GameStartMode startMode, ref LocationDefinition startLocation, ContentLibrary content)
        {
            if (Mode == LaunchMode.Commute)
            {
                startMode = GameStartMode.Commute;
                return;
            }
            // 參觀模式＝沙盒，從選的地點開始；地點的規則照現有的開機流程（Private 地點她不在場、沒有乘客）
            startMode = GameStartMode.Sandbox;
            LocationDefinition definition = content != null ? content.FindLocation(LocationId) : null;
            if (definition != null) startLocation = definition;
            else Debug.LogWarning($"參觀模式：內容清單裡沒有地點 {LocationId}，用場景原本的地點");
        }

        public override string ToString() => Mode == LaunchMode.Tour ? $"參觀 {LocationId}{(OpenBar ? "（吧台開放）" : "")}" : NewGame ? "新的遊戲" : "繼續";
    }

    /// <summary>
    /// 從標題進遊戲、回標題、退出（一個小的靜態類別）。
    /// <list type="bullet">
    /// <item>標題記下「這次要用哪個模式、從哪個地點開始、是不是新遊戲」（<see cref="Request"/>），再載入對應的場景；
    /// GameRoot 開機時讀一次（<see cref="TakeForGameRoot"/>）。<b>沒有人設定時（測試、直接開 Boot）回傳 null，行為和以前一樣。</b></item>
    /// <item>通勤載入 <see cref="CommuteScene"/>；參觀載入 <see cref="TourScene"/>（Boot，沙盒）。</item>
    /// <item>「遊戲退出」走 <see cref="QuitHandler"/>（可以替換：測試不會真的退出）。</item>
    /// </list>
    /// </summary>
    public static class GameLaunch
    {
        public const string TitleScene = "Title";
        public const string CommuteScene = "Commute";
        public const string TourScene = "Boot";
        /// <summary>開始新遊戲時，舊的存檔改名成這個（只留一份）。</summary>
        public const string BackupSuffix = ".bak";

        static LaunchRequest s_pending;

        /// <summary>這一場是怎麼開始的（GameRoot 讀過之後）；null ＝ 沒有經過標題（測試、直接開場景）。</summary>
        public static LaunchRequest Active { get; private set; }

        /// <summary>現在是參觀模式（場景選擇進來的）。</summary>
        public static bool IsTour => Active != null && Active.IsTour;

        /// <summary>【可注入】載入場景（測試換成記錄用的，或照樣真的載入）。</summary>
        public static Action<string> LoadScene = DefaultLoad;

        /// <summary>【可注入】真的退出（建置版 Application.Quit；Editor 停掉 Play Mode）。測試換掉，不會真的退出。</summary>
        public static Action QuitHandler = DefaultQuit;

        public static LaunchRequest Pending => s_pending;

        public static void Request(LaunchRequest request) => s_pending = request;

        /// <summary>GameRoot 開機時讀一次（讀完就清掉）。</summary>
        public static LaunchRequest TakeForGameRoot()
        {
            LaunchRequest request = s_pending;
            s_pending = null;
            Active = request;
            return request;
        }

        /// <summary>回到標題時：這一場結束了。</summary>
        public static void ClearActive()
        {
            Active = null;
            s_pending = null;
        }

        // ---- 標題的六個項目會用到的 ----

        /// <summary>繼續：讀存檔，載入通勤場景（GameRoot 用存檔的狀態開機，通勤從存檔的那一天開始）。</summary>
        public static bool ContinueGame(out string why)
        {
            SaveData data = SaveSlot.Read(out why);
            if (data == null) return false;
            GameRoot.PendingLoad = data;
            Request(new LaunchRequest { Mode = LaunchMode.Commute, NewGame = false });
            LoadScene(CommuteScene);
            return true;
        }

        /// <summary>
        /// 開始新遊戲：有存檔時先把它改名成備份（<see cref="BackupSuffix"/>）——通勤一開始就不會再問「繼續上次的進度」，
        /// 第一天結束時存的是新的進度。從第 1 天開始。
        /// </summary>
        public static void StartNewGame()
        {
            BackUpSave();
            GameRoot.PendingLoad = null;
            Request(new LaunchRequest { Mode = LaunchMode.Commute, NewGame = true });
            LoadScene(CommuteScene);
        }

        /// <summary>參觀：沙盒模式從選的地點開始（不寫存檔、不改關係的數值、不自動發生事件，見 <see cref="TourSession"/>）。</summary>
        public static void StartTour(string locationId, bool openBar = false)
        {
            GameRoot.PendingLoad = null;
            Request(new LaunchRequest { Mode = LaunchMode.Tour, LocationId = locationId, OpenBar = openBar });
            LoadScene(TourScene);
        }

        /// <summary>回主選單：時間恢復、這一場結束、載入標題。</summary>
        public static void ReturnToTitle()
        {
            GamePause.ResetForSceneChange();
            ClearActive();
            LoadScene(TitleScene);
        }

        public static void Quit()
        {
            QuitHandler?.Invoke();
        }

        /// <summary>存檔改名成備份（已經有備份時蓋掉舊的備份）。沒有存檔時什麼都不做。</summary>
        public static void BackUpSave()
        {
            string path = SaveSlot.FilePath;
            if (!File.Exists(path)) return;
            try
            {
                string backup = path + BackupSuffix;
                File.Copy(path, backup, true);
                File.Delete(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("舊的存檔沒有備份成功（照樣開始新遊戲，第一天結束時會蓋掉它）：" + e.Message);
            }
        }

        static void DefaultLoad(string scene)
        {
            SceneManager.LoadScene(scene, LoadSceneMode.Single);
        }

        static void DefaultQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_pending = null;
            Active = null;
            LoadScene = DefaultLoad;
            QuitHandler = DefaultQuit;
        }
    }
}
