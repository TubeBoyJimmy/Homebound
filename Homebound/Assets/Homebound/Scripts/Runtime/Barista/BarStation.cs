using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 一個咖啡吧台（DESIGN.md §5 M5 第五批）：上面所有器材和工具的清單，以及它們共用的東西——
    /// 意圖路由器（VR 的敲渣要送出「使用」的意圖）、咖啡的數字、手感的數字、震動。
    /// 器材自己不去找 GameRoot：誰建這個吧台（咖啡廳、測試）誰把這些交進來。
    /// </summary>
    public sealed class BarStation : MonoBehaviour
    {
        readonly List<Material> _ownedMaterials = new List<Material>();
        readonly List<UnityEngine.Object> _ownedAssets = new List<UnityEngine.Object>();

        public InteractionRouter Router { get; private set; }
        public CoffeeSettings Coffee { get; private set; }
        public BaristaFeel Feel { get; private set; }

        public readonly List<EspressoGroup> Groups = new List<EspressoGroup>();
        public readonly List<Portafilter> Portafilters = new List<Portafilter>();
        public readonly List<Cup> Cups = new List<Cup>();
        public readonly List<ServingSpot> ServingSpots = new List<ServingSpot>();
        public readonly List<ItemSocket> Sockets = new List<ItemSocket>();
        public GrinderByWeight Grinder { get; internal set; }
        public ItemSocket TampMat { get; internal set; }
        public Tamper Tamper { get; internal set; }
        public KnockBox KnockBox { get; internal set; }
        // 手沖
        public Ek43Grinder Ek43 { get; internal set; }
        public PourOverStation PourOver { get; internal set; }
        public BeanCup BeanCup { get; internal set; }
        public CatchCup CatchCup { get; internal set; }
        public Kettle Kettle { get; internal set; }
        public Server Server { get; internal set; }

        /// <summary>VR 的震動（手、強度 0–1、秒）。桌面和測試是 null。</summary>
        public Action<HandSide, float, float> Haptics { get; set; }
        /// <summary>
        /// 所有吧台共用的震動（VR 玩家建立時登記、離開時清掉）：個別的吧台沒有設 <see cref="Haptics"/> 時用這個。
        /// Runtime 不引用 VR 組件，所以由 VR 那邊把方法交進來。
        /// </summary>
        public static Action<HandSide, float, float> GlobalHaptics { get; set; }

        /// <summary>有一杯放到出杯的位置了。</summary>
        public event Action<ServingSpot, Cup> Served;

        public void Init(InteractionRouter router, CoffeeSettings coffee, BaristaFeel feel)
        {
            Router = router ?? throw new ArgumentNullException(nameof(router));
            Coffee = coffee ?? new CoffeeSettings();
            Feel = feel ?? new BaristaFeel();
        }

        public IntentResult Submit(Intent intent)
        {
            return Router.Submit(intent);
        }

        public void Pulse(HandSide hand, float strength)
        {
            (Haptics ?? GlobalHaptics)?.Invoke(hand, strength, Feel.hapticSeconds);
        }

        internal void NotifyServed(ServingSpot spot, Cup cup)
        {
            Served?.Invoke(spot, cup);
        }

        /// <summary>basket 附近（seatRadius 內）、而且收得下這支把手的沖煮頭；沒有就是 null。</summary>
        public EspressoGroup FindGroupNear(Vector3 basket, Portafilter portafilter)
        {
            EspressoGroup best = null;
            float bestDistance = Feel.groupSeatRadius;
            foreach (EspressoGroup group in Groups)
            {
                if (group == null) continue;
                float distance = Vector3.Distance(basket, group.SeatPoint);
                if (distance > bestDistance || !group.Seat.CanReceive(portafilter, out _)) continue;
                best = group;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>這個吧台自己產生的材質（吧台刪掉時一起釋放）。</summary>
        public Material Own(Material material)
        {
            if (material != null) _ownedMaterials.Add(material);
            return material;
        }

        /// <summary>這個吧台自己產生的網格、貼圖（吧台刪掉時一起釋放）。</summary>
        public T OwnAsset<T>(T asset) where T : UnityEngine.Object
        {
            if (asset != null) _ownedAssets.Add(asset);
            return asset;
        }

        /// <summary>登記了幾個自己產生的材質、網格和貼圖（測試用）。</summary>
        public int OwnedCount => _ownedMaterials.Count + _ownedAssets.Count;

        /// <summary>把所有工具放回原位（事件開始、結束時整理吧台）。拿在手上的不動。</summary>
        public void TidyUp()
        {
            foreach (Portafilter p in Portafilters)
                if (p != null && !p.IsHeld) p.ReturnHomeNow();
            foreach (Cup c in Cups)
                if (c != null && !c.IsHeld) c.ReturnHomeNow();
            foreach (CarryItem item in new CarryItem[] { Tamper, BeanCup, CatchCup, Kettle, Server })
                if (item != null && !item.IsHeld) item.ReturnHomeNow();
        }

        /// <summary>
        /// 重新開店：工具回原位、杯子和下壺倒空、把手清掉粉、豆杯重新裝豆、濾杯換新的濾紙（事件開始前、每天第一次進吧台時）。
        /// 拿在手上的東西不動。
        /// </summary>
        public void Reopen()
        {
            TidyUp();
            foreach (Portafilter p in Portafilters)
                if (p != null && !p.IsHeld) p.Knock();
            foreach (Cup c in Cups)
                if (c != null && !c.IsHeld) c.Empty();
            if (Server != null && !Server.IsHeld) Server.Empty();
            if (CatchCup != null && !CatchCup.IsHeld) CatchCup.Empty();
            if (BeanCup != null && !BeanCup.IsHeld) BeanCup.Refill();
            if (PourOver != null) PourOver.ChangeFilter();
        }

        void OnDestroy()
        {
            foreach (Material m in _ownedMaterials)
                if (m != null) Destroy(m);
            _ownedMaterials.Clear();
            foreach (UnityEngine.Object asset in _ownedAssets)
                if (asset != null) Destroy(asset);
            _ownedAssets.Clear();
        }
    }
}
