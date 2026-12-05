using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Interactables
{
    /// <summary>
    /// 可以撿起來的物品（例如掉落的員工證）。拿在手上時跟著手走、不受物理影響；
    /// 放開後恢復物理，自然掉下去。掛上手、放下的動作由 PlayerHands 負責。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PickupItem : MonoBehaviour, IGrabbable
    {
        [SerializeField] string displayName = "物品";

        Rigidbody _body;
        Collider _collider;

        public string InteractableName => displayName;
        public bool IsHeld { get; private set; }

        public void SetDisplayName(string value)
        {
            displayName = value;
        }

        void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
            // 薄的物品掉落時可能穿過地板；這個模式在拿著（kinematic）和掉落時都適用
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        public void OnGrabbed(HandSide hand)
        {
            IsHeld = true;
            _body.isKinematic = true;
            if (_collider != null) _collider.enabled = false; // 拿著時不擋準心
        }

        public void OnReleased(HandSide hand)
        {
            IsHeld = false;
        }

        public void AttachTo(Transform anchor)
        {
            transform.SetParent(anchor, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        public void Detach()
        {
            transform.SetParent(null, true);
            if (_collider != null) _collider.enabled = true;
            _body.isKinematic = false;
        }
    }
}
