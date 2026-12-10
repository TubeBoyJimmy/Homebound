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
    /// <para>
    /// 第八批第三波：去處表改成照資料來（<see cref="DateSpots.Register"/>）。現有的五個去處（<see cref="IsLegacy"/>）照舊：坐下開始那個去處的約會事件，
    /// 第二件事走活動點。新的去處沒有約會的座位、沒有坐下的事件（<see cref="EventId"/> 是空字串）：她和你一起到（她站在 <c>heroine_start</c>），
    /// 約會由「活動點」組成（<see cref="ActivitySpot"/>），提示、開放時段、背景人物多寡用合理的預設。
    /// </para>
    /// </summary>
    public sealed class DateSpot
    {
        readonly DeparturePeriod[] _openAfter;
        readonly Func<DeparturePeriod, PassengerDensity> _density;
        readonly Func<int, string> _nightMessage;

        /// <summary>地點 id（內容清單裡的地點定義檔，一定要是 Public）。也是 venues.json 的去處 id。</summary>
        public string LocationId { get; }
        /// <summary>你在 <see cref="PlayerSeatName"/> 坐下時開始的約會事件。新的去處沒有（空字串）：約會由活動點組成。</summary>
        public string EventId { get; }
        /// <summary>她坐的座位（SeatSpot 的物件名稱，地點的合約）。新的去處是空字串（她站在 heroine_start）。</summary>
        public string HeroineSeatName { get; }
        /// <summary>你坐下就開始約會的座位（SeatSpot 的物件名稱，地點的合約）。新的去處是空字串。</summary>
        public string PlayerSeatName { get; }
        /// <summary>到了之後的提示：她在哪裡等、坐哪裡。</summary>
        public string ArrivalHint { get; }
        /// <summary>還沒坐下（新的去處：還沒一起做任何事）就想走時的提示（她在等你）。</summary>
        public string WaitHint { get; }
        /// <summary>約會結束之後，提示一次怎麼離開。</summary>
        public string LeaveHint { get; }
        /// <summary>給人看的名稱（例如「水族館」；照資料，沒有資料時用現有的名稱）。</summary>
        public string DisplayName { get; }
        /// <summary>下班後約她時，選去處那一句（你說的話）。現有的五個去處和原本 E11_Going 的選項一字不差。</summary>
        public string InviteLine { get; }
        /// <summary>現有的五個去處之一（坐下開始約會的事件、寫好的提示和她晚上的訊息）。</summary>
        public bool IsLegacy { get; }
        /// <summary>有沒有「坐下就開始」的約會事件（現有的五個去處）。</summary>
        public bool HasSitDownEvent => !string.IsNullOrEmpty(EventId);

        public DateSpot(string locationId, string eventId, string heroineSeatName, string playerSeatName,
            DeparturePeriod[] openAfter, Func<DeparturePeriod, PassengerDensity> density, Func<int, string> nightMessage,
            string arrivalHint, string waitHint, string leaveHint, string displayName = null, string inviteLine = null, bool isLegacy = true)
        {
            LocationId = locationId;
            EventId = eventId ?? string.Empty;
            HeroineSeatName = heroineSeatName ?? string.Empty;
            PlayerSeatName = playerSeatName ?? string.Empty;
            _openAfter = openAfter ?? Array.Empty<DeparturePeriod>();
            _density = density;
            _nightMessage = nightMessage;
            ArrivalHint = arrivalHint;
            WaitHint = waitHint;
            LeaveHint = leaveHint;
            DisplayName = string.IsNullOrEmpty(displayName) ? locationId : displayName;
            InviteLine = string.IsNullOrEmpty(inviteLine) ? $"去{DisplayName}吧。" : inviteLine;
            IsLegacy = isLegacy;
        }

        /// <summary>搭哪些時段的班次之後去得了（水族館關得早，只有準時下班的班次；餐廳末班車之後打烊；只有星期六開的去處是空的）。</summary>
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
    /// 約會地點表（M5 第五批，DESIGN.md §5「約會的去處」；第六批加了餐廳、電影院；第八批第三波改成照資料來）。
    /// <see cref="CommuteLoop"/> 出站之後去哪裡、她坐哪個位子、你坐下就開始哪個事件、離開之後送她到路口、背景人物多寡，全部照這張表走。
    /// <list type="bullet">
    /// <item>每個地點都是 Public、有背景人物（地點的定義檔；內容檢查會確認）。背景人物只是背景，沒有任何「被看到」的判斷（R15）。</item>
    /// <item>約會的事件都是「她在場、只有對話和遞東西」，沒有任何接觸（R13）。</item>
    /// <item>選去處只能在她答應的那個請求自己列出的地點之間選（Core 的 <see cref="Company"/>），而且要通過
    /// <see cref="WhyNotDestination"/>：登記過的 Public 地點、在這張表裡、現在開著（R17 的執行時那一層）。</item>
    /// <item><b>照資料來</b>（第八批第三波，<see cref="Register"/>）：「她的事」的 venues.json 裡有、內容清單裡有這個地點（Public、有背景人物），
    /// 就是一個可以約的去處——之後的新去處只要登記地點就自動可以約，不用改程式。現有的五個去處照舊用 <see cref="All"/> 那五筆（座位、提示、開放時段不變）；
    /// 新的去處沒有約會的座位，約會由地點裡的活動點組成（地點蓋出來卻一個活動點都沒有時，第一次到了就記下來，之後不再列出）。
    /// 沒有「她的事」的資料時（現有的自動測試都是這樣跑的），表就是原本的五個去處，行為和以前一樣。</item>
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
            "可以走了：按 E 站起來，到門口對準出口按 E 離開。",
            "咖啡廳", "站前那家咖啡廳。");

        /// <summary>公園（E15）：一直開著。準時下班之後還有人散步，加班、末班車之後很安靜。</summary>
        public static readonly DateSpot Park = new DateSpot(
            ParkSpec.LocationId, E15ParkDate.EventId, ParkSpec.HeroineDateSeatName, ParkSpec.PlayerDateSeatName,
            AllPeriods, ParkDensityFor, ParkNightMessage,
            "她在池邊的長椅等你：對準她旁邊的座位按 E 坐下。入口旁邊有自動販賣機。",
            "她在等你：先到池邊的長椅，坐到她旁邊。",
            "可以走了：按 E 站起來，回到入口對準出口按 E 離開。",
            "公園", "去公園走走吧。池子旁邊有長椅。");

        /// <summary>水族館（E16）：夜間開館，但關得早，只有準時下班的班次之後去得了。</summary>
        public static readonly DateSpot Aquarium = new DateSpot(
            AquariumSpec.LocationId, E16AquariumDate.EventId, AquariumSpec.HeroineDateSeatName, AquariumSpec.PlayerDateSeatName,
            new[] { DeparturePeriod.OnTime }, AquariumDensityFor, AquariumNightMessage,
            "她在大水槽前的長椅等你：對準她旁邊的座位按 E 坐下。",
            "她在等你：先到大水槽前的長椅，坐到她旁邊。",
            "可以走了：按 E 站起來，回到入口對準出口按 E 離開。",
            "水族館", "去水族館吧。聽說晚上也有開。");

        /// <summary>餐廳（E17，M5 第六批）：街角的小洋食屋，晚餐時段。準時、加班的班次之後去得了，末班車之後已經打烊。</summary>
        public static readonly DateSpot Restaurant = new DateSpot(
            RestaurantSpec.LocationId, E17RestaurantDate.EventId, RestaurantSpec.HeroineDateSeatName, RestaurantSpec.PlayerDateSeatName,
            new[] { DeparturePeriod.OnTime, DeparturePeriod.Overtime }, RestaurantDensityFor, RestaurantNightMessage,
            "她已經在窗邊的小桌坐下了：對準她對面的椅子按 E 坐下。",
            "她在等你：先到窗邊的小桌，坐到她對面。",
            "可以走了：按 E 站起來，到門口對準出口按 E 離開。",
            "餐廳", "一起去吃晚餐吧。街角那家小洋食屋。");

        /// <summary>電影院（E18，M5 第六批）：小放映廳，都開著（有午夜場）。</summary>
        public static readonly DateSpot Cinema = new DateSpot(
            CinemaSpec.LocationId, E18CinemaDate.EventId, CinemaSpec.HeroineDateSeatName, CinemaSpec.PlayerDateSeatName,
            AllPeriods, CinemaDensityFor, CinemaNightMessage,
            "她在最後一排等你：對準她旁邊靠走道的座位按 E 坐下。",
            "她在等你：先到最後一排，坐到她旁邊靠走道的位子。",
            "可以走了：按 E 站起來，回到入口對準出口按 E 離開。",
            "電影院", "去看電影吧。車站附近那家小電影院，很晚也有一場。");

        /// <summary>現有的五個去處（咖啡廳一定在第一個：邀約的選項也是咖啡廳在第一個，機器人玩家永遠選第一個）。順序和邀約的選項一樣。</summary>
        public static readonly IReadOnlyList<DateSpot> All = new[] { Cafe, Park, Aquarium, Restaurant, Cinema };

        // ---- 照資料來的表（第八批第三波）----

        static readonly List<DateSpot> s_table = new List<DateSpot>(All);
        static readonly List<DateSpot> s_dynamic = new List<DateSpot>();
        /// <summary>蓋出來卻沒有約會座位、也沒有任何活動點的地點（到了一次就記下來，之後不再列出）。</summary>
        static readonly HashSet<string> s_withoutSpots = new HashSet<string>();
        static StoryCatalog s_catalog;
        static int s_locationsSignature = -1;

        /// <summary>去處表回到原本的五個、忘記「沒有活動點」的記號（每次進 Play Mode 自動做一次；測試做完也呼叫）。</summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetRegistry()
        {
            s_table.Clear();
            s_table.AddRange(All);
            s_dynamic.Clear();
            s_withoutSpots.Clear();
            s_catalog = null;
            s_locationsSignature = -1;
        }

        /// <summary>
        /// 現在可以約的去處（照順序：咖啡廳在第一個，其他照 venues.json 的順序）。沒有「她的事」的資料時是原本的五個（<see cref="All"/>）。
        /// 由 <see cref="Register"/> 決定；遊戲開機時通勤流程會登記一次，資料或地點換了之後再登記一次。
        /// </summary>
        public static IReadOnlyList<DateSpot> Table => s_table;

        /// <summary>
        /// 照資料重新整理去處表：venues.json 裡有、內容清單裡有這個地點（Public、有背景人物），而且這個地點不是「蓋出來一個活動點都沒有」的那種。
        /// 現有的五個去處用原本那五筆；新的去處建一筆預設的（沒有坐下的事件，約會由活動點組成）。資料沒有去處時，表就是原本的五個。
        /// 同一套資料、同一份地點清單再登記一次時什麼都不做。回傳有沒有變。
        /// </summary>
        public static bool Register(StoryCatalog catalog, IReadOnlyList<LocationDefinition> locations)
        {
            int signature = Signature(locations);
            if (ReferenceEquals(catalog, s_catalog) && signature == s_locationsSignature) return false;
            s_catalog = catalog;
            s_locationsSignature = signature;
            Rebuild();
            return true;
        }

        /// <summary>地點蓋出來了，卻沒有約會的座位、也沒有任何活動點：記下來，之後不再列出（新去處的合約是至少有一個活動點）。</summary>
        public static void MarkWithoutSpots(string locationId)
        {
            if (string.IsNullOrEmpty(locationId) || Legacy(locationId) != null || !s_withoutSpots.Add(locationId)) return;
            Rebuild();
        }

        static List<LocationDefinition> s_locations = new List<LocationDefinition>();

        static int Signature(IReadOnlyList<LocationDefinition> locations)
        {
            s_locations = new List<LocationDefinition>();
            int hash = 17;
            if (locations != null)
                foreach (LocationDefinition d in locations)
                {
                    if (d == null) continue;
                    s_locations.Add(d);
                    hash = hash * 31 + (d.id ?? string.Empty).GetHashCode();
                    hash = hash * 31 + (int)d.privacy * 7 + (d.hasPassengers ? 1 : 0);
                }
            return hash;
        }

        static LocationDefinition FindRegistered(string id)
        {
            foreach (LocationDefinition d in s_locations)
                if (d != null && d.id == id) return d;
            return null;
        }

        static void Rebuild()
        {
            s_table.Clear();
            s_dynamic.Clear();
            if (s_catalog == null || s_catalog.Venues.Count == 0)
            {
                s_table.AddRange(All);
                return;
            }
            foreach (VenueInfo venue in s_catalog.Venues)
            {
                LocationDefinition definition = FindRegistered(venue.Id);
                if (definition == null || definition.privacy != LocationPrivacy.Public || !definition.hasPassengers) continue;
                if (s_withoutSpots.Contains(venue.Id)) continue;
                DateSpot spot = Legacy(venue.Id);
                if (spot == null)
                {
                    if (venue.Activities.Count == 0) continue;
                    spot = FromData(venue);
                    s_dynamic.Add(spot);
                }
                s_table.Add(spot);
            }
            // 咖啡廳一定在第一個（邀約的選項、機器人玩家永遠選第一個）
            int cafe = s_table.IndexOf(Cafe);
            if (cafe > 0)
            {
                s_table.RemoveAt(cafe);
                s_table.Insert(0, Cafe);
            }
        }

        /// <summary>現有的五個去處裡的那一筆；不是就是 null。</summary>
        public static DateSpot Legacy(string locationId)
        {
            if (string.IsNullOrEmpty(locationId)) return null;
            foreach (DateSpot spot in All)
                if (spot.LocationId == locationId) return spot;
            return null;
        }

        /// <summary>這個地點的那一筆（現有的五個，或照資料登記的新去處）；不是約會的去處時回傳 null。</summary>
        public static DateSpot Find(string locationId)
        {
            DateSpot legacy = Legacy(locationId);
            if (legacy != null) return legacy;
            if (string.IsNullOrEmpty(locationId)) return null;
            foreach (DateSpot spot in s_dynamic)
                if (spot.LocationId == locationId) return spot;
            return null;
        }

        /// <summary>這個去處在不在現在的表裡（現有的五個去處在沒有資料、或資料裡有它時都在）。</summary>
        public static bool InTable(string locationId)
        {
            foreach (DateSpot spot in s_table)
                if (spot.LocationId == locationId) return true;
            return false;
        }

        /// <summary>
        /// 新去處的那一筆（照資料；第八批第三波）：沒有約會的座位、沒有坐下的事件；venues.json 的 afterWork 是平日三個時段都開，
        /// 只有 saturday 的平日不開。背景人物、提示、她晚上的訊息用預設。
        /// </summary>
        static DateSpot FromData(VenueInfo venue)
        {
            string name = string.IsNullOrEmpty(venue.Name) ? venue.Id : venue.Name;
            DeparturePeriod[] open = venue.AfterWork ? AllPeriods : Array.Empty<DeparturePeriod>();
            PassengerDensity density = NewVenueDensity(venue.Id);
            return new DateSpot(venue.Id, string.Empty, string.Empty, string.Empty, open, _ => density, day => NewVenueNightMessage(name, day),
                $"到了{name}。她在你旁邊：走到發亮的圓圈前面，對準它按 E，就一起做那件事。",
                "還沒一起做任何事：先走到發亮的圓圈前面，對準它按 E。",
                "可以走了：回到入口，對準出口按 E 離開（想多待一下也可以）。",
                name, InviteLineFor(venue.Id, name), isLegacy: false);
        }

        /// <summary>新去處的背景人物多寡（VENUE8：海邊、山上人少一點；遊樂園、電玩場所、百貨多一點）。不認得的去處是「有空位」。</summary>
        static PassengerDensity NewVenueDensity(string venueId)
        {
            switch (venueId)
            {
                case "beach":
                case "hill_trail":
                    return PassengerDensity.Few;
                default:
                    return PassengerDensity.Some;
            }
        }

        /// <summary>下班後約她時，選新去處的那一句。</summary>
        static string InviteLineFor(string venueId, string name)
        {
            switch (venueId)
            {
                case "department_store": return "去百貨逛逛吧。禮品樓層開到很晚。";
                case "arcade": return "去電玩場所玩一下吧。站前那一家。";
                default: return $"去{name}吧。";
            }
        }

        static string NewVenueNightMessage(string name, int day)
        {
            return Pick(day, $"到家了。今天的{name}，好像會記很久。謝謝你。", "到家了。今天也謝謝你。", $"到家了。下次再一起去{name}。");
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
            if (spot == null || !InTable(locationId)) return $"{locationId} 不在約會地點表裡";
            if (!spot.IsOpen(period)) return $"{locationId} 在這個時段（{period}）之後已經關了";
            return null;
        }

        /// <summary>
        /// 星期六可以約的去處（第八批第三波，約星期六時選）：表裡、venues.json 的 saturday 是 true 的（沒有資料時不會走到這裡）。
        /// 地點的檢查和 <see cref="WhyNotDestination"/> 一樣（登記過的 Public 地點、在表裡）；星期六不看平日的時段。回傳 null 代表可以。
        /// </summary>
        public static string WhyNotSaturday(string locationId, LocationDefinition definition, StoryCatalog catalog)
        {
            if (string.IsNullOrEmpty(locationId)) return "沒有指定地點";
            if (definition == null || definition.id != locationId) return $"內容清單裡沒有地點 {locationId}";
            if (definition.privacy != LocationPrivacy.Public) return $"{locationId} 不是 Public 地點（R17）";
            if (!InTable(locationId)) return $"{locationId} 不在約會地點表裡";
            VenueInfo venue = catalog != null ? catalog.Venue(locationId) : null;
            if (venue == null || !venue.Saturday) return $"{locationId} 星期六不開";
            return null;
        }

        /// <summary>
        /// 讓「再約一次」（go_out）的請求也能選到新登記的去處（第八批第三波）：表裡平日下班後開著的新去處，加進那個請求自己的替代目的地。
        /// 只加 Public、在表裡的地點（R17）；主要目的地是 Private 的請求、沒有替代目的地的請求（第一次約會固定咖啡廳、來你家）不動。
        /// 請求的定義檔不動（這是開機後 Core 裡的那一份）。回傳加了幾個。
        /// </summary>
        public static int ExtendInvites(ConsentCatalog requests)
        {
            if (requests == null) return 0;
            int added = 0;
            foreach (ConsentRequestDefinition request in requests.All)
            {
                if (request == null || request.alternativeDestinations == null || request.alternativeDestinations.Count == 0) continue;
                if (Legacy(request.companionDestination) == null) continue;
                foreach (DateSpot spot in s_dynamic)
                {
                    if (spot.OpenAfter.Count == 0 || spot.LocationId == request.companionDestination || request.alternativeDestinations.Contains(spot.LocationId)) continue;
                    request.alternativeDestinations.Add(spot.LocationId);
                    added++;
                }
            }
            return added;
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
