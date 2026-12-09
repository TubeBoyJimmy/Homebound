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

        /// <summary>
        /// 走進去也算按了（2026-12-10，使用者試玩：「列車來了…靠近按 E 沒反應…也許能設定直接走進去就好」）：
        /// 用在車門——面向門、走到門前停一下就上（下）車。其他的出入口（出站、離開、回家）維持要按 E，免得路過時誤觸。
        /// </summary>
        public bool WalkThrough { get; set; }
        /// <summary>玩家站的位置離出入口朝著他的那一面這麼近（公尺）以內，才算「走到門前」。</summary>
        public float WalkReach { get; set; } = DefaultWalkReach;
        public const float DefaultWalkReach = 0.5f;
        /// <summary>要面向門多正：視線的水平方向和「往門裡走」的方向，夾角的餘弦至少這麼多（0.5 = 60 度以內）。</summary>
        public const float WalkFacingCos = 0.5f;
        /// <summary>左右要在門框裡面這麼多（公尺）才算：貼著門邊的柱子不算。</summary>
        public const float WalkSideInset = 0.1f;
        float _walkDwell;
        bool _walkFired;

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

        /// <summary>
        /// 玩家現在是不是「站在門前、面向門」（<see cref="WalkThrough"/> 的判斷，不看停了多久）。
        /// 出入口是一塊薄的方塊：薄的那個水平方向就是穿過門的方向。feet 是玩家站的位置（地板上），look 是視線的方向（世界座標）。
        /// </summary>
        public bool IsInFrontFacing(Vector3 feet, Vector3 look)
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return false;
            Vector3 p = transform.InverseTransformPoint(feet) - box.center;
            Vector3 l = transform.InverseTransformDirection(look);
            Vector3 size = box.size;
            bool thinX = size.x <= size.z;
            float along = thinX ? p.x : p.z, side = thinX ? p.z : p.x;
            float thin = thinX ? size.x : size.z, wide = thinX ? size.z : size.x;
            if (Mathf.Abs(side) > wide / 2f - WalkSideInset) return false;
            float distance = Mathf.Abs(along) - thin / 2f;
            if (distance > WalkReach) return false;
            // 面向門：視線的水平分量要朝著出入口的中心（從玩家這一側往門裡）
            var flat = new Vector2(thinX ? l.x : l.z, thinX ? l.z : l.x);
            if (flat.sqrMagnitude < 1e-6f) return false;
            flat.Normalize();
            float toward = along >= 0f ? -flat.x : flat.x;
            return toward >= WalkFacingCos;
        }

        /// <summary>
        /// 每幀呼叫：玩家站在門前、面向門連續 dwellSeconds 秒 → 回傳 true（只一次；離開門前再回來才會再算）。
        /// 不是 <see cref="WalkThrough"/> 的出入口永遠回傳 false。
        /// </summary>
        public bool TickWalkThrough(Vector3 feet, Vector3 look, float deltaTime, float dwellSeconds)
        {
            if (!WalkThrough || !IsInFrontFacing(feet, look))
            {
                _walkDwell = 0f;
                _walkFired = false;
                return false;
            }
            if (_walkFired) return false;
            _walkDwell += deltaTime;
            if (_walkDwell < dwellSeconds) return false;
            _walkFired = true;
            return true;
        }
    }
}
