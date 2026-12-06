using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 玩家（頭）走路時不能進入的範圍（R13 的桌面守則，見 Player.PlayerSpace）。女主角（<see cref="CharacterPresence"/>）
    /// 和背景乘客（<see cref="PassengerPresence"/>）都有一個：
    /// <list type="bullet">
    /// <item>站著時：以角色為中心的圓，半徑 <see cref="StandingRadius"/>。</item>
    /// <item>坐著時：「臀部到膝蓋」這段線往外擴 <see cref="SeatedWalkRadius"/>（像一顆膠囊），走道中間可以通過，
    /// 但不能從正面或側面走進身體。</item>
    /// </list>
    /// 「個人空間」（能不能坐在旁邊、信任會不會下降）只有女主角有，在 <see cref="CharacterPresence"/>。
    /// </summary>
    public abstract class KeepOutZone : MonoBehaviour
    {
        /// <summary>坐著時走路範圍的半徑（公尺）：玩家身體約 0.25 公尺，再留 0.1 公尺。</summary>
        public const float SeatedWalkRadius = 0.35f;

        static readonly List<KeepOutZone> ActiveZones = new List<KeepOutZone>();

        // 走路範圍的中心線（本地座標，只看水平方向）；兩端相同時就是一個點
        Vector3 _walkLocalA;
        Vector3 _walkLocalB;

        /// <summary>目前場景裡所有啟用中的範圍（女主角和乘客）。</summary>
        public static IReadOnlyList<KeepOutZone> ActiveAll => ActiveZones;

        protected bool IsSeatedShape { get; private set; }

        /// <summary>站著時的半徑（公尺）。</summary>
        public abstract float StandingRadius { get; }

        /// <summary>走路範圍的半徑（公尺）：站著是 <see cref="StandingRadius"/>，坐著是 <see cref="SeatedWalkRadius"/>。</summary>
        public float KeepOutRadius => IsSeatedShape ? SeatedWalkRadius : StandingRadius;

        /// <summary>position 到走路範圍中心線的水平距離；小於 <see cref="KeepOutRadius"/> 就在範圍內。</summary>
        public float HorizontalDistanceTo(Vector3 position)
        {
            Vector3 d = position - NearestKeepOutPoint(position);
            d.y = 0f;
            return d.magnitude;
        }

        /// <summary>走路範圍中心線上離 position 最近的點（y = 0）。玩家沿著範圍邊緣滑動時用來算方向。</summary>
        public Vector3 NearestKeepOutPoint(Vector3 position)
        {
            Vector3 a = transform.TransformPoint(_walkLocalA);
            Vector3 b = transform.TransformPoint(_walkLocalB);
            a.y = 0f;
            b.y = 0f;
            position.y = 0f;
            Vector3 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            if (lengthSq < 1e-8f) return a;
            float t = Mathf.Clamp01(Vector3.Dot(position - a, ab) / lengthSq);
            return a + ab * t;
        }

        /// <summary>坐下時呼叫：走路範圍改成臀部到膝蓋的膠囊。參數是本地座標。</summary>
        public virtual void SetSeatedShape(Vector3 localHips, Vector3 localKnees)
        {
            _walkLocalA = Flatten(localHips);
            _walkLocalB = Flatten(localKnees);
            IsSeatedShape = true;
        }

        /// <summary>站起來時呼叫：回到以角色為中心的圓。</summary>
        public virtual void SetStandingShape()
        {
            _walkLocalA = Vector3.zero;
            _walkLocalB = Vector3.zero;
            IsSeatedShape = false;
        }

        protected static Vector3 Flatten(Vector3 v)
        {
            return new Vector3(v.x, 0f, v.z);
        }

        protected virtual void OnEnable()
        {
            if (!ActiveZones.Contains(this)) ActiveZones.Add(this);
        }

        protected virtual void OnDisable()
        {
            ActiveZones.Remove(this);
        }
    }
}
