using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 她今天拒絕過哪些事（R10 的改寫，2026-12-06 你決定）：同一天又問一次她已經拒絕過的事、又被拒絕，算「白目」——
    /// 信任下降，好好接受也不加分。「同一天」用事件的日子（通勤時是出發那天，末班車過了午夜也不變）。
    /// 一件事是「同一個角色、同一個同意請求」。只記到一天結束，不存檔（存檔只在一天結束時）。
    /// 她的判斷不看這裡（R9）：要不要答應照樣只看關係和心情，這裡只決定拒絕之後數值怎麼變。
    /// </summary>
    public sealed class SameDayRefusals
    {
        readonly Dictionary<string, int> _lastRefusedDay = new Dictionary<string, int>();

        static string Key(string characterId, string requestId) => characterId + "|" + requestId;

        /// <summary>這一天她有沒有拒絕過這件事。</summary>
        public bool WasRefused(int day, string characterId, string requestId)
        {
            return _lastRefusedDay.TryGetValue(Key(characterId, requestId), out int refusedDay) && refusedDay == day;
        }

        /// <summary>記下這一天她拒絕了這件事。</summary>
        public void Record(int day, string characterId, string requestId)
        {
            _lastRefusedDay[Key(characterId, requestId)] = day;
        }
    }
}
