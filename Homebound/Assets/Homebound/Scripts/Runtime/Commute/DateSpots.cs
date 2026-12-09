using System;
using System.Collections.Generic;
using Homebound.Core;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Phone;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 一個約會的去處（<see cref="DateSpots"/> 的一筆）：地點、到了之後坐下就開始的事件、兩個人的座位、什麼時候開、背景人物多寡，
    /// 以及流程在這個地點要說的提示。表裡每個地點都走同一套流程（<see cref="CommuteLoop"/>）。
    /// </summary>
    public sealed class DateSpot
    {
        readonly DeparturePeriod[] _openAfter;
        readonly Func<DeparturePeriod, PassengerDensity> _density;
        readonly Func<int, string> _nightMessage;

        /// <summary>地點 id（內容清單裡的地點定義檔，一定要是 Public）。</summary>
        public string LocationId { get; }
        /// <summary>你在 <see cref="PlayerSeatName"/> 坐下時開始的約會事件。</summary>
        public string EventId { get; }
        /// <summary>她坐的座位（SeatSpot 的物件名稱，地點的合約）。</summary>
        public string HeroineSeatName { get; }
        /// <summary>你坐下就開始約會的座位（SeatSpot 的物件名稱，地點的合約）。</summary>
        public string PlayerSeatName { get; }
        /// <summary>到了之後的提示：她在哪裡等、坐哪裡。</summary>
        public string ArrivalHint { get; }
        /// <summary>還沒坐下就想走時的提示（她在等你）。</summary>
        public string WaitHint { get; }
        /// <summary>約會結束之後，提示一次怎麼離開。</summary>
        public string LeaveHint { get; }

        public DateSpot(string locationId, string eventId, string heroineSeatName, string playerSeatName,
            DeparturePeriod[] openAfter, Func<DeparturePeriod, PassengerDensity> density, Func<int, string> nightMessage,
            string arrivalHint, string waitHint, string leaveHint)
        {
            LocationId = locationId;
            EventId = eventId;
            HeroineSeatName = heroineSeatName;
            PlayerSeatName = playerSeatName;
            _openAfter = openAfter;
            _density = density;
            _nightMessage = nightMessage;
            ArrivalHint = arrivalHint;
            WaitHint = waitHint;
            LeaveHint = leaveHint;
        }

        /// <summary>搭哪些時段的班次之後去得了（水族館關得早，只有準時下班的班次；餐廳末班車之後打烊）。</summary>
        public IReadOnlyList<DeparturePeriod> OpenAfter => _openAfter;

        /// <summary>搭這個時段的班次之後，這個地點還開著嗎。</summary>
        public bool IsOpen(DeparturePeriod period) => Array.IndexOf(_openAfter, period) >= 0;

        /// <summary>這個時段，這裡的背景人物多寡。</summary>
        public PassengerDensity DensityFor(DeparturePeriod period) => _density(period);

        /// <summary>
        /// 再約一次（go_out）去了這裡的那天晚上，她傳的訊息（同一天每次都一樣）。咖啡廳照原本的 <see cref="PhoneTexts.AfterDate"/>；
        /// 其他地點各有自己的話（原本的訊息裡有「蛋糕」，只適合咖啡廳）。
        /// </summary>
        public string NightMessage(int day) => _nightMessage(day);
    }

    /// <summary>
    /// 約會地點表（M5 第五批，DESIGN.md §5「約會的去處」；第六批加了餐廳、電影院）：她答應一起出去之後，可以去的五個地點。
    /// <see cref="CommuteLoop"/> 出站之後去哪裡、她坐哪個位子、你坐下就開始哪個事件、離開之後送她到路口、背景人物多寡，全部照這張表走。
    /// <list type="bullet">
    /// <item>每個地點都是 Public、有背景人物（地點的定義檔；內容檢查會確認）。背景人物只是背景，沒有任何「被看到」的判斷（R15）。</item>
    /// <item>約會的事件都是「她在場、只有對話和遞東西」，沒有任何接觸（R13）；每次的加分一樣（relate 2 4 3），路線的數學不用重算。</item>
    /// <item>選去處只能在她答應的那個請求自己列出的地點之間選（Core 的 <see cref="Company"/>），而且要通過
    /// <see cref="WhyNotDestination"/>：登記過的 Public 地點、在這張表裡、現在開著（R17 的執行時那一層）。</item>
    /// </list>
    /// </summary>
    public static class DateSpots
    {
        /// <summary>每個地點的合約都用這兩個座位名稱（咖啡廳、餐廳面對面；公園、水族館是同一張長椅上相鄰的兩格；電影院是同一排相鄰的兩個位子）。</summary>
        public const string HeroineSeatName = CommuteLoop.CafeHeroineSeatName;
        public const string PlayerSeatName = CommuteLoop.CafePlayerSeatName;

        static readonly DeparturePeriod[] AllPeriods = { DeparturePeriod.OnTime, DeparturePeriod.Overtime, DeparturePeriod.LastTrain };

        /// <summary>咖啡廳（E12）：現在的行為完全不變。</summary>
        public static readonly DateSpot Cafe = new DateSpot(
            CommuteLoop.CafeId, E12CafeDate.EventId, HeroineSeatName, PlayerSeatName,
            AllPeriods, CommuteLoop.CafeDensityFor, PhoneTexts.AfterDate,
            "她已經坐下了：對準她對面的座位按 E 坐下。",
            "她在等你：先到她對面的座位坐下。",
            "可以走了：按 E 站起來，到門口對準出口按 E 離開。");

        /// <summary>公園（E15）：一直開著。準時下班之後還有人散步，加班、末班車之後很安靜。</summary>
        public static readonly DateSpot Park = new DateSpot(
            ParkSpec.LocationId, E15ParkDate.EventId, ParkSpec.HeroineDateSeatName, ParkSpec.PlayerDateSeatName,
            AllPeriods, ParkDensityFor, ParkNightMessage,
            "她在池邊的長椅等你：對準她旁邊的座位按 E 坐下。入口旁邊有自動販賣機。",
            "她在等你：先到池邊的長椅，坐到她旁邊。",
            "可以走了：按 E 站起來，回到入口對準出口按 E 離開。");

        /// <summary>水族館（E16）：夜間開館，但關得早，只有準時下班的班次之後去得了。</summary>
        public static readonly DateSpot Aquarium = new DateSpot(
            AquariumSpec.LocationId, E16AquariumDate.EventId, AquariumSpec.HeroineDateSeatName, AquariumSpec.PlayerDateSeatName,
            new[] { DeparturePeriod.OnTime }, AquariumDensityFor, AquariumNightMessage,
            "她在大水槽前的長椅等你：對準她旁邊的座位按 E 坐下。",
            "她在等你：先到大水槽前的長椅，坐到她旁邊。",
            "可以走了：按 E 站起來，回到入口對準出口按 E 離開。");

        /// <summary>餐廳（E17，M5 第六批）：街角的小洋食屋，晚餐時段。準時、加班的班次之後去得了，末班車之後已經打烊。</summary>
        public static readonly DateSpot Restaurant = new DateSpot(
            RestaurantSpec.LocationId, E17RestaurantDate.EventId, RestaurantSpec.HeroineDateSeatName, RestaurantSpec.PlayerDateSeatName,
            new[] { DeparturePeriod.OnTime, DeparturePeriod.Overtime }, RestaurantDensityFor, RestaurantNightMessage,
            "她已經在窗邊的小桌坐下了：對準她對面的椅子按 E 坐下。",
            "她在等你：先到窗邊的小桌，坐到她對面。",
            "可以走了：按 E 站起來，到門口對準出口按 E 離開。");

        /// <summary>電影院（E18，M5 第六批）：小放映廳，都開著（有午夜場）。</summary>
        public static readonly DateSpot Cinema = new DateSpot(
            CinemaSpec.LocationId, E18CinemaDate.EventId, CinemaSpec.HeroineDateSeatName, CinemaSpec.PlayerDateSeatName,
            AllPeriods, CinemaDensityFor, CinemaNightMessage,
            "她在最後一排等你：對準她旁邊靠走道的座位按 E 坐下。",
            "她在等你：先到最後一排，坐到她旁邊靠走道的位子。",
            "可以走了：按 E 站起來，回到入口對準出口按 E 離開。");

        /// <summary>整張表（咖啡廳一定在第一個：邀約的選項也是咖啡廳在第一個，機器人玩家永遠選第一個）。順序和邀約的選項一樣。</summary>
        public static readonly IReadOnlyList<DateSpot> All = new[] { Cafe, Park, Aquarium, Restaurant, Cinema };

        /// <summary>這個地點的那一筆；不是約會的去處時回傳 null。</summary>
        public static DateSpot Find(string locationId)
        {
            if (string.IsNullOrEmpty(locationId)) return null;
            foreach (DateSpot spot in All)
                if (spot.LocationId == locationId) return spot;
            return null;
        }

        /// <summary>公園的背景人物：準時下班之後「有空位」（普通），加班、末班車之後「人很少」（稀少）。</summary>
        public static PassengerDensity ParkDensityFor(DeparturePeriod period)
        {
            return period == DeparturePeriod.OnTime ? PassengerDensity.Some : PassengerDensity.Few;
        }

        /// <summary>水族館的背景人物：「有空位」（普通）。</summary>
        public static PassengerDensity AquariumDensityFor(DeparturePeriod period)
        {
            return PassengerDensity.Some;
        }

        /// <summary>餐廳的客人：準時下班之後（晚餐時段）普通，加班之後稀少（末班車之後已經打烊，這裡也當成稀少）。</summary>
        public static PassengerDensity RestaurantDensityFor(DeparturePeriod period)
        {
            return period == DeparturePeriod.OnTime ? PassengerDensity.Some : PassengerDensity.Few;
        }

        /// <summary>電影院的觀眾：準時、加班之後普通，末班車之後（午夜場）稀少。</summary>
        public static PassengerDensity CinemaDensityFor(DeparturePeriod period)
        {
            return period == DeparturePeriod.LastTrain ? PassengerDensity.Few : PassengerDensity.Some;
        }

        /// <summary>
        /// 台詞讀場景的事實（對話的 my_dish()、her_dish()、screen_mood()；通勤流程把它接給 DialogueHost.SceneFactProvider）：名稱 → 值，
        /// 不認得的名稱回傳 null。資料來源：進行中的事件是 E17 時兩個人點了什麼（<see cref="E17RestaurantDate.Fact"/>）、
        /// 現在所在地點的銀幕（<see cref="E18CinemaDate.Fact"/>）。只讀，不改任何東西。
        /// </summary>
        public static string SceneFact(string name, EventScript activeEvent, LocationRoot location)
        {
            return E17RestaurantDate.Fact(name, activeEvent) ?? E18CinemaDate.Fact(name, location);
        }

        /// <summary>
        /// 這個地點能不能當約會的去處（對話指令 <c>go_to</c>、<c>can_go</c>、<c>open_spots</c> 在執行時的那一層，R17）：
        /// 內容清單裡有它的定義檔、是 Public、在這張表裡、搭這個時段的班次之後還開著。回傳 null 代表可以，不然是原因。
        /// Core 只確認「在她答應的那個請求自己的清單裡」，不知道地點公不公開，所以這裡一定要再擋一次。
        /// </summary>
        /// <param name="definition">內容清單裡這個 id 的地點定義檔（沒有登記就是 null）。</param>
        public static string WhyNotDestination(string locationId, LocationDefinition definition, DeparturePeriod period)
        {
            if (string.IsNullOrEmpty(locationId)) return "沒有指定地點";
            if (definition == null || definition.id != locationId) return $"內容清單裡沒有地點 {locationId}";
            if (definition.privacy != LocationPrivacy.Public) return $"{locationId} 不是 Public 地點（R17：她進 Private 地點只能是她親口答應去那裡）";
            DateSpot spot = Find(locationId);
            if (spot == null) return $"{locationId} 不在約會地點表裡";
            if (!spot.IsOpen(period)) return $"{locationId} 在這個時段（{period}）之後已經關了";
            return null;
        }

        static string ParkNightMessage(int day)
        {
            return Pick(day, "到家了。晚上的公園好安靜，謝謝你陪我坐一下。", "到家了。今天也謝謝你。", "到家了。下次換我請你喝飲料。");
        }

        static string AquariumNightMessage(int day)
        {
            return Pick(day, "到家了。閉上眼睛還看得到那片藍色。謝謝你。", "到家了。今天也謝謝你。", "到家了。下次再一起去看魚。");
        }

        static string RestaurantNightMessage(int day)
        {
            return Pick(day, "到家了。今天的晚餐好好吃，謝謝你。", "到家了。吃得好飽，現在好想直接睡著。……今天謝謝你。", "到家了。下次換我請你吃晚餐。");
        }

        static string CinemaNightMessage(int day)
        {
            return Pick(day, "到家了。閉上眼睛，好像還看得到電影裡的那些顏色。謝謝你。", "到家了。今天的電影，把一整天的累都沖掉了。", "到家了。下次再一起去看電影。");
        }

        static string Pick(int day, params string[] variants)
        {
            return variants[((day % variants.Length) + variants.Length) % variants.Length];
        }
    }
}
