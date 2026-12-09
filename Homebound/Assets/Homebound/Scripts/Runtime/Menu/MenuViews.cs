using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Menu
{
    /// <summary>選單畫面的樣式：標題（背景是活的場景）、暫停（遊戲畫面上蓋一層暗色）。</summary>
    public enum MenuViewStyle
    {
        Title,
        Pause,
    }

    /// <summary>
    /// 選單的畫面（桌面：螢幕空間的 uGUI；VR：世界空間的面板）。只負責顯示 <see cref="MenuController"/> 的狀態、把輸入交給它。
    /// 畫面的程式在另一個組件（Homebound.Menu.UI：要引用 uGUI），由 <see cref="MenuViews"/> 登記進來。
    /// </summary>
    public interface IMenuView
    {
        MenuController Controller { get; }
        bool IsShown { get; }
        /// <summary>顯示（淡入）。</summary>
        void Show();
        /// <summary>隱藏（淡出）。</summary>
        void Hide();
        /// <summary>刪掉畫面。</summary>
        void Close();
        /// <summary>畫面上現在看得到的文字（測試用：換語言之後字有沒有跟著換）。</summary>
        List<string> VisibleTexts();
        /// <summary>現在亮起來（有焦點）的那一行的文字（測試用：任何時候都看得出選到哪一項）。</summary>
        string FocusedText { get; }
    }

    /// <summary>VR 的世界空間面板：用手把指＋扳機操作（沿用 VR 選單的做法）。</summary>
    public interface IWorldMenuView : IMenuView
    {
        /// <summary>放到頭的前方（水平距離 distance、比眼睛低 below），面向頭。</summary>
        void PlaceInFront(Transform head, float distance, float below);
        /// <summary>手把指著面板：亮起指到的那一行。回傳指到的是第幾行（-1 ＝ 沒有）。</summary>
        int Hover(Ray ray);
        /// <summary>按下扳機：按到東西回傳 true（用掉這次按鍵）。</summary>
        bool Trigger(Ray ray);
        /// <summary>射線打到面板平面的距離（畫指向射線用）；沒有打到時回傳 null。</summary>
        float? DistanceAlong(Ray ray);
        /// <summary>某一行中心的世界座標（測試用：讓手把指著它）。找不到回傳 null。</summary>
        Vector3? ItemCenter(string itemId);
        /// <summary>某一行的「減少」（-1）或「增加」（1）那一邊的世界座標（測試用）。</summary>
        Vector3? AdjustCenter(string itemId, int direction);
        /// <summary>分頁按鈕的世界座標（測試用）。</summary>
        Vector3? TabCenter(string tabId);
        /// <summary>「返回」按鈕的世界座標。</summary>
        Vector3? BackCenter();
    }

    /// <summary>畫面的工廠：UI 組件載入時登記（和 VR 組件登記 PlayerRigFactory 一樣的做法）。</summary>
    public static class MenuViews
    {
        /// <summary>建立桌面的選單畫面。</summary>
        public static Func<MenuController, MenuViewStyle, IMenuView> CreateDesktop;
        /// <summary>建立 VR 的世界空間面板（掛在 parent 底下）。</summary>
        public static Func<MenuController, Transform, IWorldMenuView> CreateWorld;
        /// <summary>參觀模式的小字（畫面角落「參觀模式」）。回傳的物件刪掉就不見了。</summary>
        public static Func<GameObject> CreateTourBadge;

        public static bool Available => CreateDesktop != null;
    }
}
