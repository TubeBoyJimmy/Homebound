using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>事件對地點隱私的要求。你的內容層的事件請設成 PrivateOnly（R17）。</summary>
    public enum PrivacyRequirement { Any, PublicOnly, PrivateOnly }

    /// <summary>
    /// 事件定義（DESIGN.md §2.7、§4.3）。觸發條件只有時間、地點、狀態、隨機；
    /// 這裡沒有「被碰到就觸發」這種欄位，結構上就不存在（R12）。
    /// </summary>
    [Serializable]
    public sealed class EventDefinition
    {
        public string id;
        public string characterId = CharacterIds.Heroine;

        /// <summary>可以發生的地點；空白代表任何地點。</summary>
        public List<string> locationIds = new List<string>();
        /// <summary>可以發生的時段；空白代表任何時段。</summary>
        public List<DeparturePeriod> periods = new List<DeparturePeriod>();
        public PrivacyRequirement requiredPrivacy = PrivacyRequirement.Any;
        public bool requiresCharacterPresent = true;

        public RelationshipStage minimumStage = RelationshipStage.Recognized;
        public RelationshipStage maximumStage = RelationshipStage.Lovers;
        public int minimumFamiliarity;
        public int minimumAffection;
        public int minimumTrust;
        public List<string> requiredFlags = new List<string>();
        public List<string> forbiddenFlags = new List<string>();

        /// <summary>條件都符合時，發生的機率（0–1）。</summary>
        public double chance = 1.0;
        /// <summary>發生後，幾天內不再發生。</summary>
        public int cooldownDays;
        /// <summary>整份存檔只發生一次（例如里程碑事件）。</summary>
        public bool oncePerSave;
        /// <summary>同時有多個事件可以發生時，數字大的先擲骰。</summary>
        public int priority;
    }

    /// <summary>
    /// 挑事件時的情境：只有時間、地點、狀態。
    /// 這裡沒有任何手部、碰撞或接觸的資料，所以接觸不可能觸發事件（R12、R14）。
    /// </summary>
    public sealed class EventContext
    {
        public int Seed;
        public int Day;
        public int MinuteOfDay;
        /// <summary>這次擲骰的位置，例如「第 3 站到第 4 站」。同一天、同一位置的結果固定。</summary>
        public string SlotId = string.Empty;
        public string LocationId = string.Empty;
        public LocationPrivacy Privacy = LocationPrivacy.Public;
        public DeparturePeriod Period;
        public bool CharacterPresent;
    }

    /// <summary>事件發生紀錄（會存檔，用來算冷卻與「只發生一次」）。</summary>
    [Serializable]
    public sealed class EventFireRecord
    {
        public string eventId;
        public int day;
    }
}
