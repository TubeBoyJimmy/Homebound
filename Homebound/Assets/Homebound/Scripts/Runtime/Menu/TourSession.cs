using System.Collections;
using UnityEngine;
using Homebound.Runtime.Locations;


namespace Homebound.Runtime.Menu
{
    /// <summary>
    /// 參觀模式（場景選擇）：沙盒模式從選的地點開始，自由走動。<b>不能變成繞過內容規則的後門</b>：
    /// <list type="bullet">
    /// <item>地點的規則照現有的開機流程，一點都不放寬：公開的地點她在預設的位置、有背景乘客；私人的地點她不在場（R17：她進私人地點的唯一入口是她親口答應，
    /// 參觀模式沒有「同行」）、沒有乘客（R18）。這裡只是把地點傳給 GameRoot。</item>
    /// <item>不寫存檔：通勤不會開始（存檔只在通勤的一天結束時寫）。除錯面板整個停用（F9 會開始通勤、F4／F6／F11 會開始事件、Shift+F5 會加關係的數值）。</item>
    /// <item>不改關係的數值、不自動發生事件：沒有通勤就沒有自動的事件；選單裡沒有任何開始事件的項目（VR 選單的事件那幾行在參觀模式也不能按）。
    /// 遊戲的狀態是新開的一份（不讀存檔），參觀完就丟掉。R13 的個人空間照樣有效（太靠近她，她照樣會退開）。</item>
    /// <item>畫面角落有一行小字「參觀模式」；暫停選單可以回主選單或換地點。</item>
    /// </list>
    /// </summary>
    public static class TourSession
    {
        public static void Begin(GameRoot root, LaunchRequest launch)
        {
            // 她照地點的規則再放一次（私人的地點：藏起來）。沒有角色模型時她是膠囊佔位，生成會在 GameRoot 建好換地點的元件之前就完成，
            // 那時 GameRoot 沒辦法照規則放她，她會留在原點（2026-12-09 測試抓到；有模型時載入要幾秒，不會這樣）。這裡只套用現有的規則，不放寬
            root.Locations?.RefreshHeroine();
            if (root.Overlay != null)
            {
                root.Overlay.Visible = false;
                root.Overlay.enabled = false;
            }
            GameObject badge = MenuViews.CreateTourBadge != null ? MenuViews.CreateTourBadge() : null;
            if (badge != null) badge.transform.SetParent(root.transform, false);
            if (launch.OpenBar) root.StartCoroutine(OpenBarWhenReady(root));
        }

        /// <summary>遊戲中（參觀模式的暫停選單）換到另一個地點：照一般的換地點（淡出淡入），規則一樣。不能換時回傳原因。</summary>
        public static bool TrySwitch(GameRoot root, string locationId, bool openBar, out string why)
        {
            why = null;
            if (root == null || root.Locations == null)
            {
                why = MenuStrings.Get("dialog.switch_failed.no_game");
                return false;
            }
            LocationDefinition definition = root.Content != null ? root.Content.FindLocation(locationId) : null;
            if (definition == null)
            {
                why = locationId;
                return false;
            }
            if (!root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out why)) return false;
            if (GameLaunch.Active != null)
            {
                GameLaunch.Active.LocationId = locationId;
                GameLaunch.Active.OpenBar = openBar;
            }
            if (openBar) root.StartCoroutine(OpenBarWhenReady(root));
            return true;
        }

        /// <summary>咖啡廳「吧台開放」：等地點建好（換地點的淡出淡入結束）再打開矮門（和除錯鍵 Shift+F8 一樣，不開始任何事件）。</summary>
        static IEnumerator OpenBarWhenReady(GameRoot root)
        {
            yield return null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while (root != null && root.Locations != null && root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            CafeBar bar = CafeBar.Current;
            if (bar == null || bar.IsOpen) yield break;
            if (!bar.SetOpen(true, out string why)) Debug.LogWarning("參觀模式：吧台沒有打開：" + why);
        }
    }
}
