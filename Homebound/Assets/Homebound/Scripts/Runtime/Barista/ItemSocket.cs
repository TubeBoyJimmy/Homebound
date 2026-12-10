using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 放置點（DESIGN.md §5 M5 第五批）：工具放上去會留在那裡的位置——磨豆機的把手架、填壓墊、滴水盤上放杯子的位置、出杯的位置。
    /// <list type="bullet">
    /// <item>它是一個「可以收東西的對象」（<see cref="IOfferRecipient"/>），所以把工具放上去就是現有的「遞」這個意圖：
    /// 桌面是拿著工具對準它按 E；VR 是在它旁邊放開握把（見 VrHand）。它不是角色，R13 的白名單和它無關。</item>
    /// <item>一次只放一個；收哪幾種工具由 <see cref="Setup"/> 決定；器材可以再加條件（<see cref="Gate"/>）。</item>
    /// <item>空著的時候有一個小碰撞體讓準心對得到；放了東西之後關掉，準心對到的是上面的東西。</item>
    /// </list>
    /// </summary>
    public class ItemSocket : MonoBehaviour, IOfferRecipient, Homebound.Runtime.Locations.IAuditAimTarget
    {
        static readonly List<ItemSocket> ActiveList = new List<ItemSocket>();

        [SerializeField] string displayName = "放置點";

        ItemKind[] _accepts = Array.Empty<ItemKind>();
        float _captureRadius = 0.12f;
        Collider _collider;

        public string InteractableName => displayName;
        public CarryItem Occupant { get; private set; }
        /// <summary>
        /// 地點的共通檢查用：放了東西時，準心對到的是上面那個東西。
        /// 吧台第二輪 B 段：<see cref="AuditAimOverride"/> 可以改成別的（關著的牛奶冰箱裡的門架：要先對準冰箱的門打開）。
        /// </summary>
        public Component AuditAimTarget
        {
            get
            {
                Component instead = AuditAimOverride?.Invoke();
                return instead != null ? instead : Occupant;
            }
        }
        /// <summary>共通檢查「準心對得到」時改檢查誰（null 照舊）。</summary>
        public Func<Component> AuditAimOverride { get; set; }
        public float CaptureRadius => _captureRadius;
        /// <summary>這個放置點是哪一台器材的（例如沖煮頭）；沒有就是 null。</summary>
        public object Owner { get; set; }
        /// <summary>器材自己的條件：回傳不能放的原因，null 代表可以（例如把手裡還有舊的粉餅，磨豆機不收）。</summary>
        public Func<CarryItem, string> Gate { get; set; }
        /// <summary>
        /// 拿著「這裡不收」的東西對準它時要說的話（第八批 bar1：例如拿著接粉杯對準還沒放濾紙的濾杯，說「濾杯裡還沒有濾紙」，
        /// 而不是「這個東西不能放在這裡」）。回傳 null 就用原本那一句。
        /// </summary>
        public Func<CarryItem, string> OtherItemReason { get; set; }
        /// <summary>這是哪一種地方（聲音挑放下的聲音用；第八批 bar1）。</summary>
        public BarSurface Surface { get; set; } = BarSurface.Counter;
        /// <summary>
        /// 空的東西放上來時倒扣（吧台第二輪，使用者 2026-12-10 18:55：「咖啡機上的杯子應該要反著蓋住」）：兩台溫杯區上的杯子、橡膠墊上的奶缸。
        /// 裝著東西的照樣正放（不會倒掉）；東西變空了會再擺一次（<see cref="Repose"/>）。
        /// </summary>
        public bool InvertsEmpty { get; set; }
        /// <summary>放上來時往上墊高多少（公尺；吧台第二輪：卡布杯放到出杯的位置時墊一個杯碟）。照東西決定，回傳 0 就是不墊。</summary>
        public Func<CarryItem, float> Lift { get; set; }

        public event Action<CarryItem> Placed;
        public event Action<CarryItem> Taken;

        public void Setup(string socketName, float captureRadius, params ItemKind[] accepts)
        {
            displayName = socketName;
            _captureRadius = captureRadius;
            _accepts = accepts ?? Array.Empty<ItemKind>();
        }

        void Awake()
        {
            _collider = GetComponent<Collider>();
        }

        void OnEnable()
        {
            if (!ActiveList.Contains(this)) ActiveList.Add(this);
        }

        void OnDisable()
        {
            ActiveList.Remove(this);
        }

        public bool Accepts(ItemKind kind)
        {
            return Array.IndexOf(_accepts, kind) >= 0;
        }

        public bool CanReceive(IGrabbable item, out string reason)
        {
            if (!(item is CarryItem carried) || !Accepts(carried.Kind))
            {
                reason = (item is CarryItem other ? OtherItemReason?.Invoke(other) : null) ?? "這個東西不能放在這裡";
                return false;
            }
            if (Occupant != null && Occupant != carried)
            {
                reason = "這裡已經有東西了";
                return false;
            }
            reason = Gate?.Invoke(carried);
            return reason == null;
        }

        public void Receive(IGrabbable item)
        {
            Place((CarryItem)item);
        }

        /// <summary>把東西放上來（一開始擺放也用這個）。它的原點會對到這個放置點。</summary>
        public void Place(CarryItem item)
        {
            if (item == null) return;
            if (item.Socket != null && item.Socket != this) item.Socket.NotifyTaken(item);
            Occupant = item;
            item.Socket = this;
            item.transform.SetParent(transform, false);
            PoseFor(item, out Vector3 position, out Quaternion rotation);
            item.transform.localPosition = position;
            item.transform.localRotation = rotation;
            item.SetColliders(true);
            if (_collider == null) _collider = GetComponent<Collider>();
            if (_collider != null) _collider.enabled = false;
            item.OnPlaced(this);
            Placed?.Invoke(item);
        }

        /// <summary>
        /// 東西放在這裡時的位置和方向（放置點的座標）：平常原點對到放置點、方向一樣；倒扣的放置點上空的東西翻過來（杯口朝下，原點＝底在上面）；
        /// 要墊高的東西往上墊（<see cref="Lift"/>）。
        /// </summary>
        public void PoseFor(CarryItem item, out Vector3 localPosition, out Quaternion localRotation)
        {
            localPosition = Vector3.zero;
            localRotation = Quaternion.identity;
            if (item == null) return;
            if (InvertsEmpty && item is IRestsInverted inverted && inverted.RestsInverted)
            {
                // 繞 X 轉半圈：杯口朝下、耳朵還在右邊（+X）
                localRotation = Quaternion.Euler(180f, 0f, 0f);
                localPosition = Vector3.up * inverted.InvertedHeight;
                return;
            }
            float lift = Lift != null ? Lift(item) : 0f;
            if (lift > 0f) localPosition = Vector3.up * lift;
        }

        /// <summary>東西還在這裡，但狀態變了（例如杯子倒空了）：照 <see cref="PoseFor"/> 重新擺一次。</summary>
        public void Repose(CarryItem item)
        {
            if (item == null || Occupant != item || item.IsHeld) return;
            PoseFor(item, out Vector3 position, out Quaternion rotation);
            if (item.transform.localPosition == position && item.transform.localRotation == rotation) return;
            item.transform.localPosition = position;
            item.transform.localRotation = rotation;
        }

        /// <summary>上面的東西被拿走了（CarryItem 被抓起來時呼叫）。</summary>
        internal void NotifyTaken(CarryItem item)
        {
            if (Occupant != item) return;
            Occupant = null;
            item.Socket = null;
            if (_collider == null) _collider = GetComponent<Collider>();
            if (_collider != null) _collider.enabled = true;
            Taken?.Invoke(item);
        }

        /// <summary>VR：item 現在的位置附近（各放置點自己的吸附距離內）、而且收得下它的放置點；沒有就是 null。</summary>
        public static ItemSocket FindFor(CarryItem item)
        {
            if (item == null) return null;
            Vector3 point = item.PlugPoint;
            ItemSocket best = null;
            float bestDistance = float.MaxValue;
            foreach (ItemSocket socket in ActiveList)
            {
                if (socket == null || !socket.isActiveAndEnabled) continue;
                float distance = Vector3.Distance(point, socket.transform.position);
                if (distance > socket._captureRadius || distance >= bestDistance) continue;
                if (!socket.CanReceive(item, out _)) continue;
                best = socket;
                bestDistance = distance;
            }
            return best;
        }
    }
}
