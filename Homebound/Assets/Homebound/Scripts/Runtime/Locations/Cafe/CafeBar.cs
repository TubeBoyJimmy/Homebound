using System.Linq;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳裡的咖啡吧台（第 2 版，DESIGN.md §5 M5 第五批）：把 <see cref="BarBench"/> 的器材和工具建在吧台西段的檯面上，
    /// 並管「吧台開不開放」——平常矮門關著、吧台裡面走不進去；借吧台（「一日店長」）時矮門打開，可走範圍多了通道和工作走道。
    /// <list type="bullet">
    /// <item>器材要用遊戲的意圖路由器和內容清單裡的咖啡數字：建的時候場景裡有 <see cref="GameRoot"/> 就用它的；
    /// 沒有（單獨預覽、地點的測試）就用自己的路由器和預設的數字，器材照樣看得到。</item>
    /// <item>她的吧台座位（<see cref="CafeSpec.HeroineBarSeatName"/>）和旁邊那一張也從這裡拿。</item>
    /// </list>
    /// 掛在地點的根物件上，由 CafeLocation 建。
    /// </summary>
    public sealed class CafeBar : MonoBehaviour
    {
        /// <summary>矮門打開時繞鉸鏈轉幾度（貼到北牆上）。</summary>
        const float GateOpenYaw = -90f;

        LocationRoot _root;
        Transform _gate;
        Collider _gateSolid;

        public BarStation Station { get; private set; }
        /// <summary>吧台的聲音（第八批 barsfx）：吧台的器材發的聲音事件接到聲音服務。</summary>
        public BarAudio BarAudio { get; private set; }
        /// <summary>吧台開放中：矮門打開、吧台裡面走得進去。</summary>
        public bool IsOpen { get; private set; }
        public SeatSpot HeroineSeat { get; private set; }
        public SeatSpot PlayerSeat { get; private set; }

        /// <summary>目前地點的咖啡吧台；不在咖啡廳時是 null。</summary>
        public static CafeBar Current => LocationRoot.Current != null ? LocationRoot.Current.GetComponent<CafeBar>() : null;

        public void Setup(LocationRoot root, Transform interior, Transform gate, Collider gateSolid)
        {
            _root = root;
            _gate = gate;
            _gateSolid = gateSolid;
            GameRoot game = FindAnyObjectByType<GameRoot>();
            InteractionRouter router = game != null && game.Router != null ? game.Router : new InteractionRouter();
            CoffeeSettings coffee = game != null && game.Content != null ? game.Content.CoffeeSettings() : new CoffeeSettings();
            BaristaFeel feel = game != null && game.Content != null ? game.Content.BaristaFeel() : new BaristaFeel();
            Station = BarBench.Build(interior, CafeSpec.BarOrigin, CafeSpec.BarRotation, router, coffee, feel, CreateVisuals());
            // 順序指引（第八批 bar1）：照點單選做法；步驟卡只在你站在吧台裡面時出現
            if (Station.Guide != null)
            {
                Station.Guide.OrderProvider = CurrentOrder;
                Station.Guide.ShowCard = () => IsOpen && PlayerInside(game);
            }
            // 吧台的聲音（第八批 barsfx）：一日店長、星期六打工、平常開著的吧台都是這一個吧台；矮門關著（沒有人在用）時沒有任何循環
            BarAudio = BarAudio.Attach(Station, game != null ? game.Audio : null);
            BarAudio.InUse = () => IsOpen;
            SeatSpot[] seats = root.GetComponentsInChildren<SeatSpot>();
            HeroineSeat = seats.FirstOrDefault(s => s.name == CafeSpec.HeroineBarSeatName);
            PlayerSeat = seats.FirstOrDefault(s => s.name == CafeSpec.PlayerBarSeatName);
            ApplyOpen(false);
        }

        /// <summary>吧台的外觀：義式、手沖各一半（還沒有精修版的那一半用方塊版）。</summary>
        static IBarVisuals CreateVisuals()
        {
            // 兩半都用精修的外觀（各自獨立：哪一半給 null，那一半就退回方塊版 BoxBarVisuals）
            return new BarVisuals(new RefinedEspressoVisuals(), new RefinedPourOverVisuals());
        }

        /// <summary>開放或關閉吧台：矮門、門的碰撞體、可走範圍一起換。玩家還在吧台裡面時不能關。</summary>
        public bool SetOpen(bool open, out string whyNot)
        {
            whyNot = null;
            if (open == IsOpen) return true;
            if (!open)
            {
                GameRoot game = FindAnyObjectByType<GameRoot>();
                Vector3? player = game != null && game.Rig != null && game.Rig.Body != null ? game.Rig.Body.position : (Vector3?)null;
                if (player.HasValue && InsideBar(player.Value))
                {
                    whyNot = "你還在吧台裡面";
                    return false;
                }
            }
            ApplyOpen(open);
            return true;
        }

        void ApplyOpen(bool open)
        {
            IsOpen = open;
            if (_gate != null) _gate.localRotation = Quaternion.Euler(0f, open ? GateOpenYaw : 0f, 0f);
            if (_gateSolid != null) _gateSolid.enabled = !open;
            if (_root != null) _root.SetWalkable(CafeSpec.CreateWalkable(open));
        }

        /// <summary>
        /// 現在的點單想要什麼（給順序指引）：一日店長進行中是她下一杯想喝的；否則是點單夾上最早的那一張（打工、參觀模式的吧台開放）；沒有就是空字串。
        /// 只讀，不改 E14 和點單的程式。
        /// </summary>
        static string CurrentOrder()
        {
            if (E14BarShift.InProgress && !string.IsNullOrEmpty(DrinkTasting.Next)) return DrinkTasting.Next;
            CafeOrders orders = CafeOrders.Current;
            if (orders == null || !orders.IsActive) return string.Empty;
            CafeOrders.Order first = null;
            foreach (CafeOrders.Order o in orders.Orders)
                if (o != null && !o.Done && (first == null || o.CreatedAt < first.CreatedAt)) first = o;
            return first != null ? first.Wanted ?? string.Empty : string.Empty;
        }

        static bool PlayerInside(GameRoot game)
        {
            if (game == null || game.Rig == null || game.Rig.Body == null) return true;
            return InsideBar(game.Rig.Body.position);
        }

        /// <summary>這個位置是不是在吧台裡面（工作走道，或進吧台的通道靠裡面的那一半）。</summary>
        public static bool InsideBar(Vector3 position)
        {
            var flat = new Vector2(position.x, position.z);
            return CafeSpec.CounterWorkArea.Contains(flat) || (CafeSpec.CounterEntry.Contains(flat) && position.x > CafeSpec.StaffGate.XMax);
        }
    }
}
