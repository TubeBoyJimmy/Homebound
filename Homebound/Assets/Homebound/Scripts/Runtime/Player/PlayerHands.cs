using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Player
{
    /// <summary>
    /// 玩家的手。拿起的物品會跟著手走；桌面版只用右手，位置在畫面右下方。
    /// 監聽意圖結果：抓起物品就掛到手上，放開就讓它掉下去。
    /// </summary>
    public class PlayerHands : MonoBehaviour
    {
        /// <summary>手的預設位置（相對於鏡頭）：右手在畫面右下方。</summary>
        public static readonly Vector3 RightRest = new Vector3(0.25f, -0.25f, 0.45f);
        public static readonly Vector3 LeftRest = new Vector3(-0.25f, -0.25f, 0.45f);
        /// <summary>前面有東西時，手最多收回到預設距離的這個比例。</summary>
        const float MinReach = 0.45f;
        /// <summary>手和前面的東西之間至少留這麼多距離（公尺），拿著的物品才不會插進去。</summary>
        const float Clearance = 0.08f;

        readonly PickupItem[] _carried = new PickupItem[2];
        Transform _right;
        Transform _left;
        InteractionRouter _router;

        public Transform AnchorOf(HandSide hand)
        {
            return hand == HandSide.Right ? _right : _left;
        }

        public void Init(InteractionRouter router)
        {
            _right = CreateAnchor("RightHandAnchor", RightRest);
            _left = CreateAnchor("LeftHandAnchor", LeftRest);
            _router = router;
            _router.IntentHandled += OnIntentHandled;
        }

        /// <summary>
        /// 手前面有東西（例如站在她範圍的邊界時她的身體）就把手往鏡頭收回來，拿著的物品不會伸進她的模型（DESIGN.md §6 U10）。
        /// 拿著的物品沒有碰撞體（拿起來時就關掉了），所以不會擋到自己。
        /// </summary>
        void LateUpdate()
        {
            if (_right != null) _right.localPosition = ReachFor(RightRest);
            if (_left != null) _left.localPosition = ReachFor(LeftRest);
        }

        Vector3 ReachFor(Vector3 rest)
        {
            float length = rest.magnitude;
            Vector3 direction = transform.TransformDirection(rest / length);
            if (!Physics.Raycast(transform.position, direction, out RaycastHit hit, length + Clearance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return rest;
            float reach = Mathf.Clamp((hit.distance - Clearance) / length, MinReach, 1f);
            return rest * reach;
        }

        Transform CreateAnchor(string anchorName, Vector3 localPosition)
        {
            var go = new GameObject(anchorName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            return go.transform;
        }

        void OnIntentHandled(IntentResult result)
        {
            if (!result.Accepted) return;
            int hand = (int)result.Intent.Hand;
            switch (result.Intent.Kind)
            {
                case IntentKind.Grab:
                    if (result.Intent.Target is PickupItem item)
                    {
                        item.AttachTo(AnchorOf(result.Intent.Hand));
                        _carried[hand] = item;
                    }
                    break;
                case IntentKind.Release:
                    if (_carried[hand] != null) _carried[hand].Detach();
                    _carried[hand] = null;
                    break;
                case IntentKind.Offer:
                    _carried[hand] = null; // 對方接手，位置由對方決定
                    break;
            }
        }

        void OnDestroy()
        {
            if (_router != null) _router.IntentHandled -= OnIntentHandled;
        }
    }
}
