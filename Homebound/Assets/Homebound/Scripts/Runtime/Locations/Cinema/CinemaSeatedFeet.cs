using UnityEngine;
using Homebound.Runtime.Characters;
using S = Homebound.Runtime.Locations.CinemaSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 坐在電影院下面幾排的背景觀眾的腳（<see cref="CinemaTiers"/> 加在乘客身上；和 <c>CharacterBody</c> 掛在同一個物件、排在它後面）。
    /// <para>
    /// <c>CharacterBody</c> 讓腿長的乘客（<c>SeatHipsOnSurface</c>）坐下時臀部貼在座面上、根節點往下放，再用 IK 把腳抬回「地板」——
    /// 它把座位的 <c>SitPosition.y</c>（一律是 0）當成地板。座位在比 0 低的階上時，腳會被抬到 y = 0（懸在半空、膝蓋頂起來）。
    /// 這裡在它設好腳的 IK 目標之後（同一個 OnAnimatorIK，元件排在它後面），把多抬的那一段減回去：腳回到那一排的地板上。
    /// </para>
    /// 只改腳的 IK 目標的高度；膝蓋、臀部、站起來的動作都不碰。座位在 y = 0 那一層（最後一排）的人不加這個元件。
    /// </summary>
    public sealed class CinemaSeatedFeet : MonoBehaviour
    {
        static readonly AvatarIKGoal[] Feet = { AvatarIKGoal.LeftFoot, AvatarIKGoal.RightFoot };

        CharacterBody _body;
        Animator _animator;

        /// <summary>最近一次往下修了多少（公尺；測試、除錯用）。</summary>
        public float LastCorrection { get; private set; }

        public void Setup(CharacterBody body)
        {
            _body = body;
            _animator = body != null ? body.Animator : null;
        }

        void OnAnimatorIK(int layerIndex)
        {
            LastCorrection = 0f;
            if (_body == null || _animator == null || !_body.SeatHipsOnSurface || _body.Seat == null) return;
            float floor = _body.Seat.SurfaceHeight - S.SeatHeight;
            float root = transform.position.y;
            // CharacterBody 抬腳的量：把 SitPosition.y 當地板；應該抬的量：照那一排真的地板
            float lifted = Mathf.Max(0f, _body.Seat.SitPosition.y - root);
            float needed = Mathf.Max(0f, floor - root);
            float delta = lifted - needed;
            if (delta <= 1e-4f) return;
            foreach (AvatarIKGoal foot in Feet)
            {
                if (_animator.GetIKPositionWeight(foot) <= 0f) continue;
                Vector3 p = _animator.GetIKPosition(foot);
                p.y -= delta;
                _animator.SetIKPosition(foot, p);
            }
            LastCorrection = delta;
        }
    }
}
