using System.Collections.Generic;
using UnityEngine;
using Yarn.Unity;
using Homebound.Core;

namespace Homebound.Runtime.Content
{
    /// <summary>
    /// 遊戲內容的總清單（DESIGN.md §4.5）：對話專案、同意請求、事件。
    /// 由 Boot 場景的 GameRoot 直接引用（只用 Resources.Load 的話，場景載入時會被 Unity 清掉）。
    /// 你的內容層可以另外做一份清單，或把自己的請求和事件加進來。
    /// </summary>
    [CreateAssetMenu(menuName = "Homebound/內容清單", fileName = "ContentLibrary")]
    public sealed class ContentLibrary : ScriptableObject
    {
        [Tooltip("對話腳本編譯成的 Yarn 專案（Assets/Homebound/Dialogue/Homebound.yarnproject）")]
        public YarnProject dialogue;
        public List<ConsentRequestAsset> consentRequests = new List<ConsentRequestAsset>();
        public List<EventAsset> events = new List<EventAsset>();

        [Tooltip("地點定義檔（M5）。營運中的車廂是 train_car")]
        public List<Locations.LocationDefinition> locations = new List<Locations.LocationDefinition>();

        [Tooltip("背景乘客的人偶（M5：Quaternius 動畫檔裡的人偶，CC0）。沒有乘客母版的檔案時用它；兩個都沒有就不會出現乘客")]
        public GameObject passengerModel;

        [Tooltip("乘客母版的目錄（2026-12-07）：模型檔在 StreamingAssets/Characters/Passengers/，不進版本控制")]
        public Passengers.PassengerCatalog passengerCatalog;

        [Tooltip("路線與班表（M5 第二批：通勤的一天）")]
        public TimetableAsset timetable;

        [Tooltip("女主角的通勤習慣（星期幾、各時段的權重）")]
        public CommuteScheduleAsset heroineSchedule;

        [Tooltip("聲音表（M5 第七批）：Assets/Homebound/Content/Audio/SoundBank.asset。檔案和這張表由選單「Homebound／聲音／重新產生全部」建立")]
        public Audio.SoundBank sounds;

        [Tooltip("路線的數字（M5 第四批）：期限、週末、好結局要等幾天、戒心的門檻和躲你的天數、手機訊息的機率")]
        public RouteSettings route = new RouteSettings();

        /// <summary>路線的設定（複本）。</summary>
        public RouteSettings RouteSettings()
        {
            return JsonUtility.FromJson<RouteSettings>(JsonUtility.ToJson(route ?? new RouteSettings()));
        }

        [Tooltip("咖啡吧台：一杯義式、一杯手沖的目標和容許範圍（M5 第五批）。照自己的習慣改")]
        public CoffeeSettings coffee = new CoffeeSettings();

        [Tooltip("咖啡吧台的手感：吸住的距離、撥桿和拉霸的角度、滑鼠拖多少算多少、水壺的水量（M5 第五批；戴頭盔調手感改這裡）")]
        public Barista.BaristaFeel barista = new Barista.BaristaFeel();

        /// <summary>咖啡的數字（複本）。</summary>
        public CoffeeSettings CoffeeSettings()
        {
            return JsonUtility.FromJson<CoffeeSettings>(JsonUtility.ToJson(coffee ?? new CoffeeSettings()));
        }

        /// <summary>吧台的手感（複本）。</summary>
        public Barista.BaristaFeel BaristaFeel()
        {
            return JsonUtility.FromJson<Barista.BaristaFeel>(JsonUtility.ToJson(barista ?? new Barista.BaristaFeel()));
        }

        /// <summary>依 id 找地點定義檔；找不到回傳 null。</summary>
        public Locations.LocationDefinition FindLocation(string id)
        {
            foreach (Locations.LocationDefinition location in locations)
                if (location != null && location.id == id) return location;
            return null;
        }

        public List<ConsentRequestDefinition> ConsentDefinitions()
        {
            var list = new List<ConsentRequestDefinition>();
            foreach (ConsentRequestAsset asset in consentRequests)
                if (asset != null) list.Add(asset.ToDefinition());
            return list;
        }

        public List<EventDefinition> EventDefinitions()
        {
            var list = new List<EventDefinition>();
            foreach (EventAsset asset in events)
                if (asset != null) list.Add(asset.ToDefinition());
            return list;
        }
    }
}
