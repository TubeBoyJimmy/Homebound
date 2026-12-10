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
        // 第八批 bar1
        /// <summary>濾紙（吧台上只有一張拿得起來的：平常在那一疊上面）。</summary>
        public FilterPaper Filter { get; internal set; }
        /// <summary>濾紙桶。</summary>
        public FilterBin FilterBin { get; internal set; }
        /// <summary>擦粉碗的乾毛巾。</summary>
        public BarTowel Towel { get; internal set; }
        /// <summary>順序指引（店長的筆記）。</summary>
        public BarGuide Guide { get; internal set; }
        /// <summary>「這裡該出聲」的時刻（接聲音的人訂閱這裡；這一段不播任何聲音）。</summary>
        public BarSoundEvents Sound { get; } = new BarSoundEvents();
        // 吧台第二輪 B 段：牛奶、熱水、可可
        /// <summary>奶缸（平常倒扣在 Strada 右邊的小橡膠墊上）。</summary>
        public MilkPitcher Pitcher { get; internal set; }
        /// <summary>四支蒸氣管（0 Strada 左、1 Strada 右、2 Leva 左、3 Leva 右）。</summary>
        public readonly List<SteamWand> SteamWands = new List<SteamWand>();
        /// <summary>兩支熱水出水管（0 Strada、1 Leva）。</summary>
        public readonly List<HotWaterTap> HotWaterTaps = new List<HotWaterTap>();
        public MilkFridge Fridge { get; internal set; }
        public SteamTowel SteamTowel { get; internal set; }
        public CocoaCanister Cocoa { get; internal set; }
        public CocoaScoop CocoaScoop { get; internal set; }
        public StirSpoon StirSpoon { get; internal set; }
        /// <summary>打奶泡、熱可可、這些操作的手感的數字（<see cref="CoffeeSettings.milk"/>；舊的設定沒有這一欄時用預設值）。</summary>
        public MilkSettings Milk => Coffee != null && Coffee.milk != null ? Coffee.milk : (_fallbackMilk ??= new MilkSettings());
        MilkSettings _fallbackMilk;

        /// <summary>吧台給你的一句提醒（例如「蒸氣管上次打完沒擦」）：步驟卡、筆記本上顯示幾秒。</summary>
        public string Hint { get; private set; } = string.Empty;
        public float HintAt { get; private set; } = -100f;
        public event Action<string> Hinted;

        public void ShowHint(string text)
        {
            Hint = text ?? string.Empty;
            HintAt = Time.time;
            Hinted?.Invoke(Hint);
        }

        /// <summary>一張濾紙丟進了濾紙桶（used：是不是用過的）。</summary>
        public event Action<bool> FilterDiscarded;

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

        internal void NotifyFilterDiscarded(bool used)
        {
            FilterDiscarded?.Invoke(used);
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
            foreach (CarryItem item in new CarryItem[] { Tamper, BeanCup, CatchCup, Kettle, Server, Pitcher, SteamTowel, CocoaScoop, StirSpoon })
                if (item != null && !item.IsHeld) item.ReturnHomeNow();
            if (Fridge != null)
            {
                foreach (MilkBottle bottle in Fridge.Bottles)
                    if (bottle != null && !bottle.IsHeld) bottle.ReturnHomeNow();
                Fridge.CloseNow();
            }
            foreach (HotWaterTap tap in HotWaterTaps)
                if (tap != null) tap.Close();
        }

        /// <summary>
        /// 重新開店：工具回原位、杯子和下壺倒空、把手清掉粉（粉碗是乾淨的）、豆杯重新裝豆、濾杯清空（事件開始前、每天第一次進吧台時）。
        /// 第八批 bar1：以前會直接換好新的濾紙；現在濾杯是空的，濾紙回到那一疊上面，要自己折、自己放（使用者第 7 點）。
        /// 拿在手上的東西不動。
        /// </summary>
        public void Reopen()
        {
            TidyUp();
            foreach (Portafilter p in Portafilters)
                if (p != null && !p.IsHeld) p.ResetClean();
            foreach (Cup c in Cups)
                if (c != null && !c.IsHeld) c.Empty();
            if (Server != null && !Server.IsHeld) Server.Empty();
            if (CatchCup != null && !CatchCup.IsHeld) CatchCup.Empty();
            if (BeanCup != null && !BeanCup.IsHeld) BeanCup.Refill();
            if (PourOver != null) PourOver.ChangeFilter();
            if (Filter != null) Filter.ResetToStack();
            // 吧台第二輪：奶缸洗好倒扣、新的牛奶、蒸氣管擦乾淨
            if (Pitcher != null && !Pitcher.IsHeld) Pitcher.Empty();
            if (Fridge != null)
                foreach (MilkBottle bottle in Fridge.Bottles)
                    if (bottle != null) bottle.Refill();
            foreach (SteamWand wand in SteamWands)
                if (wand != null) wand.ResetClean();
            if (Guide != null) Guide.ResetRuns();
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
