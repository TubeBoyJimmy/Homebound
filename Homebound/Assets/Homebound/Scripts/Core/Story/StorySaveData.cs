using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 「她的事」這一層的存檔（存檔第 3 版，第八批）：知道的事、聊過的話題、錢和收支、回憶、去過的去處和做過的事、禮物、星期六的約。
    /// 只放公開欄位和 List（JsonUtility）；欄位的名字不要含地點的 id（舊的測試會在存檔裡找地點的名字，確定同行沒有被存進去）。
    /// </summary>
    [Serializable]
    public sealed class StorySaveData
    {
        public List<KnownFactRecord> facts = new List<KnownFactRecord>();
        public List<TopicChatRecord> topics = new List<TopicChatRecord>();
        public List<TopicChatRecord> smallTalk = new List<TopicChatRecord>();
        /// <summary>最後一次因為隨便聊聊加熟悉度是哪一天（一天一次）。</summary>
        public int smallTalkFamiliarityDay = -1;
        public List<MemoryRecord> memories = new List<MemoryRecord>();
        public List<TopicChatRecord> callbacks = new List<TopicChatRecord>();
        public int money = StoryRules.DefaultStartingMoney;
        public List<MoneyRecord> ledger = new List<MoneyRecord>();
        public List<DateRecord> dates = new List<DateRecord>();
        public List<GiftRecord> gifts = new List<GiftRecord>();
        /// <summary>買了、還沒送出去的禮物（item 的 id）。</summary>
        public List<string> inventory = new List<string>();
        /// <summary>星期六的約：哪一天（-1＝沒有約）、去哪裡、哪一天約好的。</summary>
        public int saturdayDay = -1;
        public string saturdayVenue = string.Empty;
        public int saturdayAgreedDay = -1;
        /// <summary>日常（第八批 W4-A）：她最近一則可以回的晚上的訊息是哪一天、哪一種（沒有是 -1）。</summary>
        public int nightDay = -1;
        public string nightKind = string.Empty;
        /// <summary>你回了哪一天的訊息、那則是哪一種、你回了哪一種；隔天她接過那一句了沒。</summary>
        public int replyDay = -1;
        public string replyKind = string.Empty;
        public string replyId = string.Empty;
        public bool replyHeard;
    }

    /// <summary>知道的一件事：哪一天知道的、怎麼知道的、用上過幾次、最後一次用上是哪一天。</summary>
    [Serializable]
    public sealed class KnownFactRecord
    {
        public string id;
        public int day;
        /// <summary>topic、observe、event、date。</summary>
        public string via;
        public int uses;
        public int lastUseDay = -1;
    }

    /// <summary>聊過的話題、隨便聊聊、她提起過的回憶：哪一個、哪一天。</summary>
    [Serializable]
    public sealed class TopicChatRecord
    {
        public string id;
        public int day;
    }

    /// <summary>相簿的一筆。標題和那一句話直接存下來：之後改了資料，舊存檔的相簿也不會對不上。</summary>
    [Serializable]
    public sealed class MemoryRecord
    {
        public string id;
        public int day;
        /// <summary><see cref="MemoryKind"/> 的名稱。</summary>
        public string kind;
        public string venue;
        public string title;
        public string text;
    }

    /// <summary>收支的一筆（正的是收入）。</summary>
    [Serializable]
    public sealed class MoneyRecord
    {
        public int day;
        public int amount;
        public string reason;
    }

    /// <summary>去過的一次約會：哪一天、哪裡、做了哪些事、幾分、哪個等級。</summary>
    [Serializable]
    public sealed class DateRecord
    {
        public int day;
        public string venue;
        public List<string> activities = new List<string>();
        public int score;
        /// <summary><see cref="DateTier"/> 的數字。</summary>
        public int tier;
    }

    /// <summary>送過的一份禮物。</summary>
    [Serializable]
    public sealed class GiftRecord
    {
        public int day;
        public string item;
        public bool accepted;
        public int affection;
    }
}
