using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Content
{
    /// <summary>
    /// 路線與班表的定義檔（DESIGN.md §2.3、§4.3）：車站、站與站之間幾分鐘、各時段的班次。
    /// 站名還沒定，先用「公司站」「住家站」和編號。改資料不用改程式。
    /// </summary>
    [CreateAssetMenu(menuName = "Homebound/路線與班表", fileName = "Timetable")]
    public sealed class TimetableAsset : ScriptableObject
    {
        public TimetableData data = new TimetableData();

        /// <summary>轉成 Core 的資料模型（複本，改它不會改到定義檔）。</summary>
        public TimetableData ToData()
        {
            return JsonUtility.FromJson<TimetableData>(JsonUtility.ToJson(data ?? new TimetableData()));
        }
    }
}
