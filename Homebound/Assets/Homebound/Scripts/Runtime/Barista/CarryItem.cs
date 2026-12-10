using System;
using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>吧台上拿得起來的東西是哪一種（放置點用這個決定收不收）。只往後加（吧台第二輪：奶缸、牛奶瓶、量匙、攪拌匙；濕毛巾用 Towel）。</summary>
    public enum ItemKind { Portafilter, Tamper, Cup, CatchCup, Kettle, BeanCup, Server, Filter, Towel, Pitcher, MilkBottle, Scoop, Spoon }

    /// <summary>
    /// 咖啡吧台上拿在手上的工具（DESIGN.md §5 M5 第五批）：沖煮把手、填壓器、杯子、水壺……
    /// <list type="bullet">
    /// <item>抓起來跟著手走（<see cref="ICarried"/>）；拿著時關掉碰撞體，不擋準心。</item>
    /// <item>放到放置點（<see cref="ItemSocket"/>）就留在那裡：桌面是「遞給放置點」（Offer），VR 是在放置點旁邊放開握把。</item>
    /// <item>放開時不在任何放置點：飛回原位（一開始擺的地方）。吧台上的工具不會掉到地上找不到。</item>
    /// </list>
    /// 物件的原點就是它「放著時的支點」（把手的濾杯中心、杯子的杯底中心），放置點把它的原點對到自己身上；
    /// 拿在手上時的位置和角度另外用 <see cref="SetGrip"/> 設定（讓握柄對到手）。
    /// </summary>
    public class CarryItem : MonoBehaviour, ICarried
    {
        [SerializeField] string displayName = "物品";
        [SerializeField] ItemKind kind;

        Vector3 _gripPosition;
        Quaternion _gripRotation = Quaternion.identity;
        Transform _homeParent;
        Vector3 _homeLocalPosition;
        Quaternion _homeLocalRotation = Quaternion.identity;
        ItemSocket _homeSocket;
        Collider[] _colliders;
        float _returnSeconds = 0.25f;
        float _returnT = -1f;
        Vector3 _returnFrom;
        Quaternion _returnFromRotation;
        Vector3 _lastPosition;

        public string InteractableName => displayName;
        public ItemKind Kind => kind;
        public bool IsHeld { get; private set; }
        public HandSide HeldBy { get; private set; }
        /// <summary>現在放在哪個放置點（沒有就是 null）。</summary>
        public ItemSocket Socket { get; internal set; }
        /// <summary>正在飛回原位。</summary>
        public bool IsReturning => _returnT >= 0f;
        /// <summary>拿在手上時的速度（世界座標，公尺／秒；VR 的敲渣用）。</summary>
        public Vector3 Velocity { get; private set; }
        /// <summary>用來和放置點比距離的點（預設是原點）。</summary>
        public virtual Vector3 PlugPoint => transform.position;

        public event Action<CarryItem> Grabbed;
        public event Action<CarryItem> Dropped;

        public void Setup(string itemName, ItemKind itemKind, float returnSeconds)
        {
            displayName = itemName;
            kind = itemKind;
            _returnSeconds = Mathf.Max(0f, returnSeconds);
        }

        /// <summary>拿在手上時，物件相對於手的位置和角度。</summary>
        public void SetGrip(Vector3 localPosition, Quaternion localRotation)
        {
            _gripPosition = localPosition;
            _gripRotation = localRotation;
        }

        /// <summary>原位是哪一個放置點（沒有就是 null）。</summary>
        public ItemSocket HomeSocket => _homeSocket;

        /// <summary>
        /// 把原位換成另一個放置點（第八批 bar1：濾紙放進濾杯之後，放開時要回到濾杯，不是回到那一疊濾紙上）。
        /// 東西的原點對到那個放置點、方向和它一樣。
        /// </summary>
        public void SetHome(ItemSocket socket)
        {
            if (socket == null) return;
            _homeSocket = socket;
            _homeParent = socket.transform;
            _homeLocalPosition = Vector3.zero;
            _homeLocalRotation = Quaternion.identity;
        }

        /// <summary>把現在的位置記成原位（放在放置點裡時，原位就是那個放置點）。</summary>
        public void SetHomeHere()
        {
            _homeSocket = Socket;
            _homeParent = Socket != null ? Socket.transform : transform.parent;
            _homeLocalPosition = transform.localPosition;
            _homeLocalRotation = transform.localRotation;
        }

        protected virtual void Awake()
        {
            _colliders = GetComponentsInChildren<Collider>(true);
            _lastPosition = transform.position;
        }

        /// <summary>建造器加完碰撞體之後呼叫（Awake 時還沒有子物件）。</summary>
        public void RefreshColliders()
        {
            _colliders = GetComponentsInChildren<Collider>(true);
        }

        public virtual void OnGrabbed(HandSide hand)
        {
            IsHeld = true;
            HeldBy = hand;
            _returnT = -1f;
            if (Socket != null) Socket.NotifyTaken(this);
            SetColliders(false);
            _lastPosition = transform.position;
            Velocity = Vector3.zero;
            Grabbed?.Invoke(this);
        }

        public virtual void OnReleased(HandSide hand)
        {
            IsHeld = false;
            Velocity = Vector3.zero;
        }

        public virtual void AttachTo(Transform anchor)
        {
            transform.SetParent(anchor, false);
            transform.localPosition = _gripPosition;
            transform.localRotation = _gripRotation;
        }

        /// <summary>放開了、沒有放到任何放置點：飛回原位。</summary>
        public virtual void Detach()
        {
            transform.SetParent(_homeParent, true);
            SetColliders(true);
            Dropped?.Invoke(this);
            if (_returnSeconds <= 0f)
            {
                ArriveHome();
                return;
            }
            _returnT = 0f;
            _returnFrom = transform.position;
            _returnFromRotation = transform.rotation;
        }

        /// <summary>馬上回到原位（不演飛回去的過程）。</summary>
        public void ReturnHomeNow()
        {
            if (IsHeld) return;
            if (Socket != null) Socket.NotifyTaken(this);
            transform.SetParent(_homeParent, true);
            ArriveHome();
        }

        protected virtual void Update()
        {
            if (IsHeld)
            {
                float dt = Time.deltaTime;
                if (dt > 1e-5f) Velocity = (transform.position - _lastPosition) / dt;
                _lastPosition = transform.position;
                return;
            }
            if (_returnT < 0f) return;
            _returnT += Time.deltaTime / Mathf.Max(0.01f, _returnSeconds);
            Vector3 targetPosition = _homeParent != null ? _homeParent.TransformPoint(_homeLocalPosition) : _homeLocalPosition;
            Quaternion targetRotation = _homeParent != null ? _homeParent.rotation * _homeLocalRotation : _homeLocalRotation;
            if (_homeSocket != null)
            {
                // 原位是放置點：照它現在會怎麼放（吧台第二輪：溫杯區的空杯倒扣、裝著東西的正放）
                _homeSocket.PoseFor(this, out Vector3 localPosition, out Quaternion localRotation);
                targetPosition = _homeSocket.transform.TransformPoint(localPosition);
                targetRotation = _homeSocket.transform.rotation * localRotation;
            }
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_returnT));
            transform.SetPositionAndRotation(Vector3.Lerp(_returnFrom, targetPosition, t), Quaternion.Slerp(_returnFromRotation, targetRotation, t));
            if (_returnT >= 1f) ArriveHome();
        }

        void ArriveHome()
        {
            _returnT = -1f;
            // 原位是一個放置點、而且現在空著：照正常的「放上去」走（它會通知器材）；被別的東西佔住時就擺在原本的位置
            if (_homeSocket != null && _homeSocket.Occupant == null && _homeSocket.CanReceive(this, out _))
            {
                _homeSocket.Place(this);
                return;
            }
            transform.SetParent(_homeParent, false);
            transform.localPosition = _homeLocalPosition;
            transform.localRotation = _homeLocalRotation;
        }

        /// <summary>放到一個放置點上之後（位置、方向已經擺好；吧台第二輪：卡布杯放到出杯的位置時墊杯碟）。</summary>
        protected internal virtual void OnPlaced(ItemSocket socket)
        {
        }

        internal void SetColliders(bool on)
        {
            if (_colliders == null) return;
            foreach (Collider c in _colliders)
                if (c != null) c.enabled = on;
        }
    }
}
