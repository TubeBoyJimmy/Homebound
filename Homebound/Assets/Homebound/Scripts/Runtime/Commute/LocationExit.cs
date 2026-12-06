using System;
using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 換地點的出入口（M5 第二批）：「上車」「下車」「出站」「回家」「睡覺」。準心對到時提示「[E] 按 上車」，
    /// 按下去（經過意圖路由器的「按壓」，和按按鈕一樣）就呼叫 <see cref="Pressed"/>。
    /// 本身是一塊看不見的碰撞體，由通勤流程在進入地點時放到出生點附近，離開地點時跟著地點一起刪掉。
    /// </summary>
    public sealed class LocationExit : MonoBehaviour, IPressable
    {
        string _label = "出口";

        public string InteractableName => _label;
        public event Action Pressed;
        public int PressCount { get; private set; }

        /// <summary>在 parent 底下建一個出入口：中心在 center、大小 size（公尺）。</summary>
        public static LocationExit Create(Transform parent, string label, Vector3 center, Vector3 size)
        {
            var go = new GameObject("Exit: " + label);
            go.transform.SetParent(parent, true);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            var exit = go.AddComponent<LocationExit>();
            exit._label = label;
            return exit;
        }

        public void OnPressed()
        {
            PressCount++;
            Pressed?.Invoke();
        }
    }
}
