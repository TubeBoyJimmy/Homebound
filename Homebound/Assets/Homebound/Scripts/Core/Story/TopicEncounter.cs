using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 一次相遇裡的「選話題」（月台巧遇、加班巧遇、車上聊天、約會）：在哪裡、這次最多能聊幾個、已經聊了幾輪、
    /// 這一輪擺出來的話題、選了哪一個、她有沒有提起以前的事。由 <see cref="StoryState.OpenEncounter"/> 建立；規則在 StoryState。
    /// 對話結束就丟掉（不存檔）：聊過的話題、知道的事、提起過的回憶另外記在 StoryState（會存檔）。
    /// </summary>
    public sealed class TopicEncounter
    {
        internal readonly List<TopicInfo> Offer = new List<TopicInfo>();
        internal bool RoundPrepared;
        internal bool CallbackDecided;

        /// <summary>platform、overtime、train、date。</summary>
        public string Place { get; }
        /// <summary>約會時的去處 id；其他地方是空字串。</summary>
        public string VenueId { get; }
        public int Day { get; }
        /// <summary>這次相遇最多能聊幾個話題（月台 1、加班巧遇 1、車上 1、約會 2）。</summary>
        public int Limit { get; }
        /// <summary>已經聊了幾輪（選了話題或隨便聊聊都算一輪）。</summary>
        public int RoundsDone { get; internal set; }
        /// <summary>這一輪選的節點（話題、或隨便聊聊）；沒選、或沒有可以聊的是空字串。</summary>
        public string PickedNode { get; internal set; } = string.Empty;
        /// <summary>這一輪選的話題 id；選隨便聊聊、或還沒選是空字串。</summary>
        public string PickedTopic { get; internal set; } = string.Empty;
        /// <summary>她這次提起的以前的事（回憶的對話節點）；沒有是空字串。一次相遇最多一則。</summary>
        public string CallbackNode { get; internal set; } = string.Empty;
        public string CallbackMemory { get; internal set; } = string.Empty;

        /// <summary>這一輪擺出來的話題（最多 <see cref="StoryRules.topicChoices"/> 個）。</summary>
        public IReadOnlyList<TopicInfo> Offered => Offer;

        internal TopicEncounter(string place, string venueId, int day, int limit)
        {
            Place = place ?? string.Empty;
            VenueId = venueId ?? string.Empty;
            Day = day;
            Limit = limit;
        }
    }

    /// <summary>
    /// 一次約會（到了約會的去處到離開）：去哪裡、哪一天、她當天的心情、做了哪些事、這次約會用上的事、有沒有送禮物、付了多少。
    /// 由 <see cref="StoryState.BeginDate"/> 建立、<see cref="StoryState.FinishDate"/> 結束並評分。不存檔（一天裡就結束）。
    /// </summary>
    public sealed class DateSession
    {
        internal readonly List<string> ActivityList = new List<string>();
        internal readonly List<string> UsedList = new List<string>();
        /// <summary>
        /// 選對地方、做對的事而「用上」的事（到了去處、開始做那件事的當下玩家就知道、而且她喜歡的）：留到約會結束才算。
        /// 對話裡親口用上同一件事（「記得」的選項）時，加分發生在選的那一刻；這裡的不會先把它算掉（同一天同一件事只算一次）。
        /// </summary>
        internal readonly List<string> PendingUseList = new List<string>();
        /// <summary>約會開始時已經有幾筆回憶（結束時，這之後多出來的都是這次約會留下的）。</summary>
        internal int MemoryCountAtStart;

        public string VenueId { get; }
        public int Day { get; }
        public Mood Mood { get; }
        public IReadOnlyList<string> Activities => ActivityList;
        /// <summary>這次約會裡用上、而且有加到好感的事（禮物帶來的不算在這裡，禮物另外算）。</summary>
        public IReadOnlyList<string> UsedFacts => UsedList;
        public string GiftItem { get; internal set; } = string.Empty;
        public int GiftFit { get; internal set; }
        public bool HasGift => GiftItem.Length > 0;
        /// <summary>這次約會付了多少（去處＋做的事）。</summary>
        public int Spent { get; internal set; }
        /// <summary>錢不夠付去處的錢（她請客；不扣分）。</summary>
        public bool SheTreated { get; internal set; }

        internal DateSession(string venueId, int day, Mood mood)
        {
            VenueId = venueId ?? string.Empty;
            Day = day;
            Mood = mood;
        }

        public bool Did(string activityId) => ActivityList.Contains(activityId);
    }
}
