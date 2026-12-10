using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    // =====================================================================
    // 存檔（SaveData.collection、SaveData.protagonist；2026-12-10 collect1 加的，不升版本：舊存檔沒有這兩欄，讀進來是空的）
    // =====================================================================

    /// <summary>
    /// 存檔裡的收藏（collect1，設計 tools-collect/results/collection-design.md 第 3.1 節）。和回憶、她的事完全分開：
    /// 這裡的任何一筆都不是回憶（不算進告白要的筆數）、不碰任何數值。
    /// </summary>
    [Serializable]
    public sealed class CollectionSaveData
    {
        /// <summary>拿到的（重複呼叫不加）。</summary>
        public List<KeepsakeRecord> keepsakes = new List<KeepsakeRecord>();
        /// <summary>她給、你婉拒了的（不會再來）。</summary>
        public List<string> declined = new List<string>();
        /// <summary>她提過哪一樣、哪一天（冷卻用，最多 200 筆）。</summary>
        public List<TopicChatRecord> talks = new List<TopicChatRecord>();
        /// <summary>合照：一次約會一組（第二段才會有；先留位置）。</summary>
        public List<DuoRecord> duo = new List<DuoRecord>();
        /// <summary>收藏頁的「新」：上次看過收藏頁是哪一天（沒看過是 -1）。</summary>
        public int seenDay = -1;
    }

    /// <summary>收藏的一樣：哪一樣、哪一天、在哪個去處（不在去處是空字串）。</summary>
    [Serializable]
    public sealed class KeepsakeRecord
    {
        public string id;
        public int day;
        public string venue;
    }

    /// <summary>合照的一組（第二段）：哪一次約會、哪一種（selfie／booth／helper）、幾張。</summary>
    [Serializable]
    public sealed class DuoRecord
    {
        public string group;
        public int day;
        public string venue;
        public string kind;
        public int count;
    }

    /// <summary>男主角（你）存在存檔裡的部分：只有年齡（影響台詞；長相在造型的小檔，第三段）。沒有這一欄的舊存檔是預設的 30 歲。</summary>
    [Serializable]
    public sealed class ProtagonistSaveData
    {
        /// <summary>預設的年齡（12 月 5 日人物設定的數字）。</summary>
        public const int DefaultAge = 30;
        /// <summary>年齡的下限（R1：所有角色都是成年人）。</summary>
        public const int MinimumAge = 20;

        public int age = DefaultAge;
    }

    // =====================================================================
    // 資料檔（Content/Collection/Resources/Collection/keepsakes.json、eventbook.json；UTF-8 沒有 BOM，照 STORY-DATA 的習慣）
    // =====================================================================

    /// <summary>收藏品的種類（keepsakes.json 的 kind）。事件簿是另一個檔。</summary>
    public enum KeepsakeKind { Event, Duo, Souvenir, FromHer, ToHer, Photo }

    [Serializable]
    public sealed class KeepsakesFile
    {
        public int version;
        public List<KeepsakeData> keepsakes = new List<KeepsakeData>();
    }

    /// <summary>
    /// 一樣收藏品（keepsakes.json 的一筆）。欄位照設計第 3.2 節，另外多了幾個這一段要用的（都寫進資料，程式裡沒有具名的空位）：
    /// <c>giftItems</c>（你送她的那幾樣：送出、她收下的 items.json 的 id，不用另外記）、<c>giftNode</c>（她在聊天的開場送你的那一段）、
    /// <c>talkStage</c>／<c>talkWeek</c>／<c>talkFact</c>（她提起它的條件：階段、第幾週以後、要先知道的事）、<c>talkSoon</c>（拿到之後第一次見面就提）。
    /// </summary>
    [Serializable]
    public sealed class KeepsakeData
    {
        public string id;
        public string kind;
        public string name;
        /// <summary>收藏頁上的那一句。</summary>
        public string line;
        /// <summary>拿到時畫面上的提示。</summary>
        public string toast;
        /// <summary>還沒拿到時「？？？」旁邊那幾個字（只給去處或時機，不寫要做什麼）。</summary>
        public string hint;
        public string venue;
        /// <summary>第二段（你的房間）擺在哪裡：desk、shelf、window、fridge、keyhook、kitchen、wall、none。</summary>
        public string room;
        /// <summary>買給自己的才有（SV-05 的 900 圓）。</summary>
        public int price;
        public string shop;
        public string requiresFact;
        /// <summary>她提起它的節點（KeepsakeTalk_…；沒有獨立的節點是空字串）。</summary>
        public string talkNode;
        /// <summary>她在聊天的開場送你的那一段（HerGift_…；不是在開場送的是空字串）。</summary>
        public string giftNode;
        public List<string> giftItems = new List<string>();
        public int talkStage;
        public int talkWeek;
        public string talkFact;
        /// <summary>
        /// 她送你、提起它的那幾句已經說到了哪一筆回憶（例：便條紙說到撿員工證 badge_returned）。同一次開場演過這一段，
        /// 她提起以前的事就不再說那一筆（Callbacks.yarn 那幾個節點最前面的 keepsake_covered()），不會連著講兩次同一件事。沒有是空字串。
        /// </summary>
        public string covers;
        public bool talkSoon;
        public int order;

        /// <summary>種類（讀不懂的當成紀念品）。</summary>
        public KeepsakeKind Kind => Enum.TryParse(kind, out KeepsakeKind k) ? k : KeepsakeKind.Souvenir;
    }

    [Serializable]
    public sealed class EventBookFile
    {
        public int version;
        public List<EventBookData> entries = new List<EventBookData>();
    }

    /// <summary>
    /// 事件簿的一條（eventbook.json 的一筆）：從回憶或事件的發生紀錄組出來，只能看、不能重演。
    /// <c>flag</c> 有寫的話，有那個旗標用 <c>line</c>，沒有用 <c>lineWithoutFlag</c>（只用來挑說法）。
    /// <c>once</c>：只會有一次（程式擋成一次的，例如末班車睡過頭；事件定義是 oncePerSave 的也算）。
    /// <c>talkNode</c>：她之後提起這一條的節點（經過 keepsake_moment()；要有 flag 的話只在有旗標時提）。
    /// </summary>
    [Serializable]
    public sealed class EventBookData
    {
        public string id;
        public List<string> eventIds = new List<string>();
        public string memory;
        public string flag;
        public string group;
        public string title;
        public string line;
        public string lineWithoutFlag;
        public string hint;
        public string talkNode;
        public bool once;
        public int order;
    }
}
