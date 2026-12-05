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
            _right = CreateAnchor("RightHandAnchor", new Vector3(0.25f, -0.25f, 0.45f));
            _left = CreateAnchor("LeftHandAnchor", new Vector3(-0.25f, -0.25f, 0.45f));
            _router = router;
            _router.IntentHandled += OnIntentHandled;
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
