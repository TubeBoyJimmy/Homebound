using System;
using UnityEngine;

namespace Homebound.Runtime.Settings
{
    /// <summary>
    /// VR 的舒適設定和遊戲設定之間的橋（Runtime 不引用 VR 組件，由 VR 那邊在載入時登記，見 VrMenu）。
    /// <list type="bullet">
    /// <item>平滑轉向原本存在 VrComfort（PlayerPrefs）。第一次讀設定時（設定檔還沒有接過）把它接過來，之後以遊戲設定為準：
    /// 設定頁改了就寫回 VrComfort，VR 選單那一行和設定頁顯示同一個值。</item>
    /// <item>測試模式不讀也不寫 PlayerPrefs（那是這台電腦上使用者真的設定）。</item>
    /// </list>
    /// </summary>
    public static class VrComfortBridge
    {
        /// <summary>讀 VR 現在的平滑轉向（VrComfort.SmoothTurn）。VR 組件沒有載入時是 null。</summary>
        public static Func<bool> ReadSmoothTurn;
        /// <summary>寫 VR 的平滑轉向（VrComfort.SmoothTurn）。</summary>
        public static Action<bool> WriteSmoothTurn;

        /// <summary>舊的 VR 設定接過來（每份設定只做一次；測試模式不做）。</summary>
        public static void ImportOnce()
        {
            GameSettings settings = GameSettings.Current;
            if (settings.vrComfortImported || GameSettings.TestMode || ReadSmoothTurn == null) return;
            try
            {
                settings.vrSmoothTurn = ReadSmoothTurn();
            }
            catch (Exception e)
            {
                Debug.LogWarning("VR 的舊設定讀不到：" + e.Message);
            }
            settings.vrComfortImported = true;
            // 只是把舊的值搬過來，下次存設定時一起寫進檔案；不發事件（值和 VR 現在的一樣）
        }

        /// <summary>VR 玩家在的時候：讀現在的走路速度（左搖桿按下會切換）。沒有 VR 玩家時是 null。</summary>
        public static Func<bool> ReadLiveFastWalk;
        /// <summary>VR 玩家在的時候：設定現在的走路速度。</summary>
        public static Action<bool> WriteLiveFastWalk;

        /// <summary>
        /// 設定頁和 VR 選單顯示的走路速度：有 VR 玩家時是他現在的速度（左搖桿按下切換的也算），沒有時是設定裡存的「進場時的速度」。
        /// </summary>
        public static bool FastWalk
        {
            get
            {
                if (ReadLiveFastWalk != null)
                {
                    try
                    {
                        return ReadLiveFastWalk();
                    }
                    catch (Exception)
                    {
                        // VR 玩家剛刪掉：改看存的值
                    }
                }
                return GameSettings.Current.vrFastWalk;
            }
        }

        /// <summary>設定頁改了走路速度：VR 玩家在的話馬上換（不碰 PlayerPrefs，測試模式也可以）。</summary>
        public static void PushFastWalk(bool fast)
        {
            if (WriteLiveFastWalk == null) return;
            try
            {
                WriteLiveFastWalk(fast);
            }
            catch (Exception e)
            {
                Debug.LogWarning("VR 的走路速度換不了：" + e.Message);
            }
        }

        /// <summary>設定頁改了平滑轉向：寫回 VR（測試模式不寫 PlayerPrefs）。</summary>
        public static void PushSmoothTurn(bool smooth)
        {
            if (GameSettings.TestMode || WriteSmoothTurn == null) return;
            try
            {
                WriteSmoothTurn(smooth);
            }
            catch (Exception e)
            {
                Debug.LogWarning("VR 的轉向設定寫不進去：" + e.Message);
            }
        }
    }
}
