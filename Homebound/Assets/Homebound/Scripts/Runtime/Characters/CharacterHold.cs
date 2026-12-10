using UnityEngine;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 「手上拿著這個東西」的掛勾（第八批 W4-A daily：她每天在做的小事——兩隻手捧著一罐熱可可、拿著文庫本、看一眼鑰匙、搓手）。
    /// 只是外觀：不碰任何數值、不影響她能不能被碰到（R13 照舊用她自己的身體）。不改她現有的動作：
    /// <list type="bullet">
    /// <item>東西放在她胸前的一個點（有模型時跟著胸口的骨頭走，坐著、站著都一樣）；沒有模型（膠囊）時放在膠囊前面同樣的高度。</item>
    /// <item>有模型時，手用 Animator 的 IK 移到東西兩側（<see cref="HandWeight"/>，不是 1：手臂還是照動畫有一點擺動）。
    /// 必須掛在有 Animator 的物件上（VRM 根節點），OnAnimatorIK 才會被呼叫；Base Layer 已經開了 IK Pass（CharacterGaze 也用）。</item>
    /// <item>沒有拿東西時（<see cref="Release"/>）什麼都不做，IK 的權重是 0：和沒有這個元件一樣。</item>
    /// </list>
    /// 用法：<c>CharacterHold.On(actor).Hold(prop, twoHands)</c>；東西由呼叫的人建立、刪掉（<see cref="Release"/> 只放開，不刪）。
    /// 需要看她本人才驗得了（手的位置、會不會穿過身體）：主專案驗。
    /// </summary>
    public sealed class CharacterHold : MonoBehaviour
    {
        /// <summary>東西在胸口前面多遠（公尺）、比胸口低多少（捧著東西的手在胸口下面一點）。</summary>
        public const float ForwardFromChest = 0.26f;
        public const float BelowChest = 0.16f;
        /// <summary>兩隻手離東西中心多遠（左右各一邊）。</summary>
        public const float HandSpread = 0.06f;
        /// <summary>手的 IK 權重。</summary>
        public const float HandWeight = 0.85f;
        /// <summary>沒有模型（膠囊）時東西的位置（在根物件的座標裡：膠囊的胸口前面）。</summary>
        public static readonly Vector3 PlaceholderHoldPoint = new Vector3(0f, 1.05f, 0.26f);

        Animator _animator;
        Transform _prop;
        bool _twoHands;
        bool _handsTogether;

        /// <summary>現在拿著的東西；沒有是 null。</summary>
        public Transform Prop => _prop;
        /// <summary>現在有沒有在拿東西（或兩隻手合在胸前）。</summary>
        public bool IsHolding => _prop != null || _handsTogether;

        /// <summary>這個角色的掛勾（沒有就加一個）。有模型時掛在 Animator 那個物件上。</summary>
        public static CharacterHold On(CharacterActor actor)
        {
            if (actor == null) return null;
            CharacterHold hold = actor.GetComponent<CharacterHold>();
            if (hold == null) hold = actor.gameObject.AddComponent<CharacterHold>();
            hold._animator = actor.Body != null ? actor.Body.Animator : null;
            return hold;
        }

        /// <summary>
        /// 拿著這個東西：放到胸前的那一點（東西的原點對準那一點）；twoHands：兩隻手捧著，不然只用右手。
        /// tilt：東西相對於她身體的轉向（例如看書時書的上緣往她那邊倒）；沒有給就和她的身體同一個方向。
        /// </summary>
        public void Hold(Transform prop, bool twoHands, Quaternion? tilt = null)
        {
            _prop = prop;
            _twoHands = twoHands;
            _handsTogether = false;
            _tilt = tilt ?? Quaternion.identity;
            if (_prop == null) return;
            _prop.SetParent(transform, true);
            Place();
        }

        Quaternion _tilt = Quaternion.identity;

        /// <summary>兩隻手合在胸前（搓手），沒有拿東西。</summary>
        public void HandsTogether()
        {
            _prop = null;
            _handsTogether = true;
            _twoHands = true;
        }

        /// <summary>放開（東西不刪，由呼叫的人處理）。之後和沒有這個元件一樣。</summary>
        public void Release()
        {
            _prop = null;
            _handsTogether = false;
        }

        /// <summary>東西該在的位置（世界座標）：胸口前面、低一點；沒有模型時在膠囊前面。</summary>
        public Vector3 HoldPoint
        {
            get
            {
                Transform chest = _animator != null ? (_animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? _animator.GetBoneTransform(HumanBodyBones.Chest)) : null;
                if (chest == null) return transform.TransformPoint(PlaceholderHoldPoint);
                return chest.position + transform.forward * ForwardFromChest - Vector3.up * BelowChest;
            }
        }

        void LateUpdate()
        {
            if (_prop != null) Place();
        }

        void Place()
        {
            _prop.position = HoldPoint;
            _prop.rotation = transform.rotation * _tilt;
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null || layerIndex != 0) return;
            float weight = IsHolding ? HandWeight : 0f;
            Vector3 center = HoldPoint;
            Vector3 side = transform.right * HandSpread;
            SetHand(AvatarIKGoal.RightHand, center + side, weight);
            SetHand(AvatarIKGoal.LeftHand, center - side, _twoHands ? weight : 0f);
        }

        void SetHand(AvatarIKGoal goal, Vector3 position, float weight)
        {
            _animator.SetIKPositionWeight(goal, weight);
            if (weight > 0f) _animator.SetIKPosition(goal, position);
        }
    }
}
