using System;
using UnityEngine;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E17 餐廳（M5 第六批，約會的去處）：她答應一起出去、選了餐廳之後（準時、加班的班次之後開著；末班車之後打烊），
    /// 兩個人在街角那家小洋食屋窗邊的兩人桌面對面坐著吃晚餐。你在她對面的座位（date_seat_player）坐下時由通勤流程開始。
    /// 台詞在 E17_RestaurantDate.yarn：前三次各有不同的話題（旗標 rest_1..3），之後看她當天的心情；
    /// 每一條路都剛好一個 <c>relate 2 4 3</c>（和其他約會一樣，路線的數學不用重算）。
    /// <para>
    /// 點餐、上菜：對話裡的 <c>&lt;&lt;event 名稱&gt;&gt;</c>（照 E15 give_drink 的做法接到這裡）。
    /// <list type="bullet">
    /// <item><c>order_omurice</c>、<c>order_hamburg</c>、<c>order_pasta</c>：你點的（蛋包飯、漢堡排、拿坡里義大利麵）。</item>
    /// <item><c>she_orders_omurice</c>、<c>she_orders_hamburg</c>、<c>she_orders_pasta</c>：她點的（她點什麼寫在台詞裡：前三次各點不同的，之後看她當天的心情）。</item>
    /// <item><c>serve</c>：兩份一起上（餐廳根物件上的 <see cref="RestaurantService"/>：你的在 dish_spot_player、她的在 dish_spot_heroine）。
    /// 沒有店員的角色：上菜就是餐點出現在桌上。</item>
    /// <item><c>clear</c>：吃完了，收走。事件結束、或被提早移除時這裡自己再收一次：桌上不會留著餐點。</item>
    /// </list>
    /// 台詞用 my_dish()、her_dish() 讀兩個人點了什麼（<see cref="DishIds"/>；還沒點是空字串）：資料由通勤流程接給對話
    /// （<see cref="Fact"/>，經過 DialogueHost.SceneFactProvider），對話那一層不直接找場景物件。兩個人點一樣的時候她會提一句。
    /// 沒有吃東西的動作（她的動作不改）：台詞用一行旁白帶過。沒有結帳、金額的系統：誰請客只是台詞。
    /// 上菜、收走只用餐廳現成的網格和材質（重複做不會多出任何網格、材質）。
    /// </para>
    /// 兩個檢查（DESIGN.md §1.6）：
    /// <list type="number">
    /// <item>沒有任何接觸：面對面坐、隔著桌子，只有對話（沒有餵食、沒有碰手）；點餐、上菜、收走都不改任何數值（數值只來自對話的 relate）。</item>
    /// <item>其他客人只是背景，沒有任何「被看到」的判斷或玩法（R15）。</item>
    /// </list>
    /// 不喝酒、台詞裡也不提酒（R8：店裡只有水、茶、咖啡、果汁）；沒有未成年的角色、沒有兒童餐（R3）。
    /// </summary>
    public sealed class E17RestaurantDate : DialogueEvent
    {
        public const string EventId = "E17_restaurant_date";
        public const string Node = "E17_Start";
        /// <summary>你點餐：<c>order_</c> ＋ 餐點的名稱（<see cref="DishIds"/>）。</summary>
        public const string OrderPrefix = "order_";
        /// <summary>她點餐：<c>she_orders_</c> ＋ 餐點的名稱。</summary>
        public const string SheOrdersPrefix = "she_orders_";
        /// <summary>兩份一起上。</summary>
        public const string ServeAction = "serve";
        /// <summary>吃完了，收走。</summary>
        public const string ClearAction = "clear";

        /// <summary>台詞裡的餐點名稱（my_dish()、her_dish()、order_*、she_orders_*），和 <see cref="Dishes"/> 一一對應。</summary>
        public static readonly string[] DishIds = { "omurice", "hamburg", "pasta" };
        /// <summary>餐廳的三道餐點，順序和 <see cref="DishIds"/> 一樣。</summary>
        public static readonly RestaurantDish[] Dishes = { RestaurantDish.Omurice, RestaurantDish.HamburgSteak, RestaurantDish.Pasta };

        protected override string StartNode => Node;

        /// <summary>你點的（還沒點是 null）。</summary>
        public RestaurantDish? MyDish { get; private set; }
        /// <summary>她點的（還沒點是 null）。</summary>
        public RestaurantDish? HerDish { get; private set; }
        /// <summary>這一次約會已經上過菜了。</summary>
        public bool Served { get; private set; }

        protected override void OnBegin()
        {
            // 上一次的餐點如果還留在桌上（不應該發生）先收掉：桌上只會有這一次點的
            ClearTable();
            base.OnBegin();
        }

        protected override bool OnDialogueAction(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name == ServeAction)
            {
                Serve();
                return true;
            }
            if (name == ClearAction)
            {
                ClearTable();
                return true;
            }
            if (name.StartsWith(SheOrdersPrefix, StringComparison.Ordinal) && TryParse(name.Substring(SheOrdersPrefix.Length), out RestaurantDish hers))
            {
                HerDish = hers;
                return true;
            }
            if (name.StartsWith(OrderPrefix, StringComparison.Ordinal) && TryParse(name.Substring(OrderPrefix.Length), out RestaurantDish mine))
            {
                MyDish = mine;
                return true;
            }
            return false;
        }

        /// <summary>事件結束、或被提早移除（換場景、測試收掉事件）時：桌上不留餐點。</summary>
        protected override void OnFinish()
        {
            ClearTable();
        }

        /// <summary>兩份一起上：你的在 dish_spot_player、她的在 dish_spot_heroine。還沒點的那一份不上（記警告）；不在餐廳時什麼都不做。</summary>
        void Serve()
        {
            RestaurantService service = FindService();
            if (service == null)
            {
                Debug.LogWarning("E17：這裡沒有餐廳的上菜服務（不是在餐廳），沒有上菜");
                return;
            }
            if (MyDish == null || HerDish == null)
                Debug.LogWarning($"E17：還沒點完就上菜（你：{IdOf(MyDish)}，她：{IdOf(HerDish)}），只上點了的那一份");
            if (MyDish.HasValue) service.Serve(RestaurantSpec.PlayerDishSpotName, MyDish.Value);
            if (HerDish.HasValue) service.Serve(RestaurantSpec.HeroineDishSpotName, HerDish.Value);
            Served = true;
        }

        static void ClearTable()
        {
            RestaurantService service = FindService();
            if (service != null) service.ClearTable();
        }

        /// <summary>現在所在地點的上菜服務（掛在餐廳的根物件上）；不在餐廳、地點已經刪掉時是 null。</summary>
        static RestaurantService FindService()
        {
            LocationRoot location = LocationRoot.Current;
            return location != null ? location.GetComponent<RestaurantService>() : null;
        }

        /// <summary>台詞的餐點名稱（omurice、hamburg、pasta）→ 餐點。</summary>
        public static bool TryParse(string id, out RestaurantDish dish)
        {
            int index = Array.IndexOf(DishIds, id);
            dish = index >= 0 ? Dishes[index] : default;
            return index >= 0;
        }

        /// <summary>餐點 → 台詞的名稱；null（還沒點）是空字串。</summary>
        public static string IdOf(RestaurantDish? dish)
        {
            if (!dish.HasValue) return string.Empty;
            int index = Array.IndexOf(Dishes, dish.Value);
            return index >= 0 ? DishIds[index] : string.Empty;
        }

        /// <summary>
        /// 給台詞的 my_dish()、her_dish()（通勤流程經過 <c>DateSpots.SceneFact</c> 接給 DialogueHost.SceneFactProvider）：
        /// 進行中的事件是 E17 時，兩個人點了什麼；不是 E17、還沒點是空字串。其他名稱回傳 null（不是這個事件的事實）。
        /// </summary>
        public static string Fact(string name, EventScript activeEvent)
        {
            if (name != DialogueBridge.MyDishFact && name != DialogueBridge.HerDishFact) return null;
            if (!(activeEvent is E17RestaurantDate date)) return string.Empty;
            return IdOf(name == DialogueBridge.MyDishFact ? date.MyDish : date.HerDish);
        }
    }
}
