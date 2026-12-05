using System;

namespace Homebound.Core
{
    /// <summary>固定的角色 id。</summary>
    public static class CharacterIds
    {
        public const string Player = "player";
        public const string Heroine = "heroine";
    }

    /// <summary>地點的隱私等級（DESIGN.md §2.3）。</summary>
    public enum LocationPrivacy
    {
        /// <summary>公共地點：營運中的列車、月台、街上、咖啡廳……</summary>
        Public,
        /// <summary>保證只有兩人的地點：住處、受困電梯、機廠車廂……（R17、R18）</summary>
        Private,
    }

    /// <summary>地點裡跟規則有關的資料。</summary>
    [Serializable]
    public sealed class LocationProfile
    {
        public string id;
        public LocationPrivacy privacy;
        /// <summary>是否掛乘客系統。Private 地點一律不能掛（R18：只有兩人要靠地點本身成立）。</summary>
        public bool hasPassengers;
    }

    /// <summary>角色裡跟規則有關的資料。</summary>
    [Serializable]
    public sealed class CharacterProfile
    {
        public string id;
        public string displayName;
        /// <summary>年齡一定要填；0 代表沒填（R1）。</summary>
        public int age;
    }
}
