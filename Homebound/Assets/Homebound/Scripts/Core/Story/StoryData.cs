using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    // 「她的事」這一套資料（第八批；格式是和寫內容的人約好的合約：tools-common/STORY-DATA.md，兩邊都不能自己改）。
    // 七個 JSON 檔各對應一個最外層的類別，放在 Content/Story/Resources/Story/。Runtime 用 Unity 的 JsonUtility 讀：
    // 只用公開欄位和 List，不用字典、不用巢狀陣列；欄位名稱就是 JSON 的鍵。
    // 列舉（類別、心情、回憶的種類…）照合約用字串存，讀進來之後由 StoryCatalog 轉成列舉；寫錯的由 StoryValidator 列出來。

    /// <summary>facts.json：她的事。</summary>
    [Serializable]
    public sealed class FactsFile
    {
        public int version;
        public List<FactData> facts = new List<FactData>();
    }

    /// <summary>一件她的事（筆記本上的一行）。</summary>
    [Serializable]
    public sealed class FactData
    {
        public string id;
        /// <summary>Like、Dislike、Daily、Past、Wish、AboutYou。</summary>
        public string category;
        /// <summary>1 淺、2 中、3 深。深的事只能聊出來、或在事件裡聽到。</summary>
        public int depth;
        /// <summary>關係階段至少到這裡，這件事才可能被知道（0–5）。</summary>
        public int minStage;
        /// <summary>筆記本上顯示的一句話（你記下來的口吻，不超過 30 個字）。</summary>
        public string note;
        /// <summary>自由的標籤（英文小寫），給禮物和去處比對用。</summary>
        public List<string> tags = new List<string>();
        /// <summary>可以怎麼知道：topic、observe、event、date（一個以上）。</summary>
        public List<string> learn = new List<string>();
    }

    /// <summary>topics.json：聊天時可以選的話題。</summary>
    [Serializable]
    public sealed class TopicsFile
    {
        public int version;
        public List<TopicData> topics = new List<TopicData>();
    }

    [Serializable]
    public sealed class TopicData
    {
        public string id;
        /// <summary>玩家選的那一句。</summary>
        public string prompt;
        /// <summary>聊完會知道的那件事（facts.json 的 id，那件事的 learn 要有 topic）。</summary>
        public string fact;
        public int minStage;
        /// <summary>platform、overtime、train、date、date:&lt;去處 id&gt;。</summary>
        public List<string> where = new List<string>();
        /// <summary>要先知道哪些事才會出現。</summary>
        public List<string> requires = new List<string>();
        /// <summary>對話節點：Topic_ 加上話題的 id。</summary>
        public string node;
    }

    /// <summary>smalltalk.json：隨便聊聊（不會知道新的事）。</summary>
    [Serializable]
    public sealed class SmallTalkFile
    {
        public int version;
        public List<SmallTalkData> lines = new List<SmallTalkData>();
    }

    [Serializable]
    public sealed class SmallTalkData
    {
        public string id;
        public int minStage;
        public List<string> where = new List<string>();
        /// <summary>對話節點：SmallTalk_ 加上 id。</summary>
        public string node;
    }

    /// <summary>venues.json：去處和可以做的事。</summary>
    [Serializable]
    public sealed class VenuesFile
    {
        public int version;
        public List<VenueData> venues = new List<VenueData>();
    }

    [Serializable]
    public sealed class VenueData
    {
        public string id;
        public string name;
        /// <summary>兩個人一共要花多少（圓）。</summary>
        public int cost;
        /// <summary>平日下班後可以去。</summary>
        public bool afterWork;
        /// <summary>星期六可以去。</summary>
        public bool saturday;
        /// <summary>她喜不喜歡這個去處（照她的事算分，−2 到 +3；不管玩家知不知道都照算）。</summary>
        public List<FitData> fit = new List<FitData>();
        /// <summary>她今天的心情對這個去處的加減分（−2 到 +2）。</summary>
        public List<MoodFitData> moodFit = new List<MoodFitData>();
        public List<ActivityData> activities = new List<ActivityData>();
    }

    /// <summary>「合不合她」的一條：哪一件事、幾分。</summary>
    [Serializable]
    public sealed class FitData
    {
        public string fact;
        public int score;
    }

    [Serializable]
    public sealed class MoodFitData
    {
        /// <summary>心情的名稱（Mood 列舉：Neutral、Happy、Tired、Stressed）。</summary>
        public string mood;
        public int score;
    }

    /// <summary>一個去處裡可以做的事（地點裡「活動點」的 id 也是這個）。</summary>
    [Serializable]
    public sealed class ActivityData
    {
        public string id;
        public string name;
        public int cost;
        public List<FitData> fit = new List<FitData>();
        /// <summary>做了之後會知道的那件事（只能是淺的或中的；沒有就是空字串）。</summary>
        public string reveals;
        /// <summary>對話節點：Act_&lt;去處 id&gt;_&lt;活動 id&gt;。</summary>
        public string node;
    }

    /// <summary>items.json：可以買來送她的東西。</summary>
    [Serializable]
    public sealed class ItemsFile
    {
        public int version;
        public List<ItemData> items = new List<ItemData>();
    }

    [Serializable]
    public sealed class ItemData
    {
        public string id;
        public string name;
        public int price;
        /// <summary>在哪裡買（去處的 id）。</summary>
        public string shop;
        public List<string> tags = new List<string>();
        public List<FitData> fit = new List<FitData>();
        /// <summary>關係階段不到這裡她不會收（客氣地婉拒，不扣分）。</summary>
        public int minStage;
        /// <summary>她說過想要的（對應一件 Wish 的事）；不是就空字串。</summary>
        public string wishFact;
    }

    /// <summary>memories.json：回憶。</summary>
    [Serializable]
    public sealed class MemoriesFile
    {
        public int version;
        public List<MemoryData> memories = new List<MemoryData>();
    }

    [Serializable]
    public sealed class MemoryData
    {
        public string id;
        /// <summary>FirstVisit、Unforgettable、Event、Day（Photo 由程式產生，不寫在檔案裡）。</summary>
        public string kind;
        public string venue;
        public string title;
        /// <summary>相簿裡那一筆下面的一兩句話（不超過 50 個字）。</summary>
        public string text;
        /// <summary>之後她提起這件事的對話節點（Callback_ 加 id）；不提起的就空字串。</summary>
        public string callbackNode;
    }

    /// <summary>calendar.json：日曆上的日子。</summary>
    [Serializable]
    public sealed class CalendarFile
    {
        public int version;
        public List<CalendarDayData> days = new List<CalendarDayData>();
    }

    [Serializable]
    public sealed class CalendarDayData
    {
        public string id;
        /// <summary>Birthday、Exhibit、Premiere。</summary>
        public string kind;
        /// <summary>第幾週（1–12）。</summary>
        public int week;
        /// <summary>1 星期一 … 5 星期五、6 星期六。</summary>
        public int weekday;
        public string venue;
        /// <summary>玩家要先知道這件事，這一天才「知道有這回事」；空字串＝大家都知道。</summary>
        public string revealFact;
        public string memory;
        public string node;
    }

    /// <summary>七個檔讀進來的結果（缺的檔是 null）。</summary>
    public sealed class StoryContentData
    {
        public FactsFile facts;
        public TopicsFile topics;
        public SmallTalkFile smallTalk;
        public VenuesFile venues;
        public ItemsFile items;
        public MemoriesFile memories;
        public CalendarFile calendar;

        /// <summary>七個檔的檔名（不含 .json），順序就是讀的順序；Runtime 用 Resources.Load&lt;TextAsset&gt;("Story/" + 檔名) 讀。</summary>
        public static readonly string[] FileNames = { "facts", "topics", "smalltalk", "venues", "items", "memories", "calendar" };
    }
}
