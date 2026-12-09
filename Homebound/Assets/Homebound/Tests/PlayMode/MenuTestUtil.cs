using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 選單測試的共用工具：存檔、設定檔都指到暫存資料夾（【自動測試】，不碰真正的檔案）、載入標題、等遊戲開機、用和鍵盤同一條路送操作。
    /// </summary>
    static class MenuTestUtil
    {
        static string s_folder;
        static Action s_quitBefore;

        public static string Folder => s_folder;
        public static string SavePath => Path.Combine(s_folder, SaveSlot.FileName);
        public static string SettingsPath => Path.Combine(s_folder, GameSettings.FileName);

        /// <summary>存檔、設定檔都指到新的暫存資料夾；withSave：放一份假存檔（第 4 天、朋友）。</summary>
        public static void UseTempFiles(bool withSave, bool settingsFile = true)
        {
            s_folder = Path.Combine(Application.temporaryCachePath, "【自動測試】menu_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(s_folder);
            SaveSlot.PathOverride = SavePath;
            GameSettings.PathOverride = settingsFile ? SettingsPath : null;
            s_quitBefore = GameLaunch.QuitHandler;
            if (withSave) WriteFakeSave(3, RelationshipStage.Friends);
        }

        public static void WriteFakeSave(int day, RelationshipStage stage)
        {
            var data = new SaveData { seed = 20261205, day = day, minuteOfDay = 17 * 60 + 30 };
            data.relationships.Add(new RelationshipState { characterId = CharacterIds.Heroine, stage = stage });
            SaveSlot.Write(data);
        }

        public static void Cleanup()
        {
            MenuInputReader.ClearInjected();
            ResolutionChoices.ScreenOverride = null;
            GamePause.ResetForSceneChange();
            if (Time.timeScale == 0f) Time.timeScale = 1f;
            GameLaunch.ClearActive();
            if (s_quitBefore != null) GameLaunch.QuitHandler = s_quitBefore;
            GameRoot.PendingLoad = null;
            SaveSlot.PathOverride = null;
            GameSettings.PathOverride = null;
            SettingsRuntime.TestLog.Log.Clear();
            if (s_folder != null && Directory.Exists(s_folder))
            {
                try
                {
                    Directory.Delete(s_folder, true);
                }
                catch (IOException)
                {
                    // 檔案還被開著（很少見）：留在暫存資料夾，系統會清
                }
            }
            s_folder = null;
        }

        public static IEnumerator LoadTitle()
        {
            yield return SceneManager.LoadSceneAsync(GameLaunch.TitleScene, LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 20f;
            while ((TitleRoot.Current == null || TitleRoot.Current.View == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(TitleRoot.Current, "標題場景載入了");
            Assert.IsNotNull(TitleRoot.Current.View, "標題有選單的畫面");
            yield return null;
            yield return null;
        }

        /// <summary>標題已經在載入了（例如暫停選單的「回主選單」）：等它載好、選單出現。</summary>
        public static IEnumerator LoadTitleAlreadyLoading()
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while ((SceneManager.GetActiveScene().name != GameLaunch.TitleScene || TitleRoot.Current == null || TitleRoot.Current.View == null)
                && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(GameLaunch.TitleScene, SceneManager.GetActiveScene().name, "回到標題");
            Assert.IsNotNull(TitleRoot.Current);
            yield return null;
            yield return null;
        }

        /// <summary>等 GameRoot 開機（換場景之後）；地點建好、她的模型（或膠囊）載入完成。</summary>
        public static IEnumerator WaitForGame(string scene, bool waitForHeroine = true)
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((SceneManager.GetActiveScene().name != scene || UnityEngine.Object.FindAnyObjectByType<GameRoot>() == null
                || UnityEngine.Object.FindAnyObjectByType<GameRoot>().Locations == null) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name, $"{scene} 場景載入了");
            GameRoot root = UnityEngine.Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot 開機了");
            if (waitForHeroine)
                while (Homebound.Runtime.Characters.CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
            yield return null;
            yield return null;
        }

        /// <summary>送一個操作（和鍵盤、手把同一條路：畫面每一幀讀輸入時吐出來），等兩幀。</summary>
        public static IEnumerator Press(MenuCommand command)
        {
            MenuInputReader.Inject(command);
            yield return null;
            yield return null;
        }

        public static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }
    }
}
