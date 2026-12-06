using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 地點定義檔（DESIGN.md §4.5）：id、顯示名稱、privacy、要不要掛乘客系統，以及地點的 prefab。
    /// prefab 的根物件要有 <see cref="LocationRoot"/>；用程式建的地點再掛一個 <see cref="LocationBuilder"/>。
    /// 你的內容層要加地點時，複製一份定義檔和 prefab 就好（地點模板，M6 寫成說明）。
    /// </summary>
    [CreateAssetMenu(menuName = "Homebound/地點定義檔", fileName = "Location")]
    public sealed class LocationDefinition : ScriptableObject
    {
        [Tooltip("地點 id，例如 train_car、station_platform。事件的地點條件用它")]
        public string id;

        [Tooltip("顯示名稱（除錯面板、存檔畫面）")]
        public string displayName;

        [Tooltip("Public：公共地點，任何關係階段都沒有性的內容（R16）。Private：保證只有兩人的地點（R17）")]
        public LocationPrivacy privacy = LocationPrivacy.Public;

        [Tooltip("要不要掛乘客系統。Private 地點一律不能掛（R18）")]
        public bool hasPassengers;

        [Tooltip("地點的 prefab：根物件有 LocationRoot（用程式建的地點再加一個 LocationBuilder）")]
        public GameObject prefab;

        public LocationProfile ToProfile()
        {
            return new LocationProfile { id = id, privacy = privacy, hasPassengers = hasPassengers };
        }

        /// <summary>檢查定義檔：R17、R18 的規則（<see cref="ContentRules.ValidateLocation"/>），加上顯示名稱和 prefab。</summary>
        public List<string> Validate()
        {
            List<string> problems = ContentRules.ValidateLocation(ToProfile());
            if (string.IsNullOrEmpty(displayName)) problems.Add($"{id}：沒有顯示名稱");
            if (prefab == null) problems.Add($"{id}：沒有指定 prefab");
            else if (prefab.GetComponent<LocationRoot>() == null) problems.Add($"{id}：prefab 的根物件沒有 LocationRoot");
            return problems;
        }
    }
}
