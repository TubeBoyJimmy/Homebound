using Homebound.Runtime.DevMode;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 什麼時候按 <see cref="LookSpec.HotkeyText"/> 不會打開造型畫面：自動測試中、不在遊戲裡、VR 中、對話進行中、事件進行中、暫停選單開著、正在換地點、開發者模式的視窗開著。
    /// 判斷本身是純函式（<see cref="WhyBlocked"/>，EditMode 測試），讀遊戲狀態在 <see cref="Read"/>。
    /// </summary>
    public static class LookGate
    {
        public struct Situation
        {
            public bool AutomatedTest;
            public bool InGame;
            public bool Vr;
            public bool InDialogue;
            public bool InEvent;
            public bool Paused;
            public bool Transitioning;
            public bool DevModeOpen;
        }

        /// <summary>不能打開的原因；可以打開時回傳 null。</summary>
        public static string WhyBlocked(Situation s)
        {
            if (s.AutomatedTest) return "自動測試中";
            if (!s.InGame) return "不在遊戲裡";
            if (s.Vr) return "VR 中（造型畫面只在桌面）";
            if (s.InDialogue) return "對話進行中";
            if (s.InEvent) return "事件進行中";
            if (s.Paused) return "暫停選單開著";
            if (s.Transitioning) return "正在換地點";
            if (s.DevModeOpen) return "開發者模式的視窗開著";
            return null;
        }

        public static Situation Read(GameRoot root, bool allowDuringAutomatedTests)
        {
            var s = new Situation
            {
                AutomatedTest = GameSettings.TestMode && !allowDuringAutomatedTests,
                InGame = root != null,
                Paused = GamePause.BlocksGameplayInput,
                DevModeOpen = DevModelViewer.Instance != null && DevModelViewer.Instance.IsOpen,
            };
            if (root == null) return s;
            s.Vr = root.IsVr;
            s.InDialogue = DevModeGate.InDialogue(root);
            s.InEvent = (root.State != null && root.State.ActiveEvent != null) || (root.Events != null && root.Events.ActiveScript != null);
            s.Transitioning = root.Locations != null && root.Locations.IsTransitioning;
            return s;
        }
    }
}
