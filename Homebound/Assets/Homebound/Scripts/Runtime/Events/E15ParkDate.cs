using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E15 公園（M5 第五批，約會的去處）：她答應一起出去、選了公園之後，兩個人並肩坐在池邊的長椅上聊天。
    /// 你在她旁邊的座位（date_seat_player）坐下時由通勤流程開始。台詞在 E15_ParkDate.yarn：前三次各有不同的話題（旗標 park_1..3），
    /// 之後看她當天的心情；每次都剛好一個 <c>relate 2 4 3</c>（和咖啡廳一樣，路線的數學不用重算）。
    /// <para>
    /// 小互動（販賣機）：你可以先在入口旁的自動販賣機買一罐（<see cref="ParkVendingMachine"/>），拿著坐下；台詞用 held_drink() 接話。
    /// 你選了遞給她時，對話裡的 <c>&lt;&lt;event give_drink&gt;&gt;</c> 照 E1 還員工證的同一套做法：玩家的 Offer 意圖經過意圖路由器交給她
    /// （她的 <see cref="CharacterPresence"/>），由她收下（這個事件是 <see cref="IItemReceiver"/>，只收販賣機的飲料、只收一罐）。
    /// 收下之後罐子放在她旁邊的長椅上。沒買也完全沒關係，她會提一句那台販賣機。
    /// </para>
    /// 兩個檢查（DESIGN.md §1.6）：
    /// <list type="number">
    /// <item>沒有任何接觸：遞東西是 R13 白名單裡的動作；收下東西本身不改任何數值（數值只來自對話的 relate），戒心、個人空間的事件數都不變。</item>
    /// <item>其他遊客只是背景，沒有任何「被看到」的判斷或玩法（R15）。</item>
    /// </list>
    /// 販賣機只有咖啡、茶、可可，沒有酒（R8）；公園裡沒有兒童遊樂設施、沒有未成年的角色（R3）。
    /// </summary>
    public sealed class E15ParkDate : EventScript, IItemReceiver
    {
        public const string EventId = "E15_park_date";
        public const string Node = "E15_Start";
        /// <summary>對話的 <c>&lt;&lt;event give_drink&gt;&gt;</c>：把你手上的飲料遞給她。</summary>
        public const string GiveDrinkAction = "give_drink";
        /// <summary>她收下的罐子放在她旁邊的長椅上：從她的座墊中心往外（離你遠的那一邊）多遠、往前多遠（公尺）。</summary>
        public const float CanOutward = 0.24f;
        public const float CanForward = 0.04f;

        CharacterPresence _presence;

        /// <summary>她收下的那一罐；還沒收下是 null。</summary>
        public ParkDrinkCan Received { get; private set; }

        protected override void OnBegin()
        {
            Run();
        }

        async void Run()
        {
            await RunDialogueAsync(Node);
            if (this != null) Finish();
        }

        protected override bool OnDialogueAction(string name)
        {
            if (name != GiveDrinkAction) return false;
            GiveDrink();
            return true;
        }

        /// <summary>
        /// 遞給她：她這時候願意收販賣機的飲料（<see cref="CharacterPresence.Receiver"/>），玩家拿著飲料的那隻手送出 Offer 意圖
        /// （和桌面對準她按 E、VR 把手伸向她是同一個意圖，經過意圖路由器）。手上沒有飲料、她不在時什麼都不做。
        /// </summary>
        void GiveDrink()
        {
            CharacterActor her = Character;
            _presence = her != null ? her.GetComponent<CharacterPresence>() : null;
            HandSide? hand = ParkDrinkCan.HandHolding(Runner.Router);
            if (_presence == null || hand == null)
            {
                Debug.LogWarning(_presence == null ? "E15：她不在，沒有遞飲料" : "E15：你手上沒有販賣機的飲料，沒有遞");
                return;
            }
            _presence.Receiver = this;
            IntentResult result = Runner.Router.Submit(Intent.Offer(hand.Value, _presence));
            if (ReferenceEquals(_presence.Receiver, this)) _presence.Receiver = null;
            if (!result.Accepted) Debug.LogWarning("E15：她沒有收下飲料：" + result.Reason);
        }

        public bool Accepts(IGrabbable item, out string reason)
        {
            if (Received != null)
            {
                reason = "她已經有一罐了";
                return false;
            }
            if (ParkDrinkCan.Of(item) == null)
            {
                reason = "這不是販賣機的飲料";
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public void OnReceived(IGrabbable item)
        {
            ParkDrinkCan can = ParkDrinkCan.Of(item);
            if (_presence != null && ReferenceEquals(_presence.Receiver, this)) _presence.Receiver = null;
            if (can == null) return;
            Received = can;
            PutOnTheBenchBesideHer(can);
        }

        protected override void OnFinish()
        {
            if (_presence != null && ReferenceEquals(_presence.Receiver, this)) _presence.Receiver = null;
        }

        /// <summary>
        /// 罐子放在她旁邊的長椅上：她那一格座墊、離你遠的那一邊（長椅的端頭那一側），座面上站著。
        /// 找不到她的座位時（不是在公園）就收起來，和 E1 收下員工證一樣。
        /// </summary>
        void PutOnTheBenchBesideHer(ParkDrinkCan can)
        {
            LocationRoot location = LocationRoot.Current;
            SeatSpot hers = null, mine = null;
            if (location != null)
                foreach (SeatSpot seat in location.GetComponentsInChildren<SeatSpot>())
                {
                    if (seat.name == ParkSpec.HeroineDateSeatName) hers = seat;
                    else if (seat.name == ParkSpec.PlayerDateSeatName) mine = seat;
                }
            if (hers == null)
            {
                can.GiveTo(can.transform.position, can.transform.rotation, location != null ? location.transform : null);
                can.gameObject.SetActive(false);
                return;
            }
            can.GiveTo(SpotBesideHer(hers, mine), Quaternion.LookRotation(hers.FacingDirection, Vector3.up), location.transform);
        }

        /// <summary>
        /// 她那一格座墊上、離你的座位遠的那一邊放罐子的位置（罐子的中心）：往外 <see cref="CanOutward"/>、往前 <see cref="CanForward"/>，
        /// 罐底貼著座面。沒有你的座位時往她的左手邊。
        /// </summary>
        public static Vector3 SpotBesideHer(SeatSpot hers, SeatSpot mine)
        {
            Vector3 outward = -hers.RightDirection;
            if (mine != null)
            {
                Vector3 away = hers.SeatCenter - mine.SeatCenter;
                away.y = 0f;
                if (away.sqrMagnitude > 1e-6f) outward = away.normalized;
            }
            Vector3 spot = hers.SeatCenter + outward * CanOutward + hers.FacingDirection * CanForward;
            spot.y = hers.SurfaceHeight + ParkDrinkCan.Height / 2f;
            return spot;
        }
    }
}
