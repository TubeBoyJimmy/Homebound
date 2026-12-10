using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 存檔內容（DESIGN.md §4.5）。只放純 C# 資料：公開欄位、List，不用 Dictionary，
    /// 讓 Runtime 能直接用 Unity 的 JsonUtility 讀寫。
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        /// <summary>
        /// 第 2 版（M5 第四批）：多了路線（結局）、手機的訊息、通勤筆記；關係多了戒心、躲你的次數和天數。
        /// 第 3 版（第八批）：多了她的事（<see cref="story"/>：知道的事、聊過的話題、錢和收支、回憶、去過的去處、禮物、星期六的約）；
        /// 關係多了「好感裡從禮物來的有多少」。
        /// </summary>
        public const int CurrentVersion = 3;

        public int version = CurrentVersion;
        public int seed;
        public int day;
        public int minuteOfDay;
        public List<RelationshipState> relationships = new List<RelationshipState>();
        public List<EventFireRecord> firedEvents = new List<EventFireRecord>();
        public RouteSaveData route = new RouteSaveData();
        public List<PhoneMessage> phoneMessages = new List<PhoneMessage>();
        public List<RideRecord> rides = new List<RideRecord>();
        public StorySaveData story = new StorySaveData();
        /// <summary>
        /// 對話裡「走過這個節點幾次」（2026-12-10 加的；舊的存檔沒有這一欄，讀進來是空的＝都還沒走過，不用升版）。
        /// 月台、車上、道別的開場照這個輪流換說法；不存的話每次開遊戲又從第一種開始。
        /// </summary>
        public List<DialogueCounter> dialogueCounters = new List<DialogueCounter>();
        /// <summary>
        /// 收藏（collect1，2026-12-10 加的；舊的存檔沒有這一欄，讀進來是空的，不用升版）：拿到的、婉拒的、她提過的、合照的組、收藏頁上次看到哪一天。
        /// 和回憶完全分開：不算進告白要的筆數、不碰任何數值。
        /// </summary>
        public CollectionSaveData collection = new CollectionSaveData();
        /// <summary>男主角（你）：年齡（collect1 先留位置，第三段的台詞用；舊的存檔沒有這一欄，讀進來是預設的 30 歲）。</summary>
        public ProtagonistSaveData protagonist = new ProtagonistSaveData();
    }

    /// <summary>對話的一個節點走過幾次。</summary>
    [Serializable]
    public sealed class DialogueCounter
    {
        public string name;
        public int count;
    }

    /// <summary>存檔的序列化介面。Core 只定義介面，實作在 Runtime（JsonUtility）。</summary>
    public interface ISaveSerializer
    {
        string Serialize(SaveData data);
        SaveData Deserialize(string text);
    }

    /// <summary>把舊版本的存檔升級成目前版本。</summary>
    public static class SaveMigrator
    {
        public static SaveData Upgrade(SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.version < 1) throw new NotSupportedException($"無法辨識的存檔版本：{data.version}");
            if (data.version > SaveData.CurrentVersion)
                throw new NotSupportedException($"存檔版本 {data.version} 比遊戲支援的 {SaveData.CurrentVersion} 新");

            // 改格式時，在這裡一版一版往上升級
            if (data.version == 1)
            {
                // 第 1 版沒有路線、手機、戒心：都從「還沒發生」開始（戒心、躲你的次數和天數在關係裡，舊檔沒有就是 0）
                data.route = new RouteSaveData();
                data.phoneMessages = new List<PhoneMessage>();
                data.rides = new List<RideRecord>();
                data.version = 2;
            }
            if (data.version == 2)
            {
                // 第 2 版沒有她的事：什麼都還不知道、沒有回憶、錢包是一開始的錢；好感裡從禮物來的是 0（關係裡沒有這個欄位就是 0）
                data.story = new StorySaveData { money = StoryRules.DefaultStartingMoney };
                if (data.relationships != null)
                    foreach (RelationshipState r in data.relationships)
                        if (r != null) r.giftAffection = 0;
                data.version = 3;
            }

            if (data.relationships == null) data.relationships = new List<RelationshipState>();
            foreach (var r in data.relationships)
                if (r != null && r.flags == null) r.flags = new List<string>();
            if (data.firedEvents == null) data.firedEvents = new List<EventFireRecord>();
            if (data.route == null) data.route = new RouteSaveData();
            if (data.phoneMessages == null) data.phoneMessages = new List<PhoneMessage>();
            if (data.rides == null) data.rides = new List<RideRecord>();
            if (data.story == null) data.story = new StorySaveData();
            StorySaveData story = data.story;
            if (story.facts == null) story.facts = new List<KnownFactRecord>();
            if (story.topics == null) story.topics = new List<TopicChatRecord>();
            if (story.smallTalk == null) story.smallTalk = new List<TopicChatRecord>();
            if (story.memories == null) story.memories = new List<MemoryRecord>();
            if (story.callbacks == null) story.callbacks = new List<TopicChatRecord>();
            if (story.ledger == null) story.ledger = new List<MoneyRecord>();
            if (story.dates == null) story.dates = new List<DateRecord>();
            if (story.gifts == null) story.gifts = new List<GiftRecord>();
            if (story.inventory == null) story.inventory = new List<string>();
            if (story.saturdayVenue == null) story.saturdayVenue = string.Empty;
            // collect1：收藏、男主角（2026-12-10 加的兩欄；舊存檔沒有＝空的、預設的年齡）
            if (data.collection == null) data.collection = new CollectionSaveData();
            if (data.protagonist == null) data.protagonist = new ProtagonistSaveData();
            return data;
        }
    }
}
