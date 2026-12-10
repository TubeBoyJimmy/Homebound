using System.Collections.Generic;
using Homebound.Core;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// 現有的事件接到「她的事」這一層的地方（第八批）：哪個事件在哪裡選話題（月台、加班巧遇、車上、約會）、
    /// 每個約會的去處坐下時做的是哪一件事（STORY-DATA.md §9 的活動 id）。規則都在 Core 的 <see cref="StoryState"/>；
    /// 這裡只是對照表。第三波接新的去處、活動點時在這裡加。
    /// </summary>
    public static class StoryHooks
    {
        /// <summary>約會的事件 → 去處、你坐下時做的那件事（咖啡廳是幫她點；一日店長另外算 barista_for_her）。</summary>
        static readonly Dictionary<string, (string venue, string activity)> DateEvents = new Dictionary<string, (string, string)>
        {
            { E12CafeDate.EventId, ("cafe", "order_for_her") },
            { E15ParkDate.EventId, ("park", "bench") },
            { E16AquariumDate.EventId, ("aquarium", "big_tank") },
            { E17RestaurantDate.EventId, ("restaurant", "choose_dishes") },
            { E18CinemaDate.EventId, ("cinema", "pick_film") },
        };

        /// <summary>一日店長（E14）做的那件事。</summary>
        public const string BaristaActivity = "barista_for_her";

        /// <summary>
        /// 這個事件的對話裡叫出話題的選單時，算在哪裡聊（platform、overtime、train、date）和去處（約會時）。
        /// 不是會聊天的事件時，地方是空字串（選單不擺話題，只有隨便聊聊也沒有）。
        /// </summary>
        public static (string place, string venue) PlaceFor(EventSession session)
        {
            if (session == null) return (string.Empty, string.Empty);
            switch (session.EventId)
            {
                case E10PlatformMeet.EventId: return (StoryCatalog.Platform, string.Empty);
                // 第八批 W4-A（日常）：她今天很糟的那一段在月台（「聊點別的」是月台的隨便聊聊）
                case DailyEvents.BadDayId: return (StoryCatalog.Platform, string.Empty);
                case E4OvertimeMeet.EventId: return (StoryCatalog.Overtime, string.Empty);
                case TrainChat.EventId: return (StoryCatalog.Train, string.Empty);
                // 第八批第三波：約會時在活動點做的一件事、星期六到了去處——都算約會（整次約會合計最多兩個話題）
                case FlowActivityEvent.EventId:
                case FlowSaturdayArriveEvent.EventId:
                    return session.Story.CurrentDate != null ? (StoryCatalog.Date, session.Story.CurrentDate.VenueId) : (string.Empty, string.Empty);
            }
            if (DateEvents.TryGetValue(session.EventId, out var date))
            {
                // 約會的去處：正在進行的約會（到了才開始），沒有的話（沙盒直接開始事件）照事件本身的去處
                string venue = session.Story.CurrentDate != null ? session.Story.CurrentDate.VenueId : date.venue;
                return (StoryCatalog.Date, venue);
            }
            return (string.Empty, string.Empty);
        }

        /// <summary>這個去處坐下時做的那件事（活動 id）；不是現有的五個去處時是空字串。</summary>
        public static string MainActivity(string venueId)
        {
            foreach (var date in DateEvents.Values)
                if (date.venue == venueId) return date.activity;
            return string.Empty;
        }

        /// <summary>這個事件是不是約會的事件（E12、E15–E18）。</summary>
        public static bool IsDateEvent(string eventId) => eventId != null && DateEvents.ContainsKey(eventId);

        /// <summary>
        /// 這一套資料在這個地方有沒有東西可以聊（話題或隨便聊聊）。車上聊天只在有內容時出現：沒有資料的時候（例如還沒合併內容），
        /// 對著她按 E 照舊沒有動作。
        /// </summary>
        public static bool HasTalkFor(StoryCatalog catalog, string place)
        {
            if (catalog == null) return false;
            foreach (TopicInfo t in catalog.Topics)
                if (StoryCatalog.PlaceMatches(t.Where, place, string.Empty)) return true;
            foreach (SmallTalkInfo s in catalog.SmallTalk)
                if (StoryCatalog.PlaceMatches(s.Where, place, string.Empty)) return true;
            return false;
        }
    }
}
