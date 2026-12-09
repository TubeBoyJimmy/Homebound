using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Player;
using S = Homebound.Runtime.Locations.CinemaSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 階梯式的放映廳（掛在電影院的根物件上）。整個遊戲的流程、可走範圍、座位都當成「地板在 y = 0」（<c>IWalkableArea</c>、<c>SeatSpot.SitPosition</c>），
    /// 電影院最上面那一層（入口、後面的橫走道、最後一排、約會的座位）就在 y = 0，所以約會的整個流程不受影響；這個元件只補「往下走」的部分：
    /// <list type="number">
    /// <item>玩家（桌面或 VR 的根物件，<c>IPlayerRig.Body</c>）走到下面幾排、坐在下面幾排時，把高度放到那裡的階梯上（<see cref="CinemaSpec.WalkHeightAt"/>）。
    /// 移動的程式每走一步會把高度設回 0，這裡在它後面（Update 的執行順序比較晚、再加 LateUpdate）放回去；畫面一定是對的高度。</item>
    /// <item>坐在下面幾排的背景觀眾：<c>CharacterBody</c> 把腳用 IK 放到 y = 0 的地板（它用座位的 <c>SitPosition.y</c> 當地板），
    /// 這裡幫他們加一個 <see cref="CinemaSeatedFeet"/>，把腳放回那一排的地板。</item>
    /// </list>
    /// 這是繞過的做法：真正的修法是讓可走範圍和座位帶著地板的高度（見回報）。這個元件不改任何數值、不碰她（她只坐最上面那一排）。
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class CinemaTiers : MonoBehaviour
    {
        /// <summary>多久重新找一次新來的觀眾（秒，不受暫停影響）。</summary>
        const float ScanInterval = 0.25f;
        /// <summary>找不到 GameRoot 時多久再找一次（秒；測試直接建地點時沒有玩家）。</summary>
        const float FindInterval = 1f;

        LocationRoot _root;
        GameRoot _game;
        float _nextFind;
        float _nextScan;

        public void Setup(LocationRoot root)
        {
            _root = root;
        }

        void Update()
        {
            FollowPlayer();
        }

        void LateUpdate()
        {
            FollowPlayer();
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + ScanInterval;
                AttachFeet();
            }
        }

        void FollowPlayer()
        {
            if (_root == null || LocationRoot.Current != _root) return;
            if (_game == null)
            {
                if (Time.unscaledTime < _nextFind) return;
                _nextFind = Time.unscaledTime + FindInterval;
                _game = FindAnyObjectByType<GameRoot>();
                if (_game == null) return;
            }
            IPlayerRig rig = _game.Rig;
            if (rig != null && rig.Body != null) Place(rig.Body);
        }

        /// <summary>把 body（玩家的根物件，站的位置）的高度放到它所在位置的階梯上；水平位置不動。回傳放好的高度。</summary>
        public static float Place(Transform body)
        {
            Vector3 p = body.position;
            float y = S.WalkHeightAt(p.z);
            if (Mathf.Abs(p.y - y) > 1e-5f) body.position = new Vector3(p.x, y, p.z);
            return y;
        }

        /// <summary>坐在下面幾排（地板低於 y = 0）的觀眾，還沒有 <see cref="CinemaSeatedFeet"/> 的幫他加上。回傳這次加了幾個。</summary>
        public int AttachFeet()
        {
            if (_root == null) return 0;
            int added = 0;
            foreach (CharacterBody body in _root.GetComponentsInChildren<CharacterBody>())
            {
                if (body.Seat == null || !body.transform.IsChildOf(_root.transform)) continue;
                float floor = body.Seat.SurfaceHeight - S.SeatHeight;
                if (floor > -0.005f || body.GetComponent<CinemaSeatedFeet>() != null) continue;
                body.gameObject.AddComponent<CinemaSeatedFeet>().Setup(body);
                added++;
            }
            return added;
        }
    }
}
