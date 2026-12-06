using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Content
{
    /// <summary>
    /// 某個角色的通勤習慣（DESIGN.md §2.4）：星期幾、各時段的權重，加上「這天不搭」的權重。
    /// 同一份存檔，同一天她搭哪一班是固定的（存檔種子＋第幾天），你會慢慢摸清楚她的習慣。
    /// </summary>
    [CreateAssetMenu(menuName = "Homebound/通勤習慣", fileName = "CommuteSchedule")]
    public sealed class CommuteScheduleAsset : ScriptableObject
    {
        public CommuteScheduleData data = new CommuteScheduleData();

        public CommuteScheduleData ToData()
        {
            return JsonUtility.FromJson<CommuteScheduleData>(JsonUtility.ToJson(data ?? new CommuteScheduleData()));
        }
    }
}
