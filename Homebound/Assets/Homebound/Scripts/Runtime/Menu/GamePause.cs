using System;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Save;

namespace Homebound.Runtime.Menu
{
    /// <summary>
    /// 遊戲暫停的狀態（暫停選單打開時）：時間停住（<c>Time.timeScale = 0</c>，關掉時還原成原本的值）、遊戲收不到輸入。
    /// DesktopInput、GameRoot 讀 <see cref="BlocksGameplayInput"/>；Esc 由 DesktopInput 呼叫 <see cref="Request"/>，暫停選單（PauseMenu）登記處理的方法。
    /// </summary>
    public static class GamePause
    {
        static float s_savedTimeScale = 1f;
        static int s_changedFrame = -1;

        public static bool IsPaused { get; private set; }

        /// <summary>
        /// 遊戲的輸入（走動、轉頭、互動、對話、除錯鍵、F12）這一幀要不要停：暫停中，或暫停選單剛好在這一幀打開或關上
        /// （同一個 Esc、Enter、滑鼠左鍵不會被選單和遊戲各用一次）。
        /// </summary>
        public static bool BlocksGameplayInput => IsPaused || Time.frameCount == s_changedFrame;

        /// <summary>暫停或恢復的那一幀（選單不處理同一幀的按鍵）。</summary>
        public static bool ChangedThisFrame => Time.frameCount == s_changedFrame;

        /// <summary>按 Esc 時要做什麼（暫停選單登記；沒有登記時什麼都不做）。</summary>
        public static Func<bool> RequestHandler;

        /// <summary>要求打開暫停選單（桌面按 Esc）。打開了回傳 true。</summary>
        public static bool Request() => RequestHandler != null && RequestHandler();

        /// <summary>時間停住（記下原本的 timeScale）。</summary>
        public static void Pause()
        {
            if (IsPaused) return;
            s_savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            IsPaused = true;
            s_changedFrame = Time.frameCount;
        }

        /// <summary>時間恢復成暫停前的值。</summary>
        public static void Resume()
        {
            if (!IsPaused) return;
            Time.timeScale = s_savedTimeScale;
            IsPaused = false;
            s_changedFrame = Time.frameCount;
        }

        /// <summary>換場景（回主選單）前：暫停中就恢復時間。</summary>
        public static void ResetForSceneChange()
        {
            if (IsPaused) Time.timeScale = s_savedTimeScale;
            IsPaused = false;
            RequestHandler = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsPaused = false;
            s_savedTimeScale = 1f;
            s_changedFrame = -1;
            RequestHandler = null;
        }
    }

    /// <summary>「繼續遊戲」旁邊的存檔摘要：第幾天、她的關係階段（讀存檔本來就有的欄位，不改存檔）。</summary>
    public sealed class SaveSummary
    {
        public bool Exists;
        public bool Readable;
        public int Day;
        public RelationshipStage Stage;
        public string Problem;

        public static SaveSummary Read()
        {
            var summary = new SaveSummary { Exists = SaveSlot.Exists };
            if (!summary.Exists) return summary;
            SaveData data = SaveSlot.Read(out string why);
            if (data == null)
            {
                summary.Problem = why;
                return summary;
            }
            summary.Readable = true;
            summary.Day = data.day;
            if (data.relationships != null)
                foreach (RelationshipState r in data.relationships)
                    if (r != null && r.characterId == CharacterIds.Heroine) summary.Stage = r.stage;
            return summary;
        }

        /// <summary>「第 4 天・朋友」這種寫法（存檔的 day 從 0 開始）。</summary>
        public string Text => Readable ? MenuStrings.Format("title.continue.summary", Day + 1, StageName(Stage)) : string.Empty;

        public static string StageName(RelationshipStage stage) => MenuStrings.GetOr("stage." + stage, stage.ToString());
    }
}
