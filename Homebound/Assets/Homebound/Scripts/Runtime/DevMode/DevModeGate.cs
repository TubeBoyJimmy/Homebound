using Homebound.Runtime.Menu;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 什麼時候按 <see cref="DevModeSpec.HotkeyText"/> 不會打開開發者模式（按了沒有反應）：
    /// 這個版本沒有開發者模式、自動測試中（<see cref="GameSettings.TestMode"/>）、不在遊戲裡（標題畫面）、VR 中、對話進行中、
    /// 暫停選單開著、正在換地點。視窗已經開著時按鍵一律是「關掉」，不看這些條件。
    /// 判斷本身是純函式（<see cref="WhyBlocked"/>，EditMode 測試），讀遊戲狀態在 <see cref="Read"/>。
    /// </summary>
    public static class DevModeGate
    {
        /// <summary>按下按鍵那一刻的狀況。</summary>
        public struct Situation
        {
            public bool Enabled;
            public bool AutomatedTest;
            public bool InGame;
            public bool Vr;
            public bool InDialogue;
            public bool Paused;
            public bool Transitioning;
        }

        /// <summary>不能打開的原因；可以打開時回傳 null。</summary>
        public static string WhyBlocked(Situation s)
        {
            if (!s.Enabled) return "這個版本沒有開發者模式";
            if (s.AutomatedTest) return "自動測試中";
            if (!s.InGame) return "不在遊戲裡（標題畫面沒有開發者模式）";
            if (s.Vr) return "VR 中（開發者模式只在桌面）";
            if (s.InDialogue) return "對話進行中";
            if (s.Paused) return "暫停選單開著";
            if (s.Transitioning) return "正在換地點";
            return null;
        }

        /// <summary>
        /// 讀現在的狀況。allowDuringAutomatedTests：測試、截圖工具要在測試模式裡打開視窗時用
        /// （<see cref="DevModelViewer.AllowDuringAutomatedTests"/>）。
        /// </summary>
        public static Situation Read(GameRoot root, bool allowDuringAutomatedTests)
        {
            var s = new Situation
            {
                Enabled = DevModeSpec.Enabled,
                AutomatedTest = GameSettings.TestMode && !allowDuringAutomatedTests,
                InGame = root != null,
                Paused = GamePause.BlocksGameplayInput,
            };
            if (root == null) return s;
            s.Vr = root.IsVr;
            s.InDialogue = InDialogue(root);
            s.Transitioning = root.Locations != null && root.Locations.IsTransitioning;
            return s;
        }

        /// <summary>對話進行中（對話系統在跑，或對話框還開著）。</summary>
        public static bool InDialogue(GameRoot root)
        {
            if (root == null) return false;
            if (root.Dialogue != null && (root.Dialogue.IsRunning || (root.Dialogue.View != null && root.Dialogue.View.IsActive))) return true;
            return root.Desktop != null && root.Desktop.InDialogue;
        }
    }
}
