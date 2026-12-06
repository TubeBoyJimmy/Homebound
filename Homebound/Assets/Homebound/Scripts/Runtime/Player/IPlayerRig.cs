using System;
using UnityEngine;

namespace Homebound.Runtime.Player
{
    /// <summary>玩家用什麼裝置玩（DESIGN.md §4.4 的 PlayerRig）。</summary>
    public enum PlayerMode
    {
        /// <summary>桌面：第一人稱，滑鼠＋鍵盤（M1a）。</summary>
        Desktop,
        /// <summary>VR：XR Origin，頭盔＋手把（M1b）。只在 VR 場景、而且 VR 組件有登記時才用；開機不會自動啟動 VR。</summary>
        VR,
    }

    /// <summary>
    /// 遊戲其他部分需要從「玩家」拿到的東西（M1b 的接口）：身體在哪、眼睛（鏡頭）、換地點時把玩家放到出生點。
    /// 桌面的 <see cref="FirstPersonController"/> 和 VR 的玩家都實作它；換地點、角色的視線、事件都只透過它找玩家。
    /// 玩家的動作（抓、放、遞、按、手勢、選擇、坐、站）一律經過意圖路由器（Interaction），不在這裡。
    /// </summary>
    public interface IPlayerRig
    {
        /// <summary>玩家的根物件：站的位置（地板上）和面向。</summary>
        Transform Body { get; }

        /// <summary>玩家的眼睛（VR 是頭盔的鏡頭）。</summary>
        Camera Camera { get; }

        /// <summary>換地點時把玩家放到出生點（VR 只轉水平方向，不動頭盔的實際高度和傾斜，§2.10）。</summary>
        void PlaceAt(Vector3 position, Quaternion facing);

        /// <summary>
        /// 玩家建好之後才發現不能用（例如 VR：XR 啟動了，但頭盔一直沒有畫面、也沒有追蹤）。參數是原因。
        /// GameRoot 收到時改用桌面玩家，遊戲照樣能玩。桌面玩家不會發出。
        /// </summary>
        event Action<string> Failed;
    }

    /// <summary>
    /// 建立 VR 玩家的方法，由 VR 組件（Homebound.VR）在載入時登記。Runtime 不引用 VR 組件（依賴方向和 XR 套件分開），
    /// 所以 GameRoot 只認得這個接口：VR 組件不在、或沒有登記時，VR 模式會退回桌面並在 Console 說明。
    /// </summary>
    public static class PlayerRigFactory
    {
        /// <summary>建立 VR 玩家：參數是 GameRoot，回傳建好的玩家（失敗時回傳 null，GameRoot 會退回桌面）。</summary>
        public static Func<GameRoot, IPlayerRig> CreateVr;
    }
}
